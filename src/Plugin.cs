using System;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace OllamaJine
{
    /// <summary>
    /// The mod's entry point. The game destroys this object right after the start, so everything that has to keep running
    /// lives in <see cref="JineChat"/>.
    /// </summary>
    [BepInPlugin(Id, "Ollama JINE", "0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id = "ngo.ollama.jine";
        internal static ManualLogSource Log;

        private void Awake()
        {
            Log = Logger;
            ModSettings.Load(Config);
            BuiltInServer.Folder = Paths.BepInExRootPath;
            BuiltInServer.Log = Log.LogInfo;
            BuiltInServer.Spare = GraphicsMemory.Spare;

            var harmony = new Harmony(Id);
            try
            {
                // These look up private fields of the game. Do that now, so a game update shows here and not in the middle of a chat.
                foreach (Type type in new[] { typeof(Game), typeof(ChatPanel), typeof(JineChat), typeof(StreamChat), typeof(SettingsWindow) })
                    RuntimeHelpers.RunClassConstructor(type.TypeHandle);
                harmony.PatchAll(typeof(Plugin).Assembly);
                string model = ModSettings.Model.Value;
                Log.LogInfo("Ready. Ame's messages will come from " + (model.Length > 0 ? model : "(no model chosen yet)") + " at " + ModSettings.Url.Value);
            }
            catch (Exception e)
            {
                harmony.UnpatchSelf();
                Log.LogError("The mod doesn't fit this version of the game and stays off.\n" + e);
            }
        }
    }
}
