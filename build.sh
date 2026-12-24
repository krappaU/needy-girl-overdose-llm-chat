#!/usr/bin/env bash
# Builds the mod into build/. "./build.sh test" also runs the tests.
#
# Needs the game, a Unity editor (any recent version; for its compiler and its complete .NET libraries) and the
# BepInEx archive in third_party/. Set GAME or UNITY if they are not found, for example:
#   UNITY=~/Unity/Hub/Editor/6000.2.6f2/Editor ./build.sh
set -euo pipefail
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
source tools/common.sh
rm -rf build # so install.sh can never pick up what a failed build has left behind

if [ -n "${UNITY:-}" ]; then
    UNITY=$(absolute "$UNITY")
else
    UNITY=$(ls -d ~/Unity/Hub/Editor/*/Editor 2>/dev/null | sort -V | tail -1 || true)
fi
data=$UNITY/Data
mono=$data/MonoBleedingEdge/bin/mono
mcs=$data/MonoBleedingEdge/lib/mono/4.5/mcs.exe
full=$data/MonoBleedingEdge/lib/mono/unityjit-win32
[ -f "$data/DotNetSdkRoslyn/csc.dll" ] && [ -f "$full/mscorlib.dll" ] || die "can't find a Unity editor. Set UNITY to its Editor folder."
[ -f "$BEPINEX_ZIP" ] || die "please download $BEPINEX_URL to third_party/"
echo "$BEPINEX_SHA256  $BEPINEX_ZIP" | sha256sum --check --quiet || die "$BEPINEX_ZIP is damaged or a different version"

managed=$GAME/Windose_Data/Managed
mkdir -p build/obj
unzip -q "$BEPINEX_ZIP" -d build/bepinex
core=$PWD/build/bepinex/BepInEx/core

# The complete .NET libraries, made to fit the game
cp "$core/Mono.Cecil.dll" build/obj/
"$mono" "$mcs" -r:build/obj/Mono.Cecil.dll -out:build/obj/MakeLibraries.exe tools/MakeLibraries.cs
"$mono" build/obj/MakeLibraries.exe "$full" "$managed" build/corlib

# The mod. It has to be compiled against exactly what it will find in the game.
references=(-r:"$core/BepInEx.dll" -r:"$core/0Harmony.dll")
for file in build/corlib/*.dll; do references+=(-r:"$file"); done
for file in "$managed"/*.dll; do
    [ -f "build/corlib/$(basename "$file")" ] || references+=(-r:"$file")
done
DOTNET_CLI_HOME=$PWD/build/obj "$data/NetCoreRuntime/dotnet" "$data/DotNetSdkRoslyn/csc.dll" -nologo -noconfig -nostdlib+ \
    -target:library -langversion:9 -optimize+ -debug:embedded -deterministic+ -pathmap:"$PWD=." -warn:4 -nowarn:1701,1702 \
    "${references[@]}" -out:build/OllamaJine.dll src/*.cs
echo "Built build/OllamaJine.dll"

if [ "${1:-}" = test ]; then
    "$mono" "$mcs" -langversion:7 -codepage:utf8 -r:"$managed/Assembly-CSharp.dll" -out:build/obj/tests.exe \
        tests/Tests.cs src/{ChatLog,Diary,Feelings,Json,Memories,ModelInfo,OllamaCall,Persona,ReplyReader}.cs
    "$mono" build/obj/tests.exe "$managed"
fi
