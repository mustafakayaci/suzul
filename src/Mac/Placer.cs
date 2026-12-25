// Placing windows on a Mac. "Always on top" does not exist here for the windows of other programs.
using System;
using System.Collections.Generic;
using System.Linq;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public sealed class PlacedWindow { public IntPtr Handle; public Rect Outer; public bool Minimized, Maximized, OnTop; }

    public class Placer
    {
        static List<ScreenArea> known = new List<ScreenArea>(); static long knownAt = -100000; static readonly object gate = new object();
        public virtual List<ScreenArea> Screens()
        {
            lock (gate) { if (Environment.TickCount64 - knownAt < 1000) return known.ToList(); known = Mac.Screens().Select(d => new ScreenArea { Bounds = Mac.Box(d["all"]), Work = Mac.Box(d["work"]) }).ToList(); knownAt = Environment.TickCount64; return known.ToList(); }
        }
        public virtual Rect Outer(IntPtr h) { return Native.Area(h); }
        public virtual Rect Seen(IntPtr h) { return Native.Area(h); }
        public virtual bool Sizable(IntPtr h) { return Native.Has(h, Native.Sizable); }
        public virtual bool OnTop(IntPtr h) { return false; }
        public virtual void Put(IntPtr h, Rect outer, bool size) { Mac.Place(h.ToInt64(), outer, size); Native.Stale(); }
        public virtual void SetOnTop(IntPtr h, bool on) { }
        public virtual PlacedWindow Save(IntPtr h) { return new PlacedWindow { Handle = h, Outer = Outer(h), Minimized = Native.IsIconic(h), Maximized = Native.IsZoomed(h) }; }
        public virtual void Restore(PlacedWindow s) { if (s.Minimized) { Mac.Show(s.Handle.ToInt64(), Native.SW_MINIMIZE); return; } if (Native.IsIconic(s.Handle) || Native.Has(s.Handle, Native.FullScreen)) Mac.Show(s.Handle.ToInt64(), Native.SW_RESTORE); Put(s.Handle, s.Outer, true); }
        public virtual void UndoDesktop() { Mac.sz_unhide_all(); Native.Stale(); }
        public virtual List<IntPtr> Minimized(Func<IntPtr, bool> usable) { Native.Stale(); return Native.TopWindows().FindAll(h => Native.IsIconic(h) && usable(h)); }
    }
}
