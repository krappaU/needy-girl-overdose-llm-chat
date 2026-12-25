using System;
using System.Collections.Generic;
using System.Linq;

namespace OllamaJine
{
    /// <summary>What the server says about one of its models. Some say very little, so everything but the name can be missing.</summary>
    internal sealed class ModelInfo
    {
        public string Name;
        public bool CanChat = true;
        public bool? CanThink;
        public int MaxContext;               // 0 if unknown
        public double Megabytes;             // 0 if unknown
        public int Layers;                   // 0 if unknown; without the last one, which writes the answer
        public double BytesPerToken;         // what the context takes in addition; 0 if unknown
        public List<string> ThinkingLevels;  // as in the settings; null if unknown

        /// <summary>Reads the answer to /api/tags. Null if it comes from something else than Ollama.</summary>
        public static List<ModelInfo> ReadList(string json)
        {
            object answer = Json.Parse(json);
            var known = answer as Dictionary<string, object>;
            if (known == null || !known.ContainsKey("models")) return null;
            var models = new List<ModelInfo>();
            foreach (object entry in known["models"] as List<object> ?? new List<object>())
            {
                var model = new ModelInfo { Name = Json.Get(entry, "name") as string ?? "" };
                model.ReadCapabilities(entry);
                model.MaxContext = Number(Json.Get(entry, "details", "context_length"));
                model.Megabytes = (Json.Get(entry, "size") as double? ?? 0) / (1024 * 1024);
                models.Add(model);
            }
            return models;
        }

        /// <summary>Reads the answer to /api/show.</summary>
        public void ReadDetails(string json)
        {
            object details = Json.Parse(json);
            ReadCapabilities(details);
            string kind = Json.Get(details, "model_info", "general.architecture") as string;
            MaxContext = Math.Max(MaxContext, Number(Json.Get(details, "model_info", kind + ".context_length")));
            Layers = Number(Json.Get(details, "model_info", kind + ".block_count"));
            BytesPerToken = ReadBytesPerToken(Json.Get(details, "model_info"), kind, Layers);
            var levels = Json.Get(details, "thinking", "values") as List<object>;
            if (levels != null) ThinkingLevels = levels.Select(level => Equals(level, true) ? "on" : Equals(level, false) ? "off" : level as string).ToList();
        }

        private void ReadCapabilities(object from)
        {
            var capabilities = Json.Get(from, "capabilities") as List<object>;
            if (capabilities == null) return;
            CanChat = capabilities.Contains("completion");
            CanThink = capabilities.Contains("thinking");
        }

        /// <summary>
        /// Each layer keeps some numbers of two bytes for every token in the context. In many models, that is only true for a part
        /// of the layers, and the others look back a little or keep a summary, which takes next to nothing.
        /// </summary>
        private static double ReadBytesPerToken(object info, string kind, int layers)
        {
            Func<string, object> get = name => Json.Get(info, kind + "." + name);
            object heads = get("attention.head_count_kv"); // one number for all layers, or one for each
            var eachHeads = heads as List<object>;
            var small = (get("attention.sliding_window_pattern") ?? get("attention.recurrent_layers")) as List<object>;
            double sum = 0;
            for (int i = 0; i < layers; i++)
                if (small == null || i >= small.Count || !Equals(small[i], true))
                    sum += Number(eachHeads == null ? heads : i < eachHeads.Count ? eachHeads[i] : null);
            int interval = Number(get("full_attention_interval"));
            if (small == null && interval > 1) sum /= interval;
            else if (small == null && get("attention.sliding_window") != null) sum /= 2;

            double numbers = Number(get("attention.key_length")) + Number(get("attention.value_length"));
            if (numbers == 0) numbers = 2.0 * Number(get("embedding_length")) / Math.Max(1, Number(get("attention.head_count")));
            return sum * numbers * 2;
        }

        public static int Number(object json)
        {
            return json is double ? (int)Math.Min((double)json, int.MaxValue) : 0;
        }

        /// <summary>How many of the layers fit on a graphics card that also has to draw the game and the desktop. Null if all of them do.</summary>
        /// <param name="card">The card's memory in megabytes.</param>
        /// <param name="context">The size of the context in tokens.</param>
        public int? LayersBesideTheGame(int card, int context)
        {
            // The game and a desktop with a few programs take 2 to 4 GB, and Ollama itself up to 1 GB, in addition to the model and
            // its context. With less than 4 GB, the game runs on a graphics chip that no model would use anyway.
            double room = Math.Max(0.7 * card, card - 5000) - 1000;
            double size = Megabytes + BytesPerToken * context / (1024 * 1024);
            if (card < 4000 || Layers == 0 || Megabytes == 0 || size <= room) return null;
            return (int)((Layers + 1) * room / size);
        }

        /// <summary>The model with this name. As in Ollama, a name without a tag can also mean the one that is tagged "latest".</summary>
        public static ModelInfo Find(List<ModelInfo> models, string name)
        {
            ModelInfo exact = models.Find(model => string.Equals(model.Name, name, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;
            if (name.IndexOf(':', name.LastIndexOf('/') + 1) < 0) name += ":latest";
            return models.Find(model => string.Equals(model.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>Finds out what kind of server there is, which models it has, and in Ollama's case also the details of the chosen one.</summary>
    internal sealed class ModelLookup
    {
        private const int TimeoutMs = 4000, TimeoutMsOnline = 10000;

        private readonly List<Api> _candidates;
        private readonly string _chosen;
        private ModelInfo _asked;     // the model whose details have been asked for
        private ServerCall _call;
        private Api _asking;          // the language of this call

        /// <summary>How to talk to the server. Only a guess as long as there are no models.</summary>
        public Api Api { get; private set; }

        /// <summary>Null if there is no server for language models at this address, or if it hasn't answered yet.</summary>
        public List<ModelInfo> Models { get; private set; }

        /// <summary>There is a server, but it wants another API key.</summary>
        public bool NeedsKey { get; private set; }

        /// <summary>Ollama has the model, but didn't say how large it is. So it is worth asking again.</summary>
        public bool Incomplete { get; private set; }

        /// <param name="kind">See <see cref="Api.Candidates"/>.</param>
        public ModelLookup(string url, string key, string kind, string chosen)
        {
            _chosen = chosen;
            if (BuiltInServer.IsMeantBy(url)) // it doesn't have to run for this
            {
                chosen = _chosen = BuiltInServer.NameOf(chosen);
                Models = BuiltInServer.Find();
                Api = BuiltInServer.Api(chosen, 0, "", "");
                return;
            }
            _candidates = Api.Candidates(url, key, kind);
            Api = _candidates[0];
            AskNext();
        }

        private int Timeout { get { return Api.IsNear(Api.Url) ? TimeoutMs : TimeoutMsOnline; } }

        private void AskNext()
        {
            Api next = _candidates[0];
            _candidates.RemoveAt(0);
            _call = ServerCall.Query(next, next.ModelsPath, null, Timeout);
            _asking = next;
        }

        /// <summary>Call this once per frame. Returns true when there is nothing more to come.</summary>
        public bool Update()
        {
            if (_call == null) return true;
            string answer, error;
            if (!_call.ReadAll(out answer, out error)) return false;

            int status = _call.Status;
            _call = null;
            if (_asked != null)
            {
                Incomplete = error != null;
                try { if (error == null) _asked.ReadDetails(answer); } catch (FormatException) { Incomplete = true; }
                return true;
            }
            try { if (error == null) Models = _asking.ReadModels(answer); } catch (FormatException) { } // something else has answered
            if (Models == null)
            {
                NeedsKey = status == 401 || status == 403;
                if (NeedsKey) Api = _asking;
                if (status == 0 || _candidates.Count == 0) return true; // nobody is there, so it is no use trying it in the other language
                bool notThere = error == null || status == 404;
                AskNext();
                if (notThere && !NeedsKey) Api = _asking; // it isn't Ollama, so the other language is the better guess
                return false;
            }

            NeedsKey = false;
            Api = _asking;
            _asked = Api is OllamaApi ? ModelInfo.Find(Models, _chosen) : null;
            if (_asked == null) return true;
            _call = ServerCall.Query(Api, "/api/show", "{\"model\":" + Json.Quote(_asked.Name) + "}", Timeout);
            return false;
        }

        public void Cancel()
        {
            if (_call != null) _call.Cancel();
            _call = null;
        }
    }
}
