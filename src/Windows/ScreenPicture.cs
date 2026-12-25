// The tiny copy of the screen that the map is made of.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;

namespace Suzul
{
    public sealed partial class ScreenSampler
    {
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
    }
}
