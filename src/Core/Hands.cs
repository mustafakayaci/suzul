using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    // ---------------------------------------------------------------- reading a plan

    public sealed class PlanException : Exception { public PlanException(string message) : base(message) { } }

    public sealed class KeyStroke
    {
        public List<ushort> Keys = new List<ushort>();
        public int Times = 1;
        public bool Media;                       // volume and player keys: need no window
        public string State;                     // mute, unmute, volume, pause or play: a state to reach, however it is now
        public int Level;                        // of the volume, in percent
        public char Sign;                        // a character whose key depends on the keyboard layout
        public bool Has(ushort vk) { return Keys.Contains(vk); }
    }

    public sealed class PlanStep
    {
        public string Op, Arg = "", Raw = "";
        public int Line;
        public string Name, Second;              // click/point: name; drag: from and to; type: field and text
        public List<string> Path;                // drag: every point, when all of them are positions
        public KeyStroke Stroke;
        public int Amount;
        public bool More;                        // say, answer: the next step talks as well, so both are one text
    }

    /// <summary>Text to steps. The whole plan is checked before the first step runs, so a typing mistake never leaves half a job.</summary>
    public static class PlanParser
    {
        static readonly HashSet<string> Named = new HashSet<string>(new[] { "open", "target", "click", "double", "right", "hover", "on", "off", "wait", "close", "note", "say", "answer", "numbers", "point", "box", "circle", "drag", "type", "key", "scroll", "window", "read", "replace", "paste", "arrange", "remind", "dictation", "system", "later", "watch", "menu" });
        static readonly HashSet<string> Bare = new HashSet<string>(new[] { "clear", "look", "done" });
        const string Steps = "open, target, click, double, right, hover, on, off, drag, type, key, menu, scroll, wait, window, arrange, close, remind, later, watch, system, dictation, point, box, circle, note, clear, say, answer, numbers, read, replace, paste, look, done";
        public const int MostPoints = 200;       // of one stroke
        static readonly Dictionary<string, ushort> KeyNames = new Dictionary<string, ushort> {
            { "ctrl", 0x11 }, { "control", 0x11 }, { "shift", 0x10 }, { "alt", 0x12 }, { "enter", 0x0D }, { "return", 0x0D }, { "tab", 9 }, { "esc", 0x1B }, { "escape", 0x1B }, { "space", 0x20 },
            { "backspace", 8 }, { "delete", 0x2E }, { "del", 0x2E }, { "insert", 0x2D }, { "home", 0x24 }, { "end", 0x23 }, { "pageup", 0x21 }, { "pgup", 0x21 }, { "pagedown", 0x22 }, { "pgdn", 0x22 },
            { "up", 0x26 }, { "down", 0x28 }, { "left", 0x25 }, { "right", 0x27 }, { "arrowup", 0x26 }, { "arrowdown", 0x28 }, { "arrowleft", 0x25 }, { "arrowright", 0x27 }, { "menu", 0x5D }, { "printscreen", 0x2C } };
        static readonly Dictionary<string, ushort> MediaNames = new Dictionary<string, ushort> { { "volumeup", 0xAF }, { "volumedown", 0xAE }, { "mute", 0xAD }, { "volumemute", 0xAD }, { "playpause", 0xB3 }, { "next", 0xB0 }, { "previous", 0xB1 } };
        static readonly Regex Spot = new Regex(@"^@\s*(-?\d+(?:\.\d+)?)\s*[,; ]\s*(-?\d+(?:\.\d+)?)$", RegexOptions.CultureInvariant);

        public static List<PlanStep> Parse(string plan)
        {
            var steps = new List<PlanStep>(); int number = 0;
            foreach (string line in (plan ?? "").Replace("\r", "").Split('\n'))
            {
                number++; string s = line.Trim();
                if (s.Length == 0 || s[0] == '#' || s.StartsWith("```", StringComparison.Ordinal)) continue;
                int colon = s.IndexOf(':');
                var p = new PlanStep { Raw = s, Line = number, Op = (colon < 0 ? s : s.Substring(0, colon)).Trim().ToLowerInvariant() };
                if (colon >= 0) p.Arg = s.Substring(colon + 1).Trim();
                if (Bare.Contains(p.Op)) { steps.Add(p); if (p.Op != "clear") break; continue; }     // nothing after look or done runs
                if (!Named.Contains(p.Op)) throw new PlanException("Line " + number + ": unknown step '" + (p.Op.Length > 40 ? p.Op.Substring(0, 40) : p.Op) + "'; the steps are " + Steps);
                if (p.Arg.Length == 0) throw new PlanException("Line " + number + ": '" + p.Op + ":' needs something after the colon");
                if (p.Op == "type" || p.Op == "replace") p.Arg = TrimStart1(line.Substring(line.IndexOf(':') + 1));       // spaces in the text count
                try { Fill(p); } catch (PlanException e) { throw new PlanException("Line " + number + ": " + e.Message); }
                steps.Add(p); if (p.Op == "read") break;                                             // the rest of the plan depends on what is read
            }
            for (int i = 1; i < steps.Count; i++) steps[i - 1].More = Talks(steps[i - 1]) && Talks(steps[i]);
            return steps;
        }

        static bool Talks(PlanStep p) { return p.Op == "say" || p.Op == "answer"; }
        static readonly Regex Badge = new Regex(@"^#\s*(\d{1,2})$", RegexOptions.CultureInvariant);
        /// <summary>"#5": the control that carries this number on the screen.</summary>
        public static bool TryNumber(string s, out int number) { Match m = Badge.Match(s ?? ""); number = m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0; return m.Success; }

        static void Fill(PlanStep p)
        {
            Match m;
            switch (p.Op)
            {
                case "type":
                    m = Regex.Match(p.Arg, @"^\s*\[(.+?)\]\s*=\s?(.*)$", RegexOptions.Singleline);
                    if (m.Success) p.Name = NoMark(m.Groups[1].Value.Trim());
                    p.Second = Unescape(m.Success ? m.Groups[2].Value : p.Arg);
                    if (p.Second.Length == 0 && p.Name == null) throw new PlanException("nothing to type");
                    break;
                case "key": p.Stroke = ParseKey(p.Arg); break;
                case "replace": p.Second = Unescape(p.Arg); if (p.Second.Trim().Length == 0) throw new PlanException("replace needs the new text; to remove the selection use key: backspace"); break;
                case "read":
                    m = Regex.Match(p.Arg, @"^\[(.+)\]$"); string what = TextTools.Norm(p.Arg); p.Name = m.Success ? "box" : what == "selection" || what == "clipboard" ? what : "box"; p.Second = NoMark(m.Success ? m.Groups[1].Value.Trim() : p.Arg); break;
                case "drag":
                    string[] all = p.Arg.Split('>').Select(delegate(string x) { return x.Trim(); }).ToArray();
                    if (all.All(IsSpot) && all.Length > 1)
                    {
                        if (all.Length > MostPoints) throw new PlanException("one drag has at most " + MostPoints + " points; use several drag lines");
                        p.Path = all.ToList(); p.Name = all[0]; p.Second = all[all.Length - 1]; break;
                    }
                    // Names may contain '>', so the split needs spaces around it unless there is only one.
                    string[] two = p.Arg.Split(new[] { " > " }, StringSplitOptions.None); if (two.Length != 2) two = p.Arg.Split('>');
                    if (two.Length != 2 || two[0].Trim().Length == 0 || two[1].Trim().Length == 0) 
                    {
                        foreach (string x in all) CheckSpot(x);
                        throw new PlanException("drag needs 'A > B'; with more than two places all of them must be positions, '@x,y > @x,y > @x,y'");
                    }
                    p.Name = NoMark(two[0].Trim()); p.Second = NoMark(two[1].Trim()); CheckSpot(p.Name); CheckSpot(p.Second); break;
                case "point": case "box": case "circle":
                    int bar = p.Arg.IndexOf('|'); p.Name = (bar < 0 ? p.Arg : p.Arg.Substring(0, bar)).Trim(); p.Second = bar < 0 ? "" : Unescape(p.Arg.Substring(bar + 1).Trim()); p.Name = NoMark(p.Name);
                    if (p.Name.Length == 0) throw new PlanException(p.Op + " needs a name before the '|'");
                    CheckSpot(p.Name); break;
                case "scroll":
                    m = Regex.Match(p.Arg.ToLowerInvariant(), @"^(up|down|left|right)(?:\s+x?(\d{1,3}))?$");
                    if (!m.Success) throw new PlanException("scroll needs up, down, left or right and an amount from 1 to 30");
                    p.Name = m.Groups[1].Value; p.Amount = m.Groups[2].Success ? int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) : 5;
                    if (p.Amount < 1 || p.Amount > 30) throw new PlanException("the scroll amount must be 1 to 30");
                    break;
                case "window":
                    p.Name = p.Arg.ToLowerInvariant();
                    if (p.Name != "minimize" && p.Name != "maximize" && p.Name != "restore" && p.Name != "front" && p.Name != "desktop" && !Layout.Knows(p.Name)) throw new PlanException("window needs minimize, maximize, restore, front, desktop, left, right, top, bottom, next-screen, on-top, normal, all or back");
                    break;
                case "arrange": p.Name = p.Arg; int apart = p.Arg.Split('|').Count(delegate(string x) { return x.Trim().Length > 0; }); if (apart < 2 || apart > 4 || apart != p.Arg.Split('|').Length) throw new PlanException("arrange needs two to four programs, 'A | B'"); break;
                case "remind": case "later": case "watch": p.Name = p.Arg; break;
                case "system": p.Name = Instant.Check(p.Arg); break;
                case "menu": p.Name = p.Arg; Hands.MenuPaths(p.Arg); break;
                case "paste": p.Name = p.Arg; if (!SavedTexts.IsTicket(p.Arg) && !CopyHistory.Knows(p.Arg)) throw new PlanException("paste needs previous, previous 2, link, mail, phone, number, address or a number of the list; for what is on the clipboard now use key: ctrl+v"); break;
                case "dictation": p.Name = p.Arg.ToLowerInvariant(); if (p.Name != "start" && p.Name != "stop") throw new PlanException("dictation needs start or stop"); break;
                case "say": case "note": case "answer": p.Name = Unescape(p.Arg); break;
                case "numbers": p.Name = p.Arg.ToLowerInvariant(); if (p.Name != "show" && p.Name != "hide") throw new PlanException("numbers needs show or hide"); break;
                case "on": case "off":
                    p.Name = NoMark(p.Arg); if (p.Name[0] == '@' && IsSpot(p.Name)) throw new PlanException(p.Op + " needs the name of a switch, not a position"); break;
                case "open": case "target": case "close": p.Name = p.Arg; break;
                default: p.Name = NoMark(p.Arg); if (p.Op == "click" || p.Op == "double" || p.Op == "right" || p.Op == "hover") CheckSpot(p.Name); break;
            }
        }

        static string TrimStart1(string s) { return s.Length > 0 && s[0] == ' ' ? s.Substring(1) : s; }
        /// <summary>\n becomes a new line; \\n stays the two characters \n. In a path such as C:\Users\new.txt it stays as well: nobody means Enter there.</summary>
        static string Unescape(string s)
        {
            return Regex.Replace(s, @"\\\\n|\\n", delegate(Match m)
            {
                string rest = s.Substring(m.Index + m.Length), word = Regex.Match(s.Substring(0, m.Index), @"[^\s""']*$").Value;
                if (m.Length == 3) return word.Length == 0 && Regex.IsMatch(rest, @"^[\w.\-$]*\\\w") ? m.Value : "\\n";      // \\nas\film is a network folder
                if (rest.Length == 0 || PathStart.IsMatch(rest) || Regex.IsMatch(word, @"\.(txt|docx?|xlsx?|pptx?|pdf|png|jpe?g|csv|md|zip|html?|json|exe|mp[34])$", RegexOptions.IgnoreCase)) return "\n";         // the end, the next path, or after a file name
                return PathStart.IsMatch(word) || PathStart.IsMatch(s) ? m.Value : "\n";
            });
        }
        static readonly Regex PathStart = new Regex(@"^[""']?([A-Za-z]:\\|\\\\\w|%\w+%\\)", RegexOptions.CultureInvariant);

        /// <summary>"[on] Bluetooth" from the list of elements is the switch "Bluetooth", "[edit] Ara" the text box "Ara".</summary>
        static string NoMark(string s) { return s.Length > 5 && s[0] == '[' && Regex.IsMatch(s, @"^\[(on|off|edit)\] \S") ? s.Substring(s.IndexOf(']') + 1).Trim() : s; }
        static bool IsSpot(string s) { double x, y; return TrySpot(s, out x, out y); }
        static void CheckSpot(string s) { double x, y; if (Regex.IsMatch(s, @"^@\s*-?\d") && !TrySpot(s, out x, out y)) throw new PlanException("'" + s + "' is not a position; write @x,y"); }
        /// <summary>"@x,y" in picture coordinates.</summary>
        public static bool TrySpot(string s, out double x, out double y)
        {
            Match m = Spot.Match(s ?? ""); x = y = 0; if (!m.Success) return false;
            x = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); y = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture); return true;
        }

        public static KeyStroke ParseKey(string text)
        {
            var r = new KeyStroke(); string a = text.Trim().ToLowerInvariant();
            Match times = Regex.Match(a, @"^(.+?)\s+x\s*(\d{1,3})$");
            if (times.Success) { a = times.Groups[1].Value; r.Times = int.Parse(times.Groups[2].Value, CultureInfo.InvariantCulture); if (r.Times < 1 || r.Times > 100) throw new PlanException("a key can be repeated 1 to 100 times"); }
            Match level = Regex.Match(a, @"^volume\s*%?\s*(\d{1,4})\s*%?$");
            if (level.Success || a == "volume")
            {
                r.Level = level.Success ? int.Parse(level.Groups[1].Value, CultureInfo.InvariantCulture) : -1; if (r.Level < 0 || r.Level > 100) throw new PlanException("the volume needs a level from 0 to 100, such as 'key: volume 50'");
                r.State = "volume"; r.Media = true; r.Times = 1; return r;
            }
            a = a.Replace(" ", ""); if (a == "volumemute") a = "mute";
            if (a == "mute" || a == "unmute" || a == "pause" || a == "play") { r.State = a; r.Media = true; r.Times = 1; return r; }
            var parts = new List<string>();
            if (a == "+") parts.Add("+");
            else if (a.EndsWith("++", StringComparison.Ordinal)) { parts.AddRange(a.Substring(0, a.Length - 2).Split('+')); parts.Add("+"); }
            else parts.AddRange(a.Split('+'));
            foreach (string k in parts)
            {
                ushort v; int f;
                if (k == "win" || k == "windows" || k == "lwin" || k == "rwin" || k == "meta" || k == "super" || k == "cmd") throw new PlanException("the Windows key is not allowed");
                if (r.Sign != 0) throw new PlanException("'" + text + "': only one key after ctrl, shift and alt");
                if (KeyNames.TryGetValue(k, out v)) Add(r, v);
                else if (MediaNames.TryGetValue(k, out v)) { Add(r, v); r.Media = true; }
                else if (k.Length > 1 && k[0] == 'f' && int.TryParse(k.Substring(1), NumberStyles.None, CultureInfo.InvariantCulture, out f) && f >= 1 && f <= 12) Add(r, (ushort)(0x6F + f));
                else if (k.Length == 1 && ((k[0] >= 'a' && k[0] <= 'z') || (k[0] >= '0' && k[0] <= '9'))) Add(r, char.ToUpperInvariant(k[0]));     // shortcuts go by key, not by letter
                else if (k.Length == 1) r.Sign = k[0];
                else throw new PlanException("unknown key '" + k + "'");
            }
            if (r.Media && r.Keys.Count > 1) throw new PlanException("volume and player keys are pressed alone");
            if (r.Has(0x11) && r.Has(0x12) && r.Has(0x2E)) throw new PlanException("ctrl+alt+delete is not possible");
            // Modifiers go down first, whatever the order in the text.
            r.Keys = r.Keys.OrderBy(delegate(ushort k) { return k == 0x11 ? 0 : k == 0x12 ? 1 : k == 0x10 ? 2 : 3; }).ToList();
            return r;
        }
        static void Add(KeyStroke r, ushort v) { if (r.Keys.Contains(v)) throw new PlanException("the same key twice"); r.Keys.Add(v); }
    }

    // ---------------------------------------------------------------- the desktop

    /// <summary>Kind: edit, combo, button, menu, item, or "" for anything else. OneLine: a classic edit control without line breaks.</summary>
    public sealed class FocusInfo { public string Name = "", ClassName = "", Id = "", Kind = ""; public bool IsPassword, OneLine; public AutomationElement Source; }
    public enum PressResult { No, Pressed, Pending }   // Pending: accepted, the program is still busy with it (it opened a dialog)

    /// <summary>Everything that changes or asks the real desktop. The tests put a pretend one in its place.</summary>
    public partial class Desk
    {
        public const int ReadLimit = 60000;      // characters of a box that are read back
        long lastInput = -100000;
        /// <summary>How long to wait for the desktop to react; the tests shorten it.</summary>
        public virtual int Patience(int ms) { return ms; }
        void Touched() { lastInput = Environment.TickCount; }
        /// <summary>The user used mouse or keyboard within the last ms, as far as it was not us.</summary>
        public virtual bool UserActive(int ms) { return Native.IdleMs() < ms && unchecked(Environment.TickCount - (int)lastInput) > ms; }

        public virtual IntPtr Foreground() { return Native.GetForegroundWindow(); }
        public virtual bool Exists(IntPtr h) { return Native.IsWindow(h); }
        public virtual bool Shown(IntPtr h) { return Native.IsWindow(h) && Native.Shown(h); }
        public virtual bool Minimized(IntPtr h) { return Native.IsIconic(h); }
        public virtual bool Maximized(IntPtr h) { return Native.IsZoomed(h); }
        public virtual bool Enabled(IntPtr h) { return Native.IsWindowEnabled(h); }
        public virtual bool Hung(IntPtr h) { return Native.IsHungAppWindow(h); }
        public virtual string Process(IntPtr h) { return Native.ProcessName(h); }
        public virtual string Title(IntPtr h) { return Native.Title(h); }
        /// <summary>Private: the window itself, or a dialog of it that asks for a PIN or password.</summary>
        public virtual bool Blocked(IntPtr h)
        {
            return Safety.IsBlockedWindow(h) || Native.TopWindows().Any(delegate(IntPtr d) { return d != h && Native.IsWindowVisible(d) && Native.BelongsTo(d, h) && Safety.IsBlockedWindow(d); });
        }
        /// <summary>The program is drawn by a browser engine.</summary>
        public virtual bool IsWeb(IntPtr h) { return Native.IsWebWindow(h); }
        public virtual bool RunsAbove(IntPtr h) { return Native.InputIsBlocked(h); }
        public virtual Rect Bounds(IntPtr h) { Native.RECT r = Native.VisibleBounds(h); return new Rect(r.Left, r.Top, Math.Max(0, r.Width), Math.Max(0, r.Height)); }
        public virtual HashSet<IntPtr> ShownWindows() { return new HashSet<IntPtr>(Native.TopWindows().Where(Native.Shown)); }
        /// <summary>The window that a click on the target should reach: a dialog of it when one is open.</summary>
        public virtual IntPtr FrontWindow(IntPtr h) { IntPtr p = Native.GetLastActivePopup(h); return p != IntPtr.Zero && p != h && Native.IsWindowVisible(p) ? p : h; }
        public virtual string FrontTitle(IntPtr h) { return Native.Title(FrontWindow(h)); }
        /// <summary>A dialog or a menu is open, where single letters press buttons.</summary>
        public virtual bool TakesLetters(IntPtr h) { IntPtr f = FrontWindow(h); return f != h || Native.ClassName(h) == "#32770" || Native.MenuOpen(h); }
        /// <summary>The button of an open classic dialog that Enter presses from any box in it; "" when there is none.</summary>
        public virtual string DefaultButton(IntPtr h) { return Native.DefaultButton(FrontWindow(h)); }
        public virtual bool IsInFront(IntPtr h) { IntPtr f = Native.GetForegroundWindow(); return f != IntPtr.Zero && Native.BelongsTo(f, h) && (f == h || !Safety.IsBlockedWindow(f)); }
        public virtual void Activate(IntPtr h) { IntPtr p = Native.GetLastActivePopup(h); Native.Activate(p != IntPtr.Zero && Native.IsWindowVisible(p) ? p : h); Touched(); }
        public virtual void Show(IntPtr h, int command) { Native.ShowWindowAsync(h, command); }
        public virtual void Close(IntPtr h) { Native.Post(h, Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero); }

        public virtual Point Cursor() { Native.POINT p = Native.Cursor(); return new Point(p.X, p.Y); }
        /// <summary>Real mouse input, not just another pointer position: Paint and others draw only what arrives as input, and some notice a pointer that was merely set too late for the first press.</summary>
        public virtual void Move(Point p)
        {
            Native.Send(new[] { Native.MouseAt((int)p.X, (int)p.Y) }); Touched();
            // Input arrives a moment later; whoever compares the pointer with this place must not take that for the user's hand.
            var sw = Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < 12) { var c = Native.Cursor(); if (Math.Abs(c.X - p.X) <= 1 && Math.Abs(c.Y - p.Y) <= 1) break; Thread.SpinWait(200); }
        }
        /// <summary>The program gets a movement from the mouse itself, one pixel away and back. Setting the pointer's position alone is not noticed by every program.</summary>
        public virtual void Nudge(Point p) { Native.Send(new[] { Native.MouseAt((int)p.X + ((int)p.X > Native.VirtualScreen().Left ? -1 : 1), (int)p.Y), Native.MouseAt((int)p.X, (int)p.Y) }); Touched(); }
        /// <summary>Windows takes a second press within this time at the same place for a double click.</summary>
        public virtual int DoubleClickMs() { return (int)Native.GetDoubleClickTime(); }
        /// <summary>A menu or flyout is open; the next press outside only closes it.</summary>
        public virtual bool PopupOpen(IntPtr h) { return Native.PopupOpen(h); }
        public virtual bool ButtonHeld() { return Native.IsDown(1) || Native.IsDown(2) || Native.IsDown(4); }
        public virtual bool ModifierHeld() { return Native.IsDown(0x10) || Native.IsDown(0x11) || Native.IsDown(0x12) || Native.IsDown(0x5B) || Native.IsDown(0x5C); }

        /// <summary>A click at this point reaches the target or one of its menus and dialogs.</summary>
        public virtual bool Reaches(Point p, IntPtr target)
        {
            IntPtr h = Native.WindowAt((int)p.X, (int)p.Y); if (h == IntPtr.Zero) return false;
            IntPtr root = Native.Root(h);
            if (root == target) return true;
            if (Safety.IsBlockedWindow(root)) return false;
            if (Native.BelongsTo(root, target)) return true;
            uint pid = Native.ProcessId(root);
            return Native.Title(root).Length == 0 && Native.ClassName(root) != "Shell_TrayWnd" && Native.ClassName(root) != "WorkerW" && (pid == Native.ProcessId(target) || pid == Native.ProcessId(Native.ProgramWindow(target)));
        }

        /// <summary>Moving there and pressing go in as one piece, so no movement of the user's hand comes between them.</summary>
        public virtual void Click(Point at, bool right, int times)
        {
            uint down = right ? 8u : 2u, up = right ? 16u : 4u; var l = new List<Native.INPUT> { Native.MouseAt((int)at.X, (int)at.Y) };
            if (Native.GetSystemMetrics(23) != 0) { uint d = down; down = right ? 2u : 8u; up = d == 8u ? 4u : 16u; }        // left-handed mouse: Windows swaps injected buttons too
            for (int i = 0; i < times; i++) { l.Add(Native.Mouse(down, 0)); l.Add(Native.Mouse(up, 0)); }
            Native.Send(l); Touched();
        }
        /// <summary>at: null leaves the pointer where it is.</summary>
        public virtual void Hold(bool down, Point? at)
        {
            bool swapped = Native.GetSystemMetrics(23) != 0; var l = new List<Native.INPUT>(); if (at != null) l.Add(Native.MouseAt((int)at.Value.X, (int)at.Value.Y));
            l.Add(Native.Mouse(down ? (swapped ? 8u : 2u) : (swapped ? 16u : 4u), 0)); Native.Send(l); Touched();
        }
        public virtual void Wheel(bool sideways, int notches)       // positive: up or right
        {
            for (int i = 0; i < Math.Abs(notches); i++) { Native.Send(new[] { Native.Mouse(sideways ? 0x1000u : 0x800u, notches > 0 ? 120 : -120) }); Thread.Sleep(4); }
            Touched();
        }

        /// <summary>No line breaks. go is asked before every letter; false when it stopped the typing.</summary>
        public virtual bool Text(string s, Func<bool> go)
        {
            // One letter at a time with a breath in between: some programs repeat or drop letters that arrive in a heap.
            Native.timeBeginPeriod(1);
            try
            {
                for (int i = 0; i < s.Length; i++)
                {
                    if (!go()) return false;
                    var l = new List<Native.INPUT>(4) { Native.Letter(s[i], false), Native.Letter(s[i], true) };
                    if (char.IsHighSurrogate(s[i]) && i + 1 < s.Length) { i++; l.Add(Native.Letter(s[i], false)); l.Add(Native.Letter(s[i], true)); }
                    Native.Send(l); Touched(); Thread.Sleep(1);
                }
                return true;
            }
            finally { Native.timeEndPeriod(1); }
        }
        /// <summary>Whole text in one go where the program has a classic text control; false: type it.</summary>
        public virtual bool Insert(IntPtr h, string s) { bool ok = Native.InsertText(h, s); if (ok) Touched(); return ok; }
        public virtual void Keys(IList<ushort> keys)
        {
            var l = new List<Native.INPUT>();
            foreach (ushort k in keys) l.Add(Native.Key(k, false));
            for (int i = keys.Count - 1; i >= 0; i--) l.Add(Native.Key(keys[i], true));
            Native.Send(l); Touched();
        }
        /// <summary>Marks the whole content of the box with the cursor; the next text replaces it.</summary>
        public virtual void SelectAll(IntPtr h)
        {
            IntPtr f = Native.FocusWindow(Native.GetForegroundWindow());
            if (f == IntPtr.Zero || Native.ClassName(f) != "Edit" || !Native.SelectAll(f)) Keys(new ushort[] { 0x11, 0x41 });
        }
        public virtual int KeyFor(char c, IntPtr h) { return Native.KeyFor(c, h); }
        /// <summary>The wheel with Ctrl held, over the pointer: zoom in Office. Ctrl goes down and up within each notch, so it can never stay held. go is asked before every notch.</summary>
        public virtual void ZoomWheel(int notches, Func<bool> go)
        {
            for (int i = 0; i < Math.Abs(notches); i++) { if (i > 0) Thread.Sleep(15); if (!go()) break; Native.Send(new[] { Native.Key(0x11, false), Native.Mouse(0x800u, notches > 0 ? 120 : -120), Native.Key(0x11, true) }); }
            Touched();
        }

        // ---- sound and players: true or Done only when Windows says afterwards that it is so

        public virtual bool Mute(bool off, Func<bool> cancelled) { bool ok = false; return Try(delegate { ok = Sound.Mute(off); }, 1000, cancelled) && ok; }
        public virtual bool Volume(int percent, Func<bool> cancelled) { bool ok = false; return Try(delegate { ok = Sound.Set(percent); }, 1000, cancelled) && ok; }
        public virtual PlayerResult Player(bool play, Func<bool> cancelled) { PlayerResult r = PlayerResult.Unknown; Try(delegate { r = Players.Set(play, cancelled, delegate { r = PlayerResult.Unsure; }); }, 5000, cancelled); return r; }

        /// <summary>Minimises everything, as Windows+M does.</summary>
        public virtual void ShowDesktop()
        {
            Exception problem = null;
            var t = new Thread(delegate()
            {
                object shell = null;
                try { shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true)); ((dynamic)shell).MinimizeAll(); }
                catch (Exception e) { problem = e; }                  // told below
                finally { if (shell != null) Marshal.ReleaseComObject(shell); }
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Name = "Suzul desktop"; t.Start();
            if (!t.Join(3000)) throw new PlanException("Windows did not show the desktop"); if (problem != null) throw new PlanException("Windows did not show the desktop: " + problem.Message);
        }

        // ---- UI Automation on one element

        static bool Try(Action work, int ms, Func<bool> cancelled)
        {
            try { return Patient.Run(work, ms, cancelled); } catch (InvalidOperationException) { return false; } catch (TimeoutException) { return false; }
        }

        public virtual FocusInfo Focus(Func<bool> cancelled)
        {
            FocusInfo r = null;
            Try(delegate
            {
                var c = new CacheRequest();
                c.Add(AutomationElement.NameProperty); c.Add(AutomationElement.ClassNameProperty); c.Add(AutomationElement.AutomationIdProperty); c.Add(AutomationElement.ControlTypeProperty); c.Add(AutomationElement.IsPasswordProperty);
                AutomationElement e; using (c.Activate()) e = AutomationElement.FocusedElement;
                if (e == null) return;
                ControlType t = e.Cached.ControlType;
                r = new FocusInfo { Name = e.Cached.Name ?? "", ClassName = e.Cached.ClassName ?? "", Id = e.Cached.AutomationId ?? "", IsPassword = e.Cached.IsPassword, Source = e,
                    Kind = t == ControlType.Edit || t == ControlType.Document ? "edit" : t == ControlType.ComboBox ? "combo" : t == ControlType.Button || t == ControlType.SplitButton || t == ControlType.Hyperlink ? "button" : t == ControlType.MenuItem ? "menu" : t == ControlType.ListItem || t == ControlType.DataItem || t == ControlType.TreeItem ? "item" : "" };
            }, 1200, cancelled);
            return r;
        }
        /// <summary>The same from Windows itself, for classic edit controls only; else null. Needs no answer from the program.</summary>
        public virtual FocusInfo ClassicFocus(IntPtr h)
        {
            IntPtr front = Native.GetForegroundWindow(), f = Native.FocusWindow(front != IntPtr.Zero && Native.BelongsTo(front, h) ? front : h); if (f == IntPtr.Zero) return null;
            string c = Native.ClassName(f); return Native.IsEditClass(c) ? new FocusInfo { ClassName = c, Kind = "edit", IsPassword = Native.IsPasswordEdit(f), OneLine = !Native.IsMultilineEdit(f) } : null;
        }

        /// <summary>The address bar of Explorer or of a file dialog, which starts any program that is typed there.</summary>
        public virtual bool IsCommandBox(IntPtr h, string name, AutomationElement box, Func<bool> cancelled)
        {
            if (Process(h) != "explorer" && Native.ClassName(FrontWindow(h)) != "#32770") return false;
            IntPtr f = IntPtr.Zero;
            if (box != null) Try(delegate { f = new IntPtr(box.Current.NativeWindowHandle); }, 1000, cancelled);
            if (f == IntPtr.Zero && box == null) f = Native.FocusWindow(Native.GetForegroundWindow());
            if (f != IntPtr.Zero && (Native.IsEditClass(Native.ClassName(f)) || Native.ClassName(f).StartsWith("ComboBox", StringComparison.Ordinal))) return Native.IsInside(f, "Address Band Root");
            return !Safety.IsSearchBox(name);        // drawn by Explorer itself (Windows 11)
        }
        public virtual bool IsFolder(string path)
        {
            bool yes = false; string p = Environment.ExpandEnvironmentVariables((path ?? "").Trim().Trim('"')); if (!Regex.IsMatch(p, @"^([A-Za-z]:[\\/]|\\\\[^\\?.])")) return false;
            Try(delegate { yes = Directory.Exists(p); }, 1500, null); return yes;       // a network folder may take long
        }

        /// <summary>Where the element is now; null when it is gone or now is something else: lists use one row for another entry after scrolling.
        /// A changed name is accepted when it still answers what was wanted at least this well.</summary>
        public virtual Rect? Now(UiElement e, string wanted, int worst, Func<bool> cancelled)
        {
            Rect r = Rect.Empty; string name = null; bool there = false, enabled;
            if (!Try(delegate { there = Eyes.Refresh(e, out r, out name, out enabled); }, 1000, cancelled) || !there) return null;
            string norm = TextTools.Norm(name);
            return norm == e.Norm || e.Kind == "edit" || e.Kind == "combo" || e.Kind == "text" || NameMatch.RankOf(name, norm, NameMatch.Query(wanted)) <= worst ? r : (Rect?)null;
        }

        static readonly HashSet<ControlType> Pressable = new HashSet<ControlType> { ControlType.Button, ControlType.SplitButton, ControlType.Hyperlink, ControlType.CheckBox, ControlType.RadioButton, ControlType.MenuItem, ControlType.TabItem, ControlType.ListItem, ControlType.DataItem, ControlType.TreeItem, ControlType.ComboBox, ControlType.Edit };
        /// <summary>Name of another control that lies over the element at this point, such as a cookie banner; null when there is none or it cannot be told.</summary>
        public virtual string Covering(UiElement e, Point p, Func<bool> cancelled)
        {
            string found = null;
            Try(delegate
            {
                var c = new CacheRequest(); c.Add(AutomationElement.NameProperty); c.Add(AutomationElement.ControlTypeProperty); c.Add(AutomationElement.RuntimeIdProperty);
                using (c.Activate())
                {
                    TreeWalker w = TreeWalker.ControlViewWalker; AutomationElement hit = AutomationElement.FromPoint(p), other = null;
                    int[] mine = e.Source.GetRuntimeId();
                    for (int i = 0; i < 12 && hit != null; i++)
                    {
                        if (Automation.Compare((int[])hit.GetCachedPropertyValue(AutomationElement.RuntimeIdProperty), mine)) return;          // the element or a part of it
                        if (other == null && Pressable.Contains(hit.Cached.ControlType) && !string.IsNullOrEmpty(hit.Cached.Name)) other = hit;
                        hit = w.GetParent(hit, c);
                    }
                    if (other == null || TextTools.Norm(other.Cached.Name) == e.Norm) return;
                    // The other way round: a label inside a button.
                    int[] its = (int[])other.GetCachedPropertyValue(AutomationElement.RuntimeIdProperty); AutomationElement up = e.Source;
                    for (int i = 0; i < 12 && up != null; i++) { up = w.GetParent(up, c); if (up != null && Automation.Compare((int[])up.GetCachedPropertyValue(AutomationElement.RuntimeIdProperty), its)) return; }
                    found = other.Cached.Name;
                }
            }, 1000, cancelled);
            return found;
        }

        /// <summary>The letter that presses this button or menu entry; "" when the program does not say.</summary>
        public virtual string AccessKey(UiElement e, Func<bool> cancelled)
        {
            string k = ""; if (e.Source != null) Try(delegate { k = e.Source.Current.AccessKey ?? ""; }, 500, cancelled); return k;
        }

        /// <summary>The texts around a button, nearest first: what does "Yes" agree to?</summary>
        public virtual List<string> TextsNear(AutomationElement e, Func<bool> cancelled)
        {
            var l = new List<string>();
            Try(delegate
            {
                var c = new CacheRequest(); c.Add(AutomationElement.NameProperty); var texts = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text); AutomationElement up = e;
                using (c.Activate())
                    for (int i = 0; i < 6; i++)
                    {
                        up = TreeWalker.ControlViewWalker.GetParent(up, c); if (up == null) return;
                        if (!string.IsNullOrEmpty(up.Cached.Name)) l.Add(up.Cached.Name);
                        AutomationElementCollection near = up.FindAll(TreeScope.Descendants, texts); bool sentence = false;
                        for (int k = 0; k < near.Count && k < 200; k++) { string t = near[k].Cached.Name ?? ""; if (t.Length == 0) continue; l.Add(t); sentence |= t.Trim().IndexOf(' ') > 0 && t.Length > 12; }
                        if (sentence) return;                    // further out is the rest of the page
                    }
            }, 800, cancelled);
            return l;
        }

        /// <summary>Checked, selected or open, for controls that have such a state; else null.</summary>
        public virtual string State(UiElement e, Func<bool> cancelled)
        {
            string s = null; if (e.Source == null) return null;
            Try(delegate
            {
                object p;
                if (e.Source.TryGetCurrentPattern(TogglePattern.Pattern, out p)) s = ((TogglePattern)p).Current.ToggleState.ToString();
                else if (e.Source.TryGetCurrentPattern(SelectionItemPattern.Pattern, out p)) s = ((SelectionItemPattern)p).Current.IsSelected ? "Selected" : "NotSelected";
                else if (e.Source.TryGetCurrentPattern(ExpandCollapsePattern.Pattern, out p)) { s = ((ExpandCollapsePattern)p).Current.ExpandCollapseState.ToString(); if (s == "LeafNode") s = null; }
            }, 500, cancelled);
            return s;
        }

        /// <summary>Presses without the mouse and without bringing the window to the front.</summary>
        public virtual PressResult Press(UiElement e, bool twice, IntPtr target, Func<bool> cancelled)
        {
            if (e.Source == null) return PressResult.No;
            bool did = false, started = false; var sw = Stopwatch.StartNew();
            bool finished = Try(delegate
            {
                AutomationPattern[] order =
                    twice ? new AutomationPattern[] { InvokePattern.Pattern } :
                    e.Kind == "check" ? new AutomationPattern[] { TogglePattern.Pattern, SelectionItemPattern.Pattern, InvokePattern.Pattern } :
                    e.Kind == "tab" || e.Kind == "item" ? new AutomationPattern[] { SelectionItemPattern.Pattern, InvokePattern.Pattern, ExpandCollapsePattern.Pattern } :
                    e.Kind == "combo" ? new AutomationPattern[] { ExpandCollapsePattern.Pattern, InvokePattern.Pattern } :
                    new AutomationPattern[] { InvokePattern.Pattern, TogglePattern.Pattern, ExpandCollapsePattern.Pattern, SelectionItemPattern.Pattern };
                foreach (AutomationPattern a in order)
                {
                    object p; if (!e.Source.TryGetCurrentPattern(a, out p)) continue;
                    started = true;
                    if (a == InvokePattern.Pattern) ((InvokePattern)p).Invoke();
                    else if (a == TogglePattern.Pattern) ((TogglePattern)p).Toggle();
                    else if (a == SelectionItemPattern.Pattern) ((SelectionItemPattern)p).Select();
                    else { var x = (ExpandCollapsePattern)p; if (x.Current.ExpandCollapseState == ExpandCollapseState.LeafNode) { started = false; continue; } if (x.Current.ExpandCollapseState == ExpandCollapseState.Expanded) x.Collapse(); else x.Expand(); }
                    did = true; return;
                }
                int h = twice ? 0 : e.Source.Current.NativeWindowHandle;
                if (h != 0 && Native.ClassName(new IntPtr(h)).ToLowerInvariant().Contains("button")) { started = true; Native.Post(new IntPtr(h), Native.BM_CLICK, IntPtr.Zero, IntPtr.Zero); did = true; }
            }, 1500, delegate { return (cancelled != null && cancelled()) || (started && sw.ElapsedMilliseconds > 100 && !Native.IsWindowEnabled(target)); });
            if (did) return PressResult.Pressed;
            return started && !finished ? PressResult.Pending : PressResult.No;
        }

        // Editors that keep their own copy of the text: they may show a text that was set from outside and still send nothing.
        static readonly Regex RichEditor = new Regex(@"editor|editable|prosemirror|tiptap|lexical|slate|copyable-text|(^|[\s_\-])(ql|cke?|mce|tox|draft)[\-_]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>Puts the text into a one-line box. False when the box does not offer that, or holds a longer text that would be lost. web: only simple form fields.</summary>
        public virtual bool SetValue(UiElement e, string text, bool web, Func<bool> cancelled)
        {
            bool did = false;
            Try(delegate
            {
                object p; if (e.Source == null || e.Source.Current.ControlType == ControlType.Document || !e.Source.TryGetCurrentPattern(ValuePattern.Pattern, out p)) return;
                if (web && (e.Bounds.Height > 60 || RichEditor.IsMatch(e.Source.Current.ClassName ?? ""))) return;
                var v = (ValuePattern)p; if (v.Current.IsReadOnly || (v.Current.Value ?? "").IndexOf('\n') >= 0) return;
                v.SetValue(text); did = true;
            }, 2500, cancelled);
            return did;
        }
        public virtual bool SetFocus(UiElement e, Func<bool> cancelled) { return e.Source != null && Try(delegate { e.Source.SetFocus(); }, 1500, cancelled); }

        /// <summary>The cursor is in this box or in a part of it. True also when that cannot be told.</summary>
        public virtual bool HasCursor(UiElement e, Func<bool> cancelled)
        {
            bool there = true; if (e.Source == null) return true;
            Try(delegate
            {
                AutomationElement f = AutomationElement.FocusedElement; if (f == null || Automation.Compare(f, e.Source)) return;
                Rect r = f.Current.BoundingRectangle, box = e.Source.Current.BoundingRectangle; if (r.IsEmpty || box.IsEmpty) return;
                box.Inflate(4, 4); there = box.Contains(new Point(r.X + r.Width / 2, r.Y + r.Height / 2));
            }, 1000, cancelled);
            return there;
        }

        /// <summary>Text of a box; null when the program does not let it be read.</summary>
        public virtual string Read(AutomationElement e, Func<bool> cancelled)
        {
            string s = null; if (e == null) return null;
            Try(delegate
            {
                object p;
                if (e.TryGetCurrentPattern(ValuePattern.Pattern, out p) && e.Current.ControlType != ControlType.Document) s = ((ValuePattern)p).Current.Value ?? "";
                else if (e.TryGetCurrentPattern(TextPattern.Pattern, out p)) s = ((TextPattern)p).DocumentRange.GetText(ReadLimit);
            }, 1000, cancelled);
            return s;
        }
        /// <summary>The last n characters before the cursor; null when that cannot be read.</summary>
        public virtual string BeforeCursor(AutomationElement e, int n, Func<bool> cancelled)
        {
            string s = null; if (e == null) return null;
            Try(delegate
            {
                object p; if (!e.TryGetCurrentPattern(TextPattern.Pattern, out p)) return;
                TextPatternRange[] sel = ((TextPattern)p).GetSelection(); if (sel.Length == 0) return;
                TextPatternRange r = sel[0].Clone(); r.MoveEndpointByRange(TextPatternRangeEndpoint.Start, sel[0], TextPatternRangeEndpoint.End);
                r.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -n); s = r.GetText(n * 2 + 2);
            }, 1000, cancelled);
            return s;
        }

        /// <summary>Scrolls without the mouse. True when the content really moved; false when it could not be told or done.</summary>
        public virtual bool ScrollQuiet(IntPtr h, bool sideways, int notches, Func<bool> cancelled)
        {
            bool moved = false, offered = false;
            Try(delegate
            {
                AutomationElementCollection all = AutomationElement.FromHandle(h).FindAll(TreeScope.Subtree, new AndCondition(
                    new PropertyCondition(AutomationElement.IsScrollPatternAvailableProperty, true), new PropertyCondition(sideways ? ScrollPattern.HorizontallyScrollableProperty : ScrollPattern.VerticallyScrollableProperty, true), new PropertyCondition(AutomationElement.IsOffscreenProperty, false)));
                AutomationElement best = null; double size = 0;
                foreach (AutomationElement e in all) { Rect r = e.Current.BoundingRectangle; if (!r.IsEmpty && r.Width * r.Height > size) { size = r.Width * r.Height; best = e; } }
                if (best == null) return;
                offered = true; var s = (ScrollPattern)best.GetCurrentPattern(ScrollPattern.Pattern);
                double at = sideways ? s.Current.HorizontalScrollPercent : s.Current.VerticalScrollPercent; bool forward = sideways ? notches > 0 : notches < 0;
                ScrollAmount a = forward ? ScrollAmount.SmallIncrement : ScrollAmount.SmallDecrement;
                for (int i = 0; i < Math.Abs(notches) * 3 && !(cancelled != null && cancelled()); i++) s.Scroll(sideways ? a : ScrollAmount.NoAmount, sideways ? ScrollAmount.NoAmount : a);    // one wheel notch is about three lines
                double now = sideways ? s.Current.HorizontalScrollPercent : s.Current.VerticalScrollPercent;
                moved = Math.Abs(now - at) > 0.0001 || (forward ? at >= 99.99 : at <= 0.01);          // already at the end: nothing left to do
            }, 3000, cancelled);
            if (offered) return moved;
            Rect w = Bounds(h); int x = (int)(w.X + w.Width / 2), y = (int)(w.Y + w.Height / 2); IntPtr child = Native.DeepChildAt(h, x, y);
            for (int i = 0; i < Math.Abs(notches); i++)
                Native.Post(child, sideways ? Native.WM_MOUSEHWHEEL : Native.WM_MOUSEWHEEL, new IntPtr((notches > 0 ? 120 : -120) << 16), new IntPtr(unchecked((y << 16) | (x & 0xFFFF))));
            return false;
        }

        // ---- programs

        public virtual void OpenAddress(string address) { using (System.Diagnostics.Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })) { } }
        public virtual void OpenApp(string id)
        {
            string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            using (System.Diagnostics.Process.Start(new ProcessStartInfo(explorer, "\"shell:AppsFolder\\" + id + "\"") { UseShellExecute = false })) { }
        }

        /// <summary>The Start menu. Needs an STA thread.</summary>
        public virtual List<AppEntry> ReadApps()
        {
            var l = new List<AppEntry>(); object shell = null, folder = null, items = null;
            try
            {
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application", true));
                folder = ((dynamic)shell).NameSpace("shell:AppsFolder"); if (folder == null) throw new COMException("Windows did not give the list of programs");
                items = ((dynamic)folder).Items();
                foreach (dynamic i in (dynamic)items)
                {
                    try { string name = i.Name, id = i.Path; if (!string.IsNullOrEmpty(name) && !string.IsNullOrEmpty(id) && id.IndexOf('"') < 0) l.Add(new AppEntry { Name = name, Id = id }); }
                    finally { Marshal.ReleaseComObject(i); }
                }
                return l;
            }
            finally { foreach (object o in new[] { items, folder, shell }) if (o != null) Marshal.ReleaseComObject(o); }
        }
    }

    // ---------------------------------------------------------------- the hands

    /// <summary>Carries out plans. The safety rules live here, not in the plan.</summary>
    public sealed partial class Hands : IHands
    {
        sealed class CancelledException : Exception { }
        enum Way { Click, Double, Right, Hover }
        /// <summary>A place to work on: an element, a point of the last picture, or both.</summary>
        sealed class Spot
        {
            public UiElement Element; public Point At; public string Name = "", Text = "", Wanted = "";
            public bool Fixed;                   // a point: the element only says what lies there
            public bool Unknown;                 // nothing there says what it is
            public int Worst = NameMatch.Has;    // how well the name must still fit; after a question only the same name will do
            public IntPtr In; public Rect Window;    // where the window was when the place was found
            public string Taught;                // a learned step: the name this place had, when it shows none now
            public bool Only;                    // exactly this control, chosen by its number: another one with the same name is not meant
            public bool Follows { get { return !Fixed && Element != null && Element.Source != null; } }      // the program itself says where it is now
        }

        readonly IEyes eyes; readonly IOverlay overlay; readonly Func<string, Func<bool>, bool> confirm; readonly Desk desk; readonly IWindowWatch watch; readonly IPointReader points; readonly ISwitchReader switches;
        readonly object one = new object();

        // State of the running command; only touched while "one" is held.
        PlanContext context; PlanResult result; Stopwatch clock; long lastAction;
        bool background;                         // "target:": leave the window where it is
        UiElement lastField;                     // filled without giving it the cursor; the next key goes there
        bool searchTyped;                        // the last thing done was typing into an address or search box
        bool typedText;                          // this command has written something elsewhere; "Reply" would publish it
        bool openClick; IntPtr clickedIn;        // a click or shortcut whose effect was not seen yet; a later "wait" or a new window confirms it
        UiElement turned; string before;         // the box or tab that was clicked, with its state before
        long restUntil; bool restForWindow;      // the next key or text waits so long for the program to catch up; not at all once a window opened or closed
        bool systemMenu;                         // alt+space was pressed: the next letter may close the window
        int waits;                               // how often the user's hand was waited for
        bool holding;                            // dragging: the held button is ours
        List<UiElement> strokeList; IntPtr strokeIn; Rect strokeArea; long strokeAt;    // several strokes in a row: what lies in the window is asked once
        readonly Stopwatch life = Stopwatch.StartNew(); Point? pressed; long pressedAt;      // the last press of the left button, also of an earlier plan
        string lastApp; Point? shadow;           // shadow: where Süzül's own pointer was drawn last
        Rect? pointed; bool talking;             // what the plan pointed at last; the step before was a "say" that goes on
        readonly NumberBoard board;
        /// <summary>Called right before a click at this point, null: before the whole window is needed. What Süzül shows over it lets the mouse through then.</summary>
        public Action<Point?> MakeWay = delegate { };

        public Hands(IEyes eyes, IOverlay overlay, Func<string, Func<bool>, bool> confirm) : this(eyes, overlay, confirm, new Desk()) { }
        public Hands(IEyes eyes, IOverlay overlay, Func<string, Func<bool>, bool> confirm, Desk desk)
        {
            if (eyes == null) throw new ArgumentNullException("eyes"); if (overlay == null) throw new ArgumentNullException("overlay");
            this.eyes = eyes; this.overlay = overlay; this.confirm = confirm; this.desk = desk; watch = eyes as IWindowWatch; points = eyes as IPointReader; switches = eyes as ISwitchReader; board = new NumberBoard(overlay as INumberLayer);
        }

        // ---- Start menu

        readonly object appGate = new object(); List<AppEntry> apps = new List<AppEntry>(); DateTime appsRead = DateTime.MinValue; bool appsReading; string appsProblem;

        /// <summary>What is known now. Reads the Start menu again in the background when the list is older than a few minutes.</summary>
        public List<AppEntry> Apps { get { RefreshApps(TimeSpan.FromMinutes(5)); lock (appGate) return new List<AppEntry>(apps); } }

        void RefreshApps(TimeSpan olderThan)
        {
            lock (appGate)
            {
                if (appsReading || DateTime.UtcNow - appsRead < olderThan) return;
                appsReading = true;
            }
            var t = new Thread(delegate()
            {
                List<AppEntry> l = null; string problem = null;
                try { l = desk.ReadApps(); } catch (Exception e) { problem = e.Message; }              // reported by the next "open"
                lock (appGate) { if (l != null) apps = l; appsProblem = problem; appsRead = DateTime.UtcNow; appsReading = false; Monitor.PulseAll(appGate); }
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Name = "Suzul start menu"; t.Start();
        }
        /// <summary>waitForNew: false takes a list that is a little old rather than making the user wait.</summary>
        List<AppEntry> KnownApps(TimeSpan olderThan, bool waitForNew)
        {
            RefreshApps(olderThan); var sw = Stopwatch.StartNew();
            lock (appGate)
            {
                while (appsReading && (waitForNew || apps.Count == 0) && sw.ElapsedMilliseconds < 8000) { Monitor.Wait(appGate, 50); Check(); }
                return new List<AppEntry>(apps);
            }
        }

        /// <summary>The Start menu entry a person means: the name itself, its other-language name, without a case ending, then beginnings and parts, then small mistakes.</summary>
        public static AppEntry FindApp(IEnumerable<AppEntry> list, string name)
        {
            string n = TextTools.Norm(name), cut = TextTools.Norm(TextTools.StripSuffix(name)); if (n.Length == 0) return null;
            var all = list.Select(delegate(AppEntry a) { return new KeyValuePair<string, AppEntry>(TextTools.Norm(a.Name), a); }).Where(delegate(KeyValuePair<string, AppEntry> k) { return k.Key.Length > 0; }).OrderBy(delegate(KeyValuePair<string, AppEntry> k) { return k.Key.Length; }).ToList();
            foreach (string w in new[] { n, AppNames.Other(n), cut, AppNames.Other(cut) })
                if (!string.IsNullOrEmpty(w)) foreach (var k in all) if (k.Key == w) return k.Value;
            string c = TextTools.Compact(n);
            if (c.Length > 2) foreach (var k in all) if (TextTools.Compact(k.Key) == c) return k.Value;
            foreach (string w in new[] { n, cut })
            {
                if (w.Length < 3) continue;
                foreach (int level in new[] { NameMatch.Starts, NameMatch.Has, NameMatch.WeakStarts })
                    foreach (var k in all) if (NameMatch.Rank(k.Key, w) == level && !Regex.IsMatch(k.Key, @"^(uninstall|kaldir)\b|\b(uninstall|kaldir)$")) return k.Value;
            }
            if (n.Length < 5) return null;
            var near = all.Select(delegate(KeyValuePair<string, AppEntry> k) { return new KeyValuePair<double, AppEntry>(Math.Max(TextTools.Similarity(k.Key, n), TextTools.Similarity(k.Key, cut)), k.Value); }).OrderByDescending(delegate(KeyValuePair<double, AppEntry> k) { return k.Key; }).FirstOrDefault();
            return near.Value != null && near.Key >= 0.84 ? near.Value : null;
        }

        // ---- running

        public PlanResult Run(string plan, PlanContext ctx)
        {
            if (ctx == null) ctx = new PlanContext();
            var r = new PlanResult(); var sw = Stopwatch.StartNew();
            while (!Monitor.TryEnter(one, 25)) if (Stopped(ctx)) { r.Error = "Stopped by the user"; r.Verified = false; return r; }
            PlanStep at = null; bool fine = false, watching = false;
            try
            {
                fine = Native.timeBeginPeriod(1) == 0;               // short, even steps for the pointer
                context = ctx; result = r; clock = sw; lastAction = -1; searchTyped = false; openClick = false; turned = null; restUntil = 0; systemMenu = false; strokeList = null;
                talking = false; if (ctx.FirstRunOfCommand) { shown = ctx.Shown; gave = ctx.Shown != null; pointed = null; background = false; lastField = null; lastApp = null; shadow = null; typedText = false; }
                List<PlanStep> steps = PlanParser.Parse(plan);
                if (watch != null) { watch.BeginPlan(ctx.FirstRunOfCommand); watching = true; }
                foreach (PlanStep s in steps)
                {
                    at = s; Check();
                    if (s.Op == "done") break;
                    if ((s.Op == "look" || s.Op == "read") && ctx.Doing != null) ctx.Doing(s.Op);
                    if (s.Op == "look") { Rest(); Settle(120); r.WantsLook = true; break; }
                    if (s.Op == "read") { ReadOut(s); r.WantsLook = true; break; }
                    Do(s); r.Done.Add(s.Raw);
                }
                if (openClick && !Worked(40)) r.Verified = false;
                r.Ok = true;
            }
            catch (CancelledException) { r.Error = "Stopped by the user"; }
            catch (PlanException e) { r.Error = (at == null ? "" : "'" + Short(at.Raw, 80) + "': ") + e.Message; }
            catch (Exception e)
            {
                if (Stopped(ctx)) r.Error = "Stopped by the user";
                else r.Error = (at == null ? "" : "'" + Short(at.Raw, 80) + "': ") + (e is Win32Exception || e is COMException || e is InvalidOperationException ? e.Message : e.GetType().Name + " " + e.Message);
            }
            finally
            {
                if (watching) watch.EndPlan();
                if (fine) Native.timeEndPeriod(1);
                if (!r.Ok) { r.Verified = false; if (r.Done.Count > 0 && r.Error != null) r.Error += " (" + r.Done.Count + (r.Done.Count == 1 ? " step was" : " steps were") + " done before)"; }
                r.Error = r.Error == null ? null : Eyes.HideAddresses(r.Error);          // names on the screen; the brain does not get the addresses
                context = null; result = null;
                Monitor.Exit(one);
            }
            return r;
        }

        static bool Stopped(PlanContext c) { return c.Cancelled != null && c.Cancelled(); }
        bool Cancelled() { PlanContext c = context; return c != null && Stopped(c); }
        void Check() { if (Cancelled()) throw new CancelledException(); }
        void Pause(int ms) { var sw = Stopwatch.StartNew(); while (true) { Check(); long left = ms - sw.ElapsedMilliseconds; if (left <= 0) return; Thread.Sleep((int)Math.Min(left, 20)); } }
        void Settle(int ms) { if (lastAction >= 0) { long left = ms - (clock.ElapsedMilliseconds - lastAction); if (left > 0) Pause((int)left); } }
        /// <summary>keepList: what is known of the window's controls still holds, as after a click in a calculator.</summary>
        void Acted(bool keepList) { lastAction = clock.ElapsedMilliseconds; if (result.FirstActionMs < 0) result.FirstActionMs = lastAction; if (watch != null) watch.Acted(keepList); }
        /// <summary>The program needs a moment before its cursor or its new window can be asked for. Only a step that depends on it waits.</summary>
        void Rest()
        {
            while (clock.ElapsedMilliseconds < restUntil)
            {
                Check(); if (restForWindow && WindowsChanged()) break;
                Thread.Sleep(8);
            }
            restUntil = 0;
        }
        void RestLater(int ms, bool forWindow) { restUntil = clock.ElapsedMilliseconds + desk.Patience(ms); restForWindow = forWindow; }
        bool WindowsChanged() { return !desk.Exists(eyes.Target) || (watch != null && watch.AdoptNewWindow()); }
        void Tell(string tr, string en) { if (context.Progress != null) context.Progress(Settings.L(tr, en)); }
        static string Short(string s, int n) { s = (s ?? "").Replace('\n', ' '); return s.Length <= n ? s : s.Substring(0, char.IsHighSurrogate(s[n - 1]) ? n - 1 : n) + "…"; }

        /// <summary>The word for PlanContext.Doing: the step, and what tells it apart for the eye.</summary>
        internal static string Kind(PlanStep s)
        {
            if (s.Op == "open") return (s.Name ?? "").StartsWith("http", StringComparison.OrdinalIgnoreCase) ? "web" : "open";
            if (s.Op == "drag") return s.Path != null ? "draw" : "drag";
            if (s.Op == "key" && s.Stroke != null && s.Stroke.Media) return s.Arg.IndexOf("vol", StringComparison.OrdinalIgnoreCase) >= 0 || s.Arg.IndexOf("mute", StringComparison.OrdinalIgnoreCase) >= 0 ? "volume" : "media";
            return s.Op == "menu" ? "click" : s.Op;
        }

        void Do(PlanStep s)
        {
            string n = Short(s.Name, 50); bool keepSearch = false; if (s.Op != "key") systemMenu = false; if (s.Op != "drag") strokeList = null; Prepare(s);
            if (context.Doing != null) context.Doing(Kind(s));
            switch (s.Op)
            {
                case "open": Tell("Açıyorum: " + n, "Opening " + n); Open(s.Name); break;
                case "target": Tell(n + " penceresine geçiyorum", "Working in " + n); Target(s.Name); break;
                case "click": Tell("Tıklıyorum: " + n, "Clicking " + n); Act(s.Name, Way.Click); break;
                case "double": Tell("Çift tıklıyorum: " + n, "Double-clicking " + n); Act(s.Name, Way.Double); break;
                case "right": Tell("Sağ tıklıyorum: " + n, "Right-clicking " + n); Act(s.Name, Way.Right); break;
                case "hover": Tell("Üzerine geliyorum: " + n, "Pointing at " + n); Act(s.Name, Way.Hover); break;
                case "on": Tell("Açıyorum: " + n, "Switching on " + n); Turn(s.Name, true); break;
                case "off": Tell("Kapatıyorum: " + n, "Switching off " + n); Turn(s.Name, false); break;
                case "drag": if (s.Path != null) { Tell("Çiziyorum", "Drawing"); Stroke(s.Path); break; } Tell("Sürüklüyorum: " + n, "Dragging " + n); Drag(s.Name, s.Second); break;
                case "type": Tell("Yazıyorum", "Typing"); keepSearch = Type(s.Name, s.Second); break;
                case "replace": Tell("Yeni metni yerine koyuyorum", "Putting the new text in place"); keepSearch = Replace(s.Second); break;
                case "paste": if (SavedTexts.IsTicket(s.Name)) Tell("Hazır metnini yapıştırıyorum", "Pasting your saved text"); else Tell("Kopyaladığını yapıştırıyorum", "Pasting what you copied"); keepSearch = PasteCopied(s.Name); break;
                case "key": Tell("Tuş: " + s.Arg, "Key: " + s.Arg); PressKeys(s.Stroke, s.Arg); break;
                case "scroll": Tell("Kaydırıyorum", "Scrolling"); Scroll(s.Name, s.Amount); break;
                case "wait": Tell("Bekliyorum: " + n, "Waiting for " + n); Need(s.Name, 8000); openClick = false; turned = null; keepSearch = searchTyped; break;
                case "window": Tell("Pencereyi ayarlıyorum", "Arranging the window"); Arrange(s.Name); break;
                case "arrange": Tell("Pencereleri yan yana koyuyorum", "Arranging the windows"); Arrange2(s.Name); break;
                case "remind": SetReminder(s.Name); break;
                case "system": DoSystem(s.Name); break;
                case "menu": Tell("Menü: " + n, "Menu: " + n); PickMenu(s.Name); break;
                case "later": case "watch": PutOff(s.Op, s.Name); break;
                case "dictation": if (Dictate == null) throw new PlanException("dictation is not available"); Dictate(s.Name == "start"); break;
                case "close": Tell("Kapatıyorum: " + n, "Closing " + n); Close(s.Name); break;
                case "point": case "box": case "circle": Draw(s); keepSearch = searchTyped; break;
                case "note": overlay.Note(s.Name, null, ReadingTime(s.Name)); keepSearch = searchTyped; break;
                case "clear": overlay.Clear(); board.Hide(); pointed = null; keepSearch = searchTyped; break;
                case "say": case "answer": Talk(s); keepSearch = searchTyped; break;
                case "numbers": if (s.Name == "show") { Tell("Numaraları koyuyorum", "Numbering the buttons"); ShowNumbers(); } else board.Hide(); keepSearch = searchTyped; break;
                default: throw new PlanException("unknown step");
            }
            searchTyped = keepSearch; if (StaysNumbered.Contains(s.Op)) return; board.Hide();              // used, or the window is not as it was
            if (s.Op != "open" && s.Op != "target" && s.Op != "window" && s.Op != "remind") shown = null;      // the plan itself has selected something else
        }

        /// <summary>Several lines of talk in a row are one text, else the first would be gone before it is read.</summary>
        void Talk(PlanStep s)
        {
            result.Say = talking ? result.Say + "\n" + s.Name : s.Name; talking = s.More;
            if (!s.More && context.Said != null) context.Said(result.Say, pointed);
        }

        // ---- numbers

        static readonly HashSet<string> StaysNumbered = new HashSet<string>(new[] { "numbers", "say", "answer", "note", "point", "box", "circle", "wait" });

        void ShowNumbers()
        {
            IntPtr h = Window(); BringToFront(h); MakeWay(null); var reader = eyes as IControlReader; List<UiElement> all = reader != null ? reader.Controls() : eyes.List(false); Check();
            Rect window = desk.Bounds(h); List<NumberBadge> badges = NumberPick.Choose(all, window, delegate(Point p) { return desk.Reaches(p, h); }); Check();
            if (badges.Count == 0) throw new PlanException("this window shows no controls that could be numbered; use look");
            // A few of them tell whether the page was scrolled or changed.
            var some = new[] { badges[0], badges[badges.Count / 2], badges[badges.Count - 1] }.Where(delegate(NumberBadge b) { return b.Element.Source != null; }).Select(delegate(NumberBadge b) { return b.Element; }).Distinct().ToList();
            board.Show(badges, delegate { return NumbersFit(h, window, some); });
        }
        bool NumbersFit(IntPtr h, Rect window, List<UiElement> some)
        {
            if (!desk.Exists(h) || desk.Minimized(h) || desk.Bounds(h) != window) return false;
            IntPtr f = desk.Foreground(); if (f != h && f != IntPtr.Zero && !overlay.IsOwnWindow(f) && !desk.IsInFront(h)) return false;
            foreach (UiElement e in some)
            {
                Rect? r = desk.Now(e, e.Name, NameMatch.Same, null); if (r == null) return false;
                if (!Close(r.Value, e.Bounds) && !Close(Rect.Intersect(r.Value, window), e.Bounds)) return false;         // what was seen of it may be cut at the edge
            }
            return true;
        }
        static bool Close(Rect a, Rect b) { return !a.IsEmpty && Math.Abs(a.X - b.X) <= 3 && Math.Abs(a.Y - b.Y) <= 3; }

        /// <summary>The control behind "#5", null when the name is no number. A page may really show "#5", so without numbers on the screen the name counts.</summary>
        UiElement Numbered(string name)
        {
            int n; if (!PlanParser.TryNumber(name, out n)) return null; UiElement e = board.Find(n); if (e != null) return e;
            if (board.Any) throw new PlanException("there is no number " + n + " on the screen, the last one is " + board.Last);
            Window(); if (eyes.Find(name, false, 0, Cancelled) != null) return null; Check();
            throw new PlanException("there are no numbers on the screen now; use 'numbers: show' first");
        }
        Spot Number(UiElement e, string name)
        {
            IntPtr h = Window(); Rect? now = desk.Now(e, e.Name, NameMatch.Same, Cancelled); Check(); if (now == null) throw new PlanException("the control with number " + name + " is gone");
            Rect seen = Rect.Intersect(now.Value, desk.Bounds(h)); var s = new Spot { Element = e, At = Middle(seen.IsEmpty ? now.Value : seen), Name = e.Name.Length > 0 ? e.Name : name, Wanted = e.Name, In = h, Window = desk.Bounds(h), Only = true, Worst = NameMatch.Same };
            if (e.Name.Length > 0) return s;
            // It does not say what it is: then the pixels may, for the questions that have to be asked.
            if (Settings.Current.ReadPixels) { UiElement t = Words(s.At); if (t != null) s.Text = t.Name; } Check(); s.Unknown = s.Text.Length == 0; return s;
        }

        // ---- rules

        void Ask(string tr, string en, string refused)
        {
            bool yes = confirm != null && confirm(Settings.L(tr, en), Cancelled);
            Check();
            if (!yes) throw new PlanException("the user said no to " + refused + "; do not try another way");
        }

        /// <summary>The window to work in, after making sure it may be touched.</summary>
        IntPtr Window()
        {
            if (watch != null) watch.AdoptNewWindow();
            IntPtr h = eyes.Target;
            if (h == IntPtr.Zero || !desk.Exists(h))
            {
                h = IntPtr.Zero;
                if (lastApp != null) h = eyes.Windows(lastApp).FirstOrDefault();                     // a splash screen gave way to the real window
                if (h == IntPtr.Zero && !background) { IntPtr f = desk.Foreground(); if (eyes.IsUsable(f)) h = f; }
                if (h == IntPtr.Zero) throw new PlanException("there is no window to work in; use open: or target:");
                eyes.Target = h;
            }
            if (desk.Blocked(h)) throw new PlanException("this window is private; Süzül does not touch it");
            if (h != clickedIn) openClick = false;
            return h;
        }
        void NeedInput(IntPtr h) { if (desk.RunsAbove(h)) throw new PlanException("this window runs as administrator, Windows does not let Süzül use it"); }

        void BringToFront(IntPtr h)
        {
            NeedInput(h);
            if (desk.IsInFront(h) && !desk.Minimized(h)) return;
            for (int i = 0; i < 2; i++)
            {
                desk.Activate(h); var sw = Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < desk.Patience(500)) { if (desk.IsInFront(h) && !desk.Minimized(h)) return; Check(); Thread.Sleep(8); }
            }
            throw new PlanException(desk.Hung(h) ? "the program does not answer" : "the window could not be brought to the front");
        }

        // ---- finding

        UiElement Need(string name, int ms)
        {
            Window(); UiElement e = eyes.Find(name, false, ms, Cancelled); Check();
            if (e != null) return e;
            if (desk.Hung(eyes.Target)) throw new PlanException("the program does not answer");
            Window();                                            // a window that closed or turned private explains more than "not found"
            throw new PlanException("'" + Short(name, 60) + "' was not found" + Nearest(name, false));
        }

        string Nearest(string name, bool boxes)
        {
            var l = eyes.List(false).Where(delegate(UiElement e) { return !boxes || e.Kind == "edit" || e.Kind == "combo"; })
                .Select(delegate(UiElement e) { return new KeyValuePair<double, string>(TextTools.Similarity(e.Norm, name), Short(Eyes.HideAddresses(e.Name), 50)); })
                .Where(delegate(KeyValuePair<double, string> k) { return boxes || k.Key > 0.35; }).OrderByDescending(delegate(KeyValuePair<double, string> k) { return k.Key; }).Select(delegate(KeyValuePair<double, string> k) { return k.Value; }).Distinct().Take(4).ToArray();
            return l.Length == 0 ? "" : (boxes ? "; text boxes here: " : "; similar: ") + string.Join(" | ", l);
        }

        Spot Resolve(string name, int ms)
        {
            double x, y; UiElement numbered = Numbered(name); if (numbered != null) return Number(numbered, name); Spot learned = Learned(name, ms); if (learned != null) return learned;
            if (!PlanParser.TrySpot(name, out x, out y)) { UiElement e = Need(name, ms); return Found(e, name); }
            IntPtr h = Window(); Point p = OnScreen(name);
            var spot = new Spot { At = p, Fixed = true, Name = name, Wanted = name, In = h, Window = desk.Bounds(h) };
            // The safety rules also hold for positions: which control is there, and what do the pixels say?
            UiElement e2 = At(eyes.List(false), p); bool vague = Vague(e2), nameless = vague && points != null && points.NamelessAt(p);
            if (e2 != null) { SameNameless(e2); spot.Element = e2; spot.Name = e2.Name; }
            if (Settings.Current.ReadPixels && vague)
            {
                UiElement t = Words(p); if (t != null) spot.Text = t.Name;
            }
            spot.Unknown = spot.Text.Length == 0 && (e2 == null || nameless);
            Check(); return spot;
        }
        /// <summary>A position in the last picture as a point of the screen.</summary>
        Point OnScreen(string spot)
        {
            double x, y; Point p; PlanParser.TrySpot(spot, out x, out y); if (LearnedPoint(x, y, out p)) return p; CaptureInfo c = eyes.LastCapture;
            if (c == null) throw new PlanException("there is no current picture for " + spot + "; use look first");
            if (!Eyes.ToScreen(c, x, y, out p)) throw new PlanException(spot + " is outside the picture (" + c.ImageWidth + "x" + c.ImageHeight + ")");
            return p;
        }
        /// <summary>The control does not say enough about this point: a text box, a drawing area, or none at all.</summary>
        static bool Vague(UiElement e) { return e == null || e.Kind == "edit" || e.Bounds.Width * e.Bounds.Height > 30000; }
        /// <summary>What the pixels say at this point; null: nothing.</summary>
        UiElement Words(Point p) { return points != null ? points.TextAt(p) : At(eyes.List(true).Where(delegate(UiElement l) { return l.Kind == "text"; }), p); }
        Spot Found(UiElement e, string wanted) { IntPtr h = eyes.Target; return new Spot { Element = e, At = Middle(e.Bounds), Name = e.Name, Wanted = wanted, In = h, Window = desk.Bounds(h) }; }

        /// <summary>The same place after time has passed: a question was open, or the user moved something. Never another button that lies there now.</summary>
        void Again(Spot s, string changed)
        {
            if (s.Follows && desk.Now(s.Element, s.Element.Name, NameMatch.Same, Cancelled) != null) { s.Worst = NameMatch.Same; return; }
            Check(); Spot n; if (s.Only) throw new PlanException(changed);
            if (s.Fixed) { n = Resolve(s.Wanted, 0); if (n.Text != s.Text || (n.Element == null) != (s.Element == null) || (n.Element != null && n.Element.Norm != s.Element.Norm)) throw new PlanException(changed); }
            else
            {
                Window(); UiElement e = eyes.Find(s.Element.Name, s.Element.Kind == "edit", 1500, Cancelled); Check();
                if (e == null || e.Norm != s.Element.Norm) throw new PlanException("'" + Short(s.Name, 60) + "' is gone");
                n = Found(e, s.Wanted);
            }
            s.Element = n.Element; s.At = n.At; s.In = n.In; s.Window = n.Window; s.Worst = NameMatch.Same;
        }

        /// <summary>The smallest element at a point.</summary>
        static UiElement At(IEnumerable<UiElement> list, Point p)
        {
            return list.Where(delegate(UiElement e) { Rect r = e.Bounds; if (r.IsEmpty) return false; if (e.Kind == "text") r.Inflate(12, 6); return r.Contains(p); }).OrderBy(delegate(UiElement e) { return e.Bounds.Width * e.Bounds.Height; }).FirstOrDefault();
        }

        static Point Middle(Rect r) { return new Point(Math.Floor(r.X + r.Width / 2), Math.Floor(r.Y + r.Height / 2)); }

        // ---- clicking

        void Act(string name, Way way) { Act(Resolve(name, 3000), way); }
        void Act(Spot s, Way way)
        {
            IntPtr h = Window(); UiElement e = s.Element;
            if (e != null && e.IsPassword) throw new PlanException("this is a password box; the user fills it in");
            if (way == Way.Click || way == Way.Double)
            {
                bool nameless; string risky = Risky(s, h, way, out nameless);
                if (risky != null || nameless)
                {
                    string b = nameless ? "" : Short(risky, 60), w = Short(desk.Title(h), 40);
                    if (nameless) Ask("Adı okunamayan bir yere basayım mı? (" + w + ")", "Click a spot whose name I can't read? (" + w + ")", "pressing an unnamed place");
                    else Ask("“" + b + "” düğmesine basayım mı? (" + w + ")", "Press “" + b + "”? (" + w + ")", "pressing '" + b + "'");
                    if (Window() != h) throw new PlanException("the window changed while waiting for the answer");
                    Again(s, "the screen changed while waiting for the answer"); e = s.Element;
                }
            }
            string state = e != null && way == Way.Click && (e.Kind == "check" || e.Kind == "tab" || e.Kind == "item" || e.Kind == "combo") ? desk.State(e, Cancelled) : null;
            bool quiet = background || Settings.Current.Mouse == "quiet";
            bool pressed = quiet && Quiet(s, h, way); if (!pressed) Real(s, h, way, quiet);
            Acted(true); lastField = pressed && e != null && e.Kind == "edit" ? e : null;
            if (way == Way.Hover) return;
            RestLater(40, false);
            // Whether it did something is asked once now and again at the end; nobody waits for it in between.
            if (openClick && turned != null && !Worked(0)) result.Verified = false;
            clickedIn = h; turned = state == null ? null : s.Element; before = state;
            openClick = !Worked(0);
        }

        /// <summary>Puts a switch into a state: nothing when it is so already, else one click and a look whether it helped.</summary>
        void Turn(string name, bool on)
        {
            UiElement e = NeedSwitch(name, 3000); string state = desk.State(e, Cancelled); Check();
            if ((state == null ? e.On : Eyes.IsOn(state)) == on) return;
            if (!on && (state == "Selected" || state == "NotSelected")) throw new PlanException("'" + Short(e.Name, 60) + "' is one of several choices; it goes off when another one is chosen, use on: with that one");
            Act(Found(e, name), Way.Click); var sw = Stopwatch.StartNew(); bool? now;
            while (true)
            {
                state = desk.State(e, Cancelled); Check();
                if (state == null) { UiElement again = BestSwitch(name, NameMatch.Same); if (again != null) e = again; now = again == null ? null : again.On; } else now = Eyes.IsOn(state);
                if (now == on) { turned = null; openClick = false; return; }
                if (sw.ElapsedMilliseconds > desk.Patience(1500)) break;
                Thread.Sleep(15);
            }
            if (now != null) throw new PlanException("'" + Short(e.Name, 60) + "' is still " + (on ? "off" : "on") + " after the click");
            turned = null; result.Verified = false;                   // it does not say it any more
        }

        /// <summary>The switch, check box or radio button with this name. Other controls of the same name, such as the entry of a list beside it, do not count.</summary>
        UiElement NeedSwitch(string name, int ms)
        {
            string n = NameMatch.Query(name); var sw = Stopwatch.StartNew(); bool recent = lastAction >= 0 && clock.ElapsedMilliseconds - lastAction < 1500;
            while (true)
            {
                Window(); int rank; UiElement e = BestSwitch(n, NameMatch.WeakHas, out rank); Check();
                long wait = e == null ? long.MaxValue : Eyes.Patience(rank, n, recent), t = sw.ElapsedMilliseconds; bool last = t >= desk.Patience(ms);
                if (wait != long.MaxValue && (last || t >= desk.Patience((int)wait))) return e;
                if (last) break;
                Thread.Sleep(25);
            }
            if (desk.Hung(eyes.Target)) throw new PlanException("the program does not answer");
            string[] all = Switches().Select(delegate(UiElement e) { return (e.On.Value ? "[on] " : "[off] ") + Short(Eyes.HideAddresses(e.Name), 50); }).Distinct().Take(8).ToArray();
            bool plain = eyes.Find(name, false, 0, Cancelled) != null; Check();
            throw new PlanException("'" + Short(name, 60) + "' " + (plain ? "does not say whether it is on or off, use click:" : "was not found as a switch") + (all.Length == 0 ? "" : "; switches here: " + string.Join(" | ", all)));
        }
        List<UiElement> Switches() { return switches != null ? switches.Switches(Cancelled) : eyes.List(false).Where(delegate(UiElement e) { return e.On != null; }).ToList(); }
        UiElement BestSwitch(string name, int worst) { int rank; return BestSwitch(NameMatch.Query(name), worst, out rank); }
        UiElement BestSwitch(string wanted, int worst, out int rank)
        {
            UiElement best = null; rank = NameMatch.None;
            foreach (UiElement e in Switches())
            {
                int r = NameMatch.RankOf(e.Name, e.Norm, wanted);
                if (r <= worst && (r < rank || (r == rank && r >= NameMatch.Starts && e.Norm.Length < best.Norm.Length))) { rank = r; best = e; }
            }
            return best;
        }

        /// <summary>What the user has to agree to, or null. nameless: nothing there says what it is, and it could be the button that sends.</summary>
        string Risky(Spot s, IntPtr h, Way way, out bool nameless)
        {
            string process = desk.Process(h), title = desk.FrontTitle(h); UiElement e = s.Element; nameless = false;
            if (e != null && (Safety.IsDangerousPress(e.Name, e.Kind, process, title, typedText) || (e.Kind != "edit" && (way == Way.Double || Safety.IsBrowser(process)) && Safety.RunsWhenOpened(e.Name)))) return e.Name;
            if (s.Text.Length > 0 && Safety.IsDangerousPress(s.Text, "text", process, title, typedText)) return s.Text;
            if (s.Taught != null && Safety.IsDangerousPress(s.Taught, "button", process, title, typedText)) return s.Taught;
            string said = s.Taught ?? (s.Text.Length > 0 ? s.Text : e != null ? e.Name : ""), question = Question(said, e == null ? null : e.Source, s.At); if (question != null) return said + "” · “" + question;
            nameless = s.Unknown && ((typedText && Sends(h)) || !Settings.Current.ReadPixels);
            return null;
        }

        /// <summary>"Yes" and "OK" say nothing themselves: the question beside them, when it is about deleting, sending or paying. Else null.</summary>
        string Question(string button, AutomationElement source, Point at)
        {
            if (!Safety.IsAffirming(button)) return null;
            List<string> texts = source != null ? desk.TextsNear(source, Cancelled) : !Settings.Current.ReadPixels ? new List<string>() :
                eyes.List(true).Where(delegate(UiElement l) { return l.Kind == "text" && l.Bounds.Bottom <= at.Y + 5 && at.Y - l.Bounds.Bottom < 300; }).Select(delegate(UiElement l) { return l.Name; }).ToList();
            Check(); string q = texts.FirstOrDefault(Safety.IsDangerousQuestion); return q == null ? null : Short(q, 80);
        }

        bool Sends(IntPtr h) { return Safety.EnterCanSend(desk.Process(h), desk.IsWeb(h)); }

        /// <summary>The last click or shortcut visibly did something: a state changed, a window opened or closed. A changed state may take up to ms.</summary>
        bool Worked(int ms)
        {
            if (!desk.Exists(clickedIn) || eyes.Target != clickedIn || (watch != null && watch.AdoptNewWindow())) return true;
            if (turned == null) return false;
            for (var sw = Stopwatch.StartNew(); ; Thread.Sleep(8))
            {
                string now = desk.State(turned, Cancelled); if (now != null && (now != before || now == "Selected")) { turned = null; return true; }
                Check(); if (sw.ElapsedMilliseconds >= desk.Patience(ms)) return false;
            }
        }

        int GlideTime(double distance) { return (int)Math.Round(Settings.Current.GlideMs * Math.Max(0.3, Math.Min(1, distance / 500))); }

        /// <summary>Presses without the mouse while Süzül's own pointer flies there. False when this control needs a real click.</summary>
        bool Quiet(Spot s, IntPtr h, Way way)
        {
            if (s.Element == null || way == Way.Right || way == Way.Hover) return false;
            if (s.Element.Kind == "edit") { ShowShadow(s.At); return s.Element.Source != null && way == Way.Click; }      // gets the cursor when something is typed
            if (s.Element.Source == null) return false;
            ShowShadow(s.At); PressResult r = desk.Press(s.Element, way == Way.Double, h, Cancelled); Check();
            if (r == PressResult.No) return false;
            overlay.Ripple(s.At); return true;
        }
        void ShowShadow(Point to) { Point from = shadow ?? desk.Cursor(); overlay.Glide(from, to, Math.Max(60, GlideTime((to - from).Length) * 2)); shadow = to; }

        void Real(Spot s, IntPtr h, Way way, bool putBack)
        {
            NeedInput(h); if (desk.Minimized(h)) BringToFront(h);
            Point home = desk.Cursor(), p; int hands = waits; WaitForUser();
            for (int attempt = 0; ; attempt++)
            {
                if (hands != waits) { hands = waits; if (!s.Follows) Again(s, "the screen changed while the user was using the mouse"); }      // a point or a read text does not move by itself
                p = Place(s, h);
                if (!Reach(p, h))
                {
                    // Something that stays on top covers it (Süzül's own bar, a player). The button itself may still take a press.
                    if (way == Way.Click && s.Element != null && s.Element.Source != null && s.Element.Kind != "edit" && desk.Press(s.Element, false, h, Cancelled) != PressResult.No) { overlay.Ripple(p); return; }
                    Check(); throw new PlanException("'" + Short(s.Name, 60) + "' is covered by another window or outside the screen");
                }
                Func<string> covering = way != Way.Hover && s.Follows ? LookOver(s.Element, p) : null;
                Glide(p, attempt == 0 ? -1 : 25);
                string over = covering == null ? null : covering(); if (over != null) throw new PlanException("'" + Short(s.Name, 60) + "' is covered by '" + Short(Eyes.HideAddresses(over), 60) + "'");
                Point now = Place(s, h); bool handStill = (desk.Cursor() - p).Length <= 2;
                if ((now - p).Length <= 3 && handStill && (s.Follows || hands == waits) && desk.Reaches(p, h)) break;
                if (attempt >= 4) throw new PlanException(handStill ? "'" + Short(s.Name, 60) + "' keeps moving" : "the user is using the mouse");
                if (!handStill) WaitForRest();
            }
            Check();
            if (way == Way.Hover) return;
            desk.Click(p, way == Way.Right, way == Way.Double ? 2 : 1); if (way != Way.Right) Pressed(p); overlay.Ripple(p); shadow = p;
            if (putBack) { Thread.Sleep(20); desk.Move(home); }
        }

        /// <summary>Asks what lies on top while the pointer is on its way, so it costs no time. The answer is null when it is not there yet.</summary>
        Func<string> LookOver(UiElement e, Point p)
        {
            string found = null; int done = 0; Func<bool> stop = delegate { return Volatile.Read(ref done) == 2; };
            ThreadPool.QueueUserWorkItem(delegate { string x = desk.Covering(e, p, stop); found = x; Interlocked.CompareExchange(ref done, 1, 0); });
            return delegate { return Interlocked.CompareExchange(ref done, 2, 0) == 1 ? found : null; };
        }

        /// <summary>Where the element is at this moment.</summary>
        Point Place(Spot s, IntPtr h)
        {
            if (!s.Follows)
            {
                // A point goes along with its window.
                Rect w = desk.Bounds(h); if (h != s.In || Math.Abs(w.Width - s.Window.Width) > 1 || Math.Abs(w.Height - s.Window.Height) > 1) throw new PlanException("the window changed; '" + Short(s.Name, 60) + "' may be somewhere else now");
                return new Point(s.At.X + w.X - s.Window.X, s.At.Y + w.Y - s.Window.Y);
            }
            Rect? r = desk.Now(s.Element, s.Wanted, s.Worst, Cancelled); Check();
            if (r == null && s.Only) throw new PlanException("'" + Short(s.Name, 60) + "' disappeared");
            if (r == null)
            {
                UiElement e = eyes.Find(s.Element.Name, s.Element.Kind == "edit", 1000, Cancelled); Check();
                if (e == null || (s.Worst <= NameMatch.Same && e.Norm != s.Element.Norm)) throw new PlanException("'" + Short(s.Name, 60) + "' disappeared");
                s.Element = e; return Middle(e.Bounds);
            }
            // Bounds from the list are cut to the visible part; keep that when the element did not move.
            Rect visible = Rect.Intersect(r.Value, s.Element.Bounds);
            return Middle(!visible.IsEmpty && visible.Width > 2 && visible.Height > 2 && r.Value.Contains(s.Element.Bounds) ? visible : r.Value);
        }

        bool Reach(Point p, IntPtr h)
        {
            MakeWay(p);
            if (desk.Reaches(p, h)) return true;
            BringToFront(h); var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < desk.Patience(350)) { if (desk.Reaches(p, h)) return true; Check(); Thread.Sleep(15); }
            return false;
        }

        // ---- the pointer

        /// <summary>The user's hand has priority: wait until the mouse rests and no button is held.</summary>
        void WaitForUser()
        {
            if (desk.ButtonHeld()) { WaitForRest(); return; }
            if (!desk.UserActive(120)) return;
            Point a = desk.Cursor(); Pause(25); if ((desk.Cursor() - a).Length > 1) WaitForRest();
        }
        void WaitForRest()
        {
            waits++; var total = Stopwatch.StartNew(); var rest = Stopwatch.StartNew(); Point last = desk.Cursor(); bool told = false;
            while (rest.ElapsedMilliseconds < 160)
            {
                Check(); Thread.Sleep(10); Point p = desk.Cursor();
                if ((p - last).Length > 1 || (!holding && desk.ButtonHeld())) { rest.Restart(); last = p; }
                if (!told && total.ElapsedMilliseconds > 400) { told = true; Tell("Fareyi bırakmanı bekliyorum", "Waiting until you let go of the mouse"); }
                if (total.ElapsedMilliseconds > 20000) throw new PlanException("the user is using the mouse");
            }
        }

        /// <summary>Moves the real pointer, fast at first and gentle at the end. Gives way when the user moves the mouse. ms below 0: by distance.</summary>
        void Glide(Point to, int ms)
        {
            Point from = desk.Cursor(), last = from; int time = ms < 0 ? GlideTime((to - from).Length) : ms;
            overlay.Glide(from, to, time); shadow = to; var sw = Stopwatch.StartNew();
            while (true)
            {
                Check(); Point now = desk.Cursor();
                if ((now - last).Length > 3) { WaitForRest(); from = last = desk.Cursor(); overlay.Glide(from, to, time); sw.Restart(); }
                double t = time <= 0 ? 1 : Math.Min(1, sw.Elapsed.TotalMilliseconds / time), k = 1 - Math.Pow(1 - t, 3);
                desk.Move(new Point(Math.Round(from.X + (to.X - from.X) * k), Math.Round(from.Y + (to.Y - from.Y) * k))); last = desk.Cursor();
                if (t >= 1) return;
                Thread.Sleep(4);
            }
        }

        void Pressed(Point p) { pressed = p; pressedAt = life.ElapsedMilliseconds; }

        /// <summary>The last moment before the button goes down for a drag. A second press where the last one was would be a double click, which opens an item and draws nothing;
        /// and the program has to notice that the pointer is there before it is pressed.</summary>
        void Arrive(Point p)
        {
            if (pressed != null && Math.Abs(pressed.Value.X - p.X) <= 4 && Math.Abs(pressed.Value.Y - p.Y) <= 4)
            {
                long left = desk.DoubleClickMs() + 20 - (life.ElapsedMilliseconds - pressedAt); if (left > 0) Pause((int)left);
            }
            if ((desk.Cursor() - p).Length > 2) return;              // the user has the mouse; the caller sees it
            desk.Nudge(p); Pause(15);
        }

        void Drag(string a, string b)
        {
            Spot from = Resolve(a, 3000), to = Resolve(b, 3000); IntPtr h = Window(); strokeList = null;
            if (from.Element != null && from.Element.IsPassword) throw new PlanException("this is a password box");
            if (from.Element != null && to.Element != null && from.Element.Kind != "edit" && from.Element.Norm == to.Element.Norm && from.Element.Bounds == to.Element.Bounds) throw new PlanException("both places are on '" + Short(from.Name, 60) + "'; use click: to press it");
            if (Safety.IsBin(to.Name) || Safety.IsBin(to.Text))
            {
                string n = Short(from.Fixed && from.Text.Length > 0 ? from.Text : from.Name, 60); Ask("“" + n + "” silinsin mi?", "Delete “" + n + "”?", "deleting '" + n + "'");
                if (Window() != h) throw new PlanException("the window changed while waiting for the answer");
                Again(from, "the screen changed while waiting for the answer"); Again(to, "the screen changed while waiting for the answer");
            }
            BringToFront(h); int hands = waits; WaitForUser(); Point p, q;
            for (int attempt = 0; ; attempt++)
            {
                if (hands != waits) { hands = waits; foreach (Spot s in new[] { from, to }) if (!s.Follows) Again(s, "the screen changed while the user was using the mouse"); }
                p = Place(from, h); q = Place(to, h);
                if (!Reach(p, h) || !desk.Reaches(q, h)) throw new PlanException("one of the two places is covered or outside the screen");
                Glide(p, attempt == 0 ? -1 : 25); Arrive(p); bool handStill = (desk.Cursor() - p).Length <= 2;
                if (handStill && hands == waits && (Place(from, h) - p).Length <= 3 && desk.Reaches(p, h)) break;
                if (attempt >= 4) throw new PlanException(handStill ? "'" + Short(from.Name, 60) + "' keeps moving" : "the user is using the mouse");
                if (!handStill) WaitForRest();
            }
            Check(); desk.Hold(true, p); Pressed(p); holding = true; bool there = false;
            try
            {
                Thread.Sleep(30); double d = Math.Max(1, (q - p).Length);
                Glide(new Point(Math.Round(p.X + (q.X - p.X) * Math.Min(1, 12 / d)), Math.Round(p.Y + (q.Y - p.Y) * Math.Min(1, 12 / d))), 30);     // past the distance Windows needs to call it a drag
                Glide(q, Math.Max(250, Settings.Current.GlideMs * 3)); Pause(60);
                if ((desk.Cursor() - q).Length > 2) Glide(q, 25);
                if (!desk.Reaches(q, h)) throw new PlanException("another window came over the place to drop it");
                there = true;
            }
            catch (Exception) { TakeBack(h); throw; }
            finally { LetGo(there ? q : (Point?)null); }
            overlay.Ripple(q); Acted(false); lastField = null; result.Verified = false;
        }

        /// <summary>Esc drops a thing back where it was and takes back a half stroke. The reason for it matters more than whether the key could be sent.</summary>
        void TakeBack(IntPtr h) { try { if (desk.IsInFront(h)) desk.Keys(new ushort[] { 0x1B }); } catch (Win32Exception) { } }

        /// <summary>The held button comes up, whatever happened. While the screen is locked or Windows asks for an administrator it takes no input; then it is tried again until it does.</summary>
        void LetGo(Point? at)
        {
            holding = false;
            try { desk.Hold(false, at); }
            catch (Win32Exception)
            {
                var t = new Thread(delegate() { while (true) { Thread.Sleep(30); try { desk.Hold(false, null); return; } catch (Win32Exception) { } } }); t.IsBackground = true; t.Name = "Suzul button"; t.Start(); throw;
            }
        }

        /// <summary>Milliseconds for a stroke of this length on the screen, button down to button up.</summary>
        public static int StrokeTime(double pixels) { return (int)Math.Min(2500, 150 + pixels * 0.25); }

        /// <summary>One movement through all points with the button held. The whole way is checked before the button goes down.</summary>
        void Stroke(List<string> names)
        {
            IntPtr h; List<Point> at; string agreed = null; bool series = strokeList != null;      // the step before was a stroke, so the tool is ready
            for (int attempt = 0; ; attempt++)
            {
                if (attempt > 4) throw new PlanException("the user is using the mouse");
                h = Window();
                if (!series && desk.PopupOpen(h))
                {
                    // A click on a tool may have opened or be closing a list of tools; a press beside it would only close it. A tooltip goes away when the pointer leaves the tool.
                    Point start = OnScreen(names[0]); WaitForUser(); Glide(start, -1);
                    var open = Stopwatch.StartNew(); while (open.ElapsedMilliseconds < desk.Patience(400) && desk.PopupOpen(h)) Pause(15);
                }
                Rect window = desk.Bounds(h); at = names.Select<string, Point>(OnScreen).ToList(); Point a = at[0], z = at[at.Count - 1];
                IntPtr dialog = desk.FrontWindow(h);
                if (strokeList == null || strokeIn != dialog || strokeArea != window || clock.ElapsedMilliseconds - strokeAt > 5000) { strokeAt = clock.ElapsedMilliseconds; strokeIn = dialog; strokeArea = window; strokeList = eyes.List(false); Check(); }
                UiElement from = At(strokeList, a), to = At(strokeList, z); if (from != null && from.IsPassword) throw new PlanException("this is a password box");
                // The pixels at the end are read while the pointer is on its way to the start.
                Task<UiElement> reading = Settings.Current.ReadPixels && Vague(to) ? Task.Factory.StartNew<UiElement>(delegate { return Words(z); }) : null;
                bool wasInFront = desk.IsInFront(h); BringToFront(h); int hands = waits; WaitForUser();
                if (!Reach(a, h) || !Free(at, h)) throw new PlanException("a part of the way is covered or outside the window");
                if (hands == waits && (desk.Cursor() - a).Length > 1) Glide(a, -1);
                UiElement text = null; if (reading != null) try { while (!reading.Wait(5)) Check(); text = reading.Result; } catch (AggregateException x) { throw new InvalidOperationException(x.InnerException.Message, x); }
                if (!series) Settle(desk.Patience(150)); if (!wasInFront) Pause(desk.Patience(100));      // the program changes its tool, or notices that it is in front; mostly this time is over already
                Arrive(a);
                Check(); if (hands != waits || (desk.Cursor() - a).Length > 2 || desk.Bounds(h) != window || !desk.Reaches(a, h)) { strokeList = null; continue; }

                string why = null; bool bin = (to != null && Safety.IsBin(to.Name)) || (text != null && Safety.IsBin(text.Name));
                if (bin) why = from != null ? from.Name : names[0];
                else if (Presses(from, to, text, a, z) || (points != null && points.NamelessAt(a) && points.NamelessAt(z)))
                {
                    // Down and up on the same button is a click, whatever lies between.
                    bool nameless; var end = new Spot { Element = to, At = z, Fixed = true, Name = to == null ? names[0] : to.Name, Text = text == null ? "" : text.Name, Wanted = names[0], In = h, Window = window };
                    end.Unknown = end.Text.Length == 0 && (to == null || (Vague(to) && points != null && points.NamelessAt(z)));
                    why = Risky(end, h, Way.Click, out nameless); if (why == null && nameless && Sends(h)) why = Settings.L("adı okunamayan yer", "a spot whose name I can't read");
                }
                if (why == agreed) break;
                if (agreed != null) throw new PlanException("the screen changed while waiting for the answer");
                string w = Short(desk.Title(h), 40), n = Short(why, 60);
                if (bin) Ask("“" + n + "” silinsin mi?", "Delete “" + n + "”?", "deleting '" + n + "'"); else Ask("“" + n + "” düğmesine basayım mı? (" + w + ")", "Press “" + n + "”? (" + w + ")", "pressing '" + n + "'");
                if (Window() != h) throw new PlanException("the window changed while waiting for the answer");
                agreed = why; strokeList = null;                      // everything is looked at once more
            }
            Point q = at[at.Count - 1]; for (int i = at.Count - 1; i > 0 && at.Count > 2; i--) if (at[i] == at[i - 1]) at.RemoveAt(i);      // different places of the picture can be one pixel of the screen
            double way = 0; var until = new double[at.Count]; for (int i = 1; i < at.Count; i++) until[i] = way += (at[i] - at[i - 1]).Length;
            Check(); desk.Hold(true, at[0]); Pressed(at[0]); holding = true; bool there = false;
            try { Pause(20); Follow(at, until, StrokeTime(way) - 40, h); Pause(20); if ((desk.Cursor() - q).Length > 3) throw new PlanException(Moved); there = true; }
            catch (Exception) { TakeBack(h); throw; }
            finally { LetGo(there ? q : (Point?)null); }
            overlay.Ripple(q); shadow = q; Acted(false); lastField = null; result.Verified = false;
        }

        /// <summary>Nothing lies over the way, also between the points.</summary>
        bool Free(List<Point> at, IntPtr h)
        {
            for (int i = 0; i < at.Count; i++)
            {
                if (!desk.Reaches(at[i], h)) return false; if (i == 0) continue;
                var piece = at[i] - at[i - 1]; int n = (int)Math.Ceiling(piece.Length / 25); for (int k = 1; k < n; k++) if (!desk.Reaches(at[i - 1] + piece * k / n, h)) return false;
            }
            return true;
        }

        /// <summary>The button would go down and up on the same thing.</summary>
        static bool Presses(UiElement from, UiElement to, UiElement text, Point a, Point z)
        {
            if (to != null && ReferenceEquals(from, to) && to.Kind != "edit") return true;
            if (text != null) { Rect r = text.Bounds; r.Inflate(12, 6); if (r.Contains(a)) return true; }
            return (z - a).Length < 30 && (from == null || from.Kind == "edit") && (to == null || to.Kind == "edit");
        }

        const string Moved = "the user moved the mouse, so the stroke was stopped";
        /// <summary>The held pointer goes along the points at a constant speed and touches every one of them. Stops when the user moves the mouse: half a line cannot be continued.
        /// A program sees only the newest place when it looks, so every step ends on a point of the way when it passed one, and a sharp corner stays the newest for a whole step.</summary>
        void Follow(List<Point> at, double[] until, int ms, IntPtr h)
        {
            var sw = Stopwatch.StartNew(); int next = 1; Point last = at[0]; double way = until[until.Length - 1]; long glow = 0;
            while (true)
            {
                Check(); if ((desk.Cursor() - last).Length > 3) throw new PlanException(Moved);
                if (!desk.Reaches(last, h)) throw new PlanException("another window came over the way of the stroke");
                double t = ms <= 0 ? 1 : Math.Min(1, sw.Elapsed.TotalMilliseconds / ms), gone = way * t; int from = next; bool corner = false;
                while (next < at.Count && !corner && (t >= 1 || until[next] <= gone)) { desk.Move(at[next]); corner = Turns(at, next++); }
                if (t >= 1 && next == at.Count) return;
                if (next == from && next < at.Count) desk.Move(Along(at, until, next, gone)); last = desk.Cursor();
                if (next < at.Count && sw.ElapsedMilliseconds >= glow)
                {
                    double soon = Math.Min(way, gone + way * 60 / ms); int k = next; while (k < at.Count - 1 && until[k] < soon) k++;      // Süzül's own pointer goes along in short pieces
                    overlay.Glide(last, Along(at, until, k, soon), 60); glow = sw.ElapsedMilliseconds + 60;
                }
                Thread.Sleep(4);
            }
        }
        /// <summary>The way bends here by more than about 25 degrees.</summary>
        static bool Turns(List<Point> at, int i)
        {
            if (i + 1 >= at.Count) return false; var a = at[i] - at[i - 1]; var b = at[i + 1] - at[i]; return a.X * b.X + a.Y * b.Y < 0.9 * a.Length * b.Length;
        }
        static Point Along(List<Point> at, double[] until, int next, double gone)
        {
            Point a = at[next - 1], b = at[next]; double piece = until[next] - until[next - 1], k = piece <= 0 ? 1 : (gone - until[next - 1]) / piece;
            return new Point(Math.Round(a.X + (b.X - a.X) * k), Math.Round(a.Y + (b.Y - a.Y) * k));
        }

        // ---- typing

        /// <summary>True when the text went into an address or search box, where Enter only looks something up.</summary>
        bool Type(string field, string text)
        {
            if (field == null) Rest(); text = Selection.Restore(text);
            IntPtr h = Window(); bool quiet = background || Settings.Current.Mouse == "quiet", sends = Sends(h);
            if (field == null) return AtCursor(h, text, sends, null);

            UiElement e = Numbered(field) ?? LearnedBox(field) ?? eyes.Find(field, true, 3000, Cancelled); Check(); if (e != null && e.Kind != "edit" && e.Kind != "combo") throw new PlanException("'" + Short(field, 60) + "' is not a text box");
            if (e == null) { Window(); throw new PlanException("the text box '" + Short(field, 60) + "' was not found" + Nearest(field, true)); }
            if (e.IsPassword) throw new PlanException("this is a password box; the user fills it in");
            var s = Found(e, field); h = Window(); string process = desk.Process(h), value = text.TrimEnd('\n'); int enters = text.Length - value.Length;
            CheckAddress(h, process, e.Name, e.Source, value);
            if (quiet) ShowShadow(s.At);
            else
            {
                // The pointer goes there for the eye; the cursor is set without a click, which could land in the middle of a text or open a list.
                BringToFront(h); Real(s, h, Way.Hover, false); e = s.Element;
                if (desk.SetFocus(e, Cancelled)) overlay.Ripple(s.At); else { Check(); Real(s, h, Way.Click, false); }
            }
            bool search = Safety.IsSearchBox(e.Name), chat = sends && !search && !Safety.IsBrowser(process);      // chat programs only notice what is typed
            if (value.IndexOf('\n') < 0 && !chat && desk.SetValue(e, value, sends && !search, Cancelled))
            {
                Acted(true); Check(); lastField = quiet ? e : null; Confirm(Verify(e.Source, null, value), e.Source);
                if (!search && value.Length > 0) typedText = true;
                if (enters > 0) { searchTyped = search; PressKeys(PlanParser.ParseKey("enter"), "enter"); return false; }
                return search;
            }
            Check(); BringToFront(h); lastField = null;
            if (quiet && !desk.SetFocus(e, Cancelled)) { Check(); Real(s, h, Way.Click, true); }
            Pause(20);
            if (!desk.HasCursor(e, Cancelled))
            {
                Check(); Real(s, h, Way.Click, quiet); Pause(40); if (!desk.HasCursor(e, Cancelled)) { Check(); throw new PlanException("the text box '" + Short(e.Name, 60) + "' did not take the cursor"); }
            }
            return AtCursor(h, text, sends, e);
        }

        /// <summary>field: the box that was asked for by name. Its old text is replaced; without a name the text is added at the cursor.</summary>
        bool AtCursor(IntPtr h, string text, bool sends, UiElement field)
        {
            BringToFront(h); GiveCursor(); FocusInfo f = TypingPlace(h, text.TrimEnd('\n')); string process = desk.Process(h);
            bool search = IsSearch(f) || (field != null && Safety.IsSearchBox(field.Name));
            // In chat, mail and web pages a line break is Shift+Enter, so that text is never sent by accident. A last one is an Enter key and follows its rules.
            string value = sends || f.Kind != "edit" ? text.TrimEnd('\n') : text; int enters = text.Length - value.Length;
            CheckAddress(h, process, f.Name.Length > 0 || field == null ? f.Name : field.Name, f.Source, value);
            WaitForModifiers();
            AutomationElement box = f.Source; string old = value.Length == 0 && field == null ? null : desk.Read(box, Cancelled), content = old, last = value; bool replaced = false;
            IntPtr front = desk.Foreground();
            if (field != null && (old == null ? f.OneLine : old.Trim().Length > 0 && old.Trim('\r', '\n').IndexOf('\n') < 0))
            {
                Stay(h, front); desk.SelectAll(h); replaced = true; content = "";
                if (value.Length == 0) { Stay(h, front); desk.Keys(new ushort[] { 8 }); Acted(true); if (!string.IsNullOrEmpty((desk.Read(box, Cancelled) ?? "").Trim())) result.Verified = false; }
            }
            Stay(h, front); bool inserted = value.Length > 0 && !sends && desk.Insert(h, value);
            if (!inserted)
            {
                bool first = true;
                foreach (string line in value.Split('\n'))
                {
                    if (!first)
                    {
                        Stay(h, front);
                        if (sends) desk.Keys(new ushort[] { 0x10, 0x0D });
                        else if (f.Kind == "edit") desk.Keys(new ushort[] { 0x0D });
                        else { PressKeys(PlanParser.ParseKey("enter"), "enter"); restUntil = 0; Pause(desk.Patience(30)); f = TypingPlace(h, line); box = f.Source; }       // it may press something here
                    }
                    first = false; string[] parts = line.Split('\t');
                    for (int k = 0; k < parts.Length; k++)
                    {
                        if (k > 0)
                        {
                            // A tab can lead into another box, and that may be one for a password.
                            Stay(h, front); desk.Keys(new ushort[] { 9 }); Acted(true); Pause(desk.Patience(30)); f = TypingPlace(h, parts[k]); box = f.Source; last = parts[k]; content = last.Length == 0 ? null : desk.Read(box, Cancelled);
                        }
                        TypeLine(h, front, parts[k]);
                    }
                }
            }
            if (value.Length > 0)
            {
                Acted(true); if (!search) typedText = true;
                if (last.Trim().Length == 0) result.Verified = false; else Confirm(Verify(box, content, last), box);
                if (replaced && old != null && !search && value.IndexOf('\t') < 0) CheckReplaced(old, value, desk.Read(box, Cancelled));
            }
            if (enters > 0) { searchTyped = search; PressKeys(PlanParser.ParseKey("enter"), "enter"); return false; }
            return search;
        }

        void TypeLine(IntPtr h, IntPtr front, string line)
        {
            Func<bool> go = delegate { return !Cancelled() && desk.Foreground() == front; };
            for (int i = 0; i < line.Length; )
            {
                int n = Math.Min(40, line.Length - i); if (i + n < line.Length && char.IsHighSurrogate(line[i + n - 1])) n--;
                Stay(h, front); if (!desk.Text(line.Substring(i, n), go)) { Check(); throw new PlanException(Jumped); }
                Acted(true); i += n;
            }
        }

        /// <summary>The box was filled by name, so its old text must be gone.</summary>
        void CheckReplaced(string old, string value, string now)
        {
            string was = TextTools.Compact(old), want = TextTools.Compact(value), shows = TextTools.Compact(now ?? ""); if (now == null || shows == want) return;
            if (was.Length > 0 && was != want && (shows == was + want || shows == want + was)) throw new PlanException("the old text could not be replaced; the box shows '" + Short(Eyes.HideAddresses(now), 60) + "'");
            result.Verified = false;             // the program changed it, such as 100 to 100,00
        }

        const string Jumped = "another window came to the front while typing";
        // Text must never run into a window that jumped to the front, not even into a question of the same program.
        void Stay(IntPtr h, IntPtr front) { Check(); if (!desk.IsInFront(h) || desk.Foreground() != front) throw new PlanException(Jumped); }

        void GiveCursor() { if (lastField != null) { UiElement e = lastField; lastField = null; desk.SetFocus(e, Cancelled); Check(); } }

        static bool IsSearch(FocusInfo f) { return f != null && (Safety.IsSearchBox(f.Name) || (f.Name.Length == 0 && Safety.IsSearchBox(f.Id))); }

        /// <summary>Where the cursor is. needed: letters, Enter and Space must not go anywhere unknown.</summary>
        FocusInfo Focus(IntPtr h, bool needed)
        {
            FocusInfo f = desk.Focus(Cancelled), classic = desk.ClassicFocus(h); Check();
            if (f == null && classic == null && needed) { f = desk.Focus(Cancelled); Check(); }
            if (f == null) f = classic; else if (classic != null) { f.IsPassword |= classic.IsPassword; f.OneLine = classic.OneLine; }
            if (f == null && needed) throw new PlanException("cannot see where the cursor is; click the text box first");
            return f;
        }
        FocusInfo TypingPlace(IntPtr h, string text)
        {
            while (true)
            {
                FocusInfo f = Focus(h, true); CheckFocus(f, false);
                // On a button letters and spaces are not text, they press things. Digits are fine: a calculator.
                bool wrong = f.Kind == "menu" || (f.Kind == "button" && text.Any(delegate(char c) { return char.IsLetter(c) || char.IsWhiteSpace(c); }));
                if (!wrong) return f;
                if (lastAction < 0 || clock.ElapsedMilliseconds - lastAction > desk.Patience(400)) throw new PlanException("the cursor is not in a text box; it is on '" + Short(Eyes.HideAddresses(f.Name), 40) + "'");
                Pause(20);                      // the program has not moved the cursor yet
            }
        }

        void CheckFocus(FocusInfo f, bool harmlessKey)
        {
            if (f == null) return;
            if (f.IsPassword && !harmlessKey) throw new PlanException("the cursor is in a password box; the user fills it in");
            if (Safety.IsTerminalFocus(f.ClassName, f.Name)) throw new PlanException("the cursor is in a terminal; Süzül does not type there");
        }

        /// <summary>Address bars take more than addresses: scripts for the open page in a browser, any program in Explorer.</summary>
        void CheckAddress(IntPtr h, string process, string name, AutomationElement box, string text)
        {
            if (text.Trim().Length == 0) return;
            if (Safety.IsScriptAddress(text) && (Safety.IsSearchBox(name) || (Safety.IsBrowser(process) && name.Length == 0))) throw new PlanException("only https:// addresses can be opened");
            if (gave && Safety.IsBrowser(process) && (Safety.IsSearchBox(name) || name.Length == 0)) { Match m = Address.Match(text); if (m.Success) AskToLeave(m.Groups[1].Value); }
            if (desk.IsCommandBox(h, name, box, Cancelled) && !Safety.IsKnownPlace(text) && !desk.IsFolder(text)) throw new PlanException("Süzül does not run commands; only an existing folder can be opened in this address bar");
        }
        void WaitForModifiers()
        {
            var sw = Stopwatch.StartNew();
            while (desk.ModifierHeld()) { Check(); if (sw.ElapsedMilliseconds > 2500) throw new PlanException("a Ctrl, Shift, Alt or Windows key is held down"); Thread.Sleep(10); }
        }

        public enum Seen { Yes, Unknown, No }

        /// <summary>Did the typed text arrive? before/after: text of the box (null: cannot be read); caret: text just before the cursor.</summary>
        public static Seen Judge(string typed, string before, string after, string caret)
        {
            string last = typed.Split('\n').Select(delegate(string x) { return x.Trim(); }).LastOrDefault(delegate(string x) { return x.Length > 0; });
            if (last == null) return Seen.Unknown;
            if (last.Length > 60) last = last.Substring(last.Length - 60);
            // Programs correct capitals, quotes and spaces while typing, so compare what stays the same.
            Func<string, string> loose = TextTools.Compact(last).Length > 0 ? (Func<string, string>)TextTools.Compact : delegate(string x) { return Regex.Replace(x, @"\s", ""); };      // only signs: compare them as they are
            string want = loose(last);
            if (caret != null && loose(caret).EndsWith(want, StringComparison.Ordinal)) return Seen.Yes;
            if (after == null || after.Length >= Desk.ReadLimit) return Seen.Unknown;
            if (!loose(after).Contains(want)) return Seen.No;
            return before != null && before == after ? Seen.Unknown : Seen.Yes;           // it said this already
        }

        Seen Verify(AutomationElement box, string before, string typed)
        {
            var sw = Stopwatch.StartNew(); Seen r; string last = typed.Split('\n').Last();
            while (true)
            {
                string after = desk.Read(box, Cancelled), caret = after == null || before != null ? desk.BeforeCursor(box, Math.Min(80, Math.Max(1, last.Length)), Cancelled) : null; Check();
                r = Judge(typed, before, after, caret);
                if (r == Seen.Yes || (after == null && caret == null) || sw.ElapsedMilliseconds > desk.Patience(800 + typed.Length * 2)) return r;
                Thread.Sleep(25);
            }
        }
        void Confirm(Seen s, AutomationElement box)
        {
            if (s == Seen.Unknown) result.Verified = false;
            if (s != Seen.No) return;
            string shows = desk.Read(box, Cancelled) ?? "";
            throw new PlanException("the text did not appear" + (shows.Length > 0 && shows.Length < 200 ? "; the box shows '" + Short(Eyes.HideAddresses(shows), 60) + "'" : ""));
        }

        // ---- keys

        // Shortcuts that only work on the text: no window opens, nothing has to be waited for.
        static readonly HashSet<ushort> TextShortcuts = new HashSet<ushort> { 0x41, 0x42, 0x43, 0x49, 0x55, 0x56, 0x58, 0x59, 0x5A };

        /// <summary>Volume, mute and player as they should be, whatever they are now. Only where Windows does not take or tell it, the key is pressed.</summary>
        void Reach(KeyStroke k)
        {
            Check(); bool sure;
            if (k.State == "pause" || k.State == "play")
            {
                bool play = k.State == "play"; PlayerResult r = desk.Player(play, Cancelled); Check(); if (play && r == PlayerResult.Nothing) OpenPlayer();
                if (play && r == PlayerResult.Nothing && lastApp != null && lastAction >= 0)
                {
                    // The program that this command just opened tells Windows about its player a moment after its window.
                    long until = lastAction + desk.Patience(6000); while (r == PlayerResult.Nothing && clock.ElapsedMilliseconds < until) { Pause(desk.Patience(150)); r = desk.Player(true, Cancelled); Check(); }
                }
                if (r == PlayerResult.Nothing && play && StartOpened()) return;
                if (r == PlayerResult.Nothing) throw new PlanException(play ? "no player is open that could play something; open one first" : "nothing is playing");
                if (r == PlayerResult.Refused) throw new PlanException("the player does not take this from outside; use its own button");
                if (r == PlayerResult.Unknown) desk.Keys(new ushort[] { 0xB3 });
                sure = r == PlayerResult.Done;
            }
            else if (k.State == "volume")
            {
                sure = desk.Volume(k.Level, Cancelled); Check();
                if (!sure) { Repeat(0xAE, 50); Repeat(0xAF, (k.Level + 1) / 2); }                       // to silence first: never too loud on the way
            }
            else { bool off = k.State == "mute"; sure = desk.Mute(off, Cancelled); Check(); if (!sure) desk.Keys(new ushort[] { off ? (ushort)0xAD : (ushort)0xAF }); }      // one step up ends the silence
            Acted(true); if (!sure) result.Verified = false;
        }
        void Repeat(ushort key, int times) { for (int i = 0; i < times; i++) { Check(); desk.Keys(new[] { key }); Thread.Sleep(12); } }

        /// <summary>What these keys do in an Office program instead of what is meant everywhere else; null: nothing special.</summary>
        static string OfficeKey(string process, ushort key)
        {
            string zoom = "; for the zoom use ctrl++ and ctrl+-, or the View tab (Görünüm)";
            if (process == "excel") return key == 0x30 ? "ctrl+0 hides columns in Excel" + zoom : key == 0x74 ? "f5 opens Go To in Excel, it does not refresh" : "f11 makes a chart sheet in Excel, it is not full screen";
            if (process == "winword") return key == 0x30 ? "ctrl+0 changes the paragraph spacing in Word" + zoom : key == 0x74 ? "f5 opens Find and Replace in Word, it does not refresh" : "f11 jumps to the next field in Word, it is not full screen";
            if (process == "powerpnt") return key == 0x30 ? "ctrl+0 does not reset the zoom in PowerPoint" + zoom : key == 0x74 ? "f5 starts the slide show in PowerPoint, it does not refresh; for the show click From Beginning (Baştan) on its tab or press shift+f5" : "f11 is not full screen in PowerPoint";
            return null;
        }
        static bool IsOffice(string process) { return process == "excel" || process == "winword" || process == "powerpnt"; }

        /// <summary>Office has no zoom keys, only Ctrl and the wheel over the page.</summary>
        void Zoom(IntPtr h, int notches)
        {
            BringToFront(h); WaitForModifiers(); WaitForUser(); Point home = desk.Cursor(); Rect r = desk.Bounds(h), page = new Rect(r.X + r.Width * 0.1, r.Y + r.Height * 0.4, r.Width * 0.8, r.Height * 0.45);      // not the ribbon, where the wheel changes tabs
            bool away = !page.Contains(home) || !desk.Reaches(home, h);
            if (away) { Point p = Middle(page); if (!Reach(p, h)) throw new PlanException("the window is covered by another one"); Glide(p, -1); }
            Check(); desk.ZoomWheel(notches, delegate { return !Cancelled() && desk.Reaches(desk.Cursor(), h); }); Check(); if (away && (background || Settings.Current.Mouse == "quiet")) { Thread.Sleep(20); desk.Move(home); }
            Acted(false); result.Verified = false;
        }

        void PressKeys(KeyStroke k, string words)
        {
            if (k.State != null) { Reach(k); return; }
            if (k.Media) { for (int i = 0; i < k.Times; i++) { Check(); desk.Keys(k.Keys); Acted(true); if (i + 1 < k.Times) Thread.Sleep(12); } result.Verified = false; return; }
            Rest(); IntPtr h = Window(); var keys = new List<ushort>(k.Keys);
            bool ctrlOnly = keys.Count == 1 && keys[0] == 0x11;
            if (ctrlOnly && (k.Sign == '+' || k.Sign == '-'))
            {
                // Not every keyboard has a plus key without Shift (Turkish Q); the number pad's works everywhere.
                if (IsOffice(desk.Process(h))) { Zoom(h, k.Sign == '+' ? k.Times : -k.Times); return; }
                keys.Add(k.Sign == '+' ? (ushort)0x6B : (ushort)0x6D);
            }
            else if (k.Sign == 0 && ((keys.Count == 1 && (keys[0] == 0x74 || keys[0] == 0x7A)) || (keys.Count == 2 && keys[0] == 0x11 && keys[1] == 0x30)))
            {
                string other = OfficeKey(desk.Process(h), keys[keys.Count - 1]); if (other != null) throw new PlanException(other);
            }
            else if (k.Sign != 0)
            {
                int v = desk.KeyFor(k.Sign, h); if (v == -1 || (v & 0xFF) == 0xFF) throw new PlanException("this keyboard has no key for '" + k.Sign + "'");
                if ((v & 0x200) != 0 && !keys.Contains(0x11)) keys.Insert(0, 0x11);
                if ((v & 0x400) != 0 && !keys.Contains(0x12)) keys.Insert(0, 0x12);
                if ((v & 0x100) != 0 && !keys.Contains(0x10)) keys.Add(0x10);
                keys.Add((ushort)(v & 0xFF));
            }
            bool ctrl = keys.Contains(0x11), alt = keys.Contains(0x12), enter = keys.Contains(0x0D), space = keys.Contains(0x20) && keys.Count == 1, presses = enter || space;
            ushort main = keys[keys.Count - 1]; bool sign = main >= 0x30 && main <= 0x5A || k.Sign != 0, needed = presses || (sign && !ctrl && !alt);
            bool leaves = keys.All(delegate(ushort v) { return v == 9 || v == 0x1B || v == 0x10; });
            BringToFront(h); GiveCursor(); WaitForModifiers(); IntPtr front = desk.Foreground(); FocusInfo f = null; string agreed = null;
            for (int i = 0; i < k.Times; i++)
            {
                if (i == 0 || presses)                       // the first press can lead to another button or box
                {
                    if (i > 0 && desk.IsInFront(h)) front = desk.Foreground();       // a question of the program itself; it is checked like the first press
                    f = Focus(h, needed); CheckFocus(f, leaves); CheckWriting(h, f, keys, needed);
                    string why = Danger(keys, presses, sign && !ctrl ? (char)main : '\0', alt, h, f);
                    if (why != null && why != agreed && !(k.Times == 1 && WantsClosed(keys)))
                    {
                        string w = Short(desk.Title(h), 40);
                        Ask("“" + words + "” tuşuna basayım mı? " + why + " (" + w + ")", "Press “" + words + "”? " + why + " (" + w + ")", "pressing " + words);
                        if (Window() != h) throw new PlanException("the window changed while waiting for the answer");
                        BringToFront(h); WaitForModifiers(); front = desk.Foreground(); FocusInfo g = Focus(h, needed); CheckFocus(g, false);
                        if (Danger(keys, presses, sign && !ctrl ? (char)main : '\0', alt, h, g) != why) throw new PlanException("the screen changed while waiting for the answer");
                        agreed = why; f = g;
                    }
                }
                Stay(h, front); desk.Keys(keys); if (enter) searchTyped = false;
                if (i + 1 < k.Times) Pause(presses && f.Kind != "edit" ? desk.Patience(60) : 12);
            }
            bool quietKey = !enter && !keys.Contains(0x1B) && !alt && (ctrl ? TextShortcuts.Contains(main) && keys.Count == 2 : main < 0x70 || main > 0x7B);
            Acted(quietKey && main != 9 && !(main >= 0x21 && main <= 0x22)); systemMenu = (alt && main == 0x20) || (systemMenu && main >= 0x25 && main <= 0x28);
            // Other shortcuts and Enter may open or close a window; what comes next should work in the right one.
            if (quietKey) { if (main == 9) RestLater(60, false); result.Verified = false; }
            else { RestLater(150, true); if (openClick && turned != null && !Worked(0)) result.Verified = false; turned = null; openClick = true; clickedIn = h; }
        }

        // "Sekmeyi kapat" is the yes already, for one tab or window. The program itself asks about work that is not saved.
        PlanResult closedFor;
        static readonly Regex CloseThis = new Regex(@"\b(sekmeyi|pencereyi|sayfayi)\b.*\bkapat|\bclose\b.*\b(tab|window)\b"), CloseMany = new Regex(@"\b(butun|tum|hepsi\w*|diger\w*|all|every|other)\b");
        bool WantsClosed(List<ushort> keys)
        {
            bool close = keys.Count == 2 && (keys.Contains(0x11) && (keys.Contains(0x57) || keys.Contains(0x73)) || keys.Contains(0x12) && keys.Contains(0x73)); if (!close || ReferenceEquals(closedFor, result)) return false;
            string said = TextTools.Norm(Foreign.EnglishOr(context.Words ?? "")); if (!CloseThis.IsMatch(said) || CloseMany.IsMatch(said)) return false; closedFor = result; return true;
        }

        /// <summary>Why this press needs a yes; null when it does not. letter: without Ctrl, it may press a button of a dialog.</summary>
        string Danger(List<ushort> keys, bool presses, char letter, bool alt, IntPtr h, FocusInfo f)
        {
            string process = desk.Process(h), title = desk.FrontTitle(h); bool enter = keys.Contains(0x0D), sends = Sends(h), box = f != null && (f.Kind == "edit" || f.Kind == "combo"), button = f != null && (f.Kind == "button" || f.Kind == "menu");
            if (enter && box) CheckBoxText(h, process, f);
            string why = Safety.DangerousKeys(keys, process, sends && !searchTyped, sends); if (why != null) return why;
            if (enter && !button) { string d = desk.DefaultButton(h); if (Safety.IsDangerousPress(d, "button", process, title, typedText)) return Settings.Quote(Short(d, 60)); }
            if (systemMenu && (enter || letter != '\0')) return Settings.L("Pencereyi kapatabilir.", "It may close the window.");
            if (presses && button)
            {
                if (Safety.IsDangerousPress(f.Name, f.Kind, process, title, typedText)) return Settings.Quote(Short(f.Name, 60));
                if (f.Name.Trim().Length == 0 && sends) return Settings.L("Bu düğmenin adı yok.", "This button has no name.");
            }
            if (presses && f != null && !box)
            {
                string question = Question(f.Name, f.Source, new Point()); if (question != null) return Settings.Quote(Short(f.Name, 40)) + " · " + Settings.Quote(question);
                if (enter && Safety.RunsWhenOpened(f.Name)) return Settings.Quote(Short(f.Name, 60));
            }
            if (letter != '\0' && (alt || !box) && (button || desk.TakesLetters(h)))
            {
                string b = PressedBy(letter, h, process, title); if (b != null) return Settings.Quote(Short(b, 60));
            }
            return null;
        }

        /// <summary>The risky button or menu entry that this letter may press. One that does not tell its letter counts.</summary>
        string PressedBy(char letter, IntPtr h, string process, string title)
        {
            IntPtr dialog = desk.FrontWindow(h); Rect area = desk.Bounds(dialog); string l = TextTools.Norm(letter.ToString());
            foreach (UiElement e in eyes.List(false))
            {
                if ((e.Kind != "button" && e.Kind != "menu") || (dialog != h && !area.IntersectsWith(e.Bounds)) || !Safety.IsDangerousPress(e.Name, e.Kind, process, title, typedText)) continue;
                string key = TextTools.Norm(desk.AccessKey(e, Cancelled)); Check(); if (key.Length == 0 || key.EndsWith(l, StringComparison.Ordinal)) return e.Name;
            }
            return null;
        }

        /// <summary>Enter opens what stands in an address bar, also when it was put together in several steps.</summary>
        void CheckBoxText(IntPtr h, string process, FocusInfo f)
        {
            bool command = desk.IsCommandBox(h, f.Name, f.Source, Cancelled); if (!command && !(Safety.IsBrowser(process) && (IsSearch(f) || searchTyped))) return;
            string text = desk.Read(f.Source, Cancelled); Check();
            if (command && (text == null || (!Safety.IsKnownPlace(text) && !desk.IsFolder(text)))) throw new PlanException("Süzül does not run commands; only an existing folder can be opened in this address bar");
            if (!command && Safety.IsScriptAddress(text)) throw new PlanException("only https:// addresses can be opened");
        }

        // ---- scrolling and windows

        void Scroll(string way, int amount)
        {
            IntPtr h = Window(); bool side = way == "left" || way == "right"; int n = way == "up" || way == "right" ? amount : -amount;
            if (background || Settings.Current.Mouse == "quiet")
            {
                NeedInput(h); bool moved = desk.ScrollQuiet(h, side, n, Cancelled); Check(); Acted(false); if (!moved) result.Verified = false; return;
            }
            NeedInput(h); if (desk.Minimized(h)) BringToFront(h);
            WaitForUser(); Point p = desk.Cursor(); Rect r = desk.Bounds(h);
            if (!r.Contains(p) || !desk.Reaches(p, h))
            {
                p = Middle(r); if (!Reach(p, h)) throw new PlanException("the window is covered by another one");
                Glide(p, -1);
            }
            desk.Wheel(side, n); Acted(false); result.Verified = false;
        }

        void ShowDesktop()
        {
            IntPtr f = desk.Foreground(); desk.ShowDesktop(); Acted(false); lastField = null; if (f == IntPtr.Zero || !eyes.IsUsable(f)) return;
            var sw = Stopwatch.StartNew();
            while (!desk.Minimized(f) && desk.Shown(f)) { Check(); if (sw.ElapsedMilliseconds > desk.Patience(1500)) { result.Verified = false; return; } Thread.Sleep(15); }      // an open question keeps its window up
        }

        void Arrange(string how)
        {
            if (Placed(how)) return; if (how == "desktop") { ShowDesktop(); return; }
            IntPtr h = Window(); if (how == "front") { BringToFront(h); background = false; Acted(true); return; }
            NeedInput(h); desk.Show(h, how == "minimize" ? Native.SW_MINIMIZE : how == "maximize" ? Native.SW_MAXIMIZE : Native.SW_RESTORE); Acted(false);
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 1500)
            {
                bool min = desk.Minimized(h), max = desk.Maximized(h);
                if (how == "minimize" ? min : how == "maximize" ? max && !min : !min && !max) return;
                Check(); Thread.Sleep(15);
            }
            throw new PlanException("the window did not " + how);
        }

        void Target(string name)
        {
            List<IntPtr> l = eyes.Windows(name); if (l.Count == 0) throw new PlanException("'" + Short(name, 60) + "' is not open");
            IntPtr h = l.FirstOrDefault(delegate(IntPtr x) { return !desk.Blocked(x); }); if (h == IntPtr.Zero) throw new PlanException("this window is private; Süzül does not touch it");
            eyes.Target = h; lastField = null; lastApp = name; background = !desk.IsInFront(h);
            if (background && desk.Minimized(h)) desk.Show(h, Native.SW_SHOWNOACTIVATE);              // a minimised window shows no controls
        }

        void Close(string name)
        {
            List<IntPtr> l = eyes.Windows(name); if (l.Count == 0) throw new PlanException("'" + Short(name, 60) + "' is not open");
            if (l.Any(desk.Blocked)) throw new PlanException("Süzül does not close this program");
            foreach (IntPtr h in l) NeedInput(h);
            if (l.Count > 1) Ask("“" + Short(name, 40) + "” için " + l.Count + " pencere açık. Hepsini kapatayım mı?", "“" + Short(name, 40) + "” has " + l.Count + " windows open. Close all of them?", "closing " + l.Count + " windows");
            foreach (IntPtr h in l) if (desk.Exists(h)) desk.Close(h);
            Acted(false); lastField = null; var sw = Stopwatch.StartNew(); List<IntPtr> left;
            while (true)
            {
                left = l.Where(desk.Shown).ToList(); if (left.Count == 0) break;
                Check(); if (sw.ElapsedMilliseconds > desk.Patience(3000)) break;
                Thread.Sleep(20);
            }
            if (left.Count > 0) { eyes.Target = left[0]; background = !desk.IsInFront(left[0]); throw new PlanException("'" + Short(name, 60) + "' did not close; it may be asking whether to save"); }
            if (l.Contains(eyes.Target)) { eyes.Target = IntPtr.Zero; background = false; }
            lastApp = null;
        }

        // ---- opening

        void Open(string what)
        {
            lastField = null; background = false; if (FileFinder.IsTicket(what)) { OpenFound(what); return; }
            if (Regex.IsMatch(what, @"^ms-settings:", RegexOptions.IgnoreCase))
            {
                if (!Regex.IsMatch(what, @"^ms-settings:[a-z0-9\-]*$", RegexOptions.IgnoreCase)) throw new PlanException("this is not a settings page");
                Launch(delegate { desk.OpenAddress(what); }, delegate(IntPtr h) { return desk.Process(h) == "systemsettings" || TextTools.Norm(desk.Title(h)) == "ayarlar" || TextTools.Norm(desk.Title(h)) == "settings"; }, Settings.L("Ayarlar", "Settings"), true);
                return;
            }
            if (Regex.IsMatch(what, @"^[a-z][a-z0-9+.\-]*:", RegexOptions.IgnoreCase)) { OpenWeb(what); return; }

            if (Safety.IsBlockedApp(what)) throw new PlanException("Süzül does not open this program");
            AppEntry a = FindApp(KnownApps(TimeSpan.FromMinutes(5), false), what);
            if (a == null) a = FindApp(KnownApps(TimeSpan.FromSeconds(20), true), what);                      // installed a moment ago
            // Programs without a Start menu entry can still be open.
            List<IntPtr> open = eyes.Windows(a == null ? what : a.Name); if (open.Count == 0) open = eyes.Windows(what);
            if (a == null && open.Count == 0)
            {
                string problem; lock (appGate) problem = appsProblem;
                throw new PlanException(problem == null ? "there is no program called '" + Short(what, 60) + "'" : "the Start menu could not be read: " + problem);
            }
            if (a != null && Safety.IsBlockedApp(a.Name)) throw new PlanException("Süzül does not open this program");
            if (open.Count > 0)
            {
                IntPtr h = open.FirstOrDefault(delegate(IntPtr x) { return !desk.Blocked(x); }); if (h == IntPtr.Zero) throw new PlanException("this window is private; Süzül does not touch it");
                eyes.Target = h; lastApp = a == null ? what : a.Name; BringToFront(h); Acted(true); return;
            }
            if (Safety.IsDangerousName(a.Name)) Ask("“" + a.Name + "” açılsın mı?", "Open “" + a.Name + "”?", "opening '" + a.Name + "'");
            string name = a.Name; Launch(delegate { desk.OpenApp(a.Id); }, delegate(IntPtr h) { return false; }, name, false);
        }

        /// <summary>Starts something and waits for its window. "fits" recognises the window when the name alone does not.</summary>
        void Launch(Action start, Func<IntPtr, bool> fits, string name, bool mayBeOpen)
        {
            HashSet<IntPtr> before = desk.ShownWindows(); start(); Acted(false); lastApp = name;
            var sw = Stopwatch.StartNew(); IntPtr candidate = IntPtr.Zero; long since = 0;
            while (sw.ElapsedMilliseconds < 12000)
            {
                Check(); IntPtr front = desk.Foreground(); IntPtr h = IntPtr.Zero;
                if (eyes.IsUsable(front) && fits(front)) h = front;
                if (h == IntPtr.Zero) h = eyes.Windows(name).FirstOrDefault(delegate(IntPtr w) { return mayBeOpen || !before.Contains(w); });
                // Some programs name their window differently: take a new front window once it stays for a moment.
                if (h == IntPtr.Zero && front != IntPtr.Zero && !before.Contains(front) && eyes.IsUsable(front) && !desk.Blocked(front))
                {
                    if (front != candidate) { candidate = front; since = sw.ElapsedMilliseconds; }
                    else if (sw.ElapsedMilliseconds - since > 350) h = front;
                }
                if (h != IntPtr.Zero) { eyes.Target = h; Window(); BringToFront(h); return; }
                Thread.Sleep(20);
            }
            throw new PlanException("no window of '" + Short(name, 60) + "' appeared");
        }

        void OpenWeb(string address)
        {
            Uri u;
            if (!Regex.IsMatch(address, @"^https://[^\s""<>\\^`{|}]+$", RegexOptions.IgnoreCase) || !Uri.TryCreate(address, UriKind.Absolute, out u) || u.Scheme != "https" || u.Host.Length == 0 || u.UserInfo.Length > 0) throw new PlanException("only https:// addresses can be opened");
            AskToLeave(u.Host); var before = new Dictionary<IntPtr, string>(); foreach (IntPtr h in desk.ShownWindows()) before[h] = desk.Title(h);
            IntPtr old = desk.Foreground(); desk.OpenAddress(u.AbsoluteUri); Acted(false); lastApp = null; var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 10000)
            {
                Check(); IntPtr f = desk.Foreground();
                if (f != IntPtr.Zero && eyes.IsUsable(f))
                {
                    string title; bool browser = Safety.IsBrowser(desk.Process(f)), changed = !before.TryGetValue(f, out title) || title != desk.Title(f);
                    // A browser that was already in front and shows the same title: nothing more can be seen from outside.
                    if ((browser && changed) || ((browser || f != old) && sw.ElapsedMilliseconds > 2500))
                    {
                        eyes.Target = f; Window(); if (!changed) result.Verified = false; return;
                    }
                }
                Thread.Sleep(20);
            }
            throw new PlanException("the browser did not come to the front");
        }

        // ---- drawing

        static int ReadingTime(string s) { return Math.Min(20000, 4000 + (s ?? "").Length * 60); }
        void Draw(PlanStep s)
        {
            double x, y; Spot p;
            if (PlanParser.TrySpot(s.Name, out x, out y))
            {
                Window(); p = new Spot { At = OnScreen(s.Name) };
            }
            else { UiElement e = Numbered(s.Name) ?? Need(s.Name, 3000); p = new Spot { Element = e, At = Middle(e.Bounds) }; }
            int ms = ReadingTime(s.Second); Rect r = p.Element != null ? p.Element.Bounds : new Rect(p.At.X - 45, p.At.Y - 22, 90, 44); pointed = r;
            if (s.Op == "point") overlay.Arrow(p.At, s.Second, ms); else if (s.Op == "box") overlay.Box(r, s.Second, ms); else overlay.Circle(r, s.Second, ms);
        }
    }
}
