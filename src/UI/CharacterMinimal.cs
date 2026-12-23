// "Sade": one ball and one thing in its hand. The ball is Sun, everything it holds is cut from the same Air as the line, one silhouette
// each, details are cut out of it.
using System;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    public sealed class CharacterMinimal : Character
    {
        const int Laptop = 0, Cursor = 1, Frame = 2, Globe = 3, Glass = 4, Paper = 5, Pencil = 6, Phones = 7, Sound = 8, Card = 9, Tail = 10, Rain = 11, Zs = 12, Ink = 13, Count = 14;
        public override string Name { get { return "minimal"; } }
        public CharacterMinimal() { Things(Count); EyeGap = 0.335; EyeW = 0.14; EyeH = 0.245; EyeY = -0.1; }

        protected override double Still(GlideAct a)
        {
            switch (a)
            {
                case GlideAct.Type: return 0.52; case GlideAct.Click: return 0.55; case GlideAct.Open: return 1.2; case GlideAct.Look: return 0.6; case GlideAct.Scroll: return 0.45; case GlideAct.Draw: return 1.15; case GlideAct.Think: return 1.3; case GlideAct.Done: return 1.4;
                case GlideAct.Warn: return 0.62; case GlideAct.Error: return 1.65; case GlideAct.Sleep: return 3.4; case GlideAct.Work: return 0.9; case GlideAct.Ask: return 0.9; case GlideAct.Media: return 0.65; default: return 1;
            }
        }

        protected override void Ground(double[] l)
        {
            base.Ground(l); l[Floor] = act == GlideAct.Rest || act == GlideAct.Listen || act == GlideAct.Work ? l[Floor] : act == GlideAct.Error ? 13 : act == GlideAct.Warn ? 8 : 6;
            if (act == GlideAct.Error) l[Sag] = 1.1; if (act == GlideAct.Media) l[Bass] = 1; if (act == GlideAct.Done) l[Lift] = 0.25; if (act == GlideAct.Sleep) l[Flat] = 0.3;
        }
        protected override double Shaped(double u, double d, double b, double ends) { return line[Bass] < 0.01 ? 0 : 1.5 * line[Bass] * Beat(clock) * Math.Cos(b * 0.094) * Bell(b / 62) * ends; }
        static double Beat(double t) { double f = Frac(t * 1.55); return Math.Exp(-5 * f) * Soft(f / 0.12); }

        // Written in ball radii; the base counts in eighths of it.
        const double Unit = 8;
        void At(double x, double y, double power) { Hand(x * Unit, y * Unit, power); }
        void Side(double x) { goal[X] = x * Unit; }
        void Up(double y) { goal[H] = y * Unit; }
        void Big(double r) { goal[R] = r * Unit; }

        protected override void Perform(GlideAct a, double t)
        {
            double[] p = goal;
            switch (a)
            {
                case GlideAct.Listen: { double s = Math.Sin(t * 1.1) * stir; p[LookX] = 0.5; p[LookY] = -0.35; p[Tilt] = 9 + 3 * s + 3 * heard; p[Q] = -0.05 * heard; Side(0.12 * heard); Use(Sound, heard); break; }
                case GlideAct.Think:
                {
                    // It flies an ellipse, and the way it flew stays in the air for a while.
                    double q = 1.6 * t + 0.9, c = Math.Cos(q), up = Part(t, 0, 0.35); Side(2.6 * Math.Sin(q) - 2.6 * Math.Sin(0.9) * (1 - Part(t, 0, 0.6))); Up((1.0 + 0.8 * c) * up); Big(0.82 - 0.1 * c); p[LookX] = 0.5 * c; p[LookY] = -0.7; p[Tilt] = 10 * c; Use(Tail, q, Part(t, 0.1, 0.5)); break;
                }
                case GlideAct.Work: { double w = WorkWay(t); Big(0.88); p[LookX] = Math.Max(-1, Math.Min(1, 1.7 * w)) * 0.9; p[LookY] = 0; p[Tilt] = 10 * w; p[Q] = -0.05 * Math.Abs(w); break; }
                case GlideAct.Type:
                {
                    double c = Loop(t, 2.7), on = Part(c, 0.2, 0.34) * (1 - Part(c, 1.95, 2.1)), w = t * 18, l = Math.Max(0, Math.Sin(w)) * on, r = Math.Max(0, -Math.Sin(w)) * on, f = Part(t, 0.08, 0.28); Use(Laptop, 0);
                    Side(-1.15); p[LookX] = 0.75; p[LookY] = Mix(-0.15, 0.3, on); p[Tilt] = 5; p[Q] = 0.035 * (l + r); Hands(0.45 * Unit, (-0.72 - 0.42 * l) * Unit, f, 1.05 * Unit, (-0.72 - 0.42 * r) * Unit, f); break;
                }
                case GlideAct.Click:
                {
                    double c = Loop(t, 1.6), d = Part(c, 0.29, 0.40) - Part(c, 0.62, 0.86), up = Part(c, 0.05, 0.24) * (1 - Part(c, 0.29, 0.38)), v = d - up * 0.7; Use(Cursor, v, (c - 0.38) / 0.45);
                    Side(-0.95); p[LookX] = 0.75; p[LookY] = 0.1 + 0.25 * d - 0.35 * up; p[Q] = 0.15 * d - 0.07 * up; p[Tilt] = 8 * d - 4 * up; p[Dent] = 0.7 * d; At(1.35 + 0.1 * v, -0.62 + 0.4 * v * 0.6 - 0.1, Part(t, 0.08, 0.26)); break;
                }
                case GlideAct.Open:
                {
                    double o = K(t, .04, 0, .27, 1.1, .4, .97, .5, 1), see = Math.Sin((t - 1.4) * 0.9) * Part(t, 1.4, 1.9); Use(Frame, o); Side(-1.5); p[LookX] = Mix(0.75, 0.45 * see, Part(t, 1.1, 1.4)); p[LookY] = 0.35 - 0.6 * Math.Min(1, o) * (1 - Part(t, 1.1, 1.4)) - 0.3 * Part(t, 1.1, 1.4); p[Q] = K(t, 0, .1, .2, -.12, .42, .08, .6, 0); p[Tilt] = 3;
                    p[Smile] = Part(t, 0.55, 0.7) * (1 - Part(t, 1.2, 1.35)); At(-0.22, -0.4 - 1.75 * o, Part(t, 0, 0.1) * (1 - Part(t, 0.72, 0.9))); break;
                }
                case GlideAct.Web:
                {
                    double q = t * 1.5; p[X] = 9 * Math.Sin(q); Use(Globe, p[X] / 9.2, p[X]); Up(2.28 * Part(t, 0, 0.26)); Big(Math.Max(0.68, 5 / k / Unit)); p[Tilt] = -7 * Math.Cos(q); p[LookX] = 0.6 * Math.Cos(q); p[LookY] = 0.25; p[X] -= 1.1 * Math.Cos(q); break;
                }
                case GlideAct.Look:
                {
                    double q = t * 1.25; Side(-0.35 + 0.75 * Math.Sin(q)); p[LookX] = 0.1; p[LookY] = 0.05; p[Tilt] = 6 * Math.Cos(q); p[Lens] = 1; Use(Glass, 0.3 * Math.Cos(q)); double x = goal[X] / Unit; At(x + 2.2, -0.36, Part(t, 0.08, 0.26)); break;
                }
                case GlideAct.Scroll:
                {
                    double c = t / 1.15, n = Math.Floor(c), f = c - n, pull = Part(f, 0.12, 0.5), y = f < 0.55 ? pull : 1 - Part(f, 0.6, 0.98); Use(Paper, n + pull); Side(-1.2); p[LookX] = 0.75; p[LookY] = 0.35 - 0.7 * y; p[Q] = -0.05 * y + 0.03; At(0.42, -0.75 - 0.95 * y, Part(t, 0.06, 0.24)); break;
                }
                case GlideAct.Draw:
                {
                    // One firm stroke along the line itself.
                    double c = Loop(t, 2.9), go = Part(c, -0.15, 1.2), back = Part(c, 2.1, 2.75), lift = Part(c, 1.25, 1.45) * (1 - Part(c, 2.75, 2.9)), reach = Math.Max(38 / k, 40), tip = -reach * 0.72 + reach * (go - back); Use(Pencil, tip, lift); Use(Ink, -reach * 0.72 + reach * Part(0, -0.15, 1.2), c < 2.1 ? -reach * 0.72 + reach * go : reach * 0.28, 1 - Part(c, 2.0, 2.6));
                    p[X] = tip - 11; p[LookX] = 0.75; p[LookY] = 0.45 - 0.5 * lift; p[Tilt] = 6 * (1 - lift); p[Smile] = Part(c, 1.4, 1.55) * (1 - Part(c, 2.0, 2.1)); Hand(tip + 4.1, -9.8 - 3.6 * lift + 0.3 * Math.Sin(t * 17) * go * (1 - back), Part(t, 0.04, 0.2)); break;
                }
                case GlideAct.Media: { double b = t * 1.55, hit = Beat(t), sway = Math.Sin(Math.PI * b); Use(Phones); p[Q] = 0.14 * hit; p[Tilt] = 9 * sway; p[Smile] = Part(t, 0.08, 0.25); p[LookY] = 0.1; p[LookX] = 0.12 * sway; break; }
                case GlideAct.Ask:
                {
                    double calm = 1 - Part(t, 6.8, 7.8), s = Math.Sin(t * 1.7) * calm, first = Part(t, 0.12, 0.28) * (1 - Part(t, 0.8, 1.0)); Use(Card, s); Side(-0.35); p[LookX] = 0.2 + 0.25 * Math.Sin(t * 0.9) * calm + 0.5 * first; p[LookY] = -0.1 - 0.35 * first; p[Tilt] = -3; At(0.95, -1.02 - 0.05 * s, Part(t, 0.06, 0.25)); break;
                }
                case GlideAct.Done:
                {
                    double u = t - 0.2; p[Smile] = Part(t, 0.12, 0.24) * (1 - Part(t, 1.6, 1.75));
                    if (u < 0) p[Q] = 0.28 * Part(t, 0, 0.18); else if (u < 0.52) { double s = u / 0.52; Up(1.75 * 4 * s * (1 - s)); p[Q] = Mix(0.28, -0.18, Part(u, 0, 0.1)) * (1 - Part(u, 0.14, 0.34)) - 0.12 * Part(u, 0.4, 0.52); p[Tilt] = 10 * Math.Sin(Tau * s); }
                    else { double s = u - 0.52; p[Q] = 0.3 * Ring(s, 15, 6) * Part(s, -0.04, 0.05) - 0.12 * (1 - Part(s, 0, 0.05)); p[Dent] = 1.1 * Ring(s, 17, 5) * Part(s, 0, 0.04); }
                    if (u < 0) p[Dent] = 0.4 * p[Q] / 0.28; else if (u < 0.52) p[Dent] = 0.4 * Ring(u, 24, 9); break;
                }
                case GlideAct.Warn:
                {
                    // One drop, of all places. Then it looks at you: something is missing, not lost.
                    double c = Loop(t, 2.7), last = t >= 5.4 ? 1 : 0, hit = last > 0 || c < 0.72 ? 0 : Math.Exp(-(c - 0.72) * 7), see = last > 0 ? 0 : Part(c, 0.05, 0.22) * (1 - Part(c, 0.64, 0.72)); Use(Rain, last > 0 ? 9 : (c - 0.18) / 0.54, last > 0 ? 9 : (c - 0.72) / 0.25, 0);
                    p[Q] = 0.03 + 0.14 * hit; p[Eye] = 1 - Part(c, 0.68, 0.74) * (1 - Part(c, 0.95, 1.1)) * (1 - last); p[LookY] = -0.75 * see; p[LookX] = 0; p[Tilt] = -4 * (1 - see); p[Dent] = 0.5 * hit; break;
                }
                case GlideAct.Error:
                {
                    // The line sags, three drops one after the other, and it lets its lids hang.
                    double calm = t >= 5.6 ? 0 : 1, c = t < 4.4 ? Loop(t, 2.2) : 9, n = Math.Min(2, Math.Floor(c / 0.45)), q = c > 1.4 ? 9 : (c - 0.45 * n) / 0.45; Use(Rain, q, 9, n - 1); p[Q] = 0.08 + 0.02 * Math.Sin(t * 1.4) * calm; p[Nap] = Part(t, 0.02, 0.2); p[Sad] = 1; p[LookY] = 0.4; p[LookX] = -0.1; p[Tilt] = -2; Big(0.94); break;
                }
                case GlideAct.Sleep:
                {
                    double calm = 1 - Part(t, 26, 29), b = Math.Sin(t * 1.35) * calm; Big(0.86); p[Nap] = Part(t, 0.05, 0.35); p[Q] = 0.13 + 0.05 * b * Part(t, 0.3, 0.9); p[Dent] = 0.5 - 0.12 * b; p[LookY] = 0.3; p[LookX] = 0.1; p[Tilt] = 5; if (t > 0.6) Use(Zs, t > 27 ? 0.42 : Frac((t - 0.6) / 3.3)); break;
                }
            }
        }

        // ---- the things, in ball radii -----------------------------------------------------------------------------------

        protected override void Behind(DrawingContext dc) { if (amount[Tail] > 0.02) Path(dc); }

        // The last 220 degrees of the ellipse, thinner and thinner.
        void Path(DrawingContext dc)
        {
            double q = state[Tail][0], show = state[Tail][1] * Clamp(amount[Tail]), len = 220 * Math.PI / 180 * show; if (len < 0.2) return; const int n = 40; var a = new Point[n + 1]; var b = new Point[n + 1]; double cx = Ball.X - 2.6 * Unit * Math.Sin(q), cy = Ball.Y + 0.8 * Unit * Math.Cos(q);      // it always ends at the ball, also while that is still on its way up
            for (int i = 0; i <= n; i++)
            {
                double z = i / (double)n, w = q - 0.18 - len * z, x = cx + 2.6 * Unit * Math.Sin(w), y = cy - 0.8 * Unit * Math.Cos(w), t = 0.15 * Unit * Math.Pow(1 - z, 0.7); var v = new Vector(2.6 * Math.Cos(w), 0.8 * Math.Sin(w)); v.Normalize(); y = Math.Max(Roof + 1, y); a[i] = new Point(x - v.Y * t, y + v.X * t); b[n - i] = new Point(x + v.Y * t, y - v.X * t);
            }
            var g = new StreamGeometry { FillRule = FillRule.Nonzero }; using (StreamGeometryContext c = g.Open()) { c.BeginFigure(a[0], true, true); c.PolyLineTo(a, false, true); c.PolyLineTo(b, false, true); } g.Freeze(); dc.DrawGeometry(B(Air), null, g);
        }

        protected override void Middle(DrawingContext dc)
        {
            if (amount[Ink] > 0.02 && state[Ink][1] - state[Ink][0] > 1) Drawn(dc);
            dc.PushTransform(new ScaleTransform(Unit, Unit)); foreach (int i in new[] { Laptop, Frame, Globe, Paper, Card }) if (amount[i] > 0.02) Thing(dc, i); dc.Pop();
            if (amount[Rain] > 0.02) { double[] s = state[Rain]; double q = s[0], head = Ball.Y - Rad * SY; if (q > 0 && q < 1) Drop(dc, Ball.X + 4.6 * s[2], Mix(Roof + 4, head - 1 + 1.5 * Math.Abs(s[2]), q * q), Clamp(amount[Rain]) * Soft(q / 0.25) * (s[2] == 0 ? 1.05 : 0.95)); Splash(dc, s[1]); }
            if (amount[Zs] > 0.02) Zed(dc, state[Zs][0]);
        }
        protected override void Front(DrawingContext dc)
        {
            dc.PushTransform(new ScaleTransform(Unit, Unit)); foreach (int i in new[] { Cursor, Glass, Pencil, Sound }) if (amount[i] > 0.02) Thing(dc, i); dc.Pop();
        }

        void Drawn(DrawingContext dc)
        {
            double a = state[Ink][0], b = state[Ink][1], w = Weight / k * 1.6 * state[Ink][2] * Clamp(amount[Ink]); if (w < 0.4) return; var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) for (int i = 0; i <= 24; i++) { double x = Mix(a, b, i / 24.0); var q = new Point(x, Surface(x) + Weight / 2 / k); if (i == 0) c.BeginFigure(q, false, false); else c.LineTo(q, true, true); } g.Freeze(); dc.DrawGeometry(null, P(Sun, w), g);
        }

        // It grows out of the hand that takes it.
        void Thing(DrawingContext dc, int i)
        {
            double g = Math.Max(0.01, Math.Min(1.08, amount[i])), v = state[i][0]; var c = new Point(Ball.X / Unit, Ball.Y / Unit); double r = Rad / Unit; dc.PushTransform(new ScaleTransform(g, g, i == Globe ? c.X : c.X + 0.5, i == Globe ? -0.1 : Math.Min(c.Y + 0.6, -0.1))); double thin = 1.6 / k / Unit;
            switch (i)
            {
                case Laptop: { Geometry s = Shape2(false, 0.1, -0.24, 1.85, -0.24, 2.35, -2.05); dc.DrawGeometry(null, P(Air, 0.42), s); break; }
                case Cursor:
                    {
                        // Tip up; it pushes against something you do not see, and that gives a spark.
                        double y = 0.45 * v, z = 0.128; dc.PushTransform(new TranslateTransform(0.55, -2.55 + y)); dc.PushTransform(new RotateTransform(3)); dc.PushTransform(new ScaleTransform(z, z)); dc.DrawGeometry(B(Gap), P(Gap, 3.4), Arrow); dc.DrawGeometry(B(Air), P(Air, 1.4), Arrow); dc.Pop(); dc.Pop(); dc.Pop();
                        double q = state[i][1]; if (q > 0 && q < 1) foreach (double w in new[] { 208.0, 250.0, 292.0 }) { double a = w * Math.PI / 180, n = 0.5 + 0.3 * Soft(q), len = 0.5 * (1 - Soft((q - 0.35) / 0.65)); if (len < 0.08) continue; var o = new Point(0.5, -2.1); var from = new Point(o.X + n * Math.Cos(a), Math.Max((Roof + 1.2) / Unit, o.Y + n * Math.Sin(a))); dc.DrawLine(P(Air, 0.3), from, new Point(o.X + (n + len) * Math.Cos(a), Math.Max((Roof + 1.2) / Unit, o.Y + (n + len) * Math.Sin(a)))); }
                        break;
                    }
                case Frame:
                    {
                        double h = 0.3 + 1.8 * Math.Max(0, v), w = 2.6, x = -0.25, y = -0.05 - h; dc.DrawRoundedRectangle(B(Air), null, new Rect(x, y, w, h), 0.32, Math.Min(0.32, h / 2)); if (h > 0.9) dc.DrawRoundedRectangle(B(Gap), null, new Rect(x + 0.26, y + 0.6, w - 0.52, h - 0.86), 0.12, 0.12); break;
                    }
                case Globe:
                    {
                        const double e = 1.15; double turn = v, cut = Math.Max(0.15, 1.2 / k / Unit); dc.PushTransform(new TranslateTransform(state[i][1] / Unit, -e)); dc.DrawEllipse(B(Air), null, new Point(0, 0), e, e); dc.PushClip(new EllipseGeometry(new Point(0, 0), e, e)); dc.DrawLine(P(Gap, cut), new Point(-e, 0), new Point(e, 0)); int lines = Rad * k < 4.4 ? 1 : 2;
                        for (int j = 0; j < lines; j++) { double q = (turn + j * Math.PI / lines) % Math.PI; if (q < 0) q += Math.PI; double x = -e * Math.Cos(q); var o = new StreamGeometry(); using (StreamGeometryContext l = o.Open()) { l.BeginFigure(new Point(0, -e), false, false); l.ArcTo(new Point(0, e), new Size(Math.Max(0.001, Math.Abs(x)), e), 0, false, x > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true); } o.Freeze(); double w = cut * (1 - Math.Pow(Math.Abs(Math.Cos(q)), 7)); if (w > 0.03) dc.DrawGeometry(null, P(Gap, w), o); }
                        dc.Pop(); dc.Pop(); break;
                    }
                case Glass:
                    {
                        double a = pose[Tilt] * Math.PI / 180, d = 0.72, w = Math.Max(0.27, thin), rim = 1.1 / k / Unit; var q = new Point(c.X + 0.8 * Math.Cos(a), c.Y - 0.12 + 0.8 * Math.Sin(a)); var end = new Point(pose[AX] / Unit, pose[AY] / Unit); Vector h = end - q; h.Normalize(); Point from = q + h * (d + 0.05);
                        dc.DrawLine(P(Gap, 0.4 + 2 * rim), from, end); dc.DrawEllipse(B(Sun), P(Gap, w + 2 * rim), q, d, d); dc.DrawEllipse(B(Sun), null, q, d - w / 2, d - w / 2); dc.DrawLine(P(Air, 0.36), from, end); dc.DrawEllipse(null, P(Air, w), q, d, d);
                        double o = Openness; dc.DrawEllipse(B(EyeColor), null, new Point(q.X + 0.3 * v, q.Y), 0.26 * (1 + 0.2 * (1 - o)), Math.Max(0.07, 0.38 * o)); break;
                    }
                case Paper:
                    {
                        double x = 0.55, w = 1.35, top = -2.2; dc.DrawRectangle(B(Air), null, new Rect(x, top + 0.1, w, 2.0)); double f = v - Math.Floor(v); dc.PushClip(new RectangleGeometry(new Rect(x, top + 0.48, w, 1.28))); for (int j = 0; j < 6; j++) { double y = top + 0.66 + (j - f * 2) * 0.44; dc.DrawLine(P(Gap, 0.2), new Point(x + 0.28, y), new Point(x + (((j + (int)Math.Floor(v) * 2) % 2 + 2) % 2 == 0 ? 1.07 : 0.78), y)); } dc.Pop();
                        dc.DrawRoundedRectangle(B(Air), null, new Rect(x - 0.26, top, w + 0.52, 0.42), 0.21, 0.21); dc.DrawRoundedRectangle(B(Air), null, new Rect(x - 0.26, -0.44, w + 0.52, 0.42), 0.21, 0.21); break;
                    }
                case Pencil:
                    {
                        dc.PushTransform(new TranslateTransform(v / Unit, -0.02 - 0.45 * state[i][1])); dc.PushTransform(new RotateTransform(23)); Geometry s = Shape2(true, 0, 0, -0.31, -0.72, -0.31, -2.3, 0.31, -2.3, 0.31, -0.72); dc.DrawGeometry(B(Gap), P(Gap, 0.3), s); dc.DrawGeometry(B(Air), P(Air, 0.08), s); dc.DrawLine(P(Gap, 0.15), new Point(-0.34, -0.78), new Point(0.34, -0.78)); dc.Pop(); dc.Pop(); break;
                    }
                case Sound:
                    {
                        // One bow beside the head in silence; the second comes with the voice.
                        double x = c.X + 0.9 + 0.12 * v, y = c.Y - 0.2; for (int j = 0; j < 2; j++) { double n = j == 0 ? 1 : Clamp(v * 2.4); if (n < 0.15) continue; double q = j == 0 ? 0.72 + 0.1 * v : 1.02 + 0.32 * n, s = q * Math.Sin(0.85) * n, off = q * Math.Cos(0.85), low = Math.Min(y, (Surface(pose[X] + (x - c.X + off) * Unit) - 1.8) / Unit - s); var o = new StreamGeometry(); using (StreamGeometryContext l = o.Open()) { l.BeginFigure(new Point(x + off, low - s), false, false); l.ArcTo(new Point(x + off, low + s), new Size(q, q), 0, false, SweepDirection.Clockwise, true, true); } o.Freeze(); dc.DrawGeometry(null, P(Air, 0.29 * Math.Min(1, n * 1.5)), o); } break;
                    }
                case Card:
                    {
                        dc.PushTransform(new RotateTransform(7 + 4 * v, 0.95, -0.9)); var e = new Rect(0.72, -3.02, 1.9, 2.1); dc.DrawRoundedRectangle(B(Air), null, e, 0.36, 0.36); double x = 1.67, y = -2.3; var s = new StreamGeometry(); using (StreamGeometryContext o = s.Open()) { o.BeginFigure(new Point(x - 0.37, y - 0.02), false, false); o.ArcTo(new Point(x + 0.13, y + 0.31), new Size(0.38, 0.38), 0, true, SweepDirection.Clockwise, true, true); o.LineTo(new Point(x, y + 0.5), true, true); } s.Freeze(); dc.DrawGeometry(null, P(Gap, 0.27), s); dc.DrawEllipse(B(Gap), null, new Point(x, y + 0.94), 0.165, 0.165); dc.Pop(); break;
                    }
            }
            dc.Pop();
        }

        protected override void OnHead(DrawingContext dc, bool front)
        {
            double f = amount[Phones]; if (!front || f < 0.02) return; double g = Math.Min(1.06, f), w = Rad * SX + 0.2, h = Rad * SY + 1.3; dc.PushTransform(new ScaleTransform(g, g)); var band = new StreamGeometry(); using (StreamGeometryContext o = band.Open()) { o.BeginFigure(new Point(-w, 0), false, false); o.ArcTo(new Point(w, 0), new Size(w, h), 0, false, SweepDirection.Clockwise, true, true); } band.Freeze();
            dc.DrawGeometry(null, P(Gap, 3.6), band); dc.DrawGeometry(null, P(Air, Math.Max(2.1, 1.7 / k)), band); for (int s = -1; s <= 1; s += 2) dc.DrawRoundedRectangle(B(Air), P(Gap, 1.1 / k * 2), new Rect(s * w - 2.2, -3.6, 4.4, 7.8), 2, 2); for (int s = -1; s <= 1; s += 2) dc.DrawRoundedRectangle(B(Air), null, new Rect(s * w - 2.2, -3.6, 4.4, 7.8), 2, 2); dc.Pop();
        }

        protected override bool LensEye(int side, double lens, ref double x, ref double y, ref double w, ref double h, ref double open) { if (side < 0) x = Mix(x, -0.5 * Rad, lens); return side < 0 || lens < 0.5; }
    }
}
