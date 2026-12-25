// What the eyes ask Windows: the controls of a window through UI Automation, and its picture.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public sealed partial class Eyes
    {
        static readonly HashSet<string> ShellClasses = new HashSet<string>(new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "ForegroundStaging", "TaskListThumbnailWnd", "tooltips_class32", "#32768", "IME", "MSCTFIME UI" });

        static readonly HashSet<string> ShellPrograms = new HashSet<string>(new[] { "searchhost", "searchapp", "startmenuexperiencehost", "shellexperiencehost", "textinputhost", "lockapp", "logonui", "widgets", "shellhost" });

        // The target with its menus, drop-downs and dialogs; front window first. Not a private one: Windows' own question for a PIN is owned by the program that asked for it.
        internal List<IntPtr> Roots(IntPtr main)
        {
            var l = new List<IntPtr>();
            uint pid = Native.ProcessId(main), inner = Native.ProcessId(Native.ProgramWindow(main)), thread = Native.ThreadId(main);
            bool shell = Native.ProcessName(main) == "explorer";
            foreach (IntPtr h in Native.TopWindows())
            {
                if (h == main || l.Count >= 6 || !Native.IsWindowVisible(h)) continue;
                uint p = Native.ProcessId(h);
                bool owned = Native.BelongsTo(h, main);
                if (!owned && p != pid && p != inner) continue;
                if (!owned)
                {
                    // Menus often have no owner. In Explorer the taskbar and the desktop share the process, so the thread must fit too.
                    if (Native.Title(h).Length > 0 && Native.ClassName(h) != "Xaml_WindowedPopupClass") continue;
                    if (shell && (Native.ThreadId(h) != thread || ShellClasses.Contains(Native.ClassName(h)) && Native.ClassName(h) != "#32768")) continue;
                }
                if (Native.ClassName(h) == "tooltips_class32" || (Native.ExStyle(h) & 0x20) != 0 || !Native.Shown(h) || isOwn(h)) continue;
                Native.RECT r = Native.Bounds(h);
                if (r.Width > 8 && r.Height > 8 && !Safety.IsBlockedWindow(h)) l.Add(h);
            }
            l.Add(main);
            return l;
        }

        /// <summary>Click-through overlays and floating tools.</summary>
        static bool Floats(IntPtr h) { long ex = Native.ExStyle(h); return (ex & 0x20) != 0 || ((ex & 0x80) != 0 && (ex & 0x08000000) != 0); }
        /// <summary>The taskbar, the desktop and the like.</summary>
        static bool IsShell(IntPtr h) { return ShellClasses.Contains(Native.ClassName(h)) || ShellPrograms.Contains(Native.ProcessName(h)); }

        static readonly Dictionary<ControlType, string> Kinds = new Dictionary<ControlType, string> {
            { ControlType.Button, "button" }, { ControlType.SplitButton, "button" }, { ControlType.HeaderItem, "button" }, { ControlType.Hyperlink, "link" },
            { ControlType.ListItem, "item" }, { ControlType.DataItem, "item" }, { ControlType.TreeItem, "item" }, { ControlType.TabItem, "tab" },
            { ControlType.CheckBox, "check" }, { ControlType.RadioButton, "check" }, { ControlType.ComboBox, "combo" },
            { ControlType.Edit, "edit" }, { ControlType.Document, "edit" }, { ControlType.MenuItem, "menu" } };
        static Condition Of(IEnumerable<ControlType> types)
        {
            return new AndCondition(
                new OrCondition(types.Select(delegate(ControlType t) { return (Condition)new PropertyCondition(AutomationElement.ControlTypeProperty, t); }).ToArray()),
                new PropertyCondition(AutomationElement.IsEnabledProperty, true), new PropertyCondition(AutomationElement.IsOffscreenProperty, false));
        }
        static readonly Condition Anything = Of(Kinds.Keys);
        static readonly Condition Toggles = new AndCondition(Of(new[] { ControlType.Button, ControlType.SplitButton, ControlType.CheckBox, ControlType.RadioButton, ControlType.MenuItem }),
            new OrCondition(new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.RadioButton)));
        static readonly Condition Texts = new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text), new PropertyCondition(AutomationElement.IsOffscreenProperty, false));
        static readonly Condition Passwords = new PropertyCondition(AutomationElement.IsPasswordProperty, true);

        static CacheRequest Cache(bool full, bool states)
        {
            var c = new CacheRequest();
            c.Add(AutomationElement.NameProperty); c.Add(AutomationElement.BoundingRectangleProperty);
            if (!full) return c;
            c.Add(AutomationElement.ControlTypeProperty); c.Add(AutomationElement.IsPasswordProperty); c.Add(AutomationElement.HelpTextProperty);
            c.Add(AutomationElement.HasKeyboardFocusProperty); c.Add(ValuePattern.IsReadOnlyProperty);
            if (states) { c.Add(TogglePattern.ToggleStateProperty); c.Add(SelectionItemPattern.IsSelectedProperty); }
            return c;
        }

        // Asks one window for its controls in a single round trip per window.
        static List<AutomationElement> Ask(IntPtr h, Condition condition, bool full, bool states, Func<bool> cancelled)
        {
            if (Native.IsHungAppWindow(h)) return new List<AutomationElement>();
            List<AutomationElement> found = null;
            try
            {
                bool ok = Patient.Run(delegate
                {
                    using (Cache(full, states).Activate()) found = AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, condition).Cast<AutomationElement>().ToList();
                }, 4000, cancelled);
                return ok && found != null ? found : new List<AutomationElement>();
            }
            catch (InvalidOperationException e)
            {
                // The window closed or its program is starting or ending: nothing to see right now, the caller polls or reports.
                if (e.InnerException is ElementNotAvailableException || e.InnerException is COMException || e.InnerException is ArgumentException || e.InnerException is InvalidOperationException || e.InnerException is TimeoutException) return new List<AutomationElement>();
                throw;
            }
            catch (TimeoutException) { return new List<AutomationElement>(); }       // several calls hang already; the hands report it
        }

        /// <summary>The controls of one window. Empty when it is closing or does not answer.</summary>
        static List<Raw> Ask(IntPtr h, Wanted what, bool states, Func<bool> cancelled)
        {
            bool full = what == Wanted.Controls || what == Wanted.Toggles; Condition c = what == Wanted.Controls ? Anything : what == Wanted.Toggles ? Toggles : what == Wanted.Texts ? Texts : what == Wanted.Passwords ? Passwords : Photos; var l = new List<Raw>();
            foreach (AutomationElement e in Ask(h, c, full, states, cancelled))
            {
                var r = new Raw { Bounds = e.Cached.BoundingRectangle, Source = e }; l.Add(r); if (!full) { r.Name = Clean(e.Cached.Name); continue; }
                ControlType t = e.Cached.ControlType; string kind; if (!Kinds.TryGetValue(t, out kind)) continue; object ro = e.GetCachedPropertyValue(ValuePattern.IsReadOnlyProperty, true);
                r.Kind = kind; r.ReadOnly = ro is bool && (bool)ro; r.Page = t == ControlType.Document && r.ReadOnly; r.IsPassword = e.Cached.IsPassword; r.Focused = e.Cached.HasKeyboardFocus; r.Name = NameOf(e); r.On = states ? StateOf(e, kind) : null;
            }
            return l;
        }
        // From the cache of the element. Modern switches are buttons that can be toggled; lists and tabs also have a "selected" state, but nobody switches those on.
        static bool? StateOf(AutomationElement e, string kind)
        {
            if (kind != "check" && kind != "button" && kind != "menu") return null;
            bool? on = IsOn(e.GetCachedPropertyValue(TogglePattern.ToggleStateProperty, true));
            return on != null || kind != "check" ? on : IsOn(e.GetCachedPropertyValue(SelectionItemPattern.IsSelectedProperty, true));
        }

        /// <summary>A toggle state, a "selected" value, or their names as the hands get them. null: neither on nor off.</summary>
        internal static bool? IsOn(object state)
        {
            if (state is bool) return (bool)state;
            string s = state is ToggleState ? state.ToString() : state as string;
            return s == "On" || s == "Selected" ? true : s == "Off" || s == "NotSelected" ? false : (bool?)null;
        }

        // From the cache of the element. Empty: it does not say what it is.
        static string NameOf(AutomationElement e) { string name = Clean(e.Cached.Name); return name.Length == 0 ? Clean(e.Cached.HelpText) : name; }

        /// <summary>The element as it is at this moment, in one call to its program. False: hidden or gone. Throws when it no longer exists.</summary>
        internal static bool Refresh(UiElement e, out Rect bounds, out string name, out bool enabled)
        {
            var c = new CacheRequest();
            c.Add(AutomationElement.NameProperty); c.Add(AutomationElement.HelpTextProperty); c.Add(AutomationElement.BoundingRectangleProperty); c.Add(AutomationElement.IsOffscreenProperty); c.Add(AutomationElement.IsEnabledProperty);
            AutomationElement now = e.Source.GetUpdatedCache(c); bounds = now.Cached.BoundingRectangle; name = NameOf(now); if (name.Length == 0 && e.Kind == "edit") name = NoName; enabled = now.Cached.IsEnabled;
            return !now.Cached.IsOffscreen && !bounds.IsEmpty;
        }

        static readonly Condition Photos = new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Image), new PropertyCondition(AutomationElement.IsOffscreenProperty, false));

        /// <summary>The target as it looks now, without its password boxes and also when other windows cover it. null: it cannot be seen. For the text in a picture.</summary>
        internal Bitmap Picture(out Rect area)
        {
            IntPtr h = Target; area = Rect.Empty; if (!Allowed(h)) return null; List<IntPtr> roots = Roots(h); Native.RECT r; Bitmap b = Shoot(roots, out r); if (b == null) return null; area = new Rect(r.Left, r.Top, r.Width, r.Height);
            using (Graphics g = Graphics.FromImage(b)) foreach (IntPtr w in roots) foreach (AutomationElement e in Ask(w, Passwords, false, false, null)) if (!e.Cached.BoundingRectangle.IsEmpty) Cover(g, e.Cached.BoundingRectangle, r); return b;
        }

        /// <summary>Reads only a strip around the point, which is much faster than the whole window.</summary>
        public UiElement TextAt(System.Windows.Point p)
        {
            IntPtr h = Target; if (!Allowed(h)) return null;
            Native.RECT area; List<OcrLine> lines;
            using (Bitmap b = Shoot(Roots(h), out area))
            {
                if (b == null) return null;
                Rectangle strip = Rectangle.Intersect(new Rectangle((int)p.X - area.Left - 260, (int)p.Y - area.Top - 50, 520, 100), new Rectangle(0, 0, b.Width, b.Height)); if (strip.Width < 8 || strip.Height < 8) return null;
                using (Bitmap part = b.Clone(strip, b.PixelFormat)) lines = PixelReader.Read(part, area.Left + strip.X, area.Top + strip.Y, null);
            }
            if (lines == null) return null;
            foreach (OcrLine l in lines) { Rect r = l.Bounds; r.Inflate(12, 6); if (r.Contains(p)) return new UiElement { Name = l.Text, Norm = TextTools.Norm(l.Text), Kind = "text", Bounds = l.Bounds }; }
            return null;
        }

        // ---- pixels

        // Recognised text of the target; the last answer again while the picture has not changed.
        List<OcrLine> Text(List<IntPtr> roots, List<Seen> seen, Func<bool> cancelled)
        {
            Native.RECT area; string key = Key(roots);
            using (Bitmap b = Shoot(roots, out area))
            {
                if (b == null) return new List<OcrLine>();
                using (Graphics g = Graphics.FromImage(b)) foreach (Seen s in seen) if (s.E.IsPassword) Cover(g, s.E.Bounds, area);
                ulong hash = Hash(b); PixelText p; lock (gate) p = pixels;
                if (p != null && p.Key == key && p.Hash == hash) return p.Lines;
                List<OcrLine> lines = PixelReader.Read(b, area.Left, area.Top, cancelled);
                if (lines == null) return new List<OcrLine>();
                lock (gate) pixels = new PixelText { Key = key, Hash = hash, Lines = lines };
                return lines;
            }
        }
        static ulong Hash(Bitmap b)
        {
            byte[] d = Pictures.Bytes(b); ulong h = 14695981039346656037UL;
            for (int i = 0; i + 8 <= d.Length; i += 8) h = unchecked((h ^ BitConverter.ToUInt64(d, i)) * 1099511628211UL);
            return h;
        }
        static void Cover(Graphics g, Rect r, Native.RECT area)
        {
            g.FillRectangle(Brushes.Black, (float)(r.X - area.Left), (float)(r.Y - area.Top), (float)r.Width, (float)r.Height);
        }

        /// <summary>The target with its menus and dialogs, also when other windows cover it. Null when there is nothing to see.</summary>
        Bitmap Shoot(List<IntPtr> roots, out Native.RECT area)
        {
            IntPtr main = roots[roots.Count - 1]; area = Native.VisibleBounds(main);
            if (Native.IsIconic(main) || area.Width < 2 || area.Height < 2 || area.Width > 16000 || area.Height > 16000) return null;
            for (int i = 0; i < roots.Count - 1; i++)
            {
                Native.RECT r = Native.VisibleBounds(roots[i]);
                area.Left = Math.Min(area.Left, r.Left); area.Top = Math.Min(area.Top, r.Top); area.Right = Math.Max(area.Right, r.Right); area.Bottom = Math.Max(area.Bottom, r.Bottom);
            }
            var all = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppRgb); bool good = false;
            try
            {
                using (Graphics g = Graphics.FromImage(all))
                    for (int i = roots.Count - 1; i >= 0; i--)
                        using (Bitmap one = Print(roots[i]))
                        {
                            Native.RECT full = Native.Bounds(roots[i]), v = Native.VisibleBounds(roots[i]);
                            if (one != null && !Pictures.IsBlack(one))
                            {
                                double k = Native.DrawnScale(roots[i]); if (k < 1 && !Pictures.OnlyCorner(one, k)) k = 1;
                                g.DrawImage(one, new RectangleF(v.Left - area.Left, v.Top - area.Top, v.Width, v.Height), new RectangleF((float)((v.Left - full.Left) * k), (float)((v.Top - full.Top) * k), (float)(v.Width * k), (float)(v.Height * k)), GraphicsUnit.Pixel);
                            }
                            else if (!FromScreen(g, roots, roots[i], v, area) && i == roots.Count - 1) return null;
                        }
                good = true; return all;
            }
            finally { if (!good) all.Dispose(); }
        }

        static Bitmap Print(IntPtr h)
        {
            Native.RECT r = Native.Bounds(h); if (r.Width < 2 || r.Height < 2 || Native.IsHungAppWindow(h)) return null;
            var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb); bool ok = false, over = false;
            try
            {
                over = Patient.Run(delegate
                {
                    using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); try { ok = Native.PrintWindow(h, dc, 2); } finally { g.ReleaseHdc(dc); } }    // 2: PW_RENDERFULLCONTENT
                }, 2000, null);
                return over && ok ? b : null;
            }
            finally { if (over && !ok) b.Dispose(); }                 // when the call is still running, the bitmap belongs to it
        }

        // Straight from the screen. Everything that lies over the window is blacked out: it may be private, and it is not the target.
        bool FromScreen(Graphics g, List<IntPtr> roots, IntPtr h, Native.RECT v, Native.RECT area)
        {
            IntPtr dc = g.GetHdc(); bool ok;
            try { ok = Native.CopyScreen(dc, v.Left - area.Left, v.Top - area.Top, v.Width, v.Height, v.Left, v.Top); } finally { g.ReleaseHdc(dc); }
            if (!ok) return false;
            var window = new Rectangle(v.Left, v.Top, v.Width, v.Height);
            foreach (IntPtr o in Native.TopWindows())
            {
                if (o == h) break;
                if (roots.Contains(o) || !Native.Shown(o) || (Native.ExStyle(o) & 0x20) != 0 || AnswerCard.IsHidden(o)) continue;
                Native.RECT r = Native.VisibleBounds(o); Rectangle c = Rectangle.Intersect(window, new Rectangle(r.Left, r.Top, Math.Max(0, r.Width), Math.Max(0, r.Height)));
                if (c.Width > 0 && c.Height > 0) g.FillRectangle(Brushes.Black, c.X - area.Left, c.Y - area.Top, c.Width, c.Height);
            }
            return true;
        }

        public byte[] Capture(int maxEdge)
        {
            AdoptNewWindow();
            IntPtr h = Target; lock (gate) capture = null;
            if (!Allowed(h)) return null;
            List<IntPtr> roots = Roots(h); Native.RECT place = Native.Bounds(h), area;
            using (Bitmap b = Shoot(roots, out area))
            {
                if (b == null) return null;
                using (Graphics g = Graphics.FromImage(b))
                    foreach (IntPtr r in roots) foreach (AutomationElement e in Ask(r, Passwords, false, false, null)) if (!e.Cached.BoundingRectangle.IsEmpty) Cover(g, e.Cached.BoundingRectangle, area);
                System.Drawing.Size s = Pictures.Fit(b.Width, b.Height, maxEdge); byte[] jpeg;
                if (s.Width == b.Width && s.Height == b.Height) jpeg = Pictures.Jpeg(b, 75);
                else using (Bitmap small = Pictures.Scale(b, s.Width, s.Height, InterpolationMode.HighQualityBicubic)) jpeg = Pictures.Jpeg(small, 75);
                lock (gate)
                {
                    capture = new CaptureInfo { X = area.Left, Y = area.Top, Width = area.Width, Height = area.Height, ImageWidth = s.Width, ImageHeight = s.Height };
                    captureWindow = h; captureRect = place; captureAt = clock.ElapsedMilliseconds;
                }
                return jpeg;
            }
        }

        static readonly Dictionary<string, string> descriptions = new Dictionary<string, string>();
        internal static string Description(IntPtr h)
        {
            string path = Native.ProcessPath(Native.ProcessId(Native.ProgramWindow(h))), d; if (path.Length == 0) return "";
            lock (descriptions) if (descriptions.TryGetValue(path, out d)) return d;
            try { d = (FileVersionInfo.GetVersionInfo(path).FileDescription ?? "").Trim(); } catch (FileNotFoundException) { d = ""; }
            if (d.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) d = d.Substring(0, d.Length - 4);
            lock (descriptions) descriptions[path] = d;
            return d;
        }

        static bool IsFlyout(IntPtr h) { return Native.ClassName(h) == "Xaml_WindowedPopupClass"; }
    }
}
