// Places windows: left half, other screen, side by side, always on top, and back to how it was.
// Four parts: geometry, the calls into Windows, the steps of the hands, and the sentences.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public sealed class ScreenArea { public Rect Bounds, Work; }      // Work: without the taskbar

    /// <summary>Pure geometry in physical pixels.</summary>
    public static class Layout
    {
        static readonly HashSet<string> words = Phrases.Set("left right top bottom next-screen on-top normal all back");
        public static bool Knows(string how) { return words.Contains(how); }

        public static Rect Half(Rect work, string side)
        {
            double w = Math.Floor(work.Width / 2), h = Math.Floor(work.Height / 2);
            switch (side) { case "left": return new Rect(work.X, work.Y, w, work.Height); case "right": return new Rect(work.X + w, work.Y, work.Width - w, work.Height); case "top": return new Rect(work.X, work.Y, work.Width, h); default: return new Rect(work.X, work.Y + h, work.Width, work.Height - h); }
        }
        /// <summary>Two or three next to each other, on an upright screen under each other; four as a square.</summary>
        public static List<Rect> SideBySide(Rect work, int n)
        {
            var r = new List<Rect>(); bool upright = work.Height > work.Width; int columns = n == 4 ? 2 : upright ? 1 : n, rows = n == 4 ? 2 : upright ? n : 1;
            for (int i = 0; i < n; i++) { int c = i % columns, y = i / columns; double x0 = Math.Floor(work.Width * c / columns), x1 = Math.Floor(work.Width * (c + 1) / columns), y0 = Math.Floor(work.Height * y / rows), y1 = Math.Floor(work.Height * (y + 1) / rows); r.Add(new Rect(work.X + x0, work.Y + y0, x1 - x0, y1 - y0)); }
            return r;
        }
        /// <summary>The same place and share of the other screen. scale: size on screen when both have the same resolution but another scaling stays readable.</summary>
        public static Rect Carry(Rect window, Rect from, Rect to)
        {
            double w = Math.Min(to.Width, Math.Round(window.Width * to.Width / from.Width)), h = Math.Min(to.Height, Math.Round(window.Height * to.Height / from.Height)), x = to.X + Math.Round((window.X - from.X) * to.Width / from.Width), y = to.Y + Math.Round((window.Y - from.Y) * to.Height / from.Height);
            return Inside(new Rect(x, y, w, h), to);
        }
        public static Rect Inside(Rect r, Rect area) { r.X = Math.Max(area.X, Math.Min(r.X, area.Right - r.Width)); r.Y = Math.Max(area.Y, Math.Min(r.Y, area.Bottom - r.Height)); return r; }
        /// <summary>What Windows has to be told so that the visible part lies on "wanted": windows have invisible borders for resizing.</summary>
        public static Rect Outer(Rect wanted, Rect outer, Rect seen)
        {
            double l = Edge(seen.X - outer.X), t = Edge(seen.Y - outer.Y), r = Edge(outer.Right - seen.Right), b = Edge(outer.Bottom - seen.Bottom); return new Rect(wanted.X - l, wanted.Y - t, wanted.Width + l + r, wanted.Height + t + b);
        }
        static double Edge(double d) { return d < 0 || d > 60 ? 0 : d; }        // anything else is no border but a moment in between
        public static bool Near(Rect a, Rect b) { return Math.Abs(a.X - b.X) <= 2 && Math.Abs(a.Y - b.Y) <= 2 && Math.Abs(a.Right - b.Right) <= 2 && Math.Abs(a.Bottom - b.Bottom) <= 2; }
        /// <summary>The screen that shows most of the window, else the nearest one.</summary>
        public static int ScreenOf(Rect window, IList<ScreenArea> screens)
        {
            int best = 0; double most = 0, near = double.MaxValue;
            for (int i = 0; i < screens.Count; i++) { Rect x = Rect.Intersect(window, screens[i].Bounds); double a = x.IsEmpty ? 0 : x.Width * x.Height; if (a > most) { most = a; best = i; } if (most > 0) continue; Rect s = screens[i].Bounds; double dx = window.X + window.Width / 2 - s.X - s.Width / 2, dy = window.Y + window.Height / 2 - s.Y - s.Height / 2, d = dx * dx + dy * dy; if (d < near) { near = d; best = i; } }
            return best;
        }
        /// <summary>From left to right, then from top to bottom, and round again.</summary>
        public static int Next(IList<ScreenArea> screens, int now)
        {
            var order = new List<int>(); for (int i = 0; i < screens.Count; i++) order.Add(i); order.Sort(delegate(int a, int b) { int c = screens[a].Bounds.X.CompareTo(screens[b].Bounds.X); if (c == 0) c = screens[a].Bounds.Y.CompareTo(screens[b].Bounds.Y); return c != 0 ? c : a.CompareTo(b); }); return order[(order.IndexOf(now) + 1) % order.Count];
        }
    }

    /// <summary>How one window was.</summary>
    public sealed class PlacedWindow { public IntPtr Handle; public Rect Outer; public bool Minimized, Maximized, OnTop; internal Placer.WINDOWPLACEMENT Placement; }

    /// <summary>The calls into Windows for placing windows. Nothing here waits for the other program. The tests put a pretend one in its place.</summary>
    public class Placer
    {
        [StructLayout(LayoutKind.Sequential)] internal struct WINDOWPLACEMENT { public int length, flags, showCmd; public Native.POINT min, max; public Native.RECT normal; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public Native.RECT rcMonitor, rcWork; public uint dwFlags; }
        delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc p, IntPtr data);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
        const uint NOSIZE = 1, NOMOVE = 2, NOZORDER = 4, NOACTIVATE = 0x10, NOOWNERZORDER = 0x200, ASYNC = 0x4000;

        static Rect From(Native.RECT r) { return new Rect(r.Left, r.Top, Math.Max(0, r.Width), Math.Max(0, r.Height)); }
        public virtual List<ScreenArea> Screens()
        {
            var l = new List<ScreenArea>(); MonitorProc p = delegate(IntPtr m, IntPtr dc, IntPtr r, IntPtr d) { var i = new MONITORINFO(); i.cbSize = Marshal.SizeOf(typeof(MONITORINFO)); if (GetMonitorInfo(m, ref i)) l.Add(new ScreenArea { Bounds = From(i.rcMonitor), Work = From(i.rcWork) }); return true; }; EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, p, IntPtr.Zero); GC.KeepAlive(p); return l;
        }
        public virtual Rect Outer(IntPtr h) { return From(Native.Bounds(h)); }
        public virtual Rect Seen(IntPtr h) { return From(Native.VisibleBounds(h)); }
        public virtual bool Sizable(IntPtr h) { return (GetWindowLongPtr(h, -16).ToInt64() & 0x40000) != 0; }
        public virtual bool OnTop(IntPtr h) { return (Native.ExStyle(h) & 8) != 0; }
        public virtual void Put(IntPtr h, Rect outer, bool size) { SetWindowPos(h, IntPtr.Zero, (int)outer.X, (int)outer.Y, (int)outer.Width, (int)outer.Height, NOZORDER | NOACTIVATE | NOOWNERZORDER | ASYNC | (size ? 0 : NOSIZE)); }
        // Now and then Windows says yes to "on top" and leaves the window where it is, however often it is asked. Taken off first, it always works.
        public virtual void SetOnTop(IntPtr h, bool on) { uint how = NOMOVE | NOSIZE | NOACTIVATE | ASYNC; SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, how); if (on) SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, how); }

        public virtual PlacedWindow Save(IntPtr h)
        {
            var p = new WINDOWPLACEMENT(); p.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)); GetWindowPlacement(h, ref p); return new PlacedWindow { Handle = h, Placement = p, Outer = Outer(h), Minimized = Native.IsIconic(h), Maximized = Native.IsZoomed(h), OnTop = OnTop(h) };
        }
        public virtual void Restore(PlacedWindow s)
        {
            var p = s.Placement; p.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)); p.flags |= 4; p.showCmd = s.Minimized ? 7 : s.Maximized ? 3 : 4;       // ASYNCWINDOWPLACEMENT; none of these takes the focus but the maximised one
            SetWindowPlacement(s.Handle, ref p); if (!s.Minimized && !s.Maximized) Put(s.Handle, s.Outer, true); if (OnTop(s.Handle) != s.OnTop) SetOnTop(s.Handle, s.OnTop);        // a snapped window was not where its placement says
        }
        /// <summary>Takes back Windows+M and Windows+D.</summary>
        public virtual void UndoDesktop()
        {
            var t = new Thread(delegate() { object shell = null; try { shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)); ((dynamic)shell).UndoMinimizeALL(); } catch (Exception e) { ErrorLog.Write("windows back", e); } finally { if (shell != null) Marshal.ReleaseComObject(shell); } });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Name = "Suzul desktop"; t.Start(); t.Join(3000);
        }
        public virtual List<IntPtr> Minimized(Func<IntPtr, bool> usable) { return Native.TopWindows().FindAll(delegate(IntPtr h) { return Native.IsIconic(h) && usable(h); }); }
    }

    // ---------------------------------------------------------------- the steps "window: left" and "arrange: A | B"
    public sealed partial class Hands
    {
        internal Placer Placer = new Placer();
        /// <summary>Carries out "remind: ..." and gives the message for the user; null: there are no timers here.</summary>
        internal Func<string, string> Remind;
        /// <summary>Begins or ends dictation in the window being worked on.</summary>
        internal Action<bool> Dictate;
        readonly List<PlacedWindow> were = new List<PlacedWindow>(); PlanResult wereFor; bool wereAll;      // how the windows were before the last command that placed some

        void Remember(IntPtr h) { Remember(); if (h != IntPtr.Zero && !were.Exists(delegate(PlacedWindow s) { return s.Handle == h; })) were.Add(Placer.Save(h)); }
        void Remember() { if (ReferenceEquals(wereFor, result)) return; wereFor = result; were.Clear(); wereAll = false; }

        /// <summary>True when this was one of the steps of this file. For the other window steps it only notes how things were.</summary>
        bool Placed(string how)
        {
            if (how == "back") { PutBack(); return true; } if (how == "all") { Everything(); return true; } if (how == "desktop") { Remember(); wereAll = true; return false; }
            if (!Layout.Knows(how)) { if (how != "front") Remember(Window()); return false; }
            IntPtr h = Window(); NeedInput(h); Remember(h);
            if (how == "on-top" || how == "normal")
            {
                bool on = how == "on-top"; if (on && desk.Minimized(h)) desk.Show(h, Native.SW_SHOWNOACTIVATE); if (Placer.OnTop(h) == on) return true; Placer.SetOnTop(h, on); Acted(true);
                Func<bool> done = delegate { return Placer.OnTop(h) == on; }; if (on && !Until(done, 300)) { BringToFront(h); background = false; Placer.SetOnTop(h, true); }      // Windows says yes and does nothing while the program of this window is not the one in front
                if (!Until(done, 1000)) throw new PlanException("the window did not take that"); return true;
            }
            var screens = Placer.Screens(); if (screens.Count == 0) throw new PlanException("Windows does not say which screens there are");
            if (how == "next-screen" && screens.Count < 2) { Tell("Yalnızca bir ekran var", "There is only one screen"); result.Say = Settings.L("Yalnızca bir ekran bağlı.", "Only one screen is connected."); return true; }
            bool max = desk.Maximized(h); int now = Layout.ScreenOf(Placer.Seen(h), screens); Loose(h); if (!max) now = Layout.ScreenOf(Placer.Seen(h), screens);
            if (how == "next-screen") { var to = screens[Layout.Next(screens, now)]; Rect seen = Placer.Seen(h); if (max) seen = Layout.Inside(seen, screens[now].Work); Fit(h, Layout.Carry(seen, screens[now].Work, to.Work), to.Work, ""); if (max) { desk.Show(h, Native.SW_MAXIMIZE); Until(delegate { return desk.Maximized(h); }, 1500); } }
            else Fit(h, Layout.Half(screens[now].Work, how), screens[now].Work, how);
            BringToFront(h); background = false; Acted(false); return true;
        }

        void Arrange2(string names)
        {
            var l = new List<IntPtr>(); foreach (string n in names.Split('|'))
            {
                string name = n.Trim(); var all = eyes.Windows(name); if (all.Count == 0) throw new PlanException("'" + Short(name, 60) + "' is not open"); IntPtr h = all.Find(delegate(IntPtr x) { return !desk.Blocked(x) && !l.Contains(x); }); if (h == IntPtr.Zero) throw new PlanException("'" + Short(name, 60) + "' has no other window that Süzül may touch"); NeedInput(h); l.Add(h);
            }
            var screens = Placer.Screens(); if (screens.Count == 0) throw new PlanException("Windows does not say which screens there are"); foreach (IntPtr h in l) Remember(h); foreach (IntPtr h in l) Loose(h);
            Rect work = screens[Layout.ScreenOf(Placer.Seen(l[0]), screens)].Work; var places = Layout.SideBySide(work, l.Count); for (int i = 0; i < l.Count; i++) Fit(l[i], places[i], places[i], places[i].Right >= work.Right && i > 0 ? "right" : "left");
            for (int i = l.Count - 1; i >= 0; i--) BringToFront(l[i]); eyes.Target = l[0]; lastField = null; background = false; Acted(false);
        }

        bool Until(Func<bool> done, int ms) { var sw = Stopwatch.StartNew(); int limit = desk.Patience(ms); while (!done()) { if (sw.ElapsedMilliseconds > limit) return false; Check(); Thread.Sleep(8); } return true; }
        /// <summary>Neither maximised nor minimised: only then can it be placed.</summary>
        void Loose(IntPtr h)
        {
            if (!desk.Minimized(h) && !desk.Maximized(h)) return; desk.Show(h, Native.SW_SHOWNOACTIVATE); if (!Until(delegate { return !desk.Minimized(h) && !desk.Maximized(h); }, 600)) desk.Show(h, Native.SW_RESTORE);       // from the taskbar some come back maximised
            if (!Until(delegate { return !desk.Minimized(h) && !desk.Maximized(h); }, 1500)) throw new PlanException(desk.Hung(h) ? "the program does not answer" : "the window did not leave its state"); Pause(desk.Patience(30));
        }
        /// <summary>Puts the visible part of the window there. A window that cannot be so small keeps its size and lies at the right edge of the place.</summary>
        void Fit(IntPtr h, Rect wanted, Rect area, string side)
        {
            bool size = Placer.Sizable(h); Rect start = Placer.Outer(h);
            for (int pass = 0; pass < 3; pass++)
            {
                Rect outer = Placer.Outer(h), seen = Placer.Seen(h); Rect goal = size && pass < 2 ? wanted : new Rect(side == "right" ? wanted.Right - seen.Width : wanted.X, side == "bottom" ? wanted.Bottom - seen.Height : wanted.Y, seen.Width, seen.Height); if (seen.Width <= area.Width && seen.Height <= area.Height || pass == 2) goal = side == "" ? Layout.Inside(goal, area) : goal;
                if (Layout.Near(seen, goal)) return; Placer.Put(h, Layout.Outer(goal, outer, seen), size && pass < 2); Acted(false); Rect last = outer; long still = 0; var sw = Stopwatch.StartNew();       // the first pass may bring it to a screen with another scaling, which changes its size once more
                while (sw.ElapsedMilliseconds < desk.Patience(500)) { Check(); Rect now = Placer.Outer(h); if (Layout.Near(Placer.Seen(h), goal)) { if (still == 0 && pass > 0) return; } if (now != last) { last = now; still = sw.ElapsedMilliseconds; } else if (now != outer && sw.ElapsedMilliseconds - still > desk.Patience(50)) break; Thread.Sleep(6); }
            }
            Rect end = Placer.Seen(h); if (Layout.Near(end, wanted) || Placer.Outer(h) != start || Math.Abs(end.X - wanted.X) <= 2 && Math.Abs(end.Y - wanted.Y) <= 2) return; throw new PlanException(desk.Hung(h) ? "the program does not answer" : "the window did not move");
        }

        void PutBack()
        {
            if (wereAll) { wereAll = false; Placer.UndoDesktop(); Acted(false); return; } var l = were.FindAll(delegate(PlacedWindow s) { return desk.Exists(s.Handle) && !desk.Blocked(s.Handle); });
            if (l.Count == 0) { result.Say = Settings.L("Geri alınacak bir pencere değişikliği yok.", "There is no window change to undo."); return; } var now = l.ConvertAll(delegate(PlacedWindow s) { return Placer.Save(s.Handle); });
            foreach (var s in l) { NeedInput(s.Handle); Placer.Restore(s); } Acted(false); if (!Until(delegate { return l.TrueForAll(delegate(PlacedWindow s) { return desk.Minimized(s.Handle) == s.Minimized && (s.Minimized || desk.Maximized(s.Handle) == s.Maximized); }); }, 1500)) result.Verified = false; were.Clear(); were.AddRange(now); wereFor = result;       // "tersini yap" once more goes forward again
        }
        void Everything()
        {
            // Private windows come back too: "show the desktop" took them away, and to put one back is not to look into it.
            var l = Placer.Minimized(eyes.IsUsable); if (l.Count == 0) { result.Say = Settings.L("Küçültülmüş pencere yok.", "No window is minimized."); return; } Remember(); foreach (IntPtr h in l) Remember(h);
            for (int i = l.Count - 1; i >= 0; i--) desk.Show(l[i], Native.SW_SHOWNOACTIVATE); Acted(false); if (!Until(delegate { return !l.Exists(desk.Minimized); }, 2000)) result.Verified = false;
        }

        void SetReminder(string what) { if (Remind == null) throw new PlanException("reminders are not available"); Tell("Hatırlatmayı kuruyorum", "Setting the reminder"); result.Say = Remind(what); }
    }

    // ---------------------------------------------------------------- the sentences
    internal sealed partial class Run
    {
        static readonly string[][] sides = {
            new[] { "left", "sola", "sol tarafa", "ekranin soluna", "ekranin sol tarafina", "sol yariya", "sol yarisina", "ekranin sol yarisina", "en sola" }, new[] { "right", "saga", "sag tarafa", "ekranin sagina", "ekranin sag tarafina", "sag yariya", "sag yarisina", "ekranin sag yarisina", "en saga" },
            new[] { "top", "ust yariya", "ust yarisina", "ekranin ust yarisina", "ekranin ustune" }, new[] { "bottom", "alt yariya", "alt yarisina", "ekranin alt yarisina", "ekranin altina" },
            new[] { "next-screen", "diger ekrana", "obur ekrana", "oteki ekrana", "ikinci ekrana", "yan ekrana", "diger monitore", "obur monitore", "oteki monitore", "ikinci monitore" } };
        static readonly HashSet<string> putting = Phrases.Set("yasla al koy tasi yerlestir at cek gecir getir kaydir gotur gonder sabitle"), itself = Phrases.Set("bunu pencereyi bupencereyi supencereyi uygulamayi buuygulamayi programi buprogrami this it window thewindow thiswindow thisapp theapp thisprogram");
        static readonly Sentences alone = new Sentences().Add("window: all", "(bütün/tüm) pencereleri (geri getir/geri yükle/geri aç/yeniden aç/göster); (küçülttüğüm/küçültülen) pencereleri (geri getir/geri aç/aç); pencereleri geri getir; (restore/bring back/show) (all/all the/all my/my) windows; bring all (my/the/) windows back")
            .Add("numbers: show", "(numaraları/sayıları/numara) (göster/aç); (düğmeleri/her şeyi) numaralandır; show (me/) (the/some/) numbers (on the screen/on everything/on the buttons/); number (everything/the buttons/all the buttons/them/all of them); (put/place) numbers on (everything/the buttons/the screen/it); numbers (on/please); (label/tag) (everything/the buttons)").Add("numbers: hide", "(numaraları/sayıları) (gizle/kapat/kaldır/sil); (hide/remove/clear/take away/get rid of/turn off) (the/those/these/) numbers; numbers off; no (more/) numbers")
            .Add("dictation: start", "(dikteyi/dikte modunu) (başlat/aç); dikte başlat; dikteye (başla/geç); dikte modu; dikte moduna geç; (start/begin/open/enable/turn on/switch on) (dictation/dictating/dictation mode/the dictation/voice typing); dictation (mode/on); dictate; dictate (this/something/a text/a message/a letter/for me); let me dictate (this/something/a text/); (i want to/i'd like to) dictate (something/a text/); take (a/) dictation; (type/write/write down) (what i say/what i'm saying/everything i say/while i talk/while i speak/as i talk/as i speak); voice typing").Add("dictation: stop", "(dikteyi/dikte modunu) (bitir/durdur/kapat/kes); dikte bitti; dikteden çık; (stop/end/finish/exit/leave/close/quit/disable/turn off/switch off) (dictation/dictating/dictation mode/the dictation/voice typing); (i'm/i am) (done/finished) (dictating/with dictation/with the dictation); dictation off; stop (typing/writing) (what i say/everything i say)")
            .Add("window: on-top", "(bunu/pencereyi/bu pencereyi/şu pencereyi) (her zaman/hep/sürekli/daima/) (üstte/en üstte) tut; (her zaman/hep) üstte tut; (bu/bu pencere/pencere/) (her zaman/hep/sürekli) (üstte/en üstte) (kalsın/dursun/olsun); (keep/pin/put/leave) (this/it/this window/the window) (always /)on top (of everything/of the others/of everything else/); always on top; pin (this/the) window; stay on top; (make/let) (this/this window/it) stay on top").Add("window: normal", "(bunu/pencereyi/bu pencereyi/) (artık/) üstte (tutmayı bırak/tutma); üstte tutmayı kapat; her zaman üstte modunu kapat; (bu/bu pencere/) (artık/her zaman/hep/) üstte (kalmasın/durmasın/olmasın); (stop keeping/don't keep/do not keep) (this/it/this window/the window) on top (any more/anymore/); not always on top; not on top (any more/anymore/); unpin (it/this/this window/the window); turn off always on top");

        /// <summary>Sentences with one fixed plan each that need no window name. Asked before "don't" is looked for, since "üstte tutma" is one of them.</summary>
        internal static Part Fixed(List<Word> l) { string p = alone.Find(l); return p == null ? null : Do(p, true); }

        /// <summary>"Chrome'u sola yasla", "bunu diğer ekrana taşı", "Chrome ve Word'ü yan yana koy".</summary>
        Part Layouts(List<Word> l)
        {
            int n = l.Count; if (n < 2 || n > 16 || HasQuotes(l)) return null; string v; int k = Verbs.End(l, out v); Part r;
            if (k > 0 && n > k + 2 && At(l, n - k - 1) == "yana" && At(l, n - k - 2) == "yan" && Is(v, "koy getir ac diz yerlestir al yasla goster yap")) return Side(Front(l, k + 2), true);
            if (n > 5 && Is(At(l, n - 1), "olsun dursun dursunlar olsunlar") && At(l, n - 2) == "yana" && At(l, n - 3) == "yan") return Side(Front(l, 3), true);
            if (k > 0 && n == 2 && v == "tut" && At(l, 0) == "ustte" && before.StartsWith("open:", StringComparison.Ordinal)) return Do("window: on-top", true);        // "... aç ve üstte tut"
            if (k > 0 && n > k + 1 && v == "tut" && (r = Top(Front(l, k), true)) != null) return r;
            if (k > 0 && putting.Contains(v))
            {
                var o = Front(l, k); if (At(o, -1) == "dogru") o = Front(o, 1); string side = null; int used = 0; foreach (var s in sides) for (int i = 1; i < s.Length; i++) { int c = s[i].Split(' ').Length; if (c > used && c <= o.Count && Join(Cut(o, o.Count - c, c)) == s[i]) { side = s[0]; used = c; } } if (side == null) return null; o = Front(o, used);
                for (int i = 1; i < o.Count; i++) foreach (var s in sides) for (int j = 1; j < s.Length; j++) { int c = s[j].Split(' ').Length; if (i + c >= o.Count || s[0] == side || Join(Cut(o, i, c)) != s[j]) continue; var second = Cut(o, i + c, o.Count - i - c); if (second.Count > 1 && At(second, 0) == "ve") second = Cut(second, 1, second.Count - 1); if (itself.Contains(Tight(second))) return null; var a = Placing(Front(o, o.Count - i), s[0], true); var b = Placing(second, side, true); return a == null || b == null ? null : Do(a.Plan + "\n" + b.Plan, true); }      // "Chrome'u sola, Word'ü sağa yasla"
                if (o.Count == 0 && !(before.StartsWith("open:", StringComparison.Ordinal) || before.StartsWith("target:", StringComparison.Ordinal))) return null;      // "sola yasla" alone is about the text in Word
                if (v == "kaydir" && o.Count == 0 || v == "gonder" && side != "next-screen") return null; return Placing(o, side, true);
            }
            string f = At(l, 0); if (Is(f, "put arrange place show tile open snap") && n > 4 && (Has(l, n - 3, new[] { "side", "by", "side" }) || At(l, n - 1) == "side-by-side")) return Side(Cut(l, 1, n - (At(l, n - 1) == "side" ? 4 : 2)), false);
            if ((f == "keep" || f == "pin") && n > 3 && Has(l, n - 2, new[] { "on", "top" })) { var o = Rest(Front(l, 2), 1); if (At(o, -1) == "always") o = Front(o, 1); return Placing(o, "on-top", false); }
            if (f == "split" || At(l, n - 1) == "side" && Has(l, n - 3, new[] { "side", "by", "side" }) && n > 5 && !Is(f, "put arrange place show tile open snap"))          // "split the screen between Chrome and Word", "Chrome and Word side by side"
            {
                int at = 0; if (f == "split") { at = Is(At(l, 1), "the my") ? 2 : 1; if (At(l, at) != "screen") return null; at++; if (Is(At(l, at), "with between for into")) at++; } var o = Cut(l, at, n - at - (f == "split" ? 0 : 3)); return o.Count < 3 ? null : Side(o, false);
            }
            if (Is(f, "snap move put dock place tile send throw") && n > 4) for (int i = 3; i < n - 1; i++) if (At(l, i) == "and" || l[i - 1].Break)          // "put Chrome on the left and Word on the right"
            {
                string a = null, b = null; var one = Half(Cut(l, 1, i - 1), out a); int next = At(l, i) == "and" ? i + 1 : i; if (Is(At(l, next), "snap move put dock place tile")) next++; var two = Half(Cut(l, next, n - next), out b); if (one == null || two == null || a == b) continue; if (itself.Contains(Tight(two))) return null; var x = Placing(one, a, false); var y = Placing(two, b, false); return x == null || y == null ? null : Do(x.Plan + "\n" + y.Plan, false);
            }
            if (Is(f, "snap move put dock place tile send throw"))
            {
                var o = Rest(l, 1); if (o.Count > 4 && (Has(o, o.Count - 3, new[] { "of", "the", "screen" }) || Has(o, o.Count - 3, new[] { "of", "my", "screen" }))) o = Front(o, 3); if (Is(At(o, -1), "side half")) o = Front(o, 1); if (o.Count < 1) return null; string last = At(o, -1), side = null; int drop = 1;
                if (Is(last, "left right top bottom")) { if (f == "send") return null; side = last; while (o.Count > drop && Is(At(o, -1 - drop), "the to on at of")) drop++; if (drop == 1 && !Is(f, "snap dock tile")) return null; } else if (Is(last, "screen monitor display") && o.Count > 3 && Is(At(o, -2), "other next second")) { side = "next-screen"; drop = 2; while (o.Count > drop && Is(At(o, -1 - drop), "the to on my")) drop++; }
                if (side == null || o.Count < drop) return null; o = Front(o, drop); if (o.Count == 0 && !before.StartsWith("open:", StringComparison.Ordinal)) return null; return Placing(o, side, false);
            }
            return null;
        }
        /// <summary>"Chrome on the left": the name, and the side behind it. null: no such words.</summary>
        static List<Word> Half(List<Word> o, out string side)
        {
            side = null; if (Is(At(o, 0), "the my")) o = Cut(o, 1, o.Count - 1); if (Is(At(o, -1), "side half")) o = Front(o, 1); if (o.Count < 2 || !Is(At(o, -1), "left right top bottom")) return null; side = At(o, -1); o = Front(o, 1); while (o.Count > 1 && Is(At(o, -1), "the to on at of")) o = Front(o, 1); return o;
        }
        /// <summary>"Spotify'ı her zaman üstte" with "tut" taken away.</summary>
        Part Top(List<Word> o, bool turkish)
        {
            if (At(o, -1) != "ustte") return null; o = Front(o, 1); if (At(o, -1) == "en") o = Front(o, 1); if (At(o, -1) == "zaman" && At(o, -2) == "her") o = Front(o, 2); else if (Is(At(o, -1), "hep surekli daima")) o = Front(o, 1); return o.Count == 0 ? null : Placing(o, "on-top", turkish);
        }
        Part Placing(List<Word> o, string how, bool turkish)
        {
            if (o.Count == 0 || itself.Contains(Tight(o))) return Do("window: " + how, turkish); string step = Open1(o); return step == null ? null : Do(step + "\nwindow: " + how, turkish);
        }
        /// <summary>"target: Chrome" for an open window, "open: Word" for a program that is not open; null when the name is not clear.</summary>
        string Open1(List<Word> o)
        {
            bool exact; o = WithoutKind(o); if (o.Count == 0 || Is(At(o, 0), "bu su bunu sunu this that all tum butun")) return null; var w = Pick(Windows, o, true, out exact) ?? (guess ? Near(Windows, o, Alike) : null); if (w != null) return w.Text.IndexOfAny(new[] { '\n', '|' }) >= 0 ? null : "target: " + w.Text;
            var a = Pick(Apps, o, false, out exact); if (a == null || a.Text.IndexOfAny(new[] { '\n', '|' }) >= 0 || OpenApp(a, true) == null) return null; return "open: " + a.Text;
        }
        Part Side(List<Word> o, bool turkish)
        {
            var parts = new List<List<Word>>(); var now = new List<Word>(); foreach (var w in o) { if (Is(w.Plain, "ve ile and with")) { if (now.Count > 0) parts.Add(now); now = new List<Word>(); continue; } now.Add(w); if (w.Break) { parts.Add(now); now = new List<Word>(); } } if (now.Count > 0) parts.Add(now); if (parts.Count < 2 || parts.Count > 4) return null;
            var plan = new System.Text.StringBuilder(); var names = new List<string>(); foreach (var p in parts) { string s = Open1(p); if (s == null) return null; int c = s.IndexOf(' '); string name = s.Substring(c + 1); if (names.Contains(name)) return null; names.Add(name); if (s.StartsWith("open:", StringComparison.Ordinal)) plan.Append(s).Append('\n'); } return Do(plan + "arrange: " + string.Join(" | ", names.ToArray()), turkish);
        }

        // ---- several programs, one verb --------------------------------------------------------------------------------
        /// <summary>"Chrome, Spotify ve Not Defteri'ni aç": every name must be clear by itself. Closing several stays a matter for Claude and a question.</summary>
        internal IntentResult OpenSeveral(List<List<Word>> parts)
        {
            if (parts.Count < 2) return null; var last = Clean(parts[parts.Count - 1]); string v; int k = Verbs.End(last, out v); bool turkish = k > 0 && v == "ac"; var first = Clean(parts[0]); bool english = !turkish && Is(At(first, 0), "open launch start") && first.Count > 1; if (turkish && last.Count == k) return null; if (!turkish && !english) return null; var plan = new System.Text.StringBuilder();
            for (int i = 0; i < parts.Count; i++) { var o = i == 0 ? first : i == parts.Count - 1 ? last : parts[i]; if (turkish && i == parts.Count - 1) o = Front(o, k); if (english && i == 0) o = Rest(o, 1); guess = false; guessed = false; var p = o.Count == 0 ? null : OpenThis(o, turkish, false); if (p == null || !p.Plan.StartsWith("open: ", StringComparison.Ordinal)) return null; if (plan.Length > 0) plan.Append('\n'); plan.Append(p.Plan); }
            return new IntentResult { Plan = plan.ToString(), Complete = turkish };
        }

        // ---- numbers on the screen -------------------------------------------------------------------------------------
        /// <summary>"5", "beşe bas", "press five" while numbered badges are shown.</summary>
        Part Badge(List<Word> l)
        {
            if (context.Numbers <= 0 || stale || l.Count > 6) return null; var o = l; string verb = "click", v; int k = Verbs.End(o, out v); bool english = false; if (At(o, -1) == "bas" || At(o, -1) == "tikla" || At(o, -1) == "dokun" || At(o, -1) == "sec") o = Front(o, 1); else if (k > 0) return null; else if (Is(At(o, 0), "click press tap choose")) { english = true; o = Cut(o, 1, o.Count - 1); } else if (o.Count > 2 && Is(At(o, 0), "double right") && At(o, 1) == "click") { english = true; verb = At(o, 0); o = Cut(o, 2, o.Count - 2); }
            if (o.Count > 1 && At(o, -1) == "cift") { verb = "double"; o = Front(o, 1); } else if (o.Count > 1 && At(o, -1) == "sag") { verb = "right"; o = Front(o, 1); } if (o.Count > 1 && (Is(At(o, 0), "numara") || english && At(o, 0) == "on")) o = Cut(o, 1, o.Count - 1); if (o.Count > 1 && Is(At(o, 0), "number")) o = Cut(o, 1, o.Count - 1); if (o.Count > 1 && Is(At(o, -1), "numaraya numara numarali numarayi")) o = Front(o, 1);
            if (o.Count == 0 || o.Count > 3 || HasQuotes(o)) return null; int n = 0; string w = Join(o); if (o.Count == 1 && char.IsDigit(w[0])) { string s = o[0].Stem; int c = 0; while (c < s.Length && char.IsDigit(s[c])) c++; if (c > 3 || c < s.Length && !Phrases.IsCase(s.Substring(c)) || !int.TryParse(s.Substring(0, c), out n)) return null; }
            else { for (int i = 0; i < o.Count; i++) { string p = o[i].Plain; int x; if (i == o.Count - 1 && !small.ContainsKey(p)) { bool cut = false; foreach (var e in new[] { "ye", "ya", "yi", "yu", "e", "a", "i", "u" }) if (!cut && p.EndsWith(e, StringComparison.Ordinal)) { string s = p.Substring(0, p.Length - e.Length); if (s == "dord") s = "dort"; if (small.ContainsKey(s)) { p = s; cut = true; } } } if (!small.TryGetValue(p, out x)) return null; if (n > 0 && (n % 10 != 0 || x > 9)) return null; n += x; } }
            return n < 1 || n > context.Numbers ? null : Do(verb + ": #" + n, l.Count > 1);
        }
    }
}
