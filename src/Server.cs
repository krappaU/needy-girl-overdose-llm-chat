using ngov3;

namespace OllamaJine
{
    /// <summary>What the mod knows about the server and the model in the settings. It finds out before the first request.</summary>
    internal static class Server
    {
        private static string _settings;    // what is known, or being looked up
        private static string _last;        // what Api and _model belong to
        private static ModelLookup _lookup;
        private static Api _builtIn;
        private static string _how;         // the settings that _builtIn has been made for
        private static ModelInfo _model;    // null if the server doesn't say anything about it

        /// <summary>How to talk to the server.</summary>
        public static Api Api { get; private set; }

        /// <summary>The size of the context in tokens: what the player wants, but not more than the model can take.</summary>
        public static int Context
        {
            get
            {
                int wanted = ModSettings.ContextSize.Value;
                return _model == null || _model.MaxContext < ModSettings.SmallestContext || _model.MaxContext > wanted ? wanted : _model.MaxContext;
            }
        }

        /// <summary>How many of the model's layers may go to the graphics card, or null to leave that to the server.</summary>
        public static int? Layers { get; private set; }

        /// <summary>A request has failed. Perhaps the server has been started anew with other settings, so look again before the next one.</summary>
        public static void Forget() { if (_lookup == null) _settings = null; }

        /// <summary>Call this before each request. If it returns false, the server is still being asked: try again in the next frame.</summary>
        public static bool IsKnown()
        {
            string url = ModSettings.Url.Value.Trim(), key = ModSettings.ApiKey.Value.Trim(), kind = ModSettings.ApiKind, model = ModSettings.Model.Value.Trim();
            bool builtIn = BuiltInServer.IsMeantBy(url);
            if (builtIn) model = BuiltInServer.NameOf(model);
            string settings = string.Join("\n", new[] { url, key, kind, model });
            if (settings != _settings)
            {
                if (_lookup != null) _lookup.Cancel();
                if (settings != _last) { _model = null; Api = null; }
                _settings = _last = settings;
                _lookup = new ModelLookup(url, key, kind, model);
            }
            if (_lookup != null)
            {
                if (!_lookup.Update()) return false;
                if (_lookup.Models != null || Api == null || _lookup.NeedsKey) // otherwise it is only busy, and nothing has changed
                {
                    Api = _lookup.Api;
                    _model = _lookup.Models == null ? null : ModelInfo.Find(_lookup.Models, model);
                }
                // Not every server has a list of its models. But if Ollama's is missing, something is wrong; look again before the next request.
                if (_lookup.Models == null && _lookup.Api is OllamaApi || _lookup.Incomplete) _settings = null;
                _lookup = null;
            }

            if (builtIn)
            {
                string how = Context.ToString() + "\n" + ModSettings.KeepAlive.Value + "\n" + ModSettings.MoreOptions.Value + "\n" + model;
                if (how != _how || !(Api is BuiltInApi)) _builtIn = BuiltInServer.Api(model, Context, ModSettings.KeepAlive.Value, ModSettings.MoreOptions.Value);
                _how = how;
                Api = _builtIn;
            }
            else BuiltInServer.StopLater();
            bool here = Api is OllamaApi && Api.IsOnThisComputer(Api.Url) && !ModSettings.MoreOptions.Value.Contains("num_gpu");
            Layers = here && _model != null ? GraphicsMemory.Share(_model, Context) : null;
            return true;
        }
    }
}
