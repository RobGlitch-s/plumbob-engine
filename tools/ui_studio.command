#!/bin/zsh
set -euo pipefail
export PATH="/opt/homebrew/bin:/usr/local/bin:$HOME/.dotnet:$PATH"
exec "${0:A:h}/dev" studio ui "$@"
