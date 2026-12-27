#!/usr/bin/env bash
# Requires the owner's local geometry. Keep every generated artifact outside version control.
set -euo pipefail
umask 077
here=$(cd "$(dirname "$0")" && pwd -P)
cd "$here/../../.."
: "${M:?Private authoring root required}"
: "${D:?Private QA output with the V4 control required}"
test -f "$D/control-v4.bytes"
test -f "$M/authoring/ExteriorProbes.bytes"
test -f Assets/Resources/ARE/ResourceLand/Wildwood.bytes
test ! -e "$D/branches.log"
test ! -e "$D/policy.txt"
for t in PorchRoute874 DoorSamples874; do
    dotnet build Tests/CoreVerification/CoreVerification.csproj -c Release --no-restore \
        -p:UseSharedCompilation=false -p:IntermediateOutputPath="$D/obj-$t/" \
        -p:StartupObject="$t" -p:CustomAfterMicrosoftCommonTargets="$here/route.targets" -o "$D/bin-$t"
done
dotnet "$D/bin-PorchRoute874/CoreVerification.dll" > "$D/branches.log"
tail -1 "$D/branches.log"
dotnet "$D/bin-DoorSamples874/CoreVerification.dll" "$D/branches.log" > "$D/policy.txt"
python3 -B "$here/check-volume.py"
python3 -B "$here/aperture.py"
