// The clipboard of a Mac, and what is selected in the program in front. macOS does not tell when something was copied, so a counter is looked at twice a second.
using System;
using System.Threading;

namespace Suzul
{
    static class ClipboardWork
    {
        internal const string Busy = "another program is using the clipboard"; internal static Action BeforeWork; static int working;
        internal static bool Working { get { return Volatile.Read(ref working) > 0; } }
        internal static void Begin() { Interlocked.Increment(ref working); }
        internal static void End() { Interlocked.Decrement(ref working); }
        public static bool Set(string text) { return Mac.ClipSet(text, false); }
        public static string Peek(out string problem)
        {
            problem = null; if (Mac.ClipSecret()) { problem = "the program that filled the clipboard marked it as secret (a password manager does that)"; return null; } string s = Mac.ClipText();
            if (string.IsNullOrEmpty(s)) { problem = "there is no text on the clipboard"; return null; } if (ModelServices.IsKey(s)) { problem = "it is a secret key; nobody reads it"; return null; } return s;
        }
        /// <summary>Lets the program copy its selection, reads it and puts back what was there.</summary>
        public static SelectedText Copy(Action press, int waitMs)
        {
            int kept = Mac.sz_clip_keep(); if (kept == 0) return new SelectedText(Picked.Unknown) { Problem = "what is on the clipboard cannot be kept" }; Begin();
            try
            {
                int before = Mac.sz_clip_count(); press(); long from = Environment.TickCount64; while (Mac.sz_clip_count() == before) { if (Environment.TickCount64 - from > waitMs) { Mac.ClipBack(kept, false); kept = 0; return new SelectedText(Picked.None); } Thread.Sleep(5); } Thread.Sleep(20); return SelectedText.Of(Mac.ClipText() ?? "");
            }
            finally { if (kept != 0) Mac.ClipBack(kept, true); End(); }
        }
    }

    public sealed partial class CopyHistory
    {
        sealed class Listener : IDisposable
        {
            readonly CopyHistory owner; readonly Timer timer; int seen = Mac.sz_clip_count(); int busy;
            public Listener(CopyHistory owner) { this.owner = owner; timer = new Timer(delegate { if (Interlocked.Exchange(ref busy, 1) == 1) return; try { Look(); } catch (Exception e) { ErrorLog.Write("copies", e); } finally { Volatile.Write(ref busy, 0); } }, null, 500, 500); }
            void Look()
            {
                int now = Mac.sz_clip_count(); if (now == seen || ClipboardWork.Working) return; seen = now; IntPtr front = owner.Front(); string why; string s = front != IntPtr.Zero && owner.Private(front) ? null : ClipboardWork.Peek(out why); if (s != null) owner.Add(s); owner.SeenNumber = (uint)now; Interlocked.Increment(ref owner.Seen);
            }
            readonly ManualResetEvent over = new ManualResetEvent(false); public void Run() { over.WaitOne(); }
            public void Quit() { timer.Dispose(); over.Set(); }
            public void Dispose() { timer.Dispose(); }
        }
    }

    static partial class PrivateWindow { public static bool? Announced(IntPtr h) { return Is(h); } }

    public static partial class Selection
    {
        public static SelectedText Read(IntPtr window, int ms, Func<bool> cancelled)
        {
            if (window == IntPtr.Zero || !Native.IsWindow(window)) return new SelectedText(Picked.Unknown); if (Safety.IsBlockedWindow(window)) return new SelectedText(Picked.Private); int r = 0; string text = null; bool locked = false;
            try { Patient.Run(delegate { r = Mac.Selected((int)Native.ProcessId(window), out text, out locked); }, ms, cancelled); } catch (InvalidOperationException e) { return new SelectedText(Picked.Unknown) { Problem = e.Message }; } catch (TimeoutException e) { return new SelectedText(Picked.Unknown) { Problem = e.Message }; }
            if (r == 3) return new SelectedText(Picked.Private); if (r == 1) return new SelectedText(Picked.None); if (r != 2) return new SelectedText(Picked.Unknown); SelectedText t = SelectedText.Of(text); t.Fixed = locked; return t;
        }
    }
}
