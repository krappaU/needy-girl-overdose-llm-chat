# LLM JINE

![The JINE messenger in the game. The player asks where their first date was, and Ame answers: our first date was in akihabara](docs/chat.png)

A mod for NEEDY GIRL OVERDOSE that lets you talk to Ame. Type anything you like into the JINE messenger, and a language
model answers as her: on your own computer, with the server that comes with the mod or with [Ollama](https://ollama.com), or on any other server you choose. She knows the day and the time, how many
followers she has, what the two of you did in the last few days, and how she feels right now. She remembers what you talked
about, and what you say has an effect on her. During her streams, the model writes the viewers' comments, and she answers yours
on air. It works in all of the game's languages.

## Install

You need the game from Steam and a language model, which is one large file. The mod can run it by itself, so there is nothing else to
install. If you already use Ollama or [another server](#the-model), the mod works with that too.

1. Download `LLM-JINE-….zip` from the [releases page](https://github.com/krappaU/needy-girl-overdose-llm-chat/releases).
2. In Steam, right-click the game and choose *Manage > Browse local files*. A folder with `Windose.exe` opens. Unpack the
   whole zip into it, so that `winhttp.dll` is next to `Windose.exe`.
3. **Only on Linux and Steam Deck:** right-click the game, choose *Properties > General* and set the launch options to

   ```
   WINEDLLOVERRIDES="winhttp=n,b" %command%
   ```
4. Get a model, in one of two ways:
   - **With the built-in server:** nothing to do yet. The mod downloads the model in step 5. A good start is
     [bella-bartender-3b](https://huggingface.co/mradermacher/bella-bartender-3b-GGUF) (2 GB), so copy this link:
     `https://huggingface.co/mradermacher/bella-bartender-3b-GGUF`
   - **With Ollama:** install [Ollama](https://ollama.com/download) and type this into a terminal, on Windows into *PowerShell* (6.6 GB;
     `gemma4:e2b` is smaller, 4.6 GB):

     ```bash
     ollama pull gemma4:e4b
     ```

   See [below](#which-one) for which models make a better Ame.
5. Start the game and click on the speech bubble next to the gear on the title screen. For the built-in server, choose `built-in` from the list
   at *Address*, paste the link into *Model* and press *OK*. Otherwise, just choose the model.

The mod was made and tested on Linux with Proton. It should run on Windows too, because it is the Windows version of the game
in both cases, but nobody has tried it there yet, nor on a Steam Deck. Please report how it goes.

To update, unpack the new zip over the old files. Your settings stay. To remove the mod, delete `winhttp.dll`,
`doorstop_config.ini`, `LLM-JINE-README.txt` and the folder `BepInEx`. The game's own files are never changed, and your saves
also load without the mod. The folder `BepInEx` also contains your models, so move them somewhere else first if you want to keep them.

### What is BepInEx, and do I have to install it?

The game has no support for mods. [BepInEx](https://github.com/BepInEx/BepInEx) is a widely used loader that adds it to Unity
games. **It is already in the zip**, so don't install it separately. The usual download of BepInEx doesn't work with this game
anyway: the game's .NET libraries lack everything the game doesn't use itself, and BepInEx can't run on those. The zip has the
complete libraries in `BepInEx/corlib` and a setting that points to them.

If you already have other mods with BepInEx for this game, copy only `BepInEx/plugins/LlmJine.dll` from the zip. Then the mod
has to run on the libraries of your BepInEx pack. That is untested; if it fails, make a backup and unpack the whole zip.

### Why the launch option on Linux?

BepInEx gets into the game by way of `winhttp.dll`. Windows has a library with this name, and the game loads it when it starts.
Windows looks in the game's folder first, so it finds the one from the zip, which starts BepInEx and passes everything else on to
the real one. Wine and Proton have a `winhttp` of their own and prefer that. The launch option tells them to take the one
from the folder (`n`, native) first, and their own (`b`, built-in) if there is none. So Windows doesn't need it.

### If the mod doesn't appear

- There should be a file `BepInEx/LogOutput.log` after the start. If it is missing, the mod hasn't been loaded. On Linux, check the
  launch option. On Windows, check whether `winhttp.dll` is still there: virus scanners sometimes report loaders like this one,
  because malware uses the same way in. It is the unchanged file from the BepInEx project, so you can compare it with theirs.
- A file `preloader_….log` in the game's folder says why BepInEx couldn't start.
- Other problems are explained in the chat itself or in `BepInEx/LogOutput.log`.

## The model

The mod finds out by itself what kind of server is behind the address in the settings.

| Server | Address | Good to know |
|---|---|---|
| Built-in | `built-in` | Nothing to install. It starts and ends with the game. Its models are the `.gguf` files in `BepInEx/models`. |
| [Ollama](https://ollama.com) | `http://127.0.0.1:11434` | Good if you use models for other things too. The mod can set the context size and leaves room for the game on the graphics card. |
| [LM Studio](https://lmstudio.ai) | `http://127.0.0.1:1234` | Easy to use, with a window. Start its server and set the context length there. |
| [KoboldCpp](https://github.com/LostRuins/koboldcpp) | `http://127.0.0.1:5001` | A single file, nothing to install. Set the context size when you start it. |
| llama.cpp (`llama-server`) | the one it shows | Choose the context with `-c`. |
| [OpenRouter](https://openrouter.ai) and other services | `https://openrouter.ai/api/v1` | Runs large models without a graphics card, but needs an API key, and your chat leaves your computer. |

Everything else that works like OpenAI's API (`/v1/chat/completions`) should be fine too. Tested so far: the built-in one, Ollama and `llama-server`.
Only with the built-in server and Ollama can the mod limit the graphics memory. With another server on the same computer, leave about 5 GB of the
card free yourself. The API key is stored as plain text in `BepInEx/config/ngo.llm.jine.cfg`, so don't show that file to anybody.
Each message takes two requests: one for the reply, and a short one for [what it does to her](#what-it-does-to-her).

### The built-in server

It is `llama-server` from [llama.cpp](https://github.com/ggml-org/llama.cpp), a program of its own next to the game. The mod starts it with your
first message, and it ends when the game does. Only your own computer can reach it.

To get a model, find one on [Hugging Face](https://huggingface.co/models?library=gguf) that has `.gguf` files, and paste its link into *Model*:

- The mod suggests the file with `Q4_K_M` in its name, which is the usual compromise between size and quality. The arrow shows the others. A model
  that is larger than the memory of your graphics card will be slow.
- *Download* starts it and shows how far it is; *OK* starts it too, and closes the window. You can play in the meantime. If you quit the game
  before it is done, open the chat settings later and press *Continue*. Unfinished downloads are also in the list of models.
- The mod checks that the file has arrived undamaged. It only downloads from huggingface.co, and only when you press *Download* or *OK*.
- Models that need a Hugging Face account don't work this way. Download those in your browser and put the `.gguf` file into `BepInEx/models`. That
  works for any other model file too. To get rid of a model, delete its file there.

Good to know:

- It runs on graphics cards from AMD, Nvidia and Intel, through Vulkan. If that fails, the mod tries it once more on the processor, which is slower.
- On Windows, it needs Microsoft's [Visual C++ Redistributable (x64)](https://aka.ms/vs/17/release/vc_redist.x64.exe). Many games install it, so you
  probably have it. If not, Ame's chat tells you.
- If a model doesn't work, `BepInEx/llama-server.log` says why.
- Tested with Proton 11 Experimental. Like the rest of the mod, it is untested on Windows itself.

### Which one?

- **Large models made for roleplay** (20B and up) make the best Ame.
- **About 9B** is a good middle. These judge your messages almost as well as the large ones.
- **About 3B** can be surprisingly good if it was made for roleplay. [bella-bartender-3b](https://huggingface.co/mradermacher/bella-bartender-3b-GGUF) stays in character,
  answers almost at once and leaves the graphics card nearly free (2.7 GB). But small models mix up facts, misjudge a message now
  and then, and are weak in other languages than English.

The first answer takes longer because the model has to be loaded. If that happens again after every break, keep it in memory
for longer. If the model hasn't begun to answer after 120 seconds, the mod gives up; a slow computer may need a higher `TimeoutSeconds` in
`ngo.llm.jine.cfg`.

### Context size

The context is what the model can read at once. The game's own JINE messages are few, only about 4,300 tokens in 29 days. What
fills it is your own chatting. On day 29, this many of the 28 days before are still there word for word (calculated for
English, with 3 messages per answer). The notes keep the rest.

| Your messages per day | 4096 | 8192 | 16384 | 32768 |
|---|---|---|---|---|
| none | 12 | 27 | 28 | 28 |
| 10 | 0 | 2 | 8 | 23 |
| 30 | 0 | 0 | 1 | 6 |
| 60 | 0 | 0 | 0 | 1 |

Older days live on as [notes](#what-she-remembers). A day with a lot of chat needs several of them. So together with the notes, she
remembers about this many days:

| Your messages per day | 4096 | 8192 | 16384 | 32768 |
|---|---|---|---|---|
| 10 | 6 | 18 | all | all |
| 30 | 3 | 9 | 21 | all |
| 60 | 2 | 5 | 12 | 25 |

- **8192** is recommended if you write about 10 messages a day.
- **16384** if you write 30 or more and the model still fits.
- **32768** for very long chats, and with a small model that has room for it anyway.
- **4096** only if nothing else fits: late in the game, she forgets most of what was.

A full context also makes the first reply of a day slower. With 8192 and a small model on a graphics card it is less than a second.

### Graphics memory

The game crashes when the graphics card runs out of memory, and then everything since the start of the day is lost. Ollama
doesn't always notice that it has to share the card with a game. So the mod helps:

- Ollama can't be told how much memory to use. What it does take is the number of the model's layers that go to the card, called
  `num_gpu`. The rest runs on the processor, which is slower.
- The mod asks Ollama for the size of the model and works out what each layer and the context need. It keeps 5 GB of the card
  free for the game and the desktop (30 % on a card with less than 16 GB), and another 1 GB for Ollama itself.
- If the whole model fits into the rest, the mod doesn't interfere. Otherwise it sends the number of layers that do fit, and writes
  that to `BepInEx/LogOutput.log`.

The built-in server looks at how much of the card is free when it starts, and leaves up to 3 GB of that alone.

To choose the number yourself, write `Options = num_gpu=20` into `ngo.llm.jine.cfg`. The mod only does all this if the address is
`127.0.0.1` or `localhost`, because another computer has its own graphics card.

## Chatting

- A text box takes the place of the stickers from day 2 on, after the game has introduced them. The small button in the
  corner switches between the two.
- Enter sends the message, Shift+Enter starts a new line.
- The text box is only there while nothing else is going on. It disappears during streams, actions, events and endings. Streams have a [box of their own](#the-stream-chat).
- If you close JINE while Ame is typing, her answer waits until you open it again. If time passes before she has answered,
  she won't come back to it.
- Chatting takes no time in the game.

### What it does to her

After each reply, the model says what kind of message yours was: warm, playful, cold, cruel and so on. Each kind has an effect
on Ame, on the same scale as the answers you can choose in the original game. All the chatting of one day changes her Stress
by 2 points at most and her Affection by 1, no matter how much you write. Darkness and followers stay as they are, because no
answer in JINE changes them in the original either.

The chat alone never causes a breakdown, a scene of the story or an early ending, because it stops just before their limits.
But the ending on the last day depends on her Affection too, so what you write can play a part in that. You can switch all of
this off in the settings, which also saves a slow computer some work.

### What she remembers

The conversation is a part of your saved game. So Ame always remembers exactly what belongs to the save you have loaded, in
every slot, also after a restart. If you go back to an earlier day, she knows nothing of the days after it.

She also knows the scripted part of the story, as far as it happens in JINE: the game's own messages, the answers you chose and
your stickers. Of streams, posts and dates she only knows that they happened, and what they were about. She doesn't know what is
said in them, and she is told not to make it up.

A model can only read so much at once; the setting *Context Size* says how much. So when a day is over, the model writes down
what Ame should still know weeks later, such as promises, plans, and what she has learned about you. She keeps these notes
when the old messages don't fit any more. How many of them she can keep depends on the context size too.

The game only saves at the start of a day. If you quit in the middle of one, the chat of that day is lost, like everything
else you did on it.

## The stream chat

While she is live, the viewers react to what she says, so no two streams have the same comments. And the box under the chat is
real: write a comment, and she answers on air. Other viewers join in, and she still knows about it in JINE afterwards, where a
note is left. The stream waits while you type, and until you have had time to read her answer.

What counts in the game stays as it was:

- Her script, the followers and Stress from a stream, and the comments that she reads out are the game's own.
- So are the hateful comments that lower her Stress when you delete them. There are as many as before. The model doesn't write any,
  because small ones go too far.
- Your comments are judged like your JINE messages, and both together have the one limit per day described
  [above](#what-it-does-to-her).

The stream never waits for the viewers. If the model is too slow or the server is gone, you see the original comments. Streams that belong to
the story, the celebrations, the last one of each kind, and those about sex, pills or death stay entirely as they are; there is no
box then. If you write right before the end, the stream waits for her answer, but not longer than 30 seconds. You can switch all of this off in the settings.

## Settings

The settings are in the start menu, and behind the speech bubble on the title screen: the server's address and API key, the model,
the context size, how long the model stays in memory, whether it may think before it answers, whether chatting changes Ame's
stats, and whether the model writes in the stream chat. They apply to your next message or stream.

There is more in the folder `BepInEx/config`:

- `ngo.llm.jine.cfg` has the same settings and a few more, such as the length of the replies, each with an explanation.
- `ngo.llm.jine.prompt.txt` tells the model who Ame is and how she texts. The words in braces, such as `{mood}`, are
  filled in from the game. If you change the file, it stays as it is when you update the mod. Delete it to get the original text
  back. `ngo.llm.jine.prompt.original.txt` is only
  there for comparison.
- `ngo.llm.jine.memories.txt` has the notes about earlier days. If you delete it, the model writes them again.

## Good to know

- Your messages only go to the address in the settings. If that is a service on the internet, it gets the whole conversation, with
  its own rules on what happens to it. The conversation becomes part of the game's saves, and the
  game also writes every message to its log file, `Player.log`.
- If you paste a link to a model, the mod asks huggingface.co about it. Nothing about you or the game is sent along.
- The model is told to avoid spoilers, sexual content and anything about self-harm or drugs, and to point you to real help
  if you seem to be in danger. That is an instruction, not a guarantee.
- The mod also fixes a small bug: after loading a save, the game shows the old JINE messages in the wrong order.
- There is no free chat on the late story route on which JINE has no text box.

## Build it yourself

You need the game, a Unity editor (any recent version, installed through Unity Hub; the build uses its compiler and its .NET
libraries) and
[BepInEx_win_x64_5.4.23.6.zip](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip) in the
folder `third_party/`. For the built-in server, put
[llama-b13368-bin-win-vulkan-x64.zip](https://github.com/ggml-org/llama.cpp/releases/download/b13368/llama-b13368-bin-win-vulkan-x64.zip) there as well.
The scripts are made for Linux.

```bash
./build.sh
```

```bash
./install.sh
```

If a script can't find the game or the editor, tell it the folder, for example `GAME=/path/to/game ./install.sh`, or
`UNITY=/path/to/Editor ./build.sh`. `./uninstall.sh` removes everything again, including the mod's settings, but not your models. `./build.sh test` also
runs the tests. They cover the parts that work without the running game.

`build.sh` takes the complete .NET libraries from your Unity editor and adapts them to the game. `./pack.sh` makes the zip for
players. The action in `.github/workflows/build.yml` compiles the mod on GitHub without the game and without Unity. For that,
`lib/` has the names and signatures of what the mod uses, without any code. More about all this is in [AGENTS.md](AGENTS.md).

| File | Purpose |
|---|---|
| `src/Plugin.cs`, `src/ModSettings.cs` | The start and the settings |
| `src/Patches.cs` | Every place where the mod hooks into the game |
| `src/Game.cs` | What the mod reads from the game, above all whether chatting is possible right now |
| `src/JineChat.cs` | The course of the conversation |
| `src/ChatPanel.cs` | The text box and its button |
| `src/StreamChat.cs`, `src/StreamTalk.cs` | The chat during streams, and what the model is told for it |
| `src/Persona.cs` | The prompt, Ame's moods, and how she texts in each language |
| `src/ReplyReader.cs` | Turns the model's output into chat messages and comments |
| `src/Afterthoughts.cs`, `src/Feelings.cs` | What the model does after a reply, and how the chat changes Ame's stats |
| `src/ChatLog.cs`, `src/Memories.cs` | How much of the chat the model reads, and the notes about earlier days |
| `src/Diary.cs` | On which day the two of them did what |
| `src/SettingsWindow.cs`, `src/SettingsView.cs`, `src/SettingsText.cs` | The settings window and its texts |
| `src/Widgets.cs`, `src/DropDownList.cs` | Buttons, boxes and lists that look like the game's own |
| `src/Server.cs`, `src/ModelInfo.cs` | Finds out what kind of server there is and what it knows about the model |
| `src/Api.cs`, `src/OpenAiApi.cs` | The languages of the servers: Ollama's own, and OpenAI's with all its dialects |
| `src/BuiltInServer.cs` | Starts and ends the built-in server, and finds its models |
| `src/HuggingFace.cs`, `src/Download.cs` | Reads links to models, and downloads them for the built-in server |
| `src/ServerCall.cs`, `src/Json.cs` | One request on its own thread |
| `src/GraphicsMemory.cs` | Leaves room for the game on the graphics card |
| `tools/MakeLibraries.cs` | Adapts the .NET libraries to the game |
| `tools/MakeReferences.cs` | Makes `lib/` |

## Licence

The mod is under the [MIT licence](LICENSE). Three things are not covered by it:

- What the zip contains besides the mod. These projects have their own licences, see [licenses/THIRD-PARTY.txt](licenses/THIRD-PARTY.txt).
- `lib/`, which has names and signatures from the game, Unity and other libraries. They belong to their authors.
- The screenshot. The art in it belongs to the makers of the game.

This is a fan project. It has nothing to do with the makers of NEEDY GIRL OVERDOSE, and contains no files of the game.
