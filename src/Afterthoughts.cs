using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using ngov3;

namespace OllamaJine
{
    /// <summary>
    /// What the model does after Ame's reply: it judges how the player's message felt to her, and it writes down what she should
    /// still know of earlier days. Nobody ever waits for this.
    /// </summary>
    internal sealed class Afterthoughts
    {
        private readonly Memories _memories;
        private static Feelings _feelings; // the chat and the stream share it, so both together have one limit per day

        private static readonly Queue<KeyValuePair<int, List<Message>>> Left = new Queue<KeyValuePair<int, List<Message>>>(); // from a stream, with the day
        private bool _judgingLeft;                             // the model is busy with the first of those

        private List<Message> _question;                       // what the model is to judge next, or null
        private ServerCall _judging;                                      // set while it does
        private bool _atOnce;                                             // the player has gone on writing, so don't wait for the end of the reply
        private int _day, _part;                                          // when the player got the reply

        private readonly Queue<Chapter> _chapters = new Queue<Chapter>(); // those that still need a note
        private ServerCall _noting;
        private Chapter _chapter;                                         // the one that the model is writing about

        public Afterthoughts(Memories memories)
        {
            _memories = memories;
            _feelings = new Feelings(); // another game has been loaded
            Left.Clear();
        }

        /// <summary>For comments on a stream that is over before the model could judge them.</summary>
        public static void JudgeLater(List<Message> question) { Left.Enqueue(new KeyValuePair<int, List<Message>>(Game.Day, question)); }

        /// <summary>The model has written a reply.</summary>
        /// <param name="question">See <see cref="Feelings.Question"/>.</param>
        /// <param name="finished">See <see cref="ChatLog.Finished"/>.</param>
        public void Begin(List<Message> question, List<Chapter> finished)
        {
            Stop();
            if (ModSettings.ChangeStats.Value) _question = question;
            _atOnce = false;
            _day = Game.Day;
            _part = Game.DayPart;
            foreach (Chapter chapter in _memories.Missing(finished)) _chapters.Enqueue(chapter);
        }

        /// <summary>The player has written again. The notes take too long now, but the last message still counts.</summary>
        public void Interrupt()
        {
            _atOnce = true;
            StopNoting();
        }

        public void Stop()
        {
            if (_judging != null) _judging.Cancel();
            _judging = null;
            _judgingLeft = false; // it will be asked again
            _question = null;
            StopNoting();
        }

        private void StopNoting()
        {
            if (_noting != null) _noting.Cancel();
            _noting = null;
            _chapters.Clear();
        }

        /// <summary>Call this once per frame, except while the game follows a script.</summary>
        /// <param name="replyIsOut">The player has seen all of the reply. What the talk does to Ame has to wait for that.</param>
        public void Update(bool replyIsOut)
        {
            string answer, error;
            if (_question == null && _judging == null && _noting == null && replyIsOut && Left.Count > 0)
            {
                if (Left.Peek().Key != Game.Day) { Left.Dequeue(); return; }
                if (!Server.IsKnown()) return;
                _judging = Ask(Left.Peek().Value, Feelings.Schema);
                _judgingLeft = true;
                _day = Game.Day;
                _part = Game.DayPart;
            }
            if (_question != null)
            {
                if (!Server.IsKnown()) return;
                _judging = Ask(_question, Feelings.Schema);
                _question = null;
            }
            if (_judging != null)
            {
                if (!replyIsOut && !_atOnce || !_judging.ReadAll(out answer, out error)) return;
                _judging = null;
                if (_judgingLeft) Left.Dequeue();
                _judgingLeft = false;
                if (error == null)
                {
                    if (_day == Game.Day && _part == Game.DayPart) Feel(answer, _day); // or else the player has been quicker
                }
                else Fail("Her stats don't change: " + error);
            }
            else if (_noting != null)
            {
                if (!_noting.ReadAll(out answer, out error)) return;
                _noting = null;
                if (error == null) Remember(answer);
                else Fail("She can't remember day " + _chapter.Day + " yet: " + error);
            }
            else if (_chapters.Count > 0 && replyIsOut && Server.IsKnown())
            {
                _chapter = _chapters.Dequeue();
                _noting = Ask(Memories.Question(_chapter, Tongue.Of(Game.Language)), null);
            }
        }

        private ServerCall Ask(List<Message> messages, string format)
        {
            return ServerCall.Chat(Server.Api, ModSettings.QuietRequest(messages, format, _chapters.Count > 0), ModSettings.TimeoutSeconds.Value * 1000);
        }

        /// <summary>If one question fails, the next one would as well. There will be another chance after the next reply.</summary>
        private void Fail(string message)
        {
            Plugin.Log.LogWarning(message);
            Server.Forget();
            _chapters.Clear();
        }

        /// <summary>Changes her stats according to the model's judgement.</summary>
        public static void Feel(string answer, int day)
        {
            int stress, affection;
            string kind = _feelings.Read(answer, day, Stat(StatusType.Stress), Stat(StatusType.Love), out stress, out affection);
            if (kind == null)
            {
                Plugin.Log.LogWarning("Her stats don't change, because the model's judgement makes no sense: \"" + answer + "\"");
                return;
            }
            Plugin.Log.LogInfo("Your message was " + kind + ": Stress " + stress.ToString("+0;-0;0") + ", Affection " + affection.ToString("+0;-0;0"));

            // The game brings the Task Manager to the front to show a change. But the player may be typing the next message.
            var windows = SingletonMonoBehaviour<WindowManager>.Instance;
            IWindow front = windows.WindowList.FirstOrDefault(window => window.activeState == ActiveState.Active
                && window.windowState != WindowState.minimized && window.windowState != WindowState.closed);
            Change(StatusType.Stress, stress);
            Change(StatusType.Love, affection);
            if (front != null) windows.Touched(front);
        }

        private static Stat Stat(StatusType type)
        {
            var status = SingletonMonoBehaviour<StatusManager>.Instance;
            return new Stat(status.GetStatus(type), status.GetMaxStatus(type));
        }

        private static void Change(StatusType stat, int by)
        {
            if (by != 0) SingletonMonoBehaviour<StatusManager>.Instance.UpdateStatus(stat, by).Forget();
        }

        private void Remember(string answer)
        {
            answer = ReplyReader.WithoutThoughts(answer);
            if (answer.Length == 0)
            {
                Fail("The model had nothing to say about day " + _chapter.Day);
                return;
            }
            try { _memories.Add(_chapter, answer); }
            catch (Exception e) { Plugin.Log.LogWarning("Can't save what she remembers: " + e.Message); }
        }
    }
}
