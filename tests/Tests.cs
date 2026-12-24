// Tests for the parts of the mod that work without the game running. Run them with: ./build.sh test
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using ngov3;

namespace OllamaJine
{
    internal static class Tests
    {
        private static int _passed, _failed;

        private static int Main(string[] args)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            // Only needed for the game's LanguageType enum.
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string file = Path.Combine(args[0], new AssemblyName(e.Name).Name + ".dll");
                return File.Exists(file) ? Assembly.LoadFrom(file) : null;
            };
            Run();
            Console.WriteLine(_failed == 0 ? "All " + _passed + " tests passed" : _failed + " of " + (_passed + _failed) + " tests FAILED");
            return _failed == 0 ? 0 : 1;
        }

        private static void Run()
        {
            Replies();
            JsonText();
            RequestBody();
            KeepAlive();
            Diaries();
            Prompts();
            Log();
            Remembering();
            Models();
            Stats();
        }

        // ---- ReplyReader ----

        private static void Replies()
        {
            Action<string, string> saved = (typed, want) => Check("what can be saved of " + Json.Quote(typed), ReplyReader.WhatCanBeSaved(typed) == want, ReplyReader.WhatCanBeSaved(typed));
            saved("  hey\nyou ", "hey\nyou");
            saved("a\uffffb\u0007c\rd\te", "abcd e");
            saved("\ud83d\udc96 \ud83d", "\ud83d\udc96");
            saved("\udc96x\ud83d\ud83d\udc96", "x\ud83d\udc96");
            saved(" \uffff ", "");

            const LanguageType EN = LanguageType.EN, JP = LanguageType.JP;

            Reply(EN, "Ame: I'm so tired today.", "im so tired today");
            Reply(EN, "**Ame:** *yawns* \nDon't leave me on read!!", "dont leave me on read!!");
            Reply(EN, "*hugs you tightly*\nyou're late...\nWHERE WERE YOU", "youre late...", "WHERE WERE YOU");
            Reply(EN, "*sighs* whatever", "whatever");
            Reply(EN, "i love you *hugs you*", "i love you");
            Reply(EN, "that was *amazing*", "that was amazing");
            Reply(EN, "ok? *blushes*", "ok?");
            Reply(EN, "no way... *giggles* stop it", "no way... stop it");
            Reply(EN, "\"Hi p-chan!\"", "hi p-chan!");
            Reply(EN, "- one\n- two\n- three\n- four", "one", "two", "three");
            Reply(EN, "1. OMG yes\n2) no way", "OMG yes", "no way");
            Reply(EN, "i love you <3 <color=red>so much</color>", "i love you <3 so much");
            Reply(EN, "ok\\nfine", "ok", "fine");
            Reply(EN, "that is **so** cute \U0001F97A\uFE0F", "that is so cute");
            Reply(EN, "love you ♥", "love you ♥");
            Reply(EN, "same\nsame\nSame.", "same");
            Reply(EN, "Me: :) \nme:) lol", ":)", "me:) lol");
            Reply(EN, "wait...", "wait...");
            Reply(EN, "I AM SO MAD at you", "I AM SO MAD at you");
            Reply(EN, "P-CHAN!! OMG I love you", "P-CHAN!! OMG i love you");
            Reply(EN, "WELL SO AM I", "WELL SO AM I");
            Reply(EN, "I", "i");
            Reply(EN, "ok\r\nfine\r\n", "ok", "fine");
            Reply(EN, "   \n\n");
            Reply(EN, "");
            Reply(EN, "\U0001F62D\U0001F62D");
            Reply(JP, "あめ：「おそい！」", "おそい！");
            Reply(JP, "ピ、さみしい。", "ピ、さみしい");
            Reply(LanguageType.RU, "Привет, гем))", "привет, гем))");
            Reply(LanguageType.FR, "J'ai faim.", "j'ai faim");
            Reply(LanguageType.GE, "Ich hab dich lieb.", "Ich hab dich lieb");

            // Emoticons are neither a speaker's name nor a shout
            Reply(EN, "you :)", "you :)");
            Reply(EN, "you :DD\nyou:P\np-chan :(", "you :DD", "you:P", "p-chan :(");
            Reply(EN, "me :(\nMe :3", "me :(", "me :3");
            Reply(EN, "you: hi");
            Reply(EN, "you:hi");
            Reply(LanguageType.KO, "P：）", "P：）");
            Reply(EN, "Omg T_T I missed you xD :'D", "omg T_T i missed you xD :'D");
            Reply(EN, "I...I like you", "i...i like you");
            Reply(EN, "(T_T)\n(>_<)", "(T_T)", "(>_<)");
            Reply(JP, "(´・ω・`)\nえへへ(*´ω`*)\n(*ω*)", "(´・ω・`)", "えへへ(*´ω`*)", "(*ω*)");
            Reply(JP, "T__T\n*_*\n（笑）", "T__T", "*_*", "（笑）");
            Reply(EN, "(laughs)\n(sticks out tongue)\n[sighs]");

            // Markdown goes, censored words stay
            Reply(EN, "what the f*ck is this sh*t", "what the f*ck is this sh*t");
            Reply(EN, "f*** you, you **** idiot", "f*** you, you **** idiot");
            Reply(EN, "come here*hugs you*", "come here");
            Reply(EN, "**so** `cute` and __soft__", "so cute and soft");
            Reply(EN, "**first line\nsecond line**", "first line", "second line");
            Reply(JP, "それ**だいじ**だよ", "それだいじだよ");
            Reply(EN, "```\nhi\n```", "hi");
            Reply(LanguageType.GE, "24. Dezember ist Heiligabend", "24. Dezember ist Heiligabend");
            Reply(LanguageType.IT, "ciao<br>come va<BR/>bene", "ciao", "come va", "bene");

            // Typographic marks are too wide in the game's font, except in the languages that are written that way
            Reply(EN, "don’t “go”… wait – no", "dont \"go\"... wait - no");
            Reply(LanguageType.FR, "j’ai faim…", "j'ai faim...");
            Reply(JP, "えっ…“ピ”？", "えっ…“ピ”？");
            Reply(EN, "a\uFEFFb\uFFFFc\u2060d", "abcd");
            Reply(EN, "one\u2028two", "one", "two");

            // Reasoning that a model writes into the reply itself
            Reply(EN, "<think>The user says hi.\nI should reply.</think>\n\nhi", "hi");
            Reply(EN, "<think>short</think>hi", "hi");
            Reply(EN, "<think>never closed\nblah");
            Reply(EN, "ok bye <|im_end|>\nmore", "ok bye");
            Reply(EN, "one\ntwo<turn|>three\nfour", "one", "two");
            Reply(EN, "<|channel|>analysis<|message|>hm");
            Reply(EN, "love you <3 |> <|", "love you <3 |> <|");
            Reply(EN, "you forgot me again </3 im so mad >:(", "you forgot me again </3 im so mad >:(");
            foreach (var answer in new Dictionary<string, string> { { " They plan a trip. ", "They plan a trip." }, { "<think>\nOkay.\n</think>\n\nThey\nplan.", "They\nplan." },
                { "Okay, a chat.\n</think>They plan.", "They plan." }, { "<think>Okay, this is a long", "" }, { "They plan.<|end|><|start|>assistant", "They plan." } })
                Check("without thoughts: " + answer.Key, ReplyReader.WithoutThoughts(answer.Key) == answer.Value, ReplyReader.WithoutThoughts(answer.Key));

            // The model carries on with the player's lines
            Reply(EN, "hey\np-chan: hi ame\nAme: hehe", "hey");
            Reply(EN, "hey\nUser: hi\nhehe", "hey");
            Reply(EN, "p-chan where are you", "p-chan where are you");
            Reply(JP, "ねむい\nピ：おやすみ", "ねむい");

            // Long output
            string paragraph = string.Join(" ", Enumerable.Repeat("I waited for you all day and you never even answered me.", 3).Select((s, i) => s.Replace("day", "day" + i)).ToArray());
            List<string> bubbles = Read(EN, 3, paragraph, 7);
            Check("a long paragraph is split at sentences", bubbles.Count == 2 && bubbles.All(b => b.Length <= 130 && b.EndsWith("answered me")), string.Join(" | ", bubbles.ToArray()));
            bubbles = Read(JP, 3, new string(Enumerable.Range(0, 300).Select(i => (char)('ぁ' + i % 83)).ToArray()), 7);
            Check("a line without spaces is split too", bubbles.Count == 3 && bubbles.All(b => b.Length == 48), string.Join(" | ", bubbles.ToArray()));
            string wall = new string(Enumerable.Range(0, 1500).Select(i => (char)('一' + i)).ToArray());
            Check("nothing gets lost where a line is cut", string.Concat(Read(JP, 100, wall, 7)) == wall, "");
            Check("one bubble at most if so configured", Read(EN, 1, "a\nb\nc", 1).SequenceEqual(new[] { "a" }), "");

            var endless = new ReplyReader(EN, 3);
            int fed = 0;
            while (!endless.Full && fed < 100000) endless.Feed("word" + fed++ + " ");
            Check("a model that never stops is cut off", fed < 200, fed + " words");
            foreach (string line in new[] { "haha\n", "😭😭😭\n", "*sighs* *looks at you*\n", "\n", "a\nb\n" })
            {
                var stuck = new ReplyReader(EN, 3);
                for (fed = 0; !stuck.Full && fed < 1000; fed++) stuck.Feed(line);
                Check("a model that is stuck is cut off", fed < 15, line + fed + " times");
            }
            string gap = new string('\n', 9);
            Check("empty lines do no harm", Read(EN, 3, gap + "a" + gap + "b" + gap + "c", 7).SequenceEqual(new[] { "a", "b", "c" }), "");
            Check("long thoughts do no harm", Read(EN, 3, "<think>\n" + string.Concat(Enumerable.Repeat("hmm\n\n", 50)) + "</think>\n\na", 7).SequenceEqual(new[] { "a" }), "");

            // Bubbles must be ready while the model is still writing
            var reader = new ReplyReader(EN, 3);
            Check("nothing before the first line ends", reader.Feed("hey the").Count == 0 && reader.Bubbles.Count == 0, "");
            Check("first bubble as soon as its line ends", reader.Feed("re\nhow a").SequenceEqual(new[] { "hey there" }) && !reader.Full, "");
            Check("last bubble at the end", reader.Finish().SequenceEqual(new[] { "how a" }), "");
        }

        private static List<string> Read(LanguageType language, int max, string raw, int chunk)
        {
            var reader = new ReplyReader(language, max);
            var bubbles = new List<string>();
            for (int i = 0; i < raw.Length; i += chunk) bubbles.AddRange(reader.Feed(raw.Substring(i, Math.Min(chunk, raw.Length - i))));
            bubbles.AddRange(reader.Finish());
            return bubbles;
        }

        /// <summary>However the text is cut up on its way here, the bubbles have to be the same.</summary>
        private static void Reply(LanguageType language, string raw, params string[] expected)
        {
            foreach (int chunk in new[] { 1, 2, 3, 5, int.MaxValue / 2 })
            {
                List<string> got = Read(language, 3, raw, chunk);
                Check("reply " + raw.Replace("\n", "\\n") + " in pieces of " + chunk, got.SequenceEqual(expected), "[" + string.Join("] [", got.ToArray()) + "]");
            }
        }

        // ---- Json ----

        private static void JsonText()
        {
            foreach (string s in new[] { "", "plain", "quote \" back\\slash", "line\nbreak\ttab\r", "ピ♡", "\U0001F97A", "\u0001", "</script>" })
                Check("JSON text survives a round trip", (string)Json.Parse(Json.Quote(s)) == s, Json.Quote(s));

            object line = Json.Parse("{\"model\":\"x\",\"message\":{\"role\":\"assistant\",\"content\":\"hi \\u2661\"},\"done\":false,\"n\":-1.5e2,\"a\":[1,null,true]}");
            Check("nested value", (string)Json.Get(line, "message", "content") == "hi ♡", "");
            Check("boolean", Equals(Json.Get(line, "done"), false), "");
            Check("number", Equals(Json.Get(line, "n"), -150.0), "");
            Check("missing value is null", Json.Get(line, "message", "nope", "deeper") == null, "");
            foreach (string bad in new[] { "", "{", "{\"a\"}", "[1,]", "\"open", "tru", "{} x", "<html>", new string('[', 5000) })
            {
                bool rejected = false;
                try { Json.Parse(bad); } catch (FormatException) { rejected = true; }
                Check("broken JSON is rejected", rejected, bad.Substring(0, Math.Min(20, bad.Length)));
            }
        }

        private static void RequestBody()
        {
            var messages = new List<OllamaCall.Message> { new OllamaCall.Message("system", "be \"ame\"\n"), new OllamaCall.Message("user", "hi") };
            var options = new Dictionary<string, string> { { "num_ctx", "8192" }, { "temperature", "0.8" } };
            foreach (var want in new Dictionary<string, object> { { "off", false }, { "on", true }, { "low", "low" }, { "default", null } })
            {
                object body = Json.Parse(OllamaCall.BuildBody("m:1b", want.Key, "", messages, options));
                Check("thinking " + want.Key, Equals(Json.Get(body, "think"), want.Value), "" + Json.Get(body, "think"));
                Check("no keep_alive or format unless set", Json.Get(body, "keep_alive") == null && Json.Get(body, "format") == null, "");
                Check("options", Equals(Json.Get(body, "options", "num_ctx"), 8192.0) && Equals(Json.Get(body, "options", "temperature"), 0.8), "");
                var sent = (List<object>)Json.Get(body, "messages");
                Check("messages", sent.Count == 2 && (string)Json.Get(sent[0], "content") == "be \"ame\"\n" && (string)Json.Get(sent[1], "role") == "user", "");
            }
        }

        /// <summary>Ollama takes a number of seconds only as a number, and rejects it as text.</summary>
        private static void KeepAlive()
        {
            foreach (var want in new Dictionary<string, object> { { "-1", -1.0 }, { "0", 0.0 }, { "3600", 3600.0 }, { "30m", "30m" }, { "-1m", "-1m" }, { "1h30m", "1h30m" } })
                Check("keep_alive " + want.Key, Equals(Json.Get(Json.Parse(OllamaCall.BuildBody("m", "off", want.Key, new OllamaCall.Message[0], new Dictionary<string, string>())), "keep_alive"), want.Value), "");
        }

        // ---- ChatLog ----

        private static ChatLine Line(int day, int part, bool fromAme, string text, bool typed = true)
        {
            return new ChatLine { Day = day, Part = part, FromAme = fromAme, Typed = typed, Text = text, Source = text };
        }

        /// <summary>The given number of lines on each day, all with the same length.</summary>
        private static List<ChatLine> Chat(params int[] linesPerDay)
        {
            return linesPerDay.SelectMany((count, day) => Enumerable.Range(0, count).Select(i => Line(day + 2, i * 3 / count, i % 2 == 1, "message number " + i.ToString("000")))).ToList();
        }

        private static void Log()
        {
            int each = ChatLog.Tokens("message number 000");
            Action<string, List<ChatLine>, int, string> window = (name, lines, count, want) =>
            {
                List<ChatLine> latest = new ChatLog(lines).Latest(count * each);
                string got = latest.Count == 0 ? "none" : latest.Count + " from day " + latest[0].Day;
                Check(name, got == want, got);
            };
            window("everything fits", Chat(10, 10, 10), 30, "30 from day 2");
            window("one line too many: the first day goes", Chat(10, 10, 10), 29, "20 from day 3");
            window("only today fits", Chat(10, 20, 20), 25, "20 from day 4");
            window("a day that has just begun", Chat(10, 10, 2), 25, "22 from day 2");
            window("a day that has just begun after a long one", Chat(10, 40, 2), 35, "32 from day 3");
            window("the same day later", Chat(10, 40, 10), 35, "10 from day 4");
            window("today is too long", Chat(10, 70), 60, "30 from day 3");
            window("today is too long for a small context", Chat(10, 35), 28, "25 from day 3");
            window("no room at all", Chat(10, 70), 0, "20 from day 3");
            window("no room, short chat", Chat(3), -50, "3 from day 2");
            window("no chat yet", Chat(), 100, "none");
            Func<int, List<ChatLine>> longLines = count => Enumerable.Range(0, count).Select(i => Line(2, 0, false, new string('あ', 480))).ToList();
            window("long messages", longLines(25), 1000 / each, "2 from day 2");
            window("at least the last one", longLines(25), 0, "1 from day 2");

            var chapters = new ChatLog(Chat(10, 95, 40, 41)).Chapters;
            string text = string.Join(" ", chapters.Select(chapter => chapter.Day + ":" + chapter.Start + "+" + chapter.Lines.Count));
            Check("chapters", text == "2:0+10 3:10+40 3:50+40 3:90+15 4:105+40 5:145+40 5:185+1", text);

            // The model has to read a whole chapter to sum it up, also with the smallest context
            List<ChatLine> wordy = Enumerable.Range(0, 300).Select(i => Line(2, 0, i % 2 == 0, i + new string(i % 3 == 0 ? 'あ' : 'x', i * 37 % 490))).ToList();
            foreach (Chapter chapter in new ChatLog(wordy).Chapters)
            {
                List<OllamaCall.Message> question = Memories.Question(chapter, Tongue.Of(LanguageType.EN));
                int size = ChatLog.Tokens(question[0].Content) + chapter.Lines.Sum(line => ChatLog.Tokens(line.Text));
                Check("a chapter that can be summed up", size <= 2048 - 600 && question[1].Content.Split('\n').Length == chapter.Lines.Count
                    && question[1].Content.EndsWith(chapter.Lines.Last().Text), size + " tokens");
            }

            // The window must not move with every message, or Ollama would have to read everything again each time.
            var starts = new List<int>();
            for (int count = 1; count <= 400; count++)
            {
                List<ChatLine> chat = Chat(30, 30, 30, count);
                int start = chat.Count - new ChatLog(chat).Latest(200 * each).Count;
                if (starts.Count == 0 || starts[starts.Count - 1] != start) starts.Add(start);
            }
            Check("the window moves in steps", string.Join(" ", starts) == "0 30 60 90 130 170 210 250 290", string.Join(" ", starts));

            var talk = new List<ChatLine> { Line(1, 2, false, "hi"), Line(1, 2, false, "you there?"), Line(1, 2, true, "yes"), Line(2, 0, true, "morning"), Line(2, 0, false, "hey"), Line(2, 1, false, "back") };
            text = string.Join("|", ChatLog.Conversation(talk, "heeey").Select(m => m.Role[0] + ":" + m.Content.Replace("\n", "/")));
            Check("conversation", text == "u:(day 1, night)|a:heeey|u:hi/you there?|a:yes|u:(day 2, around noon)|a:morning|u:hey/(day 2, early evening)/back", text);
            text = string.Join("|", ChatLog.Conversation(talk.Skip(3).ToList(), "heeey").Select(m => m.Role[0] + ":" + m.Content.Replace("\n", "/")));
            Check("conversation that she starts", text == "u:(day 2, around noon)|a:morning|u:hey/(day 2, early evening)/back", text);
            Check("empty conversation", ChatLog.Conversation(new List<ChatLine>(), "heeey").Count == 0, "");

            Func<ChatLine, string> key = line => new ChatLog(new List<ChatLine> { Line(2, 0, true, "morning"), line }).Chapters[0].Key;
            string back = key(Line(2, 1, false, "back"));
            Check("key", back.Length == 16 && back == key(Line(2, 1, false, "back")), back);
            Check("key depends on the text", back != key(Line(2, 1, false, "Back")), "");
            Check("key depends on the speaker", back != key(Line(2, 1, true, "back")), "");
            Check("key doesn't depend on the language", back == key(new ChatLine { Day = 2, Part = 1, Text = "zurück", Source = "back" }), "");
            Check("key depends on the day", new ChatLog(Chat(5)).Chapters[0].Key != new ChatLog(Chat(0, 5)).Chapters[0].Key, "");
            Check("key survives half an emoji", key(Line(2, 0, false, "a\ud83d")) == key(Line(2, 0, false, "a\ufffd")), "");
            Check("key tells emoji apart", key(Line(2, 0, false, "\u2764")) != key(Line(2, 0, false, "\u2605")) && key(Line(2, 0, false, "\ud83d\udc96")) != key(Line(2, 0, false, "\ud83d\udc80")), "");
        }

        // ---- Memories ----

        private static void Remembering()
        {
            string file = Path.GetTempFileName();
            File.Delete(file);
            try
            {
                List<Chapter> chapters = new ChatLog(Chat(10, 10, 10, 10)).Chapters;
                var memories = new Memories(file);
                memories.Load(); // there is no file yet
                Func<Memories, string> missing = m => string.Join(" ", m.Missing(chapters).Select(chapter => chapter.Day));
                Check("no memories", memories.Of(chapters, 1000).Count == 0 && missing(memories) == "5 4 3 2", missing(memories));

                memories.Add(chapters[3], "They planned\r\n a trip. ");
                memories.Add(chapters[1], "Grüße, 約束, 🌊");
                memories.Add(chapters[2], " **Nothing special.**\n");
                const string all = "Day 3: Grüße, 約束, 🌊|Day 5: They planned a trip.";
                Func<Memories, int, string> text = (m, tokens) => string.Join("|", m.Of(chapters, tokens));
                Check("memories", text(memories, 1000) == all, text(memories, 1000));
                Check("the oldest memories go", text(memories, 20) == "Day 5: They planned a trip.", text(memories, 20));
                Check("no room for memories", text(memories, 5) == "", text(memories, 5));
                Check("one chapter is left", missing(memories) == "2", missing(memories));

                Action<string, string, string> reload = (name, want, left) =>
                {
                    memories = new Memories(file);
                    memories.Load();
                    Check(name, text(memories, 1000) == want && missing(memories) == left, text(memories, 1000) + ", without " + missing(memories));
                };
                reload("memories from the file", all, "2");

                // The game crashes in the middle of a line.
                string saved = File.ReadAllText(file);
                File.WriteAllText(file, saved + chapters[0].Key + " They argued abo");
                reload("a line that was cut off", all, "2");
                memories.Add(chapters[0], "They argued about dinner.");
                reload("the line after a cut-off one", "Day 2: They argued about dinner.|" + all, "");
                File.WriteAllText(file, saved.Replace("\n", "\r\n") + "\r\nsomething else\r\n");
                reload("a file edited on Windows", all, "2");

                Check("another course of the same day", memories.Missing(new ChatLog(Chat(0, 9)).Chapters).Count == 1, "");
                Check("nothing typed", memories.Missing(new ChatLog(new List<ChatLine> { Line(2, 0, true, "hi", false) }).Chapters).Count == 0, "");

                memories = new Memories(Path.Combine(file, "not a folder"));
                bool failed = false;
                try { memories.Add(chapters[0], "x"); } catch (IOException) { failed = true; }
                Check("a memory that can't be saved", failed && text(memories, 1000) == "Day 2: x", text(memories, 1000));
            }
            finally { File.Delete(file); }
        }

        // ---- ModelInfo ----

        private static void Models()
        {
            Func<ModelInfo, string> text = m => m == null ? "null" : m.Name + " chat=" + m.CanChat + " think=" + (m.CanThink == null ? "?" : m.CanThink.ToString()) + " context=" + m.MaxContext
                + " levels=" + (m.ThinkingLevels == null ? "?" : string.Join("/", m.ThinkingLevels));
            List<ModelInfo> models = ModelInfo.ReadList("{\"models\":[{\"name\":\"big:27b\",\"details\":{\"context_length\":1048576},\"capabilities\":[\"tools\",\"thinking\",\"completion\"]},"
                + "{\"name\":\"embed:latest\",\"details\":{\"context_length\":512},\"capabilities\":[\"embedding\"]},{\"name\":\"hf.co/me/Old-Model:Q4_K_M\",\"details\":{\"family\":\"llama\"}},{\"name\":\"old:latest\"}]}");
            Check("list of models", string.Join(", ", models.Select(text)) == "big:27b chat=True think=True context=1048576 levels=?, embed:latest chat=False think=False context=512 levels=?, "
                + "hf.co/me/Old-Model:Q4_K_M chat=True think=? context=0 levels=?, old:latest chat=True think=? context=0 levels=?", string.Join(", ", models.Select(text)));
            Check("empty list", ModelInfo.ReadList("{\"models\":[]}").Count == 0 && ModelInfo.ReadList("{\"models\":null}").Count == 0 && ModelInfo.ReadList("{}").Count == 0, "");

            foreach (var want in new Dictionary<string, string> { { "big:27b", "big:27b" }, { "Big:27B", "big:27b" }, { "big", null }, { "old", "old:latest" }, { "old:latest", "old:latest" },
                { "hf.co/me/Old-Model:Q4_K_M", "hf.co/me/Old-Model:Q4_K_M" }, { "hf.co/me/Old-Model", null }, { "", null } })
            {
                ModelInfo found = ModelInfo.Find(models, want.Key);
                Check("find " + want.Key, (found == null ? null : found.Name) == want.Value, text(found));
            }

            // The second context length must not be mistaken for the first.
            const string gpt = "{\"capabilities\":[\"completion\",\"thinking\"],\"model_info\":{\"general.architecture\":\"gpt-oss\",\"gpt-oss.rope.scaling.original_context_length\":4096,\"gpt-oss.context_length\":131072,\"gpt-oss.block_count\":24},"
                + "\"thinking\":{\"values\":[\"low\",\"medium\",\"high\"],\"default\":\"medium\"}}";
            var details = new ModelInfo { Name = "m" };
            details.ReadDetails(gpt);
            Check("details", text(details) == "m chat=True think=True context=131072 levels=low/medium/high" && details.Layers == 24, text(details) + " layers=" + details.Layers);
            details = new ModelInfo { Name = "m" };
            details.ReadDetails("{\"capabilities\":[\"completion\",\"thinking\"],\"model_info\":{},\"thinking\":{\"values\":[false,true],\"default\":true}}");
            Check("details with an on/off switch", text(details) == "m chat=True think=True context=0 levels=off/on", text(details));
            details.ReadDetails("{\"details\":{}}");
            Check("details of an old version keep what is known", text(details) == "m chat=True think=True context=0 levels=off/on", text(details));

            Check("size", ModelInfo.ReadList("{\"models\":[{\"name\":\"a\",\"size\":13793441244}]}")[0].Megabytes.ToString("0") == "13154", "");
            Action<double, int, int, int?> layers = (megabytes, all, card, want) =>
            {
                int? got = new ModelInfo { Megabytes = megabytes, Layers = all }.LayersBesideTheGame(card, 8192);
                Check("layers of a model with " + megabytes + " MB on a card with " + card, got == want, got == null ? "all" : got.ToString());
            };
            layers(13770, 30, 16304, 23);
            layers(23340, 41, 16304, 18);
            layers(6247, 32, 16304, null);
            layers(6247, 32, 8192, 25);
            layers(13770, 30, 24576, null);
            layers(23340, 41, 24576, 33);
            layers(13770, 0, 16304, null);  // number of layers unknown
            layers(0, 30, 16304, null);     // size unknown
            layers(6247, 32, 512, null);    // the game runs on a simple graphics chip, so there must be another card for the model

            Action<string, string, double> perToken = (what, info, want) =>
            {
                var model = new ModelInfo();
                model.ReadDetails("{\"model_info\":{\"general.architecture\":\"x\",\"x.block_count\":6," + info.Replace('\'', '"').Replace("\"_", "\"x.attention.") + "}}");
                Check("context of a model with " + what, model.BytesPerToken == want, model.BytesPerToken.ToString());
            };
            perToken("equal layers", "'_head_count':32,'_head_count_kv':8,'_key_length':128,'_value_length':128", 6 * 8 * 256 * 2);
            perToken("unknown key length", "'_head_count':32,'_head_count_kv':8,'x.embedding_length':4096", 6 * 8 * 256 * 2);
            perToken("one full layer in three", "'_head_count_kv':4,'_key_length':256,'_value_length':256,'x.full_attention_interval':3", 2 * 4 * 512 * 2);
            perToken("a sliding window", "'_head_count_kv':8,'_key_length':64,'_value_length':64,'_sliding_window':128", 3 * 8 * 128 * 2);
            perToken("a list of layers", "'_head_count_kv':[8,8,2,8,8,2],'_key_length':512,'_value_length':512,'_sliding_window':1024,"
                + "'_sliding_window_pattern':[true,true,false,true,true,false]", 2 * 2 * 1024 * 2);
            perToken("summaries", "'_head_count_kv':2,'_key_length':256,'_value_length':256,'x.full_attention_interval':3,'_recurrent_layers':[true,true,false,true,true,true]", 2 * 512 * 2);
            perToken("nothing known", "'x.context_length':4096", 0);
            var large = new ModelInfo { Megabytes = 13300, Layers = 40, BytesPerToken = 40 * 8 * 256 * 2 };
            Check("a larger context leaves less room", large.LayersBesideTheGame(16304, 8192) == 29 && large.LayersBesideTheGame(16304, 32768) == 23
                && large.LayersBesideTheGame(16304, 131072) == 12, large.LayersBesideTheGame(16304, 8192) + " " + large.LayersBesideTheGame(16304, 32768) + " " + large.LayersBesideTheGame(16304, 131072));
            var small = new ModelInfo { Megabytes = 6247, Layers = 32, BytesPerToken = 8 * 4 * 512 * 2 };
            Check("a small model has room for a large context", small.LayersBesideTheGame(16304, 131072) == null, "");

            foreach (string url in new[] { "http://127.0.0.1:11434", "localhost:11434", "http://localhost", "http://[::1]:11434/" })
                Check(url + " is on this computer", OllamaCall.IsOnThisComputer(url), "");
            foreach (string url in new[] { "http://192.168.1.20:11434", "https://example.com/ollama", "", "http://", "not a url" })
                Check(url + " is not on this computer", !OllamaCall.IsOnThisComputer(url), "");
        }

        // ---- Feelings ----

        /// <summary>Sends ratings to a stat and compares each change. "|" starts a new day.</summary>
        private static void Effect(string name, ChatEffect effect, int value, string ratings, string want)
        {
            var changes = new List<string>();
            foreach (string rating in ratings.Split(' '))
            {
                if (rating == "|") { effect.StartDay(); changes.Add("|"); continue; }
                int change = effect.Add(int.Parse(rating), new Stat(value, 100));
                value += change;
                changes.Add(change.ToString());
            }
            Check(name, string.Join(" ", changes) == want, string.Join(" ", changes));
        }

        private static void Stats()
        {
            Func<ChatEffect> stress = () => new ChatEffect(2, 0, 79), affection = () => new ChatEffect(1, 20, 79);
            Effect("compliments can't be collected", stress(), 30, "-1 -1 -1 -1 -1", "-1 0 0 0 0");
            Effect("insults neither", stress(), 30, "1 1 1 1 1", "1 0 0 0 0");
            Effect("something special", stress(), 30, "-1 -2 -2 -1", "-1 -1 0 0");
            Effect("one odd rating in a nice talk", stress(), 30, "-1 -1 1 -1", "-1 0 0 0");
            Effect("a talk that turns sour", stress(), 30, "-1 -1 1 1 1 1", "-1 0 0 1 0 1");
            Effect("back and forth", stress(), 30, "-1 1 -1 1 -1 1 -1 1", "-1 1 0 0 0 0 0 0");
            Effect("nice, then cruel", stress(), 30, "-1 -1 -1 -1 -1 2 2 2", "-1 0 0 0 0 1 1 0");
            Effect("cruel, then nice", stress(), 30, "2 -1 -1 -1 -1", "2 -1 0 -1 0");
            Effect("cruel, then something special", stress(), 30, "2 -2 -2", "2 -2 -1");
            Effect("small talk", stress(), 30, "0 0 0", "0 0 0");
            Effect("every day starts anew", stress(), 30, "-1 -1 | -1 | 2 2", "-1 0 | -1 | 2 0");
            Effect("nothing left to lower", stress(), 0, "-2 2 2", "0 0 1");
            Effect("chat never brings her to 80", stress(), 78, "2 2 2", "1 0 0");
            Effect("too much stress already", stress(), 85, "2 -2 -2 -2 2 2 2", "0 0 -1 0 0 1 0"); // back to where it was, but no further
            Effect("not even back to 80", stress(), 81, "-2 2 2 2", "-2 0 0 0");
            Effect("affection", affection(), 55, "1 1 -1 -1 -1 -1", "1 0 0 -1 0 -1");
            Effect("affection near the ends", affection(), 79, "1 -1 -1 -1", "0 0 0 -1");
            Effect("chat never brings her affection to 80", affection(), 80, "-1 1 1 1", "-1 0 0 0");
            Effect("affection is low already", affection(), 15, "-1 -1 1", "0 0 0");

            // Whatever happens, and whatever the player's actions add in between
            var random = new Random(1);
            int broken = 0;
            for (int run = 0; run < 2000; run++)
            {
                int low = run % 2 == 0 ? 0 : 20, high = 79, perDay = run % 2 == 0 ? 2 : 1, value = random.Next(101), sum = 0;
                var effect = new ChatEffect(perDay, low, high);
                for (int i = 0; i < 30; i++)
                {
                    if (random.Next(8) == 0) value = Math.Max(0, Math.Min(100, value + random.Next(-25, 26)));
                    int change = effect.Add(random.Next(-2, 3), new Stat(value, 100)), before = value;
                    value += change;
                    sum += change;
                    bool crossed = before <= high && value > high || before >= low && value < low;
                    bool further = Math.Abs(sum) > Math.Abs(sum - change);
                    if (crossed || Math.Abs(sum) > perDay || value < 0 || value > 100 || further && change > 0 && value > high || further && change < 0 && value < low) broken++;
                }
            }
            Check("the limits always hold", broken == 0, broken + " times broken");

            int s = 0, a = 0;
            var feelings = new Feelings();
            Func<string, int, string> read = (answer, day) => feelings.Read(answer, day, new Stat(30, 100), new Stat(55, 100), out s, out a);
            Check("judgement", read("{\"kind\": \"date\"}", 5) == "date" && s == -1 && a == 1, s + " " + a);
            Check("the same day", read("{\"kind\": \"date\"}", 5) == "date" && s == 0 && a == 0, s + " " + a);
            Check("the next day", read("{\"kind\": \"warm\"}", 6) == "warm" && s == -1 && a == 0, s + " " + a);
            Check("small talk", read("{\"kind\": \"neutral\"}", 7) == "neutral" && s == 0 && a == 0, s + " " + a);
            foreach (string bad in new[] { "", "sorry, no", "{", "{}", "[]", "\"plan\"", "{\"kind\":1}", "{\"kind\":\"great\"}", "{\"stress\":-2}" })
                Check("unusable judgement " + bad, read(bad, 8) == null && s == 0 && a == 0, s + " " + a);
            Check("schema", ((List<object>)Json.Get(Json.Parse(Feelings.Schema), "properties", "kind", "enum")).Count > 10, Feelings.Schema);

            var chat = new List<ChatLine>();
            for (int i = 0; i < 12; i++) chat.Add(Line(5, 0, i % 3 != 0, "line " + i));
            Check("nothing to judge", Feelings.Question(new List<ChatLine>(), "p-chan", 9999)[1].Content.EndsWith(": \"\""), "");
            chat.Add(Line(5, 0, false, "sorry\nreally"));
            chat.Add(Line(5, 0, false, "love you"));
            List<OllamaCall.Message> question = Feelings.Question(chat, "p-chan", 9999);
            Check("the judge knows who is who", question.Count == 2 && question[0].Content.Contains("p-chan is the person") && !question[0].Content.Contains("{"), question[0].Content);
            Check("the judge gets the last lines", question[1].Content == "Ame: line 4\nAme: line 5\np-chan: line 6\nAme: line 7\nAme: line 8\np-chan: line 9\nAme: line 10\nAme: line 11\n"
                + "p-chan: sorry really\np-chan: love you\n\nThe message to judge is: \"sorry really / love you\"", question[1].Content);
            chat.Add(Line(5, 0, true, "from an event"));
            Check("the judge gets the player's message", Feelings.Question(chat, "p-chan", 9999)[1].Content == question[1].Content, Feelings.Question(chat, "p-chan", 9999)[1].Content);
            chat.Add(Line(5, 0, false, "a chosen answer", false)); // the game has already counted this one
            chat.Add(Line(5, 0, false, "so?"));
            string asked = Feelings.Question(chat, "p-chan", 9999)[1].Content;
            Check("the judge doesn't judge chosen answers", asked.EndsWith("Ame: from an event\np-chan: a chosen answer\np-chan: so?\n\nThe message to judge is: \"so?\""), asked);
            chat.Add(Line(5, 0, false, "[sticker]", false));
            chat.Add(Line(5, 0, true, "a canned reply", false));
            chat.Add(Line(5, 0, false, "hello?"));
            asked = Feelings.Question(chat, "p-chan", 9999)[1].Content;
            Check("a sticker between two messages", asked.EndsWith("p-chan: so?\np-chan: [sticker]\nAme: a canned reply\np-chan: hello?\n\nThe message to judge is: \"so? / hello?\""), asked);
            chat.Add(Line(5, 1, false, "back"));
            asked = Feelings.Question(chat, "p-chan", 9999)[1].Content;
            Check("she doesn't come back to what was before", asked.EndsWith("\np-chan: back\n\nThe message to judge is: \"back\""), asked);
            question = Feelings.Question(chat.GetRange(0, 1), "p-chan", 9999);
            Check("the very first message", question[1].Content == "p-chan: line 0\n\nThe message to judge is: \"line 0\"", question[1].Content);

            // Whatever the player writes, the question has to fit into the smallest context
            chat = Enumerable.Range(0, 30).Select(i => Line(5, 0, i < 10, i + new string('x', 497))).ToList();
            question = Feelings.Question(chat, "p-chan", 1536);
            string three = chat[27].Text + " / " + chat[28].Text + " / " + chat[29].Text;
            int size = ChatLog.Tokens(question[0].Content) + ChatLog.Tokens(question[1].Content);
            Check("many long messages in a row", question[1].Content.EndsWith("\nThe message to judge is: \"" + three + "\"") && size <= 1536, size + " tokens");
            question = Feelings.Question(chat, "p-chan", 100);
            Check("at least the last message", question[1].Content == "p-chan: " + chat[29].Text + "\n\nThe message to judge is: \"" + chat[29].Text + "\"", "");
        }

        // ---- Persona ----

        private static void Prompts()
        {
            foreach (LanguageType language in Enum.GetValues(typeof(LanguageType)))
                for (int stress = 0; stress <= 120; stress += 20)
                    for (int affection = 0; affection <= 120; affection += 20)
                        for (int darkness = 0; darkness <= 100; darkness += 20)
                        {
                            string prompt = Persona.Fill(Persona.DefaultTemplate, new Situation
                            {
                                Language = language, Day = 30, DayPart = 3, Followers = 9999999,
                                Stress = stress, Affection = affection, Darkness = darkness, Doings = Doings(29, "OdekakeUeno"), Examples = new[] { "one", null, "two\nlines" }
                            });
                            if (prompt.IndexOf('{') >= 0 || prompt.IndexOf('}') >= 0) Check("prompt has no unfilled placeholder", false, language.ToString());
                            if (Persona.ExampleIds(stress, affection, darkness).Distinct().Count() != 10) Check("ten different examples", false, stress + "/" + affection + "/" + darkness);
                        }
            Check("prompts for every language and mood", true, "");

            string text = Persona.Fill(Persona.DefaultTemplate, new Situation { Language = LanguageType.EN, Day = 12, DayPart = 2, Followers = 48213, Stress = 65, Affection = 72, Darkness = 44 });
            Check("situation is in the prompt", text.Contains("Day 12, night. 48,213 followers.\n- You feel: "), text);
            Check("mood is in the prompt", text.Contains("You feel: smitten with p-chan and clingy; wobbly, you need reassurance; worn out and snappy."), text);
            Check("no example heading without examples", !text.Contains("TEXTS YOU SENT"), "");
            foreach (string action in new[] { "OkusuriPsyche", "OdekakeZikka", "OdekakeHospital", "Hnahaisin_2", "DarknessS1", "Unknown", "" })
                Check("sensitive or unknown action is left out", Persona.Name(action) == null, "" + action);

            Func<List<KeyValuePair<int, string>>, string> lately = doings =>
            {
                string prompt = Persona.Fill("{doings}", new Situation { Language = LanguageType.EN, Day = 12, DayPart = 1, Doings = doings });
                return prompt;
            };
            Check("nothing done", lately(Doings(12)) == "", "");
            Check("only sensitive things done", lately(Doings(12, "OkusuriPsyche")) == "", "");
            string days = lately(Doings(8, "OdekakeUeno").Concat(Doings(9, "OdekakeOdaiba", "Zatudan_1")).Concat(Doings(10, "OkusuriPsyche"))
                .Concat(Doings(11, "EntameGame", "EntameGame", "Kaidan_3")).Concat(Doings(12, "PlayIchatukuTalk")).ToList());
            Check("the last days", days == "\n- What you two did lately: day 9: a date in Odaiba, a chatty stream; yesterday: playing a game, a stream about creepy internet stories; "
                + "today: cuddling at home.", days);
        }

        private static List<KeyValuePair<int, string>> Doings(int day, params string[] actions)
        {
            return actions.Select(action => new KeyValuePair<int, string>(day, action)).ToList();
        }

        private static void Diaries()
        {
            var length = new Dictionary<string, int> { { "Game", 1 }, { "Date", 2 }, { "Sleep", 3 } };
            Action<string, string, string, int, int, string> diary = (name, actions, events, today, part, want) =>
            {
                // "3:Event_Sea_JINE003" is a message on day 3
                List<ChatLine> chat = events.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(e => new ChatLine { Day = int.Parse(e.Split(':')[0]), FromAme = true, Text = "x", Source = e.Split(':')[1] + " None" }).ToList();
                List<int> days = Diary.Days(actions.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), action => length[action], chat, today, part);
                string got = days == null ? "unknown" : string.Join(" ", days);
                Check("diary: " + name, got == want, got);
            };
            diary("first moment", "", "", 2, 0, "");
            diary("ordinary days", "Game Date Zatudan_1 Sleep Game Game", "", 5, 2, "2 2 3 4 5 5");
            diary("a stream after one action", "Game Zatudan_1 Date PR_5 Game", "", 4, 1, "2 2 3 3 4");
            diary("too long an action", "Date Date Game", "", 3, 1, "2 2 3"); // the day is over then
            diary("she got up in the evening", "Zatudan_1 Date Game", "3:Event_Okiru_Afternoon001", 4, 1, "2 3 4");
            diary("she got up at night", "Zatudan_1 Game Game", "3:Event_Okiru_Night001", 4, 1, "2 3 4");
            diary("she got up at night, and nothing has happened since", "Zatudan_1", "3:Event_Okiru_Night001", 3, 2, "2");
            diary("a trip to the sea", "Sleep PR_1 Sleep", "3:Event_Sea_JINE001 3:Event_Sea_JINE003", 5, 0, "2 3 4");
            diary("no trip to the sea", "Sleep PR_1 Sleep", "3:Event_Sea_JINE001 3:Event_Sea_JINE004", 5, 0, "2 3 4");
            diary("she can't sleep", "PR_1 Game Game", "2:Event_Nerarenai_Night001", 3, 1, "2 2 3");
            diary("unknown gap", "Game", "", 3, 1, "unknown");
            var typed = new List<ChatLine> { new ChatLine { Day = 2, Text = "Event_Okiru_Night001", Source = "Event_Okiru_Night001", Typed = true } };
            Check("diary: the player can't fake an event", Diary.Days(new[] { "Game" }, action => 1, typed, 2, 1) != null, "");
            diary("wrong part of the day", "Game", "", 2, 2, "unknown");
        }

        private static void Check(string name, bool ok, string detail)
        {
            if (ok) { _passed++; return; }
            _failed++;
            Console.WriteLine("FAILED " + name + "\n       " + detail);
        }
    }
}
