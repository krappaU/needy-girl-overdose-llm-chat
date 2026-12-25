#!/usr/bin/env bash
# Builds the mod into build/. "./build.sh test" also runs the tests. "./build.sh references" also renews lib/, which is what
# GitHub compiles the mod against. That is necessary when the mod starts to use something new from the game or from Unity.
#
# Needs the game, a Unity editor (any recent version; for its compiler and its complete .NET libraries) and the
# BepInEx archive in third_party/. Set GAME or UNITY if they are not found, for example:
#   UNITY=~/Unity/Hub/Editor/6000.2.6f2/Editor ./build.sh
set -euo pipefail
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
source tools/common.sh
need_game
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
managed=$GAME/Windose_Data/Managed
mkdir -p build/obj
unpack_bepinex
core=$PWD/build/bepinex/BepInEx/core
cp "$core/Mono.Cecil.dll" build/obj/

# The complete .NET libraries, made to fit the game
"$mono" "$mcs" -r:build/obj/Mono.Cecil.dll -out:build/obj/MakeLibraries.exe tools/MakeLibraries.cs
"$mono" build/obj/MakeLibraries.exe "$full" "$managed" build/corlib

# The mod. It has to be compiled against exactly what it will find in the game.
libraries=(build/corlib/*.dll)
for file in "$managed"/*.dll; do
    [ -f "build/corlib/$(basename "$file")" ] || libraries+=("$file")
done
compile() { compile_mod "$data/NetCoreRuntime/dotnet" "$data/DotNetSdkRoslyn/csc.dll" "$@"; }
compile build/OllamaJine.dll -debug:embedded "${libraries[@]}"
echo "Built build/OllamaJine.dll"

if [ "${1:-}" = references ]; then
    "$mono" "$mcs" -r:build/obj/Mono.Cecil.dll -out:build/obj/MakeReferences.exe tools/MakeReferences.cs
    rm -rf lib
    "$mono" build/obj/MakeReferences.exe build/OllamaJine.dll src lib build/corlib "$core" "$managed"
    rm lib/BepInEx.dll lib/0Harmony.dll # these come from BepInEx itself
fi
if [ -n "${1:-}" ]; then
    # Compiled against lib/, the mod has to be exactly the same. Only the debug information differs, so it is left out here.
    mkdir build/obj/{real,lib}
    compile build/obj/real/OllamaJine.dll -debug- "${libraries[@]}" & real=$!
    compile build/obj/lib/OllamaJine.dll -debug- lib/*.dll || die "lib/ is out of date. Please run: ./build.sh references"
    wait $real
    cmp build/obj/{real,lib}/OllamaJine.dll || die "lib/ is out of date. Please run: ./build.sh references"
    echo "lib/ is up to date"
fi

if [ "${1:-}" = test ]; then
    "$mono" "$mcs" -langversion:7 -codepage:utf8 -r:"$managed/Assembly-CSharp.dll" -out:build/obj/tests.exe \
        tests/*.cs src/{Api,BuiltInServer,ChatLog,Diary,Download,Feelings,HuggingFace,Json,Memories,ModelInfo,OpenAiApi,Persona,ReplyReader,ServerCall,StreamTalk}.cs
    # By itself, the editor's Mono picks libraries that don't belong together, and then can't open network connections.
    MONO_PATH=$data/MonoBleedingEdge/lib/mono/unityjit-linux "$mono" build/obj/tests.exe "$managed"
fi
