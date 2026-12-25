using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;

namespace OllamaJine
{
    /// <summary>One entry of the conversation that is sent to the model.</summary>
    internal struct Message
    {
        public string Role;
        public string Content;
        public Message(string role, string content) { Role = role; Content = content; }
    }

    /// <summary>What a model is asked, no matter on which kind of server it runs.</summary>
    internal sealed class ChatRequest
    {
        public string Model;
        public IList<Message> Messages;
        public string Think = "off";       // or "on", "low", "medium", "high", or "default" to leave it to the model
        public string KeepAlive = "";      // a time such as "30m", a number of seconds (-1 = for ever), or empty for the server's own setting
        public string Format;              // a JSON schema that the answer has to follow, or null
        public bool Quiet;                 // the player doesn't get to see the answer, so it is only of use as a whole
        public int Room = int.MaxValue;    // tokens that the messages leave free in the context
        public IDictionary<string, string> Options = new Dictionary<string, string>(); // by Ollama's names; the values are JSON already
    }

    /// <summary>
    /// The language of a server. There are two of them: Ollama has one of its own, and nearly all others, from llama.cpp to the
    /// services on the internet, speak the one of OpenAI.
    /// </summary>
    internal abstract class Api
    {
        public readonly string Url;  // without a slash at the end
        public readonly string Key;  // the player's API key, or empty

        protected Api(string url, string key)
        {
            Url = url;
            Key = key;
        }

        /// <summary>What to call the server in messages to the player.</summary>
        public abstract string Name { get; }
        public abstract string ChatPath { get; }
        public abstract string ModelsPath { get; }

        /// <summary>
        /// Whether to close the connection when a request is dropped before the answer has begun. Ollama would then stop loading
        /// the model, and start all over again for the next request.
        /// </summary>
        public abstract bool StopsAtOnce { get; }

        /// <summary>Comes before every request, on the request's own thread. Returns what is in the way, or null.</summary>
        public virtual string Prepare(int timeoutMs, Func<bool> cancelled) { return null; }

        /// <summary>The connection was lost before anything has arrived. Returns true if the request should be sent once more.</summary>
        public virtual bool TryAgain() { return false; }

        /// <summary>A request has been answered as it should be.</summary>
        public virtual void Answered() { }

        public abstract string BuildBody(ChatRequest request);

        /// <summary>Reads a part of the answer to a chat request, or all of it.</summary>
        /// <param name="end">Why the model has stopped, or null if it goes on.</param>
        /// <returns>The new text, which may be empty.</returns>
        public abstract string ReadPiece(object json, out string end);

        /// <summary>Reads the list of models. Throws a <see cref="FormatException"/> if it is something else.</summary>
        public abstract List<ModelInfo> ReadModels(string json);

        /// <summary>The server has refused a request. Returns true if it is worth sending it again, because it will look different now.</summary>
        public virtual bool Adapt(ChatRequest request, int status, string answer) { return false; }

        /// <summary>Whether the model is known to think even if it shouldn't. Then its answers need more room.</summary>
        public virtual bool ThinksAnyway(string model) { return false; }

        /// <summary>The ways to talk to the server at this address, the most likely one first.</summary>
        /// <param name="kind">"ollama", "openai", or anything else to find out.</param>
        public static List<Api> Candidates(string url, string key, string kind)
        {
            url = url.Trim();
            key = key.Trim();
            string full = (url.Contains("://") ? url : "http://" + url).TrimEnd('/');
            foreach (string end in new[] { "/chat/completions", "/models" }) // the services' own pages often show the whole address
                if (full.EndsWith(end, StringComparison.OrdinalIgnoreCase)) full = full.Substring(0, full.Length - end.Length);

            Uri uri;
            bool path = Uri.TryCreate(full, UriKind.Absolute, out uri) && uri.AbsolutePath.Trim('/').Length > 0;
            bool v1 = path && uri.AbsolutePath.TrimEnd('/').EndsWith("/v1", StringComparison.OrdinalIgnoreCase);
            var openAi = new OpenAiApi(path ? full : full + "/v1", key);
            if (kind == "openai") return new List<Api> { openAi };
            if (kind == "ollama") return new List<Api> { new OllamaApi(full, key) };
            if (!v1) return new List<Api> { new OllamaApi(full, key), openAi };
            // Ollama speaks both languages, but only its own one knows the size of the context and the graphics card.
            return IsOnThisComputer(full) ? new List<Api> { new OllamaApi(full.Substring(0, full.Length - 3), key), openAi } : new List<Api> { openAi };
        }

        public static bool IsOnThisComputer(string url)
        {
            Uri uri;
            return Uri.TryCreate(url, UriKind.Absolute, out uri) && uri.IsLoopback;
        }

        /// <summary>Whether the server is on this computer or in the same network, and not somewhere on the internet.</summary>
        public static bool IsNear(string url)
        {
            Uri uri;
            if (!Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (uri.IsLoopback) return true;
            IPAddress address;
            if (!IPAddress.TryParse(uri.Host.Trim('[', ']'), out address))
                return uri.Host.Length > 0 && (uri.Host.IndexOf('.') < 0 || uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) || uri.Host.EndsWith(".lan", StringComparison.OrdinalIgnoreCase));
            byte[] part = address.GetAddressBytes();
            if (part.Length != 4) return (part[0] & 0xfe) == 0xfc || part[0] == 0xfe && (part[1] & 0xc0) == 0x80;
            return part[0] == 10 || part[0] == 172 && part[1] >= 16 && part[1] < 32 || part[0] == 192 && part[1] == 168 || part[0] == 169 && part[1] == 254;
        }

        /// <summary>What a server says is wrong, or null. Every server puts it somewhere else.</summary>
        public static string ErrorIn(object json)
        {
            var list = json as List<object>;
            if (list != null) return list.Count == 0 ? null : ErrorIn(list[0]);
            foreach (string[] path in new[] { new[] { "error", "message" }, new[] { "error" }, new[] { "detail", "msg" }, new[] { "detail" }, new[] { "msg" } })
            {
                object found = Json.Get(json, path);
                var several = found as List<object>;
                if (several != null) return ErrorIn(several);
                if (found is string && ((string)found).Length > 0) return (string)found;
            }
            return Json.Get(json, "error") == null ? null : "unknown error";
        }

        protected static StringBuilder Begin(ChatRequest request, bool stream)
        {
            return new StringBuilder("{\"model\":").Append(Json.Quote(request.Model)).Append(",\"stream\":").Append(stream ? "true" : "false");
        }

        protected static string End(StringBuilder body, ChatRequest request)
        {
            return body.Append(",\"messages\":[").Append(string.Join(",", request.Messages.Select(message =>
                "{\"role\":" + Json.Quote(message.Role) + ",\"content\":" + Json.Quote(message.Content) + "}").ToArray())).Append("]}").ToString();
        }
    }

    /// <summary>Ollama's own language.</summary>
    internal sealed class OllamaApi : Api
    {
        public OllamaApi(string url, string key) : base(url, key) { }

        public override string Name { get { return "Ollama"; } }
        public override string ChatPath { get { return "/api/chat"; } }
        public override string ModelsPath { get { return "/api/tags"; } }
        public override bool StopsAtOnce { get { return false; } }

        public override string BuildBody(ChatRequest request)
        {
            StringBuilder body = Begin(request, true);
            if (request.Think == "off") body.Append(",\"think\":false");
            else if (request.Think == "on") body.Append(",\"think\":true");
            else if (request.Think != "default") body.Append(",\"think\":").Append(Json.Quote(request.Think));
            long seconds;
            if (long.TryParse(request.KeepAlive, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out seconds))
                body.Append(",\"keep_alive\":").Append(seconds.ToString(CultureInfo.InvariantCulture)); // as text, Ollama would insist on a unit
            else if (!string.IsNullOrEmpty(request.KeepAlive)) body.Append(",\"keep_alive\":").Append(Json.Quote(request.KeepAlive));
            if (request.Format != null) body.Append(",\"format\":").Append(request.Format);
            body.Append(",\"options\":{").Append(string.Join(",", request.Options.Select(option => Json.Quote(option.Key) + ":" + option.Value).ToArray())).Append('}');
            return End(body, request);
        }

        public override string ReadPiece(object json, out string end)
        {
            end = Equals(Json.Get(json, "done"), true) ? Json.Get(json, "done_reason") as string ?? "stop" : null;
            return Json.Get(json, "message", "content") as string ?? "";
        }

        public override List<ModelInfo> ReadModels(string json)
        {
            List<ModelInfo> models = ModelInfo.ReadList(json);
            // KoboldCpp pretends to be Ollama, but its other language works better.
            if (models == null || models.Any(model => model.Name.StartsWith("koboldcpp", StringComparison.OrdinalIgnoreCase))) throw new FormatException();
            return models;
        }
    }
}
