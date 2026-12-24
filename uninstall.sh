#!/usr/bin/env bash
# Removes the mod, BepInEx and all their settings from the game's folder. Saved games are not touched.
set -euo pipefail
cd "$(dirname "$(readlink -f "${BASH_SOURCE[0]}")")"
source tools/common.sh
[ -d "$GAME/BepInEx/corlib" ] || die "the mod is not installed in $GAME"

others=$(find "$GAME/BepInEx/plugins" "$GAME/BepInEx/patchers" -iname '*.dll' ! -name OllamaJine.dll 2>/dev/null || true)
if [ -n "$others" ]; then
    rm -f "$GAME/BepInEx/plugins/OllamaJine.dll" "$GAME/BepInEx/config/ngo.ollama.jine."*
    echo "Removed the mod and its settings. BepInEx stays, because other mods use it:"
    echo "$others"
    exit
fi
rm -rf "$GAME/BepInEx" "$GAME/winhttp.dll" "$GAME/doorstop_config.ini"
echo "Removed from $GAME"
