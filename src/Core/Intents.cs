// Understands everyday commands on this PC, without Claude. Every rule must explain every word of the sentence;
// one word left over means "not sure", and then Claude gets the whole sentence.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;

namespace Suzul
{
    public sealed class Intents : IIntents
    {
        const int MaxLength = 600;
        readonly Helpers helpers;                // timers, routines, files; null: only what needs none of them

        public Intents() : this(null) { }
        public Intents(Helpers helpers) { this.helpers = helpers; if (helpers != null) helpers.Timers.Follow = helpers.Routines.Follow = helpers.Jobs.Follow = helpers.Follow; if (helpers != null) helpers.Timers.Errands = helpers.Watch.Errands = delegate(string words, IntentContext c) { return Errand.Of(words, this, c); }; }

        readonly object gate = new object();
        readonly Dictionary<string, Name> names = new Dictionary<string, Name>();        // normalising 150 program names for every word would be waste

        public IntentResult Resolve(string words, IntentContext context)
        {
            // German, Chinese ...: the English sentence that means the same. When the rules know nothing to it, the user's own words count, for them and for the brain.
            if (Foreign.Now == null)
            {
                IntentResult said = ProgramPacks.Fit(Understand(words, context, false), words, context); if (said.IsLocal || context == null || Settings.Current.Language != "en") return said;
                foreach (string way in Spoken.Ways(words)) { IntentResult r = ProgramPacks.Fit(Understand(way, context, true), way, context); if (r.IsLocal) return r; }          // "fire up Word": without guessing, because this is a reading already
                return said;
            }
            if (string.IsNullOrWhiteSpace(words) || words.Length > MaxLength || context == null) return new IntentResult();
            if (helpers != null && helpers.Learner != null && !context.Due) { var answer = helpers.Learner.Answer(words, this, context); if (answer != null) return answer; }        // what is typed for the user stays in the user's words
            string english = Foreign.English(words), before = Foreign.Said;
            for (int i = 0; i < 2 && english != null; i++)
            {
                IntentResult r; Foreign.Said = words; try { r = ProgramPacks.Fit(Understand(english, context, true), english, context); } finally { Foreign.Said = before; } if (r.IsLocal) { r.Heard = null; return r; } string other = i == 0 ? Foreign.AsSaid(words) : null; english = other == english ? null : other;
            }
            if (Foreign.ForBrain(words)) return Named(Word.Read(words), context, false) ?? new IntentResult();
            return ProgramPacks.Fit(Understand(words, context, true), words, context);
        }
        /// <summary>other: the words are in another language than the rules, or come from one.</summary>
        IntentResult Understand(string words, IntentContext context, bool other)
        {
            var none = new IntentResult();
            if (string.IsNullOrWhiteSpace(words) || words.Length > MaxLength || context == null) return none;
            if (!other && helpers != null && helpers.Learner != null && !context.Due) { var answer = helpers.Learner.Answer(words, this, context); if (answer != null) return answer; }
            var all = Word.Read(words); if (all == null || all.Count == 0) return none;
            bool over0; string talk = SmallTalk.Reply(all, context.Now, out over0); if (talk != null) return new IntentResult { Reply = talk, Complete = over0 };
            var brain = BrainWords.Resolve(all, context); if (brain != null) return brain;
            var here = ProgramPacks.Whole(all, context); if (here != null && here.Act != null && helpers != null && helpers.Learner != null) here.Act = helpers.Learner.Around(here.Act, words); if (here != null) return Named(all, context, false) ?? here;           // "buradan kes" in Premiere; a routine of the user with that name comes first
            if (helpers != null) { var h = helpers.Whole(all, words, this, context); if (h != null) return h; }
            string enough = SmallTalk.Dropped(all); if (enough != null) return new IntentResult { Reply = enough, Complete = all.Count > 1 };
            var set = Run.Fixed(Polite.Strip(all)); if (set != null) return new IntentResult { Plan = set.Plan, Complete = true };
            foreach (var w in all) if (!w.Quoted && Phrases.Negated.Contains(w.Plain)) return Named(all, context, false) ?? none;       // "kapatma", "don't"
            while (all.Count > 1 && !all[0].Quoted && all[0].Plain == "ve") all.RemoveAt(0);                    // speech cut in two
            for (int i = 0; i + 1 < all.Count; i++) if (all[i].Norm == "do" && all[i + 1].Norm == "not") return none;

            var run = new Run(this, context, words);
            var whole = run.Clean(all); if (whole.Count == 0) return none;
            var part = run.Clause(whole, false); if (part != null) return Answer(part, context, part.Guessed ? part.Text : null);
            if (!run.HasQuotes(whole)) { string sum; bool over; if (Sums.Whole(run.SumText(whole), out sum, out over)) return new IntentResult { Reply = sum, Complete = over }; }

            var own = Named(all, context, false); if (own != null) return own; if (helpers != null) { var h = helpers.Files.Resolve(all, words, context); if (h != null) return h; }
            var parts = run.Split(all);
            if (parts != null && parts.Count > 1)
            {
                var r = run.Compound(parts) ?? run.OpenSeveral(parts); if (r != null) return r;
                return none;                                       // several commands, not all of them known here
            }
            // Guessing at German words with Turkish and English ones in mind would find things that nobody said. The English sentence for them may be guessed at: "open Krom".
            if (context.Source == InputSource.Voice && (!other || Foreign.Said != null)) { part = run.Clause(whole, true); if (part != null) return Answer(part, context, part.Text); return Named(all, context, true) ?? none; }
            return none;
        }

        /// <summary>Fills the tables on a quiet thread, so that the first sentence is as fast as the others. Understanding changes nothing.</summary>
        public void Warm() { Settings.Changed += delegate { if (warm != Settings.Current.Language) Fill(); }; Fill(); }
        volatile string warm;                    // the language whose tables are filled: another one may be chosen while Süzül runs
        void Fill()
        {
            warm = Settings.Current.Language;
            new System.Threading.Thread(delegate()
            {
                try { var c = new IntentContext(); c.Apps.Add(new AppEntry { Name = "Chrome", Id = "" }); foreach (var s in new[] { "merhaba", "hello", "sesi kıs", "Chrome'u sola yasla ve sesi kıs", "10 dakikaya zamanlayıcı kur", "dün indirdiğim pdf'i aç", "bana fotosentezi anlat" }) foreach (var by in new[] { InputSource.Typed, InputSource.Voice }) { c.Source = by; Resolve(s, c); } }
                catch (Exception e) { ErrorLog.Write("warm up", e); }
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal, Name = "Suzul warm up" }.Start();
        }

        /// <summary>A routine of the user with this name; null when there is none.</summary>
        IntentResult Named(List<Word> all, IntentContext context, bool guess) { return helpers == null ? null : helpers.Routines.Run(all, this, context, guess); }

        /// <summary>Do these words mean something already? A routine must not take such a name.</summary>
        internal bool IsCommand(string words, IntentContext context)
        {
            var c = new IntentContext { Apps = context.Apps, WindowNames = context.WindowNames, Elements = delegate { return new List<UiElement>(); }, Now = context.Now }; if (new Intents().Resolve(words, c).IsLocal || Transcript.IsStop(words) || Dictation.IsStart(words)) return true; c.Source = InputSource.Voice; return new Intents().Resolve(words, c).IsLocal;
        }
        /// <summary>"... ve ondan önceki kopyaladığımı yapıştır" as a part of a longer command.</summary>
        internal string Earlier(List<Word> words) { if (helpers == null) return null; var l = Polite.Strip(words); return (helpers.Saved == null ? null : helpers.Saved.Step(l)) ?? (helpers.Copies == null ? null : CopyHistory.Step(l)); }
        internal string Reminder(List<Word> words, string source, IntentContext context) { return helpers == null ? null : helpers.Timers.Step(words, source, context) ?? helpers.Timers.LaterStep(words, source, context); }
        /// <summary>For speech recognition.</summary>
        public List<string> RoutineNames() { return helpers == null ? new List<string>() : helpers.Routines.All().ConvertAll(delegate(Routine r) { return r.Name; }); }
        /// <summary>The assistant tells what it runs, so that "tekrar" and "tersini yap" know.</summary>
        public void Starting(string plan, bool here, LessonRun lesson = null) { if (helpers == null) return; helpers.Follow.Starting(plan, here && lesson == null); if (helpers.Learner != null) helpers.Learner.Starting(plan, lesson); }      // a learned job is more than its plan: only the learner can do it once more
        public void Ended(bool good) { if (helpers == null) return; helpers.Follow.Ended(good); if (helpers.Learner != null) helpers.Learner.Ended(good); }

        static IntentResult Answer(Part p, IntentContext c, string heard)
        {
            if (p.Plan.StartsWith("?")) return Instant.Ask(p.Plan, p.Complete, heard) ?? new IntentResult { Reply = Clock(p.Plan, c.Now), Complete = p.Complete, Heard = heard };
            return new IntentResult { Plan = p.Plan, Complete = p.Complete, Heard = heard };
        }

        static string Clock(string what, DateTime now)
        {
            var c = Settings.Culture; string date = Settings.FullDate;
            if (what == "?time") return Settings.L("Saat ", "It is ") + Settings.Clock(now);
            if (what == "?tomorrow") return Settings.L("Yarın ", "Tomorrow is ") + now.Date.AddDays(1).ToString(date, c);
            if (what == "?year") return now.Year.ToString(CultureInfo.InvariantCulture);
            return Settings.L("Bugün ", "Today is ") + now.ToString(date, c);
        }

        internal Name NameOf(string text)
        {
            text = text ?? "";
            lock (gate)
            {
                Name n; if (names.TryGetValue(text, out n)) return n;
                if (names.Count > 4000) names.Clear();
                n = new Name(text); names[text] = n; return n;
            }
        }
    }

    internal sealed class Name
    {
        public readonly string Text, Norm, Compact; public readonly bool Dangerous;
        public Name(string t) { Text = t; Norm = TextTools.Norm(t); Compact = TextTools.Compact(t); Dangerous = Phrases.IsDangerous(Norm); }
    }

    /// <summary>What one command became. Text is the corrected wording when something was guessed.</summary>
    internal sealed class Part { public string Plan, Text; public bool Complete, Guessed; }

    /// <summary>One spoken or typed word, or one quoted text. Start and End are places in the original sentence, so typed text keeps its capitals.</summary>
    internal sealed class Word
    {
        public string Norm = "", Plain = "", Stem = "", Ending = "";     // "chrome'u": Norm as is, Plain "chromeu", Stem "chrome", Ending "u"
        public int Start, End, TextEnd;                                  // TextEnd: without the punctuation behind it
        public bool Quoted, Break, Colon;                                // Break: a comma or full stop follows

        const string Open = "\"“”«„", Close = "\"”“»";
        static readonly char[] tail = { '.', ',', '!', '?', ';', ':', '…', ')', ']' };

        public static Word As(Word w, string norm) { return new Word { Norm = norm, Plain = norm, Stem = norm, Start = w.Start, End = w.End, TextEnd = w.TextEnd, Break = w.Break, Colon = w.Colon }; }

        /// <summary>null when a quotation mark is never closed.</summary>
        public static List<Word> Read(string s)
        {
            var r = new List<Word>(); int i = 0;
            while (i < s.Length)
            {
                if (char.IsWhiteSpace(s[i])) { i++; continue; }
                int start = i, end; bool single = (s[i] == '\'' || s[i] == '‘') && i + 1 < s.Length && !char.IsWhiteSpace(s[i + 1]);
                if (Open.IndexOf(s[i]) >= 0 || (single && (end = CloseSingle(s, i + 1)) > 0))
                {
                    end = single ? CloseSingle(s, i + 1) : s.IndexOfAny(Close.ToCharArray(), i + 1); if (end < 0) return null; if (end == start + 1) return null;
                    var q = new Word { Quoted = true, Start = start + 1, End = end, TextEnd = end, Norm = TextTools.Norm(s.Substring(start + 1, end - start - 1)) }; q.Plain = q.Stem = q.Norm; i = end + 1;
                    int j = i; while (j < s.Length && !char.IsWhiteSpace(s[j])) j++;                        // "Kaydet"e, "a, b",
                    string rest = TextTools.Norm(s.Substring(i, j - i)).Trim(tail).Trim('\''); if (rest != "" && !Phrases.IsCase(rest) && !Phrases.IsPlace(rest)) return null;
                    q.Ending = rest; q.Break = j > i && ",;.!?".IndexOf(s[j - 1]) >= 0; i = j; r.Add(q); continue;
                }
                while (i < s.Length && !char.IsWhiteSpace(s[i])) { if (Open.IndexOf(s[i]) >= 0) return null; i++; }
                string raw = s.Substring(start, i - start); int cut = raw.Length; while (cut > 0 && Array.IndexOf(tail, raw[cut - 1]) >= 0) cut--;
                string norm = TextTools.Norm(raw.Substring(0, cut)).TrimStart('(', '['); if (norm == "") norm = raw.Substring(0, cut);
                if (cut == 0) { if (r.Count > 0) { Mark(r[r.Count - 1], raw); if (raw == ")" || raw == "]") r.Add(new Word { Norm = raw, Plain = raw, Stem = raw, Start = start, End = i, TextEnd = i }); } else return null; continue; }
                var w = new Word { Norm = norm, Start = start, End = i, TextEnd = start + cut }; Mark(w, raw.Substring(cut));
                int a = norm.LastIndexOf('\''); w.Plain = norm.Replace("'", ""); w.Stem = a > 0 ? norm.Substring(0, a).Replace("'", "") : w.Plain; w.Ending = a > 0 ? norm.Substring(a + 1) : "";
                if (w.Plain == "") w.Plain = w.Norm; if (w.Stem == "") w.Stem = w.Plain; r.Add(w);
            }
            return r;
        }
        static void Mark(Word w, string signs) { foreach (char c in signs) { if (c == ':') w.Colon = true; else if (c != ')' && c != ']') w.Break = true; } }
        static int CloseSingle(string s, int from)
        {
            for (int i = from; i < s.Length; i++) if ((s[i] == '\'' || s[i] == '’') && (i + 1 == s.Length || char.IsWhiteSpace(s[i + 1]) || ",.;:!?".IndexOf(s[i + 1]) >= 0) && i > from) return i;
            return -1;
        }
    }

    /// <summary>The work for one sentence.</summary>
    internal sealed partial class Run
    {
        readonly Intents owner; readonly IntentContext context; readonly string source;
        List<Name> apps, windows; List<UiElement> elements;
        bool guess, stale;                       // guess: repair speech slips. stale: an earlier step changes the window, so what is visible now proves little
        bool guessed; string before = "";        // before: plan of the previous step
        const double Alike = 0.8, Clearly = 0.08;        // least likeness for a repair, and the lead over the next best name
        const int MaxParts = 8;

        public Run(Intents o, IntentContext c, string s) { owner = o; context = c; source = s; }

        // ---- words ---------------------------------------------------------------------------------------------------
        public string Raw(List<Word> l) { return l.Count == 0 ? "" : source.Substring(l[0].Start, l[l.Count - 1].End - l[0].Start); }
        /// <summary>The sentence with "çarpar mısın" as "çarp".</summary>
        public string SumText(List<Word> l) { var last = l[l.Count - 1]; return Phrases.TurkishVerbs.Contains(last.Plain) ? source.Substring(l[0].Start, last.Start - l[0].Start) + last.Plain : Raw(l); }
        public bool HasQuotes(List<Word> l) { foreach (var w in l) if (w.Quoted) return true; return false; }
        static string Join(List<Word> l) { var b = new StringBuilder(); foreach (var w in l) { if (b.Length > 0) b.Append(' '); b.Append(w.Plain); } return b.ToString(); }
        static string Tight(List<Word> l) { return TextTools.Compact(Join(l)); }
        static List<Word> Cut(List<Word> l, int from, int count) { return l.GetRange(from, count); }
        static List<Word> Front(List<Word> l, int drop) { return l.GetRange(0, l.Count - drop); }
        static string At(List<Word> l, int i) { if (i < 0) i += l.Count; return i >= 0 && i < l.Count && !l[i].Quoted ? l[i].Plain : ""; }
        static bool Has(List<Word> l, int at, string[] w) { if (at < 0 || at + w.Length > l.Count) return false; for (int i = 0; i < w.Length; i++) if (l[at + i].Quoted || l[at + i].Norm != w[i]) return false; return true; }
        static bool Is(string w, string list, char between) { return w.Length > 0 && (between + list + between).IndexOf(between + w + between, StringComparison.Ordinal) >= 0; }
        static bool Is(string w, string list) { return w.Length > 0 && (" " + list + " ").IndexOf(" " + w + " ", StringComparison.Ordinal) >= 0; }

        /// <summary>Without politeness, and with the verb at the end (or the start) in its plain form.</summary>
        public List<Word> Clean(List<Word> words)
        {
            var l = new List<Word>(words); bool again = true; int front = 0;
            while (again && l.Count > 1)
            {
                again = false;
                foreach (var g in Phrases.LeadGroups) if (l.Count > g.Length && Has(l, 0, g)) { l.RemoveRange(0, g.Length); front += g.Length; again = true; break; }
                foreach (var g in Phrases.TrailGroups) if (l.Count > g.Length && Has(l, l.Count - g.Length, g)) { l.RemoveRange(l.Count - g.Length, g.Length); again = true; break; }
                if (l.Count > 1 && !l[0].Quoted && (Phrases.Lead.Contains(l[0].Plain) || Phrases.LeadFiller.Contains(l[0].Plain))) { l.RemoveAt(0); front++; again = true; }
                if (l.Count > 1 && !l[l.Count - 1].Quoted && (Phrases.Trail.Contains(l[l.Count - 1].Plain) || Phrases.TrailFiller.Contains(l[l.Count - 1].Plain))) { l.RemoveAt(l.Count - 1); again = true; }
            }
            bool given = Is(At(l, 0), "type write") || (l.Count > 1 && (Is(At(l, 0), "sunu buraya") && At(l, 1) == "yaz" || At(l, 0) == "yaz" && l[0].Colon));
            if (!given) l = PlainVerb(l);                                                                 // else the last word is text: "yaz: süt alır mısın"
            return l.Count == words.Count ? l : KeepText(words, front, l);
        }

        static List<Word> PlainVerb(List<Word> l)
        {
            int n = l.Count; if (n == 0) return l; string v; var last = l[n - 1]; if (last.Quoted) return l;
            if (n > 2 && Is(last.Plain, "biraz azicik birazcik") && Phrases.Imperative.TryGetValue(At(l, n - 2), out v) && Is(v, "ac kis in cik kaydir artir arttir azalt yukselt dusur")) { l[n - 1] = Word.As(l[n - 2], v); l[n - 2] = last; return l; }      // "aşağı in biraz"
            if (n > 2 && Is(At(l, n - 2), "bi lutfen hemen simdi artik") && Phrases.Imperative.TryGetValue(last.Plain, out v) && !Is(v, "yaz ara")) { l.RemoveAt(n - 2); n--; }                                                                                     // "sesi bi kıs"
            if (n > 1 && !l[n - 2].Quoted)
            {
                if (Phrases.QuestionTail.Contains(last.Plain) && Phrases.Asked.TryGetValue(l[n - 2].Plain, out v)) { l.RemoveAt(n - 1); l[n - 2] = Word.As(l[n - 2], v); return l; }
                if (Is(last.Plain, "istiyorum isterim istiyom") && Phrases.Wished.TryGetValue(l[n - 2].Plain, out v)) { l.RemoveAt(n - 1); l[n - 2] = Word.As(l[n - 2], v); return l; }
            }
            foreach (var q in Phrases.QuestionTail) if (last.Plain.EndsWith(q, StringComparison.Ordinal) && Phrases.Asked.TryGetValue(last.Plain.Substring(0, last.Plain.Length - q.Length), out v)) { l[n - 1] = Word.As(last, v); return l; }
            if (Phrases.Imperative.TryGetValue(last.Plain, out v) && v != last.Plain) l[n - 1] = Word.As(last, v);
            return l;
        }

        /// <summary>Politeness stays when it is what the user dictates or looks for: "yaz: çok teşekkürler", "hey jude ara". An empty list: not certain, Claude decides.</summary>
        List<Word> KeepText(List<Word> all, int front, List<Word> l)
        {
            var none = new List<Word>(); string first = At(l, 0), last = At(l, -1); int end = front + l.Count; bool marked = l.Count > 1 && Is(first, "sunu buraya") && At(l, 1) == "yaz";
            if (l.Count == 1 && last == "yaz" && front == 1 && end == all.Count) { if (!all[0].Break && Phrases.OwnText.Contains(all[0].Plain)) l.Insert(0, all[0]); return l; }          // "tamam yaz"
            if (Is(first, "type write") || first == "yaz" && (l[0].Colon || !Phrases.TurkishVerbs.Contains(last)) || marked)                                                     // the text is behind the verb
            {
                if (end == all.Count) return l; bool own = true; for (int i = front + (marked ? 2 : 1); i < all.Count; i++) own &= !all[i].Quoted && Phrases.OwnText.Contains(all[i].Plain);
                if (!l[marked ? 1 : 0].Colon && !own) return HasQuotes(l) ? l : none;
                l.AddRange(all.GetRange(end, all.Count - end)); return l;
            }
            if (Is(first, "search google") && end < all.Count && all[all.Count - 1].Plain == "now") { l.AddRange(all.GetRange(end, all.Count - end)); return l; }
            if (front == 0 || l.Count == 1 || !Is(last, "yaz ara arat") || HasQuotes(l)) return l;
            if (last == "yaz")
            {
                if (Is(first, "buraya suraya sunu ekrana")) return l; for (int i = 1; i < l.Count - 2; i++) if (Is(At(l, i), Boxes)) return l;                   // what comes before the place is no text
                for (int i = front - 1; i >= 0 && !all[i].Break; i--) if (!Phrases.NeverText.Contains(all[i].Plain) && !(Is(all[i].Plain, "bir bi") && all[i + 1].Plain == "zahmet")) return none;
                return l;
            }
            var o = Front(l, 1); if (Engine(ref o) != null && !ReferenceEquals(o[0], l[0])) return l;           // "hey, google'da ... ara"
            int from = front; while (from > 0 && !all[from - 1].Break && (Phrases.LeadFiller.Contains(all[from - 1].Plain) && all[from - 1].Plain.Length > 2 || all[from - 1].Plain == "hey")) from--;
            l.InsertRange(0, all.GetRange(from, front - from)); return l;
        }

        /// <summary>Parts of a compound sentence, or null when it is only one command or the words are not finished.</summary>
        public List<List<Word>> Split(List<Word> all)
        {
            var parts = new List<List<Word>>(); var now = new List<Word>();
            for (int i = 0; i < all.Count; i++)
            {
                var w = all[i]; string v;
                if (!w.Quoted && Phrases.Joiners.Contains(w.Plain) && !(w.Plain == "sonra" && i > 0 && Is(all[i - 1].Plain, "saniye sn dakika dk saat gun hafta")))       // "yarım saat sonra"
                {
                    while (now.Count > 1 && !now[now.Count - 1].Quoted && Is(now[now.Count - 1].Plain, "ondan daha bunun hemen")) now.RemoveAt(now.Count - 1);
                    if (now.Count == 0 && parts.Count == 0) return null; if (now.Count > 0) { parts.Add(now); now = new List<Word>(); }
                    while (i + 1 < all.Count && !all[i + 1].Quoted && (Phrases.Joiners.Contains(all[i + 1].Plain) || Is(all[i + 1].Plain, "de da"))) i++;
                    if (i + 1 >= all.Count) return new List<List<Word>>(2) { now, now };                    // ends with "and": more is coming, nothing may run
                    continue;
                }
                if (!w.Quoted && now.Count > 0 && Phrases.Joining.TryGetValue(w.Plain, out v) && i + 1 < all.Count) { now.Add(Word.As(w, v)); parts.Add(now); now = new List<Word>(); continue; }
                now.Add(w); if ((w.Break || !w.Quoted && now.Count > 1 && w.Plain == "ac" && i + 2 < all.Count && Is(At(all, i + 1), "sola saga ekranin diger obur hep")) && i + 1 < all.Count) { parts.Add(now); now = new List<Word>(); }
            }
            if (now.Count > 0) parts.Add(now);
            return parts;
        }

        public IntentResult Compound(List<List<Word>> parts)
        {
            if (parts.Count > MaxParts) return null; var plan = new StringBuilder(); var heard = new StringBuilder(); bool fixedAny = false, complete = false, english = false;
            for (int at = 0; at < parts.Count; at++)
            {
                var p = parts[at]; if (p.Count == 0) return null; var c = Clean(p); var r = Clause(c, false); if (r == null && context.Source == InputSource.Voice) r = Clause(c, true);
                if (r == null) for (int to = at + 2; to <= parts.Count && r == null; to++) { var all = OpenSeveral(parts.GetRange(at, to - at)); if (all == null) continue; r = Do(all.Plan, all.Complete); r.Text = source.Substring(c[0].Start, parts[to - 1][parts[to - 1].Count - 1].TextEnd - c[0].Start); r.Guessed = false; at = to - 1; }        // "Word ve Spotify'ı aç, sesi kıs"
                if (r == null && english && !HasQuotes(c)) { guess = false; r = OpenThis(Rest(c, 0), false, false); }                                                              // "open Chrome and Spotify, then ..."
                if (r == null) { string timer = owner.Reminder(p, source, context) ?? owner.Earlier(p); if (timer != null) r = Do(timer, true); }
                if (r == null || r.Plan.StartsWith("?")) return null;
                if (before.StartsWith("open: https:", StringComparison.Ordinal) && Is(r.Plan, "key: playpause|key: play|key: pause", '|')) return null;        // the page is still loading and has nothing to play yet
                if (before == "key: printscreen" && !r.Plan.StartsWith("open:", StringComparison.Ordinal)) return null;                         // the snipping screen lies over the window
                if (Continues(before, r.Plan)) plan.Length = Math.Max(0, plan.Length - before.Length - 1);
                if (plan.Length > 0) plan.Append('\n'); if (heard.Length > 0) { heard.Append(Settings.L(" ve ", " and ")); }
                plan.Append(r.Plan); heard.Append(r.Guessed ? r.Text : source.Substring(c[0].Start, c[c.Count - 1].TextEnd - c[0].Start)); fixedAny |= r.Guessed; complete = r.Complete; before = r.Plan; english = r.Plan.StartsWith("open:", StringComparison.Ordinal) && (english || Is(At(c, 0), "open launch start"));
                if (r.Plan.StartsWith("open:") || r.Plan.StartsWith("target:") || r.Plan.StartsWith("close:") || r.Plan.StartsWith("click:") || r.Plan.StartsWith("key: ctrl+t")) stale = true;
            }
            return new IntentResult { Plan = plan.ToString(), Complete = complete, Heard = fixedAny ? heard.ToString() : null };
        }

        /// <summary>"YouTube'u aç ve X ara": the result page is that site already, a second tab would be left over.</summary>
        static bool Continues(string site, string next) { return (site == "open: https://www.youtube.com" || site == "open: https://www.google.com") && (next.StartsWith(site + "/results?", StringComparison.Ordinal) || next.StartsWith(site + "/search?", StringComparison.Ordinal)); }

        // ---- one command ---------------------------------------------------------------------------------------------
        public Part Clause(List<Word> l, bool mayGuess)
        {
            if (l.Count == 0) return null; guess = mayGuess; guessed = false;
            if (mayGuess) { if (HasQuotes(l)) return null; var p = NearProgram(l) ?? NearPhrase(l); if (p != null) return p; l = Repair(l); if (l == null) return null; }
            var r = Rules(l);
            if (r == null && l.Count > 1 && !l[0].Quoted && Phrases.TurkishVerbs.Contains(l[0].Plain) && !Phrases.TurkishVerbs.Contains(At(l, -1)))
            {
                var turned = Cut(l, 1, l.Count - 1); turned.Add(l[0]); r = Rules(turned); if (r != null) r.Complete = false;       // "kapat sesi": the sentence may go on
            }
            if (r != null && guessed) { if (r.Plan == "key: ctrl+w" || r.Plan == "key: alt+f4" || r.Plan == "key: ctrl+x") return null; r.Guessed = true; if (r.Text == null) r.Text = Join(l); }
            return r;
        }

        static Part Do(string plan, bool complete) { return new Part { Plan = plan, Complete = complete }; }

        Part Rules(List<Word> l)
        {
            bool quotes = HasQuotes(l); Part r; if ((r = Badge(l) ?? Program(l) ?? Layouts(l) ?? Quick(l)) != null) return r;
            if (!quotes) { var f = Phrases.Find(Tight(l)); if (f != null) return new Part { Plan = f.Plan, Complete = f.Complete, Text = f.Text }; if ((r = Keys(l)) != null || (r = Level(l)) != null || (r = Amount(l)) != null) return r; }
            if (l.Count > 1 && At(l, 0) == "yaz" && l[0].Colon) { l = new List<Word>(l); var w = l[0]; l.RemoveAt(0); l.Add(w); return Write(l); }                    // everything behind the colon is text, verbs too
            string v = At(l, -1), first = At(l, 0);
            if (first == "su" && l.Count > 2 && !quotes) { var o = Cut(l, 1, l.Count - 1); var f = Phrases.Find(Tight(o)); return f != null ? new Part { Plan = f.Plan, Complete = f.Complete, Text = f.Text } : v == "ac" ? OpenThis(Front(o, 1), true, true) : null; }          // "şu müziği durdur"
            if (l.Count > 2 && Is(first, "sunu buraya") && At(l, 1) == "yaz" && v != "yaz") { l = new List<Word>(l); var w = l[1]; l.RemoveAt(1); l.Add(w); v = "yaz"; }              // "şunu yaz: ..."
            switch (v)
            {
                case "yaz": return Write(l);
                case "ara": case "arat": return Search(l);
                case "ac": case "baslat": case "calistir": return OpenTurkish(l);
                case "kapat": return Close(Front(l, 1), true);
                case "bas": case "tikla": case "dokun": return ClickTurkish(l);
                case "kucult": return Window(DropTail(Front(l, 1), "simge durumuna"), "minimize", true);
                case "buyut": return Window(Front(l, 1), "maximize", true);
                case "gec": case "don": return Switch(Front(l, 1), true);
                case "cik": return Leave(Front(l, 1));
                case "git": case "gir": return Go(Front(l, 1), true);
                case "goster": return SearchPlace(l) ?? Point(Front(l, 1));
                case "nerede": case "nerde": return Point(Front(l, 1));
                case "bul": return Search(l);
            }
            if (Has(l, l.Count - 2, new[] { "one", "getir" }) || Has(l, l.Count - 2, new[] { "one", "al" })) return Switch(Front(l, 2), true);
            if (Has(l, l.Count - 3, new[] { "tam", "ekran", "yap" })) return Window(Front(l, 3), "maximize", true);
            if ((r = Weather(l)) != null) return r;
            switch (first)
            {
                case "open": case "launch": case "start": case "run": if (first != "open" && Is(At(l, -1), "code script program file project test tests build")) return null; return OpenEnglish(Rest(l, At(l, 1) == "up" ? 2 : 1));
                case "close": case "quit": case "exit": return Close(Rest(l, 1), false);
                case "minimize": return Window(Rest(l, 1), "minimize", false);
                case "maximize": return Window(Rest(l, 1), "maximize", false);
                case "restore": return Window(Rest(l, 1), "restore", false);
                case "switch": return At(l, 1) == "to" ? Switch(Rest(l, 2), false) : null;
                case "go": return At(l, 1) == "to" ? Go(Rest(l, 2), false) : null;
                case "visit": return Go(Rest(l, 1), false);
                case "click": case "press": case "tap": case "double": case "right": return ClickEnglish(l);
                case "type": case "write": return WriteEnglish(l);
                case "search": case "google": case "look": return SearchEnglish(l);
                case "find": return l.Count > 3 && Is(At(l, -2), "on in") && Is(At(l, -1), SearchNames) || Has(l, l.Count - 3, new[] { "on", "the", "web" }) || Has(l, l.Count - 3, new[] { "on", "the", "internet" }) ? SearchEnglish(Cut(l, 0, l.Count)) : null;          // "find cat videos on YouTube"
                case "where": return At(l, 1) == "is" ? Point(Rest(l, 2)) : null;
                case "wheres": return Point(Rest(l, 1));
                case "show": return Point(Rest(l, At(l, 1) == "me" ? 2 : 1));
            }
            return null;
        }

        /// <summary>English object: the words after the verb, without "the".</summary>
        static List<Word> Rest(List<Word> l, int from) { if (Is(At(l, from), "the my")) from++; return from >= l.Count ? new List<Word>() : Cut(l, from, l.Count - from); }
        static List<Word> DropTail(List<Word> l, string words) { var w = words.Split(' '); return l.Count > w.Length && Has(l, l.Count - w.Length, w) ? Front(l, w.Length) : l; }
        static List<Word> DropTailWord(List<Word> l, string any) { return l.Count > 1 && Is(At(l, -1), any) ? Front(l, 1) : l; }

        // ---- keys and amounts ----------------------------------------------------------------------------------------
        static readonly Dictionary<string, string> keyNames = new Dictionary<string, string> { { "enter", "enter" }, { "esc", "esc" }, { "escape", "esc" }, { "tab", "tab" }, { "space", "space" }, { "bosluk", "space" }, { "bosluga", "space" }, { "backspace", "backspace" }, { "delete", "delete" }, { "del", "delete" }, { "home", "home" }, { "end", "end" }, { "pageup", "pageup" }, { "pagedown", "pagedown" }, { "page up", "pageup" }, { "page down", "pagedown" }, { "asagi ok", "down" }, { "yukari ok", "up" }, { "sag ok", "right" }, { "sol ok", "left" }, { "asagi yon", "down" }, { "yukari yon", "up" }, { "sag yon", "right" }, { "sol yon", "left" }, { "down arrow", "down" }, { "up arrow", "up" }, { "right arrow", "right" }, { "left arrow", "left" }, { "arrow down", "down" }, { "arrow up", "up" }, { "arrow right", "right" }, { "arrow left", "left" } };
        static readonly Dictionary<string, string> modifiers = new Dictionary<string, string> { { "ctrl", "ctrl" }, { "control", "ctrl" }, { "kontrol", "ctrl" }, { "shift", "shift" }, { "sift", "shift" }, { "alt", "alt" } };

        Part Keys(List<Word> l)
        {
            int from = 0, to = l.Count; bool press = false, called = false, english = false;
            if (Is(At(l, 0), "press hit") && l.Count > 1) { from = 1; press = english = true; if (At(l, 1) == "the") from = 2; } else if (At(l, -1) == "bas" || At(l, -1) == "yap") { to--; press = At(l, -1) == "bas"; }
            if (to - from < 1 || to - from > 8) return null;
            if (At(l, to - 1) == "twice" && to - from > 1) { l = new List<Word>(l); l[to - 1] = Word.As(l[to - 1], "2"); l.Insert(to, Word.As(l[to - 1], "times")); to++; }
            int times = 1, count;                                                                       // "3 kez", "3 times"
            for (int i = from; i + 1 < to; i++) if (Is(At(l, i + 1), "kez kere defa times") && Count(l[i], out count)) { if (count > 20) return null; times = count; l = new List<Word>(l); l.RemoveRange(i, 2); to -= 2; break; }
            if (to - from >= 1 && Is(At(l, to - 1), "tusuna tuslarina tusu tuslari kisayolu kisayoluna key keys")) { to--; called = true; }
            var mods = new List<string>(); string key = null; bool plus = false; var name = new StringBuilder();
            for (int i = from; i < to; i++)
            {
                if (l[i].Quoted || key != null) return null; string whole = l[i].Norm; if (whole == "+" || whole == "arti") { plus = true; continue; }
                var bits = whole.Split('+'); if (bits.Length > 1) plus = true;
                for (int b = 0; b < bits.Length; b++)
                {
                    string m; if (bits[b] == "") continue; if (name.Length == 0 && modifiers.TryGetValue(bits[b], out m)) { if (mods.Contains(m)) return null; mods.Add(m); continue; }
                    if (name.Length > 0) name.Append(' '); name.Append(bits[b]);
                }
            }
            if (name.Length == 0) return null; string said = name.ToString(); key = KeyName(said, mods.Count > 0);
            if (key == null) return null; bool letter = key.Length == 1;
            if (mods.Count == 0 && (letter || !(press || called || said == key && key[0] == 'f' && char.IsDigit(key[key.Length - 1])))) return null;      // "5'e bas" is a button
            if (mods.Count == 1 && mods[0] == "shift" && letter) return null; if (!press && !called && !plus && mods.Count > 0 && english) return null;
            if (key == "delete" && mods.Count > 1) return null;
            string plan = "key: " + (mods.Count > 0 ? string.Join("+", mods.ToArray()) + "+" : "") + key;
            if (times > 1) { if (mods.Count > 0 && (key == "w" || key == "q" || key == "f4") || key == "delete" || key == "enter") return null; plan += " x" + times; }
            return Do(plan, !english && !letter);
        }
        static string KeyName(string said, bool modified)
        {
            string k; int a = said.IndexOf('\''); if (a > 0) { if (!Phrases.IsCase(said.Substring(a + 1))) return null; said = said.Substring(0, a); }
            if (keyNames.TryGetValue(said, out k)) return k; foreach (var n in keyNames) if (n.Key.Length > 2 && Phrases.Names(said, n.Key)) return n.Value;
            string f = said; for (int i = 0; i < 2; i++) { int d; if (f.Length > 1 && f[0] == 'f' && int.TryParse(f.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out d) && d >= 1 && d <= 12) return "f" + d; int s = f.IndexOf(' '); if (s < 0 || !Phrases.IsCase(f.Substring(s + 1))) break; f = f.Substring(0, s); }
            if (!modified) return said.Length == 1 && char.IsLetterOrDigit(said[0]) ? said : null;
            if (said.Length == 1 && said[0] < 128 && char.IsLetterOrDigit(said[0])) return said;
            return said.Length > 2 && said[1] == ' ' && Phrases.IsCase(said.Substring(2)) && said[0] < 128 && char.IsLetterOrDigit(said[0]) ? said.Substring(0, 1) : null;                  // "ctrl s ye"
        }

        static readonly Dictionary<string, int> small = new Dictionary<string, int> { { "bir", 1 }, { "iki", 2 }, { "uc", 3 }, { "dort", 4 }, { "bes", 5 }, { "alti", 6 }, { "yedi", 7 }, { "sekiz", 8 }, { "dokuz", 9 }, { "on", 10 }, { "yirmi", 20 }, { "otuz", 30 }, { "kirk", 40 }, { "elli", 50 }, { "altmis", 60 }, { "yetmis", 70 }, { "seksen", 80 }, { "doksan", 90 }, { "yuz", 100 }, { "one", 1 }, { "two", 2 }, { "three", 3 }, { "four", 4 }, { "five", 5 }, { "six", 6 }, { "seven", 7 }, { "eight", 8 }, { "nine", 9 }, { "ten", 10 }, { "eleven", 11 }, { "twelve", 12 }, { "fifteen", 15 }, { "twenty", 20 }, { "thirty", 30 }, { "forty", 40 }, { "fifty", 50 }, { "sixty", 60 }, { "seventy", 70 }, { "eighty", 80 }, { "ninety", 90 }, { "hundred", 100 } };
        static bool Count(Word w, out int n) { n = 0; if (w.Quoted || w.Break) return false; if (small.TryGetValue(w.Norm, out n)) return true; return w.Norm.Length <= 3 && int.TryParse(w.Norm, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n >= 1 && n <= 100; }

        /// <summary>"sesi yüzde 50 yap", "sesi 20'ye düşür", "set the volume to 40".</summary>
        static Part Level(List<Word> l)
        {
            int i = 0, n = l.Count, to = -1; bool sure = false; if (n < 2 || n > 7) return null; var w = l;
            if (Is(At(l, 0), "ses") && Is(At(l, 1), "seviyesini duzeyini")) { l = Cut(l, 1, n - 1); l[0] = Word.As(l[0], "sesi"); w = l; n--; }
            if (Is(At(l, 0), "sesi sesini ses"))
            {
                if (n < 3 || !Is(At(l, -1), "yap getir ayarla cikar cikart dusur indir ac kis artir arttir yukselt azalt alcalt")) return null; i = 1;
                if (At(l, i) == "yuzde") { sure = true; i++; } if (i >= n - 1 || w[i].Quoted) return null; string said = w[i].Norm; if (said.StartsWith("%")) { sure = true; said = said.Substring(1); } else if (said.EndsWith("%")) { sure = true; said = said.TrimEnd('%'); } if (said == "") return null;
                bool dative = false; int cut = said.Length; while (cut > 0 && char.IsDigit(said[0]) && !char.IsDigit(said[cut - 1])) cut--;
                if (char.IsDigit(said[0]) && cut < said.Length) { string end = said.Substring(cut).TrimStart('\''); if (!Is(end, "e a ye ya")) return null; dative = true; said = said.Substring(0, cut); }
                else if (!char.IsDigit(said[0]) && !small.ContainsKey(said) && said != "sifir") { foreach (var end in new[] { "ye", "ya", "e", "a" }) if (said.EndsWith(end, StringComparison.Ordinal) && (small.ContainsKey(said.Substring(0, said.Length - end.Length)) || said == "sifir" + end)) { said = said.Substring(0, said.Length - end.Length); dative = true; break; } if (!dative) return null; }
                if (!Points(said, out to)) return null; i++; if (i < n - 1 && !dative && Is(At(l, i), "e a ye ya")) { dative = true; i++; } if (i != n - 1) return null;
                string v = At(l, -1); if (!dative && !Is(v, "yap getir ayarla") && !(v == "ac" && (sure || to >= 10))) return null;           // "sesi 10 artır" is a change, see Amount
            }
            else
            {
                if (Is(At(l, 0), "set turn put make change lower raise increase decrease reduce")) { sure = true; i++; } if (Is(At(l, i), "the my")) i++; if (!Is(At(l, i), "volume sound music") && !(At(l, i) == "it" && At(l, 0) == "turn" && Is(At(l, i + 1), "up down"))) return null; i++; if (Is(At(l, i), "up down") && At(l, i + 1) == "to") i++;
                if (Is(At(l, i), "to at")) i++; else if (sure && !Is(At(l, 0), "set make")) return null; if (i >= n || w[i].Quoted || w[i].Norm == "on" || !Points(w[i].Norm.TrimEnd('%'), out to)) return null; i++; if (At(l, i) == "percent") i++; if (i != n) return null;
            }
            return Do("key: volume " + to.ToString(CultureInfo.InvariantCulture), true);
        }
        static bool Points(string s, out int n) { if (s == "sifir" || s == "zero") { n = 0; return true; } if (small.TryGetValue(s, out n)) return true; return s.Length > 0 && s.Length <= 3 && int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n <= 100; }

        /// <summary>A fixed command with a number in it: "sesi 10 artır", "5 kez geri al", "aşağı 3 kaydır".</summary>
        Part Amount(List<Word> l)
        {
            if (l.Count == 2 && At(l, 1) == "twice") l = new List<Word> { l[0], Word.As(l[1], "2"), Word.As(l[1], "times") };
            if (l.Count < 3) return null; int at = -1, n = 0; for (int i = 0; i < l.Count; i++) { int c; if (Count(l[i], out c)) { if (at >= 0) return null; at = i; n = c; } }
            if (at < 0) return null; var rest = new List<Word>(l); rest.RemoveAt(at); string unit = "";
            if (at < rest.Count && Is(At(rest, at), "kez kere defa times birim satir adim percent line lines")) { unit = rest[at].Plain; rest.RemoveAt(at); }
            if (at > 0 && Is(At(rest, at - 1), "yuzde by")) { if (rest[at - 1].Plain == "yuzde") unit = "yuzde"; rest.RemoveAt(at - 1); }
            if (at > 0 && Is(At(rest, at - 1), "by")) rest.RemoveAt(at - 1);
            var f = Phrases.Find(Tight(rest)); if (f == null || f.Plan.StartsWith("?")) return null; bool times = Is(unit, "kez kere defa times");
            if (f.Plan == "key: volumeup x5" || f.Plan == "key: volumedown x5" || f.Plan == Phrases.SoundOn) { int presses = times ? n * 5 : Math.Max(1, (n + 1) / 2); return Do((f.Plan == "key: volumedown x5" ? "key: volumedown x" : "key: volumeup x") + Math.Min(50, presses), true); }     // one press is two points
            if ((f.Plan == "scroll: down 5" || f.Plan == "scroll: up 5") && !Is(unit, "yuzde percent birim")) return Do(f.Plan.Substring(0, f.Plan.Length - 1) + Math.Min(30, unit == "satir" || unit == "line" || unit == "lines" ? Math.Max(1, (n + 2) / 3) : times ? n * 3 : n), true);
            if (times && n <= 20 && f.Plan.StartsWith("key: ") && !f.Risky && f.Plan.IndexOf(" x", StringComparison.Ordinal) < 0 && f.Plan.IndexOf('\n') < 0 && !Is(f.Plan.Substring(5), "playpause pause play mute unmute volume 0 volume 100 enter printscreen f11 ctrl+a ctrl+c ctrl+s ctrl+p ctrl+f")) return Do(f.Plan + " x" + n, true);
            return null;
        }

        // ---- programs, sites and settings ------------------------------------------------------------------------------
        List<Name> Apps { get { if (apps == null) { apps = new List<Name>(); foreach (var a in context.Apps ?? new List<AppEntry>()) if (a != null && !string.IsNullOrEmpty(a.Name)) apps.Add(owner.NameOf(a.Name)); } return apps; } }
        List<Name> Windows { get { if (windows == null) { windows = new List<Name>(); foreach (var w in context.WindowNames() ?? new List<string>()) if (!string.IsNullOrEmpty(w)) windows.Add(owner.NameOf(w)); } return windows; } }

        /// <summary>The ways the object may have been meant: whole, and without the ending behind an apostrophe.</summary>
        static List<string> Said(List<Word> l)
        {
            var r = new List<string> { Join(l) }; var last = l[l.Count - 1];
            if (last.Ending != "" && Phrases.IsCase(last.Ending) && last.Stem != "") { string s = l.Count > 1 ? Join(Front(l, 1)) + " " + last.Stem : last.Stem; if (s != r[0]) r.Insert(0, s); }
            return r;
        }
        static bool Placed(List<Word> l) { return l.Count > 0 && l[l.Count - 1].Ending != "" && !Phrases.IsCase(l[l.Count - 1].Ending); }      // "Chrome'da aç" lacks its object

        /// <summary>The one name that was said: exact, then the same program in the other language, then a distinctive part of it.</summary>
        Name Pick(List<Name> from, List<Word> l, bool parts, out bool exact)
        {
            exact = true; if (l.Count == 0 || l.Count > 7 || Placed(l)) return null; var said = Said(l); Name best = null;
            foreach (var g in Phrases.Nicknames) foreach (var s in Said(l)) if (Phrases.Names(s, g[0].Replace('_', ' '))) { said.Add(string.Join(" ", g, 1, g.Length - 1)); break; }
            foreach (var s in said) { foreach (var n in from) if (Phrases.Names(s, n.Norm) && (best == null || n.Norm.Length > best.Norm.Length)) best = n; if (best != null) return best; }
            string tight = TextTools.Compact(said[0]); foreach (var n in from) if (n.Compact == tight && tight.Length > 3) return n;
            foreach (var s in said) foreach (var g in Phrases.SameProgram) foreach (var a in g) if (Phrases.Names(s, a)) foreach (var other in g) foreach (var n in from) if (n.Norm == other) return n;
            if (!parts) return null; exact = false;
            foreach (var s in said)
            {
                Name one = null;
                foreach (var n in from)
                {
                    if (n.Dangerous || !(n.Norm.IndexOf(' ') >= 0 && HasPart(n.Norm, s)) && !HasHan(n.Norm, s)) continue;
                    if (one != null && one.Norm != n.Norm) return null; one = n;                          // two programs fit: Claude asks or decides
                }
                if (one != null) return one;
            }
            return null;
        }
        /// <summary>"网易云" for 网易云音乐. Two letters count at the beginning only.</summary>
        static bool HasHan(string name, string said) { if (said.Length < 2 || said.Length >= name.Length || !Han.In(said) || Phrases.Generic.Contains(said)) return false; int at = name.IndexOf(said, StringComparison.Ordinal); return at == 0 || at > 0 && said.Length > 2; }
        static bool HasPart(string name, string said)
        {
            var w = name.Split(' ');
            for (int i = 0; i < w.Length; i++)
            {
                string run = ""; for (int j = i; j < w.Length; j++) { run = j == i ? w[j] : run + " " + w[j]; if (j - i + 1 == w.Length) break; if (run.Length < 4 || run.Length > said.Length + 1) { if (run.Length > said.Length + 1) break; continue; } if (i == j && Phrases.Generic.Contains(run)) continue; if (Phrases.Names(said, run)) return true; }
            }
            return false;
        }

        /// <summary>Speech repair against a closed list: alike enough, clearly better than the next one, never a dangerous name.</summary>
        Name Near(List<Name> from, List<Word> l, double least)
        {
            if (!guess || l.Count == 0 || l.Count > 5) return null; var said = new List<string>(); string t = Tight(l); if (t.Length < 5) return null; Variants(t, said); if (l[l.Count - 1].Ending != "") { string s = TextTools.Compact(Said(l)[0]); if (!said.Contains(s)) said.Add(s); }
            Name best = null; double top = 0, second = 0;
            foreach (var n in from)
            {
                if (n.Dangerous || n.Compact.Length < 5) continue; double v = 0; foreach (var s in said) if (Math.Abs(s.Length - n.Compact.Length) <= (s == t ? 2 : 1)) v = Math.Max(v, TextTools.Similarity(s, n.Compact));
                if (best != null && best.Norm == n.Norm) continue; if (v > top) { second = top; top = v; best = n; } else if (v > second) second = v;
            }
            if (best == null || top < least || top - second < Clearly) return null; guessed = true; return best;
        }
        static void Variants(string t, List<string> to) { to.Add(t); for (int k = 1; k <= 3; k++) if (t.Length - k >= 6 && Phrases.IsCase(t.Substring(t.Length - k))) to.Add(t.Substring(0, t.Length - k)); }

        static List<Word> WithoutKind(List<Word> l) { return DropTailWord(l, "uygulamasi uygulamasini uygulamasina programi programini programina penceresi penceresini penceresine app application program window"); }

        Part OpenTurkish(List<Word> l)
        {
            var o = Front(l, 1); string verb = At(l, -1); bool start = verb != "ac"; if (o.Count == 0) return null;
            if (!start && o.Count > 2 && Has(o, 0, new[] { "yeni", "sekmede" })) return InNewTab(OpenThis(Cut(o, 2, o.Count - 2), true, false));
            if (!start) { var v = Search(l); if (v != null) return v; var m = MenuOrTab(o); if (m != null) return m; }
            return OpenThis(o, true, start);
        }
        Part OpenEnglish(List<Word> o)
        {
            if (o.Count == 0) return null; foreach (var tail in new[] { new[] { "in", "a", "new", "tab" }, new[] { "in", "new", "tab" } }) if (o.Count > tail.Length && Has(o, o.Count - tail.Length, tail)) return InNewTab(OpenThis(Front(o, tail.Length), false, false));
            return OpenThis(o, false, false);
        }
        /// <summary>An address always opens in a new tab; a program does not.</summary>
        static Part InNewTab(Part p) { return p != null && p.Plan.StartsWith("open: https:", StringComparison.Ordinal) ? p : null; }

        Part MenuOrTab(List<Word> o)
        {
            if (o.Count < 2 || !Is(At(o, -1), "menusunu sekmesini menusu")) return null; string q; var e = Visible(Front(o, 1), out q); if (e == null) return null;
            if (At(o, -1) == "sekmesini" && e.Kind != "tab") return null; return Click("click", e);
        }

        Part OpenThis(List<Word> o, bool turkish, bool programOnly)
        {
            if (HasQuotes(o) || Placed(o)) return null; var kind = WithoutKind(o); bool named = kind.Count != o.Count; bool exact; if (kind.Count == 0) return null;
            var a = Pick(Apps, kind, false, out exact); if (a != null) return IsSettings(a.Norm) && !named && SettingsVisible() ? null : OpenApp(a, turkish);
            if (!programOnly && !named)
            {
                var site = DropTailWord(o, "sitesi sitesini sitesine site website"); string url = SiteOf(site); if (url != null) return Do("open: " + url, turkish || !Longer(Join(site)));
                url = Domain(site); if (url != null) return Do("open: " + url, turkish);
                var page = SettingsPage(o, turkish); if (page != null) return page;
                string alone = Said(o)[0]; if (Is(alone, "ayarlar ayarlari settings") || alone == "windows ayarlari" || alone == "windows ayarlarini" || alone == "ayarlarini") return SettingsVisible() ? null : Do("open: ms-settings:", turkish);
            }
            if (Is(Said(o)[0], "dosyalarim dosyalarimi bilgisayarim bilgisayarimi") || !turkish && Is(Tight(o), "files computer thispc")) foreach (var n in Apps) if (Is(n.Compact, "dosyagezgini fileexplorer dateiexplorer")) return OpenApp(n, turkish);     // only to open: "bilgisayarımı kapat" is something else
            a = Pick(Apps, kind, true, out exact); if (a != null) return OpenApp(a, turkish);
            a = Near(Apps, kind, Alike); if (a != null) return OpenApp(a, turkish);
            if (guess && !programOnly && !named)
            {
                var l = new List<Name>(); foreach (var s in Phrases.Sites.Keys) l.Add(owner.NameOf(s)); a = Near(l, o, 0.85); if (a != null) { var r = Do("open: " + Phrases.Sites[a.Norm], turkish); r.Text = Wording(a.Text, "aç", "open", turkish); return r; }
            }
            return null;
        }
        static bool IsSettings(string norm) { return norm == "ayarlar" || norm == "settings" || norm == "einstellungen"; }
        /// <summary>The program in front has its own "Settings" button: which one is meant is not certain.</summary>
        bool SettingsVisible() { foreach (var e in Elements()) if (IsSettings(NormOf(e))) return true; return false; }
        Part OpenApp(Name a, bool turkish)
        {
            if (a.Norm.StartsWith("uninstall") || a.Norm.EndsWith("kaldir") || a.Text.IndexOf('\n') >= 0) return null;
            var r = Do("open: " + a.Text, turkish || !Longer(a.Norm)); r.Text = Wording(a.Text, "aç", "open", turkish); return r;
        }
        static string Wording(string name, string tr, string en, bool turkish) { return turkish ? name + " " + tr : en + " " + name; }

        /// <summary>English says the name last, so "open google" may still become "open google maps".</summary>
        bool Longer(string norm)
        {
            string p = norm + " "; foreach (var a in Apps) if (a.Norm.StartsWith(p, StringComparison.Ordinal) || a.Norm.Length > norm.Length && Han.Is(a.Norm[norm.Length]) && a.Norm.StartsWith(norm, StringComparison.Ordinal)) return true; foreach (var s in Phrases.Sites.Keys) if (s.StartsWith(p, StringComparison.Ordinal)) return true; return Phrases.Pages.ContainsKey(norm);
        }
        static string SiteOf(List<Word> l) { if (l.Count == 0 || l.Count > 3) return null; string best = null; int n = 0; foreach (var s in Said(l)) foreach (var k in Phrases.Sites) if (k.Key.Length > n && Phrases.Names(s, k.Key)) { best = k.Value; n = k.Key.Length; } return best; }
        string Domain(List<Word> l) { string u = Spelled(l); return u == null || (context.Source == InputSource.Voice && !Phrases.IsKnownHost(u)) ? null : u; }
        string Spelled(List<Word> l)
        {
            if (l.Count == 1) return Phrases.Address(source.Substring(l[0].Start, l[0].TextEnd - l[0].Start));
            if (l.Count < 3 || l.Count > 7) return null; var b = new StringBuilder(); bool dot = false;                         // "trendyol nokta com"
            for (int i = 0; i < l.Count; i++) { string w = i == l.Count - 1 ? l[i].Stem : l[i].Plain; if (i % 2 == 1) { if (w != "nokta" && w != "dot") return null; b.Append('.'); dot = true; } else b.Append(i == l.Count - 1 && w.Length > 3 && w.StartsWith("com") && Phrases.IsCase(w.Substring(3)) ? "com" : w); }
            return dot && l.Count % 2 == 1 ? Phrases.Address(b.ToString()) : null;
        }
        Part SettingsPage(List<Word> o, bool complete)
        {
            if (o.Count > 1 && Is(At(o, 0), "windows bilgisayarin")) { var p = PageOf(o, complete); return p ?? PageOf(Cut(o, 1, o.Count - 1), complete); }
            return PageOf(o, complete);
        }
        static Part PageOf(List<Word> l, bool complete)
        {
            bool tail = false; if (l.Count > 1 && Phrases.PageTail.Contains(At(l, -1))) { tail = true; l = Front(l, 1); }
            foreach (var s in Said(l)) { string p = Phrases.FindPage(s, tail); if (p == null) foreach (var k in Phrases.Pages.Keys) if (k.Length > 3 && Phrases.Names(s, k)) { p = Phrases.FindPage(k, tail); if (p != null) break; } if (p != null) return Do("open: ms-settings:" + p, complete); }
            return null;
        }

        Part Close(List<Word> o, bool turkish)
        {
            if (o.Count == 0 || HasQuotes(o)) return null; o = WithoutKind(o); string all = Join(o); bool exact; if (Is(At(o, 0), "bu su bunu sunu tum butun hepsini her this that all every everything it")) return null;
            if (all == "pencere" || all == "uygulama" || all == "program") return null;
            var w = Pick(Windows, o, true, out exact);
            if (w == null) { var a = Pick(Apps, o, false, out exact); if (a != null) foreach (var x in Windows) if (x.Norm == a.Norm || a.Norm.EndsWith(" " + x.Norm, StringComparison.Ordinal)) { w = x; break; } }
            if (w == null) w = Near(Windows, o, Alike + 0.03);
            if (w == null || w.Text.IndexOf('\n') >= 0) return null;
            var r = Do("close: " + w.Text, !guessed); r.Text = Wording(w.Text, "kapat", "close", turkish); return r;
        }

        /// <summary>"Spotify'dan çık"</summary>
        Part Leave(List<Word> o)
        {
            if (o.Count == 0 || HasQuotes(o)) return null; var last = o[o.Count - 1]; string stem = null; foreach (var end in new[] { "dan", "den", "tan", "ten" }) if (last.Ending == end) stem = last.Stem; else if (last.Ending == "" && last.Plain.Length > 6 && last.Plain.EndsWith(end, StringComparison.Ordinal)) stem = last.Plain.Substring(0, last.Plain.Length - 3);
            if (stem == null) return null; o = Front(o, 1); o.Add(Word.As(last, stem)); return Close(o, true);
        }

        Part Window(List<Word> o, string what, bool turkish)
        {
            if (o.Count == 0 || HasQuotes(o)) return null; bool exact; o = WithoutKind(o); var w = Pick(Windows, o, true, out exact) ?? Near(Windows, o, Alike); if (w == null || w.Text.IndexOf('\n') >= 0) return null;
            var r = Do("target: " + w.Text + "\nwindow: " + what, true); r.Text = Wording(w.Text, what == "minimize" ? "küçült" : "büyüt", what, turkish); return r;
        }

        Part Switch(List<Word> o, bool turkish)
        {
            if (o.Count == 0 || HasQuotes(o)) return null; string q;
            if (o.Count > 1 && Is(At(o, -1), "sekmesine tab")) { var e = Visible(Front(o, 1), out q); return e != null && e.Kind == "tab" ? Click("click", e) : null; }
            o = WithoutKind(o); bool exact; var w = Pick(Windows, o, true, out exact); Part r;
            if (w == null) { var a = Pick(Apps, o, false, out exact); if (a != null) return OpenApp(a, turkish); w = Near(Windows, o, Alike); }
            if (w == null || w.Text.IndexOf('\n') >= 0) return null;
            r = Do("target: " + w.Text + "\nwindow: front", turkish); r.Text = turkish ? w.Text + " penceresine geç" : "switch to " + w.Text; return r;
        }

        Part Go(List<Word> o, bool turkish)
        {
            if (o.Count == 0 || HasQuotes(o)) return null; bool exact; var a = Pick(Apps, WithoutKind(o), false, out exact); if (a != null && !IsSettings(a.Norm)) return OpenApp(a, turkish);
            var site = DropTailWord(o, "sitesine site website"); string url = SiteOf(site) ?? Domain(site); if (url != null) return Do("open: " + url, turkish || (site.Count == 1 && !Longer(Join(site))));
            return SettingsPage(o, turkish);
        }

        // ---- things on the screen ------------------------------------------------------------------------------------
        List<UiElement> Elements() { return elements ?? (elements = context.Elements() ?? new List<UiElement>()); }
        static string NormOf(UiElement e) { return string.IsNullOrEmpty(e.Norm) ? TextTools.Norm(e.Name) : e.Norm; }
        static bool Sayable(UiElement e) { return !string.IsNullOrEmpty(e.Name) && e.Name.Length <= 120 && e.Name[0] != '@' && e.Name.IndexOf('\n') < 0 && e.Name.IndexOf('\r') < 0; }
        static bool Ordinal(List<Word> l) { foreach (var w in l) if (!w.Quoted && (Phrases.Ordinals.Contains(w.Plain) || (w.Norm.Length < 4 && w.TextEnd < w.End && char.IsDigit(w.Norm[0])))) return true; return false; }

        /// <summary>The visible thing with this name. null when nothing fits, or when several places carry the name.</summary>
        UiElement Visible(List<Word> l, out string said)
        {
            said = null; if (l.Count == 0 || l.Count > 9 || Placed(l)) return null; bool ordinal = Ordinal(l); if (ordinal) return null;
            UiElement best = null; int length = 0; var names = l.Count == 1 && l[0].Quoted ? new List<string> { l[0].Norm } : Said(l);
            foreach (var s in names)
            {
                foreach (var e in Elements()) { if (!Sayable(e)) continue; string n = NormOf(e); if (n.Length > length && (n.Length < 3 ? n == s : Phrases.Names(s, n) && (n == s || !Phrases.IsDangerous(n) || (l[l.Count - 1].Ending == "" && Is(s.Substring(n.Length).Trim(), "e a ye ya"))))) { best = e; length = n.Length; } }
                if (best != null) { said = s; return Only(best); }
            }
            if (l[0].Quoted) return null; string tight = TextTools.Compact(names[0]);                       // "k aydet ve kapat": the same letters, split elsewhere
            if (tight.Length > 4) foreach (var e in Elements()) if (Sayable(e) && owner.NameOf(e.Name).Compact == tight) { said = names[0]; return Only(e); }
            foreach (var s in names)                                                                       // "Kaydet" for a button called "Kaydet Ctrl+S"
            {
                var starts = new List<string> { s }; for (int k = 1; k <= 2; k++) if (s.Length - k >= 4 && Phrases.IsCase(s.Substring(s.Length - k))) starts.Add(s.Substring(0, s.Length - k));
                foreach (var v in starts)
                {
                    if (v.Length < 4) continue; best = null;
                    foreach (var e in Elements()) { if (!Sayable(e) || e.Kind == "text" || e.Name.Length > 60) continue; string n = NormOf(e); if (!n.StartsWith(v + " ", StringComparison.Ordinal)) continue; if (Phrases.IsDangerous(n) || (best != null && NormOf(best) != n)) return null; best = e; }
                    if (best != null) { said = v; return Only(best); }
                }
            }
            if (!guess || stale) return null;
            var all = new List<Name>(); var by = new Dictionary<string, UiElement>(); foreach (var e in Elements()) if (Sayable(e) && e.Name.Length <= 40) { var n = owner.NameOf(e.Name); all.Add(n); if (!by.ContainsKey(n.Norm)) by[n.Norm] = e; }
            var near = Near(all, l, Alike); return near == null ? null : Only(by[near.Norm]);
        }
        /// <summary>The same name in two different places is a choice, and choices are Claude's. Nested boxes are one thing.</summary>
        UiElement Only(UiElement e)
        {
            string n = NormOf(e); UiElement first = e; if (e.Kind == "text") foreach (var o in Elements()) if (o.Kind != "text" && NormOf(o) == n) { first = o; break; }
            foreach (var o in Elements()) if (!ReferenceEquals(o, first) && NormOf(o) == n && (first.Kind == "text" || o.Kind != "text") && !Same(first.Bounds, o.Bounds)) return null;
            return first;
        }
        static bool Same(Rect a, Rect b) { if (a == b) return true; if (a.IsEmpty || b.IsEmpty) return false; var i = a; i.Intersect(b); return !i.IsEmpty && i.Width * i.Height >= 0.6 * Math.Min(a.Width * a.Height, b.Width * b.Height); }

        const string buttonWords = "dugmesine butonuna tusuna baglantisina linkine simgesine ikonuna sekmesine secenegine menusune kutucuguna dugmesi butonu baglantisi simgesi ikonu sekmesi menusu dugmesini butonunu simgesini sekmesini menusunu button link icon tab menu checkbox option item";
        Part Click(string verb, UiElement e) { var r = Do(verb + ": " + e.Name.Trim(), false); r.Text = e.Name.Trim() + (verb == "click" ? "" : " (" + verb + ")"); return r; }

        Part Press(List<Word> o, string verb)
        {
            if (o.Count == 0) return null; string q; UiElement e = null; bool wasGuessed = guessed;
            if (o.Count > 2 && At(o, -2) == "yazan" && Is(At(o, -1), "dugmeye butona yere baglantiya linke")) o = Front(o, 2);
            e = Visible(o, out q);
            if (e == null && o.Count > 1 && Is(At(o, -1), buttonWords)) { guessed = wasGuessed; e = Visible(Front(o, 1), out q); }
            if (e == null && o.Count > 1 && Is(At(o, -1), "kutusuna alanina cubuguna box field bar")) e = Field(Front(o, 1));
            return e == null || e.IsPassword ? null : Click(verb, e);
        }
        Part ClickTurkish(List<Word> l)
        {
            var o = Front(l, 1); string verb = "click"; if (o.Count > 1 && At(o, -1) == "cift") { verb = "double"; o = Front(o, 1); } else if (o.Count > 1 && At(o, -1) == "sag") { verb = "right"; o = Front(o, 1); } else if (o.Count > 2 && Is(At(o, -1), "kez kere defa")) { if (!Is(At(o, -2), "iki 2")) return null; verb = "double"; o = Front(o, 2); }
            var r = Press(o, verb); if (r != null) r.Text = r.Text + (At(l, -1) == "tikla" ? " tıkla" : " bas"); return r;
        }
        Part ClickEnglish(List<Word> l)
        {
            string verb = "click"; int at = 1; if (Is(At(l, 0), "double right")) { if (!Is(At(l, 1), "click tap")) return null; verb = At(l, 0); at = 2; }
            if (At(l, at) == "on") at++; var r = Press(Rest(l, at), verb); if (r != null) r.Text = (verb == "click" ? "click " : verb + " click ") + r.Plan.Substring(verb.Length + 2); return r;
        }
        Part Point(List<Word> o)
        {
            if (o.Count == 0) return null; string q; bool was = guessed; var e = Visible(o, out q); if (e == null && o.Count > 1 && Is(At(o, -1), buttonWords)) { guessed = was; e = Visible(Front(o, 1), out q); }
            if (e == null && o.Count > 1 && Is(At(o, -1), "kutusu box field bar")) e = Field(Front(o, 1));
            if (e == null || e.Name.IndexOf('|') >= 0) return null; var r = Do("point: " + e.Name.Trim() + " | " + Settings.L("Burada", "Here"), false); r.Text = e.Name.Trim() + Settings.L(" nerede", " (where)"); return r;
        }

        /// <summary>The one text box with this name; password boxes never.</summary>
        UiElement Field(List<Word> l)
        {
            if (l.Count == 0 || l.Count > 5) return null; var said = Said(l); UiElement one = null; bool search = false; foreach (var s in said) if (Is(s, "ara arama search")) search = true;
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (var e in Elements())
                {
                    if ((e.Kind != "edit" && e.Kind != "combo") || !Sayable(e) || e.Name.IndexOf(']') >= 0) continue; string n = NormOf(e); bool fits = false;
                    if (pass == 0) { foreach (var s in said) fits |= Phrases.Names(s, n) || Phrases.Names(Join(l) + " kutusu", n) || Phrases.Names(Join(l) + " cubugu", n); }
                    else if (pass == 1) fits = search && Is(n.Split(' ')[0], "ara arama search arayin");
                    else foreach (var s in said) { bool every = s.Length > 3; foreach (var w in s.Split(' ')) if (!Is(w, n)) every = false; fits |= every; }
                    if (!fits) continue; if (one != null && !Same(one.Bounds, e.Bounds)) return null; one = one ?? e;
                }
                if (one != null) return one.IsPassword ? null : one;
            }
            return null;
        }

        // ---- free text: typing, notes, searching ----------------------------------------------------------------------
        /// <summary>The words exactly as said, or null when they may hold another command. "loose": nothing marks where the text
        /// starts, so it must also not look like a request to compose something or to write to somebody.</summary>
        string Text(List<Word> l, bool loose, bool forSearch, bool given = false)
        {
            if (l.Count == 0) return null; string t;
            if (HasQuotes(l)) { if (l.Count != 1) return null; t = source.Substring(l[0].Start, l[0].End - l[0].Start); }
            else
            {
                if (loose && (l.Count > 12 || Misheard(l))) return null; if (!given && Commands(l, forSearch)) return null;
                if (loose && !forSearch && l.Count > 1 && (Phrases.ForWhom.Contains(At(l, 1)) || InProgram(l[0]) || (l.Count > 2 && char.IsDigit(l[0].Norm[0]) && char.IsLetter(l[1].Norm[0]) && char.IsLetter(l[2].Norm[0])))) return null;       // "mehmet beye ...", "whatsapptan anneme", "5 hayvan ismi"
                for (int i = 0; i < l.Count; i++)
                {
                    var w = l[i]; if (Phrases.CommandWords.Contains(w.Plain)) return null; if (i > 0 && Is(w.Stem, "google youtube") && w.Ending != "") return null;
                    if (loose && (Phrases.Created.Contains(w.Plain) || Phrases.Vague.Contains(w.Plain) || (w.Ending != "" && !forSearch) || Phrases.CallTargets.Contains(w.Plain) || (!forSearch && ToIts(w.Plain)))) return null;
                }
                var last = l[l.Count - 1]; t = source.Substring(l[0].Start, (forSearch || context.Source == InputSource.Voice ? last.TextEnd : last.End) - l[0].Start);
                if (loose && !forSearch) { if (Looks(last, l.Count == 1) || Looks(l[0], l.Count < 2 || !Is(At(l, 1), "ve and"))) return null; }
            }
            t = t.Trim(); return t.Length == 0 || t.IndexOf("\\n", StringComparison.Ordinal) >= 0 || t.IndexOf('\n') >= 0 || t.IndexOf('\r') >= 0 ? null : t;           // "\n" in a plan is a new line
        }
        /// <summary>Does a finished command stand in front of the text, or behind it? "sesi kıs ve merhaba", "trendyola gir kulaklık", "hello and go back". "süt al" is none.</summary>
        bool Commands(List<Word> l, bool forSearch)
        {
            for (int i = 0; i + 1 < l.Count; i++)
            {
                if (l[i].Quoted) continue; string v; int next = i + 1; bool asked = Phrases.QuestionTail.Contains(At(l, next)) && Phrases.Asked.TryGetValue(l[i].Plain, out v);
                if (asked) { Phrases.Asked.TryGetValue(l[i].Plain, out v); next++; } else if (!Phrases.Imperative.TryGetValue(l[i].Plain, out v))
                {
                    if (!forSearch && i > 0 && Phrases.Joiners.Contains(l[i].Plain)) { var tail = Phrases.Find(Tight(Cut(l, next, l.Count - next))); if (tail != null && tail.Norm.IndexOf(' ') > 0) return true; }
                    continue;
                }
                if (next >= l.Count) return asked; if (l[next - 1].Break || Phrases.Joiners.Contains(At(l, next))) return true;
                var front = Cut(l, 0, i); bool was = guessed; front.Add(Word.As(l[i], v)); bool known = Phrases.Find(Tight(front)) != null || i > 0 && ((v == "gec" || v == "don") && Switch(Front(front, 1), true) != null || (v == "git" || v == "gir") && Go(Front(front, 1), true) != null); guessed = was; if (known) return true;
            }
            return false;
        }
        /// <summary>"whatsapptan", "excelde": the text belongs in that program.</summary>
        bool InProgram(Word w)
        {
            string p = w.Plain; foreach (var end in new[] { "dan", "den", "tan", "ten", "da", "de", "ta", "te" })
            {
                if (p.Length - end.Length < 4 || !p.EndsWith(end, StringComparison.Ordinal)) continue; string s = p.Substring(0, p.Length - end.Length); if (Phrases.Sites.ContainsKey(s)) return true; foreach (var a in Apps) if (a.Norm == s) return true; foreach (var g in Phrases.SameProgram) if (Array.IndexOf(g, s) >= 0) return true;
            }
            return false;
        }
        /// <summary>Heard free text with a word that is almost one of the words that send a sentence to Claude ("ekrar yaz", "patronn"), or with a torn word.</summary>
        bool Misheard(List<Word> l)
        {
            if (context.Source != InputSource.Voice) return false;
            foreach (var w in l)
            {
                string p = w.Plain; if (p.Length == 1 && char.IsLetter(p[0]) && p != "o") return true; if (w.Norm.StartsWith("'") || w.Norm.EndsWith("'")) return true; if (p.Length < 4 || Phrases.Greetings.Contains(p) || Phrases.Created.Contains(p) || Phrases.Vague.Contains(p) || Phrases.CallTargets.Contains(p)) continue;
                foreach (var set in new[] { Phrases.Created, Phrases.Vague, Phrases.CallTargets }) foreach (var k in set) if (k.Length > 3 && Math.Abs(k.Length - p.Length) < 2 && k != p && TextTools.Similarity(p, k) >= 0.8) return true;
            }
            return false;
        }
        /// <summary>"hücresine", "başlığına": a place to write in, not text.</summary>
        static bool ToIts(string p) { return p.Length > 5 && (p.EndsWith("ine") || p.EndsWith("ina") || p.EndsWith("une") || p.EndsWith("una")); }
        /// <summary>May this word be a person or a thing ("Ahmete selam", "sonucunu")? Then the sentence asks for more than typing.</summary>
        static bool Looks(Word w, bool dative)
        {
            string p = w.Plain; if (Phrases.Greetings.Contains(p) || p.Length < 5 || !char.IsLetter(p[p.Length - 1])) return p.Length == 4 && dative && (p[3] == 'e' || p[3] == 'a') && !Phrases.Greetings.Contains(p); char c = p[p.Length - 1];
            return c == 'i' || c == 'u' || ((c == 'e' || c == 'a') && dative) || (p.Length > 5 && (p.EndsWith("ime") || p.EndsWith("ima") || p.EndsWith("ume") || p.EndsWith("uma") || p.EndsWith("ete") || p.EndsWith("ata")));
        }

        Part Type(string text) { return text == null || text[0] == '[' || text.Length > 500 ? null : Do("type: " + text, false); }
        Part Type(UiElement field, string text) { return field == null || text == null ? null : Do("type: [" + field.Name.Trim() + "] = " + text, false); }

        const string Boxes = "kutusuna kutucuguna alanina cubuguna satirina bolumune kismina";
        Part Write(List<Word> l)
        {
            var o = Front(l, 1); if (o.Count == 0) return null; bool colon = l[l.Count - 1].Colon, given = colon;                    // "yaz: merhaba" was turned round
            if (Is(At(o, 0), "ekrana ekranima") && o.Count > 1) { var t = Cut(o, 1, o.Count - 1); string n = NoteText(t, colon); return n == null ? null : Do("note: " + n, false); }
            if (Is(At(o, -1), "ekrana") && o.Count > 1) { string n = NoteText(Front(o, 1), false); return n == null ? null : Do("note: " + n, false); }
            for (int i = 1; i < o.Count - 1 && i < 6; i++) if (Is(At(o, i), Boxes)) { var t = DropDiye(Cut(o, i + 1, o.Count - i - 1)); string s = Text(t, t.Count == o.Count - i - 1 && !HasQuotes(t), true); return s == null || HasQuotes(Cut(o, 0, i)) ? null : Type(Field(Cut(o, 0, i)), s); }
            if (o.Count > 1 && At(o, 0) == "sunu" && !o[0].Colon && Is(At(o, 1), "daha biraz tekrar yeniden bastan duzgun kisa uzun resmi ingilizce turkce almanca fransizca")) return null;          // "şunu daha kibar yaz" wants another wording
            if (o.Count > 1 && Is(At(o, 0), "buraya suraya sunu") && !HasQuotes(Cut(o, 0, 1))) { colon |= o[0].Colon || At(o, 0) == "sunu"; o = Cut(o, 1, o.Count - 1); }
            var d = DropDiye(o); bool marked = d.Count != o.Count || colon; if (d.Count > 1 && Is(At(d, -1), "kelimesini yazisini metnini")) { d = Front(d, 1); marked = true; }
            if (!marked && SaidForMe(l)) return null;
            return Type(Text(d, !marked, false, given));
        }
        /// <summary>Text for a card. "ekrana saati yaz" wants the time, not that word.</summary>
        string NoteText(List<Word> l, bool marked)
        {
            var d = DropDiye(l); marked |= d.Count != l.Count || HasQuotes(d); if (!marked && (HasAny(d, Phrases.Created) || HasAny(d, Phrases.Vague) || Looks(d[d.Count - 1], false) || Misheard(d))) return null; return Text(d, false, true);
        }
        static List<Word> DropDiye(List<Word> l) { return DropTailWord(l, "diye"); }
        static bool HasAny(List<Word> l, HashSet<string> set) { foreach (var w in l) if (!w.Quoted && set.Contains(w.Plain)) return true; return false; }
        /// <summary>"bana ... yaz" asks for something new, not for typing. Clean() removed the word, the sentence still has it.</summary>
        bool SaidForMe(List<Word> l) { string s = " " + TextTools.Norm(source.Substring(0, l[0].Start < source.Length ? Math.Min(l[0].Start, l[l.Count - 1].Start) : 0)) + " "; int cut = Math.Max(s.LastIndexOf(" ve ", StringComparison.Ordinal), s.LastIndexOf(',')); return s.LastIndexOf(" bana ", StringComparison.Ordinal) > cut || (cut < 0 && s.Contains(" bana ")); }

        Part WriteEnglish(List<Word> l)
        {
            var o = Cut(l, 1, l.Count - 1); if (o.Count == 0) return null; bool type = At(l, 0) == "type", colon = l[0].Colon; int n = o.Count;
            if (n > 3 && Has(o, n - 3, new[] { "on", "the", "screen" })) { if (Is(At(o, 0), "the my")) return null; string s = NoteText(Front(o, 3), false); return s == null ? null : Do("note: " + s, false); }
            if (n > 3 && Is(At(o, -1), "box field bar")) for (int i = n - 3; i > 0; i--) if (Is(At(o, i), "in into")) { string s = Text(Cut(o, 0, i), !type, true); return s == null ? null : Type(Field(Rest(Front(o, 1), i + 1)), s); }
            if (type && !HasQuotes(o) && (Is(At(o, 0), "a an my") || (n == 1 && Phrases.Vague.Contains(At(o, 0))))) return null; if (type) foreach (var w in o) if (Is(w.Plain, "in into onto")) return null; if (!colon && !HasQuotes(o) && (At(o, 0) == "of" || At(o, 0) == "down" || n > 1 && At(o, 0).Length == 1 && char.IsLetter(At(o, 0)[0]) && At(o, 0) != "i")) return null;          // "type c charger", "write down ..."
            return Type(Text(o, !type && !colon, false, colon));
        }

        static readonly string[][] engines = {
            new[] { "https://www.google.com/search?q=", "googleda|googledan|internette|internetten|webde|google uzerinden" }, new[] { "https://www.youtube.com/results?search_query=", "youtubeda|youtubedan|yutubda|yutubta" },
            new[] { Wiki, "wikipediada|wikipediadan|vikipedide|vikipediden|wikipedide" }, new[] { "https://www.google.com/maps/search/", "haritada|haritalarda|google haritalarda|google mapste|google mapsta|mapste|mapsta|google haritada" } };
        const string Wiki = "wiki";
        // Where "search baidu for x" goes. Chinese users say the name of the site; without one the search engine that can be reached everywhere is asked.
        static readonly Dictionary<string, string> searches = new Dictionary<string, string> { { "google", engines[0][0] }, { "youtube", engines[1][0] }, { "wikipedia", Wiki }, { "bing", "https://www.bing.com/search?q=" }, { "baidu", "https://www.baidu.com/s?wd=" }, { "bilibili", "https://search.bilibili.com/all?keyword=" }, { "zhihu", "https://www.zhihu.com/search?type=content&q=" }, { "taobao", "https://s.taobao.com/search?q=" }, { "jd", "https://search.jd.com/Search?keyword=" }, { "weibo", "https://s.weibo.com/weibo?q=" }, { "xiaohongshu", "https://www.xiaohongshu.com/search_result?keyword=" }, { "douyin", "https://www.douyin.com/search/" } };
        const string SearchNames = "google youtube wikipedia bing baidu bilibili zhihu taobao jd weibo xiaohongshu douyin";
        static string Usual { get { return Settings.Current.Language == "zh" ? searches["bing"] : engines[0][0]; } }
        static string Url(string engine, string text) { if (engine == Wiki) engine = Settings.L("https://tr.wikipedia.org/w/index.php?search=", "https://en.wikipedia.org/w/index.php?search="); return "open: " + engine + Uri.EscapeDataString(text); }

        /// <summary>Takes "google'da" from the start or the end of the words.</summary>
        static string Engine(ref List<Word> o)
        {
            foreach (var e in engines) foreach (var n in e[1].Split('|'))
            {
                for (int side = 0; side < 2; side++)
                {
                    int count = Covers(o, n.Replace(" ", ""), side == 0); if (count == 0 || count >= o.Count) continue;
                    o = side == 0 ? Cut(o, count, o.Count - count) : Front(o, count); return e[0];
                }
            }
            return null;
        }
        /// <summary>How many words at that end make up this place, however they were split. 0: it is not there.</summary>
        static int Covers(List<Word> o, string want, bool front)
        {
            string have = ""; for (int k = 1; k <= 3 && k <= o.Count; k++) { var x = front ? o[k - 1] : o[o.Count - k]; if (x.Quoted) return 0; have = front ? have + x.Plain : x.Plain + have; if (have == want) return k; if (have.Length >= want.Length) return 0; } return 0;
        }

        Part Search(List<Word> l)
        {
            string verb = At(l, -1); var o = Front(l, 1); if (o.Count == 0) return null; string e = Engine(ref o);
            if (e == null && verb != "ara" && verb != "arat") return null;                                        // only "ara" searches without naming a place
            if (e != null && verb == "ac" && e != engines[1][0] && e != engines[3][0]) return null;
            if (e != null && verb == "ac") foreach (var w in o) if (!w.Quoted && (Phrases.Changing.Contains(w.Plain) || Phrases.Ordinals.Contains(w.Plain) || Phrases.OnPage.Contains(w.Plain) || w.Plain == "videolari" && o.Count == 1 || w.Plain.EndsWith("digim") || w.Plain.EndsWith("dugum") || w.Plain.EndsWith("tigim") || w.Plain.EndsWith("tugum") || Is(w.Plain, "videoyu kanali kanalimi kanallari listeyi listemi sayfayi gecmisi gecmisimi abone aboneliklerimi abonelikleri"))) return null;      // something particular, not a search
            if (e != null && verb == "ac" && Phrases.Find(Tight(o) + "ac") != null) return null;
            if (e != null && o.Count > 1 && At(o, 0) == "bana") o = Cut(o, 1, o.Count - 1);
            if (e != null) { string s = SearchText(o, false); return s == null ? null : Do(Url(e, s), false); }
            if (before.StartsWith("open:", StringComparison.Ordinal) || before.StartsWith("target:", StringComparison.Ordinal)) { e = EngineBefore(); if (e == null) return null; }
            if (e == null)
            {
                foreach (var w in o) if (!w.Quoted && (Phrases.IsPlace(w.Ending) || Phrases.IsPlace(w.Plain) && w.Plain[0] == 't' || char.IsDigit(w.Plain[0]) && EndsPlace(w.Plain) || (w.Plain.Length > 4 && EndsPlace(w.Plain) && ReferenceEquals(w, o[0])) || Is(w.Plain, "bu su burada surada icinde sayfada dosya dosyalar klasor bilgisayarda beni seni bizi sizi onlari sonra birazdan"))) return null;
                var last = o[o.Count - 1]; if (Is(last.Plain, "bir kisa uzun biraz ufak kucuk saat dakika yarim her arada")) return null;                             // "kısa bir ara" is a break
                if (!last.Quoted && (last.Ending != "" || Calls(last.Plain, o.Count))) return null;                                     // "annemi ara" is a phone call
            }
            if (Misheard(o)) return null; string t = SearchText(o, true); return t == null ? null : Do(Url(e ?? engines[0][0], t), false);
        }
        /// <summary>Whoever watches YouTube and says "search for cats" wants to find them there.</summary>
        bool OnYouTube { get { if (stale || before != "" || context.Due) return false; Pack p = ProgramPacks.For(context); return p != null && p.Name == "YouTube"; } }
        /// <summary>"YouTube'u aç ve X ara" searches there. After any other program it means inside that program: null.</summary>
        string EngineBefore() { return before == "open: https://www.youtube.com" ? engines[1][0] : before == "open: https://www.google.com" ? engines[0][0] : before == "open: https://www.baidu.com" ? searches["baidu"] : before == "open: https://www.bilibili.com" ? searches["bilibili"] : before == "open: https://www.taobao.com" ? searches["taobao"] : before == "open: https://www.bing.com" ? searches["bing"] : null; }
        static bool EndsPlace(string p) { return p.EndsWith("da") || p.EndsWith("de") || p.EndsWith("ta") || p.EndsWith("te") || p.EndsWith("dan") || p.EndsWith("den"); }
        static bool Calls(string p, int words) { char c = p[p.Length - 1]; return Phrases.CallTargets.Contains(p) || p.EndsWith("mi") || p.EndsWith("mu") && words == 1 || (words == 1 && (c == 'i' || c == 'u')) || ((p.EndsWith("yi") || p.EndsWith("yu")) && words < 3); }
        string SearchText(List<Word> o, bool loose)
        {
            string t = Text(o, false, true); if (t == null || loose && o.Count == 1 && !o[0].Quoted && Phrases.Vague.Contains(o[0].Plain) || o.Count == 1 && Is(o[0].Plain, "bunu sunu onu this that it")) return null;
            var last = o[o.Count - 1]; if (!last.Quoted && last.Ending != "") { int a = t.LastIndexOfAny(new[] { '\'', '’' }); if (a > 0) t = t.Substring(0, a); }
            return t.Length > 200 ? null : t;
        }
        Part SearchPlace(List<Word> l) { var o = Front(l, 1); return o.Count > 1 && Engine(ref o) == engines[3][0] ? Search(l) : null; }

        Part SearchEnglish(List<Word> l)
        {
            string v = At(l, 0); int n = l.Count, from = 1; string e = v == "google" ? engines[0][0] : OnYouTube ? engines[1][0] : Usual; int to = n; bool named = v == "google";
            if (v == "google") { if (n < 2 || SiteOf(l) != null) return null; bool x; if (Pick(Apps, l, true, out x) != null) return null; foreach (var w in l) if (Phrases.TurkishVerbs.Contains(w.Plain) || Phrases.IsCase(w.Ending)) return null; if (NearGoogle(l) || Reports(l)) return null; }
            else if (v == "look") { if (At(l, 1) != "up") return null; from = 2; }
            else
            {
                if (Is(At(l, 1), SearchNames) && At(l, 2) == "for") { e = Site(At(l, 1)); from = 3; named = true; }
                else if (Has(l, 1, new[] { "the", "web", "for" })) { from = 4; named = true; } else if (At(l, 1) == "for") from = 2; else { if (Is(At(l, 1), "my this these the") || Reports(l)) return null; foreach (var w in l) if (w.Plain == "for") return null; }       // "search my files for x"
            }
            if (n > from + 2 && Is(At(l, -2), "on in") && Is(At(l, -1), SearchNames)) { e = Site(At(l, -1)); to = n - 2; named = true; }
            else if (n > from + 3 && (Has(l, n - 3, new[] { "on", "the", "web" }) || Has(l, n - 3, new[] { "on", "the", "internet" }))) { to = n - 3; named = true; }
            else for (int i = from; i < n; i++) if (Is(At(l, i), "in on from inside within") && Is(At(l, i + 1), "this the my here these")) return null;                                                                // "search for x in this folder"
            if (to <= from) return null; if (!named && (before.StartsWith("open:", StringComparison.Ordinal) || before.StartsWith("target:", StringComparison.Ordinal))) { e = EngineBefore(); if (e == null) return null; }
            string t = SearchText(Cut(l, from, to - from), true); return t == null ? null : Do(Url(e, t), false);
        }
        /// <summary>"google açılmıyor", "google drive is full", "search bar is missing": somebody tells what is wrong.</summary>
        static bool Reports(List<Word> l)
        {
            const string be = "is isnt was wasnt wont doesnt cant keeps has not"; string a = At(l, 1), last = At(l, -1);
            if (Is(a, be) || At(l, 0) == "search" && (a == "and" || l.Count == 2 && Is(a, "bar box engine field history results settings")) || Is(a, "drive account bar engine box button field maps docs photos chrome play home") && Is(At(l, 2), be)) return true; if (At(l, 0) != "google") return false;
            return Is(a, "da de dan den hesap hesabi hesabim hesabimi hesabimin hesabima hesaplari") || Is(last, "nedir nasil neden niye yavas bozuk bozuldu coktu kapandi dondu acilmadi unuttum bak") || last.EndsWith("yor", StringComparison.Ordinal) || last.EndsWith("yorum", StringComparison.Ordinal);
        }
        /// <summary>"google khrome" is the browser misheard, not a search.</summary>
        bool NearGoogle(List<Word> l) { if (context.Source != InputSource.Voice || l.Count > 3) return false; string t = Tight(l); foreach (var a in Apps) if (a.Norm.StartsWith("google ", StringComparison.Ordinal) && TextTools.Similarity(t, a.Compact) >= 0.75) return true; return false; }
        static string Site(string name) { return searches[name]; }

        Part Weather(List<Word> l)
        {
            int n = l.Count, drop = 0; bool en = false; List<Word> city = null;
            if (Has(l, n - 2, new[] { "hava", "durumu" })) drop = 2; else if (Has(l, n - 3, new[] { "hava", "durumu", "nasil" })) drop = 3; else if (Has(l, n - 2, new[] { "hava", "nasil" })) drop = 2; else if (Has(l, n - 3, new[] { "hava", "nasil", "olacak" })) drop = 3;
            if (drop > 0) city = Front(l, drop);
            else if (Has(l, 0, new[] { "weather", "in" })) { city = Cut(l, 2, n - 2); en = true; } else if (Has(l, 0, new[] { "whats", "the", "weather" }) || Has(l, 0, new[] { "what's", "the", "weather" }) || Has(l, 0, new[] { "how's", "the", "weather" }) || Has(l, 0, new[] { "hows", "the", "weather" })) { int i = 3; if (At(l, i) == "like") i++; if (At(l, i) != "in") return null; city = Cut(l, i + 1, n - i - 1); en = true; }
            else if (Has(l, 0, new[] { "what", "is", "the", "weather" }) || Has(l, 0, new[] { "how", "is", "the", "weather" })) { int i = 4; if (At(l, i) == "like") i++; if (At(l, i) != "in") return null; city = Cut(l, i + 1, n - i - 1); en = true; }
            string day = ""; if (en && city.Count > 1 && Is(At(city, -1), "like")) city = Front(city, 1); if (en && city.Count > 1 && Is(At(city, -1), "tomorrow today")) { if (At(city, -1) == "tomorrow") day = " tomorrow"; city = Front(city, 1); }
            if (city == null || city.Count == 0 || city.Count > 3) return null; string t = Text(city, true, true); if (t == null) return null; foreach (var w in city) if (w.Break || Is(w.Plain, "burada buranin orada burda here there")) return null;
            var last = city[city.Count - 1]; if (last.Ending != "") { if (!Phrases.IsPlace(last.Ending) && !Is(last.Ending, "in un nin nun")) return null; int a = t.LastIndexOfAny(new[] { '\'', '’' }); if (a > 0) t = t.Substring(0, a); }
            return Do(Url(engines[0][0], Foreign.Now != null ? Settings.L(t + " hava durumu", "weather in " + t) : en ? "weather in " + t + day : t + " hava durumu"), !en);
        }

        // ---- speech repair -------------------------------------------------------------------------------------------
        /// <summary>The whole sentence is almost one fixed command: "Sesikopat" -> "sesi kapat".</summary>
        Part NearPhrase(List<Word> l)
        {
            string t = Tight(l); if (t.Length < 7 || t.Length > 40) return null; Phrase best = null; double top = 0, second = 0;
            foreach (var p in Phrases.All)
            {
                if (p.Risky || p.Compact.Length < 7 || Math.Abs(p.Compact.Length - t.Length) > 3) continue; if (Math.Abs(p.Compact.Length - t.Length) > 0.18 * Math.Max(p.Compact.Length, t.Length) || Differs(t, p.Compact)) continue;
                double v = TextTools.Similarity(t, p.Compact); if (v > top) { if (best != null && best.Plan != p.Plan) second = Math.Max(second, top); top = v; best = p; } else if (best != null && p.Plan != best.Plan && v > second) second = v;
            }
            if (best == null || top < 0.84 || top - second < 0.05) return null;
            if ((t.EndsWith("ma") || t.EndsWith("me")) && !best.Compact.EndsWith(t.Substring(t.Length - 2))) return null;                      // perhaps "kaydırma": do not
            foreach (var w in l) if (w.Plain.Length > 2 && Phrases.Vocabulary.Contains(w.Plain) && best.Compact.IndexOf(w.Plain, StringComparison.Ordinal) < 0) return null;       // a word we know was said, and it says something else
            return new Part { Plan = best.Plan, Complete = best.Complete, Text = best.Text, Guessed = true };
        }
        /// <summary>Cheap test before the real comparison: too many letters without a partner cannot reach the threshold.</summary>
        static bool Differs(string a, string b)
        {
            var n = new int[128]; int odd = 0; foreach (char c in a) if (c < 128) n[c]++; else return false; foreach (char c in b) if (c < 128) n[c]--; else return false;
            foreach (int k in n) if (k > 0) odd += k; return odd > 0.2 * Math.Max(a.Length, b.Length) + 1;
        }

        static readonly string[] nouns = { "dugmesine", "butonuna", "tusuna", "sekmesine", "kutusuna", "simgesine", "baglantisina", "ayarlarini", "uygulamasini", "programini", "penceresini", "menusune" };
        /// <summary>Puts misheard verbs and button words right. null when the last word is no verb in any reading.</summary>
        List<Word> Repair(List<Word> l)
        {
            l = new List<Word>(l); var last = l[l.Count - 1]; string p = last.Plain, verb = MeantVerb(p);
            if (verb == null && l.Count == 1 || verb == null && p.Length > 6) foreach (var end in new[] { "kapat", "kopat", "copat", "ac" }) if (p.EndsWith(end, StringComparison.Ordinal) && p.Length - end.Length >= 4)
                { l[l.Count - 1] = Word.As(last, p.Substring(0, p.Length - end.Length)); l.Add(Word.As(last, end == "ac" ? "ac" : "kapat")); guessed = true; break; }                 // "chromeuaç"
            if (verb != null && verb != p) { l[l.Count - 1] = Word.As(last, verb); guessed = true; }
            for (int i = 0; i < l.Count - 1; i++) for (int k = 1; k <= 3 && i + k < l.Count; k++)
            {
                string t = Tight(Cut(l, i, k)); if (t.Length < 6) continue; bool clear = false; for (int j = i; j < i + k; j++) clear |= Array.IndexOf(nouns, l[j].Plain) >= 0; if (clear) continue; string best = null; double top = 0.82;
                foreach (var n in nouns) { double v = Math.Abs(n.Length - t.Length) > 2 ? 0 : TextTools.Similarity(t, n); if (v > top) { top = v; best = n; } }
                if (best != null && i > 0) { var w = Word.As(l[i], best); w.End = l[i + k - 1].End; w.TextEnd = l[i + k - 1].TextEnd; l.RemoveRange(i, k); l.Insert(i, w); guessed = true; break; }
            }
            return l;
        }
        /// <summary>Only sounds that are typical for the small model. "kapak" or "ilaç" stay what they are.</summary>
        static string MeantVerb(string p)
        {
            if (Phrases.TurkishVerbs.Contains(p)) return p;
            if (Is(p, "nac niac inac yiac iac uac unac nuac yuac hac ach acc")) return "ac"; if (Is(p, "bass baas basi")) return "bas";
            if (p.Length >= 5 && p.Length <= 7 && "kcgq".IndexOf(p[0]) >= 0 && "aeo".IndexOf(p[1]) >= 0 && "pb".IndexOf(p[2]) >= 0) { int i = 3; if (i < p.Length && (p[i] == 'p' || p[i] == 'b')) i++; if (i < p.Length && "aeo".IndexOf(p[i]) >= 0) { i++; if (i < p.Length && "td".IndexOf(p[i]) >= 0 && (i == p.Length - 1 || (i == p.Length - 2 && p[i + 1] == p[i]))) return "kapat"; } }
            if (Is(p, "tikle tikila dikla tiklat tikta tiklaa")) return "tikla"; if (Is(p, "gaydir kaydr kaydur kaidir")) return "kaydir";
            return null;
        }
    }
}
