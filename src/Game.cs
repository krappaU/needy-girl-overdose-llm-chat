using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using NGO;
using ngov3;
using UnityEngine;

namespace OllamaJine
{
    internal enum ChatState
    {
        Closed,  // the game is following a script, and free chat could get in its way
        OnHold,  // chatting is fine, but JINE is not on screen or a dialog is open, so replies have to wait
        Open
    }

    /// <summary>Everything the mod reads from the game. Nothing here changes the game's state.</summary>
    internal static class Game
    {
        private static readonly AccessTools.FieldRef<EventManager, bool> EventFlag =
            AccessTools.FieldRefAccess<EventManager, bool>("isEventing");
        private static readonly AccessTools.FieldRef<EventManager, CanvasGroup> DesktopIcons =
            AccessTools.FieldRefAccess<EventManager, CanvasGroup>("shortcuts");

        /// <summary>Windows that are only open during streams and scripted scenes.</summary>
        private static readonly AppType[] SceneWindows =
        {
            AppType.Broadcast, AppType.LiveDark, AppType.Darkness, AppType.Bank, AppType.Login,
            AppType.EndingDialog, AppType.Die, AppType.Hakkyo
        };

        private static readonly AppType[] Dialogs =
        {
            AppType.TimePassDialog, AppType.ShutDownDialog, AppType.RebootDialog, AppType.LoadData, AppType.ControlPanel
        };

        /// <summary>Set when one of the game's broken events starts; see the patch of the same name.</summary>
        public static bool EventIsBroken;

        public static LanguageType Language { get { return SingletonMonoBehaviour<Settings>.Instance.CurrentLanguage.Value; } }
        public static int Day { get { return Stat(StatusType.DayIndex); } }
        public static int DayPart { get { return Stat(StatusType.DayPart); } }

        private static int Stat(StatusType type) { return SingletonMonoBehaviour<StatusManager>.Instance.GetStatus(type); }

        /// <summary>
        /// Free chat is only allowed while nothing scripted is going on. This matters: some events and endings take the
        /// next message in the chat, whoever wrote it, as the player's answer.
        /// The chat's own state is not enough to tell, because most events run without changing it.
        /// </summary>
        public static ChatState Chat(out bool jineIsInFront)
        {
            jineIsInFront = false;
            var jine = SingletonMonoBehaviour<JineManager>.Instance;
            var events = SingletonMonoBehaviour<EventManager>.Instance;
            var status = SingletonMonoBehaviour<StatusManager>.Instance;
            var windows = SingletonMonoBehaviour<WindowManager>.Instance;
            if (jine == null || events == null || status == null || windows == null || status.statuses.Count == 0) return ChatState.Closed;

            CanvasGroup icons = DesktopIcons(events);
            bool eventRuns = EventFlag(events);
            if (!eventRuns) EventIsBroken = false;
            if (jine.waitStatus.Value != JineManager.WaitStatusType.Stamp
                || eventRuns && !EventIsBroken || events.eventQueue.Count > 0
                || events.nowEnding != EndingType.Ending_None || events.isHorror || events.isGedatsu
                || Day < 2 || Day > 29 || DayPart > 2                // the first and the last day are scripted from start to end
                || status.Moved.Value                                // an action or a stream
                || events.isChipGetting.Value || events.isResulting.Value
                || icons == null || !icons.interactable)             // the desktop is locked, e.g. until the player lets time pass
                return ChatState.Closed;

            bool jineIsOpen = false, dialog = false;
            foreach (IWindow window in windows.WindowList)
            {
                if (window.windowState == WindowState.minimized || window.windowState == WindowState.closed) continue;
                if (Array.IndexOf(SceneWindows, window.appType) >= 0) return ChatState.Closed;
                if (Array.IndexOf(Dialogs, window.appType) >= 0) dialog = true;
                // A message from Ame brings JINE to the front, and that would take the keyboard away from the settings window.
                if (window.appType == SettingsWindow.App && window.activeState == ActiveState.Active) dialog = true;
                if (window.appType != AppType.Jine) continue;
                jineIsOpen = true;
                jineIsInFront = window.activeState == ActiveState.Active;
            }
            return jineIsOpen && !dialog ? ChatState.Open : ChatState.OnHold;
        }

        public static Situation Now(List<ChatLine> chat)
        {
            int stress = Stat(StatusType.Stress), affection = Stat(StatusType.Love), darkness = Stat(StatusType.Yami);
            List<string> actions = SingletonMonoBehaviour<EventManager>.Instance.dayActionHistory;
            List<int> days = Diary.Days(actions, LengthOf, chat, Day, DayPart);
            return new Situation
            {
                Language = Language,
                Day = Day,
                DayPart = DayPart,
                Followers = Stat(StatusType.Follower),
                Stress = stress,
                Affection = affection,
                Darkness = darkness,
                Doings = days == null ? new List<KeyValuePair<int, string>>() : days.Zip(actions, (day, action) => new KeyValuePair<int, string>(day, action)).ToList(),
                TitleOf = TitleOf,
                Suspended = SingletonMonoBehaviour<EventManager>.Instance.kyuusiCount > 0,
                FirstDate = SingletonMonoBehaviour<EventManager>.Instance.FirstDate.ToString(),
                Examples = Persona.ExampleIds(stress, affection, darkness)
                    .Select(id => TextOf(new JineData((JineType)Enum.Parse(typeof(JineType), id)))).ToArray(),
            };
        }

        private static int LengthOf(string action)
        {
            CmdType type;
            return Enum.TryParse(action, out type) ? NgoEx.CmdFromType(type).PassingTime : 1;
        }

        /// <summary>Null if there is no such title.</summary>
        private static string TitleOf(string id)
        {
            return NgoEx.getTenComments().Exists(text => text.Id == id) ? NgoEx.TenTalk(id, Language) : null;
        }

        /// <summary>Everything that has been written in the chat, oldest first, in the current language.</summary>
        public static List<ChatLine> ChatLines()
        {
            List<JineData> rows = SingletonMonoBehaviour<JineManager>.Instance.history;
            JineData second = rows.Find(row => row.user == JineUserType.separator); // the first day has no separator of its own
            int day = second == null ? Day : second.day - 1;
            int part = day <= 1 ? 2 : 0;

            var lines = new List<ChatLine>();
            foreach (JineData row in rows)
            {
                if (row.user == JineUserType.separator) { day = row.day; part = 0; }
                else if (row.user == JineUserType.timeSeparator) part = row.day >= 0 ? row.day : part;
                else if (row.user == JineUserType.eventSeparator)
                {
                    string note = StreamTalk.ReadNote(row.freeMessage);
                    if (note != null) lines.Add(new ChatLine { Day = day, Part = part, IsNote = true, FromStream = true, Text = note, Source = row.freeMessage });
                }
                else
                {
                    string summary;
                    if (IsLeftOut(row.id, out summary))
                    {
                        ChatLine last = lines.LastOrDefault();
                        if (summary == null || last != null && last.Text == summary && last.Day == day && last.Part == part) continue;
                        lines.Add(new ChatLine { Day = day, Part = part, IsNote = true, Text = summary, Source = "summary " + row.id });
                        continue;
                    }
                    JineUserType speaker;
                    string text = TextOf(row, out speaker);
                    if (string.IsNullOrEmpty(text)) continue;
                    bool typed = row.responseType == ResponseType.Freeform;
                    lines.Add(new ChatLine
                    {
                        Day = day, Part = part, FromAme = speaker == JineUserType.ame, Typed = typed, Text = text,
                        Source = typed ? text : row.id + " " + row.stampType
                    });
                }
            }
            return lines;
        }

        /// <summary>One of her own greetings.</summary>
        public static string Greeting { get { return TextOf(new JineData(JineType.JINE_Reply008)); } } // "heeey"

        private static string TextOf(JineData message)
        {
            JineUserType speaker;
            return TextOf(message, out speaker);
        }

        /// <summary>A message as the chat window shows it in the current language, or null if there is nothing to read.</summary>
        private static string TextOf(JineData message, out JineUserType speaker)
        {
            JineDrawable shown = JineDataConverter.convertJineDataToDrawable(message);
            speaker = shown.JineUserType; // for scripted messages, only this one is reliable
            if (shown.StampType != StampType.None) return speaker == JineUserType.pi ? Sticker(shown.StampType) : null;
            string text = NgoEx.GetJineHonbun(shown, Language) ?? "";
            if (text == "N/A" && message.responseType != ResponseType.Freeform) return null; // it isn't translated
            return text.Replace("\r", "").Trim();
        }

        /// <summary>
        /// Scripted messages the model shouldn't imitate: endings, spoilers and the graphic scenes. The player has seen them, so
        /// Ame has to know at least that there was something.
        /// </summary>
        private static bool IsLeftOut(JineType id, out string summary)
        {
            string name = id.ToString();
            KeyValuePair<string, string> scene = LeftOut.FirstOrDefault(any => name.StartsWith(any.Key, StringComparison.OrdinalIgnoreCase));
            summary = scene.Value;
            return scene.Key != null;
        }

        private const string LoveTalk = "(Ame and her partner had a long, serious talk, because she wasn't sure whether she is really loved)";
        private const string BadMoment = "(Ame had a very bad moment)";
        private const string FameTalk = "(Ame talked about what it is like to be watched by so many people)";
        private const string StreamIdea = "(Ame had an idea for a stream)";

        private static readonly Dictionary<string, string> LeftOut = new Dictionary<string, string>
        {
            { "Ending_", null }, { "Jine_BeforeEnding", null }, { "Jine_Ending", null }, { "Jine_DarkAngel", null }, { "Scenario_gedatsu", null },
            { "Jine_Reply_sibou", null }, { "dead_add", null }, { "Event_Hemp", null },
            { "Event_LongLINE", LoveTalk }, { "Event_Dialog", LoveTalk },
            { "Event_Wristcat", BadMoment }, { "Event_Jisatumisui", BadMoment }, { "Event_DrugHolic", BadMoment }, { "NetaGet_Darkness", BadMoment },
            { "YamiHi_FollowHi3_", BadMoment }, { "YamiHi_FollowHi5_", BadMoment }, { "YamiHi_SukiHi4_", BadMoment },
            { "Scenario_happa_yamihateikeike", FameTalk }, { "Scenario_happa_yamitoraikeike", FameTalk },
            { "Scenario_happa_yami", "(Ame was upset because her channel hardly grows)" }, { "NetaGet_Angel4", FameTalk },
            { "NetaGet_HnaHaishin", StreamIdea }, { "NetaGet_ASMR", StreamIdea }, { "NetaGet_Yami", StreamIdea },
            { "NetaGet_OtakuTalk4", StreamIdea }, { "NetaGet_Imbouron4", StreamIdea }
        };

        private static string Sticker(StampType sticker)
        {
            switch (sticker)
            {
                case StampType.OK: return "(sends a sticker that says OK)";
                case StampType.Saikouka: return "(sends a sticker that says OMG)";
                case StampType.Pien: return "(sends a sad sticker)";
                case StampType.Waritodoudemoii: return "(sends a sticker that says they don't care)";
                case StampType.Gomen: return "(sends a sticker that says sorry)";
                case StampType.Bujisibou: return "(sends an exhausted sticker)";
                case StampType.Love: return "(sends a love sticker)";
                case StampType.Sorena: return "(sends a sticker that agrees with you)";
                default: return null;
            }
        }
    }
}
