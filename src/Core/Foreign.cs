// Commands in German, Chinese and every further language. The rules of Süzül know Turkish and English; a sentence in another language is turned into the English one that
// means the same ("mach Chrome auf" -> "open Chrome") and goes through the same rules. The sentences stand in lang/xx.commands.txt. What is not found there goes to the brain,
// in the user's own words.
//
//   open {app} = (öffne/starte) {app}; mach {app} auf        the English sentence, then the ways to say it; (a/b/) is a choice, an empty one may be left out
//   @when: in {n} minutes = in {n} (minute/minuten)          a part with a name of its own, used as {when} in other lines
//   @stop = stopp; halt                                      a list: Foreign.Is("stop", words)
//   @polite = bitte; kannst du                               left out when the sentence is not found with them
//   @and = und; und dann                                     between two commands
// {n} is a number, in digits or in words, {nn} one with two digits, {sum} numbers with the words of @op: between them; any other name that is no part is a text of any kind and is
// taken over as it was said. lang/README.md has the names of all lists and parts.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Suzul
{
    public static class Foreign
    {
        static readonly object gate = new object(); static readonly Dictionary<string, Speech> all = new Dictionary<string, Speech>();
        internal static void Forget() { lock (gate) all.Clear(); }
        /// <summary>What the user said, while the English sentence for it is looked at. Whoever remembers or compares the words needs these.</summary>
        [ThreadStatic] internal static string Said;
        /// <summary>For tests: a small language of their own.</summary>
        internal static void Use(string code, string commands) { lock (gate) all[code] = new Speech(commands); }
        /// <summary>null for English and Turkish, which the rules know themselves.</summary>
        internal static Speech Now { get { string code = Settings.Current.Language; return code == "en" || code == "tr" ? null : Open(code); } }
        internal static Speech Open(string code)
        {
            lock (gate)
            {
                Speech s; if (all.TryGetValue(code, out s)) return s;
                try { using (Stream f = UiFiles.Open("lang." + code + ".commands.txt")) using (var r = new StreamReader(f, Encoding.UTF8)) s = new Speech(r.ReadToEnd()); }
                catch (IOException e) { ErrorLog.Write("commands " + code, e); s = new Speech(""); }
                // What a program can do is listed in the user's language, and exactly these sentences must work.
                foreach (Pack p in ProgramPacks.All) foreach (PackCommand c in p.Commands) { string own = Tongue.Open(code).Of(c.En); if (own != null && own != c.En) s.Learn(c.En.Replace("#", "{n}"), own.Replace("#", "{n}")); }
                s.Ready(); return all[code] = s;
            }
        }

        /// <summary>The English sentence that means the same; null: this language needs none, or the sentence is not known.</summary>
        public static string English(string words) { Speech s = Now; return s == null ? null : s.English(words); }
        /// <summary>The sentence taken as it was said, with nothing left out as politeness: "打开百度贴吧", where 吧 belongs to the name. The second try.</summary>
        public static string AsSaid(string words) { Speech s = Now; return s == null || string.IsNullOrWhiteSpace(words) || words.Length > 600 ? null : s.AsSaid(words); }
        /// <summary>Does the file say with a "?" that this is for the brain? "Google ist langsam" is no search for "ist langsam", although English would read it so.</summary>
        public static bool ForBrain(string words) { Speech s = Now; return s != null && !string.IsNullOrWhiteSpace(words) && words.Length <= 600 && s.IsForBrain(words); }
        /// <summary>The same words when nothing is known about them. For rules that only look for a meaning.</summary>
        public static string EnglishOr(string words) { return English(words) ?? words; }
        /// <summary>Is this one of the words of a list, such as "stop"?</summary>
        public static bool Is(string list, string words) { Speech s = Now; return s != null && s.Is(list, words); }
        /// <summary>The same words again and again: "stopp stopp", "停停停".</summary>
        public static bool Only(string list, string words) { Speech s = Now; return s != null && s.Only(list, words); }
        /// <summary>A word of the list, and something behind it.</summary>
        public static bool Starts(string list, string words) { Speech s = Now; return s != null && s.Part(list, words, true, false); }
        public static bool Ends(string list, string words) { Speech s = Now; return s != null && s.Part(list, words, false, true); }
        public static bool Contains(string list, string words) { Speech s = Now; return s != null && s.Part(list, words, false, false); }

        internal sealed class Speech
        {
            sealed class Frame { public string[] Pieces, Names; public string To; public int Weight; }      // Pieces: the fixed text between the places, folded and without spaces
            sealed class Entry { public string Text, Then; public bool More, Open, Pause; }                   // Then: "schalt* … um", this has to stand further behind. More: "korrigier*", other letters may follow; Open: "*passwort", or stand before it. Pause: "nein,", a sign has to follow
            sealed class Table { public readonly Dictionary<string, string> Whole = new Dictionary<string, string>(); public readonly Dictionary<char, List<Frame>> Frames = new Dictionary<char, List<Frame>>(); }
            readonly Dictionary<string, Table> tables = new Dictionary<string, Table>(); readonly Dictionary<string, HashSet<string>> lists = new Dictionary<string, HashSet<string>>(); readonly Dictionary<string, List<string>> order = new Dictionary<string, List<string>>(); readonly Dictionary<string, List<Entry>> entries = new Dictionary<string, List<Entry>>();
            readonly List<string> twice = new List<string>(); HashSet<string> vocabulary; bool sorted; const char Any = '\0';
            /// <summary>The same words with two meanings, for the tests: a mistake in the file.</summary>
            public List<string> Conflicts
            {
                get
                {
                    var l = new List<string>(twice); foreach (var t in tables) { var seen = new Dictionary<string, string>(); foreach (var all in t.Value.Frames.Values) foreach (Frame f in all) { var id = new StringBuilder(); for (int k = 0; k < f.Names.Length; k++) id.Append(f.Pieces[k]).Append(" {").Append(IsApp(f.Names[k]) ? "app" : IsText(f.Names[k]) ? "x" : f.Names[k]).Append("} "); string key = id.Append(f.Pieces[f.Names.Length]).ToString(), old; if (!seen.TryGetValue(key, out old)) seen[key] = f.To; else if (old != f.To) l.Add(key + ": " + old + " | " + f.To); } } return l;
                }
            }

            public Speech(string file)
            {
                tables[""] = new Table(); int n = 0; var later = new List<string[]>();      // sentences wait until all parts are known, so the order of the lines does not matter
                foreach (string raw in file.Split('\n'))
                {
                    n++; string line = raw.Trim().TrimStart('\uFEFF'); if (line.Length == 0 || line[0] == '#') continue; string table = ""; int eq = line.IndexOf(" = ", StringComparison.Ordinal);
                    if (eq < 0) throw new InvalidDataException("line " + n + ": there is no \" = \"");
                    string to = line.Substring(0, eq).Trim(), ways = line.Substring(eq + 3);
                    if (to[0] == '@')
                    {
                        int colon = to.IndexOf(':'); if (colon < 0) { string name = to.Substring(1).Trim(); foreach (string w in Expand(ways)) { HashSet<string> set; if (!lists.TryGetValue(name, out set)) { lists[name] = set = new HashSet<string>(); order[name] = new List<string>(); entries[name] = new List<Entry>(); } string k = Bare(w), then = null, one = w; int gap = w.IndexOf('…'); if (gap > 0) { then = Bare(w.Substring(gap)); one = w.Substring(0, gap).Trim(); } if (k.Length == 0 || !set.Add(k)) continue; order[name].Add(w); entries[name].Add(new Entry { Text = gap > 0 ? Bare(one) : k, Then = then, Open = w[0] == '*', More = one.EndsWith("*", StringComparison.Ordinal), Pause = w.EndsWith(",", StringComparison.Ordinal) || w.EndsWith("，", StringComparison.Ordinal) }); } continue; }
                        table = to.Substring(1, colon - 1).Trim(); to = to.Substring(colon + 1).Trim(); if (!tables.ContainsKey(table)) tables[table] = new Table();
                    }
                    later.Add(new[] { table, to, ways });
                }
                foreach (string[] l in later) Learn(l[0], l[1], l[2]); Ready();
            }
            /// <summary>The longest and most exact come first.</summary>
            public void Ready()
            {
                if (sorted) return; sorted = true; foreach (var l in order.Values) l.Sort((a, b) => b.Length.CompareTo(a.Length)); foreach (var l in entries.Values) l.Sort((a, b) => b.Text.Length.CompareTo(a.Text.Length));
                foreach (Table t in tables.Values) foreach (char k in t.Frames.Keys.ToArray()) { Frame[] all = t.Frames[k].ToArray(); var by = new long[all.Length]; for (int i = 0; i < by.Length; i++) by[i] = -((long)all[i].Weight << 24) + i; Array.Sort(by, all); t.Frames[k] = new List<Frame>(all); }      // of two that weigh the same the first line of the file wins
            }
            public void Learn(string to, string way) { Learn("", to, way); }

            // Fifty thousand sentences are read while Süzül starts, so the pieces of a line are folded once and then only put together: "(öffne/starte) {app}" is a row of choices, each of
            // them a row of texts and places.
            sealed class Bit { public string Text, Hole; }
            void Learn(string table, string to, string ways)
            {
                foreach (string part in ways.Split(';', '；'))
                {
                    string p = part.Trim(); if (p.Length == 0) continue; bool joined = false; for (int i = 1; i < p.Length && !joined; i++) joined = (p[i] == ':' || p[i] == '.' || p[i] == ',') && char.IsDigit(p[i - 1]);
                    if (joined) { foreach (string w in Expand(p)) Put(table, to, w); continue; }                // "9:(15/30)": such a sign only counts between its digits
                    var row = new List<Bit[][]>(); int at = 0;
                    while (at < p.Length)
                    {
                        int a = p.IndexOf('(', at), b = a < 0 ? -1 : p.IndexOf(')', a); if (a > at || a < 0) row.Add(new[] { Bits(p.Substring(at, (a < 0 ? p.Length : a) - at)) }); if (a < 0) break; if (b < 0) throw new InvalidDataException("a bracket is not closed: " + p); row.Add(p.Substring(a + 1, b - a - 1).Split('/').Select(Bits).ToArray()); at = b + 1;
                    }
                    Join(tables[table], to, row, 0, new StringBuilder(), new List<string>(), new List<string>());
                }
                sorted = false; vocabulary = null;
            }
            static Bit[] Bits(string s)
            {
                if (s.IndexOf('{') < 0) return new[] { new Bit { Text = Bare(s) } }; var l = new List<Bit>(); int i = 0;
                while (true) { int a = s.IndexOf('{', i); if (a < 0) { l.Add(new Bit { Text = Bare(s.Substring(i)) }); return l.ToArray(); } int b = s.IndexOf('}', a); if (a > i) l.Add(new Bit { Text = Bare(s.Substring(i, a - i)) }); l.Add(new Bit { Hole = s.Substring(a + 1, b - a - 1) }); i = b + 1; }
            }
            void Join(Table t, string to, List<Bit[][]> row, int at, StringBuilder text, List<string> pieces, List<string> names)
            {
                if (at == row.Count)
                {
                    string last = text.ToString(), old; if (names.Count == 0) { if (last.Length == 0) return; if (!t.Whole.TryGetValue(last, out old)) t.Whole[last] = to; else if (old != to) twice.Add(last + ": " + old + " | " + to); return; }
                    var p = new string[pieces.Count + 1]; pieces.CopyTo(p); p[pieces.Count] = last; Keep(t, to, p, names.ToArray()); return;
                }
                foreach (Bit[] way in row[at])
                {
                    int length = text.Length, holes = names.Count; string head = null; foreach (Bit b in way) if (b.Hole == null) text.Append(b.Text); else { string piece = text.ToString(); if (head == null) head = piece; pieces.Add(piece); names.Add(b.Hole); text.Length = 0; }
                    Join(t, to, row, at + 1, text, pieces, names); if (head == null) { text.Length = length; continue; } text.Length = 0; text.Append(head, 0, length); pieces.RemoveRange(holes, pieces.Count - holes); names.RemoveRange(holes, names.Count - holes);
                }
            }
            void Keep(Table t, string to, string[] pieces, string[] names)
            {
                int weight = 0; foreach (string p in pieces) weight += p.Length * 4; foreach (string x in names) if (IsText(x) || IsApp(x) || x == "sum") weight--; var f = new Frame { Pieces = pieces, Names = names, To = to, Weight = weight };
                char key = pieces[0].Length > 0 ? pieces[0][0] : Any; List<Frame> l; if (!t.Frames.TryGetValue(key, out l)) t.Frames[key] = l = new List<Frame>(); l.Add(f);
            }

            static IEnumerable<string> Expand(string ways) { foreach (string p in ways.Split(';', '；')) foreach (string s in Phrases.Expand(p.Trim())) if (s.Trim().Length > 0) yield return s.Trim(); }

            void Put(string table, string to, string way)
            {
                Table t = tables[table]; string old; sorted = false; vocabulary = null; if (way.IndexOf('{') < 0) { string k = Bare(way); if (k.Length == 0) return; if (t.Whole.TryGetValue(k, out old)) { if (old != to) twice.Add(way + ": " + old + " | " + to); return; } t.Whole[k] = to; return; }
                var pieces = new List<string>(); var names = new List<string>(); int i = 0;
                while (true) { int a = way.IndexOf('{', i); if (a < 0) { pieces.Add(Bare(way.Substring(i))); break; } int b = way.IndexOf('}', a); string piece = way.Substring(i, a - i).Trim(); pieces.Add(piece == "，" || piece == "," ? Pause : Bare(piece)); names.Add(way.Substring(a + 1, b - a - 1)); i = b + 1; }
                Keep(t, to, pieces.ToArray(), names.ToArray());
            }
            static bool IsNumber(string name) { return name[0] == 'n' && (name == "n" || name == "nn" || name.Skip(1).All(char.IsDigit)); }
            static bool IsApp(string name) { return name.StartsWith("app", StringComparison.Ordinal); }

            public bool Is(string list, string words)
            {
                HashSet<string> s; if (!lists.TryGetValue(list, out s)) return false; string b = Bare(words); if (b.Length == 0) return false; if (s.Contains(b)) return true;
                foreach (Entry e in entries[list]) if (e.More && e.Then == null && b.StartsWith(e.Text, StringComparison.Ordinal)) return true; return false;
            }
            public bool Only(string list, string words)
            {
                List<Entry> l; if (!entries.TryGetValue(list, out l)) return false; string b = Bare(words); int at = 0; if (b.Length == 0) return false;
                while (at < b.Length) { Entry hit = null; foreach (Entry e in l) if (string.CompareOrdinal(b, at, e.Text, 0, e.Text.Length) == 0) { hit = e; break; } if (hit == null) return false; at += hit.Text.Length; } return true;
            }
            /// <summary>Does a word of the list stand in the sentence: at its beginning, at its end or anywhere?</summary>
            public bool Part(string list, string words, bool first, bool last)
            {
                List<Entry> l; if (string.IsNullOrEmpty(words) || !entries.TryGetValue(list, out l)) return false; var f = new Folded(words);
                foreach (Entry e in l)
                    for (int at = first ? f.Starts(0, e.Text) ? 0 : -1 : f.Text.IndexOf(e.Text, StringComparison.Ordinal); at >= 0; at = first ? -1 : f.Text.IndexOf(e.Text, at + 1, StringComparison.Ordinal))
                    {
                        int end = at + e.Text.Length; if (!e.Open && !f.Cut(at) || !e.More && !f.Cut(end)) continue; if (first && (end >= f.Text.Length || e.Pause && !f.Pause(end))) continue; if (e.Then != null) { int then = f.Text.IndexOf(e.Then, end, StringComparison.Ordinal); while (then >= 0 && !f.Edge(then, e.Then.Length)) then = f.Text.IndexOf(e.Then, then + 1, StringComparison.Ordinal); if (then < 0) continue; end = then + e.Then.Length; }
                        if (last && (end != f.Text.Length || at == 0)) continue; return true;
                    }
                return false;
            }
            /// <summary>The sentence without a word of the list at its beginning (or its end); "" when there is nothing else, null when no such word stands there.</summary>
            public string Without(string list, string words, bool last)
            {
                List<Entry> l; if (!entries.TryGetValue(list, out l)) return null; var f = new Folded(words); foreach (Entry e in l) { int n = e.Text.Length, at = last ? f.Text.Length - n : 0; if (at < 0 || !f.Starts(at, e.Text) || !f.Edge(at, n)) continue; return last ? f.Raw(0, at) : f.Raw(n, f.Text.Length); } return null;
            }
            /// <summary>The text without all words of the list.</summary>
            public string Cleared(string list, string words)
            {
                List<Entry> l; if (string.IsNullOrEmpty(words) || !entries.TryGetValue(list, out l)) return words;
                foreach (Entry e in l) { var f = new Folded(words); int n = e.Text.Length, at = f.Text.IndexOf(e.Text, StringComparison.Ordinal); if (at >= 0 && f.Edge(at, n)) words = (words.Substring(0, f.At[at]) + " " + words.Substring(f.At[at + n - 1] + 1)).Trim(); } return words;
            }
            /// <summary>All of a list as it was written, the longest first.</summary>
            public List<string> List(string name) { List<string> l; return order.TryGetValue(name, out l) ? l : new List<string>(); }
            /// <summary>The fixed ways of a part: what is said (folded) and what it stands for.</summary>
            public Dictionary<string, string> Fixed(string part) { Table t; return tables.TryGetValue(part, out t) ? t.Whole : new Dictionary<string, string>(); }
            /// <summary>How many ways to say something the file holds, for the tests.</summary>
            public int Count { get { return tables.Values.Sum(t => t.Whole.Count + t.Frames.Values.Sum(l => l.Count)); } }
            public bool HasPart(string part) { Table t; return tables.TryGetValue(part, out t) && t.Whole.Count + t.Frames.Count > 0; }
            /// <summary>One piece of dictated text; Sign: it was a spoken sign, as the table @sign: writes it.</summary>
            public sealed class Heard { public string Text, Sign; }
            /// <summary>Dictated text cut at its spoken signs: "das ist gut Punkt" and "很好句号".</summary>
            public List<Heard> Signs(string raw)
            {
                var r = new List<Heard>(); Dictionary<string, string> signs = Fixed("sign"); var f = new Folded(raw); int from = 0;
                for (int at = 0; at < f.Text.Length; )
                {
                    string hit = null; if (f.Cut(at)) foreach (var s in signs) if ((hit == null || s.Key.Length > hit.Length) && f.Starts(at, s.Key) && f.Cut(at + s.Key.Length)) hit = s.Key;
                    if (hit == null || signs[hit].Length == 1 && IsWord(f, at, hit.Length)) { at += hit == null ? 1 : hit.Length; continue; }
                    string text = f.Piece(from, at).Trim(); if (text.Length > 0) r.Add(new Heard { Text = text }); r.Add(new Heard { Sign = signs[hit] }); at += hit.Length; from = at;
                }
                string rest = f.Piece(from, f.Text.Length).Trim(); if (rest.Length > 0) r.Add(new Heard { Text = rest }); return r;
            }
            /// <summary>"Der Punkt ist": an ordinary word. Not when the speech model has put its own signs around it.</summary>
            bool IsWord(Folded f, int at, int length)
            {
                bool set = at > 0 && f.Marked(at) && (at + length >= f.Text.Length || f.Marked(at + length)); if (set) return false; string before = at == 0 ? "" : f.Piece(Math.Max(0, at - 24), at), after = f.Piece(at + length, Math.Min(f.Text.Length, at + length + 24));
                return Part("sign-not-after", "x " + before, false, true) || Part("sign-not-before", after + " x", true, false);
            }

            /// <summary>Whisper writes "Diktat starten" as "Diktat startet": nearly one of the fixed ways to say it.</summary>
            public bool Near(string to, string words)
            {
                string b = Bare(words); if (b.Length < 6 || b.Length > 28) return false; foreach (var w in tables[""].Whole) if (w.Value == to && Math.Abs(w.Key.Length - b.Length) <= 2 && TextTools.Similarity(w.Key, b) >= 0.86) return true; return false;
            }
            /// <summary>Is this one of the words that commands are made of?</summary>
            public bool Uses(string word)
            {
                HashSet<string> v = vocabulary; if (v == null) { v = new HashSet<string>(); foreach (Table t in tables.Values) { foreach (string s in t.Whole.Keys) v.Add(s); foreach (var l in t.Frames.Values) foreach (Frame f in l) foreach (string s in f.Pieces) v.Add(s); } foreach (var l in lists.Values) v.UnionWith(l); vocabulary = v; } return v.Contains(Bare(word));
            }

            public string English(string words)
            {
                if (string.IsNullOrWhiteSpace(words) || words.Length > 600) return null; if (known != null) known.Clear(); string one = words.Trim(' ', '.', '。', '!', '?'), number = !one.All(c => char.IsLetterOrDigit(c) || c == ':') || Numbers.IsArticle(one.ToLowerInvariant()) ? null : Numbers.Read(one); if (number != null) return words.Any(char.IsDigit) ? null : number;      // "fünf" alone is the number on the screen or an answer: what was asked decides whether five o'clock or five minutes
                string time = Find("when", words, 0) ?? Find("when", Impolite(words, 3) ?? "", 0); if (time != null) return time;      // "um acht": the answer to "when?"
                return Either(words, 0);
            }
            public string AsSaid(string words) { return Find("", words, 0); }
            public bool IsForBrain(string words) { Frame f; if (Find("", words, 0, out f) != null) return false; if (f != null) return true; string plain = Impolite(words, 3); return plain != null && Find("", plain, 0, out f) == null && f != null; }
            // several: a program name with an "and" in it, which may be two commands as well. strong: in a text only a word such as 然后 or a comma divides, because "提醒我关火和关灯" is one text.
            string Whole(string words, out bool several, out bool strong)
            {
                strong = false;
                Frame a, b = null; string e = Find("", words, 0, out a), plain = Impolite(words, 3), p = plain == null ? null : Find("", plain, 0, out b); several = false;
                // In 现在是几点了呀 only the 呀 is politeness, although 现在 is as well in other sentences.
                if (e == null && p == null && plain != null && Han.In(words)) for (int side = 2; side > 0 && p == null; side--) { string one = Impolite(words, side); if (one != null && one != plain) { p = Find("", one, 0, out b); if (p != null) plain = one; } }
                if (e == null && (p == null || a != null && !Han.In(words))) return null;                         // a line with "?" is for the brain: "na gut" is not a "na" with some politeness
                // "Kannst du bitte Word öffnen": the program is Word. In a text the user dictates every word counts. 今天星期几呀 is a question, not a command for later called 星期几呀.
                if (e == null || p != null && a != null && (a.Names.Contains("cmd") ? b == null || b.Weight > a.Weight && !b.Names.Contains("cmd") : !a.Names.Any(IsText) && !a.Names.Contains("sum") && (b == null || b.Weight >= a.Weight))) { e = p; a = b; words = plain; } if (a == null || a.Names.Contains("cmd") || a.To.IndexOf(", ", StringComparison.Ordinal) > 0) return e;        // what is taught or put off is one piece
                if (!a.Names.Any(IsApp)) { several = strong = Han.In(words) && a.Names.Any(IsText) && Doing.IsMatch(a.To); return e; }
                List<string> ands; if (!order.TryGetValue("and", out ands)) return e; var f = new Folded(words); for (int i = 1; i < f.Text.Length; i++) several |= f.Comma(i); foreach (string and in ands) { string k = Bare(and); for (int at = f.Text.IndexOf(k, StringComparison.Ordinal); at > 0; at = f.Text.IndexOf(k, at + 1, StringComparison.Ordinal)) if (f.Edge(at, k.Length) && at + k.Length < f.Text.Length) several = true; } return e;
            }
            /// <summary>What is typed or looked for may be followed by another command; what the user wants to be reminded of is one text.</summary>
            static readonly System.Text.RegularExpressions.Regex Doing = new System.Text.RegularExpressions.Regex("^(type|search|click|double|right|press) ", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
            bool IsText(string name) { return !IsNumber(name) && name != "sum" && !IsApp(name) && !tables.ContainsKey(name); }
            /// <summary>One command, or several of them.</summary>
            readonly Dictionary<string, string[]> bares = new Dictionary<string, string[]>();
            /// <summary>The words of a list as they are compared, the longest first.</summary>
            string[] Bares(string list) { lock (bares) { string[] b; if (!bares.TryGetValue(list, out b)) { List<string> l; bares[list] = b = order.TryGetValue(list, out l) ? l.Select(Bare).ToArray() : new string[0]; } return b; } }
            string Either(string words, int deep) { bool several, strong; string e = Whole(words, out several, out strong); if (e != null && !several && deep == 0 && Texts.IsMatch(e)) return Then(words, e[0] == 't') ?? e; return several ? Several(words, deep, strong) ?? e : e ?? Several(words, deep, false); }
            /// <summary>"Schreib Hallo und drück Enter", "öffne die Datei Budget und mach leiser", as in English: the text ends where a command begins. What is typed ends only before a key, a click or
            /// saving, because "schreib komm rein und mach die Tür zu" is one text; so is everything behind which only one word follows: "such nach Brot und Butter".</summary>
            string Then(string words, bool typed)
            {
                Folded f = new Folded(words); foreach (string k in Bares("and")) for (int at = f.Text.IndexOf(k, StringComparison.Ordinal); at > 0; at = f.Text.IndexOf(k, at + 1, StringComparison.Ordinal))
                {
                    if (!f.Edge(at, k.Length) || at + k.Length >= f.Text.Length) continue; string rest = f.Raw(at + k.Length, f.Text.Length); if (!typed && rest.IndexOf(' ') < 0) continue;
                    string then = Either(rest, 1), first = then == null || !(typed ? AfterText : Order).IsMatch(then) ? null : Either(f.Raw(0, at), 1); if (first != null && (!typed || Texts.IsMatch(first))) return first + " and " + then;
                }
                return null;
            }
            const System.Text.RegularExpressions.RegexOptions Plainly = System.Text.RegularExpressions.RegexOptions.CultureInvariant;
            static readonly System.Text.RegularExpressions.Regex Texts = new System.Text.RegularExpressions.Regex("^(type \"|search (for|google for|youtube for|wikipedia for) \"|(open|find) the \\w+ called )", Plainly), AfterText = new System.Text.RegularExpressions.Regex("^(press |click |save\\b|select all\\b|close (window|tab)\\b|new tab\\b)", Plainly),
                Order = new System.Text.RegularExpressions.Regex("^(open|close|go to|press|click|type|save|volume|set|mute|unmute|pause|resume|play|put|snap|switch|scroll|maximize|minimize|new|take|lock|print|remind|full screen)\\b", Plainly);
            /// <summary>"Öffne Chrome und mach leiser": every part must be known, else the brain gets it all.</summary>
            string Several(string words, int deep, bool strong)
            {
                string[] ands = Bares("and"); if (deep > 3 || ands.Length == 0) return null; Folded f = new Folded(words);
                foreach (string k in ands)
                {
                    if (strong && !(k.Length > 1 && Han.Is(k[0]))) continue; for (int at = f.Text.IndexOf(k, StringComparison.Ordinal); at > 0; at = f.Text.IndexOf(k, at + 1, StringComparison.Ordinal))
                    {
                        if (!f.Edge(at, k.Length) || at + k.Length >= f.Text.Length) continue; string first = Either(f.Raw(0, at), deep + 1); if (first == null) continue; string second = Either(f.Raw(at + k.Length, f.Text.Length), deep + 1);
                        if (second != null) return first + " and " + second;
                    }
                }
                for (int at = 1; at < f.Text.Length; at++)               // "打开微信，声音小一点"
                {
                    if (!f.Comma(at)) continue; string first = Either(f.Raw(0, at), deep + 1), second = first == null ? null : Either(f.Raw(at, f.Text.Length), deep + 1); if (second != null) return first + " and " + second;
                }
                return null;
            }
            /// <summary>Without the words of politeness; null when there are none. sides, for Chinese: 1 at the beginning, 2 at the end, 3 both.</summary>
            string Impolite(string words, int sides)
            {
                string[] l = Bares("polite"); bool any = false, again = l.Length > 0, first = true; string s = words; Folded f = null;
                for (; again; first = false) { again = false; foreach (string k in l)
                {
                    // Nothing shows where a Chinese word ends, so only the beginning and the end of the sentence count there: 请 is politeness, but not in 打开请假条.
                    bool han = Han.In(k); if (!han && !first) continue; if (f == null) f = new Folded(s); int at = !han ? f.Text.IndexOf(k, StringComparison.Ordinal) : (sides & 1) != 0 && f.Starts(0, k) ? 0 : (sides & 2) != 0 && f.Text.EndsWith(k, StringComparison.Ordinal) ? f.Text.Length - k.Length : -1; if (at < 0 || k.Length == f.Text.Length || !f.Edge(at, k.Length)) continue; int a = f.At[at], b = f.At[at + k.Length - 1] + 1; s = (s.Substring(0, a) + " " + s.Substring(b)).Trim(); any = true; f = null; if (han) { again = true; break; }      // from the longest again: in 呃那个，小声点 it is 那个 that goes next, not 那
                } }
                return any ? s : null;
            }

            string Find(string table, string words, int deep) { Frame f; return Find(table, words, deep, out f); }
            string Find(string table, string words, int deep, out Frame best)
            {
                Table t; best = null; if (deep > 4 || !tables.TryGetValue(table, out t)) return null; var f = new Folded(words); string e; if (f.Text.Length == 0) return null; if (t.Whole.TryGetValue(f.Text, out e)) { if (e == Unknown) best = ForBrain; return e == Unknown ? null : e; }
                string[] got = null;
                foreach (char key in new[] { f.Text[0], Any })
                {
                    List<Frame> l; if (!t.Frames.TryGetValue(key, out l)) continue;
                    foreach (Frame x in l) { if (best != null && x.Weight <= best.Weight) break; var v = new string[x.Names.Length]; if (!Could(x, f) || !Fits(x, f, 0, x.Pieces[0].Length, v, deep)) continue; best = x; got = v; break; }
                }
                if (best == null || best.To == Unknown) return null; var r = new StringBuilder(best.To); for (int i = 0; i < got.Length; i++) { string hole = "{" + best.Names[i] + "}"; if (best.To.IndexOf("\"" + hole + "\"", StringComparison.Ordinal) >= 0) got[i] = got[i].Trim(Quotes).Replace('"', '\''); int put = best.To.IndexOf(hole, StringComparison.Ordinal); r.Replace(hole, (put > 0 && Han.Is(best.To[put - 1]) && got[i][0] < 0x2E80 ? " " : "") + got[i]); } return r.ToString();
            }
            /// <summary>Do the fixed pieces stand in the text, in their order? Quick, and nearly always no.</summary>
            static bool Could(Frame x, Folded f)
            {
                string[] p = x.Pieces; int n = p.Length - 1, at = p[0].Length, end = f.Text.Length - p[n].Length; if (end <= at || !f.Starts(0, p[0]) || p[n].Length > 0 && !f.Starts(end, p[n])) return false;
                for (int i = 1; i < n; i++) { if (p[i].Length == 0 || p[i] == Pause) continue; at = f.Text.IndexOf(p[i], at, StringComparison.Ordinal); if (at < 0 || at + p[i].Length > end) return false; at += p[i].Length; } return true;
            }
            [ThreadStatic] static Dictionary<string, string> known;      // parts of the sentence that were looked at already, for this one sentence
            string Known(string table, string raw, int deep)
            {
                string k = table + (char)deep + raw, v; if (known == null) known = new Dictionary<string, string>(); if (!known.TryGetValue(k, out v)) known[k] = v = Find(table, raw, deep); return v;
            }
            const string Pause = "，";                        // "当我说{name}，{does}": a comma between two places has to be heard there
            const string Unknown = "?";              // on the left side: the brain shall have this, although a shorter line fits
            static readonly Frame ForBrain = new Frame { To = Unknown, Pieces = new[] { "" }, Names = new string[0] };
            static readonly char[] Quotes = " \"“”„«»「」『』".ToCharArray();
            // The place number i begins at "from"; what stands in it ends where the next fixed piece begins. The shortest that makes sense wins, but a part with a text right behind it takes
            // all it can: 提醒我明天下午三点开会 is "tomorrow at three", not "tomorrow".
            bool Fits(Frame x, Folded f, int i, int from, string[] got, int deep)
            {
                string next = x.Pieces[i + 1]; bool pause = next == Pause; if (pause) next = ""; bool last = i == x.Names.Length - 1; if (from >= f.Text.Length) return false; bool most = next.Length == 0 && !last && !pause && tables.ContainsKey(x.Names[i]), free = IsText(x.Names[i]) || IsApp(x.Names[i]);
                for (int k = next.Length == 0 && last ? f.Text.Length : from + 1; k <= f.Text.Length; k++)
                {
                    int end = most ? f.Text.Length + from + 1 - k : k;
                    if (last && end + next.Length != f.Text.Length) { if (end + next.Length > f.Text.Length) return false; k = end = f.Text.Length - next.Length; if (end <= from) return false; }
                    if (!f.Starts(end, next) || !f.Cut(from) || !f.Cut(end) || pause && (end >= f.Text.Length || !f.Comma(end))) continue; if (next.Length == 0 && IsNumber(x.Names[i]) && Numbers.IsArticle(f.Text.Substring(from, end - from))) continue;      // "in einer Stunde" is one hour, but "kauf morgen ein Brot" is not "tomorrow at one"
                    // Any text fits into such a place, so what stands behind it decides; it is only written out when all of it fits.
                    if (free) { if (!last && !Fits(x, f, i + 1, end + next.Length, got, deep)) continue; got[i] = Value(x.Names[i], f.Raw(from, end), deep); if (got[i] != null) return true; continue; } string v = Value(x.Names[i], x.Names[i] == "sum" ? f.Piece(from, end) : f.Raw(from, end), deep); if (v == null) continue; got[i] = v;
                    if (last || Fits(x, f, i + 1, end + next.Length, got, deep)) return true;
                }
                return false;
            }
            string Value(string name, string raw, int deep)
            {
                if (IsNumber(name)) { string v = Numbers.Read(raw); return v != null && name == "nn" ? v.All(char.IsDigit) && v.Length < 3 ? v.PadLeft(2, '0') : null : v; } if (name == "sum") return Sum(raw); if (tables.ContainsKey(name)) return Known(name, raw, deep + 1); raw = raw.Trim(' ', ',', '，', '、', ':', '：'); if (raw.Length > 0 && Quotes.Contains(raw[raw.Length - 1]) && raw.IndexOfAny(Quotes, 0, raw.Length - 1) < 0) raw = raw.TrimEnd(Quotes);     // the opening one was no letter and stayed outside
                return raw.Length == 0 ? null : IsApp(name) ? Listed(raw) : raw;
            }

            /// <summary>"3 mal 4", "三乘四", "(2 + 3) * 4" with signs between digits; null: that is no sum.</summary>
            string Sum(string raw)
            {
                Dictionary<string, string> op = Fixed("op"); var f = new Folded(raw); var b = new StringBuilder(); int from = 0;
                for (int at = 0; at < f.Text.Length; )
                {
                    string hit = null; if (f.Cut(at)) foreach (var o in op) if ((hit == null || o.Key.Length > hit.Length) && f.Starts(at, o.Key) && f.Cut(at + o.Key.Length)) hit = o.Key; if (hit == null) { at++; continue; }
                    b.Append(f.Piece(from, at)).Append(' ').Append(op[hit]).Append(' '); at += hit.Length; from = at;
                }
                b.Append(f.Piece(from, f.Text.Length)); var r = new StringBuilder(); int signs = 0, numbers = 0;
                foreach (string part in System.Text.RegularExpressions.Regex.Split(b.ToString(), @"([+*/×÷−()（）]|(?<=[\s\d)])-)"))
                {
                    string p = part.Trim(' ', '?', '？', '。', '!', '=', ','); if (p.Length == 0) continue; if (p == "(" || p == "（") { r.Append('('); continue; } if (p == ")" || p == "）") { r.Append(')'); continue; }
                    if (p.Length == 1 && "+-*/×÷−".IndexOf(p[0]) >= 0) { signs++; r.Append(' ').Append(p).Append(' '); continue; } string n = Numbers.Read(p); if (n == null || n.IndexOf(':') >= 0) return null; numbers++; r.Append(n);
                }
                return signs == 0 || numbers < 2 ? null : r.ToString();
            }

            /// <summary>"Chrome und Word", "Chrome、Word" as an English list.</summary>
            string Listed(string raw)
            {
                List<string> ands; if (!order.TryGetValue("and", out ands)) return raw; string s = raw.Replace("、", " and ").Replace("，", " and ");
                foreach (string and in ands) { string k = Bare(and); var f = new Folded(s); int at = f.Text.IndexOf(k, StringComparison.Ordinal); if (at > 0 && at + k.Length < f.Text.Length && f.Edge(at, k.Length)) s = f.Raw(0, at) + " and " + f.Raw(at + k.Length, f.Text.Length); } return s;
            }
            static string Bare(string s) { return Folded.Only(s); }
        }

        /// <summary>A text as it is compared: small letters without accents, spaces and signs. At says for each letter where it stood, so that names keep their own spelling.</summary>
        sealed class Folded
        {
            public readonly string Text; public readonly List<int> At = new List<int>(); readonly string raw;
            public Folded(string s)
            {
                raw = s ?? ""; s = Han.Common(raw); var b = new StringBuilder(raw.Length);
                for (int i = 0; i < raw.Length; i++)
                {
                    // "Schliessen" is how it is written in Switzerland, so ß counts as ss.
                    char c = s[i]; if (c == 'ß' || c == 'ẞ') { b.Append("ss"); At.Add(i); At.Add(i); continue; } if (char.IsSurrogate(c) || char.IsLetterOrDigit(c)) { b.Append(Base(c)); At.Add(i); continue; }
                    // Signs inside a word or a number mean something: 9:30, 1,5, C++, index.html.
                    if ((c == ':' || c == '.' || c == ',') && i > 0 && i + 1 < raw.Length && char.IsDigit(raw[i - 1]) && char.IsDigit(raw[i + 1]) || c == '+' || c == '#' || c == '%' || c == '@' || c == '&') { b.Append(c); At.Add(i); }
                }
                Text = b.ToString();
            }
            [ThreadStatic] static char[] room;
            /// <summary>Text alone, without the places; thousands of sentences are read at the start.</summary>
            public static string Only(string s)
            {
                if (s.Length == 0) return s; char[] r = room; if (r == null || r.Length < 2 * s.Length) room = r = new char[Math.Max(256, 2 * s.Length)]; s = Han.Common(s); int n = 0;
                for (int i = 0; i < s.Length; i++)
                {
                    char c = s[i]; if (c == ' ') continue; if (c == 'ß' || c == 'ẞ') { r[n++] = 's'; r[n++] = 's'; continue; } if (c >= 'a' && c <= 'z' || char.IsSurrogate(c) || char.IsLetterOrDigit(c)) { r[n++] = Base(c); continue; }
                    if ((c == ':' || c == '.' || c == ',') && i > 0 && i + 1 < s.Length && char.IsDigit(s[i - 1]) && char.IsDigit(s[i + 1]) || c == '+' || c == '#' || c == '%' || c == '@' || c == '&') r[n++] = c;
                }
                return new string(r, 0, n);
            }
            static char Base(char c)
            {
                if (c < 128) return char.ToLowerInvariant(c); if (c == 'ı' || c == 'İ') return 'i'; if (c >= 0x2E80 && c < 0xFF00) return c; if (c >= '！' && c <= '～') return char.ToLowerInvariant((char)(c - 0xFEE0));
                if (c < latin.Length) { char known = latin[c]; if (known != 0) return known; } string d = c.ToString().Normalize(NormalizationForm.FormD); char r = char.ToLowerInvariant(d[0]); if (c < latin.Length) latin[c] = r; return r;
            }
            static readonly char[] latin = new char[0x250];
            public bool Starts(int at, string piece) { return at + piece.Length <= Text.Length && string.CompareOrdinal(Text, at, piece, 0, piece.Length) == 0; }
            /// <summary>May the text be divided here? Not inside a word of a language with spaces; between two Chinese signs always.</summary>
            public bool Cut(int at) { if (at <= 0 || at >= Text.Length) return true; return At[at] != At[at - 1] + 1 || Wide(Text[at]) || Wide(Text[at - 1]) || Text[at] == '+' || Text[at - 1] == '+' || char.IsDigit(Text[at]) != char.IsDigit(Text[at - 1]); }
            public bool Edge(int at, int length) { return Cut(at) && Cut(at + length); }
            public bool Marked(int at) { for (int i = At[at - 1] + 1; i < (at < Text.Length ? At[at] : raw.Length); i++) if (!char.IsWhiteSpace(raw[i])) return true; return false; }
            /// <summary>Does a comma or the end of a sentence stand before this letter?</summary>
            public bool Comma(int at) { for (int i = At[at - 1] + 1; i < At[at]; i++) if (",;，；。".IndexOf(raw[i]) >= 0) return true; return false; }
            /// <summary>Does a sign stand before this letter? Between Chinese signs a space is one as well.</summary>
            public bool Pause(int at) { if (at <= 0 || at >= Text.Length) return false; for (int i = At[at - 1] + 1; i < At[at]; i++) if (!char.IsWhiteSpace(raw[i]) || Wide(Text[at - 1])) return true; return false; }
            /// <summary>The original between two places, with every sign in it.</summary>
            public string Piece(int from, int to) { int a = from >= Text.Length ? raw.Length : from == 0 ? 0 : At[from - 1] + 1, b = to >= Text.Length ? raw.Length : At[to]; return b <= a ? "" : raw.Substring(a, b - a); }
            static bool Wide(char c) { return c >= 0x2E80; }
            public string Raw(int from, int to) { return from >= to ? "" : raw.Substring(At[from], (to < Text.Length ? At[to] : raw.Length) - At[from]).Trim(' ', '.', '。', '!', '！', '?', '？', ',', '，', '、'); }
        }

        /// <summary>Numbers in digits or in German and Chinese words, as digits.</summary>
        internal static class Numbers
        {
            static readonly Dictionary<string, int> german = new Dictionary<string, int>();
            static Numbers()
            {
                string[] one = "null ein zwei drei vier funf sechs sieben acht neun zehn elf zwolf dreizehn vierzehn funfzehn sechzehn siebzehn achtzehn neunzehn".Split(' '), ten = "- - zwanzig dreissig vierzig funfzig sechzig siebzig achtzig neunzig".Split(' ');
                for (int i = 0; i < 20; i++) german[one[i]] = i; foreach (string s in "eins eine einen einer einem".Split(' ')) german[s] = 1; german["zwo"] = 2; german["hundert"] = german["einhundert"] = 100;
                for (int t = 2; t < 10; t++) { german[ten[t]] = t * 10; for (int i = 1; i < 10; i++) german[one[i] + "und" + ten[t]] = t * 10 + i; }
            }
            static readonly System.Text.RegularExpressions.Regex apart = new System.Text.RegularExpressions.Regex(@"\d\s+(?!\d{3}(\D|$))\d");      // "45 12" is what politeness leaves of "45 mal 12", not 4512; "10 000" is one number
            static readonly HashSet<string> articles = new HashSet<string>("ein eine einen einer einem".Split(' '));
            public static bool IsArticle(string folded) { return articles.Contains(folded); }
            public static string Read(string raw)
            {
                string t = new Folded(raw).Text.TrimEnd('%'); if (t.Length == 0) return null; int n;
                if (t.All(c => char.IsDigit(c) || c == ':' || c == '.' || c == ',')) return t.Length <= 12 && t.Any(char.IsDigit) && !apart.IsMatch(raw) ? t : null; n = German(t); if (n < 0) n = Chinese(t); return n < 0 ? null : n.ToString(CultureInfo.InvariantCulture);
            }
            // "zweihundertfünfzig", "tausendzweihundert": what stands before the big word counts it, what stands behind is added.
            static int German(string t)
            {
                int n; if (t.Length > 40) return -1; if (german.TryGetValue(t, out n)) return n;
                foreach (var big in new[] { new KeyValuePair<string, int>("tausend", 1000), new KeyValuePair<string, int>("hundert", 100) })
                {
                    int at = t.IndexOf(big.Key, StringComparison.Ordinal); if (at < 0) continue; string first = t.Substring(0, at), rest = t.Substring(at + big.Key.Length); if (rest.StartsWith("und", StringComparison.Ordinal)) rest = rest.Substring(3);
                    int a = first.Length == 0 ? 1 : German(first), b = rest.Length == 0 ? 0 : German(rest); return a < 1 || b < 0 || a >= 1000 || b >= big.Value ? -1 : a * big.Value + b;
                }
                return -1;
            }
            static int Chinese(string t)
            {
                const string digits = "零一二三四五六七八九"; int all = 0, part = 0, now = -1, last = 0; bool zero = false; if (t.Length > 9) return -1;
                foreach (char c in t)
                {
                    int d = c == '两' ? 2 : c == '〇' ? 0 : digits.IndexOf(c); if (d == 0) { zero = true; now = now < 0 ? 0 : now; if (part + all > 0) now = -1; continue; } if (d > 0) { if (now > 0) return -1; now = d; continue; }
                    int by = c == '十' ? 10 : c == '百' ? 100 : c == '千' ? 1000 : c == '万' ? 10000 : 0; if (by == 0) return -1; if (by == 10000) { all = (part + Math.Max(0, now)) * by; part = 0; } else part += (now < 0 ? 1 : now) * by; now = -1; last = by; zero = false;
                }
                if (now > 0 && last > 10 && !zero) now *= last / 10;                  // "一百二" is 120
                return all + part + Math.Max(0, now);
            }
        }
    }
}
