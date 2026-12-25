#!/usr/bin/env bash
# Installs the mod into the game's folder. It only adds files: winhttp.dll, doorstop_config.ini and the folder BepInEx.
# Run ./build.sh first. Running this again updates the mod and keeps your settings.
#
# You can choose the model in the game, or right here, for example: MODEL=mymodel ./install.sh
set -euo pipefail
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
source tools/common.sh
need_game
[ -f build/LlmJine.dll ] || die "please run ./build.sh first"

# BepInEx/corlib only exists where this mod has been installed.
if [ ! -d "$GAME/BepInEx/corlib" ]; then
    for file in winhttp.dll doorstop_config.ini BepInEx; do
        # After ./uninstall.sh, there may be models left.
        [ "$file" != BepInEx ] || [ -n "$(find "$GAME/BepInEx" -mindepth 1 -maxdepth 1 ! -name models 2>/dev/null)" ] || continue
        [ ! -e "$GAME/$file" ] || die "$GAME/$file already exists, but this mod is not installed. Another mod may be using it, so nothing was changed."
    done
fi

# A running game keeps using its old files if they are replaced instead of overwritten.
copy() { cp -r --remove-destination "$@"; }
mkdir -p "$GAME/BepInEx/corlib" "$GAME/BepInEx/plugins"
copy build/bepinex/BepInEx/core build/corlib "$GAME/BepInEx/"
copy build/LlmJine.dll "$GAME/BepInEx/plugins/"

# Before the first release, the mod was called "Ollama JINE". Its settings are copied, and its old files would load the mod twice.
for old in "$GAME/BepInEx/config/ngo.ollama.jine."*; do
    new=$GAME/BepInEx/config/ngo.llm.jine.${old##*/ngo.ollama.jine.}
    [ ! -f "$old" ] || [ -e "$new" ] || cp -p "$old" "$new"
done
rm -f "$GAME/BepInEx/plugins/OllamaJine.dll" "$GAME/BepInEx/licenses/OllamaJINE.txt" "$GAME/OllamaJINE-README.txt"

if [ -f "$LLAMA_ZIP" ]; then # the built-in server is optional here
    unpack_llama
    mkdir -p "$GAME/BepInEx/models"
    copy build/llama "$GAME/BepInEx/"
fi
doorstop_config "$GAME/doorstop_config.ini"
copy build/bepinex/winhttp.dll "$GAME/"

settings=$GAME/BepInEx/config/ngo.llm.jine.cfg
if [ -n "${MODEL:-}" ]; then
    mkdir -p "$GAME/BepInEx/config"
    [ -f "$settings" ] || printf '[Server]\n\nModel = \n' > "$settings" # the game adds the other settings when it starts
    sed -i "s|^Model *=.*|Model = $MODEL|" "$settings"
fi

echo "Installed in $GAME"
grep -q '^Model *= *[^[:space:]]' "$settings" 2>/dev/null || echo 'Still to do: choose a model. Click on the speech bubble next to the gear on the title screen.'
echo 'On Linux, set the launch options of the game in Steam to:  WINEDLLOVERRIDES="winhttp=n,b" %command%'
