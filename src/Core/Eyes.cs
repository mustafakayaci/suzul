using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using Rect = System.Windows.Rect;

namespace Suzul
{

    public sealed partial class Eyes : IEyes, IWindowWatch, IPointReader, ISwitchReader, IControlReader
    {
        sealed class Seen { public UiElement E; public bool ReadOnly, Focused; }
        sealed class Snapshot { public string Key; public long At; public List<Seen> Items; public List<Rect> Nameless; }
        sealed class PixelText { public string Key; public ulong Hash; public List<OcrLine> Lines; }

        const int Few = 8;                    // fewer controls than this: the program does not describe itself, read the pixels
        readonly Func<IntPtr, bool> isOwn;
        readonly object gate = new object();
        readonly uint self = (uint)Process.GetCurrentProcess().Id;
        internal bool AllowOwnProcess;        // for the automatic tests only: their window lives in this process
        IntPtr target; string targetProgram = "";
        HashSet<IntPtr> known; bool watching;
        Snapshot last; PixelText pixels;
        CaptureInfo capture; IntPtr captureWindow; Native.RECT captureRect; long captureAt;
        readonly Stopwatch clock = Stopwatch.StartNew();
        const int PictureLife = 120000;       // ms; later the page has probably changed
        Snapshot shown;                       // the newest list, also when it may no longer be used for clicking
        long actedAt = -100000; Snapshot beforeAct;

        public Eyes(Func<IntPtr, bool> isOwnWindow) { isOwn = isOwnWindow ?? delegate { return false; }; }

        public IntPtr Target
        {
            get { lock (gate) return target; }
            set
            {
                string p = value == IntPtr.Zero ? "" : Native.ProcessName(value);
                lock (gate) { if (target != value) { target = value; last = null; pixels = null; } targetProgram = p; if (!watching) known = null; }
            }
        }

        /// <summary>Null when there is no picture of the window that is worked on now, it is old, or the window changed size since. Follows a window that only moved.</summary>
        public CaptureInfo LastCapture
        {
            get
            {
                lock (gate)
                {
                    if (capture == null || captureWindow != target || clock.ElapsedMilliseconds - captureAt > PictureLife) return null;
                    if (!Native.IsWindow(captureWindow)) return null;
                    Native.RECT r = Native.Bounds(captureWindow);
                    if (r.Width != captureRect.Width || r.Height != captureRect.Height) return null;
                    return new CaptureInfo { X = capture.X + r.Left - captureRect.Left, Y = capture.Y + r.Top - captureRect.Top, Width = capture.Width, Height = capture.Height, ImageWidth = capture.ImageWidth, ImageHeight = capture.ImageHeight };
                }
            }
        }

        // ---- which windows

        bool Own(IntPtr h) { return isOwn(h) || (!AllowOwnProcess && Native.ProcessId(h) == self); }

        public bool IsUsable(IntPtr h)
        {
            if (h == IntPtr.Zero || !Native.IsWindow(h) || !Native.Shown(h) || Native.Title(h).Trim().Length == 0 || Own(h)) return false;
            if (Floats(h)) return false;
            Native.RECT r = Native.Bounds(h);
            if (r.Width < 40 || r.Height < 20) return Native.IsIconic(h);
            return !IsShell(h);
        }

        static string Key(List<IntPtr> roots)
        {
            var b = new StringBuilder();
            foreach (IntPtr h in roots) { Native.RECT r = Native.Bounds(h); b.Append(h).Append(':').Append(r.Left).Append(',').Append(r.Top).Append(',').Append(r.Right).Append(',').Append(r.Bottom).Append(' '); }
            return b.ToString();
        }

        public void BeginPlan(bool newCommand)
        {
            lock (gate)
            {
                watching = true;
                if (newCommand || known == null) known = new HashSet<IntPtr>(Native.TopWindows().Where(Native.Shown));
            }
        }
        public void EndPlan() { lock (gate) watching = false; }
        public void Acted(bool keepList) { lock (gate) { actedAt = clock.ElapsedMilliseconds; beforeAct = shown; if (!keepList) last = null; } }

        /// <summary>Follows a window that the same program opened since the plan began, or its remaining window when the target closed.</summary>
        public bool AdoptNewWindow()
        {
            HashSet<IntPtr> before; IntPtr main; string program;
            lock (gate) { if (known == null) return false; before = known; main = target; program = targetProgram; }
            if (program.Length == 0) return false;
            bool gone = !Native.IsWindow(main) || !Native.IsWindowVisible(main);
            IntPtr front = Native.GetForegroundWindow();
            foreach (IntPtr h in Native.TopWindows())
            {
                bool isNew; lock (gate) isNew = !before.Contains(h);
                if (h == main || (!isNew && !gone) || !IsUsable(h)) continue;
                if (!gone && Native.BelongsTo(h, main)) continue;                         // its dialogs are listed with it
                string p = Native.ProcessName(h);
                // A file opened from Explorer belongs to another program.
                if (p != program && !(program == "explorer" && isNew && h == front)) continue;
                if (Safety.IsBlockedWindow(h)) continue;
                lock (gate) { if (target != main) return false; target = h; targetProgram = p; last = null; pixels = null; before.Add(h); }
                return true;
            }
            return false;
        }

        // ---- controls

        /// <summary>What to ask a window for.</summary>
        internal enum Wanted { Controls, Toggles, Texts, Passwords, Photos }
        /// <summary>A control as its program describes it. Kind: "" when it is none of the known ones.</summary>
        internal sealed class Raw { public string Name = "", Kind = ""; public Rect Bounds; public bool IsPassword, ReadOnly, Page, Focused, Free; public bool? On; public AutomationElement Source; }       // Free: it belongs to the window but lies outside of it, like the menu bar of a Mac

        List<Seen> Look(List<IntPtr> roots, Wanted which, bool states, List<Rect> nameless, Func<bool> cancelled, List<UiElement> unnamed = null)
        {
            var list = new List<Seen>();
            foreach (IntPtr h in roots)
            {
                Native.RECT w = Native.Bounds(h); var window = new Rect(w.Left, w.Top, Math.Max(0, w.Width), Math.Max(0, w.Height));
                foreach (Raw e in Ask(h, which, states, cancelled))
                {
                    if (e.Kind.Length == 0 || e.Page) continue;             // a web page is not a text box
                    Rect r = e.Bounds; if (r.IsEmpty || r.Width < 2 || r.Height < 2) continue;
                    if (!e.Free) r.Intersect(window); if (r.IsEmpty || r.Width < 1 || r.Height < 1) continue;        // scrolled out of its window
                    string name = e.Name.Length == 0 && e.Kind == "edit" ? NoName : e.Name; if (name.Length == 0) { nameless.Add(r); if (unnamed != null) unnamed.Add(new UiElement { Kind = e.Kind, Bounds = r, IsPassword = e.IsPassword, Source = e.Source }); continue; }
                    list.Add(new Seen { ReadOnly = e.ReadOnly, Focused = e.Focused, E = new UiElement { Name = name, Norm = TextTools.Norm(name), Kind = e.Kind, Bounds = r, IsPassword = e.IsPassword, On = e.On, Source = e.Source } });
                }
                if (cancelled != null && cancelled()) break;
            }
            return list;
        }

        static string NoName { get { return Settings.L("(metin kutusu)", "(text box)"); } }

        // One line; icon-font characters are not a name.
        internal static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var b = new StringBuilder();
            foreach (char c in s) if (!(c >= '\uE000' && c <= '\uF8FF')) b.Append(char.IsWhiteSpace(c) || char.IsControl(c) ? ' ' : c);
            return Regex.Replace(b.ToString(), " {2,}", " ").Trim();
        }

        /// <summary>states: also ask what is on and off. Costs a few percent more, so a search for something to click goes without.</summary>
        List<Seen> LookAndKeep(List<IntPtr> roots, bool states, Func<bool> cancelled)
        {
            string key = Key(roots); long at = clock.ElapsedMilliseconds; var nameless = new List<Rect>(); List<Seen> l = Look(roots, Wanted.Controls, states, nameless, cancelled);
            lock (gate) last = shown = new Snapshot { Key = key, At = at, Items = l, Nameless = nameless };
            return l;
        }

        bool Allowed(IntPtr h) { return h != IntPtr.Zero && Native.IsWindow(h) && !Own(h) && !Safety.IsBlockedWindow(h); }

        public List<UiElement> List(bool includeText)
        {
            IntPtr h = Target; var r = new List<UiElement>();
            if (!Allowed(h)) return r;
            List<IntPtr> roots = Roots(h); Snapshot s0; lock (gate) s0 = last;
            List<Seen> seen = includeText && s0 != null && clock.ElapsedMilliseconds - s0.At < 1000 && s0.At > actedAt && s0.Key == Key(roots) ? s0.Items : LookAndKeep(roots, false, null);     // asked a moment ago without the text
            r.AddRange(seen.Select(delegate(Seen s) { return s.E; }));
            if (includeText) foreach (OcrLine l in Text(roots, seen, null)) r.Add(new UiElement { Name = l.Text, Norm = TextTools.Norm(l.Text), Kind = "text", Bounds = l.Bounds });
            return r;
        }

        /// <summary>The newest list of this window as it is, without asking the program again, and the box that had the cursor then.</summary>
        internal List<UiElement> Known(IntPtr h, out Rect? focus)
        {
            focus = null; Snapshot s; lock (gate) s = shown; if (s == null || h == IntPtr.Zero || clock.ElapsedMilliseconds - s.At > 15000 || s.Key != Key(Roots(h))) return null;
            Seen f = s.Items.FirstOrDefault(delegate(Seen e) { return e.Focused && e.E.Kind == "edit"; }); if (f != null) focus = f.E.Bounds; return s.Items.Select(delegate(Seen e) { return e.E; }).ToList();
        }

        /// <summary>Everything that can be pressed or filled, also what has no name.</summary>
        public List<UiElement> Controls()
        {
            IntPtr h = Target; var unnamed = new List<UiElement>(); if (!Allowed(h)) return unnamed;
            var r = Look(Roots(h), Wanted.Controls, false, new List<Rect>(), null, unnamed).Select(delegate(Seen s) { return s.E; }).ToList(); r.AddRange(unnamed); return r;
        }

        /// <summary>Where the target shows pictures, as far as its program tells.</summary>
        internal List<Rect> PicturePlaces(Func<bool> cancelled)
        {
            IntPtr h = Target; var l = new List<Rect>(); if (!Allowed(h)) return l;
            foreach (IntPtr w in Roots(h)) { Native.RECT b = Native.VisibleBounds(w); var window = new Rect(b.Left, b.Top, Math.Max(0, b.Width), Math.Max(0, b.Height)); foreach (Raw e in Ask(w, Wanted.Photos, false, cancelled)) { Rect r = e.Bounds; if (r.IsEmpty) continue; r.Intersect(window); if (!r.IsEmpty) l.Add(r); } } return l;
        }

        /// <summary>Everything that is on or off, with its state now. Asks only for such controls.</summary>
        public List<UiElement> Switches(Func<bool> cancelled)
        {
            IntPtr h = Target; if (!Allowed(h)) return new List<UiElement>();
            return Look(Roots(h), Wanted.Toggles, true, new List<Rect>(), cancelled).Select(delegate(Seen s) { return s.E; }).Where(delegate(UiElement e) { return e.On != null; }).ToList();
        }

        static UiElement Best(List<Seen> list, string wanted, bool editOnly, out int rank)
        {
            UiElement best = null; rank = NameMatch.None;
            foreach (Seen s in list)
            {
                if (editOnly && ((s.E.Kind != "edit" && s.E.Kind != "combo") || s.ReadOnly)) continue;
                int r = NameMatch.RankOf(s.E.Name, s.E.Norm, wanted);
                if (r < rank || (r == rank && r >= NameMatch.Starts && r < NameMatch.None && s.E.Norm.Length < best.Norm.Length)) { rank = r; best = s.E; }
            }
            return best;
        }

        static bool AnyBox(string n) { return n == "" || n == "metin" || n == "metin kutusu" || n == "(metin kutusu)" || n == "text" || n == "text box" || n == "(text box)" || n == "edit"; }

        /// <summary>Nothing said about which box: the one with the cursor, else the largest.</summary>
        static UiElement DefaultBox(List<Seen> list)
        {
            var boxes = list.Where(delegate(Seen s) { return s.E.Kind == "edit" && !s.ReadOnly && !s.E.IsPassword; }).ToList();
            Seen b = boxes.FirstOrDefault(delegate(Seen s) { return s.Focused; }) ?? boxes.OrderByDescending(delegate(Seen s) { return s.E.Bounds.Width * s.E.Bounds.Height; }).FirstOrDefault();
            return b == null ? null : b.E;
        }

        static bool StillThere(UiElement e, Func<bool> cancelled)
        {
            bool there = false;
            try { return Patient.Run(delegate { Rect r; string name; bool enabled; there = Refresh(e, out r, out name, out enabled) && enabled && TextTools.Norm(name) == e.Norm && Math.Abs(r.X - e.Bounds.X) < r.Width + 1 && Math.Abs(r.Y - e.Bounds.Y) < r.Height + 1; }, 1000, cancelled) && there; }
            catch (InvalidOperationException) { return false; }       // gone
            catch (TimeoutException) { return false; }
        }

        /// <summary>The list may be used once more. Without anything done since, for as long as Claude needs to answer: reading a large window again costs up to a second.
        /// The element is asked again before it is used, and an old list only counts when the name is on it once.</summary>
        bool Usable(Snapshot s, List<IntPtr> roots, string wanted, bool editOnly)
        {
            if (s == null) return false;
            long age = clock.ElapsedMilliseconds - s.At, acted; lock (gate) acted = actedAt;
            if (age > (s.At > acted ? 60000 : 3000) || s.Key != Key(roots)) return false;
            return age <= 3000 || s.Items.Count(delegate(Seen x) { return (!editOnly || x.E.Kind == "edit" || x.E.Kind == "combo") && NameMatch.RankOf(x.E.Name, x.E.Norm, wanted) <= NameMatch.Same; }) == 1;
        }

        public UiElement Find(string name, bool editOnly, int timeoutMs, Func<bool> cancelled)
        {
            string n = NameMatch.Query(name); bool any = editOnly && AnyBox(n); var sw = Stopwatch.StartNew(); long nextText = 0;
            // Right after a step its dialog may still be opening. What was there before and fits only partly must not be taken in its place.
            bool recent; HashSet<string> old = null;
            lock (gate) { recent = clock.ElapsedMilliseconds - actedAt < 1500; if (recent && beforeAct != null) old = new HashSet<string>(beforeAct.Items.Select(delegate(Seen x) { return x.E.Norm; })); }
            while (cancelled == null || !cancelled())
            {
                AdoptNewWindow();
                IntPtr h = Target;
                if (!Allowed(h)) return null;
                List<IntPtr> roots = Roots(h);
                int rank; UiElement e;

                // A run of clicks in the same window (a calculator) needs the list only once.
                Snapshot s; lock (gate) s = last;
                if (!any && Usable(s, roots, n, editOnly))
                {
                    e = Best(s.Items, n, editOnly, out rank);
                    if (rank == NameMatch.Exact && StillThere(e, cancelled)) return e;
                }

                List<Seen> list = LookAndKeep(roots, false, cancelled);
                if (any) { e = DefaultBox(list); if (e != null) return e; }
                e = Best(list, n, editOnly, out rank);
                long t = sw.ElapsedMilliseconds; bool lastTry = t >= timeoutMs;
                long wait = rank == NameMatch.None ? long.MaxValue : Patience(rank, n, recent && (old == null || old.Contains(e.Norm)));
                if (wait != long.MaxValue && (lastTry || t >= wait)) return e;

                if (!editOnly && n.Length > 0 && t >= nextText && (lastTry || list.Count < Few || t > 150))
                {
                    e = FindText(roots, list, n, recent && !lastTry && t < (list.Count < Few ? 400 : 1500), cancelled); if (e != null) return e;
                    nextText = sw.ElapsedMilliseconds + 200;
                }
                if (lastTry) return null;
                Thread.Sleep(25);
            }
            return null;
        }

        /// <summary>How long to look for something better, in ms. mayBeWrong: something was just done, and this was there before.</summary>
        internal static long Patience(int rank, string wanted, bool mayBeWrong)
        {
            if (rank <= NameMatch.Same || (rank == NameMatch.Starts && wanted.Length >= 20)) return 0;
            if (rank == NameMatch.Starts) return mayBeWrong ? 400 : 0;
            if (rank == NameMatch.Has) return mayBeWrong ? 700 : 0;
            return wanted.Length <= 3 ? long.MaxValue : mayBeWrong ? 1500 : 300;       // part of a word; "Aç" never means "Açıklamalar"
        }

        // sureOnly: only a text that says exactly this.
        UiElement FindText(List<IntPtr> roots, List<Seen> list, string n, bool sureOnly, Func<bool> cancelled)
        {
            // Plain labels are exact and cheap where a program exposes them.
            UiElement best = null; int rank = NameMatch.None;
            foreach (IntPtr h in roots)
            {
                Native.RECT w = Native.Bounds(h); var window = new Rect(w.Left, w.Top, Math.Max(0, w.Width), Math.Max(0, w.Height));
                foreach (Raw a in Ask(h, Wanted.Texts, false, cancelled))
                {
                    string name = a.Name, norm = TextTools.Norm(name); int r = NameMatch.RankOf(name, norm, n);
                    Rect b = a.Bounds; if (r >= rank || r > (sureOnly ? NameMatch.Same : NameMatch.Has) || b.IsEmpty) continue;
                    if (r == NameMatch.Has && norm.Length > n.Length * 4 + 20) continue;                       // somewhere inside a paragraph: the pixels say where
                    b.Intersect(window); if (b.IsEmpty || b.Width < 1 || b.Height < 1) continue;
                    rank = r; best = new UiElement { Name = name, Norm = norm, Kind = "text", Bounds = b, Source = a.Source };       // the source tells where it is when the page moves
                }
            }
            if (best != null || !Settings.Current.ReadPixels) return best;
            bool whole; best = NameMatch.InText(Text(roots, list, cancelled), n, out whole); return sureOnly && !whole ? null : best;
        }

        public bool NamelessAt(System.Windows.Point p) { Snapshot s; lock (gate) s = last; return s != null && s.Nameless.Any(delegate(Rect r) { return r.Contains(p); }); }

        /// <summary>From picture coordinates to the middle of that pixel on the screen. False outside the picture.</summary>
        public static bool ToScreen(CaptureInfo c, double x, double y, out System.Windows.Point p)
        {
            p = new System.Windows.Point();
            if (c == null || c.ImageWidth <= 0 || c.ImageHeight <= 0 || !(x >= 0 && y >= 0 && x < c.ImageWidth && y < c.ImageHeight)) return false;
            p = new System.Windows.Point(c.X + Math.Floor((x + 0.5) * c.Width / c.ImageWidth), c.Y + Math.Floor((y + 0.5) * c.Height / c.ImageHeight));
            return true;
        }

        // ---- words for Claude

        public string Describe()
        {
            string s = DescribeOnce();
            // A dialog that closed while it was being described: look at what is there now.
            return !Native.IsWindow(Target) && AdoptNewWindow() ? DescribeOnce() : s;
        }
        static readonly Regex Address = new Regex(@"[\w.+\-]+@[\w\-]+((\.[\w\-]+)+|(\.[\w\-]+)*\.*(…|\.\.\.))", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        /// <summary>Mail addresses on the screen are nearly always someone's account name. Claude does not need them, and clicking by name works without.
        /// Different addresses get different marks: "(e-mail k3)".</summary>
        public static string HideAddresses(string s) { return HideAddresses(s, Several(s)); }
        public static string HideAddresses(string s, bool mark)
        {
            return string.IsNullOrEmpty(s) || s.IndexOf('@') < 0 ? s ?? "" : Address.Replace(s, delegate(Match m) { return mark ? "(e-mail " + Mark(m.Value) + ")" : "(e-mail)"; });
        }
        static bool Several(string s)
        {
            return !string.IsNullOrEmpty(s) && s.IndexOf('@') >= 0 && Address.Matches(s).Cast<Match>().Select(delegate(Match m) { return m.Value.ToLowerInvariant(); }).Distinct().Count() > 1;
        }
        // Two characters out of 1024 possible pairs: the same address always gets the same mark, and nothing can be read back from it.
        static string Mark(string address)
        {
            uint h = 2166136261; foreach (char c in address.ToLowerInvariant()) h = unchecked((h ^ c) * 16777619); h ^= h >> 15; h ^= h >> 7;
            const string signs = "abcdefghjkmnpqrstuvwxyz234567892"; return signs[(int)(h & 31)].ToString() + signs[(int)((h >> 5) & 31)];
        }

        string DescribeOnce()
        {
            AdoptNewWindow();
            IntPtr h = Target;
            if (h == IntPtr.Zero || !Native.IsWindow(h) || Own(h)) return "WINDOW: (none)";
            if (Safety.IsBlockedWindow(h)) return "WINDOW: (private)";
            List<IntPtr> roots = Roots(h); List<Seen> seen = LookAndKeep(roots, true, null);
            // Browsers build their description only after someone asks for it.
            for (int i = 0; i < 4 && seen.Count < Few && Native.IsWebWindow(h); i++) { Thread.Sleep(90); seen = LookAndKeep(roots, true, null); }

            // Hidden before the names are cut: half an address would not be recognised.
            string title = Native.Title(h), dialog = ""; foreach (IntPtr r in roots) if (r != h && Native.Title(r).Trim().Length > 0 && !IsFlyout(r)) { dialog = Native.Title(r); break; }
            bool mark = Several(title + "\n" + dialog + "\n" + string.Join("\n", seen.Select(delegate(Seen s) { return s.E.Name; }).ToArray()));
            var b = new StringBuilder("WINDOW: ").Append(Cut(HideAddresses(title, mark), 120)).Append(" [").Append(Native.ProcessName(h)).Append(']');
            if (dialog.Length > 0) b.Append(" DIALOG: ").Append(Cut(HideAddresses(dialog, mark), 80));
            if (Native.IsIconic(h)) b.Append(" (minimized)");
            b.Append("\nELEMENTS: ").Append(Names(seen.Select(delegate(Seen s) { return s.E; }), mark));
            if (seen.Count < Few && Settings.Current.ReadPixels)
            {
                var names = new HashSet<string>(seen.Select(delegate(Seen s) { return s.E.Norm; })); var lines = new List<string>(); int size = 0;
                foreach (OcrLine l in Text(roots, seen, null))
                {
                    string t = Cut(HideAddresses(l.Text, mark), 80); if (t.Length < 2 || !names.Add(TextTools.Norm(t))) continue;
                    size += t.Length; if (size > 2400 || lines.Count >= 60) break;
                    lines.Add(t);
                }
                if (lines.Count > 0) b.Append("\nTEXT: ").Append(string.Join(" | ", lines.ToArray()));
            }
            return b.ToString();
        }

        /// <summary>The list as Claude reads it: no repeats, at most 110 names of 50 characters.</summary>
        public static string Names(IEnumerable<UiElement> elements) { return Names(elements, false); }
        static string Names(IEnumerable<UiElement> elements, bool mark)
        {
            var done = new HashSet<string>(); var l = new List<string>(); int more = 0;
            foreach (UiElement e in elements)
            {
                string s = (e.IsPassword ? "[password] " : e.Kind == "edit" ? "[edit] " : e.On == true ? "[on] " : e.On == false ? "[off] " : "") + Cut(HideAddresses(e.Name, mark), 50);
                if (!done.Add(s)) continue;
                if (l.Count < 110) l.Add(s); else more++;
            }
            if (l.Count == 0) return "(none)";
            return string.Join(" | ", l.ToArray()) + (more > 0 ? " | (+" + more + " more)" : "");
        }
        static string Cut(string s, int n)
        {
            s = Clean(s).Replace('|', '/'); if (s.Length <= n) return s;
            return s.Substring(0, char.IsHighSurrogate(s[n - 1]) ? n - 1 : n).TrimEnd();
        }

        // ---- windows by name


        /// <summary>What a person may call this window: its program first, then the last part of the title, then the whole title.</summary>
        public static List<string> NamesOf(string process, string description, string className, string title)
        {
            var l = new List<string>();
            if (className == "CabinetWClass") { l.Add(Settings.L("Dosya Gezgini", "File Explorer")); l.Add("Dosya Gezgini"); l.Add("File Explorer"); l.Add("explorer"); }
            else
            {
                string[] part = Regex.Split(title ?? "", @"\s[-–—|]\s"); string tail = part[part.Length - 1].Trim();
                if (part.Length > 1 && tail.Length > 0 && tail.Length <= 40) l.Add(tail);
                if (!string.IsNullOrEmpty(description) && description.Length <= 40) l.Add(description);
                if (!string.IsNullOrEmpty(process) && process != "applicationframehost") l.Add(process);
            }
            if (!string.IsNullOrEmpty(title) && title.Length <= 60) l.Add(title.Trim());
            foreach (string n in l.ToArray())
                foreach (string maker in new[] { "Google ", "Microsoft ", "Mozilla " })
                    if (n.StartsWith(maker, StringComparison.OrdinalIgnoreCase) && n.Length > maker.Length + 2) l.Add(n.Substring(maker.Length));
            return l.Where(delegate(string x) { return x.Trim().Length > 0; }).ToList();
        }
        internal static List<string> NamesOf(IntPtr h) { return NamesOf(Native.ProcessName(h), Description(h), Native.ClassName(h), Native.Title(h)); }

        /// <summary>0 the name itself, 1 the name with a case ending removed, 2 written apart ("whats app"), 9 no. Nothing fuzzy: this also decides what gets closed.</summary>
        public static int NameLevel(IEnumerable<string> names, string wanted)
        {
            string n = TextTools.Norm(wanted), cut = TextTools.Norm(TextTools.StripSuffix(wanted)), other = AppNames.Other(n), otherCut = AppNames.Other(cut), c = TextTools.Compact(n); int best = 9;
            if (n.Length == 0) return best;
            foreach (string raw in names)
            {
                string x = TextTools.Norm(raw); if (x.Length == 0) continue;
                if (x == n || x == other) return 0;
                if (x == cut || x == otherCut) best = Math.Min(best, 1);
                else if (c.Length > 2 && TextTools.Compact(x) == c) best = Math.Min(best, 2);
            }
            return best;
        }

        public List<IntPtr> Windows(string programName)
        {
            var found = new List<KeyValuePair<int, IntPtr>>();
            foreach (IntPtr h in Native.TopWindows()) if (IsUsable(h)) { int l = NameLevel(NamesOf(h), programName); if (l < 9) found.Add(new KeyValuePair<int, IntPtr>(l, h)); }
            if (found.Count == 0) return new List<IntPtr>();
            int best = found.Min(delegate(KeyValuePair<int, IntPtr> f) { return f.Key; });
            return found.Where(delegate(KeyValuePair<int, IntPtr> f) { return f.Key == best; }).Select(delegate(KeyValuePair<int, IntPtr> f) { return f.Value; }).ToList();
        }

        public List<string> OpenWindowNames()
        {
            var l = new List<string>(); var done = new HashSet<string>();
            foreach (IntPtr h in Native.TopWindows())
            {
                if (!IsUsable(h) || Safety.IsBlockedWindow(h)) continue;
                foreach (string n in NamesOf(h)) if (n.Length <= 40 && done.Add(TextTools.Norm(n))) l.Add(n);
            }
            return l;
        }
    }

}
