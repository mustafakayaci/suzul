// Draws the pictures of the README with the drawing code of Süzül itself. No window opens and nothing is photographed, so there is nothing of a real person in them.
// The windows behind Süzül are made up. scripts\make-pictures.ps1 builds and runs this.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Suzul
{
    static partial class ReadmePictures
    {
        static string folder; static double zoom = 2; static ThemeKind kind;
        static bool Dark { get { return kind == ThemeKind.Dark; } }

        [STAThread]
        static int Main(string[] args)
        {
            UiFiles.Folder = args[0]; folder = args[1]; string only = args.Length > 2 ? args[2] : "";
            Settings.Current.Language = "en"; Settings.Current.Hat = "off"; Settings.Current.Character = "glider"; SettingsWindow.Direct = new DirectBrain(null);
            var all = new Dictionary<string, Action>
            {
                { "hero", delegate { Both("hero-light.png", "hero-dark.png", Hero); } }, { "tour", delegate { Both("hero-light.gif", "hero-dark.gif", HeroFilm); } }, { "ask", Both("ask", Ask) }, { "mouse", Both("mouse", Mouse) }, { "numbers", Both("numbers", Numbers) }, { "card", Both("card", Card) },
                { "learn", Both("learn", Learn) }, { "done", Both("done", Done) }, { "text", Both("text", PictureOfText) }, { "brains", Both("brains", Brains) }, { "languages", Both("languages", Languages) },
                { "setup", Both("setup", SetupStill) }, { "film", delegate { Use(ThemeKind.Light); SetupFilm("setup.gif"); } }, { "characters", delegate { Use(ThemeKind.Dark); Characters(); } }, { "social", delegate { Use(ThemeKind.Dark); Social(); } }, { "download", delegate { Use(ThemeKind.Light); Buttons(); } }
            };
            foreach (var one in all) if (only.Length == 0 || only.Split(',').Contains(one.Key)) { one.Value(); Console.WriteLine(one.Key); }
            return 0;
        }

        /// <summary>One picture for a page in light colours and one for a dark page; the documents name both in &lt;picture&gt;.</summary>
        static void Both(string light, string dark, Action<string> scene) { Use(ThemeKind.Light); scene(light); Use(ThemeKind.Dark); scene(dark); }
        static Action Both(string name, Action<string> scene) { return delegate { Both(name + ".png", name + "-dark.png", scene); }; }

        // ---- the scenes --------------------------------------------------------------------------------------------

        static void Hero(string file)
        {
            Save(file, 1000, 560, delegate(DrawingContext dc)
            {
                Wall(dc, 1000, 560, 330); DisplayPage(dc, 0); double r = DisplayAt.Right - 24; Rect w = DisplayAt;
                var s = new OverlayScene(); UiMonitor m = Screen(1000, 560); s.Add(MarkKind.Arrow, new Rect(r - 160, w.Y + 92 + 2 * 58 + 25, 0, 0), "Display scaling is here", 9000, m, new Rect(r - 160, w.Y, 400, 180), 0); s.Draw(dc, m, 5000);
                Answer(dc, "It is at **125%** now. Open the list to change it.", 40, 442, .9);
                Bar(dc, 500, 14, 1, b => { b.MicOn = true; b.Kind = StatusKind.Hearing; b.Partial = "Show me where display scaling is"; }, v => v.Line.Level = .8, 1.3);
            });
        }

        static readonly Rect DisplayAt = new Rect(96, 124, 808, 350);
        /// <summary>A made-up page of settings. night: how far the switch of the night light has moved, 0 to 1.</summary>
        static void DisplayPage(DrawingContext dc, double night)
        {
            Rect w = DisplayAt; App(dc, w, "Settings"); dc.PushClip(new RectangleGeometry(w, 12, 12));
            string[] left = { "Display", "Sound", "Notifications", "Power", "Storage" };
            for (int i = 0; i < left.Length; i++) { double y = w.Y + 54 + i * 40; if (i == 0) { Box(dc, new Rect(w.X + 14, y, 176, 34), 7, Paint(Dark ? "#2A3839" : "#E3EBE8")); Box(dc, new Rect(w.X + 14, y + 9, 3, 16), 1.5, Paint(Dark ? "#CFE5E0" : "#0E4F4C")); } Say(dc, left[i], 14, i == 0, i == 0 ? Ink : Soft, w.X + 30, y + 7); }
            double x = w.X + 214, r = w.Right - 24; Say(dc, "Display", 21, true, Ink, x, w.Y + 50);
            string[] rows = { "Brightness", "Night light", "Scale", "Resolution" }; string[] values = { null, null, "125%", "2560 × 1440" };
            for (int i = 0; i < rows.Length; i++)
            {
                double y = w.Y + 92 + i * 58; Box(dc, new Rect(x, y, r - x, 50), 8, Paint(Dark ? "#263334" : "#FFFFFF"), Paint(Dark ? "#324344" : "#DDE6E3")); Say(dc, rows[i], 14.5, false, Ink, x + 18, y + 14);
                if (i == 0) { Box(dc, new Rect(r - 178, y + 23, 160, 4), 2, Paint(Dark ? "#44585A" : "#CBD8D4")); Box(dc, new Rect(r - 178, y + 23, 104, 4), 2, Paint(Dark ? "#CFE5E0" : "#0E4F4C")); dc.DrawEllipse(Paint(Dark ? "#CFE5E0" : "#0E4F4C"), null, new Point(r - 74, y + 25), 8, 8); }
                else if (i == 1)
                {
                    Box(dc, new Rect(r - 58, y + 15, 40, 20), 10, null, Soft); if (night > 0) { dc.PushOpacity(night); Box(dc, new Rect(r - 58.5, y + 14.5, 41, 21), 10.5, Paint(Dark ? "#CFE5E0" : "#0E4F4C")); dc.Pop(); }
                    Brush knob = night > .5 ? Paint(Dark ? "#16292A" : "#FFFFFF") : Soft; dc.DrawEllipse(knob, null, new Point(r - 48 + 20 * night, y + 25), 5 + night, 5 + night);
                }
                else Drop(dc, new Rect(r - 158, y + 9, 140, 32), values[i]);
            }
            dc.Pop();
        }

        static void Ask(string file)
        {
            Save(file, 1000, 450, delegate(DrawingContext dc)
            {
                Wall(dc, 1000, 450, 280); var w = new Rect(80, 146, 840, 360); App(dc, w, "New message");
                string[] a = { "To", "Subject" }, b = { "Emma", "The meeting moved to three" };
                for (int i = 0; i < 2; i++) { double y = w.Y + 44 + i * 38; Say(dc, a[i], 14, false, Soft, w.X + 28, y + 9); Say(dc, b[i], 14, false, Ink, w.X + 104, y + 9); dc.DrawRectangle(Rule, null, new Rect(w.X + 28, y + 37, w.Width - 56, 1)); }
                Say(dc, "Hi Emma,", 14.5, false, Ink, w.X + 28, w.Y + 142); Say(dc, "our meeting tomorrow is at three instead of two. The room stays the same.", 14.5, false, Ink, w.X + 28, w.Y + 172); Say(dc, "See you then!", 14.5, false, Ink, w.X + 28, w.Y + 202);
                Push(dc, new Rect(w.Right - 128, w.Y + 244, 100, 36), "Send", true);
                Bar(dc, 500, 14, 1, q => { q.Asked = new Question("Press “Send”? (New message)"); }, v => { v.Line.Left = .8; v.ShowTime(12000); }, 1.6);
            });
        }

        const double TileW = 480, TileH = 360;
        static void Mouse(string file)
        {
            Save(file, TileW, TileH, delegate(DrawingContext dc)
            {
                Wall(dc, TileW, TileH, 200); var w = new Rect(34, 122, 412, 206); App(dc, w, "Save as"); Say(dc, "Name", 13, false, Soft, w.X + 24, w.Y + 60); Box(dc, new Rect(w.X + 84, w.Y + 52, 304, 34), 6, Field, Edge); Say(dc, "Shopping list", 14, false, Ink, w.X + 96, w.Y + 59);
                Push(dc, new Rect(w.Right - 226, w.Bottom - 58, 96, 34), "Cancel", false); var save = new Rect(w.Right - 120, w.Bottom - 58, 96, 34); Push(dc, save, "Save", true);
                var s = new OverlayScene(); UiMonitor m = Screen(TileW, TileH); s.Glide(new Point(86, 286), new Point(save.X + 48, save.Y + 16), 300, 5000); s.Draw(dc, m, 5000 + 196);
                Bar(dc, TileW / 2, 14, 1, b => { b.Kind = StatusKind.Working; b.Text = "Click Save"; b.Doing = GlideAct.Click; }, null, 1.4);
            });
        }

        static void Numbers(string file)
        {
            Save(file, TileW, TileH, delegate(DrawingContext dc)
            {
                Wall(dc, TileW, TileH, 200); var w = new Rect(34, 122, 412, 280); App(dc, w, "Drawing"); var list = new List<NumberBadge>(); double x = w.X + 24, y = w.Y + 52; string[] icons = { "M 3,17 L 6,16 L 17,5 L 15,3 L 4,14 Z", "M 4,4 L 16,4 L 16,16 L 4,16 Z", "M 10,3 A 7,7 0 1 1 9.9,3 Z", "M 10,3 L 17,16 L 3,16 Z", "M 3,16 C 7,2 12,20 17,4", "M 4,4 L 16,16 M 16,4 L 4,16", "M 4,10 L 9,15 L 17,5" };
                for (int i = 0; i < 7; i++)
                {
                    var r = new Rect(x + i * 53, y, 44, 44); Box(dc, r, 8, Field, Edge); dc.PushTransform(new TranslateTransform(r.X + 12, r.Y + 12)); dc.DrawGeometry(null, new Pen(Soft, 1.7) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Geometry.Parse(icons[i])); dc.Pop();
                    Size z = NumberPick.SizeOf(i + 1); list.Add(new NumberBadge { Number = i + 1, Card = new Rect(r.X - 5, r.Y - 7, z.Width, z.Height) });
                }
                Box(dc, new Rect(x, y + 64, 364, 200), 8, Paint(Dark ? "#F6F9F8" : "#FFFFFF"), Dark ? null : Edge); dc.DrawGeometry(null, new Pen(Paint("#0E5C57"), 6) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M {0},{1} C {2},{3} {4},{5} {6},{7}", x + 50, y + 150, x + 130, y + 60, x + 200, y + 210, x + 310, y + 100)));
                var s = new OverlayScene(); s.Numbers.Show(list, 0); s.Draw(dc, Screen(TileW, TileH), 5000);
                Bar(dc, TileW / 2, 14, 1, b => { b.Kind = StatusKind.Working; b.Text = "Click 5"; b.Doing = GlideAct.Click; }, null, 1.4);
            });
        }

        static void Card(string file)
        {
            Save(file, TileW, TileH, delegate(DrawingContext dc)
            {
                Wall(dc, TileW, TileH, 200); var w = new Rect(34, 34, 412, 360); App(dc, w, "Physics, chapter 4"); Lines(dc, new Rect(w.X + 26, w.Y + 50, 230, 72), 4); Orbit(dc, new Rect(w.X + 276, w.Y + 40, 112, 88));
                Answer(dc, "Light travels about **300,000 km** a second.\n\n- From here to the Moon: 1.3 seconds\n- From the Sun to us: 8 minutes", TileW / 2, 200, .7, true);
            });
        }

        static void Learn(string file)
        {
            Save(file, TileW, TileH, delegate(DrawingContext dc)
            {
                Wall(dc, TileW, TileH, 180); Bar(dc, TileW / 2, 12, 1, m => { m.Watch = new WatchState { On = true, Steps = 4 }; }, null, 1);
                var steps = new List<LessonStep> { new LessonStep { Do = "open: Excel" }, new LessonStep { Do = "click: Budget.xlsx", At = new LessonPlace { Kind = "item" } }, new LessonStep { Do = "click: Export", At = new LessonPlace { Kind = "button" } }, new LessonStep { Do = "key: enter" } };
                Answer(dc, "**Got it.** This is what you did:\n" + Lesson.List(steps, 900) + "\n\n**What shall I call it?** I'll keep it once it has a name.", TileW / 2, 128, .9, true);
            });
        }

        static void Done(string file)
        {
            Save(file, TileW, TileH, delegate(DrawingContext dc)
            {
                Wall(dc, TileW, TileH, 190); var w = new Rect(34, 34, 412, 360); App(dc, w, "Export"); Landscape(dc, new Rect(w.X + 24, w.Y + 48, 172, 100)); double x = w.X + 216;
                Say(dc, "holiday.mp4", 14.5, true, Ink, x, w.Y + 52); Say(dc, "1920 × 1080, 04:12", 13, false, Soft, x, w.Y + 76); Box(dc, new Rect(x, w.Y + 114, 172, 6), 3, Paint(Dark ? "#CFE5E0" : "#0E4F4C")); Say(dc, "100%", 13, false, Soft, x, w.Y + 126);
                Answer(dc, "The render is finished: holiday.mp4", TileW / 2, 244, .8, true);
            });
        }

        static void PictureOfText(string file)
        {
            Save(file, TileW, TileH, delegate(DrawingContext dc)
            {
                Wall(dc, TileW, TileH, 190); var w = new Rect(34, 34, 412, 360); App(dc, w, "poster.jpg"); var p = new Rect(w.X + 24, w.Y + 48, 364, 160); Landscape(dc, p);
                Say(dc, "FILM NIGHT", 25, true, Brushes.White, p.X + 28, p.Y + 20); Say(dc, "Saturday, 9 pm · Old Harbour", 14.5, true, Brushes.White, p.X + 29, p.Y + 56);
                dc.PushClip(new RectangleGeometry(p, 8, 8)); RegionPicker.Veil.Draw(dc, new Size(TileW, TileH), new Rect(p.X + 16, p.Y + 12, 246, 76)); dc.Pop();
                Answer(dc, "FILM NIGHT\nSaturday, 9 pm · Old Harbour", TileW / 2, 236, .8, true);
            });
        }

        static void Brains(string file)
        {
            Save(file, 1000, 560, delegate(DrawingContext dc)
            {
                Wall(dc, 1000, 560, 330); Win(dc, Page("claude", 860, 620), new Rect(70, 44, 860, 620));
            });
        }

        static void Languages(string file)
        {
            Save(file, 1000, 330, delegate(DrawingContext dc)
            {
                Wall(dc, 1000, 330, 200); string[] codes = { "en", "tr", "de", "zh" }, said = { "Remind me in ten minutes to drink my tea", "On dakika sonra çayımı içmemi hatırlat", "Erinnere mich in zehn Minuten an den Tee", "十分钟后提醒我喝茶" };
                for (int i = 0; i < 4; i++)
                {
                    double x = i % 2 == 0 ? 256 : 744, y = i < 2 ? 34 : 180; string words = said[i]; Say(dc, Tongue.All.First(t => t.Code == codes[i]).Name, 15, true, Theme.Current["Air"], x - 210, y);
                    Settings.Current.Language = codes[i]; Bar(dc, x, y + 28, .875, m => { m.MicOn = true; m.Kind = StatusKind.Hearing; m.Partial = words; }, v => v.Line.Level = .5 + .1 * i, 1 + .3 * i);
                }
                Settings.Current.Language = "en";
            });
        }

        static void Characters()
        {
            const double W = 960, H = 300, seconds = 12.4; const int each = 7; double keep = zoom; zoom = 1.5; var gif = new Gif((int)(W * zoom), (int)(H * zoom), each); var who = Character.Names.Select(n => new CharacterPreview(n)).ToList(); foreach (var p in who) { p.Again = true; p.Play(); }
            for (int n = 0; n < seconds * 100 / each; n++)
            {
                var b = Render(W, H, delegate(DrawingContext dc)
                {
                    dc.DrawRectangle(Paint("#16292A"), null, new Rect(0, 0, W, H));
                    for (int i = 0; i < 4; i++)
                    {
                        var r = new Rect(i % 2 == 0 ? 12 : 486, i < 2 ? 12 : 156, 462, 132); Box(dc, r, 16, Paint("#132021"), Paint("#2D4142")); Say(dc, CharacterPicker.Title(Character.Names[i]), 15, true, Ink, r.X + 20, r.Y + 14);
                        // Twice the size of the bar: the point of this picture is what the ball does.
                        dc.DrawImage(Shot(who[i], 207, 42, 2), new Rect(r.X + 24, r.Y + 36, 414, 84));
                    }
                });
                gif.Add(b); for (int k = 0; k < each; k++) foreach (var p in who) p.Step(.01);
            }
            gif.Save(Path.Combine(folder, "characters.gif"), 40); zoom = keep;
        }

        static void Social()
        {
            double keep = zoom; zoom = 1.28; Save("social-preview.png", 1000, 500, delegate(DrawingContext dc)
            {
                Wall(dc, 1000, 500, 330, true); Mark(dc, 92, 96, 92); Say(dc, "Süzül", 72, true, Brushes.White, 208, 90, Theme.DisplayFont); Say(dc, "Say it, and it glides.", 33, false, Paint("#CFE5E0"), 94, 214, Theme.DisplayFont);
                Say(dc, "A voice and text assistant for the Windows desktop. Free for personal use.", 20, false, Paint("#A5B9B6"), 95, 268); Bar(dc, 500, 338, 1.171875, m => { m.MicOn = true; m.Kind = StatusKind.Hearing; m.Partial = "Put Chrome and Word side by side"; }, v => v.Line.Level = .8, 1.3);
            }, 0); zoom = keep;
        }

        static void Buttons()
        {
            string[] names = { "", ".tr", ".de", ".zh-CN" }, big = { "Download for Windows", "Windows için indir", "Für Windows laden", "下载 Windows 版" }, small = { "Free for personal use · Windows 10, 11", "Kişisel kullanıma ücretsiz · Windows 10, 11", "Privat kostenlos · Windows 10 und 11", "个人使用免费 · Windows 10 和 11" };
            for (int i = 0; i < 4; i++)
            {
                int me = i; Save("download" + names[i] + ".png", 330, 72, delegate(DrawingContext dc)
                {
                    Box(dc, new Rect(1, 1, 328, 70), 18, Paint("#FFB637")); var ink = Paint("#0E2B2A"); double a = Wide(big[me], 20, true), b = Wide(small[me], 13, false), w = 44 + Math.Max(a, b), x = (330 - w) / 2;
                    var pen = new Pen(ink, 3.4) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; dc.DrawGeometry(null, pen, Geometry.Parse(string.Format(CultureInfo.InvariantCulture, "M {0},21 L {0},41 M {1},33 L {0},41.6 L {2},33 M {3},50 L {4},50", x + 13, x + 4.6, x + 21.4, x + 2, x + 24)));
                    Say(dc, big[me], 20, true, ink, x + 44, 10); Say(dc, small[me], 13, false, Paint("#4B3A12"), x + 44, 39);
                }, 0);
            }
        }

        // ---- pieces of a scene -------------------------------------------------------------------------------------

        static void Use(ThemeKind k) { kind = k; Theme.Force(k, true); }
        static Brush Ink { get { return Theme.Current["Ink"]; } }
        static Brush Soft { get { return Theme.Current["Soft"]; } }
        static Brush Field { get { return Paint(Dark ? "#2A3839" : "#FFFFFF"); } }
        static Brush Edge { get { return Paint(Dark ? "#3F5556" : "#C9D7D3"); } }
        static Brush Rule { get { return Paint(Dark ? "#2F4041" : "#DDE6E3"); } }
        static Brush Paint(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
        static UiMonitor Screen(double w, double h) { return new UiMonitor { Bounds = new Rect(0, 0, w, h), Work = new Rect(0, 0, w, h) }; }

        /// <summary>The desktop: calm colour and one wide line of air.</summary>
        static void Wall(DrawingContext dc, double w, double h, double y, bool deep = false)
        {
            var g = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(Dark ? (deep ? "#17403F" : "#20393A") : "#DCE7E3"), (Color)ColorConverter.ConvertFromString(Dark ? "#0F1F20" : "#C3D3CE"), 60); dc.DrawRectangle(g, null, new Rect(0, 0, w, h));
            Color air = (Color)ColorConverter.ConvertFromString(Dark ? "#0FCFE5E0" : "#2EFFFFFF"); GlideLine.Draw(dc, new GlideShape(), new Rect(-w * .14, y - h * .2, w * 1.3, h * .7), h * .13, 0.1, air, air);
        }

        /// <summary>A soft shadow under a made-up window.</summary>
        static void Shade(DrawingContext dc, Rect r, double round)
        {
            const double around = 60; var b = new Border { Background = Paint("#041010"), CornerRadius = new CornerRadius(round), Margin = new Thickness(around), Effect = new BlurEffect { Radius = 34, RenderingBias = RenderingBias.Quality } }; Size z = new Size(r.Width + 2 * around, r.Height + 2 * around); var g = new Grid(); g.Children.Add(b);
            dc.PushOpacity(Dark ? .55 : .2); dc.DrawImage(Shot(g, z.Width, z.Height, .5), new Rect(r.X - around, r.Y - around + 9, z.Width, z.Height)); dc.Pop();
        }
        static void Win(DrawingContext dc, BitmapSource b, Rect r) { Shade(dc, r, 12); dc.PushClip(new RectangleGeometry(r, 12, 12)); dc.DrawImage(b, r); dc.Pop(); dc.DrawRoundedRectangle(null, new Pen(Paint(Dark ? "#33494A" : "#C9D7D3"), 1), r, 12, 12); }

        /// <summary>A program that does not exist.</summary>
        static void App(DrawingContext dc, Rect r, string title)
        {
            Shade(dc, r, 12); Box(dc, r, 12, Paint(Dark ? "#1D2829" : "#F6F9F8"), Paint(Dark ? "#33494A" : "#C9D7D3")); Say(dc, title, 13, false, Soft, r.X + 18, r.Y + 11);
            var p = new Pen(Soft, 1); double y = r.Y + 20; dc.DrawLine(p, new Point(r.Right - 92, y), new Point(r.Right - 82, y)); dc.DrawRectangle(null, p, new Rect(r.Right - 60, y - 5, 10, 10)); dc.DrawLine(p, new Point(r.Right - 28, y - 5), new Point(r.Right - 18, y + 5)); dc.DrawLine(p, new Point(r.Right - 28, y + 5), new Point(r.Right - 18, y - 5));
        }
        static void Box(DrawingContext dc, Rect r, double round, Brush fill, Brush edge = null) { dc.DrawRoundedRectangle(fill, edge == null ? null : new Pen(edge, 1), r, round, round); }
        static void Drop(DrawingContext dc, Rect r, string text) { Box(dc, r, 6, Paint(Dark ? "#304041" : "#F6F9F8"), Paint(Dark ? "#465B5D" : "#C9D7D3")); Say(dc, text, 14, false, Ink, r.X + 12, r.Y + 6); var p = new Pen(Soft, 1.5); dc.DrawLine(p, new Point(r.Right - 21, r.Y + 14), new Point(r.Right - 16, r.Y + 19)); dc.DrawLine(p, new Point(r.Right - 16, r.Y + 19), new Point(r.Right - 11, r.Y + 14)); }
        static void Push(DrawingContext dc, Rect r, string text, bool main) { Box(dc, r, 8, main ? Paint(Dark ? "#23766F" : "#0E4F4C") : Field, main ? null : Edge); Say(dc, text, 14, main, main ? Brushes.White : Ink, r.X + (r.Width - Wide(text, 14, main)) / 2, r.Y + (r.Height - 19) / 2); }
        static void Lines(DrawingContext dc, Rect r, int n) { double[] w = { 1, .92, .97, .88, .6 }; for (int i = 0; i < n; i++) Box(dc, new Rect(r.X, r.Y + i * r.Height / n + 4, r.Width * w[i % 5], 7), 3.5, Paint(Dark ? "#324344" : "#D6E0DD")); }
        static void Orbit(DrawingContext dc, Rect r) { var p = new Pen(Edge, 1.5); var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2); dc.DrawEllipse(null, p, c, 42, 38); dc.DrawEllipse(Theme.Current["Sun"], null, c, 13, 13); dc.DrawEllipse(Theme.Current["Air"], null, new Point(c.X + 33, c.Y - 23.5), 7, 7); }
        static void Landscape(DrawingContext dc, Rect r)
        {
            dc.PushClip(new RectangleGeometry(r, 8, 8)); dc.DrawRectangle(new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#1F6F7A"), (Color)ColorConverter.ConvertFromString("#F2A65A"), 90), null, r); dc.DrawEllipse(Paint("#FFE0A3"), null, new Point(r.X + r.Width * .85, r.Y + r.Height * .42), r.Height * .13, r.Height * .13);
            Func<double, double, Point> at = (x, y) => new Point(r.X + r.Width * x, r.Y + r.Height * y); Action<string, Point[]> hill = delegate(string c, Point[] p) { var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(p[0], true, true); o.PolyBezierTo(p.Skip(1).ToArray(), true, true); } dc.DrawGeometry(Paint(c), null, g); };
            hill("#2F6E6B", new[] { at(0, .74), at(.2, .46), at(.32, .5), at(.5, .74), at(.7, .9), at(.86, .66), at(1, .7), at(1, .9), at(1, 1), at(1, 1), at(.6, 1), at(.3, 1), at(0, 1) }); hill("#123B3B", new[] { at(0, .92), at(.25, .8), at(.45, .84), at(.62, .94), at(.8, 1), at(.92, .9), at(1, .88), at(1, .94), at(1, 1), at(1, 1), at(.6, 1), at(.3, 1), at(0, 1) }); dc.Pop();
        }
        static void Mark(DrawingContext dc, double x, double y, double size) { var m = new SuzulMark { Width = size, Height = size }; dc.DrawImage(Shot(m, size, size, 1), new Rect(x, y, size, size)); }

        static FormattedText Laid(string s, double size, bool bold, Brush b, FontFamily f)
        {
            return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(f ?? Theme.TextFont, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal), size, b, zoom);
        }
        static double Wide(string s, double size, bool bold) { return Laid(s, size, bold, Brushes.Black, null).Width; }
        static void Say(DrawingContext dc, string s, double size, bool bold, Brush b, double x, double y, FontFamily f = null) { dc.DrawText(Laid(s, size, bold, b, f), new Point(x, y)); }

        /// <summary>The real bar in some state; x is its middle, y its upper edge.</summary>
        static void Bar(DrawingContext dc, double x, double y, double size, Action<BarModel> set, Action<BarView> then, double pose)
        {
            var v = new BarView(); v.Model.Brain = true; set(v.Model); if (v.Model.Asked != null) v.Model.Asked.Show(0); v.Refresh(100000, delegate { return 0; }, false);
            v.Root.Measure(new Size(720, 360)); v.Root.Arrange(new Rect(0, 0, 720, 360)); v.Root.UpdateLayout(); if (then != null) then(v); v.Line.Pose(pose);
            dc.DrawImage(Shot(v.Root, 720, 360, size), new Rect(Even(x - 360 * size), Even(y - (336 - v.Target.Height) * size), 720 * size, 360 * size));
        }

        /// <summary>The real answer card. x is its left edge, or its middle; y the upper edge without the hill.</summary>
        static void Answer(DrawingContext dc, string text, double x, double y, double pose, bool middle = false)
        {
            var v = new AnswerView(); Size z = v.Set(text, Screen(1920, 1080)); var g = new GlideLine { Margin = new Thickness(9, 4, 9, 0) }; g.Choose(Settings.Current.Character); v.Take(g); v.Pose(new Rect(40, 60, z.Width, z.Height), 1, 0, 9999, 1, 1);
            var all = new Size(z.Width + 80, z.Height + 110); Shot(v.Root, all.Width, all.Height, 1); g.Show(LineMood.Done, GlideAct.Done); g.Pose(pose); dc.DrawImage(Shot(v.Root, all.Width, all.Height, 1), new Rect(Even((middle ? x - z.Width / 2 : x) - 40), y - 60, all.Width, all.Height));
        }

        /// <summary>A real page of the settings.</summary>
        static BitmapSource Page(string name, double w, double h)
        {
            var s = new SettingsWindow(new SettingsOptions { BrainConnected = () => true }); s.Go(name); var end = DateTime.Now.AddMilliseconds(300);
            while (DateTime.Now < end) { var f = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => f.Continue = false)); Dispatcher.PushFrame(f); }       // "Connected" is asked for on another thread
            Shot(s.Root, w, h, 1); return Shot(s.Root, w, h, 1);
        }

        // ---- from drawing to file ----------------------------------------------------------------------------------

        static BitmapSource Shot(FrameworkElement e, double w, double h, double size)
        {
            e.Measure(new Size(w, h)); e.Arrange(new Rect(0, 0, w, h)); e.UpdateLayout(); double z = zoom * size; var b = new RenderTargetBitmap((int)Math.Ceiling(w * z), (int)Math.Ceiling(h * z), 96 * z, 96 * z, PixelFormats.Pbgra32); b.Render(e); return b;
        }
        /// <summary>Whole pixels, so that the words stay sharp.</summary>
        static double Even(double v) { return Math.Round(v * zoom) / zoom; }
        static BitmapSource Render(double w, double h, Action<DrawingContext> paint)
        {
            var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (DrawingContext dc = v.RenderOpen()) paint(dc); var b = new RenderTargetBitmap((int)Math.Round(w * zoom), (int)Math.Round(h * zoom), 96 * zoom, 96 * zoom, PixelFormats.Pbgra32); b.Render(v); return b;
        }
        /// <summary>Round corners are transparent, so that a picture sits on a white and on a black page alike.</summary>
        static void Save(string file, double w, double h, Action<DrawingContext> paint, double round = 18)
        {
            BitmapSource b = Render(w, h, delegate(DrawingContext dc) { if (round > 0) dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h), round, round)); paint(dc); if (round > 0) dc.Pop(); });
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path.Combine(folder, file))) e.Save(f);
        }
    }
}
