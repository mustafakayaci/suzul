// The two ends of the recorder on a real PC: the hooks that see mouse and keys, and the eyes that say what lies under them.
// The hooks live on their own thread and only while a job is watched. They write a few numbers into a ring and return; everything slow happens on
// a second thread. Letters are only passed on while the cursor is known to stand in a harmless place; in doubt the letter itself is left out.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Threading;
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

    /// <summary>For one writer and one reader; nothing is allocated while the user works.</summary>
    internal sealed class RawRing
    {
        readonly RawInput[] items = new RawInput[4096]; int head, tail; public int Lost;
        public void Put(ref RawInput e) { int h = head, n = (h + 1) & 4095; if (n == Volatile.Read(ref tail)) { Lost++; return; } items[h] = e; Volatile.Write(ref head, n); }
        public bool Take(out RawInput e) { int t = tail; if (t == Volatile.Read(ref head)) { e = new RawInput(); return false; } e = items[t]; items[t] = new RawInput(); Volatile.Write(ref tail, (t + 1) & 4095); return true; }
        public bool Empty { get { return Volatile.Read(ref tail) == Volatile.Read(ref head); } }
    }

    /// <summary>Low-level hooks for mouse and keyboard. They swallow nothing and send nothing.</summary>
    internal sealed class InputHooks : IDisposable
    {
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l); delegate void EventProc(IntPtr hook, uint what, IntPtr h, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int kind, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint from, uint to, IntPtr module, EventProc proc, uint process, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern short GetKeyState(int vk);

        public readonly RawRing Ring = new RawRing(); public readonly AutoResetEvent News = new AutoResetEvent(false); public int X, Y; public long MovedAt; public bool Held;
        int gate = 1, open; IntPtr openFor;      // letters pass while open == gate and openFor is in front. Whatever may move the cursor raises gate
        readonly HookProc mouse, keys; readonly EventProc events; IntPtr mouseHook, keyHook, focusHook, frontHook; Dispatcher thread; bool altGr; byte mods; readonly bool[] down = new bool[256];

        internal Func<int, bool> IsDown = Native.IsDown; internal Func<IntPtr> Front = Native.GetForegroundWindow; internal Func<int, int, IntPtr> Under = Native.WindowAt; internal Func<IntPtr, bool> Secret = delegate(IntPtr h) { IntPtr f = Native.FocusWindow(h); return f != IntPtr.Zero && Native.IsPasswordEdit(f); };
        public static long Now { get { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; } }
        public InputHooks() { mouse = Mouse; keys = Keys; events = delegate(IntPtr k, uint what, IntPtr h, int obj, int child, uint t, uint time) { if (obj == 0 || h == IntPtr.Zero || what == 3 || Native.Root(h) == Front()) Close(); }; }        // programs in the background move their cursor as well

        public void Start()
        {
            Exception bad = null;
            using (var ready = new ManualResetEvent(false))
            {
                var t = new Thread(delegate()
                {
                    thread = Dispatcher.CurrentDispatcher; IntPtr me = GetModuleHandle(null); foreach (int k in new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }) if (Native.IsDown(k)) down[k == 0x10 ? 0xA0 : k == 0x11 ? 0xA2 : k == 0x12 ? 0xA4 : k] = true;
                    mouseHook = SetWindowsHookEx(14, mouse, me, 0); keyHook = mouseHook == IntPtr.Zero ? IntPtr.Zero : SetWindowsHookEx(13, keys, me, 0); if (keyHook == IntPtr.Zero) { bad = new Win32Exception(Marshal.GetLastWin32Error()); Unhook(); }
                    else { focusHook = SetWinEventHook(0x8005, 0x8005, IntPtr.Zero, events, 0, 0, 0); frontHook = SetWinEventHook(3, 3, IntPtr.Zero, events, 0, 0, 0); }          // the cursor moved, another window came to the front
                    ready.Set(); if (bad == null) Dispatcher.Run();
                }) { IsBackground = true, Name = "Suzul watch", Priority = ThreadPriority.Highest };
                t.SetApartmentState(ApartmentState.STA); t.Start(); ready.WaitOne();
            }
            if (bad != null) { thread = null; throw bad; }
        }
        void Unhook() { if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook); if (keyHook != IntPtr.Zero) UnhookWindowsHookEx(keyHook); if (focusHook != IntPtr.Zero) UnhookWinEvent(focusHook); if (frontHook != IntPtr.Zero) UnhookWinEvent(frontHook); mouseHook = keyHook = focusHook = frontHook = IntPtr.Zero; }
        public void Dispose()
        {
            // The worker that is done and "bitti" may come at the same moment; only one of them ends the thread.
            Dispatcher d = Interlocked.Exchange(ref thread, null); if (d == null || d.HasShutdownStarted) return; try { d.Invoke((Action)Unhook, DispatcherPriority.Send, CancellationToken.None, TimeSpan.FromSeconds(1)); } finally { d.BeginInvokeShutdown(DispatcherPriority.Send); }
        }

        // ---- which letters may pass

        public int Gate { get { return Volatile.Read(ref gate); } }
        public bool IsOpen { get { return Volatile.Read(ref open) == Volatile.Read(ref gate); } }
        void Close() { Interlocked.Increment(ref gate); News.Set(); }
        /// <summary>seen: the gate as it was before the cursor was looked at. When it was raised meanwhile, the look is worth nothing.</summary>
        public void Open(int seen, IntPtr window) { openFor = window; Volatile.Write(ref open, seen); }

        // ---- the hooks

        IntPtr Mouse(int code, IntPtr w, IntPtr l) { if (code == 0) SeeMouse((int)w, l); return CallNextHookEx(mouseHook, code, w, l); }
        IntPtr Keys(int code, IntPtr w, IntPtr l) { if (code == 0) SeeKey(l); return CallNextHookEx(keyHook, code, w, l); }

        /// <summary>MSLLHOOKSTRUCT: x, y, data, flags, time, extra.</summary>
        internal void SeeMouse(int message, IntPtr l)
        {
            if (Marshal.ReadIntPtr(l, 24) == Native.InputMark) return; if (mods != 0 && message != 0x200) Missed(); var e = new RawInput { X = Marshal.ReadInt32(l), Y = Marshal.ReadInt32(l, 4), Time = Now, Mods = mods, Gate = Gate };
            switch (message)
            {
                case 0x200: X = e.X; Y = e.Y; Volatile.Write(ref MovedAt, e.Time); if (!Held) return; e.Kind = RawKind.Move; Ring.Put(ref e); return;
                case 0x201: e.Kind = RawKind.Down; Held = true; break; case 0x202: e.Kind = RawKind.Up; Held = false; break; case 0x204: e.Kind = RawKind.Right; break; case 0x205: e.Kind = RawKind.RightUp; break; case 0x207: e.Kind = RawKind.Middle; break;
                case 0x20A: e.Kind = RawKind.Wheel; e.Data = Marshal.ReadInt32(l, 8) >> 16; break; case 0x20E: e.Kind = RawKind.SideWheel; e.Data = Marshal.ReadInt32(l, 8) >> 16; break; default: return;
            }
            X = e.X; Y = e.Y; if (e.Kind == RawKind.Down || e.Kind == RawKind.Right) Close(); e.Window = Under(e.X, e.Y); e.Front = Front(); Ring.Put(ref e); News.Set();
        }

        /// <summary>KBDLLHOOKSTRUCT: vkCode, scanCode, flags, time, extra. flags 0x80: released.</summary>
        internal void SeeKey(IntPtr l)
        {
            if (Marshal.ReadIntPtr(l, 16) == Native.InputMark) return; int vk = Marshal.ReadInt32(l), scan = Marshal.ReadInt32(l, 4), flags = Marshal.ReadInt32(l, 8); bool up = (flags & 0x80) != 0; if (vk <= 0 || vk > 255) return;
            // AltGr comes as a left Ctrl that nobody pressed, followed by the right Alt.
            if (vk == 0xA2 && (scan & 0x200) != 0) { altGr = !up; Modifiers(); return; }
            if (vk >= 0xA0 && vk <= 0xA5 || vk == 0x5B || vk == 0x5C) { down[vk] = !up; Modifiers(); return; } if (vk == 0x14 || up) return; if (mods != 0) Missed();
            var e = new RawInput { Kind = RawKind.Key, Vk = (ushort)vk, Scan = (ushort)scan, Mods = mods, Time = Now, Window = Front(), Gate = Gate }; if ((GetKeyState(0x14) & 1) != 0) e.Mods |= RawInput.Caps;
            if (Recorder.IsText(e)) { if (!IsOpen || e.Window != openFor || Secret(e.Window)) { e.Vk = e.Scan = 0; e.Masked = true; } } else if (vk == 0x0D || vk == 9 || vk == 0x1B || vk >= 0x70 && vk <= 0x7B || (e.Mods & (RawInput.Ctrl | RawInput.Alt | RawInput.Win)) != 0) Close();
            Ring.Put(ref e); News.Set();
        }
        /// <summary>Win+L: the release happens on the lock screen, where no hook sees it. Without this every later key would count as one with Win.</summary>
        void Missed() { bool any = false; foreach (int k in held) if (down[k] && !IsDown(k)) { down[k] = false; any = true; } if (!any) return; if (!down[0xA5]) altGr = false; Modifiers(); }
        static readonly int[] held = { 0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C };
        void Modifiers()
        {
            bool gr = altGr && down[0xA5]; byte m = 0; if (down[0xA0] || down[0xA1]) m |= RawInput.Shift; if (down[0xA2] || down[0xA3]) m |= RawInput.Ctrl; if (down[0xA4] || down[0xA5] && !gr) m |= RawInput.Alt; if (down[0x5B] || down[0x5C]) m |= RawInput.Win; if (gr) m |= RawInput.AltGr; mods = m;
        }
    }

    /// <summary>What lies on the screen, through UI Automation and Windows itself.</summary>
    internal sealed class ScreenSight : ISight
    {
        readonly IEyes eyes; readonly Func<IntPtr, bool> own; readonly Func<List<AppEntry>> apps; readonly uint self = (uint)Process.GetCurrentProcess().Id; readonly HashSet<IntPtr> before;
        public ScreenSight(IEyes eyes, Func<IntPtr, bool> own, Func<List<AppEntry>> apps) { this.eyes = eyes; this.own = own; this.apps = apps; before = new HashSet<IntPtr>(Native.TopWindows().Where(Native.Shown)); }

        // For the tests: their window lives in this process and never has the focus of the user.
        internal bool AllowOwnProcess; internal Func<IntPtr> Front = Native.GetForegroundWindow; internal Func<AutomationElement> Focused = delegate { return AutomationElement.FocusedElement; };
        public bool Late { get; private set; }
        public int DoubleMs { get { return (int)Native.GetDoubleClickTime(); } }

        // ---- windows

        static readonly Regex PrivateTitle = new Regex(@"\b(inprivate|incognito|private browsing)\b|\bgizli (gezinti|pencere|sekme|mod)|\(gizli\)", RegexOptions.CultureInvariant);
        /// <summary>A private window of a browser: the user chose it so that nothing is kept.</summary>
        internal static bool IsPrivateBrowser(string program, string title) { return Safety.IsBrowser(program) && (PrivateTitle.IsMatch(TextTools.Norm(title)) || Labels.Ends("private-window", title) || PrivateWindow.IsTitle(program, title)); }
        internal Func<IntPtr, bool?> Announced = PrivateWindow.Announced; readonly Dictionary<IntPtr, long> asked = new Dictionary<IntPtr, long>(); const long Known = long.MaxValue;
        /// <summary>Chrome's title does not tell, only what it says to screen readers. A window that is private stays so; the others are asked again now and then, because a browser may be too busy at first.</summary>
        internal bool IsPrivate(IntPtr h, string program, string title)
        {
            if (IsPrivateBrowser(program, title)) return true; if (!Safety.IsBrowser(program)) return false;
            lock (asked) { long at; if (asked.TryGetValue(h, out at) && (at == Known || InputHooks.Now - at < 3000)) return at == Known; bool yes = Announced(h) == true; asked[h] = yes ? Known : InputHooks.Now; return yes; }
        }

        public SeenWindow Window(IntPtr h)
        {
            if (h == IntPtr.Zero) h = Front(); IntPtr root = h == IntPtr.Zero ? h : Native.Root(h); if (root == IntPtr.Zero || !Native.IsWindow(root)) return null;
            if (Native.ProcessId(root) == self && !AllowOwnProcess || own(root)) return new SeenWindow { Handle = root, Root = root, Own = true };
            IntPtr main = root; bool popup = false; string c = Native.ClassName(root);
            if (Safety.IsBlockedWindow(root)) return new SeenWindow { Handle = root, Root = root, Private = true, Program = Native.ProcessName(root) };
            if (!eyes.IsUsable(root))
            {
                IntPtr f = Front(); bool desk = c == "Progman" || c == "WorkerW"; uint pid = Native.ProcessId(root);
                if (desk || f == root || !eyes.IsUsable(f) || c == "Shell_TrayWnd" || !(Native.BelongsTo(root, f) || pid == Native.ProcessId(f) || pid == Native.ProcessId(Native.ProgramWindow(f)))) return new SeenWindow { Handle = root, Root = root, Shell = true, Desktop = desk };
                main = f; popup = true;                                   // a menu or a list that dropped down
            }
            IntPtr owner = Native.GetAncestor(main, 3); bool dialog = false; if (owner != main && owner != IntPtr.Zero && eyes.IsUsable(owner)) { dialog = true; if (popup) root = main; main = owner; }
            IntPtr shape = dialog ? root : main; Native.RECT r = Native.VisibleBounds(shape); string program = Native.ProcessName(main), title = Native.Title(main);
            var w = new SeenWindow { Handle = main, Root = Native.Root(h), Program = program, Title = Native.Title(shape), Class = Native.ClassName(shape), Bounds = new Rect(r.Left, r.Top, Math.Max(0, r.Width), Math.Max(0, r.Height)), Dialog = dialog, Maximized = Native.IsZoomed(main), Fresh = !before.Contains(main) };
            w.Private = Safety.IsBlockedWindow(main) || IsPrivate(main, program, title); w.Above = Native.InputIsBlocked(main); if (!w.Private) { w.App = AppOf(main, title); w.Half = HalfOf(w.Bounds); } return w;
        }
        static string HalfOf(Rect b)
        {
            System.Drawing.Rectangle s = System.Windows.Forms.Screen.FromRectangle(new System.Drawing.Rectangle((int)b.X, (int)b.Y, Math.Max(1, (int)b.Width), Math.Max(1, (int)b.Height))).WorkingArea; var work = new Rect(s.X, s.Y, s.Width, s.Height);
            foreach (string side in new[] { "left", "right", "top", "bottom" }) { Rect want = Layout.Half(work, side); if (Math.Abs(want.X - b.X) <= 12 && Math.Abs(want.Y - b.Y) <= 12 && Math.Abs(want.Right - b.Right) <= 12 && Math.Abs(want.Bottom - b.Bottom) <= 12) return side; } return null;
        }

        IntPtr appOf; string appTitle, app;
        /// <summary>How "open:" finds this program again: its entry in the Start menu, else what the window calls itself.</summary>
        string AppOf(IntPtr h, string title)
        {
            if (h == appOf && title == appTitle) return app; List<string> names = Eyes.NamesOf(h); string what = Eyes.Description(h), found = NameIn(names, apps(), what.Length > 0 && what.Length <= 40 ? what : Native.ProcessName(h)); if (found != null && Safety.IsBlockedApp(found)) found = null; appOf = h; appTitle = title; return app = found;
        }
        internal static string NameIn(List<string> names, List<AppEntry> apps, string otherwise)
        {
            foreach (string n in names) { string k = TextTools.Norm(n), other = AppNames.Other(k); if (k.Length == 0) continue; foreach (AppEntry a in apps) { string x = TextTools.Norm(a.Name); if (x == k || x == other) return a.Name; } }
            return otherwise.Length == 0 ? null : otherwise;
        }
        public string AppNamed(string name) { string k = TextTools.Norm(name); AppEntry a = apps().FirstOrDefault(delegate(AppEntry x) { return TextTools.Norm(x.Name) == k; }); return a == null || Safety.IsBlockedApp(a.Name) ? null : a.Name; }
        public string DesktopFile(string name)
        {
            var found = new List<string>(); string k = TextTools.Norm(name);
            foreach (Environment.SpecialFolder f in new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.CommonDesktopDirectory })
            {
                string d = Environment.GetFolderPath(f); if (d.Length == 0) continue;
                try { foreach (string p in Directory.GetFileSystemEntries(d)) { string n = Path.GetFileName(p); if (TextTools.Norm(n) == k || TextTools.Norm(Path.GetFileNameWithoutExtension(n)) == k) found.Add(p); } } catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
            }
            return found.Count == 1 ? found[0] : null;
        }

        // ---- controls

        static readonly Dictionary<ControlType, string> Kinds = new Dictionary<ControlType, string> {
            { ControlType.Button, "button" }, { ControlType.SplitButton, "button" }, { ControlType.HeaderItem, "button" }, { ControlType.Hyperlink, "link" }, { ControlType.ListItem, "item" }, { ControlType.DataItem, "item" }, { ControlType.TreeItem, "item" }, { ControlType.TabItem, "tab" },
            { ControlType.CheckBox, "check" }, { ControlType.RadioButton, "check" }, { ControlType.ComboBox, "combo" }, { ControlType.Edit, "edit" }, { ControlType.Document, "edit" }, { ControlType.MenuItem, "menu" } };
        static readonly Condition Pressable = new OrCondition(Kinds.Keys.Select(delegate(ControlType t) { return (Condition)new PropertyCondition(AutomationElement.ControlTypeProperty, t); }).ToArray()), Visible = new AndCondition(Pressable, new PropertyCondition(AutomationElement.IsOffscreenProperty, false));
        static CacheRequest Cache()
        {
            var c = new CacheRequest(); foreach (AutomationProperty p in new[] { AutomationElement.NameProperty, AutomationElement.HelpTextProperty, AutomationElement.ControlTypeProperty, AutomationElement.BoundingRectangleProperty, AutomationElement.IsPasswordProperty, AutomationElement.AutomationIdProperty, AutomationElement.RuntimeIdProperty, AutomationElement.ClassNameProperty, AutomationElement.NativeWindowHandleProperty, TogglePattern.ToggleStateProperty, SelectionItemPattern.IsSelectedProperty, ValuePattern.IsReadOnlyProperty }) c.Add(p); return c;
        }
        static bool Try(Action work, int ms) { try { return Patient.Run(work, ms, null); } catch (InvalidOperationException) { return false; } catch (TimeoutException) { return false; } }       // the program closed or does not answer: nothing is known then
        static string NameOf(AutomationElement e) { string s = Eyes.Clean(e.Cached.Name); return s.Length > 0 ? s : Eyes.Clean(e.Cached.HelpText); }
        static string KeyOf(AutomationElement e) { var id = e.GetCachedPropertyValue(AutomationElement.RuntimeIdProperty) as int[]; return id == null ? "" : string.Join(".", id.Select(delegate(int i) { return i.ToString(); }).ToArray()); }

        SeenControl From(AutomationElement e, string kind)
        {
            var s = new SeenControl { Name = NameOf(e), Kind = kind, Id = e.Cached.AutomationId ?? "", Key = KeyOf(e), Bounds = e.Cached.BoundingRectangle, Password = e.Cached.IsPassword, Source = e }; ControlType t = e.Cached.ControlType; s.Radio = t == ControlType.RadioButton;
            if (kind == "check" || kind == "button" || kind == "menu") { s.On = Eyes.IsOn(e.GetCachedPropertyValue(TogglePattern.ToggleStateProperty, true)); if (s.On == null && s.Radio) s.On = Eyes.IsOn(e.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty, true)) ?? false; }
            if (kind == "edit") { var h = new IntPtr(e.Cached.NativeWindowHandle); s.Multi = t == ControlType.Document || (h != IntPtr.Zero && Native.IsEditClass(Native.ClassName(h)) ? Native.IsMultilineEdit(h) : s.Bounds.Height > 60); if (h != IntPtr.Zero && Native.IsPasswordEdit(h)) s.Password = true; }
            return s;
        }

        public SeenControl At(int x, int y)
        {
            SeenControl s = null; AutomationElement start = null, pressed = null; var sw = Stopwatch.StartNew(); IntPtr root = Native.Root(Native.WindowAt(x, y));
            Try(delegate
            {
                CacheRequest c = Cache(); using (c.Activate())
                {
                    AutomationElement e = start = AutomationElement.FromPoint(new Point(x, y)); TreeWalker w = TreeWalker.ControlViewWalker; string caption = null;
                    for (int i = 0; i < 8 && e != null; i++)
                    {
                        ControlType t = e.Cached.ControlType; string kind; if (t == ControlType.Window) break;
                        if (t == ControlType.TitleBar) { if (pressed == null) { s = new SeenControl { Caption = "bar", Bounds = e.Cached.BoundingRectangle, Root = root }; return; } string id = s.Id; caption = id == "Close" || id == "CloseButton" ? "close" : id.StartsWith("Minimize", StringComparison.Ordinal) ? "minimize" : id.StartsWith("Maximize", StringComparison.Ordinal) ? "maximize" : id.StartsWith("Restore", StringComparison.Ordinal) ? "restore" : null; break; }
                        object ro = e.GetCachedPropertyValue(ValuePattern.IsReadOnlyProperty, true); bool page = t == ControlType.Document && ro is bool && (bool)ro;
                        if (pressed == null && !page && Kinds.TryGetValue(t, out kind)) { pressed = e; s = From(e, kind); }
                        else if (pressed != null && s.Parent == null && !page) { string n = NameOf(e); if (n.Length > 0 && n.Length <= 80 && n != s.Name) s.Parent = n; }
                        e = w.GetParent(e, c);
                    }
                    if (pressed == null && start != null && start.Cached.ControlType == ControlType.Text && NameOf(start).Length > 0) s = From(start, "text"); if (s != null) { s.Root = root; s.Caption = caption; }
                }
            }, 700);
            Late = sw.ElapsedMilliseconds > 80; if (start == null) return null; if (s == null) s = new SeenControl { Root = root }; if (s.Caption == null && !s.Password && Lesson.NameFor(s.Name) == null) FindNear(s, pressed ?? start, new Point(x, y)); return s;
        }

        /// <summary>The closest control with a name around a place that has none; it tells later whether the window still looks the same.</summary>
        void FindNear(SeenControl s, AutomationElement e, Point p)
        {
            Try(delegate
            {
                CacheRequest c = Cache(); using (c.Activate())
                {
                    AutomationElement up = e; double best = 500;
                    for (int i = 0; i < 5 && up != null && s.Near == null; i++)
                    {
                        up = TreeWalker.ControlViewWalker.GetParent(up, c); if (up == null) return; AutomationElementCollection all = up.FindAll(i < 3 ? TreeScope.Children : TreeScope.Descendants, AllowOwnProcess ? Pressable : Visible);      // the window of the tests stands outside of the screens
                        for (int k = 0; k < all.Count && k < 300; k++)
                        {
                            Rect r = all[k].Cached.BoundingRectangle; string n = NameOf(all[k]); if (r.IsEmpty || r.Contains(p) || n.Length == 0 || n.Length > 80 || all[k].Cached.IsPassword) continue; var m = new Point(Math.Floor(r.X + r.Width / 2), Math.Floor(r.Y + r.Height / 2)); double d = (m - p).Length;
                            if (d < best) { best = d; s.Near = n; s.NearAt = m; }
                        }
                    }
                }
            }, 900);
        }

        public SeenControl Focus()
        {
            SeenControl s = null; Try(delegate { CacheRequest c = Cache(); using (c.Activate()) { AutomationElement e = Focused(); string kind; if (e != null) s = From(e, Kinds.TryGetValue(e.Cached.ControlType, out kind) ? kind : ""); } }, 700); if (s == null) return null;
            IntPtr h = Native.FocusWindow(Front()); if (h != IntPtr.Zero && Native.IsPasswordEdit(h)) s.Password = true; if (Safety.IsTerminalFocus(((AutomationElement)s.Source).Cached.ClassName, s.Name)) s.Password = true; return s;       // a terminal inside an editor is none of our business either
        }

        public string Value(SeenControl box)
        {
            var e = box == null ? null : box.Source as AutomationElement; string v = null; if (e == null || box.Password || box.Multi) return null;
            Try(delegate { object p; if (e.Current.IsPassword || !e.TryGetCurrentPattern(ValuePattern.Pattern, out p)) return; v = ((ValuePattern)p).Current.Value ?? ""; }, 500); return v != null && v.Length > 400 ? null : v;
        }

        // ---- letters

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, [Out] StringBuilder text, int size, uint flags, IntPtr layout);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        public string Letters(RawInput k, out bool dead) { return LettersOf(k, GetKeyboardLayout(Native.ThreadId(k.Window)), out dead); }
        internal static string LettersOf(RawInput k, IntPtr layout, out bool dead)
        {
            dead = false; if (k.Vk == 0xE7) return ((char)k.Scan).ToString(); var state = new byte[256]; if (k.Has(RawInput.Shift)) state[0x10] = 0x80; if (k.Has(RawInput.AltGr)) state[0x11] = state[0x12] = 0x80; if (k.Has(RawInput.Caps)) state[0x14] = 1; state[k.Vk & 255] |= 0x80; var b = new StringBuilder(8);
            int n = ToUnicodeEx(k.Vk, k.Scan, state, b, b.Capacity, 4, layout); if (n < 0) { dead = true; return b.Length == 0 ? null : b.ToString(0, 1); } return n == 0 ? null : b.ToString(0, Math.Min(n, b.Length));      // 4: leaves the accent that the program is waiting for alone
        }
    }

    /// <summary>A job being watched on the real desktop.</summary>
    internal sealed class LiveRecording : IRecording
    {
        readonly Recorder recorder; readonly ISight sight; internal readonly InputHooks hooks = new InputHooks(); internal bool WithoutHooks; internal Func<IntPtr> Front = Native.GetForegroundWindow; readonly object gate = new object(); Thread worker; volatile bool stop; int shown = -1; string shownWhy = "\n"; long hovered, asked;
        int seen;                                // the gate that the cursor known to the recorder belongs to
        public LiveRecording(ISight sight) { this.sight = sight; recorder = new Recorder(sight) { Stale = delegate { return hooks.Gate != seen; } }; Changed = delegate { }; Ended = delegate { }; }
        public Action<int, string> Changed { get; set; }
        public Action Ended { get; set; }

        public void Start() { if (!WithoutHooks) hooks.Start(); worker = new Thread(Work) { IsBackground = true, Name = "Suzul learn" }; worker.SetApartmentState(ApartmentState.MTA); worker.Start(); }

        void Work()
        {
            seen = hooks.Gate; bool over = false; long last = InputHooks.Now;
            while (!stop && !over)
            {
                hooks.News.WaitOne(InputHooks.Now - Math.Max(last, Volatile.Read(ref hooks.MovedAt)) > 1500 ? 250 : 60);       // an event wakes it at once
                try
                {
                    lock (gate)
                    {
                        RawInput e; while (hooks.Ring.Take(out e)) { last = e.Time; if (e.Gate != seen) { seen = e.Gate; recorder.Unsure(); } recorder.Feed(e); }
                        long now = InputHooks.Now; if (hooks.Gate != seen) { seen = hooks.Gate; recorder.Unsure(); } recorder.Tick(now); over = recorder.Over;
                        // Slow questions only when nothing waits.
                        if (!over && !hooks.IsOpen && hooks.Ring.Empty && now - asked >= 40) { asked = now; int g = hooks.Gate; IntPtr f = Front(); if (recorder.MayRead(now)) hooks.Open(g, f); }
                        long moved = Volatile.Read(ref hooks.MovedAt); if (!over && !hooks.Held && hooks.Ring.Empty && moved != 0 && now - moved >= 60 && hovered < Math.Max(moved, now - 400)) { hovered = now; if (IsWatched()) recorder.Hover(sight.At(hooks.X, hooks.Y), hooks.X, hooks.Y, InputHooks.Now); }
                    }
                }
                catch (Exception x) { ErrorLog.Write("watching", x); }                    // one event that cannot be understood must not end the lesson
                Tell();
            }
            if (over) { hooks.Dispose(); ThreadPool.QueueUserWorkItem(delegate { Ended(); }); }
        }
        bool IsWatched() { SeenWindow w = sight.Window(Native.WindowAt(hooks.X, hooks.Y)); return w != null && w.Learnable; }
        void Tell() { int n; string why; lock (gate) { n = recorder.Count; why = recorder.Paused; } if (n == shown && why == shownWhy) return; shown = n; shownWhy = why; Changed(n, why); }

        public Recorded End()
        {
            stop = true; hooks.Dispose(); hooks.News.Set(); if (worker != null && Thread.CurrentThread != worker && !worker.Join(3000)) throw new TimeoutException("The watched program does not answer.");
            lock (gate) { RawInput e; while (hooks.Ring.Take(out e)) recorder.Feed(e); recorder.End("asked"); if (hooks.Ring.Lost > 0) recorder.Missed.Add(Settings.L("çok hızlı geçen bazı hareketleri", "some moves that were too fast")); return new Recorded { Steps = recorder.Steps(), Missed = recorder.Missed, Why = recorder.Why }; }
        }
        public void Own(string plan) { lock (gate) recorder.Own(plan); Tell(); }
        public bool DropLast() { bool ok; lock (gate) ok = recorder.DropLast(); Tell(); return ok; }
        public void Dispose() { stop = true; hooks.Dispose(); hooks.News.Set(); }
    }
}
