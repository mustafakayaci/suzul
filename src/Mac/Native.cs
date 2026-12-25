// What the shared code asks about windows, with the names it has for Windows. A window is known by the number that macOS gives it.
using System;
using System.Collections.Generic;
using System.Linq;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public static class Native
    {
        public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        public struct RECT
        {
            public int Left, Top, Right, Bottom; public int Width { get { return Right - Left; } } public int Height { get { return Bottom - Top; } }
            public bool Contains(int x, int y) { return x >= Left && x < Right && y >= Top && y < Bottom; }
            public static RECT Of(Rect r) { return r.IsEmpty ? new RECT() : new RECT { Left = (int)Math.Round(r.X), Top = (int)Math.Round(r.Y), Right = (int)Math.Round(r.Right), Bottom = (int)Math.Round(r.Bottom) }; }
        }
        public const int SW_MAXIMIZE = 3, SW_SHOWNOACTIVATE = 4, SW_MINIMIZE = 6, SW_RESTORE = 9;
        internal const int Minimized = 1, FullScreen = 2, Modal = 4, Sizable = 8;

        // ---- a list of all windows is asked for many times in a row and does not change that fast
        sealed class Entry { public long H; public int Pid; public string Title, Kind; public bool Small, Modal; }
        static readonly object gate = new object(); static List<Entry> list = new List<Entry>(); static long listAt = -10000;
        static List<Entry> All()
        {
            lock (gate)
            {
                if (Environment.TickCount64 - listAt < 120) return list;
                list = Mac.Windows().Select(d => new Entry { H = (long)Mac.Number(d, "h"), Pid = (int)Mac.Number(d, "pid"), Title = Mac.Text(d, "title"), Kind = Mac.Text(d, "kind"), Small = Mac.Flag(d, "min"), Modal = Mac.Flag(d, "modal") }).ToList(); listAt = Environment.TickCount64; return list;
            }
        }
        /// <summary>Something was done to a window: the list has to be read again.</summary>
        internal static void Stale() { lock (gate) listAt = -10000; }

        public static List<IntPtr> TopWindows() { return All().ConvertAll(e => new IntPtr(e.H)); }
        public static IntPtr GetForegroundWindow() { int pid; return new IntPtr(Mac.Front(out pid)); }
        internal static int FrontPid() { int pid; Mac.Front(out pid); return pid; }
        static bool Info(IntPtr h, out Rect r, out int pid, out int bits) { r = Rect.Empty; pid = bits = 0; return h != IntPtr.Zero && Mac.Window(h.ToInt64(), out r, out pid, out bits); }
        public static bool IsWindow(IntPtr h) { Rect r; int p, b; return Info(h, out r, out p, out b); }
        public static bool IsWindowVisible(IntPtr h) { return IsWindow(h); }
        /// <summary>Only windows that take the mouse and are not see-through are in the list at all.</summary>
        public static long ExStyle(IntPtr h) { return 0; }
        public static bool Shown(IntPtr h) { return IsWindow(h); }
        public static bool IsIconic(IntPtr h) { Rect r; int p, b; return Info(h, out r, out p, out b) && (b & Minimized) != 0; }
        /// <summary>Full screen, or as large as the screen has room for.</summary>
        public static bool IsZoomed(IntPtr h)
        {
            Rect r; int p, b; if (!Info(h, out r, out p, out b) || (b & Minimized) != 0) return false; if ((b & FullScreen) != 0) return true; foreach (ScreenArea s in new Placer().Screens()) if (Math.Abs(r.X - s.Work.X) <= 4 && Math.Abs(r.Y - s.Work.Y) <= 4 && Math.Abs(r.Width - s.Work.Width) <= 24 && Math.Abs(r.Height - s.Work.Height) <= 24) return true; return false;
        }
        internal static bool Has(IntPtr h, int bit) { Rect r; int p, b; return Info(h, out r, out p, out b) && (b & bit) != 0; }
        internal static Rect Area(IntPtr h) { Rect r; int p, b; return Info(h, out r, out p, out b) ? r : new Rect(0, 0, 0, 0); }
        public static RECT Bounds(IntPtr h) { return RECT.Of(Area(h)); }
        public static RECT VisibleBounds(IntPtr h) { return Bounds(h); }
        public static string Title(IntPtr h) { return h == IntPtr.Zero ? "" : Mac.Title(h.ToInt64()) ?? ""; }
        /// <summary>AXStandardWindow, AXDialog ...</summary>
        public static string ClassName(IntPtr h) { return h == IntPtr.Zero ? "" : Mac.WindowKind(h.ToInt64()); }
        public static uint ProcessId(IntPtr h) { Rect r; int p, b; return Info(h, out r, out p, out b) ? (uint)p : 0; }
        /// <summary>A question of that window: a dialog of the same program that has to be answered first.</summary>
        public static bool BelongsTo(IntPtr h, IntPtr main) { if (h == main) return true; if (h == IntPtr.Zero || main == IntPtr.Zero) return false; string k = ClassName(h); return (k == "AXDialog" || k == "AXSystemDialog" || k == "AXFloatingWindow" || k == "AXSystemFloatingWindow" || Has(h, Modal)) && ProcessId(h) == ProcessId(main); }
        public static IntPtr ProgramWindow(IntPtr h) { return h; }
        public static IntPtr BubbleOwner(IntPtr h) { return IntPtr.Zero; }
        public static bool IsHungAppWindow(IntPtr h) { return false; }
        public static bool IsWebWindow(IntPtr h) { string p = ProcessName(h); return Safety.IsBrowser(p) || web.Contains(p); }
        static readonly HashSet<string> web = new HashSet<string> { "slack", "discord", "ms-teams", "teams", "whatsapp", "notion", "signal", "code", "cursor", "windsurf", "spotify", "figma", "obsidian", "postman", "claude", "chatgpt", "element", "mattermost", "messenger" };
        public static long IdleMs() { return (long)Mac.sz_idle(); }
        public static POINT Cursor() { System.Windows.Point p = Mac.Cursor(); return new POINT((int)Math.Round(p.X), (int)Math.Round(p.Y)); }
        public static uint timeBeginPeriod(uint ms) { return 0; }
        public static uint timeEndPeriod(uint ms) { return 0; }

        // ---- names of programs. The rules about what is private and where Enter sends know the names that programs have on Windows, so the same programs get them here.
        static readonly Dictionary<string, string> same = new Dictionary<string, string> {
            { "com.google.chrome", "chrome" }, { "com.google.chrome.beta", "chrome" }, { "com.google.chrome.canary", "chrome" }, { "org.chromium.chromium", "chromium" }, { "com.microsoft.edgemac", "msedge" }, { "org.mozilla.firefox", "firefox" }, { "com.apple.safari", "safari" }, { "com.apple.safaritechnologypreview", "safari" }, { "com.brave.browser", "brave" }, { "com.operasoftware.opera", "opera" }, { "com.vivaldi.vivaldi", "vivaldi" }, { "company.thebrowser.browser", "arc" }, { "company.thebrowser.dia", "arc" }, { "app.zen-browser.zen", "zen" }, { "com.duckduckgo.macos.browser", "duckduckgo" }, { "ai.perplexity.comet", "comet" },
            { "com.microsoft.word", "winword" }, { "com.microsoft.excel", "excel" }, { "com.microsoft.powerpoint", "powerpnt" }, { "com.microsoft.outlook", "outlook" }, { "com.microsoft.teams2", "ms-teams" }, { "com.microsoft.teams", "teams" }, { "com.microsoft.vscode", "code" }, { "com.vscodium", "vscodium" }, { "com.todesktop.230313mzl4w4u92", "cursor" }, { "com.apple.finder", "finder" }, { "com.apple.systempreferences", "systemsettings" }, { "com.apple.calculator", "calculatorapp" }, { "com.apple.textedit", "textedit" },
            { "net.whatsapp.whatsapp", "whatsapp" }, { "ru.keepcoder.telegram", "telegram" }, { "org.telegram.desktop", "telegram" }, { "com.hnc.discord", "discord" }, { "com.tinyspeck.slackmacgap", "slack" }, { "org.whispersystems.signal-desktop", "signal" }, { "us.zoom.xos", "zoom" }, { "com.apple.mobilesms", "messages" }, { "com.apple.mail", "mail" }, { "com.apple.facetime", "facetime" }, { "com.openai.chat", "chatgpt" }, { "com.anthropic.claudefordesktop", "claude" }, { "com.spotify.client", "spotify" }, { "com.tencent.xinwechat", "wechat" }, { "jp.naver.line.mac", "line" },
            { "com.apple.terminal", "terminal" }, { "com.googlecode.iterm2", "iterm2" }, { "com.mitchellh.ghostty", "ghostty" }, { "net.kovidgoyal.kitty", "kitty" }, { "dev.warp.warp-stable", "warp" }, { "com.github.wez.wezterm", "wezterm" }, { "org.alacritty", "alacritty" }, { "co.zeit.hyper", "hyper" }, { "org.tabby", "tabby" }, { "com.apple.keychainaccess", "keychain access" }, { "com.apple.scripteditor2", "script editor" }, { "com.apple.automator", "automator" }, { "com.apple.diskutility", "disk utility" }, { "com.apple.directoryutility", "directory utility" }, { "com.apple.migrateassistant", "migration assistant" }, { "com.apple.passwords", "passwords" }, { "com.1password.1password", "1password" }, { "com.agilebits.onepassword7", "1password" }, { "com.bitwarden.desktop", "bitwarden" }, { "org.keepassxc.keepassxc", "keepassxc" }, { "com.lastpass.lastpassmacdesktop", "lastpass" }, { "com.dashlane.dashlanephonefinal", "dashlane" }, { "com.apple.securityagent", "securityagent" }, { "com.apple.localauthentication.uiagent", "securityagent" }, { "com.apple.loginwindow", "loginwindow" } };
        static readonly Dictionary<int, Tuple<string, string, string>> programs = new Dictionary<int, Tuple<string, string, string>>();
        static Tuple<string, string, string> Program(int pid)
        {
            if (pid == 0) return Tuple.Create("", "", ""); lock (programs) { Tuple<string, string, string> t; if (programs.TryGetValue(pid, out t)) return t; }
            var d = Mac.Program(pid); string bundle = Mac.Text(d, "bundle").ToLowerInvariant(), name = Mac.Text(d, "name"), path = Mac.Text(d, "path"), known; if (!same.TryGetValue(bundle, out known)) known = Unversioned((Mac.Text(d, "exe").Length > 0 ? Mac.Text(d, "exe") : name).ToLowerInvariant()); var r = Tuple.Create(known, name, path); if (known.Length > 0) lock (programs) { if (programs.Count > 500) programs.Clear(); programs[pid] = r; } return r;
        }
        /// <summary>"adobe photoshop 2026" is Photoshop, whatever the year.</summary>
        static string Unversioned(string s) { s = System.Text.RegularExpressions.Regex.Replace(s, @" \(?(20\d\d|cc|cc 20\d\d|beta)\)?$", ""); return s == "adobe photoshop" ? "photoshop" : s == "adobe after effects" || s == "after effects" ? "afterfx" : s; }
        public static string ProcessName(IntPtr h) { return Program((int)ProcessId(h)).Item1; }
        internal static string NameOf(int pid) { return Program(pid).Item1; }
        internal static string ShownName(IntPtr h) { return Program((int)ProcessId(h)).Item2; }
        public static string ProcessPath(uint pid) { return Program((int)pid).Item3; }
    }
}
