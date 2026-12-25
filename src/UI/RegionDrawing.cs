// The rectangle that the user draws on the screen, and how it looks. The windows for it are those of each system.
using System;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    /// <summary>The rectangle while it is drawn, in units of one screen. No window needed.</summary>
    sealed class RegionDrag
    {
        public const double Least = 10;          // smaller than this is a click, not a choice
        public Size Screen; Point from, to; public bool Down { get; private set; }
        public Rect Area { get { return new Rect(from, to); } }
        Point In(Point p) { return new Point(Math.Max(0, Math.Min(Screen.Width, p.X)), Math.Max(0, Math.Min(Screen.Height, p.Y))); }
        public void Begin(Point p) { from = to = In(p); Down = true; }
        public void Move(Point p) { if (Down) to = In(p); }
        /// <summary>True: the choice is made.</summary>
        public bool End(Point p) { if (!Down) return false; to = In(p); Down = false; Rect a = Area; if (a.Width >= Least && a.Height >= Least) return true; from = to = new Point(); return false; }
    }

    static class RegionDrawing
    {
        static readonly Brush veil = Frozen(Color.FromArgb(0x52, 0x0B, 0x16, 0x17)), hole = Frozen(Color.FromArgb(1, 0, 0, 0)), marigold = Frozen(Color.FromRgb(0xFF, 0xB6, 0x37)), plate = Frozen(Color.FromArgb(0xF2, 0x13, 0x20, 0x21)), ink = Frozen(Color.FromRgb(0xEE, 0xF5, 0xF3));
        static readonly Pen frame = Line(marigold, 2.5), edge = Line(Frozen(Color.FromArgb(0x90, 0x0B, 0x16, 0x17)), 1);
        static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        static Pen Line(Brush b, double w) { var p = new Pen(b, w); p.Freeze(); return p; }

        internal static void Draw(DrawingContext dc, Size size, Rect chosen)
        {
            var all = new Rect(size); if (chosen.IsEmpty || chosen.Width < 1 || chosen.Height < 1) { dc.DrawRectangle(veil, null, all); Words(dc, size); return; }
            dc.DrawGeometry(veil, null, new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), new RectangleGeometry(chosen, 4, 4))); dc.DrawRectangle(hole, null, chosen);        // nearly invisible: without any colour the mouse would fall through
            Rect f = chosen; f.Inflate(1.5, 1.5); dc.DrawRoundedRectangle(null, frame, f, 5, 5); f.Inflate(1.8, 1.8); dc.DrawRoundedRectangle(null, edge, f, 6, 6);
        }
        static void Words(DrawingContext dc, Size size)
        {
            #pragma warning disable 618
            var t = new FormattedText(Settings.L("Yazının çevresini çiz. Vazgeçmek için Esc.", "Draw around the text. Esc cancels."), Settings.Culture, FlowDirection.LeftToRight, new Typeface(Theme.TextFont, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 16, ink);
            #pragma warning restore 618
            var r = new Rect((size.Width - t.Width) / 2 - 20, size.Height * 0.16, t.Width + 40, t.Height + 22); dc.DrawRoundedRectangle(plate, Line(marigold, 1.5), r, r.Height / 2, r.Height / 2); dc.DrawText(t, new Point(r.X + 20, r.Y + 11));
        }
    }
}
