// What the shared interface code asks the system: screens, light or dark, embedded files and the tiny copy of the screen.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    static class UiNative
    {
        internal static Func<List<UiMonitor>> PretendMonitors;
        /// <summary>The screens in points, the main one first.</summary>
        public static List<UiMonitor> Monitors()
        {
            if (PretendMonitors != null) return PretendMonitors(); int i = 0; return new Placer().Screens().ConvertAll(s => new UiMonitor { Device = "screen " + i, Bounds = s.Bounds, Work = s.Work, Scale = 1, Primary = i++ == 0 });
        }
        public static IntPtr GetForegroundWindow() { return Native.GetForegroundWindow(); }
    }

    public sealed partial class Theme
    {
        public static readonly FontFamily TextFont = new FontFamily(".AppleSystemUIFont, Segoe UI"), DisplayFont = TextFont;
        static bool SystemMotion { get { return !Mac.Calm(); } }
        static ThemeKind Detect() { return Mac.Dark() ? ThemeKind.Dark : ThemeKind.Light; }
        public static Theme Make(ThemeKind kind) { return Own(kind == ThemeKind.HighContrast ? ThemeKind.Light : kind); }
        /// <summary>The user changed how the Mac looks. Called by the window of the bar, which hears about it.</summary>
        internal static void SystemChanged() { lock (gate) { if (current != null && current.Kind == (forced ?? Detect())) return; current = null; } Raise(); }
    }

    static class UiFiles
    {
        internal static string Folder;
        public static Stream Open(string name)
        {
            if (Folder != null) return File.OpenRead(Path.Combine(Folder, name)); Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name); if (s == null) throw new FileNotFoundException("The program file is incomplete: " + name + " is missing."); return s;
        }
    }

    public sealed partial class ScreenSampler
    {
        /// <summary>The screen, so small that no text can be read. Windows of Süzül are not in it.</summary>
        sealed class Picture : IDisposable
        {
            public readonly Rect Area; public readonly int Columns, Rows; public Picture(Rect area) { Area = area; ScreenMap.Cells(area, out Columns, out Rows); }
            public byte[] Take(List<Int32Rect> hide)
            {
                int w = Columns * ScreenMap.Sub, h = Rows * ScreenMap.Sub; int[] px = Mac.Tiny(Area, w, h); if (px == null) return null; for (int i = 0; i < px.Length; i++) px[i] &= 0xFFFFFF; const int s = ScreenMap.Sub;
                foreach (Int32Rect r in hide) for (int y = r.Y * s; y < (r.Y + r.Height) * s; y++) for (int x = r.X * s; x < (r.X + r.Width) * s; x++) px[y * w + x] = -1; byte[] grey = ScreenMap.Greys(px); Array.Clear(px, 0, px.Length); return grey;
            }
            public void Dispose() { }
        }
    }

    public sealed partial class PlaceScene
    {
        /// <summary>Gathers the scene from what macOS answers at once and from what is known already; asks no other program. Any thread.</summary>
        public static PlaceScene Read(PlaceInput i)
        {
            UiMonitor m = i.Monitor; IntPtr target = i.Window; if (m == null) return null;
            var s = new PlaceScene { Monitor = m.Bounds, Work = m.Work, Scale = m.Scale, Bar = On(m, i.Bar), About = On(m, i.About ?? Rect.Empty), Selection = On(m, i.Selection ?? Rect.Empty), Focus = On(m, i.Focus ?? Rect.Empty), Map = i.Map, Pointer = Mac.Cursor() };
            s.FullScreen = Native.Has(target, Native.FullScreen) || Native.Has(Native.GetForegroundWindow(), Native.FullScreen); if (target == IntPtr.Zero || !Native.IsWindow(target)) return s; Rect window = On(m, Native.Area(target));
            if (!window.IsEmpty) s.Main = new Rect(window.X + window.Width * 0.2, window.Y + window.Height * 0.2, window.Width * 0.6, window.Height * 0.65); if (i.Known != null) foreach (UiElement e in i.Known) if (e.Kind == "edit") { Rect r = On(m, e.Bounds); if (!r.IsEmpty) s.Boxes.Add(r); }
            Rect f = s.Focus; s.Boxes.RemoveAll(r => r == f); double screen = m.Bounds.Width * m.Bounds.Height;
            foreach (IntPtr h in Native.TopWindows()) { if (h == target || !Native.BelongsTo(h, target)) continue; Rect r = On(m, Native.Area(h)); if (r.IsEmpty || r.Width < 60 || r.Height < 24 || r.Width * r.Height > 0.7 * screen) continue; s.Dialogs.Add(r); if (s.Dialogs.Count >= 8) break; }
            if (!window.IsEmpty && window.Width * window.Height < 0.35 * screen && Native.ClassName(target) == "AXDialog") s.Dialogs.Add(window); if (i.Places != null) s.Chosen = i.Places.Get(i.Program ?? Native.ProcessName(target)); return s;
        }
    }
}
