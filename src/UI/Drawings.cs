// What the bar and the answer card draw by themselves: their shadow, the sheet of the card, and the ball that talks. The same on every system.
using System;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    /// <summary>A soft shadow from a few transparent plates; far cheaper than a blur effect that is computed again for every frame.</summary>
    sealed class SoftShadow : FrameworkElement
    {
        public double Radius = 18;
        const int Plates = 12; const double Step = 1.5;
        static readonly Brush[] brushes = MakeBrushes();
        static Brush[] MakeBrushes()
        {
            // The outer plates are the faintest, so the sum falls off softly.
            var b = new Brush[Plates]; for (int i = 0; i < Plates; i++) { b[i] = new SolidColorBrush(Color.FromArgb((byte)Math.Round(1 + 4.6 * (Plates - i) / Plates), 4, 16, 16)); b[i].Freeze(); }
            return b;
        }
        public SoftShadow() { IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext dc)
        {
            if (Theme.Current.Kind == ThemeKind.HighContrast) return;
            for (int i = Plates - 1; i >= 0; i--)
            {
                double g = i * Step; dc.DrawRoundedRectangle(brushes[i], null, new Rect(-g, 4 - g, ActualWidth + 2 * g, ActualHeight + 2 * g), Radius + g, Radius + g);
            }
        }
    }

    /// <summary>Süzül's line of air with the marigold ball on it, in the hill of the card. While the answer is being written the line speaks and the ball hops.</summary>
    sealed class AnswerBall : FrameworkElement
    {
        double hop, squash, talk, phase; public const double Radius = 6;
        public AnswerBall() { IsHitTestVisible = false; }
        /// <summary>seconds since the card came; talk: 1 while writing, going down to 0 afterwards.</summary>
        public void Move(double seconds, double talk)
        {
            if (talk <= 0 && this.talk <= 0) return; double wave = Math.Abs(Math.Sin(seconds * Math.PI * 2.5));
            hop = 11 * wave * talk; squash = talk * Math.Max(0, 1 - wave * 3.2); this.talk = talk; phase = seconds; InvalidateVisual();
        }
        double Y(double u, double voice)
        {
            double env = Math.Pow(Math.Max(0, Math.Sin(Math.PI * u)), 1.2); return -1.7 * (1 - 0.6 * voice) * Math.Sin(2 * Math.PI * (u - 0.32)) + voice * env * 3.2 * (0.62 * Math.Sin(2 * Math.PI * (1.4 * u - phase * 1.7)) + 0.38 * Math.Sin(2 * Math.PI * (2.7 * u + phase * 1.1)));
        }
        protected override void OnRender(DrawingContext dc)
        {
            const int N = 40; double w = ActualWidth, mid = ActualHeight - 7, half = 1.35; if (w < 20) return; var up = new Point[N + 1]; var down = new Point[N + 1];
            for (int i = 0; i <= N; i++) { double u = i / (double)N, y = mid + Y(u, talk), t = half * GlideShape.Taper(u); up[i] = new Point(u * w, y - t); down[N - i] = new Point(u * w, y + t); }
            var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(up[0], true, true); c.PolyLineTo(up, false, true); c.PolyLineTo(down, false, true); } g.Freeze(); dc.DrawGeometry(Theme.Current["Air"], null, g);
            const double At = 0.56; double rx = Radius * (1 + 0.14 * squash), ry = Radius * (1 - 0.14 * squash); dc.DrawEllipse(Theme.Current["Sun"], null, new Point(At * w, mid + Y(At, talk) - half - 1.2 - ry - hop), rx, ry);
        }
    }

    /// <summary>The body of the card: a rounded sheet whose upper edge rises to a hill where the companion stands, with a soft shadow.</summary>
    sealed class AnswerSheet : FrameworkElement
    {
        public const double Corner = 18, HillLeft = 20, HillWidth = 128, HillHeight = 34; const int Plates = 10;
        static readonly Pen[] pens = Pens();
        static Pen[] Pens() { var p = new Pen[Plates]; for (int i = 0; i < Plates; i++) { var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(2 + 4.2 * (Plates - i) / Plates), 4, 16, 16)); b.Freeze(); p[i] = new Pen(b, 2 + i * 3.4) { LineJoin = PenLineJoin.Round }; p[i].Freeze(); } return p; }
        internal static Geometry Outline(double w, double h, double inset)
        {
            double l = inset, t = inset, r = w - inset, b = h - inset, c = Corner - inset, x = HillLeft, z = HillLeft + HillWidth, top = -HillHeight + inset; var g = new StreamGeometry();
            using (StreamGeometryContext s = g.Open())
            {
                s.BeginFigure(new Point(l, t + c), true, true); s.ArcTo(new Point(l + c, t), new Size(c, c), 0, false, SweepDirection.Clockwise, true, true); s.LineTo(new Point(x, t), true, true);
                s.BezierTo(new Point(x + 15, t), new Point(x + 13, top), new Point(x + 34, top), true, true); s.LineTo(new Point(z - 34, top), true, true); s.BezierTo(new Point(z - 13, top), new Point(z - 15, t), new Point(z, t), true, true);
                s.LineTo(new Point(r - c, t), true, true); s.ArcTo(new Point(r, t + c), new Size(c, c), 0, false, SweepDirection.Clockwise, true, true); s.LineTo(new Point(r, b - c), true, true); s.ArcTo(new Point(r - c, b), new Size(c, c), 0, false, SweepDirection.Clockwise, true, true);
                s.LineTo(new Point(l + c, b), true, true); s.ArcTo(new Point(l, b - c), new Size(c, c), 0, false, SweepDirection.Clockwise, true, true);
            }
            g.Freeze(); return g;
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 100 || h < 40) return; Theme t = Theme.Current; Geometry g = Outline(w, h, 0.5);
            if (t.Kind != ThemeKind.HighContrast) { dc.PushTransform(new TranslateTransform(0, 4)); for (int i = Plates - 1; i >= 0; i--) dc.DrawGeometry(null, pens[i], g); dc.Pop(); }
            var edge = new Pen(t["Stroke"], t.Kind == ThemeKind.HighContrast ? 2 : 1); edge.Freeze(); dc.DrawGeometry(t["Card"], edge, g);
        }
    }

    /// <summary>One character on its own piece of line. It has no clock; the picker moves all four together, so that they can be compared.</summary>
    sealed class CharacterPreview : FrameworkElement
    {
        struct Turn { public GlideAct Act; public double Seconds; public Turn(GlideAct a, double s) { Act = a; Seconds = s; } }
        static readonly Turn[] round = { new Turn(GlideAct.Type, 2.6), new Turn(GlideAct.Web, 3.0), new Turn(GlideAct.Look, 2.6), new Turn(GlideAct.Ask, 2.2), new Turn(GlideAct.Done, 2.4) };
        readonly string name; Character who; int at = -1; double left; bool quiet = true;
        /// <summary>It begins again when the round is over.</summary>
        public bool Again;

        public CharacterPreview(string name) { this.name = name; who = Character.Make(name); Height = 42; IsHitTestVisible = false; SnapsToDevicePixels = true; }

        public bool Playing { get { return at >= 0; } }
        public void Play() { quiet = false; if (at < 0) Next(0); }
        void Next(int i) { at = i; if (i >= round.Length) { at = Again ? 0 : -1; } who.Act = at < 0 ? GlideAct.Rest : round[at].Act; left = at < 0 ? 0 : round[at].Seconds; }

        /// <summary>False when it is over and lies still.</summary>
        public bool Step(double seconds)
        {
            if (quiet) return false; if (at >= 0) { left -= seconds; if (left <= 0) Next(at + 1); }
            who.Left = at >= 0 && round[at].Act == GlideAct.Ask ? 1 - 0.25 * (1 - left / round[at].Seconds) : who.Left; bool more = who.Step(seconds); InvalidateVisual(); quiet = !more && at < 0; return !quiet;
        }

        /// <summary>Without animations: the picture that shows most of it; the plain ball just rests.</summary>
        public void Still() { at = -1; quiet = true; who = Character.Make(name); who.Act = name == "ball" ? GlideAct.Rest : GlideAct.Type; who.Settle(); InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            PresentationSource p = PresentationSource.FromVisual(this); if (p != null && p.CompositionTarget != null) who.Pixels = p.CompositionTarget.TransformToDevice.M11; who.Draw(dc, new Rect(0, 0, ActualWidth, ActualHeight), Theme.Current);
        }
    }

    static class CharacterWords
    {
        static string L(string tr, string en) { return Settings.L(tr, en); }
        public static string Title(string v) { return v == "playful" ? L("Eğlenceli", "Playful") : v == "minimal" ? L("Sade", "Minimal") : v == "ball" ? L("Sadece top", "Just the ball") : L("Süzülen", "Glider"); }
        public static string About(string v)
        {
            return v == "playful" ? L("Her işi küçük bir oyuna çevirir.", "Turns every task into a little game.") : v == "minimal" ? L("Tek bir top, elinde tek bir eşya.", "One ball, one thing in hand.")
                : v == "ball" ? L("Yüzü ve eşyası yok, bildiğin top.", "No face, no props, the ball you know.") : L("Çizgi rüzgâr olur, neye ihtiyacı varsa ona dönüşür.", "The line is wind and turns into whatever it needs.");
        }
    }
}
