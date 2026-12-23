// The moving picture at the top of the README. The bar, the card, the arrow and the pointer are those of Süzül, moved on by the clock of the film; the window behind them is made up.
// The waits are the measured ones: a new task with Claude takes a little over two seconds, a click that Süzül knows a few tenths.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Suzul
{
    static partial class ReadmePictures
    {
        static double Soften(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
        static double Land(double t) { t = Math.Max(0, Math.Min(1, t)); return 1 - (1 - t) * (1 - t) * (1 - t); }

        sealed class Cue { public double At; public Action Do; public Cue(double at, Action what) { At = at; Do = what; } }

        /// <summary>The desktop with a letter somebody is writing. One plain colour: a GIF has too few colours for a soft gradient.</summary>
        static void Desk(DrawingContext dc, double w, double h)
        {
            dc.DrawRectangle(Paint(Dark ? "#17292A" : "#CFDCD8"), null, new Rect(0, 0, w, h)); Color air = (Color)ColorConverter.ConvertFromString(Dark ? "#0FCFE5E0" : "#3CFFFFFF"); GlideLine.Draw(dc, new GlideShape(), new Rect(-w * .14, 330 - h * .2, w * 1.3, h * .7), h * .13, 0.1, air, air);
            var r = new Rect(190, 146, 620, 310); App(dc, r, "Letter"); Say(dc, "Hello Grandma,", 17, true, Ink, r.X + 44, r.Y + 58); Lines(dc, new Rect(r.X + 44, r.Y + 98, 520, 78), 4); Lines(dc, new Rect(r.X + 44, r.Y + 192, 400, 58), 3);
        }

        static void HeroFilm(string file)
        {
            const double W = 1000, H = 560, End = 11.6, Out = .45; const int each = 6; double keep = zoom; zoom = 1.2; var gif = new Gif((int)(W * zoom), (int)(H * zoom), each); UiMonitor m = Screen(W, H);
            double t = 0, opened = 99, spoke = 0, clicked = 99, asked = 99, left = 99; double r = DisplayAt.Right - 24, row = DisplayAt.Y + 92; var scale = new Point(r - 160, row + 2 * 58 + 25); var light = new Point(r - 38, row + 58 + 25);
            var over = new OverlayScene(); var bar = new BarView(); BarModel b = bar.Model; b.Brain = true; b.SetMic(true, 0); b.Touched = -99999; var card = (Border)LogicalTreeHelper.FindLogicalNode(bar.Root, "Card"); Size from = new Size(), to = new Size(); double turned = -9; bool dirty = true;
            Action<string, double, List<Cue>> say = delegate(string words, double at, List<Cue> into)
            {
                string[] w = words.Split(' '); for (int i = 0; i < w.Length; i++) { string now = string.Join(" ", w, 0, i + 1); into.Add(new Cue(at + i * .19, delegate { b.Hear(now); spoke = t; dirty = true; })); }
            };
            // The card, as the program shows it: it comes, writes, and goes when the next command is given.
            var answer = new AnswerView(); Size full = answer.Set("It is at **125%** now. Open the list to change it.", Screen(1920, 1080)); var rider = new GlideLine { Margin = new Thickness(9, 4, 9, 0) }; rider.Choose(Settings.Current.Character); answer.Take(rider); var room = new Size(full.Width + 80, full.Height + 110); answer.Pose(new Rect(40, 60, full.Width, full.Height), 1, 0, 0, 1, 1); Shot(answer.Root, room.Width, room.Height, 1); bool glad = false;
            var cues = new List<Cue>();
            cues.Add(new Cue(.35, delegate { b.Touched = 999999; dirty = true; })); say("Show me where display scaling is", .6, cues);
            cues.Add(new Cue(1.8, delegate { b.Set(StatusKind.Thinking, "Show me where display scaling is"); dirty = true; }));
            cues.Add(new Cue(3.2, delegate { b.Set(StatusKind.Working, "Opening the display settings"); b.Doing = GlideAct.Open; opened = t; dirty = true; }));
            cues.Add(new Cue(3.65, delegate { b.Set(StatusKind.Working, "Display scaling is here"); b.Doing = GlideAct.Draw; dirty = true; over.Add(MarkKind.Arrow, new Rect(scale, new Size(0, 0)), "Display scaling is here", 9000, m, new Rect(scale.X, DisplayAt.Y, 400, 180), t * 1000); }));
            cues.Add(new Cue(4.0, delegate { asked = t; b.Set(StatusKind.Done, "Done · 2.3 s · Claude"); dirty = true; }));
            say("Click night light", 7.0, cues); cues.Add(new Cue(7.0, delegate { left = t; foreach (Mark k in over.Marks) k.Life = Math.Min(k.Life, t * 1000 - k.Born + Suzul.Mark.FadeMs); }));
            cues.Add(new Cue(7.8, delegate { b.Set(StatusKind.Working, "Click night light"); b.Doing = GlideAct.Click; dirty = true; over.Glide(new Point(560, 420), light, 320, t * 1000); }));
            cues.Add(new Cue(8.16, delegate { clicked = t; over.Add(MarkKind.Ripple, new Rect(light, new Size(0, 0)), "", 460, m, Rect.Empty, t * 1000); }));
            cues.Add(new Cue(8.25, delegate { b.Set(StatusKind.Done, "Done · 0.4 s · here"); dirty = true; }));
            cues.Sort(delegate(Cue x, Cue y) { return x.At.CompareTo(y.At); });
            int next = 0, frames = (int)Math.Round(End * 100 / each); System.Windows.Media.Imaging.BitmapSource first = null;
            for (int n = 0; n < frames; n++)
            {
                double dt = each / 100.0; t = n * dt; while (next < cues.Count && cues[next].At <= t + 1e-6) cues[next++].Do();
                if (dirty) { Size was = new Size(card.Width, card.Height); bool begin = double.IsNaN(was.Width) || n == 0; bar.Refresh(100000, delegate { return 0; }, false); to = bar.Target; from = begin ? to : was; turned = t; dirty = false; }
                double grow = Land((t - turned + dt) / .26); card.Width = from.Width + (to.Width - from.Width) * grow; card.Height = from.Height + (to.Height - from.Height) * grow;
                bar.Line.Level = b.Kind == StatusKind.Hearing && t - spoke < .3 ? .45 + .4 * Math.Abs(Math.Sin(t * 9)) : 0; bar.Root.Measure(new Size(720, 360)); bar.Root.Arrange(new Rect(0, 0, 720, 360)); bar.Root.UpdateLayout(); bar.Line.Pose(dt);
                double letters = Math.Max(0, (t - asked - .15) * 60), come = Land((t - asked) / .22) * (1 - Soften((t - left) / .22)); if (t > asked) { bool written = letters > 56; if (written != glad || letters < 9) { glad = written; rider.Show(written ? LineMood.Done : LineMood.Work, written ? GlideAct.Done : GlideAct.Type); } rider.Pose(dt); }
                double wide = Land((t - opened) / .24), night = Soften((t - clicked) / .16), warm = Math.Floor(Soften((t - clicked - .05) / .6) * 5) / 5;
                var pic = Render(W, H, delegate(DrawingContext dc)
                {
                    dc.PushClip(new RectangleGeometry(new Rect(0, 0, W, H))); Desk(dc, W, H);
                    if (wide > 0) { dc.PushOpacity(wide); dc.PushTransform(new ScaleTransform(.95 + .05 * wide, .95 + .05 * wide, 500, 300)); DisplayPage(dc, night); dc.Pop(); dc.Pop(); }
                    over.Draw(dc, m, t * 1000);
                    if (come > .01) { answer.Pose(new Rect(40, 60, full.Width, full.Height), 1, 0, letters, 1, 1); dc.PushOpacity(come); dc.DrawImage(Shot(answer.Root, room.Width, room.Height, 1), new Rect(Even(40 - 40), Even(442 - 60 + 10 * (1 - come)), room.Width, room.Height)); dc.Pop(); }
                    dc.DrawImage(Shot(bar.Root, 720, 360, 1), new Rect(140, Even(14 - (336 - card.Height)), 720, 360));
                    if (warm > 0) dc.DrawRectangle(new SolidColorBrush(Color.FromArgb((byte)((Dark ? 26 : 40) * warm), 255, 140, 30)), null, new Rect(0, 0, W, H));
                    if (first != null && t > End - Out) { dc.PushOpacity(Soften((t - End + Out + dt) / Out)); dc.DrawImage(first, new Rect(0, 0, W, H)); dc.Pop(); }
                });
                if (first == null) first = pic; gif.Add(pic); over.Next(t * 1000);
            }
            zoom = keep; gif.Save(Path.Combine(folder, file), 255);
        }
    }
}
