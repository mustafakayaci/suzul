// The choice of the character in the settings: four tiles, each with the character itself at work, and one sentence about it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Suzul
{
    /// <summary>One character on its own piece of line. It has no clock; the picker moves all four together, so that they can be compared.</summary>
    sealed class CharacterPreview : FrameworkElement
    {
        struct Turn { public GlideAct Act; public double Seconds; public Turn(GlideAct a, double s) { Act = a; Seconds = s; } }
        static readonly Turn[] round = { new Turn(GlideAct.Type, 2.6), new Turn(GlideAct.Web, 3.0), new Turn(GlideAct.Look, 2.6), new Turn(GlideAct.Ask, 2.2), new Turn(GlideAct.Done, 2.4) };
        readonly string name; Character who; int at = -1; double left; bool quiet = true;
        /// <summary>It begins again when the round is over.</summary>
        public bool Again;

        public CharacterPreview(string name) { this.name = name; who = Character.Make(name); Height = 42; IsHitTestVisible = false; SnapsToDevicePixels = true; }

        public bool Playing { get { return at >= 0; } }
        public void Play() { quiet = false; if (at < 0) Next(0); }
        void Next(int i) { at = i; if (i >= round.Length) { at = Again ? 0 : -1; } who.Act = at < 0 ? GlideAct.Rest : round[at].Act; left = at < 0 ? 0 : round[at].Seconds; }

        /// <summary>False when it is over and lies still.</summary>
        public bool Step(double seconds)
        {
            if (quiet) return false; if (at >= 0) { left -= seconds; if (left <= 0) Next(at + 1); }
            who.Left = at >= 0 && round[at].Act == GlideAct.Ask ? 1 - 0.25 * (1 - left / round[at].Seconds) : who.Left; bool more = who.Step(seconds); InvalidateVisual(); quiet = !more && at < 0; return !quiet;
        }

        /// <summary>Without animations: the picture that shows most of it; the plain ball just rests.</summary>
        public void Still() { at = -1; quiet = true; who = Character.Make(name); who.Act = name == "ball" ? GlideAct.Rest : GlideAct.Type; who.Settle(); InvalidateVisual(); }

        protected override void OnRender(DrawingContext dc)
        {
            PresentationSource p = PresentationSource.FromVisual(this); if (p != null && p.CompositionTarget != null) who.Pixels = p.CompositionTarget.TransformToDevice.M11; who.Draw(dc, new Rect(0, 0, ActualWidth, ActualHeight), Theme.Current);
        }
    }

    sealed class CharacterPicker
    {
        public readonly StackPanel Root = new StackPanel();
        internal readonly List<RadioButton> Tiles = new List<RadioButton>();
        readonly List<CharacterPreview> previews = new List<CharacterPreview>(); readonly TextBlock about = new TextBlock(); readonly UniformGrid grid = new UniformGrid { Columns = 4 };
        readonly Action<string> choose; readonly Stopwatch watch = new Stopwatch(); bool running, opened; double last; int chosen;

        static string L(string tr, string en) { return Settings.L(tr, en); }
        internal static string Title(string v) { return v == "playful" ? L("Eğlenceli", "Playful") : v == "minimal" ? L("Sade", "Minimal") : v == "ball" ? L("Sadece top", "Just the ball") : L("Süzülen", "Glider"); }
        internal static string About(string v)
        {
            return v == "playful" ? L("Her işi küçük bir oyuna çevirir.", "Turns every task into a little game.") : v == "minimal" ? L("Tek bir top, elinde tek bir eşya.", "One ball, one thing in hand.")
                : v == "ball" ? L("Yüzü ve eşyası yok, bildiğin top.", "No face, no props, the ball you know.") : L("Çizgi rüzgâr olur, neye ihtiyacı varsa ona dönüşür.", "The line is wind and turns into whatever it needs.");
        }

        public CharacterPicker(string now, Action<string> choose)
        {
            this.choose = choose; grid.Margin = new Thickness(-4, 0, -4, 0); chosen = Math.Max(0, Array.IndexOf(Character.Names, now));
            for (int i = 0; i < Character.Names.Length; i++)
            {
                int me = i; string v = Character.Names[i]; var p = new CharacterPreview(v); previews.Add(p);
                var t = new RadioButton { Content = p, Tag = Title(v), GroupName = "character", IsChecked = i == chosen, IsTabStop = i == chosen, Margin = new Thickness(4) }; t.SetResourceReference(FrameworkElement.StyleProperty, "CharacterTile"); AutomationProperties.SetName(t, Title(v)); AutomationProperties.SetHelpText(t, About(v));
                t.Click += delegate { Pick(me); }; t.MouseEnter += delegate { Tell(me); Watch(me, true); }; t.MouseLeave += delegate { Tell(chosen); Watch(me, false); }; t.GotKeyboardFocus += delegate { Tell(me); }; t.LostKeyboardFocus += delegate { Tell(chosen); };
                t.PreviewKeyDown += delegate(object o, KeyEventArgs e)
                {
                    int to = e.Key == Key.Left ? me - 1 : e.Key == Key.Right ? me + 1 : e.Key == Key.Up ? me - grid.Columns : e.Key == Key.Down ? me + grid.Columns : me; if (to == me) return; e.Handled = true; if (to < 0 || to >= Tiles.Count) return;
                    Tiles[to].IsChecked = true; Pick(to); Tiles[to].Focus();
                };
                Tiles.Add(t); grid.Children.Add(t);
            }
            about.SetResourceReference(FrameworkElement.StyleProperty, "Note"); about.Margin = new Thickness(0, 8, 0, 0); Tell(chosen); Root.Children.Add(grid); Root.Children.Add(about);
            grid.SizeChanged += delegate { Fit(grid.ActualWidth); };
            Root.IsVisibleChanged += delegate { if (Root.IsVisible) Open(); else Halt(); }; Root.Unloaded += delegate { Halt(); }; Root.Loaded += delegate { Open(); };
        }

        /// <summary>Four in a row where there is room, else two and two.</summary>
        internal void Fit(double width) { int n = width >= 560 ? 4 : 2; if (grid.Columns != n) grid.Columns = n; }
        internal int Columns { get { return grid.Columns; } }
        internal string Told { get { return about.Text; } }
        internal bool Running { get { return running; } }

        void Tell(int i) { about.Text = About(Character.Names[i]); }
        void Pick(int i) { if (i == chosen) { Play(i); return; } Tiles[chosen].IsTabStop = false; chosen = i; Tiles[i].IsTabStop = true; Tell(i); choose(Character.Names[i]); Play(i); }

        // All four play one round when the page opens; then only the one under the mouse goes on.
        void Open() { if (opened || PresentationSource.FromVisual(Root) == null) return; opened = true; if (!Theme.Motion) { Still(); return; } foreach (CharacterPreview p in previews) p.Play(); Start(); }
        void Watch(int i, bool on) { previews[i].Again = on; if (on) Play(i); }
        void Play(int i) { if (!Theme.Motion) return; previews[i].Play(); Start(); }
        /// <summary>Animations are off: every tile shows one calm picture.</summary>
        internal void Still() { Halt(); foreach (CharacterPreview p in previews) p.Still(); }
        public void Repaint() { foreach (CharacterPreview p in previews) p.InvalidateVisual(); }

        void Start() { if (running || !Root.IsVisible || PresentationSource.FromVisual(Root) == null) return; running = true; watch.Restart(); last = 0; CompositionTarget.Rendering += Tick; }
        public void Halt() { if (!running) return; running = false; CompositionTarget.Rendering -= Tick; }
        void Tick(object sender, EventArgs e)
        {
            double now = watch.Elapsed.TotalSeconds; if (now - last < 0.0135) return; Window w = Window.GetWindow(Root); if (!Theme.Motion) { Still(); return; } if (w != null && w.WindowState == WindowState.Minimized) { Halt(); EventHandler back = null; back = delegate { w.StateChanged -= back; if (Root.IsVisible) Start(); }; w.StateChanged += back; return; }
            bool more = Step(now - last); last = now; if (!more) Halt();
        }
        internal bool Step(double seconds) { bool more = false; foreach (CharacterPreview p in previews) if (p.Step(seconds)) more = true; return more; }
        /// <summary>For pictures: all of them after so much time.</summary>
        internal void Pose(double seconds) { foreach (CharacterPreview p in previews) p.Play(); for (double t = 0; t < seconds; t += 1 / 60.0) Step(1 / 60.0); }
    }
}
