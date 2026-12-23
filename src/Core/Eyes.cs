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
    /// <summary>Lets the hands tell the eyes when a plan starts, so windows that appear because of it are followed.</summary>
    public interface IWindowWatch
    {
        void BeginPlan(bool newCommand);
        void EndPlan();
        bool AdoptNewWindow();          // true when Target changed
        void Acted(bool keepList);      // something was just clicked or typed: the screen may be about to change. keepList: the controls known so far may still be used for a moment
    }
    /// <summary>What lies at one point of the target.</summary>
    public interface IPointReader
    {
        UiElement TextAt(System.Windows.Point p);     // words in the picture; null: none
        bool NamelessAt(System.Windows.Point p);      // a button that does not say what it is
    }

    /// <summary>Switches, check boxes and radio buttons of the target with their state.</summary>
    public interface ISwitchReader { List<UiElement> Switches(Func<bool> cancelled); }

    public sealed class OcrWord { public string Text = ""; public string Norm = ""; public Rect Bounds; }
    public sealed class OcrLine { public string Text = ""; public Rect Bounds; public List<OcrWord> Words = new List<OcrWord>(); }

    /// <summary>Runs calls into other programs on their own thread: a program that hangs must not hang Süzül.</summary>
    public static class Patient
    {
        static int stuck;
        /// <summary>False when the call did not finish in time or was cancelled; it then ends on its own in the background. Errors are rethrown.</summary>
        public static bool Run(Action work, int ms, Func<bool> cancelled)
        {
            if (Volatile.Read(ref stuck) >= 8) throw new TimeoutException("The program does not answer");
            Exception error = null; int state = 0;                    // 0 running, 1 finished, 2 given up
            var done = new ManualResetEventSlim(false);
            var t = new Thread(delegate()
            {
                try { work(); } catch (Exception e) { error = e; }
                if (Interlocked.CompareExchange(ref state, 1, 0) == 2) Interlocked.Decrement(ref stuck);
                done.Set();
            });
            t.IsBackground = true; t.Name = "Suzul call"; t.SetApartmentState(ApartmentState.MTA); t.Start();
            var sw = Stopwatch.StartNew();
            while (!done.Wait(20))
            {
                if (sw.ElapsedMilliseconds < ms && (cancelled == null || !cancelled())) continue;
                if (Interlocked.CompareExchange(ref state, 2, 0) == 0) { Interlocked.Increment(ref stuck); return false; }
                done.Wait(); break;                                   // it finished at the last moment
            }
            if (error != null) throw new InvalidOperationException(error.Message, error);
            return true;
        }
    }

    /// <summary>Windows' own text recognition. Stays on this computer.</summary>
    public static class PixelReader
    {
        static readonly object gate = new object();
        static OcrEngine engine; static string tried;           // the language the engine was made for
        /// <summary>The region whose letters are read, such as "tr-TR"; "" when nothing is read.</summary>
        public static string Reads { get { lock (gate) { OcrEngine e = Engine(); return e == null ? "" : e.RecognizerLanguage.LanguageTag; } } }

        static OcrEngine Engine()
        {
            string now = Settings.Current.Language; if (tried == now) return engine; engine = null;
            try
            {
                var tr = new Language(Tongue.Culture(now).Name);
                if (OcrEngine.IsLanguageSupported(tr)) engine = OcrEngine.TryCreateFromLanguage(tr);
                if (engine == null) engine = OcrEngine.TryCreateFromUserProfileLanguages();
            }
            catch (COMException) { engine = null; }                   // Windows without the text recognition feature
            catch (TypeLoadException) { engine = null; }
            tried = now; return engine;
        }
        public static bool Available { get { lock (gate) return Engine() != null; } }

        /// <summary>Lines with word positions; origin is added to every position. Null when recognition is not available or was cancelled.</summary>
        public static List<OcrLine> Read(Bitmap picture, double originX, double originY, Func<bool> cancelled, double enlarge = 0)
        {
            lock (gate)
            {
                OcrEngine e = Engine(); if (e == null) return null;
                // Interface text at 100% scaling is small for the recogniser; twice the size reads much better.
                double zoom = Math.Min(enlarge > 0 ? enlarge : picture.Width * picture.Height < 2600000 ? 2.0 : 1.0, (double)OcrEngine.MaxImageDimension / Math.Max(picture.Width, picture.Height));
                Bitmap use = picture;
                if (Math.Abs(zoom - 1) > 0.001) use = Pictures.Scale(picture, Math.Max(1, (int)(picture.Width * zoom)), Math.Max(1, (int)(picture.Height * zoom)), InterpolationMode.HighQualityBilinear);
                try
                {
                    using (SoftwareBitmap soft = SoftwareBitmap.CreateCopyFromBuffer(Buffer(Pictures.Bytes(use)), BitmapPixelFormat.Bgra8, use.Width, use.Height, BitmapAlphaMode.Ignore))
                    {
                        OcrResult r = Wait(e.RecognizeAsync(soft), cancelled); if (r == null) return null;
                        double sx = (double)picture.Width / use.Width, sy = (double)picture.Height / use.Height;
                        var lines = new List<OcrLine>();
                        foreach (Windows.Media.Ocr.OcrLine l in r.Lines)
                        {
                            var line = new OcrLine { Text = Han.Join(l.Text), Bounds = Rect.Empty };
                            foreach (Windows.Media.Ocr.OcrWord w in l.Words)
                            {
                                var b = w.BoundingRect;
                                var word = new OcrWord { Text = w.Text, Norm = TextTools.Norm(w.Text), Bounds = new Rect(originX + b.X * sx, originY + b.Y * sy, b.Width * sx, b.Height * sy) };
                                line.Words.Add(word); line.Bounds.Union(word.Bounds);
                            }
                            if (line.Words.Count > 0) lines.Add(line);
                        }
                        return lines;
                    }
                }
                finally { if (use != picture) use.Dispose(); }
            }
        }

        static IBuffer Buffer(byte[] b) { using (var w = new DataWriter()) { w.WriteBytes(b); return w.DetachBuffer(); } }

        static OcrResult Wait(IAsyncOperation<OcrResult> o, Func<bool> cancelled)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                while (o.Status == AsyncStatus.Started)
                {
                    if (sw.ElapsedMilliseconds > 5000 || (cancelled != null && cancelled())) { o.Cancel(); return null; }
                    Thread.Sleep(2);
                }
                return o.Status == AsyncStatus.Completed ? o.GetResults() : null;
            }
            finally { if (o.Status != AsyncStatus.Started) o.Close(); }
        }
    }

    public static class Pictures
    {
        public static Bitmap Scale(Bitmap b, int w, int h, InterpolationMode mode)
        {
            var r = new Bitmap(w, h, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(r))
            using (var a = new ImageAttributes())
            {
                g.InterpolationMode = mode; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.CompositingMode = CompositingMode.SourceCopy;
                a.SetWrapMode(WrapMode.TileFlipXY);                   // no dark line at the edges
                g.DrawImage(b, new Rectangle(0, 0, w, h), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, a);
            }
            return r;
        }

        public static byte[] Bytes(Bitmap b)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try { var r = new byte[d.Stride * b.Height]; Marshal.Copy(d.Scan0, r, 0, r.Length); return r; }
            finally { b.UnlockBits(d); }
        }

        public static byte[] Jpeg(Bitmap b, long quality)
        {
            ImageCodecInfo codec = ImageCodecInfo.GetImageEncoders().First(delegate(ImageCodecInfo c) { return c.FormatID == ImageFormat.Jpeg.Guid; });
            using (var p = new EncoderParameters(1))
            using (var m = new MemoryStream())
            {
                p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                b.Save(m, codec, p); return m.ToArray();
            }
        }

        /// <summary>Some programs draw nothing for PrintWindow: the result is one flat black area.</summary>
        public static bool IsBlack(Bitmap b)
        {
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                    if ((b.GetPixel((x * 2 + 1) * b.Width / 48, (y * 2 + 1) * b.Height / 48).ToArgb() & 0xFFFFFF) != 0) return false;
            return true;
        }

        /// <summary>A program that knows nothing of screen scaling draws itself small into the upper left corner: everything outside stays black.</summary>
        public static bool OnlyCorner(Bitmap b, double scale)
        {
            int w = (int)Math.Ceiling(b.Width * scale) + 2, h = (int)Math.Ceiling(b.Height * scale) + 2;
            for (int y = 0; y < 24; y++)
                for (int x = 0; x < 24; x++)
                {
                    int px = (x * 2 + 1) * b.Width / 48, py = (y * 2 + 1) * b.Height / 48;
                    if ((px >= w || py >= h) && (b.GetPixel(px, py).ToArgb() & 0xFFFFFF) != 0) return false;
                }
            return true;
        }

        /// <summary>Size that fits maxEdge on the longer side; never larger than the original.</summary>
        public static System.Drawing.Size Fit(int w, int h, int maxEdge)
        {
            int edge = Math.Max(w, h);
            if (maxEdge <= 0 || edge <= maxEdge) return new System.Drawing.Size(w, h);
            double f = (double)maxEdge / edge;
            return new System.Drawing.Size(Math.Max(1, (int)Math.Round(w * f)), Math.Max(1, (int)Math.Round(h * f)));
        }
    }

    /// <summary>How well a name on screen answers what was asked for. Smaller is better.</summary>
    public static class NameMatch
    {
        public const int Exact = 0, Same = 1, Starts = 2, Has = 3, WeakStarts = 4, WeakHas = 5, None = 9;

        public static string Query(string name) { string n = TextTools.Norm(name).TrimEnd(':', '*', ' '); return n.Length > 0 ? n : TextTools.Norm(name); }

        public static int Rank(string shown, string wanted)          // both normalised
        {
            if (shown.Length == 0 || wanted.Length == 0) return None;
            if (shown == wanted || shown.TrimEnd(':', '*', ' ') == wanted) return Exact;
            string cs = TextTools.Compact(shown), cw = TextTools.Compact(wanted);
            if (cs.Length > 0 && cs == cw) return Same;
            int at = shown.IndexOf(wanted, StringComparison.Ordinal);
            if (at < 0) return None;
            bool edge = Boundary(shown, at + wanted.Length);
            if (at == 0) return edge || wanted.Length >= 20 ? Starts : WeakStarts;       // Describe cuts long names, so a long beginning is as good as a word
            for (int i = at; i >= 0; i = i + 1 < shown.Length ? shown.IndexOf(wanted, i + 1, StringComparison.Ordinal) : -1)
                if (Boundary(shown, i) && Boundary(shown, i + wanted.Length)) return Has;
            return wanted.Length > (Han.In(wanted) ? 1 : 2) ? WeakHas : None;                 // 发送 in 立即发送
        }
        static bool Boundary(string s, int i) { return i <= 0 || i >= s.Length || !char.IsLetterOrDigit(s[i]) || !char.IsLetterOrDigit(s[i - 1]); }

        /// <summary>Rank that also knows names whose mail address Claude only saw as "(e-mail)".</summary>
        public static int RankOf(string name, string norm, string wanted)
        {
            int r = Rank(norm, wanted); if (wanted.IndexOf("(e-mail", StringComparison.Ordinal) < 0 || name.IndexOf('@') < 0) return r;
            return Math.Min(r, Math.Min(Rank(TextTools.Norm(Eyes.HideAddresses(name, false)), wanted), Rank(TextTools.Norm(Eyes.HideAddresses(name, true)), wanted)));
        }

        /// <summary>The part of a recognised line that says the wanted words, as an element that can be clicked. Null when it is not there.</summary>
        public static UiElement InText(IEnumerable<OcrLine> lines, string wanted) { bool whole; return InText(lines, wanted, out whole); }
        /// <summary>whole: the line says nothing else, as on a button.</summary>
        public static UiElement InText(IEnumerable<OcrLine> lines, string wanted, out bool whole)
        {
            whole = false; string w = TextTools.Compact(wanted); if (w.Length == 0) return null;
            UiElement best = null; double score = 0;
            foreach (OcrLine line in lines)
            {
                for (int i = 0; i < line.Words.Count; i++)
                {
                    string text = ""; Rect area = Rect.Empty;
                    for (int j = i; j < line.Words.Count && text.Length < w.Length + 4; j++)
                    {
                        text += TextTools.Compact(line.Words[j].Norm); area.Union(line.Words[j].Bounds);
                        double s = 0;
                        if (text == w) s = i == 0 && j == line.Words.Count - 1 ? 3 : 2;                       // a line of its own is probably the button
                        else if (w.Length > 3 && text.StartsWith(w, StringComparison.Ordinal) && j == i) s = 1.2;  // "Kaydet..." read as one word
                        else if (w.Length > 4 && Math.Abs(text.Length - w.Length) <= 1) { double q = TextTools.Similarity(Confusable(text), Confusable(w)); if (q >= 0.84) s = q; }
                        if (s <= score) continue;
                        string shown = Han.Join(string.Join(" ", line.Words.Skip(i).Take(j - i + 1).Select(delegate(OcrWord x) { return x.Text; }).ToArray()));
                        score = s; whole = s >= 3; best = new UiElement { Name = shown, Norm = TextTools.Norm(shown), Kind = "text", Bounds = area };
                    }
                }
            }
            return best;
        }
        // Shapes the recogniser mixes up.
        static string Confusable(string s) { return s.Replace('l', 'i').Replace('1', 'i').Replace('|', 'i').Replace('0', 'o').Replace("rn", "m"); }
    }

    public sealed class Eyes : IEyes, IWindowWatch, IPointReader, ISwitchReader, IControlReader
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

        static readonly HashSet<string> ShellClasses = new HashSet<string>(new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Progman", "WorkerW", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "ForegroundStaging", "TaskListThumbnailWnd", "tooltips_class32", "#32768", "IME", "MSCTFIME UI" });
        static readonly HashSet<string> ShellPrograms = new HashSet<string>(new[] { "searchhost", "searchapp", "startmenuexperiencehost", "shellexperiencehost", "textinputhost", "lockapp", "logonui", "widgets", "shellhost" });

        bool Own(IntPtr h) { return isOwn(h) || (!AllowOwnProcess && Native.ProcessId(h) == self); }

        public bool IsUsable(IntPtr h)
        {
            if (h == IntPtr.Zero || !Native.IsWindow(h) || !Native.Shown(h) || Native.Title(h).Trim().Length == 0 || Own(h)) return false;
            long ex = Native.ExStyle(h);
            if ((ex & 0x20) != 0 || ((ex & 0x80) != 0 && (ex & 0x08000000) != 0)) return false;       // click-through overlays, floating tools
            Native.RECT r = Native.Bounds(h);
            if (r.Width < 40 || r.Height < 20) return Native.IsIconic(h);
            return !ShellClasses.Contains(Native.ClassName(h)) && !ShellPrograms.Contains(Native.ProcessName(h));
        }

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

        static string NoName { get { return Settings.L("(metin kutusu)", "(text box)"); } }

        List<Seen> Look(List<IntPtr> roots, Condition which, bool states, List<Rect> nameless, Func<bool> cancelled, List<UiElement> unnamed = null)
        {
            var list = new List<Seen>();
            foreach (IntPtr h in roots)
            {
                Native.RECT w = Native.Bounds(h); var window = new Rect(w.Left, w.Top, Math.Max(0, w.Width), Math.Max(0, w.Height));
                foreach (AutomationElement e in Ask(h, which, true, states, cancelled))
                {
                    string kind; if (!Kinds.TryGetValue(e.Cached.ControlType, out kind)) continue;
                    object ro = e.GetCachedPropertyValue(ValuePattern.IsReadOnlyProperty, true); bool readOnly = ro is bool && (bool)ro;
                    if (e.Cached.ControlType == ControlType.Document && readOnly) continue;             // a web page, not a text box
                    Rect r = e.Cached.BoundingRectangle; if (r.IsEmpty || r.Width < 2 || r.Height < 2) continue;
                    r.Intersect(window); if (r.IsEmpty || r.Width < 1 || r.Height < 1) continue;        // scrolled out of its window
                    string name = NameOf(e, kind); if (name.Length == 0) { nameless.Add(r); if (unnamed != null) unnamed.Add(new UiElement { Kind = kind, Bounds = r, IsPassword = e.Cached.IsPassword, Source = e }); continue; }
                    list.Add(new Seen { ReadOnly = readOnly, Focused = e.Cached.HasKeyboardFocus, E = new UiElement { Name = name, Norm = TextTools.Norm(name), Kind = kind, Bounds = r, IsPassword = e.Cached.IsPassword, On = states ? StateOf(e, kind) : null, Source = e } });
                }
                if (cancelled != null && cancelled()) break;
            }
            return list;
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
        static string NameOf(AutomationElement e, string kind)
        {
            string name = Clean(e.Cached.Name); if (name.Length == 0) name = Clean(e.Cached.HelpText);
            return name.Length == 0 && kind == "edit" ? NoName : name;
        }
        /// <summary>The element as it is at this moment, in one call to its program. False: hidden or gone. Throws when it no longer exists.</summary>
        internal static bool Refresh(UiElement e, out Rect bounds, out string name, out bool enabled)
        {
            var c = new CacheRequest();
            c.Add(AutomationElement.NameProperty); c.Add(AutomationElement.HelpTextProperty); c.Add(AutomationElement.BoundingRectangleProperty); c.Add(AutomationElement.IsOffscreenProperty); c.Add(AutomationElement.IsEnabledProperty);
            AutomationElement now = e.Source.GetUpdatedCache(c); bounds = now.Cached.BoundingRectangle; name = NameOf(now, e.Kind); enabled = now.Cached.IsEnabled;
            return !now.Cached.IsOffscreen && !bounds.IsEmpty;
        }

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
            string key = Key(roots); long at = clock.ElapsedMilliseconds; var nameless = new List<Rect>(); List<Seen> l = Look(roots, Anything, states, nameless, cancelled);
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
            var r = Look(Roots(h), Anything, false, new List<Rect>(), null, unnamed).Select(delegate(Seen s) { return s.E; }).ToList(); r.AddRange(unnamed); return r;
        }

        /// <summary>The target as it looks now, without its password boxes and also when other windows cover it. null: it cannot be seen. For the text in a picture.</summary>
        internal Bitmap Picture(out Rect area)
        {
            IntPtr h = Target; area = Rect.Empty; if (!Allowed(h)) return null; List<IntPtr> roots = Roots(h); Native.RECT r; Bitmap b = Shoot(roots, out r); if (b == null) return null; area = new Rect(r.Left, r.Top, r.Width, r.Height);
            using (Graphics g = Graphics.FromImage(b)) foreach (IntPtr w in roots) foreach (AutomationElement e in Ask(w, Passwords, false, false, null)) if (!e.Cached.BoundingRectangle.IsEmpty) Cover(g, e.Cached.BoundingRectangle, r); return b;
        }
        static readonly Condition Photos = new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Image), new PropertyCondition(AutomationElement.IsOffscreenProperty, false));
        /// <summary>Where the target shows pictures, as far as its program tells.</summary>
        internal List<Rect> PicturePlaces(Func<bool> cancelled)
        {
            IntPtr h = Target; var l = new List<Rect>(); if (!Allowed(h)) return l;
            foreach (IntPtr w in Roots(h)) { Native.RECT b = Native.VisibleBounds(w); var window = new Rect(b.Left, b.Top, Math.Max(0, b.Width), Math.Max(0, b.Height)); foreach (AutomationElement e in Ask(w, Photos, false, false, cancelled)) { Rect r = e.Cached.BoundingRectangle; if (r.IsEmpty) continue; r.Intersect(window); if (!r.IsEmpty) l.Add(r); } } return l;
        }

        /// <summary>Everything that is on or off, with its state now. Asks only for such controls.</summary>
        public List<UiElement> Switches(Func<bool> cancelled)
        {
            IntPtr h = Target; if (!Allowed(h)) return new List<UiElement>();
            return Look(Roots(h), Toggles, true, new List<Rect>(), cancelled).Select(delegate(Seen s) { return s.E; }).Where(delegate(UiElement e) { return e.On != null; }).ToList();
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
                foreach (AutomationElement a in Ask(h, Texts, false, false, cancelled))
                {
                    string name = Clean(a.Cached.Name), norm = TextTools.Norm(name); int r = NameMatch.RankOf(name, norm, n);
                    Rect b = a.Cached.BoundingRectangle; if (r >= rank || r > (sureOnly ? NameMatch.Same : NameMatch.Has) || b.IsEmpty) continue;
                    if (r == NameMatch.Has && norm.Length > n.Length * 4 + 20) continue;                       // somewhere inside a paragraph: the pixels say where
                    b.Intersect(window); if (b.IsEmpty || b.Width < 1 || b.Height < 1) continue;
                    rank = r; best = new UiElement { Name = name, Norm = norm, Kind = "text", Bounds = b, Source = a };       // the source tells where it is when the page moves
                }
            }
            if (best != null || !Settings.Current.ReadPixels) return best;
            bool whole; best = NameMatch.InText(Text(roots, list, cancelled), n, out whole); return sureOnly && !whole ? null : best;
        }

        public bool NamelessAt(System.Windows.Point p) { Snapshot s; lock (gate) s = last; return s != null && s.Nameless.Any(delegate(Rect r) { return r.Contains(p); }); }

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
            for (int i = 0; i < 4 && seen.Count < Few && Native.ClassName(h).StartsWith("Chrome_WidgetWin", StringComparison.Ordinal); i++) { Thread.Sleep(90); seen = LookAndKeep(roots, true, null); }

            // Hidden before the names are cut: half an address would not be recognised.
            string title = Native.Title(h), dialog = ""; foreach (IntPtr r in roots) if (r != h && Native.Title(r).Trim().Length > 0 && Native.ClassName(r) != "Xaml_WindowedPopupClass") { dialog = Native.Title(r); break; }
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

    /// <summary>Windows programs that people call by their English and Turkish names.</summary>
    public static class AppNames
    {
        static readonly string[,] Pairs = {
            { "not defteri", "notepad" }, { "hesap makinesi", "calculator" }, { "dosya gezgini", "file explorer" }, { "ayarlar", "settings" }, { "ekran alintisi araci", "snipping tool" },
            { "fotograflar", "photos" }, { "kamera", "camera" }, { "saat", "clock" }, { "takvim", "calendar" }, { "posta", "mail" }, { "gorev yoneticisi", "task manager" },
            { "denetim masasi", "control panel" }, { "ses kaydedici", "sound recorder" }, { "hava durumu", "weather" }, { "yapiskan notlar", "sticky notes" }, { "medya oynatici", "media player" }, { "haritalar", "maps" } };
        /// <summary>The name in the other language, normalised; null when there is none.</summary>
        public static string Other(string norm)
        {
            for (int i = 0; i < Pairs.GetLength(0); i++) { if (Pairs[i, 0] == norm) return Pairs[i, 1]; if (Pairs[i, 1] == norm) return Pairs[i, 0]; }
            return null;
        }
    }
}
