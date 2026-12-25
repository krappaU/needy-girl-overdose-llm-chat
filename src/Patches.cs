using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using HarmonyLib;
using ngov3;
using NGO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OllamaJine
{
    /// <summary>Every place where the mod hooks into the game's code.</summary>
    internal static class Patches
    {
        /// <summary>Adds the chat to the JINE window whenever a game is loaded.</summary>
        [HarmonyPatch(typeof(JineView2D), nameof(JineView2D.Awake))]
        private static class AddChat
        {
            private static void Postfix(JineView2D __instance) { __instance.gameObject.AddComponent<JineChat>(); }
        }

        /// <summary>The same for a stream.</summary>
        [HarmonyPatch(typeof(Live), nameof(Live.Awake))]
        private static class AddStreamChat
        {
            private static void Postfix(Live __instance)
            {
                try { StreamChat.AddTo(__instance); }
                catch (Exception e) { Plugin.Log.LogError("This stream has only the game's own comments.\n" + e); }
            }
        }

        [HarmonyPatch(typeof(LiveScenario), nameof(LiveScenario.Play))]
        private static class StreamGoesOn
        {
            private static void Prefix(LiveScenario __instance, Playing context)
            {
                var chat = __instance.GetComponentInParent<StreamChat>();
                if (chat != null) chat.OnPlay(__instance, context);
            }
        }

        /// <summary>One of the two ways to the settings window.</summary>
        [HarmonyPatch(typeof(StartMenuView), "Awake")]
        private static class StartMenuEntry
        {
            private static void Postfix(StartMenuView __instance) { Try(() => SettingsWindow.AddToStartMenu(__instance)); }
        }

        /// <summary>And the other one.</summary>
        [HarmonyPatch(typeof(Boot), nameof(Boot.Awake))]
        private static class TitleScreenButton
        {
            private static void Postfix(Boot __instance) { Try(() => SettingsWindow.AddToTitleScreen(__instance)); }
        }

        /// <summary>If this goes wrong, the game itself has to go on as usual.</summary>
        private static void Try(Action addButton)
        {
            try { addButton(); }
            catch (Exception e) { Plugin.Log.LogError("Can't add the button for the settings.\n" + e); }
        }

        /// <summary>
        /// The send button. Scripted events that wait for typed text get it as usual; everything else goes to the chat.
        /// The original must not run then, because it can wake up an event that the player has left behind.
        /// </summary>
        [HarmonyPatch(typeof(JineView2D), nameof(JineView2D.sendMessage))]
        private static class Send
        {
            private static bool Prefix(JineView2D __instance)
            {
                if (SingletonMonoBehaviour<JineManager>.Instance.waitStatus.Value == JineManager.WaitStatusType.FreeForm) return true;
                var chat = __instance.GetComponent<JineChat>();
                if (chat != null) chat.RequestSend();
                return false;
            }
        }

        /// <summary>
        /// After loading a save, the game shows the old messages upside down: the window reverses a list that is in the right
        /// order already. That goes unnoticed with the game's own messages, but not with a conversation. Two reversals cancel out.
        /// </summary>
        [HarmonyPatch(typeof(JineManager), nameof(JineManager.GetNewest))]
        private static class HistoryOrder
        {
            private static void Postfix(List<JineData> __result) { __result.Reverse(); }
        }

        /// <summary>
        /// To find the text of a message, the game goes through its whole script. That takes far too long for an entire
        /// conversation, so this one looks it up in an index. The result is the same.
        /// </summary>
        [HarmonyPatch(typeof(JineDataConverter), nameof(JineDataConverter.getJineFromTypeId))]
        private static class ScriptIndex
        {
            private static Dictionary<string, LineMaster.Param> _index;

            private static bool Prefix(JineType t, ref LineMaster.Param __result)
            {
                if (_index == null) _index = JineDataConverter.getJineRawList().GroupBy(line => line.Id ?? "").ToDictionary(lines => lines.Key, lines => lines.First());
                _index.TryGetValue(t.ToString(), out __result);
                return false;
            }
        }

        /// <summary>Typed messages: show them exactly as written, and wrap long ones, which the game only does for Ame's.</summary>
        [HarmonyPatch(typeof(JineCell2D), "SetLayout")]
        private static class TypedMessages
        {
            private const float MaxWidth = 450f; // the game's own limit for Ame's bubbles

            private static bool IsTyped(JineDrawable message)
            {
                // A typed message uses one and the same text for all languages.
                return !string.IsNullOrEmpty(message.BodyJp) && ReferenceEquals(message.BodyJp, message.BodyEn);
            }

            private static void Prefix(JineDrawable nakami, TMP_Text ___honbun)
            {
                if (!IsTyped(nakami)) return;
                ___honbun.richText = ___honbun.parseCtrlCharacters = false;
                if (nakami.JineUserType == JineUserType.eventSeparator) ___honbun.enableKerning = false; // at this size, it swallows spaces
            }

            private static void Postfix(JineCell2D __instance, JineDrawable nakami, TMP_Text ___honbun, TMP_Text ____kidoku,
                LayoutElement ___honbunElement, LayoutElement ___balloonElement, LayoutElement ___cellElement, float ___balloonHightOffset)
            {
                if (IsTyped(nakami) && nakami.JineUserType == JineUserType.eventSeparator)
                {
                    // The game's own notes have only one line, so it doesn't make room for more.
                    ___cellElement.minHeight = ___honbunElement.minHeight + 12f;
                    var note = (RectTransform)__instance.transform;
                    note.sizeDelta = new Vector2(note.sizeDelta.x, ___cellElement.minHeight);
                    return;
                }
                if (!IsTyped(nakami) || nakami.JineUserType != JineUserType.pi || ___honbunElement.minWidth <= MaxWidth) return;

                Vector4 margin = ___honbun.margin;
                float height = ___honbun.GetPreferredValues(MaxWidth - margin.x - margin.z, float.MaxValue).y;
                var size = new Vector2(MaxWidth, height + ___balloonHightOffset);

                ___honbunElement.minWidth = ___balloonElement.minWidth = MaxWidth;
                ___honbunElement.minHeight = ___balloonElement.minHeight = ___cellElement.minHeight = height;
                ((RectTransform)___honbunElement.transform).sizeDelta = size;
                var balloon = (RectTransform)___balloonElement.transform;
                balloon.sizeDelta = size;
                balloon.anchoredPosition = new Vector2(-size.x / 2f, -size.y / 2f);
                var cell = (RectTransform)__instance.transform;
                cell.sizeDelta = new Vector2(cell.sizeDelta.x, height);
                var read = (RectTransform)____kidoku.transform;
                read.anchoredPosition = new Vector2(-(MaxWidth - 40f), read.anchoredPosition.y);
            }
        }

        /// <summary>
        /// Three of the game's small daily events never do anything because of a bug: they are cancelled the moment they
        /// start, but still count as running until the player's next action. The chat doesn't need to wait for those.
        /// </summary>
        [HarmonyPatch]
        private static class EventIsBroken
        {
            private static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (Type type in new[] { typeof(Event_Fetish), typeof(Event_Haikuwoyome), typeof(Event_Test) })
                    yield return AccessTools.DeclaredMethod(type, "startEvent", new[] { typeof(CancellationToken) });
            }

            private static void Prefix(CancellationToken cancellationToken) { Game.EventIsBroken = cancellationToken.IsCancellationRequested; }
        }
    }
}
