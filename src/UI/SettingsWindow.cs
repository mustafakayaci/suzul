// The settings window. Every change is saved at once; every switch says in one honest sentence what it does.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Suzul
{
    /// <summary>Start with Windows, only through the Run key of this user.</summary>
    static class StartupEntry
    {
        const string KeyName = @"Software\Microsoft\Windows\CurrentVersion\Run", ValueName = "Suzul";
        /// <summary>"--background": the bar must not take the keyboard while somebody signs in.</summary>
        public static string Command(string exe) { return "\"" + exe + "\" --background"; }

        /// <summary>The entry as it should be, null when it is right or belongs to another copy that is still there.</summary>
        internal static string Repaired(string now, string exe, Func<string, bool> exists)
        {
            if (string.IsNullOrEmpty(now) || now == Command(exe)) return null;
            string t = now.Trim(), old = t.StartsWith("\"") ? t.Substring(1).Split('"')[0] : t;
            return string.Equals(old, exe, StringComparison.OrdinalIgnoreCase) || !exists(old) ? Command(exe) : null;
        }
        /// <summary>Call at start: the program may have been moved, and early versions wrote no argument.</summary>
        public static void Repair()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyName, true)) { string to = k == null ? null : Repaired(k.GetValue(ValueName) as string, Assembly.GetEntryAssembly().Location, File.Exists); if (to != null) k.SetValue(ValueName, to); }
        }
        public static bool Exists { get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(KeyName)) return k != null && k.GetValue(ValueName) != null; } }
        public static void Set(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(KeyName)) { if (on) k.SetValue(ValueName, Command(Assembly.GetEntryAssembly().Location)); else k.DeleteValue(ValueName, false); }
        }
    }

    /// <summary>The line of the bar, upright: it bends towards the chosen page and carries the glider there.</summary>
    sealed class NavLine : FrameworkElement
    {
        public static readonly DependencyProperty AtProperty = DependencyProperty.Register("At", typeof(double), typeof(NavLine), new FrameworkPropertyMetadata(20.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public double At { get { return (double)GetValue(AtProperty); } set { SetValue(AtProperty, value); } }
        public NavLine() { IsHitTestVisible = false; Width = 34; }
        public void GoTo(double y, bool animate)
        {
            if (!animate || !Theme.Motion) { BeginAnimation(AtProperty, null); At = y; return; }
            BeginAnimation(AtProperty, new DoubleAnimation(y, TimeSpan.FromMilliseconds(320)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
        }
        protected override void OnRender(DrawingContext dc)
        {
            double h = ActualHeight; if (h < 20) return; const int n = 90; var a = new Point[n + 1]; var b = new Point[n + 1];
            for (int i = 0; i <= n; i++)
            {
                double u = i / (double)n, y = u * h, d = (y - At) / 24, x = 9 + 9 * Math.Exp(-d * d), w = 1.5 * GlideShape.Taper(u);
                a[i] = new Point(x - w, y); b[n - i] = new Point(x + w, y);
            }
            var g = new StreamGeometry(); using (StreamGeometryContext c = g.Open()) { c.BeginFigure(a[0], true, true); c.PolyLineTo(a, false, true); c.PolyLineTo(b, false, true); } g.Freeze();
            dc.DrawGeometry(Theme.Current["Air"], null, g); dc.DrawEllipse(Theme.Current["Sun"], null, new Point(27, At), 3.8, 3.8);
        }
    }

    public sealed partial class SettingsWindow
    {
        public static readonly string[] Pages = { "general", "voice", "mouse", "privacy", "claude", "memory", "about" };
        static SettingsWindow open;

        internal readonly Grid Root;
        readonly SettingsOptions options;
        readonly ListBox nav; readonly StackPanel host; readonly ScrollViewer scroll; readonly Border problem; readonly TextBlock problemText; readonly NavLine line = new NavLine();
        readonly DispatcherTimer saveSoon, poll;
        Window window; string page = "general"; bool filling, saving, asking; int fill;
        TextBlock stateText; Ellipse stateDot; bool? connected; TextBlock countText; SuzulMark mark; TextBox programBox; internal CharacterPicker picker;

        /// <summary>Opens the one settings window, or brings it forward. UI thread.</summary>
        public static SettingsWindow Show(SettingsOptions options, string page)
        {
            if (open == null) { open = new SettingsWindow(options); open.Create(); }
            open.Go(page); open.window.Show(); if (open.window.WindowState == WindowState.Minimized) open.window.WindowState = WindowState.Normal; open.window.Activate();
            return open;
        }
        public static void CloseIfOpen() { if (open != null) open.window.Close(); }

        internal SettingsWindow(SettingsOptions options)
        {
            this.options = options ?? new SettingsOptions();
            Root = (Grid)UiFiles.Load("Settings.xaml"); Root.Resources.MergedDictionaries.Add((ResourceDictionary)UiFiles.Load("Styles.xaml")); Theme.Current.Apply(Root.Resources);
            nav = UiFiles.Find<ListBox>(Root, "Nav"); host = UiFiles.Find<StackPanel>(Root, "PageHost"); scroll = UiFiles.Find<ScrollViewer>(Root, "Scroll"); problem = UiFiles.Find<Border>(Root, "Problem"); problemText = UiFiles.Find<TextBlock>(Root, "ProblemText");
            var side = UiFiles.Find<Grid>(Root, "Side"); line.HorizontalAlignment = HorizontalAlignment.Left; side.Children.Add(line);
            saveSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; saveSoon.Tick += delegate { saveSoon.Stop(); Save(); };
            poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; poll.Tick += delegate { AskBrain(); };
            nav.SelectionChanged += delegate { if (!filling && nav.SelectedIndex >= 0) Go(Pages[nav.SelectedIndex]); };
            FillNav();
        }

        void Create()
        {
            UiNative.POINT p; UiNative.GetCursorPos(out p); Size size = Fit(UiMonitor.At(UiNative.Monitors(), new Point(p.X, p.Y)));       // the window opens on the screen with the pointer
            window = new Window { Width = size.Width, Height = size.Height, MinWidth = Math.Min(720, size.Width), MinHeight = Math.Min(400, size.Height), Content = Root, WindowStartupLocation = WindowStartupLocation.CenterScreen, UseLayoutRounding = true };
            try { using (Stream s = UiFiles.Open("suzul.ico")) window.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(s, System.Windows.Media.Imaging.BitmapCreateOptions.None, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad); }
            catch (FileNotFoundException) { /* a build without the icon file still has working settings */ }
            window.SourceInitialized += delegate { PaintFrame(); }; window.PreviewKeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; window.Close(); } };
            window.Closed += delegate { StopWork(); if (picker != null) picker.Halt(); poll.Stop(); if (saveSoon.IsEnabled) { saveSoon.Stop(); Save(); } Theme.Changed -= OnTheme; Settings.Changed -= OnSettings; open = null; };
            Theme.Changed += OnTheme; Settings.Changed += OnSettings; SetTitle();
        }

        /// <summary>The usual size, or what the screen has room for: the title bar must stay in reach.</summary>
        internal static Size Fit(UiMonitor m) { return m == null ? new Size(940, 680) : new Size(Math.Min(940, m.Work.Width / m.Scale - 24), Math.Min(680, m.Work.Height / m.Scale - 24)); }

        void PaintFrame() { var h = new WindowInteropHelper(window).Handle; if (h != IntPtr.Zero && Theme.Current.Kind != ThemeKind.HighContrast) UiNative.PaintTitleBar(h, Theme.Current.Kind == ThemeKind.Dark, Theme.Current.Page, Theme.Current.Ink); }
        void SetTitle() { if (window != null) window.Title = Settings.L("Süzül ayarları", "Süzül settings"); }
        void OnTheme() { Root.Dispatcher.BeginInvoke(new Action(delegate { Theme.Current.Apply(Root.Resources); PaintFrame(); line.InvalidateVisual(); if (mark != null) mark.InvalidateVisual(); if (picker != null) picker.Repaint(); })); }
        void OnSettings() { if (!saving) Root.Dispatcher.BeginInvoke(new Action(delegate { FillNav(); Go(page); })); }

        void FillNav()
        {
            filling = true; string[] names = { L("Genel", "General"), L("Ses", "Voice"), L("Fare ve hız", "Mouse and speed"), L("Gizlilik ve güvenlik", "Privacy and safety"), L("Süzül'ün beyni", "Süzül's brain"), L("Hafıza", "Memory"), L("Hakkında", "About") };
            if (nav.Items.Count == 0) foreach (string n in names) nav.Items.Add(new ListBoxItem { Content = n }); else for (int i = 0; i < names.Length; i++) ((ListBoxItem)nav.Items[i]).Content = names[i];
            AutomationProperties.SetName(nav, Settings.L("Sayfalar", "Pages")); SetTitle(); filling = false;
        }

        internal void Go(string name)
        {
            int i = Array.IndexOf(Pages, name); if (i < 0) i = 0; bool turned = page != Pages[i]; page = Pages[i]; fill++;
            int at = turned ? -1 : Controls().FindIndex(delegate(Control c) { return c.IsKeyboardFocusWithin; });
            filling = true; nav.SelectedIndex = i; filling = false; line.GoTo(20 + 40 * i, turned && Root.IsLoaded);
            host.Children.Clear(); stateText = null; stateDot = null; countText = null; mark = null; programBox = null; if (picker != null) picker.Halt(); picker = null; asking = false; poll.Stop(); if (turned) scroll.ScrollToTop();
            Title(((ListBoxItem)nav.Items[i]).Content.ToString());
            switch (page) { case "general": General(); break; case "voice": Voice(); break; case "mouse": Mouse(); break; case "privacy": Privacy(); break; case "claude": BrainPage(); break; case "memory": MemoryPage(); break; default: About(); break; }
            if (at >= 0) { List<Control> now = Controls(); if (now.Count > 0) now[Math.Min(at, now.Count - 1)].Focus(); }        // the page was built again under the hands of the user
            if (turned && Root.IsLoaded && Theme.Motion) host.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)) { FillBehavior = FillBehavior.Stop });
        }

        /// <summary>What Tab reaches on the page, in its order.</summary>
        internal List<Control> Controls() { var l = new List<Control>(); Collect(host, l); return l; }
        static void Collect(DependencyObject from, List<Control> to)
        {
            foreach (object o in LogicalTreeHelper.GetChildren(from)) { var c = o as Control; if (c != null && c.Focusable) to.Add(c); else if (o is DependencyObject) Collect((DependencyObject)o, to); }
        }

        // ---- saving and trouble ------------------------------------------------------------------------------------

        void Change(Action<Settings> how) { how(Settings.Current); saveSoon.Stop(); Save(); }
        void Save()
        {
            saving = true; try { Settings.Current.Save(); Problem(null); } catch (IOException x) { Problem(L("Kaydedilemedi: ", "Not saved: ") + x.Message); } catch (UnauthorizedAccessException x) { Problem(L("Kaydedilemedi: ", "Not saved: ") + x.Message); } finally { saving = false; }
        }
        void Problem(string text) { problem.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible; if (problemText.Text == (text ?? "")) return; problemText.Text = text ?? ""; if (problemText.Text.Length > 0) ScreenReader.Say(problemText); }

        /// <summary>Runs something from a click; a failure is shown, not thrown.</summary>
        void Try(Action a) { try { a(); } catch (Exception x) { Trace.WriteLine(x); Problem(x.Message); } }
        void Background(Action work, Action then)
        {
            ThreadPool.QueueUserWorkItem(delegate { Exception bad = null; try { work(); } catch (Exception x) { bad = x; } Root.Dispatcher.BeginInvoke(new Action(delegate { if (bad != null) Problem(bad.Message); else then(); })); });
        }

        // ---- what the pages need from Windows
        static T Dress<T>(T x, string style) where T : FrameworkElement { x.SetResourceReference(FrameworkElement.StyleProperty, style); return x; }
        static void DressSlider(Slider s) { Dress(s, "GlideSlider"); }
        static void Red(Control c) { c.SetResourceReference(Control.ForegroundProperty, "Danger"); }
        static void Seen(UIElement e, bool on) { e.Visibility = on ? Visibility.Visible : Visibility.Collapsed; }
        static string Of(TextBox t) { return t.Text; }
        void Later(Action a) { Root.Dispatcher.BeginInvoke(a); }
        static void WhenLeft(Control c, Action a) { c.LostKeyboardFocus += delegate { a(); }; }
        static void OnlyDigits(TextBox t) { t.PreviewTextInput += delegate(object o, TextCompositionEventArgs e) { e.Handled = !e.Text.All(char.IsDigit); }; }
        /// <summary>A box for several lines that grows only so far.</summary>
        static void Tall(TextBox t, double most) { t.AcceptsReturn = true; t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = most; t.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; }
        void PickFile(string kind, string ending, Action<string> then) { var d = new OpenFileDialog { Filter = kind + " (*" + ending + ")|*" + ending, CheckFileExists = true }; if (d.ShowDialog(window) == true) then(d.FileName); }
        static string[] OpenKeys { get { return new[] { L("Ctrl", "Ctrl"), "Alt", L("Boşluk", "Space") }; } }
        static string[] ListenKeys { get { return new[] { L("Ctrl", "Ctrl"), "Alt", ListenKey.Letter.ToString() }; } }

        // ---- pieces ------------------------------------------------------------------------------------------------

        static string L(string tr, string en) { return Settings.L(tr, en); }
        static TextBlock Text(string s, string style) { var t = new TextBlock { Text = s }; t.SetResourceReference(FrameworkElement.StyleProperty, style); return t; }
        void Title(string s) { TextBlock t = Text(s, "Title"); t.Margin = new Thickness(0, 0, 0, 4); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level1); host.Children.Add(t); }

        StackPanel Group(string title)
        {
            if (title != null) { TextBlock t = Text(title, "Label"); t.Margin = new Thickness(2, 24, 0, 8); AutomationProperties.SetHeadingLevel(t, AutomationHeadingLevel.Level2); host.Children.Add(t); }
            var p = new StackPanel(); var b = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Child = p, Margin = new Thickness(0, title == null ? 12 : 0, 0, 0) }; b.SetResourceReference(Border.BackgroundProperty, "Panel"); b.SetResourceReference(Border.BorderBrushProperty, "Stroke"); host.Children.Add(b); return p;
        }
        static void Rule(StackPanel g) { var r = new Border { Height = 1, Margin = new Thickness(16, 0, 16, 0) }; r.SetResourceReference(Border.BackgroundProperty, "Stroke"); g.Children.Add(r); }

        /// <summary>Name and explanation at the left, the control at the right. Returns the explanation.</summary>
        TextBlock Row(StackPanel g, string title, string note, FrameworkElement control)
        {
            if (g.Children.Count > 0) Rule(g);
            var r = new Grid { Margin = new Thickness(16, 14, 16, 14) }; r.ColumnDefinitions.Add(new ColumnDefinition()); r.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(Text(title, "Label")); TextBlock n = null; if (note != null) { n = Text(note, "Note"); n.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(n); }
            r.Children.Add(t); if (control != null) { t.Margin = new Thickness(0, 0, 24, 0); control.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(control, 1); r.Children.Add(control); if (string.IsNullOrEmpty(AutomationProperties.GetName(control)) && control is CheckBox) { AutomationProperties.SetName(control, title); if (note != null) AutomationProperties.SetHelpText(control, note); } }
            g.Children.Add(r); return n;
        }

        FrameworkElement Switch(bool on, Action<bool> set)
        {
            var c = new CheckBox { IsChecked = on }; c.SetResourceReference(FrameworkElement.StyleProperty, "Switch"); bool undo = false;
            c.Click += delegate { if (undo) return; bool want = c.IsChecked == true; try { set(want); } catch (Exception x) { Trace.WriteLine(x); undo = true; c.IsChecked = !want; undo = false; Problem(x.Message); } }; return c;
        }
        Button Plain(string text, Action a) { return Press(text, "PlainButton", a); }
        Button Main(string text, Action a) { return Press(text, "MainButton", a); }
        Button Press(string text, string style, Action a) { var b = new Button { Content = text }; b.SetResourceReference(FrameworkElement.StyleProperty, style); b.Click += delegate { Try(a); }; return b; }

        int segments;
        FrameworkElement Segments(string[] values, string[] names, string now, Action<string> set)
        {
            string group = "seg" + ++segments;           // a name of its own: WPF joins equal names in the whole window, and a choice here would clear another row
            var p = new StackPanel { Orientation = Orientation.Horizontal }; var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(2), Child = p }; b.SetResourceReference(Border.BorderBrushProperty, "Stroke");
            for (int i = 0; i < values.Length; i++) { string v = values[i]; var r = new RadioButton { Content = names[i], IsChecked = v == now, GroupName = group }; r.SetResourceReference(FrameworkElement.StyleProperty, "Segment"); r.Click += delegate { Try(delegate { set(v); }); }; p.Children.Add(r); }
            return b;
        }
        void Choice(StackPanel g, string group, string title, string note, bool on, Action a)
        {
            if (g.Children.Count > 0) Rule(g);
            var t = new StackPanel(); t.Children.Add(Text(title, "Label")); TextBlock n = Text(note, "Note"); n.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(n);
            var r = new RadioButton { Content = t, IsChecked = on, GroupName = group, Margin = new Thickness(4) }; r.SetResourceReference(FrameworkElement.StyleProperty, "Choice"); AutomationProperties.SetName(r, title); AutomationProperties.SetHelpText(r, note); r.Click += delegate { Try(a); }; g.Children.Add(r);
        }
        static FrameworkElement KeysOf(params string[] keys)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (string k in keys) { var b = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1, 1, 1, 2), Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(6, 0, 0, 0), MinWidth = 30, Child = Text(k, "Keys") }; ((TextBlock)b.Child).HorizontalAlignment = HorizontalAlignment.Center; b.SetResourceReference(Border.BackgroundProperty, "Page"); b.SetResourceReference(Border.BorderBrushProperty, "Stroke"); p.Children.Add(b); }
            return p;
        }
        static FrameworkElement State(bool on, string text)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; var d = new Ellipse { Width = 10, Height = 10, StrokeThickness = 1.6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 8, 0) }; Dot(d, on); p.Children.Add(d); TextBlock t = Text(text, "Label"); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); p.Children.Add(t); return p;
        }
        static void Dot(Ellipse d, bool on) { d.SetResourceReference(Shape.StrokeProperty, on ? "Air" : "Soft"); if (on) d.SetResourceReference(Shape.FillProperty, "Air"); else d.Fill = Brushes.Transparent; }

        static void Lines(StackPanel g, bool leaves, params string[] lines)
        {
            // Out: an arrow that leaves. Stays: a closed ring.
            foreach (string s in lines)
            {
                if (s == null) continue;
                var r = new Grid { Margin = new Thickness(16, g.Children.Count == 0 ? 14 : 0, 16, 8) }; r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) }); r.ColumnDefinitions.Add(new ColumnDefinition());
                var i = new System.Windows.Shapes.Path { Data = Geometry.Parse(leaves ? "M 3,13 C 7,13 10,10 13,4 M 8,5.4 L 13,4 L 14.4,9" : "M 8,3.4 A 5,5 0 1 1 7.99,3.4 M 8,7.6 A 0.8,0.8 0 1 1 7.99,7.6"), StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) }; i.SetResourceReference(Shape.StrokeProperty, "Air"); r.Children.Add(i);
                TextBlock t = Text(s, "Body"); Grid.SetColumn(t, 1); r.Children.Add(t); g.Children.Add(r);
            }
            ((FrameworkElement)g.Children[g.Children.Count - 1]).Margin = new Thickness(16, 0, 16, 14);
        }
        static void Note(StackPanel g, string s) { Note(g, s, g.Children.Count == 0 ? 14 : 0); }
        static void Note(StackPanel g, string s, double top) { TextBlock t = Text(s, "Note"); t.Margin = new Thickness(16, top, 16, g.Children.Count == 0 && top == 14 ? 0 : 14); g.Children.Add(t); }
        void Loose(string s) { TextBlock t = Text(s, "Note"); t.Margin = new Thickness(2, 16, 16, 0); host.Children.Add(t); }
        static void Step(StackPanel g, int n, string s)
        {
            var r = new Grid { Margin = new Thickness(16, n == 1 ? 16 : 4, 16, 4) }; r.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28) }); r.ColumnDefinitions.Add(new ColumnDefinition()); r.Children.Add(Text(n.ToString(), "Label")); TextBlock t = Text(s, "Body"); Grid.SetColumn(t, 1); r.Children.Add(t); g.Children.Add(r);
        }
        FrameworkElement Chip(string name)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; TextBlock t = Text(name, "Body"); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(10, 0, 2, 1); p.Children.Add(t);
            var x = new Button { Width = 28, Height = 28, Content = Root.TryFindResource("IconClose") }; x.SetResourceReference(FrameworkElement.StyleProperty, "IconButton"); x.LayoutTransform = new ScaleTransform(0.85, 0.85); string say = string.Format(L("{0} engelini kaldır", "Unblock {0}"), name); x.ToolTip = say; AutomationProperties.SetName(x, say); x.Click += delegate { Try(delegate { Change(delegate(Settings c) { c.BlockedPrograms = Without(c.BlockedPrograms, name); }); Go(page); programBox.Focus(); }); }; p.Children.Add(x);
            var b = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 8), Child = p }; b.SetResourceReference(Border.BorderBrushProperty, "Soft"); return b;
        }

        static Style secret;
        /// <summary>The look of "Field" for a box that shows dots only.</summary>
        static Style Secret()
        {
            return secret ?? (secret = (Style)XamlReader.Parse(@"<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""PasswordBox"">
<Setter Property=""FontFamily"" Value=""{DynamicResource TextFont}""/><Setter Property=""FontSize"" Value=""14""/><Setter Property=""Foreground"" Value=""{DynamicResource Ink}""/><Setter Property=""CaretBrush"" Value=""{DynamicResource Ink}""/><Setter Property=""SelectionBrush"" Value=""{DynamicResource Fill}""/><Setter Property=""MinHeight"" Value=""36""/>
<Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""PasswordBox""><Border x:Name=""Face"" CornerRadius=""9"" Background=""{DynamicResource Page}"" BorderBrush=""{DynamicResource Soft}"" BorderThickness=""1"" Padding=""10,0,10,1""><ScrollViewer x:Name=""PART_ContentHost"" VerticalAlignment=""Center"" Focusable=""False""/></Border>
<ControlTemplate.Triggers><Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Face"" Property=""BorderBrush"" Value=""{DynamicResource Focus}""/><Setter TargetName=""Face"" Property=""BorderThickness"" Value=""2""/><Setter TargetName=""Face"" Property=""Padding"" Value=""9,0,9,1""/></Trigger><Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""Face"" Property=""Opacity"" Value=""0.45""/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>"));
        }
        static PasswordBox SecretBox() { return new PasswordBox { Style = Secret() }; }
    }
}
