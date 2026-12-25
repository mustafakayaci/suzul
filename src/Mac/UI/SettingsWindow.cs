// The settings window of the Mac: its frame, and the pieces that the pages in src/UI/SettingsPages.cs, BrainPage.cs and TextRows.cs are built from.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Suzul
{
    /// <summary>What a screen reader should hear by itself.</summary>
    static class ScreenReader { public static void Say(TextBlock t) { AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); } }
    /// <summary>A box that shows dots only.</summary>
    sealed class PasswordBox : TextBox { protected override Type StyleKeyOverride { get { return typeof(TextBox); } } public PasswordBox() { PasswordChar = '•'; Classes.Add("box"); } public string Password { get { return Text ?? ""; } } }
    static class StartupEntry
    {
        public static bool Exists { get { return Mac.sz_at_login() == 1; } }
        public static void Set(bool on) { string bad = Mac.SetAtLogin(on); if (bad != null) throw new InvalidOperationException(bad); }
    }

    public sealed partial class SettingsWindow
    {
        public static readonly string[] Pages = { "general", "voice", "mouse", "privacy", "claude", "memory", "about" }; static SettingsWindow open;
        readonly SettingsOptions options; internal readonly Grid Root; readonly StackPanel nav = new StackPanel(), host; readonly ScrollViewer scroll; readonly Border problem; readonly TextBlock problemText; readonly NavLine line = new NavLine(); readonly DispatcherTimer saveSoon, poll; Window window; string page = "general"; bool saving, asking; int fill;
        TextBlock stateText, countText; Ellipse stateDot; bool? connected; SuzulMark mark; TextBox programBox; internal CharacterPicker picker;

        public static void Show(SettingsOptions options, string page)
        {
            if (open == null) { open = new SettingsWindow(options); open.Create(); } open.Go(page); open.window.Show(); if (open.window.WindowState == WindowState.Minimized) open.window.WindowState = WindowState.Normal; Mac.sz_come_forward(); open.window.Activate();
        }

        internal SettingsWindow(SettingsOptions options)
        {
            this.options = options ?? new SettingsOptions(); host = new StackPanel { Margin = new Thickness(24, 24, 28, 28), MaxWidth = 680 }; scroll = new ScrollViewer { Content = host, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            problemText = Look.Text("", 14, 20, "Danger"); problem = new Border { Margin = new Thickness(24, 0, 28, 16), Padding = new Thickness(16, 10), CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Child = problemText, IsVisible = false }; problem.Paint(Border.BackgroundProperty, "Panel"); problem.Paint(Border.BorderBrushProperty, "Danger"); Grid.SetRow(problem, 1);
            line.HorizontalAlignment = HorizontalAlignment.Left; line.Width = 34; line.Height = 40 * Pages.Length; line.VerticalAlignment = VerticalAlignment.Top; var side = new Grid { Margin = new Thickness(16, 20, 0, 16), Children = { nav, line } }; var right = new Grid { RowDefinitions = new RowDefinitions("*,Auto"), Children = { scroll, problem } }; Grid.SetColumn(right, 1);
            Root = new Grid { ColumnDefinitions = new ColumnDefinitions("248,*"), Children = { side, right } }; Root.Paint(Panel.BackgroundProperty, "Page"); saveSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; saveSoon.Tick += delegate { saveSoon.Stop(); Save(); }; poll = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; poll.Tick += delegate { AskBrain(); }; FillNav();
        }
        void Create()
        {
            System.Windows.Point c = Mac.Cursor(); UiMonitor m = UiMonitor.At(UiNative.Monitors(), c); double w = 940, h = 680; if (m != null) { w = Math.Min(w, m.Work.Width - 24); h = Math.Min(h, m.Work.Height - 24); }
            window = new Window { Width = w, Height = h, MinWidth = Math.Min(720, w), MinHeight = Math.Min(400, h), Content = Root, WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = false }; window.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Escape || e.Key == Key.W && e.KeyModifiers == KeyModifiers.Meta) { e.Handled = true; window.Close(); } };
            window.Closed += delegate { StopWork(); if (picker != null) picker.Halt(); poll.Stop(); if (saveSoon.IsEnabled) { saveSoon.Stop(); Save(); } Theme.Changed -= OnTheme; Settings.Changed -= OnSettings; open = null; Mac.sz_give_back(); }; Theme.Changed += OnTheme; Settings.Changed += OnSettings; SetTitle();
        }
        void SetTitle() { if (window != null) window.Title = Settings.L("Süzül ayarları", "Süzül settings"); }
        void OnTheme() { Later(delegate { line.InvalidateVisual(); if (mark != null) mark.InvalidateVisual(); if (picker != null) picker.Repaint(); }); }
        void OnSettings() { if (!saving) Later(delegate { FillNav(); Go(page); }); }

        void FillNav()
        {
            string[] names = { L("Genel", "General"), L("Ses", "Voice"), L("Fare ve hız", "Mouse and speed"), L("Gizlilik ve güvenlik", "Privacy and safety"), L("Süzül'ün beyni", "Süzül's brain"), L("Hafıza", "Memory"), L("Hakkında", "About") }; nav.Children.Clear();
            for (int i = 0; i < names.Length; i++) { string to = Pages[i]; var b = new Button { Content = names[i], Height = 36, Margin = new Thickness(34, 2, 8, 2) }; b.Classes.Add("nav"); b.Click += delegate { Go(to); }; Look.Tag(b, "on", to == page); nav.Children.Add(b); } SetTitle();
        }
        internal void Go(string name)
        {
            int i = Array.IndexOf(Pages, name); if (i < 0) i = 0; bool turned = page != Pages[i]; page = Pages[i]; fill++; int at = turned ? -1 : Controls().FindIndex(c => c.IsKeyboardFocusWithin); for (int k = 0; k < nav.Children.Count; k++) Look.Tag((Control)nav.Children[k], "on", k == i); line.GoTo(20 + 40 * i, turned && window != null && window.IsVisible);
            host.Children.Clear(); stateText = null; stateDot = null; countText = null; mark = null; programBox = null; if (picker != null) picker.Halt(); picker = null; asking = false; poll.Stop(); if (turned) scroll.ScrollToHome(); TextBlock t = Look.Text((string)((Button)nav.Children[i]).Content, 28, 36, "Ink", true); t.Margin = new Thickness(0, 0, 0, 4); host.Children.Add(t);
            switch (page) { case "general": General(); break; case "voice": Voice(); break; case "mouse": Mouse(); break; case "privacy": Privacy(); break; case "claude": BrainPage(); break; case "memory": MemoryPage(); break; default: About(); break; }
            if (at >= 0) Later(delegate { List<Control> now = Controls(); if (now.Count > 0) now[Math.Min(at, now.Count - 1)].Focus(); });        // the page was built again under the hands of the user
        }
        /// <summary>What Tab reaches on the page, in its order.</summary>
        internal List<Control> Controls() { return host.GetVisualDescendants().OfType<Control>().Where(c => c is Button || c is TextBox || c is Slider).ToList(); }

        // ---- saving and trouble
        void Change(Action<Settings> how) { how(Settings.Current); saveSoon.Stop(); Save(); }
        void Save() { saving = true; try { Settings.Current.Save(); Problem(null); } catch (IOException x) { Problem(L("Kaydedilemedi: ", "Not saved: ") + x.Message); } catch (UnauthorizedAccessException x) { Problem(L("Kaydedilemedi: ", "Not saved: ") + x.Message); } finally { saving = false; } }
        void Problem(string text) { problem.IsVisible = !string.IsNullOrEmpty(text); problemText.Text = text ?? ""; }
        void Try(Action a) { try { a(); } catch (Exception x) { ErrorLog.Write("settings", x); Problem(x.Message); } }
        void Background(Action work, Action then) { ThreadPool.QueueUserWorkItem(delegate { Exception bad = null; try { work(); } catch (Exception x) { bad = x; } Later(delegate { if (bad != null) Problem(bad.Message); else then(); }); }); }

        // ---- what the pages need from this system
        static T Dress<T>(T x, string style) where T : Control
        {
            var t = x as TextBlock; if (t != null) { bool note = style == "Note"; t.FontSize = note ? 13 : 14; t.LineHeight = note ? 19 : 20; t.TextWrapping = TextWrapping.Wrap; t.FontWeight = style == "Label" ? FontWeight.SemiBold : FontWeight.Normal; t.Paint(TextBlock.ForegroundProperty, note ? "Soft" : "Ink"); t.Paint(TextBlock.FontFamilyProperty, "TextFont"); return x; }
            if (x is TextBox) { if (!x.Classes.Contains("box")) x.Classes.Add("box"); return x; } foreach (string k in new[] { "plain", "main", "link" }) x.Classes.Remove(k); x.Classes.Add(style == "LinkButton" ? "link" : style == "MainButton" ? "main" : "plain"); return x;
        }
        static void DressSlider(Slider s) { s.Classes.Add("glide"); }
        static void Red(Control c) { c.Paint(TemplatedControl.ForegroundProperty, "Danger"); }
        static void Seen(Control c, bool on) { c.IsVisible = on; }
        static string Of(TextBox t) { return t.Text ?? ""; }
        void Later(Action a) { Dispatcher.UIThread.Post(a); }
        static void WhenLeft(Control c, Action a) { c.LostFocus += delegate { a(); }; }
        static void OnlyDigits(TextBox t) { t.TextInput += delegate(object o, TextInputEventArgs e) { if (!(e.Text ?? "").All(char.IsDigit)) e.Handled = true; }; t.TextChanged += delegate { string s = Of(t), d = new string(s.Where(char.IsDigit).ToArray()); if (s != d) t.Text = d; }; }
        static void Tall(TextBox t, double most) { t.AcceptsReturn = true; t.TextWrapping = TextWrapping.Wrap; t.MaxHeight = most; }
        static PasswordBox SecretBox() { return new PasswordBox(); }
        async void PickFile(string kind, string ending, Action<string> then)
        {
            try { var l = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = false, FileTypeFilter = new[] { new FilePickerFileType(kind) { Patterns = new[] { "*" + ending } } } }); string f = l.Count == 0 ? null : l[0].TryGetLocalPath(); if (f != null) then(f); } catch (Exception x) { ErrorLog.Write("choose a file", x); Problem(x.Message); }
        }
        static string[] OpenKeys { get { return new[] { "⌃", "⌥", OpenKey.Letter.Length > 0 ? OpenKey.Letter : L("Boşluk", "Space") }; } }
        static string[] ListenKeys { get { return new[] { "⌃", "⌥", ListenKey.Letter.ToString() }; } }

        // ---- pieces
        static string L(string tr, string en) { return Settings.L(tr, en); }
        static TextBlock Text(string s, string style) { return Dress(new TextBlock { Text = s }, style); }
        StackPanel Group(string title)
        {
            if (title != null) { TextBlock t = Text(title, "Label"); t.Margin = new Thickness(2, 24, 0, 8); host.Children.Add(t); } var p = new StackPanel(); var b = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Child = p, Margin = new Thickness(0, title == null ? 12 : 0, 0, 0) }; b.Paint(Border.BackgroundProperty, "Panel"); b.Paint(Border.BorderBrushProperty, "Stroke"); host.Children.Add(b); return p;
        }
        static void Rule(StackPanel g) { g.Children.Add(new Border { Height = 1, Margin = new Thickness(16, 0, 16, 0) }.Paint(Border.BackgroundProperty, "Stroke")); }
        TextBlock Row(StackPanel g, string title, string note, Control control)
        {
            if (g.Children.Count > 0) Rule(g); var r = new Grid { Margin = new Thickness(16, 14, 16, 14), ColumnDefinitions = new ColumnDefinitions("*,Auto") }; var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(Text(title, "Label")); TextBlock n = null; if (note != null) { n = Text(note, "Note"); n.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(n); } r.Children.Add(t);
            if (control != null) { t.Margin = new Thickness(0, 0, 24, 0); control.VerticalAlignment = VerticalAlignment.Center; Grid.SetColumn(control, 1); r.Children.Add(control); if (string.IsNullOrEmpty(AutomationProperties.GetName(control)) && control is ToggleButton) { AutomationProperties.SetName(control, title); if (note != null) AutomationProperties.SetHelpText(control, note); } } g.Children.Add(r); return n;
        }
        Control Switch(bool on, Action<bool> set)
        {
            var c = new ToggleButton { IsChecked = on }; c.Classes.Add("switch"); bool undo = false; c.Click += delegate { if (undo) return; bool want = c.IsChecked == true; try { set(want); } catch (Exception x) { ErrorLog.Write("settings", x); undo = true; c.IsChecked = !want; undo = false; Problem(x.Message); } }; return c;
        }
        Button Plain(string text, Action a) { return Look.Make("plain", text, delegate { Try(a); }); }
        Button Main(string text, Action a) { return Look.Make("main", text, delegate { Try(a); }); }
        Control Segments(string[] values, string[] names, string now, Action<string> set)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; var b = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(2), Child = p }; b.Paint(Border.BorderBrushProperty, "Stroke");
            for (int i = 0; i < values.Length; i++) { string v = values[i]; var r = new Button { Content = names[i] }; r.Classes.Add("segment"); Look.Tag(r, "on", v == now); r.Click += delegate { foreach (Control o in p.Children) Look.Tag(o, "on", o == r); Try(delegate { set(v); }); }; p.Children.Add(r); } return b;
        }
        void Choice(StackPanel g, string group, string title, string note, bool on, Action a)
        {
            if (g.Children.Count > 0) Rule(g); var t = new StackPanel { Children = { Text(title, "Label") } }; TextBlock n = Text(note, "Note"); n.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(n); var ring = new Ellipse { Width = 18, Height = 18, StrokeThickness = 1.5, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) }; var dot = new Ellipse { Width = 8, Height = 8, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(5, 6, 0, 0) }; dot.Paint(Shape.FillProperty, "Knob");
            Action<bool> show = delegate(bool x) { ring.Paint(Shape.StrokeProperty, x ? "Fill" : "Soft"); if (x) ring.Paint(Shape.FillProperty, "Fill"); else ring.Fill = Brushes.Transparent; dot.IsVisible = x; }; show(on); Grid.SetColumn(t, 1); var r = new Button { Content = new Grid { ColumnDefinitions = new ColumnDefinitions("32,*"), Children = { ring, dot, t } }, Margin = new Thickness(4), Tag = show }; r.Classes.Add("choice"); r.Name = "c_" + group;
            AutomationProperties.SetName(r, title); AutomationProperties.SetHelpText(r, note); r.Click += delegate { foreach (Control o in g.Children) { var other = o as Button; if (other != null && other.Name == r.Name) ((Action<bool>)other.Tag)(other == r); } Try(a); }; g.Children.Add(r);
        }
        static Control KeysOf(params string[] keys)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; foreach (string k in keys) { TextBlock t = Look.Text(k, 12, 16, "Ink", true); t.HorizontalAlignment = HorizontalAlignment.Center; var b = new Border { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1, 1, 1, 2), Padding = new Thickness(8, 3), Margin = new Thickness(6, 0, 0, 0), MinWidth = 30, Child = t }; b.Paint(Border.BackgroundProperty, "Page"); b.Paint(Border.BorderBrushProperty, "Stroke"); p.Children.Add(b); } return p;
        }
        static Control State(bool on, string text) { var d = new Ellipse { Width = 10, Height = 10, StrokeThickness = 1.6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 8, 0) }; Dot(d, on); TextBlock t = Text(text, "Label"); AutomationProperties.SetLiveSetting(t, AutomationLiveSetting.Polite); return new StackPanel { Orientation = Orientation.Horizontal, Children = { d, t } }; }
        static void Dot(Ellipse d, bool on) { d.Paint(Shape.StrokeProperty, on ? "Air" : "Soft"); if (on) d.Paint(Shape.FillProperty, "Air"); else d.Fill = Brushes.Transparent; }
        static void Lines(StackPanel g, bool leaves, params string[] lines)
        {
            foreach (string s in lines) { if (s == null) continue; var i = new Avalonia.Controls.Shapes.Path { Data = Geometry.Parse(leaves ? "M 3,13 C 7,13 10,10 13,4 M 8,5.4 L 13,4 L 14.4,9" : "M 8,3.4 A 5,5 0 1 1 7.99,3.4 M 8,7.6 A 0.8,0.8 0 1 1 7.99,7.6"), StrokeThickness = 1.6, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 1, 0, 0) }; i.Paint(Shape.StrokeProperty, "Air"); TextBlock t = Text(s, "Body"); Grid.SetColumn(t, 1); g.Children.Add(new Grid { Margin = new Thickness(16, g.Children.Count == 0 ? 14 : 0, 16, 8), ColumnDefinitions = new ColumnDefinitions("28,*"), Children = { i, t } }); } ((Control)g.Children[g.Children.Count - 1]).Margin = new Thickness(16, 0, 16, 14);
        }
        static void Note(StackPanel g, string s) { Note(g, s, g.Children.Count == 0 ? 14 : 0); }
        static void Note(StackPanel g, string s, double top) { TextBlock t = Text(s, "Note"); t.Margin = new Thickness(16, top, 16, g.Children.Count == 0 && top == 14 ? 0 : 14); g.Children.Add(t); }
        void Loose(string s) { TextBlock t = Text(s, "Note"); t.Margin = new Thickness(2, 16, 16, 0); host.Children.Add(t); }
        static void Step(StackPanel g, int n, string s) { TextBlock t = Text(s, "Body"); Grid.SetColumn(t, 1); g.Children.Add(new Grid { Margin = new Thickness(16, n == 1 ? 16 : 4, 16, 4), ColumnDefinitions = new ColumnDefinitions("28,*"), Children = { Text(n.ToString(), "Label"), t } }); }
        Control Chip(string name)
        {
            TextBlock t = Text(name, "Body"); t.VerticalAlignment = VerticalAlignment.Center; t.Margin = new Thickness(10, 0, 2, 1); Button x = Look.Make("icon", Look.Close, delegate { Try(delegate { Change(delegate(Settings c) { c.BlockedPrograms = Without(c.BlockedPrograms, name); }); Go(page); programBox.Focus(); }); }); x.Width = x.Height = 26; Look.Name(x, string.Format(L("{0} engelini kaldır", "Unblock {0}"), name)); var b = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 8, 8), Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { t, x } } }; b.Paint(Border.BorderBrushProperty, "Soft"); return b;
        }
    }

    /// <summary>The line of air beside the names of the pages; the glider stands at the one that is open.</summary>
    sealed class NavLine : System.Windows.FrameworkElement
    {
        double at = 20, to = 20; bool moves; public NavLine() { IsHitTestVisible = false; }
        public void GoTo(double y, bool softly) { to = y; if (!softly || !Theme.Motion) { at = y; InvalidateVisual(); return; } if (moves) return; moves = true; System.Windows.Media.CompositionTarget.Rendering += Tick; }
        void Tick(object o, EventArgs e) { at += (to - at) * 0.22; if (Math.Abs(to - at) < 0.3) { at = to; moves = false; System.Windows.Media.CompositionTarget.Rendering -= Tick; } InvalidateVisual(); }
        protected override void OnRender(System.Windows.Media.DrawingContext dc)
        {
            double h = ActualHeight; if (h < 20) return; const int n = 90; var a = new System.Windows.Point[n + 1]; var b = new System.Windows.Point[n + 1]; for (int i = 0; i <= n; i++) { double u = i / (double)n, y = u * h, d = (y - at) / 24, x = 9 + 9 * Math.Exp(-d * d), w = 1.5 * GlideShape.Taper(u); a[i] = new System.Windows.Point(x - w, y); b[n - i] = new System.Windows.Point(x + w, y); }
            var g = new System.Windows.Media.StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(a[0], true, true); c.PolyLineTo(a, false, true); c.PolyLineTo(b, false, true); } dc.DrawGeometry(Theme.Current["Air"], null, g); dc.DrawEllipse(Theme.Current["Sun"], null, new System.Windows.Point(27, at), 3.8, 3.8);
        }
    }

    /// <summary>The choice of the character: four tiles, each with the character itself at work, and one sentence about it.</summary>
    sealed class CharacterPicker
    {
        public readonly StackPanel Root = new StackPanel(); readonly List<Button> tiles = new List<Button>(); readonly List<CharacterPreview> previews = new List<CharacterPreview>(); readonly TextBlock about = Look.Note(""); readonly UniformGrid grid = new UniformGrid { Columns = 4, Margin = new Thickness(-4, 0) }; readonly Stopwatch watch = new Stopwatch(); bool running; double last; int chosen;
        public CharacterPicker(string now, Action<string> choose)
        {
            chosen = Math.Max(0, Array.IndexOf(Character.Names, now)); for (int i = 0; i < Character.Names.Length; i++)
            {
                int me = i; string v = Character.Names[i]; var p = new CharacterPreview(v); previews.Add(p); TextBlock name = Look.Text(CharacterWords.Title(v), 13, 18, "Ink"); name.HorizontalAlignment = HorizontalAlignment.Center; name.Margin = new Thickness(0, 6, 0, 0); var t = new Button { Content = new StackPanel { Children = { p, name } }, Margin = new Thickness(4) }; t.Classes.Add("tile"); Look.Tag(t, "on", i == chosen); AutomationProperties.SetName(t, CharacterWords.Title(v)); AutomationProperties.SetHelpText(t, CharacterWords.About(v));
                t.Click += delegate { Look.Tag(tiles[chosen], "on", false); bool other = chosen != me; chosen = me; Look.Tag(t, "on", true); Tell(me); if (other) choose(v); Play(me); }; t.PointerEntered += delegate { Tell(me); previews[me].Again = true; Play(me); }; t.PointerExited += delegate { Tell(chosen); previews[me].Again = false; }; tiles.Add(t); grid.Children.Add(t);
            }
            about.Margin = new Thickness(0, 8, 0, 0); Tell(chosen); Root.Children.Add(grid); Root.Children.Add(about); Root.AttachedToVisualTree += delegate { if (!Theme.Motion) foreach (CharacterPreview p in previews) p.Still(); else { foreach (CharacterPreview p in previews) p.Play(); Start(); } }; Root.DetachedFromVisualTree += delegate { Halt(); };
        }
        void Tell(int i) { about.Text = CharacterWords.About(Character.Names[i]); }
        void Play(int i) { if (!Theme.Motion) return; previews[i].Play(); Start(); }
        void Start() { if (running) return; running = true; watch.Restart(); last = 0; System.Windows.Media.CompositionTarget.Rendering += Tick; }
        public void Halt() { if (!running) return; running = false; System.Windows.Media.CompositionTarget.Rendering -= Tick; }
        void Tick(object sender, EventArgs e) { double now = watch.Elapsed.TotalSeconds; if (now - last < 0.0135) return; bool more = false; foreach (CharacterPreview p in previews) if (p.Step(now - last)) more = true; last = now; if (!more) Halt(); }
        public void Repaint() { foreach (CharacterPreview p in previews) p.InvalidateVisual(); }
    }
}
