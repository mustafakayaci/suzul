// "Beni izle, öğren" on a pretend desktop: a pretend user works in pretend windows, the recorder watches, and the real hands do it again there.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public static class RecorderTests
    {
        // ---------------------------------------------------------------- the pretend desktop

        sealed class Win
        {
            static int last = 0x100; public IntPtr H = new IntPtr(++last); public string Program = "", Title = "", Class = "W", App, Half; public Rect B = new Rect(0, 0, 800, 600); public bool Private, Above, Shell, Desktop, Own, Max, Fresh; public Win Owner; public List<Ctl> C = new List<Ctl>();
            public Ctl Add(string name, string kind, double x, double y, double w = 80, double h = 20) { var c = new Ctl { Name = name, Kind = kind, R = new Rect(x, y, w, h), W = this }; C.Add(c); return c; }
            public Ctl this[string name] { get { return C.First(delegate(Ctl c) { return c.Name == name; }); } }
        }
        sealed class Ctl
        {
            static int last; public readonly string Key = "k" + ++last; public string Name = "", Kind = "", Value = "", Caption, Parent, Id = ""; public Rect R; public Win W; public bool Pass, Multi, Radio, Hidden, Mute; public bool? On; public Action Do, Twice; public string Near;      // Mute: its text cannot be read
            public Rect Now { get { return new Rect(W.B.X + R.X, W.B.Y + R.Y, R.Width, R.Height); } }
            public Point Mid { get { Rect r = Now; return new Point(Math.Floor(r.X + r.Width / 2), Math.Floor(r.Y + r.Height / 2)); } }
        }

        /// <summary>Windows from front to back, a cursor, and what happens on a press.</summary>
        sealed class World
        {
            public List<Win> Z = new List<Win>(); public Ctl Cursor; public List<string> Log = new List<string>(); public Action<string> OnKey; public string Clip = "";
            public Win Front { get { return Z.FirstOrDefault(); } }
            public Win New(string program, string title, string app, double x = 0) { var w = new Win { Program = program, Title = title, App = app, B = new Rect(x, 0, 800, 600) }; Z.Add(w); return w; }
            public void Raise(Win w) { Z.Remove(w); Z.Insert(0, w); if (Cursor != null && Cursor.W != w) Cursor = null; }
            public void Close(Win w) { Z.Remove(w); if (Cursor != null && Cursor.W == w) Cursor = null; }
            public Win Of(IntPtr h) { return Z.FirstOrDefault(delegate(Win w) { return w.H == h; }); }
            public Win Hit(Point p) { return Z.FirstOrDefault(delegate(Win w) { return w.B.Contains(p); }); }
            public Ctl At(Point p) { Win w = Hit(p); return w == null ? null : w.C.Where(delegate(Ctl c) { return !c.Hidden && c.Now.Contains(p); }).OrderBy(delegate(Ctl c) { return c.R.Width * c.R.Height; }).FirstOrDefault(); }
            public void Press(Point p, bool right, int times)
            {
                Win w = Hit(p); Ctl c = At(p); if (w == null) return; if (w != Front) Raise(w); Log.Add((right ? "right " : times == 2 ? "double " : "") + (c == null ? "(" + (p.X - w.B.X) + "," + (p.Y - w.B.Y) + ")" : c.Name) + " @" + w.Program); if (c == null || right) return;
                if (c.Kind == "edit" || c.Kind == "combo") Cursor = c; if (c.On != null) c.On = c.Radio || !c.On.Value; for (int i = 0; i < times; i++) if (c.Do != null) c.Do(); if (times == 2 && c.Twice != null) c.Twice();
            }
            public void Text(string s) { if (Cursor == null) { Log.Add("lost " + s); return; } Cursor.Value += s; }
            public void Keys(string k)
            {
                Log.Add("key " + k); if (OnKey != null) OnKey(k); if (Cursor == null) return; if (k == "backspace" && Cursor.Value.Length > 0) Cursor.Value = Cursor.Value.Substring(0, Cursor.Value.Length - 1); if (k == "ctrl+c") Clip = Cursor.Value; if (k == "ctrl+v") Cursor.Value += Clip; if (k == "enter" && Cursor.Multi) Cursor.Value += "\n";
                if (k == "tab") { List<Ctl> all = Cursor.W.C.Where(delegate(Ctl c) { return c.Kind == "edit"; }).ToList(); Cursor = all[(all.IndexOf(Cursor) + 1) % all.Count]; }
            }
        }

        sealed class Sight : ISight
        {
            readonly World w; public bool Late { get; set; } public Func<Ctl, SeenControl> Bend; public Dictionary<string, string> Files = new Dictionary<string, string>(); public int Looks; public Sight(World w) { this.w = w; }
            public SeenWindow Window(IntPtr h)
            {
                Win x = h == IntPtr.Zero ? w.Front : w.Of(h); if (x == null) return null; Win main = x.Owner ?? x;
                return new SeenWindow { Handle = main.H, Root = x.H, Program = main.Program, Title = x.Title, Class = x.Class, App = main.App, Bounds = x.B, Dialog = x.Owner != null, Own = x.Own, Shell = x.Shell || x.Desktop, Desktop = x.Desktop, Private = x.Private, Above = x.Above, Maximized = main.Max, Half = x.Half, Fresh = x.Fresh };
            }
            public SeenControl Of(Ctl c)
            {
                if (c == null) return null; if (Bend != null) return Bend(c);
                var s = new SeenControl { Name = c.Name, Kind = c.Kind, Parent = c.Parent, Id = c.Id, Key = c.Key, Bounds = c.Now, On = c.On, Radio = c.Radio, Password = c.Pass, Multi = c.Multi, Caption = c.Caption, Root = c.W.H, Source = c };
                if (c.Name == "") { Ctl n = c.W.C.Where(delegate(Ctl o) { return o.Name != ""; }).OrderBy(delegate(Ctl o) { return (o.Mid - c.Mid).Length; }).FirstOrDefault(); if (n != null) { s.Near = n.Name; s.NearAt = n.Mid; } } return s;
            }
            public SeenControl At(int x, int y) { Looks++; Ctl c = w.At(new Point(x, y)); Win h = w.Hit(new Point(x, y)); return c != null ? Of(c) : h == null ? null : new SeenControl { Root = h.H }; }
            public SeenControl Focus() { return w.Cursor != null ? Of(w.Cursor) : w.Front == null ? null : new SeenControl { Root = w.Front.H, Key = "w" + w.Front.H }; }
            public string Value(SeenControl b) { var c = b == null ? null : b.Source as Ctl; return c == null || c.Pass || c.Mute || c.Multi ? null : c.Value; }
            public string Letters(RawInput k, out bool dead) { dead = k.Data == 1; return ((char)k.Scan).ToString(); }
            public int DoubleMs { get { return 500; } }
            public string AppNamed(string name) { return name == "Spotify" ? name : null; }
            public string DesktopFile(string name) { string p; return Files.TryGetValue(name, out p) ? p : null; }
        }

        /// <summary>Somebody at the mouse and the keyboard, with a clock of his own. The recorder sees each event before the world reacts, as a hook does.</summary>
        sealed class User
        {
            public readonly World W; public readonly Sight S; public readonly Recorder R; public long T = 5000; public bool Mask; public User(World w) { W = w; S = new Sight(w); R = new Recorder(S); }
            IntPtr F { get { return W.Front == null ? IntPtr.Zero : W.Front.H; } }
            void Feed(RawInput e) { e.Time = T; R.Feed(e); }
            public User Wait(int ms) { for (int i = 0; i < ms; i += 100) { T += 100; R.Tick(T); } return this; }
            public void Mouse(RawKind k, Point p, byte mods = 0, int data = 0) { Win h = W.Hit(p); Feed(new RawInput { Kind = k, X = (int)p.X, Y = (int)p.Y, Mods = mods, Data = data, Window = h == null ? IntPtr.Zero : h.H, Front = F }); }
            public User At(Point p, bool right = false, byte mods = 0) { Mouse(right ? RawKind.Right : RawKind.Down, p, mods); T += 70; Mouse(right ? RawKind.RightUp : RawKind.Up, p, mods); W.Press(p, right, 1); T += 300; R.Tick(T); return this; }
            public User Click(Ctl c, byte mods = 0) { return At(c.Mid, false, mods); }
            public User Right(Ctl c) { return At(c.Mid, true); }
            public User Double(Ctl c) { Point p = c.Mid; for (int i = 0; i < 2; i++) { Mouse(RawKind.Down, p); T += 40; Mouse(RawKind.Up, p); T += 90; } W.Press(p, false, 2); T += 300; R.Tick(T); return this; }
            public User Drag(params Point[] way)
            {
                Mouse(RawKind.Down, way[0]); T += 60; for (int i = 1; i < way.Length; i++) { Point a = way[i - 1], b = way[i]; int n = Math.Max(1, (int)((b - a).Length / 7)); for (int k = 1; k <= n; k++) { Mouse(RawKind.Move, a + (b - a) * k / n); T += 8; } } Mouse(RawKind.Up, way[way.Length - 1]); T += 200; R.Tick(T); return this;
            }
            public User Wheel(Point p, int notches, byte mods = 0) { for (int i = 0; i < Math.Abs(notches); i++) { Mouse(RawKind.Wheel, p, mods, notches > 0 ? 120 : -120); T += 40; } return this; }
            static ushort Vk(char c) { return c == ' ' ? (ushort)0x20 : char.IsLetter(c) && c < 128 ? (ushort)char.ToUpperInvariant(c) : char.IsDigit(c) ? c : (ushort)0xBA; }
            public User Type(string s, int each = 60)
            {
                foreach (char c in s)
                {
                    bool dead = c == '\u0001'; char d = dead ? '^' : c; bool gr = c == '@' || c == '€'; Feed(new RawInput { Kind = RawKind.Key, Vk = Mask ? (ushort)0 : gr ? (ushort)'Q' : Vk(d), Scan = Mask ? (ushort)0 : d, Masked = Mask, Data = dead ? 1 : 0, Mods = gr ? RawInput.AltGr : char.IsUpper(c) ? RawInput.Shift : (byte)0, Window = F });
                    if (!dead) W.Text(d.ToString()); T += each; if (T / 100 != (T - each) / 100) R.Tick(T);
                }
                return this;
            }
            public User Key(string name, ushort vk, byte mods = 0) { Feed(new RawInput { Kind = RawKind.Key, Vk = vk, Mods = mods, Scan = vk >= 0x41 && vk <= 0x5A ? (ushort)(vk + 32) : (ushort)0, Window = F }); R.Unsure(); W.Keys(name); T += 90; R.Tick(T); return this; }
            public User Enter() { return Key("enter", 0x0D); }
            public User Tab() { return Key("tab", 9); }
            public User Esc() { return Key("esc", 0x1B); }
            public User Switch(Win to) { Feed(new RawInput { Kind = RawKind.Key, Vk = 9, Mods = RawInput.Alt, Window = F }); W.Raise(to); T += 200; R.Tick(T); return Wait(900); }
            public List<LessonStep> End() { R.End("asked"); return R.Steps(); }
            public string Steps() { return string.Join(" ; ", End().Select(delegate(LessonStep s) { return s.Do; }).ToArray()); }
        }

        // ---------------------------------------------------------------- the same desktop for the hands

        sealed class WorldDesk : Desk
        {
            public readonly World W; public Point Mouse; Ctl down; public WorldDesk(World w) { W = w; }
            static Ctl C(UiElement e, World w) { return w.Z.SelectMany(delegate(Win x) { return x.C; }).FirstOrDefault(delegate(Ctl c) { return c.Key == (string)Tags[e]; }); }
            public static readonly Dictionary<UiElement, object> Tags = new Dictionary<UiElement, object>();
            public override int Patience(int ms) { return ms / 20; }
            public override bool UserActive(int ms) { return false; }
            public override IntPtr Foreground() { return W.Front == null ? IntPtr.Zero : W.Front.H; }
            public override bool Exists(IntPtr h) { return W.Of(h) != null; }
            public override bool Shown(IntPtr h) { return W.Of(h) != null; }
            public override bool Minimized(IntPtr h) { return false; }
            public override bool Maximized(IntPtr h) { Win w = W.Of(h); return w != null && w.Max; }
            public override bool Enabled(IntPtr h) { return true; }
            public override bool Hung(IntPtr h) { return false; }
            public override string Process(IntPtr h) { Win w = W.Of(h); return w == null ? "" : w.Program; }
            public override string Title(IntPtr h) { Win w = W.Of(h); return w == null ? "" : w.Title; }
            public override string ClassOf(IntPtr h) { Win w = W.Of(h); return w == null ? "" : w.Class; }
            public override bool Blocked(IntPtr h) { Win w = W.Of(h); return w != null && w.Private; }
            public override bool IsWeb(IntPtr h) { return false; }
            public override bool RunsAbove(IntPtr h) { return false; }
            public override Rect Bounds(IntPtr h) { Win w = W.Of(h); return w == null ? Rect.Empty : w.B; }
            public override HashSet<IntPtr> ShownWindows() { return new HashSet<IntPtr>(W.Z.Select(delegate(Win w) { return w.H; })); }
            public override IntPtr FrontWindow(IntPtr h) { Win d = W.Z.FirstOrDefault(delegate(Win w) { return w.Owner != null && w.Owner.H == h; }); return d == null ? h : d.H; }
            public override string FrontTitle(IntPtr h) { return Title(FrontWindow(h)); }
            public override bool TakesLetters(IntPtr h) { return FrontWindow(h) != h; }
            public override string DefaultButton(IntPtr h) { return ""; }
            public override bool IsInFront(IntPtr h) { return W.Front != null && (W.Front.H == h || W.Front.Owner != null && W.Front.Owner.H == h); }
            public override void Activate(IntPtr h) { Win w = W.Of(h); if (w != null) W.Raise(w); }
            public override void Show(IntPtr h, int c) { W.Log.Add("show " + c); Win w = W.Of(h); if (w != null) w.Max = c == Native.SW_MAXIMIZE; }
            public override void Close(IntPtr h) { Win w = W.Of(h); W.Log.Add("close " + w.Program); W.Close(w); }
            public override Point Cursor() { return Mouse; }
            public override void Move(Point p) { Mouse = p; if (Held) Way.Add(p); }
            public override void Nudge(Point p) { }
            public override int DoubleClickMs() { return 5; }
            public override bool PopupOpen(IntPtr h) { return false; }
            public bool Held; public List<Point> Way = new List<Point>();
            public override bool ButtonHeld() { return Held; }
            public override bool ModifierHeld() { return false; }
            public override bool Reaches(Point p, IntPtr h) { Win w = W.Hit(p); return w != null && (w.H == h || w.Owner != null && w.Owner.H == h); }
            public override void Click(Point at, bool right, int times) { Mouse = at; W.Press(at, right, times); }
            public override void Hold(bool d, Point? at) { if (at != null) Mouse = at.Value; Held = d; if (d) { down = W.At(Mouse); Way.Clear(); Way.Add(Mouse); } else { Ctl up = W.At(Mouse); W.Log.Add("drag " + (down == null ? "?" : down.Name) + " > " + (up == null ? "?" : up.Name)); } }
            public override void Wheel(bool side, int n) { W.Log.Add("wheel " + n + " at " + (Mouse.X - W.Front.B.X) + "," + (Mouse.Y - W.Front.B.Y)); }
            public override void ZoomWheel(int n, Func<bool> go) { }
            public override bool Insert(IntPtr h, string s) { return false; }
            public override bool Text(string s, Func<bool> go) { W.Text(s); return true; }
            public override void SelectAll(IntPtr h) { if (W.Cursor != null) W.Cursor.Value = ""; }
            public override void Keys(IList<ushort> k)
            {
                var n = new Dictionary<ushort, string> { { 0x11, "ctrl" }, { 0x12, "alt" }, { 0x10, "shift" }, { 0x0D, "enter" }, { 9, "tab" }, { 0x1B, "esc" }, { 8, "backspace" }, { 0x28, "down" }, { 0x23, "end" } }; W.Keys(string.Join("+", k.Select(delegate(ushort v) { string s; return n.TryGetValue(v, out s) ? s : ((char)v).ToString().ToLowerInvariant(); }).ToArray()));
            }
            public override int KeyFor(char c, IntPtr h) { return -1; }
            public override bool Mute(bool off, Func<bool> c) { return true; }
            public override bool Volume(int p, Func<bool> c) { return true; }
            public override FocusInfo Focus(Func<bool> c) { return W.Cursor == null ? new FocusInfo { Name = "pencere" } : new FocusInfo { Name = W.Cursor.Name, Kind = W.Cursor.Kind, IsPassword = W.Cursor.Pass, OneLine = !W.Cursor.Multi }; }
            public override FocusInfo ClassicFocus(IntPtr h) { return null; }
            public override bool IsCommandBox(IntPtr h, string name, AutomationElement box, Func<bool> c) { return false; }
            public override Rect? Now(UiElement e, string wanted, int worst, Func<bool> c) { Ctl x = C(e, W); return x == null || x.Hidden ? (Rect?)null : x.Now; }
            public override string State(UiElement e, Func<bool> c) { Ctl x = C(e, W); return x == null || x.On == null ? null : x.Radio ? (x.On.Value ? "Selected" : "NotSelected") : x.On.Value ? "On" : "Off"; }
            public override string Covering(UiElement e, Point p, Func<bool> c) { return null; }
            public override string AccessKey(UiElement e, Func<bool> c) { return ""; }
            public override List<string> TextsNear(AutomationElement e, Func<bool> c) { return new List<string>(); }
            public override List<string> Around(UiElement e, Func<bool> c) { Ctl x = C(e, W); return x == null || x.Parent == null ? new List<string>() : new List<string> { x.Parent }; }
            public override bool HasCursor(UiElement e, Func<bool> c) { return true; }
            public override PressResult Press(UiElement e, bool twice, IntPtr t, Func<bool> c) { return PressResult.No; }
            public override bool SetValue(UiElement e, string s, bool web, Func<bool> c) { Ctl x = C(e, W); if (x == null || x.Multi) return false; x.Value = s; W.Cursor = x; return true; }
            public override bool SetFocus(UiElement e, Func<bool> c) { Ctl x = C(e, W); if (x == null) return false; W.Cursor = x; return true; }
            public override string Read(AutomationElement e, Func<bool> c) { return W.Cursor == null ? null : W.Cursor.Value; }
            public override string BeforeCursor(AutomationElement e, int n, Func<bool> c) { return null; }
            public override void OpenAddress(string a) { W.Log.Add("address " + Path.GetFileName(a)); if (OnApp != null) OnApp(a); }
            public override void OpenApp(string id) { W.Log.Add("app " + id); if (OnApp != null) OnApp(id); }
            public Action<string> OnApp; public List<AppEntry> Menu = new List<AppEntry>(); public override List<AppEntry> ReadApps() { return Menu; }
        }

        sealed class WorldEyes : IEyes, IWindowWatch
        {
            readonly World w; HashSet<IntPtr> known = new HashSet<IntPtr>(); public WorldEyes(World w) { this.w = w; }
            public IntPtr Target { get; set; }
            public CaptureInfo LastCapture { get { return null; } }
            public List<UiElement> List(bool text)
            {
                var l = new List<UiElement>(); foreach (Win x in w.Z) if (x.H == Target || x.Owner != null && x.Owner.H == Target) foreach (Ctl c in x.C) { if (c.Name == "" || c.Hidden) continue; var e = new UiElement { Name = c.Name, Norm = TextTools.Norm(c.Name), Kind = c.Kind, Bounds = c.Now, On = c.On, IsPassword = c.Pass, Source = AutomationElement.RootElement }; WorldDesk.Tags[e] = c.Key; l.Add(e); } return l;
            }
            public UiElement Find(string name, bool edit, int ms, Func<bool> cancelled) { string n = NameMatch.Query(name); return List(false).Where(delegate(UiElement e) { return (!edit || e.Kind == "edit") && NameMatch.Rank(e.Norm, n) < NameMatch.None; }).OrderBy(delegate(UiElement e) { return NameMatch.Rank(e.Norm, n); }).FirstOrDefault(); }
            public string Describe() { return "WINDOW: test"; }
            public byte[] Capture(int edge) { return null; }
            public List<IntPtr> Windows(string name) { return w.Z.Where(delegate(Win x) { return x.App != null && x.Owner == null && TextTools.Norm(x.App) == TextTools.Norm(name); }).Select(delegate(Win x) { return x.H; }).ToList(); }
            public List<string> OpenWindowNames() { return new List<string>(); }
            public bool IsUsable(IntPtr h) { Win x = w.Of(h); return x != null && !x.Own && !x.Shell && !x.Desktop; }
            public void BeginPlan(bool newCommand) { known = new HashSet<IntPtr>(w.Z.Select(delegate(Win x) { return x.H; })); }
            public void EndPlan() { }
            public void Acted(bool keep) { }
            public bool AdoptNewWindow() { Win t = w.Of(Target), n = w.Z.FirstOrDefault(delegate(Win x) { return x.Owner == null && !known.Contains(x.H) && t != null && x.Program == t.Program; }); if (n == null) return false; known.Add(n.H); Target = n.H; return true; }
        }

        sealed class NoOverlay : IOverlay { public void Glide(Point a, Point b, int ms) { } public void Ripple(Point p) { } public void Box(Rect r, string s, int ms) { } public void Circle(Rect r, string s, int ms) { } public void Arrow(Point p, string s, int ms) { } public void Note(string s, Rect? r, int ms) { } public void HidePointer() { } public void Clear() { } public bool IsOwnWindow(IntPtr h) { return false; } }

        /// <summary>Does the learned steps on a desktop with the real hands.</summary>
        sealed class Again
        {
            public readonly World W; public readonly WorldDesk D; public readonly WorldEyes E; public readonly Hands H; public readonly List<string> Asked = new List<string>(); public bool Yes = true; public Action OnAsk; public PlanResult Result;
            public Again(World w) { W = w; w.Log.Clear(); D = new WorldDesk(w); E = new WorldEyes(w) { Target = w.Front == null ? IntPtr.Zero : w.Front.H }; H = new Hands(E, new NoOverlay(), delegate(string q, Func<bool> c) { Asked.Add(q); if (OnAsk != null) OnAsk(); return Yes; }, D); }
            public string Do(List<LessonStep> steps) { var run = new LessonRun("iş", steps); Result = H.Run(run.Plan, new PlanContext { Lesson = run }); return Result.Ok ? string.Join("; ", W.Log.ToArray()) : "stopped: " + Result.Error; }
        }

        // ---------------------------------------------------------------- tests

        public static void Run(Check c)
        {
            Settings s = Settings.Current; string mouse = s.Mouse, language = s.Language; int glide = s.GlideMs; bool pixels = s.ReadPixels;
            try
            {
                s.Mouse = "real"; s.Language = "tr"; s.GlideMs = 0; s.ReadPixels = true;
                Clicks(c); Forms(c); Letters(c); Wandering(c); Wheels(c); Drags(c); Doubles(c); Secrets(c); Unseen(c); Crash(c); Dialogs(c); SameNames(c); Nameless(c); Menus(c); Switches(c); Privates(c); Endings(c); Captions(c); Coming(c); Own(c); Special(c); Desktop(c); Texts(c); Late(c); Names(c);
                Words(c); Typing(c); Talk(c); Values(c); Stored(c); Life(c); Hooks(c); Keyboard(c); Mark(c); Real(c); Window(c);
            }
            finally { s.Mouse = mouse; s.Language = language; s.GlideMs = glide; s.ReadPixels = pixels; }
        }

        static World Shop(out Win a) { var w = new World(); a = w.New("rapor", "Raporlar", "Rapor Programı"); a.Add("Raporlar", "button", 20, 20); a.Add("Yeni", "button", 20, 60); a.Add("Ad", "edit", 200, 20, 200); a.Add("Tarih", "edit", 200, 60, 200); a.Add("Kaydet", "button", 200, 120); return w; }

        static void Clicks(Check c)
        {
            Win a; World w = Shop(out a); var u = new User(w); u.Wait(900).Click(a["Raporlar"]).Wait(2000).Click(a["Yeni"]); List<LessonStep> l = u.End();
            c.Equal("open: Rapor Programı|click: Raporlar|click: Yeni", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "clicks: names"); c.That(l[2].At.Wait >= 2000 && l[1].At.Program == "rapor" && l[1].At.Kind == "button", "clicks: place and pause");
            a.B.X = 300; a.B.Y = 90; w.Raise(w.New("baska", "Başka", "Başka", 0)); c.Equal("Raporlar @rapor; Yeni @rapor", new Again(w).Do(l), "clicks: again, from another window and with this one moved");
        }

        static void Forms(Check c)
        {
            Win a; World w = Shop(out a); var u = new User(w); u.Click(a["Ad"]).Type("Ayşem").Key("backspace", 8).Tab().Type("12.12.2026").Click(a["Kaydet"]); List<LessonStep> l = u.End();
            c.Equal("open: Rapor Programı|type: [Ad] = Ayşe|type: [Tarih] = 12.12.2026|click: Kaydet", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "form: corrections, Tab and the click into the box are gone");
            a["Ad"].Value = "eski"; a["Tarih"].Value = ""; c.Equal("Kaydet @rapor", new Again(w).Do(l), "form: again"); c.Equal("Ayşe 12.12.2026", a["Ad"].Value + " " + a["Tarih"].Value, "form: boxes");
            w = Shop(out a); u = new User(w); u.Click(a["Ad"]).Type("abc").Key("left", 0x25).Key("backspace", 8); a["Ad"].Value = "ac"; c.Equal("open: Rapor Programı ; type: [Ad] = ac", u.Steps(), "form: after moving in the box its content counts");
            w = Shop(out a); a["Ad"].Value = "Sayın "; u = new User(w); u.Click(a["Ad"]).Type("Ali"); c.Equal("open: Rapor Programı ; click: Ad ; key: end ; type: Ali", u.Steps(), "form: written behind what was there");
            w = Shop(out a); a["Ad"].Value = ""; u = new User(w); u.Click(a["Ad"]).Type("Ali").Click(a["Tarih"]).Click(a["Ad"]).Type("Can"); c.That(u.Steps().EndsWith("click: Ad ; key: end ; type: Can", StringComparison.Ordinal), "form: back in the first box");
        }

        static void Letters(Check c)
        {
            Win a; World w = Shop(out a); var u = new User(w); u.Click(a["Ad"]).Type("çığ öşü İ@x.com €", 25); c.Equal("open: Rapor Programı ; type: [Ad] = çığ öşü İ@x.com €", u.Steps(), "letters: Turkish, fast, AltGr");
            w = Shop(out a); u = new User(w); u.Click(a["Ad"]).Type("t\u0001ete"); c.That(u.Steps().EndsWith("= tête", StringComparison.Ordinal), "letters: a dead key and its letter");
            c.Equal("ê|^|é|^x|ñ|^^", Accents.Join('^', "e") + "|" + Accents.Join('^', " ") + "|" + Accents.Join('´', "e") + "|" + Accents.Join('^', "x").Replace("x\u0302", "^x") + "|" + Accents.Join('~', "n") + "|" + Accents.Join('^', "^"), "letters: accents");
            w = Shop(out a); u = new User(w); u.Click(a["Raporlar"]); for (int i = 0; i < 23; i++) { u.Key("down", 0x28); u.T -= 60; } u.Enter(); c.Equal("open: Rapor Programı ; click: Raporlar ; key: down x23 ; key: enter", u.Steps(), "letters: a held key is one step");
            w = Shop(out a); u = new User(w); u.Click(a["Raporlar"]).Type("v").Click(a["Yeni"]); c.Equal("open: Rapor Programı ; click: Raporlar ; key: v ; click: Yeni", u.Steps(), "letters: one letter outside of a box is a key");
            w = Shop(out a); a.Add("Metin", "edit", 20, 200, 400, 300).Multi = true; u = new User(w); u.Click(a["Metin"]).Type("bir").Enter().Type("iki C:\\new"); List<LessonStep> l = u.End(); c.Equal("open: Rapor Programı|click: Metin|type: bir\\niki C:\\\\new", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "letters: lines of a text");
            a["Metin"].Value = ""; w.Cursor = null; new Again(w).Do(l); c.Equal("bir\niki C:\\new", a["Metin"].Value, "letters: lines again");
        }

        static void Wandering(Check c)
        {
            Win a; World w = Shop(out a); Win b = w.New("tablo", "Tablo", "Tablo", 850), d = w.New("muzik", "Müzik", "Müzik", 1700); b.Add("Hücre", "edit", 20, 20, 200); a["Ad"].Value = "42"; var u = new User(w);
            u.Click(a["Ad"]).Key("ctrl+c", 0x43, RawInput.Ctrl).Switch(d).Switch(b).Click(b["Hücre"]).Key("ctrl+v", 0x56, RawInput.Ctrl).Switch(a).Click(a["Kaydet"]); List<LessonStep> l = u.End();
            c.Equal("open: Rapor Programı|click: Ad|key: ctrl+c|open: Tablo|click: Hücre|key: ctrl+v|open: Rapor Programı|click: Kaydet", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "windows: only passing through is no step");
            b["Hücre"].Value = ""; w.Raise(d); new Again(w).Do(l); c.Equal("42", b["Hücre"].Value, "windows: copied from one to the other again");
            w = Shop(out a); b = w.New("tablo", "Tablo", "Tablo", 850); u = new User(w); u.Click(a["Yeni"]).Switch(b).Switch(a).Click(a["Kaydet"]); c.Equal("open: Rapor Programı ; click: Yeni ; click: Kaydet", u.Steps(), "windows: there and back again is nothing");
            w = Shop(out a); b = w.New("tablo", "Tablo", "Tablo", 850); b.Add("Sil", "button", 20, 20); u = new User(w); u.Click(a["Yeni"]).Click(b["Sil"]); c.Equal("open: Rapor Programı ; click: Yeni ; open: Tablo ; click: Sil", u.Steps(), "windows: a click right into another window");
            // Two programs that are started and left alone.
            w = new World(); Win bar = w.New("explorer", "", null); bar.Shell = true; u = new User(w); u.Click(bar.Add("Chrome", "button", 5, 5)); Win n = w.New("chrome", "Chrome", "Chrome"); n.Fresh = true; w.Raise(n); u.Wait(1200); w.Raise(bar); u.Click(bar["Chrome"]); Win m = w.New("spotify", "Spotify", "Spotify"); m.Fresh = true; w.Raise(m); u.Wait(1200); c.Equal("open: Chrome ; open: Spotify", u.Steps(), "windows: started from the taskbar");
        }

        static void Wheels(Check c)
        {
            Win a; World w = Shop(out a); var u = new User(w); var p = new Point(400, 400); u.Click(a["Yeni"]).Wheel(p, -12).Wheel(p, 4).Click(a["Kaydet"]).Wheel(p, 3).Wheel(p, -3).Click(a["Yeni"]).Wheel(p, 2, RawInput.Ctrl); List<LessonStep> l = u.End();
            c.Equal("open: Rapor Programı|click: Yeni|scroll: down 8|click: Kaydet|click: Yeni|key: ctrl++ x2", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "wheel: sums up, back and forth is nothing, Ctrl is zoom");
            c.That(new Again(w).Do(l.Take(3).ToList()).EndsWith("wheel -8 at 400,400", StringComparison.Ordinal), "wheel: over the same place again"); w = Shop(out a); u = new User(w); u.Click(a["Yeni"]).Wheel(p, -70); c.That(u.Steps().EndsWith("scroll: down 30 ; scroll: down 30 ; scroll: down 10", StringComparison.Ordinal), "wheel: long ways in pieces");
        }

        static void Drags(Check c)
        {
            Win a; World w = Shop(out a); a.Add("Fatura.pdf", "item", 20, 300); a.Add("Arşiv", "item", 300, 300); var u = new User(w); u.Drag(a["Fatura.pdf"].Mid, a["Arşiv"].Mid); List<LessonStep> l = u.End(); c.Equal("drag: Fatura.pdf > Arşiv", l[1].Do, "drag: from name to name");
            a["Arşiv"].R = new Rect(500, 420, 80, 20); c.Equal("drag Fatura.pdf > Arşiv", new Again(w).Do(l), "drag: again, although the folder lies elsewhere");
            w = Shop(out a); a.Add("", "", 0, 150, 800, 450); u = new User(w); u.Drag(new Point(100, 200), new Point(300, 200), new Point(300, 400), new Point(100, 200)); l = u.End(); c.Equal("drag: @100,200 > @300,200 > @300,400 > @100,200", l[1].Do, "drag: a drawn line keeps its corners and nothing else");
            var g = new Again(w); g.Do(l); c.That(g.Result.Ok && g.D.Way.Count > 5 && g.D.Way.Contains(new Point(300, 400)), "drag: drawn again: " + g.Result.Error); a.B = new Rect(0, 0, 900, 600); g = new Again(w); c.That(g.Do(l).Contains("looks different") && g.D.Way.Count == 0, "drag: not in a window of another size");
            var circle = new List<Point>(); for (int i = 0; i <= 400; i++) circle.Add(new Point(200 + 150 * Math.Cos(i * Math.PI / 200), 200 + 150 * Math.Sin(i * Math.PI / 200))); List<Point> thin = Recorder.Thin(circle, 40); c.That(thin.Count >= 12 && thin.Count <= 40, "drag: a circle keeps enough points: " + thin.Count);
        }

        static void Doubles(Check c)
        {
            Win a; World w = Shop(out a); a.Add("Rapor.docx", "item", 20, 300); a.Add("Haberler", "link", 20, 340); a.Add("7", "button", 20, 380); a.Add("Özet", "tab", 200, 380); var u = new User(w); u.Double(a["Rapor.docx"]); c.Equal("open: Rapor Programı ; double: Rapor.docx", u.Steps(), "double: a file");
            u = new User(w); u.Double(a["Haberler"]).Wait(3000).Double(a["7"]).Click(a["Özet"]).Click(a["Özet"]); c.Equal("open: Rapor Programı ; click: Haberler ; click: 7 ; click: 7 ; click: Özet", u.Steps(), "double: once for a link and a tab, twice for a button");
        }

        static void Secrets(Check c)
        {
            Win a; World w = Shop(out a); a.Add("Parola", "edit", 200, 200, 200).Pass = true; var u = new User(w); u.Click(a["Ad"]).Type("ayse").Tab().Tab().Type("gizli123"); c.Equal("password", u.R.Paused, "secret: it says that it looks away"); u.Enter().Click(a["Kaydet"]); c.That(u.R.Paused == null, "secret: and that it is back"); List<LessonStep> l = u.End();
            string all = string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()); c.That(!all.Contains("gizli") && all.Contains("type: [Ad] = ayse") && all.EndsWith("click: Kaydet", StringComparison.Ordinal), "secret: the password is in no step: " + all); c.Equal("password", l[l.Count - 1].At.Hand, "secret: the user does it himself next time");
            var g = new Again(w); g.OnAsk = delegate { w.Log.Add("user"); }; c.That(g.Do(l).EndsWith("user; Kaydet @rapor", StringComparison.Ordinal) && g.Asked.Count == 1, "secret: asks before it goes on"); g = new Again(w) { Yes = false }; c.That(g.Do(l).Contains("the user said no") && !w.Log.Contains("Kaydet @rapor"), "secret: No stops");
            w = Shop(out a); a.Add("PIN kodu", "edit", 200, 200, 200); u = new User(w); u.Click(a["PIN kodu"]).Type("1234").Click(a["Kaydet"]); c.Equal("open: Rapor Programı ; click: Kaydet", u.Steps(), "secret: a box that only its name gives away");
            foreach (string name in "Kredi kartı numarası|Kart Numaranız|Güvenlik kodunuz|SMS doğrulama kodunu gir|Onay kodu|Doğrulama kodunuz|Şifrenizi yazın|CVV|Enter the verification code|PIN kodunuz|Card number".Split('|')) c.That(Recorder.IsSecret(new SeenControl { Name = name, Kind = "edit" }), "secret: by its name: " + name);
            foreach (string id in "userPassword|login-password|card_number|cc-number|securityCode|otp-input|pin1".Split('|')) c.That(Recorder.IsSecret(new SeenControl { Name = "Alan", Id = id, Kind = "edit" }), "secret: by what the page calls it: " + id);
            foreach (string name in "Ad|Kart notu|Posta kodu|Ürün kodu|Pinterest'te ara|Telefon numarası|Kod|Kartvizit".Split('|')) c.That(!Recorder.IsSecret(new SeenControl { Name = name, Id = "pinterest-search", Kind = "edit" }), "secret: not " + name);
            // The program puts the cursor into the password box by itself, in the middle of a word.
            w = Shop(out a); a.Add("Parola", "edit", 200, 200, 200).Pass = true; u = new User(w); u.Click(a["Ad"]).Type("ali"); u.Wait(400); w.Cursor = a["Parola"]; u.Type("xy", 40); u.Wait(400); c.Equal("password", u.R.Paused, "secret: noticed by itself"); all = u.Steps(); c.That(all.EndsWith("[Ad] = ali", StringComparison.Ordinal), "secret: the letters that slipped in are wiped: " + all);
        }

        static void Unseen(Check c)
        {
            Win a; World w = Shop(out a); var u = new User(w) { Mask = true }; u.Click(a["Ad"]).Type("Ali"); a["Ad"].Value = "Ali"; u.Click(a["Kaydet"]); c.Equal("open: Rapor Programı ; type: [Ad] = Ali ; click: Kaydet", u.Steps(), "unseen: the box tells what the keys did not");
            w = Shop(out a); a["Ad"].Mute = true; u = new User(w) { Mask = true }; u.Click(a["Ad"]).Type("Ali"); List<LessonStep> l = u.End(); c.That(l.Count == 2 && l[1].Ask && l[1].Do == "type: [Ad] = " && u.R.Missed.Count == 1, "unseen: else it asks every time");
            c.Equal("open: Rapor Programı|type: [Ad] = Veli", string.Join("|", Lesson.Fill(l, new List<string> { "Veli" }).Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "unseen: the answer goes in"); c.That(Lesson.IsSound(l), "unseen: can be stored");
        }

        static void Crash(Check c)
        {
            Win a; World w = Shop(out a); Win b = w.New("tablo", "Tablo", "Tablo", 850); b.Add("Aç", "button", 20, 20); var u = new User(w); u.Click(a["Yeni"]); Point p = a["Kaydet"].Mid; u.Mouse(RawKind.Down, p); w.Close(a); u.T += 60; u.Mouse(RawKind.Up, p); u.Wait(900).Click(b["Aç"]); string all = u.Steps(); c.That(all.StartsWith("open: Rapor Programı ; click: Yeni", StringComparison.Ordinal) && all.EndsWith("click: Aç", StringComparison.Ordinal), "crash: the rest is still learned: " + all);
            w = Shop(out a); u = new User(w); u.Click(a["Yeni"]).Click(a["Kaydet"]); List<LessonStep> l = u.End(); a["Yeni"].Do = delegate { w.Close(a); }; var g = new Again(w); string r = g.Do(l); c.That(r.StartsWith("stopped", StringComparison.Ordinal) && g.Result.Done.Count == 2, "crash: while it is done again it stops: " + r);
        }

        static void Dialogs(Check c)
        {
            Win a; World w = Shop(out a); Win d = new Win { Program = "rapor", Title = "Dışa aktar", Class = "D", Owner = a, B = new Rect(200, 200, 300, 200) }; d.Add("Tamamla", "button", 200, 160); Ctl odd = d.Add("", "button", 20, 160, 30, 20); a["Yeni"].Do = delegate { if (!w.Z.Contains(d)) w.Z.Insert(0, d); };
            var u = new User(w); u.Click(a["Yeni"]).Click(odd).Click(d["Tamamla"]); List<LessonStep> l = u.End(); c.Equal("open: Rapor Programı|click: Yeni|click: @35,170|click: Tamamla", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "dialog: learned"); c.That(l[2].At.Dialog && l[2].At.Near == "Tamamla", "dialog: the place belongs to it");
            w.Close(d); d.B = new Rect(420, 330, 300, 200); c.Equal("Yeni @rapor;  @rapor; Tamamla @rapor", new Again(w).Do(l), "dialog: comes up at another place"); w.Close(d); d["Tamamla"].R = new Rect(100, 100, 80, 20); c.That(new Again(w).Do(l).Contains("looks different"), "dialog: looks different inside");
        }

        static void SameNames(Check c)
        {
            Win a; World w = Shop(out a); for (int i = 0; i < 3; i++) { Ctl x = a.Add("İndir", "button", 300, 200 + i * 40); x.Parent = "Dosya " + (i + 1); int k = i; x.Do = delegate { w.Log.Add("file " + (k + 1)); }; } var u = new User(w); u.Click(a.C[6]); List<LessonStep> l = u.End(); c.Equal("Dosya 2", l[1].At.Parent, "same names: what it lies in is kept");
            c.That(new Again(w).Do(l).Contains("file 2"), "same names: the right one"); double y = a.C[5].R.Y; a.C[5].R = new Rect(300, a.C[6].R.Y, 80, 20); a.C[6].R = new Rect(300, y, 80, 20); c.That(new Again(w).Do(l).Contains("file 2"), "same names: also in another order");
            foreach (Ctl x in a.C.Skip(5)) { x.Parent = null; x.R = new Rect(x.R.X, x.R.Y + 300, 80, 20); } string r = new Again(w).Do(l); c.That(r.Contains("there are several") && !w.Log.Exists(delegate(string s) { return s.StartsWith("file", StringComparison.Ordinal); }), "same names: no guess: " + r);
        }

        static void Nameless(Check c)
        {
            Win a; World w = Shop(out a); Ctl icon = a.Add("", "button", 300, 118, 24, 24); icon.Do = delegate { w.Log.Add("icon"); }; var u = new User(w); u.Click(icon); List<LessonStep> l = u.End(); c.Equal("click: @312,130", l[1].Do, "no name: its place"); c.Equal("Tarih", l[1].At.Near, "no name: and its neighbour");
            a.B.X = 77; c.That(new Again(w).Do(l).EndsWith("icon", StringComparison.Ordinal), "no name: the window may stand elsewhere"); a.B = new Rect(0, 0, 1000, 600); c.That(new Again(w).Do(l).Contains("looks different") && !w.Log.Contains("icon"), "no name: not in another size"); a.B = new Rect(0, 0, 800, 600); a["Tarih"].R = new Rect(200, 160, 200, 20); c.That(new Again(w).Do(l).Contains("looks different") && !w.Log.Contains("icon"), "no name: not when the neighbour moved");
            // A name that is gone: the place counts only when nothing else is there.
            w = Shop(out a); u = new User(w); u.Click(a["Kaydet"]); l = u.End(); l[1].At.Near = "Yeni"; l[1].At.NearX = 60; l[1].At.NearY = 70; a["Kaydet"].Name = "Sil"; string r = new Again(w).Do(l); c.That(r.Contains("something else") && w.Log.Count == 0, "no name: another button took the place: " + r); a["Sil"].Name = ""; c.Equal(" @rapor", new Again(w).Do(l), "no name: it lost its name");
            // It lost its name, and that name said what it does.
            w = Shop(out a); a.Add("Sil", "button", 300, 160); u = new User(w); u.Click(a["Sil"]); l = u.End(); l[1].At.Near = "Yeni"; l[1].At.NearX = 60; l[1].At.NearY = 70; a["Sil"].Name = ""; var g = new Again(w) { Yes = false }; r = g.Do(l); c.That(g.Asked.Count == 1 && g.Asked[0].Contains("“Sil”") && w.Log.Count == 0, "no name: what deletes is asked about by the name it had: " + r);
            // And the other way round: a place without a name has a button with one now.
            w = Shop(out a); icon = a.Add("", "button", 300, 118, 24, 24); u = new User(w); u.Click(icon); l = u.End(); icon.Name = "Arşivle"; r = new Again(w).Do(l); c.That(r.Contains("something else") && w.Log.Count == 0, "no name: a button with a name is another one: " + r); l[1].At.Parent = "Arşivle"; c.Equal("Arşivle @rapor", new Again(w).Do(l), "no name: the row it lies in may have one");
        }

        static void Menus(Check c)
        {
            Win a; World w = Shop(out a); a.Add("Dosya", "menu", 0, 0); var u = new User(w); u.Click(a["Dosya"]).Esc().Wait(1000).Right(a["Yeni"]).Esc().Wait(1000).Click(a["Kaydet"]); c.Equal("open: Rapor Programı ; click: Kaydet", u.Steps(), "menu: opened and closed again is nothing");
            // Dosya > (rest on) Yeni > Klasör, each in a window of its own.
            w = Shop(out a); a.Add("Dosya", "menu", 0, 0); Ctl sub = a.Add("Oluştur", "menu", 0, 220), leaf = a.Add("Klasör", "menu", 100, 220); u = new User(w); u.S.Bend = delegate(Ctl x) { return new SeenControl { Name = x.Name, Kind = x.Kind, Key = x.Key, Bounds = x.Now, Root = x == sub ? new IntPtr(1) : x == leaf ? new IntPtr(2) : a.H }; };
            u.S.Late = false; u.Click(a["Dosya"]); u.R.Hover(u.S.Of(sub), 40, 230, u.T); u.T += 400; u.R.Hover(u.S.Of(leaf), 140, 230, u.T); u.T += 100; u.S.Bend = delegate(Ctl x) { return new SeenControl { Name = x.Name, Kind = x.Kind, Key = x.Key, Bounds = x.Now, Root = a.H }; }; u.Click(leaf); c.Equal("open: Rapor Programı ; click: Dosya ; hover: Oluştur ; click: Klasör", u.Steps(), "menu: the rest that opens a submenu is a step");
        }

        static void Switches(Check c)
        {
            Win a; World w = Shop(out a); a.Add("Bildirimler", "check", 20, 300).On = false; a.Add("Haftalık", "check", 20, 340).On = false; a["Haftalık"].Radio = true; var u = new User(w); u.Click(a["Bildirimler"]).Click(a["Haftalık"]); List<LessonStep> l = u.End(); c.Equal("open: Rapor Programı|on: Bildirimler|on: Haftalık", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "switch: the state is learned, not the press");
            a["Haftalık"].On = false; string r = new Again(w).Do(l); c.That(r == "Haftalık @rapor" && a["Bildirimler"].On == true, "switch: what is on stays on: " + r); a["Bildirimler"].On = false; u = new User(w); u.Click(a["Bildirimler"]).Click(a["Bildirimler"]).Click(a["Yeni"]); c.Equal("open: Rapor Programı ; click: Yeni", u.Steps(), "switch: on and off again is nothing");
        }

        static void Privates(Check c)
        {
            Win a; World w = Shop(out a); Win t = w.New("cmd", "Terminal", "Terminal", 850); t.Private = true; t.Add("x", "edit", 10, 10, 300, 300); var u = new User(w); u.Click(a["Yeni"]).Switch(t); c.Equal("private", u.R.Paused, "private: says so"); w.Cursor = t["x"]; u.Type("rm -rf").Enter().Click(t["x"]).Switch(a).Click(a["Kaydet"]); List<LessonStep> l = u.End();
            c.Equal("open: Rapor Programı|click: Yeni|open: Rapor Programı|click: Kaydet", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "private: nothing of it is learned"); c.Equal("private", l[2].At.Hand, "private: the user does it himself");
            w = Shop(out a); t = w.New("mmc", "Yönetim", "Yönetim", 850); t.Above = true; u = new User(w); u.Click(a["Yeni"]).Switch(t); c.Equal("above", u.R.Paused, "private: a window that runs as administrator"); u.Switch(a); c.That(u.R.Paused == null, "private: over"); c.Equal("open: Rapor Programı ; click: Yeni", u.Steps(), "private: only looked at");
            c.That(ScreenSight.IsPrivateBrowser("msedge", "Banka - [InPrivate] - Microsoft Edge") && ScreenSight.IsPrivateBrowser("firefox", "Banka — Mozilla Firefox Gizli Gezinti") && ScreenSight.IsPrivateBrowser("chrome", "Yeni sekme - Google Chrome (Gizli)") && !ScreenSight.IsPrivateBrowser("chrome", "Gizlilik politikası - Google Chrome") && !ScreenSight.IsPrivateBrowser("winword", "InPrivate - Word"), "private: windows of browsers");
            foreach (string said in new[] { "Yeni sekme - Google Chrome (Gizli mod)", "New Tab - Google Chrome (Incognito)" }) c.That(PrivateWindow.IsTitle("chrome", said) && ScreenSight.IsPrivateBrowser("chrome", said), "private: the words of Chrome 158 itself: " + said);
        }

        static void Endings(Check c)
        {
            Win a; World w = Shop(out a); var u = new User(w); u.Click(a["Yeni"]).Esc(); u.T += 100; u.Esc(); c.That(u.R.Over && u.R.Why == "esc", "end: Esc twice"); c.Equal("open: Rapor Programı ; click: Yeni", u.Steps(), "end: without the Esc"); u.Click(a["Kaydet"]); c.Equal(2, u.R.Steps().Count, "end: nothing after it");
            w = Shop(out a); u = new User(w); u.Click(a["Yeni"]).Esc().Wait(1500).Esc(); c.That(!u.R.Over && u.Steps().EndsWith("key: esc ; key: esc", StringComparison.Ordinal), "end: two slow ones are keys");
            w = Shop(out a); u = new User(w); for (int i = 0; i < 130; i++) u.Click(i % 2 == 0 ? a["Yeni"] : a["Kaydet"]); c.That(u.R.Over && u.R.Why == "steps" && u.R.Steps().Count == Lesson.MostSteps, "end: a hundred steps: " + u.R.Steps().Count);
            w = Shop(out a); u = new User(w); u.Click(a["Yeni"]).Wait(299000); c.That(!u.R.Over, "end: not before five minutes"); u.Wait(2000); c.That(u.R.Over && u.R.Why == "time", "end: five minutes");
            w = Shop(out a); u = new User(w); c.Equal("", u.Steps(), "end: nothing done"); w = Shop(out a); u = new User(w); u.Click(a["Yeni"]).Click(a["Kaydet"]); u.R.DropLast(); c.Equal("open: Rapor Programı ; click: Yeni", u.Steps(), "end: the last step taken back");
        }

        static void Captions(Check c)
        {
            Win a; World w = Shop(out a); foreach (string s in new[] { "minimize", "maximize", "close", "bar" }) { Ctl x = a.Add(s == "bar" ? "" : s, "button", s == "bar" ? 100 : s == "minimize" ? 660 : 700, 560, s == "bar" ? 300 : 24); x.Caption = s; } a["close"].R = new Rect(560, 560, 20, 20); a["close"].Do = delegate { w.Close(a); };
            var u = new User(w); u.Click(a["Yeni"]).Click(a["maximize"]).Click(a["close"]); c.Equal("open: Rapor Programı ; click: Yeni ; window: maximize ; close: Rapor Programı", u.Steps(), "caption: buttons of the window"); Ctl bar = a.C.Last();
            w = Shop(out a); a.C.Add(bar); bar.W = a; u = new User(w); u.Click(a["Yeni"]).Drag(bar.Mid, bar.Mid + new System.Windows.Vector(120, -60)); c.Equal("open: Rapor Programı ; click: Yeni", u.Steps(), "caption: moving a window is nothing"); u = new User(w); u.Click(a["Yeni"]); u.Mouse(RawKind.Down, bar.Mid); u.Mouse(RawKind.Move, bar.Mid + new System.Windows.Vector(-90, 0)); a.Half = "left"; u.Mouse(RawKind.Up, bar.Mid + new System.Windows.Vector(-90, 0)); c.Equal("open: Rapor Programı ; click: Yeni ; window: left", u.Steps(), "caption: put on one half");
        }

        static void Coming(Check c)
        {
            Win a; World w = Shop(out a); a.Add("Siteyi aç", "link", 20, 300); Win b = w.New("chrome", "Site", "Chrome", 850); b.Add("Giriş", "button", 20, 20); a["Siteyi aç"].Do = delegate { w.Raise(b); }; var u = new User(w); u.Click(a["Siteyi aç"]).Wait(1500).Click(b["Giriş"]); List<LessonStep> l = u.End();
            c.Equal("open: Rapor Programı|click: Siteyi aç|click: Giriş", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "by itself: a window that comes needs no step"); w.Raise(a); c.Equal("Siteyi aç @rapor; Giriş @chrome", new Again(w).Do(l), "by itself: waits for it");
            a["Siteyi aç"].Do = null; a.Add("Giriş", "button", 20, 340); w.Raise(a); string r = new Again(w).Do(l); c.That(r.Contains("belongs to 'chrome'") && !w.Log.Contains("Giriş @rapor"), "by itself: never the same button of another program: " + r);
        }

        static void Own(Check c)
        {
            Win a; World w = Shop(out a); Win s = w.New("suzul", "Süzül", null, 850); s.Own = true; s.Add("Komut", "edit", 10, 10, 200); Win b = w.New("tablo", "Tablo", "Tablo", 1700); b.Add("Topla", "button", 20, 20); var u = new User(w);
            u.Click(a["Yeni"]).Click(s["Komut"]).Type("sesi yüzde 40 yap").Enter(); u.R.Own("key: volume 40"); w.Raise(a); u.Wait(900).Click(a["Kaydet"]); c.Equal("open: Rapor Programı ; click: Yeni ; key: volume 40 ; click: Kaydet", u.Steps(), "own: a command given meanwhile is a step, the words are not");
            w.Raise(a); u = new User(w); u.Click(a["Yeni"]); u.R.Own("open: Tablo"); w.Raise(b); u.Wait(900).Click(b["Topla"]); c.Equal("open: Rapor Programı ; click: Yeni ; open: Tablo ; click: Topla", u.Steps(), "own: opened by Süzül, once"); u = new User(w); u.R.Own("click: @4,5"); c.That(u.R.Missed.Count == 1 && u.R.Steps().Count == 0, "own: what cannot be repeated is told");
            w.Raise(a); u = new User(w); u.Click(a["Yeni"]).Key("", 0x20, RawInput.Ctrl | RawInput.Alt).Key("", 0x53, RawInput.Ctrl | RawInput.Alt); c.Equal("open: Rapor Programı ; click: Yeni", u.Steps(), "own: its shortcuts are no steps");
        }

        static void Special(Check c)
        {
            Win a; World w = Shop(out a); var u = new User(w); u.Click(a["Yeni"], RawInput.Ctrl); u.Mouse(RawKind.Middle, a["Yeni"].Mid); c.That(u.R.Missed.Count == 2 && u.Steps() == "open: Rapor Programı", "special: Ctrl with a click and the middle button are told");
            u = new User(w); u.Click(a["Yeni"]).Key("", 0xAF).Key("", 0xAF).Key("", 0x25, RawInput.Win).Key("", 0x44, RawInput.Win); c.Equal("open: Rapor Programı ; click: Yeni ; key: volumeup x2 ; window: left ; window: desktop", u.Steps(), "special: volume and Windows keys");
            u = new User(w); u.Click(a["Yeni"]).Key("", 0x53, RawInput.Ctrl | RawInput.Shift).Key("", 0x74).Key("", 0x73, RawInput.Alt); c.Equal("open: Rapor Programı ; click: Yeni ; key: ctrl+shift+s ; key: f5 ; close: Rapor Programı", u.Steps(), "special: shortcuts");
        }

        static void Desktop(Check c)
        {
            var w = new World(); Win d = w.New("explorer", "", null); d.Desktop = true; d.Add("Spotify", "item", 20, 20); d.Add("Bütçe", "item", 20, 100); d.Add("Garip", "item", 20, 180); var u = new User(w); u.S.Files["Bütçe"] = "C:\\Masa\\Bütçe.xlsx"; Win m = w.New("spotify", "Spotify", "Spotify", 850); m.Add("Çal", "button", 20, 20);
            d["Spotify"].Twice = delegate { w.Raise(m); }; u.Double(d["Spotify"]).Wait(1000).Click(m["Çal"]); w.Raise(d); u.Double(d["Bütçe"]).Double(d["Garip"]); List<LessonStep> l = u.End(); c.Equal("open: Spotify|click: Çal|open: found:0", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "desktop: programs and files"); c.That(u.R.Missed.Count == 1 && Lesson.Words(l[2]).Contains("Bütçe.xlsx"), "desktop: an unknown icon is told, a file has its name"); c.That(!new LessonRun("x", l).Rest(0).Contains("Bütçe"), "desktop: Claude gets no file name");
            Win x = new Win { Program = "excel", Title = "Bütçe - Excel", App = "Excel" }; var g = new Again(w); g.D.OnApp = delegate { w.Raise(x); }; string r = g.Do(l.Skip(2).ToList()); c.Equal("address Bütçe.xlsx", r, "desktop: the file again");
        }

        static void Texts(Check c)
        {
            Win a; World w = Shop(out a); w.Z[0].Program = "chrome"; a.Add("Adres ve arama çubuğu", "edit", 100, 0, 400); Ctl bar = a.C.Last(); var u = new User(w); u.Click(bar).Type("you"); bar.Value = "youtube.com"; u.Wait(500).Enter(); List<LessonStep> l = u.End(); c.Equal("open: Rapor Programı|type: [Adres ve arama çubuğu] = youtube.com|key: enter", string.Join("|", l.Select(delegate(LessonStep s) { return s.Do; }).ToArray()), "text: the address bar filled in the rest");
            var g = new Again(w); g.Do(l); c.That(g.Result.Ok && g.Asked.Count == 0, "text: Enter after an address needs no question: " + g.Result.Error); a.Add("Mesaj", "edit", 100, 500, 400); u = new User(w); u.Click(a["Mesaj"]).Type("selam").Enter(); a["Mesaj"].Value = ""; l = u.End(); g = new Again(w) { Yes = false }; g.Do(l); c.That(g.Asked.Count == 1 && !w.Log.Contains("key enter"), "text: sending asks each time");
        }

        static void Late(Check c)
        {
            Win a; World w = Shop(out a); var u = new User(w); Ctl yes = a.Add("Onay penceresi", "button", 400, 300); u.R.Hover(u.S.Of(yes), 440, 310, u.T); u.T += 100; u.S.Late = true; Point p = yes.Mid; a.C.Remove(yes); u.At(p); c.Equal("open: Rapor Programı ; click: Onay penceresi", u.Steps(), "late: what the pointer rested on counts when the answer is late");
            u = new User(w); u.S.Late = false; u.At(new Point(500, 300)); List<LessonStep> l = u.End(); c.Equal("click: @500,300", l[1].Do, "late: a place that nobody knows");
        }

        static void Names(Check c)
        {
            Win a; World w = Shop(out a); a.Add("Gelen Kutusu (12)", "item", 20, 300); var u = new User(w); u.Click(a["Gelen Kutusu (12)"]); List<LessonStep> l = u.End(); c.Equal("click: Gelen Kutusu", l[1].Do, "name: without the counter"); a["Gelen Kutusu (12)"].Name = "Gelen Kutusu (15)"; c.Equal("Gelen Kutusu (15) @rapor", new Again(w).Do(l), "name: another number is the same thing");
            w = Shop(out a); u = new User(w); u.Click(a["Kaydet"]); l = u.End(); l[1].At.Near = "Yeni"; a["Kaydet"].Name = "Farklı kaydet"; string r = new Again(w).Do(l); c.That(r.Contains("was not found") && w.Log.Count == 0, "name: a part of another name is not it: " + r);
            c.That(Lesson.NameFor("#5") == null && Lesson.NameFor("@10,20") == null && Lesson.NameFor("  ") == null && Lesson.NameFor("@ali") == "@ali" && Lesson.NameFor("A\r\n B") == "A B" && Lesson.NameFor("+") == "+", "name: what cannot stand in a plan"); string longName = Lesson.NameFor("Ayşe Yılmaz, toplantı yarın saat üçte yapılacak, lütfen herkes hazırlıklı gelsin ve raporunu getirsin"); c.That(longName.Length >= 26 && longName.Length <= 60, "name: cut at a word");
        }

        static void Words(Check c)
        {
            Func<string, string, string> say = delegate(string line, string kind) { return Lesson.Words(new LessonStep { Do = line, At = new LessonPlace { Kind = kind } }); };
            c.Equal("“Raporlar” düğmesine bas", say("click: Raporlar", "button"), "words: button"); c.Equal("“Chrome” programını aç", say("open: Chrome", null), "words: open"); c.Equal("“Ad” kutusuna “Ali” yaz", say("type: [Ad] = Ali", "edit"), "words: type"); c.Equal("Enter tuşuna bas", say("key: enter", null), "words: key"); c.Equal("Aşağı ok tuşuna 5 kez bas", say("key: down x5", null), "words: keys"); c.Equal("Adı olmayan bir yere tıkla", say("click: @5,6", ""), "words: no name");
            foreach (string s in new[] { "double: A", "right: A", "hover: A", "on: A", "off: A", "drag: A > B", "drag: @1,2 > @3,4", "drag: @1,2 > @3,4 > @5,6", "scroll: down 3", "window: left", "window: desktop", "close: A", "type: x", "key: ctrl+s", "key: volume 40", "click: @1,2" }) foreach (string lang in new[] { "tr", "en" }) { Settings.Current.Language = lang; string t = say(s, "button"); c.That(t.Length > 4 && t.IndexOf('@') < 0 && t.IndexOf(": ", StringComparison.Ordinal) != 0, "words: " + lang + " " + s + ": " + t); } Settings.Current.Language = "tr";
            var many = new List<LessonStep>(); for (int i = 0; i < 100; i++) many.Add(new LessonStep { Do = "click: Düğme numara " + i, At = new LessonPlace { Kind = "button" } }); string list = Lesson.List(many, 900); c.That(list.Length < 960 && list.Contains("adım daha") && list.StartsWith("1. ", StringComparison.Ordinal), "words: a long list ends in time"); c.That(Lesson.Summary(many).Length <= Routines.LongestText, "words: fits into the settings");
            c.That(Lesson.LooksLikeValue("12.12.2026", null) && Lesson.LooksLikeValue("1.250,50 TL", null) && Lesson.LooksLikeValue("a@b.com", null) && Lesson.LooksLikeValue("Ayşe Yılmaz", null) && Lesson.LooksLikeValue("kira", "Tarih") && !Lesson.LooksLikeValue("merhaba dünya", null) && !Lesson.LooksLikeValue("hava durumu", "Ara"), "words: what changes every time");
        }

        static void Typing(Check c)
        {
            foreach (string t in new[] { "a", " iki boşluk ", "bir\niki\n", "C:\\new\\test.txt", "a\\nb", "[a] = b", "\\\\nas\\film", "ı İ ğ 😀", "x:\\n\ny", "C:\\Users\nnext" })
                foreach (string field in new[] { null, "Ad" })
                {
                    string got = ""; bool sound = true; foreach (string line in Lesson.Typing(field, t)) { PlanStep p = PlanParser.Parse(line).Single(); if (p.Op == "type") got += p.Second; else if (line == "key: enter") got += "\n"; else if (field == null) sound = false; } c.That(sound && got == t, "typing: exactly this text: [" + t.Replace("\n", "\\n") + "] got [" + got.Replace("\n", "\\n") + "]");
                }
        }

        // ---------------------------------------------------------------- the talk

        sealed class Fake : IRecording
        {
            public Action<int, string> Changed { get; set; } public Action Ended { get; set; } public List<LessonStep> Steps = new List<LessonStep>(); public List<string> Missed = new List<string>(); public string Why = "asked"; public bool Started, Gone; public List<string> Did = new List<string>();
            public void Start() { Started = true; } public Recorded End() { return new Recorded { Steps = Steps, Missed = Missed, Why = Why }; } public void Own(string plan) { Did.Add(plan); } public bool DropLast() { return true; } public void Dispose() { Gone = true; }
        }
        sealed class Room : IDisposable
        {
            public readonly string Home = Path.Combine(Settings.Home, "lesson-" + Guid.NewGuid().ToString("N").Substring(0, 6)); public readonly Helpers H; public readonly Intents I; public readonly Learner L; public Fake F; public long Ms = 100000; public bool Yes = true; public List<string> Asked = new List<string>(), Told = new List<string>(); public WatchState Bar; public IntentResult Last;
            public Room() { H = new Helpers(Home); L = H.Learner = new Learner(H.Routines) { Begin = delegate { return F = new Fake { Steps = Report() }; }, Shown = delegate(WatchState s) { Bar = s; }, Tell = delegate(string s) { Told.Add(s); } }; L.Clock = delegate { return Ms; }; H.Follow.Clock = L.Clock; I = new Intents(H); }
            public static List<LessonStep> Report() { return new List<LessonStep> { new LessonStep { Do = "open: Chrome" }, new LessonStep { Do = "click: Raporlar", At = new LessonPlace { Program = "chrome", Kind = "button" } }, new LessonStep { Do = "type: [Tarih] = 12.12.2026", Label = "Tarih", At = new LessonPlace { Program = "chrome", Kind = "edit" } } }; }
            public string Say(string words, InputSource by = InputSource.Typed)
            {
                var c = new IntentContext { Source = by }; c.Apps.Add(new AppEntry { Name = "Chrome", Id = "c" }); IntentResult r = Last = I.Resolve(words, c); if (r.Act != null) r = Last = r.Act(new ActContext { Ask = delegate(string q) { Asked.Add(q); return Yes; } }) ?? new IntentResult(); return r.Plan != null ? r.Plan.Replace("\n", " ; ") : r.Reply ?? "-";
            }
            public void Dispose() { L.Dispose(); H.Dispose(); }
        }

        static void Talk(Check c)
        {
            foreach (string s in "beni izle, öğren|beni izle ve öğren|Beni izle öğren lütfen|beni izle|bunu öğren|şimdi yapacağımı izle ve öğren|sana bir iş öğreteyim|watch me and learn|watch me|learn this|let me show you something".Split('|')) using (var r = new Room()) { string t = r.Say(s); c.That(r.L.Watching && r.F.Started && t.StartsWith("Seni izliyorum", StringComparison.Ordinal) && r.Bar.On, "talk: starts with \"" + s + "\": " + t); }
            foreach (string s in "beni izle diyen adam kim|bana ingilizce öğret|bunu öğrenmek istiyorum nasıl yapılır|izle|learn english with me|iş modu dediğimde Chrome'u aç".Split('|')) using (var r = new Room()) { r.Say(s); c.That(!r.L.Watching, "talk: does not start with \"" + s + "\""); }
            foreach (string s in "tamam öğrendin mi|bitti|tamam bitti|öğrenmeyi bitir|tamam|bu kadar|dur|that's it|done|stop learning|öğrendin mi?".Split('|')) using (var r = new Room()) { r.Say("beni izle, öğren"); string t = r.Say(s); c.That(!r.L.Watching && r.F.Gone && t.Contains("1. “Chrome” programını aç") && t.Contains("Adı ne olsun") && !r.Bar.On, "talk: ends with \"" + s + "\": " + t); }
            using (var r = new Room())
            {
                string t = r.Say("bunu öğren: rapor hazırla"); c.That(r.L.Watching, "talk: with a name: " + t); r.F.Changed(2, "password"); c.That(r.Bar.Steps == 2 && r.Bar.Paused.Contains("Şifre"), "talk: the bar knows why it looks away"); c.Equal("2 adım oldu.", r.Say("kaç adım oldu"), "talk: how many"); c.That(r.Say("beni izle").Contains("Zaten"), "talk: once is enough"); r.I.Starting("key: volume 40", true); r.I.Ended(true); c.Equal("key: volume 40", string.Join("", r.F.Did.ToArray()), "talk: Süzül's own work goes into the lesson");
                t = r.Say("bitti"); c.That(t.Contains("“rapor hazırla” işini öğrendim") && t.Contains("Bir kez deneyeyim mi?") && t.Contains("her seferinde sor") && r.H.Routines.All().Count == 1, "talk: kept under its name: " + t);
                c.Equal("open: Chrome ; click: Raporlar ; type: [Tarih] = 12.12.2026", r.Say("evet"), "talk: tries it"); c.That(r.Last.Lesson != null && r.Last.Lesson.Name == "rapor hazırla", "talk: with its places"); r.I.Starting(r.Last.Plan, true, r.Last.Lesson); r.I.Ended(true); r.Ms += 3000; c.That(r.Say("tekrar").StartsWith("open: Chrome", StringComparison.Ordinal) && r.Last.Lesson != null, "talk: once more is the whole job"); c.Equal("-", r.Say("evet"), "talk: yes is no command by itself");
                c.That(r.Say("2. adımı sil").Contains("Sildim: “Raporlar”") && r.H.Routines.Find("rapor hazırla").Steps.Count == 2, "talk: a step less"); c.That(r.Say("üçüncü adımı sil").Contains("O kadar adım yok"), "talk: no such step"); c.That(r.Say("adını haftalık rapor yap").Contains("haftalık rapor") && r.H.Routines.Find("rapor hazırla") == null, "talk: another name"); c.That(r.Say("son adımı sil").StartsWith("Sildim", StringComparison.Ordinal) && r.Say("son adımı sil").Contains("Tek adım"), "talk: the last step");
                r.Ms += 3600000; foreach (string late in new[] { "evet", "hayır", "2. adımı sil", "dene", "adını deneme yap" }) c.Equal("-", r.Say(late), "talk: later \"" + late + "\" means something else"); c.Equal("open: Chrome", r.Say("haftalık raporu çalıştır"), "talk: runs by its name"); c.Equal("open: Chrome", r.Say("haftalık rapor", InputSource.Voice), "talk: spoken"); c.That(r.Say("haftalık rapor adımlarını göster").Contains("1. “Chrome”"), "talk: its steps");
                c.That(r.Say("haftalık rapor rutinini sil").Contains("sildim") && r.H.Routines.All().Count == 0, "talk: deleted like a routine"); r.Say("geri al"); c.That(r.H.Routines.Find("haftalık rapor") != null && r.H.Routines.Find("haftalık rapor").Steps != null, "talk: and back, with its steps");
            }
            using (var r = new Room())
            {
                r.Say("beni izle"); string t = r.Say("bitti"); r.Yes = false; c.Equal("-", r.Say("hesap makinesinde kaç var"), "talk: other words are no name when the user says so"); r.Yes = true; c.Equal("open: Chrome", r.Say("Chrome'u aç"), "talk: a command is no name"); c.That(r.Say("rapor hazırla").StartsWith("Sakladım", StringComparison.Ordinal) && r.H.Routines.Find("rapor hazırla") != null, "talk: a bare name after the question"); c.That(r.Say("hayır").StartsWith("Tamam", StringComparison.Ordinal), "talk: not now");
            }
            using (var r = new Room()) { r.Say("beni izle"); r.Say("vazgeç"); c.That(!r.L.Watching && r.F.Gone && r.H.Routines.All().Count == 0, "talk: given up"); c.That(r.Say("bunu öğren: sesi kıs").Contains("zaten bir komut") && !r.L.Watching, "talk: a name that is a command"); r.Say("beni izle"); r.F.Why = "time"; r.F.Ended(); c.That(!r.L.Watching && r.Told.Count == 1 && r.Told[0].StartsWith("Beş dakika", StringComparison.Ordinal), "talk: ends by itself and says so"); r.Say("beni izle"); r.L.Stop(); c.Equal(2, r.Told.Count, "talk: the button in the bar"); r.Say("beni izle"); r.F.Steps.Clear(); c.That(r.Say("bitti").Contains("görmedim"), "talk: nothing was done"); r.Say("beni izle"); r.L.Shown = delegate(WatchState s) { if (s.Steps == 7) r.L.Stop(); r.Bar = s; }; r.F.Changed(7, null); c.That(!r.L.Watching && !r.Bar.On, "talk: a last step that is told late does not bring the red dot back"); }
            using (var r = new Room()) { var script = ProgramPacks.Photoshop; ProgramPacks.Photoshop = delegate(string s, Func<bool> x) { return ""; }; try { var p = new IntentContext { Program = "photoshop", Title = "foto.psd" }; r.Say("beni izle"); r.I.Resolve("arka planı sil", p).Act(new ActContext()); c.Equal("script: arka planı sil", string.Join("|", r.F.Did.ToArray()), "talk: work without a plan is not left out in silence"); } finally { ProgramPacks.Photoshop = script; } }
            { var u = new Recorder(new Sight(new World())); u.Own("script: arka planı sil"); u.End("asked"); c.That(u.Steps().Count == 0 && u.Missed.Count == 1, "talk: the card names it"); }
            Settings.Current.Language = "en"; using (var r = new Room()) { r.Say("learn this: weekly report"); string t = r.Say("done"); c.That(t.Contains("I learned “weekly report”") && t.Contains("Press “Raporlar”") && t.Contains("Shall I try it once?"), "talk: English: " + t); c.That(r.Say("delete step 2").StartsWith("Removed", StringComparison.Ordinal) && r.Say("call it monday report").Contains("monday report") && r.Say("yes").StartsWith("open: Chrome", StringComparison.Ordinal), "talk: English afterwards"); } Settings.Current.Language = "tr";
        }

        static void Values(Check c)
        {
            using (var r = new Room())
            {
                r.Say("bunu öğren: rapor hazırla"); r.Say("bitti"); c.That(r.Say("her seferinde sor").Contains("her seferinde sorarım") && r.H.Routines.Find("rapor hazırla").Steps[2].Ask, "value: asks from now on"); string t = r.Say("rapor hazırla"); c.That(t.Contains("“Tarih” kutusuna ne yazayım?") && t.Contains("12.12.2026"), "value: the question: " + t);
                c.Equal("open: Chrome ; click: Raporlar ; type: [Tarih] = Merhaba", r.Say("Merhaba"), "value: any words are the answer"); c.That(r.H.Routines.Find("rapor hazırla").Steps[2].Do.Contains("12.12.2026"), "value: the lesson stays"); r.Say("rapor hazırla"); c.That(r.Say("aynısı").EndsWith("= 12.12.2026", StringComparison.Ordinal), "value: the same"); r.Say("rapor hazırla"); c.That(r.Say("vazgeç").Contains("yapmadım") && r.Say("merhaba").IndexOf("Tarih", StringComparison.Ordinal) < 0, "value: given up");
                r.Say("rapor hazırla"); r.Yes = false; c.Equal("open: Chrome", r.Say("Chrome'u aç"), "value: a command is asked about and then done"); r.Yes = true; r.Say("rapor hazırla"); r.Ms += 100000; c.That(r.Say("yarın").IndexOf("Tarih", StringComparison.Ordinal) < 0, "value: not after a long time"); r.Say("rapor hazırla"); r.L.Halt(false); c.That(r.Say("yarın").IndexOf("Tarih", StringComparison.Ordinal) < 0, "value: stopped");
                r.Say("rapor hazırla"); var due = new IntentContext { Due = true }; due.Apps.Add(new AppEntry { Name = "Chrome", Id = "c" }); c.That(!r.I.Resolve("haberleri özetle", due).IsLocal && r.I.Resolve("Chrome'u aç", due).Plan == "open: Chrome", "value: a command whose time has come is no answer"); c.That(r.Say("dün").EndsWith("= dün", StringComparison.Ordinal), "value: and the question is still open");
                r.Say("rapor hazırla adımlarını göster"); c.That(r.Say("3. adımda sorma").Contains("aynısını") && !r.H.Routines.Find("rapor hazırla").Steps[2].Ask, "value: no longer"); c.That(r.Say("1. adımda her seferinde sor").Contains("yazı yok"), "value: nothing typed there");
            }
        }

        static void Stored(Check c)
        {
            using (var r = new Room())
            {
                r.Say("bunu öğren: rapor hazırla"); r.Say("bitti"); string file = Path.Combine(r.Home, "routines.json"); var again = new Routines(file); Routine x = again.Find("Rapor Hazırla"); c.That(x != null && x.Steps.Count == 3 && x.Steps[1].At.Program == "chrome" && x.Does.StartsWith("Gösterdiğin iş", StringComparison.Ordinal), "stored: read again"); c.That(again.All()[0].Does.Contains("“Raporlar” düğmesine bas"), "stored: plain words in the settings"); c.Equal(null, again.Rename("rapor hazırla", "aylık", null), "stored: renamed"); c.That(new Routines(file).Find("aylık").Steps.Count == 3, "stored: with its steps");
                File.WriteAllText(file, File.ReadAllText(file).Replace("click: Raporlar", "format: C")); c.That(new Routines(file).Find("aylık") == null, "stored: a damaged step is not run"); c.That(r.Say("film modu dediğimde Chrome'u aç").Contains("Öğrendim") && r.H.Routines.Find("film modu").Steps == null, "stored: sentences are as before");
            }
        }

        // ---------------------------------------------------------------- together with the assistant

        sealed class Shell : IShell { public List<string> Final = new List<string>(), Cards = new List<string>(); public void Status(StatusKind k, string t) { if (k == StatusKind.Done || k == StatusKind.Warning || k == StatusKind.Error) lock (Final) Final.Add(t); } public void Partial(string w) { } public void Level(double l) { } public void Activity(string s) { } public void Brain(bool b) { } public bool Confirm(string q, Func<bool> c) { return true; } public void Answer(string t, Rect? r) { lock (Final) Cards.Add(t); } }
        sealed class Mute : ISpeaker { public void Say(string t) { } public void Stop() { } }
        static bool Until(Func<bool> done, int ms = 8000) { var s = Stopwatch.StartNew(); while (!done()) { if (s.ElapsedMilliseconds > ms) return false; Thread.Sleep(5); } return true; }

        static void Life(Check c)
        {
            Win a; World w = Shop(out a); var g = new Again(w); var shell = new Shell(); string home = Path.Combine(Settings.Home, "lesson-life"); var helpers = new Helpers(home); helpers.Learner = new Learner(helpers.Routines);
            var u = new User(w); u.Click(a["Yeni"]).Click(a["Raporlar"]).Click(a["Kaydet"]); helpers.Routines.Teach("rapor hazırla", u.End()); w.Log.Clear();
            using (var x = new Assistant(g.E, g.H, new Intents(helpers), new PlanMemory(Path.Combine(home, "m.json")), shell, new Mute()) { Foreground = delegate { return a.H; }, ProgramOf = delegate { return "rapor"; } })
            {
                x.Submit("rapor hazırla", InputSource.Typed); c.That(Until(delegate { return shell.Final.Count == 1; }) && string.Join("; ", w.Log.ToArray()) == "Yeni @rapor; Raporlar @rapor; Kaydet @rapor", "life: said and done: " + string.Join("; ", w.Log.ToArray()) + " " + string.Join("|", shell.Final.ToArray()));
                a["Raporlar"].Hidden = true; w.Log.Clear(); x.Submit("rapor hazırla", InputSource.Typed); c.That(Until(delegate { return shell.Final.Count == 2; }), "life: ends"); c.That(shell.Cards.Exists(delegate(string s) { return s.StartsWith("3. adımda durdum: “Raporlar” düğmesine bas.", StringComparison.Ordinal); }) && !w.Log.Contains("Kaydet @rapor"), "life: without Claude it says where it stopped: " + string.Join("|", shell.Cards.ToArray()));
                Task<string> brain = Task.Factory.StartNew(delegate { return x.Wait(20000, CancellationToken.None); }, TaskCreationOptions.LongRunning); Until(delegate { return x.BrainConnected; }); x.Submit("rapor hazırla", InputSource.Typed); c.That(brain.Wait(15000), "life: Claude is asked"); string text = brain.Result;
                c.That(text.StartsWith("COMMAND: rapor hazırla", StringComparison.Ordinal) && text.Contains("DONE SO FAR: open: Rapor Programı; click: Yeni") && text.Contains("WHAT IS LEFT OF IT") && text.IndexOf("click: Kaydet", StringComparison.Ordinal) > text.IndexOf("click: Raporlar", StringComparison.Ordinal), "life: and gets the rest of the job: " + text); x.Plan("click: Kaydet", 0, CancellationToken.None); c.That(Until(delegate { return shell.Final.Count == 3; }) && w.Log.Contains("Kaydet @rapor"), "life: and finishes it");
            }
            helpers.Dispose();
        }

        // ---------------------------------------------------------------- the hook without installing it, letters, the bar

        static void Hooks(Check c)
        {
            var held = new HashSet<int>(); var h = new InputHooks { Front = delegate { return new IntPtr(7); }, Under = delegate { return new IntPtr(9); }, IsDown = delegate(int v) { return held.Contains(v); } }; bool secret = false; h.Secret = delegate { return secret; }; IntPtr k = Marshal.AllocHGlobal(24), m = Marshal.AllocHGlobal(32); RawInput e;
            Action<int, int, bool, bool> key = delegate(int vk, int scan, bool up, bool ours) { Marshal.WriteInt32(k, 0, vk); Marshal.WriteInt32(k, 4, scan); Marshal.WriteInt32(k, 8, up ? 0x80 : 0); Marshal.WriteInt32(k, 12, 0); Marshal.WriteIntPtr(k, 16, ours ? Native.InputMark : IntPtr.Zero); if (up) held.Remove(vk); else held.Add(vk); h.SeeKey(k); };
            Action<int, int, int, int> mouse = delegate(int what, int x, int y, int data) { Marshal.WriteInt32(m, 0, x); Marshal.WriteInt32(m, 4, y); Marshal.WriteInt32(m, 8, data << 16); Marshal.WriteInt32(m, 12, 0); Marshal.WriteInt32(m, 16, 0); Marshal.WriteIntPtr(m, 24, IntPtr.Zero); h.SeeMouse(what, m); };
            try
            {
                key(0x41, 30, false, false); c.That(h.Ring.Take(out e) && e.Masked && e.Vk == 0 && e.Scan == 0, "hook: a letter in an unknown place stays unknown"); h.Open(h.Gate, new IntPtr(7)); key(0x41, 30, false, false); c.That(h.Ring.Take(out e) && !e.Masked && e.Vk == 0x41, "hook: a letter in a harmless place"); key(0x41, 30, true, false); key(0x42, 48, false, true); c.That(!h.Ring.Take(out e), "hook: releases and Süzül's own keys are not passed on");
                secret = true; key(0x41, 30, false, false); c.That(h.Ring.Take(out e) && e.Masked && e.Vk == 0, "hook: a classic password box, at once"); secret = false; h.Front = delegate { return new IntPtr(8); }; key(0x41, 30, false, false); c.That(h.Ring.Take(out e) && e.Masked, "hook: another window in front"); h.Front = delegate { return new IntPtr(7); };
                int g = h.Gate; key(9, 15, false, false); c.That(h.Ring.Take(out e) && e.Vk == 9 && e.Gate == g && !h.IsOpen, "hook: Tab moves the cursor, so nothing passes"); key(0x41, 30, false, false); c.That(h.Ring.Take(out e) && e.Masked, "hook: until somebody looked"); h.Open(g, new IntPtr(7)); c.That(!h.IsOpen, "hook: a look from before Tab does not count");
                h.Open(h.Gate, new IntPtr(7)); key(0xA2, 0x21D, false, false); key(0xA5, 0x138, false, false); key(0x51, 16, false, false); c.That(h.Ring.Take(out e) && e.Mods == RawInput.AltGr && Recorder.IsText(e), "hook: AltGr is no Ctrl+Alt"); key(0xA2, 0x21D, true, false); key(0xA5, 0x138, true, false); key(0xA2, 29, false, false); key(0x53, 31, false, false); c.That(h.Ring.Take(out e) && e.Mods == RawInput.Ctrl && !Recorder.IsText(e), "hook: Ctrl+S"); key(0xA2, 29, true, false);
                key(0x5B, 91, false, false); held.Remove(0x5B); h.Open(h.Gate, new IntPtr(7)); key(0x44, 32, false, false); c.That(h.Ring.Take(out e) && e.Mods == 0, "hook: Win was released on the lock screen, so D is a letter and not Win+D: " + e.Mods); key(0xA0, 42, false, false); held.Remove(0xA0); mouse(0x201, 5, 6, 0); mouse(0x202, 5, 6, 0); c.That(h.Ring.Take(out e) && e.Mods == 0 && h.Ring.Take(out e), "hook: nor is the click one with Shift"); h.Dispose(); h.Dispose();
                mouse(0x200, 5, 5, 0); c.That(!h.Ring.Take(out e), "hook: moving alone is not passed on"); mouse(0x201, 5, 6, 0); mouse(0x200, 15, 6, 0); mouse(0x202, 25, 6, 0); c.That(h.Ring.Take(out e) && e.Kind == RawKind.Down && e.Window == new IntPtr(9) && h.Ring.Take(out e) && e.Kind == RawKind.Move && h.Ring.Take(out e) && e.Kind == RawKind.Up && e.X == 25, "hook: press, move, release"); mouse(0x20A, 5, 5, -120); c.That(h.Ring.Take(out e) && e.Data == -120, "hook: wheel");
                h.Open(h.Gate, new IntPtr(7)); h.Front = Native.GetForegroundWindow; h.Under = Native.WindowAt; h.Secret = delegate(IntPtr x) { IntPtr f = Native.FocusWindow(x); return f != IntPtr.Zero && Native.IsPasswordEdit(f); }; var sw = new Stopwatch(); var all = new List<double>(); for (int i = 0; i < 4000; i++) { sw.Restart(); key(0x41, 30, false, false); mouse(0x200, 5, 5, 0); sw.Stop(); all.Add(sw.Elapsed.TotalMilliseconds * 1000); while (h.Ring.Take(out e)) { } } all.Sort(); Console.WriteLine("    hook: a key and a move take " + all[2000].ToString("0.0") + " µs, 99 of 100 below " + all[3960].ToString("0.0") + " µs"); c.That(all[2000] < 500, "hook: takes no time: " + all[2000]);
            }
            finally { Marshal.FreeHGlobal(k); Marshal.FreeHGlobal(m); }
        }

        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        static void Keyboard(Check c)
        {
            IntPtr layout = GetKeyboardLayout(0); int seen = 0; foreach (char ch in "abcxyzABC012çğıöşüİ@€.,-+?")
            {
                int v = Native.KeyFor(ch, IntPtr.Zero); if (v == -1 || (v & 0xFF) == 0xFF) continue; int mods = v >> 8; var e = new RawInput { Vk = (ushort)(v & 0xFF), Mods = (byte)(((mods & 1) != 0 ? RawInput.Shift : 0) | ((mods & 6) == 6 ? RawInput.AltGr : 0)) }; if ((mods & 6) != 0 && (mods & 6) != 6) continue; bool dead; string s = ScreenSight.LettersOf(e, layout, out dead); if (dead) continue; seen++; c.Equal(ch.ToString(), s, "keyboard: " + ((int)ch).ToString("x") + " vk " + v.ToString("x") + " layout " + layout.ToInt64().ToString("x"));
            }
            c.That(seen > 15, "keyboard: letters of this layout: " + seen);
        }

        static void Mark(Check c)
        {
            var v = new BarView(); long now = 100000; v.Model.Touched = 0; v.Model.Brain = true; v.Refresh(now, delegate { return 0; }, false); double rest = v.Target.Width; int done = 0; v.WatchedPressed += delegate { done++; };
            v.Model.Watch = new WatchState { On = true, Steps = 4 }; c.Equal(BarForm.Watch, v.Model.Form(now), "bar: does not rest while it is watching"); c.That(!v.Model.MayHide(now, true) && !v.Model.MayHide(now, false), "bar: and does not hide"); v.Refresh(now, delegate { return 0; }, false); c.That(v.Mark.Visibility == System.Windows.Visibility.Visible && v.Mark.Words.Text == "Seni izliyorum · 4 adım" && v.Target.Width == RecorderMark.BarWidth && v.Target.Height < 110, "bar: says it, small: " + v.Mark.Words.Text + " " + v.Target); c.That(v.Main.Visibility != System.Windows.Visibility.Visible, "bar: nothing else is shown");
            v.Mark.Done.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); c.Equal(1, done, "bar: the button ends it"); v.Model.Watch = new WatchState { On = true, Steps = 4, Paused = "Şifre kutusu, izlemiyorum" }; v.Model.Focused = true; v.Refresh(now, delegate { return 0; }, false); c.That(v.Mark.Words.Text == "Şifre kutusu, izlemiyorum" && v.Main.Visibility == System.Windows.Visibility.Visible, "bar: says that it looks away, also while the user writes"); v.Model.Focused = false; v.Model.Watch = null; v.Refresh(now, delegate { return 0; }, false); c.That(v.Mark.Visibility != System.Windows.Visibility.Visible && v.Target.Width == rest, "bar: as before afterwards");
        }

        /// <summary>A real window far outside of the screens, the real UI Automation and the real worker; only the hooks are not installed, their events are made here.</summary>
        static void Window(Check c)
        {
            System.Windows.Forms.Form form = null; var ready = new ManualResetEvent(false); System.Windows.Forms.TextBox name = null, secret = null, note = null; System.Windows.Forms.CheckBox check = null; IntPtr form_ = IntPtr.Zero, name_ = IntPtr.Zero, secret_ = IntPtr.Zero;
            var t = new Thread(delegate()
            {
                form = new Quiet { Text = "Suzul ders denemesi", StartPosition = System.Windows.Forms.FormStartPosition.Manual, Location = new System.Drawing.Point(-29000 + Process.GetCurrentProcess().Id / 4 % 14 * 520, -29000 + Process.GetCurrentProcess().Id / 56 % 18 * 420), Size = new System.Drawing.Size(500, 400), ShowInTaskbar = false };
                Func<System.Windows.Forms.Control, string, int, int, int, System.Windows.Forms.Control> put = delegate(System.Windows.Forms.Control x, string s, int left, int top, int w) { x.AccessibleName = s; if (!(x is System.Windows.Forms.TextBox)) x.Text = s; x.SetBounds(left, top, w, 24); form.Controls.Add(x); return x; };
                put(new System.Windows.Forms.Button(), "Kaydet", 20, 20, 100); name = (System.Windows.Forms.TextBox)put(new System.Windows.Forms.TextBox(), "Ad", 20, 60, 200); secret = (System.Windows.Forms.TextBox)put(new System.Windows.Forms.TextBox { UseSystemPasswordChar = true }, "Giriş", 20, 100, 200); check = (System.Windows.Forms.CheckBox)put(new System.Windows.Forms.CheckBox(), "Bildirimler", 20, 140, 160); put(new System.Windows.Forms.Button(), "", 200, 20, 30); note = (System.Windows.Forms.TextBox)put(new System.Windows.Forms.TextBox { Multiline = true }, "Notlar", 20, 200, 300); note.Height = 100;
                form_ = form.Handle; name_ = name.Handle; secret_ = secret.Handle; form.Shown += delegate { ready.Set(); }; System.Windows.Forms.Application.Run(form);
            }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start(); if (!ready.WaitOne(10000)) { c.That(false, "window: did not open"); return; }
            var eyes = new Eyes(null) { AllowOwnProcess = true }; IntPtr cursor = name_; var s_ = new ScreenSight(eyes, delegate { return false; }, delegate { return new List<AppEntry>(); }) { AllowOwnProcess = true, Front = delegate { return form_; }, Focused = delegate { return AutomationElement.FromHandle(cursor); } };
            Func<System.Windows.Forms.Control, Point> mid = delegate(System.Windows.Forms.Control x) { Native.RECT r = new Native.RECT(); form.Invoke((Action)delegate { r = Native.Bounds(x.Handle); }); return new Point((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2); };
            try
            {
                SeenWindow w = s_.Window(name_); c.That(w != null && w.Handle == form_ && w.Learnable && w.Title == "Suzul ders denemesi" && !w.Dialog && w.Bounds.Width > 400, "window: known by a part of it"); Point p = mid(form.Controls[0]); SeenControl b = s_.At((int)p.X, (int)p.Y); c.That(b != null && b.Name == "Kaydet" && b.Kind == "button" && b.Root == form_, "window: a button: " + (b == null ? "null" : b.Name + " " + b.Kind)); if (b == null || b.Name != "Kaydet") return;
                p = mid(form.Controls[4]); b = s_.At((int)p.X, (int)p.Y); c.That(b.Name == "" && b.Kind == "button" && b.Near == "Ad", "window: a button without a name has a neighbour: " + b.Near); p = mid(check); b = s_.At((int)p.X, (int)p.Y); c.That(b.Kind == "check" && b.On == false, "window: a check box and its state"); p = mid(note); b = s_.At((int)p.X, (int)p.Y); c.That(b.Kind == "edit" && b.Multi, "window: a box with several lines"); p = mid(secret); b = s_.At((int)p.X, (int)p.Y); c.That(b.Password && s_.Value(b) == null, "window: a password box, unread");
                Point bar = new Point(w.Bounds.X + 200, w.Bounds.Y + 12); b = s_.At((int)bar.X, (int)bar.Y); c.That(b != null && b.Caption == "bar", "window: its title: " + (b == null ? "null" : b.Kind + " " + b.Name + " " + b.Caption)); var sw = Stopwatch.StartNew(); for (int i = 0; i < 20; i++) s_.At((int)p.X, (int)p.Y); Console.WriteLine("    asking what lies at a point: " + sw.ElapsedMilliseconds / 20.0 + " ms"); sw.Restart(); for (int i = 0; i < 20; i++) s_.Window(name_); Console.WriteLine("    asking which window: " + sw.ElapsedMilliseconds / 20.0 + " ms");
                // The whole chain: events of the hook, the worker, the recorder.
                cursor = form_; var live = new LiveRecording(s_) { WithoutHooks = true, Front = delegate { return form_; } }; InputHooks h = live.hooks; h.Front = delegate { return form_; }; h.Secret = delegate { return cursor == secret_; }; int most = 0; string looksAway = null; live.Changed = delegate(int n, string why) { most = Math.Max(most, n); looksAway = why ?? looksAway; }; live.Start(); IntPtr m = Marshal.AllocHGlobal(64); Thread.Sleep(1900); double used = Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds; Thread.Sleep(2000); Console.WriteLine("    watching while nothing happens: " + ((Process.GetCurrentProcess().TotalProcessorTime.TotalMilliseconds - used) / 20).ToString("0.0") + " % of a core");
                Action<int, Point> mouse = delegate(int what, Point q) { Marshal.WriteInt32(m, 0, (int)q.X); Marshal.WriteInt32(m, 4, (int)q.Y); Marshal.WriteInt64(m, 8, 0); Marshal.WriteInt64(m, 16, 0); Marshal.WriteInt64(m, 24, 0); h.SeeMouse(what, m); };
                Action<Point, IntPtr> press = delegate(Point q, IntPtr to) { mouse(0x200, q); Thread.Sleep(150); mouse(0x201, q); if (to != IntPtr.Zero) cursor = to; Thread.Sleep(70); mouse(0x202, q); Thread.Sleep(350); };
                Action<string> type = delegate(string text) { foreach (char ch in text) { int v = Native.KeyFor(ch, IntPtr.Zero); Marshal.WriteInt64(m, 0, v & 0xFF); Marshal.WriteInt64(m, 8, 0); Marshal.WriteInt64(m, 16, 0); h.SeeKey(m); System.Windows.Forms.TextBox to = cursor == name_ ? name : cursor == secret_ ? secret : null; if (to != null) { string one = ch.ToString(); form.Invoke((Action)delegate { to.AppendText(one); }); } Thread.Sleep(30); } };
                try
                {
                    press(mid(form.Controls[0]), IntPtr.Zero); press(mid(name), name_); type("ayse kara"); press(mid(check), form_); press(mid(secret), secret_); type("gizli"); press(mid(form.Controls[4]), form_); Recorded got = live.End(); string all = string.Join(" ; ", got.Steps.Select(delegate(LessonStep x) { return x.Do; }).ToArray());
                    string log = Path.Combine(Settings.Home, "errors.log"); if (File.Exists(log)) Console.WriteLine("    " + File.ReadAllText(log)); c.That(all.Contains("click: Kaydet ; type: [Ad] = ayse kara ; on: Bildirimler ; click: @") && !all.Contains("gizli"), "window: the whole chain: " + all); c.That(looksAway == "password" && most >= 4, "window: it told how far it was: " + most + " " + looksAway); c.Equal("password", got.Steps[got.Steps.Count - 1].At.Hand, "window: the password is left to the user"); c.That(got.Steps[got.Steps.Count - 1].At.Near == "Ad" && Lesson.IsSound(got.Steps), "window: a place can be found again");
                }
                finally { live.Dispose(); Marshal.FreeHGlobal(m); }
            }
            finally { form.Invoke((Action)form.Close); t.Join(3000); }
        }
        sealed class Quiet : System.Windows.Forms.Form { protected override bool ShowWithoutActivation { get { return true; } } protected override System.Windows.Forms.CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= 0x08000000; return p; } } }

        /// <summary>The real eyes of the recorder, only looking: nothing is pressed and nothing of what they see is kept.</summary>
        static void Real(Check c)
        {
            var eyes = new Eyes(delegate { return false; }); var s = new ScreenSight(eyes, delegate { return false; }, delegate { return new List<AppEntry> { new AppEntry { Name = "Not Defteri" }, new AppEntry { Name = "Word" } }; }); IntPtr bar = Native.TopWindows().FirstOrDefault(delegate(IntPtr h) { return Native.ClassName(h) == "Shell_TrayWnd"; });
            if (bar != IntPtr.Zero) { SeenWindow w = s.Window(bar); c.That(w != null && w.Shell && !w.Learnable, "real: the taskbar is no window to learn in"); } c.That(s.Window(new IntPtr(-5)) == null, "real: a window that is gone");
            c.Equal("Not Defteri", ScreenSight.NameIn(new List<string> { "Notepad", "notepad" }, new List<AppEntry> { new AppEntry { Name = "Not Defteri" } }, "x"), "real: the name in the Start menu"); c.Equal("Word", ScreenSight.NameIn(new List<string> { "Word", "Microsoft Word", "winword", "a - Word" }, new List<AppEntry> { new AppEntry { Name = "Word" } }, "x"), "real: Word"); c.Equal("Özel Program", ScreenSight.NameIn(new List<string> { "v2", "ozel", "Belge - v2" }, new List<AppEntry>(), "Özel Program"), "real: a program that is not in the menu");
        }
    }
}
