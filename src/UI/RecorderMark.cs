// The line in the bar that says that Süzül is watching: a red dot, how many steps, and the button that ends it.
using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Suzul
{
    sealed class RecorderMark : Grid
    {
        public const double BarWidth = 330;
        readonly Ellipse dot = new Ellipse { Width = 10, Height = 10, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 10, 0) }; internal readonly TextBlock Words = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap }; internal readonly Button Done = new Button { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), Focusable = false, MinWidth = 64, MinHeight = 0, Height = 28, Padding = new Thickness(12, 0, 12, 0) };
        static readonly Brush red = Red(); static Brush Red() { var b = new SolidColorBrush(Color.FromRgb(0xE8, 0x40, 0x3A)); b.Freeze(); return b; }
        bool beats;

        public RecorderMark(Action done)
        {
            Margin = new Thickness(20, 9, 12, 0); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); SetColumn(Words, 1); SetColumn(Done, 2);
            Children.Add(dot); Children.Add(Words); Children.Add(Done); Words.SetResourceReference(StyleProperty, "Label"); Done.SetResourceReference(StyleProperty, "PlainButton"); Done.Click += delegate { done(); };
            AutomationProperties.SetLiveSetting(Words, AutomationLiveSetting.Polite); Visibility = Visibility.Collapsed;
        }

        internal static string TextFor(WatchState s) { return s.Paused ?? Settings.L("Seni izliyorum", "I am watching") + (s.Steps == 0 ? "" : " · " + s.Steps + Settings.L(" adım", s.Steps == 1 ? " step" : " steps")); }

        /// <summary>null: nobody is watching.</summary>
        public void Show(WatchState s)
        {
            bool on = s != null; Visibility = on ? Visibility.Visible : Visibility.Collapsed; Beat(on && s.Paused == null); if (!on) return; string t = TextFor(s); if (Words.Text != t) Words.Text = t;
            Done.Content = Settings.L("Bitti", "Done"); AutomationProperties.SetName(Done, Settings.L("İzlemeyi bitir", "Finish watching")); Done.ToolTip = Settings.L("Bitir (Esc, Esc)", "Finish (Esc, Esc)"); dot.StrokeThickness = 2; dot.Stroke = Theme.Current.Kind == ThemeKind.HighContrast ? Theme.Current["Ink"] : red; dot.Fill = s.Paused == null ? dot.Stroke : Brushes.Transparent;       // an empty ring while it looks away
        }

        // Breathes a few times a minute's worth of frames: 8 pictures a second are enough for a dot.
        void Beat(bool on)
        {
            if (on == beats) return; beats = on; if (!on || !Theme.Motion) { dot.BeginAnimation(OpacityProperty, null); return; }
            var a = new DoubleAnimation(1, 0.35, TimeSpan.FromMilliseconds(900)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever }; Timeline.SetDesiredFrameRate(a, 8); dot.BeginAnimation(OpacityProperty, a);
        }
    }
}
