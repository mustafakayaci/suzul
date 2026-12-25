// The desktop as the hands use it, on a Mac: windows, mouse, keys, controls and programs. The members and their meaning are those of src/Windows/Desk*.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public partial class Desk
    {
        public const int ReadLimit = 60000;
        long lastInput = -100000;
        void Touched() { lastInput = Environment.TickCount64; }
        static bool Try(Action work, int ms, Func<bool> cancelled) { try { return Patient.Run(work, ms, cancelled); } catch (InvalidOperationException) { return false; } catch (TimeoutException) { return false; } }

        /// <summary>Changing to another space or out of full screen is a movement that takes its time.</summary>
        public virtual int Patience(int ms) { return ms * 2; }
        public virtual bool UserActive(int ms) { return Native.IdleMs() < ms && Environment.TickCount64 - lastInput > ms; }

        // ---- windows
        public virtual IntPtr Foreground() { return Native.GetForegroundWindow(); }
        public virtual bool Exists(IntPtr h) { return Native.IsWindow(h); }
        public virtual bool Shown(IntPtr h) { return Native.IsWindow(h); }
        public virtual bool Minimized(IntPtr h) { return Native.IsIconic(h); }
        public virtual bool Maximized(IntPtr h) { return Native.IsZoomed(h); }
        public virtual bool Enabled(IntPtr h) { return !Mac.HasSheet(h.ToInt64()); }
        public virtual bool Hung(IntPtr h) { return false; }
        public virtual string Process(IntPtr h) { return Native.ProcessName(h); }
        public virtual string Title(IntPtr h) { return Native.Title(h); }
        public virtual string ClassOf(IntPtr h) { return Native.ClassName(h); }
        public virtual bool Blocked(IntPtr h) { return Safety.IsBlockedWindow(h); }
        public virtual bool IsWeb(IntPtr h) { return Native.IsWebWindow(h); }
        public virtual bool RunsAbove(IntPtr h) { return false; }
        public virtual Rect Bounds(IntPtr h) { return Native.Area(h); }
        public virtual HashSet<IntPtr> ShownWindows() { Native.Stale(); return new HashSet<IntPtr>(Native.TopWindows()); }
        public virtual IntPtr FrontWindow(IntPtr h) { IntPtr f = Native.GetForegroundWindow(); return f != h && Native.BelongsTo(f, h) ? f : h; }
        public virtual string FrontTitle(IntPtr h) { return Native.Title(FrontWindow(h)); }
        public virtual bool TakesLetters(IntPtr h) { return Mac.MenuOpen((int)Native.ProcessId(h)); }
        public virtual string DefaultButton(IntPtr h) { return Mac.DefaultButton(FrontWindow(h).ToInt64()); }
        public virtual bool IsInFront(IntPtr h) { IntPtr f = Native.GetForegroundWindow(); return f != IntPtr.Zero && Native.BelongsTo(f, h) && (f == h || !Safety.IsBlockedWindow(f)); }
        public virtual void Activate(IntPtr h) { Mac.Activate(h.ToInt64()); Native.Stale(); Touched(); }
        public virtual void Show(IntPtr h, int command) { Mac.Show(h.ToInt64(), command); Native.Stale(); }
        public virtual void Close(IntPtr h) { if (!Mac.Close(h.ToInt64())) { Activate(h); Mac.sz_key(Math.Max(0, Mac.sz_key_for('w')) & 0xFF, MacKeys.Command); } Native.Stale(); }
        public virtual void ShowDesktop() { Mac.sz_hide_all(); Native.Stale(); }

        // ---- mouse
        public virtual Point Cursor() { return Mac.Cursor(); }
        public virtual void Move(Point p) { Mac.sz_move(p.X, p.Y); Touched(); var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < 12) { Point c = Mac.Cursor(); if (Math.Abs(c.X - p.X) <= 1 && Math.Abs(c.Y - p.Y) <= 1) break; Thread.SpinWait(200); } }
        public virtual void Nudge(Point p) { Mac.sz_move(p.X > 1 ? p.X - 1 : p.X + 1, p.Y); Mac.sz_move(p.X, p.Y); Touched(); }
        public virtual int DoubleClickMs() { return 500; }
        public virtual bool PopupOpen(IntPtr h) { return Mac.MenuOpen((int)Native.ProcessId(h)); }
        public virtual bool ButtonHeld() { return Mac.ButtonHeld(); }
        public virtual bool ModifierHeld() { return Mac.sz_modifiers() != 0; }
        /// <summary>A click at this point reaches the target or one of its menus and dialogs. The menu bar belongs to the program in front.</summary>
        public virtual bool Reaches(Point p, IntPtr target)
        {
            int pid, layer; IntPtr at = new IntPtr(Mac.WindowAt(p.X, p.Y, out pid, out layer)); int own = (int)Native.ProcessId(target); if (at == target) return true; if (pid != own) return layer == 24 && Native.FrontPid() == own;       // 24: the menu bar
            return layer > 0 || Native.BelongsTo(at, target) && !Safety.IsBlockedWindow(at);
        }
        public virtual void Click(Point at, bool right, int times) { Mac.Click(at.X, at.Y, right, times); Touched(); }
        public virtual void Hold(bool down, Point? at) { Point p = at ?? Mac.Cursor(); Mac.Hold(down, p.X, p.Y); Touched(); }
        public virtual void Wheel(bool sideways, int notches) { for (int i = 0; i < Math.Abs(notches); i++) { int one = notches > 0 ? 3 : -3; Mac.Wheel(sideways ? 0 : one, sideways ? one : 0, false); Thread.Sleep(8); } Touched(); }
        /// <summary>Command with plus and minus is how a Mac zooms.</summary>
        public virtual void ZoomWheel(int notches, Func<bool> go) { for (int i = 0; i < Math.Abs(notches) && go(); i++) { Keys(new ushort[] { 0x11, notches > 0 ? (ushort)0x6B : (ushort)0x6D }); Thread.Sleep(30); } Touched(); }

        // ---- keys
        public virtual bool Text(string s, Func<bool> go)
        {
            for (int i = 0; i < s.Length; i++) { if (!go()) return false; int n = char.IsHighSurrogate(s[i]) && i + 1 < s.Length ? 2 : 1; Mac.Letter(s.Substring(i, n)); i += n - 1; Touched(); Thread.Sleep(4); } return true;
        }
        /// <summary>The whole text at once, where the box of a program takes it. Then macOS does not correct it on the way, as it does with typed words. False when it is not there afterwards: it is typed.</summary>
        public virtual bool Insert(IntPtr h, string s)
        {
            if (s.Length < 2 || s.IndexOf('\t') >= 0 || IsWeb(h)) return false; bool did = false;
            Try(delegate
            {
                var d = Mac.Focus(); if (d == null) return; long id = (long)Mac.Number(d, "id"); string role = Mac.Text(d, "role");
                try
                {
                    if (role != "AXTextArea" && role != "AXTextField" || Mac.Flag(d, "pw") || !Mac.Flag(d, "write") || d.ContainsKey("class") || Mac.Text(d, "dom").Length > 0) return; string before = Mac.Read(id, ReadLimit); if (before == null || !Mac.Insert(id, s)) return; Touched();
                    for (int i = 0; i < 20; i++) { string now = Mac.Read(id, ReadLimit); if (now != null && now != before) { did = true; return; } Thread.Sleep(10); }
                    did = before.Contains(s);        // it stood there already and was replaced by itself
                }
                finally { Mac.Free(id); }
            }, 2500, null); return did;
        }
        public virtual void Keys(IList<ushort> keys) { MacKeys.Press(keys, Native.NameOf(Native.FrontPid())); Touched(); }
        public virtual void SelectAll(IntPtr h) { Keys(new ushort[] { 0x11, 0x41 }); }
        public virtual int KeyFor(char c, IntPtr h) { return MacKeys.For(c); }

        // ---- sound and players
        public virtual bool Mute(bool off, Func<bool> cancelled) { bool ok = false; return Try(delegate { ok = Sound.Mute(off); }, 1000, cancelled) && ok; }
        public virtual bool Volume(int percent, Func<bool> cancelled) { bool ok = false; return Try(delegate { ok = Sound.Set(percent); }, 1000, cancelled) && ok; }
        public virtual PlayerResult Player(bool play, Func<bool> cancelled) { PlayerResult r = PlayerResult.Unknown; Try(delegate { r = Players.Set(play); }, 5000, cancelled); return r; }

        // ---- the control with the cursor
        public virtual FocusInfo Focus(Func<bool> cancelled)
        {
            FocusInfo r = null; Try(delegate
            {
                var d = Mac.Focus(); if (d == null) return; string k = Mac.Text(d, "k"), role = Mac.Text(d, "role"); bool page = Mac.Flag(d, "page"); if (k == "" && !page && Mac.Flag(d, "write")) k = "edit"; if (k == "link" || k == "tab" || k == "check") k = "button";
                r = new FocusInfo { Name = Mac.Text(d, "n"), ClassName = Mac.Text(d, "class"), Id = Mac.Text(d, "dom"), Kind = page ? "edit" : k, IsPassword = Mac.Flag(d, "pw"), OneLine = Mac.Flag(d, "one"), IsPage = page, Source = new AutomationElement((long)Mac.Number(d, "id")) };
            }, 1500, cancelled); return r;
        }
        public virtual FocusInfo ClassicFocus(IntPtr h) { return null; }
        /// <summary>Finder's "Go to the folder" takes any path, but starts nothing.</summary>
        public virtual bool IsCommandBox(IntPtr h, string name, AutomationElement box, Func<bool> cancelled) { return false; }
        public virtual bool IsFolder(string path) { bool yes = false; string p = (path ?? "").Trim().Trim('"'); if (p.StartsWith("~/", StringComparison.Ordinal)) p = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + p.Substring(1); if (!p.StartsWith("/", StringComparison.Ordinal)) return false; Try(delegate { yes = Directory.Exists(p); }, 1500, null); return yes; }

        // ---- one control
        static long Id(UiElement e) { return e == null || e.Source == null ? 0 : e.Source.Id; }
        public virtual Rect? Now(UiElement e, string wanted, int worst, Func<bool> cancelled)
        {
            Rect r = Rect.Empty; string name = null; bool there = false, enabled; if (!Try(delegate { there = Eyes.Refresh(e, out r, out name, out enabled); }, 1500, cancelled) || !there) return null; string norm = TextTools.Norm(name);
            return norm == e.Norm || e.Kind == "edit" || e.Kind == "combo" || e.Kind == "text" || NameMatch.RankOf(name, norm, NameMatch.Query(wanted)) <= worst ? r : (Rect?)null;
        }
        public virtual string Covering(UiElement e, Point p, Func<bool> cancelled) { string s = null; Try(delegate { s = Mac.Covering(Id(e), p.X, p.Y); }, 1200, cancelled); return s != null && TextTools.Norm(s) == e.Norm ? null : s; }
        public virtual string AccessKey(UiElement e, Func<bool> cancelled) { return ""; }
        public virtual List<string> TextsNear(AutomationElement e, Func<bool> cancelled) { var l = new List<string>(); if (e != null) Try(delegate { l = Mac.TextsNear(e.Id); }, 1000, cancelled); return l; }
        public virtual List<string> Around(UiElement e, Func<bool> cancelled) { var l = new List<string>(); if (Id(e) != 0) Try(delegate { l = Mac.Around(Id(e)); }, 1000, cancelled); return l; }
        public virtual string State(UiElement e, Func<bool> cancelled) { string s = null; if (Id(e) != 0) Try(delegate { s = Mac.State(Id(e)); }, 800, cancelled); return s; }
        public virtual PressResult Press(UiElement e, bool twice, IntPtr target, Func<bool> cancelled)
        {
            if (Id(e) == 0) return PressResult.No; int r = 0; bool finished = Try(delegate { r = Mac.Press(Id(e), twice); }, 2000, cancelled); return !finished || r == 2 ? PressResult.Pending : r == 1 ? PressResult.Pressed : PressResult.No;
        }
        static readonly Regex RichEditor = new Regex(@"editor|editable|prosemirror|tiptap|lexical|slate|copyable-text|(^|[\s_\-])(ql|cke?|mce|tox|draft)[\-_]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public virtual bool SetValue(UiElement e, string text, bool web, Func<bool> cancelled) { if (web || Id(e) == 0) return false; bool did = false; Try(delegate { string was = Mac.Read(Id(e), 4000); if (was != null && was.IndexOf('\n') >= 0) return; did = Mac.Write(Id(e), text) && Mac.Read(Id(e), 60000) == text; }, 2500, cancelled); return did; }        // pages show a text that was set from outside and send nothing
        public virtual bool SetFocus(UiElement e, Func<bool> cancelled) { bool ok = false; return Id(e) != 0 && Try(delegate { ok = Mac.TakeFocus(Id(e)); }, 1500, cancelled) && ok; }
        public virtual bool HasCursor(UiElement e, Func<bool> cancelled)
        {
            bool there = true; if (Id(e) == 0) return true; Try(delegate { var d = Mac.Focus(); if (d == null) return; long f = (long)Mac.Number(d, "id"); try { if (Mac.Same(f, Id(e))) return; double w = Mac.Number(d, "w"), h = Mac.Number(d, "h"); Rect box = e.Bounds; if (w <= 0 || h <= 0 || box.IsEmpty) return; box.Inflate(4, 4); there = box.Contains(new Point(Mac.Number(d, "x") + w / 2, Mac.Number(d, "y") + h / 2)); } finally { Mac.Free(f); } }, 1200, cancelled); return there;
        }
        public virtual string Read(AutomationElement e, Func<bool> cancelled) { string s = null; if (e != null && e.Id != 0) Try(delegate { s = Mac.Read(e.Id, ReadLimit); }, 1200, cancelled); return s; }
        public virtual string BeforeCursor(AutomationElement e, int n, Func<bool> cancelled) { string s = null; if (e != null && e.Id != 0) Try(delegate { s = Mac.BeforeCursor(e.Id, n); }, 1200, cancelled); return s; }
        public virtual bool ScrollQuiet(IntPtr h, bool sideways, int notches, Func<bool> cancelled) { return false; }

        // ---- the selection and the clipboard
        public virtual SelectedText Selected(IntPtr h, Func<bool> cancelled) { return Selection.Read(h, 700, cancelled); }
        public virtual bool NothingSelected(IntPtr h) { string s; bool locked; return Mac.Selected((int)Native.ProcessId(h), out s, out locked) == 1 && !IsWeb(h); }
        public virtual SelectedText CopySelected() { return ClipboardWork.Copy(delegate { Keys(new ushort[] { 0x11, 0x43 }); }, Patience(600)); }
        public virtual string ClipboardText(out string problem) { return ClipboardWork.Peek(out problem); }
        public virtual bool PasteText(string text, Func<bool?> arrived, Func<bool> cancelled, out bool taken)
        {
            taken = false; int kept = Mac.sz_clip_keep(); if (kept == 0) return false; ClipboardWork.Begin();
            try
            {
                if (!Mac.ClipSet(text, true)) return false; int ours = Mac.sz_clip_count(); Thread.Sleep(20); Keys(new ushort[] { 0x11, 0x56 }); var sw = Stopwatch.StartNew(); bool blind = false; taken = true;
                // Nobody tells when a program has fetched the text. Where it can be read, it counts once it is there; else there is a time that is enough.
                while (sw.ElapsedMilliseconds < (blind ? 600 : 1500)) { Thread.Sleep(25); bool? seen = arrived(); if (seen == true && sw.ElapsedMilliseconds >= 80) break; blind = seen == null; if (cancelled() && sw.ElapsedMilliseconds > 300) break; }
                if (Mac.sz_clip_count() != ours) { Mac.ClipBack(kept, false); kept = 0; }        // the user copied something meanwhile, and that is what counts
                return true;
            }
            finally { if (kept != 0) Mac.ClipBack(kept, true); ClipboardWork.End(); }
        }
        public virtual bool IsFormField(FocusInfo f, Func<bool> cancelled) { return f != null && f.OneLine && !RichEditor.IsMatch(f.ClassName ?? ""); }
        public virtual bool IsLocked(FocusInfo f, Func<bool> cancelled) { return f != null && f.IsPage; }

        // ---- the menu bar
        public virtual MenuEntry FindMenu(IntPtr h, string[] path) { MenuEntry m = null; Try(delegate { var d = Mac.Menu((int)Native.ProcessId(h), path); if (d == null) return; string p = Mac.Text(d, "path"); m = new MenuEntry { Path = p, Leaf = p.Substring(p.LastIndexOf('>') + 1).Trim(), Grey = Mac.Flag(d, "grey"), Menu = new IntPtr((long)Mac.Number(d, "id")) }; }, 3000, null); return m; }
        public virtual void GiveMenu(IntPtr h, MenuEntry e) { Try(delegate { Mac.Press(e.Menu.ToInt64(), false); }, 2000, null); Mac.Free(e.Menu.ToInt64()); Touched(); }

        // ---- programs and addresses
        // The pages of the Windows settings that people ask for, and where the same things are on a Mac.
        static readonly Dictionary<string, string> pages = Pages("display=Displays-Settings.extension|nightlight=Displays-Settings.extension|bluetooth=BluetoothSettings|network-wifi=wifi-settings-extension|network-status=Network-Settings.extension|network-vpn=NetworkExtensionSettingsUI.NESettingsUIExtension|network-airplanemode=wifi-settings-extension|network-proxy=Network-Settings.extension|network-mobilehotspot=Sharing-Settings.extension|sound=Sound-Settings.extension|windowsupdate=Software-Update-Settings.extension|" +
            "personalization-background=Wallpaper-Settings.extension|personalization=Appearance-Settings.extension|themes=Appearance-Settings.extension|colors=Appearance-Settings.extension|lockscreen=Lock-Screen-Settings.extension|taskbar=Desktop-Settings.extension|powersleep=Battery-Settings.extension|appsfeatures=LoginItems-Settings.extension|defaultapps=Desktop-Settings.extension|startupapps=LoginItems-Settings.extension|printers=Print-Scan-Settings.extension|regionlanguage=Localization-Settings.extension|dateandtime=Date-Time-Settings.extension|" +
            "privacy-microphone=settings.PrivacySecurity.extension?Privacy_Microphone|privacy-webcam=settings.PrivacySecurity.extension?Privacy_Camera|privacy=settings.PrivacySecurity.extension|mousetouchpad=Mouse-Settings.extension|devices-touchpad=Trackpad-Settings.extension|typing=Keyboard-Settings.extension|notifications=Notifications-Settings.extension|storagesense=settings.Storage|about=SystemProfiler.AboutExtension|signinoptions=Touch-ID-Settings.extension|yourinfo=systempreferences.AppleIDSettings|easeofaccess=Accessibility-Settings.extension|gaming-gamemode=Game-Center-Settings.extension|multitasking=Desktop-Settings.extension|project=Displays-Settings.extension|speech=Siri-Settings.extension");
        static Dictionary<string, string> Pages(string s) { var d = new Dictionary<string, string>(); foreach (string p in s.Split('|')) { int i = p.IndexOf('='); d[p.Substring(0, i)] = "x-apple.systempreferences:com.apple." + p.Substring(i + 1); } return d; }
        public virtual void OpenAddress(string address)
        {
            if (address.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)) { string p; if (!pages.TryGetValue(address.Substring(12).ToLowerInvariant(), out p)) { OpenApp("/System/Applications/System Settings.app"); return; } address = p; } if (!Mac.Open(address)) throw new System.ComponentModel.Win32Exception("macOS could not open this");
        }
        public virtual void OpenApp(string id) { if (!Mac.OpenProgram(id)) throw new System.ComponentModel.Win32Exception("macOS could not open this program"); }
        /// <summary>Every program by the name the user sees and by the one of its file. The three that Windows people call otherwise have those names as well.</summary>
        public virtual List<AppEntry> ReadApps()
        {
            var l = new List<AppEntry>(); foreach (var d in Mac.Programs()) { string path = Mac.Text(d, "path"), name = Mac.Text(d, "name"), file = Mac.Text(d, "file"); if (name.Length == 0 || path.Length == 0) continue; l.Add(new AppEntry { Name = name, Id = path }); if (TextTools.Norm(file) != TextTools.Norm(name)) l.Add(new AppEntry { Name = file, Id = path }); }
            foreach (var also in Eyes.OtherNames) { AppEntry a = l.Find(x => x.Id.EndsWith("/" + also.Value[0] + ".app", StringComparison.OrdinalIgnoreCase)); if (a != null) foreach (string n in also.Value.Skip(1)) if (!l.Exists(x => TextTools.Norm(x.Name) == TextTools.Norm(n))) l.Add(new AppEntry { Name = n, Id = a.Id }); } return l;
        }
    }
}
