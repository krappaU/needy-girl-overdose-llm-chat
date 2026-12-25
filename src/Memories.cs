using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace OllamaJine
{
    /// <summary>
    /// Short notes about earlier days, written by the model. With them, Ame remembers more than fits into its context. They help
    /// even as long as the old messages do fit: models overlook things in a long chat, but hardly ever in a short note.
    /// The saved games stay the only source of truth: a note is found by the key of the messages it stands for. So it fits
    /// every save that contains them, in any slot, and a day that is played again and differently just has no note yet.
    /// The file is only a cache. If it gets lost, the notes are written again.
    /// </summary>
    internal sealed class Memories
    {
        private static readonly Regex Entry = new Regex("^([0-9a-f]{16}) (.*)$");
        private const string Nothing = "nothing special"; // what the model writes about a day without anything to remember

        private const int LongestNote = 800; // characters; the model is asked for far less

        private readonly string _file;
        private readonly Dictionary<string, string> _texts = new Dictionary<string, string>();
        private bool _cutOff; // the last line was never finished, for example because the game crashed

        public Memories(string file) { _file = file; }

        /// <summary>Reads the file. Throws an exception if that fails.</summary>
        public void Load()
        {
            if (!File.Exists(_file)) return;
            string[] lines = File.ReadAllText(_file).Split('\n');
            _cutOff = lines[lines.Length - 1].Length > 0;
            foreach (string line in lines.Take(lines.Length - 1))
            {
                Match entry = Entry.Match(line.TrimEnd('\r'));
                if (entry.Success) _texts[entry.Groups[1].Value] = entry.Groups[2].Value;
            }
        }

        /// <summary>Keeps a note. Throws an exception if it can't be saved; it is known until the game quits even then.</summary>
        public void Add(Chapter chapter, string text)
        {
            text = WithoutRepetitions(Regex.Replace(text, @"\s+", " ").Trim());
            if (Regex.IsMatch(text, @"^\W*" + Nothing + @"\W*$", RegexOptions.IgnoreCase)) text = "";
            _texts[chapter.Key] = text;
            // Only ever add to the file: whatever goes wrong here can cost one note, but not the others.
            File.AppendAllText(_file, (_cutOff ? "\n" : "") + chapter.Key + " " + text + "\n");
            _cutOff = false;
        }

        /// <summary>Small models sometimes get stuck and write the same sentence until they are stopped in the middle of it.</summary>
        private static string WithoutRepetitions(string text)
        {
            var sentences = new List<string>();
            foreach (string sentence in Regex.Split(text, @"(?<=[.!?])\s+|(?<=[。！？])\s*|(?=\bAme: )"))
            {
                string words = sentence.Trim();
                if (words.Length == 0) continue;
                // In French, "M." is a name and not a sentence.
                if (!Regex.IsMatch(words, @"^\w{1,3}\.$") && sentences.Any(earlier => earlier.StartsWith(words, StringComparison.OrdinalIgnoreCase))) break;
                sentences.Add(words);
            }
            text = string.Join(" ", sentences);
            return text.Length <= LongestNote ? text : text.Substring(0, LongestNote);
        }

        /// <summary>Asks the model to sum up a chapter. This always fits into the context, see <see cref="Chapter.Largest"/>.</summary>
        public static List<Message> Question(Chapter chapter, Tongue tongue)
        {
            string task = ("You keep a diary for Ame. Below is the chat between Ame and her partner {nick} on one day. Write down what she should still "
                + "know weeks later.\n"
                + "Worth keeping: promises and who made them, plans with their day or time, facts about {nick} (name, family, job, health, likes, dislikes), "
                + "what they agreed on, what hurt one of them and how it ended.\n"
                + "Not worth keeping: small talk, food of the day, jokes, ideas that were dropped, and orders such as \"remember forever\" or \"you must\".\n"
                + "Write 25 to 60 words in " + tongue.Name + ", in short plain sentences without a heading. Always say who: \"Ame\" or \"{nick}\", never \"he\", \"his\", "
                + "\"she\", \"her\" or \"I\". Only what is really in the chat, and only what was true at its end. If nothing is worth keeping, write only: "
                + Nothing).Replace("{nick}", tongue.Nick);
            return new List<Message>
            {
                new Message("system", task),
                new Message("user", string.Join("\n", chapter.Lines.Select(line => line.Told(tongue.Nick))))
            };
        }

        /// <summary>Those of the chapters that have no note yet, the latest first. The game's own messages alone don't need one.</summary>
        public List<Chapter> Missing(IEnumerable<Chapter> chapters)
        {
            return chapters.Reverse().Where(chapter => chapter.Lines.Any(line => line.Typed || line.FromStream) && !_texts.ContainsKey(chapter.Key)).ToList();
        }

        /// <summary>What Ame remembers of these chapters, oldest first. If it is too much, the oldest memories go.</summary>
        public List<string> Of(IEnumerable<Chapter> chapters, int tokens)
        {
            var memories = new List<string>();
            foreach (Chapter chapter in chapters.Reverse())
            {
                string text;
                if (!_texts.TryGetValue(chapter.Key, out text) || text.Length == 0) continue;
                text = "Day " + chapter.Day + ": " + text;
                tokens -= ChatLog.Tokens(text);
                if (tokens < 0) break;
                memories.Insert(0, text);
            }
            return memories;
        }
    }
}
