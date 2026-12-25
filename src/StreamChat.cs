using System;
using System.Collections.Generic;
using System.Linq;
using ngov3;
using NGO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace OllamaJine
{
    /// <summary>
    /// The chat during a stream. The model writes most of the comments while the stream is running, and the player can write some, too: then
    /// Ame answers on air. Her script and everything that counts in the game stay as they are. The hateful comments, which
    /// lower her Stress when the player deletes them, and those that she can read out are still the game's own.
    /// The stream never waits for the viewers: a comment that isn't ready in time is just the original one.
    /// </summary>
    internal sealed class StreamChat : MonoBehaviour
    {
        private const int ReactionsToPlayer = 2; // comments
        private const int SpareComments = 45;    // the window has a fixed number of places, and the game adds up to 42 comments by itself
        private const float LongestWait = 30f;   // seconds that the end of the stream is put off for her answer
        private const int LinesToRemember = 3, ExchangesToRemember = 5;

        /// <summary>Her next words, and the comments that follow them.</summary>
        private sealed class Part
        {
            public string Line;
            public readonly List<string> Comments = new List<string>(); // the originals
            public bool Done;
        }

        private Live _live;
        private LiveScenario _scenario;
        private List<Playing> _script;           // what is left of the stream; the first one may be running already
        private Tongue _tongue;
        private string _action;
        private List<Part> _parts;
        private readonly List<string> _said = new List<string>();
        private readonly List<Exchange> _exchanges = new List<Exchange>();

        private Playing _current;                // what the game shows right now
        private bool _holding;                   // the stream waits for the player or for Ame's answer
        private float _readUntil;                // nor does it go on before the player has read the answer
        private readonly HashSet<string> _answers = new HashSet<string>(); // as they are in the script

        private List<Message> _viewers;          // the conversation with the model about the viewers' comments
        private readonly HashSet<string> _used = new HashSet<string>(); // what they have written
        private string[] _gestures;              // how she moves in this stream when she answers somebody

        // The question that the model is answering, only one at a time. If it has to be given up, it is still there to be asked again.
        private ServerCall _call;
        private ReplyReader _reader;             // null if the answer is only of use as a whole
        private Action<string> _onLine;          // called with every finished line
        private Action<string> _onEnd;           // called with the whole answer if the reader is null, or else with null

        private readonly List<string> _comments = new List<string>(); // the player's, not answered yet
        private float _waitingSince = float.MaxValue; // when the stream had nothing else left to show than its end
        private Exchange _new;                   // to which the viewers haven't reacted yet
        private readonly Queue<List<Message>> _judgements = new Queue<List<Message>>(); // how to ask what the player's comments did to her
        private RectTransform _box;
        private TMP_InputField _input;

        /// <summary>Adds the chat to a stream that has just begun, if it is one of those that allow it.</summary>
        public static void AddTo(Live live)
        {
            ModSettings.Reload();
            LiveScenario scenario = live.NowPlaying;
            if (!ModSettings.StreamChat.Value || ModSettings.Model.Value.Trim().Length == 0 || scenario == null || live.isUncontrollable || live.isOiwai) return;
            var events = SingletonMonoBehaviour<EventManager>.Instance;
            string action = StreamTalk.FreeStream(scenario.GetType().Name);
            if (action == null || events.nowEnding != EndingType.Ending_None || events.isHorror || events.isGedatsu) return;
            live.gameObject.AddComponent<StreamChat>().Begin(live, action);
        }

        private void Begin(Live live, string action)
        {
            _live = live;
            _scenario = live.NowPlaying;
            _script = _scenario.playing;
            _action = action;
            _tongue = Tongue.Of(Game.Language);
            _parts = Parts(_script);
            _gestures = _script.Where(next => next.henji != "").SelectMany(next => next.henjiAnim.Split(new[] { "___" }, StringSplitOptions.RemoveEmptyEntries)).ToArray();
            if (_script.Count > 0) _current = _script[0]; // the stream has started before this
            string own = action.Replace("_", "") + "_";
            _viewers = new List<Message>
            {
                new Message("system", StreamTalk.Viewers(_tongue, action, _scenario.title, SingletonMonoBehaviour<StatusManager>.Instance.GetStatus(StatusType.Follower),
                    StreamTalk.ExampleIds.Where(id => !id.StartsWith(own, StringComparison.Ordinal)).Select(id => NgoEx.Kome(id, Game.Language))))
            };
            BuildInput();
        }

        private static List<Part> Parts(List<Playing> script)
        {
            var parts = new List<Part> { new Part() };
            foreach (Playing next in script)
            {
                if (next.isJimaku) parts.Add(new Part { Line = next.nakami });
                else if (IsPlainComment(next)) parts[parts.Count - 1].Comments.Add(next.nakami);
            }
            return parts;
        }

        /// <summary>A comment that means nothing for the game, whether the player clicks on it or not.</summary>
        private static bool IsPlainComment(Playing next)
        {
            return !next.isJimaku && !next.isYohaku && !next.isSetting && !next.startReading && next.henji == "" && next.nakami != ""
                && next.color == SuperchatType.White && next.diffStatusType != StatusType.Stress;
        }

        /// <summary>The game shows the next part of the script. This comes right before that.</summary>
        public void OnPlay(LiveScenario scenario, Playing next)
        {
            if (scenario != _scenario) return;
            _current = next;
            if (!next.isJimaku) return;
            _said.Add(next.nakami);
            if (_said.Count > LinesToRemember) _said.RemoveAt(0);
            if (_answers.Contains(next.nakami)) _readUntil = Time.time + 1f + next.nakami.Length * (_tongue.EastAsian ? 0.15f : 0.07f);
        }

        private bool CurrentIsRunning { get { return _script.Count > 0 && _script[0].isJimaku == _current.isJimaku && _script[0].nakami == _current.nakami; } }

        /// <summary>How much is still to come after what the game shows right now.</summary>
        private int Remaining { get { return _script.Count - (CurrentIsRunning ? 1 : 0); } }

        /// <summary>Where something has to go to be the next thing that happens.</summary>
        private int Next { get { return CurrentIsRunning ? 1 : 0; } }

        private void Update()
        {
            try
            {
                if (_scenario.playing != _script || Remaining <= 0) { Stop(); return; } // skipped, or over
                bool waiting = _comments.Count > 0 && Remaining <= 1;
                if (!waiting) _waitingSince = float.MaxValue;
                else if (_waitingSince == float.MaxValue) _waitingSince = Time.unscaledTime;
                else if (Time.unscaledTime - _waitingSince > LongestWait)
                {
                    Plugin.Log.LogWarning("The stream ends without her answer, because the model takes too long.");
                    Stop();
                    return;
                }
                if (_call != null) Listen();
                if (!enabled) return; // there was an error
                if (_call == null) Ask();
                bool typing = _input.isFocused && _input.text.Trim().Length > 0;
                Hold(typing || waiting && _comments.Count > 0 || Time.time < _readUntil);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("The stream goes on without the model because of an error.\n" + e);
                Stop();
            }
        }

        private void Hold(bool hold)
        {
            // The guide for controllers stops the stream in the same way and lets it go on when it closes.
            if (hold) _scenario.isPause = true;
            else if (_holding) _scenario.isPause = GuideIsOpen;
            _holding = hold;
        }

        private static bool GuideIsOpen
        {
            get
            {
                var guides = SingletonMonoBehaviour<ControllerGuideManager>.Instance;
                return guides != null && guides.Guide != null && guides.Guide.IsShowing;
            }
        }

        private void Stop()
        {
            enabled = false;
            while (_judgements.Count > 0) Afterthoughts.JudgeLater(_judgements.Dequeue());
            if (_call != null) _call.Cancel();
            _call = null;
            Hold(false);
            if (_box != null) _box.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_call != null) _call.Cancel();
        }

        // ---- The model ----

        private void Ask()
        {
            if (!Server.IsKnown()) return;
            if (_comments.Count > 0) { AskAme(); return; }
            if (_judgements.Count > 0)
            {
                Send(ModSettings.QuietRequest(_judgements.Peek(), Feelings.Schema, true), null, null, answer => { _judgements.Dequeue(); Afterthoughts.Feel(answer, Game.Day); });
                return;
            }
            if (_new != null)
            {
                Exchange exchange = _new;
                AskViewers(StreamTalk.AskViewers(_tongue, exchange, ReactionsToPlayer), ReactionsToPlayer, React, () => _new = null);
                return;
            }
            Part part = _parts.Find(any => !any.Done && any.Comments.Any(comment => Find(comment) >= 0));
            if (part == null) return;
            int wanted = part.Comments.Count(comment => Find(comment) >= 0);
            AskViewers(StreamTalk.AskViewers(_tongue, part.Line, wanted), wanted, line => Replace(part, line), () => part.Done = true);
        }

        private void AskAme()
        {
            string comment = string.Join("\n", _comments);
            int asked = _comments.Count;
            List<Message> question = StreamTalk.Question(_tongue, _action, _scenario.title, _said, _exchanges.Skip(_exchanges.Count - ExchangesToRemember), comment);
            StreamTalk.Shorten(question, ModSettings.TokensToAsk);
            var answer = new List<string>();
            Send(ModSettings.StreamRequest(question), new ReplyReader(Game.Language, 2, StreamTalk.LineLength(_tongue) * 2 - 4), answer.Add, end =>
            {
                _comments.RemoveRange(0, asked);
                if (answer.Count > 0) Answer(comment, answer);
                else Plugin.Log.LogWarning("She has nothing to say to that comment.");
            });
        }

        private void AskViewers(string question, int comments, Action<string> onComment, Action onEnd)
        {
            var asked = new Message("user", question);
            _viewers.Add(asked);
            StreamTalk.Shorten(_viewers, ModSettings.TokensToAsk);
            var talk = _viewers.ToList();
            _viewers.RemoveAt(_viewers.Count - 1); // it only belongs to the conversation once it is answered
            var reader = new ReplyReader(Game.Language, comments);
            Send(ModSettings.StreamRequest(talk), reader, line =>
            {
                if (line.Length <= LongestComment && _used.Add(line)) onComment(line);
            }, end =>
            {
                if (reader.Bubbles.Count > 0)
                {
                    _viewers.Add(asked);
                    _viewers.Add(new Message("assistant", string.Join("\n", reader.Bubbles)));
                }
                onEnd();
            });
        }

        private int LongestComment { get { return _tongue.EastAsian ? 32 : 75; } }

        private void Send(ChatRequest request, ReplyReader reader, Action<string> onLine, Action<string> onEnd)
        {
            _reader = reader;
            _onLine = onLine;
            _onEnd = onEnd;
            _call = ServerCall.Chat(Server.Api, request, ModSettings.TimeoutSeconds.Value * 1000);
        }

        private void Listen()
        {
            string text, error;
            if (_reader == null)
            {
                if (!_call.ReadAll(out text, out error)) return;
            }
            else
            {
                bool over = _call.Read(out text, out error);
                foreach (string line in _reader.Feed(text)) _onLine(line);
                if (over) foreach (string line in _reader.Finish()) _onLine(line);
                if (!over && !_reader.Full) return;
                _call.Cancel(); // makes the model stop writing if it hasn't finished
            }
            _call = null;
            if (error != null)
            {
                Server.Forget();
                Plugin.Log.LogWarning("The stream goes on without the model: " + error);
                Stop();
                return;
            }
            _onEnd(_reader == null ? text : null);
        }

        // ---- Changing the script ----

        /// <summary>The place of a comment in what is still to come, or -1.</summary>
        private int Find(string comment)
        {
            for (int i = Next; i < _script.Count; i++)
                if (_script[i].nakami == comment && IsPlainComment(_script[i])) return i;
            return -1;
        }

        private void Replace(Part part, string line)
        {
            foreach (string original in part.Comments)
            {
                int place = Find(original);
                if (place < 0 || _used.Contains(original)) continue;
                Playing comment = _script[place];
                comment.nakami = line;
                _script[place] = comment;
                return;
            }
        }

        /// <summary>She answers the player as soon as she has finished her sentence, and then she goes on with her script.</summary>
        private void Answer(string comment, List<string> answer)
        {
            int place = Next;
            foreach (string part in answer)
            {
                string line = StreamTalk.Wrap(part, StreamTalk.LineLength(_tongue));
                string gesture = _gestures.Length == 0 ? "" : _gestures[UnityEngine.Random.Range(0, _gestures.Length)];
                _answers.Add(line);
                _script.Insert(place++, new Playing(true, line, StatusType.Tension, 0, 0, "", "", gesture, false));
            }
            var exchange = new Exchange { Comment = comment, Answer = string.Join(" ", answer) };
            _exchanges.Add(exchange);
            _new = exchange;
            JineChat.AddNote(StreamTalk.Note(_tongue, exchange));
            if (!ModSettings.ChangeStats.Value) return;
            var talk = _said.Skip(_said.Count - 1).Select(line => Line(line, true)).ToList();
            talk.Add(Line(comment, false));
            _judgements.Enqueue(Feelings.Question(talk, _tongue.Nick, ModSettings.TokensToAsk));
        }

        private static ChatLine Line(string text, bool fromAme)
        {
            return new ChatLine { Day = Game.Day, Part = Game.DayPart, FromAme = fromAme, Typed = true, Text = text, Source = text };
        }

        /// <summary>The viewers react to her answer, right after it.</summary>
        private void React(string line)
        {
            if (!HasRoom) return;
            int place = _script.FindLastIndex(next => next.isJimaku && _answers.Contains(next.nakami)) + 1;
            while (place < _script.Count && _used.Contains(_script[place].nakami) && IsPlainComment(_script[place])) place++;
            _script.Insert(Math.Max(Next, place), new Playing(false, line, StatusType.Tension, 0));
        }

        // ---- The player ----

        /// <summary>Whether there are enough places left in the window for the rest of the stream and some more comments.</summary>
        private bool HasRoom { get { return _live.CommentParent.childCount - _live.SelectableComments.Count > _script.Count(next => !next.isJimaku) + SpareComments; } }

        /// <summary>The game has only painted a text box below the chat. This puts a real one in its place.</summary>
        private void BuildInput()
        {
            _box = Widgets.Copy(AppType.Login, "Image/InputField (TMP)", _live.transform.Find("Body"));
            _box.name = "OllamaJine comment";
            Widgets.Place(_box, 788f, 586f, 388f, 40f);
            _input = _box.GetComponent<TMP_InputField>();
            Widgets.Outline(_box, _input);
            _input.textViewport.offsetMin = new Vector2(12f, 6f);
            _input.textViewport.offsetMax = new Vector2(-12f, -7f);
            _input.navigation = Widgets.NoKeys;
            _input.onValueChanged = new TMP_InputField.OnChangeEvent();
            _input.onEndEdit = new TMP_InputField.SubmitEvent();
            _input.onSubmit = new TMP_InputField.SubmitEvent();
            _input.onSubmit.AddListener(delegate { Comment(); });
            _input.characterLimit = StreamTalk.LongestComment;
            _input.lineType = TMP_InputField.LineType.SingleLine;
            _input.contentType = TMP_InputField.ContentType.Standard;
            _input.restoreOriginalTextOnEscape = false;
            _input.fontAsset = _live.CommentLabel.font;
            _input.text = "";
            ((TMP_Text)_input.placeholder).text = SettingsText.Of("Comment", Game.Language);
        }

        /// <summary>The player has written something. It is in the chat at once, and Ame answers when the model has thought of something.</summary>
        private void Comment()
        {
            string text = ReplyReader.WhatCanBeSaved(_input.text).Replace('\n', ' ');
            if (text.Length == 0 || !enabled || !HasRoom) return;
            _input.text = "";
            _input.ActivateInputField(); // stay ready for the next one

            _live.NewComment(new Playing(false, _tongue.Nick + ": " + text, StatusType.Tension, 0));
            TMP_Text shown = _live.SelectableComments[_live.SelectableComments.Count - 1].honbunView;
            shown.richText = shown.parseCtrlCharacters = false;
            shown.color = Widgets.Pink;
            _comments.Add(text);

            // This is more important than whatever the model is doing. The rest will be asked again.
            if (_call != null) _call.Cancel();
            _call = null;
        }
    }
}
