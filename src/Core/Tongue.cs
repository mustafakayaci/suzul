// The languages of Süzül. Turkish and English stand side by side in the code, as Settings.L("Türkçe", "English"). Every other language is one text file in lang/:
// the English text and below it the translation. A text that is missing there appears in English, and LanguageTests says which ones are missing.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    public sealed class TongueInfo { public string Code, Name, Region; }

    public static class Tongue
    {
        /// <summary>In the order of the settings. A new language needs a line here, lang/xx.txt and lang/xx.commands.txt.</summary>
        public static readonly TongueInfo[] All = {
            new TongueInfo { Code = "en", Name = "English", Region = "en-US" }, new TongueInfo { Code = "tr", Name = "Türkçe", Region = "tr-TR" },
            new TongueInfo { Code = "de", Name = "Deutsch", Region = "de-DE" }, new TongueInfo { Code = "zh", Name = "中文", Region = "zh-CN" } };
        public const string Usual = "en";

        public static bool Knows(string code) { return All.Any(t => t.Code == code); }
        /// <summary>Dates, numbers and capitals of a language.</summary>
        public static CultureInfo Culture(string code) { return CultureInfo.GetCultureInfo((All.FirstOrDefault(t => t.Code == code) ?? All[0]).Region); }

        static readonly object gate = new object(); static readonly Dictionary<string, Book> books = new Dictionary<string, Book>();
        /// <summary>The book of a language; an empty one when its file is missing, so that Süzül speaks English then.</summary>
        internal static Book Open(string code)
        {
            lock (gate)
            {
                Book b; if (books.TryGetValue(code, out b)) return b;
                try { using (Stream s = UiFiles.Open("lang." + code + ".txt")) using (var r = new StreamReader(s, Encoding.UTF8)) b = Book.Read(r.ReadToEnd()); }
                catch (IOException e) { ErrorLog.Write("language " + code, e); b = Book.Read(""); }
                return books[code] = b;
            }
        }
        internal static void Forget() { lock (gate) books.Clear(); }

        public static string Of(string code, string english) { return Open(code).Of(english) ?? english; }

        /// <summary>Between a Chinese character and a Latin word or a number stands a space, between two Chinese characters none: "打开 Chrome", "打开微信".</summary>
        static void Meet(StringBuilder b, string next)
        {
            if (next.Length == 0 || b.Length == 0) { b.Append(next); return; } char last = b[b.Length - 1], first = next[0];
            if (last == ' ' && b.Length > 1 && Wide(b[b.Length - 2]) && Wide(first)) b.Length--; else if (first == ' ' && next.Length > 1 && Wide(last) && Wide(next[1])) next = next.Substring(1);
            else if (Wide(last) && Narrow(first) || Narrow(last) && Wide(first)) b.Append(' '); b.Append(next);
        }
        static bool Wide(char c) { return c >= 0x2E80 && char.IsLetter(c); }
        static bool Narrow(char c) { return c < 0x2E80 && char.IsLetterOrDigit(c); }
        /// <summary>The same for a text that string.Format has put together.</summary>
        public static string Spaced(string s) { return Regex.Replace(s, @"(?<=[\u3400-\u9FFF]) (?=[\u3400-\u9FFF])", ""); }

        /// <summary>Texts of one language. {a}, {b} ... in a text are the places where the program puts something; {0} belongs to string.Format and stays as it is.</summary>
        internal sealed class Book
        {
            public readonly Dictionary<string, string> Texts = new Dictionary<string, string>();
            readonly Dictionary<char, List<Frame>> frames = new Dictionary<char, List<Frame>>(); const char Any = '\0';
            static readonly Regex Hole = new Regex(@"\{([a-z])\}", RegexOptions.CultureInvariant);

            sealed class Frame { public string First, Last, To; public string[] Holes; public int Weight; public string Pattern; Regex match; public Regex Match { get { return match ?? (match = new Regex(Pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant)); } } }      // made when it is needed: five hundred of them would hold up the start

            /// <summary>The English text on one line, the translation on the next after "= ". Lines with # are notes, a text that begins with # is written as \#. \n is a new line.</summary>
            public static Book Read(string file)
            {
                var b = new Book(); string from = null; int n = 0;
                foreach (string raw in file.Split('\n'))
                {
                    n++; string line = raw.TrimEnd('\r'); if (n == 1) line = line.TrimStart('\uFEFF'); if (line.Length == 0 || line[0] == '#') continue;
                    if (line.StartsWith("= ", StringComparison.Ordinal)) { if (from == null) throw new InvalidDataException("line " + n + ": a translation without its English text"); b.Add(from, Plain(line.Substring(2))); from = null; }
                    else { if (from != null) throw new InvalidDataException("line " + n + ": the text before this line has no translation"); from = Plain(line); }
                }
                if (from != null) throw new InvalidDataException("the last text has no translation"); return b;
            }
            internal static string Plain(string s) { return (s.StartsWith("\\#", StringComparison.Ordinal) ? s.Substring(1) : s).Replace("\\n", "\n"); }
            internal static string Coded(string s) { return (s.StartsWith("#", StringComparison.Ordinal) ? "\\" : "") + s.Replace("\r", "").Replace("\n", "\\n"); }

            void Add(string from, string to)
            {
                if (Texts.ContainsKey(from)) throw new InvalidDataException("twice: " + from); Texts[from] = to; if (!Hole.IsMatch(from)) return;
                string[] parts = Hole.Split(from); var p = new StringBuilder("^"); var holes = new List<string>(); int weight = 0;
                for (int i = 0; i < parts.Length; i++) if (i % 2 == 0) { p.Append(Regex.Escape(parts[i])); weight += parts[i].Length; } else { p.Append("(.*?)"); holes.Add(parts[i]); }
                var f = new Frame { First = parts[0], Last = parts[parts.Length - 1], To = to, Holes = holes.ToArray(), Weight = weight, Pattern = p.Append('$').ToString() };
                char key = f.First.Length > 0 ? f.First[0] : Any; List<Frame> l; if (!frames.TryGetValue(key, out l)) frames[key] = l = new List<Frame>(); int at = l.FindIndex(x => x.Weight < weight); l.Insert(at < 0 ? l.Count : at, f);
            }

            /// <summary>null: this text is not in the book.</summary>
            public string Of(string english)
            {
                string t; if (string.IsNullOrEmpty(english)) return english; if (Texts.TryGetValue(english, out t)) return t; Frame best = null; Match hit = null;
                foreach (char key in new[] { english[0], Any })
                {
                    List<Frame> l; if (!frames.TryGetValue(key, out l)) continue;
                    foreach (Frame f in l)
                    {
                        if (best != null && f.Weight <= best.Weight) break; if (!english.StartsWith(f.First, StringComparison.Ordinal) || !english.EndsWith(f.Last, StringComparison.Ordinal)) continue;
                        Match m = f.Match.Match(english); if (m.Success) { best = f; hit = m; break; }
                    }
                }
                if (best == null) return null;
                string[] p = Hole.Split(best.To); var b = new StringBuilder(p[0]);
                for (int i = 1; i < p.Length; i += 2) { int h = Array.IndexOf(best.Holes, p[i]); Meet(b, h < 0 ? "{" + p[i] + "}" : hit.Groups[h + 1].Value); Meet(b, p[i + 1]); } return b.ToString();
            }
        }
    }
}
