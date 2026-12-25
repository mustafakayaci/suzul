// What the watcher sees of a Windows PC: who uses a file, what runs, and progress bars.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace Suzul
{
    internal partial class Sights
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct USER { public int Pid; public long Start; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Program; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Service; public int Type; public uint Status, Session; [MarshalAs(UnmanagedType.Bool)] public bool Restartable; }
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmStartSession(out uint session, int flags, StringBuilder key);
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmRegisterResources(uint session, uint files, string[] names, uint programs, IntPtr a, uint services, IntPtr b);
        [DllImport("rstrtmgr.dll")] static extern int RmGetList(uint session, out uint needed, ref uint count, [In, Out] USER[] users, ref uint reasons);
        [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint session);
        /// <summary>The processes that have this file open, from Windows' own Restart Manager. Opening the file to find out could disturb the program that writes it. null: not known.</summary>
        public virtual List<int> UsersOf(string path)
        {
            uint s; if (RmStartSession(out s, 0, new StringBuilder(64)) != 0) return null;
            try { if (RmRegisterResources(s, 1, new[] { path }, 0, IntPtr.Zero, 0, IntPtr.Zero) != 0) return null; uint needed, count = 16, why = 0; var u = new USER[16]; if (RmGetList(s, out needed, ref count, u, ref why) != 0) return null; var l = new List<int>(); for (int i = 0; i < count; i++) l.Add(u[i].Pid); return l; }
            finally { RmEndSession(s); }
        }


        // ---- programs ------------------------------------------------------------------------------------------------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ENTRY { public uint Size, Usage; public int Pid; public IntPtr Heap; public uint Module, Threads; public int Parent, Priority; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr s, ref ENTRY e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr s, ref ENTRY e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr p, out long born, out long died, out long kernel, out long user);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr p, out uint code);
        public virtual List<Proc> Programs()
        {
            var l = new List<Proc>(); IntPtr s = CreateToolhelp32Snapshot(2, 0); if (s == new IntPtr(-1)) return l;
            try { var e = new ENTRY(); e.Size = (uint)Marshal.SizeOf(typeof(ENTRY)); if (Process32First(s, ref e)) do { string n = e.File.ToLowerInvariant(); l.Add(new Proc { Id = e.Pid, Parent = e.Parent, Name = n.EndsWith(".exe", StringComparison.Ordinal) ? n.Substring(0, n.Length - 4) : n }); } while (Process32Next(s, ref e)); } finally { CloseHandle(s); } return l;
        }
        readonly Dictionary<int, IntPtr> held = new Dictionary<int, IntPtr>();       // an open handle keeps the exit code of a program that has ended
        IntPtr Handle(int pid) { IntPtr h; if (held.TryGetValue(pid, out h)) return h; h = OpenProcess(0x1000, false, pid); if (h != IntPtr.Zero) held[pid] = h; return h; }
        /// <summary>Processor seconds since it started; -1 when it has ended or does not tell.</summary>
        public virtual double Processor(int pid) { IntPtr h = Handle(pid); long a, died, k, u; return h == IntPtr.Zero || !GetProcessTimes(h, out a, out died, out k, out u) || died != 0 ? -1 : (k + u) / 10000000.0; }
        /// <summary>True: it has ended. code: null when Windows does not tell.</summary>
        public virtual bool Ended(int pid, out int? code) { code = null; IntPtr h = Handle(pid); uint c; if (h == IntPtr.Zero) return true; if (!GetExitCodeProcess(h, out c)) return false; if (c == 259) return false; code = unchecked((int)c); return true; }
        public virtual void Forget() { foreach (IntPtr h in held.Values) CloseHandle(h); held.Clear(); }
        public void Dispose() { Forget(); }

        // ---- windows -------------------------------------------------------------------------------------------------
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern bool GetThreadTimes(IntPtr t, out long a, out long b, out long kernel, out long user);
        /// <summary>Processor time of this thread in milliseconds.</summary>
        internal static double ThreadMs() { long a, b, k, u; return GetThreadTimes(GetCurrentThread(), out a, out b, out k, out u) ? (k + u) / 10000.0 : 0; }

        /// <summary>The window the user is in. Set by the program.</summary>
        internal Func<IntPtr> Target = delegate { return IntPtr.Zero; };
        internal Func<string, List<IntPtr>> WindowsOf = delegate { return new List<IntPtr>(); };
        public virtual IntPtr Front() { return Target(); }
        public virtual IntPtr Named(string program) { foreach (IntPtr h in WindowsOf(program)) return h; return IntPtr.Zero; }
        public virtual bool Open(IntPtr h) { return Native.IsWindow(h) && Native.IsWindowVisible(h); }
        public virtual string Title(IntPtr h) { return Native.Title(h); }
        public virtual string ProgramOf(IntPtr h) { return Native.ProcessName(h); }
        public virtual int PidOf(IntPtr h) { return (int)Native.ProcessId(Native.ProgramWindow(h)); }
        public virtual bool Private(IntPtr h) { return Safety.IsBlockedWindow(h); }
        /// <summary>The windows of Explorer that show how far copying is.</summary>
        public virtual List<IntPtr> Copying() { return Native.TopWindows().FindAll(delegate(IntPtr h) { return Native.IsWindowVisible(h) && Native.ClassName(h) == "OperationStatusWindow"; }); }
        /// <summary>A dialog that blocks the main window of one of these programs: the progress window of an export, or a question. Zero: none.</summary>
        public virtual IntPtr Dialog(ICollection<int> pids)
        {
            foreach (IntPtr h in Native.TopWindows()) { if (!Native.IsWindowVisible(h) || Native.IsWindowEnabled(h) || !pids.Contains((int)Native.ProcessId(h))) continue; IntPtr p = Native.GetLastActivePopup(h); if (p != IntPtr.Zero && p != h && Native.IsWindowVisible(p)) return p; } return IntPtr.Zero;
        }

        AutomationElement bar; IntPtr barIn;
        /// <summary>0 to 100 from a progress bar in the window, -1 when it only moves, null when there is none.</summary>
        public virtual double? Progress(IntPtr h)
        {
            double? r = null; try
            {
                Patient.Run(delegate
                {
                    double t = ThreadMs(); try
                    {
                        AutomationElement e = barIn == h ? bar : null; for (int i = 0; i < 2; i++)
                        {
                            if (e == null) e = AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ProgressBar), new PropertyCondition(AutomationElement.IsOffscreenProperty, false))); if (e == null) break;
                            try { object p; if (e.Current.IsOffscreen) { e = null; continue; } if (e.TryGetCurrentPattern(RangeValuePattern.Pattern, out p)) { var v = ((RangeValuePattern)p).Current; double span = v.Maximum - v.Minimum; r = span > 0 ? (v.Value - v.Minimum) * 100 / span : -1; } else r = -1; break; } catch (ElementNotAvailableException) { e = null; }
                        }
                        bar = e; barIn = h;
                    }
                    finally { Spent += ThreadMs() - t; }
                }, 4000, null);
            }
            catch (InvalidOperationException) { bar = null; } catch (TimeoutException) { }          // a window that closes meanwhile
            return r;
        }

        long pixelsAt = -60000;
        /// <summary>Is this text in the window? null: it could not be told this time.</summary>
        public virtual bool? Shows(IntPtr h, string norm)
        {
            if (TextTools.Norm(Native.Title(h)).Contains(norm)) return true; bool? r = null; try
            {
                Patient.Run(delegate
                {
                    double t = ThreadMs(); try
                    {
                        var c = new CacheRequest { AutomationElementMode = AutomationElementMode.None, TreeFilter = Automation.ControlViewCondition }; c.Add(AutomationElement.NameProperty); c.Add(AutomationElement.IsPasswordProperty); int named = 0; bool found = false;
                        using (c.Activate()) foreach (AutomationElement e in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.IsOffscreenProperty, false))) { string n = e.Cached.Name; if (string.IsNullOrEmpty(n) || e.Cached.IsPassword) continue; named++; if (TextTools.Norm(n).Contains(norm)) { found = true; break; } }
                        if (found) r = true; else if (named >= 8) r = false;
                        else if (Settings.Current.ReadPixels && unchecked(Environment.TickCount - pixelsAt) > 14000) { pixelsAt = Environment.TickCount; r = InPixels(h, norm); }       // a window that shows nothing else
                    }
                    finally { Spent += ThreadMs() - t; }
                }, 6000, null);
            }
            catch (InvalidOperationException) { } catch (TimeoutException) { }
            return r;
        }
        static bool? InPixels(IntPtr h, string norm)
        {
            if (Native.IsIconic(h)) return null; Native.RECT b = Native.Bounds(h); if (b.Width < 20 || b.Height < 20) return null;
            using (var p = new Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) { using (Graphics g = Graphics.FromImage(p)) { IntPtr dc = g.GetHdc(); try { if (!Native.PrintWindow(h, dc, 2)) return null; } finally { g.ReleaseHdc(dc); } } List<OcrLine> l = PixelReader.Read(p, 0, 0, null); if (l == null) return null; foreach (OcrLine x in l) if (TextTools.Norm(x.Text).Contains(norm)) return true; return false; }
        }
    }
}
