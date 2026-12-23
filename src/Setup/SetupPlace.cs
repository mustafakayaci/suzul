// Where the setup puts things. The work itself (SetupWork.cs) only knows this interface, so the tests run it in a folder and a registry key of their own.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Suzul
{
    public interface ISetupPlace
    {
        /// <summary>The usual folder of the program.</summary>
        string Folder { get; }
        string StartMenu { get; }
        string Desktop { get; }
        /// <summary>Settings and lessons of the user.</summary>
        string Home { get; }
        string Temp { get; }
        /// <summary>A key below the root of this place. null: it is not there and was not asked for writing.</summary>
        RegistryKey Open(string key, bool write);
        void DeleteKey(string key);
        long Free(string folder);
        /// <summary>Is the Süzül of this folder open?</summary>
        bool Running(string folder);
        /// <summary>Asks it to close, as if the user had chosen Quit, and waits. False: it is still there. It is never forced.</summary>
        bool Close(string folder, int milliseconds);
        void Shortcut(string file, string exe, string text);
        void Start(string exe);
        /// <summary>Called before every step that changes something; the tests let it fail there.</summary>
        void Before(string step);
    }

    /// <summary>This user on this PC. Nothing here needs administrator rights.</summary>
    public sealed class WindowsPlace : ISetupPlace
    {
        public string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Suzul"); } }
        public string StartMenu { get { return Environment.GetFolderPath(Environment.SpecialFolder.Programs); } }
        public string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
        /// <summary>The same rule as Settings.Home, but the folder is not made here.</summary>
        public string Home { get { string h = Environment.GetEnvironmentVariable("SUZUL_HOME"); return string.IsNullOrEmpty(h) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".suzul") : h; } }
        public string Temp { get { return Path.GetTempPath(); } }
        public RegistryKey Open(string key, bool write) { return write ? Registry.CurrentUser.CreateSubKey(key) : Registry.CurrentUser.OpenSubKey(key); }
        public void DeleteKey(string key) { Registry.CurrentUser.DeleteSubKeyTree(key, false); }
        public void Before(string step) { }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool GetDiskFreeSpaceExW(string folder, out ulong free, out ulong size, out ulong all);
        public long Free(string folder)
        {
            string d = folder; while (!string.IsNullOrEmpty(d) && !Directory.Exists(d)) d = Path.GetDirectoryName(d); ulong free, size, all;
            if (string.IsNullOrEmpty(d) || !GetDiskFreeSpaceExW(d.EndsWith("\\") ? d : d + "\\", out free, out size, out all)) return -1; return (long)Math.Min(free, long.MaxValue);
        }

        // ---- the Süzül that is open ----------------------------------------------------------------------------------------

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, int id);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint flags, StringBuilder name, ref uint size);
        static string PathOf(int id) { IntPtr h = OpenProcess(0x1000, false, id); if (h == IntPtr.Zero) return ""; try { uint n = 1024; var b = new StringBuilder((int)n); return QueryFullProcessImageNameW(h, 0, b, ref n) ? b.ToString() : ""; } finally { CloseHandle(h); } }

        public bool Running(string folder)
        {
            string exe = Path.Combine(folder, SetupWork.Program); bool here = false;
            foreach (Process p in Process.GetProcessesByName("Suzul")) using (p) if (string.Equals(PathOf(p.Id), exe, StringComparison.OrdinalIgnoreCase)) here = true;
            return here;
        }
        /// <summary>Süzül listens for this from 1.2.0 on; see Program.cs.</summary>
        public const string QuitEvent = @"Local\Suzul.Quit"; internal string Quit = QuitEvent;      // the tests use a name of their own: the Süzül of the user must never hear them
        public bool Close(string folder, int milliseconds)
        {
            if (!Running(folder)) return true; EventWaitHandle quit = null; var clock = Stopwatch.StartNew();
            try { EventWaitHandle.TryOpenExisting(Quit, System.Security.AccessControl.EventWaitHandleRights.Modify, out quit); } catch (UnauthorizedAccessException e) { Trace.WriteLine(e); }      // it was started as administrator and does not listen to us
            if (quit != null) using (quit) quit.Set(); else AskWindows(Path.Combine(folder, SetupWork.Program));
            while (Running(folder)) { if (clock.ElapsedMilliseconds > milliseconds) return false; Thread.Sleep(100); }
            return true;
        }

        // Older versions do not know the event. The Restart Manager of Windows tells them what a sign-out would tell them, and they close in their own order.
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmStartSession(out uint session, int flags, StringBuilder key);
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmRegisterResources(uint session, uint files, string[] names, uint programs, IntPtr p, uint services, IntPtr s);
        [DllImport("rstrtmgr.dll")] static extern int RmShutdown(uint session, uint flags, IntPtr progress);
        [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint session);
        internal static void AskWindows(string exe)
        {
            uint s; if (RmStartSession(out s, 0, new StringBuilder(64)) != 0) return;
            try { if (RmRegisterResources(s, 1, new[] { exe }, 0, IntPtr.Zero, 0, IntPtr.Zero) == 0) RmShutdown(s, 0, IntPtr.Zero); } finally { RmEndSession(s); }      // 0: ask, never force
        }

        public void Start(string exe) { using (Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe) })) { } }

        // ---- shortcuts -----------------------------------------------------------------------------------------------------

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, IntPtr data, uint flags); void GetIDList(out IntPtr list); void SetIDList(IntPtr list);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder folder, int size); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder text, int size); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string text);
            void GetHotkey(out short key); void SetHotkey(short key); void GetShowCmd(out int show); void SetShowCmd(int show);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int size, out int index); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string file, uint reserved); void Resolve(IntPtr window, uint flags); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
        }
        /// <summary>Through the interface of Windows and not through a script host: that one loses the ü in the name on some code pages.</summary>
        internal static void WriteLink(string file, string exe, string text)
        {
            object o = new ShellLink();
            try { var l = (IShellLinkW)o; l.SetPath(exe); l.SetWorkingDirectory(Path.GetDirectoryName(exe)); l.SetDescription(text); l.SetIconLocation(exe, 0); ((IPersistFile)o).Save(file, true); } finally { Marshal.FinalReleaseComObject(o); }
        }
        internal static string ReadLink(string file)
        {
            object o = new ShellLink(); try { ((IPersistFile)o).Load(file, 0); var b = new StringBuilder(1024); ((IShellLinkW)o).GetPath(b, b.Capacity, IntPtr.Zero, 4); return b.ToString(); } finally { Marshal.FinalReleaseComObject(o); }
        }
        public void Shortcut(string file, string exe, string text) { WriteLink(file, exe, text); }
    }
}
