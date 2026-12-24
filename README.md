# Ollama JINE

A mod for NEEDY GIRL OVERDOSE that lets you talk to Ame. Type anything you like into the JINE messenger, and a language
model on your own computer answers as her, through [Ollama](https://ollama.com). She knows the day and the time, how many
followers she has, what the two of you did in the last few days, and how she feels right now. She remembers what you talked
about, and what you say has an effect on her. It works in all of the game's languages.

## Install

You need:

- the game from Steam (tested on Linux with Proton)
- Ollama with at least one chat model
- a Unity editor, any recent version, installed through Unity Hub. The build uses its compiler and its .NET libraries.
- [BepInEx_win_x64_5.4.23.6.zip](https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip)
  in the folder `third_party/`

Then build and install the mod:

```bash
./build.sh
```

```bash
./install.sh
```

If a script can't find the game or the editor, tell it the folder, for example `GAME=/path/to/game ./install.sh`, or
`UNITY=/path/to/Editor ./build.sh`.

On Linux, also open the game's properties in Steam and set the launch options to:

```
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

Start the game and click on the speech bubble next to the gear on the title screen. There you choose the model.

`install.sh` only adds files to the game's folder: `winhttp.dll`, `doorstop_config.ini` and the folder `BepInEx`.
`./uninstall.sh` removes them again, including the mod's settings. Your saved games stay as they are, and they also load
without the mod.

## Chatting

- A text box takes the place of the stickers from day 2 on, after the game has introduced them. The small button in the
  corner switches between the two.
- Enter sends the message, Shift+Enter starts a new line.
- The text box is only there while nothing else is going on. It disappears during streams, actions, events and endings.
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

A model can only read so much at once; the setting *Context Size* says how much. So when a day is over, the model writes down
what Ame should still know weeks later, such as promises, plans, and what she has learned about you. She keeps these notes
when the old messages don't fit any more. How many of them she can keep depends on the context size too.

The game only saves at the start of a day. If you quit in the middle of one, the chat of that day is lost, like everything
else you did on it.

## Settings

The settings are in the start menu, and behind the speech bubble on the title screen: Ollama's address, the model, the
context size, how long the model stays in memory, whether it may think before it answers, and whether chatting changes Ame's
stats. They apply to your next message.

There is more in the folder `BepInEx/config`:

- `ngo.ollama.jine.cfg` has the same settings and a few more, such as the length of the replies, each with an explanation.
- `ngo.ollama.jine.prompt.txt` tells the model who Ame is and how she texts. The words in braces, such as `{mood}`, are
  filled in from the game. Delete the file to get the original text back. `ngo.ollama.jine.prompt.original.txt` is only
  there for comparison.
- `ngo.ollama.jine.memories.txt` has the notes about earlier days. If you delete it, the model writes them again.

**Which model?** Large models made for roleplay (20B and up) make the best Ame. Good ones with about 9B are fine too.
Smaller ones lose the thread. The first answer takes longer because Ollama has to load the model. If it does that again
after every break, keep it in memory for longer. If an answer takes more than 120 seconds, the mod gives up; a slow computer
may need a higher `TimeoutSeconds` in `ngo.ollama.jine.cfg`.

**Graphics memory.** The game crashes when the graphics card runs out of memory, and then everything since the start of the
day is lost. Ollama doesn't always notice that it has to share the card with a game. So the mod keeps about 30 % of the card
free, or 5 GB on a large one: if a model with its context needs more than the rest, only some of its layers go to the card.
The others run on the processor, which makes the replies slower. To choose the number of layers yourself, write
`Options = num_gpu=20` into `ngo.ollama.jine.cfg`. The mod only does this if the address is `127.0.0.1` or `localhost`,
because another computer has its own graphics card.

## Good to know

- Your messages only go to the Ollama address in the settings. The conversation becomes part of the game's saves, and the
  game also writes every message to its log file, `Player.log`.
- The model is told to avoid spoilers, sexual content and anything about self-harm or drugs, and to point you to real help
  if you seem to be in danger. That is an instruction, not a guarantee.
- The mod also fixes a small bug: after loading a save, the game shows the old JINE messages in the wrong order.
- If something goes wrong, the reason appears in the chat or in `BepInEx/LogOutput.log`. If that file doesn't exist, the mod
  hasn't been loaded: check the launch options, and look for a file `preloader_….log` in the game's folder.
- There is no free chat on the late story route on which JINE has no text box.

## How it works

[BepInEx](https://github.com/BepInEx/BepInEx) loads the mod into the game. The game comes with .NET libraries that lack
everything it doesn't use itself, and BepInEx can't run on those. So `build.sh` takes the complete libraries from your Unity
editor and adapts them to the game, and `install.sh` puts them into `BepInEx/corlib`. The game's own files don't change.
Neither Unity's nor the game's files may be shared, so keep the `build` folder to yourself.

| File | Purpose |
|---|---|
| `src/Plugin.cs`, `src/ModSettings.cs` | The start and the settings |
| `src/Patches.cs` | Every place where the mod hooks into the game |
| `src/Game.cs` | What the mod reads from the game, above all whether chatting is possible right now |
| `src/JineChat.cs` | The course of the conversation |
| `src/ChatPanel.cs` | The text box and its button |
| `src/Persona.cs` | The prompt, Ame's moods, and how she texts in each language |
| `src/ReplyReader.cs` | Turns the model's output into chat messages |
| `src/Afterthoughts.cs`, `src/Feelings.cs` | What the model does after a reply, and how the chat changes Ame's stats |
| `src/ChatLog.cs`, `src/Memories.cs` | How much of the chat the model reads, and the notes about earlier days |
| `src/Diary.cs` | On which day the two of them did what |
| `src/SettingsWindow.cs`, `src/SettingsView.cs`, `src/SettingsText.cs` | The settings window and its texts |
| `src/Widgets.cs`, `src/DropDownList.cs` | Buttons, boxes and lists that look like the game's own |
| `src/OllamaCall.cs`, `src/ModelInfo.cs`, `src/Json.cs` | The connection to Ollama |
| `src/GraphicsMemory.cs` | Leaves room for the game on the graphics card |
| `tools/MakeLibraries.cs` | Adapts the .NET libraries to the game |

`./build.sh test` also runs the tests. They cover the parts that work without the running game.
