// The picture of the setup: sky, earth, and between them the line of air with the marigold ball. The same ball as on the bar, drawn by the same code, only bigger.
// The line is the progress: behind the ball it is drawn full, before it thin. What it shows is never ahead of what is really done.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Media;

namespace Suzul
{
    /// <summary>The glider with two more things to do: greet the user, and carry parcels. It stands where the scene puts it.</summary>
    sealed class SetupRider : CharacterGlider
    {
        // Two acts of the bar that nobody needs here.
        public const GlideAct Greet = GlideAct.Scroll, Carry = GlideAct.Draw; public const double Low = 30;
        /// <summary>Place on the line, 0 to 1; how far the line is drawn full; how high it swings, in units.</summary>
        public double At = 0.7, Full = 2, Swell = 8, Way;
        /// <summary>Where it looks while it greets, -1 to 1, and how glad it is.</summary>
        public Point Gaze; public double Glad;
        public Color Earth, Thin; public double Depth;
        double load, lead = 21, hop = 9;

        /// <summary>On the bar the eyes are a few pixels; here they are big, so they sit a little higher and further apart and catch the light, and there is room for a small mouth.</summary>
        public SetupRider() { EyeGap = 0.4; EyeW = 0.135; EyeH = 0.215; EyeY = -0.17; }
        protected override double Round { get { return 0.01; } }
        public void Nudge() { hop = 0; }
        public override bool Step(double seconds)
        {
            double want = act == Carry ? 1 : 0, far = act == GlideAct.Type ? 47 : act == GlideAct.Web ? 40 : 21; hop += seconds; load += (want - load) * (1 - Math.Exp(-seconds / 0.09)); lead += (far - lead) * (1 - Math.Exp(-seconds / 0.12)); base.Step(seconds); return true;
        }
        public override void Settle() { load = act == Carry ? 1 : 0; lead = act == GlideAct.Type ? 47 : 21; hop = 9; base.Settle(); }

        protected override void Ground(double[] l) { base.Ground(l); l[Floor] = Low; l[Lift] = l[Sag] = 0; if (act == Greet || act == GlideAct.Done) { l[Flat] = 0.6; l[Stream] = 0.7; } }
        protected override double Shaped(double u, double d, double b, double ends) { return base.Shaped(u, d, b, ends) + Swell * Math.Cos(Tau * (0.95 * u - 0.12) + 0.12 * Math.Sin(life * 0.6)); }

        protected override void Perform(GlideAct a, double t)
        {
            double[] p = goal; double v = Math.Max(-1, Math.Min(1, Way * 6));
            switch (a)
            {
                case Greet:
                {
                    double j = Hop(hop, 0, 0.36, 5), s = Math.Sin(t * 1.9); p[R] = 9; p[H] = j; p[Q] = 0.018 * s + 0.12 * Bump(hop, 0.38, 0.07) - 0.05 * j / 5; p[LookX] = Gaze.X; p[LookY] = Gaze.Y; p[Tilt] = 7 * Gaze.X; p[Smile] = Glad; p[Wide] = 1.06; p[Dent] = 0.7 * Bump(hop, 0.38, 0.06); break;
                }
                case Carry:
                {
                    // Short, quick steps; the parcel on its head rocks a little behind them.
                    double s = Math.Sin(t * 10.5), side = v < -0.02 ? -1 : 1, high = 1.5 * Math.Abs(s); p[R] = 7.6; p[H] = high; p[Q] = 0.05 - 0.05 * Math.Abs(s); p[Tilt] = 3 * side + 3.2 * s; p[LookX] = 0.9 * side; p[LookY] = 0.05; p[Dent] = 0.25 * (1 - Math.Abs(s)); double top = -(16.2 + high), f = Part(t, 0.05, 0.22); Hands(-8.6, top, f, 8.6, top, f); break;
                }
                case GlideAct.Work: base.Perform(a, t); p[R] = 8; p[Tilt] = 12 * v; p[LookX] = 0.95 * v; p[Q] = -0.05 * Math.Abs(v); break;
                case GlideAct.Ask: base.Perform(a, t); break;
                default: base.Perform(a, t); break;
            }
            p[U] = At;
        }
        protected override double Still(GlideAct a) { return a == Greet ? 1.2 : a == Carry ? 0.75 : base.Still(a); }

        protected override void DrawLine(DrawingContext dc)
        {
            Rect r = Area; var g = new StreamGeometry(); const int n = 80;
            using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(r.Left, Depth), true, true); for (int i = 0; i <= n; i++) c.LineTo(new Point(r.Left + r.Width * i / n, LineAt(i / (double)n)), false, false); c.LineTo(new Point(r.Right, Depth), false, false); }
            g.Freeze(); dc.DrawGeometry(B(Earth), null, g); double x = Full >= 1 ? r.Right : Math.Min(r.Right, r.Left + Full * r.Width + lead * k), at = Clamp((x - r.Left) / r.Width);
            if (at >= 1) { base.DrawLine(dc); return; }
            // The thin line that is still to come, and over it the full one, which runs out softly.
            const double soft = 16; double from = Clamp((x - soft - r.Left) / r.Width); if (from < 0.99) dc.DrawGeometry(B(HighContrast ? LineColor : Thin), null, Band(from, 1, HighContrast ? 1 : 1.4)); if (at <= 0.01) return;
            var fade = new LinearGradientBrush(Colors.Black, Colors.Transparent, new Point(x - soft, 0), new Point(x + 2, 0)) { MappingMode = BrushMappingMode.Absolute }; fade.Freeze(); dc.PushClip(new RectangleGeometry(new Rect(r.Left, r.Top - 200, x + 2 - r.Left, Depth + 400))); dc.PushOpacityMask(fade); base.DrawLine(dc); dc.Pop(); dc.Pop();
        }

        protected override void OnHead(DrawingContext dc, bool front)
        {
            base.OnHead(dc, front); if (!front) return; double r = Rad, lx = Math.Max(-1, Math.Min(1, pose[LookX])), ly = Math.Max(-1, Math.Min(1, pose[LookY])), open = Openness, glad = Clamp(pose[Smile]), sad = Clamp(pose[Sad]), nap = Clamp(pose[Nap]);
            if (open > 0.55 && glad < 0.4 && nap < 0.4 && pose[Lens] < 0.5) for (int side = -1; side <= 1; side += 2) { double gap = EyeGap * r * (1 - 0.12 * Math.Abs(lx)) * (1 + 0.16 * sad), x = side * gap + 0.29 * r * lx, y = r * (EyeY + 0.3 * ly) - 0.075 * r; dc.DrawEllipse(B(HighContrast ? Sun : Colors.White), null, new Point(x + 0.035 * r, y), 0.045 * r, 0.05 * r); }
            double mx = 0.33 * r * lx, my = r * (0.27 + 0.26 * ly + 0.03 * glad), half = r * (0.13 + 0.05 * glad) * (1 - 0.35 * nap), bow = r * (0.09 + 0.07 * glad - 0.17 * sad - 0.05 * nap); var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(mx - half, my), false, false); c.QuadraticBezierTo(new Point(mx, my + 2 * bow), new Point(mx + half, my), true, true); } g.Freeze(); dc.DrawGeometry(null, P(EyeColor, 0.085 * r), g);
        }

        protected override void Front(DrawingContext dc)
        {
            base.Front(dc); double f = Soft(load); if (f < 0.03) return; double s = Math.Sin(clock * 10.5 - 0.9), top = Ball.Y - Rad * SY; dc.PushTransform(new TranslateTransform(Ball.X + 0.5 * s, top - 0.9)); dc.PushTransform(new RotateTransform(3.4 * s)); dc.PushTransform(new ScaleTransform(f, f));
            dc.DrawRoundedRectangle(B(Pane), P(Gap, 4), new Rect(-9.5, -13.4, 19, 13.4), 2.4, 2.4); dc.DrawRoundedRectangle(B(Pane), P(LineColor, 1.9), new Rect(-9.5, -13.4, 19, 13.4), 2.4, 2.4);
            // The sign of Süzül on it: a small line and a ball.
            var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(-5.4, -5.4), false, false); c.BezierTo(new Point(-2.6, -2.6), new Point(1.2, -3.6), new Point(2.4, -6), true, true); c.QuadraticBezierTo(new Point(3.6, -8), new Point(5.6, -7.6), true, true); } g.Freeze(); dc.DrawGeometry(null, P(OnPane, 1.6), g); dc.DrawEllipse(B(Sun), null, new Point(-1.5, -8.1), 1.7, 1.7);
            dc.Pop(); dc.Pop(); dc.Pop();
        }
    }

    public sealed class SetupScene : FrameworkElement
    {
        /// <summary>How much bigger than on the bar, and how far the line runs out of the window on both sides.</summary>
        public const double Big = 2.6, Bleed = 80;
        /// <summary>The line needs at least this long to fill. The work is often done in a second, and then nobody would have seen what happened.</summary>
        public const double LeastSeconds = 3.1, Quick = 5.6;

        readonly SetupRider rider = new SetupRider(); readonly Stopwatch watch = new Stopwatch(); readonly Random dice = new Random(7);
        double horizon = 262, horizonV, toHorizon = 262, x = -40, xV, toX = 560, swell = 8, toSwell = 8, last, life, real, shown, full = 1, number, warm, act2 = -1; bool running, moving, fills, drains, back, there, came; GlideAct? then;
        readonly GlideShape[] winds = { new GlideShape(), new GlideShape(), new GlideShape() };
        struct Spark { public double X, Y, VX, VY, Age, Life, Size, Turn; public int Kind; } readonly List<Spark> sparks = new List<Spark>();

        public SetupScene()
        {
            IsHitTestVisible = false; rider.Act = GlideAct.Work; rider.Shape.Dot = 0.02;      // it comes from the left
            foreach (GlideShape w in winds) w.Dot = 2;
            IsVisibleChanged += delegate { if (IsVisible) Wake(); else Halt(); }; Unloaded += delegate { Halt(); };
        }

        /// <summary>The line moves to this height and the ball to this place; then it does this.</summary>
        public void Go(double height, double ballX, double wave, GlideAct act)
        {
            toHorizon = height; toX = ballX; toSwell = wave; fills = drains = false; then = null; act2 = -1; if (act == GlideAct.Done) { rider.Act = act; act2 = 0; then = SetupRider.Greet; } else if (Theme.Motion && Math.Abs(ballX - x) > 60) { rider.Act = GlideAct.Work; then = act; } else rider.Act = act;
            if (!Theme.Motion) Settle(); Wake();
        }
        /// <summary>From here the line shows progress. remove: it starts full and becomes empty.</summary>
        public void Begin(double height, bool remove) { toHorizon = height; toSwell = 4; real = shown = 0; fills = true; drains = remove; back = there = false; came = true; then = null; act2 = -1; rider.Act = GlideAct.Work; if (!Theme.Motion) Settle(); Wake(); }
        /// <summary>What is really done, 0 to 1.</summary>
        public double Progress { set { real = Math.Max(0, Math.Min(1, value)); if (!Theme.Motion) { shown = real; Settle(); } Tell(); Wake(); } }
        public double Shown { get { return shown; } }
        public bool Animates { get { return running; } }
        /// <summary>The user went back: the ball rides home and the line empties.</summary>
        public void Return() { back = true; real = 0; rider.Act = GlideAct.Work; if (!Theme.Motion) { shown = 0; Settle(); } Wake(); }
        public bool Arrived { get { return back ? shown <= 0.001 : shown >= 0.9999; } }
        /// <summary>The pointer of the user, in this element. null: it is outside.</summary>
        public Point? Pointer; public double Glad;
        public void Nudge() { if (Theme.Motion) rider.Nudge(); }
        public void ThemeChanged() { InvalidateVisual(); }
        /// <summary>Raised after a picture in which the shown progress moved.</summary>
        public event Action Moved = delegate { };

        void Wake() { if (!Theme.Motion || !IsVisible || PresentationSource.FromVisual(this) == null) { Halt(); if (!Theme.Motion) Settle(); InvalidateVisual(); return; } if (running) return; running = true; watch.Restart(); last = 0; CompositionTarget.Rendering += Tick; }
        void Halt() { if (!running) return; running = false; CompositionTarget.Rendering -= Tick; }
        void Tick(object s, EventArgs e) { if (!Theme.Motion) { Wake(); return; } double now = watch.Elapsed.TotalSeconds; if (now - last < (moving ? 0.0135 : 0.03)) return; Step(now - last); last = now; InvalidateVisual(); }

        /// <summary>For pictures and tests: goes on by so much time without a window.</summary>
        public void Pose(double seconds) { for (double t = 0; t < seconds - 1e-9; t += 1 / 60.0) Step(1 / 60.0); InvalidateVisual(); }

        double BallX { get { double p = drains ? 1 - shown : shown; return 62 + 590 * p; } }
        static void Spring(ref double v, ref double speed, double to, double w, double dt) { double off = v - to, k = (speed + w * off) * dt, e = Math.Exp(-w * dt); speed = (speed - w * k) * e; v = to + (off + k) * e; }

        void Step(double dt)
        {
            dt = Math.Max(0, Math.Min(0.05, dt)); if (dt <= 0) return; life += dt; double was = x, wasShown = shown;
            if (fills)
            {
                // First it rides to the beginning of the line, and only then the work begins to show.
                if (!there && !back && Math.Abs(x - BallX) < 26) { there = true; rider.Act = SetupRider.Carry; }
                if (back) shown = Math.Max(0, shown - dt / 0.7); else if (there) shown = Math.Min(real, shown + dt / LeastSeconds); toX = BallX;
                if (there && !back && !drains) rider.Act = shown < 0.33 ? SetupRider.Carry : shown < 0.67 ? GlideAct.Type : GlideAct.Web;
            }
            Spring(ref horizon, ref horizonV, toHorizon, Quick, dt); if (Math.Abs(x - toX) < 40) came = true; Spring(ref x, ref xV, toX, fills ? 9 : came ? 4.6 : 3.3, dt); swell += (toSwell - swell) * (1 - Math.Exp(-dt / 0.3)); full += ((fills || !came ? 1 : 0) - full) * (1 - Math.Exp(-dt / (came ? 0.16 : 0.1))); number += ((fills && there && !back ? 1 : 0) - number) * (1 - Math.Exp(-dt / 0.12));
            if (then.HasValue && act2 < 0 && Math.Abs(x - toX) < 14) { rider.Act = then.Value; then = null; } if (act2 >= 0 && rider.Act == GlideAct.Done) { double before = act2; act2 += dt; if (before < 0.62 && act2 >= 0.62) Burst(); if (act2 > 1.75 && then.HasValue) { rider.Act = then.Value; then = null; act2 = -1; } }
            warm += ((rider.Act == GlideAct.Done || sparks.Count > 0 ? 1 : 0) - warm) * (1 - Math.Exp(-dt / 0.35)); Look(dt); rider.Way = (x - was) / dt / 760; Put(); rider.Step(dt);
            for (int i = 0; i < winds.Length; i++) winds[i].Flow = life * (0.018 + 0.011 * i) + 0.3 * i;
            for (int i = sparks.Count - 1; i >= 0; i--) { Spark s = sparks[i]; s.Age += dt; if (s.Age > s.Life) { sparks.RemoveAt(i); continue; } s.VY += 260 * dt; s.VX *= Math.Exp(-1.1 * dt); s.VY *= Math.Exp(-0.9 * dt); s.X += s.VX * dt; s.Y += s.VY * dt; s.Turn += s.VX * dt * 2; sparks[i] = s; }
            moving = fills || then.HasValue || act2 >= 0 || sparks.Count > 0 || Math.Abs(horizonV) > 1 || Math.Abs(xV) > 1 || Pointer.HasValue; if (Math.Abs(shown - wasShown) > 1e-6) { Tell(); Moved(); }
        }
        void Look(double dt)
        {
            Point to; if (Pointer.HasValue) { double dx = Pointer.Value.X - x, dy = Pointer.Value.Y - (horizon - 26); double d = Math.Sqrt(dx * dx + dy * dy), n = Math.Min(1, d / 120) / Math.Max(1, d); to = new Point(dx * n * 0.95, dy * n * (dy > 0 ? 0.6 : 0.8)); } else to = new Point(0.55 * Math.Sin(life * 0.5) * Math.Max(0, Math.Sin(life * 0.31)), 0.05);
            double k = 1 - Math.Exp(-dt / 0.1); rider.Gaze = new Point(rider.Gaze.X + (to.X - rider.Gaze.X) * k, rider.Gaze.Y + (to.Y - rider.Gaze.Y) * k); rider.Glad += (Glad - rider.Glad) * (1 - Math.Exp(-dt / 0.07));
        }
        void Put() { double w = Math.Max(200, ActualWidth) + 2 * Bleed; rider.At = (x + Bleed) / w; rider.Swell = swell; rider.Full = !fills && full < 0.01 ? 2 : fills || !came ? (x + Bleed) / w : Math.Max((x + Bleed) / w, 1 - full); }
        /// <summary>Without animations every state is one calm picture.</summary>
        void Settle() { horizon = toHorizon; if (fills) toX = BallX; x = toX; swell = toSwell; full = fills ? 1 : 0; there = came = true; number = fills ? 1 : 0; horizonV = xV = 0; warm = 0; sparks.Clear(); if (then.HasValue) { rider.Act = then.Value; then = null; } act2 = -1; if (fills && !back) rider.Act = shown < 0.33 ? SetupRider.Carry : GlideAct.Type; rider.Gaze = new Point(0.1, 0.1); rider.Glad = Glad; Put(); rider.Settle(); InvalidateVisual(); }

        void Burst()
        {
            Point m = Ball; for (int i = 0; i < 26; i++) { double a = -Math.PI / 2 + (i / 25.0 - 0.5) * 2.5 + 0.12 * (dice.NextDouble() - 0.5), v = 130 + 170 * dice.NextDouble(); sparks.Add(new Spark { X = m.X + 16 * Math.Cos(a), Y = m.Y + 16 * Math.Sin(a), VX = v * Math.Cos(a), VY = v * Math.Sin(a), Life = 0.9 + 0.6 * dice.NextDouble(), Size = 2.2 + 2.2 * dice.NextDouble(), Turn = 360 * dice.NextDouble(), Kind = i % 3 }); }
        }
        /// <summary>Middle of the ball as it is drawn.</summary>
        public Point Ball { get { return new Point(rider.SeenAt.X * Big, double.IsNaN(rider.SeenAt.Y) ? horizon - 24 : rider.SeenAt.Y * Big); } }

        static Color Mix(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
        static Brush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 50 || h < 50) return; Theme t = Theme.Current; bool plain = t.Kind == ThemeKind.HighContrast, dark = t.Kind == ThemeKind.Dark; dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h))); dc.DrawRectangle(t["Card"], null, new Rect(0, 0, w, h));
            if (!plain)
            {
                // Wind, far away: hardly more than a change of light.
                Color air = Mix(t.Card, t.Air, dark ? 0.055 : 0.05); for (int i = 0; i < winds.Length; i++) { double top = horizon - 236 + 62 * i; GlideLine.Draw(dc, winds[i], new Rect(-140 - 60 * i, top, w + 260 + 90 * i, 96 + 12 * i), 13 - 3 * i, 0.1, air, air); }
                Point b = Ball; double r = 150 + 60 * warm; var glow = new RadialGradientBrush(Color.FromArgb((byte)((dark ? 26 : 34) + 34 * warm), t.Sun.R, t.Sun.G, t.Sun.B), Color.FromArgb(0, t.Sun.R, t.Sun.G, t.Sun.B)); glow.Freeze(); dc.DrawEllipse(glow, null, b, r, r);
            }
            PresentationSource p = PresentationSource.FromVisual(this); rider.Pixels = Big * (p != null && p.CompositionTarget != null ? p.CompositionTarget.TransformToDevice.M11 : 1); rider.Earth = t.Page; rider.Thin = Mix(t.Card, t.Air, dark ? 0.42 : 0.38); rider.Depth = h / Big + 2;
            dc.PushTransform(new ScaleTransform(Big, Big)); rider.Draw(dc, new Rect(-Bleed / Big, 0, (w + 2 * Bleed) / Big, horizon / Big + SetupRider.Low * 1.05), t); dc.Pop();
            foreach (Spark s in sparks) { double k = s.Age / s.Life, z = s.Size * (k < 0.1 ? k / 0.1 : 1 - Math.Pow((k - 0.1) / 0.9, 3)); if (z < 0.2) continue; Brush c = s.Kind == 1 ? t["Air"] : t["Sun"]; if (s.Kind == 2) { dc.PushTransform(new RotateTransform(s.Turn, s.X, s.Y)); dc.DrawRoundedRectangle(t["Fill"], null, new Rect(s.X - z * 1.8, s.Y - z * 0.5, z * 3.6, z), z * 0.5, z * 0.5); dc.Pop(); } else dc.DrawEllipse(c, null, new Point(s.X, s.Y), z, z); }
            if (number > 0.02)
            {
                var f = new FormattedText(Percent(shown), Settings.Culture, FlowDirection.LeftToRight, new Typeface(Theme.DisplayFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 22, t["Ink"], rider.Pixels / Big); double bx = Math.Max(24, Math.Min(w - 24 - f.Width, Ball.X - f.Width / 2));
                dc.PushOpacity(number); dc.DrawText(f, new Point(bx, horizon + 26 + 6 * (1 - number))); dc.Pop();
            }
            dc.Pop();
        }
        internal static string Percent(double p) { return Math.Floor(p * 100 + 1e-6).ToString("0", CultureInfo.InvariantCulture).Insert(0, Settings.Current.Language == "tr" ? "%" : "") + (Settings.Current.Language == "tr" ? "" : Settings.Current.Language == "de" ? "\u00A0%" : "%"); }

        // ---- for screen readers it is a progress bar -------------------------------------------------------------------------

        double told = -1;
        void Tell() { if (!fills || Math.Abs(shown - told) < 0.05 && shown < 1) return; double old = told; told = shown; if (!AutomationPeer.ListenerExists(AutomationEvents.PropertyChanged)) return; AutomationPeer p = UIElementAutomationPeer.FromElement(this); if (p != null) p.RaisePropertyChangedEvent(RangeValuePatternIdentifiers.ValueProperty, Math.Max(0, old) * 100, shown * 100); }
        protected override AutomationPeer OnCreateAutomationPeer() { return new Peer(this); }
        sealed class Peer : FrameworkElementAutomationPeer, IRangeValueProvider
        {
            readonly SetupScene s; public Peer(SetupScene s) : base(s) { this.s = s; }
            protected override AutomationControlType GetAutomationControlTypeCore() { return s.fills ? AutomationControlType.ProgressBar : AutomationControlType.Image; } protected override string GetClassNameCore() { return "SetupScene"; } protected override bool IsControlElementCore() { return s.fills; } protected override bool IsContentElementCore() { return s.fills; }
            public override object GetPattern(PatternInterface p) { return p == PatternInterface.RangeValue && s.fills ? this : base.GetPattern(p); }
            public bool IsReadOnly { get { return true; } } public double LargeChange { get { return double.NaN; } } public double SmallChange { get { return double.NaN; } } public double Maximum { get { return 100; } } public double Minimum { get { return 0; } } public double Value { get { return Math.Round(s.shown * 100); } } public void SetValue(double v) { throw new InvalidOperationException(); }
        }
    }
}
