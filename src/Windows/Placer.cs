// The calls into Windows for placing windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Rect = System.Windows.Rect;

namespace Suzul
{
    /// <summary>How one window was.</summary>
    public sealed class PlacedWindow { public IntPtr Handle; public Rect Outer; public bool Minimized, Maximized, OnTop; internal Placer.WINDOWPLACEMENT Placement; }

    /// <summary>The calls into Windows for placing windows. Nothing here waits for the other program. The tests put a pretend one in its place.</summary>
    public class Placer
    {
        [StructLayout(LayoutKind.Sequential)] internal struct WINDOWPLACEMENT { public int length, flags, showCmd; public Native.POINT min, max; public Native.RECT normal; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public Native.RECT rcMonitor, rcWork; public uint dwFlags; }
        delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc p, IntPtr data);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPlacement(IntPtr h, ref WINDOWPLACEMENT p);
        const uint NOSIZE = 1, NOMOVE = 2, NOZORDER = 4, NOACTIVATE = 0x10, NOOWNERZORDER = 0x200, ASYNC = 0x4000;

        static Rect From(Native.RECT r) { return new Rect(r.Left, r.Top, Math.Max(0, r.Width), Math.Max(0, r.Height)); }
        public virtual List<ScreenArea> Screens()
        {
            var l = new List<ScreenArea>(); MonitorProc p = delegate(IntPtr m, IntPtr dc, IntPtr r, IntPtr d) { var i = new MONITORINFO(); i.cbSize = Marshal.SizeOf(typeof(MONITORINFO)); if (GetMonitorInfo(m, ref i)) l.Add(new ScreenArea { Bounds = From(i.rcMonitor), Work = From(i.rcWork) }); return true; }; EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, p, IntPtr.Zero); GC.KeepAlive(p); return l;
        }
        public virtual Rect Outer(IntPtr h) { return From(Native.Bounds(h)); }
        public virtual Rect Seen(IntPtr h) { return From(Native.VisibleBounds(h)); }
        public virtual bool Sizable(IntPtr h) { return (GetWindowLongPtr(h, -16).ToInt64() & 0x40000) != 0; }
        public virtual bool OnTop(IntPtr h) { return (Native.ExStyle(h) & 8) != 0; }
        public virtual void Put(IntPtr h, Rect outer, bool size) { SetWindowPos(h, IntPtr.Zero, (int)outer.X, (int)outer.Y, (int)outer.Width, (int)outer.Height, NOZORDER | NOACTIVATE | NOOWNERZORDER | ASYNC | (size ? 0 : NOSIZE)); }
        // Now and then Windows says yes to "on top" and leaves the window where it is, however often it is asked. Taken off first, it always works.
        public virtual void SetOnTop(IntPtr h, bool on) { uint how = NOMOVE | NOSIZE | NOACTIVATE | ASYNC; SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, how); if (on) SetWindowPos(h, new IntPtr(-1), 0, 0, 0, 0, how); }

        public virtual PlacedWindow Save(IntPtr h)
        {
            var p = new WINDOWPLACEMENT(); p.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)); GetWindowPlacement(h, ref p); return new PlacedWindow { Handle = h, Placement = p, Outer = Outer(h), Minimized = Native.IsIconic(h), Maximized = Native.IsZoomed(h), OnTop = OnTop(h) };
        }
        public virtual void Restore(PlacedWindow s)
        {
            var p = s.Placement; p.length = Marshal.SizeOf(typeof(WINDOWPLACEMENT)); p.flags |= 4; p.showCmd = s.Minimized ? 7 : s.Maximized ? 3 : 4;       // ASYNCWINDOWPLACEMENT; none of these takes the focus but the maximised one
            SetWindowPlacement(s.Handle, ref p); if (!s.Minimized && !s.Maximized) Put(s.Handle, s.Outer, true); if (OnTop(s.Handle) != s.OnTop) SetOnTop(s.Handle, s.OnTop);        // a snapped window was not where its placement says
        }
        /// <summary>Takes back Windows+M and Windows+D.</summary>
        public virtual void UndoDesktop()
        {
            var t = new Thread(delegate() { object shell = null; try { shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)); ((dynamic)shell).UndoMinimizeALL(); } catch (Exception e) { ErrorLog.Write("windows back", e); } finally { if (shell != null) Marshal.ReleaseComObject(shell); } });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Name = "Suzul desktop"; t.Start(); t.Join(3000);
        }
        public virtual List<IntPtr> Minimized(Func<IntPtr, bool> usable) { return Native.TopWindows().FindAll(delegate(IntPtr h) { return Native.IsIconic(h) && usable(h); }); }
    }
}
