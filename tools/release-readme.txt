LLM JINE - chat with Ame in NEEDY GIRL OVERDOSE

INSTALL
1. In Steam, right-click the game, then Manage > Browse local files.
   You are in the right folder if Windose.exe is there.
2. Unpack the whole zip into that folder, so that winhttp.dll is next to Windose.exe.
   If you already use BepInEx or another mod, read the README on the project's page first.
3. Only on Linux and Steam Deck: right-click the game, Properties, General, and set the launch options to
       WINEDLLOVERRIDES="winhttp=n,b" %command%
4. Start the game. On the title screen, click on the speech bubble next to the gear. Choose "built-in" from the list
   at Address, paste a link to a model on Hugging Face into Model, and press OK. A good start (2 GB):
       https://huggingface.co/mradermacher/bella-bartender-3b-GGUF
   Your own .gguf files go into the folder BepInEx/models. Or use Ollama (https://ollama.com/download) or another
   server. The README on the project's page says more:
       https://github.com/krappaU/needy-girl-overdose-llm-chat

UNINSTALL
Delete winhttp.dll, doorstop_config.ini, LLM-JINE-README.txt and the folder BepInEx (your models are
in there too, in BepInEx/models). Your saved games keep working.

The mod is under the MIT licence. This and the licences of everything else in here are in BepInEx/licenses.
