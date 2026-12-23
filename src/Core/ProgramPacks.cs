// Commands for one program each: "buradan kes" in Premiere, "konumu aç" in After Effects, "10 saniye ileri" on YouTube.
// They count only while that program is the window worked on; everywhere else the same words mean what they always meant.
//
// To add a program, add a table in Fill(). A row is: plan, example in Turkish, example in English, more ways to say it ("(a/b) c; d").
//   #  in a sentence is a number, "x#" in the plan the same number, "x#/10" a tenth of it.
//   Own shortcuts are written with capitals ("key: Ctrl+Y"), those of the general commands are small ("key: ctrl+y"). So Fit can tell them apart:
//   The two digits of YouTube carry "x1" for the same reason. General commands whose keys do something else in this program are listed with Instead(small, what is right here or "" for Claude).
// Shortcuts must be certain. Signs such as [ ] = / \ ` sit elsewhere on a Turkish Q keyboard (AltGr or Shift), and the programs look them up in
// different ways, so they are left out and the menu is used by name. Where a shortcut comes from stands above its table.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    /// <summary>One command of a program.</summary>
    internal sealed class PackCommand
    {
        public string Plan, Tr, En, Group;
        public string PlanTurkish;               // the plan when the program itself speaks Turkish; Plan is for English then
        public string Script;                    // Photoshop: the same in its own script language, which needs no shortcut and tells whether it worked
        public string DoneTr, DoneEn;            // what is said after the script
    }

    /// <summary>The sentences of one program.</summary>
    internal sealed class Pack
    {
        sealed class Entry { public PackCommand Command; public string Norm, Key; public bool Complete; }

        public readonly string Name; readonly string[] processes, spoken; readonly Regex title; string group = "";
        public string Hints = "";                // for Claude, in English
        public readonly List<PackCommand> Commands = new List<PackCommand>(); public readonly List<string> Conflicts = new List<string>();
        readonly Dictionary<string, Entry> table = new Dictionary<string, Entry>(); readonly List<Entry> all = new List<Entry>();
        readonly Dictionary<string, string> instead = new Dictionary<string, string>();
        internal const string Number = "qqq";    // stands for "#" in the keys of the table; no word looks like it

        /// <param name="processes">Names of the program files, without .exe.</param>
        /// <param name="title">Only windows whose title fits, null: all of them.</param>
        public Pack(string name, string processes, string spoken, string title = null)
        {
            Name = name; this.processes = processes.Split('|'); this.spoken = spoken.Split('|'); this.title = title == null ? null : new Regex(title, RegexOptions.CultureInvariant);
        }
        public bool Fits(string process, string window) { return Array.IndexOf(processes, process) >= 0 && (title == null || title.IsMatch(window ?? "")); }
        public IEnumerable<string> Processes { get { return processes; } }
        public IEnumerable<string> Sentences { get { foreach (var e in all) yield return e.Norm.Replace(Number, "10"); } }

        public Pack In(string tr, string en) { group = tr + "|" + en; return this; }
        public Pack Hint(string text) { Hints = text; return this; }
        public Pack Instead(string general, string here) { instead[general] = here; return this; }

        public PackCommand Row(string plan, string tr, string en, string more = "")
        {
            var c = new PackCommand { Plan = plan, Tr = tr, En = en, Group = group }; Commands.Add(c);
            foreach (string p in (tr + ";" + en + ";" + more).Split(';')) foreach (string raw in Phrases.Expand(p.Trim()))
            {
                string norm = Squeeze(TextTools.Norm(raw.Replace("#", Number))), key = TextTools.Compact(norm); if (key == "") continue; Entry old;
                if (table.TryGetValue(key, out old)) { if (old.Command != c) Conflicts.Add(Name + ": " + norm); continue; }
                var e = new Entry { Command = c, Norm = norm, Key = key }; table[key] = e; all.Add(e);
            }
            return c;
        }
        public Pack On(string plan, string tr, string en, string more = "") { Row(plan, tr, en, more); return this; }
        /// <summary>"Fırça aracı": the usual ways to ask for a tool.</summary>
        public PackCommand Tool(string plan, string tr, string en, string otherTr = "", string otherEn = "")
        {
            string t = "(" + tr + (otherTr == "" ? "" : "/" + otherTr) + ")", e = "(" + en + (otherEn == "" ? "" : "/" + otherEn) + ")";
            return Row(plan, tr + " aracı", en + " tool", t + " (aracı/aleti); " + t + " (aracını/aletini) (seç/aç/al/ver/getir); " + t + " aracına geç; (select/take/switch to/use/pick) (the/) " + e + " tool; " + e + " tool");
        }
        static string Squeeze(string s) { return Regex.Replace(s, " +", " ").Trim(); }

        /// <summary>A sentence is over when no longer one starts with it. "Kaydet" alone may still become "kaydet düğmesine bas".</summary>
        public Pack Ready() { foreach (var e in all) { bool longer = false; foreach (var o in all) if (o.Norm.StartsWith(e.Norm + " ", StringComparison.Ordinal)) { longer = true; break; } e.Complete = !longer && e.Norm.IndexOf(' ') > 0; } return this; }

        /// <summary>number: what was said for "#", 0 when there is none.</summary>
        public PackCommand Find(List<Word> l, out int number, out bool complete)
        {
            PackCommand k = Look(l, out number, out complete); if (k != null || l.Count < 2 || !Editing.IsVerb(l[0]) || Editing.IsVerb(l[l.Count - 1])) return k;
            var turned = l.GetRange(1, l.Count - 1); turned.Add(l[0]); k = Look(turned, out number, out complete); complete = false; return k;                     // "kes buradan": the sentence may go on
        }
        PackCommand Look(List<Word> l, out int number, out bool complete)
        {
            number = 0; complete = false; if (l.Count == 0 || l.Count > 12 || Polite.Quotes(l)) return null;
            var plain = Editing.Plain(Here(l)); int at = -1; Entry e;
            foreach (var words in new[] { Here(l), plain }) if (table.TryGetValue(TextTools.Compact(Polite.Join(words)), out e)) { complete = e.Complete; return e.Command; }
            for (int i = 0; i < plain.Count; i++) { int n; if (Run.Amount(plain[i], out n)) { if (at >= 0) return null; at = i; number = n; } }
            if (at < 0) return null; plain = new List<Word>(plain); plain[at] = Word.As(plain[at], Number);
            if (!table.TryGetValue(TextTools.Compact(Polite.Join(plain)), out e) || e.Norm.IndexOf(Number, StringComparison.Ordinal) < 0) { number = 0; return null; }
            complete = e.Complete; return e.Command;
        }
        /// <summary>Without "Premiere'de" or "burada" in front: that is where the user is anyway.</summary>
        List<Word> Here(List<Word> l)
        {
            if (l.Count < 2 || l[0].Quoted) return l; string w = l[0].Plain; bool drop = w == "burada" && table.ContainsKey(TextTools.Compact(Polite.Join(l, 1, l.Count)));
            foreach (string n in spoken) foreach (string end in new[] { "de", "da", "te", "ta" }) drop |= w == n + end; return drop ? l.GetRange(1, l.Count - 1) : l;
        }

        /// <summary>Speech repair: almost one of the sentences, and clearly that one.</summary>
        public PackCommand Near(List<Word> l, out string heard)
        {
            heard = null; if (Polite.Quotes(l)) return null; string t = TextTools.Compact(Polite.Join(l)); if (t.Length < 7 || t.Length > 40) return null; Entry best = null; double top = 0, second = 0;
            foreach (var e in all)
            {
                if (e.Key.Length < 7 || Math.Abs(e.Key.Length - t.Length) > 2 || e.Norm.IndexOf(Number, StringComparison.Ordinal) >= 0 || e.Command.Plan == "key: Delete") continue;
                double v = TextTools.Similarity(t, e.Key); if (v > top) { if (best != null && best.Command != e.Command) second = Math.Max(second, top); top = v; best = e; } else if (best != null && e.Command != best.Command && v > second) second = v;
            }
            if (best == null || top < 0.84 || top - second < 0.05) return null; string end = t.Substring(t.Length - 2);
            if ((end == "ma" || end == "me") && !best.Key.EndsWith(end, StringComparison.Ordinal)) return null;               // perhaps "kesme": do not
            foreach (var w in l) if (w.Plain.Length > 2 && Phrases.Vocabulary.Contains(w.Plain) && best.Key.IndexOf(w.Plain, StringComparison.Ordinal) < 0) return null;       // another word that we know was said
            heard = best.Norm; return best.Command;
        }

        static readonly Regex key = new Regex(@"^(key: \S+)(?: x(\d+))?$", RegexOptions.CultureInvariant);
        /// <summary>A plan of the general commands, made right for this program. null: Claude decides.</summary>
        public string Fit(string plan)
        {
            var b = new StringBuilder(); bool here = true;
            foreach (string line in plan.Split('\n'))
            {
                if (line.StartsWith("open:", StringComparison.Ordinal) || line.StartsWith("target:", StringComparison.Ordinal)) here = false;       // from here on it is another program
                string to = line, now; Match m = here ? key.Match(line) : Match.Empty;
                if (m.Success && instead.TryGetValue(m.Groups[1].Value, out now))
                {
                    if (now == "") return null; int n = m.Groups[2].Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 1;
                    if (n < 2) to = now; else if (now.StartsWith("key: ", StringComparison.Ordinal)) to = now + " x" + n; else { to = now; for (int i = 1; i < Math.Min(n, 5); i++) to += "\n" + now; }
                }
                if (b.Length > 0) b.Append('\n'); b.Append(to);
            }
            return b.ToString();
        }
        /// <summary>Do all special steps of this plan come from this table?</summary>
        public bool Owns(string plan)
        {
            foreach (string line in plan.Split('\n')) if (ProgramPacks.IsOwn(line)) { string k = Bare(line); bool known = false; foreach (var c in Commands) foreach (string p in new[] { c.Plan, c.PlanTurkish }) if (p != null) foreach (string l in p.Split('\n')) known |= Bare(l) == k; foreach (string v in instead.Values) known |= v == line; if (!known) return false; } return true;
        }
        static string Bare(string line) { int x = line.IndexOf(" x", StringComparison.Ordinal); return line.StartsWith("key: ", StringComparison.Ordinal) && x > 0 ? line.Substring(0, x) : line; }
        public IEnumerable<string> Changed { get { return instead.Keys; } }

        /// <summary>What the user can say here, for the card.</summary>
        public string Card()
        {
            string name = Name == "Dosya Gezgini" ? Settings.L("Dosya Gezgini", "File Explorer") : Name; var b = new StringBuilder(Settings.L(name + " açıkken şunları söyleyebilirsin:", "While " + name + " is open you can say:")); string last = null;
            foreach (var c in Commands)
            {
                string[] both = c.Group.Split('|'); string g = Settings.L(both[0], both[1]), s = Settings.L(c.Tr, c.En).Replace("#", Name == "YouTube" ? "10" : "5");
                if (g != last) { b.Append("\n- **").Append(g).Append(Settings.Colon.TrimEnd()).Append("**").Append(Settings.Colon.EndsWith(" ") ? " " : "").Append(s); last = g; } else b.Append(Settings.Comma).Append(s);
            }
            return b.ToString();
        }
        /// <summary>For speech recognition: the words that are special here.</summary>
        public IEnumerable<string> Words { get { foreach (var c in Commands) { string s = Settings.L(c.Tr, c.En); if (s.IndexOf('#') < 0) yield return s; } } }
    }

    /// <summary>The verbs of editing in their polite forms: "keser misin", "çoğaltsana", "sığdırabilir misin". Kept here, because in the other tables they would also count outside these programs.</summary>
    internal static class Editing
    {
        static readonly Dictionary<string, string> bare = new Dictionary<string, string>(), asked = new Dictionary<string, string>();
        static Editing()
        {
            foreach (var v in ("kes keser ei|kirp kirpar ai|bol boler eu|sar sarar ai|cogalt cogaltir ai|birlestir birlestirir ei|donustur donusturur eu|sigdir sigdirir ai|ortala ortalar ai|grupla gruplar ai|bicimlendir bicimlendirir ei|isaretle isaretler ei|sec secer ei|onizle onizler ei|" +
                "hizlandir hizlandirir ai|yavaslat yavaslatir ai|yumusat yumusatir ai|duzenle duzenler ei|uygula uygular ai|doldur doldurur au|hizala hizalar ai|belirle belirler ei|aktar aktarir ai|cevir cevirir ei|oynat oynatir ai|duraklat duraklatir ai|yakinlastir yakinlastirir ai|uzaklastir uzaklastirir ai|" +
                "buyut buyutur eu|kucult kucultur eu|temizle temizler ei|kopyala kopyalar ai|gotur goturur eu|atla atlar ai|git gider ei|gel gelir ei|izle izler ei|adlandir adlandirir ai").Split('|'))
            {
                var p = v.Split(' '); string b = p[0], y = "aeiou".IndexOf(b[b.Length - 1]) >= 0 ? "y" : ""; char a = p[2][0], i = p[2][1]; string t = b == "git" ? "gid" : b; asked[p[1]] = asked[t + y + a + "bilir"] = b;
                foreach (var f in new[] { b, b + "s" + a + "n" + a, t + y + i + "n", t + y + i + "n" + i + "z", t + y + i + "ver", t + y + a + "l" + "im" }) if (!bare.ContainsKey(f)) bare[f] = b;
            }
        }
        public static bool IsVerb(Word w) { return !w.Quoted && bare.ContainsKey(w.Plain); }
        public static List<Word> Plain(List<Word> l)
        {
            int n = l.Count, k = 1; string v = null; if (n == 0 || l[n - 1].Quoted) return l; string w = l[n - 1].Plain;
            if (n > 1 && Phrases.QuestionTail.Contains(w) && asked.TryGetValue(l[n - 2].Plain, out v)) k = 2;
            else { foreach (var q in Phrases.QuestionTail) if (v == null && w.EndsWith(q, StringComparison.Ordinal)) asked.TryGetValue(w.Substring(0, w.Length - q.Length), out v); if (v == null) bare.TryGetValue(w, out v); }
            if (v == null) return Verbs.Plain(l); var r = l.GetRange(0, n - k); var x = Word.As(l[n - k], v); x.End = l[n - 1].End; x.TextEnd = l[n - 1].TextEnd; r.Add(x); return r;
        }
    }

    internal static class ProgramPacks
    {
        public static readonly List<Pack> All = new List<Pack>();
        static readonly Sentences asks = new Sentences().Add("list", "(bu/şu) (programda/uygulamada/pencerede) (neler/ne) (yapabilirsin/yapabiliyorsun/yapabilirim/söyleyebilirim/diyebilirim/biliyorsun); (burada/burda) (neler/ne) (yapabilirsin/yapabiliyorsun/söyleyebilirim/diyebilirim); (bu/) (programın/uygulamanın) komutları (/neler/ne/nedir/göster); bu programda hangi komutlar var; bu program için neler biliyorsun; " +
            "what can (you do/i say) (here/in this program/in this app); (show/list) (me/) the commands (for/of/in) this (program/app); which commands (are there/do you know) (here/in this program/for this program/in this app)");
        static readonly Regex saidKeys = new Regex(@"\b(ctrl|control|kontrol|alt|shift|sift|f\d{1,2})\b|\btus", RegexOptions.CultureInvariant);

        /// <summary>Does the program show its own menus in Turkish? null: it cannot be told. The tests put their own answer here.</summary>
        internal static Func<IntPtr, bool?> Turkish = SpeaksTurkish;
        /// <summary>Runs a script in Photoshop: "" when it worked, a fault, or null when Photoshop cannot be reached that way.</summary>
        internal static Func<string, Func<bool>, string> Photoshop = PhotoshopScript.Run;

        public static Pack For(string process, string title)
        {
            if (string.IsNullOrEmpty(process) || !Settings.Current.ProgramCommands) return null; foreach (var p in All) if (p.Fits(process, title)) return p; return null;
        }
        public static Pack For(IntentContext c) { return c.Due ? null : For(c.Program, c.Title); }

        /// <summary>A whole sentence that belongs to the program in front; null: it is none.</summary>
        internal static IntentResult Whole(List<Word> all, IntentContext c)
        {
            Pack p = For(c); if (p == null) return null; var l = Polite.Strip(all); if (asks.Find(l) != null) return new IntentResult { Reply = p.Card(), Complete = true };
            int n; bool complete; PackCommand k = p.Find(l, out n, out complete); if (k == null) return null; string plan = Plan(k, n, c); if (plan == null) return null;
            if (k.Script != null) return new IntentResult { Act = delegate(ActContext a) { return RunScript(k, plan, a); }, Complete = complete };
            return new IntentResult { Plan = plan, Complete = complete };
        }

        static IntentResult RunScript(PackCommand k, string plan, ActContext a)
        {
            if (Safety.IsBlockedProcess("photoshop")) return new IntentResult { Plan = plan };          // the hands refuse it and say why
            a.Tell(Settings.L("Photoshop'ta yapıyorum", "Doing it in Photoshop")); string fault = Photoshop(k.Script, a.Cancelled);
            if (fault == null) return new IntentResult { Plan = plan };                                       // not reachable that way: shortcuts and menus
            return new IntentResult { Reply = fault == "" ? Settings.L(k.DoneTr, k.DoneEn) : Settings.L("Photoshop bunu şu an yapamadı. Açık bir resim ve seçili bir katman gerekir; yazı yazıyorsan önce onu bitir.", "Photoshop could not do this now. It needs an open picture and a selected layer; if you are typing a text, finish that first.") };
        }

        static readonly Regex amount = new Regex(@"#(?:/(\d+))?", RegexOptions.CultureInvariant);
        /// <summary>The plan for this moment: number, language of the program, name of the button. null when it is not certain.</summary>
        internal static string Plan(PackCommand k, int n, IntentContext c)
        {
            string p = k.Plan; if (k.PlanTurkish != null) { bool? tr = Turkish(c.Window); if (tr == null && Settings.Current.Language == "zh") tr = false;          // Chinese versions use the English shortcuts
                p = tr == true ? k.PlanTurkish : tr == false ? k.Plan : null; } if (p == null) return null;
            if (p.IndexOf('#') >= 0)
            {
                Match m = amount.Match(p); int by = m.Groups[1].Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 1; if (n < 1 || n % by != 0 || n / by > 100 && p.IndexOf("x#", StringComparison.Ordinal) >= 0) return null;
                p = amount.Replace(p, (n / by).ToString(CultureInfo.InvariantCulture)); if (p.EndsWith(" x1", StringComparison.Ordinal)) p = p.Substring(0, p.Length - 3);
            }
            if (p.StartsWith("on: ", StringComparison.Ordinal) || p.StartsWith("off: ", StringComparison.Ordinal))
            {
                int i = p.IndexOf(' ') + 1; foreach (string name in p.Substring(i).Split('|')) foreach (var e in c.Elements()) if (e.Kind != "edit" && e.Kind != "text" && TextTools.Norm(e.Name) == TextTools.Norm(name)) return p.Substring(0, i) + e.Name.Trim(); return null;
            }
            return p;
        }

        static readonly Regex own = new Regex(@"^(key: (.*\p{Lu}.*|\*.*|.* x1)|menu: .*)$", RegexOptions.CultureInvariant | RegexOptions.Multiline);
        /// <summary>The general commands were made for browsers and editors: Ctrl+Y repeats there, but makes a new solid in After Effects.</summary>
        internal static IntentResult Fit(IntentResult r, string words, IntentContext c)
        {
            if (r == null || r.Plan == null || r.Lesson != null || c == null) return r; Pack p = For(c);
            if (own.IsMatch(r.Plan) && (p == null || !p.Owns(r.Plan))) return new IntentResult();            // "tekrar" in Word, after "buradan kes" in Premiere
            if (p == null) return r;
            if (saidKeys.IsMatch(TextTools.Norm(words))) return r;                                           // the user named the keys
            string plan = p.Fit(r.Plan); if (plan == r.Plan) return r; return plan == null ? new IntentResult() : new IntentResult { Plan = plan, Complete = r.Complete, Heard = r.Heard, Reply = r.Reply };
        }

        internal static bool IsOwn(string line) { return own.IsMatch(line); }
        /// <summary>For Claude, together with a command given in this program. It comes from here and not from the screen.</summary>
        public static string HintFor(string process, string title) { Pack p = For(process, title); return p == null || p.Hints == "" ? "" : "\nHINTS (" + p.Name + ", from Süzül): " + p.Hints; }

        /// <summary>Why a letter without Ctrl must not be pressed now; null: it may. In these programs such a key is a command, and a text box would take it as text.</summary>
        internal static string Writing(string process, string title, FocusInfo f)
        {
            if (f == null || For(process, title) == null) return null; bool box = f.OneLine || f.Kind == "combo" || f.Kind == "edit";
            if (box && Safety.IsBrowser(process) && f.Kind == "edit" && IsPage(f)) box = false; box |= Safety.IsBrowser(process) && (written.IsMatch(f.Id) || written.IsMatch(f.ClassName)); return box ? "a text is being edited here, so this key would be typed into it; leave the text box first" : null;
        }
        /// <summary>Boxes that a page makes writable itself, such as "contenteditable-root" for a comment on YouTube, are not always told as text boxes.</summary>
        static readonly Regex written = new Regex(@"editable|editor|textbox", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        /// <summary>A browser calls the page itself a document, like a text box.</summary>
        static bool IsPage(FocusInfo f)
        {
            if (f.Source == null) return f.ClassName == "Chrome_RenderWidgetHostHWND";
            try { return f.Source.Cached.ControlType == System.Windows.Automation.ControlType.Document; } catch (InvalidOperationException) { return false; }         // not read together with the rest: a box, to be safe
        }

        static readonly Dictionary<string, bool?> speaks = new Dictionary<string, bool?>();
        static bool? SpeaksTurkish(IntPtr h)
        {
            if (h == IntPtr.Zero) return null; string path = Native.ProcessPath(Native.ProcessId(h)); bool? r;
            lock (speaks) if (path != "" && speaks.TryGetValue(path, out r)) return r;
            r = null; bool lasting = false;
            try
            {
                // Photoshop is installed in one language and keeps its texts in a folder with that name.
                string dir = path == "" ? "" : Path.Combine(Path.GetDirectoryName(path), "Locales"); if (dir != "" && Directory.Exists(dir)) { string[] all = Directory.GetDirectories(dir); if (all.Length == 1) { r = Path.GetFileName(all[0]).StartsWith("tr", StringComparison.OrdinalIgnoreCase); lasting = true; } }
            }
            catch (IOException e) { ErrorLog.Write("language of a program", e); }
            catch (UnauthorizedAccessException e) { ErrorLog.Write("language of a program", e); }
            if (r == null) { var top = NativeMenu.Top(h); if (top.Contains("dosya")) r = true; else if (top.Contains("file")) r = false; }
            if (lasting) lock (speaks) speaks[path] = r; return r;
        }

        // ---- the tables ----------------------------------------------------------------------------------------------

        static ProgramPacks()
        {
            Premiere(); AfterEffects(); PhotoshopTable(); MediaEncoder(); CapCut(); YouTube(); Explorer(); WordTable(); Excel(); Code(); foreach (var p in All) p.Ready();
        }
        static Pack New(string name, string processes, string spoken, string title = null) { var p = new Pack(name, processes, spoken, title); All.Add(p); return p; }

        // Adobe programs repeat with Ctrl+Shift+Z, and what opens tabs or goes back in a browser moves clips, makes text or switches views here.
        static Pack Adobe(Pack p)
        {
            p.Instead("key: ctrl+y", "key: ctrl+shift+z"); foreach (string k in "ctrl+t ctrl+shift+t ctrl+n f5 f11 alt+left alt+right".Split(' ')) p.Instead("key: " + k, ""); return p;
        }

        // Shortcuts: "Adobe Premiere Pro Defaults.kys" that comes with Premiere 2027 (the same in 2026), and helpx.adobe.com/premiere "Default keyboard shortcuts", December 2026.
        // Premiere compares characters, so letters are safe on every keyboard and = \ ` are not: "=" would arrive as Shift+0. Its menus exist in English for Turkish users.
        static void Premiere()
        {
            Pack p = Adobe(New("Premiere", "adobe premiere pro|adobe premiere pro (beta)|adobe premiere|adobe premiere (beta)", "premiere|premier|premierepro|premierpro|pr"));
            p.Instead("key: ctrl+home", "key: home").Instead("key: ctrl+end", "key: end").Instead("key: ctrl++", "menu: Sequence > Zoom In").Instead("key: ctrl+-", "menu: Sequence > Zoom Out").Instead("key: ctrl+0", "key: ctrl+shift+0").Instead("key: ctrl+p", "");
            p.In("Kesme", "Cutting")
                .On("key: Ctrl+K", "buradan kes", "cut here", "kes; cut; burada kes; (şuradan/burdan/burayı/buraya/şu an buradan/bulunduğum yerden/imleçten/oynatma çubuğundan) (kes/böl); buraya kesik at; buradan böl; klibi (kes/böl/ikiye böl/ortadan böl/buradan kes/buradan böl); (videoyu/kaydı/sesi) buradan (kes/böl); add (an/) edit; (cut/split) (the/this/) clip (/here); (cut/split) it here; split here; razor here; (cut/split) at (the/) playhead")
                .On("key: Ctrl+Shift+K", "bütün katmanları kes", "cut all tracks", "(bütün/tüm) (izleri/kanalları/katmanları/trackleri) (/buradan) (kes/böl); (hepsini/tümünü/her şeyi) (/buradan) (kes/böl); (cut/split) (all/every) (tracks/track/layers/layer) (/here); (cut/split) (everything/all) (/here); add (an/) edit to all tracks")
                .On("key: Alt+Backspace", "sil ve boşluğu kapat", "ripple delete", "(bunu/klibi/seçileni/seçili klibi/bu klibi) sil ve boşluğu (kapat/doldur); (sil/silip) boşluğu (kapat/doldur); (bunu/klibi/) (boşluk bırakmadan/boşluksuz/boşluğuyla birlikte/boşluğuyla beraber) sil; ripple sil; (klibi/bunu) ripple sil; ripple delete (it/this/the clip/this clip); delete (it/this/the clip/) and close the gap")
                .On("key: Delete", "klibi sil", "delete the clip", "(seçili/seçilen/bu/şu) klibi (sil/kaldır); klibi kaldır; delete (this/the selected) clip; remove (the/this) clip")
                .On("menu: Sequence > Close Gap", "boşluğu kapat", "close the gap", "(aradaki/) (boşluğu/boşlukları) (kapat/sil/kaldır/doldur); aradaki boşluğu kapat; close (gap/gaps/the gaps/this gap); (delete/remove) (the/this) gap")
                .On("key: Q", "başını buraya kadar kırp", "trim the start to here", "(klibin/) başını (buraya kadar/buradan/) (kırp/kes/at/sil); (buradan/burdan) öncesini (kes/kırp/at/sil); trim (the/) (start/beginning) (/to here/to the playhead); (cut/delete/remove) everything before (this/here)")
                .On("key: W", "sonunu buraya kadar kırp", "trim the end to here", "(klibin/) sonunu (buraya kadar/buradan/) (kırp/kes/at/sil); (buradan/burdan) sonrasını (kes/kırp/at/sil); trim (the/) end (/to here/to the playhead); (cut/delete/remove) everything after (this/here)");
            p.In("Oynatma", "Playback")
                // K stops and L plays forward: said twice they still do what was said, while the space bar would turn it over. "Durdur" alone, when spoken, also ends the listening; so the list shows the longer one.
                .On("key: K\nkey: L", "oynat", "play", "(videoyu/filmi/sekansı/kurguyu) (oynat/başlat/devam ettir); oynatmaya (başla/devam et); play (the/) (video/sequence/timeline); start playing")
                .On("key: K", "videoyu durdur", "stop the video", "durdur; stop; duraklat; (videoyu/filmi/sekansı/kurguyu/oynatmayı) (durdur/duraklat); pause; (stop/pause) (the/) (video/sequence/timeline/playback); stop playing; pause it")
                .On("key: Space", "oynat durdur", "play pause", "oynat (veya/ya da) durdur; play or pause; toggle playback")
                .On("key: K\nkey: J", "geri sar", "rewind", "(videoyu/filmi) geri sar; geriye (sar/oynat/doğru oynat); tersten oynat; geri oynat; play (backwards/backward/in reverse)")
                .On("key: K\nkey: L x2", "ileri sar", "fast forward", "(videoyu/filmi) (/hızlı) ileri sar; hızlı ileri sar; hızlı oynat; play faster")
                .On("key: Home", "başa git", "go to the start", "(en/) başa (git/dön/sar/gel); (videonun/sekansın/kurgunun/filmin) (başına/en başına) (git/dön/gel); (go/jump) (back/) to (the/) (start/beginning) (/of the sequence/of the timeline)")
                .On("key: End", "sona git", "go to the end", "(en/) sona (git/atla/gel); (videonun/sekansın/kurgunun/filmin) (sonuna/en sonuna) (git/atla/gel); (go/jump) to (the/) end (/of the sequence/of the timeline)")
                .On("key: Down", "sonraki kesime git", "next cut", "(sonraki/bir sonraki/sıradaki) (kesime/kesiğe/klibe) (git/geç/atla); (sonraki/bir sonraki/sıradaki) (kesim/klip/kesik); next (edit/clip/edit point); (go/jump) to the next (cut/edit/clip/edit point)")
                .On("key: Up", "önceki kesime git", "previous cut", "(önceki/bir önceki) (kesime/kesiğe/klibe) (git/geç/dön/atla); (önceki/bir önceki) (kesim/klip/kesik); previous (edit/clip/edit point); (go/jump) (back/) to the previous (cut/edit/clip/edit point)")
                .On("key: Right x#", "# kare ileri", "# frames forward", "# kare ileri (git/al/sar); # kare sonraya git; # frame forward; (go/step) (forward/) # (frame/frames) forward; (go/step) forward # (frame/frames)")
                .On("key: Left x#", "# kare geri", "# frames back", "# kare (geri/geriye) (git/al/sar); # kare geriye; # kare önceye git; # frame back; (go/step) # (frame/frames) back; (go/step) back # (frame/frames)");
            p.In("İşaretler", "Marks")
                .On("key: I", "giriş noktası koy", "set the in point", "(giriş/in/başlangıç) (noktası/noktasını) (koy/ekle/belirle/ata/al/yap); giriş koy; burayı giriş (yap/noktası yap); (buraya/şuraya) (giriş/in) noktası koy; (set/mark/add) (the/an/) in (/point) (/here)")
                .On("key: O", "çıkış noktası koy", "set the out point", "(çıkış/out/bitiş) (noktası/noktasını) (koy/ekle/belirle/ata/al/yap); çıkış koy; burayı çıkış (yap/noktası yap); (buraya/şuraya) (çıkış/out) noktası koy; (set/mark/add) (the/an/) out (/point) (/here)")
                .On("key: Ctrl+Shift+X", "giriş ve çıkışı temizle", "clear in and out", "giriş ve çıkış (noktalarını/noktasını) (temizle/kaldır/sil); (giriş çıkış/in out) (noktalarını/) (temizle/kaldır/sil); clear (the/) in and out (points/)")
                .On("key: X", "klibi işaretle", "mark the clip", "klibin (başını ve sonunu/giriş çıkışını) işaretle; mark (this/) clip")
                .On("key: M", "işaret koy", "add a marker", "(işaret/marker/işaretçi) (koy/ekle/bırak); (buraya/şuraya) (/bir) (işaret/marker/işaretçi) (koy/ekle/bırak); bir (işaret/marker) (koy/ekle); burayı işaretle; (add/set/put) (a/) marker (/here)")
                .On("key: Shift+M", "sonraki işarete git", "next marker", "(sonraki/bir sonraki/sıradaki) (işarete/markera) (git/geç/atla); (sonraki/bir sonraki) (işaret/marker); go to the next marker")
                .On("key: Ctrl+Shift+M", "önceki işarete git", "previous marker", "(önceki/bir önceki) (işarete/markera) (git/geç/dön/atla); (önceki/bir önceki) (işaret/marker); go to the previous marker");
            p.In("Ekleme", "Adding")
                .On("key: Ctrl+D", "geçiş ekle", "add a transition", "(görüntü/video/) (geçişi/geçiş) (ekle/koy/uygula); (buraya/araya/kesime) (/bir) geçiş (ekle/koy); bir geçiş (ekle/koy); varsayılan geçişi (ekle/uygula); (add/apply) (the/a/) (default/video/default video/) transition (/here)")
                .On("key: Ctrl+Shift+D", "ses geçişi ekle", "add an audio transition", "ses geçişi (koy/uygula); sese geçiş (ekle/koy); (add/apply) (the/an/) (default/) audio transition")
                .On("key: Ctrl+T", "yazı ekle", "add text", "(yazı/metin/başlık) (ekle/koy); (buraya/ekrana/videoya) (/bir) (yazı/metin/başlık) (ekle/koy); bir (yazı/metin/başlık) ekle; yeni (yazı/metin) (katmanı/) (ekle/aç/); add (a/) (title/text layer)")
                .On("key: Ctrl+R", "hızını değiştir", "change the speed", "klibin hızını (değiştir/ayarla); (hız/hız ve süre) (ayarını/ayarlarını/penceresini) (aç/göster); klip hızını (değiştir/ayarla); change (the/) (clip/) speed; (open/) speed and duration; clip speed")
                .On("key: G", "ses kazancını ayarla", "set the audio gain", "(ses kazancını/kazancı) (aç/değiştir); klibin (sesini/ses seviyesini) (ayarla/değiştir); (open/set/change) (the/) audio gain")
                .On("menu: Clip > Unlink", "sesi videodan ayır", "unlink audio and video", "sesi (görüntüden/klipten) ayır; ses ve (görüntüyü/videoyu) (ayır/birbirinden ayır); bağlantıyı (kopar/kaldır); unlink (/the clip/it/audio/the audio); (separate/detach) (the/) audio (/from the video)");
            Tool(p, "V", "seçim", "selection", "seçme/imleç", "arrow"); Tool(p, "C", "jilet", "razor", "kesme/ustura/kesici", "blade/cut"); Tool(p, "A", "iz seçme", "track select forward", "kanal seçme/ileri iz seçme", "track select"); Tool(p, "B", "dalgalı düzenleme", "ripple edit", "ripple", "ripple"); Tool(p, "N", "kaydırmalı düzenleme", "rolling edit", "rolling", "rolling");
            Tool(p, "R", "hız esnetme", "rate stretch", "esnetme/hız", ""); Tool(p, "P", "kalem", "pen"); Tool(p, "H", "el", "hand"); Tool(p, "Z", "yakınlaştırma", "zoom", "büyüteç/zoom", "magnifier"); Tool(p, "T", "yazı", "type", "metin", "text");
            p.In("Görünüm", "View")
                .On("menu: Sequence > Zoom In", "yakınlaştır", "zoom in", "(zaman çizelgesini/timelineı/timelini/çizelgeyi) (yakınlaştır/büyüt); zoom in (on/) the timeline")
                .On("menu: Sequence > Zoom Out", "uzaklaştır", "zoom out", "(zaman çizelgesini/timelineı/timelini/çizelgeyi) (uzaklaştır/küçült); zoom out (on/) the timeline")
                .On("key: Ctrl+Shift+0", "görüntüyü sığdır", "fit the picture", "(görüntüyü/videoyu/ekranı/önizlemeyi) (pencereye/ekrana/) sığdır; ekrana sığdır; fit (to/on) screen; fit (the/) (picture/video) (/to the window)");
            p.In("Dosya", "File")
                .On("key: Ctrl+M", "dışa aktar", "export", "(videoyu/filmi/projeyi/kurguyu/sekansı) (dışa/dışarı) aktar; dışarı aktar; export (et/al/ekranını aç/penceresini aç); dışa aktarma (ekranını/penceresini) aç; export (the/this/my/) (video/movie/sequence/project/film/edit); export (this/it)")
                .On("key: Ctrl+Shift+E", "bu kareyi dışa aktar", "export this frame", "(kareyi/şu kareyi) dışa aktar; (bu/şu) kareyi (resim olarak/fotoğraf olarak/) kaydet; (bu/şu anki) karenin (resmini/fotoğrafını) (al/kaydet); (export/save) (the/a/this/) frame")
                .On("key: Ctrl+I", "dosya içe aktar", "import a file", "(dosya/video/medya) (içeri/içe) aktar; (içe/içeri) aktar; dosya (içe al/içeri al); import (/files/media/a video)")
                .On("key: Ctrl+S", "projeyi kaydet", "save the project", "kurguyu kaydet; save (my/this) project");
            p.Hint("Its menus are English; use menu: Sequence > Add Edit. Letters as key: only when no text is edited. On a Turkish keyboard = [ ] \\ ` do not arrive, use the menu. Captions (altyazı): menu: Window > Text, tab Captions, Create captions from transcript (first Transcribe in tab Transcript); empty ones: menu: Sequence > Captions > Add New Caption Track. Effects: shift+7, search box, double-click with the clip selected. Never start an export yourself: open it with ctrl+m and tell the user. Look before you click in the timeline.");
        }
        static void Tool(Pack p, string letter, string tr, string en, string otherTr = "", string otherEn = "") { p.In("Araçlar", "Tools").Tool("key: " + letter, tr, en, otherTr, otherEn); }

        // Shortcuts: the built-in table of After Effects 2027 (AfterFXLib.dll, KbShortcut; the same in "After Effects Default.txt" of 26.3), and helpx.adobe.com/after-effects "Keyboard shortcuts".
        // "=" zooms the timeline there, but reaches it as Shift+0 from a Turkish keyboard, and that sets marker 0; so zooming goes through the View menu. It has no Turkish version.
        static void AfterEffects()
        {
            Pack p = Adobe(New("After Effects", "afterfx|afterfx (beta)", "aftereffects|afterda|after|afterefekt|ae"));
            p.Instead("key: ctrl+home", "key: home").Instead("key: ctrl+end", "key: end").Instead("key: ctrl++", "menu: View > Zoom In").Instead("key: ctrl+-", "menu: View > Zoom Out").Instead("key: ctrl+0", "").Instead("key: ctrl+p", "").Instead("key: ctrl+tab", "").Instead("key: ctrl+shift+tab", "");
            p.In("Önizleme", "Preview")
                .On("key: Space", "önizle", "preview", "(kompozisyonu/animasyonu/videoyu) (önizle/oynat); önizlemeyi (başlat/aç/oynat); ön izle; oynat; ram önizlemesi (yap/al/başlat); play; (play/start) (the/) (preview/composition/comp/animation)")
                .On("key: Esc", "önizlemeyi durdur", "stop the preview", "önizlemeyi (kapat/kes/bitir); durdur; (animasyonu/videoyu) durdur; stop; stop (preview/playing)")
                .On("key: Home", "başa git", "go to the start", "(en/) başa (git/dön/gel); (kompozisyonun/animasyonun) (başına/en başına) (git/dön); (go/jump) (back/) to (the/) (start/beginning)")
                .On("key: End", "sona git", "go to the end", "(en/) sona (git/atla/gel); (kompozisyonun/animasyonun) (sonuna/en sonuna) (git/atla); (go/jump) to (the/) end")
                .On("key: PageDown x#", "# kare ileri", "# frames forward", "# kare ileri (git/al); # frame forward; (go/step) # (frame/frames) forward; (go/step) forward # (frame/frames)")
                .On("key: PageUp x#", "# kare geri", "# frames back", "# kare (geri/geriye) (git/al); # kare geriye; # frame back; (go/step) # (frame/frames) back; (go/step) back # (frame/frames)");
            p.In("Katman", "Layers")
                .On("key: Ctrl+Y", "yeni katı katman", "new solid", "(yeni/) (katı/solid/düz renk) (katman/katmanı) (ekle/oluştur/aç/); (yeni/bir) solid (ekle/oluştur/aç/); solid (ekle/oluştur); (add/create/make) (a/) (new/) solid (/layer); new solid layer")
                .On("key: Ctrl+Alt+Y", "yeni ayarlama katmanı", "new adjustment layer", "(yeni/bir/) (ayarlama/ayar/adjustment) (katmanı/layer) (ekle/oluştur/aç); yeni (ayar katmanı/adjustment layer); (add/create) (a/an/) (new/) adjustment layer")
                .On("key: Ctrl+Alt+Shift+Y", "yeni boş nesne", "new null object", "(yeni/bir/) (null/boş nesne) (ekle/oluştur); yeni null; null nesnesi (ekle/oluştur); (add/create) (a/) (new/) null (/object); new null")
                .On("key: Ctrl+Alt+Shift+T", "yeni yazı katmanı", "new text layer", "(yeni/bir/) (yazı/metin) (katmanı/) (ekle/oluştur); yeni metin katmanı; add (a/) (new/) text (/layer); create (a/) text layer")
                .On("key: Ctrl+Alt+Shift+C", "yeni kamera", "new camera", "(yeni/bir/) kamera (ekle/oluştur); (add/create) (a/) (new/) camera")
                .On("key: Ctrl+D", "katmanı çoğalt", "duplicate the layer", "(katmanı/bunu/seçili katmanı) çoğalt; (katmanın/bunun) kopyasını (çıkar/oluştur); çoğalt; duplicate (/layer/this layer/it/this)")
                .On("key: Ctrl+Shift+D", "katmanı buradan böl", "split the layer", "(katmanı/klibi) (böl/ikiye böl/kes/buradan kes); (buradan/burdan) (kes/böl); split (layer/this layer/here/the layer here); cut here")
                .On("key: Ctrl+Shift+C", "ön kompozisyon yap", "pre-compose", "(katmanları/bunları/seçilenleri) (kompozisyona/precompa) (çevir/al); (ön kompozisyon/precomp/pre comp) (oluştur/al); precomp yap; precompose (/these/the layers)")
                .On("key: Ctrl+Alt+F", "kompozisyona sığdır", "fit to the composition", "(katmanı/bunu) kompozisyona sığdır; fit to comp; fit (the/) layer to (the/) (comp/composition)")
                .On("key: Ctrl+Home", "katmanı ortala", "center the layer", "(bunu/seçili katmanı) ortala; (katmanı/bunu) ortaya al; center (/layer/in view/it)")
                .On("key: Ctrl+Alt+Home", "bağlantı noktasını ortala", "center the anchor point", "(anchor pointi/anchoru/çapa noktasını) ortala; center anchor point");
            p.In("Özellikler ve anahtar kareler", "Properties and keyframes");
            Property(p, "P", "konum", "konumu", "konuma", "position", "pozisyonu", "pozisyona"); Property(p, "S", "ölçek", "ölçeği", "ölçeğe", "scale", "boyutu", "boyuta"); Property(p, "R", "döndürme", "döndürmeyi", "döndürmeye", "rotation", "rotasyonu", "rotasyona");
            Property(p, "T", "opaklık", "opaklığı", "opaklığa", "opacity", "saydamlığı", "saydamlığa"); Property(p, "A", "bağlantı noktası", "bağlantı noktasını", "bağlantı noktasına", "anchor point", "çapa noktasını", "çapa noktasına");
            p.On("key: U", "anahtar kareleri göster", "show the keyframes", "(keyframeleri/bütün anahtar kareleri/tüm anahtar kareleri) (aç/göster); anahtar kareleri aç; show (all/all the/) keyframes")
                .On("key: E", "efektleri göster", "show the effects", "(katmandaki/katmanın/) efektleri (aç/göster/listele); show (all/) effects")
                .On("menu: Animation > Add Keyframe | Animation > Add * Keyframe | Animation > Set Keyframe", "anahtar kare ekle", "add a keyframe", "(buraya/şuraya/bir/yeni/buraya bir) (anahtar kare/keyframe) (ekle/koy); (anahtar kare/keyframe) (ekle/koy/oluştur); (add/set) (a/) keyframe (/here)")
                .On("key: K", "sonraki anahtar kareye git", "next keyframe", "(sonraki/bir sonraki) (anahtar kareye/keyframee) (git/geç/atla); (sonraki/bir sonraki) (anahtar kare/keyframe); go to the next keyframe")
                .On("key: J", "önceki anahtar kareye git", "previous keyframe", "(önceki/bir önceki) (anahtar kareye/keyframee) (git/geç/dön); (önceki/bir önceki) (anahtar kare/keyframe); go to the previous keyframe")
                .On("key: F9", "anahtar kareleri yumuşat", "easy ease", "(hareketi/animasyonu/geçişi/bunu) yumuşat; easy ease (yap/uygula/ekle); yumuşak geçiş yap; (ease/smooth) (the/) keyframes; (add/apply) easy ease");
            Tool(p, "V", "seçim", "selection", "seçme/imleç", "arrow"); Tool(p, "H", "el", "hand"); Tool(p, "Z", "yakınlaştırma", "zoom", "büyüteç/zoom", "magnifier"); Tool(p, "W", "döndürme", "rotate", "çevirme", "rotation"); Tool(p, "G", "kalem", "pen"); Tool(p, "Q", "şekil", "shape", "dikdörtgen/maske", "rectangle/mask");
            Tool(p, "Y", "bağlantı noktası", "anchor point", "çapa/çapa noktası", "pan behind"); Tool(p, "Ctrl+T", "yazı", "type", "metin", "text");
            p.In("Kompozisyon", "Composition")
                .On("key: Ctrl+K", "kompozisyon ayarları", "composition settings", "(kompozisyon/komp/comp) ayarlarını (aç/göster); (open/show) (the/) (composition/comp) settings; comp settings")
                .On("key: Ctrl+N", "yeni kompozisyon", "new composition", "(yeni/bir/yeni bir) (kompozisyon/comp) (aç/oluştur/ekle); yeni comp; (create/make) (a/) (new/) (composition/comp); new comp")
                .On("key: B", "çalışma alanını buradan başlat", "start the work area here", "çalışma alanının (başını/başlangıcını) (buraya/burası) (koy/yap/al); çalışma alanı buradan başlasın; set (the/) work area start (/here)")
                .On("key: N", "çalışma alanını burada bitir", "end the work area here", "çalışma alanının (sonunu/bitişini) (buraya/burası) (koy/yap/al); çalışma alanı burada bitsin; set (the/) work area end (/here)")
                .On("menu: Layer > Add Marker", "işaret koy", "add a marker", "(işaret/marker/işaretçi) (koy/ekle/bırak); (buraya/katmana) (/bir) (işaret/marker/işaretçi) (koy/ekle); (add/set/put) (a/) marker (/here)")
                .On("menu: View > Zoom In", "yakınlaştır", "zoom in", "görüntüyü (yakınlaştır/büyüt)").On("menu: View > Zoom Out", "uzaklaştır", "zoom out", "görüntüyü (uzaklaştır/küçült)")
                .On("key: Ctrl+M", "render kuyruğuna ekle", "add to the render queue", "(kompozisyonu/bunu) render kuyruğuna (ekle/at/al); renderlamaya ekle; add (this/the comp/it/) to (/the) render queue; dışa aktar; (videoyu/kompozisyonu) dışa aktar; export")
                .On("key: Ctrl+Alt+M", "media encoder kuyruğuna ekle", "add to the media encoder queue", "(kompozisyonu/bunu) media encoder (kuyruğuna/a) (ekle/at/aktar); media encodera (ekle/at/aktar); add (this/it/) to (the/) media encoder (/queue)")
                .On("key: Ctrl+I", "dosya içe aktar", "import a file", "(dosya/video/medya) (içeri/içe) aktar; (içe/içeri) aktar; import (/files/footage)")
                .On("key: Ctrl+S", "projeyi kaydet", "save the project", "save (my/this) project");
            p.Hint("Its menus are English; use menu: Layer > New > Solid. Single letters (p, s, r, t, a, u) act on the selected layer and only when no text is edited. On a Turkish keyboard = [ ] \\ do not arrive as shortcuts: trim or move a layer by dragging its ends. An effect: ctrl+5 shows Effects & Presets, type into its search box, then double-click the effect with the layer selected. Expressions: menu: Animation > Add Expression. ctrl+m only adds to the render queue; never start rendering yourself, tell the user.");
        }
        static void Property(Pack p, string letter, string tr, string it, string to, string en, string other, string otherTo)
        {
            p.On("key: " + letter, it + " aç", "show " + en, "(" + it + "/" + other + ") (aç/göster); " + tr + " özelliğini (aç/göster); (open/show/reveal) (the/) " + en);
            p.On("key: Alt+Shift+" + letter, to + " anahtar kare ekle", ("aeiou".IndexOf(en[0]) >= 0 ? "add an " : "add a ") + en + " keyframe", "(" + to + "/" + otherTo + ") (/bir) (anahtar kare/keyframe) (ekle/koy); " + tr + " (anahtar karesi/keyframei) (ekle/koy); (add/set) (a/an/) " + en + " keyframe");
        }

        // Shortcuts: "Default Keyboard Shortcuts.kys" of the Turkish Photoshop 2027, menu names: its Turkish text file and the English texts of the program; helpx.adobe.com/photoshop "Default keyboard shortcuts".
        // The Turkish version has other keys where signs are involved: Ü and * for the brush size instead of [ and ]. On a Turkish keyboard the English one has no key that is certain.
        // Scripts: Photoshop's own COM interface (Photoshop Scripting Guide); it works in every language and says when it failed.
        static void PhotoshopTable()
        {
            Pack p = Adobe(New("Photoshop", "photoshop|photoshop (beta)", "photoshop|fotosop|fotoshop|ps")); p.Instead("key: ctrl++", "menu: Görünüm > Yakınlaştır | View > Zoom In").Instead("key: ctrl+-", "menu: Görünüm > Uzaklaştır | View > Zoom Out");
            p.In("Arka plan ve seçim", "Background and selection");
            PackCommand k = p.Row("key: Ctrl+D\nmenu: Seç > Özne | Select > Subject\nmenu: Katman > Katman Maskesi > Seçimi Göster | Layer > Layer Mask > Reveal Selection", "arka planı sil", "remove the background", "(bunun/resmin/fotoğrafın/) (arka planını/arka planı/arkaplanı/arkaplanını/arka fonu/fonu) (sil/kaldır/temizle/at); arka planı (şeffaf/saydam) yap; (remove/delete/erase) (background/this background)");
            k.Script = "executeAction(stringIDToTypeID('removeBackground'),undefined,DialogModes.NO);"; k.DoneTr = "Arka planı kaldırdım. Beğenmezsen “geri al” de."; k.DoneEn = "The background is gone. Say “undo” if you don't like it.";
            p.On("menu: Seç > Özne | Select > Subject", "özneyi seç", "select the subject", "(kişiyi/insanı/konuyu/adamı/kadını/ürünü) seç; select (subject/the person)")
                .On("key: Ctrl+D", "seçimi kaldır", "deselect", "seçimi (iptal et/temizle/bırak); seçimden çık; clear the selection; remove the selection; deselect (all/everything)")
                .On("key: Ctrl+Shift+I", "seçimi ters çevir", "invert the selection", "seçimin tersini (al/seç); tersini seç; (inverse/invert) selection; select (the/) inverse");
            p.In("Katman", "Layers");
            k = p.Row("menu: Katman > Yeni > Katman | Layer > New > Layer\nkey: Enter", "yeni katman", "new layer", "(yeni/bir/yeni bir) (boş/) katman (ekle/aç/oluştur); yeni boş katman; (add/create/make) (a/) (new/) (empty/) layer"); k.Script = "app.activeDocument.artLayers.add();"; k.DoneTr = "Yeni katman hazır."; k.DoneEn = "The new layer is there.";
            p.On("key: Ctrl+J", "katmanı çoğalt", "duplicate the layer", "(bu/seçili) katmanı çoğalt; katmanı kopyala; katmanın kopyasını (çıkar/oluştur/al); duplicate (/this) layer; copy the layer")
                .On("key: Delete", "katmanı sil", "delete the layer", "(bu/seçili) katmanı (sil/kaldır); delete (this/) layer")
                .On("key: Ctrl+E", "katmanları birleştir", "merge the layers", "(seçili/bu) katmanları birleştir; merge (layers/these layers/the selected layers)")
                .On("key: Ctrl+G", "katmanları grupla", "group the layers", "(seçili/bu) katmanları grupla; group (layers/these layers)")
                .On("key: Ctrl+Alt+G", "kırpma maskesi yap", "make a clipping mask", "kırpma maskesi (oluştur/ekle); (create/add) (a/) clipping mask")
                .On("key: Ctrl+T", "serbest dönüştür", "free transform", "serbest (dönüştürme/dönüşüm) (/yap/aç); (katmanı/bunu/seçimi) (dönüştür/yeniden boyutlandır); (boyutunu/boyutu) değiştir; transform (/the layer/it/this); resize (the/this/) layer");
            p.In("Fırça ve araçlar", "Brush and tools");
            Brush(p, "*", "büyüt", "fırçayı büyüt", "bigger brush", "(increase/raise) (the/) brush size; make the brush (bigger/larger); larger brush"); Brush(p, "Ü", "küçült", "fırçayı küçült", "smaller brush", "(decrease/reduce) (the/) brush size; make the brush smaller");
            Paint(p, "B", "fırça", "brush", "paintbrushTool", "boya", "paint"); Paint(p, "V", "taşıma", "move", "moveTool", "hareket", ""); Paint(p, "E", "silgi", "eraser", "eraserTool", "silme", ""); Paint(p, "C", "kırpma", "crop", "cropTool", "kırp", ""); Paint(p, "T", "yazı", "type", "typeCreateOrEditTool", "metin", "text");
            Paint(p, "L", "kement", "lasso", "lassoTool", "lasso", ""); Paint(p, "M", "dikdörtgen seçim", "rectangular marquee", "marqueeRectTool", "seçim çerçevesi/seçim", "marquee"); Paint(p, "S", "klonlama", "clone stamp", "cloneStampTool", "klon damgası/damga/klon", "clone/stamp"); Paint(p, "I", "damlalık", "eyedropper", "eyedropperTool", "renk seçme", "color picker");
            Paint(p, "G", "degrade", "gradient", "gradientTool", "gradyan", ""); Paint(p, "P", "kalem", "pen", "penTool", "", ""); Paint(p, "H", "el", "hand", "handTool", "", ""); Paint(p, "Z", "yakınlaştırma", "zoom", "zoomTool", "büyüteç", "magnifier");
            p.In("Resim", "Image")
                .On("key: Ctrl+L", "düzeyleri aç", "open levels", "(düzeyler/levels) (/aç); (düzeyleri/levelsı) (ayarla/göster); levels")
                .On("key: Ctrl+M", "eğrileri aç", "open curves", "eğriler; eğrileri (ayarla/göster); (kontrastı/ışığı) eğrilerle ayarla; curves")
                .On("key: Ctrl+U", "ton ve doygunluğu aç", "open hue and saturation", "ton doygunluk; (ton doygunluğu/ton doygunluğunu/ton ve doygunluğu) (aç/ayarla); doygunluğu ayarla; hue saturation; (open/adjust) (hue saturation/the saturation)")
                .On("menu: Görüntü > Ayarlamalar > Ters Çevir | Image > Adjustments > Invert", "renkleri ters çevir", "invert the colors", "negatif yap; renkleri (negatif yap/negatifine çevir); invert (/colors/the image)")
                .On("key: Ctrl+Alt+I", "görüntü boyutunu aç", "open image size", "(görüntü/resim) boyutu; (görüntü/resim/resmin) boyutunu (değiştir/ayarla); image size; change the image size; resize the image")
                .On("key: Ctrl+Alt+C", "tuval boyutunu aç", "open canvas size", "tuval boyutu; tuval boyutunu (değiştir/ayarla); canvas size; change the canvas size")
                .On("key: Ctrl+0", "ekrana sığdır", "fit on screen", "(resmi/görüntüyü) (ekrana/) sığdır; fit (to/) (the/) screen")
                .On("key: Ctrl+1", "gerçek boyutta göster", "show actual size", "(yüzde yüz/gerçek boyut) (/yap/göster); gerçek (boyuta/boyutuna) (getir/dön); (actual/real) (size/pixels); zoom to 100 percent")
                .On("menu: Görünüm > Yakınlaştır | View > Zoom In", "yakınlaştır", "zoom in", "(resmi/görüntüyü) (yakınlaştır/büyüt)").On("menu: Görünüm > Uzaklaştır | View > Zoom Out", "uzaklaştır", "zoom out", "(resmi/görüntüyü) (uzaklaştır/küçült)");
            p.In("Dosya", "File")
                .On("key: Ctrl+Alt+Shift+S", "web için kaydet", "save for web", "web(e/) (için/uygun) (kaydet/kaydetme ekranını aç); internet için kaydet; save (it/this) for (the/) web")
                .On("menu: Dosya > Dışa Aktar > Farklı Dışa Aktar | File > Export > Export As", "dışa aktar", "export", "(resmi/görüntüyü/bunu) dışa aktar; farklı dışa aktar; export (as/the image/this)");
            p.Hint("The user's Photoshop may be Turkish, with Turkish menus and other keys for signs (brush size: Ü and *, not [ ]). Use menu: with the names of that language, for example menu: Katman > Katman Maskesi > Tümünü Göster. Tool letters only when no text is edited; a text is finished with ctrl+enter. Remove background: select the layer, menu: Seç > Özne, then menu: Katman > Katman Maskesi > Seçimi Göster. It hardly names its panels, so use look and @x,y for them. Prefer masks and new layers to deleting pixels.");
        }
        static void Paint(Pack p, string letter, string tr, string en, string tool, string otherTr, string otherEn)
        {
            PackCommand k = p.Tool("key: " + letter, tr, en, otherTr, otherEn); k.Script = "app.currentTool='" + tool + "';if(app.currentTool!='" + tool + "')throw new Error('busy');";
            k.DoneTr = char.ToUpper(tr[0], CultureInfo.GetCultureInfo("tr-TR")) + tr.Substring(1) + " aracı seçili."; k.DoneEn = "The " + en + " tool is selected.";
        }
        static void Brush(Pack p, string sign, string verb, string tr, string en, string more)
        {
            PackCommand k = p.Row(null, tr, en, "fırça (boyutunu/boyunu/ucunu) " + (verb == "büyüt" ? "(büyüt/artır/arttır)" : "(küçült/azalt/düşür)") + "; (daha/) " + (verb == "büyüt" ? "büyük" : "küçük") + " fırça; " + more); k.PlanTurkish = "key: " + sign + " x5";
            k = p.Row(null, "fırçayı biraz " + verb, "slightly " + en, "(biraz/azıcık) fırçayı " + verb + "; fırçayı (azıcık/bir tık) " + verb + "; make the brush a (bit/little) " + (verb == "büyüt" ? "bigger" : "smaller")); k.PlanTurkish = "key: " + sign + " x2";
        }

        // Menu names: the English texts of Media Encoder 2027. It has no Turkish version.
        static void MediaEncoder()
        {
            Pack p = Adobe(New("Media Encoder", "adobe media encoder|adobe media encoder (beta)", "mediaencoder|encoder")); p.In("Kuyruk", "Queue")
                .On("menu: File > Start Queue", "kuyruğu başlat", "start the queue", "(kuyruktakileri/hepsini) (başlat/renderla/dönüştür); (renderı/kodlamayı/dönüştürmeyi/işlemi) başlat; renderla; start (queue/encoding/rendering)")
                .On("menu: File > Stop Queue", "kuyruğu durdur", "stop the queue", "(renderı/kodlamayı/dönüştürmeyi/işlemi) durdur; stop (queue/encoding/rendering)")
                .On("menu: File > Add Source", "dosya ekle", "add a file", "(kuyruğa/) (dosya/video/kaynak) ekle; add (a/) (source/file/video)");
            p.Hint("Its menus are English. The Preset Browser has a search box; drag a preset onto a file in the queue or change the preset in its row. Start the queue only when the user asks for it.");
        }

        // Shortcuts: capcut.com/resource/capcut-desktop-tutorial, the default map "Shortcut 1" of CapCut Desktop 9.9, December 2026.
        static void CapCut()
        {
            Pack p = New("CapCut", "capcut", "capcut|kapkat|capcat"); foreach (string k in "ctrl+t ctrl+shift+t ctrl+n f5 f11 alt+left alt+right ctrl+p".Split(' ')) p.Instead("key: " + k, ""); p.Instead("key: ctrl+y", "key: ctrl+shift+z").Instead("key: ctrl+home", "key: home").Instead("key: ctrl+end", "key: end");
            p.In("Kesme", "Cutting")
                .On("key: Ctrl+B", "buradan kes", "split here", "kes; burada kes; (şuradan/burdan/burayı) (kes/böl); buradan böl; klibi (kes/böl/ikiye böl/buradan kes/buradan böl); videoyu buradan (kes/böl); cut here; (cut/split) (the/this/) clip (/here)")
                .On("key: Ctrl+Shift+B", "bütün katmanları kes", "split all tracks", "(bütün/tüm) (izleri/kanalları/katmanları) (/buradan) (kes/böl); (hepsini/tümünü) (/buradan) (kes/böl); (cut/split) (all/every) (tracks/track/layers) (/here)")
                .On("key: Ctrl+Shift+D", "sil ve boşluğu kapat", "delete and close the gap", "(bunu/klibi/seçileni) sil ve boşluğu (kapat/doldur); (sil/silip) boşluğu (kapat/doldur); (boşluk bırakmadan/boşluksuz) sil; ripple delete")
                .On("key: Delete", "klibi sil", "delete the clip", "(seçili/bu) klibi (sil/kaldır); delete (this/) clip")
                .On("key: Q", "başını buraya kadar kırp", "trim the start to here", "(klibin/) başını (buraya kadar/buradan/) (kırp/kes/at/sil); buradan öncesini (kes/kırp/at/sil)")
                .On("key: W", "sonunu buraya kadar kırp", "trim the end to here", "(klibin/) sonunu (buraya kadar/buradan/) (kırp/kes/at/sil); buradan sonrasını (kes/kırp/at/sil)");
            p.In("Oynatma", "Playback")
                .On("key: K\nkey: L", "oynat", "play", "(videoyu/filmi) (oynat/başlat/devam ettir); play the video").On("key: K", "videoyu durdur", "stop the video", "durdur; stop; duraklat; (videoyu/filmi) (durdur/duraklat); pause; (stop/pause) the video").On("key: Space", "oynat durdur", "play pause", "play or pause")
                .On("key: Home", "başa git", "go to the start", "(en/) başa (git/dön/gel); videonun başına (git/dön); go to (the/) beginning").On("key: End", "sona git", "go to the end", "(en/) sona (git/gel); videonun sonuna git")
                .On("key: Right x#", "# kare ileri", "# frames forward", "# kare ileri git; # frame forward").On("key: Left x#", "# kare geri", "# frames back", "# kare (geri/geriye) git; # frame back");
            p.In("Ekleme", "Adding")
                .On("key: Ctrl+T", "yazı ekle", "add text", "(yazı/metin/başlık) (ekle/koy); bir (yazı/metin/başlık) ekle; add (a/) title").On("key: Shift+Alt+K", "anahtar kare ekle", "add a keyframe", "(buraya/bir) (anahtar kare/keyframe) (ekle/koy); keyframe (ekle/koy); add keyframe")
                .On("key: Ctrl+D", "klibi çoğalt", "duplicate the clip", "(bunu/) çoğalt; duplicate (/this/it)").On("key: Ctrl+R", "hızını değiştir", "change the speed", "klibin hızını (değiştir/ayarla); hız (ayarını/ayarlarını/panelini) aç").On("key: Ctrl+Shift+S", "sesi videodan ayır", "extract the audio", "sesi (görüntüden/klipten) ayır; sesi (ayıkla/çıkar); extract audio; detach the audio");
            Tool(p, "A", "seçim", "selection", "seçme/imleç", "select"); Tool(p, "B", "kesme", "split", "jilet/bıçak", "blade/razor");
            p.In("Dosya", "File").On("key: Ctrl+E", "dışa aktar", "export", "(videoyu/filmi/projeyi) dışa aktar; export et; export the video").On("key: Ctrl+I", "dosya içe aktar", "import a file", "(dosya/video/medya) (içeri/içe) aktar; (içe/içeri) aktar; import");
            p.Hint("CapCut tells little about its buttons: use look and @x,y. Captions (altyazı): the Captions tab above the media list, Auto captions, choose the language, Generate. Known keys: ctrl+b split, q and w trim, ctrl+t text, shift+z fits the timeline, ctrl+e opens the export window. Never press Export in it yourself, tell the user.");
        }

        // Keys: support.google.com/youtube/answer/7631406. The player looks at the key code, so Shift with . and , works on a Turkish keyboard as well (they are keys of their own there).
        static void YouTube()
        {
            Pack p = New("YouTube", "chrome|msedge|firefox|brave|opera|opera_gx|vivaldi|yandex|browser|arc|chromium", "youtube|yutub|youtub", @". - YouTube(?: (?:ve|and) \d+ [^-–—]*)?(?: [-–—] [^-–—]+){0,2}$");
            p.In("Video", "Video")
                .On("key: L x#/10", "# saniye ileri", "# seconds forward", "(videoyu/) # saniye ileri (sar/al/git/atla/götür); # sn ileri (/sar/git); (skip/go/jump/seek) (forward/ahead) # seconds; # seconds ahead; skip # seconds; fast forward # seconds; (skip/go/jump) # seconds (forward/ahead); fast forward by # seconds")
                .On("key: J x#/10", "# saniye geri", "# seconds back", "(videoyu/) # saniye (geri/geriye) (sar/al/git/atla/götür); # sn geri (/sar/git); # saniye geriye; (skip/go/jump/seek) (back/backward/backwards) # seconds; rewind # seconds; rewind by # seconds; (skip/go/jump) # seconds back")
                .On("key: L", "ileri sar", "skip forward", "videoyu ileri sar; biraz ileri (sar/al); fast forward; fast forward (a bit/a little/the video); (skip/jump) (ahead/forward) (a bit/a little/); go (ahead/forward) (a bit/a little); skip a bit; skip ahead").On("key: J", "geri sar", "skip back", "videoyu geri sar; biraz geri (sar/al); rewind; rewind (a bit/a little/the video/it); (skip/go/jump) back (a bit/a little)")
                .On("key: 0 x1", "videoyu baştan başlat", "restart the video", "başa (sar/dön/al); (videoyu/) (baştan/en baştan) (oynat/başlat); videonun başına (git/dön/sar); videoyu başa (sar/al); (play/start) the video (again/from the beginning/from the start)")
                .On("key: 5 x1", "videonun ortasına git", "go to the middle of the video", "videonun (yarısına/ortasına) (git/atla/gel); (jump/skip) to the middle (/of the video)")
                .On("key: Shift+.", "hızlandır", "speed up", "videoyu (hızlandır/daha hızlı oynat); daha hızlı oynat; hızını artır; oynatma hızını artır; (play/make it/play it/play this/play the video/make the video) faster; speed (it/the video) up; speed up the video")
                .On("key: Shift+,", "yavaşlat", "slow down", "videoyu (yavaşlat/daha yavaş oynat); daha yavaş oynat; hızını (azalt/düşür); oynatma hızını (azalt/düşür); (play/make it/play it/play this/play the video/make the video) slower; slow (it/the video) down; slow down the video");
            p.In("Görüntü", "Picture")
                .On("key: C", "altyazıyı aç", "turn on the subtitles", "(altyazıyı/altyazıları/altyazı) (aç/göster/kapat/gizle); altyazı; (turn/switch) (on/off) (the/) (subtitles/captions); (turn/switch) (the/) (subtitles/captions) (on/off); (show/hide) (the/) (subtitles/captions); (subtitles/captions) (on/off); subtitles; captions; closed captions (on/off/)")
                .On("key: F", "videoyu tam ekran yap", "full screen video", "videoyu (tam ekrana al/tam ekran izle/büyüt); tam ekran izle; tam ekran video; make the video full screen; watch (it/) in full screen")
                .On("key: Esc", "tam ekrandan çık", "exit full screen", "tam ekranı (kapat/bitir); (leave/close) full screen").On("key: T", "sinema modu", "theater mode", "sinema (modunu/moduna) (aç/geç/kapat); (toggle/open) theater mode; cinema mode");
            p.Hint("Keys of the player (only when no text box has the cursor): k play or pause, j and l 10 s, c subtitles, f full screen, m mute, shift+. faster, shift+, slower, 0 to 9 a place in the video, shift+n next. An exact speed, quality or subtitle language: hover the video, click: Ayarlar (Settings), then the entry. Comments and likes only when the user asks.");
        }

        // Keys: support.microsoft.com "Keyboard shortcuts in Windows", File Explorer.
        static void Explorer()
        {
            Pack p = New("Dosya Gezgini", "explorer", "dosyagezgini|gezgin", "."); p.In("Dosyalar", "Files")
                .On("key: Ctrl+Shift+N", "yeni klasör", "new folder", "(yeni/bir/yeni bir/buraya bir/buraya yeni bir/buraya) klasör (aç/oluştur/ekle/yap); (create/make/add) (a/) (new/) folder (/here)")
                .On("key: F2", "adını değiştir", "rename it", "(bunun/dosyanın/klasörün/seçilenin) adını değiştir; (bunu/dosyayı/klasörü) yeniden adlandır; yeniden adlandır; rename (/this/the file/the folder/this file)")
                .On("key: Alt+Up", "üst klasöre git", "go up a folder", "(üst/bir üst) klasöre (git/çık/dön/geç); bir klasör yukarı (çık/git/); (go/) up (one/a) (folder/level); (go to the/) parent folder")
                .On("key: Alt+P", "önizleme bölmesini aç", "open the preview pane", "önizleme (bölmesini/panelini) (göster/kapat/gizle); (toggle/show/hide/close) (the/) preview pane")
                .On("key: Ctrl+Shift+2", "büyük simgeler", "large icons", "(büyük/resimli) (simgelerle/simge olarak) göster; (simgeleri/dosyaları) büyük (göster/yap); (show/view) (as/) large icons").On("key: Ctrl+Shift+6", "ayrıntılı görünüm", "details view", "(ayrıntılı/detaylı) (göster/liste/listele/görünüme geç); (ayrıntıları/detayları) göster; detaylı görünüm; (show/view) (as/) details");
        }

        // Word's letters depend on its language (bold is Ctrl+K in a Turkish Word, Ctrl+B in an English one), so the buttons of the Home tab are used, which also tell their state.
        static void WordTable()
        {
            Pack p = New("Word", "winword", "word|wordde"); p.Instead("key: ctrl+t", "").Instead("key: ctrl+shift+t", ""); p.In("Yazı", "Text")
                .On("on: Kalın|Bold|加粗|Fett", "kalın yap", "make it bold", "(bunu/yazıyı/seçileni/seçili yazıyı/metni) (kalın/koyu) (yap/yaz); koyu yap; (kalın/koyu) (yazıya geç/yazı); make (this/the text) bold; bold (/on)").On("off: Kalın|Bold|加粗|Fett", "kalınlığı kaldır", "remove the bold", "(kalın/kalını/kalın yazıyı) (kapat/kaldır); bold off; not bold")
                .On("on: İtalik|Italic|倾斜|Kursiv", "italik yap", "make it italic", "(bunu/yazıyı/seçileni/metni) (italik/eğik) yap; eğik yap; make (this/the text) italic; italic (/on)").On("on: Ortala|Center|居中|Zentriert|Zentrieren", "yazıyı ortala", "center the text", "(bunu/metni/başlığı/paragrafı) ortala; ortala; center (this/it/the title/)")
                .On("on: Sola Hizala|Align Left|左对齐|Linksbündig", "sola hizala", "align left", "(bunu/yazıyı/metni/paragrafı) sola (hizala/daya); (yazıyı/metni/paragrafı) sola yasla; align (it/this/the text) left").On("on: Sağa Hizala|Align Right|右对齐|Rechtsbündig", "sağa hizala", "align right", "(bunu/yazıyı/metni/paragrafı) sağa (hizala/daya); align (it/this/the text) right").On("on: İki Yana Yasla|Justify|两端对齐|Blocksatz", "iki yana yasla", "justify", "(bunu/yazıyı/metni/paragrafı) iki yana (yasla/hizala); justify (it/this/the text)")
                .On("key: F7", "yazım denetimi yap", "check the spelling", "(yazım/imla) (denetimi/kontrolü/hatalarını kontrol et); (yazım/imla) (denetimini/kontrolünü) (yap/aç/başlat); (yazım/imla) kontrolü yap; (yazım/imla) hatalarını (bul/kontrol et); spell check; (run/do) (a/the/) spell check");
        }

        // Keys: support.microsoft.com "Keyboard shortcuts in Excel". Alt+= (sum) needs a sign, so the button is used.
        static void Excel()
        {
            Pack p = New("Excel", "excel", "excel|eksel"); p.Instead("key: ctrl+t", "").Instead("key: ctrl+shift+t", ""); p.In("Tablo", "Sheet")
                .On("key: F2", "hücreyi düzenle", "edit the cell", "(bu/seçili) hücreyi düzenle; hücrenin içine gir; edit (this/) cell").On("key: Ctrl+Shift+L", "filtre ekle", "add a filter", "(filtre/filtreyi/filtreleri) (aç/kapat/kaldır/koy); filtreyi ekle; (add/remove/toggle) (the/) (filter/filters)")
                .On("key: Shift+Space", "satırı seç", "select the row", "(bu/bütün/tüm) satırı seç; select (this/the whole/) row").On("key: Ctrl+Space", "sütunu seç", "select the column", "(bu/bütün/tüm) sütunu seç; select (this/the whole/) column")
                .On("key: Ctrl+1", "hücreleri biçimlendir", "format the cells", "hücre (biçimini/biçimlendirmeyi) (aç/değiştir); hücreyi biçimlendir; format (cells/this cell)").On("key: Ctrl+PageDown", "sonraki sayfaya geç", "next sheet", "(sonraki/bir sonraki) (çalışma sayfası/çalışma sayfasına geç/sayfa); go to the next sheet").On("key: Ctrl+PageUp", "önceki sayfaya geç", "previous sheet", "(önceki/bir önceki) (çalışma sayfası/çalışma sayfasına geç/sayfa); go to the previous sheet")
                .On("key: Shift+F11", "yeni sayfa ekle", "add a sheet", "yeni (sayfa/çalışma sayfası) (aç/oluştur/); (add/create/insert) (a/) (new/) (sheet/worksheet); new sheet");
        }

        // Keys: code.visualstudio.com/docs/reference/default-keybindings, Windows. Ctrl+/ needs a sign; Ctrl+K Ctrl+C and Ctrl+K Ctrl+U say which of the two is meant anyway.
        static void Code()
        {
            Pack p = New("VS Code", "code|code - insiders|vscodium|codium|cursor|windsurf", "vscode|cursorda|code"); p.Instead("key: ctrl+t", "").Instead("key: f5", ""); p.In("Kod", "Code")
                .On("key: Ctrl+Shift+P", "komut paletini aç", "open the command palette", "komut paleti; command palette").On("key: Ctrl+P", "dosyaya git", "go to file", "(bir/) dosya (ara/bul); hızlı aç; (quick open/find a file/open a file by name)").On("key: Ctrl+Shift+F", "tüm dosyalarda ara", "search in all files", "(bütün dosyalarda/projede) ara; search (all files/the project/in the project)")
                .On("key: Ctrl+B", "yan çubuğu aç", "toggle the sidebar", "(yan çubuğu/kenar çubuğunu/yan paneli) (kapat/gizle/göster); (kenar çubuğunu/yan paneli) aç; (show/hide/open/close) (the/) sidebar").On("key: Ctrl+Shift+E", "dosya listesini aç", "show the explorer", "(dosyaları/dosya listesini/gezgini) göster; (open/) the explorer")
                .On("key: Shift+Alt+F", "kodu biçimlendir", "format the code", "(kodu/dosyayı/belgeyi) (düzenli yap/formatla); (belgeyi/dosyayı) biçimlendir; format (this/the/) (document/file/code)").On("key: Ctrl+K\nkey: Ctrl+C", "yorum satırı yap", "comment this line", "(bu satırı/satırı/bunu/seçili satırları) yorum (yap/satırı yap/haline getir); comment (this/it/the line/) out").On("key: Ctrl+K\nkey: Ctrl+U", "yorumu kaldır", "uncomment", "(yorum/yorum satırını) kaldır; uncomment (it/this/this line/the line)")
                .On("key: Ctrl+G\ntype: #\\n", "# satıra git", "go to line #", "# numaralı satıra git; (jump to/) line #").On("key: Alt+Down", "satırı aşağı taşı", "move the line down", "(bu/) satırı (aşağı/aşağıya) (taşı/al/kaydır); move (this/) line down").On("key: Alt+Up", "satırı yukarı taşı", "move the line up", "(bu/) satırı (yukarı/yukarıya) (taşı/al/kaydır); move (this/) line up")
                .On("key: Shift+Alt+Down", "satırı çoğalt", "duplicate the line", "(bu/) satırı (çoğalt/kopyalayıp altına koy); duplicate (this/) line").On("key: F12", "tanıma git", "go to definition", "tanımına (git/bak); go to the definition").On("key: F2", "sembolü yeniden adlandır", "rename the symbol", "(değişkeni/fonksiyonu) yeniden adlandır; rename (symbol/this variable)").On("key: Alt+Z", "satır kaydırmayı aç", "toggle word wrap", "satır kaydırmayı (kapat/değiştir); (sözcük/kelime) kaydırmayı (aç/kapat); word wrap");
        }
    }

    // ---- where the sentences are understood

    internal sealed partial class Run
    {
        internal static bool Amount(Word w, out int n)
        {
            if (Count(w, out n)) return true; n = 0; return !w.Quoted && w.Norm.Length <= 6 && int.TryParse(w.Norm, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n > 0;       // "1250. satıra"
        }
        /// <summary>A command of the program in front, also as part of a longer sentence. Once another program was opened it is no longer in front.</summary>
        Part Program(List<Word> l)
        {
            if (stale) return null; Pack p = ProgramPacks.For(context); if (p == null) return null; int n; bool complete; PackCommand k = p.Find(l, out n, out complete); if (k == null) return null; string plan = ProgramPacks.Plan(k, n, context); return plan == null ? null : Do(plan, complete);
        }
        Part NearProgram(List<Word> l)
        {
            Pack p = stale ? null : ProgramPacks.For(context); if (p == null) return null; string heard; PackCommand k = p.Near(l, out heard); if (k == null) return null; string plan = ProgramPacks.Plan(k, 0, context); return plan == null ? null : new Part { Plan = plan, Text = heard, Guessed = true };
        }
    }

    // ---- menus by name

    /// <summary>A command in the menu bar of a window. Grey: the program does not offer it now.</summary>
    public sealed class MenuEntry { public string Path = "", Leaf = ""; public bool Grey; internal IntPtr Menu; internal int Position; internal uint Id; internal bool ByPosition; }

    /// <summary>The classic menu bar of Windows. Its commands can be read and given without opening anything on the screen, and grey ones are known beforehand.</summary>
    internal static class NativeMenu
    {
        [DllImport("user32.dll")] static extern IntPtr GetMenu(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetSubMenu(IntPtr menu, int position);
        [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr menu);
        [DllImport("user32.dll")] static extern uint GetMenuItemID(IntPtr menu, int position);
        [DllImport("user32.dll")] static extern uint GetMenuState(IntPtr menu, uint item, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetMenuString(IntPtr menu, uint item, StringBuilder text, int most, uint flags);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Ask(IntPtr h, uint message, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        [StructLayout(LayoutKind.Sequential)] struct MENUINFO { public int cbSize; public uint fMask, dwStyle, cyMax; public IntPtr hbrBack; public uint dwContextHelpID; public IntPtr dwMenuData; }
        [DllImport("user32.dll")] static extern bool GetMenuInfo(IntPtr menu, ref MENUINFO info);
        const uint ByPosition = 0x400;

        static string Text(IntPtr menu, int i) { var b = new StringBuilder(256); GetMenuString(menu, (uint)i, b, b.Capacity, ByPosition); string s = b.ToString(); int tab = s.IndexOf('\t'); if (tab >= 0) s = s.Substring(0, tab); return s.Replace("&", "").Trim(); }
        static bool Sends(IntPtr menu) { var i = new MENUINFO { fMask = 0x10 }; i.cbSize = Marshal.SizeOf(typeof(MENUINFO)); return GetMenuInfo(menu, ref i) && (i.dwStyle & 0x08000000) != 0; }      // MNS_NOTIFYBYPOS

        /// <summary>The names in the bar, normalised. Empty when the window has none.</summary>
        public static HashSet<string> Top(IntPtr h) { var r = new HashSet<string>(); IntPtr m = GetMenu(h); int n = m == IntPtr.Zero ? 0 : GetMenuItemCount(m); for (int i = 0; i < n; i++) r.Add(TextTools.Norm(Text(m, i))); return r; }

        /// <summary>null: this window has no such menu, or it does not tell its names.</summary>
        public static MenuEntry Find(IntPtr h, string[] path)
        {
            IntPtr top = GetMenu(h), m = top; if (m == IntPtr.Zero) return null; var names = new List<string>();
            for (int i = 0; i < path.Length; i++)
            {
                bool last = i == path.Length - 1; int at = Child(m, path[i], last);
                if (at < 0 && i > 0) { IntPtr inside; int where; Deep(h, m, path[i], last, 0, out inside, out where); if (where < 0) return null; m = inside; at = where; }        // moved into a group of its own in another version
                if (at < 0) return null; names.Add(Text(m, at)); IntPtr sub = GetSubMenu(m, at);
                if (last) { uint state = GetMenuState(m, (uint)at, ByPosition); return new MenuEntry { Path = string.Join(" > ", names.ToArray()), Leaf = names[names.Count - 1], Grey = (state & 3) != 0, Menu = m, Position = at, Id = GetMenuItemID(m, at), ByPosition = Sends(m) || Sends(top) }; }
                if (sub == IntPtr.Zero) return null; Fill(h, sub, at); m = sub;
            }
            return null;
        }
        /// <summary>Programs fill a menu and grey its entries when they are told that it opens.</summary>
        static void Fill(IntPtr h, IntPtr menu, int position) { IntPtr r; Ask(h, 0x117, menu, new IntPtr(position), 2, 1500, out r); Ask(h, 0x125, menu, IntPtr.Zero, 2, 500, out r); }          // WM_INITMENUPOPUP, WM_UNINITMENUPOPUP; not when it hangs

        static int Child(IntPtr menu, string name, bool leaf)
        {
            int n = GetMenuItemCount(menu), start = -1; string want = TextTools.Compact(name); bool many = false; Regex any = name.IndexOf('*') < 0 ? null : new Regex("^" + string.Join("(.+)", Array.ConvertAll(name.Split('*'), delegate(string s) { return Regex.Escape(TextTools.Compact(s)); })) + "$");
            for (int i = 0; i < n; i++)
            {
                string s = TextTools.Compact(Text(menu, i)); if (s == "" || leaf != (GetSubMenu(menu, i) == IntPtr.Zero)) continue; if (any != null ? any.IsMatch(s) : s == want) return i;
                if (any == null && want.Length > 3 && s.StartsWith(want, StringComparison.Ordinal)) { many = start >= 0; start = i; }
            }
            return many ? -1 : start;
        }
        static void Deep(IntPtr h, IntPtr menu, string name, bool leaf, int depth, out IntPtr inside, out int at)
        {
            inside = IntPtr.Zero; at = -1; int n = GetMenuItemCount(menu); string want = TextTools.Compact(name);
            for (int i = 0; i < n && at < 0; i++)
            {
                IntPtr sub = GetSubMenu(menu, i); if (sub == IntPtr.Zero) continue; if (depth == 0) Fill(h, sub, i); int c = GetMenuItemCount(sub);
                for (int j = 0; j < c; j++) if (leaf == (GetSubMenu(sub, j) == IntPtr.Zero) && TextTools.Compact(Text(sub, j)) == want) { inside = sub; at = j; return; }
                if (depth < 1) Deep(h, sub, name, leaf, depth + 1, out inside, out at);
            }
        }
        public static void Give(IntPtr h, MenuEntry e) { if (e.ByPosition) Native.Post(h, 0x126, new IntPtr(e.Position), e.Menu); else Native.Post(h, 0x111, new IntPtr(e.Id & 0xFFFF), IntPtr.Zero); }         // WM_MENUCOMMAND, WM_COMMAND
    }

    public partial class Desk
    {
        /// <summary>The entry with this path in the menu bar; null: there is none, or the program does not tell.</summary>
        public virtual MenuEntry FindMenu(IntPtr h, string[] path) { return NativeMenu.Find(h, path); }
        public virtual void GiveMenu(IntPtr h, MenuEntry e) { NativeMenu.Give(h, e); Touched(); }
    }

    public sealed partial class Hands
    {
        long menuAt = -1;                        // when the last command of a menu was given: what it starts may take a while

        internal static List<string[]> MenuPaths(string arg)
        {
            var r = new List<string[]>(); foreach (string way in arg.Split('|')) { var p = new List<string>(); foreach (string s in way.Split('>')) if (s.Trim() != "") p.Add(s.Trim()); if (p.Count < 2 || p.Count > 5) throw new PlanException("menu needs the whole path, 'Menu > Entry'"); r.Add(p.ToArray()); } return r;
        }

        /// <summary>"menu: Sequence > Zoom In": through the menu bar of Windows when the program has one, else by clicking the names.</summary>
        void PickMenu(string arg)
        {
            var ways = MenuPaths(arg); Rest(); IntPtr h = Window(); BringToFront(h); WaitForUser(); MenuEntry e = null; bool follows = menuAt >= 0 && menuAt == lastAction; var sw = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                e = null; foreach (var w in ways) if ((e = desk.FindMenu(h, w)) != null) break; Check();
                if (e != null && !e.Grey || sw.ElapsedMilliseconds > desk.Patience(e == null ? 0 : follows ? 15000 : 600)) break; System.Threading.Thread.Sleep(50);        // finding the subject of a picture takes seconds, and only then there is a selection to go on with
            }
            if (e == null) { ClickMenu(ways); return; }
            if (e.Grey) throw new PlanException("the menu entry '" + Short(e.Path, 80) + "' is grey, the program does not offer it now");
            string process = desk.Process(h), title = desk.FrontTitle(h); bool risky = false; foreach (string part in e.Path.Split('>')) risky |= Safety.IsDangerousPress(part.Trim(), "menu", process, title, typedText);
            if (risky)
            {
                string b = Short(e.Path, 60), t = Short(desk.Title(h), 40); Ask("“" + b + "” komutunu vereyim mi? (" + t + ")", "Give the command “" + b + "”? (" + t + ")", "the menu command '" + b + "'");
                if (Window() != h) throw new PlanException("the window changed while waiting for the answer"); string was = e.Path; e = null; foreach (var w in ways) if ((e = desk.FindMenu(h, w)) != null) break; if (e == null || e.Path != was || e.Grey) throw new PlanException("the menu changed while waiting for the answer"); BringToFront(h);
            }
            Check(); desk.GiveMenu(h, e); Acted(false); menuAt = lastAction; RestLater(150, true);
            if (openClick && turned != null && !Worked(0)) result.Verified = false; turned = null; openClick = true; clickedIn = h;          // like a shortcut: whether it did something is seen by what changes
        }

        void ClickMenu(List<string[]> ways)
        {
            string[] way = null; foreach (var w in ways) if (eyes.Find(w[0], false, 0, Cancelled) != null) { way = w; break; } Check(); if (way == null) throw new PlanException("the menu '" + Short(ways[0][0], 40) + "' was not found" + Nearest(ways[0][0], false));
            for (int i = 0; i < way.Length; i++)
            {
                try { Act(way[i].Replace("*", "").Trim(), Way.Click); }
                catch (PlanException) { if (i > 0 && desk.TakesLetters(Window())) desk.Keys(new ushort[] { 0x1B }); throw; }           // no menu is left open
            }
            menuAt = lastAction;
        }

        /// <summary>A letter alone is a command in some programs, and only there.</summary>
        void CheckWriting(IntPtr h, FocusInfo f, IList<ushort> keys, bool letter) { if (!letter || keys.Contains(0x0D)) return; string no = ProgramPacks.Writing(desk.Process(h), desk.Title(h), f); if (no != null) throw new PlanException(no); }
    }

    // ---- Photoshop's own scripts

    /// <summary>Talks to the Photoshop that is running. It is never started from here, and only the scripts of the table above are sent.</summary>
    internal static class PhotoshopScript
    {
        public static string Run(string script, Func<bool> cancelled)
        {
            string r = null; try { if (!Patient.Run(delegate { r = Send(script); }, 30000, cancelled)) return "it did not answer in time"; } catch (InvalidOperationException e) { ErrorLog.Write("photoshop", e); return e.Message; } catch (TimeoutException e) { ErrorLog.Write("photoshop", e); return e.Message; } return r;
        }
        static string Send(string script)
        {
            object app = null; foreach (string id in names.Value) try { app = Marshal.GetActiveObject(id); break; } catch (COMException) { }              // this version is not running, or not registered
            if (app == null) return null;
            try { ((dynamic)app).DoJavaScript(script); return ""; }
            catch (COMException e) { if (e.ErrorCode == unchecked((int)0x800706BA) || e.ErrorCode == unchecked((int)0x80010108)) return null; ErrorLog.Write("photoshop", e); return e.Message == "" ? "error" : e.Message; }       // it has gone meanwhile
            finally { Marshal.ReleaseComObject(app); }
        }
        /// <summary>Newer versions register only a name with their number, such as Photoshop.Application.210.</summary>
        static readonly Lazy<List<string>> names = new Lazy<List<string>>(Names);
        static List<string> Names()
        {
            var r = new List<string> { "Photoshop.Application" }; var found = new List<string>(); foreach (string n in Microsoft.Win32.Registry.ClassesRoot.GetSubKeyNames()) if (Regex.IsMatch(n, @"^Photoshop\.Application\.\d+$")) found.Add(n); found.Sort(); found.Reverse(); r.AddRange(found); return r;
        }
    }
}
