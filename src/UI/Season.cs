// The New Year hat. From 15 December to 6 January whoever rides the line wears it, also the plain ball, and now and then a little snow falls.
// Drawn here once, for every character and every size; its tip is soft, so it lags behind, swings and falls over when there is no room above.
using System;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    static class Season
    {
        /// <summary>For tests and pictures.</summary>
        internal static Func<DateTime> Today = delegate { return DateTime.Now; };
        public static bool Holidays(DateTime d) { return d.Month == 12 && d.Day >= 15 || d.Month == 1 && d.Day <= 6; }
        public static bool Hat { get { string s = Settings.Current.Hat; return s == "always" || s != "off" && Holidays(Today()); } }

        /// <summary>With the hat on, the waiting line lies so many pixels lower: a small ball stands high, and the hat needs room.</summary>
        public static double Lower(double height) { return Hat ? Math.Max(2, 4.6 - 0.13 * Math.Max(0, height - 30)) : 0; }
        public static Brush B(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    }

    sealed class SantaHat
    {
        const double Resting = 46;
        double bend = Resting, speed; Point last; bool known;
        /// <summary>Middle of the ball in the picture drawn last.</summary>
        public Point At;

        /// <summary>The tip follows the ball like a soft weight. False when it hangs still. droop: 0 to 1, for sad and sleepy moments.</summary>
        public bool Step(double dt, double droop)
        {
            if (dt <= 0) return false; double vx = known ? (At.X - last.X) / dt : 0, vy = known ? (At.Y - last.Y) / dt : 0; last = At; known = true;
            if (Math.Abs(vx) > 900 || Math.Abs(vy) > 900) vx = vy = 0;                       // it began anew at the other end of the line
            double to = Resting + 34 * droop - 104 * Math.Tanh(Math.Max(0, vx) / 80) + 26 * Math.Tanh(Math.Max(0, -vx) / 80) + (vy < 0 ? 44 : -40) * Math.Tanh(Math.Abs(vy) / 90) * (bend < 0 ? -1 : 1);
            for (int n = (int)Math.Ceiling(dt / 0.01), i = 0; i < n; i++) { double s = dt / n; speed += (190 * (to - bend) - 9.5 * speed) * s; bend += speed * s; }
            bend = Math.Max(-120, Math.Min(125, bend)); return Math.Abs(to - bend) > 0.8 || Math.Abs(speed) > 6;
        }
        public void Rest() { bend = Resting; speed = 0; known = false; }
        public void From(SantaHat old) { bend = old.bend; speed = old.speed; At = last = old.At; known = false; }

        /// <summary>On a ball around the origin. above: from its middle to the highest place that may be drawn on, px: size of a pixel, up: how far it looks up; the brim gives way to the eyes.</summary>
        public void Draw(DrawingContext dc, Theme t, double r, double above, double px, double up)
        {
            if (r < 1.6 * px) return; bool plain = t.Kind == ThemeKind.HighContrast, light = t.Kind == ThemeKind.Light, tiny = r < 5 * px;
            double ball = Math.Max(0.25 * r, 1.25 * px), brim = Math.Max(0.17 * r, 0.8 * px), y = -(tiny ? 0.72 : 0.82 + 0.1 * up) * r, half = (tiny ? 0.86 : 0.7 - 0.08 * up) * r, length = (tiny ? 1.5 : 1.42) * r, a = bend;
            // No room: the tip falls over to the side it leans to, and at last the hat is pressed a little.
            double most = above - ball - 0.3 * px, fold = 0; if (Top(y, length, a, 0) > most)
            {
                double low = 0; fold = 1; for (int i = 0; i < 9; i++) { double f = (low + fold) / 2; if (Top(y, length, a, f) > most) low = f; else fold = f; }
                double over = Top(y, length, a, fold) - most; if (over > 0) length = Math.Max(0.7 * r, length - over * 3);
            }
            Point mid = Mid(y, length, a, fold), tip = Tip(mid, length, a, fold); Vector side = tip - new Point(0, y); if (side.Length < 0.01) side = new Vector(0, -1); side.Normalize(); side = new Vector(-side.Y, side.X); double wide = half * 0.92;
            var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(new Point(-wide, y), true, true); c.QuadraticBezierTo(mid - side * wide * 0.62 + (tip - mid) * (a > 0 ? 0.1 : -0.12), tip, true, true);
                c.QuadraticBezierTo(mid + side * wide * 0.62 + (tip - mid) * (a > 0 ? -0.12 : 0.1), new Point(wide, y), true, true);
            }
            g.Freeze(); Color red = plain ? t.Ink : light ? Color.FromRgb(0xD4, 0x33, 0x2B) : Color.FromRgb(0xEE, 0x4B, 0x40), white = plain ? t.Card : Colors.White; Brush fur = Season.B(light && tiny ? Color.FromRgb(0xD6, 0xE1, 0xDE) : white);
            var edge = new Pen(Season.B(red), 0.5 * px) { LineJoin = PenLineJoin.Round }; edge.Freeze(); dc.DrawGeometry(Season.B(red), edge, g);
            // On a white card white fur needs an outline, but on the small ball that would hide it: there it is tinted. In high contrast it is cut out and outlined.
            Pen line = null; if (light && !tiny || plain) { line = new Pen(Season.B(plain ? t.Ink : Color.FromRgb(0xAF, 0xC0, 0xBC)), (plain ? 1 : 0.7) * px); line.Freeze(); }
            var band = new StreamGeometry(); using (StreamGeometryContext c = band.Open())
            {
                double sag = 0.1 * r; c.BeginFigure(new Point(-half, y - brim), true, true); c.QuadraticBezierTo(new Point(0, y - brim - sag), new Point(half, y - brim), true, true); c.ArcTo(new Point(half, y + brim), new Size(brim, brim), 0, false, SweepDirection.Clockwise, true, true);
                c.QuadraticBezierTo(new Point(0, y + brim - sag), new Point(-half, y + brim), true, true); c.ArcTo(new Point(-half, y - brim), new Size(brim, brim), 0, false, SweepDirection.Clockwise, true, true);
            }
            band.Freeze(); dc.DrawGeometry(fur, line, band); dc.DrawEllipse(light && tiny ? Season.B(Color.FromRgb(0xB4, 0xC8, 0xC3)) : fur, line, tip, ball, ball);
        }
        static Point To(double x, double y, double length, double angle) { double a = angle * Math.PI / 180; return new Point(x + length * Math.Sin(a), y - length * Math.Cos(a)); }
        // Two soft halves: the lower one leans a little, the upper one more, but never down into the face. Folded, both lie to the side.
        static Point Mid(double y, double length, double a, double fold) { double b = 0.3 * a; return To(0, y, length * 0.5, b + ((a < 0 ? -74 : 74) - b) * fold); }
        static Point Tip(Point mid, double length, double a, double fold) { double b = Math.Max(-108, Math.Min(108, 1.45 * a)); return To(mid.X, mid.Y, length * 0.5, b + ((a < 0 ? -102 : 102) - b) * fold); }
        static double Top(double y, double length, double a, double fold) { Point m = Mid(y, length, a, fold); return -Math.Min(m.Y, Tip(m, length, a, fold).Y); }
    }

    /// <summary>A few flakes that fall on the line and melt there.</summary>
    sealed class Snowfall
    {
        public const double Seconds = 3.1; const double Fall = 1.75, Melt = 0.35;
        // Place on the line, when it starts, size in pixels, how far it sways.
        static readonly double[][] flakes = { new[] { 0.16, 0.15, 1.15, 2.2 }, new[] { 0.31, 0.75, 1.4, -2.8 }, new[] { 0.46, 0.0, 1.2, 2.6 }, new[] { 0.58, 0.95, 1.05, -2 }, new[] { 0.88, 0.45, 1.3, -2.4 } };
        double t = -1; int round;
        public bool On { get { return t >= 0; } }
        public void Begin() { if (t < 0) { t = 0; round++; } }
        public void Stop() { t = -1; }
        public bool Step(double dt) { if (t < 0) return false; t += dt; if (t > Seconds) t = -1; return true; }

        public void Draw(DrawingContext dc, Theme th, Rect box, Func<double, double> line)
        {
            if (t < 0) return; Color c = th.Kind == ThemeKind.Light ? Color.FromRgb(0x6F, 0xA6, 0xB4) : th.Kind == ThemeKind.Dark ? Color.FromRgb(0xE9, 0xF5, 0xF7) : th.Ink;
            foreach (double[] f in flakes)
            {
                double q = (t - f[1]) / Fall; if (q <= 0) continue; double u = Math.Max(0.06, Math.Min(0.94, f[0] + 0.05 * Math.Sin(round * 2.4 + f[1] * 9))), ground = line(u) - 1.6, x = box.Left + u * box.Width, r = f[2];
                if (q < 1) { double y = box.Top + r + 0.5 + (ground - r - box.Top - r) * q; dc.DrawEllipse(Fade(c, Math.Min(1, q / 0.12)), null, new Point(x + f[3] * Math.Sin(q * 5), y), r, r); }
                else { double m = (t - f[1] - Fall) / Melt; if (m < 1) dc.DrawEllipse(Fade(c, 1 - m), null, new Point(x + f[3] * Math.Sin(5), ground), r * (1 + 0.8 * m), r * 0.6 * (1 - 0.6 * m)); }
            }
        }
        static Brush Fade(Color c, double k) { c.A = (byte)(235 * k); return Season.B(c); }
    }
}
