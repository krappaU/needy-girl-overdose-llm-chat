#!/usr/bin/env bash
# Builds the mod where there is neither the game nor Unity, such as on GitHub. Needs the .NET SDK and the BepInEx archive in
# third_party/. If there is also a third_party/corlib.zip (see pack.sh), everything is ready for ./pack.sh afterwards.
set -euo pipefail
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")/.."
source tools/common.sh
csc=$(dotnet --list-sdks | sed -n 's/^\([^ ]*\) \[\(.*\)\]$/\2\/\1\/Roslyn\/bincore\/csc.dll/p' | tail -1)
[ -f "$csc" ] || die "can't find the C# compiler of the .NET SDK"
rm -rf build
mkdir -p build/obj
unpack_bepinex
compile_mod dotnet "$csc" build/OllamaJine.dll -debug:embedded lib/*.dll
echo "Built build/OllamaJine.dll"
if [ -f third_party/corlib.zip ]; then
    unzip -q third_party/corlib.zip '*.dll' -d build/corlib
    (cd build/corlib && sha256sum --check --quiet ../../tools/corlib.sha256) || die "third_party/corlib.zip is damaged or a different version"
fi
