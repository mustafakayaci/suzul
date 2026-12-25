// The picture of the bar on a Mac: shows a BarModel (src/UI/BarLogic.cs) and reports what the user does. The same bar as on Windows, built from the controls of Avalonia.
using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Threading;
using Avalonia.VisualTree;
using WSize = System.Windows.Size;

namespace Suzul
{
    public sealed class BarView
    {
        public const double Width = 720, Height = 360;
        public readonly Grid Root; public readonly BarModel Model = new BarModel(); public readonly GlideLine Line = new GlideLine();
        public event Action<string> Submitted = delegate { }, DraftReady = delegate { }, SettingsPressed = delegate { }; public event Action<bool> Answered = delegate { };
        public event Action MicPressed = delegate { }, StopPressed = delegate { }, EscPressed = delegate { }, Edited = delegate { }, ConnectPressed = delegate { }, UsagePressed = delegate { };

        internal readonly Panel Holder; internal readonly Border Card; internal readonly TextBox Input; internal readonly Button Yes, No, Mic, Stop, Gear, Brain, StripButton, WordsButton; internal readonly Grid InputHost;
        readonly Grid content, strip, main; readonly Panel lineHost; readonly StackPanel askPanel, wordsHost; internal readonly TextBlock Words, StripText; readonly TextBlock hint, keyHint, askText, askNote, askTime; readonly ScrollViewer askScroll; readonly Path restMic; readonly SoftShadow shadow = new SoftShadow(); readonly Ellipse dot;
        readonly CommandHistory history = new CommandHistory(); readonly DispatcherTimer draftTimer; BarForm form = BarForm.Open; double width, height, shift; bool stripIsStatus, moves; string shown = "", stripShown = "";

        public BarView()
        {
            StripText = Look.Note(""); StripText.MaxHeight = 154; StripText.TextTrimming = TextTrimming.CharacterEllipsis; StripText.VerticalAlignment = VerticalAlignment.Center; StripButton = Look.Make("link", "", null); StripButton.Margin = new Thickness(12, 0, 4, 0); StripButton.VerticalAlignment = VerticalAlignment.Center;
            strip = new Grid { Margin = new Thickness(20, 12, 16, 0), ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { StripText, StripButton } }; Grid.SetColumn(StripButton, 1);

            askText = Look.Text("", 17, 24, "Ink", true); askText.Margin = new Thickness(0, 0, 8, 0); askScroll = new ScrollViewer { MaxHeight = 156, Content = askText, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled, Focusable = false, Margin = new Thickness(0, 0, 4, 0) }; askNote = Look.Note(""); askNote.Margin = new Thickness(0, 4, 4, 0);
            Yes = Look.Make("plain", "", delegate { Answered(true); }); No = Look.Make("main", "", delegate { Answered(false); }); Yes.MinWidth = No.MinWidth = 104; No.Margin = new Thickness(8, 0, 0, 0); askTime = Look.Note(""); askTime.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(No, Dock.Right); DockPanel.SetDock(Yes, Dock.Right);
            askPanel = new StackPanel { Margin = new Thickness(20, 20, 20, 2), Children = { askScroll, askNote, new DockPanel { Margin = new Thickness(0, 16, 0, 0), Children = { No, Yes, askTime } } } }; Grid.SetRow(askPanel, 1);

            Words = Look.Text("", 16, 23, "Ink"); Words.MaxHeight = 207; Words.TextTrimming = TextTrimming.CharacterEllipsis; Words.Margin = new Thickness(20, 7, 12, 6); WordsButton = Look.Make("link", "", null); WordsButton.HorizontalAlignment = HorizontalAlignment.Left; WordsButton.Margin = new Thickness(18, 0, 12, 4); wordsHost = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Words, WordsButton } };
            hint = Look.Text("", 16, 23, "Soft", false, false); hint.TextTrimming = TextTrimming.CharacterEllipsis; hint.VerticalAlignment = VerticalAlignment.Center; hint.IsHitTestVisible = false; keyHint = Look.Text("", 12, 16, "Soft"); keyHint.HorizontalAlignment = HorizontalAlignment.Right; keyHint.VerticalAlignment = VerticalAlignment.Center; keyHint.IsHitTestVisible = false;
            Input = new TextBox { MaxLength = 2000, VerticalAlignment = VerticalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Center, Focusable = false }; Input.Classes.Add("bare"); InputHost = new Grid { Margin = new Thickness(20, 0, 12, 0), Height = 36, Children = { hint, Input, keyHint } };
            Mic = Look.Make("icon", Look.Mic, delegate { MicPressed(); }); Stop = Look.Make("icon", Look.Stop, delegate { StopPressed(); }); Stop.Paint(Button.ForegroundProperty, "Ink"); Gear = Look.Make("icon", Look.Gear, delegate { SettingsPressed("general"); }); Stop.Margin = Gear.Margin = new Thickness(4, 0, 0, 0);
            dot = new Ellipse { Width = 9, Height = 9, StrokeThickness = 1.6, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; Brain = new Button { Width = 28, Height = 36, Cursor = new Cursor(StandardCursorType.Hand), Template = new Avalonia.Controls.Templates.FuncControlTemplate<Button>((b, s) => new Border { Background = Brushes.Transparent, Child = dot }) }; Brain.Click += delegate { SettingsPressed("claude"); };
            Brain.PointerEntered += delegate { dot.Width = dot.Height = 12; }; Brain.PointerExited += delegate { dot.Width = dot.Height = 9; }; var tools = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Children = { Mic, Stop, Gear, Brain } }; Grid.SetColumn(tools, 1);
            main = new Grid { Margin = new Thickness(0, 7, 8, 0), ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { wordsHost, InputHost, tools } }; Grid.SetRow(main, 2);
            content = new Grid { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 26), RowDefinitions = new RowDefinitions("Auto,Auto,Auto"), Children = { strip, askPanel, main } };
            restMic = new Path { Data = Look.Mic, StrokeThickness = 1.8, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Width = 20, Height = 20, Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(11, 0, 0, 0), RenderTransform = new ScaleTransform(0.8, 0.8), IsHitTestVisible = false }; restMic.Paint(Shape.StrokeProperty, "Ink");
            lineHost = new Panel { VerticalAlignment = VerticalAlignment.Bottom, Height = 30, Margin = new Thickness(18, 0, 18, 2), Children = { Line }, IsHitTestVisible = false };
            Card = new Border { CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1), ClipToBounds = true, Child = new Panel { Children = { content, restMic, lineHost } } }; Card.Paint(Border.BackgroundProperty, "Card"); Card.Paint(Border.BorderBrushProperty, "Stroke");
            Holder = new Panel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 24), Children = { shadow, Card } }; Root = new Grid { Width = Width, Height = Height, Children = { Holder } }; AutomationProperties.SetName(Root, "Süzül");
            foreach (TextBlock t in new[] { Words, StripText, hint }) AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); AutomationProperties.SetLiveSetting(askText, AutomationLiveSetting.Assertive);

            draftTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) }; draftTimer.Tick += delegate { draftTimer.Stop(); string t = (Input.Text ?? "").Trim(); if (t.Length >= 3) DraftReady(t); };
            Input.TextChanged += delegate { Model.HasDraft = Written.Length > 0; draftTimer.Stop(); if (Model.HasDraft) draftTimer.Start(); Edited(); FollowCaret(); }; Input.PropertyChanged += delegate(object o, AvaloniaPropertyChangedEventArgs e) { if (e.Property == TextBox.CaretIndexProperty) FollowCaret(); };
            Input.AddHandler(InputElement.KeyDownEvent, InputKey, RoutingStrategies.Tunnel); Root.AddHandler(InputElement.KeyDownEvent, RootKey, RoutingStrategies.Tunnel); foreach (Button b in new[] { StripButton, WordsButton }) b.Click += delegate { if (Model.ManagesUsage) UsagePressed(); else ConnectPressed(); };
            Texts();
        }
        public string Written { get { return Input.Text ?? ""; } }

        void InputKey(object sender, KeyEventArgs e)
        {
            string t; if (e.Key == Key.Enter) { e.Handled = true; string say = Written.Trim(); if (say.Length == 0) return; draftTimer.Stop(); history.Add(say); Input.Text = ""; draftTimer.Stop(); Submitted(say); return; }
            if (e.Key == Key.Up) t = history.Up(Written); else if (e.Key == Key.Down) t = history.Down(); else return; e.Handled = true; if (t != null) { Input.Text = t; Input.CaretIndex = t.Length; }
        }
        void RootKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; EscPressed(); return; } if (Model.Asked == null) return;
            if (e.Key == Key.Down || e.Key == Key.Up || e.Key == Key.PageDown || e.Key == Key.PageUp) { e.Handled = true; if (e.Key == Key.Down) askScroll.LineDown(); else if (e.Key == Key.Up) askScroll.LineUp(); else if (e.Key == Key.PageDown) askScroll.PageDown(); else askScroll.PageUp(); return; }
            if (e.Key == Key.Left || e.Key == Key.Right) { e.Handled = true; if (No.IsFocused) Yes.Focus(NavigationMethod.Directional); else No.Focus(NavigationMethod.Directional); }
        }

        /// <summary>Only while the bar has the keyboard; otherwise a click would pull it away from the user's program.</summary>
        public void Keyboard(bool active) { Input.Focusable = active; foreach (Button b in new[] { Yes, No, Mic, Stop, Gear, Brain, StripButton, WordsButton }) b.Focusable = active; }
        public void FocusBest() { if (Model.Asked != null) No.Focus(NavigationMethod.Tab); else { Input.Focus(); FollowCaret(); } }

        public void Texts()
        {
            Look.Name(Mic, (Model.MicOn ? Settings.L("Dinlemeyi durdur", "Stop listening") : Settings.L("Konuş", "Speak")) + " (" + ListenKey.Text + ")"); Look.Name(Stop, Settings.L("Durdur (Esc)", "Stop (Esc)")); Look.Name(Gear, Settings.L("Ayarlar", "Settings"));
            bool direct = BrainNames.IsDirect(BrainChoice.Service); Look.Name(Brain, Model.Brain ? Settings.L(BrainNames.Now + " bağlı", BrainNames.Now + " is connected") : BrainNames.Away + (direct ? Settings.L(". Ayarlar için tıkla.", ". Click for the settings.") : Settings.L(". Bağlamak için tıkla.", ". Click to connect.")));
            StripButton.Content = WordsButton.Content = Model.ManagesUsage ? ChatGptSignIn.ManageUsage : direct ? Settings.L("Ayarlar", "Settings") : Settings.L("Bağla", "Connect"); keyHint.Text = OpenKey.Text;
            Yes.Content = Settings.L("Evet, yap", "Yes, do it"); No.Content = Settings.L("Hayır", "No"); askNote.Text = Settings.L("Evet dersen yapılır ve geri alınamayabilir.", "If you say yes, it happens now, and it may not be possible to undo it."); AutomationProperties.SetName(Input, Settings.L("Komut", "Command"));
        }
        public void ThemeChanged() { Line.ThemeChanged(); shadow.InvalidateVisual(); }
        /// <summary>Card size it is moving to.</summary>
        public WSize Target { get { return new WSize(width, height); } }

        static void Show(Control e, bool on) { if (e.IsVisible != on) e.IsVisible = on; }
        static void Say(TextBlock t, string s) { s = s ?? ""; if (t.Text != s) t.Text = s; }
        /// <summary>A message, and small after it how long it took and who did it. Screen readers get the message alone.</summary>
        static void Say(TextBlock t, ref string was, string s, string detail)
        {
            s = s ?? ""; string key = s + "\n" + detail; if (key == was) return; was = key; AutomationProperties.SetName(t, s); ToolTip.SetTip(t, s.Length > 400 ? s : null); t.Inlines = null; if (detail.Length == 0) { t.Text = s; return; } t.Text = null; t.Inlines = new InlineCollection { new Avalonia.Controls.Documents.Run(s), new Avalonia.Controls.Documents.Run("   " + detail.Replace(' ', '\u00A0')) { FontSize = 13 }.Paint(TextElement.ForegroundProperty, "Soft") };
        }

        public void Refresh(long now, Func<double, double> shiftFor, bool animate)
        {
            BarForm f = Model.Form(now); bool input = Model.ShowInput, open = f != BarForm.Rest, running = Model.Running, hears = Model.Kind == StatusKind.Hearing && Model.Partial.Length > 0; Show(askPanel, f == BarForm.Ask); Show(main, f != BarForm.Ask); Show(InputHost, input); Show(wordsHost, !input);
            string s = Model.StripText; Show(strip, s != null); bool way = Model.OffersConnection || Model.ManagesUsage; Show(StripButton, way); Show(WordsButton, way); Say(StripText, ref stripShown, s, Model.StripIsStatus ? Model.Detail : "");
            if (stripIsStatus != Model.StripIsStatus) { stripIsStatus = Model.StripIsStatus; StripText.Paint(TextBlock.ForegroundProperty, stripIsStatus ? "Ink" : "Soft"); StripText.FontSize = stripIsStatus ? 15 : 13; StripText.LineHeight = stripIsStatus ? 22 : 19; }
            Say(hint, Model.HintText); hint.Opacity = Written.Length == 0 ? 1 : 0; Show(keyHint, !Model.Focused && !Model.HasDraft && Model.Kind == StatusKind.Idle && Model.Text.Length == 0); if (!input) Say(Words, ref shown, Model.StatusText, Model.Detail); Words.FontSize = hears ? 18 : 16; Words.LineHeight = hears ? 26 : 23;
            if (Model.Asked != null) { if (askText.Text != Model.Asked.Text) askScroll.ScrollToHome(); Say(askText, Model.Asked.Text); Show(askNote, Model.Asked.Acts); AutomationProperties.SetHelpText(No, Model.Asked.Text); ShowTime(now); }
            Show(Stop, running); Look.Tag(Mic, "on", Model.MicOn); dot.Paint(Shape.StrokeProperty, Model.Brain ? "Air" : "Soft"); if (Model.Brain) dot.Paint(Shape.FillProperty, "Air"); else dot.Fill = Brushes.Transparent; Show(restMic, f == BarForm.Rest && Model.MicOn); Texts();

            // The line gets more air while it speaks for the user or for a result; a character needs a little more than the plain ball.
            bool ball = Settings.Current.Character == "ball", result = BarModel.IsResult(Model.Kind), hearing = Model.Kind == StatusKind.Hearing && Model.Asked == null; double air = !open ? 30 : hearing ? 52 : ball ? (Model.Asked != null ? 30 : 36) : running || result || Model.Asked != null ? 42 : 36; lineHost.Height = air;
            content.Margin = new Thickness(0, 0, 0, Model.Asked != null ? air + 4 : Model.Kind == StatusKind.Done || running || result && !ball ? air : air - 6); double w = open ? Model.Width : BarPlace.RestWidth, h = BarPlace.RestHeight;
            if (open) { content.Width = w - 2; content.IsVisible = true; content.InvalidateMeasure(); content.Measure(new Size(w, double.PositiveInfinity)); h = Math.Ceiling(content.DesiredSize.Height - content.Margin.Bottom) + content.Margin.Bottom + 2; } else content.IsVisible = false;
            lineHost.Margin = open ? new Thickness(20, 0, 20, 3) : new Thickness(Model.MicOn ? 34 : 18, 0, 18, 1); Line.Small = !open; Line.MayMove = Settings.Current.MoveWhileWaiting; Line.Hat = Season.Hat; Line.Choose(Settings.Current.Character); ShowAct(); Card.Paint(Border.BorderBrushProperty, Model.Focused ? "Soft" : "Stroke");
            bool first = width <= 0, turn = f != form; form = f; double x = shiftFor(w); Moves(!first && animate && Theme.Motion); Card.Width = w; Card.Height = h; Holder.RenderTransform = TransformOperations.Parse("translateX(" + x.ToString(System.Globalization.CultureInfo.InvariantCulture) + "px)"); width = w; height = h; shift = x;
            if (turn && open && animate && Theme.Motion) { content.Transitions = null; content.Opacity = 0; Dispatcher.UIThread.Post(delegate { content.Transitions = new Transitions { new DoubleTransition { Property = Visual.OpacityProperty, Duration = TimeSpan.FromMilliseconds(180) } }; content.Opacity = 1; }, DispatcherPriority.Loaded); } FollowCaret();
        }
        void Moves(bool on)
        {
            if (moves == on) return; moves = on; if (!on) { Card.Transitions = null; Holder.Transitions = null; return; } var soft = new CubicEaseOut(); TimeSpan t = TimeSpan.FromMilliseconds(260);
            Card.Transitions = new Transitions { new DoubleTransition { Property = Layoutable.WidthProperty, Duration = t, Easing = soft }, new DoubleTransition { Property = Layoutable.HeightProperty, Duration = t, Easing = soft } }; Holder.Transitions = new Transitions { new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = t, Easing = soft } };
        }
        public void ShowAct() { Line.Show(Model.Mood, Model.Act); }
        public void ShowTime(long now) { if (Model.Asked == null) return; double left = Model.Asked.Left(now); Line.Left = left; Say(askTime, string.Format(Settings.L("Cevap gelmezse yapılmaz  ·  {0} sn", "Without an answer, nothing happens  ·  {0} s"), Math.Ceiling(left * Question.LimitMs / 1000))); }

        /// <summary>While the user writes, the glider stands under the text cursor.</summary>
        void FollowCaret()
        {
            if (!Model.Focused || !Model.ShowInput || Model.Mood != LineMood.Rest) { Line.Caret = null; return; }
            Dispatcher.UIThread.Post(delegate
            {
                if (!Model.Focused || !Input.IsEffectivelyVisible) { Line.Caret = null; return; } TextPresenter p = null; foreach (Visual v in Input.GetVisualDescendants()) if (v is TextPresenter) p = (TextPresenter)v; if (p == null) return;
                Rect r = p.TextLayout.HitTestTextPosition(Math.Min(Input.CaretIndex, Written.Length)); Point? at = p.TranslatePoint(r.TopLeft, content); if (at.HasValue) Line.Caret = Math.Max(0.03, Math.Min(0.97, (at.Value.X - 19) / Math.Max(1, width - 42)));
            }, DispatcherPriority.Loaded);
        }
    }
}
