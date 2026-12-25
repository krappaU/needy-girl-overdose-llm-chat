using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OllamaJine
{
    /// <summary>One comment of the player in the stream chat, and what Ame has said about it.</summary>
    internal sealed class Exchange
    {
        public string Comment, Answer;
    }

    /// <summary>What the model is asked during a stream, and what the texts have to look like there.</summary>
    internal static class StreamTalk
    {
        public const int LongestComment = 120; // characters, for the player
        private const string Mark = "▶ live";  // marks the chat's notes about a stream; saved games contain it
        private static readonly Regex Scenario = new Regex(@"^Netatip_([A-Za-z]+)_Level([1-4])$");

        /// <summary>
        /// The action that belongs to the script of a stream, such as "Zatudan_2", or null if the script has to stay as it is: the story, the
        /// celebrations, the last stream of each kind, and those about sex, drugs or death.
        /// </summary>
        public static string FreeStream(string scenario)
        {
            Match match = Scenario.Match(scenario);
            string action = match.Groups[1].Value + "_" + match.Groups[2].Value;
            return match.Success && (Persona.TitleId(action) != null || action == "ASMR_1" || action == "ASMR_2") ? action : null;
        }

        private static string Setting(string action, string title)
        {
            return "This is " + Persona.Name(action).Replace("you ", "she ") + " called \"" + OneLine(title).Replace('"', '\'') + "\".";
        }

        /// <summary>The system prompt for everybody in the chat except for the player.</summary>
        /// <param name="examples">Comments from other streams, from the running game.</param>
        public static string Viewers(Tongue tongue, string action, string title, int followers, IEnumerable<string> examples)
        {
            string[] style = examples.Where(example => !string.IsNullOrEmpty(example)).Select(OneLine).ToArray();
            return ("You write the live chat of a stream: short comments by many different viewers.\n"
                + "The streamer is {angel}, a cute internet angel who calls her fans nerds. " + Setting(action, title) + " She has "
                + followers.ToString("N0", CultureInfo.InvariantCulture) + " followers.\n\n"
                + "The viewers are fans. They joke, cheer, tease her, ask her things, say something silly about themselves or answer each other. "
                + "No two of them sound alike.\n"
                + "- React to what she has just said, to its details.\n"
                + "- Write in {language}, like people type in a fast chat: 1 to 10 words, slang, sometimes only a reaction.\n"
                + "- One comment per line. No names, numbers, quotes or hashtags.\n"
                + "- Keep it harmless: nothing sexual, nothing about self-harm or drugs, no real people, no slurs."
                + (style.Length == 0 ? "" : "\n\nComments from her other streams, only to show the style:\n" + string.Join("\n", style)))
                .Replace("{angel}", tongue.Angel).Replace("{language}", tongue.Name);
        }

        /// <param name="line">What she has just said, or null if the stream begins.</param>
        public static string AskViewers(Tongue tongue, string line, int comments)
        {
            return (line == null ? "The stream begins, and everybody says hello." : tongue.Angel + " says: \"" + OneLine(line) + "\"") + Wanted(comments);
        }

        public static string AskViewers(Tongue tongue, Exchange exchange, int comments)
        {
            return "A viewer called " + tongue.Nick + " writes: \"" + OneLine(exchange.Comment) + "\"\n"
                + tongue.Angel + " answers: \"" + OneLine(exchange.Answer) + "\"" + Wanted(comments);
        }

        private static string Wanted(int comments) { return "\n\nWrite " + comments + (comments == 1 ? " comment." : " comments."); }

        /// <summary>What the model is asked when the player has written something.</summary>
        /// <param name="said">What she has said lately.</param>
        /// <param name="before">What the two have said to each other in this stream.</param>
        public static List<Message> Question(Tongue tongue, string action, string title, IEnumerable<string> said, IEnumerable<Exchange> before, string comment)
        {
            string rules = ("You are {angel}, a streamer who is live right now: a sweet, bubbly and cheeky internet angel who calls her fans nerds. "
                + Setting(action, title).Replace("she ", "you ") + "\n"
                + "A viewer called {nick} writes in the chat, and you answer on air. {nick} is secretly your partner, who lives with you and produces your streams. "
                + "You are happy to see them there, but the audience must not find out: treat them like any other fan, perhaps with a little wink.\n"
                + "- Say 1 or 2 short sentences in {language}, at most 25 words. Only what you say out loud: no quotes, actions, emoji or hashtags.\n"
                + "- Answer what {nick} wrote. Stay cheerful. If it is mean, tease back.\n"
                + "- Never call {nick} your partner or producer, and never reveal anything private.\n"
                + "- Never talk about sex, self-harm or drugs. If {nick} wants that, turn it down with a joke. If {nick} seems to be in real danger, say that you care "
                + "and that they should call a crisis line or somebody they trust now.\n"
                + "- If {nick} seriously asks whether you are an AI, say yes in one short line.").Replace("{angel}", tongue.Angel).Replace("{nick}", tongue.Nick)
                .Replace("{language}", tongue.Name);
            string talk = string.Join(" ", said.Select(OneLine));
            if (talk.Length > 0) rules += "\n\nWhat you have just said on air: \"" + talk + "\"";
            var question = new List<Message> { new Message("system", rules) };
            foreach (Exchange exchange in before)
            {
                question.Add(new Message("user", exchange.Comment));
                question.Add(new Message("assistant", exchange.Answer));
            }
            question.Add(new Message("user", comment));
            return question;
        }

        /// <summary>Forgets the oldest questions and answers until the rest fits. The first message, with the rules, always stays.</summary>
        public static void Shorten(List<Message> talk, int tokens)
        {
            while (talk.Count > 3 && talk.Sum(message => ChatLog.Tokens(message.Content)) > tokens) talk.RemoveRange(1, 2);
        }

        /// <summary>How many characters fit in one line of the subtitles. These are the longest lines the game itself has there.</summary>
        public static int LineLength(Tongue tongue) { return tongue.EastAsian ? 20 : tongue.Name == "Korean" ? 25 : 48; }

        /// <summary>Breaks a text into lines, because neither the subtitles nor the notes in JINE do that by themselves.</summary>
        public static string Wrap(string text, int width)
        {
            var wrapped = new StringBuilder();
            foreach (string line in text.Split('\n'))
            {
                string rest = line.Trim();
                while (rest.Length > width)
                {
                    int cut = rest.LastIndexOf(' ', width, width / 2 + 1);
                    // Without spaces, as in Japanese, break after a comma or a full stop if there is one in the second half of the line.
                    if (cut <= 0) cut = rest.LastIndexOfAny(Pauses, width - 1, width / 2) + 1;
                    if (cut <= 0) cut = char.IsHighSurrogate(rest[width - 1]) ? width - 1 : width;
                    wrapped.Append(rest.Substring(0, cut).TrimEnd()).Append('\n');
                    rest = rest.Substring(cut).TrimStart();
                }
                wrapped.Append(rest).Append('\n');
            }
            return wrapped.ToString().TrimEnd('\n');
        }

        private static readonly char[] Pauses = "、。，！？…～ ".ToCharArray();

        /// <summary>What JINE keeps of it. The player sees this text, and Ame can remember it.</summary>
        public static string Note(Tongue tongue, Exchange exchange)
        {
            int width = LineLength(tongue) * 4 / 5;
            return Mark + "\n" + Wrap(tongue.Nick + ": " + OneLine(exchange.Comment), width) + "\n" + Wrap(tongue.Angel + ": " + OneLine(exchange.Answer), width);
        }

        /// <summary>The same for the model, or null if the text is not one of these notes.</summary>
        public static string ReadNote(string text)
        {
            if (text == null || !text.StartsWith(Mark + "\n", StringComparison.Ordinal)) return null;
            foreach (Tongue tongue in Tongue.Everyone) // the note may be from a time when the game was set to another language
            {
                string player = Mark + "\n" + tongue.Nick + ":", ame = "\n" + tongue.Angel + ":";
                int answer = text.LastIndexOf(ame, StringComparison.Ordinal);
                if (!text.StartsWith(player, StringComparison.Ordinal) || answer < player.Length) continue;
                return "(While Ame was live, her partner wrote in the stream chat: \"" + OneLine(text.Substring(player.Length, answer - player.Length))
                    + "\" Ame answered on air: \"" + OneLine(text.Substring(answer + ame.Length)) + "\")";
            }
            return null;
        }

        private static string OneLine(string text) { return Regex.Replace(text, @"(?:<br\s*/?>|\s)+", " ", RegexOptions.IgnoreCase).Trim(); }

        /// <summary>Ids of comments that serve as style examples. Only the Ids are stored here; the text comes from the running game.</summary>
        public static readonly string[] ExampleIds =
        {
            "Zatudan1_Kuso004", "Zatudan1_Kuso007", "Zatudan2_Kuso001", "Zatudan2_Kuso009", "Zatudan2_Kuso013", "Gamejikkyou1_Kuso002",
            "Gamejikkyou1_Kuso010", "Gamejikkyou1_Kuso017", "Kaisetu1_Kuso007", "Kaisetu1_Kuso010", "PR1_Kuso011"
        };
    }
}
