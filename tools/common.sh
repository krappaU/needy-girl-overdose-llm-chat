# Shared by the scripts in the project's main folder.

BEPINEX_ZIP=third_party/BepInEx_win_x64_5.4.23.6.zip
BEPINEX_URL=https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip
BEPINEX_SHA256=6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755
# The built-in server: llama.cpp v1.2.0
LLAMA_ZIP=third_party/llama-b13368-bin-win-vulkan-x64.zip
LLAMA_URL=https://github.com/ggml-org/llama.cpp/releases/download/b13368/llama-b13368-bin-win-vulkan-x64.zip
LLAMA_SHA256=77549767d85ad0fa04d8c5823394baad7b24ee032e2f444b065c65d51e125a07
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

need_game() {
    GAME=$(find_game)
    [ -f "$GAME/Windose_Data/Managed/Assembly-CSharp.dll" ] || die "can't find NEEDY GIRL OVERDOSE. Set GAME to its folder, for example: GAME=/path/to/game $0"
}

# Unpacks BepInEx into build/bepinex.
unpack_bepinex() {
    [ -f "$BEPINEX_ZIP" ] || die "please download $BEPINEX_URL to third_party/"
    echo "$BEPINEX_SHA256  $BEPINEX_ZIP" | sha256sum --check --quiet || die "$BEPINEX_ZIP is damaged or a different version"
    unzip -q "$BEPINEX_ZIP" -d build/bepinex
}

# Puts what the built-in server needs into build/llama, and repairs it for Wine.
#
# Wine 11 and Proton 11 compare a request for a "queue" byte by byte, with the unused bytes in between (device_find_queue in Wine's
# dlls/win32u/vulkan.c). llama.cpp leaves these as they are, which is allowed, so Wine doesn't find the queue, and the first use of
# the graphics card ends the program. The changed code does the same as before, but also sets the unused bytes to zero. A new version of
# llama.cpp needs a new look at this: search the disassembly of ggml-vulkan.dll for 0x3b9d006b.
unpack_llama() {
    [ -f "$LLAMA_ZIP" ] || die "please download $LLAMA_URL to third_party/"
    echo "$LLAMA_SHA256  $LLAMA_ZIP" | sha256sum --check --quiet || die "$LLAMA_ZIP is damaged or a different version"
    rm -rf build/llama
    unzip -q "$LLAMA_ZIP" llama-server.exe llama-server-impl.dll llama-common.dll llama.dll mtmd.dll ggml.dll ggml-base.dll \
        ggml-vulkan.dll 'ggml-cpu-*.dll' libomp.dll -d build/llama
    LC_ALL=C perl -0777 -pi -e '
        my $old = pack("H*", "0f57c0f30f7f442430c74424406b009d3b4c896424484489642450895c245489742458");
        my $new = pack("H*", "0f57c00f1144243048c74424406b009d3b0f11442448895c245448897424580f1f4000");
        s/\Q$old\E/$new/g == 1 or die "ggml-vulkan.dll is not as expected\n"' build/llama/ggml-vulkan.dll || die "can't repair ggml-vulkan.dll"
}

# compile_mod DOTNET CSC OUTPUT DEBUG_OPTION LIBRARY... : compiles src/ against exactly these libraries and BepInEx
compile_mod() {
    local dotnet=$1 csc=$2 out=$3 debug=$4 file core=build/bepinex/BepInEx/core
    shift 4
    local references=(-r:$core/BepInEx.dll -r:$core/0Harmony.dll)
    for file in "$@"; do references+=(-r:"$file"); done
    DOTNET_CLI_HOME=$PWD/build/obj "$dotnet" "$csc" -nologo -noconfig -nostdlib+ -target:library -langversion:9 -optimize+ \
        "$debug" -deterministic+ -pathmap:"$PWD=." -warn:4 -nowarn:1701,1702 "${references[@]}" -out:"$out" src/*.cs
}

# doorstop_config FILE : BepInEx's own settings for its loader, except that the game has to use the complete .NET libraries
doorstop_config() {
    sed 's/^dll_search_path_override *=[^\r]*/dll_search_path_override = BepInEx\\corlib/' build/bepinex/doorstop_config.ini > "$1"
    grep -q '^dll_search_path_override = BepInEx.corlib' "$1" || die "doorstop_config.ini has an unexpected format"
}
