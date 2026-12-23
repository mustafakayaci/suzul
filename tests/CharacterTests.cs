// The four characters of the line: every act runs, begins and ends softly, stays in its room, comes to rest and is told by the right step. No window is shown.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Suzul
{
    public static class CharacterTests
    {
        public static void Run(Check c)
        {
            try
            {
                Steps(c); Stored(c); Exception bad = null;
                var t = new Thread(delegate() { try { foreach (string n in Character.Names) { Acts(c, n); Changes(c, n); Room(c, n); Ends(c, n); Calm(c, n); } Queue(c); Switching(c); Picker(c); Sleeping(c); } catch (Exception x) { bad = x; } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } });
                t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); c.That(bad == null, "character: all of it can be drawn" + (bad == null ? "" : ": " + bad));
            }
            finally { Theme.Force(null, null); }
        }

        static readonly Rect open = new Rect(20, 20, 166, 42); const double Frame = 1 / 60.0;
        static readonly GlideAct[] all = (GlideAct[])Enum.GetValues(typeof(GlideAct));
        static void Paint(Character w, Rect box, Theme t) { var v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen()) w.Draw(d, box, t); }
        static byte[] Pixels(Action<DrawingContext> paint, double w, double h, double scale)
        {
            var v = new DrawingVisual(); using (DrawingContext d = v.RenderOpen()) paint(d); int a = (int)Math.Ceiling(w * scale), b = (int)Math.Ceiling(h * scale); var r = new RenderTargetBitmap(a, b, 96 * scale, 96 * scale, PixelFormats.Pbgra32); r.Render(v); var p = new byte[a * b * 4]; r.CopyPixels(p, a * 4, 0); return p;
        }
        static int Differences(byte[] a, byte[] b) { int n = 0; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) n++; return n; }
        static bool Fine(Point p) { return !double.IsNaN(p.X) && !double.IsInfinity(p.X) && !double.IsInfinity(p.Y); }

        static void Steps(Check c)
        {
            Func<string, string> said = delegate(string plan) { return Hands.Kind(PlanParser.Parse(plan)[0]); };
            foreach (string[] p in new[] { new[] { "open: Paint", "open", "Open" }, new[] { "open: https://example.org", "web", "Web" }, new[] { "key: ctrl+s", "key", "Type" }, new[] { "key: volumeup x5", "volume", "Media" }, new[] { "key: mute", "volume", "Media" }, new[] { "key: playpause", "media", "Media" }, new[] { "click: Kaydet", "click", "Click" }, new[] { "scroll: down 5", "scroll", "Scroll" }, new[] { "drag: @1,1 > @9,9 > @20,5", "draw", "Draw" }, new[] { "drag: A > B", "drag", "Click" }, new[] { "type: merhaba", "type", "Type" }, new[] { "note: buraya bak", "note", "Draw" }, new[] { "close: Paint", "close", "Work" }, new[] { "arrange: Paint | Chrome", "arrange", "Work" } })
            { string word = said(p[0]); GlideAct? a = BarModel.ActOf(word); c.That(word == p[1] && a.HasValue && a.Value.ToString() == p[2], "character: \"" + p[0] + "\" is shown as " + p[2] + ", got " + word + " " + a); }
            foreach (string s in new[] { "wait", "say", "answer", "clear", "numbers", "", null, "something new" }) c.That(!BarModel.ActOf(s).HasValue, "character: \"" + s + "\" changes nothing");
            var m = new BarModel(); m.Begin("click", 0); c.Equal(GlideAct.Rest, m.Act, "character: a step alone wakes nobody"); m.Set(StatusKind.Working, "x"); c.Equal(GlideAct.Click, m.Act, "character: work shows its step"); m.Begin("wait", 0); c.Equal(GlideAct.Click, m.Act, "character: waiting keeps the picture"); m.Hear("dur"); c.Equal(GlideAct.Listen, m.Act, "character: words come first"); m.Hear(""); c.Equal(GlideAct.Click, m.Act, "character: then the step comes back");
            m.Set(StatusKind.Thinking, ""); c.Equal(GlideAct.Think, m.Act, "character: thinking ends the step"); m.Begin("look", 100); c.Equal(GlideAct.Look, m.Act, "character: a look at the screen is shown while Claude thinks"); c.That(!m.LookedEnough(500) && m.LookedEnough(100 + BarModel.LookMs) && m.Act == GlideAct.Think, "character: but not for ever"); m.Set(StatusKind.Working, ""); c.Equal(GlideAct.Work, m.Act, "character: work without a step is work");
            foreach (object[] k in new[] { new object[] { StatusKind.Done, GlideAct.Done }, new object[] { StatusKind.Warning, GlideAct.Warn }, new object[] { StatusKind.Error, GlideAct.Error }, new object[] { StatusKind.Idle, GlideAct.Rest }, new object[] { StatusKind.Listening, GlideAct.Listen } }) { m.Set((StatusKind)k[0], ""); c.Equal(k[1], m.Act, "character: " + k[0]); } m.Asked = new Question("?"); c.Equal(GlideAct.Ask, m.Act, "character: a question goes first");
        }

        static void Stored(Check c)
        {
            FieldInfo now = typeof(Settings).GetField("current", BindingFlags.NonPublic | BindingFlags.Static); string file = Path.Combine(Settings.Home, "settings.json");
            try
            {
                foreach (string[] p in new[] { new[] { "{\"Language\":\"tr\"}", "glider" }, new[] { "{\"Character\":\"dragon\"}", "glider" }, new[] { "{\"Character\":null}", "glider" }, new[] { "{\"Character\":\"playful\"}", "playful" }, new[] { "{\"Character\":\"ball\",\"MoveWhileWaiting\":false}", "ball" } })
                { File.WriteAllText(file, p[0]); now.SetValue(null, null); c.Equal(p[1], Settings.Current.Character, "character: settings " + p[0]); c.Equal(!p[0].Contains("false"), Settings.Current.MoveWhileWaiting, "character: moving while waiting in " + p[0]); }
                foreach (string n in Character.Names) c.Equal(n, Character.Make(n).Name, "character: " + n + " exists"); c.Equal("glider", Character.Make("dragon").Name, "character: an unknown one is the glider"); c.Equal("glider", Character.Make(null).Name, "character: also none");
            }
            finally { File.Delete(file); now.SetValue(null, null); }
        }

        static void Acts(Check c, string name)
        {
            Theme t = Theme.Make(ThemeKind.Dark); var wrong = new List<string>(); Character r = Character.Make(name); var plain = new GlideShape(); foreach (double h in new[] { 30.0, 36, 42 }) foreach (double scale in new[] { 1, 1.5 }) { var b = new Rect(10, 10, 166, h); if (Differences(Pixels(delegate(DrawingContext d) { r.Draw(d, b, t); }, 190, 70, scale), Pixels(delegate(DrawingContext d) { GlideLine.Draw(d, plain, b, 3.2, 3.8, t.Air, t.Sun); }, 190, 70, scale)) != 0) wrong.Add(h + " at " + scale); }
            c.Equal("", string.Join(", ", wrong.ToArray()), "character: at rest " + name + " is the line of always, to the pixel");
            foreach (GlideAct a in all)
            {
                Character w = Character.Make(name); w.Act = a; for (int i = 0; i < 600; i++) { w.Level = 0.5 + 0.5 * Math.Sin(i * 0.2); w.Left = 1 - i / 600.0; w.Step(Frame); if (i % 3 == 0) { Paint(w, open, t); if (!Fine(w.SeenAt)) { wrong.Add(a + " " + i); break; } } }
            }
            for (int p = 0; p < Character.Plays; p++) { Character w = Character.Make(name); c.That(w.Play(p) && !w.Play(p), "character: " + name + " does one small act at a time"); int n = 0; while (w.Step(Frame) && n < 400) { n++; Paint(w, open, t); if (!Fine(w.SeenAt)) wrong.Add("play " + p); } if (n > 330) wrong.Add("play " + p + " has no end"); if (!w.Plain) wrong.Add("play " + p + " leaves something"); }
            c.Equal("", string.Join(", ", wrong.ToArray()), "character: every act of " + name + " runs");
        }

        /// <summary>From every act to every other, early, in the middle or late (every pair in turn): the ball never jumps.</summary>
        static void Changes(Check c, string name)
        {
            if (name == "ball") return; Theme t = Theme.Make(ThemeKind.Dark); double worst = 0; string where = "";
            foreach (GlideAct a in all) foreach (GlideAct b in all) foreach (double at in new[] { 0.15, 0.5, 1.3 })
                    {
                        if (a == b || at != new[] { 0.15, 0.5, 1.3 }[((int)a + (int)b + name.Length) % 3]) continue; Character w = Character.Make(name); w.Act = a; double time = 0; Point last = new Point(double.NaN, 0); bool asked = false; int after = 0;
                        while (after < 32)
                        {
                            w.Step(Frame); time += Frame; if (!asked && time >= at) { w.Act = b; asked = true; } if (asked && w.Act == b) after++; else if (time < at - 0.04 || w.Holding && time < 0.85) { last.X = double.NaN; continue; }
                            Paint(w, open, t); Point p = w.SeenAt; if (double.IsNaN(p.Y)) continue; if (!double.IsNaN(last.X)) { double d = (p - last).Length; if (d > worst) { worst = d; where = a + " to " + b + " at " + at; } } last = p;
                        }
                    }
            c.That(worst <= 6, "character: " + name + " never jumps, at most " + worst.ToString("0.0") + " px in a sixtieth of a second (" + where + ")");
        }

        /// <summary>Nothing is drawn over the words above the line, nor beside or below it.</summary>
        static void Room(Check c, string name)
        {
            if (name == "ball") return; var wrong = new List<string>(); const int Pad = 30;
            foreach (ThemeKind kind in new[] { ThemeKind.Dark, ThemeKind.Light }) foreach (double width in new[] { 104.0, 166, 400 }) foreach (double h in new[] { 30.0, 36, 42, 52 })
                    {
                        if (kind == ThemeKind.Light ? width != 166 || h != 42 : width == 166 ? h == 30 : width == 104 ? h != 30 : h != 52) continue; Theme t = Theme.Make(kind); var box = new Rect(Pad, Pad, width, h); double w = width + 2 * Pad, high = h + 2 * Pad; int stride = (int)w * 4;
                        for (int k = 1; k < all.Length + Character.Plays; k++)
                        {
                            Character who = Character.Make(name); if (k < all.Length) who.Act = all[k]; else who.Play(k - all.Length); string what = k < all.Length ? all[k].ToString() : "play " + (k - all.Length);
                            // All pictures of the act on one sheet: a single stray drop shows.
                            byte[] p = Pixels(delegate(DrawingContext d) { for (int i = 0; i < 240; i++) { who.Level = 0.5 + 0.5 * Math.Sin(i * 0.31); who.Left = 1 - i / 240.0; who.Step(Frame); if (i % 5 == 0) who.Draw(d, box, t); } }, w, high, 1);
                            int top = h <= 31 ? 1 : 0; double most = 0; string side = ""; for (int y = 0; y < (int)high; y++) for (int x = 0; x < (int)w; x++) { bool inside = x >= Pad - 1 && x <= Pad + width && y >= Pad - top && y < Pad + h; if (inside) continue; int alpha = p[y * stride + x * 4 + 3]; if (alpha > most) { most = alpha; side = (x - Pad) + "," + (y - Pad); } }
                            if (most > 60) wrong.Add(what + " " + width + "x" + h + " (" + side + ": " + most + ")");
                        }
                    }
            c.Equal("", string.Join("; ", wrong.ToArray()), "character: " + name + " stays in its room");
        }

        static void Ends(Check c, string name)
        {
            foreach (object[] k in new[] { new object[] { GlideAct.Rest, 0.2 }, new object[] { GlideAct.Done, 2.45 }, new object[] { GlideAct.Warn, 6.1 }, new object[] { GlideAct.Error, 6.1 }, new object[] { GlideAct.Ask, 8.1 }, new object[] { GlideAct.Listen, 6.5 }, new object[] { GlideAct.Sleep, 30.1 } })
            { Character w = Character.Make(name); w.Act = (GlideAct)k[0]; int n = 0; while (n < 2400 && w.Step(Frame)) n++; c.That(n * Frame <= (double)k[1], "character: " + name + " lies still after " + k[0] + ", " + (n * Frame).ToString("0.0") + " s"); c.That(!w.Step(Frame), "character: and stays so"); }
            Character d = Character.Make(name); if (name != "ball") { d.Act = GlideAct.Done; for (int i = 0; i < 150; i++) d.Step(Frame); Theme t = Theme.Make(ThemeKind.Dark); c.Equal(0, Differences(Pixels(delegate(DrawingContext x) { d.Draw(x, open, t); }, 206, 82, 1), Pixels(delegate(DrawingContext x) { GlideLine.Draw(x, new GlideShape(), open, 3.2, 3.8, t.Air, t.Sun); }, 206, 82, 1)), "character: when it is done " + name + " is the plain ball again"); }
        }

        static void Calm(Check c, string name)
        {
            Theme t = Theme.Contrasting(Colors.Black, Colors.White, Colors.Yellow, Colors.Black); byte[] warn = null; var moved = new List<string>(); var same = new List<string>(); byte[] rest = null;
            foreach (GlideAct a in all)
            {
                Character w = Character.Make(name); w.Act = a; w.Settle(); Func<byte[]> shot = delegate { return Pixels(delegate(DrawingContext x) { w.Draw(x, open, t); }, 206, 82, 1); }; byte[] one = shot(); w.Settle(); byte[] two = shot(); if (Differences(one, two) != 0) moved.Add(a.ToString()); if (a == GlideAct.Rest) rest = one; else if (name != "ball" && Differences(one, rest) < 40) same.Add(a.ToString());
                if (a == GlideAct.Warn) warn = one; if (a == GlideAct.Error) c.That(Differences(warn, one) > 60, "character: a warning and an error of " + name + " differ without colours");
            }
            // The still picture follows the size of the line: chosen on the open bar, shown on the pill.
            var pill = new Rect(20, 20, 120, 30); foreach (GlideAct a in all)
            {
                Character fresh = Character.Make(name), other = Character.Make(name); foreach (Character w in new[] { fresh, other }) w.Act = a; Paint(fresh, pill, t); fresh.Settle(); other.Settle(); Paint(other, open, t);
                if (Differences(Pixels(delegate(DrawingContext x) { other.Draw(x, pill, t); }, 206, 82, 1), Pixels(delegate(DrawingContext x) { fresh.Draw(x, pill, t); }, 206, 82, 1)) != 0) moved.Add(a + " in another size");
            }
            c.Equal("", string.Join(", ", moved.ToArray()), "character: without animations " + name + " does not move"); c.Equal("", string.Join(", ", same.ToArray()), "character: and still shows every act");
        }

        static void Queue(Check c)
        {
            var w = new CharacterGlider(); w.Act = GlideAct.Open; w.Step(Frame); w.Act = GlideAct.Click; w.Act = GlideAct.Type; w.Act = GlideAct.Scroll; double t = Frame; while (w.Act == GlideAct.Open && t < 3) { w.Step(Frame); t += Frame; } c.That(w.Act == GlideAct.Scroll && t >= 0.89 && t < 1, "character: quick steps collapse to the last one after " + t.ToString("0.00") + " s");
            w.Act = GlideAct.Click; w.Act = GlideAct.Done; c.Equal(GlideAct.Scroll, w.Act, "character: Done lets the step be seen"); for (int i = 0; i < 60; i++) w.Step(Frame); c.Equal(GlideAct.Done, w.Act, "character: and drops the ones that waited"); foreach (GlideAct now in new[] { GlideAct.Listen, GlideAct.Ask, GlideAct.Error, GlideAct.Rest }) { w.Act = GlideAct.Type; w.Step(Frame); w.Act = now; c.Equal(now, w.Act, "character: " + now + " never waits"); }
            var line = new GlideLine(); line.Choose("minimal"); line.Show(LineMood.Work, GlideAct.Type); line.Caret = 0.3; c.That(line.Character.Name == "minimal" && line.Character.Act == GlideAct.Type && line.Shape.Caret == 0.3, "character: the line passes on what it is told");
        }

        static void Switching(Check c)
        {
            Theme.Force(ThemeKind.Dark, true); double worst = 0; string where = ""; int never = 0;
            foreach (string from in Character.Names) foreach (string to in Character.Names) foreach (GlideAct a in new[] { GlideAct.Rest, GlideAct.Type, GlideAct.Think, GlideAct.Listen })
                    {
                        if (from == to) continue; var line = new GlideLine { Pretend = true }; line.Measure(new Size(166, 42)); line.Arrange(new Rect(0, 0, 166, 42)); line.Choose(from); LineMood mood = a == GlideAct.Rest ? LineMood.Rest : a == GlideAct.Think ? LineMood.Think : a == GlideAct.Listen ? LineMood.Listen : a == GlideAct.Done ? LineMood.Done : LineMood.Work; for (int i = 0; i < 30; i++) line.Pose(Frame); line.Show(mood, a); double last = double.NaN;
                        for (int i = 0; i < 110; i++) { if (i == 40) line.Choose(to); line.Pose(Frame); Paint(line.Character, new Rect(0, 0, 166, 42), Theme.Current); double x = line.Character.SeenAt.X; if (from != "ball" && to != "ball" && !double.IsNaN(last) && Math.Abs(x - last) > worst) { worst = Math.Abs(x - last); where = from + " to " + to + " in " + a; } last = x; }
                        if (line.Character.Name != to || line.Character.Act != a) never++;
                    }
            c.Equal(0, never, "character: another choice arrives within a second, also while something runs"); c.That(worst <= 6, "character: and without a jump, " + worst.ToString("0.0") + " px (" + where + ")");
        }

        static void Picker(Check c)
        {
            string was = Settings.Current.Character; Theme.Force(ThemeKind.Light, false);
            try
            {
                var w = new SettingsWindow(new SettingsOptions()); w.Go("general"); w.Root.Measure(new Size(924, 640)); w.Root.Arrange(new Rect(0, 0, 924, 640)); w.Root.UpdateLayout(); CharacterPicker p = w.picker; c.That(p != null && p.Tiles.Count == 4 && p.Columns == 4, "character: four tiles in a row"); c.That(p.Tiles[0].IsChecked == true && p.Told == CharacterPicker.About("glider"), "character: the chosen one is marked and described");
                p.Tiles[2].IsChecked = true; p.Tiles[2].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); c.That(Settings.Current.Character == "minimal" && p.Tiles[0].IsChecked == false && p.Tiles[2].IsTabStop && !p.Tiles[0].IsTabStop && p.Told == CharacterPicker.About("minimal"), "character: a click chooses at once");
                foreach (RadioButton t in p.Tiles) c.That(System.Windows.Automation.AutomationProperties.GetName(t).Length > 0 && System.Windows.Automation.AutomationProperties.GetHelpText(t).Length > 0, "character: a screen reader reads " + t.Tag); p.Fit(500); c.Equal(2, p.Columns, "character: two and two in a narrow window"); c.That(!p.Running, "character: no clock runs without a visible window"); w.Go("voice"); c.That(w.picker == null, "character: nor on another page");
                Theme.Force(ThemeKind.Light, true); var q = new CharacterPicker("ball", delegate { }); q.Pose(0.1); int n = 0; while (q.Step(Frame) && n < 2000) n++; c.That(n * Frame > 11 && n * Frame < 14, "character: the previews play one round and are quiet, " + (n * Frame).ToString("0.0") + " s");
            }
            finally { Settings.Current.Character = was; Settings.Current.Save(); }
        }

        static bool Until(Func<bool> done, int ms)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew(); while (!done()) { if (clock.ElapsedMilliseconds > ms) return false; var f = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(delegate { f.Continue = false; })); Dispatcher.PushFrame(f); Thread.Sleep(5); } return true;
        }

        // A real surface, far outside every screen and never active: who is away for a minute finds it asleep, and it wakes with the first move.
        static void Sleeping(Check c)
        {
            Theme.Force(ThemeKind.Dark, true); int every = GlideLine.ActEveryMs; Func<long> idle = GlideLine.IdleFor; long away = 0; GlideLine.IdleFor = delegate { return away; }; GlideLine.ActEveryMs = 120;
            var host = new System.Windows.Interop.HwndSource(new System.Windows.Interop.HwndSourceParameters("line", 166, 30) { WindowStyle = unchecked((int)0x90000000), ExtendedWindowStyle = UiNative.WS_EX_NOACTIVATE | UiNative.WS_EX_TOOLWINDOW, PositionX = -20000, PositionY = -20000 });
            try
            {
                var line = new GlideLine { Width = 166, Height = 30 }; line.Choose("playful"); line.Small = true; host.RootVisual = line; c.That(Until(delegate { return line.Character.Idle; }, 3000), "character: it waits and sways"); away = 120000; c.That(Until(delegate { return line.Character.Act == GlideAct.Sleep; }, 3000), "character: alone for a minute it falls asleep");
                away = 0; c.That(Until(delegate { return line.Character.Act == GlideAct.Rest; }, 3000), "character: and wakes when somebody is back"); away = 120000; Until(delegate { return line.Character.Act == GlideAct.Sleep; }, 3000); line.Show(LineMood.Work, GlideAct.Click); c.Equal(GlideAct.Click, line.Character.Act, "character: work wakes it at once"); line.Show(LineMood.Rest, GlideAct.Rest); line.MayMove = false; c.That(Until(delegate { return line.Character.Act == GlideAct.Rest && !line.Running; }, 4000), "character: with moving switched off it neither sleeps nor sways");
                long before = line.Frames; Until(delegate { return false; }, 400); c.That(line.Frames == before, "character: and draws nothing, " + (line.Frames - before)); Theme.Force(ThemeKind.Dark, false); line.Show(LineMood.Work, GlideAct.Type); Until(delegate { return false; }, 100); before = line.Frames; Until(delegate { return false; }, 400); c.That(line.Frames == before && !line.Running, "character: nothing moves when Windows animations are off");
                Theme.Force(ThemeKind.Dark, true); line.Show(LineMood.Think, GlideAct.Think); c.That(line.Running, "character: thinking moves"); Theme.Force(ThemeKind.Dark, false); c.That(Until(delegate { return !line.Running; }, 2000), "character: animations switched off in the middle of it stop it"); before = line.Frames; Until(delegate { return false; }, 300); c.Equal(before, line.Frames, "character: and it lies still");
                Theme.Force(ThemeKind.Dark, true); line.Show(LineMood.Work, GlideAct.Work); line.Visibility = Visibility.Hidden; line.Show(LineMood.Listen, GlideAct.Listen); line.Level = 0.6; c.That(!line.Running, "character: a hidden bar draws nothing, whatever happens"); line.Visibility = Visibility.Visible; c.That(line.Running, "character: seen again it goes on");
                line.Visibility = Visibility.Hidden; var p = new CharacterPicker("glider", delegate { }); host.RootVisual = p.Root; c.That(Until(delegate { return p.Running; }, 3000), "character: the previews start when they are seen"); foreach (RoutedEvent e in new[] { System.Windows.Input.Mouse.MouseEnterEvent, System.Windows.Input.Mouse.MouseLeaveEvent }) p.Tiles[1].RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = e });
                int n = 0; while (p.Step(Frame) && n < 2000) n++; c.That(n < 900, "character: after the mouse has left they end"); c.That(Until(delegate { return !p.Running; }, 2000), "character: and so does their clock"); p.Tiles[2].RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); c.That(p.Running, "character: a chosen one plays"); host.RootVisual = null; c.That(Until(delegate { return !p.Running; }, 2000), "character: a closed page has no clock");
            }
            finally { host.Dispose(); GlideLine.ActEveryMs = every; GlideLine.IdleFor = idle; }
        }
    }
}
