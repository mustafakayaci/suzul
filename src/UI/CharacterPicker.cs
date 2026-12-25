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
    sealed class CharacterPicker
    {
        public readonly StackPanel Root = new StackPanel();
        internal readonly List<RadioButton> Tiles = new List<RadioButton>();
        readonly List<CharacterPreview> previews = new List<CharacterPreview>(); readonly TextBlock about = new TextBlock(); readonly UniformGrid grid = new UniformGrid { Columns = 4 };
        readonly Action<string> choose; readonly Stopwatch watch = new Stopwatch(); bool running, opened; double last; int chosen;

        static string Title(string v) { return CharacterWords.Title(v); }
        internal static string About(string v) { return CharacterWords.About(v); }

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
