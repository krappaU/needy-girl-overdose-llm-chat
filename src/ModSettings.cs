using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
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

        public static ConfigEntry<string> Url, Model, Thinking, KeepAlive, MoreOptions;
        public static ConfigEntry<int> ContextSize, TimeoutSeconds, MaxBubbles;
        public static ConfigEntry<bool> ChangeStats;
        public static string Prompt = Persona.DefaultTemplate;

        public static void Load(ConfigFile file)
        {
            _file = file;
            Url = file.Bind("Ollama", "Url", DefaultUrl, "Where Ollama is running.");
            Model = file.Bind("Ollama", "Model", "", "The model that writes Ame's messages, as listed by \"ollama list\".");
            Thinking = file.Bind("Ollama", "Thinking", "off",
                "Whether the model may think before it answers: off, on, low, medium, high, or default for the model's own setting.\n" +
                "Not every model can do it, and replies take much longer with it.");
            ContextSize = file.Bind("Ollama", "ContextSize", 8192, new ConfigDescription(
                "Context window in tokens (num_ctx). The larger it is, the more of the chat Ame remembers word for word, and the more\n" +
                "graphics memory the model needs.",
                new AcceptableValueRange<int>(SmallestContext, LargestContext)));
            KeepAlive = file.Bind("Ollama", "KeepAlive", "",
                "How long the model stays in memory after a reply, for example 30m. -1 means for ever, and 0 not at all.\n" +
                "Empty means Ollama's own setting, normally 5 minutes.");
            MoreOptions = file.Bind("Ollama", "Options", "",
                "More options for the model, for example: temperature=0.8, top_p=0.9. Whatever is not listed here keeps the model's own setting.");
            TimeoutSeconds = file.Bind("Ollama", "TimeoutSeconds", 120, new ConfigDescription(
                "How long to wait for the model, including the time it takes to load.", new AcceptableValueRange<int>(5, 1800)));
            MaxBubbles = file.Bind("Chat", "MaxBubbles", 3, new ConfigDescription(
                "The most messages Ame sends in one reply.", new AcceptableValueRange<int>(1, 10)));
            ChangeStats = file.Bind("Chat", "ChangeStats", true,
                "Whether chatting changes Ame's Stress and Affection. Then the model gets a second, short question after each of her replies.");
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
        public static void Save(string url, string model, int contextSize, string keepAlive, string thinking, bool changeStats)
        {
            _file.SaveOnConfigSet = false; // or it would write the file for each of them
            Url.Value = url;
            Model.Value = model;
            ContextSize.Value = contextSize;
            KeepAlive.Value = keepAlive;
            Thinking.Value = thinking;
            ChangeStats.Value = changeStats;
            _file.SaveOnConfigSet = true;
            _file.Save();
        }

        /// <summary>What is left of the context for instructions and conversation. The rest is for the model's reply and its thoughts.</summary>
        public static int TokensToRead { get { return ContextSize.Value - (ThinkingLevel == "off" ? Math.Min(1000, ContextSize.Value / 4) : ContextSize.Value / 2); } }

        /// <summary>The same for questions whose answers the player doesn't get to see. They are asked without thinking.</summary>
        public static int TokensToAsk { get { return ContextSize.Value - QuietAnswer; } }

        /// <summary>The request for one of Ame's replies.</summary>
        /// <param name="more">Whether another request follows.</param>
        public static string BuildBody(IList<OllamaCall.Message> messages, bool more)
        {
            return BuildBody(messages, ThinkingLevel, more, null, Options());
        }

        /// <summary>A request whose answer the player doesn't get to see.</summary>
        /// <param name="format">A JSON schema for the answer, or null.</param>
        /// <param name="more">Whether another request follows.</param>
        public static string BuildQuietBody(IList<OllamaCall.Message> messages, string format, bool more)
        {
            // Ollama loads the model again if any of the other options changes.
            Dictionary<string, string> options = Options();
            options["temperature"] = "0";
            options["num_predict"] = QuietAnswer.ToString(CultureInfo.InvariantCulture);
            return BuildBody(messages, "off", more, format, options);
        }

        private static string BuildBody(IList<OllamaCall.Message> messages, string think, bool more, string format, Dictionary<string, string> options)
        {
            string keepAlive = KeepAlive.Value.Trim();
            if (more && Regex.IsMatch(keepAlive, "^[0.]+[a-z]*$")) keepAlive = "1m"; // it would have to be loaded again right away
            return OllamaCall.BuildBody(Model.Value.Trim(), think, keepAlive, messages, options, format);
        }

        private static Dictionary<string, string> Options()
        {
            var options = new Dictionary<string, string>
            {
                { "num_ctx", ContextSize.Value.ToString(CultureInfo.InvariantCulture) },
                { "num_predict", "4000" } // only a safety net; replies normally end long before
            };
            if (GraphicsMemory.Layers != null) options["num_gpu"] = GraphicsMemory.Layers.Value.ToString(CultureInfo.InvariantCulture);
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
