// What Windows knows at once about the place where an answer will stand.
using System;
using System.Runtime.InteropServices;
using System.Windows;

namespace Suzul
{
    public sealed partial class PlaceScene
    {
        [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO { public int Size, Flags; public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret; public Native.RECT CaretRect; }
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO info);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Native.POINT p);

        /// <summary>Gathers the scene from what Windows answers at once and from what is known already; asks no other program. Any thread.</summary>
        public static PlaceScene Read(PlaceInput i)
        {
            UiMonitor m = i.Monitor; IntPtr target = i.Window; if (m == null) return null;
            var s = new PlaceScene { Monitor = m.Bounds, Work = m.Work, Scale = m.Scale, Bar = On(m, i.Bar), About = On(m, i.About ?? Rect.Empty), Selection = On(m, i.Selection ?? Rect.Empty), Focus = On(m, i.Focus ?? Rect.Empty), Map = i.Map };
            UiNative.POINT p; if (UiNative.GetCursorPos(out p)) s.Pointer = new Point(p.X, p.Y);
            s.FullScreen = UiNative.Covers(target, m) || UiNative.Covers(UiNative.GetForegroundWindow(), m); if (target == IntPtr.Zero || !Native.IsWindow(target)) return s;
            Rect window = On(m, ToRect(Native.VisibleBounds(target)));
            if (!window.IsEmpty) s.Main = new Rect(window.X + window.Width * 0.2, window.Y + window.Height * 0.2, window.Width * 0.6, window.Height * 0.65);
            // The cursor, and the box it stands in: a classic one by its window, else the smallest known one around it.
            var g = new GUITHREADINFO(); g.Size = Marshal.SizeOf(typeof(GUITHREADINFO));
            if (GetGUIThreadInfo(Native.ThreadId(Native.ProgramWindow(target)), ref g))
            {
                if (g.Caret != IntPtr.Zero) { var c = new Native.POINT(g.CaretRect.Left, g.CaretRect.Top); if (ClientToScreen(g.Caret, ref c)) s.Caret = On(m, new Rect(c.X, c.Y, Math.Max(2, g.CaretRect.Width), Math.Max(8, g.CaretRect.Height))); }
                if (s.Focus.IsEmpty && g.Focus != IntPtr.Zero && Native.IsEditClass(Native.ClassName(g.Focus))) s.Focus = On(m, ToRect(Native.Bounds(g.Focus)));
            }
            if (i.Known != null) foreach (UiElement e in i.Known) if (e.Kind == "edit") { Rect r = On(m, e.Bounds); if (!r.IsEmpty) s.Boxes.Add(r); }
            if (s.Focus.IsEmpty && !s.Caret.IsEmpty) foreach (Rect r in s.Boxes) if (r.Contains(new Point(s.Caret.X, s.Caret.Y + s.Caret.Height / 2)) && (s.Focus.IsEmpty || r.Width * r.Height < s.Focus.Width * s.Focus.Height)) s.Focus = r;
            Rect f = s.Focus; s.Boxes.RemoveAll(delegate(Rect r) { return r == f; });
            // Dialogs, menus and lists that the program has open. A dialog that is worked on itself counts as well.
            uint pid = Native.ProcessId(target); double all = window.IsEmpty ? 0 : window.Width * window.Height, screen = m.Bounds.Width * m.Bounds.Height;
            foreach (IntPtr h in Native.TopWindows())
            {
                if (h == target || !Native.IsWindowVisible(h)) continue; bool owned = Native.BelongsTo(h, target); if (!owned && Native.ProcessId(h) != pid) continue; string name = Native.ClassName(h);
                if (!owned && name != "#32768" && name != "#32770" && name != "Xaml_WindowedPopupClass" || name == "tooltips_class32" || (Native.ExStyle(h) & 0x20) != 0 || !Native.Shown(h)) continue;
                Rect r = On(m, ToRect(Native.VisibleBounds(h))); if (r.IsEmpty || r.Width < 60 || r.Height < 24 || r.Width * r.Height > 0.7 * screen) continue; s.Dialogs.Add(r); if (s.Dialogs.Count >= 8) break;
            }
            if (all > 0 && all < 0.35 * screen && (Native.ClassName(target) == "#32770" || Native.GetAncestor(target, 3) != target)) s.Dialogs.Add(window);
            if (i.Places != null) s.Chosen = i.Places.Get(i.Program ?? Native.ProcessName(target));
            return s;
        }
    }
}
