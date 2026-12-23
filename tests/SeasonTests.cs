// The New Year hat: when it is worn, that it covers neither the eyes nor the words, comes to rest, and leaves no trace outside its time. No window is shown.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Suzul
{
    public static class SeasonTests
    {
        const double Frame = 1 / 60.0;
        public static void Run(Check c)
        {
            string was = Settings.Current.Hat; Func<DateTime> today = Season.Today;
            try
            {
                Dates(c); Stored(c); Connect(c); Exception bad = null;
                var t = new Thread(delegate() { try { Eyes(c); Hanging(c); Room(c); Row(c); Pictures(c); } catch (Exception x) { bad = x; } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } });
                t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); c.That(bad == null, "season: all of it can be drawn" + (bad == null ? "" : ": " + bad));
            }
            finally { Season.Today = today; Settings.Current.Hat = was; Settings.Current.Save(); Theme.Force(null, null); }
        }

        static void Dates(Check c)
        {
            foreach (string d in "2026-12-14 -|2026-12-15 +|2026-12-31 +|2027-01-01 +|2027-01-06 +|2027-01-07 -|2027-06-24 -|2026-11-20 -".Split('|')) { DateTime at = DateTime.ParseExact(d.Substring(0, 10), "yyyy-MM-dd", null).AddHours(23.9); Season.Today = delegate { return at; }; Settings.Current.Hat = "auto"; c.Equal(d.EndsWith("+"), Season.Hat, "season: the hat on " + d); }
            Settings.Current.Hat = "always"; c.That(Season.Hat, "season: always is always"); Season.Today = delegate { return new DateTime(2026, 12, 24); }; Settings.Current.Hat = "off"; c.That(!Season.Hat && Season.Lower(30) == 0, "season: off is off, also at Christmas");
        }

        static void Stored(Check c)
        {
            FieldInfo now = typeof(Settings).GetField("current", BindingFlags.NonPublic | BindingFlags.Static); string file = Path.Combine(Settings.Home, "settings.json");
            try { foreach (string[] p in new[] { new[] { "{\"Language\":\"tr\"}", "auto" }, new[] { "{\"Hat\":\"crown\"}", "auto" }, new[] { "{\"Hat\":null}", "auto" }, new[] { "{\"Hat\":\"off\"}", "off" }, new[] { "{\"Hat\":\"always\"}", "always" } }) { File.WriteAllText(file, p[0]); now.SetValue(null, null); c.Equal(p[1], Settings.Current.Hat, "season: settings " + p[0]); } }
            finally { File.Delete(file); now.SetValue(null, null); Settings.Current.Language = "tr"; }
        }

        /// <summary>One press to connect: the documented links, the text in them, and the way out when Claude is not there. Nothing is opened here.</summary>
        static void Connect(Check c)
        {
            Func<string, bool> handled = ConnectClaude.Handled; Action<string> open = ConnectClaude.Open, copy = ConnectClaude.Copy; var opened = new List<string>(); string copied = null;
            try
            {
                ConnectClaude.Open = delegate(string l) { opened.Add(l); }; ConnectClaude.Copy = delegate(string s) { copied = s; }; string text = ConnectClaude.Text();
                ConnectClaude.Handled = delegate { return true; }; string told = ConnectClaude.Press(text); c.That(opened.Count == 1 && opened[0].StartsWith("claude://code/new?q=") && Uri.UnescapeDataString(opened[0].Substring(20)) == text && copied == null, "connect: the Claude app opens with the text"); c.That(told.Contains("gönder"), "connect: and the user hears what is left to do: " + told);
                c.That(opened[0].Length < 2000 && opened[0].IndexOf(' ') < 0 && opened[0].IndexOf('"') < 0, "connect: the link is one that Windows takes: " + opened[0].Length); c.That(text.Contains("suzul-cli.exe\" brain") && text.Contains("RESTING"), "connect: the text names this program");
                ConnectClaude.Handled = delegate(string s) { return s == "claude-cli"; }; ConnectClaude.Press(text); c.That(opened.Count == 2 && opened[1].StartsWith("claude-cli://open?q="), "connect: else Claude Code in a terminal"); ConnectClaude.Handled = delegate { return false; }; told = ConnectClaude.Press(text); c.That(opened.Count == 2 && copied == text && told.Contains("kopyaladım"), "connect: else the text is copied, and it is said");
                copied = null; ConnectClaude.Handled = delegate { return true; }; ConnectClaude.Open = delegate { throw new System.ComponentModel.Win32Exception(5); }; ConnectClaude.Press(text); c.Equal(text, copied, "connect: a link that Windows refuses is no dead end");
                c.That(ConnectClaude.IsHandled("https") && !ConnectClaude.IsHandled("suzul-there-is-no-such-link"), "connect: Windows tells who opens a link");
                Settings.Current.Language = "en"; c.That(ConnectClaude.Text().StartsWith("Connect to Süzül") && ConnectClaude.AppLink(ConnectClaude.Text()).Length < 2000, "connect: in English too");
            }
            finally { Settings.Current.Language = "tr"; ConnectClaude.Handled = handled; ConnectClaude.Open = open; ConnectClaude.Copy = copy; }
        }

        static byte[] Pixels(Action<DrawingContext> paint, int w, int h, double scale)
        {
            var v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen()) paint(d); int a = (int)(w * scale), b = (int)(h * scale); var r = new RenderTargetBitmap(a, b, 96 * scale, 96 * scale, PixelFormats.Pbgra32); r.Render(v); var p = new byte[a * b * 4]; r.CopyPixels(p, a * 4, 0); return p;
        }

        /// <summary>However the tip swings and however low the roof is: the hat stays above the eyes, also when they look up.</summary>
        static void Eyes(Check c)
        {
            FieldInfo bend = typeof(SantaHat).GetField("bend", BindingFlags.NonPublic | BindingFlags.Instance); string wrong = ""; const int Scale = 4;
            foreach (ThemeKind k in new[] { ThemeKind.Dark, ThemeKind.Light, ThemeKind.HighContrast }) foreach (double r in new[] { 5.2, 6.4, 8 }) foreach (double roof in new[] { 1.3, 1.8, 3 }) foreach (double up in new[] { 0.0, 1 }) for (double a = -120; a <= 125; a += 35)
                            {
                                var hat = new SantaHat(); bend.SetValue(hat, a); Theme t = k == ThemeKind.HighContrast ? Theme.Contrasting(Colors.Black, Colors.White, Colors.Yellow, Colors.Black) : Theme.Make(k); byte[] p = Pixels(delegate(DrawingContext d) { d.PushTransform(new TranslateTransform(20, 20)); hat.Draw(d, t, r, r * roof, 1, up); d.Pop(); }, 40, 40, Scale);
                                double eyes = (up > 0 ? 0.64 : 0.36) * r, most = 0; for (int y = 0; y < 40 * Scale; y++) for (int x = 0; x < 40 * Scale; x++) { double dx = x / (double)Scale - 20, dy = y / (double)Scale - 20; int alpha = p[(y * 40 * Scale + x) * 4 + 3]; if (Math.Abs(dx) < 0.62 * r && dy > -eyes && dy < 0.5 * r && alpha > most) most = alpha; if (dy < -r * roof - 0.6 && alpha > 90) wrong += " over the roof at " + a + "/" + r + "/" + roof; }
                                if (most > 40) wrong += " " + k + " " + r + " " + roof + " " + a + " " + up;
                            }
            c.Equal("", wrong.Length > 300 ? wrong.Substring(0, 300) : wrong, "season: the hat never covers the eyes nor leaves its room");
        }

        static readonly GlideAct[] all = (GlideAct[])Enum.GetValues(typeof(GlideAct));
        static void Paint(Character w, Rect box, Theme t) { var v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen()) w.Draw(d, box, t); }

        static void Hanging(Check c)
        {
            Settings.Current.Hat = "always"; Theme t = Theme.Make(ThemeKind.Dark); var box = new Rect(10, 10, 166, 30); string wrong = "";
            foreach (string n in Character.Names)
            {
                Character w = Character.Make(n); w.Play(1); int i = 0; while (i < 900 && w.Step(Frame)) { Paint(w, box, t); i++; } if (i >= 300) wrong += " " + n + " swings on for " + i; for (int k = 0; k < 5; k++) if (w.Step(Frame)) wrong += " " + n + " starts again";
                w.Snow(); i = 0; while (i < 900 && w.Step(Frame)) { Paint(w, box, t); i++; } if (i * Frame > Snowfall.Seconds + 0.2 || i * Frame < 2) wrong += " " + n + " snows for " + i;
                w.Act = GlideAct.Done; for (i = 0; i < 200; i++) { w.Step(Frame); Paint(w, box, t); } w.Settle(); byte[] one = Pixels(delegate(DrawingContext d) { w.Draw(d, box, t); }, 190, 60, 1); w.Settle(); if (!one.SequenceEqual(Pixels(delegate(DrawingContext d) { w.Draw(d, box, t); }, 190, 60, 1))) wrong += " " + n + " moves without animations";
            }
            c.Equal("", wrong, "season: hat and snow come to rest by themselves");
            var line = new GlideLine { Pretend = true }; line.Choose("playful"); line.Hat = true; c.That(!line.Running, "season: a hat alone starts no clock without a window");
        }

        /// <summary>With the hat on nothing is drawn over the words above the line, on the pill not outside it.</summary>
        static void Room(Check c)
        {
            Settings.Current.Hat = "always"; string wrong = ""; const int Pad = 30; Theme t = Theme.Make(ThemeKind.Dark);
            foreach (string n in Character.Names) foreach (double h in new[] { 30.0, 36, 42 }) for (int k = 0; k < all.Length + Character.Plays; k++)
                    {
                        var box = new Rect(Pad, Pad, 166, h); Character who = Character.Make(n); if (k < all.Length) who.Act = all[k]; else { who.Play(k - all.Length); who.Snow(); } int w = 166 + 2 * Pad, high = (int)h + 2 * Pad;
                        byte[] p = Pixels(delegate(DrawingContext d) { for (int i = 0; i < 200; i++) { who.Level = 0.3; who.Left = 1 - i / 200.0; who.Step(Frame); Paint(who, box, t); if (i % 5 == 0) who.Draw(d, box, t); } }, w, high, 1);
                        int most = 0, top = h <= 31 ? 1 : 0; string where = ""; for (int y = 0; y < high; y++) for (int x = 0; x < w; x++) { if (y >= Pad - top && y < Pad + h && x >= Pad - 1 && x <= Pad + 166) continue; int a = p[(y * w + x) * 4 + 3]; if (a > most) { most = a; where = (x - Pad) + "," + (y - Pad); } }
                        if (most > 150) wrong += " " + n + " " + (k < all.Length ? all[k].ToString() : "play " + (k - all.Length)) + " " + h + " (" + where + ": " + most + ")";
                    }
            c.Equal("", wrong, "season: with the hat everything stays in its room");
        }

        static void Row(Check c)
        {
            Theme.Force(ThemeKind.Light, false); Settings.Current.Hat = "auto"; var w = new SettingsWindow(new SettingsOptions()); w.Go("general"); w.Root.Measure(new Size(924, 640)); w.Root.Arrange(new Rect(0, 0, 924, 640)); w.Root.UpdateLayout();
            List<RadioButton> on = w.Controls().OfType<RadioButton>().ToList(); RadioButton always = on.Find(delegate(RadioButton b) { return Equals(b.Content, "Her zaman"); }), tr = on.Find(delegate(RadioButton b) { return Equals(b.Content, "Türkçe"); }); c.That(always != null && always.IsChecked == false, "season: the settings have a row for the hat"); if (always == null) return;
            always.IsChecked = true; always.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); c.Equal("always", Settings.Current.Hat, "season: and a click changes it"); c.That(tr.IsChecked == true, "season: without clearing the choice of another row");
            w.Go("claude"); w.Root.UpdateLayout(); List<string> buttons = w.Controls().OfType<Button>().Select(delegate(Button b) { return Convert.ToString(b.Content); }).ToList(); c.That(buttons.Contains("Claude'u aç ve bağla") && buttons.Contains("Metni kopyala"), "connect: the settings offer it with one press");
        }

        static void Pictures(Check c)
        {
            Theme t = Theme.Make(ThemeKind.Dark); var box = new Rect(10, 10, 166, 30); Func<string, byte[]> shot = delegate(string hat) { Settings.Current.Hat = hat; Character w = Character.Make("ball"); return Pixels(delegate(DrawingContext d) { w.Draw(d, box, t); }, 190, 60, 1); }; byte[] plain = shot("off"), worn = shot("always"); int red = 0, was = 0;
            for (int i = 0; i < worn.Length; i += 4) { if (worn[i + 2] > 180 && worn[i + 1] < 110 && worn[i] < 110) red++; if (plain[i + 2] > 180 && plain[i + 1] < 110 && plain[i] < 110) was++; } c.That(was == 0 && red >= 6, "season: the plain ball on the pill wears it too, " + red + " red points");
        }
    }
}
