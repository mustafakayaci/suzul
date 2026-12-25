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
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Suzul
{
    /// <summary>What the settings window needs from the rest of the program. Everything is optional.</summary>
    public sealed class SettingsOptions
    {
        public Func<int> MemoryCount;
        public Action ClearMemory;
        public Func<bool> BrainConnected;
        public Func<IVoice> Voice;
        public Action ResetBarPlace, ResetCardPlaces;
        /// <summary>The bar stands where the user dragged it, not at one of the two places of the settings.</summary>
        public Func<bool> BarMoved = delegate { return false; };
        /// <summary>The commands the user taught.</summary>
        public Func<List<Routine>> Routines;
        public Action<string> DeleteRoutine;
        /// <summary>A taught command as a file for somebody else, and such a file as a command. They ask in the bar and answer on the card.</summary>
        public Action<string> ShareRoutine, AddRoutine;
        /// <summary>Words that speech recognition gets wrong.</summary>
        public NameBook Names;
        /// <summary>Texts the user keeps under a name.</summary>
        public SavedTexts Saved;
        /// <summary>Address of the source, help and bug reports. Without it the About page has no button for it.</summary>
        public string ProjectUrl;
        /// <summary>Asks GitHub for a newer version and answers in words. Takes a moment.</summary>
        public Func<string> LookForUpdate;
        /// <summary>The text the user pastes into Claude.</summary>
        public Func<string> ConnectText = ConnectClaude.Text;
    }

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

        // ---- pages -------------------------------------------------------------------------------------------------

        void General()
        {
            Settings s = Settings.Current; StackPanel g = Group(null);
            Row(g, L("Dil", "Language"), L("Süzül'ün yazdığı ve dinlediği dil.", "The language Süzül writes and listens in."), Segments(Tongue.All.Select(t => t.Code).ToArray(), Tongue.All.Select(t => t.Name).ToArray(), s.Language, delegate(string v) { Change(delegate(Settings c) { c.Language = v; }); FillNav(); Go(page); })); string reading = WindowsParts.NoReading; if (reading != null) Note(g, reading);
            bool start = s.StartWithWindows; string trouble = null; try { start = StartupEntry.Exists; } catch (SecurityException x) { trouble = x.Message; } catch (UnauthorizedAccessException x) { trouble = x.Message; } if (trouble != null) Problem(trouble);
            Row(g, L("Windows ile başlat", "Start with Windows"), L("Oturum açınca Süzül kendiliğinden gelir. Yalnızca senin hesabın için ayarlanır.", "Süzül opens when you sign in. Set for your account only."), Switch(start, delegate(bool on)
            {
                StartupEntry.Set(on); Change(delegate(Settings c) { c.StartWithWindows = on; });
            }));
            if (options.ResetBarPlace != null) Row(g, L("Çubuğun yeri", "Bar position"), L("Çubuğu sürükleyerek istediğin yere koyabilirsin.", "Drag the bar to wherever you like it."), Segments(new[] { "top", "bottom" }, new[] { L("Üstte", "Top"), L("Altta", "Bottom") }, options.BarMoved() ? "" : s.BarAt, delegate(string v) { Change(delegate(Settings c) { c.BarAt = v; }); options.ResetBarPlace(); }));
            StackPanel w = Group(L("Karakter", "Character")); Note(w, L("Süzül iş yaparken çizginin üstünde kim olsun?", "Who rides the line while Süzül works?"));
            picker = new CharacterPicker(s.Character, delegate(string v) { Try(delegate { Change(delegate(Settings c) { c.Character = v; }); }); }); picker.Root.Margin = new Thickness(16, 0, 16, 14); w.Children.Add(picker.Root);
            Row(w, L("Yılbaşı şapkası", "New Year hat"), L("Otomatikte 15 Aralık ile 6 Ocak arasında takar. Beklerken arada bir kar da yağar.", "On Automatic, it is worn from December 15 to January 6. Now and then a little snow falls while it waits."), Segments(new[] { "auto", "always", "off" }, new[] { L("Otomatik", "Automatic"), L("Her zaman", "Always"), L("Kapalı", "Off") }, s.Hat, delegate(string v) { Change(delegate(Settings c) { c.Hat = v; }); if (picker != null) picker.Repaint(); }));
            Row(w, L("Beklerken hareket etsin", "Move while waiting"), L("Boş kalınca çizgi hafifçe salınır, arada bir kıpırdar, bilgisayardan uzaklaşınca uyur. Windows animasyonları kapalıysa hiç kıpırdamaz.", "With nothing to do, the line sways a little, moves now and then, and sleeps when you are away. With Windows animations off, it never moves."), Switch(s.MoveWhileWaiting, delegate(bool on) { Change(delegate(Settings c) { c.MoveWhileWaiting = on; }); }));
            StackPanel a = Group(L("Cevaplar", "Answers"));
            Row(a, L("Cevapları kutuda göster", "Show answers on a card"), L("Süzül'ün söyledikleri ekranın önünde, işini en az kapatan yerde çıkar. Kapalıyken yalnızca çubukta görünür.", "What Süzül says appears on the screen, where it covers the least. When off, it appears only in the bar."), Switch(s.AnswerCard, delegate(bool on) { Change(delegate(Settings c) { c.AnswerCard = on; }); Go(page); }));
            if (s.AnswerCard)
            {
                Row(a, L("Ben kapatana kadar kalsın", "Keep it until I close it"), L("Kapalıyken okuma süresi dolunca kendiliğinden gider.", "When off, it closes after the time it takes to read."), Switch(s.AnswerStays, delegate(bool on) { Change(delegate(Settings c) { c.AnswerStays = on; }); }));
                if (options.ResetCardPlaces != null) Row(a, L("Kutunun yeri", "Card position"), L("Süzül yeri kendisi seçer. Kutuyu sürüklersen o programda yerini hatırlar.", "Süzül finds the place. Drag the card, and it remembers its place in that program."), Plain(L("Kendisi seçsin", "Let it choose"), delegate { Try(options.ResetCardPlaces); }));
            }
            StackPanel k = Group(L("Kısayollar", "Shortcuts"));
            Row(k, L("Çubuğu aç ve yaz", "Open the bar and type"), null, KeysOf(L("Ctrl", "Ctrl"), "Alt", L("Boşluk", "Space"))); Row(k, L("Dinlemeyi aç, kapat", "Start or stop listening"), null, KeysOf(L("Ctrl", "Ctrl"), "Alt", ListenKey.Letter.ToString())); Row(k, L("Çalışan işi durdur", "Stop what is running"), null, KeysOf("Esc")); Row(k, L("Önceki komutlar", "Earlier commands"), null, KeysOf(L("Yukarı", "Up"), L("Aşağı", "Down")));
        }

        void Voice()
        {
            Settings s = Settings.Current; IVoice v = options.Voice == null ? null : options.Voice(); bool ok = v != null && v.Available;
            StackPanel g = Group(null);
            Row(g, L("Konuşma tanıma", "Speech recognition"), ok ? L("Sesin bu bilgisayarda yazıya çevrilir. Ses kaydı saklanmaz ve hiçbir yere gönderilmez.", "Your voice is turned into text on this PC. The recording is not kept and not sent anywhere.") : (v == null || string.IsNullOrEmpty(v.Problem) ? L("Ses henüz hazır değil.", "Voice is not ready yet.") : v.Problem), State(ok, ok ? L("Hazır", "Ready") : L("Hazır değil", "Not ready")));
            Row(g, L("Eller serbest", "Hands-free"), L("Mikrofon açık kalır ve komuttan sonra yeniden dinler. Kapalıyken yalnızca sen isteyince dinler.", "The microphone stays on and listens again after each command. When off, it listens only when you ask."), Switch(s.HandsFree, delegate(bool on) { Change(delegate(Settings c) { c.HandsFree = on; }); Go(page); }));
            if (s.HandsFree) Row(g, L("Yalnızca adımı duyunca dinle", "Listen only for my name"), L("Eller serbestken yalnızca “Süzül” ile başlayan ya da biten cümleler komut olur. Diğerleri bilgisayarından çıkmaz. Küçük ses modeli adımı bazen kaçırabilir.", "In hands-free listening only sentences that begin or end with “Süzül” are commands. The others never leave your PC. The small speech model may sometimes miss the name."), Switch(s.WakeName, delegate(bool on) { Change(delegate(Settings c) { c.WakeName = on; }); }));
            Row(g, L("Açılışta dinle", "Listen when Süzül starts"), L("Süzül açılır açılmaz mikrofonu açar.", "The microphone is on from the beginning."), Switch(s.ListenOnStart, delegate(bool on) { Change(delegate(Settings c) { c.ListenOnStart = on; }); }));
            Row(g, L("Cevapları sesli oku", "Read replies aloud"), L("Okurken seni dinlemez. Esc ya da dinleme kısayolu susturur.", "It does not listen while it speaks. Esc or the listening key silences it."), Switch(s.SpeakReplies, delegate(bool on) { Change(delegate(Settings c) { c.SpeakReplies = on; }); })); string silent = WindowsParts.NoVoice; if (silent != null) Note(g, silent);
            Row(g, L("Zamanlayıcı sesi", "Timer sound"), L("Bir zamanlayıcının, hatırlatmanın ya da saatli komutun vakti gelince ve izlediği iş bitince yumuşak bir ses çalar.", "Plays a soft sound when a timer, reminder or planned command is due, and when something it watches is done."), Switch(s.TimerSound, delegate(bool on) { Change(delegate(Settings c) { c.TimerSound = on; }); }));
            NameRows();
            StackPanel m = Group(L("Gelişmiş", "Advanced")); bool own = !string.IsNullOrEmpty(s.Model);
            var b = new StackPanel { Orientation = Orientation.Horizontal }; b.Children.Add(Plain(L("Dosya seç", "Choose file"), PickModel)); if (own) { Button d = Plain(L("Varsayılan", "Default"), delegate { Change(delegate(Settings c) { c.Model = ""; }); Go(page); }); d.Margin = new Thickness(8, 0, 0, 0); b.Children.Add(d); }
            Row(m, L("Ses modeli", "Voice model"), own ? s.Model : L("Süzül ile gelen model kullanılıyor. Başka bir Whisper modelin varsa seçebilirsin.", "The model that comes with Süzül is used. You can choose another Whisper model."), b);
        }

        void PickModel()
        {
            var d = new OpenFileDialog { Filter = L("Whisper modeli", "Whisper model") + " (*.bin)|*.bin", CheckFileExists = true }; if (d.ShowDialog(window) != true) return;
            Change(delegate(Settings c) { c.Model = d.FileName; }); Go(page);
        }

        void Mouse()
        {
            Settings s = Settings.Current; StackPanel g = Group(L("Tıklama biçimi", "How it clicks"));
            Action<string> set = delegate(string v) { Change(delegate(Settings c) { c.Mouse = v; }); };
            Choice(g, "mouse", L("Gerçek fare", "Real pointer"), L("İşaretçi hedefe süzülür ve tıklar. Her programda çalışır. Sen fareyi oynatırsan durup bekler.", "The pointer glides to the target and clicks. Works in every program. It waits while you move the mouse."), s.Mouse == "real", delegate { set("real"); });
            Choice(g, "mouse", L("Sessiz", "Quiet"), L("Düğmelere Windows üzerinden basar, fareni yerinden oynatmaz. Bazı programlar bunu desteklemez.", "Presses buttons through Windows and leaves your pointer alone. Some programs do not support this."), s.Mouse != "real", delegate { set("quiet"); });
            StackPanel q = Group(L("Hız", "Speed"));
            var v2 = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Width = 60, TextAlignment = TextAlignment.Right }; v2.SetResourceReference(FrameworkElement.StyleProperty, "Label");
            var sl = new Slider { Minimum = 0, Maximum = 300, TickFrequency = 10, IsSnapToTickEnabled = true, SmallChange = 10, LargeChange = 50, Value = s.GlideMs, Width = 168 }; sl.SetResourceReference(FrameworkElement.StyleProperty, "GlideSlider"); Action show = delegate { v2.Text = (int)sl.Value + " ms"; }; show();
            sl.ValueChanged += delegate { show(); Settings.Current.GlideMs = (int)sl.Value; saveSoon.Stop(); saveSoon.Start(); };
            var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(sl); p.Children.Add(v2);
            Row(q, L("Süzülme süresi", "Glide time"), L("İşaretçinin hedefe varma süresi. 0 anında demektir.", "How long the pointer takes to reach its target. 0 means at once."), p); AutomationProperties.SetName(sl, L("Süzülme süresi", "Glide time"));
            Row(q, L("Program komutları", "Program commands"), L("Premiere, After Effects, Photoshop ve benzerlerinde “buradan kes” gibi komutları programın kendi kısayollarıyla hemen yapar. Kısayolları değiştirdiysen kapat, o zaman " + BrainNames.Within + " yapar.", "In Premiere, After Effects, Photoshop and others, commands such as “cut here” are done at once with the usual shortcuts. Turn it off if you changed your shortcuts; " + BrainNames.Within + " then does them."), Switch(s.ProgramCommands, delegate(bool on) { Change(delegate(Settings c) { c.ProgramCommands = on; }); }));
            Row(q, L("Erken düşünmeye başla", "Start thinking early"), L("Sen cümleyi bitirirken " + BrainNames.Within + " düşünmeye başlar. Vazgeçtiğin taslaklar da " + BrainNames.To + " gitmiş olabilir.", BrainNames.Now + " starts thinking while you finish the sentence. Drafts you give up may have reached " + BrainNames.Within + " already."), Switch(s.PrepareEarly, delegate(bool on) { Change(delegate(Settings c) { c.PrepareEarly = on; }); }));
        }

        void Privacy()
        {
            Settings s = Settings.Current;
            StackPanel a = Group(L("Süzül'ün beynine gidenler", "What goes to Süzül's brain"));
            string talk = !BrainNames.IsDirect(s.Brain) ? null : L("Son komutların (en çok 12) ve onlar için yapılan adımlar, söz birbirine bağlansın diye. On dakika sessizlikten sonra unutulur", "Your last commands (12 at most) and the steps done for them, so that you can refer back to them. Forgotten after ten quiet minutes");
            Lines(a, true, L("Bir komut " + BrainNames.To + " sorulduğunda: yazdığın ya da söylediğin sözler", "When a command needs " + BrainNames.Within + ": the words you typed or said"), L("Çalıştığın pencerenin adı, düğme ve alan adları", "The title of the window you work in, its button and field names"), L(BrainNames.Now + " ekrana bakmak isterse o pencerenin resmi", "A picture of that window, if " + BrainNames.Within + " asks to look"), L("Seçtiğin ya da resimden okuttuğun yazı, onunla ilgili bir komut verince", "Text you selected or had read from a picture, with a command about it"), L("Bana gösterdiğin bir işte takılırsam: o işin kalan adımları ve içindeki yazılar", "If I get stuck in a job you showed me: the steps that are left and the text in them"), talk);
            Note(a, BrainServices.WhereTo(s.Brain));
            StackPanel b = Group(L("Bu bilgisayarda kalanlar", "What stays on this PC"));
            Lines(b, false, L("Ses kaydın", "Your voice recording"), L("Parola alanları ve engellediğin programlar", "Password fields and the programs you block"), L("Hafıza ve ayarlar", "Memory and settings"), L("Kopyaladıkların ve öğrettiğin kelimeler", "What you copy and the words you taught"), L("ChatGPT girişin ve API anahtarların, Windows'un şifrelemesiyle. Her biri yalnızca ait olduğu hizmete gösterilir", "Your ChatGPT sign-in and API keys, encrypted by Windows. Each is only shown to the service it belongs to"));
            StackPanel r = Group(L("Ekran", "Screen"));
            Row(r, L("Ekrandaki yazıyı oku", "Read text on screen"), L("Düğmelerini Windows'a bildirmeyen programlarda yazılar resimden okunur. Okuma bu bilgisayarda yapılır, bulunan yazılar komutla birlikte " + BrainNames.To + " gidebilir.", "For programs that do not tell Windows about their buttons, text is read from the picture. This happens on this PC; the text found may go to " + BrainNames.Within + " with a command."), Switch(s.ReadPixels, delegate(bool on) { Change(delegate(Settings c) { c.ReadPixels = on; }); }));
            CopyRows();
            StackPanel q = Group(L("Güvenlik", "Safety"));
            Row(q, L("Önce sorar", "Asks first"), L("Gönderme, silme, ödeme, satın alma, yayınlama, kaldırma ve birden çok pencereyi kapatma.", "Sending, deleting, paying, buying, publishing, uninstalling, and closing more than one window."), null);
            Row(q, L("Hiç dokunmaz", "Never touches"), L("Parola alanları, komut pencereleri, kayıt defteri, parola yöneticileri, Windows Güvenliği ve Claude'un kendisi.", "Password fields, terminals, the registry editor, password managers, Windows Security, and Claude itself."), null);
            StackPanel p = Group(L("Engellenen programlar", "Blocked programs")); Note(p, L("Süzül bu programlara dokunmaz ve içlerini " + BrainNames.To + " göstermez. Program dosyasının adını yaz, örneğin outlook.", "Süzül does not touch these programs or show them to " + BrainNames.Within + ". Type the name of the program file, for example outlook."));
            var chips = new WrapPanel { Margin = new Thickness(16, 12, 16, 0) };
            foreach (string n in s.BlockedPrograms) chips.Children.Add(Chip(n)); if (s.BlockedPrograms.Count > 0) p.Children.Add(chips);
            var add = new DockPanel { Margin = new Thickness(16, 12, 16, 16) }; var box = new TextBox { MaxLength = 80 }; box.SetResourceReference(FrameworkElement.StyleProperty, "Field"); AutomationProperties.SetName(box, L("Program adı", "Program name"));
            Action go = delegate { string n = CleanProgram(box.Text); if (n.Length == 0) return; Change(delegate(Settings c) { c.BlockedPrograms = With(c.BlockedPrograms, n); }); Go(page); programBox.Focus(); }; programBox = box;
            Button ok = Plain(L("Engelle", "Block"), go); ok.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(ok, Dock.Right); add.Children.Add(ok); add.Children.Add(box); box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; go(); } }; p.Children.Add(add);
        }

        /// <summary>"C:\x\Outlook.EXE " and "outlook" are the same program.</summary>
        public static string CleanProgram(string s)
        {
            s = (s ?? "").Trim().Trim('"').Trim(); int i = s.LastIndexOfAny(new[] { '\\', '/' }); if (i >= 0) s = s.Substring(i + 1);
            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4); return s.Trim().ToLowerInvariant();
        }
        // A new list each time: other threads may be reading the old one.
        public static List<string> With(List<string> l, string n) { var r = new List<string>(l); if (!r.Exists(delegate(string x) { return string.Equals(x, n, StringComparison.OrdinalIgnoreCase); })) r.Add(n); return r; }
        public static List<string> Without(List<string> l, string n) { var r = new List<string>(l); r.RemoveAll(delegate(string x) { return string.Equals(x, n, StringComparison.OrdinalIgnoreCase); }); return r; }

        void Claude()
        {
            StackPanel g = Group(null); FrameworkElement st = State(false, ""); stateText = (TextBlock)((StackPanel)st).Children[1]; stateDot = (Ellipse)((StackPanel)st).Children[0];
            Row(g, L("Durum", "Status"), L("Kısa, bilinen komutlar Claude olmadan da çalışır. Geri kalanını Claude planlar.", "Short, known commands work without Claude. Claude plans everything else."), st); ShowBrain(connected ?? false, false); AskBrain(); if (options.BrainConnected != null) poll.Start();
            string text = options.ConnectText(); StackPanel h = Group(L("Bağlamak için", "To connect"));
            Step(h, 1, L("Düğmeye bas. Claude açılır, gereken metin kutuda hazır durur.", "Press the button. Claude opens with the text already in its box.")); Step(h, 2, L("Metni gönder. Bu son dokunuşu senin yerine kimse yapamaz. Claude klasör sorarsa istediğini seç, izin sorarsa onayla.", "Send the text. Only you can make this last press. If Claude asks for a folder, choose any; if it asks for permission, allow it.")); Step(h, 3, L("Burada “Bağlı” yazınca hazırsın. Komut vermediğinde Claude uyur ve üyeliğinden bir şey harcamaz. Claude açık kaldıkça bağlantı sürer.", "When this page says “Connected”, you are ready. While you say nothing, Claude sleeps and uses none of your plan. The connection lasts while Claude stays open."));
            var told = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 16, 12), Visibility = Visibility.Collapsed }; told.SetResourceReference(FrameworkElement.StyleProperty, "Note"); AutomationProperties.SetLiveSetting(told, AutomationLiveSetting.Polite); Action<string> tell = delegate(string s) { told.Text = s; told.Visibility = Visibility.Visible; ScreenReader.Say(told); };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 12, 16, 12) }; row.Children.Add(Main(L("Claude'u aç ve bağla", "Open Claude and connect"), delegate { tell(ConnectClaude.Press(text)); })); Button copy = Plain(L("Metni kopyala", "Copy the text"), delegate { ConnectClaude.Copy(text); tell(L("Kopyalandı. Claude'da yeni bir Code oturumuna yapıştırıp gönder.", "Copied. Paste it into a new Code session in Claude and send it.")); }); copy.Margin = new Thickness(8, 0, 0, 0); row.Children.Add(copy); h.Children.Add(row); h.Children.Add(told);
            var box = new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 16, 16), FontSize = 13 }; box.SetResourceReference(FrameworkElement.StyleProperty, "Field"); box.Padding = new Thickness(0, 8, 0, 8); AutomationProperties.SetName(box, L("Gönderilecek metin", "The text to send")); h.Children.Add(box);
            Loose(L("Süzül API anahtarı istemez ve parolanı görmez. Kendi Claude üyeliğinin kullanım sınırları geçerlidir.", "Süzül asks for no API key and never sees your password. The usage limits of your own Claude plan apply."));
        }

        void AskBrain()
        {
            if (options.BrainConnected == null) return; int f = fill;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool on = false; Exception bad = null; try { on = options.BrainConnected(); } catch (Exception x) { bad = x; }
                Root.Dispatcher.BeginInvoke(new Action(delegate { if (bad != null) { poll.Stop(); Problem(bad.Message); } else { connected = on; if (f == fill) ShowBrain(on, true); } }));
            });
        }
        void ShowBrain(bool on, bool tell) { if (stateText == null) return; string t = on ? L("Bağlı", "Connected") : L("Bağlı değil", "Not connected"); if (stateText.Text == t) return; stateText.Text = t; Dot(stateDot, on); if (tell) ScreenReader.Say(stateText); }

        void MemoryPage()
        {
            if (options.Routines != null) RoutineRows();
            SavedRows();
            StackPanel g = Group(L("Öğrenilen yollar", "Learned ways"));
            Row(g, L("Öğrenilenleri hatırla", "Remember what was learned"), L("" + BrainNames.Now + " ile bulunan ve sorunsuz biten yollar saklanır. Aynı komut bir sonraki sefer " + BrainNames.To + " sorulmadan, hemen çalışır.", "Ways that " + BrainNames.Within + " found and that worked are kept. The same command then runs at once, without asking " + BrainNames.Within + "."), Switch(Settings.Current.Memory, delegate(bool on) { Change(delegate(Settings c) { c.Memory = on; }); }));
            if (options.MemoryCount == null) return;
            var right = new StackPanel { Orientation = Orientation.Horizontal }; countText = Row(g, L("Kayıtlı komutlar", "Saved commands"), L("Sayılıyor", "Counting"), right); FillClear(right);
            Loose(L("Hafıza yalnızca bu bilgisayarda durur. İçinde komutların ve onlara ait adımlar vardır; yazdırdığın metinler de bu adımlarda geçebilir.", "Memory stays on this PC only. It holds your commands and their steps; text you had typed for you can be part of those steps.")); Count();
        }

        void RoutineRows()
        {
            StackPanel r = Group(L("Kendi komutların", "Your own commands")); List<Routine> all = options.Routines();
            Note(r, L("Yeni bir komut öğretmek için söyle: “iş modu dediğimde Chrome ve Spotify'ı aç”. Ya da “beni izle, öğren” de ve işi bir kez yap.", "To teach a new one, say: “when I say work mode, open Chrome and Spotify”. Or say “watch me and learn” and do it once."), 15);
            foreach (Routine one in all)
            {
                string name = one.Name; Button b = Plain(L("Sil", "Delete"), delegate { Try(delegate { options.DeleteRoutine(name); }); Go(page); }); AutomationProperties.SetName(b, L("Sil: ", "Delete: ") + name); if (options.ShareRoutine == null) { Row(r, name, one.Does, b); continue; }
                Button s = Plain(L("Paylaş", "Share"), delegate { options.ShareRoutine(name); }); AutomationProperties.SetName(s, L("Paylaş: ", "Share: ") + name); b.Margin = new Thickness(8, 0, 0, 0); var both = new StackPanel { Orientation = Orientation.Horizontal }; both.Children.Add(s); both.Children.Add(b); Row(r, name, one.Does, both);
            }
            if (options.AddRoutine != null) Row(r, L("Birinden gelen komut", "A command from somebody else"), L("Paylaş dediğinde bir komut masaüstüne dosya olur. Sana gelen dosyayı buradan ekle: önce bütün adımlarını görürsün.", "Share turns a command into a file on your desktop. Add a file that was sent to you here; you see all of its steps first."), Plain(L("Dosyadan ekle", "Add from a file"), delegate { var d = new OpenFileDialog { Filter = L("Süzül komutu", "Süzül command") + " (*" + JobSharing.Ending + ")|*" + JobSharing.Ending, CheckFileExists = true }; if (d.ShowDialog(window) == true) options.AddRoutine(d.FileName); }));
        }

        void FillClear(StackPanel right)
        {
            right.Children.Clear();
            if (options.ClearMemory == null) return;
            if (!asking) { right.Children.Add(Plain(L("Hepsini sil", "Delete all"), delegate { asking = true; FillClear(right); ((Button)right.Children[1]).Focus(); })); return; }
            Button yes = Plain(L("Evet, sil", "Yes, delete"), delegate { asking = false; FillClear(right); Background(options.ClearMemory, Count); }), no = Main(L("Vazgeç", "Cancel"), delegate { asking = false; FillClear(right); }); yes.SetResourceReference(Control.ForegroundProperty, "Danger"); no.Margin = new Thickness(8, 0, 0, 0); right.Children.Add(yes); right.Children.Add(no);
        }

        void Count() { int n = 0, f = fill; Background(delegate { n = options.MemoryCount(); }, delegate { if (f == fill && countText != null) countText.Text = n == 0 ? L("Henüz öğrenilmiş komut yok.", "Nothing learned yet.") : string.Format(n == 1 ? L("{0} komut öğrenildi.", "{0} command learned.") : L("{0} komut öğrenildi.", "{0} commands learned."), n); }); }

        void About()
        {
            StackPanel g = Group(null); var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 20, 20, 20) }; top.Children.Add(mark = new SuzulMark { Width = 72, Height = 72 });
            var t = new StackPanel { Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; TextBlock n = Text("Süzül", "Title"); n.FontSize = 24; n.LineHeight = 30; t.Children.Add(n); Version v = Assembly.GetExecutingAssembly().GetName().Version; t.Children.Add(Text(string.Format(L("Sürüm {0}", "Version {0}"), v.Major + "." + v.Minor + "." + v.Build), "Note")); top.Children.Add(t); g.Children.Add(top); Rule(g);
            Note(g, L("Süzülmek, kanat çırpmadan havada ilerlemektir. Süzül de bilgisayarda işini böyle yapsın diye yazıldı: sen söylersin, o sessizce götürür.", "In Turkish, süzül means glide: to move through the air without beating your wings. You say it, and it quietly carries it there."), 14);
            if (options.LookForUpdate != null && !string.IsNullOrEmpty(options.ProjectUrl))
            {
                StackPanel u = Group(L("Yeni sürümler", "New versions")); Row(u, L("Yeni sürümü haber ver", "Tell me about new versions"), L("Günde bir kez GitHub'daki sayfasına bakar, yenisi çıktıysa bir kez söyler. Senin ya da bilgisayarın hakkında bir şey göndermez. Kendiliğinden bir şey indirmez.", "Looks at its page on GitHub once a day and tells you once when there is a new one. It sends nothing about you or your PC, and downloads nothing by itself."), Switch(Settings.Current.TellUpdates, delegate(bool on) { Change(delegate(Settings c) { c.TellUpdates = on; }); }));
                TextBlock said = null; int f = fill; Button look = Plain(L("Şimdi bak", "Look now"), delegate { string s = null; said.Text = L("GitHub'a bakıyorum", "Looking at GitHub"); Background(delegate { s = options.LookForUpdate(); }, delegate { if (f == fill) { said.Text = s; ScreenReader.Say(said); } }); }); said = Row(u, L("Sende olan sürüm", "The version you have"), v.Major + "." + v.Minor + "." + v.Build, look); AutomationProperties.SetLiveSetting(said, AutomationLiveSetting.Polite);
            }
            StackPanel d = Group(null); Row(d, L("Verilerin", "Your data"), Settings.Home, Plain(L("Klasörü aç", "Open folder"), delegate { Process.Start(new ProcessStartInfo(Settings.Home) { UseShellExecute = true }); }));
            Row(d, L("Kaynak kodu", "Source code"), L("Süzül'ün bütün kodu herkese açıktır. Anthropic, OpenAI ya da Google ile bağlantılı değildir; Claude, ChatGPT ve Gemini onların markalarıdır.", "All of Süzül's code is public. It is not a product of Anthropic, OpenAI or Google; Claude, ChatGPT and Gemini are their trademarks."), string.IsNullOrEmpty(options.ProjectUrl) ? null : Plain(L("Sayfasını aç", "Open its page"), delegate { Process.Start(new ProcessStartInfo(options.ProjectUrl) { UseShellExecute = true }); }));
            Row(d, L("Lisans ve hata bildirimi", "License and bug reports"), L("Kişisel kullanıma ücretsiz, ticari kullanıma kapalı (PolyForm Noncommercial 1.0.0). Sorun bildirirken veri klasöründeki errors.log dosyası işe yarar; göndermeden önce içine bir göz at.", "Free for personal use, not for commercial use (PolyForm Noncommercial 1.0.0). The file errors.log in the data folder helps with bug reports; look through it before you send it."), null);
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
    }
}
