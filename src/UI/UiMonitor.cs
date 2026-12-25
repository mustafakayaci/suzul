// A screen as the interface needs it. Windows counts in pixels; a Mac counts in points, and Scale is 1 there.
using System;
using System.Collections.Generic;
using System.Windows;

namespace Suzul
{
    /// <summary>A screen in physical pixels.</summary>
    public sealed class UiMonitor
    {
        public string Device = "";
        public Rect Bounds, Work;
        public double Scale = 1;
        public bool Primary;

        /// <summary>The screen that holds the point, else the nearest one.</summary>
        public static UiMonitor At(IList<UiMonitor> all, Point p)
        {
            UiMonitor best = null; double near = double.MaxValue;
            foreach (UiMonitor m in all)
            {
                double dx = Math.Max(Math.Max(m.Bounds.Left - p.X, 0), p.X - (m.Bounds.Right - 1)), dy = Math.Max(Math.Max(m.Bounds.Top - p.Y, 0), p.Y - (m.Bounds.Bottom - 1)), d = dx * dx + dy * dy;
                if (d < near) { near = d; best = m; }
            }
            return best;
        }

        /// <summary>Physical screen pixels to units inside a window that covers this screen.</summary>
        public Point ToLocal(Point p) { return new Point((p.X - Bounds.X) / Scale, (p.Y - Bounds.Y) / Scale); }
        public Rect ToLocal(Rect r) { return new Rect(ToLocal(r.TopLeft), new Size(r.Width / Scale, r.Height / Scale)); }
        public Size LocalSize { get { return new Size(Bounds.Width / Scale, Bounds.Height / Scale); } }
    }
}
