// The picture of the bar: shows a BarModel and reports what the user does. It knows nothing about windows, voice or Claude.
using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Suzul
{
    /// <summary>A soft shadow from a few transparent plates; far cheaper than a blur effect that is computed again for every frame.</summary>
    sealed class SoftShadow : FrameworkElement
    {
        public double Radius = 18;
        const int Plates = 12; const double Step = 1.5;
        static readonly Brush[] brushes = MakeBrushes();
        static Brush[] MakeBrushes()
        {
            // The outer plates are the faintest, so the sum falls off softly.
            var b = new Brush[Plates]; for (int i = 0; i < Plates; i++) { b[i] = new SolidColorBrush(Color.FromArgb((byte)Math.Round(1 + 4.6 * (Plates - i) / Plates), 4, 16, 16)); b[i].Freeze(); }
            return b;
        }
        public SoftShadow() { IsHitTestVisible = false; }
        protected override void OnRender(DrawingContext dc)
        {
            if (Theme.Current.Kind == ThemeKind.HighContrast) return;
            for (int i = Plates - 1; i >= 0; i--)
            {
                double g = i * Step; dc.DrawRoundedRectangle(brushes[i], null, new Rect(-g, 4 - g, ActualWidth + 2 * g, ActualHeight + 2 * g), Radius + g, Radius + g);
            }
        }
    }

    public sealed class BarView
    {
        public readonly Grid Root;
        public readonly BarModel Model = new BarModel();
        public readonly GlideLine Line = new GlideLine();
        public event Action<string> Submitted = delegate { };
        public event Action<string> DraftReady = delegate { };
        public event Action<bool> Answered = delegate { };
        public event Action MicPressed = delegate { };
        public event Action StopPressed = delegate { };
        public event Action WatchedPressed = delegate { };       // the job was shown, Süzül can stop watching
        public event Action EscPressed = delegate { };
        public event Action Edited = delegate { };
        public event Action ConnectPressed = delegate { };
        public event Action UsagePressed = delegate { };         // the page of ChatGPT about the use of the plan
        public event Action<string> SettingsPressed = delegate { };      // name of the page

        internal readonly Grid Holder, Content, Strip, Main, InputHost, LineHost, ShadowHost;
        internal readonly Border Card; internal readonly RecorderMark Mark;
        internal readonly TextBox Input;
        internal readonly Button Yes, No, Mic, Stop, Gear, Brain, StripButton, WordsButton;
        readonly StackPanel askPanel, wordsHost;
        internal readonly TextBlock Words, StripText;
        readonly TextBlock hint, keyHint, askText, askNote, askTime; readonly ScrollViewer askScroll;
        readonly Path restMic;
        readonly CommandHistory history = new CommandHistory();
        readonly DispatcherTimer draftTimer;
        readonly SoftShadow shadow = new SoftShadow();
        BarForm form = BarForm.Open;
        double width, height, shift;
        bool stripIsStatus; string spoken = ""; Question spokenQuestion;

        public BarView()
        {
            Root = (Grid)UiFiles.Load("Bar.xaml");
            Root.Resources.MergedDictionaries.Add((ResourceDictionary)UiFiles.Load("Styles.xaml"));
            Theme.Current.Apply(Root.Resources);
            Holder = Get<Grid>("Holder"); wordsHost = Get<StackPanel>("WordsHost"); Content = Get<Grid>("Content"); Strip = Get<Grid>("Strip"); Main = Get<Grid>("Main"); InputHost = Get<Grid>("InputHost"); LineHost = Get<Grid>("LineHost"); ShadowHost = Get<Grid>("ShadowHost");
            Card = Get<Border>("Card"); Input = Get<TextBox>("Input"); askPanel = Get<StackPanel>("AskPanel"); restMic = Get<Path>("RestMic");
            Yes = Get<Button>("Yes"); No = Get<Button>("No"); Mic = Get<Button>("Mic"); Stop = Get<Button>("Stop"); Gear = Get<Button>("Gear"); Brain = Get<Button>("Brain"); StripButton = Get<Button>("StripButton"); WordsButton = Get<Button>("WordsButton");
            Words = Get<TextBlock>("Words"); hint = Get<TextBlock>("Hint"); keyHint = Get<TextBlock>("KeyHint"); StripText = Get<TextBlock>("StripText"); askText = Get<TextBlock>("AskText"); askScroll = Get<ScrollViewer>("AskScroll"); askNote = Get<TextBlock>("AskNote"); askTime = Get<TextBlock>("AskTime");
            LineHost.Children.Add(Line); ShadowHost.Children.Add(shadow); Mark = new RecorderMark(delegate { WatchedPressed(); }); Grid.SetRow(Mark, 1); Content.Children.Add(Mark);
            Mic.Content = Root.TryFindResource("IconMic"); Stop.Content = Root.TryFindResource("IconStop"); Gear.Content = Root.TryFindResource("IconSettings");
            foreach (TextBlock t in new[] { Words, StripText, hint }) AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); AutomationProperties.SetLiveSetting(askText, AutomationLiveSetting.Assertive);

            draftTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            draftTimer.Tick += delegate { draftTimer.Stop(); string t = Input.Text.Trim(); if (t.Length >= 3) DraftReady(t); };
            Input.TextChanged += delegate { Model.HasDraft = Input.Text.Length > 0; draftTimer.Stop(); if (Model.HasDraft) draftTimer.Start(); Edited(); FollowCaret(); };
            Input.SelectionChanged += delegate { FollowCaret(); };
            Input.PreviewKeyDown += InputKey;
            Root.PreviewKeyDown += RootKey;
            Mic.Click += delegate { MicPressed(); };
            Stop.Click += delegate { StopPressed(); };
            Gear.Click += delegate { SettingsPressed("general"); };
            Brain.Click += delegate { SettingsPressed("claude"); };
            foreach (Button b in new[] { StripButton, WordsButton }) b.Click += delegate { if (Model.ManagesUsage) UsagePressed(); else ConnectPressed(); };
            Yes.Click += delegate { Answered(true); };
            No.Click += delegate { Answered(false); };
            Card.SizeChanged += delegate { shadow.InvalidateVisual(); };
            Texts(); Keyboard(false);
        }

        T Get<T>(string name) where T : class { return UiFiles.Find<T>(Root, name); }

        void InputKey(object sender, KeyEventArgs e)
        {
            string t = null;
            if (e.Key == Key.Enter)
            {
                e.Handled = true; string say = Input.Text.Trim(); if (say.Length == 0 || e.IsRepeat) return;
                draftTimer.Stop(); history.Add(say); Input.Clear(); draftTimer.Stop(); Submitted(say); return;
            }
            if (e.Key == Key.Up) t = history.Up(Input.Text); else if (e.Key == Key.Down) t = history.Down(); else return;
            e.Handled = true; if (t != null) { Input.Text = t; Input.CaretIndex = t.Length; }
        }

        void RootKey(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { e.Handled = true; EscPressed(); return; }
            if (Model.Asked == null) return;
            // Up and down move through a long question, such as the steps of a job that somebody else has made.
            if (e.Key == Key.Down || e.Key == Key.Up || e.Key == Key.PageDown || e.Key == Key.PageUp) { e.Handled = true; if (e.Key == Key.Down) askScroll.LineDown(); else if (e.Key == Key.Up) askScroll.LineUp(); else if (e.Key == Key.PageDown) askScroll.PageDown(); else askScroll.PageUp(); return; }
            // Left and right move between the two answers, as in every Windows dialog.
            if (e.Key == Key.Left || e.Key == Key.Right) { e.Handled = true; if (No.IsKeyboardFocused) Yes.Focus(); else No.Focus(); }
            if ((e.Key == Key.Enter || e.Key == Key.Space) && e.IsRepeat) e.Handled = true;     // a key still held from typing is not an answer
        }

        /// <summary>Only an active window may give its buttons the keyboard; otherwise a click would pull the focus away from the user's program.</summary>
        public void Keyboard(bool active) { Input.Focusable = active; foreach (Button b in new[] { Yes, No, Mic, Stop, Gear, Brain, StripButton, WordsButton }) b.Focusable = active; }

        public void FocusBest()
        {
            if (Model.Asked != null) No.Focus();
            else { Input.Focus(); FollowCaret(); }
        }

        public void Texts()
        {
            Name(Mic, (Model.MicOn ? Settings.L("Dinlemeyi durdur", "Stop listening") : Settings.L("Konuş", "Speak")) + " (" + ListenKey.Text + ")");
            Name(Stop, Settings.L("Durdur (Esc)", "Stop (Esc)")); Name(Gear, Settings.L("Ayarlar", "Settings"));
            bool direct = BrainNames.IsDirect(BrainChoice.Service); Name(Brain, Model.Brain ? Settings.L(BrainNames.Now + " bağlı", BrainNames.Now + " is connected") : BrainNames.Away + (direct ? Settings.L(". Ayarlar için tıkla.", ". Click for the settings.") : Settings.L(". Bağlamak için tıkla.", ". Click to connect.")));
            StripButton.Content = WordsButton.Content = Model.ManagesUsage ? ChatGptSignIn.ManageUsage : direct ? Settings.L("Ayarlar", "Settings") : Settings.L("Bağla", "Connect"); keyHint.Text = Settings.L("Ctrl + Alt + Boşluk", "Ctrl + Alt + Space");
            Yes.Content = Settings.L("Evet, yap", "Yes, do it"); No.Content = Settings.L("Hayır", "No");
            askNote.Text = Settings.L("Evet dersen yapılır ve geri alınamayabilir.", "If you say yes, it happens now, and it may not be possible to undo it.");
            AutomationProperties.SetName(Input, Settings.L("Komut", "Command")); AutomationProperties.SetName(Root, "Süzül");
        }
        static void Name(Button b, string text) { b.ToolTip = text; AutomationProperties.SetName(b, text); }

        public void ThemeChanged() { Theme.Current.Apply(Root.Resources); Line.ThemeChanged(); shadow.InvalidateVisual(); }

        /// <summary>Card size it is moving to, in window units.</summary>
        public Size Target { get { return new Size(width, height); } }

        static void Show(UIElement e, bool on) { Visibility v = on ? Visibility.Visible : Visibility.Collapsed; if (e.Visibility != v) e.Visibility = v; }
        static void Text(TextBlock t, string s) { s = s ?? ""; if (t.Text != s) t.Text = s; }

        /// <summary>A message, and small after it how long it took and who did it. Screen readers get the message alone.</summary>
        static void Text(TextBlock t, string s, string detail)
        {
            s = s ?? ""; string key = s + "\n" + detail; if (key.Equals(t.Tag)) return; t.Tag = key; AutomationProperties.SetName(t, s);
            t.ToolTip = s.Length > 400 ? new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap, MaxWidth = 620 } : null;            // the card has an end, the message may not
            t.Text = s; if (detail.Length == 0) return;
            var r = new System.Windows.Documents.Run("   " + detail.Replace(' ', '\u00A0')) { FontSize = 13 }; r.SetResourceReference(TextElement.ForegroundProperty, "Soft"); t.Inlines.Add(r);
        }

        public void Refresh(long now, Func<double, double> shiftFor, bool animate)
        {
            BarForm f = Model.Form(now); bool input = Model.ShowInput, open = f != BarForm.Rest, running = Model.Running, hears = Model.Kind == StatusKind.Hearing && Model.Partial.Length > 0;
            bool watch = f == BarForm.Watch; Mark.Show(f == BarForm.Ask ? null : Model.Watch); Show(askPanel, f == BarForm.Ask); Show(Main, f != BarForm.Ask && !watch); Show(InputHost, input); Show(wordsHost, !input);
            string strip = Model.StripText; Show(Strip, strip != null && !watch); bool way = Model.OffersConnection || Model.ManagesUsage; Show(StripButton, way); Show(WordsButton, way);
            Text(StripText, strip, Model.StripIsStatus ? Model.Detail : ""); if (stripIsStatus != Model.StripIsStatus) { stripIsStatus = Model.StripIsStatus; StripText.SetResourceReference(TextBlock.ForegroundProperty, stripIsStatus ? "Ink" : "Soft"); StripText.FontSize = stripIsStatus ? 15 : 13; StripText.LineHeight = stripIsStatus ? 22 : 19; }
            Text(hint, Model.HintText); hint.Visibility = Input.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
            Show(keyHint, !Model.Focused && !Model.HasDraft && Model.Kind == StatusKind.Idle && Model.Text.Length == 0);
            if (!input) Text(Words, Model.StatusText, Model.Detail); Words.FontSize = hears ? 18 : 16; Words.LineHeight = hears ? 26 : 23;
            if (Model.Asked != null) { if (askText.Text != Model.Asked.Text) askScroll.ScrollToTop(); Text(askText, Model.Asked.Text); Show(askNote, Model.Asked.Acts); AutomationProperties.SetHelpText(No, Model.Asked.Text); ShowTime(now); }
            Show(Stop, running); Mic.Tag = Model.MicOn ? "on" : null; Brain.Tag = Model.Brain ? "on" : null; Show(restMic, f == BarForm.Rest && Model.MicOn);
            Texts();

            // The line gets more air while it speaks for the user or for a result.
            // A character needs a little more than the plain ball, and nothing of it may touch the words.
            bool ball = Settings.Current.Character == "ball", result = BarModel.IsResult(Model.Kind), hearing = Model.Kind == StatusKind.Hearing && Model.Asked == null;
            double air = !open ? 30 : hearing ? 52 : ball ? (Model.Asked != null ? 30 : 36) : running || result || Model.Asked != null ? 42 : 36; LineHost.Height = air;
            Content.Margin = new Thickness(0, 0, 0, Model.Asked != null ? air + 4 : watch || Model.Kind == StatusKind.Done || running || result && !ball ? air : air - 6);
            double w = watch ? RecorderMark.BarWidth : open ? Model.Width : BarPlace.RestWidth, h = BarPlace.RestHeight;
            if (open)
            {
                Content.Width = w - 2; Content.Visibility = Visibility.Visible; Content.InvalidateMeasure();
                Content.Measure(new Size(w, double.PositiveInfinity)); h = Math.Ceiling(Content.DesiredSize.Height) + 2;
            }
            else Content.Visibility = Visibility.Hidden;
            LineHost.Margin = open ? new Thickness(20, 0, 20, 3) : new Thickness(Model.MicOn ? 34 : 18, 0, 18, 1);
            Line.Small = !open; Line.MayMove = Settings.Current.MoveWhileWaiting; Line.Hat = Season.Hat; Line.Choose(Settings.Current.Character); ShowAct(); Card.SetResourceReference(Border.BorderBrushProperty, Model.Focused ? "Soft" : "Stroke");
            bool first = width <= 0, turn = f != form; form = f; double s = shiftFor(w);
            Move(Card, FrameworkElement.WidthProperty, width, w, first || !animate); Move(Card, FrameworkElement.HeightProperty, height, h, first || !animate);
            var tt = (TranslateTransform)Holder.RenderTransform; Move(tt, TranslateTransform.XProperty, shift, s, first || !animate);
            width = w; height = h; shift = s;
            if (turn && open && animate && Theme.Motion) Content.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180)) { FillBehavior = FillBehavior.Stop });
            Announce(input); FollowCaret();
        }

        /// <summary>Only the picture on the line, for a step that begins.</summary>
        public void ShowAct() { Line.Show(Model.Mood, Model.Act); }

        public void ShowTime(long now)
        {
            if (Model.Asked == null) return;
            double left = Model.Asked.Left(now); Line.Left = left;
            Text(askTime, string.Format(Settings.L("Cevap gelmezse yapılmaz  ·  {0} sn", "Without an answer, nothing happens  ·  {0} s"), Math.Ceiling(left * Question.LimitMs / 1000)));
        }

        static void Move(IAnimatable o, DependencyProperty p, double from, double to, bool jump)
        {
            var d = (DependencyObject)o;
            if (jump || !Theme.Motion) { o.BeginAnimation(p, null); d.SetValue(p, to); return; }
            if (Math.Abs(from - to) < 0.5 && Math.Abs((double)d.GetValue(p) - to) < 0.5) return;
            if (Math.Abs(from - to) < 0.01) return;                              // already on its way there
            o.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }

        void Announce(bool input)
        {
            if (Model.Asked != null)
            {
                if (spokenQuestion == Model.Asked) return; spokenQuestion = Model.Asked;
                AutomationProperties.SetName(askText, Model.Asked.Text + " " + (Model.Focused ? "" : Settings.L("Cevaplamak için Ctrl+Alt+Boşluk, vazgeçmek için Esc.", "Press Ctrl+Alt+Space to answer, Esc for no."))); ScreenReader.Say(askText); return;
            }
            if (Model.Kind == StatusKind.Hearing || Model.Kind == StatusKind.Idle && Model.Text.Length == 0) return;
            string say = Model.StatusText, key = BarModel.IsResult(Model.Kind) ? say + "\n" + Model.News : say; if (key == spoken) return;
            spoken = key; ScreenReader.Say(!input ? Words : Model.StripIsStatus ? StripText : hint);
        }

        /// <summary>While the user writes, the glider stands under the text cursor.</summary>
        void FollowCaret()
        {
            if (!Model.Focused || !Model.ShowInput || !Input.IsLoaded || Model.Mood != LineMood.Rest) { Line.Caret = null; return; }
            Input.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(delegate
            {
                if (!Model.Focused || !Input.IsVisible) { Line.Caret = null; return; }
                Rect r = Input.GetRectFromCharacterIndex(Input.CaretIndex); if (r.IsEmpty) return;
                double x = Input.TranslatePoint(r.TopLeft, Content).X; SetCaret(x);
            }));
        }
        internal void SetCaret(double x) { Line.Caret = Math.Max(0.03, Math.Min(0.97, (x - 19) / Math.Max(1, width - 42))); }
    }
}
