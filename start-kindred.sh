#!/usr/bin/env bash
set -eu
cd "$(dirname "$0")"
build=$(mktemp -d)
trap 'rm -rf "$build"' EXIT
dotnet build --artifacts-path "$build" --source "$HOME/.nuget/packages" -p:NuGetAudit=false
url=http://127.0.0.1:5157
export ASPNETCORE_ENVIRONMENT=Development
dotnet "$build/bin/MyApi/debug/MyApi.dll" --urls "$url" &
server=$!
trap 'kill "$server" 2>/dev/null || true' INT TERM
for attempt in {1..60}; do
    kill -0 "$server" 2>/dev/null || break
    if curl -fs --max-time 1 "$url/" | grep -q 'Kindred Dogs'; then
        echo "Kindred Dogs is running at $url"
        xdg-open "$url" || echo "Open $url in your browser."
        break
    fi
    sleep 0.5
done
wait "$server"
