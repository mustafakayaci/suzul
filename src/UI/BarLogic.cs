// Decisions of the bar that need no window: what is shown, history, when a question may be answered, where the bar stands.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;

namespace Suzul
{
    /// <summary>Earlier commands, Up and Down like in a console. Kept in memory only.</summary>
    public sealed class CommandHistory
    {
        readonly List<string> items = new List<string>();
        int at;
        string draft = "";
        const int Max = 100;

        public void Add(string words)
        {
            words = (words ?? "").Trim();
            if (words.Length > 0) { items.Remove(words); items.Add(words); if (items.Count > Max) items.RemoveAt(0); }
            at = items.Count; draft = "";
        }
        /// <summary>The previous command, or null when there is none. The text being written comes back with Down.</summary>
        public string Up(string now)
        {
            if (at == 0 || items.Count == 0) return null;
            if (at == items.Count) draft = now ?? "";
            return items[--at];
        }
        public string Down() { if (at >= items.Count) return null; at++; return at == items.Count ? draft : items[at]; }
    }

    /// <summary>One yes-or-no question. "No" unless the user clearly says yes, and nothing counts in the first moments.</summary>
    public sealed class Question
    {
        public const int GuardMs = 400, LimitMs = 60000;
        public readonly string Text; public bool Acts = true;          // Acts: a yes does something at once that may not be undone
        readonly System.Threading.ManualResetEventSlim done = new System.Threading.ManualResetEventSlim(false);
        readonly object gate = new object();
        long shown = -1;
        bool answered, yes;

        public Question(string text) { Text = text ?? ""; }
        public void Show(long now) { lock (gate) if (shown < 0) shown = now; }
        public bool Answered { get { lock (gate) return answered; } }
        public bool Yes { get { lock (gate) return answered && yes; } }

        /// <summary>A press of Yes, No or a key. False while it is too early to be meant for this question.</summary>
        public bool Press(bool wantsYes, long now) { lock (gate) { if (answered || shown < 0 || now - shown < GuardMs) return false; Close(wantsYes); return true; } }
        /// <summary>Stop, Esc from elsewhere, cancelled or timed out: always no, at once.</summary>
        public void Drop() { lock (gate) if (!answered) Close(false); }
        void Close(bool value) { answered = true; yes = value; done.Set(); }

        public double Left(long now) { lock (gate) return shown < 0 ? 1 : Math.Max(0, 1 - (now - shown) / (double)LimitMs); }
        public bool Wait(int ms) { return done.Wait(ms); }
        // The event has no kernel handle until someone waits on WaitHandle, which nobody does; it needs no Dispose.
    }

    /// <summary>The key that starts listening: Ctrl+Alt+S, or the next letter that is free.</summary>
    static class ListenKey
    {
        const string Letters = "SMDJKH";
        public static char Letter = 'S';
#if MAC
        public static string Text { get { return "⌃⌥" + Letter; } }
#else
        public static string Text { get { return Settings.L("Ctrl", "Ctrl") + "+Alt+" + Letter; } }
#endif

        /// <summary>Ctrl+Alt is AltGr, so a letter somebody writes with AltGr (Polish: AltGr+S) must stay theirs. False when none is free.</summary>
        public static bool Choose(Func<char, bool> writes, Func<char, bool> register)
        {
            foreach (char c in Letters) if (!writes(c) && register(c)) { Letter = c; return true; }
            Letter = Letters[0]; return false;
        }
    }

#if MAC
    /// <summary>The key that opens the bar: Control, Option and Space, or a letter when macOS uses that for changing the keyboard.</summary>
    static class OpenKey { public static string Letter = ""; public static string Text { get { return "⌃⌥" + (Letter.Length > 0 ? Letter : Settings.L("Boşluk", "Space")); } } }
#endif

    public enum BarForm { Rest, Open, Ask, Watch }      // Watch: at rest, but it says that it is watching

    /// <summary>Everything the bar knows, and what follows from it.</summary>
    public sealed class BarModel
    {
        public StatusKind Kind = StatusKind.Idle;
        public string Text = "", Partial = "";
        public bool Focused, Hover, Brain, MicOn, HasDraft, Greeting;
        public Question Asked;
        public ModelTrouble? Trouble;             // why a brain inside Süzül cannot answer; null: nothing known
        public WatchState Watch;                  // a job is being shown to Süzül; null: no. As long as it lasts the bar says so
        /// <summary>The kind of step that runs, Rest when nobody said; when it was said.</summary>
        public GlideAct Doing = GlideAct.Rest; public long DoingSince;
        public const int LookMs = 3000;
        public long Touched;                      // last time something happened
        public const int RestAfterMs = 4500;

        public static bool IsResult(StatusKind k) { return k == StatusKind.Done || k == StatusKind.Warning || k == StatusKind.Error; }
        public static bool IsRunning(StatusKind k) { return k == StatusKind.Thinking || k == StatusKind.Working || k == StatusKind.Asking; }

        /// <summary>How long a result stays: longer text needs more time to read.</summary>
        public static int StayMs(StatusKind k, string text)
        {
            int read = Math.Min(9000, Han.Length(text) * 55);
            return k == StatusKind.Done ? Math.Max(2500, 1500 + read) : k == StatusKind.Warning ? 4500 + read : 6500 + read;
        }

        /// <summary>A finished result goes back to rest by itself, unless the pointer is on it.</summary>
        public bool Expire(long now)
        {
            bool said = Kind == StatusKind.Idle && Text.Length > 0;                     // a short remark such as "Stopped"
            if (!IsResult(Kind) && !said || Hover || now - Touched < StayMs(said ? StatusKind.Done : Kind, Message)) return false;
            Kind = MicOn ? StatusKind.Listening : StatusKind.Idle; Text = ""; Touched = now - RestAfterMs; return true;
        }

        // What the bar showed before somebody began to speak; it comes back when the words end without a new status.
        StatusKind beforeKind = StatusKind.Idle; string beforeText = "";
        void BeginHearing() { if (Kind != StatusKind.Hearing) { beforeKind = Kind; beforeText = Text; } Kind = StatusKind.Hearing; }

        /// <summary>Something runs that Stop and Esc end, also while words are shown over it.</summary>
        public bool Running { get { return IsRunning(Kind == StatusKind.Hearing ? beforeKind : Kind); } }

        /// <summary>Counts every new status, so that the same answer given twice is still news.</summary>
        public int News { get; private set; }

        public void Set(StatusKind kind, string text)
        {
            if (kind == StatusKind.Hearing) BeginHearing(); else { Kind = kind; Partial = ""; }
            Text = (text ?? "").Trim(); News++; if (kind != StatusKind.Working && kind != StatusKind.Hearing) Doing = GlideAct.Rest;
        }

        /// <summary>A step begins. Words that mean nothing for the eye, such as "wait" and "say", leave the picture as it is.</summary>
        public void Begin(string step, long now) { GlideAct? a = ActOf(step); if (a.HasValue) { Doing = a.Value; DoingSince = now; } }

        /// <summary>From the word of a step to what is shown for it; null: no change.</summary>
        public static GlideAct? ActOf(string step)
        {
            switch (step)
            {
                case "type": case "replace": case "key": return GlideAct.Type;
                case "volume": case "media": return GlideAct.Media;
                case "click": case "double": case "right": case "hover": case "on": case "off": case "drag": return GlideAct.Click;
                case "draw": case "point": case "box": case "circle": case "note": return GlideAct.Draw;
                case "scroll": return GlideAct.Scroll;
                case "web": return GlideAct.Web;
                case "open": case "target": return GlideAct.Open;
                case "look": case "read": return GlideAct.Look;
                case "close": case "window": case "arrange": case "remind": case "system": case "later": case "watch": return GlideAct.Work;
                default: return null;
            }
        }

        /// <summary>What the character does. While Claude thinks, only a look at the screen is worth showing, and only for a moment.</summary>
        public GlideAct Act
        {
            get
            {
                if (Asked != null) return GlideAct.Ask;
                switch (Kind)
                {
                    case StatusKind.Listening: case StatusKind.Hearing: return GlideAct.Listen;
                    case StatusKind.Thinking: return Doing == GlideAct.Look ? GlideAct.Look : GlideAct.Think;
                    case StatusKind.Working: return Doing == GlideAct.Rest ? GlideAct.Work : Doing;
                    case StatusKind.Asking: return GlideAct.Ask;
                    case StatusKind.Done: return GlideAct.Done;
                    case StatusKind.Warning: return GlideAct.Warn;
                    case StatusKind.Error: return GlideAct.Error;
                    default: return GlideAct.Rest;
                }
            }
        }
        /// <summary>The look at the screen is over, Claude goes on thinking.</summary>
        public bool LookedEnough(long now) { if (Kind != StatusKind.Thinking || Doing != GlideAct.Look || now - DoingSince < LookMs) return false; Doing = GlideAct.Rest; return true; }

        public void Hear(string words)
        {
            if (words.Length > 0) { BeginHearing(); Partial = words; return; }
            if (Kind == StatusKind.Hearing) EndHearing();
        }
        void EndHearing() { Partial = ""; bool running = Running; Kind = running ? beforeKind : MicOn ? StatusKind.Listening : StatusKind.Idle; Text = running ? beforeText : ""; }

        public void SetMic(bool on, long now)
        {
            MicOn = on;
            if (on && Kind == StatusKind.Idle) { Kind = StatusKind.Listening; Text = ""; Touched = now; }
            if (!on && Kind == StatusKind.Hearing) EndHearing();
            if (!on && Kind == StatusKind.Listening) { Kind = StatusKind.Idle; Text = ""; }
        }

        public BarForm Form(long now)
        {
            if (Asked != null) return BarForm.Ask;
            bool quiet = Kind == StatusKind.Idle || Kind == StatusKind.Listening;
            return quiet && !Focused && (!Hover || Watch != null) && !HasDraft && now - Touched >= RestAfterMs ? Watch == null ? BarForm.Rest : BarForm.Watch : BarForm.Open;
        }

        /// <summary>Nothing the user has to see: over a film, or after "hide the bar", the window can go. Talk in the room does not bring it back.</summary>
        public bool MayHide(long now, bool handsFree)
        {
            return Form(now) == BarForm.Rest || handsFree && Watch == null && Asked == null && !Running && !Focused && !HasDraft && (Kind == StatusKind.Listening || Kind == StatusKind.Hearing || Kind == StatusKind.Idle && Text.Length == 0);
        }

        // The assistant ends a result with " · 0,4 sn · burada". That is a detail beside the message, not a part of it.
        static int DetailAt(string s)
        {
            int b = s.LastIndexOf(" · ", StringComparison.Ordinal), a = b < 2 ? -1 : s.LastIndexOf(" · ", b - 1, StringComparison.Ordinal);
            return a > 0 && char.IsDigit(s[a + 3]) && (s[b - 1] == 's' || s[b - 1] == 'n' || s[b - 1] == '秒') ? a : -1;
        }
        public string Message { get { int i = DetailAt(Text); return i < 0 ? Text : Text.Substring(0, i); } }
        /// <summary>Time and way of a good result, "" otherwise: beside a problem it would only be in the way.</summary>
        public string Detail { get { int i = Kind == StatusKind.Done ? DetailAt(Text) : -1; return i < 0 ? "" : Text.Substring(i + 3); } }

        // Neither a status nor a remark; listening is shown in the empty field.
        bool Calm { get { return Kind == StatusKind.Idle && Text.Length == 0 || Kind == StatusKind.Listening && !HasDraft; } }

        public bool ShowInput { get { return Asked == null && (Focused || HasDraft || Kind == StatusKind.Idle && Text.Length == 0); } }
        public string StatusText { get { return Kind == StatusKind.Hearing && Partial.Length > 0 ? Tail(Partial, 200) : Text.Length > 0 ? Message : Default(Kind); } }
        public string HintText { get { return Kind == StatusKind.Listening ? StatusText : Settings.L("Ne yapayım?", "What should I do?"); } }
        /// <summary>The line above the input shows a status, not the offer to connect.</summary>
        public bool StripIsStatus { get { return ShowInput && !Calm; } }
        public string StripText { get { return StripIsStatus ? StatusText : ShowInput && OffersConnection ? (OnPlan && AtLimit ? Settings.L("ChatGPT sınırına geldin", "You reached a ChatGPT limit") : BrainNames.Away) + Settings.L(". Bilinen kısa komutlar yine çalışır.", ". Known commands still work.") : ShowInput && ManagesUsage ? ChatGptSignIn.UsingPlan : null; } }
        /// <summary>The way to connect is offered in a quiet moment and with every message about Claude being away.</summary>
        public bool OffersConnection { get { return !Brain && Asked == null && (ShowInput && Calm || (Kind == StatusKind.Thinking || Kind == StatusKind.Error) && Text.IndexOf(BrainNames.Now, StringComparison.OrdinalIgnoreCase) >= 0); } }

        static bool OnPlan { get { return BrainChoice.Service == "chatgpt"; } }
        bool AtLimit { get { return Trouble == ModelTrouble.Limit || Trouble == ModelTrouble.Money; } }
        /// <summary>OpenAI wants it said where the user writes that their plan is used, with the way to its page; at a limit that way is the only one offered (siwc/ui-ux-guidelines).</summary>
        public bool ManagesUsage { get { return OnPlan && (Brain ? ShowInput && Calm : AtLimit && OffersConnection); } }

        public double Width
        {
            get
            {
                if (Asked != null) return 560;
                int n = ShowInput && !StripIsStatus ? 0 : StatusText.Length;
                return Kind == StatusKind.Hearing ? (n > 42 ? 620 : 520) : n > 90 ? 620 : n > 40 || Focused || n > 26 && Detail.Length > 0 ? 520 : 440;
            }
        }

        public LineMood Mood
        {
            get
            {
                if (Asked != null) return LineMood.Ask;
                switch (Kind)
                {
                    case StatusKind.Listening: return LineMood.Listen;
                    case StatusKind.Hearing: return LineMood.Hear;
                    case StatusKind.Thinking: return LineMood.Think;
                    case StatusKind.Working: case StatusKind.Asking: return LineMood.Work;
                    case StatusKind.Done: return LineMood.Done;
                    case StatusKind.Warning: return LineMood.Warn;
                    case StatusKind.Error: return LineMood.Error;
                    default: return LineMood.Rest;
                }
            }
        }

        static string Default(StatusKind k)
        {
            switch (k)
            {
                case StatusKind.Listening: return Settings.L("Dinliyorum", "Listening");
                case StatusKind.Hearing: return Settings.L("Seni duyuyorum", "I hear you");
                case StatusKind.Thinking: return Settings.L("Düşünüyorum", "Thinking");
                case StatusKind.Working: return Settings.L("Yapıyorum", "Working on it");
                case StatusKind.Asking: return Settings.L("Sana soruyorum", "Asking you");
                case StatusKind.Done: return Settings.L("Tamam", "Done");
                case StatusKind.Warning: return Settings.L("Bir şey eksik kaldı", "Something is missing");
                case StatusKind.Error: return Settings.L("Olmadı", "That did not work");
                default: return "";
            }
        }

        /// <summary>The end of a long transcript, from a word start: the newest words matter.</summary>
        public static string Tail(string s, int max)
        {
            s = (s ?? "").Trim(); if (s.Length <= max) return s;
            int i = s.IndexOf(' ', s.Length - max); if (i < 0 || i > s.Length - max / 2) i = s.Length - max - 1;
            return "… " + s.Substring(i + 1);
        }
    }

    /// <summary>Where the bar stands. The anchor is the middle of the resting line in physical pixels.</summary>
    public static class BarPlace
    {
        public const double RestWidth = 156, RestHeight = 34, Pad = 24, Gap = 12, TopGap = 6;

        /// <summary>The place until the user drags the bar: centred at the top, or at the bottom when the settings say so.</summary>
        public static Point Default(UiMonitor m, bool top) { return new Point(m.Work.X + m.Work.Width / 2, top ? m.Work.Top + (TopGap + RestHeight / 2) * m.Scale : m.Work.Bottom - (Gap + RestHeight / 2) * m.Scale); }

        public static Point Clamp(Point a, UiMonitor m)
        {
            double x = (RestWidth / 2 + 4) * m.Scale, y = (RestHeight / 2 + 4) * m.Scale;
            return new Point(Limit(a.X, m.Work.Left + x, m.Work.Right - x), Limit(a.Y, m.Work.Top + y, m.Work.Bottom - y));
        }
        static double Limit(double v, double a, double b) { return b < a ? (a + b) / 2 : Math.Max(a, Math.Min(b, v)); }

        /// <summary>The bar grows downwards only when it stands near the top of the screen.</summary>
        public static bool GrowsDown(Point a, UiMonitor m, double windowHeight) { double up = a.Y - m.Work.Top; return up < (windowHeight - Pad - RestHeight / 2) * m.Scale && up < m.Work.Bottom - a.Y; }

        /// <summary>Window rectangle in physical pixels. It stays on its own screen sideways, so Windows never scales it for the neighbour.</summary>
        public static Rect Window(Point a, UiMonitor m, Size size, bool growsDown)
        {
            double w = Math.Round(size.Width * m.Scale), h = Math.Round(size.Height * m.Scale), edge = (Pad + RestHeight / 2) * m.Scale, x = a.X - w / 2;
            x = w >= m.Bounds.Width ? m.Bounds.X + (m.Bounds.Width - w) / 2 : Math.Max(m.Bounds.Left, Math.Min(m.Bounds.Right - w, x));
            return new Rect(Math.Round(x), Math.Round(growsDown ? a.Y - edge : a.Y + edge - h), w, h);
        }

        /// <summary>Sideways offset of a card inside its window, in window units: over the anchor, but wholly on the screen.</summary>
        public static double Shift(Point a, UiMonitor m, Rect window, double cardWidth)
        {
            double half = (cardWidth / 2 + 4) * m.Scale, x = Limit(a.X, m.Work.Left + half, m.Work.Right - half);
            return (x - (window.X + window.Width / 2)) / m.Scale;
        }

        // Kept relative to the screen, so another resolution or scale keeps the place. The screen itself is remembered by name.
        public static string Pack(Point a, UiMonitor m)
        {
            var d = new Dictionary<string, object>(); d["screen"] = m.Device; d["x"] = Math.Round((a.X - m.Work.X) / m.Work.Width, 4); d["y"] = Math.Round((a.Y - m.Work.Y) / m.Work.Height, 4);
            return new JavaScriptSerializer().Serialize(d);
        }
        public static Point? Unpack(string json, IList<UiMonitor> all)
        {
            try
            {
                var d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); if (d == null) return null;
                foreach (UiMonitor m in all) if (m.Device == Convert.ToString(d["screen"]))
                    {
                        double x = Convert.ToDouble(d["x"], System.Globalization.CultureInfo.InvariantCulture), y = Convert.ToDouble(d["y"], System.Globalization.CultureInfo.InvariantCulture);
                        return Clamp(new Point(m.Work.X + x * m.Work.Width, m.Work.Y + y * m.Work.Height), m);
                    }
            }
            catch (ArgumentException) { } catch (InvalidOperationException) { } catch (KeyNotFoundException) { } catch (FormatException) { } catch (InvalidCastException) { } catch (OverflowException) { }
            return null;       // unreadable or another screen: the caller uses the default place
        }
        static string FileName { get { return Path.Combine(Settings.Home, "bar.json"); } }
        public static Point? Load(IList<UiMonitor> all) { try { return File.Exists(FileName) ? Unpack(File.ReadAllText(FileName, Encoding.UTF8), all) : null; } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } }
        public static void Save(Point a, UiMonitor m) { File.WriteAllText(FileName, Pack(a, m), new UTF8Encoding(false)); }
        public static void Forget() { if (File.Exists(FileName)) File.Delete(FileName); }
    }
}
