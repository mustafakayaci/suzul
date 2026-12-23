// Where something moves, where text is dense, where a picture lies: a very coarse map of the screen, so that the answer card can keep out of the way.
// The screen is copied four samples per cell and becomes a few numbers per cell at once. Nothing of it is stored or sent, and it is dropped after a few seconds.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace Suzul
{
    /// <summary>What a map says about a cell. Every value runs from 0 to 1.</summary>
    public enum MapLayer
    {
        Detail,                                   // text and edges
        Motion,                                   // it changes: video, animation. The whole of a video counts, also the parts that are still
        Picture,                                  // a large photo or a video that stands still
        Blank                                     // pure black: protected video looks like this in every copy
    }

    /// <summary>The screen as about 96 x 54 cells. Never changes after it was made; safe from any thread.</summary>
    public sealed class ScreenMap
    {
        public const int Long = 96, Sub = 4;      // cells on the longer side; samples per cell and direction
        internal const byte Hidden = 255;         // a sample that belongs to a private window
        const int Edge = 24, Changed = 10;        // steps of grey

        public readonly Rect Area; public readonly int Columns, Rows;
        public readonly byte[] Grey;
        readonly float[][] layers = new float[4][]; readonly double[][] sums = new double[4][];
        /// <summary>When it was taken (ScreenSampler.Now), and from how many pictures the movement is known. One picture shows no movement.</summary>
        public long TakenAt; public int Pictures;
        internal long Layout;

        /// <summary>Cells for a screen: 96 x 54 for 16:9, 54 x 96 for an upright one.</summary>
        public static void Cells(Rect area, out int columns, out int rows)
        {
            double w = Math.Max(1, area.Width), h = Math.Max(1, area.Height), f = Long / Math.Max(w, h); columns = Math.Max(8, (int)Math.Round(w * f)); rows = Math.Max(8, (int)Math.Round(h * f));
        }

        /// <summary>pictures: grey samples as Greys makes them, Columns*Sub x Rows*Sub each, oldest first, about 100 ms apart. before: an earlier map of the same view, whose movement is still believed.</summary>
        public ScreenMap(Rect area, IList<byte[]> pictures, ScreenMap before)
        {
            Area = area; int columns, rows; Cells(area, out columns, out rows); Columns = columns; Rows = rows; Pictures = pictures.Count; int n = columns * rows, w = columns * Sub, h = rows * Sub;
            Grey = new byte[n]; for (int i = 0; i < 4; i++) layers[i] = new float[n];
            var tone = new float[n]; float[] detail = layers[(int)MapLayer.Detail], motion = layers[(int)MapLayer.Motion], picture = layers[(int)MapLayer.Picture], blank = layers[(int)MapLayer.Blank];
            byte[] now = null, old = null;
            foreach (byte[] p in pictures) { old = now; now = p; if (old != null) Movement(old, now, motion); }
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int sum = 0, seen = 0, pairs = 0, sharp = 0, soft = 0, black = 0, at = r * columns + c;
                    for (int y = r * Sub; y < (r + 1) * Sub; y++)
                        for (int x = c * Sub; x < (c + 1) * Sub; x++)
                        {
                            int v = now[y * w + x]; if (v == Hidden) continue; seen++; sum += v; if (v == 0) black++;
                            for (int side = 0; side < 2; side++)
                            {
                                int o = side == 0 ? (x + 1 < w ? now[y * w + x + 1] : Hidden) : (y + 1 < h ? now[(y + 1) * w + x] : Hidden); if (o == Hidden) continue;
                                int d = Math.Abs(v - o); pairs++; if (d > Edge) sharp++; else if (d > 0) soft++;
                            }
                        }
                    if (seen < Sub * Sub) { detail[at] = 0.5f; motion[at] = 0; continue; }                   // not looked at: as good as a text
                    Grey[at] = (byte)(sum / seen); if (black == seen) blank[at] = 1; if (pairs == 0) continue;
                    detail[at] = Math.Min(1f, 2.2f * sharp / pairs); tone[at] = (float)soft / pairs;
                }
            // A page is flat colour with letters on it; a photo or a film has soft changes nearly everywhere.
            foreach (Int32Rect a in Regions(tone, 0.4f, 0, 0.45)) if (a.Width >= 0.2 * columns && a.Height >= 0.2 * rows && a.Width * a.Height < 0.9 * n) Fill(picture, a, 1);
            foreach (Int32Rect a in Regions(motion, 0.2f, 2, 0.22))
            {
                if (a.Width * a.Height < 0.02 * n || a.Width < 6 || a.Height < 4) continue; Int32Rect all = a;
                // Only the head of a speaker moves, but all of the picture is the video.
                foreach (Int32Rect p in Regions(picture, 0.5f, 0, 0.5)) if (Overlap(a, p) > 0.6 * a.Width * a.Height) all = Union(all, p);
                Fill(motion, all, 0.95f);
            }
            if (before != null && before.Area == area && before.Columns == columns) { float[] m = before.layers[(int)MapLayer.Motion]; for (int i = 0; i < n; i++) motion[i] = Math.Max(motion[i], m[i] * (Pictures > 1 ? 0.6f : 1f)); }
            for (int i = 0; i < 4; i++) sums[i] = Sums(layers[i]);
        }

        /// <summary>BGRX to 0..254; 255 stands for "not looked at", in the samples of the pixel -1.</summary>
        internal static byte[] Greys(int[] p)
        {
            var g = new byte[p.Length]; for (int i = 0; i < g.Length; i++) { int v = p[i]; g[i] = v == -1 ? Hidden : (byte)Math.Min(254, (((v >> 16) & 255) * 77 + ((v >> 8) & 255) * 150 + (v & 255) * 29) >> 8); } return g;
        }

        void Movement(byte[] old, byte[] now, float[] motion)
        {
            int w = Columns * Sub;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Columns; c++)
                {
                    int moved = 0; for (int y = r * Sub; y < (r + 1) * Sub; y++) for (int x = c * Sub; x < (c + 1) * Sub; x++) { int a = old[y * w + x], b = now[y * w + x]; if (a != Hidden && b != Hidden && Math.Abs(a - b) > Changed) moved++; }
                    float m = Math.Min(1f, moved * 2.5f / (Sub * Sub)); if (m > motion[r * Columns + c]) motion[r * Columns + c] = m;
                }
        }

        /// <summary>Frames around cells that lie together. gap: cells that far apart still belong together. full: the part of the frame that must have the value.</summary>
        List<Int32Rect> Regions(float[] layer, float least, int gap, double full)
        {
            int n = layer.Length; var done = new bool[n]; var found = new List<Int32Rect>(); var next = new Stack<int>();
            for (int i = 0; i < n; i++)
            {
                if (done[i] || layer[i] < least) continue; int left = Columns, right = -1, top = Rows, bottom = -1, count = 0; next.Push(i); done[i] = true;
                while (next.Count > 0)
                {
                    int at = next.Pop(), cx = at % Columns, cy = at / Columns; count++; left = Math.Min(left, cx); right = Math.Max(right, cx); top = Math.Min(top, cy); bottom = Math.Max(bottom, cy); int reach = gap + 1;
                    for (int y = Math.Max(0, cy - reach); y <= Math.Min(Rows - 1, cy + reach); y++)
                        for (int x = Math.Max(0, cx - reach); x <= Math.Min(Columns - 1, cx + reach); x++)
                        { if (gap == 0 && x != cx && y != cy) continue; int o = y * Columns + x; if (!done[o] && layer[o] >= least) { done[o] = true; next.Push(o); } }
                }
                var a = new Int32Rect(left, top, right - left + 1, bottom - top + 1); if (count >= full * a.Width * a.Height) found.Add(a);
            }
            return found;
        }
        static double Overlap(Int32Rect a, Int32Rect b) { return Math.Max(0, Math.Min(a.X + a.Width, b.X + b.Width) - Math.Max(a.X, b.X)) * (double)Math.Max(0, Math.Min(a.Y + a.Height, b.Y + b.Height) - Math.Max(a.Y, b.Y)); }
        static Int32Rect Union(Int32Rect a, Int32Rect b) { int x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y); return new Int32Rect(x, y, Math.Max(a.X + a.Width, b.X + b.Width) - x, Math.Max(a.Y + a.Height, b.Y + b.Height) - y); }
        void Fill(float[] layer, Int32Rect a, float v) { for (int y = a.Y; y < a.Y + a.Height; y++) for (int x = a.X; x < a.X + a.Width; x++) layer[y * Columns + x] = Math.Max(layer[y * Columns + x], v); }

        double[] Sums(float[] l)
        {
            int w = Columns + 1; var s = new double[w * (Rows + 1)]; for (int y = 1; y <= Rows; y++) { double line = 0; for (int x = 1; x <= Columns; x++) { line += l[(y - 1) * Columns + x - 1]; s[y * w + x] = s[(y - 1) * w + x] + line; } } return s;
        }
        // The sum above and left of a point between cells.
        double Until(double[] s, double x, double y)
        {
            int w = Columns + 1, ix = Math.Min(Columns - 1, (int)x), iy = Math.Min(Rows - 1, (int)y); double fx = x - ix, fy = y - iy;
            return (s[iy * w + ix] * (1 - fx) + s[iy * w + ix + 1] * fx) * (1 - fy) + (s[(iy + 1) * w + ix] * (1 - fx) + s[(iy + 1) * w + ix + 1] * fx) * fy;
        }

        /// <summary>How much of a rectangle (screen pixels) has this, 0 to 1. The same small effort for any size.</summary>
        public double Share(MapLayer layer, Rect r)
        {
            r.Intersect(Area); if (r.IsEmpty || r.Width <= 0 || r.Height <= 0) return 0; double kx = Columns / Area.Width, ky = Rows / Area.Height, l = (r.Left - Area.X) * kx, t = (r.Top - Area.Y) * ky, e = (r.Right - Area.X) * kx, b = (r.Bottom - Area.Y) * ky;
            double[] s = sums[(int)layer]; return Math.Max(0, Math.Min(1, (Until(s, e, b) - Until(s, l, b) - Until(s, e, t) + Until(s, l, t)) / Math.Max(1e-9, (e - l) * (b - t))));
        }
        public double At(MapLayer layer, int column, int row) { return layers[(int)layer][row * Columns + column]; }
    }

    /// <summary>Takes the pictures on a thread of its own: three when a command begins, two more every other second while it runs, one when somebody asks. Every method returns at once except Get, which waits as long as it is told.</summary>
    public sealed class ScreenSampler : IDisposable
    {
        const int GapMs = 100, AgainMs = 2000, Longest = 130000, Keep = 5000;
        static readonly Stopwatch time = Stopwatch.StartNew(); public static long Now { get { return time.ElapsedMilliseconds; } }

        readonly object gate = new object(); Thread thread; ScreenMap newest; UiMonitor screen; IntPtr window; bool running, quit; long since; int turn;
        internal Func<IntPtr, bool> Private = Safety.IsBlockedWindow; internal Func<List<IntPtr>> Windows = Native.TopWindows;
        /// <summary>Milliseconds the last picture took, waiting for the screen included, and the calculation after it. For tests.</summary>
        internal double CopyMs, WorkMs;

        /// <summary>A command begins. monitor: null for the screen the window is on.</summary>
        public void Begin(UiMonitor monitor, IntPtr target)
        {
            lock (gate) { if (quit) return; screen = monitor; window = target; running = true; since = Now; turn++; Ready(); Monitor.PulseAll(gate); }
        }
        /// <summary>The command is over. The map may be used for five more seconds.</summary>
        public void End() { lock (gate) { running = false; Monitor.PulseAll(gate); } }

        // Lock held.
        void Ready() { if (thread != null) return; thread = new Thread(Work) { IsBackground = true, Name = "Suzul map" }; thread.Start(); }

        /// <summary>A map of this screen as it is now, at most five seconds old; null: there is none (private window, locked screen, or not ready within waitMs).</summary>
        public ScreenMap Get(UiMonitor monitor, IntPtr target, int waitMs)
        {
            if (monitor == null || target != IntPtr.Zero && Private(target)) return null; long layout = LayoutOf(monitor.Bounds), end = Now + waitMs;
            lock (gate)
            {
                if (Fits(monitor, layout)) return newest; if (quit) return null;
                screen = monitor; window = target; turn++; Ready(); Monitor.PulseAll(gate);
                while (!Fits(monitor, layout)) { long left = end - Now; if (left <= 0 || quit) return null; Monitor.Wait(gate, (int)left); }
                return newest;
            }
        }
        bool Fits(UiMonitor m, long layout) { return newest != null && newest.Area == m.Bounds && newest.Layout == layout && Now - newest.TakenAt <= Keep; }

        void Work()
        {
            Picture p = null; var set = new List<byte[]>(); int mine = -1, left = 0; long next = 0, lastAt = 0, layout = 0; Rect area = Rect.Empty;
            try
            {
                while (true)
                {
                    UiMonitor m; IntPtr target;
                    lock (gate)
                    {
                        while (true)
                        {
                            if (quit) return; if (running && Now - since > Longest) running = false;
                            if (turn != mine) { mine = turn; left = running ? 3 : 1; next = 0; }
                            if (left == 0 && running) { left = 2; next = lastAt + AgainMs; }
                            if (left > 0 && Now >= next) break;
                            if (left == 0 && newest != null && Now - newest.TakenAt > Keep) newest = null;      // nothing of the screen stays
                            if (left == 0 && newest == null) { set.Clear(); if (p != null) { p.Dispose(); p = null; } }
                            Monitor.Wait(gate, left > 0 ? (int)Math.Max(1, next - Now) : newest != null ? Keep / 2 : Timeout.Infinite);
                        }
                        m = screen; target = window; left--;
                    }
                    ScreenMap map = null; long at = Now;
                    try
                    {
                        if (m == null) m = ScreenOf(target);
                        if (m != null && !(target != IntPtr.Zero && Private(target)))
                        {
                            if (p == null || p.Area != m.Bounds) { if (p != null) p.Dispose(); p = new Picture(m.Bounds); }
                            List<Int32Rect> hide; long l = Look(m.Bounds, p.Columns, p.Rows, true, out hide); double t0 = time.Elapsed.TotalMilliseconds; byte[] shot = p.Take(hide); double t1 = time.Elapsed.TotalMilliseconds;
                            if (shot != null)
                            {
                                at = Now; bool same = l == layout && area == m.Bounds; if (!same || at - lastAt > 3 * GapMs) set.Clear(); set.Add(shot); while (set.Count > 3) set.RemoveAt(0);
                                ScreenMap before; lock (gate) before = same && newest != null && newest.Layout == l && at - newest.TakenAt <= Keep ? newest : null;
                                map = new ScreenMap(m.Bounds, set, before) { TakenAt = at, Layout = l }; layout = l; area = m.Bounds; CopyMs = t1 - t0; WorkMs = time.Elapsed.TotalMilliseconds - t1;
                            }
                        }
                    }
                    catch (Exception e) { ErrorLog.Write("screen map", e); lock (gate) running = false; }       // the card then goes by the windows alone
                    lastAt = at; next = at + GapMs; lock (gate) { newest = map; if (map == null) left = 0; Monitor.PulseAll(gate); }
                }
            }
            finally { if (p != null) p.Dispose(); }
        }

        static UiMonitor ScreenOf(IntPtr h)
        {
            List<UiMonitor> all = UiNative.Monitors(); if (all.Count == 0) return null; Native.RECT r = Native.Bounds(h != IntPtr.Zero ? h : Native.GetForegroundWindow()); return UiMonitor.At(all, new Point((r.Left + r.Right) / 2.0, (r.Top + r.Bottom) / 2.0));
        }

        internal long LayoutOf(Rect area) { List<Int32Rect> none; return Look(area, 1, 1, false, out none); }

        /// <summary>Which windows lie where on this screen, as one number; and the cells in which a private window can be seen.</summary>
        long Look(Rect area, int columns, int rows, bool ask, out List<Int32Rect> hide)
        {
            hide = new List<Int32Rect>(); long key = 17; uint own = (uint)Process.GetCurrentProcess().Id; double kx = columns / area.Width, ky = rows / area.Height; var covered = ask ? new bool[columns * rows] : null; int open = columns * rows;
            foreach (IntPtr h in Windows())                                                            // front to back
            {
                if (!Native.IsWindowVisible(h) || Native.IsIconic(h) || Native.ProcessId(h) == own) continue; Native.RECT b = Native.Bounds(h); var r = new Rect(b.Left, b.Top, Math.Max(0, b.Width), Math.Max(0, b.Height)); r.Intersect(area); if (r.IsEmpty || r.Width < 8 || r.Height < 8) continue;
                long ex = Native.ExStyle(h); if ((ex & 0x20) != 0 || !Native.Shown(h)) continue;       // lets the mouse through: a drawing over everything
                if (r.Width >= 200 && r.Height >= 150) unchecked { key = (((key * 31 + h.ToInt64()) * 31 + b.Left) * 31 + b.Top) * 31 + b.Right * 7919L + b.Bottom; }
                if (!ask || open == 0) continue; bool secret = Private(h), solid = (ex & 0x80000) == 0;
                int l = (int)Math.Floor((r.Left - area.X) * kx), t = (int)Math.Floor((r.Top - area.Y) * ky), e = Math.Min(columns, (int)Math.Ceiling((r.Right - area.X) * kx)), d = Math.Min(rows, (int)Math.Ceiling((r.Bottom - area.Y) * ky));
                for (int y = t; y < d; y++)
                {
                    int from = -1;
                    for (int x = l; x <= e; x++)
                    {
                        bool free = x < e && !covered[y * columns + x]; if (free && from < 0) from = x; if (!free && from >= 0) { if (secret) hide.Add(new Int32Rect(from, y, x - from, 1)); from = -1; }
                        if (!free) continue; bool whole = x / kx >= r.Left - area.X - 0.5 && (x + 1) / kx <= r.Right - area.X + 0.5 && y / ky >= r.Top - area.Y - 0.5 && (y + 1) / ky <= r.Bottom - area.Y + 0.5; if (solid && whole || secret) { covered[y * columns + x] = true; open--; }
                    }
                }
            }
            return key;
        }

        /// <summary>Copies the screen so small that no text can be read. Windows that are kept out of pictures are not in it.</summary>
        sealed class Picture : IDisposable
        {
            [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
            [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
            [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
            [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
            [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
            [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
            [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);
            [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int fw, int fh, uint rop);
            [DllImport("gdi32.dll")] static extern int ExcludeClipRect(IntPtr dc, int l, int t, int r, int b);
            [DllImport("gdi32.dll")] static extern int SelectClipRgn(IntPtr dc, IntPtr region);
            [DllImport("gdi32.dll")] static extern bool GdiFlush();
            [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int Size, Width, Height; public short Planes, Bits; public int Compression, ImageSize, X, Y, Used, Important, Color; }
            [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO info, uint usage, out IntPtr bits, IntPtr section, uint offset);

            public readonly Rect Area; public readonly int Columns, Rows; readonly int w, h; readonly int[] px; IntPtr dc, bitmap, old, bits;
            public Picture(Rect area)
            {
                Area = area; ScreenMap.Cells(area, out Columns, out Rows); w = Columns * ScreenMap.Sub; h = Rows * ScreenMap.Sub; px = new int[w * h]; dc = CreateCompatibleDC(IntPtr.Zero); if (dc == IntPtr.Zero) return;
                var i = new BITMAPINFO { Width = w, Height = -h, Planes = 1, Bits = 32 }; i.Size = 40; bitmap = CreateDIBSection(dc, ref i, 0, out bits, IntPtr.Zero, 0); if (bitmap != IntPtr.Zero) { old = SelectObject(dc, bitmap); SetStretchBltMode(dc, 3); }     // 3: one screen pixel per sample, so a still screen gives the same picture twice
            }
            /// <summary>Null when the screen cannot be copied, for example while it is locked. Cells to hide are not even copied.</summary>
            public byte[] Take(List<Int32Rect> hide)
            {
                if (bitmap == IntPtr.Zero) return null; const int s = ScreenMap.Sub; IntPtr all = GetDC(IntPtr.Zero); if (all == IntPtr.Zero) return null;
                try
                {
                    foreach (Int32Rect r in hide) ExcludeClipRect(dc, r.X * s, r.Y * s, (r.X + r.Width) * s, (r.Y + r.Height) * s);
                    if (!StretchBlt(dc, 0, 0, w, h, all, (int)Area.X, (int)Area.Y, (int)Area.Width, (int)Area.Height, 0x00CC0020)) return null; GdiFlush(); Marshal.Copy(bits, px, 0, px.Length);
                }
                finally { SelectClipRgn(dc, IntPtr.Zero); ReleaseDC(IntPtr.Zero, all); }
                for (int i = 0; i < px.Length; i++) px[i] &= 0xFFFFFF;
                foreach (Int32Rect r in hide) for (int y = r.Y * s; y < (r.Y + r.Height) * s; y++) for (int x = r.X * s; x < (r.X + r.Width) * s; x++) px[y * w + x] = -1;
                byte[] grey = ScreenMap.Greys(px); Array.Clear(px, 0, px.Length); return grey;
            }
            public void Dispose() { if (bitmap != IntPtr.Zero) { Marshal.Copy(new byte[w * h * 4], 0, bits, w * h * 4); SelectObject(dc, old); DeleteObject(bitmap); bitmap = IntPtr.Zero; } if (dc != IntPtr.Zero) { DeleteDC(dc); dc = IntPtr.Zero; } }
        }

        public void Dispose() { Thread t; lock (gate) { quit = true; running = false; newest = null; t = thread; Monitor.PulseAll(gate); } if (t != null && t != Thread.CurrentThread) t.Join(1000); }
    }
}
