using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using HarmonyLib;
using ngov3;
using NGO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OllamaJine
{
    /// <summary>Runs the conversation. One instance sits on the JINE window, which exists as long as a game is loaded.</summary>
    internal sealed class JineChat : MonoBehaviour
    {
        private static readonly AccessTools.FieldRef<JineView2D, List<JineCell2D>> Cells = AccessTools.FieldRefAccess<JineView2D, List<JineCell2D>>("_jineCells");
        private static readonly AccessTools.FieldRef<JineView2D, ScrollRect> Scroll = AccessTools.FieldRefAccess<JineView2D, ScrollRect>("_scrollRect");
        private static readonly AccessTools.FieldRef<JineCell2D, TMP_Text> CellText = AccessTools.FieldRefAccess<JineCell2D, TMP_Text>("honbun");

        private static readonly AccessTools.FieldRef<JineManager, bool> TimeIsShown = AccessTools.FieldRefAccess<JineManager, bool>("isJinedThisTime");

        private static readonly Memories Memories = LoadMemories();

        private static readonly string[] Dots = { ".", "..", "..." };
        private const float SettleTime = 0.5f;    // some events pause for a moment between two steps
        private const float ReadingTime = 0.6f;   // before she starts typing; also lets the player send several messages in a row
        private const float ShortestReply = 0.8f; // seconds of typing, even if the model is faster
        private const float LongestPause = 2.5f;  // seconds between two bubbles
        private const int MostBubbles = 80;       // in the open window

        private JineView2D _view;
        private ChatPanel _panel;
        private float _quietSince;                // when the game last stopped following a script

        private bool _owed;                       // the player has written something that is still unanswered
        private int _owedDay, _owedPart;
        private float _askAt;
        private bool _askedForModel;              // the settings have been opened, because no model is chosen
        private ServerCall _call;                 // set while the model is writing
        private ReplyReader _reader;              // set from the question until the last bubble is out
        private string _written;                  // the model's own words so far
        private List<Message> _judgement; // how to ask what the player's message did to her
        private List<Chapter> _finished;          // all of the chat except for its latest part
        private Afterthoughts _afterthoughts;
        private readonly Queue<JineData> _outbox = new Queue<JineData>();
        private float _since;                     // when she started on the next bubble
        private bool _spoke;                      // at least one bubble of this reply is out
        private JineCell2D _dots;                 // the "..." bubble; it never becomes part of the history
        private int _nextBubbleFrame;

        private void Awake()
        {
            _view = GetComponent<JineView2D>();
            _quietSince = Time.unscaledTime;
            _afterthoughts = new Afterthoughts(Memories);
            Game.EventIsBroken = false;
        }

        private static Memories LoadMemories()
        {
            var memories = new Memories(ModSettings.MemoryFile);
            try { memories.Load(); }
            catch (Exception e) { Plugin.Log.LogWarning("Can't read what she remembers of earlier chats: " + e.Message); }
            return memories;
        }

        /// <summary>LateUpdate runs after the game's own code and before the picture is drawn, so nothing flickers.</summary>
        private void LateUpdate()
        {
            try
            {
                bool jineIsInFront;
                ChatState state = Game.Chat(out jineIsInFront);
                if (state == ChatState.Closed) _quietSince = Time.unscaledTime;
                bool open = Time.unscaledTime - _quietSince >= SettleTime;

                if (_panel == null)
                {
                    if (!open) return;
                    _panel = new ChatPanel(_view);
                }
                string message = _panel.Refresh(open, jineIsInFront);
                if (message != null) OnPlayerMessage(message);
                if (open) Converse(state == ChatState.Open); else StopReply();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("The chat has been switched off because of an error. The rest of the game is not affected.\n" + e);
                enabled = false;
                try { StopReply(); if (_panel != null) _panel.Refresh(false, false); } catch { }
            }
        }

        private void OnDestroy()
        {
            if (_call != null) _call.Cancel();
            _afterthoughts.Stop();
        }

        private void OnApplicationQuit()
        {
            ServerCall.CloseAll();
            BuiltInServer.Stop();
            if (Download.Current != null) Download.Current.Stop();
        }

        /// <summary>The send button was pressed.</summary>
        public void RequestSend()
        {
            if (enabled && _panel != null) _panel.RequestSend();
        }

        private void OnPlayerMessage(string typed)
        {
            string text = ReplyReader.WhatCanBeSaved(typed);
            if (text.Length == 0) return;
            StopReply(); // she reads the new message before she goes on
            _afterthoughts.Interrupt();
            Post(new JineData(JineUserType.pi, JineType.None, ResponseType.Freeform, StampType.None, text));
            _owed = true;
            _owedDay = Game.Day;
            _owedPart = Game.DayPart;
            _askAt = Time.unscaledTime + ReadingTime;
        }

        private void Converse(bool canPost)
        {
            // If an event interrupted her, she answers afterwards - unless time has moved on in the meantime.
            if (_owed && (_owedDay != Game.Day || _owedPart != Game.DayPart)) { StopReply(); _owed = false; }
            if (_owed && _reader == null && Time.unscaledTime >= _askAt && !SettingsWindow.IsInFront) Ask();
            if (_call != null) Listen();
            if (_reader != null) Reply(canPost);
            _afterthoughts.Update(_reader == null);
        }

        private void Ask()
        {
            ModSettings.Reload();
            if (ModSettings.Model.Value.Trim().Length == 0)
            {
                _askedForModel = !_askedForModel;
                if (_askedForModel) SettingsWindow.Open(); // she answers when it is closed again
                else StartReply(Notice(SettingsText.Of("Title", Game.Language) + ": " + SettingsText.Of("NoModel", Game.Language)));
                return;
            }
            _askedForModel = false;
            if (!Server.IsKnown()) return;

            var log = new ChatLog(Game.ChatLines());
            Situation now = Game.Now(log.Lines);
            _finished = log.Finished;
            int room = ModSettings.TokensToRead - ChatLog.Tokens(Persona.Fill(ModSettings.Prompt, now));
            now.Memories = Memories.Of(_finished, room / 2);
            string prompt = Persona.Fill(ModSettings.Prompt, now);
            _judgement = Feelings.Question(log.Lines, Tongue.Of(now.Language).Nick, ModSettings.TokensToAsk);
            var talk = new List<Message> { new Message("system", prompt) };
            talk.AddRange(ChatLog.Conversation(log.Latest(ModSettings.TokensToRead - ChatLog.Tokens(prompt)), Game.Greeting));

            StartReply(null);
            bool more = ModSettings.ChangeStats.Value || Memories.Missing(_finished).Count > 0;
            _call = ServerCall.Chat(Server.Api, ModSettings.Request(talk, more), ModSettings.TimeoutSeconds.Value * 1000);
            ShowDots();
        }

        /// <param name="notice">What to show if she can't answer, or null.</param>
        private void StartReply(JineData notice)
        {
            _reader = new ReplyReader(Game.Language, ModSettings.MaxBubbles.Value);
            _written = "";
            _since = Time.unscaledTime;
            _spoke = false;
            if (notice != null) _outbox.Enqueue(notice);
        }

        /// <summary>Collects what the model has written since the last frame.</summary>
        private void Listen()
        {
            string text, error;
            bool over = _call.Read(out text, out error);
            _written += text;
            foreach (string bubble in _reader.Feed(text)) _outbox.Enqueue(new JineData(bubble));
            if (over) foreach (string bubble in _reader.Finish()) _outbox.Enqueue(new JineData(bubble));
            if (!over && !_reader.Full) return;

            _call.Cancel(); // makes the model stop writing if it hasn't finished
            _call = null;
            if (error != null)
            {
                Plugin.Log.LogWarning(error);
                Server.Forget();
            }
            if (_reader.Bubbles.Count > 0)
            {
                _afterthoughts.Begin(_judgement, _finished);
                return;
            }
            if (error == null) Plugin.Log.LogWarning("There was nothing to show in the model's reply: \"" + _written + "\"");
            _outbox.Enqueue(error == null ? CannedReply() : Notice(error));
        }

        /// <summary>Shows finished bubbles one by one, at about the speed at which she types in the game.</summary>
        private void Reply(bool canPost)
        {
            if (_dots != null) CellText(_dots).text = Dots[(int)(Time.unscaledTime * 3f) % Dots.Length];
            if (_outbox.Count == 0)
            {
                if (_call != null) return;
                StopReply(); // that was all
                PutPhoneAway();
                DropOldBubbles();
                return;
            }

            // While JINE is closed her messages have to wait: the game would punish the player for not reading them in time.
            JineData next = _outbox.Peek();
            float typing = _spoke ? Mathf.Min(LongestPause, next.freeMessage.Length * Tongue.Of(Game.Language).MsPerChar / 1000f) : ShortestReply;
            if (!canPost || Time.unscaledTime < _since + typing) return;

            // The window only arranges its bubbles anew when their total height changes. A reply can be exactly as high
            // as the dots it replaces, so the gap they leave has to close first.
            if (_dots != null)
            {
                HideDots();
                _nextBubbleFrame = Time.frameCount + 2;
            }
            if (Time.frameCount < _nextBubbleFrame) return;

            _outbox.Dequeue();
            if (next.user == JineUserType.ame) Post(next);
            else { AddTemporary(next); PutPhoneAway(); }
            _owed = false;
            _spoke = true;
            _since = Time.unscaledTime;
            if (_outbox.Count > 0 || _call != null) ShowDots();
        }

        private void StopReply()
        {
            // Once she has begun to answer a message, it counts. Until then it doesn't, because she will still answer it later,
            // perhaps together with the next one.
            if (_call != null && !_owed) _afterthoughts.Begin(_judgement, _finished);
            else if (_call == null && _reader != null && _owed) _afterthoughts.Stop();

            if (_call != null) _call.Cancel();
            _call = null;
            _reader = null;
            _outbox.Clear();
            HideDots();
        }

        /// <summary>
        /// Leaves a note between the messages, for example about a stream. It is a line like those that the game itself puts there, so it is a part of
        /// the saved game and does no harm in it, even without the mod. Nobody is told about it: an event that the player has walked away from
        /// may still be waiting for the next message, and would take this for the answer.
        /// </summary>
        public static void AddNote(string text)
        {
            var jine = SingletonMonoBehaviour<JineManager>.Instance;
            var chat = FindObjectOfType<JineChat>();
            var lines = new List<JineData> { Notice(text) };
            if (!TimeIsShown(jine)) lines.Insert(0, new JineData(JineType.None, JineUserType.timeSeparator, Game.DayPart));
            TimeIsShown(jine) = true;
            foreach (JineData line in lines)
            {
                jine.history.Add(line);
                if (chat != null) chat._view.makeJine(line, 0).Forget();
            }
        }

        private static void Post(JineData message)
        {
            SingletonMonoBehaviour<JineManager>.Instance.AddJineHistory(message).Forget();
        }

        /// <summary>One of the game's own one-word replies, for when the model answers with nothing usable.</summary>
        private static JineData CannedReply()
        {
            return new JineData((JineType)Enum.Parse(typeof(JineType), "JINE_Reply" + UnityEngine.Random.Range(1, 12).ToString("000")));
        }

        /// <summary>A line from the mod itself, in the style of the day and time labels.</summary>
        private static JineData Notice(string text)
        {
            return new JineData(JineUserType.eventSeparator, JineType.None, ResponseType.Freeform, StampType.None, text);
        }

        private void ShowDots()
        {
            _dots = AddTemporary(new JineData(Dots[Dots.Length - 1]));
            SingletonMonoBehaviour<WebCamManager>.Instance.WatchSp(); // on the webcam she looks at her phone
        }

        private void HideDots()
        {
            if (_dots == null) return;
            Cells(_view).Remove(_dots);
            Destroy(_dots.gameObject);
            _dots = null;
        }

        /// <summary>
        /// The game only clears old bubbles away when JINE is opened, and showing a new one takes longer the more there are:
        /// with 400 of them, the picture stops for a quarter of a second.
        /// </summary>
        private void DropOldBubbles()
        {
            List<JineCell2D> cells = Cells(_view);
            int surplus = cells.Count - MostBubbles;
            if (surplus <= 0 || Scroll(_view).verticalNormalizedPosition > 0.15f) return; // the player may be reading them
            foreach (JineCell2D cell in cells.GetRange(0, surplus)) Destroy(cell.gameObject);
            cells.RemoveRange(0, surplus);
        }

        private static void PutPhoneAway()
        {
            SingletonMonoBehaviour<WebCamManager>.Instance.PlayCurrentAnim();
        }

        /// <summary>Shows something in the window without adding it to the chat history, so it is never saved.</summary>
        private JineCell2D AddTemporary(JineData message)
        {
            _view.makeJine(message, 0).Forget(); // it doesn't wait for anything, so the new cell is there when it returns
            List<JineCell2D> cells = Cells(_view);
            return cells[cells.Count - 1];
        }
    }
}
