using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace OllamaJine
{
    /// <summary>One message in the chat, as the model gets to read it.</summary>
    internal sealed class ChatLine
    {
        public int Day, Part;   // when it was sent; the parts are noon, evening, night and past midnight
        public bool FromAme;
        public bool Typed;      // free text, and not one of the game's own messages
        public bool IsNote;     // nobody has written this; it only says what has happened
        public bool FromStream; // a note that contains the player's own words from a stream
        public string Text;
        public string Source;   // the same in every language: the name of a message or sticker from the game, or else what was typed

        /// <summary>For questions about the chat: the message on one line, and who wrote it.</summary>
        public string Told(string nick)
        {
            return (IsNote ? "" : FromAme ? "Ame: " : nick + ": ") + Text.Replace('\n', ' ');
        }
    }

    /// <summary>The messages of one day, or a part of them if there are many. Ame forgets them together, and has one memory of them.</summary>
    internal sealed class Chapter
    {
        public const int Longest = 40;   // lines
        public const int Largest = 1000; // tokens; so the model can read all of it to sum it up, even with the smallest context

        public readonly int Start; // the place of its first line in the log
        public readonly List<ChatLine> Lines = new List<ChatLine>();

        public Chapter(int start) { Start = start; }

        public int Day { get { return Lines[0].Day; } }

        /// <summary>Stands for exactly these messages. The same day looks different in another game, so it gets another key there.</summary>
        public string Key
        {
            get
            {
                ulong hash = 14695981039346656037; // FNV-1a
                foreach (ChatLine line in Lines) // the save is in UTF-8 as well, so whatever that can't hold makes no difference
                    foreach (byte b in Encoding.UTF8.GetBytes(line.Day + (line.FromAme ? "<" : ">") + line.Source + "\n"))
                        hash = unchecked((hash ^ b) * 1099511628211);
                return hash.ToString("x16", CultureInfo.InvariantCulture);
            }
        }
    }

    /// <summary>Everything that has been written in the chat, and how much of it fits into the model's context.</summary>
    internal sealed class ChatLog
    {
        private const int Least = 300; // tokens; there is always room for a few short lines
        private const int Shortest = 6; // this many of the latest lines are sent if they fit in any way
        private const int Step = 10;    // if not even the latest chapter fits, it loses this many lines at a time

        /// <summary>Oldest first.</summary>
        public readonly List<ChatLine> Lines;
        public readonly List<Chapter> Chapters = new List<Chapter>();

        /// <summary>All chapters except the one that is still being written.</summary>
        public List<Chapter> Finished { get { return Chapters.Take(Chapters.Count - 1).ToList(); } }

        public ChatLog(List<ChatLine> lines)
        {
            Lines = lines;
            Chapter last = null;
            int tokens = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                tokens += Tokens(lines[i].Text);
                if (last == null || last.Day != lines[i].Day || last.Lines.Count == Chapter.Longest || tokens > Chapter.Largest)
                {
                    Chapters.Add(last = new Chapter(i));
                    tokens = Tokens(lines[i].Text);
                }
                last.Lines.Add(lines[i]);
            }
        }

        /// <summary>
        /// The latest lines that fit into the given number of tokens. If that isn't everything, whole chapters are left out.
        /// A window that moved with every message would make Ollama read everything again each time, but it answers at once
        /// as long as the beginning of the conversation stays the same.
        /// </summary>
        public List<ChatLine> Latest(int tokens)
        {
            var starts = new HashSet<int>(Chapters.Select(chapter => chapter.Start));
            int last = Chapters.Count - 1;
            if (last > 0 && Chapters[last].Lines.Count < Step) last--; // there may be no note about this one yet, so part of it is better than nothing
            for (int i = last < 0 ? 0 : Chapters[last].Start; i < Lines.Count; i += Step) starts.Add(i);

            tokens = Math.Max(tokens, Least);
            int start = Math.Max(0, Lines.Count - 1);
            for (int i = Lines.Count - 1; i >= 0; i--)
            {
                tokens -= Tokens(Lines[i].Text);
                if (tokens < 0) break;
                if (i >= Lines.Count - Shortest || starts.Contains(i)) start = i;
            }
            return Lines.GetRange(start, Lines.Count - start);
        }

        /// <summary>A cautious guess: the real number depends on the model, but it is hardly ever higher than this.</summary>
        public static int Tokens(string text)
        {
            int tenths = 80; // every message costs a little extra
            foreach (char c in text) tenths += c < 0x80 ? 3 : c < 0x600 ? 4 : 10;
            return tenths / 10;
        }

        /// <summary>
        /// The lines as a conversation. Marks such as "(day 5, night)" tell the model how much time has passed; without them,
        /// Ame would still wait for yesterday's dinner. It always starts with such a mark and something from Ame, because some
        /// models refuse a conversation that doesn't start with the user, and others read the very first message as a part of
        /// their instructions and don't answer it.
        /// </summary>
        public static List<Message> Conversation(List<ChatLine> lines, string greeting)
        {
            var conversation = new List<Message>();
            for (int i = 0; i < lines.Count; i++)
            {
                ChatLine line = lines[i];
                if (i == 0 || line.Day != lines[i - 1].Day || line.Part != lines[i - 1].Part)
                    Add(conversation, "user", "(day " + line.Day.ToString(CultureInfo.InvariantCulture) + ", " + Persona.TimeOfDay(line.Part) + ")");
                if (i == 0 && !line.FromAme) Add(conversation, "assistant", greeting);
                Add(conversation, line.FromAme ? "assistant" : "user", line.Text);
            }
            return conversation;
        }

        private static void Add(List<Message> conversation, string role, string text)
        {
            int last = conversation.Count - 1;
            if (last >= 0 && conversation[last].Role == role)
                conversation[last] = new Message(role, conversation[last].Content + "\n" + text);
            else
                conversation.Add(new Message(role, text));
        }
    }
}
