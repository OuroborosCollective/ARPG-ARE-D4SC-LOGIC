#!/bin/sh
set -eu
links=$(ip -o link show)
test "$(printf '%s\n' "$links" | wc -l)" -eq 1
printf '%s\n' "$links" | grep -Eq '^[0-9]+: lo:'
test -z "$(ip route show)"
printf 'net_namespace=%s\n' "$(readlink /proc/self/ns/net)" >&2
printf '%s\n' "$links" >&2
export PATH='/var/lib/unityarpg/Unity/Hub/Editor/6000.6.8f1/Editor/Data/DotNetSdk':"$PATH"
export CODEX_SDLC_NETWORK_POLICY=disabled
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
exec node .sdlc/runtime.cjs check-task ASHEN-103 MOB-001 --json
