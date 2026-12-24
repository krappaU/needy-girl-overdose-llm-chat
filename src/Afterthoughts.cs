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
        private readonly Feelings _feelings = new Feelings();

        private List<OllamaCall.Message> _question;                       // what the model is to judge next, or null
        private OllamaCall _judging;                                      // set while it does
        private bool _atOnce;                                             // the player has gone on writing, so don't wait for the end of the reply
        private int _day, _part;                                          // when the player got the reply

        private readonly Queue<Chapter> _chapters = new Queue<Chapter>(); // those that still need a note
        private OllamaCall _noting;
        private Chapter _chapter;                                         // the one that the model is writing about

        public Afterthoughts(Memories memories) { _memories = memories; }

        /// <summary>The model has written a reply.</summary>
        /// <param name="question">See <see cref="Feelings.Question"/>.</param>
        /// <param name="finished">See <see cref="ChatLog.Finished"/>.</param>
        public void Begin(List<OllamaCall.Message> question, List<Chapter> finished)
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
            if (_question != null)
            {
                if (!GraphicsMemory.IsKnown()) return;
                _judging = Ask(_question, Feelings.Schema);
                _question = null;
            }
            if (_judging != null)
            {
                if (!replyIsOut && !_atOnce || !_judging.ReadAll(out answer, out error)) return;
                _judging = null;
                if (error == null) Feel(answer);
                else Fail("Her stats don't change: " + error);
            }
            else if (_noting != null)
            {
                if (!_noting.ReadAll(out answer, out error)) return;
                _noting = null;
                if (error == null) Remember(answer);
                else Fail("She can't remember day " + _chapter.Day + " yet: " + error);
            }
            else if (_chapters.Count > 0 && replyIsOut && GraphicsMemory.IsKnown())
            {
                _chapter = _chapters.Dequeue();
                _noting = Ask(Memories.Question(_chapter, Tongue.Of(Game.Language)), null);
            }
        }

        private OllamaCall Ask(List<OllamaCall.Message> messages, string format)
        {
            return OllamaCall.Chat(ModSettings.Url.Value.Trim(), ModSettings.BuildQuietBody(messages, format, _chapters.Count > 0), ModSettings.TimeoutSeconds.Value * 1000);
        }

        /// <summary>If one question fails, the next one would as well. There will be another chance after the next reply.</summary>
        private void Fail(string message)
        {
            Plugin.Log.LogWarning(message);
            _chapters.Clear();
        }

        private void Feel(string answer)
        {
            if (_day != Game.Day || _part != Game.DayPart) return; // the player has been quicker
            int stress, affection;
            string kind = _feelings.Read(answer, _day, Stat(StatusType.Stress), Stat(StatusType.Love), out stress, out affection);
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
