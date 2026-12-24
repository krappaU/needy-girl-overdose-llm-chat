# Shared by the scripts in the project's main folder.

BEPINEX_ZIP=third_party/BepInEx_win_x64_5.4.23.6.zip
BEPINEX_URL=https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip
BEPINEX_SHA256=6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755
APP_ID=1451940

die() { echo "error: $*" >&2; exit 1; }

# The scripts change to the project's folder, but GAME and UNITY may be relative to where they were started.
absolute() { (cd "$OLDPWD" && realpath -m -- "$1"); }

# Prints the game's folder: $GAME if it is set, otherwise the one Steam knows about.
find_game() {
    local list library
    if [ -n "${GAME:-}" ]; then absolute "$GAME"; return; fi
    for list in ~/.local/share/Steam/steamapps/libraryfolders.vdf ~/.steam/steam/steamapps/libraryfolders.vdf \
                ~/.var/app/com.valvesoftware.Steam/.local/share/Steam/steamapps/libraryfolders.vdf; do
        [ -f "$list" ] || continue
        while IFS= read -r library; do
            if [ -f "$library/steamapps/appmanifest_$APP_ID.acf" ]; then
                echo "$library/steamapps/common/NEEDY GIRL OVERDOSE"
                return
            fi
        done < <(sed -n 's/^[[:space:]]*"path"[[:space:]]*"\(.*\)"[[:space:]]*$/\1/p' "$list")
    done
}

GAME=$(find_game)
[ -f "$GAME/Windose_Data/Managed/Assembly-CSharp.dll" ] || die "can't find NEEDY GIRL OVERDOSE. Set GAME to its folder, for example: GAME=/path/to/game $0"
