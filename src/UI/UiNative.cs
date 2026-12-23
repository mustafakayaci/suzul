// The few Windows calls the interface needs, monitors, and loading of embedded XAML.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Interop;
using System.Windows.Markup;

namespace Suzul
{
    static class UiNative
    {
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct MONITORINFOEX { public int Size; public RECT Monitor, Work; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; }
        delegate bool MonitorProc(IntPtr monitor, IntPtr dc, ref RECT rect, IntPtr data);

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000;
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_HIDEWINDOW = 0x80, SWP_NOOWNERZORDER = 0x200;
        public const int WM_HOTKEY = 0x312, WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3, WM_DISPLAYCHANGE = 0x7E, WM_SETTINGCHANGE = 0x1A, SPI_SETWORKAREA = 0x2F, WM_APPBAR = 0x8000 + 77, ABN_FULLSCREENAPP = 2;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
        public const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
        public static readonly IntPtr TopMost = new IntPtr(-1);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)] static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] static extern IntPtr SetWindowLongPtr(IntPtr h, int index, IntPtr value);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        public delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int kind, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, uint modifiers, uint key);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string name);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder name, int size);
        [DllImport("user32.dll")] static extern int GetKeyboardLayoutList(int n, [Out] IntPtr[] list);
        [DllImport("user32.dll")] static extern uint MapVirtualKeyEx(uint code, uint kind, IntPtr layout);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ToUnicodeEx(uint key, uint scan, byte[] state, [Out] System.Text.StringBuilder text, int size, uint flags, IntPtr layout);
        [DllImport("user32.dll")] static extern uint GetSysColor(int index);
        [StructLayout(LayoutKind.Sequential)] struct APPBARDATA { public int Size; public IntPtr Window; public int Message; public uint Edge; public RECT Rect; public IntPtr Param; }
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(uint what, ref APPBARDATA data);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFOEX info);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr data);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);

        /// <summary>Asks the taskbar to tell this window about full-screen programs. It takes no room on the screen.</summary>
        public static void WatchFullScreen(IntPtr h, bool on)
        {
            var d = new APPBARDATA { Window = h, Message = WM_APPBAR }; d.Size = Marshal.SizeOf(typeof(APPBARDATA)); SHAppBarMessage(on ? 0u : 1u, ref d);
        }

        /// <summary>A film, game or presentation that covers this screen. A maximized window has a title bar and does not count, nor does the desktop.</summary>
        public static bool Covers(IntPtr h, UiMonitor m)
        {
            RECT r; const int WS_CAPTION = 0xC00000; if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h) || !GetWindowRect(h, out r) || !ToRect(r).Contains(m.Bounds)) return false;
            if ((GetWindowLongPtr(h, -16).ToInt64() & WS_CAPTION) == WS_CAPTION) return false;
            var name = new System.Text.StringBuilder(64); GetClassName(h, name, name.Capacity); string n = name.ToString();
            return n != "Progman" && n != "WorkerW" && n != "Windows.UI.Core.CoreWindow" && n != "XamlExplorerHostIslandWindow";
        }

        /// <summary>True when Ctrl+Alt (AltGr) and this key write a letter on a keyboard layout the user has. On a Turkish one AltGr+S is "ß", which Turkish does not use.</summary>
        public static bool WritesWithAltGr(char key)
        {
            var all = new IntPtr[32]; int n = GetKeyboardLayoutList(all.Length, all); var state = new byte[256]; state[0x11] = state[0x12] = 0x80;
            for (int i = 0; i < n; i++)
            {
                if ((all[i].ToInt64() & 0x3FF) == 0x1F && key == 'S') continue;
                var t = new System.Text.StringBuilder(8); int got = ToUnicodeEx(key, MapVirtualKeyEx(key, 0, all[i]), state, t, t.Capacity, 4, all[i]);    // 4: leave dead keys of the user alone
                if (got < 0 || got > 0 && !char.IsControl(t[0])) return true;
            }
            return false;
        }

        /// <summary>A system colour as it is now; WPF keeps old ones for a moment after a theme change.</summary>
        public static System.Windows.Media.Color SystemColor(int index) { uint c = GetSysColor(index); return System.Windows.Media.Color.FromRgb((byte)c, (byte)(c >> 8), (byte)(c >> 16)); }

        public static void ChangeExStyle(IntPtr h, int add, int remove)
        {
            long s = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            long n = (s | (uint)add) & ~(long)(uint)remove;
            if (n != s) SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(n));
        }

        /// <summary>Lets the title bar of a normal window continue in the page colour. Older Windows ignores it.</summary>
        public static void PaintTitleBar(IntPtr h, bool dark, System.Windows.Media.Color page, System.Windows.Media.Color ink)
        {
            int on = dark ? 1 : 0, p = page.R | page.G << 8 | page.B << 16, i = ink.R | ink.G << 8 | ink.B << 16;
            DwmSetWindowAttribute(h, 20, ref on, 4); DwmSetWindowAttribute(h, 35, ref p, 4); DwmSetWindowAttribute(h, 36, ref i, 4);
        }

        /// <summary>Round corners for menus on Windows 11. Older Windows ignores it.</summary>
        public static void RoundCorners(IntPtr h) { int round = 2; DwmSetWindowAttribute(h, 33, ref round, 4); }

        static UiMonitor Read(IntPtr m)
        {
            var i = new MONITORINFOEX(); i.Size = Marshal.SizeOf(typeof(MONITORINFOEX));
            if (!GetMonitorInfo(m, ref i)) return null;
            uint x = 96, y = 96;
            try { if (GetDpiForMonitor(m, 0, out x, out y) != 0) x = 96; } catch (DllNotFoundException) { x = 96; } catch (EntryPointNotFoundException) { x = 96; }
            return new UiMonitor { Device = i.Device, Bounds = ToRect(i.Monitor), Work = ToRect(i.Work), Scale = x / 96.0, Primary = (i.Flags & 1) != 0 };
        }

        public static Rect ToRect(RECT r) { return new Rect(r.Left, r.Top, Math.Max(0, r.Right - r.Left), Math.Max(0, r.Bottom - r.Top)); }

        /// <summary>Tests put windows on a screen that does not exist, so nobody sees them.</summary>
        internal static Func<List<UiMonitor>> PretendMonitors;

        public static List<UiMonitor> Monitors()
        {
            if (PretendMonitors != null) return PretendMonitors();
            var l = new List<UiMonitor>();
            MonitorProc add = delegate(IntPtr m, IntPtr dc, ref RECT r, IntPtr d) { UiMonitor o = Read(m); if (o != null) l.Add(o); return true; };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, add, IntPtr.Zero);
            GC.KeepAlive(add);
            return l;
        }
    }

    /// <summary>A screen in physical pixels.</summary>
    public sealed class UiMonitor
    {
        public string Device = "";
        public Rect Bounds, Work;
        public double Scale = 1;
        public bool Primary;

        /// <summary>The screen that holds the point, else the nearest one.</summary>
        public static UiMonitor At(IList<UiMonitor> all, Point p)
        {
            UiMonitor best = null; double near = double.MaxValue;
            foreach (UiMonitor m in all)
            {
                double dx = Math.Max(Math.Max(m.Bounds.Left - p.X, 0), p.X - (m.Bounds.Right - 1)), dy = Math.Max(Math.Max(m.Bounds.Top - p.Y, 0), p.Y - (m.Bounds.Bottom - 1)), d = dx * dx + dy * dy;
                if (d < near) { near = d; best = m; }
            }
            return best;
        }

        /// <summary>Physical screen pixels to units inside a window that covers this screen.</summary>
        public Point ToLocal(Point p) { return new Point((p.X - Bounds.X) / Scale, (p.Y - Bounds.Y) / Scale); }
        public Rect ToLocal(Rect r) { return new Rect(ToLocal(r.TopLeft), new Size(r.Width / Scale, r.Height / Scale)); }
        public Size LocalSize { get { return new Size(Bounds.Width / Scale, Bounds.Height / Scale); } }
    }

    /// <summary>Screen readers read a text that changed by itself only when they are told.</summary>
    static class ScreenReader
    {
        internal static Action<string> Heard;                    // for tests
        internal static string Told;                             // read from the answer card already; the bar repeats it for the eye only
        public static void Say(System.Windows.Controls.TextBlock t)
        {
            if (Told != null) { string n = System.Windows.Automation.AutomationProperties.GetName(t), told = Told; Told = null; if ((n.Length > 0 ? n : t.Text) == told) return; }
            if (Heard != null) { string name = System.Windows.Automation.AutomationProperties.GetName(t); Heard(name.Length > 0 ? name : t.Text); }
            if (!AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)) return;
            AutomationPeer p = UIElementAutomationPeer.CreatePeerForElement(t); if (p != null) p.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }

    /// <summary>XAML and pictures that are embedded in the program under their file name.</summary>
    static class UiFiles
    {
        /// <summary>For single-part builds, which have no resources: a folder to read from instead.</summary>
        internal static string Folder;

        public static Stream Open(string name)
        {
            if (Folder != null) return File.OpenRead(Path.Combine(Folder, name));
            Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (s == null) throw new FileNotFoundException("The program file is incomplete: " + name + " is missing.");
            return s;
        }

        public static object Load(string name) { using (Stream s = Open(name)) return XamlReader.Load(s); }

        public static T Find<T>(FrameworkElement root, string name) where T : class
        {
            var x = root.FindName(name) as T;
            if (x == null) throw new InvalidOperationException("Interface element not found: " + name);
            return x;
        }
    }
}
