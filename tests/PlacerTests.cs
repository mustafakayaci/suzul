// Where the answer card stands: painted screens go through the same map as the real one. No window is opened and the real screen is not looked at.
// With SUZUL_TEST_PICTURES set to a folder the scenes are written there with the card drawn in.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using Point = System.Windows.Point;
using Size = System.Windows.Size;

namespace Suzul
{
    public static class PlacerTests
    {
        public static void Run(Check c)
        {
            Maps(c); YouTube(c); Film(c); Document(c); Dialog(c); Pointed(c); Screens(c); Full(c); Steady(c); Chosen(c); Unknown(c); Many(c); Store(c); Sampler(c);
        }

        // ---- a painted screen

        sealed class Stage
        {
            public readonly PlaceScene S; public readonly Rect Bounds; readonly double k; readonly List<Action<Graphics, int>> steps = new List<Action<Graphics, int>>(); readonly Random random = new Random(5);
            public Stage(double x, double y, double w, double h, double scale)
            {
                Bounds = new Rect(x, y, w, h); k = scale; S = new PlaceScene { Monitor = Bounds, Work = new Rect(x, y, w, h - 48 * scale), Scale = scale }; Box(0, 0, w / k, h / k, Color.FromArgb(250, 250, 250));
            }
            public UiMonitor Screen { get { return new UiMonitor { Bounds = Bounds, Work = S.Work, Scale = k }; } }
            /// <summary>Units of this screen to screen pixels.</summary>
            public Rect Px(double x, double y, double w, double h) { return new Rect(Bounds.X + x * k, Bounds.Y + y * k, w * k, h * k); }
            public void Box(double x, double y, double w, double h, Color c) { steps.Add(delegate(Graphics g, int t) { using (var b = new SolidBrush(c)) g.FillRectangle(b, (float)x, (float)y, (float)w, (float)h); }); }
            public void Text(double x, double y, double w, double h, float size, Color ink)
            {
                int seed = random.Next(); steps.Add(delegate(Graphics g, int t)
                {
                    var r = new Random(seed); using (var f = new Font("Segoe UI", size, GraphicsUnit.Pixel)) using (var b = new SolidBrush(ink))
                        for (double at = y; at + size * 1.4 <= y + h; at += size * 1.7) { var line = new StringBuilder(); while (line.Length * size * 0.5 < w - size * 3) { for (int n = r.Next(2, 10); n > 0; n--) line.Append((char)('a' + r.Next(26))); line.Append(' '); } g.DrawString(line.ToString(), f, b, (float)x, (float)at); }
                });
            }
            /// <summary>A photo; moving: a film of it. still: the part of its width from the left that never changes.</summary>
            public void Photo(double x, double y, double w, double h, bool moving, double still = 0)
            {
                int seed = random.Next(1000); steps.Add(delegate(Graphics g, int t)
                {
                    Bitmap b = Frame(moving ? t * 9 : 0, seed, still); g.InterpolationMode = InterpolationMode.Bilinear; g.SetClip(new RectangleF((float)x, (float)y, (float)w, (float)h)); g.DrawImage(b, (float)x - 2, (float)y - 2, (float)w + 6, (float)h + 6); g.ResetClip();
                });
            }
            static readonly Dictionary<string, Bitmap> frames = new Dictionary<string, Bitmap>();     // painted once, used in many scenes
            static Bitmap Frame(double shift, int seed, double still)
            {
                string key = shift + "/" + seed + "/" + still; Bitmap b; if (frames.TryGetValue(key, out b)) return b; b = new Bitmap(160, 90);
                for (int py = 0; py < 90; py++) for (int px = 0; px < 160; px++) { double m = px >= still * 160 ? shift : 0, v = 110 + 55 * Math.Sin((px + m + seed) / 13.0) + 45 * Math.Cos((py * 1.7 + px * 0.4 - m) / 11.0), q = 14 * Math.Sin(px * 1.9 + py * 2.3 + m); int a = Clip(v + q); b.SetPixel(px, py, Color.FromArgb(a, Clip(a * 0.8 + 20), Clip(200 - a * 0.6))); }
                return frames[key] = b;
            }
            static int Clip(double v) { return (int)Math.Max(1, Math.Min(255, v)); }

            Bitmap Paint(int t)
            {
                var b = new Bitmap((int)Bounds.Width, (int)Bounds.Height, PixelFormat.Format32bppRgb);
                using (Graphics g = Graphics.FromImage(b)) { g.ScaleTransform((float)k, (float)k); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; foreach (var s in steps) s(g, t); } return b;
            }
            static byte[] Samples(Bitmap b, Rect area)
            {
                int columns, rows; ScreenMap.Cells(area, out columns, out rows); int w = columns * ScreenMap.Sub, h = rows * ScreenMap.Sub; var r = new int[w * h]; byte[] all = Pictures.Bytes(b); int stride = b.Width * 4;
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) r[y * w + x] = BitConverter.ToInt32(all, (int)((y + 0.5) * b.Height / h) * stride + (int)((x + 0.5) * b.Width / w) * 4) & 0xFFFFFF; return ScreenMap.Greys(r);
            }
            public ScreenMap Look(int pictures) { var l = new List<byte[]>(); for (int t = 0; t < pictures; t++) using (Bitmap b = Paint(t)) l.Add(Samples(b, Bounds)); return S.Map = new ScreenMap(Bounds, l, null); }

            public void Save(string name, Rect card)
            {
                string folder = Environment.GetEnvironmentVariable("SUZUL_TEST_PICTURES"); if (string.IsNullOrEmpty(folder)) return; Directory.CreateDirectory(folder);
                using (Bitmap b = Paint(2)) using (Graphics g = Graphics.FromImage(b))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias; float u = (float)k;
                    if (S.Map != null) { float cw = (float)(Bounds.Width / S.Map.Columns), ch = (float)(Bounds.Height / S.Map.Rows); using (var red = new SolidBrush(Color.FromArgb(60, 255, 0, 0))) for (int y = 0; y < S.Map.Rows; y++) for (int x = 0; x < S.Map.Columns; x++) if (S.Map.At(MapLayer.Motion, x, y) > 0.3) g.FillRectangle(red, x * cw, y * ch, cw, ch); }
                    Frame(g, S.About, Color.OrangeRed); Frame(g, S.Caret, Color.Magenta); Frame(g, S.Focus, Color.RoyalBlue); foreach (Rect d in S.Dialogs) Frame(g, d, Color.Purple);
                    if (!S.Bar.IsEmpty) using (var teal = new SolidBrush(Color.FromArgb(14, 70, 68))) g.FillRectangle(teal, Here(S.Bar));
                    if (S.Pointer.HasValue) g.FillEllipse(Brushes.Black, Here(new Rect(S.Pointer.Value.X - 9 * k, S.Pointer.Value.Y - 9 * k, 18 * k, 18 * k)));
                    RectangleF at = Here(card); using (var fill = new SolidBrush(Color.FromArgb(235, 255, 253, 240))) g.FillRectangle(fill, at); g.FillEllipse(Brushes.Orange, at.X + 20 * u, at.Y - 34 * u, 34 * u, 34 * u);
                    using (var p = new Pen(Color.FromArgb(230, 140, 0), 4 * u)) g.DrawRectangle(p, at.X, at.Y, at.Width, at.Height); using (var f = new Font("Segoe UI", 24 * u, GraphicsUnit.Pixel)) g.DrawString("Merhaba! Ne yapalım?", f, Brushes.Black, at.X + 20 * u, at.Y + 16 * u);
                    using (Bitmap half = Pictures.Scale(b, 960, (int)(960.0 * b.Height / b.Width), InterpolationMode.HighQualityBilinear)) half.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
                }
            }
            RectangleF Here(Rect r) { return new RectangleF((float)(r.X - Bounds.X), (float)(r.Y - Bounds.Y), (float)r.Width, (float)r.Height); }
            void Frame(Graphics g, Rect r, Color c) { if (r.IsEmpty) return; RectangleF f = Here(r); using (var p = new Pen(c, (float)(3 * k))) g.DrawRectangle(p, f.X, f.Y, f.Width, f.Height); }
        }

        static readonly Color Ink = Color.FromArgb(30, 30, 30), Soft = Color.FromArgb(110, 110, 110), Blue = Color.FromArgb(0, 103, 192);
        static readonly Size Small = new Size(440, 130), Large = new Size(620, 380);
        static bool Cuts(Rect a, Rect b) { return !b.IsEmpty && LabelPlacer.Cuts(a, b); }
        static bool In(Rect card, PlaceScene s) { return card.Left >= s.Work.Left - 1 && card.Right <= s.Work.Right + 1 && card.Top >= s.Work.Top - 1 && card.Bottom <= s.Work.Bottom + 1; }

        static readonly Rect video = new Rect(24, 80, 1280, 720);
        static Stage YouTubePage(bool playing, double still)
        {
            var t = new Stage(0, 0, 1920, 1080, 1); t.Text(120, 18, 200, 30, 20, Ink); t.Box(640, 14, 560, 40, Color.FromArgb(235, 235, 235)); t.Text(660, 20, 160, 30, 16, Soft); t.Photo(24, 80, 1280, 720, playing, still);
            t.Text(24, 815, 900, 40, 22, Ink); t.Text(24, 860, 1240, 170, 15, Soft); for (int i = 0; i < 9; i++) { t.Photo(1326, 80 + i * 104, 168, 94, false); t.Text(1504, 80 + i * 104, 380, 70, 15, i % 2 == 0 ? Ink : Soft); }
            t.S.Bar = t.Px(740, 960, 440, 56); t.S.Main = t.Px(384, 216, 1152, 670); t.S.Pointer = new Point(700, 500); return t;
        }

        static void Maps(Check c)
        {
            Stage t = YouTubePage(true, 0); ScreenMap m = t.Look(3); Rect list = t.Px(1340, 80, 560, 900), text = t.Px(30, 865, 1100, 150);
            c.Equal(96, m.Columns, "cells across"); c.Equal(54, m.Rows, "cells down"); c.That(m.Share(MapLayer.Motion, video) > 0.9, "the whole video moves: " + m.Share(MapLayer.Motion, video));
            c.That(m.Share(MapLayer.Motion, list) < 0.01, "the list does not move"); c.That(m.Share(MapLayer.Picture, list) < 0.01, "small pictures are no film"); c.That(m.Share(MapLayer.Detail, text) > 0.3, "text is dense: " + m.Share(MapLayer.Detail, text));
            c.That(m.Share(MapLayer.Detail, t.Px(1210, 5, 600, 50)) < 0.01, "empty page is empty"); c.That(m.Share(MapLayer.Motion, new Rect(-500, -500, 100, 100)) == 0, "outside the screen is nothing");
            double left = m.Share(MapLayer.Detail, t.Px(0, 0, 960, 1080)), right = m.Share(MapLayer.Detail, t.Px(960, 0, 960, 1080)); c.That(Math.Abs((left + right) / 2 - m.Share(MapLayer.Detail, t.Bounds)) < 1e-6, "halves add up");
            var after = new ScreenMap(t.Bounds, new[] { new byte[96 * 54 * 16] }, m); c.That(after.Share(MapLayer.Motion, video) > 0.9, "a single later picture keeps the movement"); c.That(after.Share(MapLayer.Blank, t.Bounds) > 0.99, "a black screen is blank");
            m = t.Look(1); c.That(m.Share(MapLayer.Motion, t.Bounds) == 0, "one picture shows no movement"); c.That(m.Share(MapLayer.Picture, video) > 0.9, "but where the video is: " + m.Share(MapLayer.Picture, video));
            m = YouTubePage(true, 0.6).Look(3); c.That(m.Share(MapLayer.Motion, video) > 0.9, "a video in which only one side moves counts as a whole: " + m.Share(MapLayer.Motion, video));
            var raw = new int[96 * 54 * 16]; for (int i = 0; i < raw.Length; i++) raw[i] = -1; byte[] hidden = ScreenMap.Greys(raw); m = new ScreenMap(t.Bounds, new[] { hidden, hidden }, null); c.That(m.Share(MapLayer.Motion, m.Area) == 0 && Math.Abs(m.Share(MapLayer.Detail, m.Area) - 0.5) < 0.01, "a private window is only a grey area");
            int columns, rows; ScreenMap.Cells(new Rect(0, 0, 1080, 1920), out columns, out rows); c.That(columns == 54 && rows == 96, "an upright screen");
        }

        static void YouTube(Check c)
        {
            foreach (int pictures in new[] { 3, 1 }) foreach (double still in new[] { 0, 0.6 })
            {
                Stage t = YouTubePage(true, still); t.Look(pictures); Rect r = AnswerPlacer.Best(t.S, Small, null); if (still == 0) t.Save("youtube-" + pictures, r); string what = " (" + pictures + " pictures, still " + still + "): " + r;
                c.That(!Cuts(r, video), "never over the video" + what); c.That(r.Left > video.Right, "on the right side" + what); c.That(In(r, t.S), "on the screen" + what); c.That(!Cuts(r, t.S.Bar), "not on the bar" + what);
                double wide = AnswerPlacer.Widest(t.S, Large, null); c.That(wide < 600, "a long answer is asked to be narrower beside a video: " + wide); r = AnswerPlacer.Best(t.S, new Size(wide, Large.Width * Large.Height / wide), null); if (still == 0) t.Save("youtube-long-" + pictures, r); c.That(!Cuts(r, video), "a long answer is not over the video: " + r);
            }
        }

        static void Film(Check c)
        {
            var t = new Stage(0, 0, 1920, 1080, 1); t.S.Work = t.Bounds; t.S.FullScreen = true; t.Photo(0, 0, 1920, 1080, true); t.Box(620, 960, 680, 60, Color.FromArgb(10, 10, 10)); t.Text(640, 966, 640, 50, 30, Color.White); t.S.Main = t.Px(384, 216, 1152, 670); t.Look(3);
            double wide = AnswerPlacer.Widest(t.S, Small, null); c.Equal(AnswerPlacer.Small, wide, "a smaller card in front of a film"); Rect r = AnswerPlacer.Best(t.S, new Size(wide, 150), null); t.Save("film", r); Corner(c, t, r, "a film");
            foreach (Size s in new[] { Small, Large }) { r = AnswerPlacer.Best(t.S, s, null); c.That(!Cuts(r, t.Px(560, 900, 800, 180)), "never on the subtitles " + r); }
            t.S.Pointer = new Point(1700, 120); r = AnswerPlacer.Best(t.S, new Size(wide, 150), null); c.That(r.Right < 960, "the mouse in one corner sends it to another: " + r);
            // A game: the map in the upper right corner is full of detail.
            t = new Stage(0, 0, 2560, 1440, 1.25); t.S.Work = t.Bounds; t.S.FullScreen = true; t.Photo(0, 0, 2048, 1152, true); t.Box(1690, 20, 340, 260, Color.Black); t.Text(1700, 24, 320, 250, 12, Color.White); t.Look(3); r = AnswerPlacer.Best(t.S, new Size(360, 150), null); t.Save("game", r); Corner(c, t, r, "a game"); c.That(!Cuts(r, t.Px(1690, 20, 340, 260)), "not on the map of the game: " + r);
        }
        static void Corner(Check c, Stage t, Rect r, string what) { Rect b = t.Bounds; c.That(Math.Min(r.Left - b.Left, b.Right - r.Right) < 60 && r.Top - b.Top < 130, what + ": in an upper corner " + r); }

        static Stage DocumentPage(double line)
        {
            var t = new Stage(0, 0, 1920, 1080, 1); t.Box(0, 0, 1920, 1080, Color.FromArgb(232, 232, 232)); t.Box(0, 0, 1920, 150, Color.FromArgb(243, 243, 243)); for (int i = 0; i < 26; i++) t.Box(30 + i * 60, 60, 36, 36, Color.FromArgb(70 + i * 5, 110, 160)); t.Text(20, 105, 1500, 30, 13, Soft);
            t.Box(552, 170, 816, 862, Color.White); if (line > 250) t.Text(640, 240, 640, line - 240, 16, Ink); t.S.Focus = t.Px(0, 150, 1920, 882); t.S.Caret = t.Px(900, line, 2, 22); t.S.Main = t.Px(384, 216, 1152, 670); t.S.Bar = t.Px(740, 960, 440, 56); return t;
        }
        static void Document(Check c)
        {
            foreach (double line in new[] { 240.0, 520, 860 })
            {
                Stage p = DocumentPage(line); p.Look(2); Rect a = AnswerPlacer.Best(p.S, Small, null); p.Save("document-" + line, a); c.That(!Cuts(a, p.Px(640, line - 40, 640, 120)), "not on the line that is being written: " + a); c.That(!Cuts(a, p.Px(640, 240, 640, line - 200)), "not on the text: " + a); c.That(a.Left > 960, "beside the page on the right: " + a);
            }
            var t = new Stage(0, 0, 1920, 1080, 1); t.S.Focus = t.Px(1400, 500, 480, 40); t.Look(1); Rect r = AnswerPlacer.Best(t.S, Small, null); c.That(!Cuts(r, t.S.Focus), "a single text box stays free: " + r);
            t.S.Focus = Rect.Empty; t.S.Selection = t.Px(1300, 400, 600, 300); r = AnswerPlacer.Best(t.S, Small, null); c.That(!Cuts(r, t.S.Selection), "what is selected stays free: " + r);
        }

        static void Dialog(Check c)
        {
            var t = new Stage(0, 0, 1920, 1080, 1); t.Text(60, 80, 1800, 900, 15, Soft); var d = new Rect(660, 380, 600, 280); t.Box(d.X, d.Y, d.Width, d.Height, Color.White); t.Text(690, 410, 540, 80, 18, Ink); t.Box(960, 600, 120, 36, Blue); t.Box(1100, 600, 120, 36, Color.FromArgb(220, 220, 220));
            t.S.Dialogs.Add(d); t.S.Main = t.Px(384, 216, 1152, 670); t.S.Bar = t.Px(740, 960, 440, 56); t.S.Pointer = new Point(1020, 618); t.Look(2); Rect r = AnswerPlacer.Best(t.S, Small, null); t.Save("dialog", r); c.That(!Cuts(r, d), "a dialog and its buttons stay free: " + r); r = AnswerPlacer.Best(t.S, Large, null); c.That(!Cuts(r, d), "also with a long answer: " + r);
        }

        static void Pointed(Check c)
        {
            Stage t; Rect r;
            foreach (Point p in new[] { new Point(200, 300), new Point(1700, 300), new Point(900, 520), new Point(1750, 900), new Point(60, 960) })
            {
                t = new Stage(0, 0, 1920, 1080, 1); t.Box(0, 0, 300, 1032, Color.FromArgb(240, 240, 240)); for (int i = 0; i < 14; i++) t.Text(40, 90 + i * 60, 220, 30, 16, Ink); for (int i = 0; i < 8; i++) { t.Text(360, 100 + i * 110, 700, 30, 18, Ink); t.Box(1700, 100 + i * 110, 80, 36, Blue); }
                t.S.About = new Rect(p.X, p.Y, 180, 44); t.S.Pointer = new Point(p.X + 90, p.Y + 22); t.S.Main = t.Px(384, 216, 1152, 670); t.S.Bar = t.Px(740, 960, 440, 56); t.Look(2); r = AnswerPlacer.Best(t.S, Small, null); if (p.X == 900 || p.X == 1700) t.Save("pointed-" + p.X, r);
                Rect a = t.S.About, wide = a; wide.Inflate(12, 12); c.That(!Cuts(r, wide), "what was pointed at stays free: " + r + " " + p); double dx = Math.Max(0, Math.Max(r.Left - a.Right, a.Left - r.Right)), dy = Math.Max(0, Math.Max(r.Top - a.Bottom, a.Top - r.Bottom)); c.That(dx * dx + dy * dy < 520 * 520, "and the answer is near it: " + r + " " + p);
            }
            t = new Stage(0, 0, 1920, 1080, 1); t.S.About = t.Bounds; t.Look(1); r = AnswerPlacer.Best(t.S, Small, null); c.That(In(r, t.S) && r.Left > 960, "the whole window was meant: as if nothing was: " + r);
        }

        static void Screens(Check c)
        {
            var t = new Stage(-2880, -300, 2880, 1620, 1.5); Rect film = t.Px(24, 80, 1280, 720); t.Photo(24, 80, 1280, 720, true); t.Text(24, 830, 1200, 180, 15, Soft); for (int i = 0; i < 9; i++) t.Text(1326, 80 + i * 104, 520, 70, 15, Ink); t.S.Bar = new Rect(740, 960, 440, 56); t.S.Pointer = new Point(900, 500); t.Look(3);
            Rect r = AnswerPlacer.Best(t.S, Small, new Rect(1400, 400, 440, 130)); t.Save("second-screen", r); c.That(In(r, t.S), "on the second screen left of the first: " + r); c.Equal(660.0, r.Width, "with the size of that screen"); c.That(!Cuts(r, film), "not over the video there: " + r); c.That(r.Left == Math.Round(r.Left) && r.Top == Math.Round(r.Top), "whole pixels");
            t = new Stage(1920, -400, 1080, 1920, 1); t.Text(40, 80, 1000, 900, 16, Ink); t.Look(2); r = AnswerPlacer.Best(t.S, Small, null); c.That(In(r, t.S) && r.Top > 550, "an upright screen, below the text: " + r);
        }

        static void Full(Check c)
        {
            var t = new Stage(0, 0, 1366, 768, 1); t.Text(10, 10, 1340, 700, 15, Ink); t.S.Dialogs.Add(t.Px(300, 150, 760, 420)); t.S.Focus = t.Px(320, 480, 720, 40); t.S.Caret = t.Px(500, 490, 2, 20); t.S.Bar = t.Px(463, 640, 440, 56); t.S.Pointer = new Point(1200, 100); t.S.Main = t.Px(270, 150, 820, 470); t.Look(2);
            Rect r = AnswerPlacer.Best(t.S, new Size(440, 160), null); t.Save("no-room", r); c.That(In(r, t.S) && !Cuts(r, t.S.Bar), "no free place: on the screen, not on the bar: " + r); c.That(!Cuts(r, t.S.Focus), "and not where is being written: " + r); Rect i = Rect.Intersect(r, t.S.Dialogs[0]); c.That(i.IsEmpty || i.Width * i.Height < 0.5 * r.Width * r.Height, "as little of the dialog as possible: " + r);
            t = new Stage(0, 0, 1366, 768, 1); t.Photo(0, 0, 1366, 768, true); t.Look(3); r = AnswerPlacer.Best(t.S, Small, null); c.That(In(r, t.S), "everything moves: " + r);
            t = new Stage(0, 0, 640, 480, 1); t.S.Bar = t.Px(100, 350, 440, 56); r = AnswerPlacer.Best(t.S, new Size(700, 600), null); c.That(!r.IsEmpty && r.Top >= 0, "a card larger than the screen: " + r);
        }

        static void Steady(Check c)
        {
            Stage t = YouTubePage(true, 0); t.Look(3); Rect first = AnswerPlacer.Best(t.S, Small, null), r = first; int moved = 0; var random = new Random(2);
            for (int i = 0; i < 12; i++) { t.S.Pointer = new Point(random.Next(1300), random.Next(1000)); Rect n = AnswerPlacer.Best(t.S, new Size(440, 100 + 30 * (i % 3)), r); if (Math.Abs(n.Right - r.Right) > 1 || Math.Abs(n.Bottom - r.Bottom) > 1) moved++; r = n; }
            c.Equal(0, moved, "answers of different height stand on the same line"); Rect other = AnswerPlacer.Best(t.S, Small, t.Px(1464, 300, 440, 130)); c.Equal(300.0, other.Top, "a place that is nearly as good is kept"); other = AnswerPlacer.Best(t.S, Small, t.Px(500, 300, 440, 130)); c.That(!Cuts(other, video), "but not one over the video that began since: " + other);
            t.S.Pointer = new Point(first.X + 200, first.Y + 60); other = AnswerPlacer.Best(t.S, Small, first); c.That(!other.Contains(t.S.Pointer.Value), "nor one under the mouse: " + other);
            t = new Stage(0, 0, 1920, 1080, 1); t.Look(2); Rect a = AnswerPlacer.Best(t.S, Small, null), b = AnswerPlacer.Best(t.S, Small, null); c.Equal(a, b, "the same scene, the same place"); c.That(a.Right > 1880, "an empty screen: at the right edge " + a);
        }

        static void Chosen(Check c)
        {
            Stage t = YouTubePage(true, 0); t.Look(3); Rect want = t.Px(1464, 700, 440, 130); t.S.Chosen = AnswerPlacer.PartOf(t.Screen, want); Rect r = AnswerPlacer.Best(t.S, Small, t.Px(1464, 200, 440, 130)); c.That(Math.Abs(r.X - want.X) < 2 && Math.Abs(r.Y - want.Y) < 2, "the place of the user wins: " + r);
            r = AnswerPlacer.Best(t.S, new Size(440, 300), null); c.That(Math.Abs(r.Right - want.Right) < 2 && In(r, t.S), "also for a larger card, on the same side: " + r); t.S.Chosen = AnswerPlacer.PartOf(t.Screen, t.Px(400, 300, 440, 130)); r = AnswerPlacer.Best(t.S, Small, null); t.Save("chosen-on-video", r); c.That(!Cuts(r, video), "not when a video plays there: " + r);
            t.S.Chosen = new Point(0.5, 1); t.S.Map = null; r = AnswerPlacer.Best(t.S, Small, null); c.That(!Cuts(r, t.S.Bar) && r.Bottom > 780 && Math.Abs(r.X - 740) < 2, "above the bar when that is where the user put it: " + r);
            t = DocumentPage(520); t.Look(1); t.S.Chosen = AnswerPlacer.PartOf(t.Screen, t.Px(740, 480, 440, 130)); r = AnswerPlacer.Best(t.S, Small, null); c.That(!Cuts(r, t.Px(640, 480, 640, 120)), "not when the user writes there: " + r); t.S.Chosen = AnswerPlacer.PartOf(t.Screen, t.Px(20, 300, 440, 130)); r = AnswerPlacer.Best(t.S, Small, null); c.Equal(20.0, r.X, "else in a document too");
        }

        static void Unknown(Check c) { Stage t = YouTubePage(true, 0); Rect r = AnswerPlacer.Best(t.S, Small, null); c.That(In(r, t.S) && r.Right > 1880 && !Cuts(r, t.S.Bar), "without a map: at the right edge " + r); }

        static void Many(Check c)
        {
            var random = new Random(9); int off = 0, bar = 0, n = 0; double worst = 0, sum = 0; Stage a = YouTubePage(true, 0), b = DocumentPage(520); a.Look(3); b.Look(2);
            for (int i = 0; i < 600; i++)
            {
                PlaceScene s = i % 2 == 0 ? a.S : b.S; s.Pointer = new Point(random.Next(1920), random.Next(1080)); s.Bar = new Rect(random.Next(1480), random.Next(970), 440, 56); s.About = i % 3 == 0 ? new Rect(random.Next(1700), random.Next(900), 10 + random.Next(600), 10 + random.Next(300)) : Rect.Empty; s.Chosen = i % 5 == 0 ? new Point(random.NextDouble(), random.NextDouble()) : (Point?)null;
                var card = new Size(360 + random.Next(260), 70 + random.Next(400)); Rect? last = i % 4 < 2 ? new Rect(random.Next(1500), random.Next(900), 440, 130) : (Rect?)null; var w = Stopwatch.StartNew(); Rect r = AnswerPlacer.Best(s, card, last); double ms = w.Elapsed.TotalMilliseconds; if (i > 20) { worst = Math.Max(worst, ms); sum += ms; } n++; if (!In(r, s)) off++; if (Cuts(r, s.Bar)) bar++;
            }
            c.Equal(0, off, "always on the screen, of " + n); c.Equal(0, bar, "never on the bar, of " + n); c.That(sum / n < 5, "found at once: " + (sum / n).ToString("0.00") + " ms"); Console.WriteLine("  a place takes " + (sum / n).ToString("0.000") + " ms, at most " + worst.ToString("0.00"));
        }

        static void Store(Check c)
        {
            string file = Path.Combine(Settings.Home, "places-" + Guid.NewGuid().ToString("N") + ".json"); var m = new UiMonitor { Bounds = new Rect(0, 0, 1920, 1080), Work = new Rect(0, 0, 1920, 1032), Scale = 1 }; var p = new ChosenPlaces(file); c.That(p.Get("chrome") == null, "nothing chosen yet");
            p.Set("Chrome", m, new Rect(1464, 60, 440, 130)); Point? g = new ChosenPlaces(file).Get("chrome"); c.That(g.HasValue && g.Value == new Point(1, 0), "kept in the file: " + g); c.That(!File.Exists(file + ".tmp"), "no half file stays"); p.Set("keepass", m, new Rect(0, 60, 440, 130)); c.Equal(1, p.Count, "nothing about private programs"); p.Set("", m, new Rect(0, 60, 440, 130)); c.Equal(1, p.Count, "nor without a name");
            for (int i = 0; i < 60; i++) p.Set("program" + i, m, new Rect(100, 100 + i, 440, 130)); c.Equal(ChosenPlaces.Most, p.Count, "at most 50"); c.That(p.Get("program0") == null && p.Get("program59") != null, "the oldest goes first"); p.Forget("program59"); c.That(new ChosenPlaces(file).Get("program59") == null, "one forgotten"); p.Forget(); c.Equal(0, new ChosenPlaces(file).Count, "all forgotten");
            File.WriteAllText(file, "{\"a\":{\"X\":7,\"Y\":0},\"b\":null,\"c\":{\"X\":0.5,\"Y\":0.5}}"); c.Equal(1, new ChosenPlaces(file).Count, "numbers that make no sense are left out"); File.WriteAllText(file, "{oops"); c.Equal(0, new ChosenPlaces(file).Count, "a broken file is no accident");
        }

        /// <summary>Only what happens without looking at the screen: private windows, waiting, closing.</summary>
        static void Sampler(Check c)
        {
            var m = new UiMonitor { Bounds = new Rect(0, 0, 1920, 1080), Work = new Rect(0, 0, 1920, 1032), Scale = 1 };
            using (var s = new ScreenSampler { Private = delegate { return true; }, Windows = delegate { return new List<IntPtr>(); } })
            {
                var w = Stopwatch.StartNew(); s.Begin(m, new IntPtr(1)); c.That(w.ElapsedMilliseconds < 50, "a command is not held up"); Thread.Sleep(150); c.That(s.Get(m, new IntPtr(1), 0) == null, "no map of a private window"); c.That(s.CopyMs == 0, "its screen was never copied"); w.Restart(); c.That(s.Get(m, new IntPtr(1), 1000) == null && w.ElapsedMilliseconds < 500, "and nobody waits for one"); s.End();
            }
            var closed = new ScreenSampler(); closed.Dispose(); closed.Begin(m, IntPtr.Zero); c.That(closed.Get(m, IntPtr.Zero, 50) == null, "closed is closed"); c.That(new ScreenSampler().Get(null, IntPtr.Zero, 50) == null, "no screen, no map");
        }
    }
}
