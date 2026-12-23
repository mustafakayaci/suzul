// The one visual idea of Süzül: a line of air and a small glider on it. The line bends with the voice, carries the glider
// while something runs, lifts when it is done and sags when it went wrong. It draws only while something moves. Who rides it: Character.cs.
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    public enum LineMood { Rest, Listen, Hear, Think, Work, Ask, Done, Warn, Error }

    /// <summary>The shape of the line, separate from drawing so it can be tested.</summary>
    public sealed class GlideShape
    {
        // Every value moves softly to its target; no storyboards.
        public double Wave = 1, Voice, Hump, Lift, Sag, Dot = 0.75, Alarm;
        /// <summary>How far the wave has travelled, in wavelengths. Whole numbers look like the line at rest.</summary>
        public double Flow;
        /// <summary>Speed of the glider in line lengths a second; its trail grows with it.</summary>
        public double Speed;
        /// <summary>Extra height of the glider over the line, in rooms.</summary>
        public double Hop;
        /// <summary>While the bar waits: a slow sway, with a small act now and then. Off: the line lies still.</summary>
        public bool Idle;
        // What it does while it waits: ride the passing wave there and back, hop twice, stroll along the line, fly a loop.
        public const int Acts = 4;
        static readonly double[] ActSeconds = { 3.8, 1.5, 3.4, 1.5 };
        int act; double breath = -1, sway;
        double toWave = 1, toHump, toLift, toSag, toDot = 0.75, toAlarm, level, phase, clock, way;
        LineMood mood = LineMood.Rest;
        double? caret;
        double left = 1;

        public LineMood Mood { get { return mood; } set { if (mood == value) return; mood = value; clock = 0; way = Dot; Aim(); } }
        public double? Caret { get { return caret; } set { caret = value; Aim(); } }
        public double Left { get { return left; } set { left = Math.Max(0, Math.Min(1, value)); Aim(); } }
        public double Level { get { return level; } set { level = double.IsNaN(value) ? 0 : Math.Max(0, Math.Min(1, value)); } }

        void Aim()
        {
            toWave = 1; toHump = toLift = toSag = toAlarm = 0;
            switch (mood)
            {
                case LineMood.Rest: toDot = caret ?? 0.75; if (caret.HasValue) toWave = 0.35; break;
                case LineMood.Listen: case LineMood.Hear: toWave = 0.45; toDot = 0.5; break;
                case LineMood.Think: toWave = 0.85; toHump = 0.3; break;
                case LineMood.Work: toWave = 1; toHump = 0.2; break;
                case LineMood.Ask: toWave = 0; toDot = 0.03 + 0.94 * left; break;
                case LineMood.Done: toWave = 0.3; toLift = 0.9; toDot = 0.84; break;
                case LineMood.Warn: toWave = 0; toSag = 0.55; toDot = 0.5; break;
                case LineMood.Error: toWave = 0; toSag = 1; toDot = 0.5; toAlarm = 1; break;
            }
        }

        /// <summary>Moves time on. False when nothing will change any more until a new mood or voice level.</summary>
        public bool Step(double seconds)
        {
            double dt = Math.Max(0, Math.Min(0.1, seconds)), k = 1 - Math.Exp(-dt / 0.085);
            clock += dt; double was = Dot;
            bool voice = mood == LineMood.Listen || mood == LineMood.Hear, run = mood == LineMood.Think || mood == LineMood.Work;
            if (mood == LineMood.Think) toDot = 0.5 + 0.38 * Math.Sin(clock * 2.1 + Math.Asin(Math.Max(-1, Math.Min(1, (way - 0.5) / 0.38))));
            if (mood == LineMood.Work) toDot = 0.06 + 0.88 * Travel(clock / 1.7 + Math.Max(0, Math.Min(0.99, (way - 0.06) / 0.88)));
            // While something runs the air streams along the line; afterwards it glides on to the shape it rests in.
            if (run) Flow += dt * (mood == LineMood.Work ? 0.62 : 0.4);
            bool waits = Idle && mood == LineMood.Rest && !caret.HasValue; double drift = 0;
            if (waits) { sway += dt; drift = 0.085 * Math.Sin(sway * 1.15); toDot = 0.75 + 0.035 * Math.Sin(sway * 0.8); } else sway = 0;
            if (run) { }
            else if (breath < 0 && !waits && Flow != 0)
            {
                double goal = Math.Abs(Flow) < 0.2 ? 0 : Math.Ceiling(Flow - 0.02), step = (goal - Flow) * (1 - Math.Exp(-dt / 0.28));
                Flow += step; if (Math.Abs(goal - Flow) < 0.006) Flow = 0;
            }
            else if (waits && breath < 0) Flow += (drift - (Flow - Math.Round(Flow))) * (1 - Math.Exp(-dt / 0.3));
            double hop = 0;
            if (breath >= 0 && mood == LineMood.Rest && !caret.HasValue)
            {
                breath += dt; double p = Math.Min(1, breath / ActSeconds[act]), soft = p * p * (3 - 2 * p);
                if (act == 0) { Flow = drift + soft; toDot = 0.75 - 0.5 * Math.Pow(Math.Sin(Math.PI * soft), 2); }
                else
                {
                    Flow = drift;
                    if (act == 1) hop = p < 0.58 ? 0.95 * Math.Sin(Math.PI * p / 0.58) : 0.45 * Math.Sin(Math.PI * (p - 0.58) / 0.42);
                    else if (act == 2) toDot = 0.75 - 0.58 * Math.Pow(Math.Sin(Math.PI * soft), 1.4);
                    else { double q = 2 * Math.PI * soft; hop = 0.62 * (1 - Math.Cos(q)); toDot = 0.75 + 0.055 * Math.Sin(q); }
                }
                if (p >= 1) { breath = -1; Flow = drift; hop = 0; }
            }
            else breath = -1;
            Hop = breath >= 0 ? hop : Hop * Math.Exp(-dt / 0.06);
            double wantVoice = voice ? Math.Min(1, level * 1.15) : 0;
            double kv = 1 - Math.Exp(-dt / (wantVoice > Voice ? 0.045 : 0.16));      // up fast, down softly
            Voice += (wantVoice - Voice) * kv;
            phase += dt * (0.75 + 0.9 * Voice);
            Wave += (toWave - Wave) * k; Hump += (toHump - Hump) * k; Lift += (toLift - Lift) * k; Sag += (toSag - Sag) * k; Alarm += (toAlarm - Alarm) * k;
            Dot += (toDot - Dot) * (mood == LineMood.Work && toDot < Dot - 0.5 ? 1 : k * 0.9);
            double moved = dt > 0 ? (Dot - was) / dt : 0; if (Math.Abs(moved) > 6) moved = 0;                 // starting over at the left is not a movement
            Speed += (moved - Speed) * (1 - Math.Exp(-dt / 0.07));
            double rest = Math.Abs(Flow - drift) * (waits ? 0 : 1) + Hop + (waits ? 0 : Math.Abs(Speed) * 0.1) + Math.Abs(toWave - Wave) + Math.Abs(toHump - Hump) + Math.Abs(toLift - Lift) + Math.Abs(toSag - Sag) + Math.Abs(toDot - Dot) * (waits ? 0.02 : 1) + Math.Abs(toAlarm - Alarm);
            return run || breath >= 0 || Voice > 0.004 || wantVoice > 0.02 || rest > 0.004;
        }

        /// <summary>One small act of the waiting glider, 0 to Acts - 1. False when it has something else to do.</summary>
        public bool Play(int which) { if (mood != LineMood.Rest || caret.HasValue || breath >= 0) return false; act = ((which % Acts) + Acts) % Acts; breath = 0; return true; }

        static double Travel(double t) { t = t - Math.Floor(t); return t * t * (3 - 2 * t); }

        /// <summary>Jumps to the end of all movement; used without animations.</summary>
        public void Settle()
        {
            Wave = toWave; Hump = toHump; Lift = toLift; Sag = toSag; Alarm = toAlarm; Voice = mood == LineMood.Hear ? level : 0;
            Dot = mood == LineMood.Think || mood == LineMood.Work ? 0.62 : toDot; Flow = Speed = Hop = 0; breath = -1;
        }

        /// <summary>Height of the line at u (0..1), up is negative, for a line that may move by "room" in each direction.</summary>
        public double Y(double u, double room)
        {
            double env = Math.Pow(Math.Max(0, Math.Sin(Math.PI * u)), 1.3), d = (u - Dot) / 0.13, s = (u - 0.5) / 0.2;
            double air = 0.62 * Math.Sin(2 * Math.PI * (1.35 * u - phase)) + 0.38 * Math.Sin(2 * Math.PI * (2.6 * u + phase * 0.62));
            return room * (0.42 * Wave * Math.Sin(2 * Math.PI * (u - Flow)) + Voice * env * air * 1.25 - 0.6 * Hump * Math.Exp(-d * d) - 0.95 * Lift * u * u * u + 0.75 * Sag * Math.Exp(-s * s));
        }

        /// <summary>1 in the middle, thin at the ends, like a wing.</summary>
        public static double Taper(double u) { return 0.2 + 0.8 * Math.Pow(Math.Max(0, Math.Sin(Math.PI * u)), 0.65); }

        /// <summary>The glider fades at both ends of its way, so its return is not a jump.</summary>
        public double DotSize { get { if (mood != LineMood.Work) return 1; double e = Math.Min(Dot - 0.05, 0.95 - Dot); return Math.Max(0, Math.Min(1, e / 0.07)); } }
    }

    /// <summary>The line of the bar with the character that rides it. Give it new values from the UI thread; it starts and stops its own clock.</summary>
    public sealed class GlideLine : FrameworkElement
    {
        Character who = new BallCharacter(), coming;
        GlideAct act = GlideAct.Rest; bool hears; double level, left = 1; double? caret;
        /// <summary>The shape of the line at rest.</summary>
        public GlideShape Shape { get { return who.Shape; } }
        /// <summary>The character that is on the line right now.</summary>
        public Character Character { get { return who; } }
        /// <summary>While the bar waits, an act this often. Zero: the line only lies there.</summary>
        public static int ActEveryMs = 5200;
        /// <summary>Nobody has touched the PC for this long: the glider sleeps and costs nothing.</summary>
        const int AwayMs = 60000;
        /// <summary>The sleeper looks this often whether somebody is back.</summary>
        const int WakeMs = 1000;
        /// <summary>For tests: how long nobody has touched the PC.</summary>
        internal static Func<long> IdleFor = delegate { return Native.IdleMs(); };
        readonly System.Windows.Threading.DispatcherTimer next = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background), slow = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background);
        int turn;
        readonly Stopwatch watch = new Stopwatch();
        bool running, asleep, mayMove = true, small;
        double last, high;
        long frames;

        public GlideLine()
        {
            IsHitTestVisible = false; next.Tick += delegate { Wait(true); };
            slow.Interval = TimeSpan.FromMilliseconds(45); slow.Tick += delegate { Slowly(); };
            Unloaded += delegate { Halt(); Sleep(); };
            IsVisibleChanged += delegate { if (!IsVisible) { Halt(); Sleep(); } else { Wake(); Wait(false); } };
        }

        void Sleep() { next.Stop(); slow.Stop(); who.Idle = false; }

        // Decides every few seconds whether the glider plays, sways or sleeps.
        void Wait(bool play)
        {
            if (ActEveryMs <= 0 || !IsVisible || PresentationSource.FromVisual(this) == null) { Sleep(); return; }
            bool here = IdleFor() < AwayMs;
            who.Idle = Theme.Motion && mayMove && here;
            Doze(Theme.Motion && mayMove && !here && small && act == GlideAct.Rest && !caret.HasValue && coming == null && !(who is BallCharacter));
            next.Interval = TimeSpan.FromMilliseconds(asleep ? Math.Min(WakeMs, ActEveryMs) : ActEveryMs); next.Start();
            if (!who.Idle) { if (Shape.Flow != 0) Wake(); return; }
            if (play && act == GlideAct.Rest && coming == null) { if (turn % 5 == 4 && Season.Hat) who.Snow(); who.Play(turn++); }
            Wake();
        }
        void Doze(bool on) { if (asleep == on) return; asleep = on; who.Act = on ? GlideAct.Sleep : act; Wake(); }

        /// <summary>Drawn frames so far; lets a test prove that the line rests.</summary>
        public long Frames { get { return frames; } }
        public bool Running { get { return running; } }

        /// <summary>What the bar shows. The plain ball knows it as a mood, the others as an act.</summary>
        public void Show(LineMood mood, GlideAct now)
        {
            bool h = mood == LineMood.Hear; if (now == act && h == hears) return; act = now; hears = who.Hears = h;
            if (now != GlideAct.Rest) asleep = false; if (coming == null && !asleep) who.Act = act; Wake();
        }
        public GlideAct Act { get { return act; } set { Show(value == GlideAct.Listen ? LineMood.Listen : LineMood.Rest, value); } }
        public double? Caret { get { return caret; } set { if (caret == value) return; caret = who.Caret = value; if (value.HasValue) Doze(false); Wake(); } }
        public double Left { get { return left; } set { if (Math.Abs(left - value) < 0.0005) return; left = who.Left = value; Wake(); } }
        public double Level { set { level = value; who.Level = value; if (value > 0.02 && Theme.Motion) Wake(); } }
        /// <summary>The setting "move while waiting".</summary>
        public bool MayMove { set { if (mayMove == value) return; mayMove = value; Wait(false); } }
        /// <summary>The New Year hat came or went: the line is drawn again.</summary>
        public bool Hat { set { if (hat == value) return; hat = value; Wake(); } }
        bool hat;
        /// <summary>The bar has become the small pill; only there the character falls asleep.</summary>
        public bool Small { set { if (small == value) return; small = value; if (!small) Doze(false); } }

        /// <summary>For tests: change softly although no window shows it.</summary>
        internal bool Pretend;
        bool Shown { get { return Pretend || IsVisible && PresentationSource.FromVisual(this) != null; } }

        /// <summary>Another character. The old one goes back to the plain ball first, where all of them look the same, and the new one goes on from there.</summary>
        public void Choose(string name)
        {
            string now = (coming ?? who).Name; Character c = Character.Make(name); if (c.Name == now) return;
            if (c.Name == who.Name) { coming = null; who.Act = act; Wake(); return; }
            coming = c; asleep = false; who.Act = GlideAct.Rest; who.Quiet();
            if (!Theme.Motion || !Shown || who.Plain) Swap(); Wake();
        }
        void Swap()
        {
            if (!who.Plain) { who.Settle(); who.Shape.Mood = LineMood.Rest; who.Shape.Settle(); }
            coming.TakeOver(who); who = coming; coming = null; who.Hears = hears; who.Level = level; who.Left = left; who.Caret = caret; who.Act = act;
        }

        void Wake()
        {
            if (!Theme.Motion) { Halt(); slow.Stop(); if (coming != null) Swap(); high = ActualHeight; who.Settle(); InvalidateVisual(); return; }
            if (running) return; if (!IsVisible || PresentationSource.FromVisual(this) == null) { InvalidateVisual(); return; }      // hidden over a film it draws nothing; it goes on when it is seen again
            if (Waiting && Math.Abs(high - ActualHeight) < 0.05) { Slow(true); return; }
            slow.Stop(); running = true; watch.Restart(); last = 0; CompositionTarget.Rendering += Tick;
        }

        void Halt() { if (!running) return; running = false; CompositionTarget.Rendering -= Tick; }

        bool Step(double seconds)
        {
            bool more = who.Step(seconds); if (coming != null && who.Plain) { Swap(); more = true; } if (coming != null) more = true;
            // The room of the line changes softly too; its lower edge stays where it is.
            if (who is BallCharacter || high <= 0) high = ActualHeight; double d = ActualHeight - high; if (Math.Abs(d) < 0.05) high = ActualHeight; else { high += d * (1 - Math.Exp(-seconds / 0.06)); more = true; }
            return more;
        }

        void Tick(object sender, EventArgs e)
        {
            if (!Theme.Motion) { Wake(); return; }            // switched off in Windows while something ran
            double now = watch.Elapsed.TotalSeconds;
            if (now - last < 0.0135) return;                  // at most about 60 a second, also on fast screens
            bool more = Step(now - last); last = now;
            InvalidateVisual();
            if (!more) { Halt(); if (Swaying) Slow(false); }      // the slow sway needs far fewer pictures
            else if (who.Calm && high == ActualHeight) { Halt(); Slow(false); }
            else if (Waiting && high == ActualHeight) { Halt(); Slow(true); }
        }
        bool Swaying { get { return who.Idle && act == GlideAct.Rest && !caret.HasValue; } }
        /// <summary>Nobody waits for anything: the character only passes the time. That must not cost the battery, so it gets half the pictures, and the mere sway a quarter.</summary>
        bool Waiting { get { return Swaying && coming == null; } }
        const int PlayMs = 33, SwayMs = 70; readonly Stopwatch slowly = new Stopwatch();
        void Slow(bool plays)
        {
            slow.Interval = TimeSpan.FromMilliseconds(plays ? PlayMs : SwayMs); if (slow.IsEnabled) return; slowly.Restart(); slow.Start();
        }
        void Slowly()
        {
            if (!Theme.Motion) { Wake(); return; }
            double passed = Math.Min(0.12, slowly.Elapsed.TotalSeconds); slowly.Restart(); bool more = Step(passed), calm = who.Calm && high == ActualHeight; InvalidateVisual();
            if (more && !calm && !Waiting) { slow.Stop(); Wake(); } else if (!more && !Swaying) slow.Stop(); else Slow(more && !calm);
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo i) { base.OnRenderSizeChanged(i); if (i.HeightChanged && !(who is BallCharacter)) Wake(); }

        /// <summary>For pictures: shows this after so much time.</summary>
        public void Pose(double seconds) { high = ActualHeight; if (seconds <= 0) { InvalidateVisual(); return; } for (double t = 0; t < seconds; t += 1 / 60.0) Step(1 / 60.0); InvalidateVisual(); }

        public void ThemeChanged() { InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            frames++;
            double w = ActualWidth, h = high > 0 ? high : ActualHeight; if (w < 8 || ActualHeight < 6) return;
            PresentationSource p = PresentationSource.FromVisual(this); if (p != null && p.CompositionTarget != null) who.Pixels = p.CompositionTarget.TransformToDevice.M11;
            who.Draw(dc, new Rect(0, ActualHeight - h, w, h), Theme.Current);
        }

        public static void Draw(DrawingContext dc, GlideShape s, Rect box, double weight, double dot, Color air, Color sun)
        {
            const int N = 72;
            // The glider needs its own height above the line.
            double room = Math.Max(1, box.Height / 2 - dot - weight / 2), mid = box.Top + box.Height / 2 + dot * 0.75;
            var up = new Point[N + 1]; var down = new Point[N + 1];
            for (int i = 0; i <= N; i++)
            {
                double u = i / (double)N, y = s.Y(u, room), slope = (s.Y(Math.Min(1, u + 0.004), room) - s.Y(Math.Max(0, u - 0.004), room)) / (0.008 * box.Width);
                double t = weight / 2 * GlideShape.Taper(u) * (1 + 0.35 * s.Voice), n = Math.Sqrt(1 + slope * slope), x = box.Left + u * box.Width;
                up[i] = new Point(x + slope / n * t, mid + y - t / n); down[N - i] = new Point(x - slope / n * t, mid + y + t / n);
            }
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open()) { c.BeginFigure(up[0], true, true); c.PolyLineTo(up, false, true); c.PolyLineTo(down, false, true); }
            g.Freeze();
            var b = new SolidColorBrush(air); b.Freeze();
            dc.DrawGeometry(b, null, g);
            double r = dot * s.DotSize; if (r < 0.3) return;
            var o = new SolidColorBrush(sun); o.Freeze();
            // The trail lies on the line behind the glider and is as long as the glider is fast.
            double tail = Math.Max(-0.34, Math.Min(0.34, s.Speed * 0.28)) * Math.Max(0, 1 - 4 * s.Hop);
            if (Math.Abs(tail) > 0.01)
                for (int i = 14; i >= 1; i--)
                {
                    double k = i / 14.0, u = s.Dot - tail * k; if (u < 0.02 || u > 0.98) continue;
                    double size = r * (1 - 0.78 * k), y = s.Y(u, room) - weight / 2 * GlideShape.Taper(u) - dot - 1.6;
                    var fade = new SolidColorBrush(Color.FromArgb((byte)(130 * (1 - k) * (1 - k) + 6), sun.R, sun.G, sun.B)); fade.Freeze();
                    dc.DrawEllipse(fade, null, new Point(box.Left + u * box.Width, mid + y), size, size);
                }
            dc.DrawEllipse(o, null, BallAt(s, box, weight, dot), r, r);
        }

        /// <summary>Where Draw puts the middle of the glider.</summary>
        public static Point BallAt(GlideShape s, Rect box, double weight, double dot)
        {
            double room = Math.Max(1, box.Height / 2 - dot - weight / 2), mid = box.Top + box.Height / 2 + dot * 0.75, r = dot * s.DotSize;
            return new Point(box.Left + s.Dot * box.Width, mid + Math.Max(box.Top + r - 3 - mid, s.Y(s.Dot, room) - weight / 2 * GlideShape.Taper(s.Dot) - dot - 1.6 - s.Hop * room));
        }
    }
}

namespace Suzul
{
    /// <summary>The sign of Süzül: the same line and glider as a tile. scripts/make-icon.ps1 draws the icon file from the same numbers.</summary>
    public sealed class SuzulMark : FrameworkElement
    {
        public const string Line = "M 22,142 C 54,194 106,198 144,150 C 172,114 202,92 236,98 C 205,107 184,131 160,164 C 116,226 48,214 22,142 Z";
        static readonly Geometry line = Make();
        static Geometry Make() { Geometry g = Geometry.Parse(Line); g.Freeze(); return g; }
        protected override void OnRender(DrawingContext dc)
        {
            double k = Math.Min(ActualWidth, ActualHeight) / 256; if (k <= 0) return;
            bool plain = Theme.Current.Kind == ThemeKind.HighContrast;
            dc.PushTransform(new ScaleTransform(k, k));
            dc.DrawRoundedRectangle(plain ? Theme.Current["Card"] : Solid("#0E4644"), plain ? new Pen(Theme.Current["Ink"], 6) : null, new Rect(4, 4, 248, 248), 58, 58);
            dc.DrawGeometry(plain ? Theme.Current["Ink"] : Solid("#F2F8F5"), null, line); dc.DrawEllipse(plain ? Theme.Current["Sun"] : Solid("#FFB637"), null, new Point(108, 104), 23, 23);
            dc.Pop();
        }
        static Brush Solid(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
    }
}
