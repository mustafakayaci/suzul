// Remembers what Claude worked out, so the same words run at once the next time.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Suzul
{
    /// <summary>Plans that worked, by the words that asked for them. Safe from any thread. The caller decides that a plan was a success;
    /// this class refuses plans that would be wrong or risky to repeat.</summary>
    public sealed class PlanMemory
    {
        public sealed class Entry { public string Words { get; set; } public string Program { get; set; } public string Plan { get; set; } public long Used { get; set; } }

        const int Most = 300, MostSteps = 25, MostText = 200, MostPlan = 4000;
        static readonly HashSet<string> steps = Phrases.Set("open target click double right hover on off drag type key scroll wait window arrange close point box circle note clear");
        static readonly Regex place = new Regex(@"(^|>)\s*[@#]\s*-?\d", RegexOptions.CultureInvariant);
        static readonly Regex riskyKey = new Regex(@"delete|\bdel\b|(alt|ctrl)\+f4|ctrl\+(shift\+)?[wqd]\b|(ctrl|alt|shift)\+enter|alt\+s\b|playpause", RegexOptions.CultureInvariant);

        readonly object gate = new object(); readonly string file; readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        bool unread;                             // the file is there but could not be read: never write over it
        long clock;                              // order of use; only grows, so a changed system clock does no harm

        public PlanMemory() : this(Path.Combine(Settings.Home, "memory.json")) { }
        public PlanMemory(string file) { this.file = file; Load(); }

        public int Count { get { lock (gate) return entries.Count; } }
        /// <summary>Why the last read or write of the file failed; null when all is well. What was learned still works until Süzül closes.</summary>
        public string Problem { get; private set; }

        public string Recall(string words, string program)
        {
            string key = Key(words); if (key == "") return null;
            lock (gate)
            {
                Entry e; if (!entries.TryGetValue(Id(key, Program(program)), out e) && !entries.TryGetValue(Id(key, ""), out e)) return null;
                e.Used = ++clock; return e.Plan;                                                          // the new order is written with the next change, not on every use
            }
        }

        /// <summary>False when the plan is not one to repeat; then nothing was stored.</summary>
        public bool Learn(string words, string program, string plan)
        {
            string key = Key(words), clean = Clean(words, program, plan); if (key == "" || clean == null) return false;
            bool anywhere = clean.StartsWith("open:", StringComparison.Ordinal) || clean.StartsWith("target:", StringComparison.Ordinal); string where = anywhere ? "" : Program(program);
            if (!anywhere && where == "") return false;                                                          // it would run in any window
            lock (gate)
            {
                entries[Id(key, where)] = new Entry { Words = key, Program = where, Plan = clean, Used = ++clock };
                while (entries.Count > Most) { string oldest = null; long t = long.MaxValue; foreach (var e in entries) if (e.Value.Used < t) { t = e.Value.Used; oldest = e.Key; } entries.Remove(oldest); }
                Save(); return true;
            }
        }

        /// <summary>Forgets these words in every program.</summary>
        public void Forget(string words)
        {
            string key = Key(words);
            lock (gate) { var gone = new List<string>(); foreach (var e in entries) if (e.Value.Words == key) gone.Add(e.Key); foreach (var g in gone) entries.Remove(g); if (gone.Count > 0) Save(); }
        }
        /// <summary>Forgets the plan that Recall gives for these words in this program.</summary>
        public void Forget(string words, string program)
        {
            string key = Key(words); lock (gate) { if (entries.Remove(Id(key, Program(program))) || entries.Remove(Id(key, ""))) Save(); }
        }
        public void Clear() { lock (gate) { entries.Clear(); Save(); } }

        // ---- what may be remembered ------------------------------------------------------------------------------------
        static string Program(string p) { return TextTools.Norm(p); }
        static string Id(string key, string program) { return key + "\n" + program; }

        /// <summary>Same words, same key: politeness, punctuation and apostrophes do not count, quoted text counts to the letter.</summary>
        static string Key(string words)
        {
            if (string.IsNullOrWhiteSpace(words) || words.Length > 600) return ""; var l = Word.Read(words); if (l == null) return ""; int from = 0, to = l.Count;
            // In a dictation every word may be part of the text: "tamam geliyorum yaz" is not "geliyorum yaz".
            bool dictated = l.Exists(delegate(Word w) { return !w.Quoted && (w.Plain == "yaz" || w.Plain == "type" || w.Plain == "write"); });
            if (!dictated) while (from < to - 1 && !l[from].Quoted && Phrases.Lead.Contains(l[from].Plain) && l[from].Plain != "bana") from++;
            if (!dictated) while (to - 1 > from && !l[to - 1].Quoted && Phrases.Trail.Contains(l[to - 1].Plain)) to--;
            var b = new StringBuilder(); for (int i = from; i < to; i++) { if (b.Length > 0) b.Append(' '); if (l[i].Quoted) b.Append('"').Append(words, l[i].Start, l[i].End - l[i].Start).Append('"'); else b.Append(l[i].Plain); }
            return b.ToString();
        }

        /// <summary>The plan without its talk, or null when repeating it would not be right.</summary>
        static string Clean(string words, string program, string plan)
        {
            if (string.IsNullOrEmpty(plan) || plan.Length > MostPlan || plan.IndexOf("(e-mail", StringComparison.OrdinalIgnoreCase) >= 0) return null; var l = Word.Read(words ?? ""); if (l == null) return null;
            foreach (var w in l) if (!w.Quoted && (Phrases.Changing.Contains(w.Plain) || Phrases.Changing.Contains(w.Stem))) return null;     // "bu maile cevap yaz" has another answer tomorrow
            // In another language only its own list knows such words. Without the list nothing is certain enough to be repeated.
            if (Foreign.Now != null && (Foreign.Now.List("changing").Count == 0 || Foreign.Contains("changing", words))) return null;
            bool inSettings = Program(program) == "systemsettings";
            var kept = new List<string>(); int closes = 0; bool turns = TurnsOver(l) || Foreign.Contains("toggle", words); bool acts = false; string said = TextTools.Compact(words);
            foreach (var raw in plan.Replace("\r\n", "\n").Split('\n'))
            {
                string s = raw.Trim(); if (s == "" || s[0] == '#') continue; int i = s.IndexOf(':'); string op = (i < 0 ? s : s.Substring(0, i)).Trim().ToLowerInvariant(), arg = i < 0 ? "" : s.Substring(i + 1).Trim();
                if (op == "done") break; if (op == "say") continue; if (op == "answer") return null;                                          // an old answer may be untrue now
                if (!steps.Contains(op)) return null;                                                        // look, and anything unknown
                if (op != "type" && op != "note" && op != "open" && place.IsMatch(arg)) return null;
                if (op == "open" || op == "target") inSettings = IsSettings(arg);
                if (inSettings && (op == "click" || op == "double" || op == "drag" || op == "key")) return null;  // most of it is switches: the same press does the opposite next time. on: and off: do not
                if (turns && (op == "on" || op == "off")) return null;                                            // the state it has now decided which of the two
                if (op == "type" && TextOf(arg).Length > MostText) return null;
                if ((op == "click" || op == "double" || op == "right" || op == "drag" || op == "on" || op == "off") && Phrases.IsDangerous(TextTools.Norm(arg))) return null;
                if (op == "key" && riskyKey.IsMatch(arg.ToLowerInvariant().Replace(" ", ""))) return null;
                if (op == "close" && (++closes > 1 || !Mentions(said, arg))) return null;
                if (op != "note" && op != "wait" && op != "clear") acts = true;
                kept.Add(op + (i < 0 ? "" : ": " + arg)); if (kept.Count > MostSteps) return null;
            }
            return acts ? string.Join("\n", kept.ToArray()) : null;
        }
        /// <summary>"bluetooth'u değiştir", "aç kapa", "toggle": the other state than now, not a certain one.</summary>
        static bool TurnsOver(List<Word> l)
        {
            bool opens = false, closes = false, change = false, state = false;
            foreach (var w in l)
            {
                if (w.Quoted) continue; string p = w.Plain; change |= p.StartsWith("degistir", StringComparison.Ordinal) || p.StartsWith("tersi", StringComparison.Ordinal) || p == "toggle" || p == "flip" || p == "switch"; state |= p == "on" || p == "off";
                string v; if (!Phrases.Imperative.TryGetValue(p, out v)) Phrases.Joining.TryGetValue(p, out v); opens |= v == "ac"; closes |= v == "kapat";
            }
            return (change && !state) || (opens && closes);
        }
        static bool IsSettings(string arg) { string n = TextTools.Norm(arg); return n.StartsWith("ms-settings:", StringComparison.Ordinal) || n == "ayarlar" || n == "settings" || n == "windows ayarlari" || n == "windows settings"; }
        static string TextOf(string arg) { if (arg.StartsWith("[")) { int i = arg.IndexOf("] =", StringComparison.Ordinal); if (i > 0) return arg.Substring(i + 3).Trim(); } return arg; }
        /// <summary>Did the user name the program that the plan closes?</summary>
        static bool Mentions(string said, string program)
        {
            string c = TextTools.Compact(program); if (c.Length > 1 && said.Contains(c)) return true; string n = TextTools.Norm(program);
            foreach (var g in Phrases.SameProgram) if (Array.IndexOf(g, n) >= 0) foreach (var a in g) if (said.Contains(TextTools.Compact(a))) return true;
            return false;
        }

        // ---- file ----------------------------------------------------------------------------------------------------
        void Load()
        {
            try
            {
                if (!File.Exists(file)) return; var l = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.Deserialize<List<Entry>>(File.ReadAllText(file, Encoding.UTF8)); if (l == null) return;
                foreach (var e in l) { if (e == null || string.IsNullOrEmpty(e.Words) || Clean(e.Words, e.Program, e.Plan) == null) continue; e.Program = e.Program ?? ""; entries[Id(e.Words, e.Program)] = e; if (e.Used > clock) clock = e.Used; if (entries.Count >= Most) break; }
            }
            catch (IOException e) { Problem = e.Message; unread = true; }
            catch (UnauthorizedAccessException e) { Problem = e.Message; unread = true; }
            catch (Exception e)                                                                                // damaged: keep it for a look, start empty
            {
                if (!(e is ArgumentException || e is InvalidOperationException || e is FormatException || e.GetType() == typeof(Exception))) throw;
                entries.Clear(); clock = 0; Problem = Settings.L("Hafıza dosyası bozuktu, yenisi başlatıldı.", "The memory file was damaged, so I started a new one.");
                try { File.Copy(file, file + ".bad", true); } catch (IOException x) { Problem += " " + x.Message; } catch (UnauthorizedAccessException x) { Problem += " " + x.Message; }
            }
        }

        /// <summary>Written beside the old file and then swapped, so a power cut never leaves half a file. Lock held.</summary>
        void Save()
        {
            if (unread) return; string t = file + ".tmp";
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file)); byte[] b = new UTF8Encoding(false).GetBytes(new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 }.Serialize(new List<Entry>(entries.Values))); using (var f = File.Create(t)) { f.Write(b, 0, b.Length); f.Flush(true); }
                    if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file); Problem = null; return;
                }
                catch (IOException e) { Problem = e.Message; }
                catch (UnauthorizedAccessException e) { Problem = e.Message; }
                if (attempt == 3) return; System.Threading.Thread.Sleep(15);        // a virus scanner or the search index may hold the new file for a moment
            }
        }
    }
}
