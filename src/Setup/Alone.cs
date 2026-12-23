// Only for the setup program itself: the few things it needs from the rest of Süzül, in small. build.ps1 leaves this file out; the tests use the real ones.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace Suzul
{
    /// <summary>The language of the setup, and nothing that is ever saved.</summary>
    public sealed class Settings
    {
        public string Language = Tongue.Usual, Hat = "auto"; static readonly Settings current = new Settings(); public static Settings Current { get { return current; } }
        public static string L(string tr, string en) { string l = Current.Language; return l == "tr" ? tr : l == "en" ? en : Tongue.Of(l, en); }
        public static CultureInfo Culture { get { return Tongue.Culture(Current.Language); } }
    }
    static class ErrorLog { public static void Write(string where, Exception e) { Trace.WriteLine(where + ": " + e); } }
    static class Native { public static long IdleMs() { return 0; } }

    static class Begin
    {
        [DllImport("kernel32.dll")] static extern bool SetDefaultDllDirectories(uint flags);
        /// <summary>The setup lies among downloads, and Windows looks for libraries beside a program first. A library that somebody left there must not run with it: from here on only those of Windows count.</summary>
        internal static void OnlyWindows() { SetDefaultDllDirectories(0x800); }
        [STAThread] static int Main(string[] args) { OnlyWindows(); return Setup.Run(args); }
    }
}
