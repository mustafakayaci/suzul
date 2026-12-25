// Pictures of the screen for reading the text in them.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public sealed partial class PictureText
    {
        // ---------------------------------------------------------------- pixels

        static Shot CutOut(Shot all, Rect area)
        {
            Rect r = Rect.Intersect(area, all.Area); if (r.IsEmpty || r.Width < 4 || r.Height < 4) return null; var p = Rectangle.Intersect(new Rectangle((int)(r.X - all.Area.X), (int)(r.Y - all.Area.Y), (int)Math.Ceiling(r.Width), (int)Math.Ceiling(r.Height)), new Rectangle(0, 0, all.Picture.Width, all.Picture.Height)); if (p.Width < 4 || p.Height < 4) return null;
            return new Shot { Picture = all.Picture.Clone(p, PixelFormat.Format32bppRgb), Area = new Rect(all.Area.X + p.X, all.Area.Y + p.Y, p.Width, p.Height) };
        }

        /// <summary>A place on the screen as the user sees it. What can be seen of private windows there is black.</summary>
        static Shot OffScreen(Rect area)
        {
            var r = new Rectangle((int)area.X, (int)area.Y, (int)Math.Round(area.Width), (int)Math.Round(area.Height)); if (r.Width < 4 || r.Height < 4 || r.Width > 16000 || r.Height > 16000) return null; var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb); bool good = false;
            try
            {
                using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); try { good = Native.CopyScreen(dc, 0, 0, r.Width, r.Height, r.X, r.Y); } finally { g.ReleaseHdc(dc); } if (good) Blacken(g, r, Native.TopWindows()); }
                return good ? new Shot { Picture = b, Area = area } : null;
            }
            finally { if (!good) b.Dispose(); }
        }
        static void Blacken(Graphics g, Rectangle area, List<IntPtr> windows)
        {
            using (var open = new Region(area))                       // what no window in front covers yet
                foreach (IntPtr h in windows)
                {
                    if (!Native.Shown(h) || Native.IsIconic(h) || (Native.ExStyle(h) & 0x20) != 0) continue; Native.RECT v = Native.VisibleBounds(h); var w = Rectangle.Intersect(area, new Rectangle(v.Left, v.Top, Math.Max(0, v.Width), Math.Max(0, v.Height))); if (w.Width <= 0 || w.Height <= 0) continue;
                    if (Safety.IsBlockedWindow(h) || PrivateWindow.IsAnnounced(h)) using (Region part = open.Clone()) { part.Intersect(w); part.Translate(-area.X, -area.Y); g.FillRegion(Brushes.Black, part); }
                    if ((Native.ExStyle(h) & 0x80000) == 0) open.Exclude(w);                    // one that can be seen through does not hide what is behind it
                }
        }

        /// <summary>The text in a picture, lines and columns as they are read. "" when there is none.</summary>
        internal static string Read(Bitmap b, Func<bool> cancelled)
        {
            int most = Math.Max(b.Width, b.Height); double limit = Math.Min(4, Math.Min(9000.0 / most, Math.Sqrt(3e7 / (b.Width * (double)b.Height)))), first = Math.Min(limit, b.Width * (double)b.Height < 2600000 ? 2 : 1); List<OcrLine> best = PixelReader.Read(b, 0, 0, cancelled, first); if (best == null) return "";
            // The first look tells how large the letters are; then they are read at the size that suits the recogniser.
            double tall = Height(best), size = Math.Min(limit, best.Count == 0 ? 3 : Math.Max(1, Tall / Math.Max(3, tall)));
            using (var words = new Judge())
            {
                double value = words.Value(best); if (Math.Abs(size / first - 1) > 0.15) { List<OcrLine> again = PixelReader.Read(b, 0, 0, cancelled, size); double v = again == null ? 0 : words.Value(again); if (v >= value) { best = again; value = v; } }
                // Much of it makes no sense: letters over a film or a photo. Only the light or only the dark parts of it may read better.
                if (value < 0.85 * Letters(best) || best.Count == 0)
                    foreach (bool light in new[] { true, false })
                    {
                        if (cancelled != null && cancelled()) return ""; using (Bitmap only = Only(b, light)) { List<OcrLine> other = PixelReader.Read(only, 0, 0, cancelled, size); double v = other == null ? 0 : words.Value(other); if (v > 1.05 * value) { best = other; value = v; } }
                    }
                if (best.Count > 0 && value < 0.3 * Letters(best)) return "";                  // leaves and bricks that look like letters
            }
            return ReadingOrder.Text(best);
        }

        /// <summary>How much of a recognised text makes sense, in letters.</summary>
        sealed class Judge : IDisposable
        {
            static readonly Regex word = new Regex(@"^[(""“'‘\[]*(?:\p{L}+(?:['’\-/]\p{L}+)*|[+\-]?[\d][\d.,:/%\-]*(?:['’]?\p{L}{1,4})?|[#@]?[\w.\-]+@?[\w.\-/]+\.\p{Ll}{2,}\S*)[)""”'’\].,;:!?…]*$", RegexOptions.CultureInvariant); static readonly char[] signs = " .,;:!?…()[]\"“”'’‘".ToCharArray();
            readonly Spelling.Dictionary own = new Spelling.Dictionary(Settings.Culture.Name), other = new Spelling.Dictionary(Settings.Culture.Name == "en-US" ? PixelReader.Reads == "tr" ? "tr-TR" : PixelReader.Reads : "en-US");
            public double Value(List<OcrLine> lines)
            {
                double v = 0; foreach (OcrLine l in lines) foreach (OcrWord w in l.Words)
                {
                    int n = w.Text.Count(char.IsLetterOrDigit); if (n == 0) { v -= 0.3; continue; } if (!word.IsMatch(w.Text)) { v -= 0.5 * n; continue; } string s = w.Text.Trim(signs); if (n < 3 || !s.All(char.IsLetter)) { v += n < 3 && s.All(char.IsLetter) ? 0.5 * n : n; continue; }
                    bool? a = own.Knows(s), b = a == true ? null : other.Knows(s); v += a == true || b == true ? n : a == null && b == null ? n : char.IsUpper(s[0]) ? 0.7 * n : 0.35 * n;          // a name is no mistake
                }
                return v;
            }
            public void Dispose() { own.Dispose(); other.Dispose(); }
        }

        /// <summary>Light letters, or dark ones, black on white; everything else goes.</summary>
        static Bitmap Only(Bitmap b, bool light)
        {
            byte[] p = Pictures.Bytes(b); var r = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppRgb); BitmapData d = r.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            for (int i = 0; i + 3 < p.Length; i += 4) { int v = (p[i] * 29 + p[i + 1] * 150 + p[i + 2] * 77) >> 8, x = light ? 255 - (v - 165) * 255 / 60 : (v - 30) * 255 / 60; p[i] = p[i + 1] = p[i + 2] = (byte)Math.Max(0, Math.Min(255, x)); }
            try { System.Runtime.InteropServices.Marshal.Copy(p, 0, d.Scan0, p.Length); } finally { r.UnlockBits(d); } return r;
        }
        static double Height(List<OcrLine> l) { var h = l.SelectMany(delegate(OcrLine x) { return x.Words; }).Where(delegate(OcrWord w) { return w.Text.Length > 1; }).Select(delegate(OcrWord w) { return w.Bounds.Height; }).OrderBy(delegate(double x) { return x; }).ToList(); return h.Count == 0 ? 0 : h[h.Count / 2]; }
        static int Letters(List<OcrLine> l) { return l.Sum(delegate(OcrLine x) { return x.Text.Count(char.IsLetterOrDigit); }); }
    }
}
