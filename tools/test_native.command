#!/bin/zsh
set -euo pipefail
export PATH="/opt/homebrew/bin:/usr/local/bin:$HOME/.dotnet:$PATH"
task_root="${0:A:h:h}"
if [[ -z "${PLUMBOB_JOB:-}" ]]; then
  exec python3 "$task_root/tools/workflow/guard.py" "${0:A}" "$@"
fi
export DOTNET_CLI_HOME="${DOTNET_CLI_HOME:-$task_root/runtime/dotnet}"
export NUGET_PACKAGES="${NUGET_PACKAGES:-$task_root/runtime/nuget}"
mkdir -p "$DOTNET_CLI_HOME" "$NUGET_PACKAGES"

no_build=0
include_e2e=0
run_all=0
timeout_secs="${SIMS_TEST_TIMEOUT:-}"
filter=""

usage() {
  cat >&2 <<'EOF'
Usage: test_native.command [--no-build] [--include-e2e] [--timeout <secs>] (<Filter> | --all)
EOF
}

while [[ $# -gt 0 ]]; do
  case "$1" in
    --no-build)
      no_build=1
      shift
      ;;
    --include-e2e)
      include_e2e=1
      shift
      ;;
    --all)
      run_all=1
      shift
      ;;
    --timeout)
      if [[ $# -lt 2 ]]; then
        usage
        exit 2
      fi
      timeout_secs="$2"
      shift 2
      ;;
    -h|--help)
      usage
      exit 0
      ;;
    -*)
      echo "Unknown option: $1" >&2
      usage
      exit 2
      ;;
    *)
      if [[ -n "$filter" ]]; then
        echo "Unexpected extra argument: $1" >&2
        usage
        exit 2
      fi
      filter="$1"
      shift
      ;;
  esac
done

if [[ "$run_all" -eq 0 && -z "$filter" ]]; then
  usage
  exit 2
fi

if [[ "$run_all" -eq 1 && -n "$filter" ]]; then
  echo "Cannot combine --all with a filter" >&2
  usage
  exit 2
fi

effective_filter=""
if [[ -n "$filter" ]]; then
  if [[ "$filter" != *'~'* && "$filter" != *'='* && "$filter" != *'!'* && "$filter" != *'&'* && "$filter" != *'|'* ]]; then
    filter="FullyQualifiedName~${filter}"
  fi
  if [[ "$include_e2e" -eq 0 && "${filter:l}" != *"e2e"* ]]; then
    effective_filter="(${filter})&FullyQualifiedName!~E2E"
  else
    effective_filter="$filter"
  fi
elif [[ "$include_e2e" -eq 0 ]]; then
  effective_filter="FullyQualifiedName!~E2E"
fi

if [[ -z "$timeout_secs" ]]; then
  timeout_secs=360
  if [[ "$include_e2e" -eq 1 || "${filter:l}" == *e2e* ]]; then
    timeout_secs=1800
  fi
fi
if [[ "$timeout_secs" != <1-> ]]; then
  echo "Expected a positive timeout in seconds" >&2
  exit 2
fi
report_dir="${PLUMBOB_REPORT_DIR:-$task_root/logs/tests}"
mkdir -p "$report_dir"
report="tests-$(date +%Y%m%d-%H%M%S)-$$.trx"
if [[ "$no_build" -eq 0 ]]; then
  needs_restore=0
  for proj in SimsEngine.Tests SimsSDL SimsSimulation SimsEngine SimsPluginApi; do
    assets_file="$task_root/native/$proj/obj/project.assets.json"
    if [[ ! -f "$assets_file" ]]; then
      needs_restore=1
      break
    fi
  done
  if [[ "$needs_restore" -eq 1 ]]; then
    dotnet restore "$task_root/native/SimsEngine.Tests/SimsEngine.Tests.csproj" \
      -p:RuntimeIdentifiers=osx-arm64 -m:1 --disable-build-servers \
      -p:EnableWindowsTargeting=true -p:NuGetAudit=false -nologo
  fi
fi

cmd=(
  dotnet test "$task_root/native/SimsEngine.Tests/SimsEngine.Tests.csproj"
  -c Release
  -p:EnableWindowsTargeting=true
  -p:UseSharedCompilation=false
  --no-restore
  --disable-build-servers
  --nologo
  --results-directory "$report_dir" --logger "trx;LogFileName=$report"
  --blame-hang-timeout 90s
  --blame-hang-dump-type none
)
if [[ "$no_build" -eq 1 ]]; then
  cmd+=(--no-build)
fi
if [[ -n "${PLUMBOB_REPORT_DIR:-}" ]]; then
  cmd+=(--logger 'console;verbosity=normal')
fi
if [[ -n "$effective_filter" ]]; then
  cmd+=(--filter "$effective_filter")
fi

exec python3 "$task_root/tools/workflow/results.py" "$report_dir/$report" "$timeout_secs" "${cmd[@]}"
