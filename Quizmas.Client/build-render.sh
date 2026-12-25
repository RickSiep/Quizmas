#!/usr/bin/env bash
set -euo pipefail

if [[ ! "${BACKEND_URL:-}" =~ ^https://[a-zA-Z0-9.-]+(:[0-9]+)?$ ]]; then
    echo "Set BACKEND_URL to the public HTTPS server origin without a trailing slash." >&2
    exit 1
fi

if ! command -v dotnet >/dev/null || [[ "$(dotnet --version)" != 10.* ]]; then
    installer="$(mktemp)"
    trap 'rm -f "$installer"' EXIT
    curl -fsSL --retry 3 https://dot.net/v1/dotnet-install.sh -o "$installer"
    export DOTNET_ROOT="$HOME/.dotnet"
    bash "$installer" --channel 10.0 --install-dir "$DOTNET_ROOT"
    rm -f "$installer"
    export PATH="$DOTNET_ROOT:$PATH"
fi

# Generate config before publishing so the compressed assets contain the same URL.
config=Quizmas.Client/wwwroot/appsettings.Production.json
if [[ -e "$config" ]]; then
    echo "Refusing to overwrite $config. Use BACKEND_URL instead." >&2
    exit 1
fi
trap 'rm -f "$config"' EXIT
printf '{"BackendUrl":"%s"}\n' "$BACKEND_URL" > "$config"
dotnet publish Quizmas.Client/Quizmas.Client.csproj -c Release -o artifacts/client
