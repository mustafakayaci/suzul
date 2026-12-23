// The drawing layer: one transparent window per screen that never takes a click or the focus, with its own thread.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Suzul
{
    public sealed class Overlay : IOverlay, INumberLayer, IDisposable
    {
        /// <summary>Draws the part of the scene that lies on one screen.</summary>
        sealed class Surface : FrameworkElement
        {
            readonly Overlay owner; public UiMonitor Screen;
            public Surface(Overlay owner, UiMonitor screen) { this.owner = owner; Screen = screen; IsHitTestVisible = false; }
            protected override void OnRender(DrawingContext dc) { owner.scene.Draw(dc, Screen, owner.Now); }
        }
        sealed class Layer { public HwndSource Source; public Surface Surface; public bool Visible; }

        const int WS_POPUP = unchecked((int)0x80000000), WS_EX_TOPMOST = 8;
        readonly OverlayScene scene = new OverlayScene();
        readonly List<Layer> layers = new List<Layer>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Thread thread;
        readonly uint process = (uint)Process.GetCurrentProcess().Id;
        Dispatcher ui; DispatcherTimer wake;
        UiMonitor last;
        bool ticking, stale = true, emptied; double lastFrame;
        volatile bool disposed;

        /// <summary>Rectangle that notes keep free, normally the bar. Physical pixels; called on the overlay thread.</summary>
        public Func<Rect> KeepFree = delegate { return Rect.Empty; };

        /// <summary>False when this Windows cannot hide the drawings from screen pictures (before Windows 10 version 2004).</summary>
        public bool HiddenFromCapture { get; private set; }

        /// <summary>A drawing went wrong. The assistant keeps working; tell the user. Raised on the overlay thread.</summary>
        public event Action<Exception> Failed;

        public Overlay()
        {
            HiddenFromCapture = true;
            using (var ready = new ManualResetEventSlim(false))
            {
                thread = new Thread(delegate()
                {
                    ui = Dispatcher.CurrentDispatcher; wake = new DispatcherTimer(DispatcherPriority.Render); wake.Tick += delegate { wake.Stop(); Run(); };
                    ui.UnhandledException += delegate(object o, DispatcherUnhandledExceptionEventArgs e) { e.Handled = true; scene.Clear(); Action<Exception> f = Failed; if (f != null) f(e.Exception); else Trace.WriteLine(e.Exception); };
                    ready.Set(); Dispatcher.Run();
                });
                thread.SetApartmentState(ApartmentState.STA); thread.IsBackground = true; thread.Name = "Suzul overlay"; thread.Start(); ready.Wait();
            }
        }

        double Now { get { return clock.Elapsed.TotalMilliseconds; } }
        void Post(Action a)
        {
            if (disposed || ui.HasShutdownStarted) return;
            ui.BeginInvoke(DispatcherPriority.Normal, new Action(delegate { if (disposed) return; Prepare(); if (layers.Count > 0) a(); Run(); }));
        }

        // ---- IOverlay ----------------------------------------------------------------------------------------------

        public void Glide(Point from, Point to, int ms) { Post(delegate { last = At(to); scene.Glide(from, to, ms, Now); }); }
        public void Ripple(Point at) { Post(delegate { Mark(MarkKind.Ripple, new Rect(at, new Size(0, 0)), null, 0); }); }
        public void Box(Rect area, string label, int ms) { Post(delegate { Mark(MarkKind.Box, area, label, ms); }); }
        public void Circle(Rect area, string label, int ms) { Post(delegate { Mark(MarkKind.Circle, area, label, ms); }); }
        public void Arrow(Point to, string label, int ms) { Post(delegate { Mark(MarkKind.Arrow, new Rect(to, new Size(0, 0)), label, ms); }); }
        public void Note(string text, Rect? near, int ms) { if (string.IsNullOrWhiteSpace(text)) return; Post(delegate { Mark(MarkKind.Note, near ?? Rect.Empty, text, ms); }); }
        public void HidePointer() { Post(delegate { scene.HidePointer(Now); }); }
        public void Clear() { Post(scene.Clear); }
        /// <summary>Numbered badges on controls; null: away with them.</summary>
        public void ShowNumbers(List<NumberBadge> badges) { Post(delegate { if (badges != null) NumberPick.Place(badges, At); scene.Numbers.Show(badges, Now); }); }

        /// <summary>True for every window of this program, the bar and the settings included.</summary>
        public bool IsOwnWindow(IntPtr h) { uint p; return h != IntPtr.Zero && UiNative.GetWindowThreadProcessId(h, out p) != 0 && p == process; }

        // ---- on the overlay thread ---------------------------------------------------------------------------------

        void Mark(MarkKind kind, Rect area, string text, int ms)
        {
            if (kind != MarkKind.Note && area.IsEmpty) return;
            UiMonitor m = area.IsEmpty ? NoteScreen() : At(new Point(area.X + area.Width / 2, area.Y + area.Height / 2)); last = m;
            scene.Add(kind, area, text, ms, m, KeepFree(), Now);
        }

        UiMonitor At(Point p)
        {
            var l = new List<UiMonitor>(); foreach (Layer y in layers) l.Add(y.Surface.Screen); return UiMonitor.At(l, p);
        }

        /// <summary>A note without a place goes where the user works: the screen of the active window.</summary>
        UiMonitor NoteScreen()
        {
            IntPtr f = UiNative.GetForegroundWindow(); UiNative.RECT r;
            if (f != IntPtr.Zero && !IsOwnWindow(f) && UiNative.GetWindowRect(f, out r)) { Rect b = UiNative.ToRect(r); if (b.Width > 0 && b.Height > 0) return At(new Point(b.X + b.Width / 2, b.Y + b.Height / 2)); }
            if (last != null) return At(new Point(last.Bounds.X + last.Bounds.Width / 2, last.Bounds.Y + last.Bounds.Height / 2));
            foreach (Layer y in layers) if (y.Surface.Screen.Primary) return y.Surface.Screen;
            return layers[0].Surface.Screen;
        }

        /// <summary>Makes the windows on first use and again after the screens changed.</summary>
        void Prepare()
        {
            if (!stale) return;
            Drop(); scene.Clear(); scene.Numbers.Drop(); last = null; stale = false;
            foreach (UiMonitor m in UiNative.Monitors()) layers.Add(Make(m, m.Bounds));
            if (layers.Count == 0) stale = true;                                      // no screen right now; try again next time
        }

        Layer Make(UiMonitor m, Rect place)
        {
            var p = new HwndSourceParameters("Süzül overlay", (int)place.Width, (int)place.Height) { UsesPerPixelOpacity = true, WindowStyle = WS_POPUP, ExtendedWindowStyle = UiNative.WS_EX_TRANSPARENT | UiNative.WS_EX_TOOLWINDOW | UiNative.WS_EX_NOACTIVATE | WS_EX_TOPMOST };
            p.SetPosition((int)place.X, (int)place.Y);
            var s = new HwndSource(p); s.AddHook(Hook); var f = new Surface(this, m); s.RootVisual = f;
            // Draw with the scale the window really has, also when Windows does not support a scale per screen.
            m.Scale = s.CompositionTarget.TransformToDevice.M11;
            if (Environment.GetEnvironmentVariable("SUZUL_SHOW_IN_CAPTURE") != "1") HiddenFromCapture = UiNative.SetWindowDisplayAffinity(s.Handle, UiNative.WDA_EXCLUDEFROMCAPTURE); else HiddenFromCapture = false;
            return new Layer { Source = s, Surface = f };
        }

        IntPtr Hook(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            const int WM_DPICHANGED = 0x2E0;
            if (message == UiNative.WM_DISPLAYCHANGE || message == WM_DPICHANGED || message == UiNative.WM_SETTINGCHANGE && w.ToInt64() == UiNative.SPI_SETWORKAREA) stale = true;       // new windows with the next drawing
            return IntPtr.Zero;
        }

        /// <summary>Starts the frame loop, waits for the next change, or hides everything.</summary>
        void Run()
        {
            double next = scene.Next(Now); wake.Stop();
            if (next < 0)
            {
                Tick(false); if (!layers.Exists(delegate(Layer y) { return y.Visible; })) return;
                // One empty picture first, else the old one would flash when the window is shown again.
                if (!emptied) { emptied = true; foreach (Layer y in layers) y.Surface.InvalidateVisual(); wake.Interval = TimeSpan.FromMilliseconds(120); wake.Start(); } else foreach (Layer y in layers) Show(y, false);
                return;
            }
            emptied = false;
            foreach (Layer y in layers) Show(y, true);
            foreach (Layer y in layers) y.Surface.InvalidateVisual();
            Tick(next == 0); if (next > 0) { wake.Interval = TimeSpan.FromMilliseconds(next); wake.Start(); }
        }

        void Show(Layer y, bool on)
        {
            if (y.Visible == on) return; y.Visible = on; const uint keep = UiNative.SWP_NOMOVE | UiNative.SWP_NOSIZE | UiNative.SWP_NOACTIVATE | UiNative.SWP_NOOWNERZORDER;
            UiNative.SetWindowPos(y.Source.Handle, UiNative.TopMost, 0, 0, 0, 0, keep | (on ? UiNative.SWP_SHOWWINDOW : UiNative.SWP_HIDEWINDOW));
        }

        void Tick(bool on)
        {
            if (on == ticking) return; ticking = on; if (on) { lastFrame = 0; CompositionTarget.Rendering += Frame; } else CompositionTarget.Rendering -= Frame;
        }
        void Frame(object sender, EventArgs e) { double n = Now; if (n - lastFrame < 13.5) return; lastFrame = n; Run(); }

        void Drop() { foreach (Layer y in layers) y.Source.Dispose(); layers.Clear(); }

        public void Dispose()
        {
            if (disposed) return; disposed = true;
            if (ui.HasShutdownStarted) return;
            ui.BeginInvoke(new Action(delegate { Tick(false); wake.Stop(); Drop(); ui.BeginInvokeShutdown(DispatcherPriority.Normal); }));
            if (Thread.CurrentThread != thread) thread.Join(2000);
        }
    }
}
