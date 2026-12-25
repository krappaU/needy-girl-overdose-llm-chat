using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OllamaJine
{
    /// <summary>
    /// Just enough JSON for talking to the servers. The game does ship Newtonsoft.Json, but Unity has stripped
    /// parts of it, so relying on it would be fragile.
    /// Objects parse to Dictionary&lt;string, object&gt;, arrays to List&lt;object&gt;, numbers to double.
    /// </summary>
    internal static class Json
    {
        public static string Quote(string s)
        {
            var sb = new StringBuilder((s ?? "").Length + 2).Append('"');
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        // Surrogates are escaped too, so a lone half can never produce invalid UTF-8.
                        if (c < ' ' || char.IsSurrogate(c)) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        /// <summary>Follows object keys from a parsed node. Returns null as soon as one is missing.</summary>
        public static object Get(object node, params string[] path)
        {
            foreach (string key in path)
            {
                var obj = node as Dictionary<string, object>;
                if (obj == null || !obj.TryGetValue(key, out node)) return null;
            }
            return node;
        }

        public static object Parse(string text)
        {
            int pos = 0;
            object value = ReadValue(text, ref pos, 0);
            SkipSpace(text, ref pos);
            if (pos != text.Length) throw Bad(text, pos);
            return value;
        }

        private static object ReadValue(string s, ref int i, int depth)
        {
            if (depth > 64) throw new FormatException("JSON is nested too deeply");
            SkipSpace(s, ref i);
            if (i >= s.Length) throw Bad(s, i);
            switch (s[i])
            {
                case '"': return ReadString(s, ref i);
                case 't': return ReadWord(s, ref i, "true", true);
                case 'f': return ReadWord(s, ref i, "false", false);
                case 'n': return ReadWord(s, ref i, "null", null);
                case '{':
                {
                    var obj = new Dictionary<string, object>();
                    i++;
                    SkipSpace(s, ref i);
                    if (Take(s, ref i, '}')) return obj;
                    while (true)
                    {
                        SkipSpace(s, ref i);
                        string key = ReadString(s, ref i);
                        SkipSpace(s, ref i);
                        if (!Take(s, ref i, ':')) throw Bad(s, i);
                        obj[key] = ReadValue(s, ref i, depth + 1);
                        SkipSpace(s, ref i);
                        if (Take(s, ref i, '}')) return obj;
                        if (!Take(s, ref i, ',')) throw Bad(s, i);
                    }
                }
                case '[':
                {
                    var list = new List<object>();
                    i++;
                    SkipSpace(s, ref i);
                    if (Take(s, ref i, ']')) return list;
                    while (true)
                    {
                        list.Add(ReadValue(s, ref i, depth + 1));
                        SkipSpace(s, ref i);
                        if (Take(s, ref i, ']')) return list;
                        if (!Take(s, ref i, ',')) throw Bad(s, i);
                    }
                }
                default:
                {
                    int start = i;
                    while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
                    double number;
                    if (!double.TryParse(s.Substring(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                        throw Bad(s, start);
                    return number;
                }
            }
        }

        private static string ReadString(string s, ref int i)
        {
            if (!Take(s, ref i, '"')) throw Bad(s, i);
            var sb = new StringBuilder();
            while (true)
            {
                if (i >= s.Length) throw Bad(s, i);
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }
                if (i >= s.Length) throw Bad(s, i);
                c = s[i++];
                switch (c)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        int code;
                        if (i + 4 > s.Length || !int.TryParse(s.Substring(i, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out code))
                            throw Bad(s, i);
                        sb.Append((char)code);
                        i += 4;
                        break;
                    default: sb.Append(c); break; // \" \\ \/
                }
            }
        }

        private static object ReadWord(string s, ref int i, string word, object value)
        {
            if (string.CompareOrdinal(s, i, word, 0, word.Length) != 0) throw Bad(s, i);
            i += word.Length;
            return value;
        }

        private static void SkipSpace(string s, ref int i)
        {
            while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
        }

        private static bool Take(string s, ref int i, char c)
        {
            if (i >= s.Length || s[i] != c) return false;
            i++;
            return true;
        }

        private static FormatException Bad(string s, int i)
        {
            return new FormatException("Unexpected JSON at character " + i + ": " + s.Substring(0, Math.Min(s.Length, 120)));
        }
    }
}
