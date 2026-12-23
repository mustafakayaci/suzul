// "Eğlenceli": every task is a small story with a punchline. Everything it needs is made of air: a thing rises out of the line and
// sinks back into it.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    public sealed class CharacterPlayful : Character
    {
        const int Laptop = 0, Button = 1, Cursor = 2, Frame = 3, Board = 4, Globe = 5, Glass = 6, Paper = 7, Marked = 8, Pencil = 9, Phones = 10, Note = 11, Ears = 12, Dots = 13, Card = 14, Cloud = 15, Rain = 16, Umbrella = 17, Zs = 18, Count = 19;
        public override string Name { get { return "playful"; } }
        public CharacterPlayful() { Things(Count); EyeGap = 0.37; EyeW = 0.165; EyeH = 0.265; }

        protected override double Still(GlideAct a)
        {
            switch (a)
            {
                case GlideAct.Type: return 1.75; case GlideAct.Click: return 0.6; case GlideAct.Open: return 1.0; case GlideAct.Web: return 1.4; case GlideAct.Look: return 0.9; case GlideAct.Scroll: return 0.75; case GlideAct.Draw: return 1.2; case GlideAct.Media: return 1.72; case GlideAct.Ask: return 1.6;
                case GlideAct.Done: return 1.5; case GlideAct.Warn: return 0.62; case GlideAct.Error: return 1.25; case GlideAct.Sleep: return 4.2; case GlideAct.Think: return 1.3; case GlideAct.Work: return 0.9; default: return 1;
            }
        }

        protected override void Ground(double[] l)
        {
            base.Ground(l);
            switch (act)
            {
                case GlideAct.Web: l[Flat] = 0; l[Lean] = 0.8; l[Flowing] = 1; l[Floor] = 7; break; case GlideAct.Media: l[Flat] = 0.8; break; case GlideAct.Think: l[Floor] = 6; break; case GlideAct.Error: l[Sag] = 0.4; l[Floor] = 9; break;
            }
        }
        protected override double Shaped(double u, double d, double b, double ends)
        {
            if (line[Crest] < 0.001) return 0; double c = (d + 17) / 12.5, e = (d - 14) / 16; return line[Crest] * (-11 * Bell(c) + 2.5 * Bell(e)) * Math.Min(1, ends * 1.5);
        }

        // ---- the acts --------------------------------------------------------------------------------------------------

        protected override void Perform(GlideAct a, double t)
        {
            double[] p = goal; double l, n;
            switch (a)
            {
                case GlideAct.Listen:                                                  // "Kulak kesilmek": it grows ears, and they grow with the voice.
                    n = Math.Sin(t * 1.3) * stir * (1 - heard); p[R] = 7.6; p[Tilt] = 7 * n + 4 * heard * Math.Sin(t * 4.3); p[Q] = -K(t, .02, 0, .14, -.12, .3, .1, .45, 0) - .07 * heard; Look(.55 * n, -.1); p[Wide] = 1.02 + .14 * heard; Use(Ears, heard); break;

                case GlideAct.Think:                                                   // Takes off and circles over three patient dots, eyes on the answer up there.
                    l = Math.Max(0, t - .1); n = l * 2.05; double air = Part(t, .05, .35);
                    p[Q] = K(t, 0, 0, .06, .1, .2, -.12, .45, 0); p[X] = 19 * Math.Sin(n) * Math.Min(1, l / .4); p[H] = 13.6 * air + 1.6 * (1 - Math.Cos(n)) * Math.Min(1, l); p[R] = 7 + .5 * Math.Cos(n); p[Tilt] = 13 * Math.Cos(n) * Math.Min(1, l * 2); Look(.35 * Math.Cos(n), -.75); if (t > .12) Use(Dots, t - .12, p[X]); break;

                case GlideAct.Work:                                                    // Skates along the line, brakes, turns, skates back.
                    n = WorkWay(t); p[R] = 7; p[Tilt] = 14 * n; Look(.95 * Math.Max(-1, Math.Min(1, n * 1.8)), .05); p[Q] = -.05 * Math.Abs(n) + .06 * (1 - Math.Abs(n)); break;

                case GlideAct.Type: Typing(t); break;
                case GlideAct.Click: Clicking(t); break;
                case GlideAct.Open: Opening(t); break;
                case GlideAct.Web: Surfing(t); break;
                case GlideAct.Look: Looking(t); break;
                case GlideAct.Scroll: Scrolling(t); break;
                case GlideAct.Draw: Drawing(t); break;
                case GlideAct.Media: Music(t); break;

                case GlideAct.Ask:                                                     // Holds up a card, wiggles it, then waits with all the time in the world.
                    double calm = 1 - Part(t, 6.8, 7.8); l = Loop(t - 1.6, 4.2); n = K(t, .3, 0, .45, 10, .65, -8, .85, 6, 1.05, 0) + (t > 1.6 ? 3 * Math.Sin((t - 1.6) * 1.5) : 0) * calm;
                    p[Q] = K(t, .02, 0, .15, .1, .35, -.1, .55, 0) - .02 * Math.Sin(t * 2.4) * calm; p[H] = K(t, .12, 0, .3, 2, .5, 0); double hy = K(t, .02, -5, .3, -10); Use(Card, 14.6, hy, n); Hand(10.2, hy + .6, Part(t, .02, .2));
                    if (t < 1.6) Look(K(t, .1, .8, 1, .8, 1.2, 0), K(t, .1, -.55, 1, -.55, 1.2, 0)); else Look(K(l, 1.8, 0, 2, .85, 2.7, .85, 2.9, 0) * calm, K(l, 1.8, 0, 2, -.5, 2.7, -.5, 2.9, 0) * calm); break;

                case GlideAct.Done:                                                    // Crouch, jump, land, a small one after it, content.
                    p[H] = Hop(t, .16, .62, 13) + Hop(t, .76, 1.04, 4.5); p[Q] = -K(t, 0, 0, .14, -.2, .23, .16, .4, 0, .56, .1, .66, -.18, .81, .07, .96, .02, 1.08, -.08, 1.26, 0); p[Dent] = K(t, 0, 0, .14, .5, .2, 0, .58, 0, .66, 1, .8, 0, 1.02, 0, 1.08, .5, 1.26, 0);
                    p[Smile] = K(t, .1, 0, .2, 1, 1.65, 1, 1.8, 0); p[Tilt] = K(t, .16, 0, .38, -11, .62, 0, .9, 6, 1.06, 0); n = K(t, .12, 0, .26, 1, 1.1, 1, 1.35, 0); l = K(t, .13, 0, .28, 1, .56, 1, .66, .1, .81, .8, 1.0, .8, 1.1, .1); double top = -(8.5 + p[H]) + 1.5 - 4.5 * l; Hands(-10.2, top, n, 10.2, top, n); break;

                case GlideAct.Warn:                                                    // One drop, of all places. Looks up, and once it shrugs. These things happen.
                    n = Loop(t, 2.7); bool last = t >= 5.4; double fall = last ? 9 : (n - .22) / .42, hit = last || n < .64 ? 0 : Math.Exp(-(n - .64) * 7); Use(Cloud, last ? 0 : 1.2 * Math.Sin(t * 1.1) * (1 - Part(t, 4.6, 5.4)), fall, last ? 9 : (n - .64) / .25);
                    p[R] = 7.4; p[Q] = .08 + .1 * hit; p[Dent] = .35 + .3 * hit; p[Eye] = last ? .95 : .95 * K(n, .6, 1, .66, .05, .85, .05, .98, 1); p[Sad] = .6; Look(0, last ? .05 : K(n, 0, -.3, .15, -.7, .6, -.7, .95, .1, 1.4, .1, 1.6, 0, 2.4, 0, 2.7, -.3)); l = K(t, 1.5, 0, 1.7, 1, 2.1, 1, 2.35, 0); Hands(-9.7, -3.4 - 2.6 * l, l, 9.7, -3.4 - 2.6 * l, l); break;

                case GlideAct.Error:                                                   // It rains. It opens an umbrella and waits until it is over.
                    l = K(t, .2, 0, .42, 1.12, .56, 1); Use(Rain, t, l); double sway = Math.Sin(Math.Min(t, 5) * 1.8) * (1 - Part(t, 4, 5)); p[R] = 7.4; p[Q] = .1 + K(t, .02, 0, .1, .08, .25, 0, .42, -.08, .7, 0); p[Dent] = .45; p[X] = K(t, .05, 0, .35, -2.5); p[Sad] = .8;
                    p[Eye] = .9 * K(t, .02, .3, .2, 1); Look(K(t, .2, 0, .35, .6, .8, .6, 1.1, 0, 2.6, 0, 2.8, .5, 4.2, .5, 4.5, 0), K(t, .2, -.3, .35, -.7, .9, -.7, 1.2, 0, 2.6, 0, 2.8, -.7, 4.2, -.7, 4.5, 0)); if (t > .1) Use(Umbrella, 7.6, -6.5, -11 + 2.5 * sway, l); Hand(7.6, -6.5, Part(t, .08, .28)); break;

                case GlideAct.Sleep:                                                   // Nods off, starts up once, gives in.
                    n = K(t, 0, .2, .4, 1, 1.5, 1, 1.6, .15, 1.85, .15, 2.4, 1); double quiet2 = 1 - Part(t, 26, 29); l = t < 2.4 ? 0 : Math.Sin((t - 2.4) * 1.45) * quiet2; p[R] = 6.8; p[Nap] = n; Look(0, .4 * n); p[Tilt] = 9 * n; p[Q] = .1 * n - .05 * l - K(t, 1.5, 0, 1.6, .1, 1.8, 0); p[Dent] = .3 * n;
                    if (t > .5 && t < 1.45) Use(Zs, (t - .5) / 1.6); else if (t > 2.6) Use(Zs, t > 27 ? .42 : Frac((t - 2.6) / 3.3)); break;
            }
        }

        // Taps, taps, and then the big Enter that sends the lines up.
        void Typing(double t)
        {
            double[] p = goal; double s = t - .3, n = s < 0 ? 0 : Math.Floor(s / 2.8), l = s < 0 ? 0 : s - n * 2.8; double tap = l < 1.75 ? Math.Sin(Tau * 2.4 * l) * Soft(l / .12) : 0, up = K(l, 1.78, 0, 2.02, 1, 2.08, 1, 2.16, 0), hands = Part(t, .12, .3);
            Use(Laptop, K(t, .06, 0, .3, 1.1, .42, 1), 2 * n + Math.Min(2, .05 + l / .8), 2 * n + 2 * K(l, 2.14, 0, 2.36, 1));
            p[X] = -11 + K(l, 1.8, 0, 2.02, -1.5, 2.16, 1, 2.4, 0); p[H] = 3 * up; p[Q] = .03 * Math.Abs(tap) - K(l, 1.78, 0, 2.0, .13, 2.1, .1, 2.17, -.17, 2.36, .05, 2.5, 0); p[Dent] = K(l, 2.12, 0, 2.18, .9, 2.36, 0); p[Tilt] = 5 + 6 * up - K(l, 2.1, 0, 2.18, -9, 2.4, 0);
            Hands(-.2, -4.6 - 3.6 * Math.Max(0, tap), hands, 5.2 - 2.2 * up, -4.6 - 3.6 * Math.Max(0, -tap) - 8 * up, hands); double read = l < 1.75 ? .55 + .4 * Frac(l / .8) : .8; Look(K(l, 2.35, read, 2.5, 0, 2.72, 0, 2.8, .55), K(l, 1.8, .15, 2.0, -.3, 2.16, .1, 2.5, 0));
        }

        // Aims, winds up, leans its whole weight on the pointer.
        void Clicking(double t)
        {
            double[] p = goal; double l = t < .3 ? .22 + t : .52 + Loop(t - .3, 2.1), m = l > 2.1 ? l - 2.1 : l, grow = Part(t, 0, .2), off = K(m, 0, 1, .3, 1, .52, 1.8, .7, 0, .9, 0, 1.15, 1), press = K(m, .62, 0, .7, 1, .9, 1, 1.04, 0);
            Use(Button, press, m < .7 ? 0 : (m - .7) / .42); if (t > .05) Use(Cursor, -5 + 4.2 * off, -17.6 + 2 * off, press);
            p[X] = 16 + 2.4 * off * grow; p[Tilt] = -12 * (1 - off) * grow; p[Q] = -K(m, .3, 0, .52, .1, .7, -.12, .9, -.06, 1.1, 0); p[Dent] = K(m, .6, 0, .71, .6, .95, 0); Hand(3.8 + 4.2 * off, -5.2 + 2 * off, Part(t, .06, .24));
            Look(K(m, 1.05, -.85, 1.2, 0, 1.95, 0, 2.1, -.85), K(m, 1.05, -.4, 1.2, 0, 1.95, 0, 2.1, -.4)); p[Smile] = K(m, 1.1, 0, 1.2, 1, 1.65, 1, 1.75, 0);
        }

        // Reaches into the line and pulls a window out of it like a blind. It stays open.
        void Opening(double t)
        {
            double[] p = goal; double o = K(t, .1, .05, .33, 1.12, .43, .96, .52, 1), see = Math.Sin((t - 1.9) * 1.1) * Part(t, 1.9, 2.3); Use(Frame, o, K(t, .38, 0, .6, 1)); p[X] = -12 - K(t, .3, 0, .55, 1.5); p[H] = K(t, .12, 0, .3, 3.5, .48, 0);
            p[Q] = -K(t, 0, -.1, .1, -.15, .28, .15, .48, -.08, .65, 0); p[Dent] = K(t, .4, 0, .47, .6, .65, 0); p[Tilt] = K(t, 0, 8, .1, 12, .3, -8, .55, 0) + 3 * see; Hand(1.8, -1.5 - 19 * o, 1 - Part(t, .8, 1.0));
            Look(K(t, 1.1, .8, 1.25, 0) + .5 * see, K(t, .05, .6, .3, -.5, 1.1, -.15, 1.25, 0)); p[Wide] = 1 + .18 * K(t, .15, 0, .3, 1, .9, 1, 1.1, 0); p[Smile] = K(t, 1.25, 0, 1.35, 1, 1.75, 1, 1.85, 0);
        }

        // Hops on a board and rides the line as a wave; every second time it jumps off the lip.
        void Surfing(double t)
        {
            double[] p = goal; double s = Math.Max(0, t - .2), l = Loop(s, 3.6); bool jump = Math.Floor(s / 3.6) % 2 == 1; double air = jump ? Hop(l, 2.35, 2.85, 6) : 0, sway = Math.Sin(s * 3.1), hi = jump ? K(l, 2.3, 0, 2.5, 1, 2.8, 1, 3.0, 0) : 0;
            lineTo[Crest] = t < .05 ? .3 : jump ? K(l, 0, .85, .9, 1, 2.2, 1.05, 2.6, .6, 3.6, .85) : .92 + .1 * Math.Sin(l / 3.6 * Tau - 1); lineTo[Lean] = air > .5 ? .35 : .85; Use(Board, -air, jump ? K(l, 2.3, 0, 2.5, -10, 2.8, 4, 2.95, 0) : 0); Use(Globe, t * .8);
            p[R] = 7.4; p[H] = 3.6 + Hop(t, .02, .26, 3) + air; p[Q] = jump ? -K(l, 2.2, 0, 2.36, -.13, 2.5, .11, 2.75, 0, 2.9, -.15, 3.1, 0) : .03 * sway; p[Tilt] = 5 * sway; p[X] = -1 + .8 * sway; p[Dent] = jump ? K(l, 2.8, 0, 2.88, .8, 3.05, 0) : 0;
            double b = Part(t, .1, .3), cy = -(8.5 + p[H]); Hands(p[X] - 9.4, cy - 1.5 - 2 * sway - 3.5 * hi, b, p[X] + 9.4, cy - 1.5 + 2 * sway - 3.5 * hi, b); Look(.85, -.05); p[Smile] = hi;
        }

        // First it looks at you through the glass, then it searches, then it finds a crumb.
        void Looking(double t)
        {
            double[] p = goal; double l = Loop(t, 4.2), k2 = 1 - Part(l, 1.5, 1.8) * (1 - Part(l, 3.9, 4.15)), x = K(l, 1.4, 1.5, 1.9, -9, 3.1, 3.4, 3.75, 3.4, 4.15, 1.5), step = l > 1.9 && l < 3.1 ? Math.Abs(Math.Sin(l * 7)) : 0, found = Part(l, 2.9, 3.1) * (1 - Part(l, 3.7, 3.9));
            p[X] = x; p[H] = .9 * step; p[Tilt] = 9 * (1 - k2) - 3 * k2; double cx = x + Mix(14.6, 5.4, k2), cy = Mix(-7, -10, k2); Use(Glass, cx, cy, k2, Part(l, 1.8, 2.0) * (1 - Part(l, 3.75, 3.95))); Hand(cx + 7.4, cy + 7.2, Part(t, .05, .24)); Look(.85 * (1 - k2) + .3 * k2, .5 * (1 - k2)); p[Wide] = 1 + .14 * found; p[Lens] = k2;
        }

        // Pushes the page along by hand, then one good fling.
        void Scrolling(double t)
        {
            double[] p = goal; double s = t - .22, n = s < 0 ? 0 : Math.Floor(s / 3.0), l = s < 0 ? 0 : s - n * 3.0, m = l < 1.4 ? l / .7 - Math.Floor(l / .7) : 0, i = Math.Floor(Math.Min(l, 1.39) / .7);
            double hand = l < 1.4 ? K(m, 0, 0, .05, 0, .45, 1, .6, 1, 1, 0) : K(l, 1.4, 0, 1.6, -.2, 1.72, 1.1, 2.1, 1.0, 2.5, 0), roll = l < 1.4 ? 8 * (i + K(m, .05, 0, .45, 1)) : 16 + K(l, 1.6, 0, 1.72, 9) + 23 * (1 - Math.Pow(1 - Clamp((l - 1.7) / .85), 3)); Use(Paper, K(t, .02, .1, .28, 1.05, .38, 1), 48 * n + roll);
            p[X] = -11.5; p[Q] = -(.08 * hand - .03 + K(l, 1.5, 0, 1.62, -.1, 1.74, .07, 2.0, 0)); p[Tilt] = 6 - 5 * hand; Hand(1.8, -6 - 10.5 * hand, Part(t, .08, .26)); double spin = l > 1.72 && l < 2.4 ? Math.Sin((l - 1.72) * 24) * (1 - (l - 1.72) / .68) : 0;
            Look(K(l, 2.45, .85, 2.6, 0, 2.9, 0, 3.0, .85), K(l, 0, .1, 1.5, .1, 2.45, .1, 2.6, 0) + (l < 1.4 ? .45 - .9 * hand : .7 * spin)); p[Wide] = 1 + .14 * K(l, 1.7, 0, 1.8, 1, 2.3, 1, 2.5, 0);
        }

        // "This one": a ring around it in one stroke, then a step back to look at it.
        const double MarkX = -10, MarkY = -13, RingX = 10.4, RingY = 8.4;
        static double RingAt(double q) { return -.6 - Tau * 1.07 * q; }
        void Drawing(double t)
        {
            double[] p = goal; double l = Loop(t, 3.0), q = K(l, .08, .04, .88, 1), a = RingAt(q), hold = Part(l, .92, 1.15) * (1 - Part(l, 2.75, 3.0)); double tx = MarkX + RingX * Math.Cos(a), ty = MarkY + RingY * Math.Sin(a); tx += 6 * hold; ty += (-13 - ty) * .6 * hold; double turn = -34 + 6 * Math.Sin(a) - 5 * hold; bool draws = q > .05 && q < 1;
            Use(Marked, q, 1 - Part(l, 2.35, 2.7), a); Use(Pencil, tx, ty, turn); p[X] = 13.5 + .28 * (tx - MarkX) - 1 + 1.5 * hold; p[H] = draws ? 1.2 * Math.Max(0, -Math.Sin(a)) : 0; p[Tilt] = -8 + .4 * tx * (1 - hold) + 8 * hold; p[Q] = .05 * (draws ? Math.Sin(a) : 0) - K(l, .92, 0, 1.05, .09, 1.25, 0);
            double r = turn * Math.PI / 180; Hand(tx + 11 * Math.Cos(r), ty + 11 * Math.Sin(r), Part(t, .04, .2)); Look(K(l, 1.1, -.85, 1.25, 0, 2.3, 0, 2.45, -.85), K(l, 1.1, -.3, 1.25, 0, 2.3, 0, 2.45, -.3) + (draws ? .3 * Math.Sin(a) : 0)); p[Smile] = K(l, 1.2, 0, 1.3, 1, 2.1, 1, 2.2, 0);
        }

        // Puts the headphones on and lets the beat take over.
        void Music(double t)
        {
            double[] p = goal; double s = Math.Max(0, t - .35), beat = s / .56, f = Frac(beat), into = Soft(s / .4), side = Math.Cos(Math.PI * beat) * into, down = Math.Pow(Math.Max(0, Math.Cos(Tau * f)), 2) * into; p[R] = 7.6; p[X] = 1.8 * side; p[Tilt] = 8 * side; p[H] = 1.8 * (1 - down) * into; p[Q] = .1 * down - .05 * (1 - down) * into; p[Dent] = .5 * down;
            Use(Phones, K(t, 0, -7, .26, 0)); if (t > .4) Use(Note, Loop(t - .4, 2.24) / 2.24, Math.Floor((t - .4) / 2.24) % 2 == 0 ? 1 : -1); double open = K(t, .3, 1, .45, 0); if (s > 1) { double c = Loop(s - 1, 4.5); open = K(c, 2.6, 0, 2.7, 1, 3.6, 1, 3.7, 0); } p[Smile] = 1 - open; Look(.5 * side, -.1);
            double h = K(t, .02, 0, .1, 1, .25, 1, .42, 0), y = -12.5 - K(t, 0, 5, .26, 0); Hands(-9.4, y, h, 9.4, y, h);
        }

        // ---- the things --------------------------------------------------------------------------------------------------

        static readonly Geometry cloudShape = Parse("M -6.6,3.6 A 3.5,3.5 0 0 1 -6.9,-3.2 A 5,5 0 0 1 2,-5 A 4.2,4.2 0 0 1 7,-2.9 A 3.3,3.3 0 0 1 6.8,3.6 Z"), question = Parse("M -3,-3 A 3,3 0 1 1 1.2,-.3 C .3,.2 0,.7 0,1.9"),
            dome = Parse("M -12.5,0 A 12.5,11 0 0 1 12.5,0 Q 8.4,-3.2 4.2,0 Q 0,-3.2 -4.2,0 Q -8.4,-3.2 -12.5,0 Z"), board = Parse("M -14,-2.6 C -8,0 7,.4 14.5,-4 C 11,.6 4,2 -2,1.7 C -8,1.4 -12.6,-.2 -14,-2.6 Z");

        static void Push(DrawingContext dc, double x, double y, double angle, double sx, double sy) { dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new RotateTransform(angle)); dc.PushTransform(new ScaleTransform(sx, sy)); }
        static void Pop(DrawingContext dc) { dc.Pop(); dc.Pop(); dc.Pop(); }
        double Thin(double units) { return Math.Max(units, 1.6 / k); }

        // The globe comes up behind the horizon.
        protected override void Behind(DrawingContext dc)
        {
            double a = Math.Min(1.05, amount[Globe]); if (a <= .02) return; double slope = lineLean(); dc.PushTransform(new RotateTransform(-slope)); double x = Math.Min(27, (Area.Right - PixelX(0)) / k - 9), y = Math.Max(Roof + 8.6, Surface(x) - 8 + 16 * (1 - Math.Min(1, a))), r = 7.5, turn = state[Globe][0]; Pen edge = P(LineColor, Thin(1.8)), thin = P(LineColor, Thin(1.2) * .85);
            bool rises = a < .99; if (rises)
            {
                var over = new double[30]; for (int i = 0; i < 13; i++) { double px = x + (i - 6) * 2; over[2 * i] = px; over[2 * i + 1] = Surface(px) + 1; } over[26] = x + 12; over[27] = Roof - 2; over[28] = x - 12; over[29] = Roof - 2; dc.PushClip(Shape2(true, over));
            }
            var o = new Point(x, y); dc.DrawEllipse(B(Pane), edge, o, r, r); dc.DrawLine(thin, new Point(x - r, y), new Point(x + r, y));
            for (int i = 0; i < 2; i++) { double q = Frac(turn * .5 + i / 2.0) * Math.PI, w = Math.Cos(q) * r; if (Math.Abs(w) > r * .93) continue; var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(new Point(x, y - r), false, false); c.ArcTo(new Point(x, y + r), new Size(Math.Max(.1, Math.Abs(w)), r), 0, false, w > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise, true, true); } g.Freeze(); dc.DrawGeometry(null, thin, g); } if (rises) dc.Pop(); dc.Pop();
        }
        double lineLean() { double lean = line[Lean]; return lean <= .001 ? 0 : Math.Atan((LineUnder(4) - LineUnder(-4)) / (8 * k)) * 180 / Math.PI * lean; }

        // Things that stand on the line, behind the ball.
        protected override void Middle(DrawingContext dc)
        {
            double a; double[] s;
            if ((a = amount[Dots]) > .02)
            {
                // Three dots just above the line; each one ducks a little when the ball flies over it.
                s = state[Dots]; for (int i = 0; i < 3; i++) { double b = Soft((s[0] - .1 * i) / .16) * Math.Min(1, a), x = (i - 1) * 8, near = Bell((s[1] - x) / 6.7), rr = Math.Max(2.4, 1.6 / k) * b; if (b > .05) dc.DrawEllipse(B(Air), null, new Point(x, (-5.2 + 1.4 * near) * b), rr * (1 + .15 * near), rr * (1 - .15 * near)); }
            }
            if ((a = amount[Laptop]) > .02)
            {
                s = state[Laptop]; Push(dc, 3, 0, 0, .5 + .5 * a, a); double lid = Math.PI / 2 * s[0], tx = 3.5 * Math.Sin(lid) - 7 * Math.Cos(lid), ty = -15 * Math.Sin(lid) + 2.6 * Math.Cos(lid); bool low = Area.Height < 36; int rows = low ? 2 : 3; double gap = low ? 5.2 : 4.3;
                dc.DrawGeometry(B(LineColor), P(LineColor, 1.4), Shape2(true, 4, -3.2, 20, -3.2, 14, -.9, -5, -.9)); Geometry screen = Shape2(true, 4, -3.4, 20, -3.4, 20 + tx, -3.4 + ty, 4 + tx, -3.4 + ty); dc.DrawGeometry(B(Pane), P(LineColor, Thin(1.9)), screen);
                if (s[0] > .5) { dc.PushClip(screen); double top = -3.4 + ty + (low ? 4.6 : 4); for (int i = (int)Math.Floor(s[2]); i <= s[1] && i < s[2] + rows; i++) { double w = Math.Min(1, s[1] - i) * (i % 3 == 0 ? 10.2 : i % 3 == 1 ? 7.4 : 9), y = top + (i - s[2]) * gap + .4, x = 4 + tx * (-3.4 - y) / 15 + 2.8; if (w > .3) dc.DrawLine(P(OnPane, Thin(1.9)), new Point(x + .6, y), new Point(x + .6 + w, y)); } dc.Pop(); }
                Pop(dc);
            }
            if ((a = amount[Button]) > .02)
            {
                s = state[Button]; double press = s[0]; Push(dc, -12.5 - press * .6, -18 * Math.Min(1, a) + press * .8, 0, a * (1 - .08 * press), a * (1 - .12 * press)); dc.DrawRoundedRectangle(B(Pane), P(LineColor, Thin(1.8)), new Rect(-10.5, -5, 21, 10), 5, 5); if (press > .05) dc.DrawRoundedRectangle(B(LineColor), null, new Rect(-10.5 * press, -5 * press, 21 * press, 10 * press), 5 * press, 5 * press); Pop(dc);
                if (s[1] > 0 && s[1] < 1) { double q = s[1]; for (int i = -1; i <= 1; i++) { double g = (-90 + i * 34) * Math.PI / 180, r1 = 7.6 + 2.4 * q, r2 = r1 + 3.6 * (1 - Part(q, .4, 1)); if (r2 - r1 < .4) continue; double high = Roof + 1.2; dc.DrawLine(P(Sun, Thin(1.9)), new Point(-13 + r1 * Math.Cos(g) * 1.5, Math.Max(high, -18 + r1 * Math.Sin(g))), new Point(-13 + r2 * Math.Cos(g) * 1.5, Math.Max(high, -18 + r2 * Math.Sin(g)))); } }
            }
            if ((a = amount[Frame]) > .02)
            {
                s = state[Frame]; double h = 20 * s[0] * Math.Min(1, a), y = -1 - h; if (h > .6)
                {
                    var round = new RectangleGeometry(new Rect(0, y, 26, h), 3, Math.Min(3, h / 2)); dc.DrawGeometry(B(Pane), null, round); dc.PushClip(round); dc.DrawRectangle(B(LineColor), null, new Rect(0, y, 26, 5)); dc.DrawEllipse(B(Gap), null, new Point(3.8, y + 2.9), 1.15, 1.15); dc.Pop();
                    dc.DrawGeometry(null, P(LineColor, 2), round); double q = s[1] * Math.Min(1, a); for (int i = 0; i < 3; i++) { double e = Soft(q * 1.8 - i * .4); if (e > .05) dc.DrawRoundedRectangle(B(OnPane), null, new Rect(6.2 + i * 6.8 - 2.2 * e, y + 12.2 - 2.2 * e, 4.4 * e, 4.4 * e), 1.1, 1.1); }
                }
            }
            if ((a = amount[Paper]) > .02)
            {
                s = state[Paper]; double h = Math.Min(20 * s[0] * Math.Min(1, a), -7.6 - Roof), top = -4.5 - h, half = 7.1 * Math.Min(1, a); var page = new Rect(9.5 - half, top, 2 * half, h + 1);
                if (h > 1) { dc.DrawRectangle(B(Air), null, page); dc.PushClip(new RectangleGeometry(page)); double o = s[1] - Math.Floor(s[1] / 12) * 12; int b = (int)Math.Floor(s[1] / 12) * 3; for (int i = 0; i < 10; i++) { double y = top + 3 + i * 4 - o; int q = ((i + b) % 6 + 6) % 6; double w = q == 2 || q == 5 ? 4.4 : q == 1 ? 6.6 : 8.2; dc.DrawLine(P(Gap, Thin(1.7)), new Point(5.4, y), new Point(5.4 + w, y)); } dc.Pop(); }
                foreach (double y in new[] { top, -3.2 }) dc.DrawRoundedRectangle(B(Air), P(Gap, 1.1 / k), new Rect(9.5 - 10.6 * a, y - 2.7, 21.2 * a, 5.4), 2.7, 2.7);
            }
            if ((a = amount[Marked]) > .02)
            {
                s = state[Marked]; double g = Math.Min(1, a); dc.DrawRoundedRectangle(B(Air), null, new Rect(MarkX - 4.6 * g, MarkY - 2.9 * g, 9.2 * g, 5.8 * g), 1.6, 1.6); double w = 2.5 * s[1] * g; if (s[0] > .01 && w > .3)
                {
                    int n = Math.Max(2, (int)(44 * s[0])); var ring = new StreamGeometry(); using (StreamGeometryContext c = ring.Open()) for (int i = 0; i <= n; i++) { double q = s[0] * i / n, e = RingAt(q), grow = 1 + .04 * Math.Sin(q * 9) + .04 * q; var z = new Point(MarkX + RingX * grow * Math.Cos(e), MarkY + RingY * grow * Math.Sin(e)); if (i == 0) c.BeginFigure(z, false, false); else c.LineTo(z, true, true); } ring.Freeze(); dc.DrawGeometry(null, P(Sun, w), ring);
                }
            }
            if ((a = amount[Board]) > .02) { s = state[Board]; Push(dc, 0, s[0] - 2.1 * a, s[1], a, a); dc.DrawGeometry(B(Air), P(Gap, 2.2 / k), board); dc.DrawGeometry(B(Air), null, board); Pop(dc); }
            if ((a = amount[Cloud]) > .02)
            {
                s = state[Cloud]; double y = Math.Max(-28, Roof + 6.6), g = Math.Min(1.05, a), head = Ball.Y - Rad * SY; if (s[1] > 0 && s[1] < 1) Drop(dc, Ball.X, Mix(y + 4, head - 1, s[1] * s[1]), Math.Min(1, a) * Soft(s[1] / .2)); Push(dc, s[0], y - 3 * (1 - Math.Min(1, a)), 0, g, g * .92); dc.DrawGeometry(B(Air), null, cloudShape); Pop(dc); Splash(dc, s[2]);
            }
            if ((a = amount[Rain]) > .02) Shower(dc, Math.Min(1, a));
            if ((a = amount[Note]) > .02) { s = state[Note]; double q = s[0], g = Soft(q / .12) * Soft((1 - q) / .18) * Math.Min(1, a); if (g > .05) { Push(dc, s[1] * (15 + 2 * Math.Sin(q * 7)), Math.Max(Roof + 5.8 * g, -12 - 12 * q), 10 * Math.Sin(q * 8), g, g); dc.DrawEllipse(B(Air), null, new Point(-1.2, 3), 2.7, 2.2); dc.DrawGeometry(null, P(Air, Thin(1.7)), Shape2(false, .8, 3, .8, -4.4, 4.2, -2.6)); Pop(dc); } }
            if (amount[Zs] > .02) Zed(dc, state[Zs][0]);
        }

        // Rain over the whole stage; the umbrella keeps the middle dry.
        void Shower(DrawingContext dc, double a)
        {
            double[] s = state[Rain]; double[] at = { -14.5, 15.5, 6 }, late = { -.5, -.15, -.85 };
            for (int i = 0; i < 3; i++) { double t = s[0] - late[i]; const double p = 1.1; double q = Frac(t / p), began = s[0] - q * p; if (began > 4.2) continue; double w = at[i], end = i == 2 ? (s[1] > .5 ? -27 : -16) : Surface(w) - 3, top = Roof + 3.6; Drop(dc, w, Mix(top, end, .35 * q + .65 * q * q), a * .95 * Soft(q / .12) * (1 - Soft((q - .88) / .12))); }
        }

        protected override void OnHead(DrawingContext dc, bool front)
        {
            double a; if (!front && (a = amount[Ears]) > .02)
            {
                double h = state[Ears][0], size = Math.Min(1.1, a) * (.8 + .4 * h);
                for (int i = -1; i <= 1; i += 2)
                {
                    Push(dc, 0, 0, i * (-36 - 6 * h), i, 1); dc.PushTransform(new TranslateTransform(Rad * .84, 0)); dc.PushTransform(new ScaleTransform(size, size)); dc.DrawEllipse(B(Sun), null, new Point(2.6, 0), 3.9, 4.5);
                    dc.Pop(); dc.Pop(); Pop(dc);
                }
            }
            if (front && (a = amount[Phones]) > .02)
            {
                double g = .6 + .4 * Math.Min(1.05, a), lift = Math.Max(state[Phones][0], Roof + Rad * SY + 4.4 - Ball.Y); if (state[Phones][0] > -.5) lift = state[Phones][0]; Push(dc, 0, lift, 0, SX * g, SY * g); double w = Rad + .6; var band = new StreamGeometry(); using (StreamGeometryContext c = band.Open()) { c.BeginFigure(new Point(-w, -1), false, false); c.ArcTo(new Point(w, -1), new Size(w + .3, Rad + 2.2), 0, false, SweepDirection.Clockwise, true, true); } band.Freeze();
                dc.DrawGeometry(null, P(Gap, 4.2), band); dc.DrawGeometry(null, P(Air, Thin(2.2)), band); for (int i = -1; i <= 1; i += 2) dc.DrawRoundedRectangle(B(Air), P(Gap, 1.1 / k), new Rect(i * w - 2.4, -4, 4.8, 8.6), 2.3, 2.3); Pop(dc);
            }
        }

        protected override bool LensEye(int side, double lens, ref double x, ref double y, ref double w, ref double h, ref double open) { if (side < 0) x -= .08 * Rad * lens; return side < 0 || lens < .5; }

        // Things in front of the ball.
        protected override void Front(DrawingContext dc)
        {
            double a; double[] s;
            if ((a = amount[Card]) > .02)
            {
                s = state[Card]; double g = Math.Min(1.05, a); Push(dc, s[0], s[1] * Math.Min(1, a), s[2], g, g); double high = Math.Min(17, -Roof + s[1] - .6); dc.DrawRoundedRectangle(B(Air), P(Gap, 1.1 / k), new Rect(-8.5, -high - .2, 17, 17), 3.2, 3.2); dc.PushTransform(new TranslateTransform(0, -high + 8.3)); dc.DrawGeometry(null, P(Gap, 2.7), question); dc.DrawEllipse(B(Gap), null, new Point(0, 5.6), 1.6, 1.6); dc.Pop(); Pop(dc);
            }
            if ((a = amount[Cursor]) > .02) { s = state[Cursor]; double g = 1.08 * Math.Min(1.05, a); Push(dc, s[0], s[1] * Math.Min(1, a), 0, g, g); dc.DrawGeometry(B(Air), P(Gap, 2.8), Arrow); dc.DrawGeometry(B(Air), P(Air, .5), Arrow); Pop(dc); }
            if ((a = amount[Pencil]) > .02) { s = state[Pencil]; double g = Math.Min(1.05, a); Push(dc, s[0], s[1] * Math.Min(1, a), s[2], g, g); Geometry body = Shape2(true, 0, 0, 5, -2.4, 16, -2.4, 16, 2.4, 5, 2.4); dc.DrawGeometry(B(Air), P(Gap, 2.4), body); dc.DrawGeometry(B(Air), P(Air, .6), body); Pop(dc); }
            if ((a = amount[Umbrella]) > .02)
            {
                s = state[Umbrella]; double o = Math.Max(.14, s[3]); Push(dc, s[0], s[1] * Math.Min(1, a), s[2], a, a); dc.DrawLine(P(Gap, 4), new Point(0, 2), new Point(0, -13)); dc.DrawLine(P(Air, Thin(1.9)), new Point(0, 2), new Point(0, -17)); dc.PushTransform(new TranslateTransform(0, -9.4)); dc.PushTransform(new ScaleTransform(o, 1.1 - .15 * o)); dc.DrawGeometry(B(Air), P(Gap, 1), dome); dc.DrawLine(P(Air, Thin(1.8)), new Point(0, -10), new Point(0, -12)); dc.Pop(); dc.Pop(); Pop(dc);
            }
            if ((a = amount[Glass]) > .02) Lens2(dc, Math.Min(1.05, a));
        }

        // Before the face the eye is big; over the line it shows what lies there, larger.
        void Lens2(DrawingContext dc, double a)
        {
            double[] s = state[Glass]; double x = s[0], y = s[1], q = 7.4 * a, crumb = s[3], w = Thin(2.1), near = s[2]; const double Zoom = 1.5; dc.DrawLine(P(Gap, 5.2), new Point(x + q * .74, y + q * .74), new Point(x + q * 1.28, y + q * 1.25)); dc.DrawLine(P(Air, 3), new Point(x + q * .74, y + q * .74), new Point(x + q * 1.28, y + q * 1.25));
            if (crumb > .02) dc.DrawEllipse(B(Sun), null, new Point(18, -2 * crumb), 2 * crumb, 2 * crumb); var glass = new EllipseGeometry(new Point(x, y), q, q);
            if (near > .5) { dc.DrawEllipse(B(Sun), null, new Point(x, y), q, q); double o = Openness, g = a * (near - .5) * 2; dc.DrawEllipse(B(EyeColor), null, new Point(x + .5, y), 2.5 * g * (1 + .2 * (1 - o)), Math.Max(.6, 3.9 * o) * g); }
            else
            {
                dc.DrawGeometry(B(Pane), null, glass); dc.PushClip(glass); double zy = -(y + 4) / (Zoom - 1); dc.PushTransform(new ScaleTransform(Zoom, Zoom, x, zy)); dc.PushTransform(ToPixels); dc.DrawGeometry(B(LineColor), null, Band(0, 1, Weight)); dc.Pop(); if (crumb > .02) dc.DrawEllipse(B(Sun), null, new Point(18, -2 * crumb), 2.2 * crumb, 2.2 * crumb); dc.Pop(); dc.Pop();
            }
            dc.DrawEllipse(null, P(Gap, w + 2.2 / k), new Point(x, y), q, q); dc.DrawEllipse(null, P(Air, w), new Point(x, y), q, q);
        }
    }
}
