#!/usr/bin/env bash
# Installs the mod into the game's folder. It only adds files: winhttp.dll, doorstop_config.ini and the folder BepInEx.
# Run ./build.sh first. Running this again updates the mod and keeps your settings.
#
# You can choose the Ollama model in the game, or right here, for example: MODEL=mymodel ./install.sh
set -euo pipefail
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
source tools/common.sh
[ -f build/OllamaJine.dll ] || die "please run ./build.sh first"

# BepInEx/corlib only exists where this mod has been installed.
if [ ! -d "$GAME/BepInEx/corlib" ]; then
    for file in winhttp.dll doorstop_config.ini BepInEx; do
        [ ! -e "$GAME/$file" ] || die "$GAME/$file already exists, but this mod is not installed. Another mod may be using it, so nothing was changed."
    done
fi

# A running game keeps using its old files if they are replaced instead of overwritten.
copy() { cp -r --remove-destination "$@"; }
mkdir -p "$GAME/BepInEx/corlib" "$GAME/BepInEx/plugins"
copy build/bepinex/BepInEx/core build/corlib "$GAME/BepInEx/"
copy build/OllamaJine.dll "$GAME/BepInEx/plugins/"
# The game has to use the complete .NET libraries. Its own copies stay where they are.
sed 's/^dll_search_path_override *=[^\r]*/dll_search_path_override = BepInEx\\corlib/' build/bepinex/doorstop_config.ini > "$GAME/doorstop_config.ini"
grep -q '^dll_search_path_override = BepInEx.corlib' "$GAME/doorstop_config.ini" || die "doorstop_config.ini has an unexpected format"
copy build/bepinex/winhttp.dll "$GAME/"

settings=$GAME/BepInEx/config/ngo.ollama.jine.cfg
if [ -n "${MODEL:-}" ]; then
    mkdir -p "$GAME/BepInEx/config"
    [ -f "$settings" ] || printf '[Ollama]\n\nModel = \n' > "$settings" # the game adds the other settings when it starts
    sed -i "s|^Model *=.*|Model = $MODEL|" "$settings"
fi

echo "Installed in $GAME"
grep -q '^Model *= *[^[:space:]]' "$settings" 2>/dev/null || echo 'Still to do: choose a model. Click on the speech bubble next to the gear on the title screen.'
echo 'On Linux, set the launch options of the game in Steam to:  WINEDLLOVERRIDES="winhttp=n,b" %command%'
