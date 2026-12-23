// Every text of the program must exist in every language. TextFinder reads them out of the source: the second part of each L("Türkçe", "English").
//   suzul-tests.exe Language                 says what is missing
//   SUZUL_TEXTS=C:\temp\texts.txt            also writes all texts with their Turkish and their place, for translators
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    static class TextFinder
    {
        public sealed class Found { public string Tr, En, Where; }
        // Functions that take (Turkish, English) and hand both to Settings.L.
        static readonly Regex Calls = new Regex(@"(?<![\w.])(?:(?:Settings\.L|L|No|Tell|Ask|Report|Notice|Done|Unsure)\(|Pick\(now, |Trouble\(ModelTrouble\.\w+, f, )", RegexOptions.CultureInvariant);

        public static List<Found> All(string repo)
        {
            var l = new List<Found>();
            foreach (string f in Directory.GetFiles(Path.Combine(repo, "src"), "*.cs", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal)) if (f.IndexOf("\\Cli\\", StringComparison.OrdinalIgnoreCase) < 0) l.AddRange(In(File.ReadAllText(f, Encoding.UTF8), f.Substring(repo.Length).TrimStart('\\')));
            foreach (Pack p in ProgramPacks.All) foreach (var c in p.Commands)
                {
                    string at = "ProgramPacks.cs, " + p.Name; l.Add(new Found { Tr = c.Tr, En = c.En, Where = at }); string[] g = c.Group.Split('|'); l.Add(new Found { Tr = g[0], En = g[1], Where = at + ", heading" }); if (!string.IsNullOrEmpty(c.DoneEn)) l.Add(new Found { Tr = c.DoneTr, En = c.DoneEn, Where = at });
                }
            return l.Where(x => x.En.Any(char.IsLetter)).GroupBy(x => x.En).Select(x => x.First()).ToList();
        }

        public static IEnumerable<Found> In(string source, string name)
        {
            foreach (Match m in Calls.Matches(source))
            {
                int i = m.Index + m.Length; List<string> tr, en; int line = 1; for (int k = 0; k < m.Index; k++) if (source[k] == '\n') line++;
                if (Inside(source, m.Index) || !Expression(source, ref i, out tr) || i >= source.Length || source[i] != ',') continue; i++; if (!Expression(source, ref i, out en)) continue; if (!tr.Any(t => t.Any(char.IsLetter) || t.IndexOf('×') >= 0)) continue;            // Ask(command, "ERROR: ...") speaks to Claude, not to the user
                foreach (string e in en) { string t = Tidy(e); if (t.Length == 0 || t == "{a}" || !Regex.Replace(t, @"\{[a-z]\}", "").Any(char.IsLetter)) continue; yield return new Found { Tr = Tidy(tr.Count == en.Count ? tr[en.IndexOf(e)] : tr[0]), En = t, Where = name + ":" + line }; }
            }
        }
        /// <summary>Is this place in a comment or in the declaration of the function itself?</summary>
        static bool Inside(string s, int at) { int start = s.LastIndexOf('\n', Math.Max(0, at - 1)) + 1; string before = s.Substring(start, at - start); int note = before.IndexOf("// ", StringComparison.Ordinal); return note >= 0 && before.Substring(0, note).Count(c => c == '"') % 2 == 0 || Regex.IsMatch(before, @"\b(static|void|string|Verdict)\s*$") || Regex.IsMatch(s.Substring(at, Math.Min(40, s.Length - at)), @"^\w+\(string "); }

        /// <summary>Names the holes in their order; two that touch are one, because nobody could tell them apart afterwards.</summary>
        static string Tidy(string s) { s = Regex.Replace(s, "(\u0001)+", "\u0001"); int n = 0; return Regex.Replace(s, "\u0001", delegate { return "{" + (char)('a' + n++) + "}"; }); }

        // One argument: pieces joined by +. A piece is a text, a choice between texts (every way is a text of its own), or something the program puts in.
        static bool Expression(string s, ref int i, out List<string> ways)
        {
            ways = null; int end = i, depth = 0; bool choice = false;
            for (; end < s.Length; end++)
            {
                char c = s[end]; if (c == '"' || c == '\'' || c == '@' && end + 1 < s.Length && s[end + 1] == '"') { end = Skip(s, end) - 1; continue; }
                if (c == '(' || c == '[' || c == '{') depth++; else if (c == ')' || c == ']' || c == '}') { if (depth == 0) break; depth--; } else if (c == ',' && depth == 0) break; else if (c == ';' && depth == 0) return false; else if (c == '?' && depth == 0) choice = true;
            }
            string e = s.Substring(i, end - i); i = end; ways = Ways(e, choice); return ways != null && ways.Count <= 64;
        }
        static int Skip(string s, int i)
        {
            if (s[i] == '@') { for (i += 2; i < s.Length; i++) if (s[i] == '"') { if (i + 1 < s.Length && s[i + 1] == '"') i++; else return i + 1; } return s.Length; }
            char q = s[i]; for (i++; i < s.Length; i++) { if (s[i] == '\\') i++; else if (s[i] == q) return i + 1; } return s.Length;
        }
        static List<string> Split(string s, char at)
        {
            var l = new List<string>(); int depth = 0, from = 0, ask = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i]; if (c == '"' || c == '\'' || c == '@' && i + 1 < s.Length && s[i + 1] == '"') { i = Skip(s, i) - 1; continue; }
                if (c == '(' || c == '[' || c == '{') depth++; else if (c == ')' || c == ']' || c == '}') depth--;
                else if (depth == 0) { if (at == ':' && c == '?') { if (i + 1 < s.Length && s[i + 1] == '?') { i++; continue; } ask++; if (ask == 1) { l.Add(s.Substring(from, i - from)); from = i + 1; } } else if (at == ':' && c == ':') { if (ask == 1) { l.Add(s.Substring(from, i - from)); from = i + 1; l.Add(s.Substring(from)); return l; } ask--; } else if (at != ':' && c == at && !(at == '+' && i + 1 < s.Length && s[i + 1] == '+')) { l.Add(s.Substring(from, i - from)); from = i + 1; } }
            }
            l.Add(s.Substring(from)); return l;
        }
        static List<string> Ways(string e, bool choice)
        {
            e = e.Trim(); if (choice) { var three = Split(e, ':'); if (three.Count == 3) { var r = Of(three[1]); r.AddRange(Of(three[2])); return r; } } return Of(e);
        }
        static List<string> Of(string e)
        {
            e = e.Trim(); var three = Split(e, ':'); if (three.Count == 3) { var r = Of(three[1]); r.AddRange(Of(three[2])); return r; }
            var all = new List<string> { "" };
            foreach (string raw in Split(e, '+'))
            {
                string p = raw.Trim(); List<string> ways; if (p.Length == 0) continue;
                if ((p[0] == '"' || p[0] == '@') && Skip(p, 0) == p.Length) ways = new List<string> { Text(p) };
                else if (p[0] == '(' && Closes(p) && Split(p.Substring(1, p.Length - 2), ':').Count == 3) { ways = Of(p.Substring(1, p.Length - 2)); if (ways.All(w => w.Length > 0 && w.All(c => c == '\u0001'))) ways = new List<string> { "\u0001" }; }
                else ways = new List<string> { "\u0001" };
                all = all.SelectMany(a => ways.Distinct().Select(w => a + w)).ToList(); if (all.Count > 64) return all;
            }
            return all;
        }
        static bool Closes(string p) { int d = 0; for (int i = 0; i < p.Length; i++) { if (p[i] == '"' || p[i] == '\'') { i = Skip(p, i) - 1; continue; } if (p[i] == '(') d++; else if (p[i] == ')' && --d == 0) return i == p.Length - 1; } return false; }
        static string Text(string p)
        {
            if (p[0] == '@') return p.Substring(2, p.Length - 3).Replace("\"\"", "\""); var b = new StringBuilder();
            for (int i = 1; i < p.Length - 1; i++) { if (p[i] != '\\') { b.Append(p[i]); continue; } i++; switch (p[i]) { case 'n': b.Append('\n'); break; case 't': b.Append('\t'); break; case 'r': break; case 'u': b.Append((char)Convert.ToInt32(p.Substring(i + 1, 4), 16)); i += 4; break; default: b.Append(p[i]); break; } }
            return b.ToString();
        }
    }

    static class LanguageTests
    {
        internal static string Repo() { for (var d = new DirectoryInfo(Environment.CurrentDirectory); d != null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "build.ps1")) && Directory.Exists(Path.Combine(d.FullName, "src"))) return d.FullName; return null; }

        public static void Run(Check c)
        {
            try { Reads(c); Finds(c); Speaks(c); Complete(c); }
            finally { Settings.Current.Language = "tr"; Tongue.Forget(); Foreign.Forget(); }
        }

        static void Reads(Check c)
        {
            var b = Tongue.Book.Read("# note\nStopped\n= Gestoppt\n\nWhile {a} is open you can say:\n= Wenn {a} offen ist, kannst du sagen:\n{a} is not connected, {b} neither\n= Weder {b} noch {a} ist verbunden\n{0} requests\n= {0} Anfragen\nLine one\\nline two\n= Zeile eins\\nZeile zwei\n{a} files\n= {a} Dateien\nI found {a} files\n= Ich habe {a} Dateien gefunden\n");
            c.Equal("Gestoppt", b.Of("Stopped"), "a text"); c.Equal("Wenn Word offen ist, kannst du sagen:", b.Of("While Word is open you can say:"), "a text with something in it"); c.Equal("Weder Claude noch ChatGPT ist verbunden", b.Of("ChatGPT is not connected, Claude neither"), "the places may change");
            c.Equal("{0} Anfragen", b.Of("{0} requests"), "places of string.Format stay"); c.Equal("Zeile eins\nZeile zwei", b.Of("Line one\nline two"), "lines"); c.Equal(null, b.Of("Something else"), "not in the book"); c.Equal("Ich habe 3 Dateien gefunden", b.Of("I found 3 files"), "the more exact text wins"); c.Equal("3 Dateien", b.Of("3 files"), "a place at the beginning");
            foreach (string bad in new[] { "A\nB\n", "= a\n", "A\n= a\nA\n= b\n", "A" }) { bool ok = false; try { Tongue.Book.Read(bad); } catch (InvalidDataException) { ok = true; } c.That(ok, "a broken file is refused: " + bad.Replace("\n", "|")); }
            c.Equal("en", new Settings().Language, "a new Süzül speaks English"); c.Equal(4, Tongue.All.Length, "four languages"); foreach (var t in Tongue.All) c.Equal(t.Region, Tongue.Culture(t.Code).Name, "dates and numbers of " + t.Name);
        }

        static void Finds(Check c)
        {
            Func<string, string> all = s => string.Join("|", TextFinder.In(s, "x").Select(f => f.En));
            c.Equal("Stopped", all("a = Settings.L(\"Durduruldu\", \"Stopped\");"), "finder: a text"); c.Equal("{a} is open, {b}", all("L(x + \" açık\", x + \" is open, \" + y(1, \"a\"))"), "finder: pieces"); c.Equal("one file|{a} files", all("L(\"dosya\", n == 1 ? \"one file\" : n + \" files\")"), "finder: a choice");
            c.Equal("{a} file.|{a} files.", all("L(\"a\", n + (n == 1 ? \" file\" : \" files\") + \".\")"), "finder: a choice inside"); c.Equal("a \"b\" \n c", all("L(\"a\", \"a \\\"b\\\" \\n c\")"), "finder: signs"); c.Equal("", all("static string L(string tr, string en) { } // L(\"a\", \"b\")"), "finder: not the function itself"); c.Equal("{0} of {1}", all("string.Format(L(\"a\", \"{0} of {1}\"), a, b)"), "finder: Format");
        }

        static void Speaks(Check c)
        {
            var s = new Foreign.Speech("@stop = stopp; halt\n@and = und; und dann\n@polite = bitte; mal; kannst du\n@when: in {n} minutes = in {n} (minute/minuten)\n@when: tomorrow at {n} = morgen um {n} (uhr/)\nopen {app} = (öffne/starte) {app}; mach {app} auf; {app} öffnen\nvolume down = (mach/) leiser\nset the volume to {n} percent = lautstärke auf {n} prozent\nremind me {when} to {x} = erinnere mich {when} an {x}\nclose {app} = mach {app} zu");
            Action<string, string> says = (own, english) => c.Equal(english, s.English(own), "says: " + own);
            says("Öffne Chrome", "open Chrome"); says("öffne Google Chrome.", "open Google Chrome"); says("Mach den Rechner auf", "open den Rechner"); says("mach Aufnahme auf", "open Aufnahme"); says("Kannst du bitte Word öffnen?", "open Word"); says("Mach mal leiser!", "volume down"); says("leiser", "volume down");
            says("Lautstärke auf fünfundzwanzig Prozent", "set the volume to 25 percent"); says("Lautstärke auf 40 Prozent", "set the volume to 40 percent"); says("Erinnere mich in 10 Minuten an den Müll", "remind me in 10 minutes to den Müll"); says("erinnere mich morgen um 9:30 an Müller & Co", "remind me tomorrow at 9:30 to Müller & Co");
            says("Öffne Chrome und mach leiser", "open Chrome and volume down"); says("Öffne Chrome und dann Lautstärke auf 5 Prozent", "open Chrome and set the volume to 5 percent"); says("Öffne Chrome und erzähl mir einen Witz", "open Chrome and erzähl mir einen Witz"); says("Was ist Photosynthese?", null); says("Öffnerei", null); says("mach Chrome", null); says("", null);
            says("Öffne Chrome und Word", "open Chrome and Word"); says("Erinnere mich in 5 Minuten an Brot und Milch", "remind me in 5 minutes to Brot und Milch");
            c.That(s.Is("stop", "Stopp!") && s.Is("stop", "halt") && !s.Is("stop", "haltbar"), "a list of words");
            s = new Foreign.Speech("@and = 然后\n@polite = 请; 帮我\n@when: in {n} minutes = {n}分钟后\nopen {app} = 打开{app}\nvolume down = 小声点\nset the volume to {n} percent = (把/)音量调到(百分之/){n}\nremind me {when} to {x} = {when}提醒我{x}");
            says("打开微信", "open 微信"); says("请帮我打开 Chrome。", "open Chrome"); says("把音量调到百分之三十五", "set the volume to 35 percent"); says("音量调到20", "set the volume to 20 percent"); says("十五分钟后提醒我关火", "remind me in 15 minutes to 关火"); says("打开Chrome，然后小声点", "open Chrome and volume down"); says("两分钟后提醒我喝水", "remind me in 2 minutes to 喝水"); says("今天天气怎么样", null); says("打开Chrome、微信", "open Chrome and 微信");
            foreach (string code in new[] { "de", "zh" })
            {
                Settings.Current.Language = code; var file = Foreign.Now; c.That(file.Conflicts.Count == 0, code + ": sentences with two meanings: " + string.Join(" || ", file.Conflicts.Take(5))); var i = new Intents(); var x = new IntentContext(); x.Apps.Add(new AppEntry { Name = "Chrome", Id = "" });
                foreach (string own in code == "de" ? new[] { "Öffne Chrome", "mach leiser", "Lautstärke auf 40 Prozent" } : new[] { "打开Chrome", "小声点", "音量调到40" }) c.That(i.Resolve(own, x).Plan != null, code + ": done here: " + own); c.That(Transcript.IsStop(code == "de" ? "Stopp!" : "停！"), code + ": stop");
                c.That(!i.Resolve(code == "de" ? "Erzähl mir etwas über Berlin" : "给我讲讲北京", x).IsLocal, code + ": a question goes to the brain");
            }
        }

        static void Complete(Check c)
        {
            string repo = Repo(); c.That(repo != null, "the repository is found: start the tests in its folder"); if (repo == null) return; var texts = TextFinder.All(repo); c.That(texts.Count > 700, "texts found: " + texts.Count);
            string write = Environment.GetEnvironmentVariable("SUZUL_TEXTS"); if (!string.IsNullOrEmpty(write)) File.WriteAllLines(write, texts.SelectMany(t => new[] { "# " + t.Where + "  TR: " + Tongue.Book.Coded(t.Tr), Tongue.Book.Coded(t.En), "" }), new UTF8Encoding(false));
            foreach (var t in Tongue.All) if (t.Code != "en" && t.Code != "tr")
                {
                    var b = Tongue.Open(t.Code); var gone = texts.Where(x => !b.Texts.ContainsKey(x.En)).ToList(); c.That(gone.Count == 0, t.Name + ": " + gone.Count + " texts are missing, first: " + string.Join(" || ", gone.Take(3).Select(x => Tongue.Book.Coded(x.En) + " (" + x.Where + ")")));
                    foreach (var x in b.Texts)
                    {
                        string from = Marks(x.Key), to = Marks(x.Value); if (from != to) c.That(false, t.Name + ": other places in the translation of: " + Tongue.Book.Coded(x.Key));
                    }
                }
        }
        static string Marks(string s) { return string.Join(" ", Regex.Matches(s, @"\{\w\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x, StringComparer.Ordinal)); }
    }
}
