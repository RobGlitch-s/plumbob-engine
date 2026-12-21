#!/bin/zsh
set -eu
export PATH="/opt/homebrew/bin:/usr/local/bin:$HOME/.dotnet:$PATH"
task_root="${0:A:h:h}"
task_game="${SIMS_GAME_DIR:-$task_root/runtime/game}"
export DOTNET_CLI_HOME="${DOTNET_CLI_HOME:-$task_root/runtime/dotnet}"
export NUGET_PACKAGES="${NUGET_PACKAGES:-$task_root/runtime/nuget}"
cd "$task_root"
./tools/dev build
exec dotnet "$task_root/native/SimsSDL/bin/Release/net9.0/SimsSDL.dll" --workspace "$task_root" --game "$task_game" --packs "$task_root/packs" "$@"
