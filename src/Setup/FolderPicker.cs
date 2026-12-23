// The folder dialog of the Explorer. The one of .NET still shows the tree of Windows 2000.
using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Suzul
{
    static class FolderPicker
    {
        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")] class Dialog { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        interface IShellItem { void BindToHandler(IntPtr c, ref Guid handler, ref Guid iid, out IntPtr o); void GetParent(out IShellItem parent); void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name); void GetAttributes(uint mask, out uint a); void Compare(IShellItem other, uint hint, out int order); }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("42F85136-DB7E-439C-85F1-E4075D135FC8")]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner); void SetFileTypes(uint n, IntPtr types); void SetFileTypeIndex(uint i); void GetFileTypeIndex(out uint i); void Advise(IntPtr events, out uint cookie); void Unadvise(uint cookie); void SetOptions(uint o); void GetOptions(out uint o);
            void SetDefaultFolder(IShellItem i); void SetFolder(IShellItem i); void GetFolder(out IShellItem i); void GetCurrentSelection(out IShellItem i); void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string s); void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string s); void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string s); void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string s); void GetResult(out IShellItem i);
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);
        const uint PickFolders = 0x20, OnlyFiles = 0x40, Path_ = 0x80058000; const int Cancelled = unchecked((int)0x800704C7);

        /// <summary>null: the user changed their mind. show: false only for the test, which must not open anything.</summary>
        public static string Ask(IntPtr owner, string title, string from, bool show = true)
        {
            object o = new Dialog();
            try
            {
                var d = (IFileDialog)o; uint options; d.GetOptions(out options); d.SetOptions(options | PickFolders | OnlyFiles); d.SetTitle(title); while (!string.IsNullOrEmpty(from) && !Directory.Exists(from)) from = Path.GetDirectoryName(from);
                if (!string.IsNullOrEmpty(from)) { Guid iid = typeof(IShellItem).GUID; IShellItem start; SHCreateItemFromParsingName(from, IntPtr.Zero, ref iid, out start); d.SetFolder(start); }
                IShellItem chosen; string path; if (!show) { d.GetFolder(out chosen); chosen.GetDisplayName(Path_, out path); return path; } int r = d.Show(owner); if (r == Cancelled) return null; Marshal.ThrowExceptionForHR(r); d.GetResult(out chosen); chosen.GetDisplayName(Path_, out path); return path;
            }
            finally { Marshal.FinalReleaseComObject(o); }
        }
    }
}
