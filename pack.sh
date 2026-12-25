#!/usr/bin/env bash
# Packs what a player has to unpack into the game's folder: build/release/LLM-JINE-<version>.zip
# Run ./build.sh first.
#
# "./pack.sh libraries" packs the adapted .NET libraries instead, and notes their checksums in tools/corlib.sha256. GitHub
# can't make them, because that takes the game and a Unity editor. So they have a release of their own, see AGENTS.md.
set -euo pipefail
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
source tools/common.sh
[ -f build/LlmJine.dll ] && [ -f build/corlib/mscorlib.dll ] || die "please run ./build.sh first"
rm -rf build/release
mkdir -p build/release/files

# pack NAME : everything in build/release/files. All files get the time of the last commit, so the same commit gives the same zip.
# It has to be a new time in each release: BepInEx remembers what it knows about a plugin until the time of the file changes.
pack() {
    local time; time=$(git log -1 --format=%ct)
    find build/release/files -exec touch -d "@$time" {} +
    (cd build/release/files && find . -type f | LC_ALL=C sort | TZ=UTC zip -qX "../$1" -@)
    rm -rf build/release/files
    (cd build/release && sha256sum "$1" > SHA256SUMS)
    echo "Packed build/release/$1"
}

if [ "${1:-}" = libraries ]; then
    (cd build/corlib && sha256sum -- *.dll) > tools/corlib.sha256
    cp build/corlib/*.dll licenses/THIRD-PARTY.txt build/release/files/
    pack corlib.zip
    exit
fi

(cd build/corlib && sha256sum --check --quiet ../../tools/corlib.sha256) || die "build/corlib is not what tools/corlib.sha256 says. If that is on purpose, run: ./pack.sh libraries"
version=$(sed -n 's/.*BepInPlugin(Id, "[^"]*", "\([^"]*\)").*/\1/p' src/Plugin.cs)
[ -n "$version" ] || die "can't find the version in src/Plugin.cs"
game=build/release/files
mkdir -p $game/BepInEx/{plugins,licenses}
cp -r build/bepinex/BepInEx/core build/corlib $game/BepInEx/
cp build/LlmJine.dll $game/BepInEx/plugins/
cp licenses/* $game/BepInEx/licenses/
unpack_llama
cp -r build/llama $game/BepInEx/
unzip -q "$LLAMA_ZIP" LICENSE-LLVM-OpenMP -d $game/BepInEx/licenses
mkdir $game/BepInEx/models
printf 'Put models for the built-in server here: files that end with .gguf\r\n' > $game/BepInEx/models/README.txt
cp LICENSE $game/BepInEx/licenses/LLM-JINE.txt
cp build/bepinex/winhttp.dll $game/
doorstop_config $game/doorstop_config.ini
sed 's/$/\r/' tools/release-readme.txt > $game/LLM-JINE-README.txt
pack "LLM-JINE-$version.zip"
