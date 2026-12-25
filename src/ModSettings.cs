using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Configuration;

namespace OllamaJine
{
    /// <summary>The settings, kept in a text file that is read again before every message.</summary>
    internal static class ModSettings
    {
        private static readonly string PromptFile = Path.Combine(Paths.ConfigPath, Plugin.Id + ".prompt.txt");
        private static readonly string OriginalPromptFile = Path.Combine(Paths.ConfigPath, Plugin.Id + ".prompt.original.txt");
        public static readonly string[] ThinkingLevels = { "default", "off", "on", "low", "medium", "high" };
        public const string DefaultUrl = "http://127.0.0.1:11434";
        public const int SmallestContext = 2048, LargestContext = 131072;
        private const int QuietAnswer = 600; // tokens; a tenth of that would do, but some models can't stop thinking
        public static readonly string MemoryFile = Path.Combine(Paths.ConfigPath, Plugin.Id + ".memories.txt");
        private static ConfigFile _file;

        public static ConfigEntry<string> Url, ApiKey, Kind, Model, Thinking, KeepAlive, MoreOptions;
        public static ConfigEntry<int> ContextSize, TimeoutSeconds, MaxBubbles;
        public static ConfigEntry<bool> ChangeStats, StreamChat;
        public static string Prompt = Persona.DefaultTemplate;

        public static void Load(ConfigFile file)
        {
            _file = file;
            Url = file.Bind("Server", "Url", DefaultUrl, "Where the model is running. For Ollama, that is " + DefaultUrl + ". Any server or service that works like OpenAI's is\n" +
                "fine as well, for example LM Studio, KoboldCpp, llama.cpp or OpenRouter. Their addresses often end with /v1.\n" +
                "Or write " + BuiltInServer.Address + " for the server that comes with the mod. Its models are .gguf files in the folder BepInEx/models.");
            ApiKey = file.Bind("Server", "ApiKey", "",
                "The API key, if the server needs one. It is not encrypted here, so remove it before you show this file to anybody.");
            Kind = file.Bind("Server", "Api", "auto",
                "How to talk to the server: ollama, openai, or auto to find out.");
            Model = file.Bind("Server", "Model", "", "The model that writes Ame's messages, by the name the server has for it.");
            Thinking = file.Bind("Server", "Thinking", "off",
                "Whether the model may think before it answers: off, on, low, medium, high, or default for the model's own setting.\n" +
                "Not every model can do it, and replies take much longer with it.");
            ContextSize = file.Bind("Server", "ContextSize", 8192, new ConfigDescription(
                "How much the model can read at once, in tokens. The larger it is, the more of the chat Ame remembers word for word, and\n" +
                "the more graphics memory the model needs. Other servers than Ollama and the built-in one have a setting of their own for this. Then this one\n" +
                "says how much of it the mod uses, so it should not be larger.",
                new AcceptableValueRange<int>(SmallestContext, LargestContext)));
            KeepAlive = file.Bind("Server", "KeepAlive", "",
                "How long the model stays in memory after a reply, for example 30m. -1 means for ever, and 0 not at all.\n" +
                "Empty means Ollama's own setting, normally 5 minutes, which is also what the built-in server does. Other servers don't know this setting.");
            MoreOptions = file.Bind("Server", "Options", "",
                "More options for the model, for example: temperature=0.8, top_p=0.9. Whatever is not listed here keeps the model's own setting.");
            TimeoutSeconds = file.Bind("Server", "TimeoutSeconds", 120, new ConfigDescription(
                "How long to wait for the model, including the time it takes to load.", new AcceptableValueRange<int>(5, 1800)));
            MaxBubbles = file.Bind("Chat", "MaxBubbles", 3, new ConfigDescription(
                "The most messages Ame sends in one reply.", new AcceptableValueRange<int>(1, 10)));
            ChangeStats = file.Bind("Chat", "ChangeStats", true,
                "Whether chatting changes Ame's Stress and Affection. Then the model gets a second, short question after each of her replies.");
            StreamChat = file.Bind("Chat", "StreamChat", true,
                "Whether the model also writes viewers' comments during streams, and Ame answers there when you write a comment yourself.");
            UpdatePrompt();
            Reload();
        }

        /// <summary>As long as the player hasn't changed the prompt, a new version of the mod brings its own.</summary>
        private static void UpdatePrompt()
        {
            try
            {
                if (File.Exists(PromptFile) && File.Exists(OriginalPromptFile) && File.ReadAllText(PromptFile) == File.ReadAllText(OriginalPromptFile))
                    File.WriteAllText(PromptFile, Persona.DefaultTemplate);
                File.WriteAllText(OriginalPromptFile, Persona.DefaultTemplate);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Can't update the prompt: " + e.Message);
            }
        }

        /// <summary>Reads both files again, so changes apply to the next message without restarting the game.</summary>
        public static void Reload()
        {
            try
            {
                if (File.Exists(_file.ConfigFilePath)) _file.Reload();
                if (!File.Exists(PromptFile)) File.WriteAllText(PromptFile, Persona.DefaultTemplate);
                Prompt = File.ReadAllText(PromptFile);
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Can't read the settings, so the previous ones stay in use: " + e.Message);
            }
        }

        /// <summary>Keeps what the player has chosen in the settings window.</summary>
        public static void Save(string url, string apiKey, string model, int contextSize, string keepAlive, string thinking, bool changeStats, bool streamChat)
        {
            _file.SaveOnConfigSet = false; // or it would write the file for each of them
            Url.Value = url;
            ApiKey.Value = apiKey;
            Model.Value = model;
            ContextSize.Value = contextSize;
            KeepAlive.Value = keepAlive;
            Thinking.Value = thinking;
            ChangeStats.Value = changeStats;
            StreamChat.Value = streamChat;
            _file.SaveOnConfigSet = true;
            _file.Save();
        }

        /// <summary>What is left of the context for instructions and conversation. The rest is for the model's reply and its thoughts.</summary>
        public static int TokensToRead { get { return Server.Context - (ThinkingLevel == "off" && !Server.Api.ThinksAnyway(Model.Value.Trim()) ? Math.Min(1000, Server.Context / 4) : Server.Context / 2); } }

        /// <summary>The same for questions whose answers the player doesn't get to see. They are asked without thinking.</summary>
        public static int TokensToAsk { get { return Server.Context - QuietAnswer; } }

        /// <summary>The request for one of Ame's replies.</summary>
        /// <param name="more">Whether another request follows.</param>
        public static ChatRequest Request(IList<Message> messages, bool more)
        {
            return new ChatRequest
            {
                Model = Model.Value.Trim(), Messages = messages, Think = ThinkingLevel, KeepAlive = Keep(more), Options = Options(),
                Room = Room(messages)
            };
        }

        /// <summary>For what happens during a stream: there is no time to think.</summary>
        public static ChatRequest StreamRequest(IList<Message> messages)
        {
            ChatRequest request = Request(messages, true);
            request.Think = "off";
            return request;
        }

        /// <summary>A request whose answer the player doesn't get to see.</summary>
        /// <param name="format">A JSON schema for the answer, or null.</param>
        /// <param name="more">Whether another request follows.</param>
        public static ChatRequest QuietRequest(IList<Message> messages, string format, bool more)
        {
            // Ollama loads the model again if any of the other options changes.
            Dictionary<string, string> options = Options();
            options["temperature"] = "0";
            options["num_predict"] = QuietAnswer.ToString(CultureInfo.InvariantCulture);
            return new ChatRequest { Model = Model.Value.Trim(), Messages = messages, KeepAlive = Keep(more), Options = options, Format = format, Quiet = true, Room = Room(messages) };
        }

        private static int Room(IList<Message> messages) { return Server.Context - messages.Sum(message => ChatLog.Tokens(message.Content)); }

        private static string Keep(bool more)
        {
            string time = KeepAlive.Value.Trim();
            return more && Regex.IsMatch(time, "^[0.]+[a-z]*$") ? "1m" : time; // it would have to be loaded again right away
        }

        /// <summary>"ollama", "openai" or "auto".</summary>
        public static string ApiKind { get { return Kind.Value.Trim().ToLowerInvariant(); } }

        private static Dictionary<string, string> Options()
        {
            var options = new Dictionary<string, string>
            {
                { "num_ctx", Server.Context.ToString(CultureInfo.InvariantCulture) },
                { "num_predict", "4000" } // only a safety net; replies normally end long before
            };
            if (Server.Layers != null) options["num_gpu"] = Server.Layers.Value.ToString(CultureInfo.InvariantCulture);
            foreach (string option in MoreOptions.Value.Split(','))
            {
                string[] pair = option.Split('=');
                double number;
                if (pair.Length == 2 && double.TryParse(pair[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                    options[pair[0].Trim()] = number.ToString("R", CultureInfo.InvariantCulture);
                else if (option.Trim().Length > 0)
                    Plugin.Log.LogWarning("Ignored in the Options setting, because it is not of the form name=number: " + option.Trim());
            }
            return options;
        }

        /// <summary>One of <see cref="ThinkingLevels"/>.</summary>
        public static string ThinkingLevel
        {
            get
            {
                string level = Thinking.Value.Trim().ToLowerInvariant();
                if (level == "true") return "on";
                if (Array.IndexOf(ThinkingLevels, level) >= 0) return level;
                if (level != "false" && level != "")
                    Plugin.Log.LogWarning("Thinking is off, because the setting \"" + level + "\" is none of: " + string.Join(", ", ThinkingLevels));
                return "off";
            }
        }
    }
}
