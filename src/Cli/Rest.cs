// "suzul-cli rest": waits for the user's next command without costing anything. Claude starts it in the background and ends its turn;
// when it ends, Claude Code wakes the one who started it. It outlives a restart of Süzül, but never the Claude that started it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Suzul.Cli
{
    static class Rest
    {
        /// <summary>A Süzül that closed may only be updated or started anew; so long it is looked for.</summary>
        public const int DefaultAway = 600;
        const int StepMs = 1000;
        public const string Gone = "CLOSED: Süzül has been closed for some time. Stop.";

        /// <summary>The text to print; null when nobody is left to read it.</summary>
        public static string Until(int awaySeconds)
        {
            var hangup = new Hangup(); Family.WhenGone(hangup.Now);
            // Counted in steps, not by a clock: a PC that slept for a night has not looked for Süzül all that time.
            for (int left = awaySeconds; ;)
            {
                if (hangup.Done) return null;
                Door d = Link.Current();
                if (d != null)
                {
                    var clock = Stopwatch.StartNew();
                    try
                    {
                        Reply r = Link.Post(d, "/rest", "", Link.Endless, hangup); string t = r.Text.TrimEnd();
                        if (r.Code == 200 && !t.StartsWith("CLOSED", StringComparison.Ordinal)) return t;
                        if (r.Code == 404) return "CLOSED: this Süzül is older and cannot let you rest. Stop.";
                    }
                    catch (OperationCanceledException) { return null; }
                    catch (BridgeException) { }                        // it went away; it is looked for again below
                    if (clock.ElapsedMilliseconds > 5000) left = awaySeconds;
                }
                if (left-- <= 0) return Gone;
                Thread.Sleep(StepMs);
            }
        }
    }

    /// <summary>Finds the Claude that started this program. When Claude is ended by force, a program it left in the background stays alive on Windows,
    /// and Süzül would go on showing a connection that nobody answers.</summary>
    static class Family
    {
#if MAC
        [DllImport("libc")] static extern int getppid();
        [DllImport("libc")] static extern int kill(int pid, int signal);

        /// <summary>Calls back once when the shell that runs us or the Claude above it has ended: every two seconds one tiny question to the system.</summary>
        public static void WhenGone(Action then)
        {
            int parent = getppid(); var watch = new List<int>(); if (parent > 1) watch.Add(parent); int claude = Above(parent); if (claude > 1 && claude != parent) watch.Add(claude); if (watch.Count == 0) return;
            new Thread(delegate() { while (getppid() == parent && watch.TrueForAll(delegate(int p) { return kill(p, 0) == 0; })) Thread.Sleep(2000); then(); }) { IsBackground = true, Name = "family", Priority = ThreadPriority.BelowNormal }.Start();
        }
        /// <summary>The nearest Claude (or the Node that runs it) further up; 0: none.</summary>
        static int Above(int pid)
        {
            var parents = new Dictionary<int, int>(); var names = new Dictionary<int, string>();
            try
            {
                using (Process p = Process.Start(new ProcessStartInfo("/bin/ps") { ArgumentList = { "-axo", "pid=,ppid=,comm=" }, UseShellExecute = false, RedirectStandardOutput = true }))
                    foreach (string line in p.StandardOutput.ReadToEnd().Split('\n')) { string[] w = line.Trim().Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries); int a, b; if (w.Length == 3 && int.TryParse(w[0], out a) && int.TryParse(w[1], out b)) { parents[a] = b; names[a] = System.IO.Path.GetFileName(w[2].Trim()); } }
            }
            catch (System.ComponentModel.Win32Exception) { return 0; }
            for (int depth = 0; depth < 12 && pid > 1; depth++) { string n; if (names.TryGetValue(pid, out n) && (n.Equals("claude", StringComparison.OrdinalIgnoreCase) || n == "node" || n == "bun")) return pid; if (!parents.TryGetValue(pid, out pid)) break; } return 0;
        }
#else
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Entry { public int Size, Usage, Id; public IntPtr Heap; public int Module, Threads, Parent, Priority, Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(int what, int id);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref Entry e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref Entry e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(int access, bool inherit, int id);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr h, out long created, out long ended, out long kernel, out long user);
        const int Synchronize = 0x100000, QueryLimited = 0x1000, Processes = 2;

        sealed class Exit : WaitHandle { public Exit(IntPtr h) { SafeWaitHandle = new SafeWaitHandle(h, true); } }

        /// <summary>Calls back once when the shell that runs us or the Claude above it has ended. Costs nothing meanwhile.</summary>
        public static void WhenGone(Action then)
        {
            var watch = new List<WaitHandle>(); foreach (IntPtr h in Above()) watch.Add(new Exit(h)); if (watch.Count == 0) return;
            new Thread(delegate() { WaitHandle.WaitAny(watch.ToArray()); then(); }) { IsBackground = true, Name = "family", Priority = ThreadPriority.BelowNormal }.Start();
        }

        /// <summary>Our parent, and the nearest Claude (or the Node that runs it) further up.</summary>
        static List<IntPtr> Above()
        {
            var found = new List<IntPtr>(); var all = new Dictionary<int, Entry>(); IntPtr list = CreateToolhelp32Snapshot(Processes, 0); if (list == new IntPtr(-1)) return found;
            try { var e = new Entry { Size = Marshal.SizeOf(typeof(Entry)) }; for (bool more = Process32FirstW(list, ref e); more; more = Process32NextW(list, ref e)) all[e.Id] = e; } finally { CloseHandle(list); }
            int me; using (Process p = Process.GetCurrentProcess()) me = p.Id; long born = long.MaxValue; Entry now;
            for (int depth = 0; depth < 12 && all.TryGetValue(me, out now); depth++)
            {
                int up = now.Parent; Entry above; if (up == 0 || !all.TryGetValue(up, out above)) break;
                IntPtr h = OpenProcess(Synchronize | QueryLimited, false, up); if (h == IntPtr.Zero) break;
                long created, x; if (!GetProcessTimes(h, out created, out x, out x, out x) || created > born) { CloseHandle(h); break; }      // the real parent has ended and its number belongs to another program now
                bool claude = IsClaude(above.File); if (depth == 0 || claude) found.Add(h); else CloseHandle(h);
                if (claude) break; born = created; me = up;
            }
            return found;
        }
        static bool IsClaude(string file) { return file.Equals("claude.exe", StringComparison.OrdinalIgnoreCase) || file.Equals("node.exe", StringComparison.OrdinalIgnoreCase) || file.Equals("bun.exe", StringComparison.OrdinalIgnoreCase); }
#endif
    }
}
