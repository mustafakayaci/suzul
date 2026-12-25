// The desktop as the hands use it, on Windows: windows, mouse, keys, controls and programs.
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
}
