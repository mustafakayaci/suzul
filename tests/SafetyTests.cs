// Where the parts meet: what waits for its time must not mean something else by then, a yes is only given to what was shown, and what was copied
// or read for the user alone reaches nobody else. The rules of single parts are tested beside them. Nothing here touches the real desktop.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public static class SafetyTests
    {
        static readonly IntPtr Main = new IntPtr(0x111); static string folder;

        public static void Run(Check c)
        {
            Settings s = Settings.Current; string language = s.Language; bool card = s.AnswerCard, speak = s.SpeakReplies; folder = Path.Combine(Settings.Home, "safety");
            try { s.Language = "tr"; s.AnswerCard = true; s.SpeakReplies = false; Waiting(c); Changed(c); Words(c); Shown(c); Private(c); Status(c); Letters(c); Lessons(c); }
            finally { s.Language = language; s.AnswerCard = card; s.SpeakReplies = speak; }
        }
        static bool Until(Func<bool> done) { var s = Stopwatch.StartNew(); while (!done()) { if (s.ElapsedMilliseconds > 5000) return false; Thread.Sleep(2); } return true; }

        // ---------------------------------------------------------------- pretend parts

        sealed class FakeHands : IHands
        {
            public readonly List<string> Ran = new List<string>(); public List<AppEntry> Apps { get { return new List<AppEntry> { new AppEntry { Name = "Spotify", Id = "s" }, new AppEntry { Name = "Chrome", Id = "c" } }; } }
            public PlanResult Run(string plan, PlanContext x) { lock (Ran) Ran.Add(plan); return new PlanResult { Ok = true }; } public string All { get { lock (Ran) return string.Join("|", Ran.ToArray()); } }
        }
        sealed class FakeEyes : IEyes
        {
            public IntPtr Target { get { return Main; } set { } } public CaptureInfo LastCapture { get { return null; } } public List<UiElement> List(bool text) { return new List<UiElement>(); } public UiElement Find(string name, bool edit, int ms, Func<bool> c) { return null; } public string Describe() { return "WINDOW: Belge [notepad]"; }
            public byte[] Capture(int edge) { return null; } public List<IntPtr> Windows(string name) { return new List<IntPtr>(); } public List<string> OpenWindowNames() { return new List<string>(); } public bool IsUsable(IntPtr h) { return true; }
        }
        sealed class Shell : IShell
        {
            public readonly List<string> Log = new List<string>(); public bool Yes = true; public string All { get { lock (Log) return string.Join("|", Log.ToArray()); } } public int Asked { get { lock (Log) return Log.Count(delegate(string s) { return s.StartsWith("ask:", StringComparison.Ordinal); }); } } void Add(string s) { lock (Log) Log.Add(s); }
            public void Status(StatusKind k, string t) { Add(k + ": " + t); } public void Partial(string w) { } public void Level(double l) { } public void Activity(string s) { } public void Brain(bool b) { } public bool Confirm(string q, Func<bool> c) { Add("ask: " + q); return Yes; } public void Answer(string t, Rect? r) { Add("card: " + t); }
        }
        sealed class Mute : ISpeaker { public void Say(string t) { } public void Stop() { } }

        /// <summary>The parts as the program connects them, with pretended hands.</summary>
        sealed class Rig : IDisposable
        {
            public readonly Helpers H; public readonly Intents I; public readonly Assistant A; public readonly FakeHands Hands = new FakeHands(); public readonly Shell Shell = new Shell(); public string Program = "test"; public readonly List<string> News = new List<string>();
            public Rig()
            {
                string home = Path.Combine(folder, Guid.NewGuid().ToString("N").Substring(0, 8)); H = new Helpers(home); I = new Intents(H); A = new Assistant(new FakeEyes(), Hands, I, new PlanMemory(Path.Combine(home, "m.json")), Shell, new Mute()) { Foreground = delegate { return Main; }, ProgramOf = delegate { return Program; }, TitleOf = delegate { return "Belge"; } };
                Errands e = H.Errands; e.Known = A.Foresee; e.Busy = delegate { return A.Busy; }; e.Connected = delegate { return A.BrainConnected; }; e.Begin = A.Begin; e.Ask = Shell.Confirm; e.Idle = delegate { return 60000; }; e.Full = delegate { return false; }; e.News = delegate(string s) { lock (News) News.Add(s); }; e.LeadMs = 20; e.PatienceMs = 100; e.LookMs = 5; e.BusyMs = 3000;
            }
            public void Say(string words) { A.Submit(words, InputSource.Typed); Until(delegate { return !A.Busy; }); }
            public IntentResult Mean(string words) { var c = new IntentContext { Apps = Hands.Apps }; return I.Resolve(words, c); }
            public void Dispose() { A.Dispose(); H.Dispose(); }
        }

        // ---------------------------------------------------------------- what waits stands alone

        static void Waiting(Check c)
        {
            // "Geri al" means the volume now. In ten minutes the same words would press Ctrl+Z in whatever is in front.
            using (var r = new Rig())
            {
                r.Say("sesi kıs"); c.That(r.Mean("geri al").Plan != null && r.Mean("geri al").Plan.StartsWith("key: volume", StringComparison.Ordinal), "waiting: now it takes the volume back");
                foreach (string s in new[] { "10 dakika sonra geri al", "10 dakika sonra tekrarla", "10 dakika sonra tersini yap" }) { IntentResult x = r.Mean(s); c.That(x.Plan == null && x.Act == null, "waiting: no command for later: " + s); }
                c.That(r.Mean("10 dakika sonra sesi kıs").Act != null, "waiting: one that stands alone is");
            }
            // A program has its own words. They count for what is said now, not for what comes due while that program is in front.
            using (var r = new Rig())
            {
                var c1 = new IntentContext { Apps = r.Hands.Apps, Program = "adobe premiere pro", Title = "Adobe Premiere Pro" }; string here = r.I.Resolve("oynat", c1).Plan; c1.Due = true; string due = r.I.Resolve("oynat", c1).Plan; c.That(here != null && due != here, "waiting: a word of the program in front: " + here + " / " + due);
            }
            // An open question of a lesson is for the user, not for what comes by itself.
            using (var r = new Rig())
            {
                r.H.Learner = new Learner(r.H.Routines); r.H.Routines.Teach("rapor hazırla", new List<LessonStep> { new LessonStep { Do = "open: Chrome" }, new LessonStep { Do = "type: [Tarih] = 12.12.2026", Label = "Tarih", Ask = true } }); r.Say("rapor hazırla"); c.That(r.Shell.All.Contains("ne yazayım"), "waiting: the lesson asks: " + r.Shell.All);
                r.H.Errands.Give("Spotify'ı aç", null); Until(delegate { return r.Hands.All != ""; }); c.Equal("open: Spotify", r.Hands.All, "waiting: what is due is done and not typed into the box"); Until(delegate { return !r.A.Busy; }); r.Say("05.01.2027"); c.That(r.Hands.All.EndsWith("type: [Tarih] = 05.01.2027", StringComparison.Ordinal), "waiting: and the user's answer still counts: " + r.Hands.All);
            }
        }

        /// <summary>The words were harmless when they were put off, and are not when their time comes.</summary>
        static void Changed(Check c)
        {
            using (var r = new Rig())
            {
                r.Say("not modu dediğimde kaydet"); c.That(r.H.Routines.Find("not modu") != null, "changed: the routine is there: " + r.Shell.All); lock (r.Hands.Ran) r.Hands.Ran.Clear(); r.Shell.Yes = false; r.H.Errands.Give("not modu", null); c.That(Until(delegate { return r.News.Count == 1; }) && r.Hands.All == "" && r.Shell.All.Contains("ask: Vakti geldi: “not modu”"), "changed: keys for whatever is in front are asked about: " + r.Hands.All + " " + string.Join("|", r.News.ToArray()));
                r.Shell.Yes = true; r.H.Errands.Give("not modu", null); c.That(Until(delegate { return r.Hands.All == "key: ctrl+s"; }), "changed: and done with a yes: " + r.Hands.All); Until(delegate { return !r.A.Busy; }); int asked = r.Shell.Asked;
                r.H.Errands.Give("Spotify'ı aç", null); Until(delegate { return r.Hands.All.EndsWith("open: Spotify", StringComparison.Ordinal); }); c.Equal(asked, r.Shell.Asked, "changed: what is certain needs no question");
            }
        }

        // ---------------------------------------------------------------- the yes

        /// <summary>The user's own words are the yes. Words that only look like them are not.</summary>
        static void Words(Check c)
        {
            foreach (string row in new[] { "sesi kapat|biraz sonra sesi kapat olur mu|yes", "Premiere'i kapat|render bitince premierei kapat|yes", "lock the computer|when it is done, lock the computer|yes", "Premiere'i kapat|render bitince Premiere'i kapatma|no", "sesi kapat|10 dakika sonra sesi kapatmayı unutma|no", "lock the computer|don't lock the computer when it is done|no", "lock the computer|do not lock the computer|no", "dosyayı sil|dosyayı silme, sakla|no", "Spotify'ı aç|birazdan müzik hazırla|no" })
            { string[] p = row.Split('|'); c.That(Hands.AreIn(p[0], p[1]) == (p[2] == "yes"), "words: [" + p[0] + "] in [" + p[1] + "]: " + p[2]); }
        }

        static void Shown(Check c)
        {
            // The end of a long command must not hide behind three dots, nor a part of it behind invisible signs.
            string end = "ve hepsini baskasi@ornek.com adresine gönder", all = "Not Defteri'ni aç, bugünün tarihini yaz, altına toplantı notlarını ekle, sonra masaüstüne kaydet " + end;
            using (var r = new Rig())
            {
                c.That(all.Length > 90 && all.Length <= 200, "shown: long enough for the test"); c.That(r.H.Timers.Postpone("10 minutes | " + all, null).Question.Contains(end), "shown: the whole command for later: " + r.H.Timers.Postpone("10 minutes | " + all, null).Question);
                c.That(r.H.Watch.Postpone("render | " + all, null).Question.Contains(end), "shown: the whole command for afterwards"); c.That(r.H.Timers.Postpone("10 minutes | sesi\u202E kapat\u200B", null).Question.Contains("“sesi kapat”"), "shown: without invisible signs");
            }
        }

        // ---------------------------------------------------------------- what stays with the user

#if !MAC
        static void Private(Check c)
        {
            var s = new ScreenSight(new FakeEyes(), delegate { return false; }, delegate { return new List<AppEntry>(); }); int asked = 0; bool? says = null; s.Announced = delegate { asked++; return says; }; IntPtr h = new IntPtr(5);
            c.That(!s.IsPrivate(h, "winword", "Belge") && asked == 0, "private: only browsers are asked"); c.That(s.IsPrivate(h, "msedge", "Banka - [InPrivate] - Microsoft Edge") && asked == 0, "private: the title is enough");
            c.That(!s.IsPrivate(h, "chrome", "Banka - Google Chrome") && !s.IsPrivate(h, "chrome", "Banka - Google Chrome") && asked == 1, "private: asked once in a while"); says = true; c.That(s.IsPrivate(new IntPtr(6), "chrome", "Banka - Google Chrome"), "private: Chrome tells it only when it is asked"); says = false; c.That(s.IsPrivate(new IntPtr(6), "chrome", "Başka sayfa - Google Chrome") && asked == 2, "private: and stays so");
        }
#else
        static void Private(Check c) { }
#endif

        /// <summary>The bridge tells the last status, and Claude could ask for it. Without the card a reply stands in the bar as a whole.</summary>
        static void Status(Check c)
        {
            Settings.Current.AnswerCard = false;
            try
            {
                using (var r = new Rig()) { r.H.Copies = new CopyHistory { Testing = true }; r.H.Copies.Add("gizli bir metin"); r.Say("kopyaladıklarımı göster"); c.That(r.Shell.All.Contains("gizli bir metin"), "status: the user sees it: " + r.Shell.All); c.That(!r.A.LastStatus.Contains("gizli"), "status: the bridge does not tell: " + r.A.LastStatus); }
            }
            finally { Settings.Current.AnswerCard = true; }
        }

        /// <summary>On YouTube a letter is a command, unless somebody writes a comment.</summary>
        static void Letters(Check c)
        {
            string t = "Bir film - YouTube - Google Chrome"; foreach (var f in new[] { new FocusInfo { Name = "Yorum ekleyin...", Id = "contenteditable-root" }, new FocusInfo { Kind = "combo", Name = "Ara" }, new FocusInfo { Kind = "edit", Name = "Adres çubuğu" } }) c.That(ProgramPacks.Writing("chrome", t, f) != null, "letters: not into " + f.Name);
            foreach (var f in new[] { new FocusInfo { Name = "YouTube Video Oynatıcı", Id = "movie_player" }, new FocusInfo { Kind = "button", Name = "Oynat" } }) c.That(ProgramPacks.Writing("chrome", t, f) == null, "letters: the player takes them: " + f.Name);
        }

        static void Lessons(Check c)
        {
            var run = new LessonRun("x", new List<LessonStep> { new LessonStep { Do = "open: found:0", File = @"C:\Users\biri\Desktop\maas.xlsx" }, new LessonStep { Do = "type: [Kime] = ayse@ornek.com" } }); string rest = run.Rest(0); c.That(!rest.Contains("maas") && !rest.Contains("biri") && !rest.Contains("ayse@") && rest.Contains("(e-mail "), "lesson: neither the path nor an address goes to Claude: " + rest);
        }
    }
}
