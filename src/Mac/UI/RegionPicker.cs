// The user draws a rectangle on the screen of a Mac: a light veil over every screen, a marigold frame around what is chosen. Esc, the right button or a minute without a choice end it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Avalonia.Input;
using Avalonia.Threading;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public sealed class RegionPicker
    {
        const int LifeMs = 60000; int open;
        /// <summary>Waits for the choice, in points; null: given up. Call from a worker thread.</summary>
        public Rect? Pick(Func<bool> cancelled)
        {
            if (Interlocked.CompareExchange(ref open, 1, 0) != 0) return null;
            try
            {
                Rect? chosen = null; var veils = new List<Glass>(); EscWatch esc = null; using (var done = new ManualResetEventSlim(false))
                {
                    bool over = false; Action<Rect?> end = delegate(Rect? r) { if (over) return; over = true; chosen = r; if (esc != null) esc.Dispose(); foreach (Glass g in veils) g.Close(); Mac.sz_give_back(); done.Set(); };       // always on the main thread
                    Dispatcher.UIThread.Invoke(delegate { try { esc = new EscWatch(delegate { end(null); }) { On = true }; foreach (UiMonitor m in UiNative.Monitors()) { var g = new Glass("Süzül area", new Veil(m, end), Glass.DrawingLevel, false); g.Put(m.Bounds); g.Solid(m.Bounds, false); veils.Add(g); } foreach (Glass g in veils) g.Appear(); if (veils.Count == 0) end(null); } catch { end(null); throw; } });
                    var clock = Stopwatch.StartNew(); while (!done.Wait(30)) if (cancelled() || clock.ElapsedMilliseconds > LifeMs) Dispatcher.UIThread.Invoke(delegate { end(null); });
                }
                return chosen;
            }
            finally { Interlocked.Exchange(ref open, 0); }
        }

        sealed class Veil : System.Windows.FrameworkElement
        {
            readonly UiMonitor screen; readonly Action<Rect?> end; readonly RegionDrag drag = new RegionDrag();
            public Veil(UiMonitor screen, Action<Rect?> end) { this.screen = screen; this.end = end; drag.Screen = screen.LocalSize; Cursor = new Cursor(StandardCursorType.Cross); }
            Point At(PointerEventArgs e) { Avalonia.Point p = e.GetPosition(this); return new Point(p.X, p.Y); }
            protected override void OnPointerPressed(PointerPressedEventArgs e) { e.Handled = true; if (e.GetCurrentPoint(this).Properties.IsRightButtonPressed) { end(null); return; } drag.Begin(At(e)); e.Pointer.Capture(this); InvalidateVisual(); }
            protected override void OnPointerMoved(PointerEventArgs e) { if (drag.Down) { drag.Move(At(e)); InvalidateVisual(); } }
            protected override void OnPointerReleased(PointerReleasedEventArgs e) { e.Handled = true; e.Pointer.Capture(null); if (!drag.End(At(e))) { InvalidateVisual(); return; } Rect a = drag.Area; end(new Rect(screen.Bounds.X + Math.Floor(a.X), screen.Bounds.Y + Math.Floor(a.Y), Math.Ceiling(a.Width), Math.Ceiling(a.Height))); }
            protected override void OnRender(System.Windows.Media.DrawingContext dc) { RegionDrawing.Draw(dc, drag.Screen, drag.Down ? drag.Area : Rect.Empty); }
        }
    }
}
