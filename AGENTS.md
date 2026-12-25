# Notes for whoever works on this mod

What the mod does and how to install it: [README.md](README.md). This file has what the code doesn't show by itself.

## Commands

| | |
|---|---|
| `./build.sh` | Builds `build/LlmJine.dll` against the installed game |
| `./build.sh test` | Also runs the tests, and checks that `lib/` is up to date. Takes a few seconds. |
| `./build.sh references` | Renews `lib/`. Needed when the mod uses something new from the game or Unity. |
| `./install.sh`, `./uninstall.sh` | Put the mod into the game's folder and remove it. `GAME=/other/copy` for a test copy. |
| `./pack.sh` | Makes the zip for players. Needs llama.cpp's zip in `third_party/`, see `tools/common.sh`. |

## Rules

- Never commit files or texts of the game: no decompiled code, no dialogues, no pictures. `lib/` is fine, it only has names
  and signatures, and so is the screenshot of the mod in `docs/`.
- Never change the game's own files, and never touch the player's saves (`Windose_Data/*.es3`), `BepInEx/config/ngo.llm.jine.cfg` or their
  prompt file. Test with a copy of the game.
- Test copies run without sound. Before using the graphics card, look whether a game is running on it.
- The id `ngo.llm.jine` and the names in the settings file must not change after a release, or players lose their settings.
- A prompt file that the player has edited never gets new default text. So new facts about the game have to go into a placeholder such as
  `{doings}` in `Persona.cs`, not only into the text around it.
- Don't log API keys, and don't send them over plain `http://` except in the local network.
- Every text the player sees in the settings window exists in 11 languages (`SettingsText.cs`), and has to fit.

## The game

- Unity 2022.3.22, Mono, Windows only. Steam app 1451940. The code is in `Windose_Data/Managed/Assembly-CSharp.dll`, namespaces `ngov3` and `NGO`.
- Its .NET and Unity libraries are stripped: a method that exists in every documentation can be missing. That is why the mod is compiled against
  exactly these files. Only `mscorlib`, `System`, `System.Core` and `Mono.Security` come complete from a Unity editor, adapted by
  `tools/MakeLibraries.cs`. Of the editor's folders only `unityjit-win32` fits. The libraries on unity.bepinex.dev are from the macOS editor and don't.
- There is no `Application.logMessageReceived`, so errors of the game don't appear in BepInEx's log, only in `Player.log`.
- Whether chatting is possible is hard to tell; `Game.Chat` has the whole condition. Day 1 and day 30 are scripted from start to end.
- Ame's reply waits while JINE is closed or a dialog is open. In a test, open JINE first.
- The game saves at the start of each day. The chat is in its own list of JINE messages (`jineHistory`), so it is always as old as the save.
- Stats have thresholds for events and endings. The chat stops before them (`Feelings.cs`).

## The model

- A request is built once per message: system prompt, notes, as many whole days as fit, today. `ChatLog.cs` moves the start of the window in large
  steps, because the server only has to read what has changed at the end. Anything that changes at the start of the prompt makes each reply slow.
- After the reply come the judgement (`Feelings.cs`, one word from a fixed list) and, once a day, a note (`Memories.cs`).
- The judge has 14 worked examples. Without them, a 3B model got 76 of 123 test messages right, with them 97. A 9B model went from 114 to 118.
  They are left out below 3000 tokens.
- `Ollama`: every option that affects loading (`num_ctx`, `num_gpu`) has to be the same in all requests, or the model is loaded again. `num_gpu` is a
  number of layers, not an amount of memory, and Ollama obeys it even if the card is too small. Closing the connection while the model is loading
  stops the loading.
- `OpenAI`: the servers disagree on nearly every optional field. `OpenAiApi.cs` starts with everything and leaves out what a server refuses. The
  tests in `Refusals()` have the known cases. Add a case there before changing the order.
- `built-in`: `BuiltInServer.cs` starts `llama-server.exe` on the thread of the first request (`Api.Prepare`), with a random port and key. A Windows "job"
  ends it with the game, even after a crash. Its log is `BepInEx/llama-server.log`.
- `HuggingFace.cs` and `Download.cs` fetch models for it, from huggingface.co only. An unfinished file is called `NAME.gguf.HASH.part`, and
  `NAME.gguf.link` next to it remembers the link, so that the window can offer to continue. The first part of a split model comes last, because it
  stands for the whole model. The tests use `FakeServer`; in the game, `HubLink.Site` can be pointed to a local one.
- Wine 11 and Proton 11 have a bug that makes llama.cpp's Vulkan part crash. `unpack_llama` in `tools/common.sh` changes 35 bytes to avoid it, and
  explains how. A new llama.cpp version needs new numbers there, and a test under Proton 11 **and** 10. It would be better to have it fixed in Wine
  (`device_find_queue` compares the padding of a struct) or llama.cpp.
- To test it by hand, start it from inside a running copy of the game. As the first program in a Wine session it hangs under Proton 11.
- Tested for real: Ollama 0.40, its `/v1`, and llama.cpp's `llama-server` 1.2. The rest is only known from documentation.

## The stream chat

- A stream is a list, `LiveScenario.playing`. The game plays item 0 and removes it afterwards, so whether item 0 is running or still to come
  has to be found out (`CurrentIsRunning`). "Skip" puts a new list in its place.
- `StreamChat.cs` only changes the text of plain comments in that list, and adds Ame's answers. Items with `StatusType.Stress` (hateful,
  -1 Stress when deleted), with `henji` (she can read them out) and everything else must stay: that is the balance of the game.
- A stream may only wait for the player: while they type, for the answer to their comment at the very end, and until it can be read. `isPause` does that. It must
  be released in every case, or the game is stuck.
- The window has 160 places for comments and fails after that; see `HasRoom`.
- `StreamTalk.FreeStream` says which streams are changed at all. Asked for hateful comments, a 3B model wrote slurs, so it isn't asked.
- The note in JINE is an `eventSeparator` with text, a thing the game has itself. Its first line (`Mark`) is in saved games and must not change.

## Releasing

Both parts of the action have worked on GitHub, first for v0.1.0. GitHub's compiler makes a slightly different `LlmJine.dll`, so try the zip
from the draft in a clean copy of the game, not only your own.

Once, before the first release, and again whenever `tools/corlib.sha256` changes: GitHub can't make the .NET libraries, because that takes the
game and a Unity editor. So they are uploaded by hand as a release of their own, called `libraries-1`.

1. `./build.sh && ./pack.sh libraries`, and commit `tools/corlib.sha256`
2. `gh release create libraries-1 build/release/corlib.zip --prerelease --title ".NET libraries for the build"`

These files come from a Unity editor. Their source is public and under the MIT licence, and Unity's own notices say the same of its copy. But its
terms also restrict passing on parts of the editor, so whoever publishes them should decide that knowingly. The clean alternative is to build
the profile `unityjit-win32` from github.com/Unity-Technologies/mono, branch `unity-2022.3-mbe`; nobody has tried that yet.

For each release:

1. Set the version in `src/Plugin.cs`, run `./build.sh test`, and try the zip from `./pack.sh` in a clean copy of the game.
2. Commit, then `git tag v0.1.0` and push the tag. The action makes a draft with the zip.
3. Look at the draft and publish it.

## Ideas for later

- Viewers who know what has happened lately, and comments written by the model for Ame to read out.
- On Proton, `winhttp.dll` needs the launch option, and so does `version.dll`. `hid.dll` wouldn't, because Wine prefers a native one, but Doorstop
  would first have to pass on its functions.
