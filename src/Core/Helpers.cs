// Everyday help that needs no Claude. This file holds what the helpers share: the parts themselves, verbs in every polite form,
// tables of whole sentences, small files on disk, and "once more" / "the other way round".
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace Suzul
{
    public sealed class Helpers : IDisposable
    {
        public readonly Timers Timers; public readonly Routines Routines; public readonly FileFinder Files; public readonly FollowUps Follow; public readonly Watcher Watch = new Watcher(); public readonly Errands Errands = new Errands();
        public Learner Learner;                  // "beni izle, öğren"; null: nobody watches

        public Helpers() : this(Settings.Home) { }
        public Helpers(string folder) : this(new Timers(Path.Combine(folder, "timers.json")), new Routines(Path.Combine(folder, "routines.json")), new FileFinder(), new FollowUps()) { }
        public Helpers(Timers timers, Routines routines, FileFinder files, FollowUps follow) { Timers = timers; Routines = routines; Files = files; Follow = follow; Sharing = new JobSharing(routines); Watch.News = Errands.News = timers.News; Watch.Do = Errands.Give; Watch.OthersTalkedAt = delegate { return timers.TalkedAt; }; timers.Time += delegate(TimerItem i) { Errands.Give(i.Text, i.Agreed); }; }

        /// <summary>For the user: a file of the helpers could not be read. null when all is well.</summary>
        public string Problem { get { return Timers.Problem ?? Routines.Problem ?? (Names == null ? null : Names.Problem) ?? (Saved == null ? null : Saved.Problem); } }
        /// <summary>Learned words, copied texts, text in pictures, texts kept under a name. null: Süzül runs without that part.</summary>
        public NameBook Names; public CopyHistory Copies; public PictureText Pictures; public SavedTexts Saved;
        public readonly FileJobs Jobs = new FileJobs();        // moves, sorts and renames files, after a question
        public UpdateNews Updates;                             // "yeni sürüm var mı"; null: nobody looks
        public readonly JobSharing Sharing;                    // taught commands as files for somebody else
        IntentResult Texts(List<Word> l, string source, Intents intents, IntentContext context) { return (Names == null ? null : Names.Resolve(l, source, intents, context)) ?? (Copies == null ? null : Copies.Resolve(l)) ?? (Pictures == null ? null : Pictures.Resolve(l)); }
        public void Dispose() { if (Updates != null) Updates.Dispose(); Watch.Dispose(); Errands.Dispose(); Timers.Dispose(); }

        /// <summary>Sentences that are certain as a whole and may hold words such as "ve" or "iptal". They come before the ordinary commands.</summary>
        internal IntentResult Whole(List<Word> all, string source, Intents intents, IntentContext context)
        {
            var l = Polite.Strip(all); if (l.Count == 0) return null;
            if (context.Due) return Routines.Teaching(l, source, intents, context) ?? Watch.Resolve(l, source, context) ?? Timers.Resolve(l, source, context) ?? Routines.Managing(l, source, intents, context);      // "geri al" in an hour is not about what was done now
            return (Learner == null ? null : Learner.Resolve(l, source, intents, context)) ?? Follow.Resolve(l) ?? Texts(l, source, intents, context) ?? Routines.Teaching(l, source, intents, context) ?? (Saved == null ? null : Saved.Resolve(l, source)) ?? Watch.Resolve(l, source, context) ?? Timers.Resolve(l, source, context) ?? Files.Choice(l) ?? Jobs.Resolve(all, source, context) ?? Sharing.Resolve(l, intents, context) ?? (Updates == null ? null : Updates.Resolve(l, source)) ?? Routines.Managing(l, source, intents, context);
        }

        internal static IntentResult Say(string text, bool complete) { return new IntentResult { Reply = text, Complete = complete }; }
        internal static IntentResult Do(Func<ActContext, string> work, bool complete) { return new IntentResult { Act = delegate(ActContext c) { return Say(work(c), true); }, Complete = complete }; }
    }

    /// <summary>The sentence without "lütfen", "kanka", "please" around it, and its last verb in plain form.</summary>
    internal static class Polite
    {
        static readonly string[] OnceEn = "it its the this that my everything all".Split(' ');          // "once it's done": no Turkish "önce"
        static bool Has(List<Word> l, int at, string[] w) { if (at < 0 || at + w.Length > l.Count) return false; for (int i = 0; i < w.Length; i++) if (l[at + i].Quoted || l[at + i].Norm != w[i]) return false; return true; }

        public static List<Word> Strip(List<Word> words)
        {
            var l = new List<Word>(words); bool again = true;
            while (again && l.Count > 1)
            {
                again = false;
                foreach (var g in Phrases.LeadGroups) if (l.Count > g.Length && Has(l, 0, g) && g[0] != "i") { l.RemoveRange(0, g.Length); again = true; break; }
                foreach (var g in Phrases.TrailGroups) if (l.Count > g.Length && Has(l, l.Count - g.Length, g)) { l.RemoveRange(l.Count - g.Length, g.Length); again = true; break; }
                if (l.Count > 1 && !l[0].Quoted && (Phrases.Lead.Contains(l[0].Plain) || Phrases.LeadFiller.Contains(l[0].Plain)) && !(l[0].Plain == "once" && Array.IndexOf(OnceEn, l[1].Plain) >= 0)) { l.RemoveAt(0); again = true; }
                if (l.Count > 1 && !l[l.Count - 1].Quoted && (Phrases.Trail.Contains(l[l.Count - 1].Plain) || Phrases.TrailFiller.Contains(l[l.Count - 1].Plain))) { l.RemoveAt(l.Count - 1); again = true; }
            }
            return l;
        }
        public static string Join(List<Word> l) { return Join(l, 0, l.Count); }
        public static string Join(List<Word> l, int from, int to) { var b = new StringBuilder(); for (int i = from; i < to; i++) { if (b.Length > 0) b.Append(' '); b.Append(l[i].Plain); } return b.ToString(); }
        public static bool Quotes(List<Word> l) { foreach (var w in l) if (w.Quoted) return true; return false; }
    }

    /// <summary>Verbs of the helpers in the forms people use: "taşır mısın", "taşısana", "taşıyabilir misin", "taşımanı istiyorum". Kept apart from the
    /// verbs in Phrases, because those also decide what counts as a command inside dictated text.</summary>
    internal static class Verbs
    {
        static readonly Dictionary<string, string> bare = new Dictionary<string, string>(), asked = new Dictionary<string, string>(), wished = new Dictionary<string, string>();
        static Verbs()
        {
            foreach (var v in ("kur kurar au|hatirlat hatirlatir ai|uyandir uyandirir ai|uyar uyarir ai|tasi tasir ai|yasla yaslar ai|koy koyar au|tut tutar au|yerlestir yerlestirir ei|at atar ai|diz dizer ei|sil siler ei|ertele erteler ei|durdur durdurur au|" +
                "listele listeler ei|goster gosterir ei|bul bulur au|ac acar ai|degistir degistirir ei|baslat baslatir ai|ayarla ayarlar ai|ekle ekler ei|kapat kapatir ai|al alir ai|getir getirir ei|cek ceker ei|kaydir kaydirir ai|gecir gecirir ei|gotur goturur eu|calistir calistirir ai|" +
                "gec gecer ei|soyle soyler ei|bitir bitirir ei|kaldir kaldirir ai|birak birakir ai|yap yapar ai|ver verir ei|olustur olusturur au|unut unutur au|gizle gizler ei|ogren ogrenir ei|indir indirir ei|kis kisar ai|sabitle sabitler ei|gonder gonderir ei|sakla saklar ai|hatirla hatirlar ai|guncelle gunceller ei").Split('|'))
            { var p = v.Split(' '); Add(p[0], p[1], p[2][0], p[2][1]); }
            foreach (var f in "et etsene edin ediniz ediver edelim".Split(' ')) bare[f] = "et"; asked["eder"] = asked["edebilir"] = "et"; wished["etmeni"] = wished["etmek"] = "et";
        }
        static void Add(string v, string ask, char a, char i)
        {
            string y = "aeiou".IndexOf(v[v.Length - 1]) >= 0 ? "y" : ""; asked[ask] = v; asked[v + y + a + "bilir"] = v;
            foreach (var f in new[] { v, v + "s" + a + "n" + a, v + y + i + "n", v + y + i + "n" + i + "z", v + y + i + "ver", v + y + a + "l" + "im" }) if (!bare.ContainsKey(f)) bare[f] = v;
            wished[v + "m" + a + "n" + i] = v; wished[v + "m" + a + "k"] = v;
        }

        /// <summary>How many words at the end are the verb (0: none), and which verb it is.</summary>
        public static int End(List<Word> l, out string verb)
        {
            verb = null; int n = l.Count; if (n == 0 || l[n - 1].Quoted) return 0; string w = l[n - 1].Plain;
            if (n > 1 && !l[n - 2].Quoted && (Phrases.QuestionTail.Contains(w) && asked.TryGetValue(l[n - 2].Plain, out verb) || (w == "istiyorum" || w == "isterim") && wished.TryGetValue(l[n - 2].Plain, out verb))) return 2;
            foreach (var q in Phrases.QuestionTail) if (w.EndsWith(q, StringComparison.Ordinal) && asked.TryGetValue(w.Substring(0, w.Length - q.Length), out verb)) return 1;
            return bare.TryGetValue(w, out verb) ? 1 : 0;
        }
        /// <summary>The words with a plain verb at the end.</summary>
        public static List<Word> Plain(List<Word> l) { string v; int n = End(l, out v); if (n == 0) return l; var r = l.GetRange(0, l.Count - n); var w = Word.As(l[l.Count - n], v); w.End = l[l.Count - 1].End; w.TextEnd = l[l.Count - 1].TextEnd; r.Add(w); return r; }
    }

    /// <summary>Whole sentences with one meaning each, written like the table in Phrases: "(a/b) c".</summary>
    internal sealed class Sentences
    {
        readonly Dictionary<string, string> table = new Dictionary<string, string>();
        public Sentences Add(string meaning, string patterns) { foreach (var p in patterns.Split(';')) foreach (var s in Phrases.Expand(p.Trim())) { string k = TextTools.Compact(s), old; if (k == "") continue; if (table.TryGetValue(k, out old) && old != meaning) throw new InvalidOperationException("two meanings: " + s); table[k] = meaning; } return this; }
        public string Find(string words) { string m; return table.TryGetValue(TextTools.Compact(words), out m) ? m : null; }
        public string Find(List<Word> l) { if (l.Count > 12 || Polite.Quotes(l)) return null; return Find(Polite.Join(l)) ?? Find(Polite.Join(Verbs.Plain(l))); }
    }

    internal static class Ordinal
    {
        static readonly string[] names = { "birinci ilk first 1", "ikinci second 2", "ucuncu third 3", "dorduncu fourth 4", "besinci fifth 5", "altinci sixth 6", "yedinci seventh 7", "sekizinci eighth 8", "dokuzuncu ninth 9" };
        /// <summary>"ikinciyi", "ikincisini", "2.", "2'yi", "the second one" -> 2; the last one is -1; 0: none of them.</summary>
        public static int Of(List<Word> l)
        {
            if (l.Count == 0 || l.Count > 4) return 0; string s = Polite.Join(l); if (s.StartsWith("the ", StringComparison.Ordinal)) s = s.Substring(4); if (s.EndsWith(" one", StringComparison.Ordinal)) s = s.Substring(0, s.Length - 4);
            if (s.StartsWith("number ", StringComparison.Ordinal)) s = s.Substring(7); foreach (var t in new[] { " dosyayi", " numarayi", " numara", " siradakini" }) if (s.EndsWith(t, StringComparison.Ordinal)) s = s.Substring(0, s.Length - t.Length);
            if (s == "sonuncuyu" || s == "sonuncusunu" || s == "sonuncu" || s == "last") return -1;
            for (int i = 0; i < names.Length; i++) foreach (var n in names[i].Split(' ')) if (s == n || s.StartsWith(n, StringComparison.Ordinal) && Array.IndexOf(new[] { "yi", "yu", "i", "u", "sini", "sunu", "ini", "unu", " yi", " yu", " i", " u" }, s.Substring(n.Length)) >= 0) return i + 1;
            return 0;
        }
    }

    /// <summary>A small list on disk. Written beside the old file and then swapped, so a power cut never leaves half a file.</summary>
    internal sealed class ListFile<T>
    {
        readonly string file; bool unread;
        public string Problem { get; private set; }
        public ListFile(string file) { this.file = file; }

        public List<T> Load()
        {
            try
            {
                if (!File.Exists(file)) return new List<T>();
                return new JavaScriptSerializer().Deserialize<List<T>>(File.ReadAllText(file, Encoding.UTF8)) ?? new List<T>();
            }
            catch (IOException e) { Problem = e.Message; unread = true; }                                      // there but not readable: never write over it
            catch (UnauthorizedAccessException e) { Problem = e.Message; unread = true; }
            catch (Exception e)
            {
                if (!(e is ArgumentException || e is InvalidOperationException || e is FormatException || e.GetType() == typeof(Exception))) throw;      // the last one: a text where a number belongs
                string name = Path.GetFileName(file); Problem = Settings.L(name + " bozuktu, yenisi başlatıldı. Eskisi " + name + ".bad adıyla duruyor.", name + " was damaged, so I started a new one. The old one is kept as " + name + ".bad.");
                try { File.Copy(file, file + ".bad", true); } catch (IOException x) { Problem += " " + x.Message; } catch (UnauthorizedAccessException x) { Problem += " " + x.Message; }
            }
            return new List<T>();
        }

        /// <summary>False when it could not be written; Problem says why.</summary>
        public bool Save(List<T> items)
        {
            if (unread) return false; string t = file + ".tmp";
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file)); byte[] b = new UTF8Encoding(false).GetBytes(new JavaScriptSerializer().Serialize(items)); using (var f = File.Create(t)) { f.Write(b, 0, b.Length); f.Flush(true); }      // on the disk before the swap
                    if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file); Problem = null; return true;
                }
                catch (IOException e) { Problem = e.Message; }
                catch (UnauthorizedAccessException e) { Problem = e.Message; }
                if (attempt == 3) return false; System.Threading.Thread.Sleep(15);            // a virus scanner or the search index may hold the new file for a moment
            }
        }
    }

    /// <summary>"Biraz daha", "tekrar", "tersini yap": what they mean depends on the last thing that was done here, and only for half a minute.</summary>
    public sealed class FollowUps
    {
        public const int LifeMs = 30000;
        /// <summary>Milliseconds that only grow; the tests put their own clock here.</summary>
        internal Func<long> Clock = delegate { return System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency; };
        /// <summary>Loudness now, 0 to 100, minus one less when it is muted (so -1 is 0 and muted, -51 is 50 and muted); null when it cannot be read.</summary>
        internal Func<int?> Loudness = delegate { try { bool off; int n = Sound.Level(out off); return off ? -1 - n : n; } catch (COMException) { return null; } catch (InvalidCastException) { return null; } };

        readonly object gate = new object();
        string plan; long at = long.MinValue / 2; int? loud; bool running;
        Func<string> undo; long undoAt = long.MinValue / 2;

        static readonly Sentences words = new Sentences()
            .Add("more", "(biraz/az/birazcık/azıcık/bir tık/bi tık) daha; daha; a (little/bit/little bit) more; (some/even/) more; (a bit/a little/a little bit/even/) further; keep going")
            .Add("up", "(biraz/az/birazcık/azıcık/bir tık/bi tık) daha (aç/yükselt/artır/arttır/yukarı); a (little/bit/little bit) (more/further/) up; up (a bit/a little/a little bit); (a bit/a little/a little bit) (higher/louder/brighter)").Add("down", "(biraz/az/birazcık/azıcık/bir tık/bi tık) daha (kıs/azalt/alçalt/düşür/indir/aşağı); a (little/bit/little bit) less; a (little/bit/little bit) (more/further/) down; down (a bit/a little/a little bit); (a bit/a little/a little bit) (lower/quieter/darker)")
            .Add("too much", "(çok/fazla/biraz fazla/çok fazla) (oldu/geldi/kaçtı); too much; (that's/that is/that was) (way/a bit/a little/) too much; a (little/bit/little bit) too much; (too far/not so much/not that much)").Add("reopen", "(geri/yeniden/tekrar) aç; open it again")
            .Add("again", "(tekrar/yeniden) (/yap/et); tekrarla; (bir/bi) (daha/kez daha/kere daha) (/yap); (aynısını/aynı şeyi) (/yap/tekrarla/bir daha yap/tekrar yap/yine yap); yine (/yap/aynısını yap); again; (do/) (it/that) again; (once more/one more time); repeat (/that/it); (do/) the same (/again/thing again); (same/do that/do this) again; one more; and again; again please; do it (one more time/once more); run it again")
            .Add("reverse", "(tersini/tam tersini) yap; tersine çevir; (eski haline/eskisi gibi/önceki haline) (getir/yap/al/döndür); (do/) the opposite; (the/) other way (round/around/); reverse (that/it); put it back; (change/turn/switch) it back; (put/change) (it/that/everything) back (how it was/the way it was/to how it was); (go/) back to (how it was/the way it was/before)")
            .Add("undo", "geri al; (bunu/onu/son yaptığını/yaptığını) geri al; undo; undo (that/it/this)");

        /// <summary>A plan is about to run. here: it came from this PC and not from Claude, whose plans depend on what was on the screen.</summary>
        public void Starting(string plan, bool here)
        {
            int? now = here && IsSound(plan) ? Loudness() : null;
            lock (gate) { this.plan = here ? plan : null; loud = now; running = true; if (!here) undo = null; }
        }
        public void Ended(bool good) { lock (gate) { if (!running) return; running = false; if (good && plan != null) { at = Clock(); undo = null; } else plan = null; } }
        /// <summary>Something that has no plan can be taken back, such as a deleted routine. The text it returns is the reply.</summary>
        public void CanUndo(Func<string> back) { lock (gate) { undo = back; undoAt = Clock(); plan = null; } }

        internal IntentResult Resolve(List<Word> l)
        {
            if (l.Count > 5) return null; string what = words.Find(l); if (what == null) return null; string last; int? before; Func<string> back;
            lock (gate) { last = !running && Clock() - at <= LifeMs ? plan : null; before = loud; back = Clock() - undoAt <= LifeMs ? undo : null; }
            if (back != null && (what == "undo" || what == "reverse")) return Helpers.Do(delegate { Func<string> now; lock (gate) { now = undo; undo = null; } return now == null ? Settings.L("Geri alacak bir şey kalmadı.", "There is nothing left to undo.") : now(); }, true);
            if (last == null) return null;
            string next = what == "again" ? last : what == "more" ? More(last, before) : what == "up" || what == "down" ? Way(last, what == "up") : what == "too much" ? Back(More(last, before)) : what == "reopen" ? (last.StartsWith("close: ", StringComparison.Ordinal) ? Reverse(last, before, false) : null) : Reverse(last, before, what == "undo"); return next == null ? null : new IntentResult { Plan = next, Complete = l.Count > 1 };
        }

        static bool IsSound(string plan)
        {
            foreach (var s in (plan ?? "").Split('\n')) if (!s.StartsWith("key: volume", StringComparison.Ordinal) && s != "key: mute" && s != "key: unmute") return false; return !string.IsNullOrEmpty(plan);
        }
        internal static string More(string plan, int? before)
        {
            string light = Instant.Again(plan, "more"); if (light != null) return light;
            if (plan.StartsWith("key: volumeup", StringComparison.Ordinal) || plan == Phrases.SoundOn) return "key: volumeup x2"; if (plan.StartsWith("key: volumedown", StringComparison.Ordinal)) return "key: volumedown x2";
            int to; if (plan.StartsWith("key: volume ", StringComparison.Ordinal) && int.TryParse(plan.Substring(12), out to)) { if (before == null) return null; int from = before < 0 ? -1 - before.Value : before.Value; return from == to ? null : from < to ? "key: volumeup x2" : "key: volumedown x2"; }
            if (plan.StartsWith("scroll: ", StringComparison.Ordinal) && plan.IndexOf('\n') < 0) { int i = plan.LastIndexOf(' '), n; if (int.TryParse(plan.Substring(i + 1), out n)) return plan.Substring(0, i + 1) + (n <= 2 ? n : Math.Max(2, n / 2)); }
            return plan == "key: ctrl++" || plan == "key: ctrl+-" ? plan : null;
        }

        static string Back(string plan) { return plan == null ? null : Reverse(plan, null, false); }
        /// <summary>"Biraz daha kıs", "biraz daha aşağı": the direction is said, what it is about is the last thing.</summary>
        static string Way(string plan, bool up)
        {
            string light = Instant.Again(plan, up ? "up" : "down"); if (light != null) return light;
            if (IsSound(plan)) return up ? "key: volumeup x2" : "key: volumedown x2"; return plan.StartsWith("scroll: up ", StringComparison.Ordinal) || plan.StartsWith("scroll: down ", StringComparison.Ordinal) ? "scroll: " + (up ? "up 2" : "down 2") : null;
        }

        static readonly string[] pairs = { "key: ctrl++|key: ctrl+-", "key: alt+left|key: alt+right", "key: ctrl+tab|key: ctrl+shift+tab", "key: next|key: previous", "key: pause|key: play", "numbers: show|numbers: hide" };
        /// <summary>undoOnly: the words were "geri al", which in every program also means Ctrl+Z; then only what Ctrl+Z cannot take back counts.</summary>
        internal static string Reverse(string plan, int? before, bool undoOnly)
        {
            string light = Instant.Again(plan, "reverse"); if (light != null) return light;
            if (IsSound(plan))
            {
                if (before != null) return before < 0 ? "key: volume " + (-1 - before.Value) + "\nkey: mute" : "key: volume " + before.Value;
                if (plan == "key: mute") return "key: unmute"; if (plan == "key: unmute") return "key: mute"; if (plan.IndexOf('\n') > 0 || plan.StartsWith("key: volume ", StringComparison.Ordinal)) return null;
                return plan.StartsWith("key: volumeup", StringComparison.Ordinal) ? "key: volumedown" + plan.Substring(13) : "key: volumeup" + plan.Substring(15);
            }
            string last = plan.Substring(plan.LastIndexOf('\n') + 1); bool one = plan.IndexOf('\n') < 0;
            if (last == "window: back" || last.StartsWith("window: ", StringComparison.Ordinal) && last != "window: front" && (one || plan.StartsWith("target: ", StringComparison.Ordinal)) || last.StartsWith("arrange: ", StringComparison.Ordinal)) return "window: back";
            if (!one) return null;
            if (plan.StartsWith("scroll: ", StringComparison.Ordinal)) { var p = plan.Split(' '); return "scroll: " + (p[1] == "down" ? "up" : p[1] == "up" ? "down" : p[1] == "left" ? "right" : "left") + (p.Length > 2 ? " " + p[2] : ""); }
            if (plan == "key: ctrl+w") return "key: ctrl+shift+t"; if (undoOnly) return null;
            if (plan == "key: ctrl+z") return "key: ctrl+y"; if (plan == "key: ctrl+y") return "key: ctrl+z"; if (plan == "key: f11") return plan;
            string times = ""; int x = plan.LastIndexOf(" x", StringComparison.Ordinal); string bare = plan; if (x > 0) { times = plan.Substring(x); bare = plan.Substring(0, x); }
            foreach (var p in pairs) { var ab = p.Split('|'); if (bare == ab[0]) return ab[1] + times; if (bare == ab[1]) return ab[0] + times; }
            return plan.StartsWith("close: ", StringComparison.Ordinal) ? "open: " + plan.Substring(7) : null;
        }
    }
}
