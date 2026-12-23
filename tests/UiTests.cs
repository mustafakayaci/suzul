// The parts of the interface that can be wrong without being seen: places, times, order, contrast. No window is shown.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Suzul
{
    public static class UiTests
    {
        public static void Run(Check c)
        {
            string language = Settings.Current.Language;
            try
            {
                Settings.Current.Language = "tr";
                Labels(c); Screens(c); Places(c); Questions(c); History(c); Model(c); Line(c); Scene(c); Colours(c); Programs(c); Speaking(c); Results(c); Hiding(c); Keys(c); Startup(c); Esc(c);
                // WPF elements need a single-threaded apartment; the runner may use another one.
                Exception bad = null; var t = new Thread(delegate() { try { Views(c); Spoken(c); Windows(c); } catch (Exception x) { bad = x; } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } });
                t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join();
                c.That(bad == null, "ui: views are built and drawn" + (bad == null ? "" : ": " + bad.Message));
            }
            finally { Settings.Current.Language = language; Theme.Force(null, null); }
        }

        static UiMonitor Screen(double x, double y, double w, double h, double scale) { return new UiMonitor { Device = "D" + x, Bounds = new Rect(x, y, w, h), Work = new Rect(x, y, w, h - 40 * scale), Scale = scale }; }
        static bool Near(double a, double b) { return Math.Abs(a - b) < 0.01; }

        static void Labels(Check c)
        {
            var random = new Random(7); int covered = 0, outside = 0, arrowCovered = 0;
            foreach (Rect s in new[] { new Rect(0, 0, 1920, 1040), new Rect(-2560, -300, 2560, 1400), new Rect(1920, 0, 1080, 1880) })
                for (int i = 0; i < 1500; i++)
                {
                    var size = new Size(60 + random.Next(340), 30 + random.Next(120)); double w = 4 + random.Next(600), h = 4 + random.Next(400);
                    var t = new Rect(s.X + random.NextDouble() * (s.Width - w), s.Y + random.NextDouble() * (s.Height - h), w, h);
                    Rect r = LabelPlacer.Beside(t, size, s, 8, null); if (LabelPlacer.Cuts(r, t)) covered++; if (!Rect.Inflate(s, 1, 1).Contains(r)) outside++;
                    Rect a = LabelPlacer.Away(t.TopLeft, size, s, 92, null); if (Rect.Inflate(a, 6, 6).Contains(t.TopLeft)) arrowCovered++; if (!Rect.Inflate(s, 1, 1).Contains(a)) outside++;
                }
            c.Equal(0, covered, "ui: a label never covers its target (4500 places)"); c.Equal(0, arrowCovered, "ui: an arrow label never covers its point"); c.Equal(0, outside, "ui: a label is always on the screen");
            var screen = new Rect(0, 0, 1000, 800); Rect whole = LabelPlacer.Beside(screen, new Size(200, 40), screen, 8, null); c.That(screen.Contains(whole) && whole.Top > 600, "ui: a target as big as the screen gets its label low inside");
            var target = new Rect(400, 400, 100, 40); Rect first = LabelPlacer.Beside(target, new Size(120, 30), screen, 8, null), second = LabelPlacer.Beside(target, new Size(120, 30), screen, 8, new[] { first }); c.That(!LabelPlacer.Cuts(first, second), "ui: two labels do not cover each other");
        }

        static void Screens(Check c)
        {
            UiMonitor a = Screen(0, 0, 1920, 1080, 1), b = Screen(-2560, -200, 2560, 1440, 1.5); var all = new List<UiMonitor> { a, b };
            c.That(UiMonitor.At(all, new Point(-1, 0)) == b && UiMonitor.At(all, new Point(0, 0)) == a, "ui: the screen edge belongs to one screen"); c.That(UiMonitor.At(all, new Point(5000, 5000)) == a, "ui: a point outside goes to the nearest screen");
            Point p = b.ToLocal(new Point(-2560 + 300, -200 + 150)); c.That(Near(p.X, 200) && Near(p.Y, 100), "ui: negative coordinates and 150 % map right"); Rect r = b.ToLocal(new Rect(-2560, -200, 2560, 1440)); c.That(Near(r.X, 0) && Near(r.Width, 1706.667) && Near(r.Height, 960), "ui: the whole screen maps to the whole window");
        }

        static void Places(Check c)
        {
            var size = new Size(720, 360); int wrong = 0;
            foreach (UiMonitor m in new[] { Screen(0, 0, 1920, 1080, 1), Screen(-2560, -200, 2560, 1440, 1.5), Screen(1920, 0, 1080, 1920, 1.25) })
                for (double fx = 0; fx <= 1; fx += 0.05) for (double fy = 0; fy <= 1; fy += 0.05) foreach (double card in new[] { BarPlace.RestWidth, 440.0, 620.0 })
                        {
                            Point a = BarPlace.Clamp(new Point(m.Work.X + fx * m.Work.Width, m.Work.Y + fy * m.Work.Height), m); bool down = BarPlace.GrowsDown(a, m, size.Height); Rect w = BarPlace.Window(a, m, size, down);
                            double x = w.X + w.Width / 2 + BarPlace.Shift(a, m, w, card) * m.Scale, half = card / 2 * m.Scale; if (x - half < m.Work.Left - 1 || x + half > m.Work.Right + 1 || w.Left < m.Bounds.Left - 1 || w.Right > m.Bounds.Right + 1) wrong++;
                            double line = down ? w.Top + (BarPlace.Pad + BarPlace.RestHeight / 2) * m.Scale : w.Bottom - (BarPlace.Pad + BarPlace.RestHeight / 2) * m.Scale; if (Math.Abs(line - a.Y) > 1.5) wrong++;
                        }
            c.Equal(0, wrong, "ui: every card size stays on its screen wherever the bar stands");
            foreach (UiMonitor m in new[] { Screen(0, 0, 1920, 1080, 1), Screen(-2560, -200, 2560, 1440, 1.5) }) foreach (bool top in new[] { true, false })
                {
                    Point a = BarPlace.Default(m, top); Rect w = BarPlace.Window(a, m, size, BarPlace.GrowsDown(a, m, size.Height)); double k = m.Scale;
                    c.That(BarPlace.Clamp(a, m) == a && Near(a.X, m.Work.X + m.Work.Width / 2) && BarPlace.GrowsDown(a, m, size.Height) == top, "ui: the bar stands in the middle and grows into the screen, top " + top);
                    c.That(top ? a.Y - BarPlace.RestHeight / 2 * k - m.Work.Top <= 8 * k : m.Work.Bottom - a.Y - BarPlace.RestHeight / 2 * k <= 13 * k, "ui: close to its edge, top " + top); c.That(top ? w.Bottom <= m.Work.Bottom : w.Top >= m.Work.Top, "ui: the grown bar fits, top " + top);
                }
            c.Equal("top", new Settings().BarAt, "ui: a new Süzül stands at the top");
            UiMonitor n = Screen(-2560, -200, 2560, 1440, 1.5); var at = new Point(-1000, 700); Point? back = BarPlace.Unpack(BarPlace.Pack(at, n), new[] { n }); c.That(back.HasValue && (back.Value - at).Length < 1, "ui: the place of the bar is remembered");
            c.That(!BarPlace.Unpack("{ broken", new[] { n }).HasValue && !BarPlace.Unpack("{\"screen\":\"other\",\"x\":0.5,\"y\":0.5}", new[] { n }).HasValue && !BarPlace.Unpack("null", new[] { n }).HasValue, "ui: a broken or foreign place is ignored");
        }

        static void Questions(Check c)
        {
            var q = new Question("?"); c.That(!q.Press(true, 5000), "ui: a question that is not shown yet cannot be answered"); q.Show(1000); c.That(!q.Press(true, 1399) && !q.Press(false, 1399) && !q.Answered, "ui: nothing counts in the first 400 ms"); c.That(q.Press(true, 1400) && q.Yes, "ui: yes counts after 400 ms"); q.Drop(); c.That(q.Yes, "ui: a given answer stays");
            var d = new Question("?"); d.Show(0); d.Drop(); c.That(d.Answered && !d.Yes && !d.Press(true, 9000), "ui: Esc is no at once, and final"); var l = new Question("?"); l.Show(0); c.That(Near(l.Left(30000), 0.5) && l.Left(60000) <= 0 && l.Left(90000) <= 0, "ui: a question ends after 60 s");
            var w = new Question("?"); w.Show(0); var t = new Thread(delegate() { Thread.Sleep(20); w.Press(true, 500); }); t.Start(); c.That(w.Wait(5000) && w.Yes, "ui: the waiting thread gets the answer"); t.Join();
        }

        static void History(Check c)
        {
            var h = new CommandHistory(); c.Equal(null, h.Up("x"), "ui: empty history"); h.Add("bir"); h.Add("iki"); h.Add("bir"); c.Equal("bir", h.Up("taslak"), "ui: Up gives the last command"); c.Equal("iki", h.Up(""), "ui: a repeated command is kept once"); c.Equal(null, h.Up(""), "ui: history has an end");
            c.Equal("bir", h.Down(), "ui: Down goes forward"); c.Equal("taslak", h.Down(), "ui: the draft comes back"); c.Equal(null, h.Down(), "ui: nothing after the draft"); for (int i = 0; i < 300; i++) h.Add("k" + i); int n = 0; while (h.Up("") != null) n++; c.Equal(100, n, "ui: history is limited");
        }

        static void Model(Check c)
        {
            var m = new BarModel { Touched = 0 }; c.Equal(BarForm.Open, m.Form(1000), "ui: the bar is open at first"); c.Equal(BarForm.Rest, m.Form(BarModel.RestAfterMs), "ui: then it rests"); m.Hover = true; c.Equal(BarForm.Open, m.Form(999999), "ui: the mouse opens it"); m.Hover = false;
            m.Kind = StatusKind.Working; c.Equal(BarForm.Open, m.Form(999999), "ui: it stays open while something runs"); m.Asked = new Question("?"); c.Equal(BarForm.Ask, m.Form(0), "ui: a question goes first"); m.Asked = null;
            m.Text = "Hesap Makinesi açılıyor"; m.Hear("dur"); c.Equal(StatusKind.Hearing, m.Kind, "ui: words are shown while speaking"); m.Hear(""); c.That(m.Kind == StatusKind.Working && m.Text == "Hesap Makinesi açılıyor", "ui: the running status comes back after the words"); m.Hear(""); c.Equal(StatusKind.Working, m.Kind, "ui: no words change nothing");
            m.Kind = StatusKind.Done; m.Text = "Tamam"; m.Touched = 0; m.Hover = true; c.That(!m.Expire(99999), "ui: a result under the mouse stays"); m.Hover = false; c.That(!m.Expire(1000) && m.Expire(9000) && m.Kind == StatusKind.Idle, "ui: a result goes away by itself"); m.Kind = StatusKind.Idle; m.Text = "Durduruldu"; m.Touched = 0; c.That(!m.ShowInput && m.Expire(9000) && m.Text == "", "ui: a remark goes away by itself");
            c.That(BarModel.StayMs(StatusKind.Error, "x") > BarModel.StayMs(StatusKind.Done, "x") && BarModel.StayMs(StatusKind.Done, new string('x', 80)) > BarModel.StayMs(StatusKind.Done, "x"), "ui: errors and long texts stay longer");
            string tail = BarModel.Tail("bir iki " + new string('a', 30) + " son sözler", 20); c.That(tail.StartsWith("… ") && tail.EndsWith("son sözler") && tail.Length <= 24, "ui: a long transcript shows its end"); m.Focused = true; m.Brain = false; c.That(m.OffersConnection && m.StripText != null, "ui: the way to connect Claude is offered"); m.Brain = true; c.That(m.StripText == null, "ui: and not when it is connected");
        }

        static void Line(Check c)
        {
            foreach (LineMood mood in Enum.GetValues(typeof(LineMood)))
            {
                var s = new GlideShape(); s.Mood = mood; s.Level = 0; int n = 0; bool outside = false; while (n < 600 && s.Step(1 / 60.0)) { n++; if (s.Dot < 0 || s.Dot > 1 || double.IsNaN(s.Y(0.4, 10))) outside = true; }
                bool runs = mood == LineMood.Think || mood == LineMood.Work; c.That(!outside && (runs ? n == 600 : n < 120), "ui: the line " + (runs ? "moves" : "comes to rest") + " in " + mood);
            }
            var b = new GlideShape(); double still = b.Y(0.3, 10);
            for (int act = 0; act < GlideShape.Acts; act++)
            {
                double way = 0; int n = 0; c.That(b.Play(act) && !b.Play(act), "ui: one act at a time"); while (n < 900 && b.Step(1 / 60.0)) { n++; way = Math.Max(way, Math.Abs(b.Dot - 0.75) * 10 + b.Hop * 3 + Math.Abs(b.Y(0.3, 10) - still)); }
                c.That(way > 0.9 && n < 330 && b.Flow == 0 && b.Hop < 0.01 && Math.Abs(b.Y(0.3, 10) - still) < 0.05 && Math.Abs(b.Dot - 0.75) < 0.01, "ui: act " + act + " moves and ends as it began, " + n + " frames");
            }
            b.Idle = true; int busy = 0; double least = 9, most = -9; for (int i = 0; i < 1200; i++) { if (b.Step(1 / 60.0)) busy++; least = Math.Min(least, b.Y(0.3, 10)); most = Math.Max(most, b.Y(0.3, 10)); }
            c.That(most - least > 0.3 && busy < 60, "ui: the waiting line sways without asking for full speed, " + busy); b.Idle = false; int still2 = 0; while (still2 < 600 && b.Step(1 / 60.0)) still2++; c.That(still2 < 200 && b.Flow == 0, "ui: asleep it lies still");
            b.Mood = LineMood.Work; for (int i = 0; i < 200; i++) b.Step(1 / 60.0); c.That(!b.Play(0) && b.Flow > 1, "ui: the air streams while something runs"); b.Mood = LineMood.Rest; int calm = 0; while (calm < 600 && b.Step(1 / 60.0)) calm++; c.That(calm < 180 && b.Flow == 0, "ui: and settles softly, " + calm + " frames");
            var v = new GlideShape { Mood = LineMood.Hear, Level = double.NaN }; v.Step(0.016); c.Equal(0.0, v.Level, "ui: a broken voice level is silence"); v.Level = 7; for (int i = 0; i < 60; i++) v.Step(1 / 60.0); double high = 0; for (double u = 0; u <= 1; u += 0.01) high = Math.Max(high, Math.Abs(v.Y(u, 10))); c.That(high > 4 && high < 16, "ui: a loud voice bends the line within its room"); v.Level = 0; int k = 0; while (v.Step(1 / 60.0) && k < 600) k++; c.That(k < 120, "ui: silence brings the line to rest");
            var g = new GlidePath(new Point(100, 500), new Point(700, 480)); c.That(g.At(0) == g.From && g.At(1) == g.To && g.At(0.5).Y < 470, "ui: the pointer glides over a slight curve"); c.That(GlidePath.Ease(0) == 0 && GlidePath.Ease(1) == 1 && GlidePath.Ease(0.5) == 0.5 && GlidePath.Ease(-3) == 0, "ui: with a soft start and landing"); var z = new GlidePath(new Point(5, 5), new Point(5, 5)); c.That(z.At(0.5) == z.From, "ui: a glide without a distance is harmless");
        }

        static void Scene(Check c)
        {
            Theme.Force(ThemeKind.Light, true); UiMonitor m = Screen(-2560, -200, 2560, 1440, 1.5); var s = new OverlayScene(); c.Equal(-1.0, s.Next(0), "ui: an empty scene needs nothing");
            var area = new Rect(-2000, 300, 200, 60); Mark b = s.Add(MarkKind.Box, area, "Buraya bas", 2000, m, Rect.Empty, 0); c.That(!LabelPlacer.Cuts(b.Card, area) && m.Work.Contains(b.Card), "ui: the box label lies beside the box"); c.Equal(0.0, s.Next(100), "ui: it draws while it appears"); double wait = s.Next(800); c.That(wait > 500 && wait < 2000, "ui: and sleeps while nothing moves"); c.That(s.Next(b.Life + 1) == -1, "ui: it goes away by itself");
            var bar = new Rect(-1600, 1080, 700, 90); Mark n = s.Add(MarkKind.Note, Rect.Empty, "Bir not", 3000, m, bar, 0); c.That(!LabelPlacer.Cuts(n.Card, bar) && m.Work.Contains(n.Card), "ui: a note keeps the bar free"); s.Add(MarkKind.Note, Rect.Empty, "Yeni not", 3000, m, bar, 10); c.Equal(1, s.Marks.Count, "ui: a new note replaces the old one"); for (int i = 0; i < 200; i++) s.Add(MarkKind.Ripple, new Rect(-2000, 100, 0, 0), null, 0, m, Rect.Empty, 20); c.That(s.Marks.Count <= 40, "ui: the number of drawings is limited"); s.Clear(); c.Equal(-1.0, s.Next(20), "ui: clear removes everything");
            s.Glide(new Point(-100, 0), new Point(-900, 400), 90, 0); c.Equal(0.0, s.Next(50), "ui: the pointer flies"); s.HidePointer(60); c.Equal(-1.0, s.Next(400), "ui: the pointer can be hidden"); Mark e = s.Add(MarkKind.Arrow, new Rect(-2559, -199, 0, 0), "Köşe", 1000, m, Rect.Empty, 0); c.That(m.Work.Contains(e.Card), "ui: an arrow into the corner keeps its label on the screen");
        }

        static void Colours(Check c)
        {
            foreach (ThemeKind k in new[] { ThemeKind.Light, ThemeKind.Dark })
            {
                Theme t = Theme.Make(k); double low = double.MaxValue; foreach (Color back in new[] { t.Page, t.Card, t.Panel, t.Hover }) foreach (Color ink in new[] { t.Ink, t.Soft, t.Danger }) low = Math.Min(low, Theme.Contrast(ink, back)); low = Math.Min(low, Math.Min(Theme.Contrast(t.OnPrimary, t.Primary), Theme.Contrast(Colors.White, t.Fill)));
                c.That(low >= 4.5, "ui: text contrast is at least 4.5 in " + k + " (" + low.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ")"); c.That(Theme.Contrast(t.Air, t.Card) >= 3 && Theme.Contrast(t.Focus, t.Card) >= 3, "ui: the line and the focus ring can be seen in " + k);
            }
            // Window, text, highlight and text on it, as in the four contrast themes of Windows 11.
            foreach (string[] h in new[] { new[] { "#202020", "#FFFFFF", "#8EE3F0", "#263B50" }, new[] { "#FFFAEF", "#3D3D3D", "#903909", "#FFF5E3" }, new[] { "#2D3236", "#FFFFFF", "#A1BFDE", "#212D3B" }, new[] { "#000000", "#FFFFFF", "#D6B4FD", "#2B2B2B" } })
            {
                Func<int, Color> at = delegate(int i) { return (Color)ColorConverter.ConvertFromString(h[i]); }; Theme t = Theme.Contrasting(at(0), at(1), at(2), at(3));
                c.That(Math.Min(Theme.Contrast(t.OnFill, t.Fill), Theme.Contrast(t.Knob, t.Fill)) >= 4.5, "ui: an active microphone and switch can be seen in high contrast " + h[2]); c.That(Theme.Contrast(t.Edge, t.Card) >= 3, "ui: the outline under the mouse can be seen in high contrast " + h[2]);
            }
        }

        static void Programs(Check c)
        {
            c.Equal("outlook", SettingsWindow.CleanProgram(" \"C:\\Office\\OUTLOOK.EXE\" "), "ui: a program name is cleaned"); c.Equal("", SettingsWindow.CleanProgram("  "), "ui: an empty program name stays empty"); var l = new List<string> { "a" }; c.That(SettingsWindow.With(l, "A").Count == 1 && SettingsWindow.With(l, "b").Count == 2 && l.Count == 1 && SettingsWindow.Without(l, "A").Count == 0, "ui: the blocked list has no doubles and is never changed in place");
        }

        static void Views(Check c)
        {
            int wrong = 0, drawn = 0;
            foreach (ThemeKind k in new[] { ThemeKind.Light, ThemeKind.Dark, ThemeKind.HighContrast }) foreach (string language in new[] { "tr", "en" })
                {
                    Theme.Force(k, false); Settings.Current.Language = language;
                    foreach (StatusKind s in Enum.GetValues(typeof(StatusKind)))
                    {
                        var v = new BarView(); v.Model.Kind = s; v.Model.Text = "Uzun bir durum cümlesi, iki satıra sığsın diye biraz daha uzatıldı ve burada bitti."; v.Model.Partial = v.Model.Text; v.Model.Focused = s == StatusKind.Thinking; if (s == StatusKind.Asking) { v.Model.Asked = new Question(string.Concat(v.Model.Text, " ", v.Model.Text)); v.Model.Asked.Show(0); }
                        v.Refresh(0, delegate { return 0; }, false); if (v.Target.Height > 312 || v.Target.Width > 660 || v.Target.Height < 40) wrong++; Draw(v.Root, 720, 360); drawn++;
                    }
                    foreach (string p in SettingsWindow.Pages) { var w = new SettingsWindow(new SettingsOptions { MemoryCount = delegate { return 3; }, ClearMemory = delegate { }, ResetCardPlaces = delegate { }, Routines = delegate { return new List<Routine> { new Routine { Name = "iş modu", Does = "Chrome ve Spotify'ı aç" } }; }, DeleteRoutine = delegate { } }); w.Go(p); Draw(w.Root, 720, 480); drawn++; }
                }
            c.Equal(0, wrong, "ui: every state fits into the window of the bar"); c.Equal(3 * 2 * (9 + 7), drawn, "ui: every state and page is drawn in both languages and three themes");

            Settings.Current.Language = "tr"; var taught = new List<Routine> { new Routine { Name = "iş modu", Does = "Chrome'u aç" }, new Routine { Name = "film modu", Does = "sesi kıs" } }; string gone = null;
            var r = new SettingsWindow(new SettingsOptions { Routines = delegate { return new List<Routine>(taught); }, DeleteRoutine = delegate(string x) { gone = x; taught.RemoveAll(delegate(Routine t) { return t.Name == x; }); } }); r.Go("memory");
            Func<Button> bin = delegate { return r.Controls().OfType<Button>().FirstOrDefault(delegate(Button x) { return AutomationProperties.GetName(x) == "Sil: film modu"; }); }; c.That(bin() != null, "ui: a command the user taught can be deleted in the settings"); bin().RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); c.That(gone == "film modu" && bin() == null, "ui: and is gone from the page");

            Theme.Force(ThemeKind.Light, false); Settings.Current.Language = "tr"; var b = new BarView(); string sent = null; bool? answer = null; b.Submitted += delegate(string x) { sent = x; }; b.Answered += delegate(bool x) { answer = x; };
            c.That(!b.Input.Focusable && !b.Mic.Focusable, "ui: the bar takes no keyboard focus until it is opened"); b.Keyboard(true); c.That(b.Input.Focusable, "ui: and accepts it then"); b.Input.Text = "merhaba"; c.That(b.Model.HasDraft, "ui: a draft is noticed");
            b.No.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); c.Equal(false, answer, "ui: the No button says no"); b.Yes.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); c.Equal(true, answer, "ui: the Yes button says yes"); c.Equal(null, sent, "ui: nothing was submitted by that");
        }

        // ---- what the bar does with words, results and keys ----------------------------------------------------------

        static void Speaking(Check c)
        {
            var m = new BarModel { MicOn = true }; m.Set(StatusKind.Working, "Dosyalar taşınıyor"); m.Hear("televizyondan gelen sözler"); c.That(m.Kind == StatusKind.Hearing && m.Running, "ui: talk in the room does not take Stop away"); m.Hear(""); c.That(m.Running && m.Text == "Dosyalar taşınıyor", "ui: and the running status comes back");
            m.Set(StatusKind.Done, "Bitti"); m.Set(StatusKind.Hearing, "Seni duyuyorum"); c.That(!m.Running && m.StatusText == "Seni duyuyorum", "ui: the first sound is answered before there are words"); m.Hear("aç"); c.Equal("aç", m.StatusText, "ui: then the words are shown"); m.Hear(""); c.Equal(StatusKind.Listening, m.Kind, "ui: after them it listens again");
            m.Set(StatusKind.Working, "x"); m.Hear("y"); m.SetMic(false, 0); c.That(m.Kind == StatusKind.Working && !m.MicOn, "ui: the microphone going off does not hide what runs"); m.Set(StatusKind.Idle, ""); m.SetMic(true, 5); c.Equal(StatusKind.Listening, m.Kind, "ui: the microphone going on is shown"); m.SetMic(false, 6); c.Equal(StatusKind.Idle, m.Kind, "ui: and going off");
            m.HasDraft = true; m.Hear("odadan"); c.That(m.ShowInput && m.StripText == "odadan", "ui: talk in the room leaves the text field where it is"); m.HasDraft = false; m.Focused = true; c.That(m.ShowInput, "ui: also when nothing is written yet");
        }

        static void Results(Check c)
        {
            var m = new BarModel { Brain = true }; m.Set(StatusKind.Done, "Saat 14.05 · 0,1 sn · burada"); c.Equal("Saat 14.05", m.StatusText, "ui: the message is shown without its details"); c.Equal("0,1 sn · burada", m.Detail, "ui: the details follow it"); m.Set(StatusKind.Error, "Olmadı · 2.0 s · Claude"); c.That(m.StatusText == "Olmadı" && m.Detail == "", "ui: a problem has no details");
            m.Set(StatusKind.Done, "A · B · C"); c.That(m.StatusText == "A · B · C" && m.Detail == "", "ui: dots in a message stay"); m.Set(StatusKind.Done, "A · B · 3 sn · Claude"); c.Equal("A · B", m.StatusText, "ui: also before details");
            m.Focused = true; m.Set(StatusKind.Error, new string('x', 90)); c.That(m.StripIsStatus && m.StripText.Length == 90 && m.HintText == "Ne yapayım?", "ui: with the keyboard in the bar a result stands above the field, not in it"); m.Set(StatusKind.Listening, "Dinliyorum"); c.That(m.StripText == null && m.HintText == "Dinliyorum", "ui: listening needs no second line");
            m.Brain = false; m.Set(StatusKind.Error, "Mikrofon açılamadı"); c.That(!m.OffersConnection, "ui: a microphone problem does not offer to connect Claude"); m.Set(StatusKind.Error, "Claude bağlı değil. Bağla"); m.Focused = false; c.That(m.OffersConnection, "ui: a message about Claude being away does");
        }

        static void Hiding(Check c)
        {
            var m = new BarModel { Touched = 0 }; c.That(!m.MayHide(100, false) && m.MayHide(9000, false), "ui: only a resting bar can be hidden"); m.Set(StatusKind.Listening, "Dinliyorum"); m.Touched = 9000; c.That(!m.MayHide(9000, false) && m.MayHide(9000, true), "ui: hands-free listening does not bring it back"); m.Hear("filmden"); c.That(m.MayHide(9000, true), "ui: nor does talk in a film");
            foreach (StatusKind k in new[] { StatusKind.Working, StatusKind.Error, StatusKind.Done }) { m.Set(k, "x"); c.That(!m.MayHide(9000, true), "ui: " + k + " does"); } m.Set(StatusKind.Idle, ""); m.Asked = new Question("?"); c.That(!m.MayHide(99999, true), "ui: a question does");
        }

        static void Keys(Check c)
        {
            char before = ListenKey.Letter; string tried = ""; Func<char, bool> free = delegate(char k) { tried += k; return true; };
            c.That(ListenKey.Choose(delegate { return false; }, free) && ListenKey.Letter == 'S', "ui: Ctrl+Alt+S listens"); c.That(ListenKey.Choose(delegate(char k) { return k == 'S'; }, free) && ListenKey.Text == "Ctrl+Alt+M" && tried == "SM", "ui: a letter that is written with AltGr is never taken");
            c.That(ListenKey.Choose(delegate { return false; }, delegate(char k) { return k == 'D'; }) && ListenKey.Letter == 'D', "ui: a key of another program is passed over"); c.That(!ListenKey.Choose(delegate { return false; }, delegate { return false; }), "ui: no free key is reported"); ListenKey.Letter = before; UiNative.WritesWithAltGr('S');
        }

        static void Startup(Check c)
        {
            const string exe = @"C:\x y\Suzul.exe"; Func<string, bool> all = delegate { return true; }, none = delegate { return false; }; string right = StartupEntry.Command(exe); c.Equal("\"" + exe + "\" --background", right, "ui: at sign-in the bar starts in the background");
            c.That(StartupEntry.Repaired(right, exe, all) == null && StartupEntry.Repaired(null, exe, all) == null, "ui: a right or missing start entry is left alone"); c.Equal(right, StartupEntry.Repaired("\"" + exe + "\"", exe, all), "ui: an entry without the argument is repaired"); c.Equal(right, StartupEntry.Repaired("\"C:\\old\\Suzul.exe\"", exe, none), "ui: and one of a moved program"); c.Equal(null, StartupEntry.Repaired("\"C:\\other\\Suzul.exe\"", exe, all), "ui: another copy keeps its entry");
            Size s = SettingsWindow.Fit(new UiMonitor { Work = new Rect(0, 0, 1366, 728), Scale = 1.25 }); c.That(s.Height * 1.25 <= 728 && s.Width == 940, "ui: the settings fit on a small screen"); c.Equal(new Size(940, 680), SettingsWindow.Fit(new UiMonitor { Work = new Rect(0, 0, 1920, 1032), Scale = 1 }), "ui: and have their usual size on a normal one");
        }

        // No hook is installed here: TakeKeys is false, and the events are handed in directly.
        static void Esc(Check c)
        {
            bool keys = Bar.TakeKeys; Bar.TakeKeys = false; int presses = 0, now = 1000, held = 0;
            using (var w = new EscWatch(delegate { presses++; }))
            {
                w.IsDown = delegate(int k) { return k == held; }; w.Ticks = delegate { return now; }; bool a = false, b = false; Action on = delegate { w.On = true; w.Sync(delegate { }); }, off = delegate { w.On = false; w.Sync(delegate { }); };
                w.Sync(delegate { a = w.Take(false, false); }); c.That(!a && presses == 0, "ui: Esc belongs to the other programs while nothing runs"); on();
                w.Sync(delegate { a = w.Take(false, true); }); c.That(!a && presses == 0, "ui: Alt+Esc is left to Windows"); foreach (int k in new[] { 0x10, 0x11, 0x5B, 0x5C }) { held = k; w.Sync(delegate { a = w.Take(false, false); b = w.Take(true, false); }); c.That(!a && !b && presses == 0, "ui: Esc with key " + k + " held is left to Windows"); } held = 0;
                w.Sync(delegate { a = w.Take(false, false); }); c.That(a && presses == 1, "ui: Esc stops"); now += 400; w.Sync(delegate { a = w.Take(false, false); }); c.That(a && presses == 1, "ui: a held Esc stops once"); off(); c.That(w.Holding, "ui: the hook stays until the key is up"); now += 30; w.Sync(delegate { a = w.Take(false, false); b = w.Take(true, false); }); c.That(a && b && presses == 1, "ui: repeats and the key-up reach nobody after the stop"); w.Sync(delegate { }); c.That(!w.Holding, "ui: then the hook goes");
                w.Sync(delegate { a = w.Take(false, false); b = w.Take(true, false); }); c.That(!a && !b, "ui: the next Esc is for the other programs"); on(); w.Sync(delegate { w.Take(false, false); }); now += EscWatch.SilentMs; w.Sync(delegate { a = w.Take(false, false); }); c.That(a && presses == 3, "ui: a lost key-up does not make the next Esc deaf");
                off(); now += EscWatch.SilentMs; int waited = 0; while (w.Holding && waited++ < 60) Thread.Sleep(50); c.That(!w.Holding, "ui: a lost key-up does not keep the hook");
            }
            Bar.TakeKeys = keys;
        }

        static void Spoken(Check c)
        {
            Theme.Force(ThemeKind.Light, false); Settings.Current.Language = "tr"; var heard = new List<string>(); ScreenReader.Heard = heard.Add;
            try
            {
                var v = new BarView(); v.Model.Brain = true; v.Model.Focused = true; Action show = delegate { v.Refresh(0, delegate { return 0; }, false); }; string text = "Claude bağlı değil. " + new string('a', 40) + " " + new string('b', 40);
                v.Model.Set(StatusKind.Error, text); show(); show(); c.That(heard.Count == 1 && heard[0] == text, "ui: a result is read aloud once while the keyboard is in the bar"); c.That(new System.Windows.Documents.TextRange(v.StripText.ContentStart, v.StripText.ContentEnd).Text == text && v.StripText.TextWrapping == TextWrapping.Wrap && v.Strip.Visibility == Visibility.Visible && v.InputHost.Visibility == Visibility.Visible, "ui: and shown whole above the field");
                v.Model.Set(StatusKind.Done, "Saat 14.05 · 0,1 sn · burada"); show(); v.Model.Set(StatusKind.Done, "Saat 14.05 · 0,1 sn · burada"); show(); c.That(heard.Count == 3 && heard[2] == "Saat 14.05", "ui: the same answer twice is read twice, without details"); var peer = new System.Windows.Automation.Peers.TextBlockAutomationPeer(v.StripText); c.Equal("Saat 14.05", peer.GetName(), "ui: a screen reader finds the message alone");
                v.Model.Focused = false; v.Model.Asked = new Question("Göndereyim mi?"); v.Model.Asked.Show(0); show(); show(); c.That(heard.Count == 4 && heard[3].StartsWith("Göndereyim mi?") && heard[3].Contains("Ctrl+Alt+Boşluk"), "ui: a question is read aloud with the way to answer"); c.Equal("Göndereyim mi?", System.Windows.Automation.AutomationProperties.GetHelpText(v.No), "ui: the No button knows its question");
                foreach (bool focus in new[] { false, true }) { var l = new BarView(); l.Model.Focused = focus; l.Model.Set(StatusKind.Error, "Claude " + string.Concat(System.Linq.Enumerable.Repeat("uzun uzun anlattı ", 120))); l.Refresh(0, delegate { return 0; }, false); c.That(l.Target.Height <= 312 && (focus ? l.StripText : l.Words).ToolTip != null, "ui: a very long message ends inside the bar and is whole under the mouse (" + l.Target.Height + ")"); }
            }
            finally { ScreenReader.Heard = null; }
        }

        sealed class FakeAssistant : IAssistant
        {
            public readonly List<string> Calls; public volatile bool IsBusy; public FakeAssistant(List<string> calls) { Calls = calls; }
            public void Submit(string words, InputSource source) { } public void Draft(string words, InputSource source) { } public void Stop(string reason) { lock (Calls) Calls.Add("assistant.Stop"); IsBusy = false; }
            public bool Busy { get { return IsBusy; } } public bool BrainConnected { get { return true; } } public IntentResult Preview(string words, InputSource source) { return new IntentResult(); } public string SpeechHint() { return ""; }
        }
        sealed class FakeVoice : IVoice
        {
            public readonly List<string> Calls; public volatile bool On; public FakeVoice(List<string> calls) { Calls = calls; }
            public bool Available { get { return true; } } public string Problem { get { return null; } } public bool Listening { get { return On; } }
            public void Start() { lock (Calls) Calls.Add("voice.Start"); On = true; } public void Stop() { lock (Calls) Calls.Add("voice.Stop"); On = false; } public void Dispose() { }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int message, IntPtr w, IntPtr l);

        static bool Until(Func<bool> done)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); while (!done()) { if (clock.ElapsedMilliseconds > 4000) return false; var f = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate { f.Continue = false; })); Dispatcher.PushFrame(f); Thread.Sleep(5); } return true;
        }

        // The real window of the bar, far outside every screen, without keys and without the focus.
        static void Windows(Check c)
        {
            bool keys = Bar.TakeKeys, free = Settings.Current.HandsFree; double scale = 1, work = 1032; Bar.TakeKeys = false; Theme.Force(ThemeKind.Light, false);
            UiNative.PretendMonitors = delegate { return new List<UiMonitor> { new UiMonitor { Device = "X", Bounds = new Rect(-20000, -20000, 1920, 1080), Work = new Rect(-20000, -20000, 1920, work), Scale = scale, Primary = true } }; };
            var calls = new List<string>(); var a = new FakeAssistant(calls); var v = new FakeVoice(calls);
            try
            {
                using (var bar = new Bar(delegate { return a; }, delegate { return v; }))
                {
                    BarView view = bar.View; BarModel m = view.Model; Action stop = delegate { view.Stop.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }; Func<string> all = delegate { lock (calls) return string.Join(" ", calls.ToArray()); };
                    v.On = true; bar.Status(StatusKind.Thinking, "Yazıya çeviriyorum"); Until(delegate { return m.Kind == StatusKind.Thinking; }); stop(); c.That(Until(delegate { return m.Text == "Durduruldu"; }) && all() == "voice.Stop assistant.Stop" && !v.On, "ui: Stop also ends words that are still being turned into text: " + all());
                    calls.Clear(); Settings.Current.HandsFree = true; v.On = true; bar.Status(StatusKind.Thinking, "Yazıya çeviriyorum"); Until(delegate { return m.Kind == StatusKind.Thinking; }); stop(); c.That(Until(delegate { return all().EndsWith("voice.Start"); }) && all() == "voice.Stop assistant.Stop voice.Start", "ui: hands-free drops the words and listens on: " + all());
                    calls.Clear(); a.IsBusy = true; bar.Status(StatusKind.Working, "Dosyalar taşınıyor"); bar.Partial("televizyondan"); Until(delegate { return m.Kind == StatusKind.Hearing; }); c.Equal(Visibility.Visible, view.Stop.Visibility, "ui: the Stop button stays while somebody talks"); stop(); c.That(Until(delegate { return all().Length > 0; }) && all() == "assistant.Stop" && v.On, "ui: stopping a command leaves hands-free listening alone: " + all());
                    calls.Clear(); bar.Status(StatusKind.Listening, "Dinliyorum"); Until(delegate { return m.Kind == StatusKind.Listening; }); view.Input.Text = "yarım kalan"; var esc = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("x") { WindowStyle = 0 }); view.Root.RaiseEvent(new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, esc, 0, System.Windows.Input.Key.Escape) { RoutedEvent = System.Windows.Input.Keyboard.PreviewKeyDownEvent }); esc.Dispose(); c.That(view.Input.Text == "" && all() == "", "ui: hands-free, Esc in the bar clears the draft"); Settings.Current.HandsFree = false; v.On = false;

                    m.Set(StatusKind.Idle, ""); m.SetMic(false, 0); bar.Show(); Until(delegate { return bar.ScreenRect.Width > 0; }); UiNative.RECT r; UiNative.GetWindowRect(bar.Handle, out r); c.That(r.Right - r.Left == 720 && r.Bottom - r.Top == 360, "ui: the window has its size at 100 %");
                    scale = 1.25; for (int i = 0; i < 3; i++) SendMessage(bar.Handle, UiNative.WM_DISPLAYCHANGE, IntPtr.Zero, IntPtr.Zero); c.That(Until(delegate { UiNative.GetWindowRect(bar.Handle, out r); return r.Right - r.Left == 900 && r.Bottom - r.Top == 450; }), "ui: and at 125 % after the scale changed: " + (r.Right - r.Left) + " x " + (r.Bottom - r.Top)); Settings.Current.BarAt = "bottom"; int upper = r.Top; bar.ResetPlace(); c.That(Until(delegate { UiNative.GetWindowRect(bar.Handle, out r); return r.Top > upper + 300; }), "ui: and goes to the bottom when the settings say so"); int low = r.Bottom; work = 1080; SendMessage(bar.Handle, UiNative.WM_SETTINGCHANGE, new IntPtr(UiNative.SPI_SETWORKAREA), IntPtr.Zero); c.That(Until(delegate { UiNative.GetWindowRect(bar.Handle, out r); return r.Bottom == low + 48; }), "ui: the bar follows a taskbar that moves"); Settings.Current.BarAt = "top";
                    bar.PutAway(); c.That(bar.ScreenRect.IsEmpty, "ui: a hidden bar takes no room"); bar.Status(StatusKind.Idle, ""); Until(delegate { return m.News > 0 && m.Kind == StatusKind.Idle; }); c.That(bar.ScreenRect.IsEmpty, "ui: nothing to say leaves it hidden"); bar.Status(StatusKind.Error, "Olmadı"); c.That(Until(delegate { return !bar.ScreenRect.IsEmpty; }), "ui: an error brings it back");

                    var place = new Rect(-20000, -20000, 1920, 1080); var film = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("film", 1920, 1080) { WindowStyle = unchecked((int)0x80000000), ExtendedWindowStyle = UiNative.WS_EX_NOACTIVATE | UiNative.WS_EX_TOOLWINDOW, PositionX = -20000, PositionY = -20000 }); UiMonitor screen = UiNative.Monitors()[0];
                    c.That(!UiNative.Covers(film.Handle, screen), "ui: a hidden window covers nothing"); UiNative.SetWindowPos(film.Handle, IntPtr.Zero, (int)place.X, (int)place.Y, (int)place.Width, (int)place.Height, UiNative.SWP_NOZORDER | UiNative.SWP_NOACTIVATE | UiNative.SWP_SHOWWINDOW); c.That(UiNative.Covers(film.Handle, screen), "ui: a film covers the screen");
                    bar.PutAway(); bar.Front = delegate { return film.Handle; }; Action look = delegate { SendMessage(bar.Handle, UiNative.WM_APPBAR, new IntPtr(UiNative.ABN_FULLSCREENAPP), new IntPtr(1)); }; bar.Show(); m.Set(StatusKind.Idle, ""); m.Touched = -99999; look(); c.That(Until(delegate { return bar.ScreenRect.IsEmpty; }), "ui: a resting bar leaves a film alone");
                    bar.Status(StatusKind.Working, "x"); c.That(Until(delegate { return !bar.ScreenRect.IsEmpty; }), "ui: work is shown over it"); bar.Status(StatusKind.Idle, ""); m.Touched = -99999; Until(delegate { return m.Kind == StatusKind.Idle; }); m.Touched = -99999; c.That(Until(delegate { return bar.ScreenRect.IsEmpty; }), "ui: then it goes again"); film.Dispose(); bar.Front = delegate { return IntPtr.Zero; }; c.That(Until(delegate { return !bar.ScreenRect.IsEmpty; }), "ui: and comes back when the film ends");
                }
                using (var tray = new Tray(delegate { }, delegate { }, null, delegate { }, delegate { })) { tray.Prepare(); c.Equal(false, tray.Menu.Items[2].Available, "ui: the tray offers to hide the bar only when it can"); tray.HideBar = delegate { }; tray.Prepare(); c.Equal(true, tray.Menu.Items[2].Available, "ui: and then it does"); Settings.Current.Language = "en"; Settings.Current.Save(); c.That(Until(delegate { return tray.TipText.EndsWith("not connected"); }), "ui: the tray icon follows the language"); }
            }
            finally { UiNative.PretendMonitors = null; Bar.TakeKeys = keys; Settings.Current.HandsFree = free; Settings.Current.Language = "tr"; }
        }

        static void Draw(FrameworkElement e, double w, double h) { e.Measure(new Size(w, h)); e.Arrange(new Rect(0, 0, w, h)); e.UpdateLayout(); new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32).Render(e); }
    }
}
