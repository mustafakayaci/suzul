// Who rides the line of the bar. The marigold ball itself is the character: at rest it is the plain ball of GlideLine, to the pixel;
// while Süzül does something it grows a little, opens two eyes and acts out what is going on. This file holds what is the same for all
// characters: time, the change from one act to the next, the line, the ball, eyes, hands, trail. Each character has a file of its own.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    /// <summary>What Süzül is doing, as far as the eye is concerned.</summary>
    public enum GlideAct { Rest, Listen, Think, Work, Type, Click, Open, Web, Look, Scroll, Draw, Media, Ask, Done, Warn, Error, Sleep }

    public abstract class Character
    {
        // ---- the numbers of a pose. Lengths are units of the stage: a ball at work has the radius 8, and 42 units are the height of the
        // line area of the open bar. x to the right, y down, angles in degrees. The origin of the stage is the top of the line at U.
        protected const int U = 0, X = 1, H = 2, R = 3, Q = 4, Tilt = 5, LookX = 6, LookY = 7, Eye = 8, Smile = 9, Nap = 10, Sad = 11, Wide = 12, Lens = 13, Dent = 14, AX = 15, AY = 16, AP = 17, BX = 18, BY = 19, BP = 20, N = 21;
        // The line under an act. Floor: how high it lies over the lower edge. Flat: a quiet place under the stage. Lean: the stage tilts with the line.
        protected const int Wave = 0, Flat = 1, Lift = 2, Sag = 3, Alarm = 4, Floor = 5, Flowing = 6, Lean = 7, Crest = 8, Bass = 9, Stream = 10, M = 11;

        protected const double Weight = 3.2, Small = 3.8, Tau = Math.PI * 2;
        /// <summary>A step is shown at least this long, however short it was; the work itself never waits for it.</summary>
        public const double HoldSeconds = 0.9;
        const double Edge = 34;                                    // pixels a stage keeps from both ends of the line

        /// <summary>The line at rest with its sway, rides, hops, strolls and loops.</summary>
        public GlideShape Shape = new GlideShape();
        /// <summary>Device pixels per unit, 1.5 at 150 %. A stage that stands still stands on whole pixels.</summary>
        public double Pixels = 1;
        /// <summary>The bar waits and somebody is there: the line sways.</summary>
        public bool Idle;

        protected GlideAct act = GlideAct.Rest; GlideAct? next;
        protected double clock, life, since, heard, stir = 1, flow, phase, level, left = 1, leftNow = 1;
        double quiet, on, play = -1, wake, blinkIn = 3, blinkAt = -1, ripple = -1, rippleSize, lastDent, tail; int playing, blinks; bool begun, settled;
        readonly double[] off = new double[N], offV = new double[N], speed = new double[N], soon = new double[N], idle = new double[N];
        protected readonly double[] pose = new double[N], goal = new double[N], line = new double[M], lineTo = new double[M];
        protected double[] amount; double[] pull; bool[] want, stick; protected double[][] state; double[][] stateTo;

        protected Character() { Things(0); Neutral(pose); Neutral(goal); Ground(line); }

        /// <summary>The character of the settings; anything unknown is the glider.</summary>
        public static Character Make(string name)
        {
            switch (name) { case "playful": return new CharacterPlayful(); case "minimal": return new CharacterMinimal(); case "ball": return new BallCharacter(); default: return new CharacterGlider(); }
        }
        public static readonly string[] Names = { "glider", "playful", "minimal", "ball" };
        public abstract string Name { get; }

        /// <summary>How many things this character can hold.</summary>
        protected void Things(int count)
        {
            amount = new double[count]; pull = new double[count]; want = new bool[count]; stick = new bool[count]; state = new double[count][]; stateTo = new double[count][];
            for (int i = 0; i < count; i++) { state[i] = new double[4]; stateTo[i] = new double[4]; }
        }
        /// <summary>One thing at a time: the old one is gone before the next one rises.</summary>
        protected bool OneThing;

        // ---- what the bar says -----------------------------------------------------------------------------------------

        /// <summary>Words are coming in, not only silence.</summary>
        public bool Hears;
        /// <summary>Loudness of the voice, 0 to 1.</summary>
        public virtual double Level { get { return level; } set { level = double.IsNaN(value) ? 0 : Math.Max(0, Math.Min(1, value)); } }
        /// <summary>Time left to answer, 1 to 0. While it asks, the character walks back along the line.</summary>
        public virtual double Left { get { return left; } set { left = double.IsNaN(value) ? 1 : Math.Max(0, Math.Min(1, value)); } }
        /// <summary>The text cursor over the line; the plain ball stands under it.</summary>
        public double? Caret { get { return Shape.Caret; } set { Shape.Caret = value; } }

        static bool IsTool(GlideAct a) { return a >= GlideAct.Type && a <= GlideAct.Media; }

        /// <summary>What is on stage. A step that is on stage stays for a moment; of those that come meanwhile only the newest is kept.</summary>
        public virtual GlideAct Act
        {
            get { return act; }
            set
            {
                if (value == act) { next = null; return; }
                bool now = value == GlideAct.Listen || value == GlideAct.Ask || value == GlideAct.Error || value == GlideAct.Rest || !IsTool(act) || since >= HoldSeconds;
                if (now) Begin(value); else next = value;
            }
        }
        void Begin(GlideAct a)
        {
            act = a; next = null; clock = since = 0; begun = true; quiet = 0; stir = 1; settled = false; flow -= Math.Round(flow);
            for (int i = 0; i < amount.Length; i++) stick[i] = amount[i] > 0.05;
        }

        /// <summary>Ends a small act of the waiting ball; it is the plain ball again in a moment.</summary>
        public virtual void Quiet() { play = -1; }
        /// <summary>Exactly the resting picture: a good moment to change the character.</summary>
        public virtual bool Plain { get { return on <= 0 && wake <= 0 && play < 0 && act == GlideAct.Rest; } }

        /// <summary>The same line, the same place: from here another character goes on.</summary>
        public virtual void TakeOver(Character old) { Shape = old.Shape; Shape.Mood = LineMood.Rest; Idle = old.Idle; Pixels = old.Pixels; level = old.level; left = leftNow = old.left; life = old.life; hat.From(old.hat); }

        // ---- time ------------------------------------------------------------------------------------------------------

        // The moment an act comes to a calm stop. What runs has none.
        static double End(GlideAct a) { switch (a) { case GlideAct.Done: return 2.4; case GlideAct.Warn: case GlideAct.Error: return 6; case GlideAct.Ask: return 8; case GlideAct.Sleep: return 30; default: return double.MaxValue; } }
        const double DoneBack = 1.9;
        bool Ended { get { return act == GlideAct.Rest || clock >= End(act) || act == GlideAct.Listen && quiet >= 6; } }

        /// <summary>It moves so slowly that 22 pictures a second are enough.</summary>
        public virtual bool Calm
        {
            get
            {
                if (on < 1 || blinkAt >= 0 || ripple >= 0 || heard > 0.004) return false;
                return act == GlideAct.Sleep && clock > 2.6 || act == GlideAct.Listen && quiet > 1 || act == GlideAct.Ask && clock > 2.4 || act == GlideAct.Open && clock > 2.4;
            }
        }

        /// <summary>Moves time on. False when nothing will change any more, apart from the slow sway of the waiting line.</summary>
        public virtual bool Step(double seconds)
        {
            double rest = Math.Max(0, Math.Min(0.1, seconds)); bool more = settled = false; if (rest <= 0) return true;
            int n = (int)Math.Ceiling(rest / 0.018); for (int i = 0; i < n; i++) more = Tick(rest / n); return Dressed(rest) || more;
        }

        // ---- the New Year hat, see Season.cs -----------------------------------------------------------------------------

        readonly SantaHat hat = new SantaHat(); readonly Snowfall snow = new Snowfall();
        /// <summary>A few flakes while it waits.</summary>
        public void Snow() { snow.Begin(); }
        protected bool Dressed(double dt) { bool falls = snow.Step(dt); return Season.Hat && hat.Step(dt, act == GlideAct.Sleep || act == GlideAct.Error || act == GlideAct.Warn ? 1 : 0) || falls; }
        protected void Undisturbed() { hat.Rest(); snow.Stop(); }
        /// <summary>Hat and snow over the line with the plain ball; box is where that line was drawn, roof the highest place for the hat.</summary>
        protected void Winter(DrawingContext dc, Theme t, Rect box, double roof)
        {
            if (Season.Hat) { Point at = GlideLine.BallAt(Shape, box, Weight, Small); hat.At = at; dc.PushTransform(new TranslateTransform(at.X, at.Y)); hat.Draw(dc, t, Small * Shape.DotSize, at.Y - roof, 1, 0); dc.Pop(); }
            if (snow.On) { double room = Math.Max(1, box.Height / 2 - Small - Weight / 2); snow.Draw(dc, t, new Rect(box.Left, roof, box.Width, box.Height), delegate(double u) { return box.Top + box.Height / 2 + Small * 0.75 + Shape.Y(u, room); }); }
        }

        bool Tick(double dt)
        {
            bool stage = act != GlideAct.Rest && !(act == GlideAct.Done && clock >= DoneBack);
            life += dt; since += dt; clock += dt * (IsTool(act) || act == GlideAct.Think || act == GlideAct.Work ? 1 - 0.4 * Soft((since - 6) / 3) : 1);      // long work needs no hurry in the corner of the eye
            if (next.HasValue && since >= HoldSeconds) { Begin(next.Value); stage = true; }
            if (Shape.Mood != LineMood.Rest) Shape.Mood = LineMood.Rest; Shape.Idle = Idle && act == GlideAct.Rest; bool more = Shape.Step(dt);

            // The small acts of the waiting ball: it wakes for them and is the plain ball again before they end.
            if (play >= 0) { play += dt; if (play >= PlaySeconds[playing] || Caret.HasValue || on >= 1) play = -1; else more = true; }
            double up = play < 0 ? 0 : Part(play, 0, 0.25) * (1 - Part(play, PlaySeconds[playing] - 0.38, PlaySeconds[playing] - 0.05)); wake += (up - wake) * (1 - Math.Exp(-dt / 0.03)); if (up == 0 && wake < 0.004 || on >= 1) wake = 0; if (wake > 0) more = true;

            double voice = act == GlideAct.Listen ? Math.Min(1, level * 1.15) : 0; heard += (voice - heard) * (1 - Math.Exp(-dt / (voice > heard ? 0.045 : 0.16))); if (heard < 0.002 && voice == 0) heard = 0; if (heard > 0) more = true;
            quiet = act == GlideAct.Listen && level < 0.02 ? quiet + dt : 0; double wide = quiet > 4 ? 0 : 1; stir += (wide - stir) * (1 - Math.Exp(-dt / 0.28)); if (wide == 0 && stir < 0.003) stir = 0;
            leftNow = act != GlideAct.Ask || clock >= End(GlideAct.Ask) ? left : leftNow + (left - leftNow) * (1 - Math.Exp(-dt / 0.12));

            bool fresh = begun && on <= 0; on = Math.Max(0, Math.Min(1, on + (stage ? dt / 0.3 : -dt / (0.42 + 0.75 * Math.Abs(pose[U] - Shape.Dot))))); if (on > 0 && on < 1) more = true;
            if (on > 0 || stage) Play(dt, fresh, ref more); else { pose[U] = Shape.Dot; Array.Clear(speed, 0, N); Array.Clear(off, 0, N); Array.Clear(offV, 0, N); for (int i = 0; i < amount.Length; i++) amount[i] = pull[i] = 0; ripple = -1; lastDent = 0; begun = false; }

            // Blinks come at uneven times, never at the start of an act.
            if (blinkAt >= 0) { blinkAt += dt; if (blinkAt > 0.16) blinkAt = -1; else more = true; }
            else if (on >= 1 && !Ended && since > 0.6 || on <= 0 && wake > 0.98) { blinkIn -= dt; if (blinkIn <= 0) { blinkAt = 0; blinks++; blinkIn = 3 + 3 * Frac(blinks * 0.618); } }
            bool trail = on >= 1 && act == GlideAct.Work || on <= 0 && play >= 0 && (playing == 0 || playing == 2) && wake > 0.9; tail += ((trail ? 1 : 0) - tail) * (1 - Math.Exp(-dt / 0.09)); if (tail < 0.01) tail = 0;
            return more || !Ended;
        }

        void Play(double dt, bool fresh, ref bool more)
        {
            double t = Math.Min(clock, End(act));
            if (begun) { Aim(Math.Min(t + 0.004, End(act))); Array.Copy(goal, soon, N); }
            Aim(t);
            if (begun)
            {
                // The new act takes over from wherever everything is, with the speed it has.
                for (int i = 0; i < N; i++) { double v = (soon[i] - goal[i]) / 0.004; if (fresh) { pose[i] = i == U ? Shape.Dot : goal[i]; speed[i] = i == U ? 0 : v; } off[i] = pose[i] - goal[i]; offV[i] = speed[i] - v; }
                foreach (int h in new[] { AX, BX }) if (pose[h + 2] < 0.02) off[h] = off[h + 1] = offV[h] = offV[h + 1] = 0;
                if (fresh) Array.Copy(lineTo, line, M); begun = false;
            }
            double worst = 0;
            for (int i = 0; i < N; i++)
            {
                double w = i == U ? 7.6 : i == Eye || i == Smile || i >= AX ? 17 : 13, e = Math.Exp(-w * dt), k = (offV[i] + w * off[i]) * dt; off[i] = (off[i] + k) * e; offV[i] = (offV[i] - w * k) * e;
                double v = goal[i] + off[i]; speed[i] = (v - pose[i]) / dt; pose[i] = v; worst = Math.Max(worst, Math.Abs(off[i]) * (i == U ? 60 : 1));
            }
            for (int i = 0; i < M; i++) { line[i] += (lineTo[i] - line[i]) * (1 - Math.Exp(-dt / (i == Crest ? 0.06 : 0.1))); worst = Math.Max(worst, Math.Abs(lineTo[i] - line[i]) * 0.5); }
            flow += dt * line[Flowing]; phase += dt * (0.75 + 0.9 * heard);
            for (int i = 0; i < amount.Length; i++)
            {
                if (want[i]) { pull[i] += (330 * (1 - amount[i]) - 24 * pull[i]) * dt; amount[i] += pull[i] * dt; worst = Math.Max(worst, Math.Abs(1 - amount[i])); for (int j = 0; j < 4; j++) state[i][j] = stick[i] && since < 0.3 ? state[i][j] + (stateTo[i][j] - state[i][j]) * (1 - Math.Exp(-dt / 0.05)) : stateTo[i][j]; }
                else { pull[i] = 0; amount[i] = Math.Max(0, amount[i] - dt / (OneThing ? 0.12 : 0.16)); worst = Math.Max(worst, amount[i]); }
            }
            // A landing runs outwards along the line.
            if (pose[Dent] > 0.55 && lastDent <= 0.55) Ripple(Math.Min(1, pose[Dent]));
            lastDent = pose[Dent]; if (ripple >= 0) { ripple += dt; if (ripple > 1.1) ripple = -1; more = true; }
            if (worst > 0.006) more = true;
        }

        /// <summary>A small wave runs along the line from the ball to both sides.</summary>
        protected void Ripple(double size) { ripple = 0; rippleSize = size; }

        void Aim(double t)
        {
            Neutral(goal); goal[U] = Place(t); Ground(lineTo); for (int i = 0; i < want.Length; i++) want[i] = false;
            Perform(act, t);
            // A hand that is not needed goes where it is, one that comes appears at its work.
            foreach (int h in new[] { AX, BX }) if (goal[h + 2] < 0) { goal[h] = pose[h]; goal[h + 1] = pose[h + 1]; goal[h + 2] = 0; }
        }

        static void Neutral(double[] p) { Array.Clear(p, 0, N); p[U] = 0.72; p[R] = 8; p[Eye] = p[Wide] = 1; p[AP] = p[BP] = -1; }

        /// <summary>The line of an act, before the character changes it.</summary>
        protected virtual void Ground(double[] l)
        {
            Array.Clear(l, 0, M); l[Floor] = 6; l[Wave] = 0.3; l[Flat] = 1; l[Flowing] = 0.4;
            switch (act)
            {
                case GlideAct.Rest: l[Flat] = 0; l[Wave] = 0.8; l[Flowing] = 0; l[Floor] = 9; break;
                case GlideAct.Listen: l[Flat] = 0; l[Wave] = 0.25; l[Flowing] = 0; l[Floor] = 11.5; break;
                case GlideAct.Think: l[Flat] = 0.5; l[Wave] = 0.45; break;
                case GlideAct.Work: l[Flat] = 0; l[Wave] = 0.6; l[Flowing] = 0.6; l[Floor] = 9.5; break;
                case GlideAct.Ask: l[Wave] = 0; l[Flowing] = 0; break;
                case GlideAct.Done: l[Flat] = 0; l[Wave] = 0.2; l[Lift] = 0.5; l[Flowing] = 0; l[Floor] = 7.5; break;
                case GlideAct.Warn: l[Wave] = 0; l[Sag] = 0.25; l[Flowing] = 0; l[Floor] = 8.5; break;
                case GlideAct.Error: l[Wave] = 0; l[Sag] = 0.5; l[Alarm] = 1; l[Flowing] = 0; l[Floor] = 10; break;
                case GlideAct.Sleep: l[Flat] = 0; l[Wave] = 0.45; l[Flowing] = 0; l[Floor] = 9; break;
            }
        }

        // Everything happens where the ball rests, so that nothing runs about without a reason.
        double width = 166;
        double Place(double t)
        {
            double edge = Math.Min(0.5, Edge / width), rest = Math.Max(edge, Math.Min(1 - edge, 0.72));
            switch (act)
            {
                case GlideAct.Rest: return 0.75;
                case GlideAct.Listen: return 0.5;
                case GlideAct.Ask: { double low = Math.Min(rest, Math.Max(0.06, 11 / width)); return low + (rest - low) * leftNow; }
                case GlideAct.Work: return 0.5 + 0.36 * Math.Sin(t * 1.5 + WorkStart);
                default: return rest;
            }
        }
        /// <summary>It sets off towards the middle at once: this is the angle of the resting place on the way back.</summary>
        protected static readonly double WorkStart = Math.PI - Math.Asin((0.72 - 0.5) / 0.36);
        protected static double WorkWay(double t) { return Math.Cos(t * 1.5 + WorkStart); }

        /// <summary>The act as a function of time: writes the pose into goal, the line into lineTo, and names its things with Use.</summary>
        protected abstract void Perform(GlideAct a, double t);
        /// <summary>The one moment that tells the act best; shown when animations are off in Windows.</summary>
        protected abstract double Still(GlideAct a);

        protected void Hands(double ax, double ay, double ap, double bx, double by, double bp) { goal[AX] = ax; goal[AY] = ay; goal[AP] = ap; goal[BX] = bx; goal[BY] = by; goal[BP] = bp; }
        protected void Hand(double x, double y, double power) { goal[AX] = x; goal[AY] = y; goal[AP] = power; }
        protected void Look(double x, double y) { goal[LookX] = x; goal[LookY] = y; }
        protected void Use(int which) { Use(which, 0, 0, 0, 0); }
        protected void Use(int which, double a, double b = 0, double c = 0, double d = 0)
        {
            if (OneThing) for (int i = 0; i < amount.Length; i++) if (i != which && amount[i] > 0.04) return;
            want[which] = true; double[] s = stateTo[which]; s[0] = a; s[1] = b; s[2] = c; s[3] = d;
        }
        protected double Amount(int which) { return amount[which]; }

        /// <summary>Jumps to the calm still picture of the act; used without animations.</summary>
        public virtual void Settle()
        {
            Undisturbed(); if (next.HasValue) Begin(next.Value); if (settled) { if (act == GlideAct.Rest) Shape.Settle(); if (act == GlideAct.Ask) Freeze(); return; }
            settled = true; begun = false; play = blinkAt = ripple = -1; wake = tail = 0; Shape.Mood = LineMood.Rest; Shape.Idle = false; Shape.Settle(); clock = Still(act); since = 1; quiet = 99; stir = 0; heard = act == GlideAct.Listen ? 0.45 : 0; phase = 0.3; flow = 0; way.Clear();
            on = act == GlideAct.Rest ? 0 : 1; Freeze();
        }
        double stillK, stillWidth;                                 // the room the still picture was made for
        void Freeze()
        {
            stillK = k; stillWidth = width; leftNow = left; for (int i = 0; i < amount.Length; i++) amount[i] = 0; Aim(clock); Array.Copy(goal, pose, N); Array.Copy(lineTo, line, M); Array.Clear(off, 0, N); Array.Clear(offV, 0, N); Array.Clear(speed, 0, N);
            for (int i = 0; i < amount.Length; i++) { amount[i] = want[i] ? 1 : 0; pull[i] = 0; Array.Copy(stateTo[i], state[i], 4); } lastDent = pose[Dent];
        }

        // ---- while it waits --------------------------------------------------------------------------------------------

        // Ride, hop, stroll and loop are the ways of GlideShape and last as long as there; the fifth is a look around.
        static readonly double[] PlaySeconds = { 3.8, 1.5, 3.4, 1.5, 3.2 };
        public const int Plays = 5;

        /// <summary>One small act while it waits, 0 to 4. False when it has something else to do.</summary>
        public virtual bool Play(int which)
        {
            if (act != GlideAct.Rest || on > 0 || play >= 0 || Caret.HasValue) return false; which = ((which % Plays) + Plays) % Plays;
            if (which < GlideShape.Acts && !Shape.Play(which)) return false; playing = which; play = 0; return true;
        }
        /// <summary>Size of the awake ball in pixels: a little more for the look around.</summary>
        double Awake { get { return playing == 4 ? 6.4 : 5.2; } }

        /// <summary>How it holds itself in a small act; the place comes from GlideShape.</summary>
        protected virtual void Wait(int which, double t, double[] p)
        {
            double v = Math.Max(-1, Math.Min(1, Shape.Speed * 5));
            switch (which)
            {
                case 0: case 2: p[LookX] = 0.9 * v; p[LookY] = 0.1; p[Tilt] = 9 * v; p[Q] = -0.05 * Math.Abs(v); break;
                case 1: { double a = Hop(t, 0, 0.87, 1), b = Hop(t, 0.87, 1.5, 1); p[LookY] = -0.5 * a - 0.2 * b; p[Q] = -0.13 * (1 - Math.Max(a, b)) * Part(t, 0.02, 0.1) + 0.24 * Bump(t, 0.87, 0.07) + 0.02; break; }
                case 3: { double s = Soft(t / 1.5) * Tau; p[LookX] = 0.7 * Math.Cos(s) * Part(t, 0, 0.2); p[LookY] = -0.35 * Math.Sin(s / 2); p[Tilt] = 18 * Math.Sin(s); break; }
                default: { double s = K(t, .4, 0, .6, -1, 1.05, -1, 1.3, 1, 1.75, 1, 1.95, 0); p[LookX] = 0.9 * s; p[LookY] = -0.15 * Math.Abs(s); p[Tilt] = 7 * s; break; }
            }
        }
        /// <summary>The line under the waiting ball lifts by this many pixels, d units away from it.</summary>
        protected virtual double WaitBump(int which, double t, double d) { return 0; }

        // ---- small mathematics -----------------------------------------------------------------------------------------

        protected static double Soft(double x) { return x <= 0 ? 0 : x >= 1 ? 1 : x * x * (3 - 2 * x); }
        protected static double Clamp(double x) { return x < 0 ? 0 : x > 1 ? 1 : x; }
        protected static double Part(double t, double a, double b) { return Soft((t - a) / (b - a)); }
        protected static double Mix(double a, double b, double k) { return a + (b - a) * k; }
        protected static Color Mix(Color a, Color b, double k) { k = Clamp(k); return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }
        protected static double Frac(double x) { return x - Math.Floor(x); }
        protected static double Loop(double t, double length) { return t <= 0 ? 0 : t - Math.Floor(t / length) * length; }
        protected static double Hop(double t, double a, double b, double height) { if (t <= a || t >= b) return 0; double x = (t - a) / (b - a); return 4 * height * x * (1 - x); }
        protected static double Bump(double t, double at, double wide) { double x = (t - at) / wide; return Math.Exp(-x * x); }
        protected static double Bell(double x) { return Math.Exp(-x * x); }
        /// <summary>A dying swing that starts at 1.</summary>
        protected static double Ring(double t, double rate, double fade) { return t < 0 ? 0 : Math.Exp(-fade * t) * Math.Cos(rate * t); }
        /// <summary>Soft way through pairs of time and value.</summary>
        protected static double K(double t, params double[] k)
        {
            if (t <= k[0]) return k[1];
            for (int i = 2; i < k.Length; i += 2) if (t < k[i]) return k[i - 1] + (k[i + 1] - k[i - 1]) * Soft((t - k[i - 2]) / (k[i] - k[i - 2]));
            return k[k.Length - 1];
        }

        // ---- colours: the same meaning for every character -------------------------------------------------------------

        /// <summary>Ball and hands are Sun, always. What it holds is Air. A pane is a screen, a window, a button; marks lie on it. Gap is the card behind everything.</summary>
        protected Color Sun, Air, LineColor, Pane, OnPane, Gap, EyeColor; protected bool HighContrast;
        readonly Dictionary<int, SolidColorBrush> brushes = new Dictionary<int, SolidColorBrush>();

        void Colours(Theme t, double m)
        {
            HighContrast = t.Kind == ThemeKind.HighContrast; bool dark = t.Kind == ThemeKind.Dark; Sun = t.Sun; Air = t.Air; Gap = t.Card; LineColor = Mix(t.Air, t.Danger, line[Alarm] * m);
            Pane = HighContrast ? t.Card : dark ? t.Fill : Mix(t.Card, t.Fill, 0.22); OnPane = HighContrast ? t.Ink : dark ? t.OnFill : t.Air; EyeColor = HighContrast ? t.OnFill : dark ? t.Card : t.Ink;
        }
        protected SolidColorBrush B(Color c)
        {
            int key = c.A << 24 | c.R << 16 | c.G << 8 | c.B; SolidColorBrush b; if (brushes.TryGetValue(key, out b)) return b;
            if (brushes.Count > 200) brushes.Clear(); b = new SolidColorBrush(c); b.Freeze(); brushes[key] = b; return b;
        }
        protected Pen P(Color c, double w) { var p = new Pen(B(c), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }

        // ---- the picture -----------------------------------------------------------------------------------------------

        Theme theme; Rect box; double m, room, sink, lower, stageX, floor, ballU, ballPx;
        /// <summary>Pixels per unit.</summary>
        protected double k = 1;
        /// <summary>The highest place a thing may reach, in units over the line (negative). Fit: things are a little smaller while the line is still on its way down.</summary>
        protected double Roof, Fit = 1;
        /// <summary>Units from the stage to the right end of the line.</summary>
        protected double Beside { get { return Math.Max(Edge, 0.28 * width) / k; } }
        /// <summary>A character that bends the line into its things fits them itself.</summary>
        protected virtual bool FitsItself { get { return false; } }
        /// <summary>Middle of the ball on the stage, its radius, and how it is stretched.</summary>
        protected Point Ball; protected double Rad, SX, SY;
        readonly double[] now = new double[N];
        /// <summary>For tests: where the ball was drawn last, in pixels, and its radius.</summary>
        internal Point SeenAt; internal double SeenSize; internal bool Holding { get { return next.HasValue; } }

        /// <summary>Draws the line and the ball into the line area: 42 high while something runs, 52 while it hears words, 36 on the open bar, 30 on the pill.</summary>
        public virtual void Draw(DrawingContext dc, Rect area, Theme theme)
        {
            if (area.Width < 8 || area.Height < 6) return; if (area.Size != box.Size) way.Clear();
            box = area; this.theme = theme; width = Math.Max(24, area.Width); m = Soft(on); Colours(theme, m); room = Math.Max(1, box.Height / 2 - Small - Weight / 2);
            if (m <= 0 && wake <= 0) { Rect low = box; low.Y += Season.Lower(box.Height); GlideLine.Draw(dc, Shape, low, Weight, Small, theme.Air, theme.Sun); Winter(dc, theme, low, box.Top - (box.Height <= 31 ? 1 : 0)); SeenAt = new Point(box.Left + Shape.Dot * box.Width, double.NaN); SeenSize = Small; return; }
            k = Math.Max(0.5, Math.Min(1.05, box.Height / 42)); if (settled && (k != stillK || width != stillWidth)) Freeze(); double over = box.Height <= 31 ? 1 : 0;

            // A bigger ball that hops needs room above it: the line gives way while it is awake.
            lower = Season.Lower(box.Height); sink = playing == 0 || playing == 2 ? 0 : Math.Max(0, Math.Min(6, box.Height / 2 - Small * 0.75 - 0.42 * room - Weight / 2 - 1) - lower);
            Array.Clear(idle, 0, N); idle[Eye] = idle[Wide] = 1; if (wake > 0) Wait(playing, Math.Max(0, play < 0 ? PlaySeconds[playing] : play), idle);
            for (int i = 0; i < N; i++) now[i] = m >= 1 ? pose[i] : Mix(i == Eye || i == Wide ? 1 : idle[i] * wake, pose[i], m);
            // The stage stands where the ball stands; while it stands still, on whole pixels.
            double u = Clamp(Mix(Shape.Dot, pose[U], m)), still = m * line[Flat] * Soft(1 - Math.Abs(speed[U]) * 25); stageX = box.Left + u * box.Width; stageX += (Math.Round(stageX * Pixels) / Pixels - stageX) * still;
            ballPx = stageX + pose[X] * k * m; ballU = Clamp((ballPx - box.Left) / box.Width); u = Clamp((stageX - box.Left) / box.Width);
            floor = LineAt(u) - Weight / 2 * GlideShape.Taper(u); floor += (Math.Round(floor * Pixels) / Pixels - floor) * still; Roof = (box.Top - over + 0.8 - floor) / k; Fit = Math.Max(0.2, Math.Min(1, -Roof / 33.8));
            double lean = line[Lean] * m, slope = lean <= 0.001 ? 0 : Math.Atan((LineAt(Math.Min(1, u + 0.02)) - LineAt(Math.Max(0, u - 0.02))) / (0.04 * box.Width)) * 180 / Math.PI * lean;

            double r = Mix(Mix(Small, Awake, wake), pose[R] * k, m), q = now[Q]; SX = 1 + q; SY = 1 / (1 + q); Rad = r / k;
            double foot = LineAt(ballU) - Weight / 2 * GlideShape.Taper(ballU); foot = Mix(foot, floor, lean); double gap = Mix(1.6, 0.5 * k, m), top = box.Top + r * SY - Mix(Mix(3, over, wake), over, m) + 0.2 + (lower > 0 ? 0.72 * r * Math.Max(m, wake) : 0), space = Math.Max(1, foot - gap - r * SY - top), jump = Math.Max(0, Mix(Shape.Hop * room, pose[H] * k, m));
            jump /= Math.Pow(1 + Math.Pow(jump / space, 8), 0.125);                                             // jumps lower where the room is lower, never flat against the edge
            double y = Math.Max(top, foot - gap - r * SY - jump); Ball = new Point((ballPx - stageX) / k, (y - floor) / k); SeenAt = new Point(ballPx, y); SeenSize = r;

            for (int i = 0; i <= Points; i++) table[i] = LineAt(i / (double)Points);
            Trail(dc, SeenAt, r);
            Matrix place = Matrix.Identity; place.Scale(k, k); place.Rotate(slope); place.Translate(stageX, floor); var stage = new MatrixTransform(place); stage.Freeze();
            bool fits = Fit < 0.999 && !FitsItself; Transform fit = fits ? new ScaleTransform(Fit, Fit) : null;
            dc.PushTransform(stage); if (fits) dc.PushTransform(fit); if (m > 0) Behind(dc); if (fits) dc.Pop(); dc.Pop();
            DrawLine(dc);
            dc.PushTransform(stage); if (fits) dc.PushTransform(fit); if (m > 0) Middle(dc); if (fits) dc.Pop(); BallAndFace(dc); if (fits) dc.PushTransform(fit); if (m > 0) Front(dc); if (fits) dc.Pop(); if (m > 0) { HandAt(dc, now[AX], now[AY], now[AP]); HandAt(dc, now[BX], now[BY], now[BP]); } dc.Pop();
            if (snow.On) snow.Draw(dc, theme, box, LineAt);
        }

        /// <summary>Things behind the line, on the line, and in front of the ball. The origin is the top of the line; one unit is k pixels.</summary>
        protected virtual void Behind(DrawingContext dc) { }
        protected virtual void Middle(DrawingContext dc) { }
        protected virtual void Front(DrawingContext dc) { }

        /// <summary>Height of the line at u, in pixels of the picture.</summary>
        protected double LineAt(double u)
        {
            double rest = 0; if (m < 1) { rest = box.Top + lower + box.Height / 2 + Small * 0.75 + Shape.Y(u, room); if (wake > 0) rest += wake * (sink - k * WaitBump(playing, play < 0 ? 9 : play, (u - Shape.Dot) * box.Width / k)); if (m <= 0) return rest; }
            double x = box.Left + u * box.Width, d = (x - stageX) / k, b = (x - ballPx) / k, ends = Math.Max(0, Math.Sin(Math.PI * u)), env = Math.Pow(ends, 1.3), s = (x - ballPx) / (0.2 * box.Width), own;
            own = line[Wave] * 6 * Math.Sin(Tau * (u - flow)) * ends * (1 - line[Flat] * Bell(d / 27));
            if (heard > 0) own += heard * env * (0.62 * Math.Sin(Tau * (1.35 * u - phase)) + 0.38 * Math.Sin(Tau * (2.6 * u + phase * 0.62))) * 7.5;
            own += -line[Lift] * 12 * (u * u * u - 0.37) + line[Sag] * 8 * Bell(s) + pose[Dent] * 2.6 * Math.Exp(-b * b / 110);
            if (ripple >= 0) { double far = Math.Abs(b) - ripple * 95; own += rippleSize * 2.4 * Math.Exp(-ripple * 3.4) * Math.Cos(far / 5.2) * Math.Exp(-far * far / 160) * Math.Min(1, ripple / 0.06) * env; }
            own += Shaped(u, d, b, ends);
            double y = box.Bottom - line[Floor] * k + own * k; y = Math.Min(y, box.Bottom - 2 * GlideShape.Taper(u)); return m >= 1 ? y : rest + (y - rest) * m;
        }
        /// <summary>What the character itself does to the line, in units, down is positive. d: from the stage, b: from the ball.</summary>
        protected virtual double Shaped(double u, double d, double b, double ends) { return 0; }

        const int Points = 96; readonly double[] table = new double[Points + 1];           // the line of this picture; things ask for it often
        double Quick(double u) { double x = Clamp(u) * Points; int i = Math.Min(Points - 1, (int)x); return table[i] + (table[i + 1] - table[i]) * (x - i); }
        protected virtual void DrawLine(DrawingContext dc) { dc.DrawGeometry(B(LineColor), null, Band(0, 1, Weight)); }

        /// <summary>The band of the line between two places on it.</summary>
        protected StreamGeometry Band(double from, double to, double weight)
        {
            int n = Math.Max(6, (int)((to - from) * Points)); var ys = new double[n + 1]; var up = new Point[n + 1]; var down = new Point[n + 1]; double step = (to - from) * box.Width / n; for (int i = 0; i <= n; i++) ys[i] = Quick(from + (to - from) * i / n);
            for (int i = 0; i <= n; i++)
            {
                int a = Math.Max(0, i - 1), b = Math.Min(n, i + 1); double u = from + (to - from) * i / n, slope = (ys[b] - ys[a]) / ((b - a) * step), t = weight / 2 * GlideShape.Taper(u) * (1 + 0.35 * heard), q = Math.Sqrt(1 + slope * slope), x = box.Left + u * box.Width;
                up[i] = new Point(x + slope / q * t, ys[i] - t / q); down[n - i] = new Point(x - slope / q * t, ys[i] + t / q);
            }
            var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(up[0], true, true); c.PolyLineTo(up, false, true); c.PolyLineTo(down, false, true); } g.Freeze(); return g;
        }
        // For characters that bend the line into things: places on the stage and on the line, and back.
        protected double PixelX(double x) { return stageX + x * k; }
        protected double LineUnder(double x) { return Quick((stageX + x * k - box.Left) / box.Width); }
        protected double TaperAt(double px) { return GlideShape.Taper(Clamp((px - box.Left) / box.Width)); }
        /// <summary>Height of the line at x units, on the stage: 0 where the stage stands.</summary>
        protected double Surface(double x) { return (LineUnder(x) - Weight / 2 * TaperAt(stageX + x * k) - floor) / k; }
        protected Rect Area { get { return box; } }
        protected Transform ToPixels { get { var t = new MatrixTransform(1 / k, 0, 0, 1 / k, -stageX / k, -floor / k); t.Freeze(); return t; } }

        // ---- the ball --------------------------------------------------------------------------------------------------

        protected void BallAndFace(DrawingContext dc)
        {
            double tilt = now[Tilt];
            dc.PushTransform(new TranslateTransform(Ball.X, Ball.Y)); if (tilt != 0) dc.PushTransform(new RotateTransform(tilt));
            OnHead(dc, false); dc.PushTransform(new ScaleTransform(SX, SY)); dc.DrawEllipse(B(Sun), null, new Point(0, 0), Rad, Rad); Eyes(dc); dc.Pop(); OnHead(dc, true);
            if (lower > 0) { hat.At = SeenAt; dc.PushTransform(new ScaleTransform(SX, SY)); hat.Draw(dc, theme, Rad, (Ball.Y - Roof) / SY, 1 / k, Clamp(-now[LookY])); dc.Pop(); }
            if (tilt != 0) dc.Pop(); dc.Pop();
        }
        /// <summary>Ears, headphones: things that move with the head. Its middle is the origin.</summary>
        protected virtual void OnHead(DrawingContext dc, bool front) { }

        // Every character looks out of its own eyes: distance from the middle, width and height in parts of the radius.
        protected double EyeGap = 0.36, EyeW = 0.155, EyeH = 0.25, EyeY = -0.08;

        void Eyes(DrawingContext dc)
        {
            double show = Soft((Rad * k - 4) / 1.1); if (show < 0.03) return; double px = 1 / k, r = Rad, open = Clamp(now[Eye]) * (blinkAt < 0 ? 1 : 1 - Math.Sin(Math.PI * blinkAt / 0.16)), smile = Clamp(now[Smile]), nap = Clamp(now[Nap]), bow = Math.Max(smile, nap), lens = Clamp(now[Lens]);
            double lx = Math.Max(-1, Math.Min(1, now[LookX])), ly = Math.Max(-1, Math.Min(1, now[LookY])), w = Math.Max(0.87 * px, EyeW * r) * now[Wide] * show, h = Math.Max(1.4 * px, EyeH * r) * now[Wide] * show, gap = Math.Max(EyeGap * r * (1 - 0.12 * Math.Abs(lx)), w + 1.02 * px * show) * (1 + 0.16 * Math.Max(Clamp(now[Sad]), nap));
            for (int side = -1; side <= 1; side += 2)
            {
                double x = side * gap + 0.29 * r * lx, y = r * (EyeY + 0.3 * ly), ew = w * (1 - 0.14 * Math.Max(0, side * lx)), eh = h, far = Math.Max(0, Math.Abs(x) + ew - 0.9 * r); x -= Math.Sign(x) * far; if (r * 0.1 < px * 0.6) ew = Math.Max(ew, 0.85 * px * show);
                double lid = open; if (lens > 0.01 && !LensEye(side, lens, ref x, ref y, ref ew, ref eh, ref lid)) continue;
                double turn = (bow < 0.5 ? -18 : 14) * side * Clamp(now[Sad]); bool turned = turn != 0; if (turned) dc.PushTransform(new RotateTransform(turn, x, y));
                if (bow < 0.5) { double o = lid * (1 - bow * 1.8); dc.DrawEllipse(B(EyeColor), null, new Point(x, y), ew * (1 + 0.25 * (1 - o)), Math.Max(0.62 * px * show, eh * o)); }
                else
                {
                    // Closed: a small bow, up when it is happy, down when it sleeps.
                    double half = 0.215 * r * show, up = (smile >= nap ? 0.34 : -0.2 + 0.12 * Clamp(now[Sad])) * r * show * (bow - 0.5) * 2; var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(x - half, y + up * 0.5), false, false); c.QuadraticBezierTo(new Point(x, y - up * 1.15), new Point(x + half, y + up * 0.5), true, true); } g.Freeze();
                    dc.DrawGeometry(null, P(EyeColor, Math.Max(1.3 * px, 0.18 * r) * show), g);
                }
                if (turned) dc.Pop();
            }
        }
        /// <summary>One eye behind a glass. False: this eye is not drawn.</summary>
        protected virtual bool LensEye(int side, double lens, ref double x, ref double y, ref double w, ref double h, ref double open) { return true; }
        /// <summary>How far the eyes are open right now, blink included.</summary>
        protected double Openness { get { return Clamp(now[Eye]) * (blinkAt < 0 ? 1 : 1 - Math.Sin(Math.PI * blinkAt / 0.16)); } }

        // A hand buds at the side of the ball and goes to its work from there; never across the face.
        void HandAt(DrawingContext dc, double x, double y, double power)
        {
            double a = Clamp(power) * m; if (a < 0.04) return; double e = Soft(a), dx = x - Ball.X, dy = y - Ball.Y, d = Math.Max(0.1, Math.Sqrt(dx * dx + dy * dy)), away = Rad * 0.9, go = away + Math.Max(0, d - away) * e, r = 2.6 * e, gap = 1.1 / k * e; x = Ball.X + dx / d * go; y = Math.Max(Roof + r, Ball.Y + dy / d * go);
            dc.DrawEllipse(B(Gap), null, new Point(x, y), r + gap, r + gap); dc.DrawEllipse(B(Sun), null, new Point(x, y), r, r);
        }

        // The way it came, as one soft tail; only where it really travels.
        struct Spot { public double Time; public Point At; } readonly List<Spot> way = new List<Spot>();
        void Trail(DrawingContext dc, Point ball, double r)
        {
            if (settled || tail <= 0 || HighContrast) { way.Clear(); return; }
            if (way.Count == 0 || life > way[way.Count - 1].Time) way.Add(new Spot { Time = life, At = ball }); while (way.Count > 0 && life - way[0].Time > 0.4) way.RemoveAt(0);
            var p = new List<Point> { ball }; double length = 0; const double Most = 22;
            for (int i = way.Count - 2; i >= 0 && length < Most; i--) { Point a = p[p.Count - 1], b = way[i].At; double l = (b - a).Length; if (l < 0.35) continue; if (length + l > Most) { b = a + (b - a) * ((Most - length) / l); l = Most - length; } p.Add(b); length += l; }
            double show = Soft((length - 5) / 10) * tail; if (show < 0.03 || p.Count < 3) return; int n = p.Count; var left = new Point[n]; var right = new Point[n]; double done = 0;
            for (int i = 0; i < n; i++)
            {
                Vector v = p[Math.Min(n - 1, i + 1)] - p[Math.Max(0, i - 1)]; if (v.Length < 0.01) v = new Vector(1, 0); v.Normalize(); if (i > 0) done += (p[i] - p[i - 1]).Length; double w = r * 0.6 * Math.Pow(Math.Max(0, 1 - done / length), 0.8); left[i] = p[i] + new Vector(-v.Y, v.X) * w; right[n - 1 - i] = p[i] - new Vector(-v.Y, v.X) * w;
            }
            var g = new StreamGeometry { FillRule = FillRule.Nonzero }; using (StreamGeometryContext c = g.Open()) { c.BeginFigure(left[0], true, true); c.PolyLineTo(left, false, true); c.PolyLineTo(right, false, true); } g.Freeze();
            Color c0 = Sun, c1 = Sun; c0.A = (byte)(90 * show); c1.A = 0; var fade = new LinearGradientBrush(c0, c1, ball, p[n - 1]) { MappingMode = BrushMappingMode.Absolute }; fade.Freeze(); dc.DrawGeometry(fade, null, g);
        }

        // ---- small shapes that several characters use --------------------------------------------------------------------

        protected static StreamGeometry Shape2(bool closed, params double[] xy)
        {
            var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(xy[0], xy[1]), closed, closed); for (int i = 2; i < xy.Length; i += 2) c.LineTo(new Point(xy[i], xy[i + 1]), true, true); } g.Freeze(); return g;
        }
        protected static Geometry Parse(string d) { Geometry g = Geometry.Parse(d); g.Freeze(); return g; }
        static readonly Geometry drop = Parse("M 0,-3.6 C .8,-1.7 2,-.6 2,.7 A 2,2 0 1 1 -2,.7 C -2,-.6 -.8,-1.7 0,-3.6 Z");
        /// <summary>The pointer of every screen; its tip is the origin.</summary>
        protected static readonly Geometry Arrow = Parse("M 0,0 L 0,13.6 L 3.4,10.7 L 5.6,15.7 L 8.5,14.4 L 6.3,9.5 L 10.6,9.2 Z");

        /// <summary>A drop of rain. It grows instead of fading in, so it is whole in every contrast.</summary>
        protected void Drop(DrawingContext dc, double x, double y, double size)
        {
            if (size < 0.05) return; y = Math.Max(y, Roof + 3.6 * size); dc.PushTransform(new MatrixTransform(size, 0, 0, size, x, y)); dc.DrawGeometry(B(Air), null, drop); dc.Pop();
        }
        /// <summary>It breaks on the head: three droplets leave at the side, outwards and down. q runs from 0 to 1 in a quarter of a second.</summary>
        protected void Splash(DrawingContext dc, double q)
        {
            if (q <= 0 || q >= 1) return; double r = 0.95 / k * (q < 0.6 ? 1 : 1 - Soft((q - 0.6) / 0.4)), w = Rad * SX, h = Rad * SY;
            foreach (double[] d in new[] { new[] { -0.62, -0.86, -6.5, 1.5 }, new[] { 0.55, -0.9, 7.5, -0.5 }, new[] { 0.86, -0.55, 4.5, 5 } }) dc.DrawEllipse(B(Air), null, new Point(Ball.X + d[0] * w + d[2] * q, Math.Max(Roof + r, Ball.Y + d[1] * h + d[3] * q - 5 * q * (1 - q))), r, r);
        }
        /// <summary>One z that drifts up from the sleeper; q from 0 to 1.</summary>
        protected void Zed(DrawingContext dc, double q)
        {
            if (q <= 0 || q >= 1) return; double s = Mix(1.7, 2.5, q) * Soft(q / 0.15) * Soft((1 - q) / 0.2); if (s < 0.3) return; double x = Ball.X + Rad * 0.75 + 3 + 6 * q + 0.8 * Math.Sin(q * 7), y = Math.Max(Roof + s + 1, Ball.Y - Rad * 0.5 - 3 - 9 * q);
            dc.DrawGeometry(null, P(Air, Math.Max(1.6, 1.3 / k) * Math.Min(1, s / 1.6)), Shape2(false, x - s, y - s, x + s, y - s, x - s, y + s, x + s, y + s));
        }
    }

    /// <summary>Just the ball: the line and the ball as they always were, without a face and without things.</summary>
    public sealed class BallCharacter : Character
    {
        public override string Name { get { return "ball"; } }
        LineMood Mood
        {
            get
            {
                switch (act)
                {
                    case GlideAct.Rest: case GlideAct.Sleep: return LineMood.Rest; case GlideAct.Listen: return Hears ? LineMood.Hear : LineMood.Listen; case GlideAct.Think: return LineMood.Think; case GlideAct.Ask: return LineMood.Ask;
                    case GlideAct.Done: return LineMood.Done; case GlideAct.Warn: return LineMood.Warn; case GlideAct.Error: return LineMood.Error; default: return LineMood.Work;
                }
            }
        }
        public override GlideAct Act { get { return act; } set { act = value; Shape.Mood = Mood; } }
        public override double Level { get { return Shape.Level; } set { Shape.Level = value; } }
        public override double Left { get { return Shape.Left; } set { Shape.Left = value; } }
        public override bool Calm { get { return false; } }
        // From here the others go on with the same line and the same place, so only the colour has to be back.
        public override bool Plain { get { return act == GlideAct.Rest && Shape.Alarm < 0.004; } }
        public override bool Step(double seconds) { Shape.Mood = Mood; Shape.Idle = Idle; life += seconds; bool more = Shape.Step(seconds); return Dressed(seconds) || more; }
        public override void Settle() { Undisturbed(); Shape.Mood = Mood; Shape.Idle = false; Shape.Settle(); }
        public override void TakeOver(Character old) { base.TakeOver(old); Shape.Level = old.Level; Shape.Left = old.Left; }
        public override bool Play(int which) { return Shape.Play(which); }
        public override void Draw(DrawingContext dc, Rect area, Theme t)
        {
            if (area.Width < 8 || area.Height < 6) return; SeenAt = new Point(area.Left + Shape.Dot * area.Width, double.NaN); SeenSize = Small;
            Rect low = area; low.Y += Season.Lower(area.Height) * (1 - Math.Min(1, 2 * Shape.Voice + Shape.Sag)); GlideLine.Draw(dc, Shape, low, Weight, Small, Mix(t.Air, t.Danger, Shape.Alarm), Mix(t.Sun, t.Danger, Shape.Alarm)); Winter(dc, t, low, area.Top - (area.Height <= 31 ? 1 : 0));
        }
        protected override void Perform(GlideAct a, double t) { }
        protected override double Still(GlideAct a) { return 0; }
    }
}
