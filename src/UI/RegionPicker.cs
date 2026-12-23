// The user draws a rectangle on the screen: a light veil over every screen, a marigold frame around what is chosen. It never takes the keyboard from
// the program behind, it is not in any picture of the screen, and Esc, the right button or a minute without a choice end it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Suzul
{
    /// <summary>The rectangle while it is drawn, in units of one screen. No window needed.</summary>
    sealed class RegionDrag
    {
        public const double Least = 10;          // smaller than this is a click, not a choice
        public Size Screen; Point from, to; public bool Down { get; private set; }
        public Rect Area { get { return new Rect(from, to); } }
        Point In(Point p) { return new Point(Math.Max(0, Math.Min(Screen.Width, p.X)), Math.Max(0, Math.Min(Screen.Height, p.Y))); }
        public void Begin(Point p) { from = to = In(p); Down = true; }
        public void Move(Point p) { if (Down) to = In(p); }
        /// <summary>True: the choice is made.</summary>
        public bool End(Point p) { if (!Down) return false; to = In(p); Down = false; Rect a = Area; if (a.Width >= Least && a.Height >= Least) return true; from = to = new Point(); return false; }
    }

    public sealed class RegionPicker
    {
        const int LifeMs = 60000; readonly Dispatcher ui; int open;
        public RegionPicker(Dispatcher ui) { this.ui = ui; }

        /// <summary>Waits for the choice, in screen pixels; null: given up. Call from a worker thread.</summary>
        public Rect? Pick(Func<bool> cancelled)
        {
            if (Interlocked.CompareExchange(ref open, 1, 0) != 0) return null;
            try
            {
                Rect? chosen = null; var veils = new List<Veil>(); using (var done = new ManualResetEventSlim(false))
                {
                    bool over = false; Action<Rect?> end = delegate(Rect? r) { if (over) return; over = true; chosen = r; foreach (Veil v in veils) v.Close(); done.Set(); };       // always on the interface thread
                    ui.Invoke((Action)delegate { try { foreach (UiMonitor m in UiNative.Monitors()) veils.Add(new Veil(m, end)); foreach (Veil v in veils) v.Show(); if (veils.Count == 0) end(null); } catch { end(null); throw; } });      // half a veil would lie over the screen for good
                    var clock = Stopwatch.StartNew(); while (!done.Wait(30)) if (cancelled() || clock.ElapsedMilliseconds > LifeMs) ui.Invoke((Action)delegate { end(null); });
                }
                return chosen;
            }
            finally { Interlocked.Exchange(ref open, 0); }
        }

        /// <summary>One screen.</summary>
        internal sealed class Veil : FrameworkElement
        {
            readonly UiMonitor screen; readonly Action<Rect?> end; HwndSource source; internal readonly RegionDrag Drag = new RegionDrag();
            static readonly Brush veil = Frozen(Color.FromArgb(0x52, 0x0B, 0x16, 0x17)), hole = Frozen(Color.FromArgb(1, 0, 0, 0)), marigold = Frozen(Color.FromRgb(0xFF, 0xB6, 0x37)), plate = Frozen(Color.FromArgb(0xF2, 0x13, 0x20, 0x21)), ink = Frozen(Color.FromRgb(0xEE, 0xF5, 0xF3));
            static readonly Pen frame = Line(marigold, 2.5), edge = Line(Frozen(Color.FromArgb(0x90, 0x0B, 0x16, 0x17)), 1);
            static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
            static Pen Line(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }

            public Veil(UiMonitor screen, Action<Rect?> end) { this.screen = screen; this.end = end; Drag.Screen = screen.LocalSize; Cursor = Cursors.Cross; Focusable = false; }

            public void Show()
            {
                const int WS_POPUP = unchecked((int)0x80000000), WS_EX_TOPMOST = 8; Rect b = screen.Bounds;
                var p = new HwndSourceParameters("Süzül area", (int)b.Width, (int)b.Height) { UsesPerPixelOpacity = true, WindowStyle = WS_POPUP, ExtendedWindowStyle = UiNative.WS_EX_TOOLWINDOW | UiNative.WS_EX_NOACTIVATE | WS_EX_TOPMOST }; p.SetPosition((int)b.X, (int)b.Y);
                source = new HwndSource(p); source.AddHook(delegate(IntPtr h, int m, IntPtr w, IntPtr l, ref bool handled) { if (m != UiNative.WM_MOUSEACTIVATE) return IntPtr.Zero; handled = true; return new IntPtr(UiNative.MA_NOACTIVATE); });
                source.RootVisual = this; screen.Scale = source.CompositionTarget.TransformToDevice.M11; Drag.Screen = screen.LocalSize; if (Environment.GetEnvironmentVariable("SUZUL_SHOW_IN_CAPTURE") != "1") UiNative.SetWindowDisplayAffinity(source.Handle, UiNative.WDA_EXCLUDEFROMCAPTURE);
                UiNative.SetWindowPos(source.Handle, UiNative.TopMost, 0, 0, 0, 0, UiNative.SWP_NOSIZE | UiNative.SWP_NOMOVE | UiNative.SWP_NOACTIVATE | UiNative.SWP_SHOWWINDOW);
            }
            public void Close() { if (IsMouseCaptured) ReleaseMouseCapture(); if (source != null) { source.Dispose(); source = null; } }

            protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { e.Handled = true; Press(e.GetPosition(this)); CaptureMouse(); }
            protected override void OnMouseMove(MouseEventArgs e) { if (Drag.Down) { Drag.Move(e.GetPosition(this)); InvalidateVisual(); } }
            protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { e.Handled = true; Release(e.GetPosition(this)); }
            protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) { e.Handled = true; end(null); }
            internal void Press(Point p) { Drag.Begin(p); InvalidateVisual(); }
            internal void Release(Point p)
            {
                bool chosen = Drag.End(p); if (IsMouseCaptured) ReleaseMouseCapture(); if (!chosen) { InvalidateVisual(); return; }
                Rect a = Drag.Area; end(new Rect(screen.Bounds.X + Math.Floor(a.X * screen.Scale), screen.Bounds.Y + Math.Floor(a.Y * screen.Scale), Math.Ceiling(a.Width * screen.Scale), Math.Ceiling(a.Height * screen.Scale)));
            }

            protected override void OnRender(DrawingContext dc) { Draw(dc, Drag.Screen, Drag.Down ? Drag.Area : Rect.Empty); }
            internal static void Draw(DrawingContext dc, Size size, Rect chosen)
            {
                var all = new Rect(size); if (chosen.IsEmpty || chosen.Width < 1 || chosen.Height < 1) { dc.DrawRectangle(veil, null, all); Words(dc, size); return; }
                dc.DrawGeometry(veil, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), new RectangleGeometry(chosen, 4, 4))); dc.DrawRectangle(hole, null, chosen);        // nearly invisible: without any colour the mouse would fall through
                Rect f = chosen; f.Inflate(1.5, 1.5); dc.DrawRoundedRectangle(null, frame, f, 5, 5); f.Inflate(1.8, 1.8); dc.DrawRoundedRectangle(null, edge, f, 6, 6);
            }
            static void Words(DrawingContext dc, Size size)
            {
                #pragma warning disable 618
                var t = new FormattedText(Settings.L("Yazının çevresini çiz. Vazgeçmek için Esc.", "Draw around the text. Esc cancels."), Settings.Culture, FlowDirection.LeftToRight, new Typeface(Theme.TextFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 16, ink);
                #pragma warning restore 618
                var r = new Rect((size.Width - t.Width) / 2 - 20, size.Height * 0.16, t.Width + 40, t.Height + 22); dc.DrawRoundedRectangle(plate, Line(marigold, 1.5), r, r.Height / 2, r.Height / 2); dc.DrawText(t, new Point(r.X + 20, r.Y + 11));
            }
        }
    }
}
