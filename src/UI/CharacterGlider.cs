// "Süzülen": the line is wind. The ball rides it, and the line itself bends into whatever the ball needs, a laptop, a button, a window,
// a wave, a glass, a roll, a sign, and flows back when it is done.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    public class CharacterGlider : Character
    {
        const int Laptop = 0, Button = 1, Pane1 = 2, Breaker = 3, Glass = 4, Roll = 5, Sign = 6, Crayon = 7, Phones = 8, Ear = 9, Wing = 10, Rain = 11, Cloud = 12, Zs = 13, Count = 14;
        public override string Name { get { return "glider"; } }
        protected override bool FitsItself { get { return true; } }
        public CharacterGlider() { Things(Count); OneThing = true; EyeGap = 0.35; EyeW = 0.15; EyeH = 0.235; }

        protected override double Still(GlideAct a)
        {
            switch (a)
            {
                case GlideAct.Type: return 1.75; case GlideAct.Click: return 0.55; case GlideAct.Open: return 1.6; case GlideAct.Web: return 1.1; case GlideAct.Look: return 0.7; case GlideAct.Scroll: return 0.4; case GlideAct.Draw: return 1.9; case GlideAct.Media: return 0.34;
                case GlideAct.Think: return 0.55; case GlideAct.Ask: return 1.0; case GlideAct.Done: return 1.5; case GlideAct.Warn: return 0.62; case GlideAct.Error: return 0.85; case GlideAct.Sleep: return 3.4; case GlideAct.Work: return 0.9; default: return 1;
            }
        }

        // ---- the acts --------------------------------------------------------------------------------------------------

        const double Soaring = 1.45, Swipe = 1.35, Tap = 1.6, Loops = 3.6;
        static double Press(double t) { double c = Loop(t, Tap); return Part(c, 0.34, 0.45) * (1 - Part(c, 0.72, 1.02)); }
        static double Scan(double t) { return 11 * Math.Sin(t * 1.15); }
        static double Way(double c) { return Math.Pow(Clamp((c - 0.05) / 1.65), 0.8); }
        static double Back(double c) { return 1 - Part(c, 2.75, 3.5); }
        /// <summary>Where the pencil is: three loops from left to right. y up.</summary>
        static Point Tip(double p) { double a = p * 3 * Tau; return new Point(-31 + 33 * p - 4.4 * Math.Sin(a), 9.6 - 6.2 * Math.Cos(a)); }

        protected override void Ground(double[] l)
        {
            base.Ground(l); l[Wave] = act == GlideAct.Rest ? l[Wave] : 0;
            switch (act)
            {
                case GlideAct.Listen: l[Wave] = 0.3; break; case GlideAct.Think: l[Stream] = 1; l[Crest] = 4.2; l[Flat] = 0; l[Floor] = 5; break; case GlideAct.Work: l[Stream] = 1; l[Crest] = 5; l[Floor] = 6; break; case GlideAct.Media: l[Bass] = 2; break;
                case GlideAct.Ask: case GlideAct.Done: case GlideAct.Warn: case GlideAct.Error: break; case GlideAct.Sleep: l[Wave] = 0.15; l[Floor] = 10; break;
                default: l[Stream] = 1; l[Floor] = 5.4; break;
            }
        }
        protected override double Shaped(double u, double d, double b, double ends)
        {
            double y = 0;
            if (line[Stream] > 0.001) y -= line[Stream] * 1.7 * Math.Sin(Tau * (1.7 * u - flow)) * ends * (1 - Bell(d / 36));
            if (line[Crest] > 0.001) y -= line[Crest] * Bell(b / 13.5) * Math.Min(1, ends * 1.6);
            if (line[Bass] > 0.001) { double q = Math.Abs(d); y -= line[Bass] * Math.Cos(q * 0.17 - clock * 4.6) * ends * Soft((q - 9) / 11) * Math.Exp(-q / 70); }
            return y;
        }
        protected override double WaitBump(int which, double t, double d) { return which == 4 ? 4 * Part(t, 0.05, 0.4) * (1 - Part(t, 2.4, 2.8)) * (Bell(d / 11) - 0.5 * Bell(d / 30)) : 0; }

        protected override void Perform(GlideAct a, double t)
        {
            double[] p = goal;
            switch (a)
            {
                case GlideAct.Listen:
                {
                    // A hand behind the ear.
                    double e = heard, s = Math.Sin(t * 1.2) * stir * (1 - e); p[R] = 7.6 + 0.6 * e; p[Tilt] = 7 + 5 * e + 2 * s; p[LookX] = 0.2; p[LookY] = -0.35; p[Wide] = 1 + 0.12 * e; if (t > 0.04) Use(Ear, t); break;
                }
                case GlideAct.Think:
                {
                    // A piece of the line lifts off and becomes the wing it hangs from.
                    double q = t * Soaring, c = Math.Cos(q), up = Part(t, 0, 0.3); p[X] = Math.Min(19, Beside - 17.5) * Math.Sin(q); p[H] = up * (4.6 + 3 * c); p[R] = 7 * (1 - 0.06 * c); p[Tilt] = 12 * c; p[LookX] = 0.5 * c; p[LookY] = -0.7; Use(Wing); break;
                }
                case GlideAct.Work:
                {
                    double w = WorkWay(t); p[R] = 6.8; p[Tilt] = 10 * w; p[LookX] = Math.Max(-1, Math.Min(1, 1.7 * w)) * 0.95; p[LookY] = 0.05; p[Q] = -0.05 * Math.Abs(w); break;
                }
                case GlideAct.Type:
                {
                    double c = Loop(t, 2.9), on = Part(c, 0.22, 0.36) * (1 - Part(c, 2.3, 2.45)), l = Math.Max(0, Math.Sin(t * 15)) * on, r = Math.Max(0, -Math.Sin(t * 15)) * on, see = Part(c, 2.35, 2.55) * (1 - Part(c, 2.8, 2.9)); Use(Laptop, t);
                    p[X] = -14.5; p[H] = 0.4 * (l + r); p[Q] = 0.03 * (l + r); p[Tilt] = 5 * (1 - see); p[LookX] = Mix(0.95, 0.1, see); p[LookY] = Mix(-0.15 + 0.1 * Math.Sin(t * 1.9), 0, see); Hands(-2.9, -5.9 - 3.5 * l, Part(t, 0.12, 0.3), 2.6, -5.9 - 3.5 * r, Part(t, 0.12, 0.3)); break;
                }
                case GlideAct.Click:
                {
                    double down = Press(t); Use(Button, down); p[X] = -17; p[H] = 4.6 * (1 - down); p[Q] = 0.13 * down - 0.04 * (1 - down); p[Tilt] = 3 + 7 * down; p[LookX] = 0.9; p[LookY] = 0.45; p[Dent] = 0.7 * down;
                    Point tail = Tail(down); Hand(tail.X, tail.Y, Part(t, 0.08, 0.28)); break;
                }
                case GlideAct.Open:
                {
                    // It pulls a window out of the line and sits down on it.
                    double up = Part(t, 0.42, 0.85), fly = Clamp((t - 0.42) / 0.43), see = Part(t, 1.0, 1.3) * (1 - Part(t, 40, 41)), s = Math.Sin((t - 1) * 1.2) * see; Use(Pane1, Part(t, 0.22, 0.45));
                    p[X] = Mix(-26, 0, up) + 12 * (1 - Part(t, 0, 0.22)); p[R] = Mix(8, 6.4, up); p[H] = 15.4 * up + 5 * Math.Sin(Math.PI * fly); p[Q] = -0.12 * Math.Sin(Math.PI * fly) + 0.12 * Part(t, 0.2, 0.34) * (1 - Part(t, 0.38, 0.48)) + 0.2 * Ring(t - 0.86, 15, 6) * Part(t, 0.82, 0.9);
                    p[LookX] = Mix(0.9, 0.7 * s, up); p[LookY] = Mix(-0.35, 0.2 * see, up); p[Tilt] = 4 * s; Hand(Mix(-16, -14, up), -15.4 * Part(t, 0.02, 0.24), Part(t, 0.05, 0.15) * (1 - Part(t, 0.36, 0.5))); break;
                }
                case GlideAct.Web:
                {
                    double s = Math.Sin(t * 1.9), c = Math.Cos(t * 1.9), y = 4.2 + 1.3 * c; Use(Breaker, 6 * c, t); p[X] = Math.Min(17.5, Beside - 17.5) + 1.8 * s; p[H] = y; p[R] = 7; p[Tilt] = -9 - 5 * c; p[LookX] = 0.95; p[LookY] = -0.05; p[Q] = 0.04 * s;
                    double f = Part(t, 0.1, 0.32), cy = -(7.5 + y); Hands(p[X] - 8.6, cy + 0.6 - 1.8 * c, f, p[X] + 9.6, cy + 1.6 + 1.8 * c, f); break;
                }
                case GlideAct.Look:
                {
                    // Through the glass one eye is big.
                    double s = Scan(t), v = Math.Cos(t * 1.15); Use(Glass, s, v); p[X] = s - 5.4; p[LookX] = 0.5; p[LookY] = 0.05; p[Tilt] = 4 * v; p[H] = 0.5 * Math.Abs(Math.Sin(t * 5)) * Math.Abs(v); p[Lens] = 1; Hand(s + 13.8, -2.6, Part(t, 0.1, 0.3)); break;
                }
                case GlideAct.Scroll:
                {
                    double c = Loop(t, Swipe), up = Part(c, 0.12, 0.5) * (1 - Part(c, 0.72, 1.2)), away = Part(c, 0.55, 0.7) * (1 - Part(c, 1.05, 1.22)); Use(Roll, (Math.Floor(t / Swipe) + Part(c, 0.12, 0.62)) * 12);
                    p[X] = -13; p[H] = 1.4 * up; p[Q] = -0.06 * up; p[Tilt] = 3 + 3 * up; p[LookX] = 0.95; p[LookY] = Mix(0.35, -0.6, up); Hand(3.6 - 6 * away, -7 - 9.5 * up, Part(t, 0.15, 0.3)); break;
                }
                case GlideAct.Draw:
                {
                    double c = Loop(t, Loops), go = Way(c) * Back(c), happy = Part(c, 1.75, 1.9) * (1 - Part(c, 2.55, 2.75)); Point q = Tip(go); Use(Crayon, go, c < 2.75 ? Way(c) : 1, Part(c, 2.5, 3.05), 0);
                    p[X] = -7.4 + 32.5 * go; p[H] = Hop(c, 1.85, 2.25, 3.5); p[LookX] = Mix(-0.9, 0, happy); p[LookY] = Mix(-0.2 + 0.03 * (9.6 - q.Y), 0, happy); p[Tilt] = -5 * (1 - happy); p[Smile] = happy; Point h = Grip(q); Hand(h.X, h.Y, Part(t, 0.04, 0.2)); break;
                }
                case GlideAct.Media:
                {
                    double b = Math.Sin(t * 4.6); Use(Phones); p[H] = 1.4 * Math.Abs(b); p[Q] = 0.09 * (1 - Math.Abs(b)) - 0.02; p[Tilt] = 9 * b; p[Smile] = Part(t, 0.1, 0.3); p[LookX] = 0.2 * b; break;
                }
                case GlideAct.Ask:
                {
                    // The line grows a sign, and the ball holds on to its post.
                    double calm = 1 - Part(t, 6.8, 7.8), c = Loop(t, 3.4), up = Hop(c, 1.6, 2.1, 1) * calm; Use(Sign, t, calm); p[H] = 2 * up; p[Q] = -0.05 * up; p[LookX] = 0.15 + 0.7 * Part(t, 0.15, 0.3) * (1 - Part(t, 0.75, 0.95)); p[LookY] = -0.5 * Part(t, 0.15, 0.3) * (1 - Part(t, 0.75, 0.95)); Hand(14.6 - 1.2, -7.4 - 1.4 * up, Part(t, 0.12, 0.32)); break;
                }
                case GlideAct.Done:
                {
                    double f = Clamp((t - 0.16) / 0.46), g = Clamp((t - 0.72) / 0.3), s = t - 0.62; p[H] = 13 * 4 * f * (1 - f) + 3.4 * 4 * g * (1 - g);
                    p[Q] = 0.2 * Part(t, 0, 0.12) * (1 - Part(t, 0.13, 0.2)) - 0.12 * Math.Abs(1 - 2 * f) * Part(f, 0, 0.12) * (1 - Part(f, 0.86, 1)) + (s > 0 ? Part(s, 0, 0.05) * 0.24 * Ring(s, 17, 7) : 0); p[Dent] = K(t, 0, 0, .14, .5, .2, 0, .58, 0, .66, 1, .8, 0);
                    p[Smile] = Part(t, 0.1, 0.22) * (1 - Part(t, 1.7, 1.85)); p[LookY] = -0.2; break;
                }
                case GlideAct.Warn:
                {
                    double c = Loop(t, 2.7), last = t >= 5.4 ? 1 : 0, hit = c > 0.72 && last == 0 ? Math.Exp(-(c - 0.72) * 7) : 0, see = last > 0 ? 0 : Part(c, 0.08, 0.26) * (1 - Part(c, 0.66, 0.74)); Use(Rain, last > 0 ? 9 : (c - 0.2) / 0.52, last > 0 ? 9 : (c - 0.72) / 0.25);
                    p[Q] = 0.06 + 0.09 * hit; p[Dent] = 0.35 * hit; p[LookX] = 0.1 * (1 - last); p[LookY] = Mix(0.05, -0.5, see); p[Eye] = 1 - 0.85 * hit; p[Sad] = 1; break;
                }
                case GlideAct.Error:
                {
                    double calm = 1 - Part(t, 4.6, 5.6); Use(Cloud, 1.2 * Math.Sin(t * 0.8) * calm, t); p[Q] = 0.12 + 0.015 * Math.Sin(t * 1.6) * calm; p[LookX] = -0.1; p[LookY] = 0.05; p[Eye] = 0.9; p[Sad] = 1; p[Dent] = 0.3; break;
                }
                case GlideAct.Sleep:
                {
                    // The line sags into a hammock.
                    double calm = 1 - Part(t, 26, 29), b = Math.Sin(t * 1.35) * calm; p[R] = 7; p[Q] = 0.07 - 0.045 * b * Part(t, 0.4, 1); p[Nap] = Part(t, 0.1, 0.4); p[LookY] = 0.25; p[LookX] = 0.1; p[Tilt] = 6; p[Dent] = 1.7 * Part(t, 0, 0.5); if (t > 0.6) Use(Zs, t > 27 ? 0.42 : Frac((t - 0.6) / 3.3)); break;
                }
            }
        }

        // The pointer lies on the button with its tip; the hand has the end of it.
        const double ArrowTurn = 143, ArrowSize = 1.3;
        static Point ArrowTip(double down) { return new Point(11.5, -(8.5 - 4.5 * down) - 1.6 - 3.4 * (1 - down)); }
        static Point Tail(double down) { Point p = ArrowTip(down); double a = ArrowTurn * Math.PI / 180, x = 7 * ArrowSize, y = 15 * ArrowSize; return new Point(p.X + x * Math.Cos(a) - y * Math.Sin(a), p.Y + x * Math.Sin(a) + y * Math.Cos(a)); }
        // The hand is at two thirds of the pencil. y down from here on.
        static readonly Vector pencil = new Vector(0.84, -0.54);
        static Point Grip(Point tip) { return new Point(tip.X, -tip.Y) + pencil * 12; }

        // ---- outlines the line bends into: units of the stage, y up ------------------------------------------------------

        sealed class Trace
        {
            public readonly List<Point> P = new List<Point>();
            public Trace To(double x, double y) { P.Add(new Point(x, y)); return this; }
            /// <summary>A corner at b on the way to c, rounded.</summary>
            public Trace Corner(double bx, double by, double cx, double cy, double r)
            {
                Point a = P[P.Count - 1]; double l1 = Math.Sqrt((bx - a.X) * (bx - a.X) + (by - a.Y) * (by - a.Y)), l2 = Math.Sqrt((cx - bx) * (cx - bx) + (cy - by) * (cy - by)); if (l1 < 0.01 || l2 < 0.01) return To(bx, by);
                double q = Math.Min(r, Math.Min(l1, l2) * 0.5); var s = new Point(bx + (a.X - bx) / l1 * q, by + (a.Y - by) / l1 * q); var e = new Point(bx + (cx - bx) / l2 * q, by + (cy - by) / l2 * q);
                for (int i = 0; i <= 5; i++) { double t = i / 5.0; To((1 - t) * (1 - t) * s.X + 2 * t * (1 - t) * bx + t * t * e.X, (1 - t) * (1 - t) * s.Y + 2 * t * (1 - t) * by + t * t * e.Y); }
                return this;
            }
            public Trace Curve(double x1, double y1, double x2, double y2, double x3, double y3)
            {
                Point a = P[P.Count - 1]; for (int i = 1; i <= 14; i++) { double t = i / 14.0, n = 1 - t; To(n * n * n * a.X + 3 * n * n * t * x1 + 3 * n * t * t * x2 + t * t * t * x3, n * n * n * a.Y + 3 * n * n * t * y1 + 3 * n * t * t * y2 + t * t * t * y3); } return this;
            }
            public Trace Arc(double cx, double cy, double r, double from, double to) { int n = Math.Max(4, (int)(Math.Abs(to - from) / 0.2)); for (int i = 0; i <= n; i++) { double a = Mix(from, to, i / (double)n); To(cx + r * Math.Cos(a), cy + r * Math.Sin(a)); } return this; }
        }

        const double PostX = 14.6, GlassX = 3.8, GlassY = 13.5, GlassR = 6.6;
        Trace Outline(int thing, out double at)
        {
            double[] s = state[thing]; at = 0; var o = new Trace();
            switch (thing)
            {
                case Laptop: return o.To(-10, 0).Corner(-8.5, 2.6, 7, 2.6, 1.2).Corner(7, 2.6, 10.4, 18.4, 1).Corner(10.4, 18.4, 29, 18.4, 2.6).Corner(29, 18.4, 25.6, 2.6, 2.6).Corner(25.6, 2.6, 28, 0, 1.5).To(31, 0);
                case Button: { double h = 8.5 - 4.5 * s[0]; return o.To(0, 0).Corner(2, 0, 2, h, 1.5).Corner(2, h, 22, h, 3).Corner(22, h, 22, 0, 3).Corner(22, 0, 25, 0, 1.5).To(26, 0); }
                case Pane1: return o.To(-16, 0).Corner(-14, 0, -14, 14.5, 1.5).Corner(-14, 14.5, 14, 14.5, 3).Corner(14, 14.5, 14, 0, 3).Corner(14, 0, 16, 0, 1.5).To(17, 0);
                case Breaker: { double w = 0.12 * s[0]; return o.To(-38, 0).Curve(-29, 0, -25, 21, -12, 22 + w).Curve(-3, 22.5 + w, 2, 17, 0.5, 11.5).Curve(-2.5, 16.5, -11, 16, -11, 10).Curve(-11, 3.4, -2, 2.4, 6, 1.8).Curve(14, 1.2, 20, 0, 32, 0); }
                case Glass: { at = s[0]; const double from = -0.95; return o.To(4, 0).Corner(15, 0, GlassX + GlassR * Math.Cos(from), GlassY + GlassR * Math.Sin(from), 2).Arc(GlassX, GlassY, GlassR, from, from + Tau).Corner(15, 0, 22, 0, 2).To(22, 0); }
                case Sign:
                {
                    double t = s[0], c = Loop(t, 3.4), wag = (0.07 * Math.Sin((c - 1.6) * 12) * (c > 1.6 ? Math.Exp(-(c - 1.6) * 2.6) : 0)) * s[1] + 0.05, h0 = 11.6, h1 = 29.6, w = 8.8; at = PostX + 4 * (1 - Soft(t / 0.32)); o.To(-6, 0).Corner(0, 0, 0, h0, 2).To(0, h0);
                    o.Corner(-w, h0, -w, h1, 3).Corner(-w, h1, w, h1, 3).Corner(w, h1, w, h0, 3).Corner(w, h0, 0, h0, 3).To(0, h0).To(0, 2).Corner(0, 0, 9, 0, 2).To(9, 0);
                    for (int i = 0; i < o.P.Count; i++) { Point q = o.P[i]; double f = wag * Clamp(q.Y / 6); o.P[i] = new Point(q.X * Math.Cos(f) + q.Y * Math.Sin(f), q.Y * Math.Cos(f) - q.X * Math.Sin(f)); } return o;
                }
            }
            return null;
        }

        static List<Point> Even(List<Point> p, int n)
        {
            var len = new double[p.Count]; for (int i = 1; i < p.Count; i++) len[i] = len[i - 1] + (p[i] - p[i - 1]).Length;
            var o = new List<Point>(n + 1); int j = 1; double all = len[p.Count - 1];
            for (int i = 0; i <= n; i++) { double s = all * i / n; while (j < p.Count - 1 && len[j] < s) j++; double d = len[j] - len[j - 1]; o.Add(d < 1e-9 ? p[j] : p[j - 1] + (p[j] - p[j - 1]) * ((s - len[j - 1]) / d)); }
            return o;
        }

        // ---- painting --------------------------------------------------------------------------------------------------

        List<Point> bend; int bent; double bentAt, grown;                   // the outline of this picture in pixels

        void Bend()
        {
            bend = null; bent = -1; for (int i = Laptop; i <= Sign; i++) if (i != Roll && amount[i] > 0.004) bent = i; if (bent < 0) return;
            grown = Math.Max(0, Math.Min(1.04, amount[bent])) * Fit; Trace o = Outline(bent, out bentAt); bend = Even(o.P, 84); double a = bend[0].X, b = bend[bend.Count - 1].X;
            for (int i = 0; i < bend.Count; i++)
            {
                double bx = Mix(a, b, i / (bend.Count - 1.0)), x = Mix(bx, bend[i].X, grown), low = LineUnder(bentAt + Math.Max(a, Math.Min(b, bend[i].X))); bend[i] = new Point(Math.Min(Area.Right - 1.3, PixelX(bentAt + x)), Mix(LineUnder(bentAt + bx), low - bend[i].Y * k, grown));
            }
        }

        /// <summary>The whole line as one shape: a thin ribbon from end to end, through the outline of the thing.</summary>
        protected override void DrawLine(DrawingContext dc)
        {
            if (bend == null || bent < 0 || amount[bent] <= 0.004) { base.DrawLine(dc); return; }
            // The free line on both sides as two bands, and between them the outline: a ribbon of few pieces, round where it turns.
            Rect box = Area; double a = Clamp((bend[0].X - box.Left) / box.Width), b = Clamp((bend[bend.Count - 1].X - box.Left) / box.Width), hw = Weight / 2, inner = 1.18 * Math.Max(0.85, k), g = Clamp(grown * 1.4); Brush ink = B(LineColor);
            double lap = 1 / box.Width;                       // they overlap a little, else a hair of the card shows between two smooth edges
            if (a > 0.02) dc.DrawGeometry(ink, null, Band(0, Math.Min(1, a + lap), Weight)); if (b < 0.98) dc.DrawGeometry(ink, null, Band(Math.Max(0, b - lap), 1, Weight));
            var p = new List<Point>(); var h = new List<double>(); int n = bend.Count - 1;
            for (int i = 0; i <= n; i++)
            {
                double q = i / (double)n, f = Math.Min(1, Math.Min(q, 1 - q) * 14) * g, w = Mix(hw * TaperAt(Mix(bend[0].X, bend[n].X, q)), inner, f);
                if (i > 0 && i < n && Math.Abs(w - h[h.Count - 1]) < 0.06 && Turn(p[p.Count - 1], bend[i], bend[i + 1]) < 0.03) continue; p.Add(bend[i]); h.Add(w);
            }
            var s = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (StreamGeometryContext c = s.Open())
                for (int i = 1; i < p.Count; i++)
                {
                    Vector d = p[i] - p[i - 1]; double l = d.Length; if (l < 1e-6) continue; d /= l; var m = new Vector(-d.Y, d.X); double r0 = h[i - 1], r1 = h[i];
                    c.BeginFigure(p[i - 1] + m * r0, true, true); c.LineTo(p[i] + m * r1, false, false); if (i < p.Count - 1 && Turn(p[i - 1], p[i], p[i + 1]) > Round) c.ArcTo(p[i] - m * r1, new Size(r1, r1), 0, false, SweepDirection.Counterclockwise, false, false); else c.LineTo(p[i] - m * r1, false, false); c.LineTo(p[i - 1] - m * r0, false, false);
                }
            s.Freeze(); dc.DrawGeometry(ink, null, s);
        }
        /// <summary>From this turn on two pieces of the ribbon get a round joint. Drawn much bigger than on the bar, smaller gaps show too.</summary>
        protected virtual double Round { get { return 0.12; } }
        static double Turn(Point a, Point b, Point c) { Vector x = b - a, y = c - b; double l = x.Length * y.Length; return l < 1e-9 ? 0 : Math.Abs(x.X * y.Y - x.Y * y.X) / l + (x * y < 0 ? 1 : 0); }

        /// <summary>A place on the thing the line has become: units from its own origin, y up.</summary>
        Point At(double x, double y) { return new Point(bentAt + x, (LineUnder(bentAt + x) - LineUnder(0)) / k + 1.5 / k - y * grown); }
        Geometry Poly(params double[] xy) { var v = new double[xy.Length]; for (int i = 0; i < xy.Length; i += 2) { Point q = At(xy[i], xy[i + 1]); v[i] = q.X; v[i + 1] = q.Y; } return Shape2(true, v); }
        void Mark(DrawingContext dc, Color c, double weight, double x, double y, double length) { if (length < 0.3) return; Point a = At(x, y), b = At(x + length, y); dc.DrawLine(P(c, Math.Max(weight, 1.6 / k)), a, b); }

        // What the bent line encloses lies behind it.
        protected override void Behind(DrawingContext dc)
        {
            Bend(); if (amount[Crayon] > 0.02) Stroke(dc); if (amount[Cloud] > 0.02) Clouds(dc);
            if (bent < 0 || grown < 0.25 || bent == Glass) return; double[] s = state[bent]; double show = Clamp(grown * 1.6 - 0.4);
            var v = new List<double>(); foreach (Point q in bend) { Point z = ToPixels.Transform(q); v.Add(z.X); v.Add(z.Y); }
            if (bent == Breaker) { double end = v[v.Count - 2], from = v[0]; for (int i = 24; i >= 0; i--) { double x = Mix(from, end, i / 24.0); v.Add(x); v.Add((LineUnder(x) - LineUnder(0)) / k + 1.5 / k); } }       // closed along the line, not by a straight cut
            dc.DrawGeometry(B(bent == Sign ? LineColor : Pane), null, Shape2(true, v.ToArray()));
            if (bent == Laptop)
            {
                dc.DrawGeometry(B(LineColor), null, Poly(-9.5, 0, -8.5, 2.6, 25.6, 2.6, 28, 0)); bool low = Area.Height < 36; int rows = low ? 2 : 3; double gap = low ? 5 : 4.1;
                double all = s[0] / 0.8 + 0.25, row = Math.Floor(all), part = all - row, first = Math.Max(0, row - rows + 1), slide = row >= rows ? 1 - Soft(part / 0.25) : 0;
                for (int i = 0; i < rows; i++)
                {
                    double n = first + i; if (n > row) break; double y = (low ? 12.8 : 14.2) - gap * (i + slide); if (y > 15.6) continue; double full = 7.5 + 4 * Math.Abs(Math.Sin(n * 2.3 + 1)), sx = 7 + (y - 2.6) * 0.215 + 3; Mark(dc, OnPane, 2, sx, y, show * (n < row ? full : full * Clamp(part * 1.2)));
                }
            }
            if (bent == Button && s[0] > 0.03) { double q = s[0], h = 8.5 - 4.5 * q; Point c = At(12, h / 2); dc.DrawRoundedRectangle(B(Sun), null, new Rect(c.X - 9.4 * q, c.Y - Math.Max(0.6, h / 2 * q), 18.8 * q, Math.Max(1.2, h * q)), 1.2, 1.2); }
            if (bent == Pane1)
            {
                dc.DrawGeometry(B(LineColor), null, Poly(-13, 14.5, 13, 14.5, 14, 13, 14, 10.8, -14, 10.8, -14, 13)); double d = s[0]; Mark(dc, OnPane, 2, -9.6, 7.1, 9 * d); Mark(dc, OnPane, 2, -9.6, 3.2, 6 * d);
                if (d > 0.05) { Point c = At(7, 5.2); dc.DrawRoundedRectangle(B(OnPane), null, new Rect(c.X - 3.2 * d, c.Y - 3 * d, 6.4 * d, 6 * d), 1, 1); }
            }
        }

        protected override void Middle(DrawingContext dc)
        {
            double f;
            if ((f = amount[Roll]) > 0.02)
            {
                double g = Math.Max(0.02, f), run = state[Roll][0], top = -21 * g, half = 8.5 * Math.Min(1, g), first = Math.Floor(run / 4.2); dc.DrawRectangle(B(LineColor), null, new Rect(13.5 - half, top, 2 * half, -top)); dc.PushClip(new RectangleGeometry(new Rect(13.5 - half, top + 3.6, 2 * half, Math.Max(0, -top - 7.6))));
                for (int i = 0; i < 6; i++) { double n = first + i, y = top + 5 + i * 4.2 - (run - first * 4.2); double l = Frac(n * 0.382) < 0.35 ? 5.6 : Frac(n * 0.382) < 0.7 ? 10.4 : 8.2; dc.DrawLine(P(Gap, 1.8), new Point(8.2, y), new Point(8.2 + l, y)); } dc.Pop();
                foreach (double y in new[] { top, -2.5 * g }) dc.DrawRoundedRectangle(B(LineColor), P(Gap, 1.1 / k), new Rect(13.5 - 14 * g, y - 2.6 * g, 28 * g, 5.2 * g), 2.6 * g, 2.6 * g);
            }
            if (bent == Sign && grown > 0.3)
            {
                double s = Clamp(grown * 1.6 - 0.4), w = 2.6 * s; var g = new StreamGeometry(); using (StreamGeometryContext x = g.Open()) { x.BeginFigure(At(-2, 24.4), false, false); x.BezierTo(At(-1.4, 28), At(5.4, 27.6), At(4.4, 23.2), true, true); x.BezierTo(At(3.8, 21), At(1.2, 21), At(1.1, 18.6), true, true); } g.Freeze();
                dc.DrawGeometry(null, P(Gap, w), g); dc.DrawEllipse(B(Gap), null, At(0.9, 15), w * 0.62, w * 0.62);
            }
            if ((f = amount[Breaker]) > 0.02)
            {
                // The board under the ball.
                double t = state[Breaker][1], n = Soft((t - 0.1) / 0.16) * f; if (n > 0.05) { var o = new Point(Ball.X, Ball.Y + Rad * SY + 1.3); dc.PushTransform(new RotateTransform(5 + state[Breaker][0], o.X, o.Y)); dc.PushTransform(new MatrixTransform(n, 0, 0, n, o.X, o.Y)); dc.DrawGeometry(B(LineColor), P(Gap, 2.2 / k), board); dc.DrawGeometry(B(LineColor), null, board); dc.Pop(); dc.Pop(); }
            }
            if ((f = amount[Wing]) > 0.02)
            {
                double a = pose[Tilt] * Math.PI / 180, span = Mix(8, 15.5, f), up = 13.6 * f, bow = 4.4 * f; var along = new Vector(Math.Cos(a), Math.Sin(a)); var down = new Vector(-along.Y, along.X); Point c = Ball - down * up; double high = c.Y - bow * 0.5 - 1.6; if (high < Roof) c.Y += Roof - high;
                Point l = c - along * span + down * bow, r = c + along * span + down * bow; double cord = Math.Max(1.3, 1.3 / k);
                dc.DrawLine(P(LineColor, cord), l + along * 2.4, Ball - along * Rad * 0.82 - down * Rad * 0.45); dc.DrawLine(P(LineColor, cord), r - along * 2.4, Ball + along * Rad * 0.82 - down * Rad * 0.45);
                var s = new StreamGeometry(); using (StreamGeometryContext x = s.Open()) { x.BeginFigure(l, true, true); x.QuadraticBezierTo(c - down * (bow + 3.2), r, true, true); x.QuadraticBezierTo(c - down * (bow - 3.4), l, true, true); } s.Freeze(); dc.DrawGeometry(B(LineColor), P(LineColor, 0.8), s);
            }
            if ((f = amount[Rain]) > 0.02) { double q = state[Rain][0], head = Ball.Y - Rad * SY; if (q > 0 && q < 1) Drop(dc, Ball.X + 1, Mix(Roof + 4, head - 1.5, q * q), f * Soft(q / 0.25)); Splash(dc, state[Rain][1]); }
            if ((f = amount[Zs]) > 0.02) Zed(dc, state[Zs][0]);
        }
        static readonly Geometry board = Parse("M -13,-0.9 Q 0,1.6 14.5,-3 Q 3,3.4 -4,2.6 Q -11,1.8 -13,-0.9 Z");

        // Three loops of one line; afterwards they sink back into the wind.
        void Stroke(DrawingContext dc)
        {
            double[] s = state[Crayon]; double go = s[1], flat = s[2], w = 2.5 * (1 - Part(flat, 0.7, 1)) * Clamp(amount[Crayon]); int n = (int)(go * 90); if (n < 2 || w < 0.3) return; var g = new StreamGeometry();
            using (StreamGeometryContext x = g.Open()) for (int i = 0; i <= n; i++) { Point q = Tip(go * i / n); var z = new Point(q.X, Surface(q.X) - q.Y * (1 - flat)); if (i == 0) x.BeginFigure(z, false, false); else x.LineTo(z, true, true); }
            g.Freeze(); dc.DrawGeometry(null, P(Sun, w), g);
        }

        void Clouds(DrawingContext dc)
        {
            double f = Clamp(amount[Cloud]), t = state[Cloud][1], x = Ball.X + 1 + state[Cloud][0], y = Math.Max(Roof + 6.6, Ball.Y - 18.5) - 5 * (1 - f);
            for (int i = 0; i < 2; i++) { double q = Frac((t + 0.55) / 1.7 + i * 0.5), began = t - q * 1.7; if (began > 4.2) continue; double dx = (i == 0 ? -1 : 1) * 12.6, end = Surface(Ball.X + dx) - 3; Drop(dc, Ball.X + dx, Mix(y + 3, end, q * q), f * 0.8 * Soft(q / 0.2) * (1 - Soft((q - 0.9) / 0.1))); }
            dc.PushTransform(new MatrixTransform(f, 0, 0, f, x, y)); dc.DrawGeometry(B(Pane), P(Air, Math.Max(1.7, 1.6 / k)), cloud); dc.Pop();
        }
        static readonly Geometry cloud = MakeCloud();
        static Geometry MakeCloud()
        {
            var g = new GeometryGroup { FillRule = FillRule.Nonzero }; g.Children.Add(new EllipseGeometry(new Point(-6.4, 1), 5, 3.8)); g.Children.Add(new EllipseGeometry(new Point(0, -1.2), 6.4, 5)); g.Children.Add(new EllipseGeometry(new Point(7, 1.2), 4.8, 3.6)); Geometry one = g.GetOutlinedPathGeometry(); one.Freeze(); return one;
        }

        protected override void OnHead(DrawingContext dc, bool front)
        {
            double f = amount[Phones]; if (front && f > 0.02)
            {
                double hx = Rad * SX + 0.7, hy = Rad * SY + 1.8 * f, w = 4.8 * Math.Min(1.1, f), h = 8.6 * Math.Min(1.1, f); var s = new StreamGeometry(); using (StreamGeometryContext x = s.Open()) { x.BeginFigure(new Point(-hx, 0), false, false); x.ArcTo(new Point(hx, 0), new Size(hx, hy), 0, true, SweepDirection.Clockwise, true, true); } s.Freeze();
                dc.DrawGeometry(null, P(Gap, 4.2), s); dc.DrawGeometry(null, P(Air, 2.2), s); for (int i = -1; i <= 1; i += 2) dc.DrawRoundedRectangle(B(Air), P(Gap, 1.1 / k), new Rect(i * hx - w / 2, -h / 2 + 0.8, w, h), 2.2, 2.2);
            }
        }

        // The eye behind the glass is drawn with the glass.
        protected override bool LensEye(int side, double lens, ref double x, ref double y, ref double w, ref double h, ref double open) { if (side < 0) x -= 0.14 * Rad * lens; return side < 0 || lens < 0.5; }

        static Geometry Bow(double x, double y, double r, int side)
        {
            var s = new StreamGeometry(); using (StreamGeometryContext c = s.Open()) { c.BeginFigure(new Point(x, y - r), false, false); c.QuadraticBezierTo(new Point(x + side * r * 0.95, y), new Point(x, y + r), true, true); } s.Freeze(); return s;
        }

        protected override void Front(DrawingContext dc)
        {
            double f;
            if (bent == Button && grown > 0.02) { Point q = ArrowTip(state[Button][0]); double z = ArrowSize * Math.Min(1.05, grown); dc.PushTransform(new TranslateTransform(q.X, q.Y * Fit)); dc.PushTransform(new RotateTransform(ArrowTurn)); dc.PushTransform(new ScaleTransform(z, z)); dc.DrawGeometry(B(Air), P(Gap, 2.2), Arrow); dc.DrawGeometry(B(Air), P(Air, 0.5), Arrow); dc.Pop(); dc.Pop(); dc.Pop(); }
            if ((f = amount[Crayon]) > 0.02)
            {
                Point q = Tip(state[Crayon][0]), tip = new Point(q.X, -q.Y + Surface(q.X)); double z = Clamp(f), len = 18 * z; Vector d = pencil; d.Normalize(); var n = new Vector(-d.Y, d.X) * 2.3 * z; Point neck = tip + d * 5.4 * z, end = tip + d * len;
                Geometry g = Shape2(true, tip.X, tip.Y, neck.X + n.X, neck.Y + n.Y, end.X + n.X, end.Y + n.Y, end.X - n.X, end.Y - n.Y, neck.X - n.X, neck.Y - n.Y); dc.DrawGeometry(B(Air), P(Gap, 2.2 / k), g); dc.DrawGeometry(B(Air), P(Air, 0.5), g);
            }
            if ((f = amount[Ear]) > 0.02)
            {
                double e = heard, t = state[Ear][0], a = pose[Tilt] * Math.PI / 180, ex = Ball.X + (Rad + 1.9 + 1.1 * e) * Math.Cos(a), ey = Ball.Y + (Rad + 1.9) * Math.Sin(a) - 1.2; Geometry s = Bow(ex - 1.2, ey, 4.4 * f, 1); dc.PushTransform(new RotateTransform(pose[Tilt] - 14, ex, ey)); dc.DrawGeometry(null, P(Gap, 5.6), s); dc.DrawGeometry(null, P(Sun, 3.6), s); dc.Pop();
                // The voice comes in from the side, well above the line.
                for (int i = 0; i < 2; i++) { double q = 1 - Frac(t * 1.15 + i * 0.5), size = f * Clamp(e * 3) * Soft(q / 0.25) * Soft((1 - q) / 0.2); if (size < 0.15) continue; double x = ex + 6 + 10 * q, y = Math.Min(ey - 1, Surface(x) - 9); dc.DrawGeometry(null, P(Air, 2 * Math.Min(1, size * 1.4)), Bow(x, y, (3 + 2.2 * q) * size, -1)); }
            }
            if (bent == Glass && grown > 0.02)
            {
                var c = At(GlassX, GlassY); double g = Math.Min(1.05, grown), r = GlassR * g, w = Math.Max(2.3, 1.7 / k), rim = 1.1 / k; dc.DrawEllipse(B(Sun), P(Gap, w + 2 * rim), c, r, r); dc.DrawEllipse(null, P(LineColor, w), c, r, r); double o = Openness, ew = 2.35 * g, eh = Math.Max(0.6, 3.5 * o) * g;
                dc.DrawEllipse(B(EyeColor), null, new Point(c.X + 0.9 * state[Glass][1] * g, c.Y), ew * (1 + 0.2 * (1 - o)), eh);
            }
        }
    }
}
