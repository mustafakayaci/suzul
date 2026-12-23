// The window of the setup. One window, one line of air, one button. The pages are few and built here; what they do is decided in Setup.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shell;

namespace Suzul
{
    public enum SetupPage { Welcome, Working, Ready, Trouble, Leave, Gone }

    /// <summary>What the window shows.</summary>
    public sealed class SetupModel
    {
        public SetupFound Found = new SetupFound(); public Version Version = new Version(1, 0, 0); public long Size; public string Folder = "", UsualFolder = "", Log, SettingsFolder = ""; public bool DesktopIcon, StartWithWindows, Options, Removing, DropSettings, Stopping, StillOpen; public SetupStep Step; public SetupException Fault; public int Left;
        public bool Newer { get { return Found.Installed && Found.Version > Version; } }
        public bool Same { get { return Found.Installed && Found.Version == Version; } }
    }

    public sealed class SetupView
    {
        public const double Width = 760, Height = 500; const double Side = 48;
        public readonly Grid Root; public readonly SetupScene Scene = new SetupScene(); public readonly SetupModel Model = new SetupModel(); public SetupPage Page { get; private set; }
        /// <summary>What the user pressed.</summary>
        public Action Main = delegate { }, Second = delegate { }, Browse = delegate { }, OpenLog = delegate { }, Minimize = delegate { }, Close = delegate { };
        public Action<string> Language = delegate { };

        readonly Grid host = new Grid(), bar = new Grid(); Grid page; TextBlock step, live; Button main, second, close, minimize; bool still, sliding;
        static string L(string tr, string en) { return Settings.L(tr, en); }

        public SetupView()
        {
            Root = new Grid { Width = Width, Height = Height, UseLayoutRounding = true, SnapsToDevicePixels = true }; Root.Resources.MergedDictionaries.Add((ResourceDictionary)UiFiles.Load("Styles.xaml")); Root.Resources.MergedDictionaries.Add((ResourceDictionary)UiFiles.Load("Setup.xaml")); Theme.Current.Apply(Root.Resources);
            Root.Children.Add(Scene); Root.Children.Add(host); Root.Children.Add(bar);
            // Windows 11 draws a fine edge around the window itself; Windows 10 and high contrast need ours.
            edge.SetResourceReference(Border.BorderBrushProperty, "Stroke"); Root.Children.Add(edge); Edge();
            bar.Height = 36; bar.Margin = new Thickness(0, 8, 8, 0); bar.VerticalAlignment = VerticalAlignment.Top; bar.HorizontalAlignment = HorizontalAlignment.Right; var row = new StackPanel { Orientation = Orientation.Horizontal }; bar.Children.Add(row);
            minimize = Icon("IconMinimize", delegate { Minimize(); }); close = Icon("IconClose", delegate { Close(); }); row.Children.Add(minimize); row.Children.Add(close); KeyboardNavigation.SetTabIndex(bar, 9); KeyboardNavigation.SetTabIndex(host, 1); KeyboardNavigation.SetTabNavigation(bar, KeyboardNavigationMode.Local); KeyboardNavigation.SetTabNavigation(host, KeyboardNavigationMode.Local);
            Root.MouseMove += delegate(object s, MouseEventArgs e) { Scene.Pointer = e.GetPosition(Scene); }; Root.MouseLeave += delegate { Scene.Pointer = null; Scene.Glad = 0; };
        }
        Button Icon(string name, Action press) { var b = new Button { Style = Look("IconButton"), Content = Root.Resources.MergedDictionaries.Select(d => d[name]).First(g => g != null) }; b.Click += delegate { press(); }; WindowChrome.SetIsHitTestVisibleInChrome(b, true); return b; }
        Style Look(string name) { return (Style)Root.FindResource(name); }

        public void ThemeChanged() { Theme.Current.Apply(Root.Resources); Edge(); Scene.ThemeChanged(); }
        readonly Border edge = new Border { BorderThickness = new Thickness(1), IsHitTestVisible = false };
        void Edge() { edge.Visibility = Theme.Current.Kind == ThemeKind.HighContrast || Environment.OSVersion.Version.Build < 22000 ? Visibility.Visible : Visibility.Collapsed; }
        public string Title { get { return Model.Removing ? L("Süzül'ü kaldır", "Remove Süzül") : L("Süzül kurulumu", "Süzül setup"); } }
        /// <summary>What the screen reader is told when the page changes.</summary>
        public string Spoken { get { return live == null ? "" : live.Text; } }

        // ---- pages -----------------------------------------------------------------------------------------------------------

        /// <summary>Another page: the line glides to its new height, the texts change softly.</summary>
        public void Show(SetupPage p) { Page = p; late = false; Grid old = page; Build(); Stage(false); Fade(old); Announce(); }
        /// <summary>The same page in another language or with other facts. Whoever was on a button stays there.</summary>
        public void Again() { int at = Controls().FindIndex(c => c.IsKeyboardFocusWithin); still = true; Build(); still = false; host.Children.Clear(); host.Children.Add(page); Stage(true); if (at >= 0) { List<Control> now = Controls(); if (now.Count > 0) now[Math.Min(at, now.Count - 1)].Focus(); } }

        void Fade(Grid old)
        {
            if (!Theme.Motion || old == null) { host.Children.Clear(); host.Children.Add(page); return; }
            old.IsHitTestVisible = false; old.IsEnabled = false; old.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(130))); Grid now = page; now.Opacity = 0; host.Children.Add(now); var up = new TranslateTransform(0, 10); now.RenderTransform = up; TimeSpan wait = TimeSpan.FromMilliseconds(Page == SetupPage.Ready || Page == SetupPage.Trouble ? 380 : 150);      // the line rises first, else it would cut through the new words
            var show = new DoubleAnimation(1, TimeSpan.FromMilliseconds(260)) { BeginTime = wait }; show.Completed += delegate { host.Children.Remove(old); }; now.BeginAnimation(UIElement.OpacityProperty, show); up.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(360)) { BeginTime = wait, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        void Announce() { ScreenReader.Say(live); if (main != null && Page != SetupPage.Working) Root.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(delegate { if (main != null) main.Focus(); })); }

        /// <summary>For pictures: the words without the line behind them.</summary>
        internal UIElement Layer { get { return host; } }
        /// <summary>For pictures: the end of every soft change.</summary>
        internal void Finish() { host.Children.Clear(); page.BeginAnimation(UIElement.OpacityProperty, null); page.Opacity = 1; page.RenderTransform = null; host.Children.Add(page); foreach (UIElement e in page.Children) { e.BeginAnimation(UIElement.OpacityProperty, null); if (e.Visibility == Visibility.Visible) e.Opacity = 1; var t = e.RenderTransform as TranslateTransform; if (t != null) { double y = to.ContainsKey(e) ? to[e] : 0; t.BeginAnimation(TranslateTransform.YProperty, null); t.Y = y; } } }

        void Stage(bool again)
        {
            switch (Page)
            {
                case SetupPage.Welcome: Scene.Go(Model.Options ? 150 : 262, Model.Options ? 610 : 566, Model.Options ? 4 : 8.5, SetupRider.Greet); break;
                case SetupPage.Working: if (!again) Scene.Begin(300, Model.Removing); break;
                case SetupPage.Ready: if (!again) Scene.Go(172, 604, 5, GlideAct.Done); break;
                case SetupPage.Trouble: if (!again) Scene.Go(236, 600, 3, Model.Newer && !Model.Removing ? SetupRider.Greet : GlideAct.Error); break;
                case SetupPage.Leave: if (!again) Scene.Go(176, 598, 4, GlideAct.Ask); break;
                case SetupPage.Gone: if (!again) Scene.Go(276, 590, 8, GlideAct.Sleep); break;
            }
        }

        void Build()
        {
            page = new Grid(); to.Clear(); main = second = null; step = null; AutomationProperties.SetName(close, L("Pencereyi kapat", "Close the window")); AutomationProperties.SetName(minimize, L("Simge durumuna küçült", "Minimize"));
            switch (Page) { case SetupPage.Welcome: Welcome(); break; case SetupPage.Working: Working(); break; case SetupPage.Ready: Ready(); break; case SetupPage.Trouble: Trouble(); break; case SetupPage.Leave: Leave(); break; default: Gone(); break; }
            AutomationProperties.SetName(Scene, L("İlerleme", "Progress")); if (live != null) AutomationProperties.SetLiveSetting(live, AutomationLiveSetting.Polite);
        }

        const double Up = -124, Small = 0.62; Border tongues; TextBlock wordmark; Button more;
        void Welcome()
        {
            // The name is a name in every language, so it is no text to translate.
            var name = new TextBlock { Text = "Süzül", FontFamily = Theme.DisplayFont, FontSize = 66, FontWeight = FontWeights.SemiBold, Margin = new Thickness(-4, 0, 0, 0) }; name.SetResourceReference(TextBlock.ForegroundProperty, "Ink"); wordmark = name; double k = Model.Options ? Small : 1; name.RenderTransform = new ScaleTransform(k, k); Put(name, Side, 46);
            TextBlock line = Say(L("Söyle, gerisi süzülsün.", "Say it, and it glides."), "Soft", 18, false); Put(line, Side + 2, 134); live = line; Vanish(line, Model.Options);

            var row = new StackPanel { Orientation = Orientation.Horizontal }; var frame = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Padding = new Thickness(4), Child = row, HorizontalAlignment = HorizontalAlignment.Left }; frame.SetResourceReference(Border.BackgroundProperty, "Card"); frame.SetResourceReference(Border.BorderBrushProperty, "Stroke");
            foreach (TongueInfo t in Tongue.All) { string code = t.Code; var r = new RadioButton { Style = Look("Tongue"), Content = t.Name, GroupName = "tongue", IsChecked = Settings.Current.Language == code }; AutomationProperties.SetName(r, t.Name); r.Checked += delegate { Language(code); }; row.Children.Add(r); }
            KeyboardNavigation.SetDirectionalNavigation(row, KeyboardNavigationMode.Cycle); KeyboardNavigation.SetTabNavigation(row, KeyboardNavigationMode.Once); AutomationProperties.SetName(row, L("Dil", "Language")); tongues = frame; Put(frame, Side, 312, Model.Options ? Up : 0);

            SetupModel m = Model; string v = Short(m.Version), was = Short(m.Found.Version), note = !m.Found.Installed ? L("Sürüm " + v + " · " + SetupWork.Mb(m.Size) + " · yönetici izni gerekmez", "Version " + v + " · " + SetupWork.Mb(m.Size) + " · no administrator rights needed") : m.Newer ? L("Sende daha yeni bir Süzül var: " + was + ". Bu kurulum " + v + ".", "You already have a newer Süzül: " + was + ". This setup has " + v + ".") : m.Same ? L("Süzül " + v + " zaten burada. Onarmak eksik ve bozuk dosyaları yeniler.", "Süzül " + v + " is already here. Repairing replaces missing or damaged files.") : L("Sende " + was + " var, bu " + v + ". Ayarların ve öğrendikleri kalır.", "You have " + was + ", this is " + v + ". Your settings and what it has learned stay.");
            if (m.Found.Installed && m.Found.Open && !m.Newer) note += (note.EndsWith("。") ? "" : " ") + L("Açık olan Süzül kısa süre kapanır.", "The open Süzül closes for a moment."); TextBlock facts = Say(note, "Soft", 14, true); facts.Width = 660; Put(facts, Side + 2, 376); Vanish(facts, m.Options);
            if (m.Options) Options();

            Button o = more = Text(m.Options ? L("Seçenekleri gizle", "Hide options") : L("Seçenekler", "Options"), delegate { m.Options = !m.Options; Slide(); }); Foot(o, false);
            main = Big(!m.Found.Installed ? L("Kur", "Install") : m.Newer ? L("Yenisi kalsın", "Keep the newer one") : m.Same ? L("Onar", "Repair") : L("Güncelle", "Update")); var pair = new StackPanel { Orientation = Orientation.Horizontal }; if (m.Newer) { second = Quiet(L(v + " kur", "Install " + v)); second.Margin = new Thickness(0, 0, 12, 0); pair.Children.Add(second); } pair.Children.Add(main); Foot(pair, true);
            main.MouseEnter += delegate { Scene.Glad = 1; }; main.MouseLeave += delegate { Scene.Glad = 0; };
        }
        static string Short(Version v) { return v == null ? "" : v.ToString(3); }

        /// <summary>The options open under the line, and the line makes room for them.</summary>
        void Slide()
        {
            bool open = Model.Options, link = Controls().Any(c => c == more && c.IsKeyboardFocusWithin); sliding = true; Build(); sliding = false; host.Children.Clear(); host.Children.Add(page); Stage(true); if (link) more.Focus(); if (!Theme.Motion) return;
            var t = (TranslateTransform)tongues.RenderTransform; double end = t.Y; t.Y = open ? 0 : Up; Ease(t, TranslateTransform.YProperty, end); var z = (ScaleTransform)wordmark.RenderTransform; double size = z.ScaleX; z.ScaleX = z.ScaleY = open ? 1 : Small; Ease(z, ScaleTransform.ScaleXProperty, size); Ease(z, ScaleTransform.ScaleYProperty, size);
        }
        static void Ease(Animatable a, DependencyProperty p, double y) { a.BeginAnimation(p, new DoubleAnimation(y, TimeSpan.FromSeconds(AsTheLine.Seconds)) { EasingFunction = new AsTheLine() }); }
        /// <summary>Moves exactly as the line in SetupScene does, so nothing that goes along with it ever cuts it.</summary>
        sealed class AsTheLine : IEasingFunction { public const double Seconds = 1.1; public double Ease(double t) { double x = SetupScene.Quick * Seconds * t; return 1 - (1 + x) * Math.Exp(-x); } }
        static void Appear(UIElement e, int wait, int ms) { e.Opacity = 0; e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(ms)) { BeginTime = TimeSpan.FromMilliseconds(wait) }); }
        void Vanish(UIElement e, bool gone) { if (still || !Theme.Motion || page == null) { e.Opacity = gone ? 0 : 1; e.Visibility = gone ? Visibility.Hidden : Visibility.Visible; return; } e.IsHitTestVisible = !gone; if (gone) { e.Opacity = 0; e.Visibility = Visibility.Hidden; } else if (sliding) Appear(e, 220, 300); }

        TextBlock path; Button browse;
        void Options()
        {
            var list = new StackPanel(); var card = new Border { Width = Width - 2 * Side, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Child = list, Padding = new Thickness(18, 4, 18, 4) }; card.SetResourceReference(Border.BackgroundProperty, "Card"); card.SetResourceReference(Border.BorderBrushProperty, "Stroke");
            browse = Text(L("Değiştir", "Change"), delegate { Browse(); }); path = Say(Model.Folder, "Soft", 13, false); path.TextTrimming = TextTrimming.CharacterEllipsis; path.TextWrapping = TextWrapping.NoWrap; path.ToolTip = Model.Folder; string folder = L("Klasör", "Folder"); AutomationProperties.SetName(browse, folder + ": " + Model.Folder + ". " + L("Değiştir", "Change"));
            Row(list, folder, path, browse, false); bool usual = Model.Folder.Equals(Model.UsualFolder, StringComparison.OrdinalIgnoreCase); if (!usual) { path.Text = Model.Folder; path.ToolTip = L("Claude eklentisi Süzül'ü her zamanki klasörde arar. Başka klasörde çubuktaki Bağlan düğmesini kullan.", "The plugin for Claude looks for Süzül in the usual folder. With another folder, use the Connect button in the bar."); }
            Row(list, L("Masaüstü simgesi", "Desktop icon"), null, Switch(L("Masaüstü simgesi", "Desktop icon"), Model.DesktopIcon, delegate(bool on) { Model.DesktopIcon = on; }), true);
            Row(list, L("Windows ile başlat", "Start with Windows"), Say(L("Oturum açınca Süzül kendiliğinden gelir. Yalnızca senin hesabın için ayarlanır.", "Süzül opens when you sign in. Set for your account only."), "Soft", 13, false), Switch(L("Windows ile başlat", "Start with Windows"), Model.StartWithWindows, delegate(bool on) { Model.StartWithWindows = on; }), true); Put(card, Side, 252);
            if (sliding && Theme.Motion) Appear(card, 470, 280);
        }
        void Row(StackPanel list, string name, TextBlock note, FrameworkElement right, bool line)
        {
            if (line) { var r = new Border { Height = 1 }; r.SetResourceReference(Border.BackgroundProperty, "Stroke"); list.Children.Add(r); } var g = new Grid { MinHeight = 48 }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 18, 5) };
            t.Children.Add(new TextBlock { Text = name, Style = Look("Label") }); if (note != null) t.Children.Add(note); g.Children.Add(t); right.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(right, 1); g.Children.Add(right); list.Children.Add(g);
        }
        CheckBox Switch(string name, bool on, Action<bool> set) { var c = new CheckBox { Style = Look("Switch"), IsChecked = on }; AutomationProperties.SetName(c, name); c.Click += delegate { set(c.IsChecked == true); }; return c; }

        void Working()
        {
            live = Head(Model.Stopping ? L("Geri alıyorum…", "Putting everything back…") : Model.Removing ? L("Süzül toplanıyor…", "Süzül is packing up…") : Model.Found.Installed && !Model.Newer ? L("Süzül yenileniyor…", "Süzül is getting its update…") : L("Süzül yerleşiyor…", "Süzül is moving in…")); Put(live, Side, 52);
            step = Say(StepText(Model.Step), "Soft", 16, true); step.Width = 664; Put(step, Side + 1, 100); if (Model.Removing) return; second = Quiet(L("Vazgeç", "Cancel")); if (Model.Stopping || late) second.Visibility = Visibility.Hidden; Foot(second, true);
        }
        static string StepText(SetupStep s)
        {
            switch (s)
            {
                case SetupStep.Look: return L("Yerine bakıyorum", "Looking for the right place"); case SetupStep.Close: return L("Açık olan Süzül kapanıyor", "Closing the Süzül that is open"); case SetupStep.Program: return L("Süzül'ün kendisi yerleşiyor. Her dosya kontrol ediliyor.", "Unpacking Süzül itself. Every file is checked.");
                case SetupStep.Voice: return L("Konuşma tanıma yerleşiyor. Sesini bu bilgisayarda yazıya çevirir.", "Unpacking speech recognition. It turns your voice into text on this PC."); case SetupStep.Remove: return L("Dosyalar ve simgeler kaldırılıyor", "Removing the files and icons"); default: return L("Başlat menüsüne ekleniyor", "Adding it to the Start menu");
            }
        }
        /// <summary>Another step of the same work; only its text changes.</summary>
        public void Step(SetupStep s) { if (Model.Step == s) return; Model.Step = s; if (Page != SetupPage.Working || step == null) return; step.Text = StepText(s); ScreenReader.Say(step); }
        bool late;
        /// <summary>The files change places now. For this moment there is no "Cancel".</summary>
        public void NoWayBack() { late = true; if (Page == SetupPage.Working && second != null) second.Visibility = Visibility.Hidden; }

        void Ready()
        {
            live = Head(L("Süzül hazır.", "Süzül is ready.")); Put(live, Side, 50); const double top = 214;
            TextBlock a = Say(L("Nerede olursan ol, üç tuş:", "Three keys, wherever you are:"), "Ink", 15, false); a.FontWeight = FontWeights.SemiBold; Put(a, Side, top); var keys = new StackPanel { Orientation = Orientation.Horizontal }; string all = L("Ctrl+Alt+Boşluk", "Ctrl+Alt+Space"); int n = 0; foreach (string k in all.Split('+')) keys.Children.Add(Key(k, n++)); AutomationProperties.SetName(keys, all); Put(keys, Side, top + 34);
            TextBlock open = Say(L("Hangi programda olursan ol çubuğu açar.", "They open the bar from any program."), "Soft", 13.5, true); open.Width = 280; Put(open, Side, top + 100);
            const double right = 352; TextBlock b = Say(L("Sonra şunlardan birini yaz ya da söyle:", "Then type or say one of these:"), "Ink", 15, false); b.FontWeight = FontWeights.SemiBold; Put(b, right, top); int i = 0; foreach (string s in Tries()) { FrameworkElement e = Bubble(s); Put(e, right, top + 34 + 42 * i); if (!still && Theme.Motion) Rise(e, 420 + 140 * i); i++; }
            main = Big(L("Süzül'ü başlat", "Start Süzül")); second = Quiet(L("Sonra", "Later")); second.Margin = new Thickness(0, 0, 12, 0); var pair = new StackPanel { Orientation = Orientation.Horizontal }; pair.Children.Add(second); pair.Children.Add(main); Foot(pair, true);
            TextBlock c = Say(Model.StillOpen ? L("Eski Süzül hâlâ açık. Önce onu saatin yanındaki simgesinden kapat.", "The older Süzül is still open. First close it from its icon beside the clock.") : L("Daha zor işler için kendi Claude'una sorar. İstediğinde çubuktan bağlarsın.", "For harder things it asks your own Claude. Connect it from the bar when you like."), Model.StillOpen ? "Ink" : "Soft", 13.5, true); c.Width = 330; c.VerticalAlignment = VerticalAlignment.Bottom; c.HorizontalAlignment = HorizontalAlignment.Left; c.Margin = new Thickness(Side, 0, 0, 34); page.Children.Add(c);
        }
        /// <summary>Three things that work at once, without any connection. SetupTests asks Süzül itself whether it understands them in every language.</summary>
        internal static string[] Tries() { return new[] { L("Hesap makinesini aç", "Open calculator"), L("10 dakika sonra su içmeyi hatırlat", "Remind me in 10 minutes to drink water"), L("Sesi biraz kıs", "Turn the volume down a bit") }; }

        FrameworkElement Bubble(string s) { TextBlock t = Say(s, "Ink", 14, false); t.VerticalAlignment = VerticalAlignment.Center; var b = new Border { CornerRadius = new CornerRadius(12, 12, 12, 3), BorderThickness = new Thickness(1), Height = 34, Padding = new Thickness(13, 0, 14, 2), Child = t, HorizontalAlignment = HorizontalAlignment.Left }; b.SetResourceReference(Border.BackgroundProperty, "Card"); b.SetResourceReference(Border.BorderBrushProperty, "Stroke"); return b; }
        /// <summary>A key as on a keyboard. Now and then all three go down together.</summary>
        FrameworkElement Key(string name, int n)
        {
            var g = new Grid { Height = 50, MinWidth = 54, Margin = new Thickness(0, 0, 9, 0) }; var low = new Border { CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 4, 0, 0) }; low.SetResourceReference(Border.BackgroundProperty, "Soft"); if (Theme.Current.Kind != ThemeKind.HighContrast) low.Opacity = 0.55; TextBlock t = Say(name, "Ink", 15, false); t.FontWeight = FontWeights.SemiBold; t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center;
            var face = new Border { CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 0, 4), Padding = new Thickness(15, 0, 15, 1), Child = t }; face.SetResourceReference(Border.BackgroundProperty, "Panel"); face.SetResourceReference(Border.BorderBrushProperty, Theme.Current.Kind == ThemeKind.HighContrast ? "Ink" : "Stroke"); g.Children.Add(low); g.Children.Add(face);
            if (!still && Theme.Motion) { var d = new TranslateTransform(); face.RenderTransform = d; var a = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, Duration = TimeSpan.FromSeconds(4.2) }; double at = 1.9 + 0.13 * n; foreach (var k in new[] { new[] { 0, 0.0 }, new[] { at, 0 }, new[] { at + 0.1, 3 }, new[] { 2.75, 3 }, new[] { 2.95, 0 }, new[] { 4.2, 0 } }) a.KeyFrames.Add(new LinearDoubleKeyFrame(k[1], KeyTime.FromTimeSpan(TimeSpan.FromSeconds(k[0])))); d.BeginAnimation(TranslateTransform.YProperty, a); } return g;
        }
        static void Rise(FrameworkElement e, int wait) { TimeSpan w = TimeSpan.FromMilliseconds(wait); var t = new TranslateTransform(0, 8); e.RenderTransform = t; e.Opacity = 0; e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(260)) { BeginTime = w }); t.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(320)) { BeginTime = w, EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); }

        void Trouble()
        {
            SetupException f = Model.Fault; SetupTrouble k = f == null ? SetupTrouble.Other : f.Kind; live = Head(k == SetupTrouble.Room ? L("Yer yetmiyor.", "There is not enough room.") : k == SetupTrouble.Damaged ? L("Bu dosya bozuk.", "This file is damaged.") : Model.Removing ? L("Kaldıramadım.", "That did not work.") : L("Kuramadım.", "That did not work.")); Put(live, Side, 60);
            TextBlock t = Say(f == null ? "" : f.Message, "Ink", 15, true); t.LineHeight = 22; var both = new StackPanel { Width = Width - 2 * Side }; both.Children.Add(t); Put(both, Side, 284); AutomationProperties.SetName(live, live.Text + " " + t.Text); string calm = Model.Removing ? "" : Model.Found.Installed ? L("Eski sürümün ve ayarların yerinde duruyor.", "Your older version and your settings are still in place.") : L("Bilgisayarında hiçbir şey değişmedi.", "Nothing was changed on your PC.");
            if (calm.Length > 0) { TextBlock c = Say(calm, "Soft", 14, true); c.Margin = new Thickness(0, 10, 0, 0); both.Children.Add(c); } if (Model.Log != null) Foot(Text(L("Ayrıntıları aç", "Open the details"), delegate { OpenLog(); }), false);
            main = Big(k == SetupTrouble.Room || k == SetupTrouble.Folder ? L("Başka klasör seç", "Choose another folder") : L("Yeniden dene", "Try again")); if (k == SetupTrouble.Damaged) main = null; second = Quiet(L("Kurulumu kapat", "Close setup")); var pair = new StackPanel { Orientation = Orientation.Horizontal }; if (main != null) second.Margin = new Thickness(0, 0, 12, 0); pair.Children.Add(second); if (main != null) pair.Children.Add(main); Foot(pair, true);
        }

        void Leave()
        {
            live = Head(L("Süzül gitsin mi?", "Time to say goodbye?")); Put(live, Side, 50); var list = new StackPanel(); var card = new Border { Width = Width - 2 * Side, CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Child = list, Padding = new Thickness(6) }; card.SetResourceReference(Border.BackgroundProperty, "Card"); card.SetResourceReference(Border.BorderBrushProperty, "Stroke");
            list.Children.Add(Choice(L("Ayarlarım ve öğrendikleri kalsın", "Keep my settings and what it has learned"), L("Bir gün dönersen her şey bıraktığın gibi olur.", "If you come back one day, everything is as you left it."), !Model.DropSettings, false)); list.Children.Add(Choice(L("Onları da sil", "Delete them too"), L("Ayarlar, öğrendiği işler, hatırlatıcılar ve sakladığın anahtarlar. Geri alınamaz.", "Settings, learned tasks, reminders and saved keys. This cannot be undone."), Model.DropSettings, true)); AutomationProperties.SetName(list, L("Ayarların", "Your settings")); Put(card, Side, 222);
            main = Big(L("Kaldır", "Remove")); second = Quiet(L("Kalsın", "Keep Süzül")); second.Margin = new Thickness(0, 0, 12, 0); var pair = new StackPanel { Orientation = Orientation.Horizontal }; pair.Children.Add(second); pair.Children.Add(main); Foot(pair, true);
        }
        RadioButton Choice(string name, string note, bool on, bool drop)
        {
            var t = new StackPanel(); t.Children.Add(new TextBlock { Text = name, Style = Look("Label") }); t.Children.Add(new TextBlock { Text = note, Style = Look("Note") }); var r = new RadioButton { Style = Look("Choice"), Content = t, IsChecked = on, GroupName = "keep" }; AutomationProperties.SetName(r, name); AutomationProperties.SetHelpText(r, note); r.Checked += delegate { Model.DropSettings = drop; }; return r;
        }

        void Gone()
        {
            live = Head(L("Hoşça kal!", "Goodbye!")); Put(live, Side, 60); TextBlock t = Say(L("Süzül kaldırıldı. Denediğin için teşekkürler.", "Süzül was removed. Thank you for giving it a try."), "Soft", 17, true); t.Width = 460; Put(t, Side + 1, 110); string s = Model.DropSettings ? L("Ayarların da silindi.", "Your settings were deleted too.") : L("Ayarların burada bekliyor: " + Model.SettingsFolder, "Your settings are waiting here: " + Model.SettingsFolder);
            if (Model.Left > 0) s += "\n" + L("Klasöründe başka dosyalar da vardı, onlara dokunmadım: " + Model.Folder, "There were other files in its folder. I left them alone: " + Model.Folder); TextBlock k = Say(s, "Ink", 15, true); k.Width = Width - 2 * Side; k.LineHeight = 23; Put(k, Side, 322); main = Big(L("Tamam", "Done")); Foot(main, true);
        }

        // ---- pieces -----------------------------------------------------------------------------------------------------------

        TextBlock Head(string s) { var t = new TextBlock { Text = s, FontFamily = Theme.DisplayFont, FontSize = 34, LineHeight = 44, FontWeight = FontWeights.SemiBold, Margin = new Thickness(-2, 0, 0, 0) }; t.SetResourceReference(TextBlock.ForegroundProperty, "Ink"); return t; }
        TextBlock Say(string s, string colour, double size, bool wrap) { var t = new TextBlock { Text = s, FontFamily = Theme.TextFont, FontSize = size, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap }; t.SetResourceReference(TextBlock.ForegroundProperty, colour); return t; }
        Button Big(string s) { var b = new Button { Style = Look("BigButton"), Content = s, IsDefault = true }; b.Click += delegate { Main(); }; return b; }
        Button Quiet(string s) { var b = new Button { Style = Look("QuietButton"), Content = s }; b.Click += delegate { Second(); }; return b; }
        Button Text(string s, Action press) { var b = new Button { Style = Look("LinkButton"), Content = s, FontSize = 14 }; b.Click += delegate { press(); }; return b; }
        void Foot(FrameworkElement e, bool right) { e.VerticalAlignment = VerticalAlignment.Bottom; e.HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left; e.Margin = right ? new Thickness(0, 0, Side, 30) : new Thickness(Side - 2, 0, 0, 40); page.Children.Add(e); }
        readonly Dictionary<UIElement, double> to = new Dictionary<UIElement, double>();
        void Put(FrameworkElement e, double x, double y, double moved = 0) { e.HorizontalAlignment = HorizontalAlignment.Left; e.VerticalAlignment = VerticalAlignment.Top; e.Margin = new Thickness(x + e.Margin.Left, y, 0, 0); if (e.RenderTransform == null || e.RenderTransform == Transform.Identity) { e.RenderTransform = new TranslateTransform(0, moved); to[e] = moved; } page.Children.Add(e); }

        /// <summary>What Tab reaches on the page.</summary>
        internal List<Control> Controls() { var l = new List<Control>(); if (page != null) Collect(page, l); return l; }
        static void Collect(DependencyObject from, List<Control> l) { foreach (object o in LogicalTreeHelper.GetChildren(from)) { var c = o as Control; if (c != null && c.Focusable) l.Add(c); else if (o is DependencyObject) Collect((DependencyObject)o, l); } }
        internal Button MainButton { get { return main; } } internal Button SecondButton { get { return second; } }
    }

    /// <summary>The frame around it: no title bar of Windows, but the shadow, the round corners and the taskbar of Windows.</summary>
    static class SetupFrame
    {
        public static Window Around(SetupView v)
        {
            UiNative.POINT p; UiNative.GetCursorPos(out p); UiMonitor m = UiMonitor.At(UiNative.Monitors(), new Point(p.X, p.Y)); double fit = m == null ? 1 : Math.Min(1, Math.Min((m.Work.Width / m.Scale - 16) / SetupView.Width, (m.Work.Height / m.Scale - 16) / SetupView.Height));      // 200 % on a small screen: a little smaller instead of cut off
            if (fit < 1) v.Root.LayoutTransform = new ScaleTransform(fit, fit);
            var w = new Window { Content = v.Root, Width = SetupView.Width * fit, Height = SetupView.Height * fit, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.CanMinimize, WindowStartupLocation = WindowStartupLocation.CenterScreen, UseLayoutRounding = true, Title = v.Title };
            WindowChrome.SetWindowChrome(w, new WindowChrome { CaptionHeight = 46 * fit, ResizeBorderThickness = new Thickness(0), GlassFrameThickness = new Thickness(0, 0, 0, 1), CornerRadius = new CornerRadius(0), UseAeroCaptionButtons = false });
            using (Stream s = UiFiles.Open("suzul.ico")) w.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            Action paint = delegate { IntPtr h = new WindowInteropHelper(w).Handle; w.SetResourceReference(Control.BackgroundProperty, "Card"); if (h != IntPtr.Zero) { UiNative.RoundCorners(h); if (Theme.Current.Kind != ThemeKind.HighContrast) UiNative.PaintTitleBar(h, Theme.Current.Kind == ThemeKind.Dark, Theme.Current.Card, Theme.Current.Ink); } }; Theme.Current.Apply(w.Resources);
            w.SourceInitialized += delegate { paint(); }; Action changed = delegate { w.Dispatcher.BeginInvoke(new Action(delegate { Theme.Current.Apply(w.Resources); v.ThemeChanged(); paint(); })); }; Theme.Changed += changed; w.Closed += delegate { Theme.Changed -= changed; }; v.Minimize = delegate { w.WindowState = WindowState.Minimized; }; return w;
        }
    }
}
