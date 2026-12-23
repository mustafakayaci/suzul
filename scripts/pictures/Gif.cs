// Writes an animated GIF that repeats for ever. Windows can write GIFs, but not how long a picture stays; few colours and only what changed keep the file small.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Suzul
{
    sealed class Gif
    {
        readonly int width, height; readonly List<int[]> pictures = new List<int[]>(); readonly int delay;
        /// <summary>delay: hundredths of a second for each picture.</summary>
        public Gif(int width, int height, int delay) { this.width = width; this.height = height; this.delay = delay; }

        public void Add(BitmapSource b)
        {
            var c = new FormatConvertedBitmap(b, PixelFormats.Bgra32, null, 0); var p = new int[width * height]; c.CopyPixels(p, width * 4, 0); pictures.Add(p);
        }

        /// <summary>colours: at most 255; one more is kept for "as before".</summary>
        public void Save(string file, int colours)
        {
            int[] palette = Choose(colours); int none = palette.Length, bits = 2; while (1 << bits < none + 1) bits++;
            var near = new Dictionary<int, byte>(); using (var f = File.Create(file)) using (var w = new BinaryWriter(f))
            {
                w.Write(Encoding.ASCII.GetBytes("GIF89a")); w.Write((ushort)width); w.Write((ushort)height); w.Write((byte)(0x80 | 0x70 | bits - 1)); w.Write((byte)0); w.Write((byte)0);
                for (int i = 0; i < 1 << bits; i++) { int c = i < palette.Length ? palette[i] : 0; w.Write((byte)(c >> 16)); w.Write((byte)(c >> 8)); w.Write((byte)c); }
                w.Write(new byte[] { 0x21, 0xFF, 11 }); w.Write(Encoding.ASCII.GetBytes("NETSCAPE2.0")); w.Write(new byte[] { 3, 1, 0, 0, 0 });
                byte[] before = null; int wait = delay;
                for (int n = 0; n < pictures.Count; n++)
                {
                    var now = new byte[width * height]; int[] p = pictures[n];
                    for (int i = 0; i < p.Length; i++) { byte k; if (!near.TryGetValue(p[i], out k)) near[p[i]] = k = Nearest(palette, p[i]); now[i] = k; }
                    int x0 = 0, y0 = 0, x1 = width, y1 = height; if (before != null) { x0 = width; y0 = height; x1 = y1 = 0; for (int i = 0; i < now.Length; i++) if (now[i] != before[i]) { int x = i % width, y = i / width; x0 = Math.Min(x0, x); x1 = Math.Max(x1, x + 1); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y + 1); } if (x1 == 0) { x0 = y0 = 0; x1 = y1 = 1; } }
                    var part = new byte[(x1 - x0) * (y1 - y0)]; for (int y = y0, i = 0; y < y1; y++) for (int x = x0; x < x1; x++, i++) { byte k = now[y * width + x]; part[i] = before != null && before[y * width + x] == k ? (byte)none : k; }
                    w.Write(new byte[] { 0x21, 0xF9, 4, 0x05 }); w.Write((ushort)wait); w.Write((byte)none); w.Write((byte)0);
                    w.Write((byte)0x2C); w.Write((ushort)x0); w.Write((ushort)y0); w.Write((ushort)(x1 - x0)); w.Write((ushort)(y1 - y0)); w.Write((byte)0); Pack(w, part, bits); before = now;
                }
                w.Write((byte)0x3B);
            }
        }

        /// <summary>Colours are weighed by how often they appear, but a rare bright one keeps its place: the choice goes by the widest box, not by the count alone.</summary>
        int[] Choose(int most)
        {
            var count = new Dictionary<int, int>(); int step = Math.Max(1, pictures.Count / 40); for (int n = 0; n < pictures.Count; n += step) foreach (int c in pictures[n]) { int v; count.TryGetValue(c & 0xFFFFFF, out v); count[c & 0xFFFFFF] = v + 1; }
            var boxes = new List<List<KeyValuePair<int, int>>> { count.ToList() };
            while (boxes.Count < most)
            {
                List<KeyValuePair<int, int>> best = null; double worth = 0; int by = 0;
                foreach (var b in boxes) { if (b.Count < 2) continue; double sum = b.Sum(k => (double)k.Value); for (int s = 16; s >= 0; s -= 8) { int lo = b.Min(k => k.Key >> s & 255), hi = b.Max(k => k.Key >> s & 255); double v = (hi - lo) * Math.Pow(sum, 0.25); if (hi > lo && v > worth) { worth = v; best = b; by = s; } } }
                if (best == null) break; boxes.Remove(best); double mid = (best.Min(k => k.Key >> by & 255) + best.Max(k => k.Key >> by & 255)) / 2.0; boxes.Add(best.Where(k => (k.Key >> by & 255) <= mid).ToList()); boxes.Add(best.Where(k => (k.Key >> by & 255) > mid).ToList());
            }
            // The most frequent colour of a box, not the mean: large areas keep their exact colour.
            return boxes.Select(b => b.OrderByDescending(k => k.Value).First().Key).ToArray();
        }
        static byte Nearest(int[] palette, int c)
        {
            int best = 0; long least = long.MaxValue; int r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255;
            for (int i = 0; i < palette.Length; i++) { int dr = (palette[i] >> 16 & 255) - r, dg = (palette[i] >> 8 & 255) - g, db = (palette[i] & 255) - b; long d = 3L * dr * dr + 5L * dg * dg + 2L * db * db; if (d < least) { least = d; best = i; } }
            return (byte)best;
        }

        // LZW as in the GIF89a specification, appendix F.
        static void Pack(BinaryWriter w, byte[] data, int bits)
        {
            w.Write((byte)bits); var block = new List<byte>(); int hold = 0, held = 0, clear = 1 << bits, size = bits + 1, next = clear + 2; var codes = new Dictionary<int, int>();
            Action<int> put = delegate(int code) { hold |= code << held; held += size; while (held >= 8) { block.Add((byte)hold); hold >>= 8; held -= 8; if (block.Count == 255) { w.Write((byte)255); w.Write(block.ToArray()); block.Clear(); } } };
            put(clear); int at = data[0];
            for (int i = 1; i < data.Length; i++)
            {
                int key = at << 8 | data[i], code; if (codes.TryGetValue(key, out code)) { at = code; continue; }
                put(at); at = data[i]; if (next < 4096) { if (next == 1 << size) size++; codes[key] = next++; } else { put(clear); codes.Clear(); size = bits + 1; next = clear + 2; }
            }
            put(at); put(clear + 1); if (held > 0) block.Add((byte)hold); if (block.Count > 0) { w.Write((byte)block.Count); w.Write(block.ToArray()); } w.Write((byte)0);
        }
    }
}
