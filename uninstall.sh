#!/usr/bin/env bash
# Removes the mod, BepInEx and all their settings from the game's folder. Saved games are not touched.
set -euo pipefail
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
source tools/common.sh
need_game
[ -d "$GAME/BepInEx/corlib" ] || die "the mod is not installed in $GAME"

others=$(find "$GAME/BepInEx/plugins" "$GAME/BepInEx/patchers" -iname '*.dll' ! -name OllamaJine.dll 2>/dev/null || true)
if [ -n "$others" ]; then
    rm -f "$GAME/BepInEx/plugins/OllamaJine.dll" "$GAME/BepInEx/config/ngo.ollama.jine."*
    rm -rf "$GAME/BepInEx/llama"
    rm -f "$GAME/BepInEx/"llama-server{,.old}.log "$GAME/BepInEx/models/README.txt"
    [ -z "$(ls -A "$GAME/BepInEx/models" 2>/dev/null)" ] || echo "Your models are still in $GAME/BepInEx/models"
    rmdir "$GAME/BepInEx/models" 2>/dev/null || true
    echo "Removed the mod and its settings. BepInEx stays, because other mods use it:"
    echo "$others"
    exit
fi
rm -f "$GAME/winhttp.dll" "$GAME/doorstop_config.ini" "$GAME/OllamaJINE-README.txt"
if [ -n "$(find "$GAME/BepInEx/models" -iname '*.gguf' 2>/dev/null)" ]; then
    # Models are large, and nobody wants to download them twice.
    find "$GAME/BepInEx" -mindepth 1 -maxdepth 1 ! -name corlib ! -name models -exec rm -rf {} +
    rm -rf "$GAME/BepInEx/corlib"
    echo "Removed from $GAME, except for your models. If you don't need them any more, delete $GAME/BepInEx"
    exit
fi
# BepInEx/corlib is the sign that the mod is installed. It goes last, so that this can be repeated if something is in the way.
find "$GAME/BepInEx" -mindepth 1 -maxdepth 1 ! -name corlib -exec rm -rf {} +
[ -z "$(find "$GAME/BepInEx" -mindepth 1 -maxdepth 1 ! -name corlib)" ] || die "some files in $GAME/BepInEx can't be deleted"
rm -rf "$GAME/BepInEx"
echo "Removed from $GAME"
