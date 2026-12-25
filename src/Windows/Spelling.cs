// Windows' own spelling check.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Suzul
{
    /// <summary>Windows' own spelling check, on this PC. It tells whether a misheard word is a word that people really say.</summary>
    static class Spelling
    {
        [ComImport, Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC")] class Factory { }
        [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFactory { [PreserveSig] int Languages(out IntPtr list); [PreserveSig] int IsSupported([MarshalAs(UnmanagedType.LPWStr)] string tag, [MarshalAs(UnmanagedType.Bool)] out bool yes); [PreserveSig] int Create([MarshalAs(UnmanagedType.LPWStr)] string tag, out IChecker checker); }
        [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IChecker { [PreserveSig] int Language(out IntPtr tag); [PreserveSig] int Check([MarshalAs(UnmanagedType.LPWStr)] string text, out IErrors errors); }
        [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IErrors { [PreserveSig] int Next(out IntPtr error); }

        /// <summary>null: Windows has no dictionary for this language.</summary>
        public static bool? Knows(string words) { using (var c = new Dictionary(Settings.Culture.Name)) return c.Knows(words); }

        /// <summary>One language, for many questions in a row. Stays on the thread that made it.</summary>
        public sealed class Dictionary : IDisposable
        {
            readonly object factory; readonly IChecker checker;
            public Dictionary(string tag)
            {
                bool yes; try { factory = new Factory(); if (((IFactory)factory).IsSupported(tag, out yes) == 0 && yes) ((IFactory)factory).Create(tag, out checker); } catch (COMException) { checker = null; } catch (InvalidCastException) { checker = null; }       // Windows without the spelling check
            }
            public bool? Knows(string words)
            {
                IErrors e = null; if (checker == null || checker.Check(words, out e) != 0) return null;
                try { IntPtr error; int r = e.Next(out error); if (error != IntPtr.Zero) Marshal.Release(error); return r == 0 ? false : r == 1 ? true : (bool?)null; } finally { Marshal.ReleaseComObject(e); }        // 0: a mistake was found
            }
            public void Dispose() { if (checker != null) Marshal.ReleaseComObject(checker); if (factory != null) Marshal.ReleaseComObject(factory); }
        }
    }
}
