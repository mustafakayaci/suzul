// The answer card of the Mac: when Süzül has something to say it steps in front of the screen and writes it there. What is written, how long it stays and where it stands is
// decided in src/UI/AnswerLogic.cs and AnswerPlacer.cs, as on Windows. Never active: the keyboard stays where it is.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Threading;
using Avalonia.Utilities;
using WPoint = System.Windows.Point;
using WRect = System.Windows.Rect;
using WSize = System.Windows.Size;

namespace Suzul
{
    /// <summary>The text of an answer. It is laid out once; then the lines appear one after another, each with a soft edge that runs along it.</summary>
    public sealed class AnswerPage : Control
    {
        sealed class Line { public TextLayout Layout; public TextLine Text; public int From, Length; public double X, Top, Width, Drop; public List<Avalonia.Rect> Plates = new List<Avalonia.Rect>(); public string Marker; }
        static readonly FontFamily code = new FontFamily("Menlo, SF Mono, Consolas"); readonly List<Line> lines = new List<Line>(); List<AnswerBlock> blocks = new List<AnswerBlock>(); double laidWidth = -1, height, widest, written; string plain = "";
        public new Suzul.Theme Theme { get { return null; } }      // the colours of Süzül, not the property of Avalonia with this name
        public AnswerPage() { IsHitTestVisible = false; }
        public int Characters { get; private set; }
        public string Plain { get { return plain; } }
        public double TextHeight { get { return height; } }
        public double Widest { get { return widest; } }
        bool Short { get { return blocks.Count == 1 && blocks[0].Marker == null && Characters <= 70; } }
        public void Set(string text) { blocks = AnswerText.Parse(text); plain = AnswerText.Plain(text); Characters = blocks.Sum(b => b.Text.Length); laidWidth = -1; written = 0; AutomationProperties.SetName(this, plain); InvalidateMeasure(); }
        /// <summary>The colours changed.</summary>
        public void Again() { double w = laidWidth; laidWidth = -1; if (w > 0) Lay(w); InvalidateVisual(); }

        public void Lay(double width)
        {
            width = Math.Max(60, width); if (Math.Abs(width - laidWidth) < 0.01) return; laidWidth = width; foreach (Line l in lines) l.Layout.Dispose(); lines.Clear(); Theme t = Theme.Current; double size = Short ? 18 : 15.5, step = Short ? 26 : 23.5, y = 0; widest = 0; int at = 0; bool first = true;
            FontFamily f = Theme.TextFont.Own; Typeface normal = new Typeface(f), bold = new Typeface(f, FontStyle.Normal, FontWeight.SemiBold), mono = new Typeface(code); IBrush ink = t["Ink"].Own;
            foreach (AnswerBlock b in blocks)
            {
                if (!first) y += b.Gap ? 11 : 3.5; first = false; double x = b.Marker == null ? 0 : b.Marker == "•" ? 20 : 24; string s = b.Text; var spans = new List<ValueSpan<TextRunProperties>>(); int c = 0; foreach (AnswerRun r in b.Runs) { if (r.Code || r.Bold) spans.Add(new ValueSpan<TextRunProperties>(c, r.Text.Length, new GenericTextRunProperties(r.Code ? mono : bold, r.Code ? size * 0.92 : size, null, ink))); c += r.Text.Length; }
                var layout = new TextLayout(s, normal, size, ink, TextAlignment.Left, TextWrapping.Wrap, null, null, FlowDirection.LeftToRight, Math.Max(40, width - x), textStyleOverrides: spans); bool head = true;
                foreach (TextLine l in layout.TextLines)
                {
                    if (l.Length <= 0) continue; int n = Math.Max(1, Math.Min(l.Length, Math.Max(1, s.Length - l.FirstTextSourceIndex))); var o = new Line { Layout = layout, Text = l, From = at + l.FirstTextSourceIndex, Length = n, X = x, Top = y, Drop = (step - l.Height) / 2, Width = x + l.WidthIncludingTrailingWhitespace, Marker = head ? b.Marker : null }; int k = 0;
                    foreach (AnswerRun r in b.Runs) { int a = Math.Max(k, l.FirstTextSourceIndex), z = Math.Min(k + r.Text.Length, l.FirstTextSourceIndex + n); k += r.Text.Length; if (!r.Code || z <= a) continue; foreach (TextBounds p in l.GetTextBounds(a, z - a)) o.Plates.Add(new Avalonia.Rect(p.Rectangle.X + x - 2.5, o.Drop + 0.5, p.Rectangle.Width + 5, Math.Max(1, l.Height - 0.5))); }
                    lines.Add(o); widest = Math.Max(widest, x + l.Width); y += step; head = false;
                }
                at += s.Length;
            }
            height = Math.Ceiling(y); widest = Math.Ceiling(widest);
        }
        /// <summary>Shows the first so many characters; the last few are still fading in.</summary>
        public void Write(double characters) { if (Math.Abs(written - characters) < 0.01) return; written = characters; InvalidateVisual(); }
        public double HeightAt(double characters) { for (int i = 0; i < lines.Count; i++) if (characters < lines[i].From + lines[i].Length) return i + 1 < lines.Count ? lines[i + 1].Top : height; return height; }

        public override void Render(DrawingContext dc)
        {
            const double Edge = 9; Theme t = Theme.Current;
            foreach (Line l in lines)
            {
                double p = (written - l.From) / l.Length; bool whole = written >= Characters || p >= 1 + Edge / l.Length; if (!whole && p <= 0) continue; IDisposable mask = null;
                if (!whole) { double w = Math.Max(1, l.Width), x = p * w, soft = Math.Min(w, Edge / l.Length * w); mask = dc.PushOpacityMask(new LinearGradientBrush { StartPoint = new RelativePoint(x - soft, 0, RelativeUnit.Absolute), EndPoint = new RelativePoint(x, 0, RelativeUnit.Absolute), GradientStops = { new GradientStop(Colors.Black, 0), new GradientStop(Colors.Transparent, 1) } }, new Avalonia.Rect(0, l.Top, w, 30)); }
                using (dc.PushTransform(Matrix.CreateTranslation(0, l.Top)))
                {
                    if (l.Marker == "•") dc.DrawEllipse(t["Sun"].Own, null, new Point(6, l.Drop + l.Text.Height / 2 + 1), 3, 3); else if (l.Marker != null) { var m = new FormattedText(l.Marker, Settings.Culture, FlowDirection.LeftToRight, new Typeface(Theme.TextFont.Own, FontStyle.Normal, FontWeight.SemiBold), 14.5, t["Soft"].Own); dc.DrawText(m, new Point(0, l.Drop + l.Text.Baseline - m.Baseline)); }
                    foreach (Avalonia.Rect r in l.Plates) dc.DrawRectangle(t["Hover"].Own, null, r, 4, 4); l.Text.Draw(dc, new Point(l.X, l.Drop));
                }
                if (mask != null) mask.Dispose();
            }
        }
        protected override Size MeasureOverride(Size room) { if (!double.IsInfinity(room.Width)) Lay(room.Width); return new Size(double.IsInfinity(room.Width) ? widest : Math.Min(room.Width, widest), height); }
        protected override Size ArrangeOverride(Size room) { return room; }
    }

    /// <summary>The picture of the card inside its window.</summary>
    public sealed class AnswerView
    {
        public readonly Panel Root; internal readonly Panel Holder, Seat; internal readonly Border Tools; internal readonly ScrollViewer Scroll; internal readonly Button Copy, Pin, Close; internal readonly AnswerPage Page = new AnswerPage(); readonly AnswerSheet sheet = new AnswerSheet(); readonly AnswerBall ball = new AnswerBall(); readonly LinearGradientBrush fade; readonly TranslateTransform rises = new TranslateTransform();
        const double SideX = 24, Above = 25, Below = 20, Inset = 14, ScrollBarRoom = 12; public const double SeatWidth = 100, SeatHeight = 46; double highest = 400; Control companion; bool scrolls; public event Action CopyPressed = delegate { }, PinPressed = delegate { }, ClosePressed = delegate { }; public event Action<double> Wheeled = delegate { };
        public AnswerView()
        {
            fade = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative), GradientStops = { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, 0), new GradientStop(Colors.Black, 1), new GradientStop(Colors.Transparent, 1) } };
            Scroll = new ScrollViewer { Content = Page, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false, Background = Brushes.Transparent };
            Copy = Tool(Look.Copy, delegate { CopyPressed(); }); Pin = Tool(Look.Pin, delegate { PinPressed(); }); Close = Tool(Look.Close, delegate { ClosePressed(); });
            Tools = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -20, 18, 0), IsVisible = false, Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { Copy, Pin, Close } } }; Tools.Paint(Border.BackgroundProperty, "Card"); Tools.Paint(Border.BorderBrushProperty, "Stroke");
            Seat = new Panel { Width = SeatWidth, Height = SeatHeight, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(AnswerSheet.HillLeft + (AnswerSheet.HillWidth - SeatWidth) / 2, 10 - SeatHeight, 0, 0), IsHitTestVisible = false, Children = { ball } };
            Holder = new Panel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Width = 360, Height = 80, RenderTransform = rises, Background = Brushes.Transparent, Children = { sheet, Scroll, Seat, Tools } }; Root = new Panel { Children = { Holder } }; Scroll.ScrollChanged += delegate { Fade(); };
            Scroll.AddHandler(InputElement.PointerWheelChangedEvent, delegate(object o, PointerWheelEventArgs e) { e.Handled = true; if (scrolls) Wheeled(-e.Delta.Y * 60); }, Avalonia.Interactivity.RoutingStrategies.Tunnel); Texts(false); PinShown(false);
        }
        static Button Tool(Geometry icon, Action press) { Button b = Look.Make("icon", icon, press); b.Width = b.Height = 30; b.Focusable = false; return b; }
        public void Texts(bool copied) { Look.Name(Copy, copied ? Settings.L("Kopyalandı", "Copied") : Settings.L("Kopyala", "Copy")); Copy.Content = copied ? Look.Check : Look.Copy; Look.Name(Close, Settings.L("Kapat (Esc)", "Close (Esc)")); AutomationProperties.SetName(Root, Settings.L("Süzül'ün cevabı", "Süzül's answer")); }
        public void PinShown(bool on) { Look.Tag(Pin, "on", on); Look.Name(Pin, on ? Settings.L("Kendiliğinden kapansın", "Let it close by itself") : Settings.L("Ekranda kalsın", "Keep it on the screen")); }
        public void ThemeChanged() { Page.Again(); sheet.InvalidateVisual(); ball.InvalidateVisual(); }
        public void Take(Control who) { if (companion == who) return; Seat.Children.Clear(); companion = who; if (who == null) { Seat.Children.Add(ball); return; } var old = who.Parent as Panel; if (old != null) old.Children.Remove(who); Seat.Children.Add(who); }
        /// <summary>Lays the text out and returns the size the finished card has.</summary>
        public WSize Set(string text, UiMonitor m, double limit = double.MaxValue)
        {
            Page.Set(text); highest = AnswerPlace.Highest(m); double most = Math.Min(limit, AnswerPlace.Widest(m)), w = Math.Min(most, AnswerPlace.WidthFor(Page.Characters)); Page.Lay(w - 2 * SideX - 2); if (w < most && Page.TextHeight > (w < 480 ? 5 : 9) * 24) { w = Math.Min(most, w + 100); Page.Lay(w - 2 * SideX - 2); }
            double wide = Math.Max(Math.Min(most, AnswerPlace.Narrow), Math.Min(w, Page.Widest + 2 * SideX + 3)); Page.Lay(wide - 2 * SideX - 2); Scroll.ScrollToHome(); double full = Page.TextHeight + Above + Below + 2; scrolls = full > highest + 0.5; Scroll.VerticalScrollBarVisibility = scrolls ? ScrollBarVisibility.Visible : ScrollBarVisibility.Hidden;
            Scroll.Margin = scrolls ? new Thickness(1, Inset, 5, Inset) : new Thickness(1); Page.Margin = new Thickness(SideX, Edge, scrolls ? SideX - ScrollBarRoom - 4 : SideX, scrolls ? 6 : Below); return new WSize(wide, Math.Ceiling(Math.Min(highest, full)));
        }
        double Edge { get { return scrolls ? Above - Inset : Above; } }
        public double HeightAt(double characters) { return Math.Ceiling(Math.Min(highest, Page.HeightAt(characters) + Above + Below + 2)); }
        public void Pose(WRect card, double alpha, double rise, double characters, double seconds, double talk) { Holder.Margin = new Thickness(card.X, card.Y, 0, 0); Holder.Width = card.Width; Holder.Height = card.Height; Root.Opacity = alpha; rises.Y = rise; Page.Write(characters); if (companion == null) ball.Move(seconds, talk); Fade(); }
        void Fade()
        {
            if (!scrolls) { if (Page.OpacityMask != null) Page.OpacityMask = null; return; } double view = Scroll.Viewport.Height, all = Page.TextHeight; if (view < 40 || all <= 0) return; double at = Scroll.Offset.Y - Edge, end = at + view, soft = 30, a = at <= 0 ? 0 : at / all, b = end >= all ? 1 : end / all, s = soft / all;
            fade.GradientStops[0].Offset = a; fade.GradientStops[1].Offset = at <= 0 ? 0 : a + s * Math.Min(1, at / soft); fade.GradientStops[2].Offset = end >= all ? 1 : b - s; fade.GradientStops[3].Offset = b; fade.GradientStops[0].Color = at <= 0 ? Colors.Black : Colors.Transparent; fade.GradientStops[3].Color = end >= all ? Colors.Black : Colors.Transparent; if (Page.OpacityMask == null) Page.OpacityMask = fade;
        }
        public void ShowTools(double alpha) { Tools.Opacity = alpha; Tools.IsVisible = alpha > 0.01; }
    }

    /// <summary>The window of the card. Create it on the main thread; Answer, MakeWay, Status and ScreenRect may be used from any.</summary>
    public sealed class AnswerCard : IDisposable
    {
        readonly AnswerView view = new AnswerView(); readonly AnswerClock clock = new AnswerClock(); readonly EscWatch esc; readonly DispatcherTimer beat, copied; readonly object gate = new object(); static readonly Stopwatch time = Stopwatch.StartNew(); readonly Glass window;
        UiMonitor monitor; WRect goal, frame, shown = WRect.Empty, spot = WRect.Empty, heldAt = WRect.Empty; double x, y, w, h, alpha, rise, talk, tools, born, begun, last, scroll = -1; bool open, leaving, moving, disposed, running, writing, dragging; volatile bool aside; int characters, least; long asideUntil; string text = ""; PlaceScene scene; WRect? stood; WPoint held;
        public Func<Control> Companion; public Action<bool> Talking = delegate { }; public Func<WRect> Bar = delegate { return WRect.Empty; }; public Func<IntPtr> Working = delegate { return IntPtr.Zero; };
        public Func<UiMonitor, IntPtr, int, ScreenMap> Map = delegate { return null; }; public Func<IntPtr, PlaceInput> Known = delegate { return new PlaceInput(); }; public ChosenPlaces Places;

        public AnswerCard()
        {
            window = new Glass(Settings.L("Süzül'ün cevabı", "Süzül's answer"), view.Root, Glass.CardLevel, false); view.Root.Opacity = 0; esc = new EscWatch(delegate { if (Speaker.Speaking) Speaker.Silence(); Leave(); });
            beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) }; beat.Tick += delegate { Beat(); }; copied = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) }; copied.Tick += delegate { copied.Stop(); view.Texts(false); };
            view.ClosePressed += delegate { Leave(); Back(); }; view.CopyPressed += delegate { ClipboardWork.Set(view.Page.Plain); view.Texts(true); copied.Stop(); copied.Start(); Back(); }; view.PinPressed += delegate { clock.Pin(!clock.Pinned, Now); view.PinShown(clock.Pinned); Wake(); Back(); };
            view.Holder.PointerEntered += delegate { clock.Mouse(true, Now); Wake(); }; view.Holder.PointerExited += delegate { clock.Mouse(false, Now); Wake(); };
            view.Wheeled += delegate(double d) { double most = Math.Max(0, view.Scroll.Extent.Height - view.Scroll.Viewport.Height); scroll = Math.Max(0, Math.Min(most, (scroll < 0 ? view.Scroll.Offset.Y : scroll) + d)); if (Theme.Motion) Wake(); else { view.Scroll.Offset = new Vector(0, scroll); scroll = -1; } };
            view.Holder.PointerPressed += delegate(object o, PointerPressedEventArgs e) { if (!open || leaving || !e.GetCurrentPoint(view.Holder).Properties.IsLeftButtonPressed) return; held = Mac.Cursor(); heldAt = goal; dragging = false; e.Pointer.Capture(view.Holder); e.Handled = true; };
            view.Holder.PointerMoved += delegate(object o, PointerEventArgs e) { if (e.Pointer.Captured == view.Holder) { WPoint p = Mac.Cursor(); Drag(new System.Windows.Vector(p.X - held.X, p.Y - held.Y)); } }; view.Holder.PointerReleased += delegate(object o, PointerReleasedEventArgs e) { e.Pointer.Capture(null); Drop(); Back(); }; view.Holder.PointerCaptureLost += delegate { Drop(); }; Theme.Changed += OnTheme;
        }
        // A click on the card must not keep the keyboard: it goes back to the program of the user.
        static void Back() { Mac.sz_give_back(); }
        void Drag(System.Windows.Vector by)
        {
            if (!open || leaving || monitor == null || !dragging && by.Length < 5) return; if (!dragging) { dragging = true; if (heldAt.IsEmpty) heldAt = goal; } goal = LabelPlacer.Into(new WRect(Math.Round(heldAt.X + by.X), Math.Round(heldAt.Y + by.Y), goal.Width, goal.Height), monitor.Work); x = goal.X; y = goal.Y; stood = goal; frame = AnswerPlace.Window(monitor, goal); lock (gate) shown = goal; Put(); Draw(0); Wake();
        }
        void Drop() { if (!dragging) return; dragging = false; heldAt = WRect.Empty; if (Places == null || !open) return; IntPtr p = Working(); if (p == IntPtr.Zero) p = Native.GetForegroundWindow(); if (p != IntPtr.Zero) Places.Set(Native.ProcessName(p), monitor, goal); }

        static long Now { get { return time.ElapsedMilliseconds; } }
        internal AnswerView View { get { return view; } }
        /// <summary>The finished card in points, empty while there is none. Any thread.</summary>
        public WRect ScreenRect { get { lock (gate) return shown; } }
        void Post(Action a) { if (!disposed) Dispatcher.UIThread.Post(delegate { if (!disposed) a(); }); }
        public void Answer(string words, WRect? about) { if (!string.IsNullOrWhiteSpace(words)) Post(delegate { Open(words, about ?? WRect.Empty); }); }
        public void Announce(string words) { if (!string.IsNullOrWhiteSpace(words)) Post(delegate { least = AnswerText.NoticeMs; try { Open(words, WRect.Empty); } finally { least = 0; } }); }
        public void Close() { Post(Leave); }
        public void Status(StatusKind kind) { bool busy = BarModel.IsRunning(kind) || !Settings.Current.HandsFree && (kind == StatusKind.Listening || kind == StatusKind.Hearing); Post(delegate { running = busy; UpdateEsc(); if (open) Follow(); }); }

        WRect Find(UiMonitor m, ref WSize size, WRect about, int wait)
        {
            IntPtr p = Working(); if (p == IntPtr.Zero) p = Native.GetForegroundWindow(); PlaceInput i = Known(p); i.Monitor = m; i.Window = p; i.Bar = Bar(); i.About = about; i.Places = Places; i.Map = Map(m, p, wait); scene = PlaceScene.Read(i); double widest = AnswerPlacer.Widest(scene, size, stood); if (widest < size.Width - 1) size = view.Set(text, m, widest); WRect r = AnswerPlacer.Best(scene, size, stood); stood = r; return r;
        }
        UiMonitor Screen(WRect about)
        {
            List<UiMonitor> all = UiNative.Monitors(); if (all.Count == 0) return null; if (!about.IsEmpty) return UiMonitor.At(all, Middle(about)); foreach (IntPtr f in new[] { Native.GetForegroundWindow(), Working() }) { if (f == IntPtr.Zero || Native.ProcessId(f) == (uint)Environment.ProcessId) continue; WRect b = Native.Area(f); if (b.Width > 60 && b.Height > 40) return UiMonitor.At(all, Middle(b)); }
            WRect bar = Bar(); if (!bar.IsEmpty) return UiMonitor.At(all, Middle(bar)); return all[0];
        }
        static WPoint Middle(WRect r) { return new WPoint(r.X + r.Width / 2, r.Y + r.Height / 2); }

        void Open(string words, WRect about)
        {
            UiMonitor m = Screen(about); if (m == null) return; bool morph = open && alpha > 0.2 && monitor != null && monitor.Bounds == m.Bounds; text = words; spot = about; monitor = m; view.Take(Companion == null ? null : Companion()); WSize size = view.Set(words, m); characters = view.Page.Characters; if (characters == 0) { if (open) Leave(); return; }
            WRect old = frame; goal = Find(m, ref size, about, 40); frame = AnswerPlace.Window(m, goal); if (morph && Math.Abs(old.Bottom - frame.Bottom) < 1 && Math.Abs(old.X - frame.X) < 1) alpha = Math.Max(alpha, 0.6); else { morph = false; x = goal.X; y = goal.Y; w = goal.Width; h = view.HeightAt(10); alpha = 0; rise = 12; } if (!Theme.Motion) { x = goal.X; y = goal.Y; w = goal.Width; h = goal.Height; alpha = 1; rise = 0; }
            open = true; leaving = false; writing = true; scroll = -1; aside = false; double t = time.Elapsed.TotalSeconds; born = morph ? born : t; begun = last = t; view.PinShown(false); view.Texts(false); copied.Stop(); clock.Start(Now + (Theme.Motion ? AnswerText.WriteMs(characters) : 0), Math.Max(least, AnswerText.StayMs(characters + Han.Length(words) - words.Length)), Settings.Current.AnswerStays); clock.Mouse(view.Holder.IsPointerOver && morph, Now);
            lock (gate) shown = goal; Talking(true); Draw(0); Put(); window.Appear(); Put(); AutomationProperties.SetLiveSetting(view.Page, AutomationLiveSetting.Polite); UpdateEsc(); Wake(); beat.Start();
        }
        void Put() { window.Put(frame); window.Solid(goal, aside || leaving); }
        /// <summary>The screens changed: laid out again at once, the words that stand there stay.</summary>
        public void ScreensChanged() { Post(delegate { if (open) Resettle(); }); }
        void Resettle() { UiMonitor m = Screen(spot); if (m == null) return; monitor = m; WSize size = view.Set(text, m); goal = Find(m, ref size, spot, 0); frame = AnswerPlace.Window(m, goal); x = goal.X; y = goal.Y; w = goal.Width; h = goal.Height; lock (gate) shown = goal; Put(); Draw(0); Wake(); }
        void Follow()
        {
            if (monitor == null || leaving) return; WRect bar = Bar(); if (bar.IsEmpty) return; WRect near = goal; near.Inflate(0, 4); if (!LabelPlacer.Cuts(near, bar)) return; scene.Bar = bar; goal = AnswerPlacer.Best(scene, new WSize(goal.Width, goal.Height), goal); stood = goal; lock (gate) shown = goal; WRect f = AnswerPlace.Window(monitor, goal); if (f != frame) { frame = f; Put(); } Wake();
        }
        void Wake() { if (moving || !open) return; if (!Theme.Motion) { Draw(1); return; } moving = true; last = time.Elapsed.TotalSeconds; System.Windows.Media.CompositionTarget.Rendering += Frame; }
        void Halt() { if (!moving) return; moving = false; System.Windows.Media.CompositionTarget.Rendering -= Frame; }
        void Frame(object sender, EventArgs e) { double now = time.Elapsed.TotalSeconds; if (now - last < 0.0125) return; double dt = Math.Min(0.05, now - last); last = now; Draw(dt); }
        static bool Near(ref double v, double to, double dt, double tau, double enough) { v += (to - v) * (1 - Math.Exp(-dt / tau)); if (Math.Abs(to - v) < enough) { v = to; return true; } return false; }
        /// <summary>One picture. Every value runs softly to its goal, so a new answer, a moved bar or a leaving card can interrupt anything.</summary>
        void Draw(double dt)
        {
            if (!open) return; bool motion = Theme.Motion, still = true; double now = time.Elapsed.TotalSeconds, ms = (now - begun) * 1000, chars = motion ? AnswerText.Written(ms, characters) : characters; bool done = !motion || ms >= AnswerText.WriteMs(characters); if (!motion) dt = 10; if (done && writing) { writing = false; Talking(false); } if (!done) still = false; double wantH = done ? goal.Height : view.HeightAt(chars + characters * 0.06 + 12), wantA = leaving ? 0 : aside ? 0.16 : 1;
            still &= Near(ref x, goal.X, dt, 0.06, 0.3) & Near(ref y, goal.Y, dt, 0.06, 0.3) & Near(ref w, goal.Width, dt, 0.06, 0.3) & Near(ref h, Math.Min(wantH, goal.Height), dt, 0.045, 0.3) & Near(ref alpha, wantA, dt, leaving ? 0.05 : 0.045, 0.01) & Near(ref rise, leaving ? 8 : 0, dt, leaving ? 0.07 : 0.06, 0.05) & Near(ref talk, writing && motion ? 1 : 0, dt, writing ? 0.03 : 0.12, 0.01) & Near(ref tools, (clock.Hover || clock.Pinned) && !leaving ? 1 : 0, dt, 0.05, 0.02);
            if (scroll >= 0) { double at = view.Scroll.Offset.Y; bool there = Near(ref at, scroll, dt, 0.055, 0.5); view.Scroll.Offset = new Vector(0, at); if (there) scroll = -1; else still = false; } view.Pose(new WRect(x - frame.X, y - frame.Y, w, h), alpha, rise, chars, now - born, talk); view.ShowTools(tools); if (leaving && alpha <= 0) { Halt(); Gone(); return; } if (still) Halt();
        }
        void Beat() { if (!open) { beat.Stop(); return; } if (aside && Now > asideUntil) { aside = false; Put(); Wake(); } if (!dragging) Follow(); UpdateEsc(); if (!leaving && clock.Over(Now)) Leave(); }
        void Leave() { if (!open || leaving) return; leaving = true; lock (gate) shown = WRect.Empty; if (writing) { writing = false; Talking(false); } window.Solid(goal, true); UpdateEsc(); Wake(); }
        void Gone() { open = leaving = false; beat.Stop(); lock (gate) shown = WRect.Empty; DispatcherTimer.RunOnce(delegate { if (!open && !disposed) { window.Vanish(); view.Take(null); } }, TimeSpan.FromMilliseconds(120)); }
        /// <summary>Something under the card is about to be clicked: it lets the mouse through at once and fades until that is over. null: everything under it is wanted, so the card goes.</summary>
        public void MakeWay(WPoint? at)
        {
            lock (gate) if (shown.IsEmpty || at.HasValue && !shown.Contains(at.Value)) return; if (!at.HasValue) { window.Solid(goal, true); Close(); return; } asideUntil = Now + 900; aside = true; window.Solid(goal, true); Post(Wake);
        }
        void UpdateEsc() { esc.On = open && !leaving && !running && !disposed; }
        void OnTheme() { Post(delegate { view.ThemeChanged(); if (open) Resettle(); }); }
        public void Dispose() { if (disposed) return; Halt(); esc.On = false; disposed = true; open = false; beat.Stop(); copied.Stop(); Theme.Changed -= OnTheme; lock (gate) shown = WRect.Empty; window.Close(); }
    }
}
