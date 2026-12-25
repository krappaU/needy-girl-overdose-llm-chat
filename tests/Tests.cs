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
            Addresses();
            Servers();
            Answers();
            Refusals();
            Diaries();
            Prompts();
            Log();
            Remembering();
            Models();
            BuiltIn();
            Hub();
            Stats();
            Streams();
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
            var messages = new List<Message> { new Message("system", "be \"ame\"\n"), new Message("user", "hi") };
            var options = new Dictionary<string, string> { { "num_ctx", "8192" }, { "temperature", "0.8" } };
            foreach (var want in new Dictionary<string, object> { { "off", false }, { "on", true }, { "low", "low" }, { "default", null } })
            {
                object body = Json.Parse(new OllamaApi("", "").BuildBody(new ChatRequest { Model = "m:1b", Think = want.Key, Messages = messages, Options = options }));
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
                Check("keep_alive " + want.Key, Equals(Json.Get(Json.Parse(new OllamaApi("", "").BuildBody(new ChatRequest { Model = "m", KeepAlive = want.Key, Messages = new Message[0] })), "keep_alive"), want.Value), "");
        }

        // ---- The two kinds of servers ----

        private static void Addresses()
        {
            Action<string, string, string> candidates = (url, kind, want) =>
            {
                string got = string.Join(" ", Api.Candidates(url, "", kind).Select(api => (api is OllamaApi ? "O:" : "A:") + api.Url));
                Check("ways to talk to " + url + " (" + kind + ")", got == want, got);
            };
            candidates("127.0.0.1:11434/", "auto", "O:http://127.0.0.1:11434 A:http://127.0.0.1:11434/v1");
            candidates("http://127.0.0.1:11434/v1", "auto", "O:http://127.0.0.1:11434 A:http://127.0.0.1:11434/v1");
            candidates("http://127.0.0.1:11434/v1", "openai", "A:http://127.0.0.1:11434/v1");
            candidates("https://openrouter.ai/api/v1", "auto", "A:https://openrouter.ai/api/v1");
            candidates(" https://openrouter.ai/api/v1/chat/completions ", "", "A:https://openrouter.ai/api/v1");
            candidates("https://generativelanguage.googleapis.com/v1beta/openai/", "openai", "A:https://generativelanguage.googleapis.com/v1beta/openai");
            candidates("https://example.com/ollama", "auto", "O:https://example.com/ollama A:https://example.com/ollama");
            candidates("http://192.168.1.5:5001", "ollama", "O:http://192.168.1.5:5001");
            candidates("not a url", "auto", "O:http://not a url A:http://not a url/v1");
            foreach (string url in new[] { "http://localhost:1", "http://10.1.2.3", "http://172.20.0.1", "http://192.168.0.9:80/v1", "http://169.254.1.1", "http://my-pc:8080", "http://box.local", "http://[fd00::1]", "http://[fe80::1]", "http://[::1]" })
                Check(url + " is near", Api.IsNear(url), "");
            foreach (string url in new[] { "https://openrouter.ai", "http://172.32.0.1", "http://8.8.8.8", "http://192.169.0.1", "http://[2001:db8::1]", "", "nonsense" })
                Check(url + " is not near", !Api.IsNear(url), "");
        }

        private static ModelLookup LookUp(string url, string key, string kind, string model)
        {
            var lookup = new ModelLookup(url, key, kind, model);
            for (int i = 0; i < 1500 && !lookup.Update(); i++) System.Threading.Thread.Sleep(2);
            return lookup;
        }

        private static void Servers()
        {
            Action<string, Func<FakeServer.Request, string>, string, string> server = (name, answer, key, want) =>
            {
                using (var fake = new FakeServer(answer))
                {
                    ModelLookup found = LookUp(fake.Url, key, "auto", "m");
                    string got = (found.Api is OllamaApi ? "ollama" : "openai") + (found.NeedsKey ? " needs key" : "") + (found.Models == null ? " no models"
                        : " " + string.Join(",", found.Models.Select(model => model.Name + (model.CanChat ? "" : "-") + ":" + model.MaxContext)));
                    Check("server: " + name, got == want, got);
                }
            };
            server("Ollama", request => request.Path == "GET /api/tags" ? FakeServer.Json200("{\"models\":[{\"name\":\"m:latest\"}]}")
                : request.Path == "POST /api/show" && (string)Json.Get(request.Json, "model") == "m:latest" ? FakeServer.Json200("{\"model_info\":{\"general.architecture\":\"x\",\"x.context_length\":4096}}")
                : FakeServer.Reply(500, "text/plain", "?"), "", "ollama m:latest:4096");
            Func<string, Func<FakeServer.Request, string>> other = list => request => request.Path == "GET /v1/models" ? FakeServer.Json200(list) : FakeServer.Reply(404, "application/json", "{\"error\":{\"message\":\"File Not Found\"}}");
            server("llama.cpp", other("{\"object\":\"list\",\"models\":[],\"data\":[{\"id\":\"m\",\"meta\":{\"n_ctx\":6144,\"n_ctx_train\":131072}}]}"), "", "openai m:6144");
            server("vLLM", other("{\"data\":[{\"id\":\"m\",\"max_model_len\":2048},{\"id\":\"text-embedding-3\"}]}"), "", "openai m:2048,text-embedding-3-:0");
            server("still loading", other("{\"data\":[{\"id\":\"m\",\"meta\":null}]}"), "", "openai m:0");
            server("KoboldCpp", request => request.Path == "GET /api/tags" ? FakeServer.Json200("{\"models\":[{\"name\":\"koboldcpp\"}]}") : other("{\"data\":[{\"id\":\"koboldcpp/m\"}]}")(request), "", "openai koboldcpp/m:0");
            server("a web page that answers everything", request => FakeServer.Reply(200, "text/html", "<html></html>"), "", "openai no models");
            server("JSON that means something else", request => FakeServer.Json200("{\"ok\":true}"), "", "openai no models");
            server("no list of models", request => FakeServer.Reply(404, "text/plain", "?"), "", "openai no models");
            server("a broken Ollama", request => FakeServer.Reply(500, "text/plain", "?"), "", "ollama no models");
            using (var fake = new FakeServer(request => request.Path == "GET /api/tags" ? FakeServer.Json200("{\"models\":[{\"name\":\"m\"}]}") : FakeServer.Reply(500, "text/plain", "?")))
                Check("details are missing", LookUp(fake.Url, "", "auto", "m").Incomplete, "");
            Func<FakeServer.Request, string> locked = request => request.Key != "Bearer secret" ? FakeServer.Reply(401, "application/json", "{\"error\":{\"message\":\"no\"}}") : other("{\"data\":[{\"id\":\"m\"}]}")(request);
            server("the wrong key", locked, "nope", "openai needs key no models");
            server("no key", locked, "", "openai needs key no models");
            server("the right key", locked, "secret", "openai m:0");
            int asked = 0;
            server("one that has to load the model first", request => ++asked < 3 ? FakeServer.Reply(503, "application/json", "{\"error\":{\"message\":\"Loading model\",\"code\":503}}")
                : other("{\"data\":[{\"id\":\"m\"}]}")(request), "", "openai m:0");
            ModelLookup nobody = LookUp("http://127.0.0.1:9", "", "auto", "m");
            Check("nobody is there", nobody.Models == null && !nobody.NeedsKey && nobody.Api is OllamaApi, "");
        }

        /// <summary>Sends a request and returns the answer, or the error after a "!".</summary>
        private static string Ask(Api api, ChatRequest request, int timeoutMs = 5000)
        {
            ServerCall call = ServerCall.Chat(api, request, timeoutMs);
            string all = "", text, error;
            for (int i = 0; i < 4000; i++)
            {
                bool over = call.Read(out text, out error);
                all += text;
                if (over) return error == null ? all : all + "!" + error;
                System.Threading.Thread.Sleep(2);
            }
            return "never ends";
        }

        private static ChatRequest Question(bool quiet = false)
        {
            var request = new ChatRequest { Model = "m", Messages = new[] { new Message("user", "hi") }, Quiet = quiet };
            request.Options["num_ctx"] = "8192";
            request.Options["num_predict"] = quiet ? "600" : "4000";
            if (quiet) { request.Options["temperature"] = "0"; request.Format = Feelings.Schema; }
            return request;
        }

        private static void Answers()
        {
            Action<string, bool, string, string> answer = (name, quiet, sent, want) =>
            {
                using (var fake = new FakeServer(request => sent))
                {
                    string got = Ask(new OpenAiApi(fake.Url, ""), Question(quiet)).Replace(fake.Url, "URL");
                    Check("answer: " + name, got == want, got);
                }
            };
            Func<string, string> piece = text => "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":" + Json.Quote(text) + "},\"finish_reason\":null}]}\n\n";
            const string stop = "data: {\"choices\":[{\"delta\":{},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n\n";
            answer("a stream", false, FakeServer.Stream(piece("he") + piece("y ♡") + stop), "hey ♡");
            answer("lines that keep the connection alive", false, FakeServer.Stream(": OPENROUTER PROCESSING\n\n:\n\nevent: message\nid: 4\nretry: 3\n" + piece("hey") + ": keep-alive\n\n" + stop), "hey");
            answer("no space, other line ends, no end", false, FakeServer.Stream(piece("hey").Replace("data: ", "data:").Replace("\n", "\r\n")), "hey");
            answer("empty pieces and the bill", false, FakeServer.Stream("data: {\"choices\":[{\"delta\":{\"role\":\"assistant\",\"content\":null}}]}\n\ndata: {\"choices\":[{\"delta\":{\"reasoning_content\":\"hm\"}}]}\n\n"
                + piece("hey") + "data: {\"choices\":[],\"usage\":{\"total_tokens\":5}}\n\ndata: [DONE]\n\n"), "hey");
            answer("an empty reason to stop", false, FakeServer.Stream(piece("he").Replace("null", "\"\"") + piece("y") + stop), "hey");
            answer("typed parts", false, FakeServer.Stream("data: {\"choices\":[{\"delta\":{\"content\":[{\"type\":\"thinking\",\"thinking\":[]},{\"type\":\"text\",\"text\":\"hey\"}]}}]}\n\n" + stop), "hey");
            answer("an error in the middle", false, FakeServer.Stream(piece("he") + "data: {\"error\":{\"code\":502,\"message\":\"Provider died\"},\"choices\":[{\"delta\":{\"content\":\"\"},\"finish_reason\":\"error\"}]}\n\n"), "he!The server: Provider died");
            answer("only the reason for the end", false, FakeServer.Stream("data: {\"choices\":[{\"delta\":{},\"finish_reason\":\"error\"}]}\n\n"), "!The server stopped because of an error");
            answer("only thoughts", false, FakeServer.Stream("data: {\"choices\":[{\"delta\":{\"reasoning\":\"hm\"},\"finish_reason\":\"length\"}]}\n\n"), "!The model thought for so long that it never got to its answer. Try it with thinking off.");
            answer("all at once", true, FakeServer.Json200("\n\n{\n \"choices\": [{\"message\":{\"role\":\"assistant\",\"content\":\"{\\\"kind\\\":\\\"warm\\\"}\"},\"finish_reason\":\"stop\"}]\n}"), "{\"kind\":\"warm\"}");
            answer("a stream although nobody has asked for one", true, FakeServer.Stream(piece("hey") + stop), "hey");
            answer("a web page", false, FakeServer.Reply(200, "text/html", "<html>"), "!Something answers at URL, but it isn't a server for language models");
            answer("the wrong key", false, FakeServer.Reply(401, "application/json", "{\"error\":{\"message\":\"Invalid key\"}}"), "!The server doesn't accept the API key in the settings: Invalid key");
            answer("no credit", false, FakeServer.Reply(402, "application/json", "{\"error\":{\"message\":\"No credits\",\"code\":402}}"), "!The server: No credits");
            answer("a list of errors", false, FakeServer.Reply(429, "application/json", "[{\"error\":{\"message\":\"Slow down\"}}]"), "!The server: Slow down");
            answer("errors with details", false, FakeServer.Reply(404, "application/json", "{\"detail\":[{\"loc\":[\"x\"],\"msg\":\"Not here\"}]}"), "!The server: Not here");
            answer("no explanation", false, FakeServer.Reply(500, "text/plain", "oops"), "!The server answered with HTTP 500");

            using (var fake = new FakeServer(request => FakeServer.Reply(302, "text/plain", "")))
            {
                string got = Ask(new OpenAiApi(fake.Url, "secret"), Question());
                Check("the key doesn't follow to another address", got.EndsWith("wants to send you somewhere else") && fake.Requests.Count == 1, got);
            }
            Check("no key without encryption", Ask(new OpenAiApi("http://example.com/v1", "secret"), Question()) == "!The API key is only sent to addresses that start with https://", "");
            using (var fake = new FakeServer(request => null))
            {
                ServerCall call = ServerCall.Chat(new OpenAiApi(fake.Url, ""), Question(), 60000);
                for (int i = 0; i < 1000 && fake.Requests.Count == 0; i++) System.Threading.Thread.Sleep(2);
                call.Cancel();
                string text, error;
                Check("a dropped request is over at once", call.Read(out text, out error) && error == null, error);
                Check("a server that never answers", Ask(new OpenAiApi(fake.Url, ""), Question(), 300) == "!The server took longer than 0 seconds to answer", "");
            }
            int loading = 0;
            using (var fake = new FakeServer(request => ++loading < 3 ? FakeServer.Reply(503, "application/json", "{\"error\":{\"message\":\"Loading model\"}}") : FakeServer.Stream(piece("hey") + stop)))
                Check("a server that is still loading", Ask(new OpenAiApi(fake.Url, ""), Question()) == "hey", "");
        }

        /// <summary>Servers that refuse a part of the request.</summary>
        private static void Refusals()
        {
            Func<int, string, string> no = (status, message) => FakeServer.Reply(status, "application/json", "{\"error\":{\"message\":" + Json.Quote(message) + "}}");
            Func<object, string, bool> has = (body, name) => Json.Get(body, name) != null;
            Action<string, bool, Func<object, string>, int, string> server = (name, quiet, refuse, requests, last) =>
            {
                using (var fake = new FakeServer(request => refuse(request.Json) ?? FakeServer.Json200("{\"choices\":[{\"message\":{\"content\":\"ok\"},\"delta\":{\"content\":\"ok\"},\"finish_reason\":\"stop\"}]}")))
                {
                    var api = new OpenAiApi(fake.Url, "");
                    string got = Ask(api, Question(quiet));
                    int count = fake.Requests.Count;
                    var body = (Dictionary<string, object>)fake.Requests[count - 1].Json;
                    string sent = string.Join(" ", body.Keys.Where(key => key != "model" && key != "messages" && key != "stream").OrderBy(key => key, StringComparer.Ordinal));
                    Check("refusal: " + name, got == "ok" && count == requests && sent == last, got + " after " + count + " requests, the last with " + sent);
                    got = Ask(new OpenAiApi(fake.Url, ""), Question(quiet));
                    Check("refusal is remembered: " + name, got == "ok" && fake.Requests.Count == count + 1, got + " " + fake.Requests.Count);
                }
            };
            server("none", false, body => null, 1, "chat_template_kwargs enable_thinking max_tokens reasoning_effort");
            server("none, quiet", true, body => null, 1, "chat_template_kwargs enable_thinking max_tokens reasoning_effort response_format temperature");
            server("strict about names", false, body => has(body, "enable_thinking") ? no(422, "Extra inputs are not permitted: enable_thinking") : null, 2, "max_tokens reasoning_effort");
            server("a new model of OpenAI", true, body => has(body, "enable_thinking") ? no(400, "Unknown parameter: 'enable_thinking'") : has(body, "max_tokens") ? no(400, "Unsupported parameter: 'max_tokens'. Use 'max_completion_tokens' instead.")
                : (string)Json.Get(body, "reasoning_effort") == "none" ? no(400, "Unsupported value: 'reasoning_effort' does not support 'none'") : has(body, "temperature") ? no(400, "Unsupported value: 'temperature'") : null,
                5, "max_completion_tokens reasoning_effort response_format");
            server("no schema", true, body => (string)Json.Get(body, "response_format", "type") == "json_schema" ? no(400, "This response_format type is unavailable now") : null,
                2, "chat_template_kwargs enable_thinking max_tokens reasoning_effort response_format temperature");
            server("says nothing", true, body => has(body, "response_format") || has(body, "enable_thinking") ? FakeServer.Reply(400, "text/plain", "Bad Request") : null,
                4, "max_tokens reasoning_effort temperature");
            server("no thinking at all", false, body => has(body, "reasoning_effort") ? no(400, "this model has no reasoning_effort") : null, 3, "chat_template_kwargs enable_thinking max_tokens");

            using (var fake = new FakeServer(request => no(400, "nope")))
            {
                string got = Ask(new OpenAiApi(fake.Url, ""), Question(true));
                Check("a server that refuses everything", got == "!The server: nope" && fake.Requests.Count == 8, got + " " + fake.Requests.Count);
            }
            using (var fake = new FakeServer(request => no(400, "the request exceeds the available context size, try increasing it")))
            {
                string got = Ask(new OpenAiApi(fake.Url, ""), Question());
                Check("too long a chat is no matter of names", got.StartsWith("!The server: the request exceeds") && fake.Requests.Count == 1, got);
            }
            using (var fake = new FakeServer(request => (string)Json.Get(request.Json, "reasoning_effort") == "none" ? no(400, "reasoning_effort: none is not supported") : FakeServer.Stream("data: [DONE]\n\n")))
            {
                var api = new OpenAiApi(fake.Url, "");
                ChatRequest narrow = Question();
                narrow.Room = 1000;
                Check("nothing known yet", !api.ThinksAnyway("m"), "");
                Ask(api, narrow);
                Check("thoughts have to fit too", Equals(Json.Get(fake.Requests[1].Json, "max_tokens"), 1000.0) && api.ThinksAnyway("m"), fake.Requests[1].Body);
            }
            int turn = 0;
            using (var fake = new FakeServer(request => ++turn == 1 ? no(400, "enable_thinking?") : turn == 3 ? no(429, "slow down") : FakeServer.Stream("data: [DONE]\n\n")))
            {
                for (int i = 0; i < 3; i++) Ask(new OpenAiApi(fake.Url, ""), Question());
                Check("other errors don't count as refusals", fake.Requests.Count == 4, fake.Requests.Count + "");
            }
            ChatRequest short_ = Question();
            short_.Room = 1000;
            Check("the answer leaves room for the chat", Equals(Json.Get(Json.Parse(new OpenAiApi("http://a", "").BuildBody(short_)), "max_tokens"), 1000.0), "");
            string online = new OpenAiApi("https://example.com/v1", "k").BuildBody(Question());
            Check("no local names for an online service", !online.Contains("enable_thinking") && !online.Contains("num_ctx"), online);
            Check("the key is not in the request", !online.Contains("\"k\""), online);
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
                List<Message> question = Memories.Question(chapter, Tongue.Of(LanguageType.EN));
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
            var scene = new ChatLine { Day = 2, Part = 1, IsNote = true, Text = "(Ame had\nan idea)", Source = "summary x" };
            text = string.Join("|", ChatLog.Conversation(talk.Concat(new[] { scene }).ToList(), "heeey").Select(m => m.Role[0] + ":" + m.Content.Replace("\n", "/")));
            Check("what happened comes in brackets", text.EndsWith("|u:hey/(day 2, early evening)/back/(Ame had/an idea)"), text);
            Check("nobody has said that", scene.Told("p-chan") == "(Ame had an idea)" && talk[0].Told("p-chan") == "p-chan: hi" && talk[2].Told("p-chan") == "Ame: yes", "");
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

                // A model that got stuck
                Func<string, string> stored = note =>
                {
                    File.Delete(file);
                    var one = new Memories(file);
                    one.Add(chapters[0], note);
                    return string.Join("|", one.Of(new[] { chapters[0] }, 9999)).Replace("Day " + chapters[0].Day + ": ", "");
                };
                string stuck = string.Concat(Enumerable.Repeat("Ame: p-chan is going to work today ", 30));
                Check("a note that repeats itself", stored(stuck + "Ame: p-cha") == "Ame: p-chan is going to work today", stored(stuck));
                Check("sentences that repeat themselves", stored("He likes tea. She likes 3.5 cups. He likes tea. She likes") == "He likes tea. She likes 3.5 cups.", stored("He likes tea. She likes 3.5 cups. He likes tea. She likes"));
                Check("an ordinary note", stored("p-chan はお茶が好き。Ame は猫が好き。") .Length > 20 && stored("One. Two! Three?") == "One. Two! Three?", stored("p-chan はお茶が好き。Ame は猫が好き。"));
                Check("a name with a full stop", stored("M. a promis un dîner. M. travaille. Ame a peur.") == "M. a promis un dîner. M. travaille. Ame a peur.", "");
                Check("an endless note", stored(string.Join(" ", Enumerable.Range(0, 900))).Length <= 800, "");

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
            Check("empty list", ModelInfo.ReadList("{\"models\":[]}").Count == 0 && ModelInfo.ReadList("{\"models\":null}").Count == 0 && ModelInfo.ReadList("{}") == null && ModelInfo.ReadList("[]") == null, "");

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

            foreach (string url in new[] { "http://127.0.0.1:11434", "http://localhost", "http://[::1]:11434/" })
                Check(url + " is on this computer", Api.IsOnThisComputer(url), "");
            foreach (string url in new[] { "http://192.168.1.20:11434", "https://example.com/ollama", "", "http://", "not a url" })
                Check(url + " is not on this computer", !Api.IsOnThisComputer(url), "");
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
            Check("nothing to judge", Feelings.Question(new List<ChatLine>(), "p-chan", 9999).Last().Content.EndsWith(": \"\""), "");
            chat.Add(Line(5, 0, false, "sorry\nreally"));
            chat.Add(Line(5, 0, false, "love you"));
            List<Message> question = Feelings.Question(chat, "p-chan", 9999);
            Check("the judge knows who is who", question[0].Content.Contains("p-chan is the person") && !question[0].Content.Contains("{nick"), question[0].Content);
            Check("the judge gets the last lines", question.Last().Content == "Ame: line 4\nAme: line 5\np-chan: line 6\nAme: line 7\nAme: line 8\np-chan: line 9\nAme: line 10\nAme: line 11\n"
                + "p-chan: sorry really\np-chan: love you\n\nThe message to judge is: \"sorry really / love you\"", question.Last().Content);
            Check("worked examples in turns", question.Count == 30 && question.Skip(1).Select((message, n) => message.Role == (n % 2 == 0 ? "user" : "assistant")).All(right => right), question.Count + "");
            foreach (Message answer in question.Where(message => message.Role == "assistant"))
                Check("the examples use the schema", Feelings.Schema.Contains(Json.Quote((string)Json.Get(Json.Parse(answer.Content), "kind"))), answer.Content);
            chat.Add(Line(5, 0, true, "from an event"));
            Check("the judge gets the player's message", Feelings.Question(chat, "p-chan", 9999).Last().Content == question.Last().Content, Feelings.Question(chat, "p-chan", 9999).Last().Content);
            chat.Add(Line(5, 0, false, "a chosen answer", false)); // the game has already counted this one
            chat.Add(Line(5, 0, false, "so?"));
            string asked = Feelings.Question(chat, "p-chan", 9999).Last().Content;
            Check("the judge doesn't judge chosen answers", asked.EndsWith("Ame: from an event\np-chan: a chosen answer\np-chan: so?\n\nThe message to judge is: \"so?\""), asked);
            chat.Add(Line(5, 0, false, "[sticker]", false));
            chat.Add(Line(5, 0, true, "a canned reply", false));
            chat.Add(Line(5, 0, false, "hello?"));
            asked = Feelings.Question(chat, "p-chan", 9999).Last().Content;
            Check("a sticker between two messages", asked.EndsWith("p-chan: so?\np-chan: [sticker]\nAme: a canned reply\np-chan: hello?\n\nThe message to judge is: \"so? / hello?\""), asked);
            chat.Add(Line(5, 1, false, "back"));
            asked = Feelings.Question(chat, "p-chan", 9999).Last().Content;
            Check("she doesn't come back to what was before", asked.EndsWith("\np-chan: back\n\nThe message to judge is: \"back\""), asked);
            question = Feelings.Question(chat.GetRange(0, 1), "p-chan", 9999);
            Check("the very first message", question.Last().Content == "p-chan: line 0\n\nThe message to judge is: \"line 0\"", question.Last().Content);

            foreach (string raw in new[] { "{\"kind\":\"warm\"}", "<think>hm {x}</think>\n{\"kind\":\"warm\"}", "```json\n{\"kind\": \"warm\"}\n```" })
                Check("reads the judgement " + raw, read(raw, 9) == "warm", "");
            foreach (string raw in new[] { "warm", "}{", "{\"kind\":\"warm\"" })
                Check("no judgement in " + raw, read(raw, 9) == null && s == 0 && a == 0, "");

            // Whatever the player writes, the question has to fit into the smallest context
            chat = Enumerable.Range(0, 30).Select(i => Line(5, 0, i < 10, i + new string('x', 497))).ToList();
            question = Feelings.Question(chat, "p-chan", 2048 - 600);
            string two = chat[28].Text + " / " + chat[29].Text;
            int size = question.Sum(message => ChatLog.Tokens(message.Content));
            Check("many long messages in a row", question.Last().Content.EndsWith("\nThe message to judge is: \"" + two + "\"") && size <= 2048 - 600, size + " tokens");
            question = Feelings.Question(chat, "p-chan", 100);
            Check("at least the last message", question.Last().Content == "p-chan: " + chat[29].Text + "\n\nThe message to judge is: \"" + chat[29].Text + "\"", "");
        }

        // ---- Persona ----

        private static void Hub()
        {
            foreach (var link in new Dictionary<string, string>
            {
                { "https://huggingface.co/a.b/c-GGUF", "a.b/c-GGUF|main||" }, { " \"huggingface.co/a/b/\" ", "a/b|main||" }, { "a/b_1.0-GGUF", "a/b_1.0-GGUF|main||" },
                { "https://huggingface.co/a/b/tree/main", "a/b|main||" }, { "https://huggingface.co/a/b/tree/main/Q8%20x", "a/b|main|Q8 x|" },
                { "https://huggingface.co/a/b/blob/v2/x/y.Q4_K_M.gguf", "a/b|v2|x/y.Q4_K_M.gguf|" }, { "https://huggingface.co/a/b/resolve/main/y.gguf?download=true", "a/b|main|y.gguf|" },
                { "ollama run hf.co/a/b:Q5_K_S", "a/b|main||Q5_K_S" }, { "http://www.huggingface.co/a/b?library=llama-cpp", "a/b|main||" }, { "https://huggingface.co/a/b/discussions/1", "a/b|main||" },
                { "https://huggingface.co/a/b?show_file_info=x%2Fy.Q6_K.gguf&z=1", "a/b|main|x/y.Q6_K.gguf|" }, { "", null }, { "bella", null }, { "bella:latest", null }, { "a.gguf", null }, { "models/a.gguf", null }, { "C:\\models\\a.gguf", null }, { "../a", null },
                { "https://example.com/a/b", null }, { "https://nothuggingface.co/a/b", null }, { "https://huggingface.co/a", null }, { "https://example.com/huggingface.com/a/b", null }
            })
            {
                HubLink read = HubLink.Read(link.Key);
                string all = read == null ? null : read.Repository + "|" + read.Version + "|" + read.Path + "|" + read.Tag;
                Check("link " + link.Key, all == link.Value, all);
            }

            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "jine-test-" + Guid.NewGuid().ToString("N")), models = System.IO.Path.Combine(folder, "models");
            BuiltInServer.Folder = folder;
            string site = HubLink.Site, content = new string('x', 300000) + "end", commit = new string('c', 40);
            Func<string, string> hash = text => BitConverter.ToString(new System.Security.Cryptography.SHA256Managed().ComputeHash(Encoding.ASCII.GetBytes(text))).Replace("-", "").ToLowerInvariant();
            Func<string, string, string> entry = (path, text) => "{\"rfilename\":\"" + path + "\",\"size\":" + text.Length + ",\"lfs\":{\"sha256\":\"" + hash(text) + "\"}}";
            string listing = "{\"sha\":\"" + commit + "\",\"gated\":false,\"siblings\":[" + string.Join(",", new[]
            {
                "{\"rfilename\":\"README.md\",\"size\":5}", entry("m.Q4_K_M.gguf", content), entry("m.Q4_K_S.gguf", "small"), entry("m.i1-Q4_K_M.gguf", content + "longer"),
                entry("m.mmproj-f16.gguf", "eyes"), entry("bad\\\"name.gguf", "x"), entry("..gguf", "x"), entry("big/m.Q8_0-00002-of-00002.gguf", content + "2"), entry("big/m.Q8_0-00001-of-00002.gguf", content + "1"),
                entry("m.half-00001-of-00002.gguf", "x"), entry("m.wrong.gguf", "right"), entry("m.huge.gguf", "x").Replace("\"size\":1,", "\"size\":900000000000000,")
            }) + "]}";
            int cuts = 0;
            bool ranges = true;
            using (var server = new FakeServer(request =>
            {
                if (request.Path == "GET /api/models/a/b/revision/main?blobs=true") return FakeServer.Json200(listing);
                if (request.Path == "GET /api/models/a/secret/revision/main?blobs=true") return FakeServer.Json200(listing.Replace("\"gated\":false", "\"gated\":\"manual\""));
                if (request.Path == "GET /api/models/a/none/revision/main?blobs=true") return FakeServer.Json200("{\"sha\":\"" + commit + "\",\"siblings\":[]}");
                if (request.Path == "GET /api/models/a/odd/revision/main?blobs=true") return FakeServer.Json200("<html>");
                string start = "GET /a/b/resolve/" + commit + "/";
                if (!request.Path.StartsWith(start, StringComparison.Ordinal)) return FakeServer.Reply(401, "application/json", "{\"error\":\"Invalid username or password.\"}");
                string file = request.Path.Substring(start.Length), body = file == "m.wrong.gguf" ? "wrong" : file == "m.Q4_K_S.gguf" ? "small" : content + (file.Contains("00001") ? "1" : file.Contains("00002") ? "2" : "");
                int status = 200;
                if (request.Range.Length > 0 && ranges)
                {
                    body = body.Substring(int.Parse(request.Range.Substring(6).TrimEnd('-')));
                    status = 206;
                }
                if (cuts > 0) { cuts--; request.Missing = body.Length - body.Length / 2; body = body.Substring(0, body.Length / 2); }
                return FakeServer.Reply(status, "application/octet-stream", body);
            }))
            try
            {
                HubLink.Site = server.Url;
                Func<string, HubListing> list = text => { var asked = new HubListing(HubLink.Read(text)); Wait(() => asked.IsDone); return asked; };
                Func<string, string> pick = text => { HubFile file = list(text).Pick(HubLink.Read(text)); return file == null ? null : file.Name; };
                HubListing found = list("a/b");
                string names = string.Join(",", found.Files.Select(file => file.Name + " " + file.Parts.Count).ToArray());
                Check("hub, files", found.Error == null && names == "m.Q4_K_S 1,m.wrong 1,m.Q4_K_M 1,m.i1-Q4_K_M 1,m.Q8_0-00001-of-00002 2,m.huge 1", names);
                Check("hub, labels", HubListing.Labels(found.Files)[0] == "Q4_K_S   0.00 GB" && HubListing.Labels(found.Files)[4] == "Q8_0   0.00 GB", string.Join(",", HubListing.Labels(found.Files).ToArray()));
                Check("hub, usual size", pick("a/b") == "m.Q4_K_M", pick("a/b"));
                Check("hub, size in the link", pick("hf.co/a/b:q4_k_s") == "m.Q4_K_S" && pick("hf.co/a/b:Q2") == null, pick("hf.co/a/b:Q2"));
                Check("hub, folder in the link", pick("hf.co/a/b/tree/main/big") == "m.Q8_0-00001-of-00002", "");
                Check("hub, second part in the link", pick("hf.co/a/b/blob/main/big/m.Q8_0-00002-of-00002.gguf") == "m.Q8_0-00001-of-00002", "");
                foreach (HubFile file in found.Files) Check("hub, link to " + file.Name, pick(HubLink.Read("a/b").To(file)) == file.Name, HubLink.Read("a/b").To(file));
                Check("hub, errors", list("a/nothing").Error == "HubNothing" && list("a/secret").Error == "HubGated" && list("a/none").Error == "HubNoFiles" && list("a/odd").Error == "HubOffline", list("a/odd").Error);

                Action<string> start = text => { HubLink link = HubLink.Read(text); Download.Start(link, found.Pick(link), found.Commit); };
                Func<string, bool> there = name => System.IO.File.Exists(System.IO.Path.Combine(models, name));
                Func<int> files = () => System.IO.Directory.GetFiles(models).Length;
                Func<string> state = () => Download.Current.Error + " " + Download.Current.Percent + " " + files();
                cuts = 2;
                start("a/b");
                Check("download, says so", Download.Explain("m.Q4_K_M") != null && Download.Explain("other") == null, Download.Explain("m.Q4_K_M"));
                Wait(() => !Download.IsRunning);
                Check("download, continues after a lost connection", Download.Current.HasSucceeded && Download.Current.Percent == 100 && files() == 1
                    && System.IO.File.ReadAllText(System.IO.Path.Combine(models, "m.Q4_K_M.gguf")) == content, state());
                Check("download, asks only for the rest", server.Requests.Count(request => request.Range.Length > 0) == 2, "");
                start("a/b"); Wait(() => !Download.IsRunning);
                Check("download, is there already", Download.Current.HasSucceeded && files() == 1, state());
                start("hf.co/a/b/blob/main/m.huge.gguf");
                Check("download, no space", !Download.IsRunning && Download.Current.Error == "HubNoSpace" && files() == 1 && Download.LinkFor("m.huge") == null, state());
                start("hf.co/a/b/tree/main/big"); Wait(() => !Download.IsRunning);
                Check("download, two parts", Download.Current.HasSucceeded && there("m.Q8_0-00001-of-00002.gguf") && there("m.Q8_0-00002-of-00002.gguf") && files() == 3, state());
                start("hf.co/a/b/blob/main/m.wrong.gguf"); Wait(() => !Download.IsRunning);
                Check("download, wrong checksum", Download.Current.Error == "HubDamaged" && !there("m.wrong.gguf") && files() == 4, state()); // the link stays

                // It was stopped earlier, and the server can or can't send only the rest.
                foreach (bool can in new[] { true, false })
                {
                    foreach (string file in System.IO.Directory.GetFiles(models)) System.IO.File.Delete(file);
                    ranges = can;
                    string link = HubLink.Read("a/b").To(found.Pick(HubLink.Read("a/b")));
                    System.IO.File.WriteAllText(System.IO.Path.Combine(models, "m.Q4_K_M.gguf.link"), link);
                    System.IO.File.WriteAllText(System.IO.Path.Combine(models, "m.Q4_K_M.gguf." + hash(content).Substring(0, 12) + ".part"), content.Substring(0, 200000));
                    System.IO.File.WriteAllText(System.IO.Path.Combine(models, "m.Q4_K_M.gguf.0123456789ab.part"), "an older version");
                    Check("download, remembers the link", Download.LinkFor("m.Q4_K_M") == link && Download.Explain("m.Q4_K_M") != null && Download.LinkFor("<|\"") == null && string.Join(",", Download.Unfinished().ToArray()) == "m.Q4_K_M", Download.LinkFor("m.Q4_K_M"));
                    start("a/b"); Wait(() => !Download.IsRunning);
                    Check("download, continued " + can, Download.Current.HasSucceeded && files() == 1 && new System.IO.FileInfo(System.IO.Path.Combine(models, "m.Q4_K_M.gguf")).Length == content.Length, state());
                }
                System.IO.File.WriteAllText(System.IO.Path.Combine(models, "m.Q4_K_S.gguf"), "something else");
                start("hf.co/a/b:Q4_K_S");
                Check("download, never replaces a file", Download.Current.Error == "HubExists" && System.IO.File.ReadAllText(System.IO.Path.Combine(models, "m.Q4_K_S.gguf")) == "something else", state());
            }
            finally { HubLink.Site = site; Download.Forget(); System.IO.Directory.Delete(folder, true); }
        }

        private static void Wait(Func<bool> done)
        {
            for (int i = 0; i < 1000 && !done(); i++) System.Threading.Thread.Sleep(10);
        }

        private static void BuiltIn()
        {
            foreach (var time in new Dictionary<string, int> { { "", 300 }, { "0", 1 }, { "0s", 1 }, { "5m", 300 }, { "1h30m", 5400 }, { "90", 90 }, { "1.5h", 5400 }, { "-1", -1 }, { "-1m", -1 }, { "soon", 300 } })
                Check("built-in, keep alive \"" + time.Key + "\"", BuiltInServer.Seconds(time.Key) == time.Value, BuiltInServer.Seconds(time.Key).ToString());
            string arguments = BuiltInServer.Arguments("My model", 8192, "5m", "temperature=0.8, num_gpu=20", 3000);
            Check("built-in, arguments", arguments.Contains("\"../models/My model.gguf\"") && arguments.Contains("--ctx-size 8192")
                && arguments.Contains("--fit-target 3000") && arguments.Contains("--gpu-layers 20") && arguments.Contains("--offline") && !arguments.Contains("temperature"), arguments);
            Check("built-in, layers left to the server", !BuiltInServer.Arguments("m", 8192, "", "", 1).Contains("gpu-layers"), "");
            Check("built-in, address", BuiltInServer.IsMeantBy(" Built-In ") && !BuiltInServer.IsMeantBy("http://built-in"), "");

            foreach (string name in new[] { "a.b-Q4", " a.b-Q4.gguf ", "\"C:\\my models\\a.b-Q4.GGUF\"", "/models/a.b-Q4.gguf" })
                Check("built-in, name " + name, BuiltInServer.NameOf(name) == "a.b-Q4", BuiltInServer.NameOf(name));

            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "jine-test-" + Guid.NewGuid().ToString("N"));
            string models = System.IO.Path.Combine(folder, "models");
            BuiltInServer.Folder = folder;
            try
            {
                Check("built-in, not installed", BuiltInServer.Find() == null && LookUp("built-in", "", "auto", "a").Models == null, "");
                string error = BuiltInServer.Prepare("a", "", 1, 1000, () => false);
                Check("built-in, says that it is missing", error != null && error.Contains("missing"), error);
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(folder, "llama"));
                System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.Combine(folder, "llama"), "llama-server.exe"), "");
                Check("built-in, no models yet", BuiltInServer.Find().Count == 0 && System.IO.Directory.Exists(models), "");
                error = BuiltInServer.Prepare("a", "", 1, 1000, () => false);
                Check("built-in, says that the model is missing", error != null && error.Contains("no model"), error);
                error = BuiltInServer.Prepare("<a>|\"", "x", 5, 1000, () => false);
                Check("built-in, a name that can't be a file", error != null && error.Contains("no model"), error);
                error = BuiltInServer.Prepare("a", "y", 4, 1000, () => false);
                Check("built-in, older settings give way", error != null && error.Contains("changed"), error);
                Gguf(models, "a", "model", "llama", 131072);
                Gguf(models, "eyes", "mmproj", "clip", 0);
                Gguf(models, "big-00001-of-00002", "model", "qwen3", 40960);
                Gguf(models, "big-00002-of-00002", "model", "qwen3", 40960);
                System.IO.File.WriteAllText(System.IO.Path.Combine(models, "broken.gguf"), "GG");
                ModelLookup found = LookUp("built-in", "", "auto", "a.gguf");
                string list = string.Join(",", found.Models.OrderBy(model => model.Name, StringComparer.Ordinal).Select(model => model.Name + " " + model.MaxContext + " " + model.CanChat).ToArray());
                Check("built-in, models", found.Api is BuiltInApi && list == "a 131072 True,big-00001-of-00002 40960 True,broken 0 False", list);
            }
            finally { System.IO.Directory.Delete(folder, true); }
        }

        /// <summary>The beginning of a model file, with a list and a number in front of what the mod looks for.</summary>
        private static void Gguf(string folder, string name, string type, string kind, int context)
        {
            using (var file = new System.IO.BinaryWriter(System.IO.File.Create(System.IO.Path.Combine(folder, name + ".gguf"))))
            {
                Action<string> text = value => { file.Write((ulong)value.Length); file.Write(value.ToCharArray()); };
                file.Write("GGUF".ToCharArray()); file.Write(3u); file.Write(0ul); file.Write(5ul);
                text("general.architecture"); file.Write(8u); text(kind);
                text("general.type"); file.Write(8u); text(type);
                text("general.tags"); file.Write(9u); file.Write(8u); file.Write(2ul); text("one"); text("two");
                text("general.sampling.temp"); file.Write(6u); file.Write(0.8f);
                text(kind + ".context_length"); file.Write(4u); file.Write((uint)context);
            }
        }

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
            foreach (string action in new[] { "OkusuriPsyche", "OdekakeGinga", "OdekakeHospital", "PlayMakeLove", "DarknessS1", "Unknown", "" })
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
                + "today: a talk at home.", days);

            foreach (string kind in new[] { "Zatudan", "Gamejikkyou", "Otakutalk", "Kaidan", "Imbouron", "PR", "Kaisetu", "Taiken", "Angel", "ASMR", "Hnahaisin", "Yamihaishin", "Darkness" })
                Check("every stream has a name", Persona.Name(kind + "_2") != null, kind);
            Check("the same button, but something else", Persona.Name("PlayIchatukuTalk") == "a talk at home" && Persona.Name("PlayIchatukuIchatuku") == "cuddling at home"
                && Persona.Name("Internet2chY12").StartsWith("reading") && Persona.Name("Internet2chY45").StartsWith("writing"), "");
            Check("vanity search and posting", Persona.Name("InternetPoketterF0Y3") == "searching for your own name online" && Persona.Name("InternetPoketterF1Y1") == "posting on Poketter", "");
            Check("titles", Persona.TitleId("Kaidan_3") == "Kaidan3_Chou001" && Persona.TitleId("Zatudan_1") == "Zatudan1_Chouten001" && Persona.TitleId("Otakutalk_2") == "Otaktalk2_Chou001", "");
            foreach (string action in new[] { "ASMR_1", "Yamihaishin_2", "Hnahaisin_1", "Darkness_1", "Otakutalk_4", "Kaisetu_4", "EntameGame", "" })
                Check("no title for this", Persona.TitleId(action) == null, action);
            string more = Persona.Fill("{doings}", new Situation
            {
                Language = LanguageType.EN, Day = 12, Doings = Doings(10, "Kaidan_1").Concat(Doings(11, "Kaidan_2", "PR_1")).ToList(),
                TitleOf = id => id == "Kaidan2_Chou001" ? "The \"Red\"\nRoom" : null, Suspended = true, FirstDate = "OdekakeSibuya"
            });
            Check("title, first date, suspension", more == "\n- What you two did lately: day 10: a stream about creepy internet stories; yesterday: a stream about creepy internet stories "
                + "called \"The 'Red' Room\", a sponsored stream.\n- Your first date with p-chan: a date in Sibuya.\n- Your channel is suspended because of a stream, so you can't stream tonight.", more);
            Check("no first date yet", Persona.Fill("{doings}", new Situation { Language = LanguageType.EN, Day = 2, FirstDate = "None" }) == "", "");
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
            diary("a day off", "Sleep Game Game", "3:Event_Rentan_Comeback001", 4, 2, "2 4 4");
            diary("a day off, and nothing has happened since", "Sleep", "3:Event_Rentan_Comeback001", 4, 0, "2");
            diary("the second day off", "Game", "2:Event_Rentan_Comeback001", 3, 1, "3");
            diary("a day off, and then she can't sleep", "Sleep Game Game", "3:Event_Rentan_Comeback001 3:Event_Nerarenai_Night001", 4, 1, "2 3 4");
            diary("she can't sleep after a day off, and nothing has happened since", "Sleep", "3:Event_Rentan_Comeback001 3:Event_Nerarenai_Night001", 3, 3, "2");
            diary("unknown gap", "Game", "", 3, 1, "unknown");
            var typed = new List<ChatLine> { new ChatLine { Day = 2, Text = "Event_Okiru_Night001", Source = "Event_Okiru_Night001", Typed = true } };
            Check("diary: the player can't fake an event", Diary.Days(new[] { "Game" }, action => 1, typed, 2, 1) != null, "");
            diary("wrong part of the day", "Game", "", 2, 2, "unknown");
        }

        // ---- StreamTalk ----

        private static void Streams()
        {
            foreach (string free in new[] { "Zatudan_Level1", "Gamejikkyou_Level4", "ASMR_Level2", "Otakutalk_Level3", "PR_Level4" })
                Check("the model may write in " + free, StreamTalk.FreeStream("Netatip_" + free) == free.Replace("Level", ""), StreamTalk.FreeStream("Netatip_" + free));
            foreach (string scripted in new[] { "Netatip_Zatudan_Level5", "Netatip_ASMR_Level3", "Netatip_Otakutalk_Level4", "Netatip_Kaisetu_Level4", "Netatip_Hnahaisin_Level1",
                "Netatip_Yamihaishin_Level2", "Netatip_Darkness_Level1", "Netatip_Angel_Level1", "Haishin_Day0", "haishin_horror_day1", "Ending_Happy", "TestScenario", "Netatip_Neu_Level1" })
                Check("nothing changes in " + scripted, StreamTalk.FreeStream(scripted) == null, StreamTalk.FreeStream(scripted));

            Tongue english = Tongue.Of(LanguageType.EN), japanese = Tongue.Of(LanguageType.JP);
            string viewers = StreamTalk.Viewers(english, "Taiken_1", "I \"tried\"\n it", 12345, new[] { "so\n cute", null, "" });
            Check("viewers' prompt", viewers.Contains("a stream where she tried something new called \"I 'tried' it\"") && viewers.Contains("12,345") && viewers.EndsWith("style:\nso cute")
                && viewers.IndexOf('{') < 0, viewers);
            string first = StreamTalk.AskViewers(english, (string)null, 1), later = StreamTalk.AskViewers(english, "Hey<br>you\nnerds", 3);
            Check("the stream begins", first.EndsWith("Write 1 comment.") && !first.Contains("says:"), first);
            Check("viewers react", later == "KAngel says: \"Hey you nerds\"\n\nWrite 3 comments.", later);

            var before = new[] { new Exchange { Comment = "a", Answer = "b" } };
            List<Message> question = StreamTalk.Question(english, "Taiken_1", "T", new[] { "one\ntwo", "three" }, before, "hello");
            Check("the player's comment comes last", string.Join(",", question.Select(message => message.Role)) == "system,user,assistant,user" && question[3].Content == "hello", "");
            Check("what she has said", question[0].Content.EndsWith("on air: \"one two three\"") && question[0].Content.Contains("a stream where you tried")
                && question[0].Content.IndexOf('{') < 0, question[0].Content);
            for (int i = 0; i < 50; i++) question.Insert(1, new Message(i % 2 == 0 ? "assistant" : "user", new string('x', 400)));
            StreamTalk.Shorten(question, 1500);
            Check("a long talk gets shorter", question.Count < 20 && question.Count % 2 == 0 && question[0].Role == "system" && question[1].Role == "user"
                && question[question.Count - 1].Content == "hello", question.Count + "");

            Action<string, int, string> wrap = (text, width, want) => Check("wrap " + Json.Quote(text), StreamTalk.Wrap(text, width) == want, Json.Quote(StreamTalk.Wrap(text, width)));
            wrap("short", 10, "short");
            wrap("exactly 10", 10, "exactly 10");
            wrap("one two three four", 10, "one two\nthree four");
            wrap("abcdefghijklmnop", 10, "abcdefghij\nklmnop");
            wrap("あいうえおか、きくけこさしすせ", 10, "あいうえおか、\nきくけこさしすせ");
            wrap("あいうえおかきくけこさし", 10, "あいうえおかきくけこ\nさし");
            wrap("123456789\ud83d\ude00abc", 10, "123456789\n\ud83d\ude00abc");
            wrap("a\nb c", 10, "a\nb c");
            wrap("", 10, "");

            foreach (Tongue tongue in new[] { english, japanese })
            {
                string note = StreamTalk.Note(tongue, new Exchange { Comment = "hello there", Answer = new string('w', 90) });
                Check("a note fits into JINE", note.Split('\n').All(line => line.Length <= 40), note);
                Check("a note can be read again", StreamTalk.ReadNote(note).StartsWith("(While Ame was live, her partner wrote in the stream chat: \"hello there\" Ame answered on air: \"www"), StreamTalk.ReadNote(note));
            }
            foreach (string other in new[] { null, "", "▶ live", "hello", "▶ lively\nx", "▶ live\nsomebody: x\nKAngel: y", "▶ live\np-chan: x" }) Check("not a note", StreamTalk.ReadNote(other) == null, other);

            foreach (LanguageType language in Enum.GetValues(typeof(LanguageType)))
            {
                List<string> said = new ReplyReader(language, 2, 60).Feed(Tongue.Of(language).Angel + ": \u304A\u306F\u3088\n");
                Check("her streamer name is not a part of what she says, " + language, string.Join("|", said) == "\u304A\u306F\u3088", string.Join("|", said));
            }

            var onlyStream = new Chapter(0);
            onlyStream.Lines.Add(new ChatLine { Day = 3, IsNote = true, FromStream = true, Text = "(...)", Source = "x" });
            Check("a day with nothing but the stream gets a note too", new Memories("none").Missing(new[] { onlyStream }).Count == 1, "");
            onlyStream.Lines[0].FromStream = false;
            Check("but not one with nothing but a summary", new Memories("none").Missing(new[] { onlyStream }).Count == 0, "");

            var spoken = new ReplyReader(LanguageType.EN, 2, 60);
            List<string> lines = spoken.Feed("KAngel: \"I'm SO happy, Nerd!\"\nIt's fine.\nMore\n");
            Check("what she says on air keeps its spelling", string.Join("|", lines) == "I'm SO happy, Nerd!|It's fine." && spoken.Full, string.Join("|", lines));
        }

        private static void Check(string name, bool ok, string detail)
        {
            if (ok) { _passed++; return; }
            _failed++;
            Console.WriteLine("FAILED " + name + "\n       " + detail);
        }
    }
}
