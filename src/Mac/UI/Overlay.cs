// The drawing layer of the Mac: one clear window per screen that no click ever reaches. What is drawn, and when, stands in src/UI/OverlayScene.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using Avalonia.Threading;
using DispatcherTimer = Avalonia.Threading.DispatcherTimer;

namespace Suzul
{
    public sealed class Overlay : IOverlay, INumberLayer, IDisposable
    {
        sealed class Surface : FrameworkElement { readonly Overlay owner; public readonly UiMonitor Screen; public Surface(Overlay owner, UiMonitor screen) { this.owner = owner; Screen = screen; IsHitTestVisible = false; } protected override void OnRender(System.Windows.Media.DrawingContext dc) { try { owner.scene.Draw(dc, Screen, owner.Now); } catch (Exception e) { owner.scene.Clear(); ErrorLog.Write("overlay", e); } } }
        sealed class Layer { public Glass Window; public Surface Surface; }

        readonly OverlayScene scene = new OverlayScene(); readonly List<Layer> layers = new List<Layer>(); readonly Stopwatch clock = Stopwatch.StartNew(); readonly DispatcherTimer wake; UiMonitor last; bool ticking, stale = true, emptied; double lastFrame; volatile bool disposed;
        /// <summary>Rectangle that notes keep free, normally the bar.</summary>
        public Func<Rect> KeepFree = delegate { return Rect.Empty; };
        public Overlay() { wake = new DispatcherTimer(Avalonia.Threading.DispatcherPriority.Render); wake.Tick += delegate { wake.Stop(); Run(); }; }

        double Now { get { return clock.Elapsed.TotalMilliseconds; } }
        void Post(Action a) { if (!disposed) Dispatcher.UIThread.Post(delegate { if (disposed) return; Prepare(); if (layers.Count > 0) a(); Run(); }); }

        public void Glide(Point from, Point to, int ms) { Post(delegate { last = At(to); scene.Glide(from, to, ms, Now); }); }
        public void Ripple(Point at) { Post(delegate { Mark(MarkKind.Ripple, new Rect(at, new Size(0, 0)), null, 0); }); }
        public void Box(Rect area, string label, int ms) { Post(delegate { Mark(MarkKind.Box, area, label, ms); }); }
        public void Circle(Rect area, string label, int ms) { Post(delegate { Mark(MarkKind.Circle, area, label, ms); }); }
        public void Arrow(Point to, string label, int ms) { Post(delegate { Mark(MarkKind.Arrow, new Rect(to, new Size(0, 0)), label, ms); }); }
        public void Note(string text, Rect? near, int ms) { if (string.IsNullOrWhiteSpace(text)) return; Post(delegate { Mark(MarkKind.Note, near ?? Rect.Empty, text, ms); }); }
        public void HidePointer() { Post(delegate { scene.HidePointer(Now); }); }
        public void Clear() { Post(scene.Clear); }
        public void ShowNumbers(List<NumberBadge> badges) { Post(delegate { if (badges != null) NumberPick.Place(badges, At); scene.Numbers.Show(badges, Now); }); }
        /// <summary>Every window of this program, the bar and the settings included.</summary>
        public bool IsOwnWindow(IntPtr h) { return h != IntPtr.Zero && Native.ProcessId(h) == (uint)Environment.ProcessId; }
        /// <summary>Another screen, or another size of one.</summary>
        public void ScreensChanged() { stale = true; }

        void Mark(MarkKind kind, Rect area, string text, int ms)
        {
            if (kind != MarkKind.Note && area.IsEmpty) return; UiMonitor m = area.IsEmpty ? NoteScreen() : At(new Point(area.X + area.Width / 2, area.Y + area.Height / 2)); last = m; scene.Add(kind, area, text, ms, m, KeepFree(), Now);
        }
        UiMonitor At(Point p) { var l = new List<UiMonitor>(); foreach (Layer y in layers) l.Add(y.Surface.Screen); return UiMonitor.At(l, p); }
        UiMonitor NoteScreen()
        {
            IntPtr f = Native.GetForegroundWindow(); if (f != IntPtr.Zero && !IsOwnWindow(f)) { Rect b = Native.Area(f); if (b.Width > 0 && b.Height > 0) return At(new Point(b.X + b.Width / 2, b.Y + b.Height / 2)); }
            if (last != null) return At(new Point(last.Bounds.X + last.Bounds.Width / 2, last.Bounds.Y + last.Bounds.Height / 2)); return layers[0].Surface.Screen;
        }
        void Prepare()
        {
            if (!stale) return; Drop(); scene.Clear(); scene.Numbers.Drop(); last = null; stale = false;
            foreach (UiMonitor m in UiNative.Monitors()) { var s = new Surface(this, m); var w = new Glass("Süzül overlay", s, Glass.DrawingLevel, true); w.Put(m.Bounds); layers.Add(new Layer { Window = w, Surface = s }); } if (layers.Count == 0) stale = true;
        }
        void Run()
        {
            double next = scene.Next(Now); wake.Stop();
            if (next < 0)
            {
                Tick(false); if (!layers.Exists(y => y.Window.Shown)) return;      // one empty picture first, else the old one would flash when the window comes again
                if (!emptied) { emptied = true; foreach (Layer y in layers) y.Surface.InvalidateVisual(); wake.Interval = TimeSpan.FromMilliseconds(120); wake.Start(); } else foreach (Layer y in layers) y.Window.Vanish(); return;
            }
            emptied = false; foreach (Layer y in layers) { if (!y.Window.Shown) y.Window.Appear(); y.Surface.InvalidateVisual(); } Tick(next == 0); if (next > 0) { wake.Interval = TimeSpan.FromMilliseconds(next); wake.Start(); }
        }
        void Tick(bool on) { if (on == ticking) return; ticking = on; if (on) { lastFrame = 0; System.Windows.Media.CompositionTarget.Rendering += Frame; } else System.Windows.Media.CompositionTarget.Rendering -= Frame; }
        void Frame(object sender, EventArgs e) { double n = Now; if (n - lastFrame < 13.5) return; lastFrame = n; Run(); }
        void Drop() { foreach (Layer y in layers) y.Window.Close(); layers.Clear(); }
        public void Dispose() { if (disposed) return; disposed = true; Tick(false); wake.Stop(); Drop(); }
    }
}
