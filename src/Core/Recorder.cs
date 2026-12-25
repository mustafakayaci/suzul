// "Beni izle, öğren": turns what the user does into the steps of Lesson.cs. This file only decides; it asks the screen through ISight and
// gets mouse and keys from RecorderHooks.cs, so the tests can play whole jobs without a desktop.
// Nothing that is typed into a password box, a private window or an unknown place is kept: the hook does not even pass on such a key.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    internal sealed class Recorded { public List<LessonStep> Steps = new List<LessonStep>(); public List<string> Missed = new List<string>(); public string Why; }

    /// <summary>One job that is being watched. The tests put a pretend one in its place.</summary>
    internal interface IRecording : IDisposable
    {
        Action<int, string> Changed { get; set; }      // steps so far, and why nothing is watched just now (null: it is)
        Action Ended { get; set; }                     // by itself: Esc twice, five minutes, a hundred steps
        void Start();                                  // throws when Windows does not allow it
        Recorded End();
        void Own(string plan);
        bool DropLast();
    }

    internal enum RawKind : byte { Move, Down, Up, Right, RightUp, Middle, Wheel, SideWheel, Key }

    /// <summary>One event of the hook. Masked: a letter whose place was not known to be harmless, so nobody was told which.</summary>
    internal struct RawInput
    {
        public const byte Shift = 1, Ctrl = 2, Alt = 4, Win = 8, AltGr = 16, Caps = 32;
        public RawKind Kind; public byte Mods; public bool Masked; public ushort Vk, Scan; public int X, Y, Data, Gate; public long Time;      // Gate: changes whenever the cursor may have moved
        public IntPtr Window, Front;             // Window: under the pointer, or in front for keys. Front: in front when the button went down
        public bool Has(byte mod) { return (Mods & mod) != 0; }
    }

    internal sealed class SeenWindow
    {
        public IntPtr Handle, Root;              // Root: the dialog of it that was hit, else the same
        public string Program = "", Title = "", Class = "", App;      // App: the name that "open:" understands
        public Rect Bounds;                      // of Root
        public bool Dialog, Own, Shell, Desktop, Private, Above, Maximized;      // Shell: taskbar, start menu. Above: runs as administrator, Windows shows us no input there
        public bool Fresh;                       // was not open when the watching began
        public string Half;                      // left, right, top, bottom: it fills that half of its screen
        public bool Learnable { get { return !Own && !Shell && !Private && !Above; } }
    }

    internal sealed class SeenControl
    {
        public string Name = "", Kind = "", Parent, Id = "", Key = "";       // Key: the same control again
        public Rect Bounds; public bool? On; public bool Radio, Password, Multi;     // Multi: text with several lines
        public string Caption;                   // minimize, maximize, restore, close: a button of the window itself; "bar": its title
        public string Near; public Point NearAt; public IntPtr Root; public object Source;
        public bool Same(SeenControl o) { return o != null && (Key.Length > 0 && Key == o.Key || Key.Length == 0 && Name == o.Name && Bounds == o.Bounds); }
        public bool Box { get { return Kind == "edit" || Kind == "combo"; } }
    }

    internal interface ISight
    {
        SeenWindow Window(IntPtr h);             // zero: the one in front. null: it is gone
        SeenControl At(int x, int y);            // null: nothing is known about this place
        bool Late { get; }                       // the last answer of At took so long that the screen may have changed
        SeenControl Focus();                     // null: cannot be told
        string Value(SeenControl box);           // null: cannot be read, too long, or a password
        string Letters(RawInput key, out bool dead);
        int DoubleMs { get; }
        string AppNamed(string name);            // a program in the Start menu with this name, null: none
        string DesktopFile(string name);         // the path behind an icon on the desktop, null: not certain
    }

    /// <summary>^ and e make ê. Windows would do it, but asking it from a hook spoils the accent for the program that is typed into.</summary>
    internal static class Accents
    {
        const string plain = "^´`~¨ˇ¸˛°˘˙˝", marks = "\u0302\u0301\u0300\u0303\u0308\u030C\u0327\u0328\u030A\u0306\u0307\u030B";
        public static string Join(char dead, string next)
        {
            if (next == " ") return dead.ToString(); int i = plain.IndexOf(dead == '\'' ? '´' : dead == '"' ? '¨' : dead); if (i < 0 || next.Length != 1) return dead + next;
            string s = (next + marks[i]).Normalize(NormalizationForm.FormC); return s.Length == 1 ? s : dead + next;
        }
    }

    internal sealed class Recorder
    {
        public const int LongestMs = 300000, TwiceMs = 700; const int DragPixels = 6, FarMs = 10000, SettledMs = 700, CheckMs = 250;

        /// <summary>One step on its way. Amount: wheel. Times: of a key.</summary>
        sealed class Shot { public LessonStep S; public string Program, Before, Key; public SeenControl C; public bool Opens, Side; public int Amount, Times = 1; public long Time; }
        sealed class Press { public SeenWindow W; public SeenControl C; public RawInput E; public List<Point> Way = new List<Point>(); public bool Right, Desktop; public string Hand; }
        sealed class Rest { public SeenControl C; public long From, To; public int X, Y; }

        /// <summary>What is being typed into one place. The letters are wiped when it turns out to be a secret.</summary>
        sealed class Typing
        {
            public SeenWindow W; public SeenControl Box; public string Before, After; public bool Missed, Moved, Raw; public readonly List<char> Text = new List<char>(); public int Sure; public long From, Last;
            public readonly List<string> Steps = new List<string>();      // line by line what was done, for when the box cannot be read
            public bool Line { get { return Box != null && Box.Box && !Box.Multi && Lesson.NameFor(Box.Name) != null; } }
            public void Keep() { if (Text.Count > 0) { Steps.AddRange(Lesson.Typing(null, new string(Text.ToArray()))); } }
            public void Wipe(int from) { for (int i = from; i < Text.Count; i++) Text[i] = '\0'; Text.RemoveRange(from, Text.Count - from); if (from == 0) { Steps.Clear(); After = Before = null; } }
        }

        readonly ISight sight; readonly List<Shot> shots = new List<Shot>(); readonly List<string> missed = new List<string>(); readonly List<Rest> rests = new List<Rest>();
        long began = -1, lastStep = -FarMs, lastEsc = -FarMs, frontAt, checkedAt; IntPtr front; string current, hand; bool gesture, adopt, focusKnown; SeenControl focus; Press press; Shot lastClick; long lastDown; Point lastAt; Typing typing; char dead;

        public Recorder(ISight sight) { this.sight = sight; }
        /// <summary>Süzül's own shortcuts are no part of the job.</summary>
        public Func<RawInput, bool> OwnKey = delegate(RawInput e) { return e.Has(RawInput.Ctrl) && e.Has(RawInput.Alt) && (e.Vk == 0x20 || e.Vk == ListenKey.Letter); };
        /// <summary>Events are waiting that may have moved the cursor.</summary>
        public Func<bool> Stale = delegate { return false; };
        public bool Over { get; private set; }
        /// <summary>Why it ended by itself: "esc", "time", "steps".</summary>
        public string Why { get; private set; }
        /// <summary>Why nothing is watched at this moment: "password", "private", "above"; null: it is watching.</summary>
        public string Paused { get; private set; }
        public int Count { get { return shots.Count(delegate(Shot s) { return s.Key != "scroll" || Notches(s) != 0; }) + (typing != null && (typing.Text.Count > 0 || typing.Missed) ? 1 : 0); } }
        /// <summary>What the user did that the plan language has no word for, in his language.</summary>
        public List<string> Missed { get { return missed; } }

        // ---- events ----------------------------------------------------------------------------------------------------

        public void Feed(RawInput e)
        {
            if (Over) return; if (began < 0) began = e.Time;
            switch (e.Kind)
            {
                case RawKind.Move: if (press != null && press.W != null) Along(e); return;
                case RawKind.Down: Pressed(e, false); return;
                case RawKind.Right: Pressed(e, true); return;
                case RawKind.Up: case RawKind.RightUp: Released(e); return;
                case RawKind.Middle: Flush(); if (Learnable(sight.Window(e.Window), true)) Miss(Settings.L("farenin orta tuşuyla tıkladığını", "a click with the middle button")); return;
                case RawKind.Wheel: case RawKind.SideWheel: Wheel(e); return;
                case RawKind.Key: Key(e); break;
            }
            if (!Over && Count >= Lesson.MostSteps) End("steps");
        }

        /// <summary>Several times a second, also when nothing happens.</summary>
        public void Tick(long now)
        {
            if (Over) return; if (began < 0) began = now; if (now - began >= LongestMs) { End("time"); return; } if (Count >= Lesson.MostSteps) { End("steps"); return; }
            SeenWindow w = sight.Window(IntPtr.Zero); if (w == null) return; if (w.Own) { gesture = true; focusKnown = false; return; } if (!Learnable(w, false)) { if (typing != null) Flush(); return; }
            if (w.Handle != front) { front = w.Handle; frontAt = now; focusKnown = false; }
            if (typing != null) Verify(now); else if (press == null && w.Program != current && now - frontAt >= SettledMs) Enter(w, frontAt, false);
        }

        /// <summary>The pointer rests on something. Asked before the press, because the press may take it away.</summary>
        public void Hover(SeenControl c, int x, int y, long now)
        {
            if (Over || press != null) return; if (rests.Count > 0) { Rest r = rests[rests.Count - 1]; r.To = now; if (r.C.Same(c)) { r.X = x; r.Y = y; return; } } if (c == null) return; rests.Add(new Rest { C = c, From = now, To = now, X = x, Y = y }); if (rests.Count > 12) rests.RemoveAt(0);
        }

        /// <summary>The cursor may be somewhere else now.</summary>
        public void Unsure() { focusKnown = false; if (typing != null) typing.Sure = typing.Text.Count; }       // what was typed so far was typed into the old place

        /// <summary>Letters may be passed on from now: a window that may be watched, and a cursor that is in no secret box.</summary>
        public bool MayRead(long now)
        {
            if (Over) return false; SeenWindow w = sight.Window(IntPtr.Zero); if (w == null || !w.Learnable) return false; SeenControl c = Cursor(now); return c != null && !IsSecret(c);
        }

        /// <summary>Süzül itself carried out a command that was given meanwhile: that is a part of the job, too.</summary>
        public void Own(string plan)
        {
            if (Over) return; Flush(); bool here = true, moves = false; var add = new List<LessonStep>();
            foreach (string raw in (plan ?? "").Split('\n'))
            {
                string s = raw.Trim(); if (s.Length == 0 || s[0] == '#' || s == "done" || s.StartsWith("say:", StringComparison.Ordinal)) continue; var step = new LessonStep { Do = s }; string op = step.Op;
                if (!Taken.Contains(op) || step.Arg.StartsWith("@", StringComparison.Ordinal) || step.Arg.StartsWith("#", StringComparison.Ordinal) || s.IndexOf("(e-mail", StringComparison.Ordinal) >= 0 || FileFinder.IsTicket(step.Arg)) { Miss(Settings.L("arada bana yaptırdığın bir işi", "something you had me do in between")); return; }
                if (op == "open" || op == "target") here = false; moves |= op == "open" || op == "target" || op == "close" || op == "window" || op == "arrange"; if (here && current != null && op != "close" && op != "arrange") step.At = new LessonPlace { Program = current }; add.Add(step);
            }
            foreach (LessonStep s in add) Add(new Shot { S = s, Program = current }, -1); if (moves) adopt = true;
        }
        static readonly HashSet<string> Taken = Phrases.Set("open target click double right hover on off type key scroll wait window arrange close");

        public void End(string why) { if (Over) return; Flush(); if (Over) return; Why = why; Over = true; press = null; }

        /// <summary>The finished steps. Call after End.</summary>
        public List<LessonStep> Steps()
        {
            var r = new List<LessonStep>();
            foreach (Shot s in shots)
            {
                if (s.Key != "scroll") { r.Add(s.S); continue; }
                int n = Notches(s); string way = s.Side ? (n > 0 ? "right" : "left") : n > 0 ? "up" : "down"; for (n = Math.Abs(n); n > 0; n -= 30) r.Add(new LessonStep { Do = "scroll: " + way + " " + Math.Min(30, n), At = s.S.At });
            }
            return r;
        }
        static int Notches(Shot s) { return s.Amount == 0 ? 0 : Math.Abs(s.Amount) < 60 ? 0 : (int)Math.Round(s.Amount / 120.0, MidpointRounding.AwayFromZero); }

        /// <summary>"son adımı sil" while it is still watching.</summary>
        public bool DropLast() { Flush(); if (shots.Count == 0) return false; shots.RemoveAt(shots.Count - 1); lastClick = null; if (shots.Count == 0) current = null; return true; }

        // ---- windows ---------------------------------------------------------------------------------------------------

        void Miss(string what) { if (!missed.Contains(what) && missed.Count < 6) missed.Add(what); }

        /// <summary>acts: the user did something there. Then he has to do it himself when the job is repeated.</summary>
        bool Learnable(SeenWindow w, bool acts)
        {
            if (w == null) return false; if (w.Own || w.Shell) { gesture = true; focusKnown = false; return false; }
            if (w.Private || w.Above) { Paused = w.Above && !w.Private ? "above" : "private"; gesture = true; focusKnown = false; if (acts) { if (hand == null) hand = "private"; current = "\n"; } return false; }      // afterwards that window is in front, so the way back is a step
            if (Paused == "private" || Paused == "above") Paused = null; return true;
        }

        /// <summary>The next step happens in this window. A program that came up by itself, because of the step before, needs no word; one that the user went to does.</summary>
        void Enter(SeenWindow w, long when, bool direct)
        {
            if (w.Program == current && !adopt) { gesture = false; return; } bool first = current == null, came = !first && !gesture && !direct && when - lastStep < FarMs; string before = current; current = w.Program; gesture = false;
            if (adopt) { adopt = false; return; } if (came || w.App == null) return;
            // From one window to the next without doing anything there, or there and back.
            Shot last = shots.LastOrDefault(); bool started = w.Fresh && fresh.Add(w.Handle); if (last != null && last.Opens) { shots.RemoveAt(shots.Count - 1); before = last.Before; if (hand == null && last.S.At != null) hand = last.S.At.Hand; if (before == w.Program && shots.Count > 0) return; }
            Add(new Shot { S = new LessonStep { Do = "open: " + w.App }, Program = w.Program, Before = before, Opens = !started }, -1);      // a program that was started here is wanted, also when nothing is done in it
        }
        readonly HashSet<IntPtr> fresh = new HashSet<IntPtr>();

        void Add(Shot s, long now)
        {
            if (hand != null) { if (s.S.At == null) s.S.At = new LessonPlace(); s.S.At.Hand = hand; hand = null; }
            if (now >= 0) { if (s.S.At != null && lastStep >= 0 && now - lastStep > 800) s.S.At.Wait = (int)Math.Min(15000, now - lastStep); lastStep = now; } s.Time = now; shots.Add(s);
        }

        static LessonPlace PlaceOf(SeenWindow w, SeenControl c, double x, double y)
        {
            var p = new LessonPlace { Program = w.Program, Class = w.Class, Title = w.Title, Dialog = w.Dialog, Spot = true, Width = (int)w.Bounds.Width, Height = (int)w.Bounds.Height, X = (int)(x - w.Bounds.X), Y = (int)(y - w.Bounds.Y) };
            if (c == null) return p; p.Kind = c.Kind; p.Parent = c.Parent; if (c.Near != null) { p.Near = c.Near; p.NearX = (int)(c.NearAt.X - w.Bounds.X); p.NearY = (int)(c.NearAt.Y - w.Bounds.Y); } return p;
        }

        // ---- the mouse -------------------------------------------------------------------------------------------------

        void Pressed(RawInput e, bool right)
        {
            Flush(); press = null; focusKnown = false; SeenWindow w = sight.Window(e.Window); if (w == null) return;
            if (w.Desktop) { press = new Press { E = e, C = sight.At(e.X, e.Y), Right = right, Desktop = true }; gesture = true; return; }
            if (!Learnable(w, true)) return; SeenControl c = Under(e, w); if (c != null && IsSecret(c)) { Paused = "password"; hand = "password"; return; } if (Paused == "password") Paused = null;
            SeenWindow f = e.Front == IntPtr.Zero || e.Front == e.Window ? null : sight.Window(e.Front); Enter(w, e.Time, f != null && f.Program != w.Program);
            press = new Press { E = e, C = c, W = w, Right = right }; press.Way.Add(new Point(e.X, e.Y));
        }

        /// <summary>What lies under the pointer at the press. When the answer came too late or is about another window, what was seen there just before counts.</summary>
        SeenControl Under(RawInput e, SeenWindow w)
        {
            SeenControl c = sight.At(e.X, e.Y); bool wrong = c == null || sight.Late || c.Root != IntPtr.Zero && c.Root != w.Root;
            if (!wrong) return c; Rest r = rests.LastOrDefault(); if (r != null && r.C.Bounds.Contains(new Point(e.X, e.Y)) && e.Time - r.To < 3000 && (r.C.Root == IntPtr.Zero || r.C.Root == w.Root) && lastStep <= r.To) return r.C;
            return c != null && c.Root != IntPtr.Zero && c.Root != w.Root ? null : c;
        }

        void Along(RawInput e) { List<Point> l = press.Way; if (l.Count == 0) return; var p = new Point(e.X, e.Y); if ((l[l.Count - 1] - p).Length >= 3 && l.Count < 4000) l.Add(p); }

        void Released(RawInput e)
        {
            Press p = press; press = null; if (p == null || p.Right != (e.Kind == RawKind.RightUp)) return; if (p.Desktop) { Icon(p, e); return; } var end = new Point(e.X, e.Y); p.Way.Add(end);
            if (p.Way.Any(delegate(Point x) { return (x - p.Way[0]).Length > DragPixels; })) { if (!p.Right) Dragged(p, e); } else Clicked(p); rests.Clear();
        }

        void Icon(Press p, RawInput e)
        {
            if (p.Right) { Miss(Settings.L("masaüstündeki sağ tıklamayı", "a right click on the desktop")); return; } bool twice = p.E.Time - lastDown <= sight.DoubleMs && (lastAt - new Point(p.E.X, p.E.Y)).Length <= 4; lastDown = p.E.Time; lastAt = new Point(p.E.X, p.E.Y); if (!twice || p.C == null || p.C.Kind != "item") return; lastDown = -FarMs;
            string app = sight.AppNamed(p.C.Name), file = app == null ? sight.DesktopFile(p.C.Name) : null; if (app == null && file == null) { Miss(Settings.L("masaüstünden “" + p.C.Name + "” açtığını", "opening “" + p.C.Name + "” from the desktop")); return; }
            Add(new Shot { S = app != null ? new LessonStep { Do = "open: " + app } : new LessonStep { Do = "open: found:0", File = file }, Program = "explorer" }, p.E.Time); adopt = true; gesture = false;
        }

        void Clicked(Press p)
        {
            SeenControl c = p.C; long now = p.E.Time; var at = new Point(p.E.X, p.E.Y); string name = c == null ? null : Lesson.NameFor(c.Name); long since = now - lastDown; bool near = (lastAt - at).Length <= 4; lastDown = now; lastAt = at;
            if (p.E.Has(RawInput.Ctrl) || p.E.Has(RawInput.Shift) || p.E.Has(RawInput.Alt)) { Miss(Settings.L("Ctrl, Shift ya da Alt basılıyken tıkladığını", "a click with Ctrl, Shift or Alt held")); return; }
            if (!p.Right && c != null && c.Caption != null) { Caption(p, c.Caption, since <= sight.DoubleMs && near); return; }
            string arg = name ?? Lesson.At(at.X - p.W.Bounds.X, at.Y - p.W.Bounds.Y); Shot last = shots.Count == 0 ? null : shots[shots.Count - 1]; string kind = c == null ? "" : c.Kind;
            if (!p.Right && last != null && last == lastClick && last.S.Arg == arg)
            {
                bool twice = since <= sight.DoubleMs && near, presses = kind == "button" || kind == "check";
                // A second press on a tab or link changes nothing, and people double-click everything. On a button every press counts: a calculator.
                if ((kind == "tab" || kind == "link" || kind == "menu" || kind == "combo") && since < 3000) return;
                if (twice && !presses && last.S.Op == "click") { last.S.Do = "double: " + arg; lastDown = -FarMs; return; }
            }
            if (!p.Right && kind == "menu") Menus(p, c);
            string op = p.Right ? "right" : name != null && c.On != null && (kind == "check" || kind == "button" || kind == "menu") ? (c.Radio || !c.On.Value ? "on" : "off") : "click";
            // One switch turned over and back again.
            if ((op == "on" || op == "off") && last != null && last.C != null && last.C.Same(c) && last.S.Arg == arg && last.S.Op == (op == "on" ? "off" : "on")) { shots.RemoveAt(shots.Count - 1); lastStep = now; lastClick = null; return; }
            if (kind == "edit" && last != null && last.S.Op == op && last.C != null && last.C.Same(c)) return;
            var s = new Shot { S = new LessonStep { Do = op + ": " + arg, At = PlaceOf(p.W, c, at.X, at.Y) }, Program = p.W.Program, C = c }; Add(s, now); lastClick = s;
        }

        /// <summary>A submenu opens when the pointer rests on its entry. Without that rest the next entry is not there.</summary>
        void Menus(Press p, SeenControl c)
        {
            Rest[] way = rests.Where(delegate(Rest r) { return r.C.Kind == "menu" && r.C.Root != c.Root && !r.C.Same(c) && Lesson.NameFor(r.C.Name) != null && Math.Max(r.To, r.From) - r.From >= 200; }).ToArray(); Shot last = shots.Count == 0 ? null : shots[shots.Count - 1];
            for (int i = 0; i < way.Length; i++)
            {
                Rest r = way[i]; if (last != null && last.C != null && last.C.Same(r.C)) continue; if (i + 1 < way.Length && way[i + 1].C.Root == r.C.Root) continue; if (r.To < lastStep) continue;      // only passed on the way to another entry
                Add(new Shot { S = new LessonStep { Do = "hover: " + Lesson.NameFor(r.C.Name), At = PlaceOf(p.W, r.C, r.X, r.Y) }, Program = p.W.Program, C = r.C }, Math.Max(lastStep, r.From));
            }
        }

        void Caption(Press p, string what, bool twice)
        {
            string line = null; long now = p.E.Time; if (what == "bar") { if (!twice) return; line = "window: " + (p.W.Maximized ? "restore" : "maximize"); lastDown = -FarMs; }
            else if (what == "close") line = p.W.Dialog || p.W.App == null ? "click: " + p.C.Name : "close: " + p.W.App; else line = "window: " + what;
            var at = line.StartsWith("click", StringComparison.Ordinal) ? PlaceOf(p.W, p.C, p.E.X, p.E.Y) : new LessonPlace { Program = p.W.Program }; if (what == "close" && !p.W.Dialog) { at = null; gesture = true; current = "\n"; }      // whatever is in front afterwards was only behind it
            Add(new Shot { S = new LessonStep { Do = line, At = at }, Program = p.W.Program, C = p.C }, now);
        }

        void Dragged(Press p, RawInput e)
        {
            SeenControl c = p.C; Point a = p.Way[0], z = p.Way[p.Way.Count - 1]; long now = p.E.Time; if (p.E.Has(RawInput.Ctrl) || p.E.Has(RawInput.Shift) || p.E.Has(RawInput.Alt)) { Miss(Settings.L("Ctrl, Shift ya da Alt basılıyken sürüklediğini", "a drag with Ctrl, Shift or Alt held")); return; }
            SeenWindow w = sight.Window(p.W.Handle);
            if (c != null && c.Caption != null)
            {
                // Where a window stands is no part of a job, unless it was put on one half or filled the screen.
                string to = w == null ? null : w.Maximized && !p.W.Maximized ? "maximize" : w.Half != null && w.Half != p.W.Half ? w.Half : null; if (to != null) Add(new Shot { S = new LessonStep { Do = "window: " + to, At = new LessonPlace { Program = p.W.Program } }, Program = p.W.Program }, now); return;
            }
            if (w != null && w.Handle == p.W.Handle && !p.W.Dialog && (Math.Abs(w.Bounds.Width - p.W.Bounds.Width) > 2 || Math.Abs(w.Bounds.Height - p.W.Bounds.Height) > 2)) return;      // resized at its edge
            SeenWindow end = e.Window == IntPtr.Zero ? null : sight.Window(e.Window); if (end != null && (!end.Learnable || end.Program != p.W.Program)) { Miss(Settings.L("bir pencereden diğerine sürüklediğini", "a drag from one window to another")); return; }
            string from = c == null || c.Box ? null : Lesson.NameFor(c.Name), onto = null; SeenControl t = null; if (from != null) { t = sight.At(e.X, e.Y); if (t != null && !t.Same(c) && !IsSecret(t)) onto = Lesson.NameFor(t.Name); }
            var s = new Shot { Program = p.W.Program, C = c, S = new LessonStep { At = PlaceOf(p.W, c, a.X, a.Y) } };
            if (from != null && onto != null && onto != from && from.IndexOf('>') < 0 && onto.IndexOf('>') < 0) { s.S.Do = "drag: " + from + " > " + onto; s.S.At.ToX = (int)(z.X - p.W.Bounds.X); s.S.At.ToY = (int)(z.Y - p.W.Bounds.Y); }
            else s.S.Do = "drag: " + string.Join(" > ", Thin(p.Way, 40).Select(delegate(Point q) { return Lesson.At(q.X - p.W.Bounds.X, q.Y - p.W.Bounds.Y); }).ToArray());
            Add(s, now);
        }

        /// <summary>The corners and bends of a way, at most so many points. A straight one has two.</summary>
        internal static List<Point> Thin(List<Point> way, int most)
        {
            for (double off = 2; ; off *= 1.6) { var keep = new bool[way.Count]; keep[0] = keep[way.Count - 1] = true; Split(way, 0, way.Count - 1, off, keep); var r = way.Where(delegate(Point p, int i) { return keep[i]; }).ToList(); if (r.Count <= most) return r; }
        }
        static void Split(List<Point> l, int from, int to, double off, bool[] keep)
        {
            var work = new Stack<KeyValuePair<int, int>>(); work.Push(new KeyValuePair<int, int>(from, to));
            while (work.Count > 0)
            {
                var k = work.Pop(); Point a = l[k.Key], b = l[k.Value]; double far = off; int at = -1, len = k.Value - k.Key; var ab = b - a; if (len < 2) continue;
                for (int i = k.Key + 1; i < k.Value; i++) { var ap = l[i] - a; double t = ab.LengthSquared == 0 ? 0 : Math.Max(0, Math.Min(1, (ap.X * ab.X + ap.Y * ab.Y) / ab.LengthSquared)), d = (ap - ab * t).Length; if (d > far) { far = d; at = i; } }
                if (at < 0) continue; keep[at] = true; work.Push(new KeyValuePair<int, int>(k.Key, at)); work.Push(new KeyValuePair<int, int>(at, k.Value));
            }
        }

        void Wheel(RawInput e)
        {
            SeenWindow w = sight.Window(e.Window); if (!Learnable(w, false)) return; Flush(); Shot last = shots.Count == 0 ? null : shots[shots.Count - 1]; bool side = e.Kind == RawKind.SideWheel || e.Has(RawInput.Shift);
            if (e.Has(RawInput.Ctrl)) { Enter(w, e.Time, false); for (int n = Math.Max(1, Math.Abs(e.Data) / 120); n > 0; n--) Pressing(e.Data > 0 ? "ctrl++" : "ctrl+-", w, null, e.Time); return; }
            if (last != null && last.Key == "scroll" && last.Side == side && last.Program == w.Program) { last.Amount += e.Data; lastStep = e.Time; return; }
            Enter(w, e.Time, false); Add(new Shot { S = new LessonStep { Do = "scroll: down 1", At = PlaceOf(w, null, e.X, e.Y) }, Program = w.Program, Key = "scroll", Side = side, Amount = e.Data }, e.Time);
        }

        // ---- keys ------------------------------------------------------------------------------------------------------

        static readonly Regex SecretName = new Regex(@"(?<!\p{L})((sifre|parola)\w*|password|passcode|passphrase|pin( kod\w*| code)?|cvv2?|cvc2?|(guvenlik|dogrulama|onay|sms|giris) kod\w*|(security|verification|authentication|confirmation|one[- ]time|sms|login) code|(kredi |banka )?kart\w* (no|numara\w*)|card (number|no)|otp|tek kullanimlik \w+)(?!\p{L})", RegexOptions.CultureInvariant);
        /// <summary>What programmers call such a box, without spaces and signs: "user-password", "cardNumber". A page that shows the password as text still says so there.</summary>
        static readonly Regex SecretId = new Regex(@"password|passwd|passcode|sifre|parola|cvv|cvc|securitycode|verificationcode|cardnumber|ccnumber|cardno|kartno|onetimecode|^(pin|otp|2fa|totp)(code|kodu|input|field)?\d*$", RegexOptions.CultureInvariant);
        /// <summary>Says so itself, or its name does: some programs draw their own password boxes.</summary>
        internal static bool IsSecret(SeenControl c) { return c.Password || (c.Box || c.Kind == "") && (SecretName.IsMatch(TextTools.Norm(c.Name)) || Labels.Has("secret", c.Name) || SecretId.IsMatch(TextTools.Compact(c.Id))); }

        SeenControl Cursor(long now) { if (!focusKnown) { focus = sight.Focus(); focusKnown = focus != null; checkedAt = now; } return focus; }

        void Key(RawInput e)
        {
            SeenWindow w = sight.Window(e.Window); bool plain = (e.Mods & ~RawInput.Caps) == 0;
            if (w != null && w.Own) { gesture = true; return; }
            if (e.Vk == 0x1B && plain && !e.Masked)
            {
                if (e.Time - lastEsc <= TwiceMs) { Flush(); Shot x = shots.LastOrDefault(); if (x != null && x.Key == "esc") { if (x.Times > 1) x.Times--; else shots.RemoveAt(shots.Count - 1); } End("esc"); return; } lastEsc = e.Time;
            }
            else lastEsc = -FarMs;
            if (!e.Masked && OwnKey(e)) return; if (e.Has(RawInput.Win)) { WithWindows(e, w); return; }
            if (e.Has(RawInput.Alt) && (e.Vk == 9 || e.Vk == 0x1B) || e.Has(RawInput.Ctrl) && e.Vk == 0x1B) { Flush(); gesture = true; focusKnown = false; return; }      // Alt+Tab: the window that comes is what counts
            string media = Media(e.Vk); if (media != null) { Flush(); Pressing(media, null, null, e.Time); return; }
            if (!Learnable(w, true)) { Flush(); return; }
            if (typing != null && (typing.W.Handle != w.Handle)) Flush(); SeenControl box = Cursor(e.Time);
            if (box != null && IsSecret(box)) { if (typing != null) { typing.Wipe(typing.Sure); Flush(); } Paused = "password"; hand = "password"; dead = '\0'; if (e.Vk == 9 || e.Vk == 0x0D) focusKnown = false; return; }
            if (Paused == "password") Paused = null; Enter(w, e.Time, false);
            if (e.Masked) { Begin(w, box, e.Time).Missed = true; return; }
            if (IsText(e)) { Letter(e, w, box); return; }
            Flushed(e, w, box);
        }

        /// <summary>Keys that write something. AltGr writes, Ctrl and Alt do not.</summary>
        internal static bool IsText(RawInput e) { return (e.Has(RawInput.AltGr) || !e.Has(RawInput.Ctrl) && !e.Has(RawInput.Alt) && !e.Has(RawInput.Win)) && Writes(e.Vk); }
        internal static bool Writes(ushort vk) { return vk == 0x20 || vk >= 0x30 && vk <= 0x5A || vk >= 0x60 && vk <= 0x6F && vk != 0x6C || vk >= 0xBA && vk <= 0xC0 || vk >= 0xDB && vk <= 0xDF || vk == 0xE2 || vk == 0xE7; }

        void Letter(RawInput e, SeenWindow w, SeenControl box)
        {
            bool isDead; string s = sight.Letters(e, out isDead); if (isDead) { if (dead != '\0') { char was = dead; dead = '\0'; Write(was.ToString(), w, box, e); } if (!string.IsNullOrEmpty(s)) dead = s[0]; return; }
            if (string.IsNullOrEmpty(s)) return; if (dead != '\0') { s = Accents.Join(dead, s); dead = '\0'; }
            // On a button or a menu a letter is a key, and Space presses it.
            if (typing == null && box != null && (box.Kind == "button" || box.Kind == "check" || box.Kind == "menu" || box.Kind == "tab" || box.Kind == "link") && s.Length == 1) { string k = s == " " ? "space" : char.ToLowerInvariant(s[0]).ToString(); if (IsKey(k)) { Pressing(k, w, box, e.Time); focusKnown = false; return; } }
            Write(s, w, box, e);
        }
        void Write(string s, SeenWindow w, SeenControl box, RawInput e)
        {
            Typing t = Begin(w, box, e.Time); t.Last = e.Time; foreach (char c in s) if (t.Text.Count < Lesson.LongestText && (c >= ' ' || c == '\n' || c == '\t')) t.Text.Add(c);
        }
        static bool IsKey(string k) { try { PlanParser.ParseKey(k); return true; } catch (PlanException) { return false; } }

        Typing Begin(SeenWindow w, SeenControl box, long now)
        {
            if (typing != null && typing.Box != null && box != null && !typing.Box.Same(box)) Flush();
            if (typing == null) { typing = new Typing { W = w, Box = box, From = now, Last = now }; if (typing.Line) typing.Before = sight.Value(box); checkedAt = now; } else if (typing.Box == null) typing.Box = box; return typing;
        }

        /// <summary>A key that writes nothing.</summary>
        void Flushed(RawInput e, SeenWindow w, SeenControl box)
        {
            dead = '\0'; string k = NameOf(e); if (k == null) return; Typing t = typing; bool line = box != null && box.Box && !box.Multi && Lesson.NameFor(box.Name) != null;
            if (k == "backspace" && t != null && t.Text.Count > 0) { int n = t.Text.Count > 1 && char.IsLowSurrogate(t.Text[t.Text.Count - 1]) ? 2 : 1; t.Text.RemoveRange(t.Text.Count - n, n); t.Sure = Math.Min(t.Sure, t.Text.Count); t.Last = e.Time; return; }
            if (k == "ctrl+backspace" && t != null && t.Text.Count > 0) { int i = t.Text.Count; while (i > 0 && t.Text[i - 1] == ' ') i--; while (i > 0 && t.Text[i - 1] != ' ') i--; t.Text.RemoveRange(i, t.Text.Count - i); t.Sure = Math.Min(t.Sure, t.Text.Count); return; }
            if (k == "enter" && t != null && t.Box != null && t.Box.Multi && !Safety.EnterCanSend(w.Program) || k == "shift+enter" && t != null && Safety.EnterCanSend(w.Program)) { t.Text.Add('\n'); t.Last = e.Time; return; }
            // Corrections inside a box of one line: only what stands there in the end is worth keeping.
            if (Edits.Contains(k) && line) { t = Begin(w, box, e.Time); t.Keep(); t.Text.Clear(); t.Sure = 0; t.Steps.Add("key: " + k); t.Moved = true; t.Last = e.Time; return; }
            Flush(); if (Over) return;
            if (k == "esc") { Shot x = shots.LastOrDefault(); if (x != null && (x.S.Op == "right" || x.S.Op == "hover" || x.S.Op == "click" && (x.C != null && (x.C.Kind == "menu" || x.C.Kind == "combo")))) { shots.RemoveAt(shots.Count - 1); focusKnown = false; return; } }       // opened and closed again
            if (k == "alt+f4") { focusKnown = false; if (w.App != null && !w.Dialog) { Add(new Shot { S = new LessonStep { Do = "close: " + w.App }, Program = w.Program }, e.Time); gesture = true; current = "\n"; return; } }
            Pressing(k, w, box, e.Time); if (!Stays.Contains(k)) focusKnown = false;
        }
        static readonly HashSet<string> Edits = Phrases.Set("left right home end delete backspace ctrl+a ctrl+left ctrl+right ctrl+delete ctrl+backspace shift+left shift+right shift+home shift+end ctrl+z ctrl+shift+left ctrl+shift+right"), Stays = Phrases.Set("left right up down home end delete backspace pageup pagedown ctrl+a ctrl+c ctrl+b ctrl+i ctrl+u shift+left shift+right shift+up shift+down shift+home shift+end");

        void Pressing(string k, SeenWindow w, SeenControl box, long now)
        {
            Shot last = shots.LastOrDefault(); if (last != null && last.Key == k && k != "enter" && k != "esc" && last.Times < 100 && (w == null || last.Program == w.Program) && hand == null) { last.Times++; last.S.Do = "key: " + k + " x" + last.Times; lastStep = now; return; }
            Add(new Shot { S = new LessonStep { Do = "key: " + k, At = w == null ? null : new LessonPlace { Program = w.Program, Focus = box == null ? null : box.Kind } }, Program = w == null ? current : w.Program, Key = k, C = box }, now);
        }

        void WithWindows(RawInput e, SeenWindow w)
        {
            Flush(); focusKnown = false; string line = null;
            switch (e.Vk)
            {
                case 0x44: case 0x4D: Add(new Shot { S = new LessonStep { Do = e.Vk == 0x4D && e.Has(RawInput.Shift) ? "window: all" : "window: desktop" }, Program = current }, e.Time); gesture = true; current = "\n"; return;
                case 0x25: line = "left"; break; case 0x27: line = "right"; break; case 0x26: line = "maximize"; break; case 0x28: line = w != null && w.Maximized ? "restore" : "minimize"; break;
                case 0x56: case 0xBE: Miss(Settings.L("Windows'un pano ya da emoji penceresinden seçtiğini", "a choice from the clipboard or emoji window of Windows")); return; case 0x53: if (e.Has(RawInput.Shift)) Miss(Settings.L("ekran alıntısını", "a screenshot")); gesture = true; return;
                default: gesture = true; return;
            }
            if (!Learnable(w, true)) return; Enter(w, e.Time, false); Add(new Shot { S = new LessonStep { Do = "window: " + line, At = new LessonPlace { Program = w.Program } }, Program = w.Program }, e.Time);
        }

        static string Media(ushort vk) { switch (vk) { case 0xAF: return "volumeup"; case 0xAE: return "volumedown"; case 0xAD: return "mute"; case 0xB3: return "playpause"; case 0xB0: return "next"; case 0xB1: return "previous"; } return null; }

        /// <summary>The key as the plan language writes it; null: it has no word for it.</summary>
        string NameOf(RawInput e)
        {
            string k = null; ushort v = e.Vk;
            switch (v)
            {
                case 0x0D: k = "enter"; break; case 9: k = "tab"; break; case 0x1B: k = "esc"; break; case 8: k = "backspace"; break; case 0x2E: k = "delete"; break; case 0x2D: k = "insert"; break; case 0x24: k = "home"; break; case 0x23: k = "end"; break; case 0x21: k = "pageup"; break; case 0x22: k = "pagedown"; break;
                case 0x26: k = "up"; break; case 0x28: k = "down"; break; case 0x25: k = "left"; break; case 0x27: k = "right"; break; case 0x5D: k = "menu"; break; case 0x2C: k = "printscreen"; break; case 0x20: k = "space"; break; case 0x6B: k = "+"; break; case 0x6D: k = "-"; break;
                default:
                    if (v >= 0x70 && v <= 0x7B) k = "f" + (v - 0x6F).ToString(CultureInfo.InvariantCulture); else if (v >= 0x41 && v <= 0x5A) k = ((char)(v + 32)).ToString(); else if (v >= 0x30 && v <= 0x39) k = ((char)v).ToString(); else if (v >= 0x60 && v <= 0x69) k = ((char)(v - 0x30)).ToString();
                    else if (Writes(v)) { bool isDead; RawInput bare = e; bare.Mods = 0; k = sight.Letters(bare, out isDead); if (k != null && k.Length != 1) k = null; }
                    break;
            }
            if (k == null) return null; string all = (e.Has(RawInput.Ctrl) ? "ctrl+" : "") + (e.Has(RawInput.Alt) ? "alt+" : "") + (e.Has(RawInput.Shift) && k != "+" ? "shift+" : "") + k; return IsKey(all) ? all : null;
        }

        // ---- text ------------------------------------------------------------------------------------------------------

        /// <summary>While somebody types: is the cursor still in the same, harmless box? Letters since the last look are wiped when not.</summary>
        void Verify(long now)
        {
            Typing t = typing; if (now - checkedAt < CheckMs) return; checkedAt = now; SeenControl c = sight.Focus();
            if (c == null || Stale()) return;
            // Without a waiting event the program itself has moved the cursor.
            if (IsSecret(c)) { t.Wipe(t.Sure); focus = c; focusKnown = true; Flush(); Paused = "password"; hand = "password"; return; }
            if (t.Box != null && !t.Box.Same(c))
            {
                // The program moved the cursor on by itself: the last letters went into the next box.
                char[] late = t.Text.Skip(t.Sure).ToArray(); t.Text.RemoveRange(t.Sure, t.Text.Count - t.Sure); SeenWindow w = t.W; long last = t.Last; Flush(); focus = c; focusKnown = true; if (late.Length == 0) return; t = Begin(w, c, last); t.Text.AddRange(late); t.Before = null; return;
            }
            t.Sure = t.Text.Count; if (t.Line && now - t.Last >= 120) t.After = sight.Value(t.Box) ?? t.After;
        }

        /// <summary>The typed text becomes a step.</summary>
        void Flush()
        {
            Typing t = typing; typing = null; dead = '\0'; if (t == null) return; string text = new string(t.Text.ToArray()), name = t.Line ? Lesson.NameFor(t.Box.Name) : null, after = null;
            if (t.Line || t.Missed && t.Box != null && !t.Box.Multi) { after = sight.Value(t.Box); if (string.IsNullOrEmpty(after) || t.After != null && !after.StartsWith(t.After, StringComparison.Ordinal) && !Fits(after, text)) after = t.After ?? after; }       // Enter may have emptied it already
            bool known = !string.IsNullOrEmpty(after) && after.IndexOf('\n') < 0 && after.Length <= 400, ask = false; LessonPlace at = PlaceFor(t); var lines = new List<string>();
            if (t.Missed || t.Moved)
            {
                if (known && !(t.Missed && after == t.Before)) { text = after; lines.AddRange(Lesson.Typing(name, name == null && !string.IsNullOrEmpty(t.Before) && after.StartsWith(t.Before, StringComparison.Ordinal) ? text = after.Substring(t.Before.Length) : text)); }
                else if (t.Missed) { ask = true; lines.AddRange(Lesson.Typing(name, name == null ? "?" : "")); text = ""; Miss(Settings.L("yazdıklarının hepsini", "everything you typed")); }
                else if (after == "" && text.Length == 0 && name != null) lines.AddRange(Lesson.Typing(name, ""));
                else { t.Keep(); lines = t.Steps; }
            }
            else if (text.Length == 0) return;
            else if (name != null)
            {
                // Written behind what was there. The first letter may have been in the box already when it was read.
                int old = after == null ? 0 : after.Length - text.Length; bool adds = old > 0 && !string.IsNullOrEmpty(t.Before) && after.EndsWith(text, StringComparison.Ordinal) && t.Before.StartsWith(after.Substring(0, old), StringComparison.Ordinal); if (known && !adds && after.Length > text.Length && Safety.IsSearchBox(name) && after.StartsWith(text, StringComparison.OrdinalIgnoreCase)) text = after;      // the address bar filled in the rest
                if (adds) { lines.Add("click: " + name); lines.Add("key: end"); lines.AddRange(Lesson.Typing(null, text)); } else lines.AddRange(Lesson.Typing(name, text));
            }
            else if (text.Length <= 2 && (t.Box == null || !t.Box.Box && t.Box.Kind != "item") && text.All(delegate(char c) { return IsKey(char.ToLowerInvariant(c).ToString()); })) { foreach (char c in text) Pressing(char.ToLowerInvariant(c).ToString(), t.W, t.Box, t.Last); return; }        // a tool of a drawing program, not a word
            else lines.AddRange(Lesson.Typing(null, text));
            if (lines.Count == 0) return;
            if (name != null)
            {
                // The text box is found by its name, so the way into it does not matter; and the last text in it is the one that counts.
                while (shots.Count > 0) { Shot x = shots[shots.Count - 1]; if (x.S.At != null && x.S.At.Hand != null) break; if ((x.S.Op == "click" || x.S.Op == "double") && x.C != null && x.C.Same(t.Box) || (x.Key == "tab" || x.Key == "shift+tab") && x.Program == t.W.Program && lines[0].StartsWith("type: [", StringComparison.Ordinal) || lines[0].StartsWith("type: [", StringComparison.Ordinal) && x.S.Op == "type" && x.C != null && x.C.Same(t.Box) && Lesson.FieldOf(x.S) == name) shots.RemoveAt(shots.Count - 1); else break; }
            }
            for (int i = 0; i < lines.Count; i++) { bool types = lines[i].StartsWith("type:", StringComparison.Ordinal); Add(new Shot { S = new LessonStep { Do = lines[i], At = i == 0 ? at : PlaceFor(t), Ask = ask && types, Label = types ? name : null }, Program = t.W.Program, C = t.Box }, i == 0 ? t.From : t.Last); }
        }
        static bool Fits(string after, string text) { return text.Length > 0 && after.StartsWith(text, StringComparison.OrdinalIgnoreCase); }
        static LessonPlace PlaceFor(Typing t) { if (!t.Line) return new LessonPlace { Program = t.W.Program, Focus = t.Box == null ? null : t.Box.Kind }; Rect b = t.Box.Bounds; LessonPlace p = PlaceOf(t.W, t.Box, b.X + b.Width / 2, b.Y + b.Height / 2); p.Focus = t.Box.Kind; return p; }
    }
}
