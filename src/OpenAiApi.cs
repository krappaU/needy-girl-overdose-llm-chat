using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OllamaJine
{
    /// <summary>
    /// The language of OpenAI, which many servers speak with an accent of their own. What one of them needs, the next one refuses.
    /// So the first request is a guess, and after each refusal, the next one leaves something out until the server is content.
    /// </summary>
    internal class OpenAiApi : Api
    {
        /// <summary>What a server doesn't want for one of its models.</summary>
        private sealed class Accent
        {
            public bool NoExtras;             // the names some local servers have for the switch that turns thinking off
            public bool OtherLimit;           // max_completion_tokens instead of max_tokens
            public bool NoSampling;           // temperature and the like
            public int Format;                // 0 = a schema, 1 = any JSON, 2 = nothing; the question asks for JSON in any case
            public readonly Dictionary<string, int> Effort = new Dictionary<string, int>(); // for each setting: how many of its names have been refused
        }

        private const int AnswerWithThoughts = 4000; // tokens
        private static readonly Dictionary<string, Accent> Accents = new Dictionary<string, Accent>();

        private readonly bool _near;

        public OpenAiApi(string url, string key) : base(url, key) { _near = IsNear(url); }

        public override string Name
        {
            get
            {
                Uri uri;
                return Uri.TryCreate(Url, UriKind.Absolute, out uri) && !uri.IsLoopback ? uri.Host : "The server";
            }
        }
        public override string ChatPath { get { return "/chat/completions"; } }
        public override string ModelsPath { get { return "/models"; } }
        public override bool StopsAtOnce { get { return true; } }

        private Accent Of(string model)
        {
            Accent accent;
            string key = Url + " " + model;
            if (!Accents.TryGetValue(key, out accent)) Accents[key] = accent = new Accent();
            return accent;
        }

        /// <summary>The names for a level of thinking, the best one first. After the last one, the setting isn't sent at all.</summary>
        private static string[] Efforts(string think)
        {
            return think == "off" ? new[] { "none", "low" } : think == "on" ? new[] { "medium" } : think == "default" ? new string[0] : new[] { think };
        }

        private static string Effort(string think, Accent accent)
        {
            int refused;
            accent.Effort.TryGetValue(think, out refused);
            return Efforts(think).Skip(refused).FirstOrDefault();
        }

        public override bool ThinksAnyway(string model)
        {
            lock (Accents) return Effort("off", Of(model)) != "none";
        }

        /// <summary>The options that mean the same here. Everything that starts with "num_" only exists in Ollama.</summary>
        private static List<KeyValuePair<string, string>> Sampling(ChatRequest request)
        {
            return request.Options.Where(option => !option.Key.StartsWith("num_", StringComparison.Ordinal)).ToList();
        }

        public override string BuildBody(ChatRequest request)
        {
            lock (Accents)
            {
                Accent accent = Of(request.Model);
                StringBuilder body = Begin(request, !request.Quiet); // some can't stream an answer that has to follow a schema
                string effort = Effort(request.Think, accent), limit;
                int most;
                if (request.Options.TryGetValue("num_predict", out limit) && int.TryParse(limit, NumberStyles.Integer, CultureInfo.InvariantCulture, out most) && most > 0)
                {
                    // Thoughts count as well, and here the model may think although it shouldn't.
                    if (request.Think == "off" && effort != "none") most = AnswerWithThoughts;
                    most = Math.Min(most, Math.Max(100, request.Room)); // some servers refuse if it could be too much together with the chat
                    body.Append(accent.OtherLimit ? ",\"max_completion_tokens\":" : ",\"max_tokens\":").Append(most.ToString(CultureInfo.InvariantCulture));
                }
                if (effort != null) body.Append(",\"reasoning_effort\":").Append(Json.Quote(effort));
                if (_near && request.Think == "off" && !accent.NoExtras) body.Append(",\"enable_thinking\":false,\"chat_template_kwargs\":{\"enable_thinking\":false}");
                if (!accent.NoSampling) foreach (var option in Sampling(request)) body.Append(',').Append(Json.Quote(option.Key)).Append(':').Append(option.Value);
                if (request.Format != null && accent.Format == 0)
                    body.Append(",\"response_format\":{\"type\":\"json_schema\",\"json_schema\":{\"name\":\"answer\",\"strict\":true,\"schema\":").Append(request.Format).Append("}}");
                else if (request.Format != null && accent.Format == 1) body.Append(",\"response_format\":{\"type\":\"json_object\"}");
                return End(body, request);
            }
        }

        public override bool Adapt(ChatRequest request, int status, string answer)
        {
            if (status != 400 && status != 422) return false;
            if (Regex.IsMatch(answer, @"exceed_context|context_length|context (length|size|window)", RegexOptions.IgnoreCase)) return false; // the chat is too long

            Func<string, bool> named = words => Regex.IsMatch(answer, words, RegexOptions.IgnoreCase);
            lock (Accents)
            {
                Accent accent = Of(request.Model);
                List<KeyValuePair<string, string>> sampling = Sampling(request);
                bool extras = _near && request.Think == "off" && !accent.NoExtras, effort = Effort(request.Think, accent) != null,
                    samples = sampling.Count > 0 && !accent.NoSampling, format = request.Format != null && accent.Format < 2;

                // Most servers name what they don't like. For the others, it is trial and error.
                if (extras && named("enable_thinking|chat_template_kwargs")) accent.NoExtras = true;
                else if (!accent.OtherLimit && named("max_tokens|max_completion_tokens")) accent.OtherLimit = true;
                else if (effort && named("reasoning|thinking|effort")) Refuse(request, accent);
                else if (samples && sampling.Any(option => named(Regex.Escape(option.Key)))) accent.NoSampling = true;
                else if (format && named("response_format|json|schema|structured|grammar")) accent.Format++;
                else if (extras) accent.NoExtras = true;
                else if (format) accent.Format++;
                else if (effort) Refuse(request, accent);
                else if (samples) accent.NoSampling = true;
                else if (!accent.OtherLimit) accent.OtherLimit = true;
                else
                {
                    Accents.Remove(Url + " " + request.Model); // none of it has helped, so it must have been something else
                    return false;
                }
                return true;
            }
        }

        private static void Refuse(ChatRequest request, Accent accent)
        {
            int refused;
            accent.Effort.TryGetValue(request.Think, out refused);
            accent.Effort[request.Think] = refused + 1;
        }

        public override string ReadPiece(object json, out string end)
        {
            end = null;
            var choices = Json.Get(json, "choices") as List<object>;
            if (choices == null || choices.Count == 0) return ""; // only numbers for the bill
            end = Json.Get(choices[0], "finish_reason") as string;
            if (end == "") end = null;
            object content = Json.Get(choices[0], "delta", "content") ?? Json.Get(choices[0], "message", "content");
            var parts = content as List<object>; // text and thoughts; other servers have a field of its own for thoughts
            return parts == null ? content as string ?? ""
                : string.Concat(parts.Where(part => Equals(Json.Get(part, "type"), "text")).Select(part => Json.Get(part, "text") as string ?? "").ToArray());
        }

        public override List<ModelInfo> ReadModels(string json)
        {
            object answer = Json.Parse(json);
            var list = (Json.Get(answer, "data") ?? answer) as List<object>;
            if (list == null) throw new FormatException();
            return list.Where(entry => Json.Get(entry, "id") is string).Select(entry =>
            {
                string name = (string)Json.Get(entry, "id");
                var model = new ModelInfo { Name = name, CanChat = !Regex.IsMatch(name, "embed|whisper|tts|dall-e|moderation|rerank|image|transcribe", RegexOptions.IgnoreCase) };
                foreach (string[] path in new[] { new[] { "meta", "n_ctx" }, new[] { "context_length" }, new[] { "max_model_len" }, new[] { "context_window" }, new[] { "max_context_length" } })
                    if (model.MaxContext == 0) model.MaxContext = ModelInfo.Number(Json.Get(entry, path));
                return model;
            }).ToList();
        }
    }
}
