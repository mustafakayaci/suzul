using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Suzul
{
    public sealed class Settings
    {
        public string Language = Tongue.Usual;    // en, tr, de, zh: see Tongue.cs
        public string Mouse = "real";             // real: the real pointer glides and clicks; quiet: press through Windows without moving it
        public int GlideMs = 90;                  // 0..300
        public bool HandsFree = false;            // keep listening; false: listen only when asked
        public bool WakeName = false;             // hands-free: only sentences that begin or end with "Süzül" are commands, the others are dropped here
        public bool ListenOnStart = false;
        public bool SpeakReplies = false;
        public bool PrepareEarly = true;          // let Claude start while the user is finishing
        public bool Memory = true;
        public bool ProgramCommands = true;       // commands that only one program has, by its usual shortcuts ("buradan kes" in Premiere)
        public bool ReadPixels = true;            // OCR when a program exposes few elements
        public bool StartWithWindows = false;
        public string Model = "";                 // other Whisper model file; empty: the bundled one
        public bool AnswerCard = true;            // answers appear on a card in front of the screen; false: in the bar only
        public bool AnswerStays = false;          // the card stays until the user closes it; false: it goes after the time it takes to read
        public string BarAt = "top";              // where the bar stands until the user drags it: top or bottom centre of the main screen
        public string Character = "glider";       // who rides the line of the bar: glider, playful, minimal, ball (the plain ball without a face or things)
        public string Hat = "auto";               // the New Year hat: auto (15 December to 6 January), always, off
        public bool MoveWhileWaiting = true;      // small movements while the bar waits; false: it lies still until there is something to do
        public bool TimerSound = true;            // a soft system sound when a timer or reminder is due
        public bool TellUpdates = true;           // once a day Süzül looks on GitHub for a newer Süzül and says so, see Updates.cs
        public bool KeepCopies = true;            // the last texts the user copied stay in memory until Süzül closes, for "ondan önceki kopyaladığımı yapıştır"
        public string Brain = "claude";           // who thinks: claude (the user's own Claude app, which connects by itself), or a service that Süzül asks: chatgpt, openai, anthropic, gemini, openrouter, local
        public Dictionary<string, string> BrainModel = new Dictionary<string, string>();   // the model for each of these services; without one: the best of its list
        public List<string> BrainAgreed = new List<string>();       // services the user said yes to when asked whether the words may go there
        public string BrainAddress = "";          // of the model server on this PC; empty: the usual one of Ollama
        public string BrainRoute = "";            // how ChatGPT is asked: codex (through OpenAI's Codex program on this PC), direct (Süzül itself, after "Sign in with ChatGPT"); empty: Codex when it is there
        public string BrainCodex = "";            // the codex.exe the user chose; empty: the usual places
        public bool BrainFast = false;            // the quick way of Codex, which uses more of the plan
        public bool BrainCredits = false;         // Codex may go on with paid credits when the plan is used up
        public int BrainDailyLimit = 200;         // requests a day to services that are paid for by use; then Süzül stops asking and says so
        public List<string> BlockedPrograms = new List<string>();   // extra process names Süzül must not touch or show to Claude

        static readonly object gate = new object();
        static Settings current;
        public static event Action Changed;
        public static Settings Current { get { lock (gate) { if (current == null) current = Load(); return current; } } }

        /// <summary>SUZUL_HOME, else "data" beside the program when portable.txt is there, else .suzul in the user folder.
        /// Not AppData: Claude Desktop is a packaged app and may see a private copy of AppData, so the two would miss each other.</summary>
        public static string Home
        {
            get
            {
                string h = Environment.GetEnvironmentVariable("SUZUL_HOME"), here = AppDomain.CurrentDomain.BaseDirectory;
                if (string.IsNullOrEmpty(h)) h = File.Exists(Path.Combine(here, "portable.txt")) ? Path.Combine(here, "data") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".suzul");
                Directory.CreateDirectory(h); return h;
            }
        }
        static string FileName { get { return Path.Combine(Home, "settings.json"); } }
        static bool damaged;
        /// <summary>For the user, when the file could not be read: the list of blocked programs is gone then, and that must not stay unnoticed.</summary>
        public static string Problem { get { return Current == null || !damaged ? null : L("Ayarlar okunamadı, varsayılanlar geçerli. Engellediğin programlar varsa yeniden ekle.", "The settings could not be read, so the defaults are used. If you had blocked programs, add them again."); } }

        static Settings Load()
        {
            try { if (File.Exists(FileName)) { var s = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(FileName, Encoding.UTF8)); if (s != null) { s.Clean(); return s; } damaged = true; } }
            catch (Exception e) { damaged = true; ErrorLog.Write("settings", e); }
            if (damaged) try { File.Copy(FileName, FileName + ".bad", true); } catch (Exception e) { ErrorLog.Write("settings copy", e); }   // the next change writes over the file
            return new Settings();
        }
        void Clean()
        {
            if (!Tongue.Knows(Language)) Language = Tongue.Usual; if (Mouse != "quiet") Mouse = "real"; GlideMs = Math.Max(0, Math.Min(300, GlideMs));
            if (BarAt != "bottom") BarAt = "top";
            if (Hat != "always" && Hat != "off") Hat = "auto";
            if (Character != "playful" && Character != "minimal" && Character != "ball") Character = "glider";
            if (!BrainNames.IsDirect(Brain)) Brain = BrainNames.Claude; if (BrainModel == null) BrainModel = new Dictionary<string, string>(); if (BrainAgreed == null) BrainAgreed = new List<string>(); if (BrainAddress == null) BrainAddress = ""; if (BrainRoute != "codex" && BrainRoute != "direct") BrainRoute = ""; if (BrainCodex == null) BrainCodex = ""; BrainDailyLimit = Math.Max(1, Math.Min(100000, BrainDailyLimit));
            if (BlockedPrograms == null) BlockedPrograms = new List<string>(); if (Model == null) Model = "";
        }
        public void Save()
        {
            lock (gate) { Clean(); string t = FileName + ".tmp"; byte[] b = new UTF8Encoding(false).GetBytes(new JavaScriptSerializer().Serialize(this)); using (var f = File.Create(t)) { f.Write(b, 0, b.Length); f.Flush(true); } Secrets.Swap(t, FileName); }
            var c = Changed; if (c != null) c();
        }
        /// <summary>A text for the user: L("Türkçe", "English"). The other languages find theirs in lang/ by the English one.</summary>
#if MAC
        public static string L(string tr, string en) { string l = Current.Language; return MacWords.Of(l == "tr" ? tr : l == "en" ? en : Tongue.Of(l, en)); }
#else
        public static string L(string tr, string en) { string l = Current.Language; return l == "tr" ? tr : l == "en" ? en : Tongue.Of(l, en); }
#endif
        /// <summary>Dates, numbers and capitals in the language of the user.</summary>
        public static CultureInfo Culture { get { return Tongue.Culture(Current.Language); } }
        /// <summary>A name or a sentence of the user in the quotes of the language: “so”, „so“.</summary>
        public static string Quote(string s) { return Current.Language == "de" ? "„" + s + "“" : "“" + s + "”"; }
        /// <summary>The signs between texts that the program puts together. Chinese has its own.</summary>
        public static string Comma { get { return Current.Language == "zh" ? "、" : ", "; } }
        public static string Colon { get { return Current.Language == "zh" ? "：" : ": "; } }
        public static string Dot { get { return Current.Language == "zh" ? "。" : "."; } }
        /// <summary>Between two sentences.</summary>
        public static string Gap { get { return Current.Language == "zh" ? "" : " "; } }
        /// <summary>What stands behind a name in brackets: "render (Premiere Pro)".</summary>
        public static string Aside(string s) { return Current.Language == "zh" ? "（" + s + "）" : " (" + s + ")"; }
        public static string Close { get { return Current.Language == "zh" ? "）" : ")"; } }
        /// <summary>Day and month as they stand beside a time: "3 March", "3 Mart", "3. März".</summary>
        public static string DayMonth { get { return Current.Language == "en" ? DayFirst ? "d MMMM" : "MMMM d" : L("d MMMM", "MMMM d"); } }
        /// <summary>The same with the year, and with the weekday: "Wednesday, March 4, 2026", in Britain "Wednesday, 4 March 2026".</summary>
        public static string DayMonthYear { get { return Current.Language == "en" ? DayFirst ? "d MMMM yyyy" : "MMMM d, yyyy" : DayMonth + " yyyy"; } }
        public static string FullDate { get { return Current.Language == "en" ? "dddd, " + DayMonthYear : L("d MMMM yyyy dddd", "dddd, MMMM d, yyyy"); } }
        /// <summary>The region chosen in Windows. English is spoken in countries that write times and dates differently. The tests put their own here.</summary>
        internal static Func<CultureInfo> Region = delegate { return CultureInfo.CurrentCulture; };
        static bool DayFirst { get { CultureInfo r = Region(); return r.TwoLetterISOLanguageName == "en" && r.DateTimeFormat.MonthDayPattern.TrimStart().StartsWith("d", StringComparison.Ordinal); } }
        /// <summary>A time of day: "14:05", or "2:05 PM" for somebody who speaks English and whose Windows counts to twelve.</summary>
        public static string Clock(DateTime t) { return t.ToString(Current.Language == "en" && Region().DateTimeFormat.ShortTimePattern.IndexOf('h') >= 0 ? "h:mm tt" : "HH:mm", CultureInfo.InvariantCulture); }
    }
}
