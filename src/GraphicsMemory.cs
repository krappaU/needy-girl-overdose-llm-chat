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

        private static string _said;

        /// <summary>How many of the model's layers may go to the card. Null if all of them fit.</summary>
        public static int? Share(ModelInfo model, int context)
        {
            int? layers = model.LayersBesideTheGame(Card, context);
            string news = layers == null ? null : "Only " + layers + " of the " + (model.Layers + 1) + " layers of " + model.Name + " go to the graphics card, "
                + "so that enough of its memory is left for the game. If you want to change that, set num_gpu in the Options setting.";
            if (news != null && news != _said) Plugin.Log.LogInfo(news);
            _said = news;
            return layers;
        }

        /// <summary>
        /// How much of what is free now has to stay free, in megabytes. The game is already running, but it takes more later on, and so do other programs.
        /// </summary>
        public static int Spare { get { return Card <= 0 ? 2000 : Math.Max(1000, Math.Min(Card / 4, 3000)); } }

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
