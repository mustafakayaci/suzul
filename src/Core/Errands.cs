// Commands for later: at a time ("her sabah 9'da iş modunu aç") or when something that is watched has finished ("render bitince ... kapat").
// Four parts: which sentences can wait, the times of the timers that carry a command, who carries them out, and the assistant's share of it.
//
// Nobody may be looking when the time comes. So only plain commands wait, a card says it 5 seconds before, typing and full screen are not disturbed,
// and what has to be asked is asked when the sentence is said.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Suzul
{
    /// <summary>A command that is carried out later. Only its words are kept; they are understood again when the time has come.</summary>
    internal sealed class Errand
    {
        public string Words;
        public string Agreed;                    // its plan, when that has to be asked about; the question comes at once and not in an empty room
        public bool Claude;                      // Claude has to do it, so it has to be connected then

        // Words of timers and of managing things; "10 dakika sonra zamanlayıcı kur" is no command to put off.
        static readonly Regex Other = new Regex(@"(?<![\p{L}\p{N}])(hatirlat\w*|uyandir\w*|uyar\w*|haber(dar)? (ver|et)\w*|zamanlayici\w*|alarm\w*|sayac\w*|geri sayim|remind\w*|timer\w*|wake|countdown|sil|unut|iptal|rutin\w*|dedigimde|deyince|izle\w*|watch\w*|dikte\w*|dictation)(?![\p{L}\p{N}])", RegexOptions.CultureInvariant);

        /// <summary>null: this is no command that is known here, or none that can wait.</summary>
        public static Errand Of(string words, Intents intents, IntentContext context)
        {
            words = (words ?? "").Trim(); if (words.Length < (Han.In(words) ? 2 : 3) || words.Length > 200 || words.IndexOfAny(new[] { '\n', '\r', '|' }) >= 0 || Other.IsMatch(TextTools.Norm(Foreign.EnglishOr(words)))) return null;
            // A program that is to be closed then need not be open now, and what is on the screen now says nothing about then.
            var c = new IntentContext { Apps = context.Apps, Now = context.Now, Due = true }; c.WindowNames = delegate { var l = new List<string>(context.WindowNames() ?? new List<string>()); foreach (AppEntry a in context.Apps ?? new List<AppEntry>()) if (!l.Contains(a.Name)) l.Add(a.Name); return l; };
            IntentResult r = intents.Resolve(words, c); if (!r.IsLocal && context.Source == InputSource.Voice) { c.Source = InputSource.Voice; r = intents.Resolve(words, c); if (r.Heard != null) words = r.Heard; }
            if (r.Instead != null) return new Errand { Words = words, Claude = true };
            if (r.Plan != null) return CanWait(r.Plan) && !Question.IsMatch(TextTools.Norm(words)) && !Question.IsMatch(TextTools.Norm(Foreign.EnglishOr(words))) ? new Errand { Words = words, Agreed = Instant.Asks(r.Plan) ? r.Plan : null } : null;
            return r.Act != null && OpensOrHalves.IsMatch(TextTools.Norm(words)) ? new Errand { Words = words } : null;
        }
        static readonly Regex Question = new Regex(@"(?<![\p{L}])(nasil|ne|nedir|nerede|kac|neden|kim|var|yok|mi|mu|durumu|weather|forecast)( olacak| olur| acaba)?$|^(what|how|where|when|which|who|weather|will|is (it|there|the|my)|are (there|we)|do i|wie|was|wo|wer|wann|warum|welche[rsnm]?|wetter|regnet)(?![\p{L}])|天气|什么|怎么|多少|几点", RegexOptions.CultureInvariant);      // "yarın hava nasıl" wants an answer now
        static readonly Regex OpensOrHalves = new Regex(@" ac$|^open |yari|\bhalf\b|\bhalve\b", RegexOptions.CultureInvariant);      // a file, and "sesi yarıya indir"

        /// <summary>Only steps that do not depend on what happens to be in front: no typing, no clicks, no shortcuts for the window.</summary>
        internal static bool CanWait(string plan)
        {
            bool aimed = false; foreach (string s in plan.Split('\n'))
            {
                int i = s.IndexOf(':'); string op = i < 0 ? s : s.Substring(0, i), a = i < 0 ? "" : s.Substring(i + 1).Trim();
                if (op == "open" && Safety.IsBlockedApp(a)) return false; if (op == "open" || op == "target") { aimed = true; continue; } if (op == "close" || op == "arrange" || op == "note" || op == "remind" || op == "say") continue;
                if (op == "window" && (aimed || a == "desktop" || a == "all") || op == "system" && a != "save-as" || op == "key" && OfSound(a)) continue; return false;
            }
            return true;
        }
        static bool OfSound(string key) { return key.StartsWith("volume", StringComparison.Ordinal) || key == "mute" || key == "unmute" || key == "pause" || key == "play" || key.StartsWith("next", StringComparison.Ordinal) || key.StartsWith("previous", StringComparison.Ordinal); }
        /// <summary>It takes nothing away from somebody who types or watches a film. "play" may open a player.</summary>
        internal static bool IsCalm(string plan)
        {
            foreach (string s in (plan ?? "?").Split('\n')) if (!(s.StartsWith("system: ", StringComparison.Ordinal) && s != "system: save-as" || s.StartsWith("key: ", StringComparison.Ordinal) && OfSound(s.Substring(5)) && s != "key: play" || s.StartsWith("say: ", StringComparison.Ordinal) || s.StartsWith("remind: ", StringComparison.Ordinal))) return false; return true;
        }
        /// <summary>All of it, for a question: nobody can say yes to words that were left out. Without invisible signs.</summary>
        public static string Whole(string words) { return Settings.Quote(FileFinder.Shown(words, 200)); }
        public static string Quoted(string words) { return Settings.Quote(words.Length > 80 ? words.Substring(0, 79) + "…" : words); }
    }

    /// <summary>What the steps "later:" and "watch:" would set up. Words: the command in it, null when there is none.</summary>
    public sealed class PutOff { public string Words, Question; public bool MustAsk; public Func<string> Do; }

    // ==================================================================================================================

    public sealed partial class Timers
    {
        const int LeadSeconds = 5;
        /// <summary>Set by the intents: the words of a command that can wait, or null.</summary>
        internal Func<string, IntentContext, Errand> Errands;
        /// <summary>A command is due in a few seconds. Raised on the timer's own thread. Without a listener it is told like a reminder.</summary>
        internal event Action<TimerItem> Time;
        internal Func<bool> Connected = delegate { return true; };

        /// <summary>Told like a reminder that is due, and told again when nobody was at the computer.</summary>
        internal void News(string text)
        {
            bool away = Idle() > 120000; lock (gate) { if (closed) return; if (away) { unseen.Add(new TimerItem { Kind = "news", Text = text, Repeat = "", Rang = true, Due = utcNow() }); while (unseen.Count > Most) unseen.RemoveAt(0); Keep(); Monitor.PulseAll(gate); } }
            var tell = Due; if (tell != null) Tell(tell, text, false);
        }
        void Begin(List<TimerItem> run) { var t = Time; foreach (TimerItem i in run) try { t(i); } catch (Exception e) { ErrorLog.Write("timers", e); } }
        /// <summary>When something was last set or listed; the newest of the timers and the watches is what "vazgeç" means.</summary>
        internal long TalkedAt { get { lock (gate) return talkedAt; } }

        /// <summary>"Yarın 8'de Spotify'ı aç", "sesi 10 dakika sonra kıs": a time in one piece, and the rest is a command. null: it is not.</summary>
        Setting Later(List<Word> l, string source, IntentContext context)
        {
            int n = l.Count; if (Errands == null || n < 2 || n > 30 || Polite.Quotes(l)) return null; var whole = TimeWords.Read(l, context.Now, false); if (!whole.Any && !whole.Wrong && !whole.Unclear) return null;
            for (int size = Math.Min(n - 1, 10); size > 0; size--) for (int from = 0; from + size <= n; from++)
            {
                var t = TimeWords.Read(l.GetRange(from, size), context.Now, false); if (t.Over && t.Left.Count == 0) { if (Rest(l, from, size, source, context) == null) continue; return Hint(Settings.L("Bugün o saat geçti. Yarın için söyleyebilirsin.", "That time is over today. You can say it for tomorrow."), false); }
                if (t.Wrong || !t.Any || t.Left.Count > 0 || t.Loose || t.In != null && !t.Later || l[from].Plain == "by" && size == 2) continue; Errand e = Rest(l, from, size, source, context); if (e == null || from > 0 && Searches(l, from + size)) continue;
                if (t.NoHour) return Ask(Settings.L("Saat kaçta? “8'de” gibi söyleyebilirsin.", "At what time? For example: “at 8 am”."));
                return new Setting { Kind = "command", Text = e.Words, Errand = e, Seconds = t.In == null ? 0 : (long)Math.Round(t.In.Value.TotalSeconds), At = t.At, Repeat = t.Repeat, Complete = true };
            }
            return null;
        }
        /// <summary>"YouTube'da saat 9 haberlerini aç", "search google for flights tomorrow at 8": the time belongs to what is looked for, unless it stands right before the verb.</summary>
        static bool Searches(List<Word> l, int behind)
        {
            string first = l[0].Plain, last = l[l.Count - 1].Plain; if (first == "search" || first == "google" || first == "find" || first == "look") return true; if (behind >= l.Count - 1) return false;
            return last == "ara" || last == "arat" || last == "bul" || l.Exists(delegate(Word w) { return w.Stem == "youtube" && w.Ending.Length == 2 || w.Plain == "youtubeda" || w.Plain == "youtubedan" || w.Plain == "googleda"; });
        }
        /// <summary>The command around the time. What stands before an "and" or a comma is a command of its own that is not put off.</summary>
        Errand Rest(List<Word> l, int from, int size, string source, IntentContext context)
        {
            for (int i = 0; i < from; i++) if (l[i].Break || Phrases.Joiners.Contains(l[i].Plain)) return null; var rest = l.GetRange(0, from); rest.AddRange(l.GetRange(from + size, l.Count - from - size));
            while (rest.Count > 1 && (rest[0].Plain == "to" || rest[0].Plain == "then")) rest.RemoveAt(0); return Errands(Words(rest, source), context);
        }
        static readonly HashSet<string> englishWords = Phrases.Set("open close run start play turn lock set put mute at every tomorrow the my mode");
        static bool IsEnglish(List<Word> l) { foreach (Word w in l) if (englishWords.Contains(w.Plain)) return true; return false; }

        string When(Setting s) { return s.Repeat != "" ? Upper(Often(new TimerItem { Repeat = s.Repeat, Seconds = s.Seconds, Wall = s.At == null ? null : s.At.Value.ToString(WallFormat, CultureInfo.InvariantCulture) })) : Upper(Moment(s.At ?? Local(utcNow().AddSeconds(s.Seconds)))); }
        static string AskOnce(string when, string words) { return when + Settings.Colon + Errand.Whole(words) + Settings.L("\nO zaman yeniden sormadan yapayım mı?", "\nShall I do it then without asking again?"); }
        string Put(Setting s)
        {
            string t = Add("command", s.Text, s.Seconds, s.At, s.Repeat, s.Errand.Agreed); return s.Errand.Claude && !Connected() ? t + Settings.L("\nBunun için o sırada " + BrainNames.Within + " bağlı olmalı.", "\n" + BrainNames.Now + " has to be connected at that time for this.") : t;
        }
        IntentResult Planned(Setting s)
        {
            if (s == null) return null; if (s.Errand == null) return s.Asks ? null : Helpers.Say(s.Reply, s.Complete);
            return new IntentResult { Complete = true, Act = delegate(ActContext c) { return Helpers.Say(s.Errand.Agreed != null && !c.Ask(AskOnce(When(s), s.Text)) ? Settings.L("Tamam, kurmadım.", "OK, I did not set it.") : Put(s), true); } };
        }

        /// <summary>The same as a step of a plan, for "Chrome'u aç ve 10 dakika sonra sesi kıs"; null when it is no such thing.</summary>
        internal string LaterStep(List<Word> l, string source, IntentContext context)
        {
            var s = Later(Polite.Strip(l), source, context); if (s == null || s.Errand == null) return null;
            return "later: " + (s.At == null ? (s.Repeat == "every" ? "every " : "") + s.Seconds + " seconds" : s.At.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + (s.Repeat == "" ? "" : " " + s.Repeat)) + " | " + s.Text;
        }
        /// <summary>The step "later: 10 minutes | command", with the times of "remind:".</summary>
        internal PutOff Postpone(string step, Errand understood)
        {
            int bar = step.IndexOf('|'); string time = (bar < 0 ? step : step.Substring(0, bar)).Trim(), words = bar < 0 ? "" : step.Substring(bar + 1).Trim(); DateTime d, now = Local(utcNow()); var m = stamp.Match(time); Setting s = null;
            if (words.Length < 2 || words.Length > 200) throw new PlanException("later needs 'time | command', the command in the words of the user");
            if (m.Success && DateTime.TryParseExact(m.Groups[1].Value + " " + m.Groups[2].Value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) { if (d <= now) throw new PlanException("that time is over; it is " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)); s = new Setting { At = d, Repeat = m.Groups[3].Value }; }
            else { var l = Word.Read(time); var t = l == null || l.Count == 0 ? null : TimeWords.Read(l, now, false); if (t == null || t.Wrong || !t.Any || t.Left.Count > 0) throw new PlanException("later needs a time as in remind: '10 minutes | command' or '" + now.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 09:00 | command'"); s = new Setting { Seconds = t.In == null ? 0 : (long)t.In.Value.TotalSeconds, At = t.At, Repeat = t.Repeat }; }
            s.Kind = "command"; s.Text = words; s.Errand = understood ?? new Errand { Words = words, Claude = true };
            return new PutOff { Words = words, MustAsk = s.Errand.Agreed != null, Question = AskOnce(When(s), words), Do = delegate { return Put(s); } };
        }
    }

    // ==================================================================================================================

    /// <summary>One command on its way through the assistant.</summary>
    internal sealed class DueWork
    {
        public string Words, Agreed; public int LeadMs; public Func<long> Clock; public volatile bool Started;
        public StatusKind Kind; public string Text = "", Outcome = ""; readonly ManualResetEvent over = new ManualResetEvent(false);
        public void End(StatusKind kind, string text, string outcome) { Kind = kind; Text = text; Outcome = outcome; over.Set(); }
        public bool Wait(int ms) { return over.WaitOne(ms); }
    }

    /// <summary>Carries out commands whose time has come, one after the other. Its thread lives only while there are some.</summary>
    public sealed class Errands : IDisposable
    {
        sealed class Item { public string Words, Agreed; public long At; }
        internal Func<string, IntentResult> Known = delegate { return new IntentResult(); };
        internal Func<bool> Busy = delegate { return false; }, Connected = delegate { return false; }, Full = FullScreen;
        internal Func<DueWork, bool> Begin = delegate { return false; };
        internal Func<string, Func<bool>, bool> Ask = delegate { return false; };
        internal Func<long> Idle = Native.IdleMs;
        internal Action<string> News = delegate { };
        internal Action Signal = delegate { };                     // a soft sound with the notice
        internal int LeadMs = 5000, PatienceMs = 60000, PauseMs = 2500, BusyMs = 300000, LookMs = 250;
        internal Func<long> Clock = delegate { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; };
        internal const int SleptMs = 30000;                        // nobody waits that long between two looks: the computer slept, and what was due before that is missed
        internal const string AsleepBefore = "STOPPED: the computer was asleep when it was due", TakenOver = "STOPPED: the user added something"; internal static string Slept { get { return Settings.L("Bilgisayar uykudaydı", "The computer was asleep"); } }

        readonly object gate = new object(); readonly Queue<Item> queue = new Queue<Item>(); bool running, closed;

        /// <summary>agreed: the plan the user said yes to in advance, else null.</summary>
        public void Give(string words, string agreed)
        {
            lock (gate) { if (closed) return; queue.Enqueue(new Item { Words = words, Agreed = agreed, At = Clock() }); if (running) return; running = true; looked = Clock(); }
            new Thread(Work) { IsBackground = true, Name = "Suzul errands" }.Start();
        }
        void Work()
        {
            while (true)
            {
                Item i; lock (gate) { if (closed || queue.Count == 0) { running = false; return; } i = queue.Dequeue(); }
                try { Do(i); } catch (Exception e) { ErrorLog.Write("errands", e); News(Errand.Quoted(i.Words) + Settings.L(" yapılamadı: ", " could not be done: ") + e.Message); }
            }
        }

#if MAC
        static bool FullScreen() { return Native.Has(Native.GetForegroundWindow(), Native.FullScreen); }
#else
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        /// <summary>A film, a game or slides fill the screen: Windows itself holds its notices back then.</summary>
        static bool FullScreen() { int s; return SHQueryUserNotificationState(out s) == 0 && (s == 2 || s == 3 || s == 4); }
#endif

        bool Closed { get { lock (gate) return closed; } }
        bool slept; long woke = long.MinValue, looked;
        /// <summary>The computer slept since the last look. Everything that was given before that is missed, also what stood in line.</summary>
        bool Gap() { long now = Clock(); bool gap = now - looked > SleptMs; looked = now; if (gap) woke = now; return gap; }
        /// <summary>Waits until this is true; false when the time is over or the computer slept meanwhile.</summary>
        bool Until(Func<bool> yes, int ms) { long from = Clock(); while (true) { if (Gap()) { slept = true; return false; } if (Closed) return false; if (yes()) return true; if (looked - from >= ms) return false; Thread.Sleep(LookMs); } }
        void Missed(string x) { News(x + Settings.L(" yapılmadı, vaktinde bilgisayar uykudaydı.", " was not done, the computer was asleep at that time.")); }

        void Do(Item i)
        {
            slept = false; string x = Errand.Quoted(i.Words); Gap(); if (i.At < woke) { Missed(x); return; } IntentResult known = Known(i.Words); bool local = known.IsLocal && known.Instead == null, asked = false;
            if (!local && !Connected()) { News(Settings.L("Vakti geldi ama " + x + " için " + BrainNames.Within + " gerekiyor, o da bağlı değil. Yapmadım.", "It was time for " + x + ", but that needs " + BrainNames.Within + ", which is not connected. I did not do it.")); return; }
            // Keys or clicks for whatever is in front by now: a routine that changed since, or a plan from the memory. Nobody expects them at this moment.
            bool blind = known.Plan != null && known.Lesson == null && !Errand.CanWait(known.Plan) && !known.Plan.StartsWith("open:", StringComparison.Ordinal) && !known.Plan.StartsWith("target:", StringComparison.Ordinal);
            if (blind || !(known.Plan != null && Errand.IsCalm(known.Plan)) && !Until(delegate { return Idle() >= PauseMs && !Full(); }, PatienceMs))
            {
                if (Closed) return; if (slept) { Missed(x); return; } if (!Ask(Settings.L("Vakti geldi: " + x + "\nŞimdi yapayım mı?", "It is time: " + x + "\nShall I do it now?"), delegate { return Closed; })) { if (!Closed) News(x + Settings.L(" yapılmadı, senden onay gelmedi.", " was not done, you did not say yes.")); return; } asked = true; looked = Clock();
            }
            for (int tries = 0; tries < 4; tries++)
            {
                if (!Until(delegate { return !Busy(); }, BusyMs)) { if (slept) Missed(x); else if (!Closed) News(x + Settings.L(" yapılmadı, başka bir iş sürüyordu.", " was not done, something else was running.")); return; }
                var w = new DueWork { Words = i.Words, Agreed = i.Agreed, Clock = Clock, LeadMs = asked ? 0 : LeadMs }; if (!Begin(w)) { Thread.Sleep(LookMs); continue; } if (!asked) Signal();
                while (!w.Wait(500)) { Gap(); if (Closed) return; } Gap();
                if (!w.Started && w.Outcome.StartsWith("STOPPED: the user gave", StringComparison.Ordinal)) continue;         // a command of the user came first; this one follows it
                if (w.Kind == StatusKind.Done || w.Outcome.StartsWith("STOPPED: the user stopped", StringComparison.Ordinal) || w.Outcome.StartsWith("CLOSED", StringComparison.Ordinal) || w.Outcome == TakenOver) return; if (w.Outcome == AsleepBefore) { Missed(x); return; }
                bool refused = w.Outcome.StartsWith("STOPPED: the user did not", StringComparison.Ordinal); if (refused && Idle() < 30000) return;       // somebody was there and said no
                News(refused ? x + Settings.L(" yapılmadı, senden onay gelmedi.", " was not done, you did not say yes.") : x + Settings.L(" yapılamadı: ", " could not be done: ") + w.Text); return;
            }
            News(x + Settings.L(" yapılmadı, araya başka işler girdi.", " was not done, other things came first."));
        }

        public void Dispose() { lock (gate) { closed = true; queue.Clear(); } }

        /// <summary>Connects what is done later with the parts that do it.</summary>
        internal static void Connect(Helpers h, Assistant a, Hands hands, IEyes eyes, Intents intents, Func<string, Func<bool>, bool> confirm, Action signal)
        {
            Errands e = h.Errands; e.Known = a.Foresee; e.Busy = delegate { return a.Busy || h.Learner != null && h.Learner.Watching; };      // what comes by itself is no part of a job that is being shown
            e.Connected = h.Timers.Connected = delegate { return a.BrainConnected; }; e.Begin = a.Begin; e.Ask = confirm; e.Signal = signal;
            h.Watch.Look.Target = delegate { return eyes.Target; }; h.Watch.Look.WindowsOf = eyes.Windows; hands.KeepsRunning = delegate { return h.Watch.Any; };
            hands.Postpone = delegate(string op, string what)
            {
                int bar = what.IndexOf('|'); var c = new IntentContext { Apps = hands.Apps, WindowNames = eyes.OpenWindowNames }; Errand known = bar < 0 ? null : Errand.Of(what.Substring(bar + 1), intents, c); return op == "later" ? h.Timers.Postpone(what, known) : h.Watch.Postpone(what, known);
            };
        }
    }

    // ==================================================================================================================

    public sealed partial class Assistant
    {
        /// <summary>A command whose time has come. False: something else is being done. It never pushes a command of the user aside.</summary>
        internal bool Begin(DueWork due)
        {
            IntPtr window = CurrentWindow();
            lock (gate)
            {
                if (closing || current != null) return false; if (draft != null) { Drop(draft, "STOPPED: something else has to be done first."); draft = null; }
                wanted = null; lastDraft = ""; lastRepeatable = null; current = new Command { Words = due.Words, Norm = TextTools.Norm(due.Words), Source = InputSource.Typed, Window = window, Since = Now, Due = due }; Changed();
            }
            Began(window); Flush(); return true;
        }

        /// <summary>What a command whose time has come would do.</summary>
        internal IntentResult Foresee(string words)
        {
            var r = Resolve(words, InputSource.Typed, CurrentWindow(), true); if (r.IsLocal || !Settings.Current.Memory) return r; string plan = Recall(words, SafeProgram(CurrentWindow())); return plan == null ? r : new IntentResult { Plan = plan, Complete = true };
        }

        /// <summary>The last seconds in which it can still be stopped, like everything that runs: with Esc, "vazgeç" or "dur". False: it was stopped.</summary>
        bool Countdown(Command c)
        {
            DueWork d = c.Due; if (d.LeadMs > 0)
            {
                string text = Settings.L("Birazdan yapıyorum: " + Errand.Quoted(d.Words) + "\nİstemiyorsan Esc'e bas ya da “vazgeç” de.", "Doing this in a moment: " + Errand.Quoted(d.Words) + "\nPress Esc or say “never mind” to stop it.");
                long from = d.Clock(), last = from;          // before the notice: a sleep right behind it counts as well
                lock (gate) { Reply(c, text, null); if (c.Stage != Stage.Over && Settings.Current.SpeakReplies) { string s = AnswerText.Spoken(Settings.L("Birazdan yapıyorum: ", "Doing this in a moment: ") + d.Words); outbox.Enqueue(delegate { speaker.Say(s); }); } }
                Show(c, StatusKind.Working, Settings.L("Birazdan: " + d.Words + " · Esc: vazgeç", "In a moment: " + d.Words + " · Esc: stop")); while (last - from < d.LeadMs && !c.Stopped) { Thread.Sleep(20); long t = d.Clock(); if (t - last > Errands.SleptMs) { lock (gate) Finish(c, StatusKind.Warning, Errands.Slept, Errands.AsleepBefore, null); return false; } last = t; }
            }
            lock (gate) { if (c.Stage == Stage.Over) return false; d.Started = true; c.Window = IntPtr.Zero; c.Clock = Stopwatch.StartNew(); }
            IntPtr now = CurrentWindow(); c.Window = now; PointAt(c); c.Program = SafeProgram(now); return true;
        }
    }

    public sealed partial class Hands
    {
        /// <summary>Set by the program: "later" or "watch", and what stands behind it.</summary>
        internal Func<string, string, PutOff> Postpone;
        void PutOff(string op, string what)
        {
            if (Postpone == null) throw new PlanException(op + " is not available"); PutOff p = Postpone(op, what);
            // The words of the user are their own yes. Anything Claude worded itself is shown first, because it will run when nobody looks.
            bool own = p.Words == null || p.Words.Length > 3 && AreIn(p.Words, context.Words); if (p.MustAsk || !own) Ask(p.Question, p.Question, "doing this later");
            string said = p.Do(); Report(said, said);
        }
        /// <summary>The same words in a row. "Premiere'i kapat" is not in "Premiere'i kapatma", and what stands behind a "don't" is no wish.</summary>
        internal static bool AreIn(string words, string said)
        {
            Func<string, string> flat = delegate(string s) { return " " + Regex.Replace(TextTools.Norm(s).Replace("'", ""), @"[^\p{L}\p{N}]+", " ").Trim() + " "; }; string all = flat(said), w = flat(words);
            return w.Length > 2 && all.IndexOf(w, StringComparison.Ordinal) >= 0 && all.IndexOf(" dont ", StringComparison.Ordinal) < 0 && all.IndexOf(" do not ", StringComparison.Ordinal) < 0 && all.IndexOf(" never ", StringComparison.Ordinal) < 0;
        }
    }
}
