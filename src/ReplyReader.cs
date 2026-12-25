using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using ngov3;

namespace OllamaJine
{
    /// <summary>
    /// Turns the model's streamed text into chat bubbles. A bubble is ready as soon as its line is complete,
    /// so Ame's first message can appear while the model is still writing the next one.
    /// </summary>
    internal sealed class ReplyReader
    {
        private const RegexOptions IgnoreCase = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly Regex Control = new Regex(@"<\|[^<>\s]{0,40}>|<[^<>\s]{0,40}\|>"); // <|im_end|>, <|channel|>, <turn|>
        private static readonly Regex LineBreak = new Regex(@"\\n|<br\s*/?>|[\r\u2028\u2029]", IgnoreCase); // small models write a literal \n
        private static readonly Regex Tag = new Regex(@"<(?:/?[a-zA-Z]|#)[^<>]{0,200}>"); // but not </3
        private static readonly Regex Thoughts = new Regex(@"^.*</think>|<think>.*$", IgnoreCase | RegexOptions.Singleline);
        private static readonly Regex Bullet = new Regex(@"^\s*(?:[-•>]\s+|\*\s+|(?:[1-9]|10)[.)]\s+)"); // a higher number is a date, as in "24. Dezember"
        // A colon after a name marks the speaker, unless it starts an emoticon such as :) or :D
        private const string Colon = @"(?:：(?![()（）])|:(?=\s|$|[""“「『*]|(?![DPpOo]+\b)\p{L}{2}))";
        private static readonly Regex PlayerLabel = new Regex(@"^[ *]*" + Colon);
        private static readonly Regex OwnName = new Regex(@"^\s*(?:\*\*)?(?:ame(?:-chan)?|kangel|assistant|me|あめ(?:ちゃん)?|糖糖|아메|амэ)(?:\*\*)?\s*" + Colon + @"\s*(?:\*\*)?\s*", IgnoreCase);
        // The next four have to spare kaomoji such as (*´ω`*) or (T_T), and censored words such as f*ck.
        private static readonly Regex Narration = new Regex(@"^(?=.*\p{L}{2})(?:\*[^*]+\*|\([^()]*\)|（[^（）]*）|\[[^\[\]]*\])[.!]?$");
        // *sighs* at the start of a line or after a sentence, and *several words* anywhere. Elsewhere it is just an *important* word.
        private static readonly Regex Action = new Regex(@"^\*(?=[^*]*\p{L}{2})[^*]+\*(?![\p{Ll}\p{Lu}\d*])\s*|\*(?=\S)[^*]*\s[^*]*(?<=\S)\*(?![\p{Ll}\p{Lu}\d*])|(?<=[.!?~…♡♥]\s*)\*(?=[^*]*\p{L}{2})[^*]+\*(?=\s|$)");
        private static readonly Regex Marks = new Regex(@"(?<![\p{Ll}\p{Lu}\d*])\*\*(?=[^\s*])(.+?)(?<=[^\s*])\*\*(?!\*)|^\*\*(?=[^\s*])|(?<=[^\s*])\*\*$"
            + @"|(?<!\w)__(?=[^\s_])(.+?)(?<=[^\s_])__(?!\w)|`(?=\w)([^`]*\w)`|^```.*");
        private static readonly Regex Emphasis = new Regex(@"(?<![\p{Ll}\p{Lu}\d*])\*(?=[\p{L}\d-[ωΦ]])([^*]*(?<=\S))\*(?![\p{Ll}\p{Lu}\d*])");
        private static readonly Regex Apostrophe = new Regex(@"(?<=\p{L})['’](?=\p{L})");
        private static readonly Regex FullStop = new Regex(@"(?<![.…])[.。]$");
        private static readonly Regex Word = new Regex(@"[\p{L}'’]+");
        // :D ;P xD D: T_T
        private static readonly Regex Face = new Regex(@"[:;=][-']?[DPOSX]+(?![\p{L}\d])|(?<![\p{L}\d])(?:[xXхХ][DД]+|D[:;=]|[TQOUtqou][_.]+[TQOUtqou])(?![\p{L}\d])");
        private static readonly Regex Spaces = new Regex(@"[ \t\u00a0]{2,}");

        private const int LongestLine = 600; // a model that never breaks its lines still has to stop somewhere
        private const int MostUseless = 10;  // and so does one that repeats itself, or writes nothing but emoji or empty lines

        private readonly LanguageType _language;
        private readonly Tongue _tongue;
        private readonly Regex _streamerName;
        private readonly int _maxBubbles, _maxLength;
        private readonly bool _spoken;
        private readonly List<string> _sent = new List<string>();
        private string _pending = "";
        private bool _thinking;
        private int _useless; // lines in a row from which nothing was left

        public ReplyReader(LanguageType language, int maxBubbles)
        {
            _language = language;
            _tongue = Tongue.Of(language);
            _maxBubbles = maxBubbles;
            _maxLength = _tongue.MaxLength;
            _streamerName = new Regex(@"^\s*(?:\*\*)?" + Regex.Escape(_tongue.Angel) + @"(?:\*\*)?\s*" + Colon + @"\s*(?:\*\*)?\s*", IgnoreCase);
        }

        /// <summary>For what she says in a stream. The subtitles there don't look like text messages.</summary>
        public ReplyReader(LanguageType language, int maxLines, int maxLength) : this(language, maxLines)
        {
            _maxLength = maxLength;
            _spoken = true;
        }

        /// <summary>True once Ame has said enough, or the model started to write the player's lines as well.</summary>
        public bool Full { get; private set; }

        /// <summary>Everything usable that has come out so far.</summary>
        public IList<string> Bubbles { get { return _sent; } }

        /// <summary>Adds streamed text and returns the bubbles that are now complete.</summary>
        public List<string> Feed(string text)
        {
            _pending += text;
            var ready = new List<string>();
            int end;
            while ((end = _pending.IndexOf('\n')) >= 0 || _pending.Length > LongestLine)
            {
                if (end < 0) end = Math.Max(_pending.LastIndexOf(' '), LongestLine / 2);
                string line = _pending.Substring(0, end);
                _pending = _pending.Substring(char.IsWhiteSpace(_pending[end]) ? end + 1 : end);
                ReadLine(line, ready);
            }
            return ready;
        }

        /// <summary>Call this when the model has finished; the last line has no line break.</summary>
        public List<string> Finish()
        {
            var ready = new List<string>();
            ReadLine(_pending, ready);
            _pending = "";
            return ready;
        }

        private void ReadLine(string line, List<string> ready)
        {
            line = WithoutThinking(line);
            Match control = Control.Match(line); // the model has left its reply, and nothing after this is meant for the player
            if (control.Success) line = line.Substring(0, control.Index);
            foreach (string part in LineBreak.Split(line))
            {
                if (Full) return;
                if (SpeaksForPlayer(part)) { Full = true; return; }
                int before = _sent.Count;
                foreach (string piece in Fit(Clean(part), _maxLength))
                {
                    string bubble = Finish(piece);
                    if (bubble.Length == 0 || _sent.Contains(bubble)) continue;
                    _sent.Add(bubble);
                    ready.Add(bubble);
                    if (_sent.Count >= _maxBubbles) { Full = true; return; }
                }
                if (_sent.Count > before || _thinking) _useless = 0;
                else if (++_useless == MostUseless) { Full = true; return; }
            }
            if (control.Success) Full = true;
        }

        /// <summary>A complete answer without the model's reasoning, and without anything that it has written after its end.</summary>
        public static string WithoutThoughts(string answer)
        {
            answer = Thoughts.Replace(answer, "");
            Match control = Control.Match(answer);
            return (control.Success ? answer.Substring(0, control.Index) : answer).Trim();
        }

        /// <summary>Ollama normally separates a model's reasoning, but some models put it in the reply itself.</summary>
        private string WithoutThinking(string line)
        {
            var kept = new StringBuilder();
            int from = 0;
            while (from < line.Length)
            {
                string marker = _thinking ? "</think>" : "<think>";
                int at = line.IndexOf(marker, from, StringComparison.OrdinalIgnoreCase);
                if (!_thinking) kept.Append(line, from, (at < 0 ? line.Length : at) - from);
                if (at < 0) break;
                _thinking = !_thinking;
                from = at + marker.Length;
            }
            return kept.ToString();
        }

        private bool SpeaksForPlayer(string line)
        {
            line = line.TrimStart(' ', '*');
            foreach (string name in new[] { _tongue.Nick, "user", "player", "you" })
                if (line.StartsWith(name, StringComparison.OrdinalIgnoreCase) && PlayerLabel.IsMatch(line.Substring(name.Length))) return true;
            return false;
        }

        private string Clean(string s)
        {
            s = Tag.Replace(s, "");
            if (!_tongue.EastAsian) s = Straighten(s);
            s = _streamerName.Replace(OwnName.Replace(Bullet.Replace(s, ""), ""), "").Trim();
            if (Narration.IsMatch(s)) return "";
            s = Marks.Replace(s, "$1$2$3");
            s = Emphasis.Replace(Action.Replace(s, ""), "$1");
            return StripQuotes(Spaces.Replace(StripEmoji(s), " ").Trim()).Trim();
        }

        private string Finish(string s)
        {
            s = s.Trim();
            if (!_spoken)
            {
                s = FullStop.Replace(s, "");
                if (_language == LanguageType.EN) s = Apostrophe.Replace(s, "");
                if (_tongue.Lowercase) s = Lowercase(s);
            }
            // The game keeps a prefab's sample text in the bubble if it is given nothing visible to show.
            return s.Any(c => !char.IsWhiteSpace(c)) ? s : "";
        }

        /// <summary>
        /// Lowercases everything but SHOUTED words and emoticons. A single letter, as in "I AM", belongs to the next word, or else to the last one.
        /// </summary>
        private static string Lowercase(string s)
        {
            MatchCollection words = Word.Matches(s);
            var sb = new StringBuilder(s);
            for (int i = 0; i < words.Count; i++)
            {
                Match word = words[i];
                bool single = word.Length == 1 && words.Count > 1;
                if (IsShouted(single ? words[i + 1 < words.Count ? i + 1 : i - 1].Value : word.Value)) continue;
                sb.Remove(word.Index, word.Length).Insert(word.Index, word.Value.ToLowerInvariant());
            }
            foreach (Match face in Face.Matches(s)) sb.Remove(face.Index, face.Length).Insert(face.Index, face.Value);
            return sb.ToString();
        }

        private static bool IsShouted(string word)
        {
            return word.Count(char.IsLetter) >= 2 && word.Where(char.IsLetter).All(char.IsUpper);
        }

        /// <summary>The game's font draws typographic punctuation as wide as a Chinese character, which tears words apart.</summary>
        private static string Straighten(string s)
        {
            return s.Replace('‘', '\'').Replace('’', '\'').Replace('“', '"').Replace('”', '"')
                .Replace('–', '-').Replace('—', '-').Replace("…", "...");
        }

        private static string StripQuotes(string s)
        {
            const string open = "\"“”「『", close = "\"””」』";
            for (int i = 0; i < open.Length; i++)
                if (s.Length > 2 && s[0] == open[i] && s.IndexOf(close[i], 1) == s.Length - 1) return s.Substring(1, s.Length - 2);
            return s;
        }

        /// <summary>
        /// Drops what the game can't save: U+FFFF would end the file early, and half an emoji would come back as something else.
        /// </summary>
        public static string WhatCanBeSaved(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                bool pair = char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]);
                if (pair) sb.Append(s[i++]).Append(s[i]);
                else if (s[i] == '\t') sb.Append(' ');
                else if (s[i] == '\n' || s[i] >= ' ' && s[i] != '\uFFFF' && !char.IsSurrogate(s[i])) sb.Append(s[i]);
            }
            return sb.ToString().Trim();
        }

        /// <summary>
        /// Drops emoji and invisible joiners. The game can show most emoji, but Ame rarely uses them, and models overdo it.
        /// The hearts, stars and notes she does use stay.
        /// </summary>
        private static string StripEmoji(string s)
        {
            var sb = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++)
            {
                bool pair = char.IsHighSurrogate(s[i]) && i + 1 < s.Length && char.IsLowSurrogate(s[i + 1]);
                if (!pair && char.IsSurrogate(s[i])) continue;
                int code = pair ? char.ConvertToUtf32(s[i], s[i + 1]) : s[i];
                bool drop = code >= 0x1F000 && code <= 0x1FAFF || code >= 0xE0000 && code <= 0xE007F
                    || code >= 0x2600 && code <= 0x27BF && "★☆♡♥♪♫".IndexOf((char)code) < 0
                    || code == 0xFE0F || code == 0xFE0E || code == 0x200B || code == 0x200D || code == 0x20E3
                    || code == 0x2060 || code >= 0xFEFF && code <= 0xFFFF && (code == 0xFEFF || code >= 0xFFF0)
                    || code < ' ' && code != '\t';
                if (!drop) sb.Append(s, i, pair ? 2 : 1);
                if (pair) i++;
            }
            return sb.ToString();
        }

        /// <summary>Splits an overlong line at the ends of sentences, or at spaces if a sentence alone is too long.</summary>
        private static IEnumerable<string> Fit(string s, int max)
        {
            string current = "";
            foreach (string sentence in s.Length <= max ? new List<string> { s } : Sentences(s))
            {
                string piece = sentence.Trim();
                if (piece.Length == 0) continue;
                if (current.Length > 0 && current.Length + 1 + piece.Length > max) { yield return current; current = ""; }
                current = current.Length == 0 ? piece : current + " " + piece;
                while (current.Length > max)
                {
                    int cut = current.LastIndexOf(' ', max - 1, max / 2);
                    if (cut <= 0) cut = char.IsHighSurrogate(current[max - 1]) ? max - 1 : max;
                    yield return current.Substring(0, cut);
                    current = current.Substring(cut).Trim();
                }
            }
            if (current.Length > 0) yield return current;
        }

        private static List<string> Sentences(string s)
        {
            var sentences = new List<string>();
            int start = 0;
            for (int i = 0; i < s.Length - 1; i++)
            {
                bool latin = ".!?~…".IndexOf(s[i]) >= 0 && s[i + 1] == ' ';
                bool wide = "。！？…".IndexOf(s[i]) >= 0 && "。！？…!?".IndexOf(s[i + 1]) < 0;
                if (!latin && !wide) continue;
                sentences.Add(s.Substring(start, i + 1 - start));
                start = i + 1;
            }
            sentences.Add(s.Substring(start));
            return sentences;
        }
    }
}
