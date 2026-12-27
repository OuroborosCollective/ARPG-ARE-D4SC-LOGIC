#!/usr/bin/env bash
# Run in the real project. Optional candidate directory shadows only the named C# files.
set -euo pipefail
umask 077
here=$(cd "$(dirname "$0")" && pwd -P)
cd "$here/../.."
export SOURCE_DIR="${1:-$PWD/Assets/Scripts/Runtime}"
SOURCE_DIR=$(realpath "$SOURCE_DIR")
test -d "$SOURCE_DIR"
mkdir -p Tests/CoreVerification/obj
out=$(mktemp -d "$PWD/Tests/CoreVerification/obj/quest-verification-XXXXXXXX")
export out
echo "Evidence in $out"
export DOTNET_PROCESSOR_COUNT=${DOTNET_PROCESSOR_COUNT:-2}
python3 -B "$here/extract.py"
dotnet build Tests/CoreVerification/CoreVerification.csproj -c Release --no-restore -p:UseSharedCompilation=false -p:IntermediateOutputPath="$out/obj/" -p:CustomAfterMicrosoftCommonTargets="$out/Quest.targets" -o "$out/bin" >"$out/build.log" 2>&1 || { tail -16 "$out/build.log"; exit 2; }
result=0
dotnet "$out/bin/CoreVerification.dll" >"$out/core.log" 2>&1 || result=$?
tail -4 "$out/core.log"
python3 -B "$here/anchors.py" >"$out/anchors.log" || result=1
tail -3 "$out/anchors.log"
exit "$result"
