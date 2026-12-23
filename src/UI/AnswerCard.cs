// The answer card: when Süzül has something to say it steps in front of the screen and writes it there.
// AnswerPage writes the text, AnswerView is the picture of the card, AnswerCard is its window: always in front, never active, not in screen pictures.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.TextFormatting;
using System.Windows.Threading;

namespace Suzul
{
    /// <summary>The text of an answer. It is laid out once; then the lines appear one after another, each with a soft edge that runs along it. That costs almost nothing per picture.</summary>
    public sealed class AnswerPage : FrameworkElement
    {
        // ---- what the text formatter of Windows wants to know

        sealed class Look : TextRunProperties
        {
            readonly Typeface face; readonly double size; readonly Brush ink;
            public Look(FontFamily family, bool bold, double size, Brush ink, double scale) { face = new Typeface(family, FontStyles.Normal, bold ? FontWeights.SemiBold : FontWeights.Normal, FontStretches.Normal); this.size = size; this.ink = ink; PixelsPerDip = scale; }
            public override Typeface Typeface { get { return face; } }
            public override double FontRenderingEmSize { get { return size; } }
            public override double FontHintingEmSize { get { return size; } }
            public override Brush ForegroundBrush { get { return ink; } }
            public override Brush BackgroundBrush { get { return null; } }
            public override CultureInfo CultureInfo { get { return Settings.Culture; } }
            public override TextDecorationCollection TextDecorations { get { return null; } }
            public override TextEffectCollection TextEffects { get { return null; } }
        }
        sealed class Shape : TextParagraphProperties
        {
            readonly TextRunProperties look; public Shape(TextRunProperties look) { this.look = look; }
            public override FlowDirection FlowDirection { get { return FlowDirection.LeftToRight; } }
            public override TextAlignment TextAlignment { get { return TextAlignment.Left; } }
            public override double LineHeight { get { return 0; } }
            public override bool FirstLineInParagraph { get { return false; } }
            public override TextRunProperties DefaultTextRunProperties { get { return look; } }
            public override TextWrapping TextWrapping { get { return TextWrapping.Wrap; } }
            public override TextMarkerProperties TextMarkerProperties { get { return null; } }
            public override double Indent { get { return 0; } }
        }
        sealed class Source : TextSource
        {
            readonly List<KeyValuePair<string, Look>> runs = new List<KeyValuePair<string, Look>>(); public int Length;
            public void Add(string s, Look look) { runs.Add(new KeyValuePair<string, Look>(s, look)); Length += s.Length; }
            public override TextRun GetTextRun(int at)
            {
                foreach (KeyValuePair<string, Look> r in runs) { if (at < r.Key.Length) return new TextCharacters(r.Key, at, r.Key.Length - at, r.Value); at -= r.Key.Length; }
                return new TextEndOfParagraph(1);
            }
            public override TextSpan<CultureSpecificCharacterBufferRange> GetPrecedingText(int limit) { return new TextSpan<CultureSpecificCharacterBufferRange>(0, new CultureSpecificCharacterBufferRange(CultureInfo.InvariantCulture, CharacterBufferRange.Empty)); }
            public override int GetTextEffectCharacterIndexFromTextSourceCharacterIndex(int at) { return at; }
        }

        sealed class Line { public DrawingVisual Visual; public int From, Length; public double Top, Width, State = -1; public LinearGradientBrush Mask; }

        static readonly FontFamily code = new FontFamily("Cascadia Mono, Consolas");
        readonly VisualCollection visuals; readonly List<Line> lines = new List<Line>(); readonly TextFormatter formatter = TextFormatter.Create(TextFormattingMode.Ideal);
        List<AnswerBlock> blocks = new List<AnswerBlock>(); double laidWidth = -1, height, widest, written; string plain = "";
        /// <summary>Pixels per unit of the screen it is drawn on.</summary>
        public double Scale = 1;

        public AnswerPage() { visuals = new VisualCollection(this); IsHitTestVisible = false; }

        public int Characters { get; private set; }
        public string Plain { get { return plain; } }
        public double TextHeight { get { return height; } }
        /// <summary>Width of the longest line, for a card that is no wider than its words.</summary>
        public double Widest { get { return widest; } }
        public int LineCount { get { return lines.Count; } }
        /// <summary>A few words are said a little louder than a page.</summary>
        bool Short { get { return blocks.Count == 1 && blocks[0].Marker == null && Characters <= 70; } }

        public void Set(string text)
        {
            blocks = AnswerText.Parse(text); plain = AnswerText.Plain(text); int n = 0; foreach (AnswerBlock b in blocks) n += b.Text.Length; Characters = n; laidWidth = -1; written = 0; InvalidateMeasure();
        }
        /// <summary>Colours or the scale changed.</summary>
        public void Again() { double w = laidWidth, p = written; laidWidth = -1; if (w > 0) { Lay(w); Write(p); } InvalidateMeasure(); }

        public void Lay(double width)
        {
            width = Math.Max(60, width); if (Math.Abs(width - laidWidth) < 0.01) return;
            laidWidth = width; visuals.Clear(); lines.Clear(); Theme t = Theme.Current; double size = Short ? 18 : 15.5, step = Short ? 26 : 23.5, y = 0; widest = 0; int at = 0; bool first = true;
            Look normal = new Look(Theme.TextFont, false, size, t["Ink"], Scale), bold = new Look(Theme.TextFont, true, size, t["Ink"], Scale), mono = new Look(code, false, size * 0.92, t["Ink"], Scale), soft = new Look(Theme.TextFont, true, size - 1, t["Soft"], Scale);
            foreach (AnswerBlock b in blocks)
            {
                if (!first) y += b.Gap ? 11 : 3.5; first = false; double x = b.Marker == null ? 0 : b.Marker == "•" ? 20 : 24;
                var s = new Source(); foreach (AnswerRun r in b.Runs) s.Add(r.Text, r.Code ? mono : r.Bold ? bold : normal);
                TextLineBreak rest = null; int from = 0; bool head = true; var shape = new Shape(normal);
                while (from < s.Length)
                {
                    using (TextLine l = formatter.FormatLine(s, from, Math.Max(40, width - x), shape, rest))
                    {
                        int n = Math.Max(1, Math.Min(l.Length, s.Length - from)); var v = new DrawingVisual(); double top = (step - l.TextHeight) / 2, w = l.WidthIncludingTrailingWhitespace;
                        using (DrawingContext dc = v.RenderOpen())
                        {
                            if (head && b.Marker == "•") dc.DrawEllipse(t["Sun"], null, new Point(6, step / 2 + 1), 3, 3);
                            else if (head && b.Marker != null) using (TextLine m = formatter.FormatLine(One(b.Marker, soft), 0, 40, new Shape(soft), null)) m.Draw(dc, new Point(0, top + l.TextBaseline - m.TextBaseline), InvertAxes.None);
                            int c = 0; foreach (AnswerRun r in b.Runs)
                            {
                                int a = Math.Max(c, from), z = Math.Min(c + r.Text.Length, from + n); c += r.Text.Length; if (!r.Code || z <= a) continue;
                                foreach (TextBounds p in l.GetTextBounds(a, z - a)) { Rect q = p.Rectangle; q.Offset(x, top); q = new Rect(q.X - 2.5, q.Y + 0.5, q.Width + 5, Math.Max(1, q.Height - 0.5)); dc.DrawRoundedRectangle(t["Hover"], t.Kind == ThemeKind.HighContrast ? new Pen(t["Ink"], 1) : null, q, 4, 4); }
                            }
                            l.Draw(dc, new Point(x, top), InvertAxes.None);
                        }
                        v.Offset = new Vector(0, y); visuals.Add(v); lines.Add(new Line { Visual = v, From = at + from, Length = n, Top = y, Width = x + w }); widest = Math.Max(widest, x + l.Width);
                        TextLineBreak old = rest; rest = l.GetTextLineBreak(); if (old != null) old.Dispose(); from += n; y += step; head = false;
                    }
                }
                if (rest != null) rest.Dispose(); at += s.Length;
            }
            height = Math.Ceiling(y); widest = Math.Ceiling(widest);
        }
        static Source One(string s, Look l) { var x = new Source(); x.Add(s, l); return x; }

        /// <summary>Shows the first so many characters; the last few are still fading in.</summary>
        public void Write(double characters)
        {
            written = characters; const double Edge = 9;
            foreach (Line l in lines)
            {
                double p = (characters - l.From) / l.Length, s = characters >= Characters || p >= 1 + Edge / l.Length ? 1 : p <= 0 ? 0 : 0.5; if (s != 0.5 && s == l.State) continue;
                l.State = s; if (s != 0.5) { l.Visual.OpacityMask = null; l.Mask = null; l.Visual.Opacity = s; continue; }
                l.Visual.Opacity = 1; double w = Math.Max(1, l.Width), x = p * w, soft = Math.Min(w, Edge / l.Length * w);
                if (l.Mask == null) { l.Mask = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, GradientStops = new GradientStopCollection { new GradientStop(Colors.Black, 0), new GradientStop(Colors.Transparent, 1) } }; l.Visual.OpacityMask = l.Mask; }
                l.Mask.StartPoint = new Point(x - soft, 0); l.Mask.EndPoint = new Point(x, 0);
            }
        }
        /// <summary>Height of what stands there after so many characters.</summary>
        public double HeightAt(double characters)
        {
            for (int i = 0; i < lines.Count; i++) if (characters < lines[i].From + lines[i].Length) return i + 1 < lines.Count ? lines[i + 1].Top : height;
            return height;
        }

        protected override int VisualChildrenCount { get { return visuals.Count; } }
        protected override Visual GetVisualChild(int i) { return visuals[i]; }
        protected override Size MeasureOverride(Size room) { if (!double.IsInfinity(room.Width)) Lay(room.Width); return new Size(double.IsInfinity(room.Width) ? widest : Math.Min(room.Width, widest), height); }
        protected override Size ArrangeOverride(Size room) { return room; }

        sealed class Peer : FrameworkElementAutomationPeer
        {
            public Peer(AnswerPage p) : base(p) { }
            protected override AutomationControlType GetAutomationControlTypeCore() { return AutomationControlType.Text; }
            protected override string GetNameCore() { return ((AnswerPage)Owner).plain; }
            protected override string GetClassNameCore() { return "Answer"; }
        }
        protected override AutomationPeer OnCreateAutomationPeer() { return new Peer(this); }
    }

    /// <summary>Süzül's line of air with the marigold ball on it, in the hill of the card. While the answer is being written the line speaks and the ball hops.</summary>
    sealed class AnswerBall : FrameworkElement
    {
        double hop, squash, talk, phase; public const double Radius = 6;
        public AnswerBall() { IsHitTestVisible = false; }
        /// <summary>seconds since the card came; talk: 1 while writing, going down to 0 afterwards.</summary>
        public void Move(double seconds, double talk)
        {
            if (talk <= 0 && this.talk <= 0) return; double wave = Math.Abs(Math.Sin(seconds * Math.PI * 2.5));
            hop = 11 * wave * talk; squash = talk * Math.Max(0, 1 - wave * 3.2); this.talk = talk; phase = seconds; InvalidateVisual();
        }
        double Y(double u, double voice)
        {
            double env = Math.Pow(Math.Max(0, Math.Sin(Math.PI * u)), 1.2); return -1.7 * (1 - 0.6 * voice) * Math.Sin(2 * Math.PI * (u - 0.32)) + voice * env * 3.2 * (0.62 * Math.Sin(2 * Math.PI * (1.4 * u - phase * 1.7)) + 0.38 * Math.Sin(2 * Math.PI * (2.7 * u + phase * 1.1)));
        }
        protected override void OnRender(DrawingContext dc)
        {
            const int N = 40; double w = ActualWidth, mid = ActualHeight - 7, half = 1.35; if (w < 20) return; var up = new Point[N + 1]; var down = new Point[N + 1];
            for (int i = 0; i <= N; i++) { double u = i / (double)N, y = mid + Y(u, talk), t = half * GlideShape.Taper(u); up[i] = new Point(u * w, y - t); down[N - i] = new Point(u * w, y + t); }
            var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(up[0], true, true); c.PolyLineTo(up, false, true); c.PolyLineTo(down, false, true); } g.Freeze(); dc.DrawGeometry(Theme.Current["Air"], null, g);
            const double At = 0.56; double rx = Radius * (1 + 0.14 * squash), ry = Radius * (1 - 0.14 * squash); dc.DrawEllipse(Theme.Current["Sun"], null, new Point(At * w, mid + Y(At, talk) - half - 1.2 - ry - hop), rx, ry);
        }
    }

    /// <summary>The body of the card: a rounded sheet whose upper edge rises to a hill where the companion stands, with a soft shadow.</summary>
    sealed class AnswerSheet : FrameworkElement
    {
        public const double Corner = 18, HillLeft = 20, HillWidth = 128, HillHeight = 34; const int Plates = 10;
        static readonly Pen[] pens = Pens();
        static Pen[] Pens() { var p = new Pen[Plates]; for (int i = 0; i < Plates; i++) { var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(2 + 4.2 * (Plates - i) / Plates), 4, 16, 16)); b.Freeze(); p[i] = new Pen(b, 2 + i * 3.4) { LineJoin = PenLineJoin.Round }; p[i].Freeze(); } return p; }
        internal static Geometry Outline(double w, double h, double inset)
        {
            double l = inset, t = inset, r = w - inset, b = h - inset, c = Corner - inset, x = HillLeft, z = HillLeft + HillWidth, top = -HillHeight + inset; var g = new StreamGeometry();
            using (StreamGeometryContext s = g.Open())
            {
                s.BeginFigure(new Point(l, t + c), true, true); s.ArcTo(new Point(l + c, t), new Size(c, c), 0, false, SweepDirection.Clockwise, true, true); s.LineTo(new Point(x, t), true, true);
                s.BezierTo(new Point(x + 15, t), new Point(x + 13, top), new Point(x + 34, top), true, true); s.LineTo(new Point(z - 34, top), true, true); s.BezierTo(new Point(z - 13, top), new Point(z - 15, t), new Point(z, t), true, true);
                s.LineTo(new Point(r - c, t), true, true); s.ArcTo(new Point(r, t + c), new Size(c, c), 0, false, SweepDirection.Clockwise, true, true); s.LineTo(new Point(r, b - c), true, true); s.ArcTo(new Point(r - c, b), new Size(c, c), 0, false, SweepDirection.Clockwise, true, true);
                s.LineTo(new Point(l + c, b), true, true); s.ArcTo(new Point(l, b - c), new Size(c, c), 0, false, SweepDirection.Clockwise, true, true);
            }
            g.Freeze(); return g;
        }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 100 || h < 40) return; Theme t = Theme.Current; Geometry g = Outline(w, h, 0.5);
            if (t.Kind != ThemeKind.HighContrast) { dc.PushTransform(new TranslateTransform(0, 4)); for (int i = Plates - 1; i >= 0; i--) dc.DrawGeometry(null, pens[i], g); dc.Pop(); }
            var edge = new Pen(t["Stroke"], t.Kind == ThemeKind.HighContrast ? 2 : 1); edge.Freeze(); dc.DrawGeometry(t["Card"], edge, g);
        }
    }

    /// <summary>The picture of the card inside its window. No clock of its own and no place on the screen, so it can also be drawn for tests and pictures.</summary>
    public sealed class AnswerView
    {
        public readonly Grid Root;
        internal readonly Grid Holder; internal readonly Border Tools; internal readonly ScrollViewer Scroll; internal readonly Button Copy, Pin, Close; internal readonly AnswerPage Page = new AnswerPage(); internal readonly Grid Seat;
        readonly AnswerSheet sheet = new AnswerSheet(); readonly AnswerBall ball = new AnswerBall(); readonly LinearGradientBrush fade;
        static readonly Geometry copyIcon = Icon("M 7.6,7.2 L 14.6,7.2 C 15.4,7.2 16,7.8 16,8.6 L 16,15.6 C 16,16.4 15.4,17 14.6,17 L 7.6,17 C 6.8,17 6.2,16.4 6.2,15.6 L 6.2,8.6 C 6.2,7.8 6.8,7.2 7.6,7.2 Z M 4.6,12.6 C 4.2,12.4 4,12 4,11.6 L 4,5.4 C 4,4.6 4.6,4 5.4,4 L 11.6,4 C 12,4 12.4,4.2 12.6,4.6"),
            pinIcon = Icon("M 7.4,3.4 L 12.6,3.4 M 8.2,3.4 L 7.8,8.6 C 6.4,9.4 5.6,10.4 5.4,12 L 14.6,12 C 14.4,10.4 13.6,9.4 12.2,8.6 L 11.8,3.4 M 10,12 L 10,17");
        static Geometry Icon(string s) { Geometry g = Geometry.Parse(s); g.Freeze(); return g; }
        const double SideX = 24, Above = 25, Below = 20, Inset = 14;      // Inset: the scrolled text ends so far from the edge of the card
        public const double SeatWidth = 100, SeatHeight = 46;
        double highest = 400; FrameworkElement companion; bool scrolls;

        public event Action CopyPressed = delegate { }, PinPressed = delegate { }, ClosePressed = delegate { };
        /// <summary>The wheel turned; units to go on, down is positive.</summary>
        public event Action<double> Wheeled = delegate { };

        public AnswerView()
        {
            Root = new Grid { Background = null, UseLayoutRounding = false, SnapsToDevicePixels = true }; Root.Resources.MergedDictionaries.Add((ResourceDictionary)UiFiles.Load("Styles.xaml")); Theme.Current.Apply(Root.Resources);
            Holder = new Grid { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, RenderTransform = new TranslateTransform(), Width = 360, Height = 80 };
            fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1), GradientStops = new GradientStopCollection { new GradientStop(Colors.Transparent, 0), new GradientStop(Colors.Black, 0), new GradientStop(Colors.Black, 1), new GradientStop(Colors.Transparent, 1) } };
            Scroll = new ScrollViewer { Content = Page, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, CanContentScroll = false, PanningMode = PanningMode.VerticalOnly, Background = Brushes.Transparent };      // a background, so that the wheel works between the letters
            Copy = Tool(copyIcon); Pin = Tool(pinIcon); Close = Tool((Geometry)Root.FindResource("IconClose")); Copy.Click += delegate { CopyPressed(); }; Pin.Click += delegate { PinPressed(); }; Close.Click += delegate { ClosePressed(); };
            var row = new StackPanel { Orientation = Orientation.Horizontal }; foreach (Button b in new[] { Copy, Pin, Close }) row.Children.Add(b);
            Tools = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Padding = new Thickness(2), Child = row, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -20, 18, 0), Visibility = Visibility.Collapsed };
            Tools.SetResourceReference(Border.BackgroundProperty, "Card"); Tools.SetResourceReference(Border.BorderBrushProperty, "Stroke");
            Seat = new Grid { Width = SeatWidth, Height = SeatHeight, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(AnswerSheet.HillLeft + (AnswerSheet.HillWidth - SeatWidth) / 2, 10 - SeatHeight, 0, 0), IsHitTestVisible = false }; Seat.Children.Add(ball);
            Holder.Children.Add(sheet); Holder.Children.Add(Scroll); Holder.Children.Add(Seat); Holder.Children.Add(Tools); Root.Children.Add(Holder);
            Scroll.ScrollChanged += delegate { Fade(); }; Scroll.PreviewMouseWheel += delegate(object o, MouseWheelEventArgs e) { e.Handled = true; if (scrolls) Wheeled(-e.Delta * 0.6); };
            Texts(false); PinShown(false);
        }

        static Button Tool(Geometry icon) { var b = new Button { Content = icon, Width = 30, Height = 30, Focusable = false }; b.SetResourceReference(FrameworkElement.StyleProperty, "IconButton"); b.Width = b.Height = 30; return b; }

        public void Texts(bool copied)
        {
            Name(Copy, copied ? Settings.L("Kopyalandı", "Copied") : Settings.L("Kopyala", "Copy")); Copy.Content = copied ? Root.FindResource("IconCheck") : copyIcon;
            Name(Close, Settings.L("Kapat (Esc)", "Close (Esc)")); AutomationProperties.SetName(Root, Settings.L("Süzül'ün cevabı", "Süzül's answer"));
        }
        static void Name(Button b, string s) { b.ToolTip = s; AutomationProperties.SetName(b, s); }
        public void PinShown(bool on) { Pin.Tag = on ? "on" : null; Name(Pin, on ? Settings.L("Kendiliğinden kapansın", "Let it close by itself") : Settings.L("Ekranda kalsın", "Keep it on the screen")); }

        public void ThemeChanged() { Theme.Current.Apply(Root.Resources); Page.Again(); sheet.InvalidateVisual(); ball.InvalidateVisual(); }

        /// <summary>Puts a character in the place of the ball and its line: 100 x 46 units, the line about 7 above the lower edge. null: the ball.</summary>
        public void Take(FrameworkElement who)
        {
            if (companion == who) return; Seat.Children.Clear(); companion = who; if (who == null) { Seat.Children.Add(ball); return; }
            var old = who.Parent as Panel; if (old != null) old.Children.Remove(who);
            Seat.Children.Add(who);
        }

        /// <summary>Lays the text out and returns the size the finished card has, in units.</summary>
        public Size Set(string text, UiMonitor m, double limit = double.MaxValue)
        {
            Page.Scale = m.Scale; Page.Set(text); highest = AnswerPlace.Highest(m); double most = Math.Min(limit, AnswerPlace.Widest(m)), w = Math.Min(most, AnswerPlace.WidthFor(Page.Characters)), inner = w - 2 * SideX - 2; Page.Lay(inner);
            // Many lines in a narrow card are tiring; a wider one is also less high.
            if (w < most && Page.TextHeight > (w < 480 ? 5 : 9) * 24) { w = Math.Min(most, w + 100); Page.Lay(w - 2 * SideX - 2); }
            double wide = Math.Max(Math.Min(most, AnswerPlace.Narrow), Math.Min(w, Page.Widest + 2 * SideX + 3)); Page.Lay(wide - 2 * SideX - 2);
            Scroll.ScrollToTop();
            double full = Page.TextHeight + Above + Below + 2; scrolls = full > highest + 0.5; Scroll.VerticalScrollBarVisibility = scrolls ? ScrollBarVisibility.Visible : ScrollBarVisibility.Hidden;
            Scroll.Margin = scrolls ? new Thickness(1, Inset, 5, Inset) : new Thickness(1); Page.Margin = new Thickness(SideX, Edge, scrolls ? SideX - ScrollBarRoom - 4 : SideX, scrolls ? 6 : Below);
            return new Size(wide, Math.Ceiling(Math.Min(highest, full)));
        }
        const double ScrollBarRoom = 12; double Edge { get { return scrolls ? Above - Inset : Above; } }
        public bool Scrolls { get { return scrolls; } }

        /// <summary>How high the card is while so many characters stand there.</summary>
        public double HeightAt(double characters) { return Math.Ceiling(Math.Min(highest, Page.HeightAt(characters) + Above + Below + 2)); }

        /// <summary>The state of the card at one moment, in units of its window.</summary>
        public void Pose(Rect card, double alpha, double rise, double characters, double seconds, double talk)
        {
            Holder.Margin = new Thickness(card.X, card.Y, 0, 0); if (Math.Abs(Holder.Width - card.Width) > 0.01) Holder.Width = card.Width; if (Math.Abs(Holder.Height - card.Height) > 0.01) Holder.Height = card.Height;
            Root.Opacity = alpha; ((TranslateTransform)Holder.RenderTransform).Y = rise; Page.Write(characters); if (companion == null) ball.Move(seconds, talk); Fade();
        }

        // Text that goes on below or above fades out at that edge.
        void Fade()
        {
            if (!scrolls || Theme.Current.Kind == ThemeKind.HighContrast) { if (Page.OpacityMask != null) Page.OpacityMask = null; return; }
            double view = Scroll.ViewportHeight, all = Page.TextHeight; if (view < 40 || all <= 0) return; double at = Scroll.VerticalOffset - Edge, end = at + view, soft = 30;
            // The mask lies on the text, not on the view, so it moves with it.
            double a = at <= 0 ? 0 : at / all, b = end >= all ? 1 : end / all, s = soft / all; fade.GradientStops[0].Offset = a; fade.GradientStops[1].Offset = at <= 0 ? 0 : a + s * Math.Min(1, at / soft); fade.GradientStops[2].Offset = end >= all ? 1 : b - s; fade.GradientStops[3].Offset = b;
            fade.GradientStops[0].Color = at <= 0 ? Colors.Black : Colors.Transparent; fade.GradientStops[3].Color = end >= all ? Colors.Black : Colors.Transparent; if (Page.OpacityMask == null) Page.OpacityMask = fade;
        }

        public void ShowTools(double alpha) { Tools.Opacity = alpha; Visibility v = alpha > 0.01 ? Visibility.Visible : Visibility.Collapsed; if (Tools.Visibility != v) Tools.Visibility = v; }
    }

    /// <summary>The window of the card. Create it on the interface thread; Answer, MakeWay, Status and ScreenRect may be used from any.</summary>
    public sealed class AnswerCard : IDisposable
    {
        readonly Dispatcher ui; readonly AnswerView view = new AnswerView(); readonly AnswerClock clock = new AnswerClock(); readonly EscWatch esc; readonly DispatcherTimer beat, copied; readonly object gate = new object();
        static readonly Stopwatch time = Stopwatch.StartNew();
        Window window; IntPtr handle; UiMonitor monitor; Rect goal, frame, shown = Rect.Empty, spot = Rect.Empty;      // goal: the finished card; frame: the window; both in screen pixels
        double x, y, w, h, alpha, rise, talk, tools, born, begun, last, scroll = -1;       // scroll: where the wheel wants to be, -1: nowhere
         bool open, leaving, moving, disposed, running, writing, escOn; volatile bool aside; int characters; long asideUntil; string text = "";
        static IntPtr hidden;

        /// <summary>What stands on the hill at the upper left edge and talks, with its own line: 100 x 46 units. Asked anew for every answer; null, or a result of null: the marigold ball.</summary>
        public Func<FrameworkElement> Companion;
        /// <summary>True when writing starts, false when the answer stands there. On the interface thread.</summary>
        public Action<bool> Talking = delegate { };
        /// <summary>True while the user shows a job: then every click belongs to the program behind the card, or a step of the job would be lost.</summary>
        public Func<bool> Through = delegate { return false; };
        void Catch() { bool t = Through(); UiNative.ChangeExStyle(handle, t ? UiNative.WS_EX_TRANSPARENT : 0, t ? 0 : UiNative.WS_EX_TRANSPARENT); }
        /// <summary>Where the bar is and which window is worked on.</summary>
        public Func<Rect> Bar = delegate { return Rect.Empty; }; public Func<IntPtr> Working = delegate { return IntPtr.Zero; };
        /// <summary>The map of the screen, what is known about the window, and where the user put the card. Without them it still finds a place.</summary>
        public Func<UiMonitor, IntPtr, int, ScreenMap> Map = delegate { return null; }; public Func<IntPtr, PlaceInput> Known = delegate { return new PlaceInput(); }; public ChosenPlaces Places; PlaceScene scene; Rect? stood;

        /// <summary>The place that covers the least right now. The text is laid out anew when only a narrower card fits.</summary>
        Rect Find(UiMonitor m, ref Size size, Rect about, int wait)
        {
            IntPtr w = Working(); if (w == IntPtr.Zero) w = Front(); PlaceInput i = Known(w); i.Monitor = m; i.Window = w; i.Bar = Bar(); i.About = about; i.Places = Places; i.Map = Map(m, w, wait); scene = PlaceScene.Read(i);
            double widest = AnswerPlacer.Widest(scene, size, stood); if (widest < size.Width - 1) size = view.Set(text, m, widest); Rect r = AnswerPlacer.Best(scene, size, stood); stood = r; return r;
        }
        internal Func<IntPtr> Front = UiNative.GetForegroundWindow; internal Action<string> ToClipboard = delegate(string s) { Clipboard.SetDataObject(s, true); }; internal Action<long> Drawn;

        public AnswerCard()
        {
            ui = Dispatcher.CurrentDispatcher; view.Root.Opacity = 0; esc = new EscWatch(delegate { Post(delegate { if (Speaker.Speaking) Speaker.Silence(); Leave(); }); });
            beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(200) }; beat.Tick += delegate { Beat(); };
            copied = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) }; copied.Tick += delegate { copied.Stop(); view.Texts(false); };
            view.ClosePressed += Leave; view.CopyPressed += delegate { ToClipboard(view.Page.Plain); view.Texts(true); copied.Stop(); copied.Start(); }; view.PinPressed += delegate { clock.Pin(!clock.Pinned, Now); view.PinShown(clock.Pinned); Wake(); };
            view.Holder.MouseEnter += delegate { clock.Mouse(true, Now); Wake(); }; view.Holder.MouseLeave += delegate { clock.Mouse(false, Now); Wake(); };
            view.Wheeled += delegate(double d) { scroll = Math.Max(0, Math.Min(view.Scroll.ScrollableHeight, (scroll < 0 ? view.Scroll.VerticalOffset : scroll) + d)); if (Theme.Motion) Wake(); else { view.Scroll.ScrollToVerticalOffset(scroll); scroll = -1; } };
            view.Holder.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { if (!open || leaving) return; UiNative.POINT p; UiNative.GetCursorPos(out p); held = new Point(p.X, p.Y); heldAt = goal; dragging = false; e.Handled = view.Holder.CaptureMouse(); };
            view.Holder.MouseMove += delegate { if (view.Holder.IsMouseCaptured) { UiNative.POINT p; UiNative.GetCursorPos(out p); Drag(new Vector(p.X - held.X, p.Y - held.Y)); } };
            view.Holder.MouseLeftButtonUp += delegate { view.Holder.ReleaseMouseCapture(); }; view.Holder.LostMouseCapture += delegate { Drop(); };
            Theme.Changed += OnTheme;
        }

        // The user can take the card anywhere and put it somewhere else; in this program it then comes there.
        Point held; Rect heldAt = Rect.Empty; bool dragging;
        internal void Drag(Vector by)
        {
            if (!open || leaving || monitor == null) return; if (!dragging && by.Length < 5 * monitor.Scale) return; if (!dragging) { dragging = true; if (heldAt.IsEmpty) heldAt = goal; }
            goal = LabelPlacer.Into(new Rect(Math.Round(heldAt.X + by.X), Math.Round(heldAt.Y + by.Y), goal.Width, goal.Height), monitor.Work); x = goal.X; y = goal.Y; stood = goal; frame = AnswerPlace.Window(monitor, goal); lock (gate) shown = goal; Put(); Draw(0); Wake();
        }
        internal void Drop()
        {
            if (!dragging) return; dragging = false; heldAt = Rect.Empty; if (Places == null || !open) return; IntPtr w = Working(); if (w == IntPtr.Zero) w = Front(); if (w != IntPtr.Zero) Places.Set(Native.ProcessName(w), monitor, goal);
        }

        static long Now { get { return time.ElapsedMilliseconds; } }
        internal AnswerView View { get { return view; } }
        internal AnswerClock Clock { get { return clock; } }
        internal bool Moving { get { return moving; } }
        internal IntPtr Handle { get { return handle; } }
        /// <summary>The finished card in screen pixels, empty while there is none. Any thread.</summary>
        public Rect ScreenRect { get { lock (gate) return shown; } }
        /// <summary>A window that lies on the screen but is in no picture of it; what is behind it can be read as if it were not there.</summary>
        public static bool IsHidden(IntPtr h) { return h != IntPtr.Zero && h == hidden; }

        void Post(Action a) { if (!disposed && !ui.HasShutdownStarted) ui.BeginInvoke(DispatcherPriority.Normal, a); }

        /// <summary>Shows a text in front of everything. about: what it is about, in screen pixels; the card keeps clear of it.</summary>
        public void Answer(string words, Rect? about) { if (!string.IsNullOrWhiteSpace(words)) Post(delegate { Open(words, about ?? Rect.Empty); }); }
        /// <summary>The same for a reminder. Nobody was waiting for it, so it stays at least a minute.</summary>
        public void Announce(string words) { if (!string.IsNullOrWhiteSpace(words)) Post(delegate { least = AnswerText.NoticeMs; try { Open(words, Rect.Empty); } finally { least = 0; } }); }
        int least;
        public void Close() { Post(Leave); }

        /// <summary>Esc closes the card only while nothing runs; else it stops what runs.</summary>
        public void Status(StatusKind kind)
        {
            bool busy = BarModel.IsRunning(kind) || !Settings.Current.HandsFree && (kind == StatusKind.Listening || kind == StatusKind.Hearing);
            Post(delegate { running = busy; UpdateEsc(); if (open) Follow(); });
        }

        /// <summary>Makes the window before it is needed, so that the first answer is as fast as the others.</summary>
        public void Prepare()
        {
            if (window != null || disposed) return;
            window = new Window { Title = Settings.L("Süzül'ün cevabı", "Süzül's answer"), WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Focusable = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.Manual, Width = 300, Height = 200, Content = view.Root };
            handle = new WindowInteropHelper(window).EnsureHandle(); UiNative.ChangeExStyle(handle, UiNative.WS_EX_TOOLWINDOW | UiNative.WS_EX_NOACTIVATE, UiNative.WS_EX_APPWINDOW); HwndSource.FromHwnd(handle).AddHook(Hook);
            if (Environment.GetEnvironmentVariable("SUZUL_SHOW_IN_CAPTURE") != "1" && UiNative.SetWindowDisplayAffinity(handle, UiNative.WDA_EXCLUDEFROMCAPTURE)) hidden = handle;
            view.Set("…", new UiMonitor { Bounds = new Rect(0, 0, 1920, 1080), Work = new Rect(0, 0, 1920, 1040) }); view.Page.Write(0);     // reads the fonts
        }

        IntPtr Hook(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            const int WM_DPICHANGED = 0x2E0;
            if (message == UiNative.WM_MOUSEACTIVATE) { handled = true; return new IntPtr(UiNative.MA_NOACTIVATE); }
            if (message == UiNative.WM_DISPLAYCHANGE || message == WM_DPICHANGED && open && !placing) Post(delegate { if (open) Resettle(); });
            return IntPtr.Zero;
        }
        bool placing, passes;

        /// <summary>The screen of the window that is worked on.</summary>
        UiMonitor Screen(Rect about)
        {
            List<UiMonitor> all = UiNative.Monitors(); if (all.Count == 0) return null; if (!about.IsEmpty) return UiMonitor.At(all, Middle(about));
            uint own = (uint)Process.GetCurrentProcess().Id, p;
            foreach (IntPtr f in new[] { Front(), Working() }) { UiNative.RECT r; if (f == IntPtr.Zero || UiNative.GetWindowThreadProcessId(f, out p) == 0 || p == own || !UiNative.GetWindowRect(f, out r)) continue; Rect b = UiNative.ToRect(r); if (b.Width > 60 && b.Height > 40 && b.Right > -30000) return UiMonitor.At(all, Middle(b)); }
            Rect bar = Bar(); if (!bar.IsEmpty) return UiMonitor.At(all, Middle(bar)); return all.Find(delegate(UiMonitor m) { return m.Primary; }) ?? all[0];
        }
        static Point Middle(Rect r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }

        void Open(string words, Rect about)
        {
            if (disposed) return; Prepare(); UiMonitor m = Screen(about); if (m == null) return;                    // no screen right now: the bar has the words
            bool morph = open && alpha > 0.2 && monitor != null && monitor.Bounds == m.Bounds; Rect before = goal; text = words; spot = about; monitor = m;
            view.Take(Companion == null ? null : Companion()); Size size = view.Set(words, m); characters = view.Page.Characters; if (characters == 0) { if (!open) return; Leave(); return; }
            goal = Find(m, ref size, about, 40); Rect old = frame; frame = AnswerPlace.Window(m, goal);
            // One answer turns into the next where it stands; at another place it comes anew.
            if (morph && Math.Abs(old.Bottom - frame.Bottom) < 1 && Math.Abs(old.X - frame.X) < 1) alpha = Math.Max(alpha, 0.6); else { morph = false; x = goal.X; y = goal.Y; w = goal.Width; h = view.HeightAt(10) * m.Scale; alpha = 0; rise = 12; }
            if (!Theme.Motion) { x = goal.X; y = goal.Y; w = goal.Width; h = goal.Height; alpha = 1; rise = 0; }
            open = true; leaving = false; writing = true; scroll = -1; aside = false; born = morph ? born : time.Elapsed.TotalSeconds; begun = last = time.Elapsed.TotalSeconds; view.PinShown(false); view.Texts(false); copied.Stop(); clock.Start(Now + (Theme.Motion ? AnswerText.WriteMs(characters) : 0), Math.Max(least, AnswerText.StayMs(characters + Han.Length(words) - words.Length)), Settings.Current.AnswerStays);
            clock.Mouse(view.Holder.IsMouseOver && morph, Now); lock (gate) shown = goal; passes = Through(); Talking(true); Draw(0); Put(); if (!window.IsVisible) { window.Show(); Put(); } Catch();
            Tell(); UpdateEsc(); Wake(); beat.Start();
        }

        void Put()
        {
            placing = true; try { UiNative.SetWindowPos(handle, UiNative.TopMost, (int)frame.X, (int)frame.Y, (int)frame.Width, (int)frame.Height, UiNative.SWP_NOACTIVATE | UiNative.SWP_NOOWNERZORDER); } finally { placing = false; }
        }

        /// <summary>Screens or scale changed: laid out again at once, the words that stand there stay.</summary>
        void Resettle()
        {
            UiMonitor m = Screen(spot); if (m == null) return; double seconds = begun; monitor = m; Size size = view.Set(text, m); goal = Find(m, ref size, spot, 0); frame = AnswerPlace.Window(m, goal); x = goal.X; y = goal.Y; w = goal.Width; h = goal.Height; begun = seconds;
            lock (gate) shown = goal; Put(); Draw(0); Wake();
        }

        /// <summary>The bar opened, grew or was moved: the card makes room for it.</summary>
        void Follow()
        {
            if (monitor == null || leaving) return; Rect bar = Bar(); if (bar.IsEmpty) return; Rect near = goal; near.Inflate(0, 4 * monitor.Scale); if (!LabelPlacer.Cuts(near, bar)) return;
            scene.Bar = bar; goal = AnswerPlacer.Best(scene, new Size(goal.Width / monitor.Scale, goal.Height / monitor.Scale), goal); stood = goal; lock (gate) shown = goal; Rect f = AnswerPlace.Window(monitor, goal); if (f != frame) { frame = f; Put(); } Wake();
        }

        void Wake() { if (moving || !open) return; if (!Theme.Motion) { Draw(1); return; } moving = true; last = time.Elapsed.TotalSeconds; CompositionTarget.Rendering += Frame; }
        void Halt() { if (!moving) return; moving = false; CompositionTarget.Rendering -= Frame; }
        void Frame(object sender, EventArgs e) { double now = time.Elapsed.TotalSeconds; if (now - last < 0.0125) return; double dt = Math.Min(0.05, now - last); last = now; Draw(dt); }

        static bool Near(ref double v, double to, double dt, double tau, double enough) { v += (to - v) * (1 - Math.Exp(-dt / tau)); if (Math.Abs(to - v) < enough) { v = to; return true; } return false; }

        /// <summary>One picture. Every value runs softly to its goal, so a new answer, a moved bar or a leaving card can interrupt anything.</summary>
        void Draw(double dt)
        {
            if (!open) return; bool motion = Theme.Motion, still = true; double now = time.Elapsed.TotalSeconds, k = monitor.Scale, ms = (now - begun) * 1000, chars = motion ? AnswerText.Written(ms, characters) : characters; bool done = !motion || ms >= AnswerText.WriteMs(characters); if (!motion) dt = 10;
            if (done && writing) { writing = false; Talking(false); } if (!done) still = false;
            double wantH = done ? goal.Height : view.HeightAt(chars + characters * 0.06 + 12) * k, wantA = leaving ? 0 : aside ? 0.16 : 1;
            still &= Near(ref x, goal.X, dt, 0.06, 0.3) & Near(ref y, goal.Y, dt, 0.06, 0.3) & Near(ref w, goal.Width, dt, 0.06, 0.3) & Near(ref h, Math.Min(wantH, goal.Height), dt, 0.045, 0.3) & Near(ref alpha, wantA, dt, leaving ? 0.05 : 0.045, 0.01) & Near(ref rise, leaving ? 8 : 0, dt, leaving ? 0.07 : 0.06, 0.05) & Near(ref talk, writing && motion ? 1 : 0, dt, writing ? 0.03 : 0.12, 0.01) & Near(ref tools, (clock.Hover || clock.Pinned) && !leaving ? 1 : 0, dt, 0.05, 0.02);
            if (scroll >= 0) { double at = view.Scroll.VerticalOffset; bool there = Near(ref at, scroll, dt, 0.055, 0.5); view.Scroll.ScrollToVerticalOffset(at); if (there) scroll = -1; else still = false; }
            view.Pose(new Rect((x - frame.X) / k, (y - frame.Y) / k, w / k, h / k), alpha, rise, chars, now - born, talk); view.ShowTools(tools);
            if (Drawn != null) Drawn(Now);
            if (leaving && alpha <= 0) { Halt(); Gone(); return; }
            if (still) Halt();
        }

        void Beat()
        {
            if (!open) { beat.Stop(); return; } if (aside && Now > asideUntil) { aside = false; Catch(); Wake(); }
            if (!aside && !leaving && Through() != passes) { passes = !passes; Catch(); }
            if (!dragging) Follow(); UpdateEsc(); if (!leaving && clock.Over(Now)) Leave();
        }

        void Leave()
        {
            if (!open || leaving) return; leaving = true; lock (gate) shown = Rect.Empty; if (writing) { writing = false; Talking(false); } UiNative.ChangeExStyle(handle, UiNative.WS_EX_TRANSPARENT, 0); UpdateEsc(); Wake();
        }
        // The empty picture is on the screen before the window goes; else the old one would flash the next time.
        void Gone() { open = leaving = false; beat.Stop(); lock (gate) shown = Rect.Empty; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; t.Tick += delegate { t.Stop(); if (!open && !disposed) { window.Hide(); view.Take(null); } }; t.Start(); }

        /// <summary>Something under the card is about to be clicked: it lets the mouse through at once and fades until that is over. Returns when the way is free.
        /// null: everything under it is wanted, so the card goes.</summary>
        public void MakeWay(Point? at)
        {
            lock (gate) if (shown.IsEmpty || at.HasValue && !shown.Contains(at.Value)) return; if (!at.HasValue) { UiNative.ChangeExStyle(handle, UiNative.WS_EX_TRANSPARENT, 0); Close(); return; }
            asideUntil = Now + 900; aside = true; IntPtr mine = handle; UiNative.ChangeExStyle(mine, UiNative.WS_EX_TRANSPARENT, 0); Post(Wake);
        }

        // Esc belongs to every other program; it is taken only while there is a card to close and nothing that Esc would stop first.
        void UpdateEsc() { bool want = open && !leaving && !running && !disposed; if (want == escOn) return; escOn = want; esc.On = want; }

        void Tell()
        {
            ScreenReader.Told = AnswerText.Echo(text);
            if (ScreenReader.Heard != null) ScreenReader.Heard(view.Page.Plain); if (!AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged)) return;
            AutomationPeer p = UIElementAutomationPeer.CreatePeerForElement(view.Page); if (p != null) { AutomationProperties.SetLiveSetting(view.Page, AutomationLiveSetting.Polite); p.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged); }
        }

        void OnTheme() { Post(delegate { view.ThemeChanged(); if (open) { Resettle(); } }); }

        public void Dispose()
        {
            if (!ui.CheckAccess()) { if (!ui.HasShutdownStarted) ui.Invoke(new Action(Dispose)); return; }
            if (disposed) return; Halt(); disposed = true; open = false; beat.Stop(); copied.Stop(); Theme.Changed -= OnTheme; lock (gate) shown = Rect.Empty; if (hidden == handle) hidden = IntPtr.Zero; if (window != null) window.Close(); esc.Dispose();
        }
    }
}
