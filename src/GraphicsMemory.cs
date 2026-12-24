using System;
using System.Runtime.CompilerServices;

#pragma warning disable 0436 // the game's own UnityEngine.SystemInfo has the same name

namespace UnityEngine
{
    /// <summary>The engine can still tell the size of the graphics memory. Only the way there from C# has been removed from the game.</summary>
    internal static class SystemInfo
    {
        [MethodImpl(MethodImplOptions.InternalCall)] // the engine provides its functions under names like this one
        public static extern int GetGraphicsMemorySize();
    }
}

namespace OllamaJine
{
    /// <summary>
    /// The game crashes when the graphics card runs out of memory, and Ollama doesn't always notice that it has to share the
    /// card. So the mod asks for only a part of a very large model there. The rest stays in normal memory, which is a bit slower.
    /// </summary>
    internal static class GraphicsMemory
    {
        private static readonly int Card = CardMemory();

        private static string _url, _model; // what is known, or being looked up
        private static ModelLookup _lookup;
        private static ModelInfo _info;     // null if the model runs on another computer

        /// <summary>How many of the model's layers may go to the card, or null to leave that to Ollama.</summary>
        public static int? Layers { get; private set; }

        /// <summary>Call this before each request. If it returns false, Ollama is still being asked about the model: try again in the next frame.</summary>
        public static bool IsKnown()
        {
            if (ModSettings.MoreOptions.Value.Contains("num_gpu")) return true; // the player has decided
            string url = ModSettings.Url.Value.Trim(), model = ModSettings.Model.Value.Trim();
            if (url != _url || model != _model)
            {
                if (_lookup != null) _lookup.Cancel();
                _url = url;
                _model = model;
                _info = null;
                _lookup = OllamaCall.IsOnThisComputer(url) ? new ModelLookup(url, model) : null;
            }
            if (_lookup != null)
            {
                if (!_lookup.Update()) return false;
                _info = _lookup.Models == null ? null : ModelInfo.Find(_lookup.Models, model);
                _lookup = null;
                if (_info == null || _info.Layers == 0) _url = null; // something is wrong; look again before the next request
            }

            int? layers = _info == null ? null : _info.LayersBesideTheGame(Card, ModSettings.ContextSize.Value);
            if (layers != null && layers != Layers)
                Plugin.Log.LogInfo("Only " + layers + " of the " + (_info.Layers + 1) + " layers of " + _info.Name + " go to the graphics card, so that enough of its memory "
                    + "is left for the game. If you want to change that, set num_gpu in the Options setting.");
            Layers = layers;
            return true;
        }

        private static int CardMemory()
        {
            try { return UnityEngine.SystemInfo.GetGraphicsMemorySize(); }
            catch (Exception e)
            {
                Plugin.Log.LogWarning("Can't tell how much memory the graphics card has: " + e.Message);
                return 0;
            }
        }
    }
}
