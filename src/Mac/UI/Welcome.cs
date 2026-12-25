// The first time on a Mac: macOS lets no program use others before the user has allowed it in the system settings. This window says what each permission is for, opens the right
// page and notices by itself when it is given.
using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace Suzul
{
    sealed class Welcome
    {
        sealed class Need { public string Title, Why; public Func<bool> Has; public Action Ask; public Ellipse Dot; public TextBlock State; public Button Press; public bool Asked; }
        readonly List<Need> needs = new List<Need>(); internal readonly Border Root; Window window; DispatcherTimer look; TextBlock again; bool saw; static Welcome open;
        static string L(string tr, string en) { return Settings.L(tr, en); }

        /// <summary>Shown as long as Süzül may not use other programs. True: it is on the screen.</summary>
        public static bool ShowWhenNeeded() { if (Mac.Trusted()) return false; Open(); return true; }
        public static void Open() { if (open == null) { open = new Welcome(); open.Create(); } open.window.Show(); Mac.sz_come_forward(); open.window.Activate(); }

        internal Welcome()
        {
            saw = Mac.MaySee();
            needs.Add(new Need { Title = L("Erişilebilirlik", "Accessibility"), Why = L("Gerekli. Süzül pencereleri tanımak, tıklamak ve yazmak için kullanır.", "Needed. Süzül uses it to know windows, to click and to type."), Has = delegate { return Mac.Trusted(); }, Ask = delegate { Mac.Trusted(true); Mac.sz_allow(1); } });
            needs.Add(new Need { Title = L("Ekran kaydı", "Screen recording"), Why = L("Düğmelerini söylemeyen programlarda yazıyı resimden okumak için. Süzül hiçbir şey kaydetmez.", "To read text from the picture in programs that do not tell about their buttons. Süzül records nothing."), Has = delegate { return Mac.MaySee(); }, Ask = delegate { Mac.MaySee(true); Mac.sz_allow(2); } });
            needs.Add(new Need { Title = L("Mikrofon", "Microphone"), Why = L("Konuşarak komut vermek istersen. Sesin bu bilgisayarda yazıya çevrilir.", "If you want to speak your commands. Your voice is turned into text on this PC."), Has = delegate { return Mac.sz_may_hear() == 1; }, Ask = delegate { if (Mac.sz_may_hear() < 0) System.Threading.ThreadPool.QueueUserWorkItem(delegate { Mac.AskHear(); }); else Mac.sz_allow(3); } });

            TextBlock title = Look.Text(L("Süzül'e izin ver", "Allow Süzül to help"), 26, 34, "Ink", true), about = Look.Text(L("macOS, bir programın başka programları kullanmasına ancak sen izin verince izin verir. Düğmeye bas, açılan sayfada Süzül'ün yanındaki anahtarı aç.", "macOS lets a program use other programs only when you allow it. Press the button, then switch Süzül on in the page that opens."), 14, 21, "Soft"); about.Margin = new Thickness(0, 6, 0, 14);
            var mark = new SuzulMark { Width = 60, Height = 60, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 14) }; var list = new StackPanel(); var box = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Child = list }; box.Paint(Border.BackgroundProperty, "Panel"); box.Paint(Border.BorderBrushProperty, "Stroke");
            foreach (Need one in needs)
            {
                Need n = one; if (list.Children.Count > 0) list.Children.Add(new Border { Height = 1, Margin = new Thickness(16, 0) }.Paint(Border.BackgroundProperty, "Stroke")); n.Dot = new Ellipse { Width = 10, Height = 10, StrokeThickness = 1.6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) }; n.State = Look.Text("", 14, 20, "Ink", true); AutomationProperties.SetLiveSetting(n.State, AutomationLiveSetting.Polite); n.Press = Look.Make("plain", L("İzin ver", "Allow it"), delegate { n.Asked = true; n.Ask(); }); AutomationProperties.SetName(n.Press, L("İzin ver", "Allow it") + ": " + n.Title);
                TextBlock name = Look.Text(n.Title, 14, 20, "Ink", true), why = Look.Note(n.Why); why.Margin = new Thickness(0, 2, 0, 0); var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { n.Dot, n.State, n.Press } }; Grid.SetColumn(right, 1); list.Children.Add(new Grid { Margin = new Thickness(16, 14), ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { new StackPanel { Margin = new Thickness(0, 0, 24, 0), Children = { name, why } }, right } });
            }
            again = Look.Note(L("Ekran kaydı izni, Süzül yeniden açılınca başlar.", "The permission for screen recording begins when Süzül is opened again.")); again.Margin = new Thickness(2, 12, 0, 0); again.IsVisible = false; Button done = Look.Make("main", L("Tamam", "Done"), delegate { if (window != null) window.Close(); }); done.HorizontalAlignment = HorizontalAlignment.Right; done.Margin = new Thickness(0, 18, 0, 0);
            Root = new Border { Padding = new Thickness(32, 28, 32, 24), Child = new StackPanel { Children = { mark, title, about, box, again, done } } }; Root.Paint(Border.BackgroundProperty, "Page"); Show();
        }
        void Show()
        {
            foreach (Need n in needs) { bool has = n.Has(); n.Dot.IsVisible = n.State.IsVisible = has; n.Press.IsVisible = !has; n.Dot.Paint(Shape.StrokeProperty, "Air"); n.Dot.Paint(Shape.FillProperty, "Air"); string t = has ? L("Verildi", "Allowed") : ""; if (n.State.Text != t) n.State.Text = t; } again.IsVisible = !saw && needs[1].Asked;
        }
        void Create()
        {
            window = new Window { Title = "Süzül", Width = 620, SizeToContent = SizeToContent.Height, CanResize = false, Content = Root, WindowStartupLocation = WindowStartupLocation.CenterScreen, ShowInTaskbar = false }; look = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; look.Tick += delegate { Show(); }; look.Start(); window.Closed += delegate { look.Stop(); open = null; Mac.sz_give_back(); };
        }
    }
}
