using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Suzul
{
    /// <summary>Every call into Windows made by the hands and the eyes, plus thin helpers that make them safe to use.</summary>
    public static class Native
    {
        /// <summary>dwExtraInfo of all input Süzül injects ("SUZL"), so hooks can tell it from the user's own.</summary>
        public static readonly IntPtr InputMark = new IntPtr(0x53555A4C);

        // ---- structures

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left, Top, Right, Bottom;
            public int Width { get { return Right - Left; } }
            public int Height { get { return Bottom - Top; } }
            public bool Contains(int x, int y) { return x >= Left && x < Right && y >= Top && y < Bottom; }
        }
        [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] public struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] public struct INPUT { public uint type; public INPUTUNION u; }    // 40 bytes on x64
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
        [StructLayout(LayoutKind.Sequential)] struct TOKEN_ELEVATION { public int TokenIsElevated; }

        // ---- windows

        public delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc p, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint from, uint to, bool attach);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int command);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint command);
        [DllImport("user32.dll")] public static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int InternalGetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
        [DllImport("user32.dll", SetLastError = true)] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr parent, POINT p, uint flags);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h, ref POINT p);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out int value, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out RECT value, int size);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint x, out uint y);

        // ---- pictures

        [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, uint rop);

        // ---- input

        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] public static extern uint GetDoubleClickTime();
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern short VkKeyScanEx(char c, IntPtr layout);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] public static extern uint timeEndPeriod(uint ms);

        // ---- processes

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr p, uint flags, StringBuilder s, ref int n);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool GetTokenInformation(IntPtr token, int kind, out TOKEN_ELEVATION info, int size, out int needed);

        public const uint WM_CLOSE = 0x10, BM_CLICK = 0xF5, WM_MOUSEWHEEL = 0x20A, WM_MOUSEHWHEEL = 0x20E;
        public const int SW_MAXIMIZE = 3, SW_SHOWNOACTIVATE = 4, SW_MINIMIZE = 6, SW_RESTORE = 9;
        const uint GA_ROOT = 2, GA_ROOTOWNER = 3;

        // ---- window helpers

        public static List<IntPtr> TopWindows()       // front to back
        {
            var l = new List<IntPtr>(256);
            EnumProc p = delegate(IntPtr h, IntPtr x) { l.Add(h); return true; };
            EnumWindows(p, IntPtr.Zero); GC.KeepAlive(p);
            return l;
        }

        /// <summary>Visible and not cloaked. Suspended Store apps and windows on other desktops stay "visible" but cloaked.</summary>
        public static bool Shown(IntPtr h)
        {
            if (!IsWindowVisible(h)) return false;
            int cloaked;
            return DwmGetWindowAttribute(h, 14, out cloaked, 4) != 0 || cloaked == 0;
        }

        // InternalGetWindowText reads the title without sending a message, so a hung program cannot block us.
        public static string Title(IntPtr h) { var s = new StringBuilder(512); InternalGetWindowText(h, s, s.Capacity); return s.ToString(); }
        public static string ClassName(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, s.Capacity); return s.ToString(); }
        public static uint ProcessId(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
        public static uint ThreadId(IntPtr h) { uint p; return GetWindowThreadProcessId(h, out p); }
        public static IntPtr Root(IntPtr h) { return GetAncestor(h, GA_ROOT); }
        /// <summary>A dialog or menu of that window. The whole chain counts: many programs give their main window a hidden owner.</summary>
        public static bool BelongsTo(IntPtr h, IntPtr main)
        {
            if (h == main || GetAncestor(h, GA_ROOTOWNER) == main) return true;
            for (int i = 0; i < 16 && h != IntPtr.Zero; i++) { h = GetWindow(h, 4); if (h == main) return true; }       // GW_OWNER
            return false;
        }
        /// <summary>The window a bubble of a browser hangs on ("Restore pages?", "Save password?"); zero for a real dialog and for every other window.</summary>
        public static IntPtr BubbleOwner(IntPtr h) { IntPtr o = GetWindow(h, 4); return o == IntPtr.Zero || ProcessId(o) != ProcessId(h) || ClassName(h) == "#32770" ? IntPtr.Zero : o; }
        [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr dialog, int id);
        /// <summary>Name of the button that Enter presses in a classic dialog; "" when it has none.</summary>
        public static string DefaultButton(IntPtr dialog)
        {
            IntPtr r; if (ClassName(dialog) != "#32770" || SendMessageTimeout(dialog, 0x400, IntPtr.Zero, IntPtr.Zero, 2, 300, out r) == IntPtr.Zero || ((r.ToInt64() >> 16) & 0xFFFF) != 0x534B) return "";      // DM_GETDEFID
            IntPtr b = GetDlgItem(dialog, (int)(r.ToInt64() & 0xFFFF)); return b == IntPtr.Zero ? "" : Title(b).Replace("&", "");
        }

        /// <summary>A menu of this window's program is open.</summary>
        public static bool MenuOpen(IntPtr h)
        {
            uint pid = ProcessId(h);
            foreach (IntPtr t in TopWindows()) if (IsWindowVisible(t) && ProcessId(t) == pid) { string c = ClassName(t); if (c == "#32768" || (c == "Xaml_WindowedPopupClass" && Shown(t))) return true; }
            return false;
        }
        /// <summary>Something that a press outside would only close: a menu, a drop-down list or a flyout of this window's program. Tooltips count as well.</summary>
        public static bool PopupOpen(IntPtr h)
        {
            uint pid = ProcessId(h), own = ProcessId(ProgramWindow(h));
            foreach (IntPtr t in TopWindows())
            {
                if (!IsWindowVisible(t)) continue; uint p = ProcessId(t); if (p != pid && p != own) continue; string c = ClassName(t);
                if (c == "#32768" || c == "ComboLBox" || ((c == "Xaml_WindowedPopupClass" || c == "Microsoft.UI.Content.PopupWindowSiteBridge") && Shown(t) && Bounds(t).Width > 2)) return true;
            }
            return false;
        }
        public static long ExStyle(IntPtr h) { return GetWindowLongPtr(h, -20).ToInt64(); }

        public static RECT Bounds(IntPtr h) { RECT r; if (!GetWindowRect(h, out r)) r = new RECT(); return r; }
        /// <summary>What the user sees: without the invisible resize borders.</summary>
        public static RECT VisibleBounds(IntPtr h)
        {
            RECT r;
            return DwmGetWindowAttribute(h, 9, out r, 16) == 0 && r.Width > 0 && r.Height > 0 ? r : Bounds(h);
        }
        public static RECT VirtualScreen()
        {
            var r = new RECT(); r.Left = GetSystemMetrics(76); r.Top = GetSystemMetrics(77);
            r.Right = r.Left + GetSystemMetrics(78); r.Bottom = r.Top + GetSystemMetrics(79); return r;
        }

        /// <summary>Below 1 for a program that knows nothing of screen scaling: Windows enlarges its picture, 0.67 on a screen with 150%.</summary>
        public static double DrawnScale(IntPtr h)
        {
            uint own = GetDpiForWindow(h), x, y;
            return own == 0 || GetDpiForMonitor(MonitorFromWindow(h, 2), 0, out x, out y) != 0 || x <= own ? 1 : (double)own / x;
        }

        /// <summary>A browser engine fills most of the window: Chrome, Electron programs and those built on WebView2.</summary>
        public static bool IsWebWindow(IntPtr h)
        {
            if (IsWebClass(ClassName(h))) return true;
            RECT all = Bounds(h); bool found = false;
            EnumProc p = delegate(IntPtr c, IntPtr x)
            {
                if (!IsWebClass(ClassName(c)) || !IsWindowVisible(c)) return true;
                RECT r = Bounds(c); found = (double)r.Width * r.Height * 2 > (double)all.Width * all.Height; return !found;
            };
            EnumChildWindows(h, p, IntPtr.Zero); GC.KeepAlive(p); return found;
        }
        static bool IsWebClass(string c) { return c.StartsWith("Chrome_WidgetWin", StringComparison.Ordinal); }

        /// <summary>Store apps live inside a frame of another process; this is the window of the program itself.</summary>
        public static IntPtr ProgramWindow(IntPtr h)
        {
            if (ClassName(h) != "ApplicationFrameWindow") return h;
            uint frame = ProcessId(h); IntPtr found = h;
            EnumProc p = delegate(IntPtr c, IntPtr x)
            {
                if (ProcessId(c) != frame && ClassName(c) == "Windows.UI.Core.CoreWindow") { found = c; return false; }
                return true;
            };
            EnumChildWindows(h, p, IntPtr.Zero); GC.KeepAlive(p);
            return found;
        }

        public static string ProcessPath(uint pid)
        {
            IntPtr p = OpenProcess(0x1000, false, pid);       // PROCESS_QUERY_LIMITED_INFORMATION also works for elevated programs
            if (p == IntPtr.Zero) return "";
            try { var s = new StringBuilder(1024); int n = s.Capacity; return QueryFullProcessImageName(p, 0, s, ref n) ? s.ToString() : ""; }
            finally { CloseHandle(p); }
        }

        /// <summary>Lower-case name of the program that owns the window, without ".exe"; "" when it cannot be read.</summary>
        public static string ProcessName(IntPtr h)
        {
            uint pid = ProcessId(ProgramWindow(h));
            if (pid == 0) return "";
            string path = ProcessPath(pid);
            if (path.Length == 0)
            {
                try { using (Process p = Process.GetProcessById((int)pid)) return p.ProcessName.ToLowerInvariant(); }
                catch (ArgumentException) { return ""; }              // it has just ended
                catch (InvalidOperationException) { return ""; }
            }
            string name = path.Substring(path.LastIndexOf('\\') + 1).ToLowerInvariant();
            return name.EndsWith(".exe", StringComparison.Ordinal) ? name.Substring(0, name.Length - 4) : name;
        }

        static readonly bool selfElevated = IsElevated((uint)Process.GetCurrentProcess().Id);
        static bool IsElevated(uint pid)
        {
            IntPtr p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return false;
            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(p, 8, out token)) return Marshal.GetLastWin32Error() == 5;    // refused: it runs above us
                TOKEN_ELEVATION e; int n;
                return GetTokenInformation(token, 20, out e, 4, out n) && e.TokenIsElevated != 0;
            }
            finally { if (token != IntPtr.Zero) CloseHandle(token); CloseHandle(p); }
        }
        /// <summary>Windows drops our input to programs that run as administrator, without an error.</summary>
        public static bool InputIsBlocked(IntPtr h) { return !selfElevated && IsElevated(ProcessId(h)); }

        public static void Post(IntPtr h, uint message, IntPtr w, IntPtr l)
        {
            if (!PostMessage(h, message, w, l)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO { public int cbSize, flags; public IntPtr active, focus, capture, menuOwner, moveSize, caret; public RECT caretRect; }
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, string l, uint flags, uint ms, out IntPtr result);

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", SetLastError = true)] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);

        /// <summary>The child window that has the cursor; zero when Windows does not say.</summary>
        public static IntPtr FocusWindow(IntPtr window)
        {
            var i = new GUITHREADINFO(); i.cbSize = Marshal.SizeOf(typeof(GUITHREADINFO));
            return GetGUIThreadInfo(ThreadId(window), ref i) && i.focus != IntPtr.Zero && ProcessId(i.focus) == ProcessId(window) ? i.focus : IntPtr.Zero;
        }
        public static bool IsEditClass(string c) { return c == "Edit" || c.IndexOf("RichEdit", StringComparison.OrdinalIgnoreCase) >= 0; }
        const long ES_MULTILINE = 4, ES_PASSWORD = 0x20, ES_READONLY = 0x800, WS_DISABLED = 0x08000000;
        static long Style(IntPtr h) { return GetWindowLongPtr(h, -16).ToInt64(); }
        public static bool IsPasswordEdit(IntPtr edit) { return IsEditClass(ClassName(edit)) && (Style(edit) & ES_PASSWORD) != 0; }
        public static bool IsMultilineEdit(IntPtr edit) { return (Style(edit) & ES_MULTILINE) != 0; }
        /// <summary>Marks all text of a classic edit control, so that the next text replaces it.</summary>
        public static bool SelectAll(IntPtr edit) { IntPtr r; return SendMessageTimeout(edit, 0xB1, IntPtr.Zero, new IntPtr(-1), 2, 1000, out r) != IntPtr.Zero; }     // EM_SETSEL
        /// <summary>The window lies inside one of this class.</summary>
        public static bool IsInside(IntPtr h, string className)
        {
            for (int i = 0; i < 16 && h != IntPtr.Zero; i++) { if (ClassName(h) == className) return true; h = GetAncestor(h, 1); }       // GA_PARENT
            return false;
        }

        /// <summary>Puts text at the cursor of a classic edit or rich edit control in one go. Fast key input gets scrambled in some of them (Notepad in Windows 11). False: no such control has the cursor, or it would not take this text from the keyboard.</summary>
        public static bool InsertText(IntPtr window, string text) { IntPtr f = FocusWindow(window); return f != IntPtr.Zero && InsertInto(f, text); }
        public static bool InsertInto(IntPtr edit, string text)
        {
            string c = ClassName(edit); if (!IsEditClass(c)) return false;
            // The message works where the keyboard does not: locked boxes, and line breaks in a box of one line.
            long style = Style(edit); if ((style & (ES_READONLY | ES_PASSWORD | WS_DISABLED)) != 0 || ((style & ES_MULTILINE) == 0 && text.IndexOfAny(new[] { '\n', '\t' }) >= 0)) return false;
            IntPtr r; if (c != "Edit" && SendMessageTimeout(edit, 0x44E, IntPtr.Zero, IntPtr.Zero, 2, 500, out r) != IntPtr.Zero && (r.ToInt64() & ES_READONLY) != 0) return false;       // EM_GETOPTIONS
            return SendMessageTimeout(edit, 0xC2, new IntPtr(1), text.Replace("\n", "\r\n"), 2, 2000, out r) != IntPtr.Zero;      // EM_REPLACESEL, can be undone
        }

        public static IntPtr WindowAt(int x, int y) { return WindowFromPoint(new POINT(x, y)); }

        /// <summary>The innermost child window under a screen point, also when other windows cover it.</summary>
        public static IntPtr DeepChildAt(IntPtr h, int x, int y)
        {
            for (int i = 0; i < 32; i++)
            {
                var p = new POINT(x, y); ScreenToClient(h, ref p);
                IntPtr c = ChildWindowFromPointEx(h, p, 1 | 4);       // skip invisible and transparent
                if (c == IntPtr.Zero || c == h) return h;
                h = c;
            }
            return h;
        }

        /// <summary>Asks Windows to bring the window to the front. The caller checks whether it got there.</summary>
        public static void Activate(IntPtr h)
        {
            if (IsIconic(h)) ShowWindowAsync(h, SW_RESTORE);
            Nudge();                                                  // the last input is now ours, so Windows lets us change the front window
            if (SetForegroundWindow(h) && GetForegroundWindow() == h) return;
            IntPtr f = GetForegroundWindow(); uint front = ThreadId(f); if (front == 0 || IsHungAppWindow(f) || IsHungAppWindow(h)) return;
            // Sharing the input queue waits for the other program, which may be frozen without Windows having noticed yet.
            Patient.Run(delegate
            {
                uint me = GetCurrentThreadId(); if (!AttachThreadInput(me, front, true)) return;
                try { SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x4000 | 0x40 | 3); SetForegroundWindow(h); }       // SWP_ASYNCWINDOWPOS, SHOWWINDOW, NOMOVE, NOSIZE
                finally { AttachThreadInput(me, front, false); }
            }, 500, null);
        }

        /// <summary>Copies a piece of the screen into a device context.</summary>
        public static bool CopyScreen(IntPtr to, int x, int y, int w, int h, int screenX, int screenY)
        {
            IntPtr dc = GetDC(IntPtr.Zero); if (dc == IntPtr.Zero) return false;
            try { return BitBlt(to, x, y, w, h, dc, screenX, screenY, 0x00CC0020 | 0x40000000); }    // CAPTUREBLT: layered windows too
            finally { ReleaseDC(IntPtr.Zero, dc); }
        }

        // ---- input helpers

        public static INPUT Key(ushort vk, bool up)
        {
            var i = new INPUT(); i.type = 1; i.u.ki.wVk = vk; i.u.ki.wScan = (ushort)MapVirtualKey(vk, 0);
            i.u.ki.dwFlags = (up ? 2u : 0u) | (Extended(vk) ? 1u : 0u); i.u.ki.dwExtraInfo = InputMark; return i;
        }
        public static INPUT Letter(char c, bool up)
        {
            var i = new INPUT(); i.type = 1; i.u.ki.wScan = c; i.u.ki.dwFlags = 4u | (up ? 2u : 0u); i.u.ki.dwExtraInfo = InputMark; return i;
        }
        public static INPUT Mouse(uint flags, int data)
        {
            var i = new INPUT(); i.type = 0; i.u.mi.dwFlags = flags; i.u.mi.mouseData = unchecked((uint)data); i.u.mi.dwExtraInfo = InputMark; return i;
        }
        /// <summary>Moves the pointer to a screen point, as one event that can be sent together with a button.</summary>
        public static INPUT MouseAt(int x, int y)
        {
            RECT all = VirtualScreen(); INPUT i = Mouse(0x8000 | 0x4000 | 1, 0);                        // ABSOLUTE, VIRTUALDESK, MOVE
            i.u.mi.dx = Absolute(x - all.Left, all.Width); i.u.mi.dy = Absolute(y - all.Top, all.Height); return i;
        }
        /// <summary>Pixel to the 0..65535 scale of Windows, aimed at the middle of the pixel so that rounding cannot miss it.</summary>
        public static int Absolute(int pixel, int size) { return size <= 0 ? 0 : (int)(((long)pixel * 65536 + 32768) / size); }
        // Keys on the grey block and media keys share scan codes with the number pad unless marked.
        static bool Extended(ushort vk) { return (vk >= 0x21 && vk <= 0x28) || vk == 0x2D || vk == 0x2E || vk == 0x5B || vk == 0x5C || vk == 0x5D || (vk >= 0xA6 && vk <= 0xB7); }

        public static void Send(IList<INPUT> list)
        {
            if (list.Count == 0) return;
            var a = new INPUT[list.Count]; list.CopyTo(a, 0);
            if (SendInput((uint)a.Length, a, Marshal.SizeOf(typeof(INPUT))) != a.Length) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows did not accept the input");
        }
        /// <summary>A mouse message with no movement.</summary>
        static void Nudge() { SendInput(1, new[] { Mouse(1, 0) }, Marshal.SizeOf(typeof(INPUT))); }

        public static POINT Cursor() { POINT p; if (!GetCursorPos(out p)) throw new Win32Exception("The pointer cannot be read (locked screen?)"); return p; }
        public static void MoveCursor(int x, int y) { if (!SetCursorPos(x, y)) throw new Win32Exception(Marshal.GetLastWin32Error(), "Windows did not let the pointer move"); }
        public static bool IsDown(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        /// <summary>Milliseconds since any keyboard or mouse input.</summary>
        public static long IdleMs()
        {
            var i = new LASTINPUTINFO(); i.cbSize = 8;
            return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.dwTime) : long.MaxValue;
        }

        /// <summary>Virtual key for a character in the layout of the target window: low byte key, high byte 1 shift, 2 ctrl, 4 alt; -1 none.</summary>
        public static int KeyFor(char c, IntPtr window) { return VkKeyScanEx(c, GetKeyboardLayout(ThreadId(window))); }
    }
}
