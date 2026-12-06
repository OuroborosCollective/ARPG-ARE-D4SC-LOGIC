#!/bin/sh
set -eu
cd /srv/ashen-source/woodland-density-readback-20261206/primary-offline/live-after
exec env DOTNET_EnableDiagnostics=0 DOTNET_CLI_TELEMETRY_OPTOUT=1 /var/lib/unityarpg/Unity/Hub/Editor/6000.6.8f1/Editor/Data/NetCoreRuntime/dotnet /srv/ashen-source/woodland-density-readback-20261206/primary-offline/live-after/PrimaryGuardProbe.dll
