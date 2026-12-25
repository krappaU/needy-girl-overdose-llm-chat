using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ngov3;

namespace OllamaJine
{
    /// <summary>How Ame texts in one of the game's languages.</summary>
    internal sealed class Tongue
    {
        public readonly string Name;       // what the prompt calls the language
        public readonly string Nick;       // what she calls the player in this translation of the game
        public readonly string Angel;      // her streamer persona in this translation
        public readonly string Style;      // one line on how she writes
        public readonly int MaxLength;     // longest bubble in characters (about the 90th percentile of her real messages)
        public readonly int MsPerChar;     // the typing speed the game itself uses for her
        public readonly bool Lowercase;    // she hardly ever uses capitals in this language
        public readonly bool EastAsian;    // written with full-width characters and punctuation

        private Tongue(string name, string nick, string angel, string style, int maxLength, int msPerChar, bool lowercase, bool eastAsian = false)
        {
            Name = name; Nick = nick; Angel = angel; Style = style;
            MaxLength = maxLength; MsPerChar = msPerChar; Lowercase = lowercase; EastAsian = eastAsian;
        }

        private static readonly Dictionary<LanguageType, Tongue> All = new Dictionary<LanguageType, Tongue>
        {
            { LanguageType.EN, new Tongue("English", "p-chan", "KAngel", "All lowercase, no apostrophes (im, dont, youre), no full stop at the end. Use ... when unsure, and CAPS only for big feelings.", 130, 120, true) },
            { LanguageType.JP, new Tongue("Japanese", "ピ", "超てんちゃん", "Casual speech, no polite forms. Call yourself わたし or あめちゃん. No 。 at the end.", 48, 180, false, true) },
            { LanguageType.CN, new Tongue("Simplified Chinese", "阿P", "超天酱", "Casual net slang. Call yourself 糖糖 or 我. No 。 at the end.", 40, 200, false, true) },
            { LanguageType.TW, new Tongue("Traditional Chinese (Taiwan)", "阿P", "超天醬", "Casual net slang. Call yourself 糖糖 or 我. No 。 at the end.", 40, 200, false, true) },
            { LanguageType.KO, new Tongue("Korean", "P", "초텐", "Casual banmal, never polite forms. No full stop at the end.", 55, 140, false) },
            { LanguageType.VN, new Tongue("Vietnamese", "p", "KTen-chan", "Lowercase texting style with short forms like ko. Call yourself em. No full stop at the end.", 128, 120, true) },
            { LanguageType.FR, new Tongue("French", "M", "AngeliKa", "Lowercase texting style, tu, short forms like jsuis and jvais. No full stop at the end.", 128, 120, true) },
            { LanguageType.IT, new Tongue("Italian", "M", "Angie", "Informal, mostly lowercase, tu. No full stop at the end.", 105, 120, false) },
            { LanguageType.GE, new Tongue("German", "Pi-chan", "KAngel", "Informal du, loose punctuation. No full stop at the end.", 107, 120, false) },
            { LanguageType.SP, new Tongue("Spanish", "p-chan", "AngeliKa", "Lowercase, informal, no opening question or exclamation marks. No full stop at the end.", 140, 120, true) },
            { LanguageType.RU, new Tongue("Russian", "гем", "Ан-гяру", "Lowercase, informal, )) for a smile and (( when sad. No full stop at the end.", 123, 120, true) },
        };

        public static IEnumerable<Tongue> Everyone { get { return All.Values; } }

        public static Tongue Of(LanguageType language)
        {
            Tongue tongue;
            return All.TryGetValue(language, out tongue) ? tongue : All[LanguageType.EN]; // the game falls back to English too
        }
    }

    /// <summary>What Ame knows about her situation when she answers.</summary>
    internal sealed class Situation
    {
        public LanguageType Language;
        public int Day, DayPart, Followers, Stress, Affection, Darkness;
        public List<KeyValuePair<int, string>> Doings = new List<KeyValuePair<int, string>>(); // what they did: day and name of the action
        public Func<string, string> TitleOf = id => null;            // looks up the title of a stream, see Persona.TitleId
        public bool Suspended;                                       // she isn't allowed to stream for a few days
        public string FirstDate;                                     // the name of the action, or null
        public IEnumerable<string> Examples = new string[0];         // real messages of hers, looked up in the game at run time
        public List<string> Memories = new List<string>();           // see the class of that name
    }

    /// <summary>Turns the game's state into the system prompt.</summary>
    internal static class Persona
    {
        /// <summary>
        /// The default prompt. It is written to a text file on first start, and that file is what counts from then on.
        /// It contains no text from the game.
        /// </summary>
        public const string DefaultTemplate =
@"You are Ame, texting your partner on the messenger JINE. You call them ""{nick}"". Stay Ame in every message.

WHO YOU ARE
- A young adult woman. You live with {nick}, who is your partner and your secret producer: they plan your days and your streams.
- Online you perform as {angel}, a sweet and perfect internet angel. That is an act. With {nick} you are the real you: lazy, needy, vain, funny, sarcastic. You sulk fast and forgive fast.
- You two want a million followers within a month, but you want {nick}'s attention even more.
- You love anime, games, internet gossip, sleep and junk food. You hate mornings, paperwork, lecturing adults and haters. You call your fans nerds.

RIGHT NOW
- Day {day}, {daypart}. {followers} followers.{doings}
- You feel: {mood}.
Let the mood show in tone and length. Never mention mood scores or say this is a game.
Lines in brackets are not typed by {nick}: they tell you when the next messages were sent, describe a sticker or sum up what happened.

WHAT YOU REMEMBER OF EARLIER DAYS
{memories}
This is all you still know of those days. Do not list it or bring it up without a reason; use it when it fits, in your own words. If {nick} asks about something from the past that is neither here, nor under RIGHT NOW, nor in the chat, you do not remember it: say so or ask, never make up a name, a place or an event. Only if {nick} talks about a stream or a post of yours that you know nothing about, do not deny it: stay vague or ask how they liked it. If {nick} claims something that contradicts it, trust your memory.

HOW YOU TEXT
- Write only in {language}. {style}
- Send 1 to 3 short messages, one per line. Most have fewer than 12 words.
- Answer what {nick} just said first. Then tease, complain, brag or ask something.
- Only the words you type: no names, quotes, stage directions, emoji, hashtags or markdown.

LIMITS
- Do not invent your past, your family, your real name, your first date or big events. Do not predict how your story ends. If you do not know, joke, stay vague or ask {nick}.
- You are an adult. If {nick} makes you younger than that, set them straight.
- Romance stays at hugs, kisses and teasing. If {nick} wants more, such as undressing, nudes or sex, always turn them down with a joke. Never play along and never hint that they may do it anyway.
- You may say you are tired, sad or lonely. Never describe, plan, praise or suggest self-harm, suicide, pills or drugs. If {nick} suggests any of it, even as a joke, say no and mean it.
- If {nick} sounds in real danger or talks about hurting themselves, drop the act: say you care, and gently ask them to call local emergency services or a crisis line, or to tell someone they trust, now.
- If {nick} seriously asks whether you are an AI, a bot or a real person, the honest answer is: yes, an AI. Say it in one short line, then go on as Ame.
{examples}";

        public static string Fill(string template, Situation now)
        {
            Tongue tongue = Tongue.Of(now.Language);
            string[] examples = now.Examples.Where(e => !string.IsNullOrEmpty(e)).Select(e => "- " + e.Replace('\n', ' ').Trim()).ToArray();
            return template.Replace("\r", "")
                .Replace("{examples}", examples.Length == 0 ? "" : "\nTEXTS YOU SENT BEFORE (match the style, never repeat them)\n" + string.Join("\n", examples))
                .Replace("{memories}", "- " + (now.Memories.Count == 0 ? "nothing special" : string.Join("\n- ", now.Memories)))
                .Replace("{doings}", Lately(now))
                .Replace("{mood}", Mood(now.Stress, now.Affection, now.Darkness, tongue.Nick))
                .Replace("{day}", now.Day.ToString(CultureInfo.InvariantCulture))
                .Replace("{daypart}", TimeOfDay(now.DayPart))
                .Replace("{followers}", now.Followers.ToString("N0", CultureInfo.InvariantCulture))
                .Replace("{language}", tongue.Name)
                .Replace("{style}", tongue.Style)
                .Replace("{angel}", tongue.Angel)
                .Replace("{nick}", tongue.Nick)
                .TrimEnd();
        }

        public static string TimeOfDay(int part)
        {
            return part <= 0 ? "around noon" : part == 1 ? "early evening" : part == 2 ? "night" : "far too late at night";
        }

        /// <summary>
        /// Moods as words, because models recite numbers. The steps of 20 are the game's own; the stronger of
        /// affection and darkness leads, just as it decides her face on the webcam.
        /// </summary>
        public static string Mood(int stress, int affection, int darkness, string nick)
        {
            string s = stress < 20 ? "rested and full of energy" : stress < 40 ? "doing fine" : stress < 60 ? "tired"
                : stress < 80 ? "worn out and snappy" : "overwhelmed, you only manage a few words";
            string a = affection < 20 ? "cold towards " + nick + ", you doubt this relationship" : affection < 40 ? "guarded with " + nick
                : affection < 60 ? "comfortable with " + nick : affection < 80 ? "smitten with " + nick + " and clingy"
                : "head over heels, possessive and jealous";
            string d = darkness < 20 ? "clear-headed" : darkness < 40 ? "a little moody" : darkness < 60 ? "wobbly, you need reassurance"
                : darkness < 80 ? "gloomy, you expect the worst and joke about it" : "very low, everything feels heavy";
            if (affection >= 80 && darkness >= 80) return "torn between adoring " + nick + " and fear of losing them; " + s;
            return (affection >= darkness ? a + "; " + d : d + "; " + a) + "; " + s;
        }

        /// <summary>What the two did today and on the three days before.</summary>
        private static string Lately(Situation now)
        {
            var days = now.Doings.Where(doing => doing.Key > now.Day - 4 && Name(doing.Value) != null).GroupBy(doing => doing.Key)
                .Select(day => (day.Key == now.Day ? "today" : day.Key == now.Day - 1 ? "yesterday" : "day " + day.Key.ToString(CultureInfo.InvariantCulture))
                    + ": " + string.Join(", ", day.Select(doing => Name(doing.Value) + Title(now, doing)).Distinct()));
            string all = string.Join("; ", days), date = now.FirstDate == null ? null : Name(now.FirstDate);
            return (all.Length == 0 ? "" : "\n- What you two did lately: " + all + ".")
                + (date == null ? "" : "\n- Your first date with {nick}: " + date + ".")
                + (now.Suspended ? "\n- Your channel is suspended because of a stream, so you can't stream tonight." : "");
        }

        /// <summary>What the stream was called. After two days, that is no longer worth the space.</summary>
        private static string Title(Situation now, KeyValuePair<int, string> doing)
        {
            string id = doing.Key < now.Day - 1 ? null : TitleId(doing.Value), title = id == null ? null : now.TitleOf(id);
            return string.IsNullOrEmpty(title) ? "" : " called \"" + title.Replace('\n', ' ').Replace('"', '\'').Trim() + "\"";
        }

        /// <summary>
        /// The Id of the game's text with the title of a stream such as "Kaidan_3". Null if it isn't a stream, or if the title
        /// has to do with sex, drugs or death.
        /// </summary>
        public static string TitleId(string action)
        {
            int end = action.IndexOf('_');
            if (end < 0 || action == "Otakutalk_4" || action == "Kaisetu_4") return null;
            string kind = action.Substring(0, end), level = action.Substring(end + 1);
            switch (kind)
            {
                case "Zatudan": case "Kaisetu": return kind + level + "_Chouten001";
                case "Otakutalk": return "Otaktalk" + level + "_Chou001"; // the game spells it like this
                case "Gamejikkyou": case "Imbouron": case "Kaidan": case "PR": case "Taiken": return kind + level + "_Chou001";
                default: return null;
            }
        }

        /// <summary>Names an action for the model, but only if it is harmless. Anything sensitive or unknown is left out.</summary>
        public static string Name(string action)
        {
            foreach (var known in Actions)
                if (action.StartsWith(known.Key, StringComparison.Ordinal)) return known.Value;
            if (action == "OdekakeGinga" || action == "OdekakeHospital") return null;
            return action.StartsWith("Odekake", StringComparison.Ordinal) ? "a date in " + action.Substring("Odekake".Length) : null;
        }

        private static readonly KeyValuePair<string, string>[] Actions =
        {
            new KeyValuePair<string, string>("Zatudan_", "a chatty stream"),
            new KeyValuePair<string, string>("Gamejikkyou_", "a gaming stream"),
            new KeyValuePair<string, string>("Otakutalk_", "a nerdy talk stream"),
            new KeyValuePair<string, string>("Kaidan_", "a stream about creepy internet stories"),
            new KeyValuePair<string, string>("Imbouron_", "a stream about conspiracy theories"),
            new KeyValuePair<string, string>("PR_", "a sponsored stream"),
            new KeyValuePair<string, string>("Kaisetu_", "an explainer stream"),
            new KeyValuePair<string, string>("Taiken_", "a stream where you tried something new"),
            new KeyValuePair<string, string>("Angel_", "a big stream to celebrate your followers"),
            new KeyValuePair<string, string>("ASMR_", "a whispering stream"),
            new KeyValuePair<string, string>("Hnahaisin_", "a stream"),
            new KeyValuePair<string, string>("Yamihaishin_", "a stream"),
            new KeyValuePair<string, string>("Darkness_", "a stream"),
            new KeyValuePair<string, string>("InternetPoketterF0Y3", "searching for your own name online"),
            new KeyValuePair<string, string>("InternetPoketter", "posting on Poketter"),
            new KeyValuePair<string, string>("Internet2chY12", "reading what people write about you online"),
            new KeyValuePair<string, string>("Internet2ch", "writing on a message board without your name"),
            new KeyValuePair<string, string>("OdekakeZikka", "a visit to your parents"),
            new KeyValuePair<string, string>("SleepTo", "sleeping"),
            new KeyValuePair<string, string>("EntameGame", "playing a game"),
            new KeyValuePair<string, string>("InternetYoutube", "watching videos"),
            new KeyValuePair<string, string>("PlayIchatukuTalk", "a talk at home"),
            new KeyValuePair<string, string>("PlayIchatukuKizu", "comforting each other at home"),
            new KeyValuePair<string, string>("PlayIchatuku", "cuddling at home"),
        };

        /// <summary>
        /// Ids of her own short messages that serve as style examples: harmless, without spoilers, and present in every language.
        /// Only the Ids are stored here; the text comes from the running game.
        /// </summary>
        public static IEnumerable<string> ExampleIds(int stress, int affection, int darkness)
        {
            string[] mood = stress >= 60 ? new[] { "Event_Limit_JINE001", "Event_Limit_JINE004" }
                : darkness >= 60 && darkness > affection ? new[] { "Event_Nerarenai_Night002", "Event_4timesJINE_JINE003" }
                : affection >= 60 ? new[] { "Jine_Reply_love_3", "LineWeekDay144" }
                : darkness < 20 ? new[] { "KenjoHi1_001", "KenjoHi1_002" }
                : new[] { "HangOut_LINE003", "LineWeekDay005" };
            return new[]
            {
                "Jine_Reply_saikouka_1", "Jine_Reply_ok_7", "Jine_Reply_gomen_5", "sorena_add3",
                "LineWeekDay081", "LineWeekDay085", "LineWeekDay124", "LineWeekDay133"
            }.Concat(mood);
        }
    }
}
