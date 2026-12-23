// The setup window for the README: two pictures and a short film. It is the real window of src\Setup, moved on by hand from picture to picture; nothing is installed.
using System;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    static partial class ReadmePictures
    {
        static SetupView SetupWindowFor(Action<SetupModel> set)
        {
            var v = new SetupView(); SetupModel m = v.Model; Version now = typeof(SetupView).Assembly.GetName().Version; m.Version = now.Major > 0 ? new Version(now.Major, now.Minor, now.Build) : new Version(1, 2, 0); m.Size = 65L << 20; m.UsualFolder = m.Folder = @"C:\Users\Sam\AppData\Local\Programs\Suzul"; if (set != null) set(m); return v;
        }
        /// <summary>The ball is drawn where it was in the picture before, so the last steps are really drawn.</summary>
        static void Ahead(SetupView v, double seconds) { v.Finish(); Shot(v.Root, SetupView.Width, SetupView.Height, 0.2); v.Scene.Pose(Math.Max(0, seconds - 0.3)); for (int i = 0; i < 18; i++) { v.Scene.Pose(1 / 60.0); Shot(v.Root, SetupView.Width, SetupView.Height, 0.2); } }

        static void SetupStill(string file)
        {
            Settings.Current.Language = "en"; Theme.Force(kind, true); SetupView first = SetupWindowFor(null), work = SetupWindowFor(m => m.Step = SetupStep.Program);      // its text is short enough to lie behind the first window as a whole
            first.Show(SetupPage.Welcome); first.Scene.Pointer = new Point(640, 440); Ahead(first, 4); work.Show(SetupPage.Working); work.Scene.Progress = 0.86; Ahead(work, 4.9);
            const double k = 0.8; Save(file, 1000, 600, delegate(DrawingContext dc) { Wall(dc, 1000, 600, 330); Win(dc, Shot(work.Root, 760, 500, k), new Rect(346, 154, 760 * k, 500 * k)); Win(dc, Shot(first.Root, 760, 500, k), new Rect(46, 46, 760 * k, 500 * k)); });
        }

        static readonly Geometry pointer = Geometry.Parse("M 0,0 L 0,17 L 4.2,13.3 L 7,19.6 L 10.4,18.1 L 7.7,11.9 L 13.2,11.5 Z");
        static void SetupFilm(string file)
        {
            const double W = 820, H = 560; const int each = 7; double keep = zoom; zoom = 0.78; Settings.Current.Language = "en"; Theme.Force(kind, true); var gif = new Gif((int)Math.Round(W * zoom), (int)Math.Round(H * zoom), each); var v = SetupWindowFor(null); v.Show(SetupPage.Welcome); v.Finish(); Shot(v.Root, 760, 500, 0.2);
            string[] tongues = { "tr", "de", "zh", "en" }; Point[] at = { new Point(190, 342), new Point(284, 342), new Point(376, 342), new Point(98, 342) }; var install = new Point(640, 450); var mouse = new Point(560, 540); int said = 0; double pressed = -1, ready = -1, layer = 1; SetupPage page = SetupPage.Welcome; double turned = -9;
            for (int n = 0; n < 260; n++)
            {
                double t = n * each / 100.0, dt = each / 100.0; Point aim = t < 1.2 ? mouse : said < 4 ? at[said] : pressed < 0 ? install : new Point(700, 620); mouse += (aim - mouse) * (1 - Math.Exp(-dt / 0.12)); v.Scene.Pointer = mouse.Y < 500 && pressed < 0 ? mouse : (Point?)null;
                if (said < 4 && t > 1.75 + 0.75 * said) { Settings.Current.Language = tongues[said++]; v.Again(); v.Scene.Nudge(); } v.Scene.Glad = said == 4 && pressed < 0 && mouse.X > 560 ? 1 : 0;
                if (said == 4 && pressed < 0 && t > 5.5) { pressed = t; page = SetupPage.Working; turned = t; } if (pressed > 0 && ready < 0) { v.Scene.Progress = Math.Min(1, (t - pressed) / 1.1); if (v.Page == SetupPage.Working && t - pressed > 1) v.Step(SetupStep.Voice); if (v.Page == SetupPage.Working && v.Scene.Arrived) { ready = t; page = SetupPage.Ready; turned = t; } }
                // The words leave, the page turns, the words come: as SetupView does it, but on the clock of the film.
                double wait = page == SetupPage.Ready ? 0.38 : 0.15; if (v.Page != page) { if (page == SetupPage.Ready || t - turned > 0.12) { v.Show(page); v.Finish(); layer = 0; } else layer = 1 - (t - turned) / 0.13; } else if (turned > 0) layer = Math.Max(0, Math.Min(1, (t - turned - wait) / 0.26)); v.Layer.Opacity = layer;
                for (int i = 0; i < 4; i++) v.Scene.Pose(dt / 4); Frame(gif, v, W, H, mouse); if (ready > 0 && t > ready + 3.8) break;
            }
            zoom = keep; Settings.Current.Language = "en"; gif.Save(System.IO.Path.Combine(folder, file), 220);
        }
        static void Frame(Gif gif, SetupView v, double w, double h, Point mouse)
        {
            var b = Shot(v.Root, 760, 500, 1); gif.Add(Render(w, h, delegate(DrawingContext dc) { dc.DrawRectangle(Paint(Dark ? "#16292A" : "#CFDCD8"), null, new Rect(0, 0, w, h)); Win(dc, b, new Rect(30, 24, 760, 500)); if (mouse.Y > 520) return; dc.PushTransform(new TranslateTransform(30 + mouse.X, 24 + mouse.Y)); dc.DrawGeometry(Brushes.White, new Pen(Brushes.Black, 1.3) { LineJoin = PenLineJoin.Round }, pointer); dc.Pop(); }));
        }
    }
}
