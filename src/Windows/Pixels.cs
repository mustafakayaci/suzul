// Windows' own text recognition, and pictures in memory.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using Rect = System.Windows.Rect;

namespace Suzul
{
    /// <summary>Windows' own text recognition. Stays on this computer.</summary>
    public static class PixelReader
    {
        static readonly object gate = new object();
        static OcrEngine engine; static string tried;           // the language the engine was made for
        /// <summary>The region whose letters are read, such as "tr-TR"; "" when nothing is read.</summary>
        public static string Reads { get { lock (gate) { OcrEngine e = Engine(); return e == null ? "" : e.RecognizerLanguage.LanguageTag; } } }

        static OcrEngine Engine()
        {
            string now = Settings.Current.Language; if (tried == now) return engine; engine = null;
            try
            {
                var tr = new Language(Tongue.Culture(now).Name);
                if (OcrEngine.IsLanguageSupported(tr)) engine = OcrEngine.TryCreateFromLanguage(tr);
                if (engine == null) engine = OcrEngine.TryCreateFromUserProfileLanguages();
            }
            catch (COMException) { engine = null; }                   // Windows without the text recognition feature
            catch (TypeLoadException) { engine = null; }
            tried = now; return engine;
        }
        public static bool Available { get { lock (gate) return Engine() != null; } }

        /// <summary>Lines with word positions; origin is added to every position. Null when recognition is not available or was cancelled.</summary>
        public static List<OcrLine> Read(Bitmap picture, double originX, double originY, Func<bool> cancelled, double enlarge = 0)
        {
            lock (gate)
            {
                OcrEngine e = Engine(); if (e == null) return null;
                // Interface text at 100% scaling is small for the recogniser; twice the size reads much better.
                double zoom = Math.Min(enlarge > 0 ? enlarge : picture.Width * picture.Height < 2600000 ? 2.0 : 1.0, (double)OcrEngine.MaxImageDimension / Math.Max(picture.Width, picture.Height));
                Bitmap use = picture;
                if (Math.Abs(zoom - 1) > 0.001) use = Pictures.Scale(picture, Math.Max(1, (int)(picture.Width * zoom)), Math.Max(1, (int)(picture.Height * zoom)), InterpolationMode.HighQualityBilinear);
                try
                {
                    using (SoftwareBitmap soft = SoftwareBitmap.CreateCopyFromBuffer(Buffer(Pictures.Bytes(use)), BitmapPixelFormat.Bgra8, use.Width, use.Height, BitmapAlphaMode.Ignore))
                    {
                        OcrResult r = Wait(e.RecognizeAsync(soft), cancelled); if (r == null) return null;
                        double sx = (double)picture.Width / use.Width, sy = (double)picture.Height / use.Height;
                        var lines = new List<OcrLine>();
                        foreach (Windows.Media.Ocr.OcrLine l in r.Lines)
                        {
                            var line = new OcrLine { Text = Han.Join(l.Text), Bounds = Rect.Empty };
                            foreach (Windows.Media.Ocr.OcrWord w in l.Words)
                            {
                                var b = w.BoundingRect;
                                var word = new OcrWord { Text = w.Text, Norm = TextTools.Norm(w.Text), Bounds = new Rect(originX + b.X * sx, originY + b.Y * sy, b.Width * sx, b.Height * sy) };
                                line.Words.Add(word); line.Bounds.Union(word.Bounds);
                            }
                            if (line.Words.Count > 0) lines.Add(line);
                        }
                        return lines;
                    }
                }
                finally { if (use != picture) use.Dispose(); }
            }
        }

        static IBuffer Buffer(byte[] b) { using (var w = new DataWriter()) { w.WriteBytes(b); return w.DetachBuffer(); } }

        static OcrResult Wait(IAsyncOperation<OcrResult> o, Func<bool> cancelled)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                while (o.Status == AsyncStatus.Started)
                {
                    if (sw.ElapsedMilliseconds > 5000 || (cancelled != null && cancelled())) { o.Cancel(); return null; }
                    Thread.Sleep(2);
                }
                return o.Status == AsyncStatus.Completed ? o.GetResults() : null;
            }
            finally { if (o.Status != AsyncStatus.Started) o.Close(); }
        }
    }

    public static class Pictures
    {
        public static Bitmap Scale(Bitmap b, int w, int h, InterpolationMode mode)
        {
            var r = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(r))
            using (var a = new ImageAttributes())
            {
                g.InterpolationMode = mode; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.CompositingMode = CompositingMode.SourceCopy;
                a.SetWrapMode(WrapMode.TileFlipXY);                   // no dark line at the edges
                g.DrawImage(b, new Rectangle(0, 0, w, h), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, a);
            }
            return r;
        }

        public static byte[] Bytes(Bitmap b)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try { var r = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, r, 0, r.Length); return r; }
            finally { b.UnlockBits(d); }
        }

        public static byte[] Jpeg(Bitmap b, long quality)
        {
            ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(delegate(ImageCodecInfo c) { return c.FormatID == ImageFormat.Jpeg.Guid; });
            using (var p = new EncoderParameters(1))
            using (var m = new MemoryStream())
            {
                p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                b.Save(m, codec, p); return m.ToArray();
            }
        }

        /// <summary>Some programs draw nothing for PrintWindow: the result is one flat black area.</summary>
        public static bool IsBlack(Bitmap b)
        {
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                    if ((b.GetPixel((x * 2 + 1) * b.Width / 48, (y * 2 + 1) * b.Height / 48).ToArgb() & 0xFFFFFF) != 0) return false;
            return true;
        }

        /// <summary>A program that knows nothing of screen scaling draws itself small into the upper left corner: everything outside stays black.</summary>
        public static bool OnlyCorner(Bitmap b, double scale)
        {
            int w = (int)Math.Ceiling(b.Width * scale) + 2, h = (int)Math.Ceiling(b.Height * scale) + 2;
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                {
                    int px = (x * 2 + 1) * b.Width / 48, py = (y * 2 + 1) * b.Height / 48;
                    if ((px >= w || py >= h) && (b.GetPixel(px, py).ToArgb() & 0xFFFFFF) != 0) return false;
                }
            return true;
        }

        /// <summary>Size that fits maxEdge on the longer side; never larger than the original.</summary>
        public static System.Drawing.Size Fit(int w, int h, int maxEdge)
        {
            int edge = Math.Max(w, h);
            if (maxEdge <= 0 || edge <= maxEdge) return new System.Drawing.Size(w, h);
            double f = (double)maxEdge / edge;
            return new System.Drawing.Size(Math.Max(1, (int)Math.Round(w * f)), Math.Max(1, (int)Math.Round(h * f)));
        }
    }
}
