// "İş modu dediğimde Chrome ve Spotify'ı aç": the user teaches one sentence, later its name runs it.
// Only the sentence is stored. When the name is said, it is understood again: here when possible, else Claude gets it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Suzul
{
    public sealed class Routine { public string Name { get; set; } public string Does { get; set; } /* learned by watching (Lesson.cs), else null */ public List<LessonStep> Steps { get; set; } internal string Key { get { return TextTools.Compact(Name); } } }

    /// <summary>For a settings page: All, Rename, Delete. Safe from any thread.</summary>
    public sealed class Routines
    {
        public const int Most = 100, LongestName = 40, LongestText = 400;
        readonly object gate = new object(); readonly ListFile<Routine> file; readonly List<Routine> items = new List<Routine>();
        internal FollowUps Follow; [ThreadStatic] static bool inside;              // inside: a routine is being looked at; it cannot start another one

        public event Action Changed;
        public string Problem { get { return file.Problem; } }
        public Routines(string file)
        {
            this.file = new ListFile<Routine>(file); foreach (var r in this.file.Load()) if (r != null && NameProblem(r.Name) == null && !string.IsNullOrWhiteSpace(r.Does) && r.Does.Length <= LongestText && items.Count < Most && Get(r.Name) == null && (r.Steps == null || Lesson.IsSound(r.Steps))) items.Add(r);
        }

        public List<Routine> All() { lock (gate) { var l = items.ConvertAll(delegate(Routine r) { return Copy(r); }); l.Sort(delegate(Routine a, Routine b) { return string.Compare(a.Name, b.Name, Settings.Culture, CompareOptions.IgnoreCase); }); return l; } }
        public bool Delete(string name) { lock (gate) { var r = Get(name); if (r == null) return false; items.Remove(r); file.Save(items); } Raise(); return true; }
        /// <summary>null when it worked, else why not, for the user. isCommand: does this name mean something already? See Intents.IsCommand.</summary>
        public string Rename(string name, string to, Func<string, bool> isCommand)
        {
            to = (to ?? "").Trim(); string problem = NameProblem(to); if (problem != null) return problem; if (isCommand != null && isCommand(to)) return Taken(to);
            lock (gate) { var r = Get(name); if (r == null) return Settings.L("Böyle bir rutin yok.", "There is no such routine."); var other = Get(to); if (other != null && other != r) return Settings.L("Bu adda bir rutin zaten var.", "There is already a routine with this name."); r.Name = to; file.Save(items); } Raise(); return null;
        }
        static Routine Copy(Routine r) { return new Routine { Name = r.Name, Does = r.Steps == null ? r.Does : Lesson.Summary(r.Steps), Steps = r.Steps }; }
        internal Func<Routine, string, IntentResult> Play;                         // the learner starts what it has learned; null: there is none
        /// <summary>null when there is none. Case, accents and Turkish letters do not count.</summary>
        internal Routine Find(string name) { lock (gate) { Routine r = Get(name); return r == null ? null : Copy(r); } }
        /// <summary>The one that these words name, also with an ending: "iş modunu". null: none.</summary>
        internal Routine Named(string words) { lock (gate) { Routine r = Said(words); return r == null ? null : Copy(r); } }
        /// <summary>One that somebody else has made. False when there is no room or it could not be written.</summary>
        internal bool Take(Routine r)
        {
            Routine old; lock (gate) { old = Get(r.Name); if (old != null) old = new Routine { Name = old.Name, Does = old.Does, Steps = old.Steps }; } bool kept = Put(r.Name, r.Steps == null ? r.Does : Lesson.Summary(r.Steps), r.Steps);
            if (kept && Follow != null) Follow.CanUndo(delegate { if (old == null) { Delete(r.Name); return Settings.L("“" + r.Name + "” rutinini unuttum.", "I forgot the routine “" + r.Name + "”."); } Put(old.Name, old.Does, old.Steps); return Settings.L("“" + old.Name + "” eskisi gibi.", "“" + old.Name + "” is as it was."); }); return kept;
        }
        /// <summary>A job that was shown. False when it is not in the file: there is no room, or it could not be written.</summary>
        internal bool Teach(string name, List<LessonStep> steps)
        {
            Routine old = Find(name); bool kept = Put(name, Lesson.Summary(steps), steps); if (Follow != null && old != null && old.Steps == null) Follow.CanUndo(delegate { Put(old.Name, old.Does); return Settings.L("“" + old.Name + "” eskisi gibi.", "“" + old.Name + "” is as it was."); }); return kept;
        }
        /// <summary>Why this cannot be a name, for the user; null when it can.</summary>
        internal static string ProblemWith(string name, Func<string, bool> isCommand) { return NameProblem(name) ?? (isCommand != null && isCommand(name) ? Taken(name) : null); }
        Routine Get(string name) { string k = TextTools.Compact(name); return items.Find(delegate(Routine r) { return r.Key == k; }); }
        bool Put(string name, string does, List<LessonStep> steps = null) { bool kept; lock (gate) { var r = Get(name); if (r == null && items.Count >= Most) return false; if (r == null) items.Add(new Routine { Name = name, Does = does, Steps = steps }); else { r.Name = name; r.Does = does; r.Steps = steps; } kept = file.Save(items); } Raise(); return kept; }
        void Raise() { var c = Changed; if (c != null) c(); }

        // ---- names ---------------------------------------------------------------------------------------------------
        static readonly HashSet<string> never = Phrases.Set("evet hayir tamam dur durdur iptal ok okay yes no stop cancel bitti devam sus peki yok var bu su o ve sonra bir iki uc sen ben biz it this that yanlis wrong ne kim nasil neden hangi nerede what who how");
        static string NameProblem(string name)
        {
            string n = TextTools.Norm(name), c = TextTools.Compact(name); if (c.Length < 2) return Settings.L("Bu ad çok kısa.", "This name is too short."); if (name.Length > LongestName || n.Split(' ').Length > 5) return Settings.L("Bu ad çok uzun, en fazla beş sözcük olsun.", "This name is too long, five words at most.");
            bool letter = false; foreach (char x in n) { if (char.IsLetter(x)) letter = true; if (!char.IsLetterOrDigit(x) && " -'&+.".IndexOf(x) < 0) letter &= false; } if (!letter || never.Contains(n) || Foreign.Is("no-name", name) || Foreign.Is("stop", name)) return Settings.L("Bu ad olmaz, başka bir ad seç.", "This name does not work. Choose another one."); return null;
        }
        static string Taken(string name) { return Settings.L("“" + name + "” zaten bir komut. Rutine başka bir ad ver.", "“" + name + "” is a command already. Give the routine another name."); }

        // ---- teaching ------------------------------------------------------------------------------------------------
        static readonly HashSet<string> when = Phrases.Set("dedigimde dedigim deyince dersem soyledigimde soyleyince"), kinds = Phrases.Set("modu rutini rutin mode routine");

        /// <summary>null: not a sentence that teaches.</summary>
        internal IntentResult Teaching(List<Word> l, string source, Intents intents, IntentContext context)
        {
            int n = l.Count; if (n < 3 || inside) return null; int nameFrom = 0, nameTo = 0, from = 0;
            for (int i = 1; i < n && i <= 6 && from == 0; i++) if (!l[i].Quoted && when.Contains(l[i].Plain)) { nameTo = i; from = i + 1; if (l[i].Plain == "dedigim" && from < n && l[from].Plain == "zaman") from++; else if (l[i].Plain == "dedigim") return null; }     // "iş modu dediğimde ..."
            if (from > 0) { if (l[0].Plain == "ben" && nameTo > 1) nameFrom = 1; if (nameTo - nameFrom > 1 && !l[nameTo - 1].Quoted && l[nameTo - 1].Plain == "diye") nameTo--; }
            else if (!l[0].Quoted && (l[0].Plain == "when" || l[0].Plain == "whenever" || l[0].Plain == "if") && l[1].Plain == "i" && l[2].Plain == "say" && n > 4)
            {
                nameFrom = 3; int k = 3; if (l[3].Quoted) k = 4; else { while (k < n && k < 8 && !l[k].Break && l[k].Plain != "then" && l[k].Plain != "you") k++; if (k < n && l[k].Break) k++; else if (k >= n || k >= 8)
                {
                    // Nobody says a comma: the name ends where a command begins that is known here.
                    int begins = -1; for (int i = 4; i < n && i < 8 && begins < 0; i++) if (!l[i].Quoted && intents.IsCommand(source.Substring(l[i].Start, l[n - 1].TextEnd - l[i].Start), context)) begins = i; if (begins > 0) k = begins; else return Helpers.Say(Settings.L("Adla işi virgülle ayır: “when I say work mode, open Chrome”.", "Put a comma after the name: “when I say work mode, open Chrome”."), false); } }
                nameTo = k; from = k; while (from < n && (l[from].Plain == "then" || l[from].Plain == "please" || l[from].Plain == "you" || l[from].Plain == "should")) from++;
            }
            else for (int i = 1; i < n - 1 && i < 6; i++) if (!l[i].Quoted && kinds.Contains(l[i].Plain) && l[i].Colon) { nameTo = l[i].Plain == "modu" || l[i].Plain == "mode" ? i + 1 : i; from = i + 1; break; }                          // "film modu: ..."
            if (from == 0 || from >= n || nameTo <= nameFrom) return from > 0 && nameTo > nameFrom ? Helpers.Say(Settings.L("Ne yapayım? Örneğin: “iş modu dediğimde Chrome ve Spotify'ı aç”.", "What shall I do? For example: “when I say work mode, open Chrome and Spotify”."), false) : null;
            string name = source.Substring(l[nameFrom].Start, l[nameTo - 1].TextEnd - l[nameFrom].Start).Trim(' ', '"', '“', '”', '\''), does = source.Substring(l[from].Quoted ? l[from].Start - 1 : l[from].Start, l[n - 1].End + (l[n - 1].Quoted ? 1 : 0) - (l[from].Quoted ? l[from].Start - 1 : l[from].Start)).Trim().TrimEnd('.', ' ');
            if (!l[from].Quoted && (l[from].Plain == "ne" || l[from].Plain == "neden" || l[from].Plain == "nasil" || l[from].Plain == "what" || Foreign.Starts("ask", does + " x"))) return null;          // "iş modu dediğimde ne yapıyorsun"
            if (n - from == 1 && !l[from].Quoted && !(Han.In(does) && does.Length > 3) && !intents.IsCommand(does, context)) return null;                 // "öğretmen dersem kızar"
            string problem = NameProblem(name); if (problem != null) return Helpers.Say(problem, true); if (does.Length > LongestText) return Helpers.Say(Settings.L("Bu çok uzun. Rutini iki parçaya böl.", "This is too long. Split the routine in two."), true); if (does.Length < 2) return null;
            if (intents.IsCommand(name, context)) return Helpers.Say(Taken(name), true);
            return new IntentResult { Complete = false, Act = delegate(ActContext c) { return Helpers.Say(Learn(name, does, intents, context, c), true); } };
        }

        string Learn(string name, string does, Intents intents, IntentContext context, ActContext c)
        {
            Routine old; lock (gate) { old = Get(name); if (old != null) old = new Routine { Name = old.Name, Does = old.Does, Steps = old.Steps }; else if (items.Count >= Most) return Settings.L("En fazla " + Most + " rutin tutabilirim. Önce birkaçını sil.", "I can keep at most " + Most + " routines. Delete some first."); }
            bool here; string plan = Understand(does, intents, context, out here); var b = new StringBuilder(old == null ? Settings.L("“" + name + "” dediğinde şunu yapayım mı?", "Do this when you say “" + name + "”?") : Settings.L("“" + name + "” zaten var. Yerine bunu koyayım mı?", "“" + name + "” already exists. Replace it with this?"));
            if (plan == null) b.Append("\n").Append(does).Append(here ? "" : Settings.L("\n(Bunu her seferinde " + BrainNames.To + " sorarım.)", "\n(I will ask " + BrainNames.Within + " each time.)")); else foreach (string s in Steps(plan)) b.Append("\n• ").Append(s);
            if (!c.Ask(b.ToString())) return Settings.L("Tamam, öğrenmedim.", "OK, I did not learn it.");
            bool kept = Put(name, does); if (Follow != null) Follow.CanUndo(delegate { if (old == null) { Delete(name); return Settings.L("“" + name + "” rutinini unuttum.", "I forgot the routine “" + name + "”."); } Put(old.Name, old.Does, old.Steps); return Settings.L("“" + old.Name + "” eskisi gibi.", "“" + old.Name + "” is as it was."); });
            return Settings.L("Öğrendim. “" + name + "” demen yeter.", "Learned. Just say “" + name + "”.") + (kept ? "" : Settings.L("\nDosyaya yazılamadı, Süzül kapanırsa unutulur.", "\nIt could not be saved, so it is lost when Süzül closes."));
        }
        /// <summary>The plan of the sentence when all of it is understood here, else null.</summary>
        static string Understand(string does, Intents intents, IntentContext context, out bool here) { inside = true; try { var r = intents.Resolve(does, context); here = r.IsLocal; return r.Plan; } finally { inside = false; } }

        static string Place(string a)
        {
            return a == "left" ? Settings.L("Sola yasla", "To the left half") : a == "right" ? Settings.L("Sağa yasla", "To the right half") : a == "top" ? Settings.L("Üst yarıya al", "To the upper half") : a == "bottom" ? Settings.L("Alt yarıya al", "To the lower half") : a == "minimize" ? Settings.L("Küçült", "Minimize") : a == "maximize" ? Settings.L("Tam ekrana büyüt", "Maximize")
                : a == "on-top" ? Settings.L("Hep üstte tut", "Keep on top") : a == "front" ? Settings.L("Öne getir", "Bring to the front") : a == "next-screen" ? Settings.L("Diğer ekrana taşı", "To the next screen") : Settings.L("Pencereyi ayarla", "Arrange the window");
        }
        /// <summary>A plan in words for the user.</summary>
        internal static List<string> Steps(string plan)
        {
            var r = new List<string>(); string about = null; foreach (string s in plan.Split('\n'))
            {
                int i = s.IndexOf(':'); string op = i < 0 ? s : s.Substring(0, i), a = i < 0 ? "" : s.Substring(i + 1).Trim(); string t = null;
                switch (op)
                {
                    case "open": t = a.StartsWith("ms-settings:", StringComparison.Ordinal) ? Settings.L("Windows ayarlarını aç", "Open Windows settings") : Settings.L("Aç: ", "Open: ") + (a.StartsWith("https://", StringComparison.Ordinal) ? new Uri(a).Host.Replace("www.", "") : a); break;
                    case "close": t = Settings.L("Kapat: ", "Close: ") + a; break; case "target": about = a; continue;
                    case "type": t = Settings.L("Yaz: ", "Type: ") + a; break; case "click": t = Settings.L("Tıkla: ", "Click: ") + a; break; case "note": t = Settings.L("Ekrana yaz: ", "Show on screen: ") + a; break; case "scroll": t = Settings.L("Kaydır", "Scroll"); break; case "arrange": t = Settings.L("Yan yana koy: ", "Side by side: ") + a.Replace(" | ", ", "); break;
                    case "system": t = Instant.Words(a); break;
                    case "later": int cut = a.IndexOf('|'); string time = a.Substring(0, Math.Max(0, cut)).Trim(); long after; t = cut < 0 ? s : (time.EndsWith(" seconds", StringComparison.Ordinal) && long.TryParse(time.Replace("every ", "").Replace(" seconds", ""), out after) ? time.StartsWith("every ", StringComparison.Ordinal) ? Settings.L("Tekrar tekrar, " + Timers.Span(after) + " arayla", "Every " + Timers.Span(after)) : Settings.L(Timers.Span(after) + " sonra", "After " + Timers.Span(after)) : Settings.L("Vakti gelince", "When it is time")) + Settings.Colon + a.Substring(cut + 1).Trim(); break;
                    case "watch": int then = a.IndexOf('|'); t = Settings.L("Bitmesini bekle, sonra: ", "Wait until it is done, then: ") + (then < 0 ? Settings.L("haber ver", "tell you") : a.Substring(then + 1).Trim()); break;
                    case "paste": t = SavedTexts.IsTicket(a) ? Settings.L("Hazır metni yapıştır: ", "Paste the saved text: ") + SavedTexts.NameIn(a) : Settings.L("Önceden kopyaladığını yapıştır", "Paste what you copied earlier"); break;
                    case "menu": t = Settings.L("Menüden seç: ", "Choose in the menu: ") + a.Split('|')[0].Trim(); break;
                    case "dictation": t = a == "stop" ? Settings.L("Dikteyi bitir", "Stop dictation") : Settings.L("Dikteyi başlat", "Start dictation"); break;
                    case "numbers": t = a == "hide" ? Settings.L("Numaraları kaldır", "Hide the numbers") : Settings.L("Numaraları göster", "Show the numbers"); break;
                    case "clear": t = Settings.L("Ekrandaki işaretleri temizle", "Clear the drawings"); break;
                    case "remind": int bar = a.IndexOf('|'); t = Settings.L("Zamanlayıcı kur", "Set a timer") + (bar < 0 ? "" : Settings.Colon + a.Substring(bar + 1).Trim()); break;
                    case "window": t = a == "desktop" ? Settings.L("Bütün pencereleri küçült", "Minimize all windows") : a == "all" ? Settings.L("Küçültülmüş pencereleri geri getir", "Bring minimized windows back") : Place(a) + (about == null ? "" : Settings.Colon + about); break;
                    case "key": t = a.StartsWith("volume ", StringComparison.Ordinal) ? Settings.L("Sesi yüzde " + a.Substring(7) + " yap", "Set the volume to " + a.Substring(7)) : a.StartsWith("volumeup", StringComparison.Ordinal) ? Settings.L("Sesi yükselt", "Volume up") : a.StartsWith("volumedown", StringComparison.Ordinal) ? Settings.L("Sesi kıs", "Volume down") : a == "mute" ? Settings.L("Sesi kapat", "Mute") : a == "unmute" ? Settings.L("Sesi aç", "Sound on") : a == "play" ? Settings.L("Müziği başlat", "Play") : a == "pause" ? Settings.L("Müziği durdur", "Pause") : Settings.L("Tuş: ", "Key: ") + a; break;
                    default: t = s; break;
                }
                if (r.Count == 0 || r[r.Count - 1] != t) r.Add(t);
            }
            return r;
        }

        // ---- running -------------------------------------------------------------------------------------------------
        static readonly HashSet<string> starts = Phrases.Set("ac baslat calistir gec yap"), startsEn = Phrases.Set("run start open activate begin");
        /// <summary>The routine with this name, said alone or with "aç", "başlat", "run". Asked after everything else, so it can never stand in front of a command.</summary>
        internal IntentResult Run(List<Word> words, Intents intents, IntentContext context, bool guess)
        {
            if (inside) return null; lock (gate) if (items.Count == 0) return null;
            var l = Polite.Strip(words); if (l.Count == 0 || l.Count > 7) return null; var names = new List<string> { Polite.Join(l) }; string v; int k = Verbs.End(l, out v); if (k > 0 && l.Count > k && starts.Contains(v)) names.Add(Polite.Join(l, 0, l.Count - k)); if (l.Count > 1 && startsEn.Contains(l[0].Plain)) names.Add(Polite.Join(l, 1, l.Count));
            Routine r = null; lock (gate) foreach (var n in names) { r = Said(n) ?? r; if (r != null) break; }
            if (r == null && guess) lock (gate) r = Near(names); if (r == null) return null; string heard = guess ? r.Name : null; if (r.Steps != null) { r = Find(r.Name); if (r == null) return null; if (Play != null) return Play(r, heard); var run = new LessonRun(r.Name, r.Steps); return new IntentResult { Plan = run.Plan, Lesson = run, Complete = true, Heard = heard }; }
            inside = true; try { var x = intents.Resolve(r.Does, context); if (x.Plan != null) return new IntentResult { Plan = x.Plan, Complete = true, Heard = heard }; if (x.Reply != null || x.Act != null) { x.Complete = true; x.Heard = heard; return x; } } finally { inside = false; }
            return new IntentResult { Instead = r.Does, Complete = true, Heard = heard };
        }
        /// <summary>"iş moduna", "iş modu rutinini"</summary>
        Routine Said(string words)
        {
            var r = Get(words); if (r != null) return r; foreach (var end in new[] { " rutinini", " rutinine", " rutini", " routine" }) if (words.EndsWith(end, StringComparison.Ordinal)) words = words.Substring(0, words.Length - end.Length);
            foreach (var x in items) if (Phrases.Names(words, TextTools.Norm(x.Name).Replace("'", "")) || TextTools.Compact(words) == x.Key) return x; return null;
        }
        Routine Near(List<string> said)
        {
            Routine best = null; double top = 0, second = 0; foreach (var r in items) { double v = 0; string k = r.Key; if (k.Length < 5) continue; foreach (var s in said) { string c = TextTools.Compact(s); if (Math.Abs(c.Length - k.Length) <= 2) v = Math.Max(v, TextTools.Similarity(c, k)); } if (v > top) { second = top; top = v; best = r; } else if (v > second) second = v; } return top >= 0.8 && top - second >= 0.08 ? best : null;
        }

        // ---- list, delete, change ------------------------------------------------------------------------------------
        static readonly Sentences lists = new Sentences().Add("list", "(rutinlerim/rutinler) (/neler/ne/hangileri/var mı); (rutinlerimi/rutinleri) (göster/listele/söyle/say); (hangi/kaç) (rutinler/rutin/rutinlerim/rutinim) var; (hangi/ne) rutinlerim var; öğrettiklerim neler; sana ne öğrettim; sana neler öğrettim; (neler/ne) öğrendin; (sana/) öğrettiklerimi (göster/listele/söyle/say); (öğrendiklerin/öğrendiğin işler/öğrettiğim işler/sana öğrettiğim işler) (/neler/ne); (öğrendiklerini/öğrendiğin işleri/öğrettiğim işleri) (göster/listele/söyle/say); what have you learned; what did i teach you; (show/list) (the/my) learned jobs; (show/list/show me/tell me) (my/the/all my) routines; what (are my/) routines (do i have/); my routines; (which/what) (routines/commands/shortcuts/jobs) (do i have/have i got/did i make/have i taught you/did i teach you/do you know from me); (show/list/show me/tell me/what are) (my/all my) (own commands/own/shortcuts/jobs/commands); what (have i taught/did i teach/have i shown) you; what do you know how to do; what (jobs/tricks) (have you learned/do you know)");

        internal IntentResult Managing(List<Word> l, string source, Intents intents, IntentContext context)
        {
            if (lists.Find(l) != null) return Helpers.Do(delegate { return List(); }, true); int n = l.Count; if (n < 2 || n > 14 || inside) return null; lock (gate) if (items.Count == 0) return null;
            string v; int k = Verbs.End(l, out v), colon = -1; for (int i = 0; i < n - 1 && colon < 0; i++) if (!l[i].Quoted && l[i].Colon) colon = i; Routine r = null;
            if (k > 0 && (v == "sil" || v == "unut" || v == "kaldir" || v == "degistir") && n > k) lock (gate) r = Said(Polite.Join(l, 0, n - k)); else if (!l[0].Quoted && (l[0].Plain == "delete" || l[0].Plain == "remove" || l[0].Plain == "forget" || l[0].Plain == "change" || l[0].Plain == "edit")) { v = l[0].Plain == "change" || l[0].Plain == "edit" ? "degistir" : "sil"; int at = l[1].Plain == "the" || l[1].Plain == "my" ? 2 : 1; if (at < n - 1 && l[at].Plain == "routine") at++; lock (gate) r = Said(Polite.Join(l, at, n)); }
            if (r != null)
            {
                // "müziği değiştir" and "notu sil" are about something else unless the words say that a routine is meant.
                string name = r.Name, does = r.Steps == null ? r.Does : Lesson.Summary(r.Steps); string[] of = TextTools.Norm(name).Split(' '); bool plain = !kinds.Contains(of[of.Length - 1]) && !kinds.Contains(of[0]) && !l.Exists(delegate(Word w) { return !w.Quoted && (w.Plain.StartsWith("rutin", StringComparison.Ordinal) || w.Plain == "routine"); });
                if (plain && v == "degistir") return null;
                if (plain) return new IntentResult { Complete = true, Act = delegate(ActContext c) { if (!c.Ask(Settings.L("“" + name + "” rutinini mi sileyim?", "Delete the routine “" + name + "”?"))) return new IntentResult(); return Helpers.Say(Forget(name, does), true); } };
                if (v == "degistir") return Helpers.Say(Settings.L("“" + name + "” şu an: " + does + "\nYenisini şöyle söyle: “" + name + " dediğimde …”", "“" + name + "” does this now: " + does + "\nTo change it, say: “when I say " + name + ", …”"), true);
                return Helpers.Do(delegate { return Forget(name, does); }, true);
            }
            if (colon > 0 && !l[colon].Quoted && l[colon].Plain == "degistir") { lock (gate) r = Said(Polite.Join(l, 0, colon)); if (r != null) { string name = r.Name, does = source.Substring(l[colon + 1].Start, l[n - 1].End - l[colon + 1].Start); return new IntentResult { Act = delegate(ActContext c) { return Helpers.Say(Learn(name, does, intents, context, c), true); } }; } }     // "iş modunu değiştir: ..."
            if (!l[0].Quoted && l[0].Plain == "rename" && n > 3) for (int i = 2; i < n - 1; i++) if (l[i].Plain == "to" || l[i].Plain == "as")          // "rename work mode to office"
            {
                int at = l[1].Plain == "the" || l[1].Plain == "my" ? 2 : 1; if (at < i - 1 && l[at].Plain == "routine") at++; lock (gate) r = Said(Polite.Join(l, at, i)); if (r == null) continue; string name = r.Name, to = source.Substring(l[i + 1].Start, l[n - 1].TextEnd - l[i + 1].Start); return Helpers.Do(delegate { return Rename(name, to, delegate(string x) { return intents.IsCommand(x, context); }) ?? Settings.L("Adı artık “" + to + "”.", "It is called “" + to + "” now."); }, true);
            }
            // "iş modunun adını çalışma modu yap"
            if (k > 0 && (v == "yap" || v == "degistir" || v == "koy")) for (int i = 1; i < n - k; i++) if (l[i].Plain == "adini" || l[i].Plain == "ismini") { string of = Polite.Join(l, 0, i); foreach (var end in new[] { "nun", "nin", "in", "un" }) if (r == null && of.EndsWith(end, StringComparison.Ordinal)) lock (gate) r = Said(of.Substring(0, of.Length - end.Length)); if (r == null) return null; int last = n - k; if (l[last - 1].Plain == "olarak") last--; if (last <= i + 1) return null; string name = r.Name, to = source.Substring(l[i + 1].Start, l[last - 1].TextEnd - l[i + 1].Start); return Helpers.Do(delegate { return Rename(name, to, delegate(string x) { return intents.IsCommand(x, context); }) ?? Settings.L("Adı artık “" + to + "”.", "It is called “" + to + "” now."); }, true); }
            return null;
        }
        string Forget(string name, string does) { Routine was = Find(name); if (!Delete(name)) return Settings.L("O rutin zaten yok.", "That routine is already gone."); if (Follow != null) Follow.CanUndo(delegate { Put(name, does, was == null ? null : was.Steps); return Settings.L("“" + name + "” geri geldi.", "“" + name + "” is back."); }); return Settings.L("“" + name + "” rutinini sildim. Geri istersen “geri al” de.", "I deleted the routine “" + name + "”. Say “undo” to get it back."); }
        string List()
        {
            var l = All(); if (l.Count == 0) return Settings.L("Henüz rutinin yok. Şöyle öğretebilirsin: “iş modu dediğimde Chrome ve Spotify'ı aç”.", "You have no routines yet. Teach one like this: “when I say work mode, open Chrome and Spotify”.");
            var b = new StringBuilder(Settings.L("Rutinlerin:", "Your routines:")); for (int i = 0; i < l.Count && i < 9; i++) b.Append("\n• ").Append(l[i].Name).Append(" → ").Append(l[i].Does.Length > 70 ? l[i].Does.Substring(0, 69) + "…" : l[i].Does); if (l.Count > 9) b.Append(Settings.L("\nve " + (l.Count - 9) + " tane daha", "\nand " + (l.Count - 9) + " more")); return b.ToString();
        }
    }
}
