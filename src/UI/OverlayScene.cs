// What is drawn over the screen, and when. No windows here: positions are physical pixels, and each screen draws its own part.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    /// <summary>Finds a place for a text card: beside its target, on the screen, not over the target or other cards.</summary>
    public static class LabelPlacer
    {
        /// <summary>Beside, above or below. If the target fills the screen there is no free place: then low inside it.</summary>
        public static Rect Beside(Rect target, Size size, Rect screen, double gap, IEnumerable<Rect> avoid)
        {
            Rect t = Rect.Intersect(target, screen); if (t.IsEmpty) t = new Rect(Hold(target.X + target.Width / 2, screen.Left, screen.Right), Hold(target.Y + target.Height / 2, screen.Top, screen.Bottom), 0, 0);
            double cx = t.X + (t.Width - size.Width) / 2, cy = t.Y + (t.Height - size.Height) / 2;
            var tries = new List<Rect>
            {
                new Rect(new Point(cx, t.Top - gap - size.Height), size), new Rect(new Point(cx, t.Bottom + gap), size),
                new Rect(new Point(t.Right + gap, cy), size), new Rect(new Point(t.Left - gap - size.Width, cy), size),
                new Rect(new Point(t.Left, t.Top - gap - size.Height), size), new Rect(new Point(t.Left, t.Bottom + gap), size),
                new Rect(new Point(t.Right + gap, t.Top), size), new Rect(new Point(t.Left - gap - size.Width, t.Top), size)
            };
            return Best(tries, t, size, screen, avoid);
        }

        /// <summary>For an arrow: some distance away from the point, so that there is room for the arrow.</summary>
        public static Rect Away(Point p, Size size, Rect screen, double distance, IEnumerable<Rect> avoid)
        {
            double d = distance * 0.75, w = size.Width, h = size.Height; var tries = new List<Rect>
            {
                new Rect(new Point(p.X + d, p.Y - d - h), size), new Rect(new Point(p.X - d - w, p.Y - d - h), size), new Rect(new Point(p.X + d, p.Y + d), size), new Rect(new Point(p.X - d - w, p.Y + d), size),
                new Rect(new Point(p.X + distance, p.Y - h / 2), size), new Rect(new Point(p.X - distance - w, p.Y - h / 2), size), new Rect(new Point(p.X - w / 2, p.Y - distance - h), size), new Rect(new Point(p.X - w / 2, p.Y + distance), size)
            };
            double keep = distance / 3; return Best(tries, new Rect(p.X - keep, p.Y - keep, 2 * keep, 2 * keep), size, screen, avoid);
        }

        static Rect Best(List<Rect> tries, Rect target, Size size, Rect screen, IEnumerable<Rect> avoid)
        {
            var others = new List<Rect>(); if (avoid != null) foreach (Rect a in avoid) if (!a.IsEmpty) others.Add(a);
            // First as proposed, then pushed sideways onto the screen, then also over another card, but never over the target.
            foreach (Rect r in tries) if (Inside(r, screen) && !Hits(r, others)) return r;
            foreach (Rect r in tries) { Rect m = Into(r, screen); if (!Cuts(m, target) && Inside(m, screen) && !Hits(m, others)) return m; }
            foreach (Rect r in tries) { Rect m = Into(r, screen); if (!Cuts(m, target) && Inside(m, screen)) return m; }
            return Into(new Rect(new Point(screen.X + (screen.Width - size.Width) / 2, screen.Bottom - size.Height - 0.04 * screen.Height), size), screen);
        }

        static bool Hits(Rect r, List<Rect> l) { foreach (Rect o in l) if (Cuts(r, o)) return true; return false; }
        public static bool Cuts(Rect a, Rect b) { return a.Left < b.Right - 0.5 && b.Left < a.Right - 0.5 && a.Top < b.Bottom - 0.5 && b.Top < a.Bottom - 0.5; }
        static bool Inside(Rect r, Rect s) { return r.Left >= s.Left - 0.5 && r.Top >= s.Top - 0.5 && r.Right <= s.Right + 0.5 && r.Bottom <= s.Bottom + 0.5; }
        static double Hold(double v, double a, double b) { return Math.Max(a, Math.Min(b, v)); }
        public static Rect Into(Rect r, Rect s) { return new Rect(Math.Max(s.Left, Math.Min(s.Right - r.Width, r.X)), Math.Max(s.Top, Math.Min(s.Bottom - r.Height, r.Y)), r.Width, r.Height); }
    }

    /// <summary>The slightly bent way of the pointer.</summary>
    public struct GlidePath
    {
        public Point From, To, Bend;
        public GlidePath(Point from, Point to)
        {
            From = from; To = to; Vector v = to - from; double n = v.Length, bow = Math.Min(70, n * 0.13);
            // Always bows upwards, like something carried by air.
            Vector up = n < 1 ? new Vector() : new Vector(v.Y / n, -v.X / n); if (up.Y > 0 || up.Y == 0 && up.X < 0) up = -up;
            Bend = from + v / 2 + up * bow * 2;
        }
        public Point At(double t) { double a = (1 - t) * (1 - t), b = 2 * t * (1 - t), c = t * t; return new Point(a * From.X + b * Bend.X + c * To.X, a * From.Y + b * Bend.Y + c * To.Y); }
        /// <summary>Slow start, slow landing.</summary>
        public static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * t * (t * (6 * t - 15) + 10); }
    }

    public enum MarkKind { Ripple, Box, Circle, Arrow, Note }

    public sealed class Mark
    {
        public MarkKind Kind;
        public Rect Area;                 // target; for an arrow a zero-sized rectangle at its tip
        public string Text = "";
        public Rect Card = Rect.Empty;    // place of the text
        public UiMonitor Screen;
        public double Born, Life;         // ms
        public Point Tail;                // start of an arrow
        internal FormattedText Laid;
        public double DrawMs { get { return !Theme.Motion ? 0 : Kind == MarkKind.Circle ? 460 : Kind == MarkKind.Note ? Math.Min(700, 140 + Text.Length * 9) : Kind == MarkKind.Ripple ? Life : 300; } }
        public const double FadeMs = 240;
    }

    /// <summary>All drawings on all screens. Used by one thread.</summary>
    public sealed class OverlayScene
    {
        static readonly Color Ink = Color.FromRgb(9, 34, 34);
        readonly List<Mark> marks = new List<Mark>();
        bool pointer; GlidePath path; double flown, flight, gone = double.MaxValue;      // start, duration and end of the pointer
        const double Trail = 340, Linger = 1300, PointerFade = 260;
        const int MaxMarks = 40;

        public IList<Mark> Marks { get { return marks; } }
        public readonly NumberLayer Numbers = new NumberLayer();
        public bool HasPointer { get { return pointer; } }

        public void Glide(Point from, Point to, double ms, double now)
        {
            path = new GlidePath(from, to); flown = now; flight = Theme.Motion ? Math.Max(0, Math.Min(2000, ms)) : 0; gone = now + flight + Linger; pointer = true;
        }
        public void HidePointer(double now) { if (pointer) gone = Math.Min(gone, now); }
        public void Clear() { marks.Clear(); pointer = false; }

        public Mark Add(MarkKind kind, Rect area, string text, double ms, UiMonitor screen, Rect avoid, double now)
        {
            var m = new Mark { Kind = kind, Area = area, Text = (text ?? "").Trim(), Screen = screen, Born = now };
            m.Life = kind == MarkKind.Ripple ? (Theme.Motion ? 460 : 260) : Math.Max(600, Math.Min(60000, ms <= 0 ? 4000 : ms)) + m.DrawMs;
            double k = screen.Scale; var taken = new List<Rect>(); if (!avoid.IsEmpty) taken.Add(avoid);
            if (kind == MarkKind.Note) marks.RemoveAll(delegate(Mark o) { return o.Kind == MarkKind.Note && (area.IsEmpty ? o.Area.IsEmpty : o.Area == area); });     // a new note takes the place of the old one
            foreach (Mark o in marks) { if (!o.Card.IsEmpty) taken.Add(o.Card); if (o.Kind == MarkKind.Box || o.Kind == MarkKind.Circle) taken.Add(o.Area); }
            if (m.Text.Length > 0)
            {
                m.Laid = Lay(m); Size pad = Padding(m); var size = new Size(Math.Ceiling((m.Laid.WidthIncludingTrailingWhitespace + pad.Width) * k), Math.Ceiling((m.Laid.Height + pad.Height) * k));
                Rect safe = screen.Work; safe.Inflate(-8 * k, -8 * k);
                if (kind == MarkKind.Arrow) m.Card = LabelPlacer.Away(new Point(area.X, area.Y), size, safe, 92 * k, taken);
                else if (kind == MarkKind.Note && area.IsEmpty)
                {
                    double low = safe.Bottom - 16 * k; var r = new Rect(safe.X + (safe.Width - size.Width) / 2, low - size.Height, size.Width, size.Height);
                    if (!avoid.IsEmpty && LabelPlacer.Cuts(new Rect(r.X, r.Y - 12 * k, r.Width, r.Height + 24 * k), avoid)) r.Y = avoid.Top - 14 * k - r.Height;
                    m.Card = LabelPlacer.Into(r, safe);
                }
                else m.Card = LabelPlacer.Beside(Reach(m), size, safe, 8 * k, taken);
            }
            if (kind == MarkKind.Arrow) m.Tail = TailOf(m);
            marks.Add(m); if (marks.Count > MaxMarks) marks.RemoveAt(0);
            return m;
        }

        /// <summary>The target together with the line around it.</summary>
        static Rect Reach(Mark m)
        {
            Rect r = m.Area; double k = m.Screen.Scale;
            if (m.Kind == MarkKind.Box) r.Inflate(7 * k, 7 * k);
            else if (m.Kind == MarkKind.Circle) { Size s = CircleSize(r, k); r = new Rect(r.X + r.Width / 2 - s.Width - 4 * k, r.Y + r.Height / 2 - s.Height - 4 * k, 2 * s.Width + 8 * k, 2 * s.Height + 8 * k); }
            return r;
        }
        static Size CircleSize(Rect r, double k) { return new Size(Math.Max(20 * k, r.Width / 2 * 1.1 + 12 * k), Math.Max(18 * k, r.Height / 2 * 1.22 + 10 * k)); }

        static Point TailOf(Mark m)
        {
            double k = m.Screen.Scale; var tip = new Point(m.Area.X, m.Area.Y);
            if (m.Card.IsEmpty)
            {
                double d = 72 * k, x = tip.X + d < m.Screen.Work.Right ? d : -d, y = tip.Y - d > m.Screen.Work.Top ? -d : d; return new Point(tip.X + x, tip.Y + y);
            }
            Rect c = m.Card; var near = new Point(Math.Max(c.Left + Math.Min(24 * k, c.Width / 2), Math.Min(c.Right - Math.Min(24 * k, c.Width / 2), tip.X)), tip.Y < c.Top ? c.Top : tip.Y > c.Bottom ? c.Bottom : c.Y + c.Height / 2);
            if (tip.Y >= c.Top && tip.Y <= c.Bottom) near.X = tip.X < c.Left ? c.Left : c.Right;
            Vector v = tip - near; if (v.Length > 1) { v.Normalize(); near += v * 5 * k; }
            return near;
        }

        static Size Padding(Mark m) { return m.Kind == MarkKind.Note ? new Size(56, 24) : new Size(26, 15); }

        static FormattedText Lay(Mark m)
        {
            bool note = m.Kind == MarkKind.Note; string s = m.Text.Length > 1200 ? m.Text.Substring(0, 1200) + "…" : m.Text;
            var t = new FormattedText(s, Settings.Culture, FlowDirection.LeftToRight,
                new Typeface(Theme.TextFont, FontStyles.Normal, note ? FontWeights.Normal : FontWeights.SemiBold, FontStretches.Normal), note ? 15 : 14, Theme.Current["Ink"], m.Screen.Scale);
            t.MaxTextWidth = Math.Max(80, Math.Min(note ? 420 : 280, m.Screen.LocalSize.Width - 90)); t.LineHeight = note ? 22 : 20; t.MaxLineCount = note ? 14 : 4; t.Trimming = TextTrimming.WordEllipsis;
            return t;
        }

        /// <summary>Removes what is over. Returns the ms until the picture changes again: 0 = now, -1 = nothing left.</summary>
        public double Next(double now)
        {
            marks.RemoveAll(delegate(Mark m) { return now >= m.Born + m.Life; });
            if (pointer && now >= gone + PointerFade) pointer = false;
            double numbers = Numbers.Next(now); if (marks.Count == 0 && !pointer || numbers == 0) return numbers;
            double wait = numbers < 0 ? double.MaxValue : numbers;
            foreach (Mark m in marks) { double a = now - m.Born, fade = m.Life - Mark.FadeMs; if (m.Kind == MarkKind.Ripple || a < m.DrawMs + 200 || a >= fade) return 0; wait = Math.Min(wait, fade - a); }
            if (pointer) { if (now < flown + flight + Trail || now >= gone) return 0; wait = Math.Min(wait, gone - now); }
            return Math.Max(1, wait);
        }

        // ---- drawing -----------------------------------------------------------------------------------------------

        static double Out(double t) { t = Math.Max(0, Math.Min(1, t)); return 1 - (1 - t) * (1 - t) * (1 - t); }

        public void Draw(DrawingContext dc, UiMonitor s, double now)
        {
            Numbers.Draw(dc, s, now);
            foreach (Mark m in marks)
            {
                Rect all = Rect.Union(Reach(m), m.Card); if (m.Kind == MarkKind.Arrow) all.Union(m.Tail); all.Inflate(60 * s.Scale, 60 * s.Scale); if (m.Area.IsEmpty) all = m.Card;
                if (!all.IntersectsWith(s.Bounds)) continue;
                double age = now - m.Born, p = m.DrawMs <= 0 ? 1 : age / m.DrawMs, left = m.Life - age, fade = m.Kind == MarkKind.Ripple || !Theme.Motion ? 1 : Math.Max(0, Math.Min(1, left / Mark.FadeMs));
                if (fade < 1) dc.PushOpacity(fade);
                switch (m.Kind)
                {
                    case MarkKind.Ripple: DrawRipple(dc, s, m, Math.Max(0, Math.Min(1, age / m.Life))); break;
                    case MarkKind.Box: DrawBox(dc, s, m, Out(p)); break;
                    case MarkKind.Circle: DrawCircle(dc, s, m, GlidePath.Ease(p)); break;
                    case MarkKind.Arrow: DrawArrow(dc, s, m, Out(p)); break;
                }
                if (m.Laid != null && m.Screen.Bounds == s.Bounds)
                {
                    double late = m.Kind == MarkKind.Note || !Theme.Motion ? 0 : m.DrawMs * 0.45, c = Theme.Motion ? Out((age - late) / 200) : 1;
                    if (c > 0) { dc.PushOpacity(c); DrawCard(dc, s, m, p); dc.Pop(); }
                }
                if (fade < 1) dc.Pop();
            }
            if (pointer) DrawPointer(dc, s, now);
        }

        static Color Sun { get { return Theme.Current.Kind == ThemeKind.HighContrast ? Theme.Current.Sun : Color.FromRgb(255, 182, 55); } }
        static Brush Fill(Color c, double alpha) { var b = new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, alpha))), c.R, c.G, c.B)); b.Freeze(); return b; }

        /// <summary>A pen-like line with a dark edge, so it shows on white and on black alike.</summary>
        static void Ribbon(DrawingContext dc, IList<Point> pts, Func<double, double> width, double alpha)
        {
            if (pts.Count < 2) return;
            dc.DrawGeometry(Fill(Ink, 0.5 * alpha), null, Outline(pts, delegate(double u) { return width(u) + 2.6; })); dc.DrawGeometry(Fill(Sun, alpha), null, Outline(pts, width));
        }

        static Geometry Outline(IList<Point> p, Func<double, double> width)
        {
            int n = p.Count; var a = new Point[n]; var b = new Point[n];
            for (int i = 0; i < n; i++)
            {
                Vector d = p[Math.Min(n - 1, i + 1)] - p[Math.Max(0, i - 1)]; double l = d.Length; if (l > 0) d /= l;
                double w = width(i / (double)(n - 1)) / 2; a[i] = new Point(p[i].X - d.Y * w, p[i].Y + d.X * w); b[n - 1 - i] = new Point(p[i].X + d.Y * w, p[i].Y - d.X * w);
            }
            double end = width(1) / 2, start = width(0) / 2; var g = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(a[0], true, true); c.PolyLineTo(a, false, true); c.ArcTo(b[0], new Size(end, end), 0, false, SweepDirection.Counterclockwise, false, true);
                c.PolyLineTo(b, false, true); c.ArcTo(a[0], new Size(start, start), 0, false, SweepDirection.Counterclockwise, false, true);
            }
            g.Freeze(); return g;
        }

        static void DrawRipple(DrawingContext dc, UiMonitor s, Mark m, double p)
        {
            Point c = s.ToLocal(new Point(m.Area.X, m.Area.Y)); if (!Theme.Motion) p = 0.35;
            for (int i = 0; i < 2; i++)
            {
                double q = Math.Max(0, Math.Min(1, (p - i * 0.18) / 0.82)); if (q <= 0 || q >= 1) continue;
                double r = 5 + 25 * Out(q), a = (1 - q) * (1 - q * 0.4), w = 3.4 * (1 - q) + 0.6;
                dc.DrawEllipse(null, new Pen(Fill(Ink, 0.45 * a), w + 2.4), c, r, r); dc.DrawEllipse(null, new Pen(Fill(Sun, a), w), c, r, r);
            }
        }

        static void DrawBox(DrawingContext dc, UiMonitor s, Mark m, double p)
        {
            Rect r = s.ToLocal(m.Area); r.Inflate(4, 4); double k = Math.Min(8, Math.Min(r.Width, r.Height) / 2);
            var pts = new List<Point>(); double total = 2 * (r.Width + r.Height), step = Math.Max(3, total / 400);
            for (double d = 0; d <= total * p + 0.01; d += step) pts.Add(OnBox(r, k, d));
            if (p >= 1) { pts.Add(OnBox(r, k, 0)); pts.Add(OnBox(r, k, step)); }
            Ribbon(dc, pts, delegate { return 2.8; }, 1);
        }
        // A point after d units along a rounded rectangle, from the left of the top edge.
        static Point OnBox(Rect r, double k, double d)
        {
            double w = r.Width, h = r.Height, t = 2 * (w + h); d += k; d = d % t; Point p; Point c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2);
            if (d < w) p = new Point(r.Left + d, r.Top); else if (d < w + h) p = new Point(r.Right, r.Top + d - w); else if (d < 2 * w + h) p = new Point(r.Right - (d - w - h), r.Bottom); else p = new Point(r.Left, r.Bottom - (d - 2 * w - h));
            // Pull the corners in to an arc.
            double ix = Math.Max(0, Math.Abs(p.X - c.X) - (w / 2 - k)), iy = Math.Max(0, Math.Abs(p.Y - c.Y) - (h / 2 - k)), l = Math.Sqrt(ix * ix + iy * iy);
            if (ix > 0 && iy > 0 && l > 0) { double f = k / l; p.X = c.X + Math.Sign(p.X - c.X) * (w / 2 - k + ix * f); p.Y = c.Y + Math.Sign(p.Y - c.Y) * (h / 2 - k + iy * f); }
            return p;
        }

        static void DrawCircle(DrawingContext dc, UiMonitor s, Mark m, double p)
        {
            Size z = CircleSize(m.Area, m.Screen.Scale); Point c = s.ToLocal(new Point(m.Area.X + m.Area.Width / 2, m.Area.Y + m.Area.Height / 2)); double rx = z.Width / s.Scale, ry = z.Height / s.Scale;
            double seed = (m.Area.X * 7 + m.Area.Y * 13) % 6.28, turn = 2 * Math.PI * 1.07; var pts = new List<Point>(); int n = 120;
            for (int i = 0; i <= n * p; i++)
            {
                // A hand starts at the upper left, wobbles a little and does not meet its own start.
                double u = i / (double)n, a = -2.35 + turn * u, wob = 1 + 0.012 * Math.Sin(2 * a + seed) + 0.009 * Math.Sin(3 * a + 1.7 * seed), grow = 0.975 + 0.055 * u, co = Math.Cos(a), si = Math.Sin(a);
                pts.Add(new Point(c.X + rx * wob * grow * Math.Sign(co) * Math.Pow(Math.Abs(co), 0.88), c.Y + ry * wob * grow * Math.Sign(si) * Math.Pow(Math.Abs(si), 0.88)));
            }
            Ribbon(dc, pts, delegate(double u) { double v = u * p; return 1.5 + 2.4 * Math.Pow(Math.Max(0, Math.Sin(Math.PI * Math.Min(1, 0.06 + v * 0.9))), 0.5); }, 1);
        }

        static void DrawArrow(DrawingContext dc, UiMonitor s, Mark m, double p)
        {
            Point tip = s.ToLocal(new Point(m.Area.X, m.Area.Y)), from = s.ToLocal(m.Tail); Vector v = tip - from; double len = v.Length; if (len < 4) return;
            Vector side = new Vector(-v.Y, v.X) / len; if (side.Y > 0) side = -side; Point bend = from + v * 0.5 + side * Math.Min(34, len * 0.24), end = tip - v / len * 9;
            Func<double, Point> at = delegate(double t) { double a = (1 - t) * (1 - t), b = 2 * t * (1 - t), c = t * t; return new Point(a * from.X + b * bend.X + c * end.X, a * from.Y + b * bend.Y + c * end.Y); };
            var pts = new List<Point>(); for (int i = 0; i <= 40; i++) pts.Add(at(i / 40.0 * Math.Min(1, p * 1.25)));
            double h = Math.Max(0, Math.Min(1, (p - 0.7) / 0.3)); if (h < 0.2) h = 0;
            var head = new List<Point>();
            if (h > 0)
            {
                // Head in one stroke, open like a wing.
                Vector d = end - at(0.86); d.Normalize(); Vector q = new Vector(-d.Y, d.X); double l = 15 * h;
                Point a = end - d * l * 0.92 + q * l * 0.62, b = end - d * l * 0.92 - q * l * 0.62;
                for (int i = 0; i <= 10; i++) { double t = i / 10.0; head.Add(new Point((1 - t) * (1 - t) * a.X + 2 * t * (1 - t) * (a.X * 0.25 + end.X * 0.75 + d.X) + t * t * end.X, (1 - t) * (1 - t) * a.Y + 2 * t * (1 - t) * (a.Y * 0.25 + end.Y * 0.75 + d.Y) + t * t * end.Y)); }
                for (int i = 1; i <= 10; i++) { double t = i / 10.0; head.Add(new Point((1 - t) * (1 - t) * end.X + 2 * t * (1 - t) * (b.X * 0.25 + end.X * 0.75 + d.X) + t * t * b.X, (1 - t) * (1 - t) * end.Y + 2 * t * (1 - t) * (b.Y * 0.25 + end.Y * 0.75 + d.Y) + t * t * b.Y)); }
            }
            Func<double, double> shaft = delegate(double u) { return 1.6 + 2.2 * u; }, wing = delegate(double u) { return 2 + 1.9 * Math.Sin(Math.PI * u); };
            // Both edges first, so the head does not cut the shaft.
            dc.DrawGeometry(Fill(Ink, 0.5), null, Join(Outline(pts, delegate(double u) { return shaft(u) + 2.6; }), head.Count > 1 ? Outline(head, delegate(double u) { return wing(u) + 2.6; }) : null));
            dc.DrawGeometry(Fill(Sun, 1), null, Join(Outline(pts, shaft), head.Count > 1 ? Outline(head, wing) : null));
        }
        static Geometry Join(Geometry a, Geometry b) { if (b == null) return a; var g = Geometry.Combine(a, b, GeometryCombineMode.Union, null); g.Freeze(); return g; }

        static void DrawCard(DrawingContext dc, UiMonitor s, Mark m, double p)
        {
            Theme t = Theme.Current; Rect r = s.ToLocal(m.Card); bool note = m.Kind == MarkKind.Note; double round = note ? 14 : 10;
            if (t.Kind != ThemeKind.HighContrast) for (int i = 10; i >= 1; i--) { Rect g = r; g.Inflate(i, i); g.Y += 3; dc.DrawRoundedRectangle(Fill(Color.FromRgb(4, 16, 16), 0.017), null, g, round + i, round + i); }
            var edge = new Pen(t["Stroke"], 1); edge.Freeze(); dc.DrawRoundedRectangle(t["Card"], edge, r, round, round);
            if (note)
            {
                var g = new GlideShape(); GlideLine.Draw(dc, g, new Rect(r.X + 13, r.Y + 13, 23, 18), 2.4, 2.3, t.Air, t.Sun);
                int n = m.Laid.Text.Length, seen = (int)Math.Ceiling(n * Math.Max(0, Math.Min(1, p)));
                m.Laid.SetForegroundBrush(t["Ink"]); if (seen < n) m.Laid.SetForegroundBrush(Brushes.Transparent, seen, n - seen);
                dc.DrawText(m.Laid, new Point(r.X + 44, r.Y + 11));
            }
            else dc.DrawText(m.Laid, new Point(r.X + 13, r.Y + 7));
        }

        // Süzül's own pointer: a folded paper glider whose nose is the exact spot.
        static readonly Geometry body = Freeze("M 0,0 C 2.4,8.6 5,17.4 8.2,25.6 C 9.2,20.6 10.6,16.4 13.2,13.2 C 16.4,10.6 20.6,9.2 25.6,8.2 C 17.4,5 8.6,2.4 0,0 Z"), fold = Freeze("M 0,0 L 13.2,13.2 C 16.4,10.6 20.6,9.2 25.6,8.2 C 17.4,5 8.6,2.4 0,0 Z");
        static Geometry Freeze(string s) { Geometry g = Geometry.Parse(s); g.Freeze(); return g; }

        void DrawPointer(DrawingContext dc, UiMonitor s, double now)
        {
            double t = flight <= 0 ? 1 : Math.Max(0, Math.Min(1, (now - flown) / flight)), head = GlidePath.Ease(t), alpha = now < gone ? 1 : Math.Max(0, 1 - (now - gone) / PointerFade);
            Point at = path.At(head); if (!new Rect(s.Bounds.X - 80, s.Bounds.Y - 80, s.Bounds.Width + 160, s.Bounds.Height + 160).Contains(at) && !s.Bounds.Contains(path.From)) return;
            Point p = s.ToLocal(at); double len = (path.To - path.From).Length / s.Scale;
            if (flight > 0 && len > 12)
            {
                // The trail follows the nose and catches up after the landing.
                double after = Math.Max(0, now - flown - flight * 0.35), tail = GlidePath.Ease(after / (Trail + flight * 0.65)); if (tail > head) tail = head;
                if (head - tail > 0.01)
                {
                    var pts = new List<Point>(); for (int i = 0; i <= 36; i++) pts.Add(s.ToLocal(path.At(tail + (head - tail) * i / 36.0)));
                    double a = alpha * (1 - 0.35 * after / (Trail + flight)); dc.DrawGeometry(Fill(Ink, 0.16 * a), null, Outline(pts, delegate(double u) { return 1.5 + 8.5 * u * u; })); dc.DrawGeometry(Fill(Sun, 0.85 * a), null, Outline(pts, delegate(double u) { return 0.5 + 5 * u * u; }));
                }
            }
            double bank = Math.Sin(Math.PI * t) * Math.Max(-1, Math.Min(1, (path.To.X - path.From.X) / s.Scale / 260)) * 16;
            dc.PushOpacity(alpha); dc.PushTransform(new TranslateTransform(p.X, p.Y)); dc.PushTransform(new RotateTransform(bank));
            var rim = new Pen(Fill(Ink, 0.95), 1.7) { LineJoin = PenLineJoin.Round }; rim.Freeze();
            dc.PushTransform(new TranslateTransform(1, 2.4)); dc.DrawGeometry(null, new Pen(Fill(Ink, 0.14), 5) { LineJoin = PenLineJoin.Round }, body); dc.Pop();
            dc.DrawGeometry(Fill(Sun, 1), rim, body); dc.DrawGeometry(Fill(Color.FromRgb(255, 224, 158), Theme.Current.Kind == ThemeKind.HighContrast ? 0 : 1), null, fold); dc.DrawGeometry(null, rim, body);
            dc.Pop(); dc.Pop(); dc.Pop();
        }
    }
}
