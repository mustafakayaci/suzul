// The interface of the Mac, drawn without a screen: every state of the bar, answers, drawings, the settings and the permission window, in all languages. With SUZUL_PICTURES the
// pictures are kept, to be looked at.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Simple;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Suzul
{
    static class MacLookTests
    {
        sealed class App : Application { public override void Initialize() { Styles.Add(new SimpleTheme()); foreach (var s in Look.Styles()) Styles.Add(s); Look.Apply(this); } }
        static Check c; static string folder; static ThemeKind kind; static string language;

        public static void Run(Check check)
        {
            c = check; folder = Environment.GetEnvironmentVariable("SUZUL_PICTURES"); if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder); else folder = null; Theme.Force(ThemeKind.Light, true); string was = Settings.Current.Language;
            AppBuilder.Configure<App>().UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
            try
            {
                foreach (var t in new[] { new KeyValuePair<string, ThemeKind>("tr", ThemeKind.Light), new KeyValuePair<string, ThemeKind>("de", ThemeKind.Dark), new KeyValuePair<string, ThemeKind>("zh", ThemeKind.Light), new KeyValuePair<string, ThemeKind>("en", ThemeKind.Dark) }) { language = Settings.Current.Language = t.Key; kind = t.Value; Theme.Force(kind, true); Look.Apply(Application.Current); Bars(); Cards(); Marks(); Pages(); Permission(); }
            }
            finally { Settings.Current.Language = was; }
        }

        static void Pump(int ms) { var w = Stopwatch.StartNew(); do { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Thread.Sleep(5); } while (w.ElapsedMilliseconds < ms); }
        /// <summary>Shows it in a window that nobody sees and counts the colours in the picture: a drawing that failed is one flat colour.</summary>
        static Window Shoot(Control what, double w, double h, string name, int ms = 60, Action first = null)
        {
            var win = new Window { Width = w, Height = h, Content = what, WindowDecorations = WindowDecorations.None, Background = new SolidColorBrush(Color.Parse(kind == ThemeKind.Dark ? "#2A3338" : "#C8D3D8")) }; if (first != null) first(); win.Show(); foreach (Visual v in win.GetVisualDescendants()) { var e = v as System.Windows.FrameworkElement; if (e != null) e.ShownOrHidden(); } Pump(ms);
            using (WriteableBitmap b = win.CaptureRenderedFrame())
            {
                c.That(b != null, name + ": there is a picture"); if (b == null) return win; using (var f = b.Lock()) { var seen = new HashSet<int>(); unsafe { int* p = (int*)f.Address; for (int y = 0; y < f.Size.Height; y += 3) for (int x = 0; x < f.Size.Width; x += 3) seen.Add(p[y * f.RowBytes / 4 + x]); } c.That(seen.Count > 12, name + ": something is drawn, " + seen.Count + " colours"); } if (folder != null) b.Save(Path.Combine(folder, "look-" + language + "-" + name + ".png"));
            }
            return win;
        }
        static void Done(Window w) { w.Content = null; w.Close(); }

        static void Bars()
        {
            int n = 0; foreach (Action<BarModel> set in new Action<BarModel>[] {
                m => { m.Touched = -100000; m.Brain = true; }, m => { m.Hover = true; }, m => { m.Focused = true; m.Brain = true; }, m => { m.Brain = m.MicOn = true; m.Kind = StatusKind.Hearing; m.Hear("masaüstündeki pdf dosyalarını faturalar klasörüne taşı"); }, m => { m.Brain = true; m.Set(StatusKind.Working, "Hesap Makinesi açılıyor"); m.Begin("type", 0); }, m => { m.Brain = true; m.Set(StatusKind.Done, "Ses %40 yapıldı · 0,2 sn · burada"); },
                m => { m.Brain = true; m.Asked = new Question("“Rapor.docx” Ahmet Yılmaz'a gönderilsin mi?"); m.Asked.Show(0); }, m => { m.Brain = true; m.Set(StatusKind.Error, "Bu pencerede “Gönder” adında bir düğme bulamadım. Pencerenin adını söylersen oraya bakarım."); } })
            {
                var v = new BarView(); v.Holder.VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top; Window w = Shoot(v.Root, BarView.Width, BarView.Height, "bar" + n, 160, delegate { v.Refresh(0, x => 0, false); set(v.Model); v.Keyboard(v.Model.Focused); v.Refresh(0, x => 0, false); }); v.Refresh(0, x => 0, false); Pump(20);
                System.Windows.Size z = v.Target; c.That(z.Height >= BarPlace.RestHeight && z.Height < 300, "bar " + n + ": its height, " + z); if (n > 0) foreach (Button b in v.Root.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible)) { Point? at = b.TranslatePoint(new Point(b.Bounds.Width, b.Bounds.Height), v.Card); c.That(at.HasValue && at.Value.X <= z.Width + 1 && at.Value.Y <= z.Height + 1, "bar " + n + ": a button inside of it, " + at); } Done(w); n++;
            }
        }

        static void Cards()
        {
            string[] t = { "İstanbul'da bugün **hava 14 derece**, akşama doğru yağmur var. Şemsiye almak iyi olur.", "Bu dosyada üç şey öne çıkıyor:\n\n- **Gelir** geçen aya göre arttı, en çok da `Online` satışlardan.\n- Kargo giderleri iki kat olmuş.\n\n1. Önce kargo firmasına sor.\n2. Sonra faturayı iste.", string.Join(" ", Enumerable.Repeat("Uzun bir cevap da kutuya sığar ve kaydırılır.", 60)) }; var m = new UiMonitor { Bounds = new System.Windows.Rect(0, 0, 1440, 900), Work = new System.Windows.Rect(0, 25, 1440, 800) };
            for (int i = 0; i < t.Length; i++)
            {
                var v = new AnswerView(); System.Windows.Size z = v.Set(t[i], m); c.That(z.Width >= AnswerPlace.Narrow && z.Width <= AnswerPlace.Wide && z.Height > 50 && z.Height <= AnswerPlace.Highest(m) + 1, "card " + i + ": its size, " + z); c.That(v.Page.Characters > 0 && v.HeightAt(9999) >= z.Height - 1, "card " + i + ": room for the text"); double most = v.HeightAt(1), last = 0; for (int k = 0; k <= v.Page.Characters; k += 7) { double h = v.HeightAt(k); if (h < last) most = -1; last = h; } c.That(most > 0, "card " + i + ": it only grows");
                v.Pose(new System.Windows.Rect(28, 58, z.Width, z.Height), 1, 0, i == 1 ? 120 : 99999, 1.2, i == 1 ? 1 : 0); v.ShowTools(i == 0 ? 1 : 0); Done(Shoot(v.Root, z.Width + 56, z.Height + 88, "card" + i));
            }
        }

        sealed class Scene : System.Windows.FrameworkElement { public OverlayScene S; public UiMonitor M; protected override void OnRender(System.Windows.Media.DrawingContext dc) { S.Draw(dc, M, 700); } }
        static void Marks()
        {
            var m = new UiMonitor { Bounds = new System.Windows.Rect(0, 0, 1000, 600), Work = new System.Windows.Rect(0, 25, 1000, 540) }; var s = new OverlayScene(); s.Glide(new System.Windows.Point(100, 500), new System.Windows.Point(520, 300), 300, 0); s.Add(MarkKind.Box, new System.Windows.Rect(80, 90, 180, 50), "Kaydet", 5000, m, System.Windows.Rect.Empty, 0); s.Add(MarkKind.Circle, new System.Windows.Rect(640, 110, 120, 60), "Burası", 5000, m, System.Windows.Rect.Empty, 0); s.Add(MarkKind.Note, System.Windows.Rect.Empty, "Önce üstteki menüden “Dosya”yı aç.", 5000, m, System.Windows.Rect.Empty, 0); s.Add(MarkKind.Arrow, new System.Windows.Rect(300, 420, 0, 0), "Ayarlar", 5000, m, System.Windows.Rect.Empty, 0);
            var l = new List<NumberBadge>(); for (int i = 0; i < 12; i++) l.Add(new NumberBadge { Number = i + 1, Element = new UiElement { Bounds = new System.Windows.Rect(420 + i % 4 * 60, 60 + i / 4 * 34, 40, 24), Name = "x", Kind = "button" } }); NumberPick.Place(l, p => m); s.Numbers.Show(l, 0); Done(Shoot(new Scene { S = s, M = m }, 1000, 600, "marks", 40));
        }

        static void Pages()
        {
            foreach (string p in SettingsWindow.Pages)
            {
                var w = new SettingsWindow(new SettingsOptions { MemoryCount = delegate { return 23; }, ClearMemory = delegate { }, BrainConnected = delegate { return true; }, ResetBarPlace = delegate { }, ResetCardPlaces = delegate { }, ProjectUrl = "x", LookForUpdate = delegate { return ""; }, Routines = delegate { return new List<Routine>(); }, AddRoutine = delegate { }, ShareRoutine = delegate { } }); w.Go(p); Window win = Shoot(w.Root, 940, 680, "settings-" + p, 80); int texts = 0;
                foreach (TextBlock t in w.Root.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && !string.IsNullOrEmpty(t.Text))) { texts++; c.That(!t.Text.Contains("Windows") && !System.Text.RegularExpressions.Regex.IsMatch(t.Text, @"\bPC\b"), language + " " + p + ": speaks of another system: " + t.Text); Point? a = t.TranslatePoint(new Point(0, 0), w.Root); c.That(a.HasValue && a.Value.X >= 0 && a.Value.X + t.Bounds.Width <= 940.5, language + " " + p + ": wider than the window: " + t.Text); }
                c.That(texts > 9, p + ": has " + texts + " texts"); Done(win);
            }
        }
        static void Permission() { var w = new Welcome(); Done(Shoot(w.Root, 620, 540, "permission")); }
    }
}
