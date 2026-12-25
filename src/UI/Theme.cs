// Colours, fonts and motion preference. Follows the light or dark theme and high contrast of Windows.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    public enum ThemeKind { Light, Dark, HighContrast }

    /// <summary>One fixed palette. All brushes are frozen, so every thread may use them.</summary>
    public sealed partial class Theme
    {
        // Petrol for air, marigold for the glider. Nothing else carries colour, except danger.
        public ThemeKind Kind { get; private set; }
        public Color Page, Card, Panel, Stroke, Ink, Soft, Air, Sun, Fill, Primary, OnPrimary, Danger, Hover, Press, Focus, OnFill, Knob, Edge;
        readonly Dictionary<string, Brush> brushes = new Dictionary<string, Brush>();

        static readonly object gate = new object();
        static Theme current;
        static ThemeKind? forced;
        static bool? forcedMotion;

        /// <summary>Raised on the thread that noticed the change; listeners go to their own dispatcher.</summary>
        public static event Action Changed;

        public static Theme Current
        {
            get { lock (gate) { if (current == null) current = Make(forced ?? Detect()); return current; } }
        }

        /// <summary>False when the user turned animations off in Windows.</summary>
        public static bool Motion { get { return forcedMotion ?? SystemMotion; } }

        /// <summary>For pictures and tests only.</summary>
        public static void Force(ThemeKind? kind, bool? motion)
        {
            lock (gate) { forced = kind; forcedMotion = motion; current = null; }
            Raise();
        }

        static void Raise() { Action c = Changed; if (c != null) c(); }

        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }

        /// <summary>High contrast: only the colours the user chose in Windows, in the pairs that belong together.</summary>
        internal static Theme Contrasting(Color window, Color text, Color highlight, Color onHighlight)
        {
            var t = new Theme { Kind = ThemeKind.HighContrast };
            t.Page = t.Card = t.Panel = t.Hover = t.Press = window; t.Stroke = t.Ink = t.Soft = t.Air = t.Danger = text;
            t.Sun = t.Fill = t.Primary = t.Focus = t.Edge = highlight; t.OnPrimary = t.OnFill = t.Knob = onHighlight; t.AddAll(); return t;
        }

        static Theme Own(ThemeKind kind)
        {
            var t = new Theme { Kind = kind };
            if (kind == ThemeKind.Dark)
            {
                t.Page = C("#0F191A"); t.Card = C("#132021"); t.Panel = C("#182728"); t.Stroke = C("#2D4142");
                t.Ink = C("#EEF5F3"); t.Soft = C("#A5B9B6"); t.Air = C("#CFE5E0"); t.Sun = C("#FFB637"); t.Fill = C("#23766F");
                t.Primary = C("#D3E8E3"); t.OnPrimary = C("#0D1B1B"); t.Danger = C("#FF9D85"); t.Hover = C("#213334"); t.Press = C("#2A3F40"); t.Focus = C("#FFB637");
            }
            else
            {
                t.Page = C("#EFF4F2"); t.Card = C("#FCFDFC"); t.Panel = C("#FCFDFC"); t.Stroke = C("#D2DEDA");
                t.Ink = C("#11211F"); t.Soft = C("#4C605C"); t.Air = C("#0E4F4C"); t.Sun = C("#E98F00"); t.Fill = C("#0E5C57");
                t.Primary = C("#0E4F4C"); t.OnPrimary = C("#FFFFFF"); t.Danger = C("#A5301A"); t.Hover = C("#E8F0ED"); t.Press = C("#DAE6E2"); t.Focus = C("#0E4F4C");
            }
            t.OnFill = Colors.White; t.Knob = C("#FFC45A"); t.Edge = Colors.Transparent; t.AddAll(); return t;
        }

        void AddAll()
        {
            Add("Page", Page); Add("Card", Card); Add("Panel", Panel); Add("Stroke", Stroke); Add("Ink", Ink); Add("Soft", Soft);
            Add("Air", Air); Add("Sun", Sun); Add("Fill", Fill); Add("Primary", Primary); Add("OnPrimary", OnPrimary);
            Add("Danger", Danger); Add("Hover", Hover); Add("Press", Press); Add("Focus", Focus);
            Add("OnFill", OnFill); Add("Knob", Knob); Add("Edge", Edge);      // Edge: outline under the mouse, where colour alone would not show it
        }

        void Add(string name, Color c) { var b = new SolidColorBrush(c); b.Freeze(); brushes[name] = b; }
        public Brush this[string name] { get { return brushes[name]; } }

        /// <summary>WCAG contrast, 1 to 21.</summary>
        public static double Contrast(Color a, Color b)
        {
            double x = Luminance(a), y = Luminance(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }
        static double Luminance(Color c) { return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B); }
        static double Linear(byte v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
    }
}
