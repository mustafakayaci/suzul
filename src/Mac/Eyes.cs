// What the eyes ask a Mac: the controls of a window through the accessibility interface, its picture, and the words in it.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Automation;
using Rect = System.Windows.Rect;

namespace Suzul
{
    /// <summary>A picture in memory, only as the shared code needs it: it goes around with its place, and nobody but the Mac looks into it.</summary>
    public sealed class Bitmap : IDisposable { public IntPtr Window; public Rect Area; public int Width { get { return (int)Area.Width; } } public int Height { get { return (int)Area.Height; } } public void Dispose() { } }
    static class PixelReader { public static bool Available { get { return true; } } }
    static class Pictures { public static bool IsBlack(Bitmap b) { return false; } }

    public sealed partial class Eyes
    {
        /// <summary>Programs that people coming from Windows call by the name they know: file name here, then those names.</summary>
        internal static readonly Dictionary<string, string[]> OtherNames = new Dictionary<string, string[]> {
            { "finder", new[] { "Finder", "Dosya Gezgini", "File Explorer", "Datei-Explorer", "文件资源管理器", "访达" } }, { "textedit", new[] { "TextEdit", "Not Defteri", "Notepad", "Editor", "记事本" } }, { "systemsettings", new[] { "System Settings", "Ayarlar", "Settings", "Einstellungen", "设置" } }, { "calculatorapp", new[] { "Calculator", "Hesap Makinesi", "Rechner", "计算器" } }, { "activity monitor", new[] { "Activity Monitor", "Görev Yöneticisi", "Task Manager", "Task-Manager", "任务管理器" } } };

        // ---- which windows
        static bool Floats(IntPtr h) { string k = Native.ClassName(h); return k == "AXUnknown" || k == ""; }
        static readonly HashSet<string> shell = new HashSet<string> { "dock", "controlcenter", "notificationcenter", "windowmanager", "spotlight", "systemuiserver", "loginwindow", "screencaptureui", "textinputmenuagent" };
        static bool IsShell(IntPtr h) { return shell.Contains(Native.ProcessName(h)); }
        static bool IsFlyout(IntPtr h) { return false; }
        /// <summary>The target with its dialogs, front window first. Sheets and menus are parts of the window here.</summary>
        internal List<IntPtr> Roots(IntPtr main)
        {
            var l = new List<IntPtr>(); foreach (IntPtr h in Native.TopWindows()) { if (h == main) break; if (l.Count < 5 && Native.BelongsTo(h, main) && !isOwn(h) && !Safety.IsBlockedWindow(h)) l.Add(h); } l.Add(main); return l;
        }

        // ---- controls
        static List<Raw> Ask(IntPtr h, Wanted what, bool states, Func<bool> cancelled)
        {
            var l = new List<Raw>(); List<Dictionary<string, object>> found = null; int n = what == Wanted.Controls ? 0 : what == Wanted.Toggles ? 1 : what == Wanted.Texts ? 2 : what == Wanted.Passwords ? 3 : 4;
            try { if (!Patient.Run(delegate { found = Mac.Controls(h.ToInt64(), n, states, 3500); }, 5000, cancelled) || found == null) return l; } catch (InvalidOperationException) { return l; } catch (TimeoutException) { return l; }
            foreach (var d in found)
            {
                object on; string k = Mac.Text(d, "k"); l.Add(new Raw { Name = Clean(Mac.Text(d, "n")), Kind = k == "image" ? "" : k, Bounds = new Rect(Mac.Number(d, "x"), Mac.Number(d, "y"), Math.Max(0, Mac.Number(d, "w")), Math.Max(0, Mac.Number(d, "h"))), IsPassword = Mac.Flag(d, "pw"), ReadOnly = Mac.Flag(d, "ro"), Focused = Mac.Flag(d, "f"), Free = Mac.Flag(d, "free"), On = states && d.TryGetValue("on", out on) ? (bool)on : (bool?)null, Source = new AutomationElement((long)Mac.Number(d, "id")) });
            }
            return l;
        }
        internal static bool? IsOn(object state) { if (state is bool) return (bool)state; string s = state as string; return s == "On" || s == "Selected" ? true : s == "Off" || s == "NotSelected" ? false : (bool?)null; }
        /// <summary>The control as it is at this moment. False: hidden or gone.</summary>
        internal static bool Refresh(UiElement e, out Rect bounds, out string name, out bool enabled)
        {
            bounds = Rect.Empty; name = ""; enabled = false; var d = e.Source == null ? null : Mac.Now(e.Source.Id); if (d == null) return false; bounds = new Rect(Mac.Number(d, "x"), Mac.Number(d, "y"), Math.Max(0, Mac.Number(d, "w")), Math.Max(0, Mac.Number(d, "h"))); name = Clean(Mac.Text(d, "n")); if (name.Length == 0 && e.Kind == "edit") name = NoName; enabled = Mac.Flag(d, "on"); return true;
        }
        internal static string Description(IntPtr h) { return Native.ShownName(h); }

        // ---- pictures and words
        static string Language { get { return Settings.Culture.Name == "zh-CN" ? "zh-Hans" : Settings.Culture.Name; } }
        List<Rect> Secrets(IntPtr h) { Rect w = Native.Area(h); return Ask(h, Wanted.Passwords, false, null).ConvertAll(e => new Rect(e.Bounds.X - w.X, e.Bounds.Y - w.Y, e.Bounds.Width, e.Bounds.Height)); }
        internal Bitmap Picture(out Rect area) { IntPtr h = Target; area = Rect.Empty; if (!Allowed(h)) return null; area = Native.Area(h); return new Bitmap { Window = h, Area = area }; }
        internal static List<OcrLine> Words(Bitmap b, Func<bool> cancelled) { return b.Window != IntPtr.Zero ? Mac.Read(b.Window.ToInt64(), null, Language) : Mac.ReadPlace(b.Area, Hidden(), Language); }
        /// <summary>Windows that nobody may read.</summary>
        static List<long> Hidden() { return Native.TopWindows().Where(w => Safety.IsBlockedWindow(w) || PrivateWindow.Is(w)).Select(w => w.ToInt64()).ToList(); }

        List<OcrLine> Text(List<IntPtr> roots, List<Seen> seen, Func<bool> cancelled)
        {
            string key = Key(roots); PixelText p; lock (gate) p = pixels; long now = clock.ElapsedMilliseconds, acted; lock (gate) acted = actedAt; if (p != null && p.Key == key && now - (long)p.Hash < 1500 && (long)p.Hash > acted) return p.Lines;
            var all = new List<OcrLine>(); foreach (IntPtr h in roots) { List<OcrLine> l = Mac.Read(h.ToInt64(), Secrets(h), Language); if (l != null) all.AddRange(l); if (cancelled != null && cancelled()) break; } lock (gate) pixels = new PixelText { Key = key, Hash = (ulong)now, Lines = all }; return all;
        }
        public UiElement TextAt(System.Windows.Point p)
        {
            IntPtr h = Target; if (!Allowed(h)) return null; foreach (OcrLine l in Text(Roots(h), new List<Seen>(), null)) { Rect r = l.Bounds; r.Inflate(12, 6); if (r.Contains(p)) return new UiElement { Name = l.Text, Norm = TextTools.Norm(l.Text), Kind = "text", Bounds = l.Bounds }; } return null;
        }
        public byte[] Capture(int maxEdge)
        {
            AdoptNewWindow(); IntPtr h = Target; lock (gate) capture = null; if (!Allowed(h)) return null; h = Roots(h)[0]; Rect area = Native.Area(h); int w, k; byte[] jpeg = Mac.Picture(h.ToInt64(), maxEdge, Secrets(h), out w, out k); if (jpeg == null) return null; IntPtr main = Target;
            lock (gate) { capture = new CaptureInfo { X = (int)area.X, Y = (int)area.Y, Width = (int)area.Width, Height = (int)area.Height, ImageWidth = w, ImageHeight = k }; captureWindow = main; captureRect = Native.Bounds(main); captureAt = clock.ElapsedMilliseconds; } return jpeg;
        }
    }

    public sealed partial class PictureText
    {
        static Shot CutOut(Shot all, Rect area) { Rect r = Rect.Intersect(area, all.Area); return r.IsEmpty || r.Width < 4 || r.Height < 4 ? null : new Shot { Picture = new Bitmap { Area = r }, Area = r }; }
        static Shot OffScreen(Rect area) { return area.IsEmpty || area.Width < 4 || area.Height < 4 ? null : new Shot { Picture = new Bitmap { Area = area }, Area = area }; }
        internal static string Read(Bitmap b, Func<bool> cancelled) { List<OcrLine> l = Eyes.Words(b, cancelled); return l == null ? null : ReadingOrder.Text(l); }
    }
}
