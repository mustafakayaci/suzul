// The clipboard of Windows: read, lent for a moment and put back, and told about when something is copied.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace Suzul
{
    /// <summary>What was on the clipboard, byte for byte.</summary>
    sealed class ClipboardCopy
    {
        public readonly List<KeyValuePair<uint, byte[]>> Data = new List<KeyValuePair<uint, byte[]>>();
        public IntPtr Drawing;                   // an enhanced metafile has a handle of its own
        public string Problem;                   // it cannot be kept, so nothing may be changed
        public void Free() { if (Drawing != IntPtr.Zero) ClipboardWork.DeleteEnhMetaFile(Drawing); Drawing = IntPtr.Zero; }
    }

    /// <summary>Uses the clipboard for a moment and leaves it as it was. The window that owns the clipboard meanwhile is never visible.</summary>
    static partial class ClipboardWork
    {
        const uint Text = 13, Metafile = 14, Files = 15;
        const long MostBytes = 64L * 1024 * 1024;
        static readonly uint NoMonitor = RegisterClipboardFormat("ExcludeClipboardContentFromMonitorProcessing"), NoHistory = RegisterClipboardFormat("CanIncludeInClipboardHistory"), NoCloud = RegisterClipboardFormat("CanUploadToCloudClipboard"), Secret = RegisterClipboardFormat("Clipboard Viewer Ignore");
        static readonly uint OleObject = RegisterClipboardFormat("DataObject"), OlePrivate = RegisterClipboardFormat("Ole Private Data"), Promise = RegisterClipboardFormat("FileGroupDescriptorW");
        static readonly uint CodeData = RegisterClipboardFormat("vscode-editor-data"), WebData = RegisterClipboardFormat("Chromium Web Custom MIME Data Format"), LineCopy = RegisterClipboardFormat("VisualStudioEditorOperationsLineCutCopyClipboardTag");

        /// <summary>The invisible window that owns the clipboard; also gives the text at the moment a program asks for it.</summary>
        sealed class Owner : System.Windows.Forms.NativeWindow, IDisposable
        {
            public string Promised; public int Asked; public uint AskedBy;
            public Owner() { CreateHandle(new System.Windows.Forms.CreateParams { Caption = "Suzul clipboard", Parent = new IntPtr(-3) }); }       // HWND_MESSAGE
            protected override void WndProc(ref System.Windows.Forms.Message m)
            {
                if (m.Msg == 0x305 && Promised != null)                      // WM_RENDERFORMAT: the clipboard is open already, by the one who asks
                {
                    if (m.WParam.ToInt64() == Text) { AskedBy = Native.ProcessId(GetOpenClipboardWindow()); Put(Text, Bytes(Promised)); Asked++; }
                    m.Result = IntPtr.Zero; return;
                }
                if (m.Msg == 0x306 && Promised != null && GetClipboardOwner() == Handle && Open(Handle, 200)) { Put(Text, Bytes(Promised)); CloseClipboard(); return; }      // WM_RENDERALLFORMATS
                base.WndProc(ref m);
            }
            public void Dispose() { DestroyHandle(); }
        }

        static byte[] Bytes(string text) { return Encoding.Unicode.GetBytes(text.Replace("\n", "\r\n") + "\0"); }

        static bool Open(IntPtr owner, int ms)
        {
            var sw = Stopwatch.StartNew(); while (true) { if (OpenClipboard(owner)) return true; if (sw.ElapsedMilliseconds >= ms) return false; Thread.Sleep(2); }
        }

        /// <summary>The clipboard is open. Asking for a format makes its program write it, also when that was put off until now.</summary>
        static ClipboardCopy Save()
        {
            var r = new ClipboardCopy(); IntPtr by = GetClipboardOwner(); if (by != IntPtr.Zero && Native.IsHungAppWindow(by)) { r.Problem = "the program that filled the clipboard does not answer"; return r; }
            long size = 0; bool files = false, promise = false;
            for (uint f = EnumClipboardFormats(0); f != 0; f = EnumClipboardFormats(f))
            {
                files |= f == Files; promise |= f == Promise;
                if (f == 2 || f == 3 || f == 9 || (f >= 0x80 && f <= 0x8F && f != 0x8E) || (f >= 0x200 && f <= 0x3FF) || f == OleObject || f == OlePrivate) continue;      // handles, not memory: Windows makes the picture ones again from the others
                IntPtr h = GetClipboardData(f); if (h == IntPtr.Zero) continue;
                if (f == Metafile || f == 0x8E) { if (f == Metafile) r.Drawing = CopyEnhMetaFile(h, null); continue; }
                byte[] b = Read(h, MostBytes - size); if (b == null) { r.Problem = "too much is on the clipboard"; break; }
                size += b.Length; r.Data.Add(new KeyValuePair<uint, byte[]>(f, b));
            }
            if (promise && !files) r.Problem = "files from another program are on the clipboard";          // only that program can hand them out
            if (r.Problem != null) r.Free();
            return r;
        }
        static byte[] Read(IntPtr h, long most)
        {
            long n = GlobalSize(h).ToInt64(); if (n > most) return null; if (n == 0) return new byte[0];
            IntPtr p = GlobalLock(h); if (p == IntPtr.Zero) return new byte[0]; try { var b = new byte[n]; Marshal.Copy(p, b, 0, b.Length); return b; } finally { GlobalUnlock(h); }
        }
        static bool Put(uint format, byte[] b)
        {
            IntPtr h = GlobalAlloc(2, new IntPtr(Math.Max(1, b.Length))); if (h == IntPtr.Zero) return false; IntPtr p = GlobalLock(h); if (p == IntPtr.Zero) { GlobalFree(h); return false; }
            Marshal.Copy(b, 0, p, b.Length); GlobalUnlock(h); if (SetClipboardData(format, h) != IntPtr.Zero) return true; GlobalFree(h); return false;
        }
        /// <summary>Windows' clipboard history, the cloud and other collectors leave this content alone; the user's own is in there already.</summary>
        static void KeepOut() { Put(NoMonitor, new byte[4]); Put(NoHistory, new byte[4]); Put(NoCloud, new byte[4]); }

        /// <summary>The clipboard is open and ours.</summary>
        static void PutBack(ClipboardCopy old)
        {
            EmptyClipboard(); if (old.Data.Count == 0 && old.Drawing == IntPtr.Zero) return;
            foreach (var d in old.Data) Put(d.Key, d.Value);
            if (old.Drawing != IntPtr.Zero && SetClipboardData(Metafile, old.Drawing) != IntPtr.Zero) old.Drawing = IntPtr.Zero;
            KeepOut();
        }

        static string TextOnIt()
        {
            IntPtr h = GetClipboardData(Text); if (h == IntPtr.Zero) return null; byte[] b = Read(h, MostBytes); if (b == null) return null;
            string s = Encoding.Unicode.GetString(b, 0, b.Length & ~1); int end = s.IndexOf('\0'); return end < 0 ? s : s.Substring(0, end);
        }
        /// <summary>Code editors copy the whole line when nothing is selected, and say so in a format of their own.</summary>
        static bool OnlyTheLine()
        {
            if (IsClipboardFormatAvailable(LineCopy)) return true;
            foreach (uint f in new[] { CodeData, WebData })
            {
                IntPtr h = IsClipboardFormatAvailable(f) ? GetClipboardData(f) : IntPtr.Zero; byte[] b = h == IntPtr.Zero ? null : Read(h, 1 << 22); if (b == null) continue;
                foreach (Encoding e in new[] { Encoding.UTF8, Encoding.Unicode }) if (e.GetString(b).IndexOf("\"isFromEmptySelection\":true", StringComparison.Ordinal) >= 0) return true;
                if (b.Length > 2 && Encoding.Unicode.GetString(b, 1, (b.Length - 1) & ~1).IndexOf("\"isFromEmptySelection\":true", StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        /// <summary>The text on the clipboard. problem: why it is not shown.</summary>
        public static string Peek(out string problem)
        {
            string s = null, why = null;
            InStation(delegate
            {
                if (!Open(IntPtr.Zero, 300)) { why = "another program is using the clipboard"; return; }
                try
                {
                    IntPtr by = GetClipboardOwner(); if (by != IntPtr.Zero && Native.IsHungAppWindow(by)) { why = "the program that filled the clipboard does not answer"; return; }
                    if (IsSecret()) { why = "the program that filled the clipboard marked it as secret (a password manager does that)"; return; }
                    s = TextOnIt(); if (string.IsNullOrEmpty(s)) why = "there is no text on the clipboard"; else if (ModelServices.IsKey(s)) why = "it is a secret key; nobody reads it";      // copied to be entered in the settings, as a rule
                }
                finally { CloseClipboard(); }
            });
            problem = why; return why == null ? s : null;
        }
        static int Flag(uint format) { IntPtr h = IsClipboardFormatAvailable(format) ? GetClipboardData(format) : IntPtr.Zero; byte[] b = h == IntPtr.Zero ? null : Read(h, 64); return b == null || b.Length < 4 ? 1 : BitConverter.ToInt32(b, 0); }
        // What was put back carries our marks; it was not secret before. Any later change of the clipboard ends that.
        static uint oursAt; static bool secretBefore;
        static bool Ours { get { return oursAt != 0 && oursAt == GetClipboardSequenceNumber() && !secretBefore; } }
        static bool IsSecret() { return !Ours && (IsClipboardFormatAvailable(Secret) || IsClipboardFormatAvailable(NoMonitor) || Flag(NoHistory) == 0); }

        static int turn;                         // counts every use of the clipboard, so that a late one never disturbs the next
        /// <summary>Lets the program copy its selection, reads it and puts back what was there. press: sends the keys. program: the process that copies, 0: unknown.</summary>
        public static SelectedText Copy(Action press, int waitMs, uint program = 0)
        {
            SelectedText r = null; Exception error = null; int mine = Interlocked.Increment(ref turn); Interlocked.Increment(ref working);
            try { InStation(delegate
            {
                ClipboardCopy old = null;
                using (var w = new Owner())
                    try
                    {
                        bool secret;
                        if (!Open(w.Handle, 300)) { r = new SelectedText(Picked.Unknown) { Problem = "another program is using the clipboard" }; return; }
                        try { secret = IsSecret(); old = Save(); } finally { CloseClipboard(); }
                        if (old.Problem != null) { r = new SelectedText(Picked.Unknown) { Problem = old.Problem }; return; }
                        uint before = GetClipboardSequenceNumber(); press(); var sw = Stopwatch.StartNew();
                        while (GetClipboardSequenceNumber() == before) { if (sw.ElapsedMilliseconds > waitMs) { r = new SelectedText(Picked.None); Guard(old, secret, before, mine, program); old = null; return; } Thread.Sleep(1); }      // nothing selected: the clipboard was not touched
                        // From here on the user's own content has to come back, whatever happens.
                        if (!Open(w.Handle, 4000)) { r = new SelectedText(Picked.Unknown) { Problem = "another program keeps the clipboard open" }; return; }
                        try { r = OnlyTheLine() ? new SelectedText(Picked.None) : SelectedText.Of(TextOnIt() ?? ""); } finally { PutBack(old); CloseClipboard(); secretBefore = secret; oursAt = GetClipboardSequenceNumber(); }
                    }
                    catch (Exception e) { error = e; }
                    finally { if (old != null) old.Free(); }
            }); } finally { Interlocked.Decrement(ref working); }
            if (error is Win32Exception) throw new Win32Exception(((Win32Exception)error).NativeErrorCode, error.Message); if (error != null) throw new InvalidOperationException(error.Message, error);
            return r;
        }

        internal static int GuardMs = 2500;
        /// <summary>A busy program copies after nobody waits for it any more, and the user's content would be lost. For a moment that is watched and put back.</summary>
        static void Guard(ClipboardCopy old, bool secret, uint before, int mine, uint program)
        {
            Interlocked.Increment(ref working);
            Station(delegate
            {
                try
                {
                    using (var w = new Owner())
                    {
                        UserCopied(); var sw = Stopwatch.StartNew(); while (GetClipboardSequenceNumber() == before) { if (sw.ElapsedMilliseconds > GuardMs || Volatile.Read(ref turn) != mine) return; Thread.Sleep(10); }
                        IntPtr by = GetClipboardOwner(); uint from = by == IntPtr.Zero ? 0 : Native.ProcessId(by); if (UserCopied() || (program != 0 && from != 0 && from != program) || !Open(w.Handle, 2000)) return;
                        try { if (Volatile.Read(ref turn) == mine) { PutBack(old); secretBefore = secret; } } finally { CloseClipboard(); if (Volatile.Read(ref turn) == mine) oursAt = GetClipboardSequenceNumber(); }
                    }
                }
                catch (Exception e) { ErrorLog.Write("clipboard", e); } finally { old.Free(); Interlocked.Decrement(ref working); }
            });
        }
        /// <summary>C or X was pressed since the last question: the user copies something, and that is what counts.</summary>
        static bool UserCopied() { bool c = (GetAsyncKeyState(0x43) & 1) != 0, x = (GetAsyncKeyState(0x58) & 1) != 0, picture = (GetAsyncKeyState(0x2C) & 1) != 0; return c || x || picture; }
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

        /// <summary>Offers the text for one paste. The caller sends the keys, waits for Taken and always calls Dispose, which puts the old content back.</summary>
        public sealed class Paste : IDisposable
        {
            readonly Thread thread; readonly ManualResetEvent ready = new ManualResetEvent(false); volatile bool over; volatile int asked;
            public bool Ready { get; private set; }
            /// <summary>Some program has fetched the text.</summary>
            public bool Taken { get { return asked > 0; } }
            public Paste(string text) { Interlocked.Increment(ref turn); thread = Station(delegate { Work(text); }); ready.WaitOne(); }
            void Work(string text)
            {
                ClipboardCopy old = null;
                try
                {
                    using (var w = new Owner { Promised = text })
                    {
                        bool secret; if (!Open(w.Handle, 300)) return;
                        try
                        {
                            secret = IsSecret(); old = Save(); if (old.Problem != null) return;
                            EmptyClipboard(); SetClipboardData(Text, IntPtr.Zero); KeepOut();
                        }
                        finally { CloseClipboard(); }
                        Ready = true; ready.Set();
                        while (!over) { System.Windows.Forms.Application.DoEvents(); asked = w.Asked; MsgWaitForMultipleObjects(0, null, false, 5, 0x4FF); }
                        // When the user copied something meanwhile, that is the content that counts.
                        if (GetClipboardOwner() == w.Handle && Open(w.Handle, 4000)) try { if (GetClipboardOwner() == w.Handle) PutBack(old); } finally { CloseClipboard(); secretBefore = secret; oursAt = GetClipboardSequenceNumber(); }
                        w.Promised = null;
                    }
                }
                catch (Exception e) { ErrorLog.Write("clipboard", e); }      // Ready stays false, or the text did not arrive: the hands see both
                finally { if (old != null) old.Free(); ready.Set(); }
            }
            public void Dispose() { over = true; thread.Join(5000); }
        }

        // ---- threads

        /// <summary>For the tests: a desktop without a user, which has a clipboard of its own.</summary>
        internal static Action BeforeWork;
        static Thread Station(Action work)
        {
            var t = new Thread(delegate() { if (BeforeWork != null) BeforeWork(); work(); }); t.IsBackground = true; t.Name = "Suzul clipboard"; t.SetApartmentState(ApartmentState.STA); t.Start(); return t;
        }
        static void InStation(Action work) { Exception x = null; Station(delegate { try { work(); } catch (Exception e) { x = e; } }).Join(); if (x != null) throw new InvalidOperationException(x.Message, x); }

        // ---- for the tests: a content of their own
        internal static void Fill(Dictionary<string, byte[]> formats)
        {
            Interlocked.Increment(ref turn);
            InStation(delegate { using (var w = new Owner()) { if (!Open(w.Handle, 1000)) throw new InvalidOperationException("clipboard is busy"); try { EmptyClipboard(); foreach (var f in formats) Put(f.Key == "text" ? Text : f.Key == "files" ? Files : f.Key == "picture" ? 8u : RegisterClipboardFormat(f.Key), f.Value); } finally { CloseClipboard(); } } });
        }
        internal static Dictionary<string, byte[]> Content()
        {
            var r = new Dictionary<string, byte[]>();
            InStation(delegate
            {
                if (!Open(IntPtr.Zero, 1000)) throw new InvalidOperationException("clipboard is busy");
                try { for (uint f = EnumClipboardFormats(0); f != 0; f = EnumClipboardFormats(f)) { var s = new StringBuilder(200); string name = GetClipboardFormatName(f, s, 200) > 0 ? s.ToString() : f == Text ? "text" : f == Files ? "files" : f == 8 ? "picture" : null; if (name != null) { IntPtr h = GetClipboardData(f); r[name] = h == IntPtr.Zero ? null : Read(h, MostBytes); } } }
                finally { CloseClipboard(); }
            });
            return r;
        }

        [DllImport("user32.dll", SetLastError = true)] static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")] static extern bool CloseClipboard();
        [DllImport("user32.dll")] static extern bool EmptyClipboard();
        [DllImport("user32.dll")] static extern uint EnumClipboardFormats(uint after);
        [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetClipboardData(uint format, IntPtr data);
        [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
        [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] static extern IntPtr GetOpenClipboardWindow();
        [DllImport("user32.dll")] internal static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterClipboardFormat(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClipboardFormatName(uint format, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern uint MsgWaitForMultipleObjects(uint n, IntPtr[] handles, bool all, uint ms, uint mask);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalAlloc(uint flags, IntPtr size);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalFree(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr GlobalSize(IntPtr h);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CopyEnhMetaFile(IntPtr h, string file);
        [DllImport("gdi32.dll")] internal static extern bool DeleteEnhMetaFile(IntPtr h);
    }

    static partial class ClipboardWork
    {
        internal const string Busy = "another program is using the clipboard";
        static int working;
        /// <summary>Süzül lets a program copy its selection and puts the old content back; what is on the clipboard meanwhile is not the user's copy.</summary>
        internal static bool Working { get { return Volatile.Read(ref working) > 0; } }
        /// <summary>Password managers mark what they copy, and Süzül its own. This can be asked without opening the clipboard.</summary>
        internal static bool Marked { get { return IsClipboardFormatAvailable(Secret) || IsClipboardFormatAvailable(NoMonitor); } }
        internal static bool FromCodeEditor { get { return IsClipboardFormatAvailable(CodeData) || IsClipboardFormatAvailable(WebData); } }
        internal static IntPtr OwnerNow() { return GetClipboardOwner(); }

        /// <summary>Puts a text on the clipboard for good, because the user asked for it. False: another program holds the clipboard.</summary>
        public static bool Set(string text)
        {
            bool done = false; Interlocked.Increment(ref turn);
            InStation(delegate { using (var w = new Owner()) { if (!Open(w.Handle, 1500)) return; try { EmptyClipboard(); done = Put(Text, Bytes(text)); } finally { CloseClipboard(); } } }); return done;
        }
    }

    public sealed partial class CopyHistory
    {
        /// <summary>An invisible window that Windows tells about every copy.</summary>
        sealed class Listener : System.Windows.Forms.NativeWindow, IDisposable
        {
            const int Update = 0x31D, Leave = 0x8001, SettleMs = 40; readonly CopyHistory owner; readonly System.Windows.Forms.Timer soon = new System.Windows.Forms.Timer { Interval = SettleMs }; bool secret; int tries; readonly IntPtr window;
            public Listener(CopyHistory owner)
            {
                this.owner = owner; CreateHandle(new System.Windows.Forms.CreateParams { Caption = "Suzul copies", Parent = new IntPtr(-3) }); window = Handle; soon.Tick += delegate { Look(); };       // HWND_MESSAGE
                if (!AddClipboardFormatListener(Handle)) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            /// <summary>Until Quit.</summary>
            public void Run() { System.Windows.Forms.Application.Run(); }
            protected override void WndProc(ref System.Windows.Forms.Message m)
            {
                // Office fills the clipboard in several steps; the text is asked for once, when it is quiet.
                if (m.Msg == Update) { IntPtr by = ClipboardWork.OwnerNow(), front = owner.Front(); secret |= by != IntPtr.Zero && owner.Private(by) || front != IntPtr.Zero && owner.Private(front) || FromTerminalInside(front); tries = 0; soon.Stop(); soon.Interval = SettleMs; soon.Start(); return; }
                if (m.Msg == Leave) { System.Windows.Forms.Application.ExitThread(); return; } base.WndProc(ref m);
            }
            /// <summary>Editors such as VS Code have a terminal inside. What comes from their text carries a format of its own; everything else there may be a command or its output.</summary>
            bool FromTerminalInside(IntPtr front) { return front != IntPtr.Zero && codeEditors.Contains(owner.Program(front)) && !ClipboardWork.FromCodeEditor; }
            static readonly HashSet<string> codeEditors = new HashSet<string>(new[] { "code", "code - insiders", "vscodium", "codium", "cursor", "windsurf" });

            void Look()
            {
                soon.Stop(); if (ClipboardWork.Working && ++tries < 200) { soon.Interval = 60; soon.Start(); return; }         // Süzül itself uses it for a moment and puts the old content back
                bool hidden = secret; secret = false; uint number = ClipboardWork.GetClipboardSequenceNumber();
                // What carries these marks is not even opened: a password, or Süzül's own text for one paste, which counts who fetches it.
                if (!hidden && !ClipboardWork.Marked)
                {
                    string why = null, s = null; try { s = ClipboardWork.Peek(out why); } catch (InvalidOperationException e) { ErrorLog.Write("copies", e); }
                    if (s != null) owner.Add(s); else if (why == ClipboardWork.Busy && ++tries < 20) { soon.Interval = 50; soon.Start(); return; }
                }
                owner.SeenNumber = number; Interlocked.Increment(ref owner.Seen);
            }
            public void Quit() { PostMessage(window, Leave, IntPtr.Zero, IntPtr.Zero); }
            public void Dispose() { soon.Dispose(); RemoveClipboardFormatListener(window); DestroyHandle(); }
            [DllImport("user32.dll", SetLastError = true)] static extern bool AddClipboardFormatListener(IntPtr h);
            [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
            [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        }
    }

    static partial class PrivateWindow
    {
        /// <summary>null: the browser did not answer in time.</summary>
        public static bool? Announced(IntPtr h)
        {
            string p = Native.ProcessName(h); if (!Safety.IsBrowser(p)) return false; if (Is(h)) return true; string name = null;
            try { Patient.Run(delegate { name = AutomationElement.FromHandle(h).Current.Name ?? ""; }, 500, null); } catch (InvalidOperationException) { return null; } catch (TimeoutException) { return null; } return name == null ? (bool?)null : IsTitle(p, name);
        }
    }
}
