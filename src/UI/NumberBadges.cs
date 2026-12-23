// Numbers on the controls of a window, for everything that has no name one could say: "numaraları göster", then "5".
// NumberPick chooses and places them, NumberLayer draws them in the drawing layer, NumberBoard knows which number is which control and when they go.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;

namespace Suzul
{
    public sealed class NumberBadge
    {
        public int Number;
        public UiElement Element;                 // Name "" when the program does not say what it is
        public Rect Card;                         // place of the badge, screen pixels
    }

    /// <summary>A drawing layer that can show numbers. null or an empty list: none. Returns at once, safe from any thread.</summary>
    public interface INumberLayer { void ShowNumbers(List<NumberBadge> badges); }
    /// <summary>Eyes that also see controls without a name.</summary>
    public interface IControlReader { List<UiElement> Controls(); }

    public static class NumberPick
    {
        public const int Most = 60;

        /// <summary>What gets a number: visible, not covered, nothing twice. In reading order; when there are too many, buttons and boxes before links and entries of lists.</summary>
        public static List<NumberBadge> Choose(IEnumerable<UiElement> controls, Rect window, Func<Point, bool> reachable)
        {
            double area = Math.Max(1, window.Width * window.Height); var all = new List<UiElement>();
            foreach (UiElement e in controls)
            {
                Rect r = e.Bounds; if (r.IsEmpty || e.Kind == "text" || e.IsPassword || r.Width < 6 || r.Height < 6) continue;
                if (e.Kind != "edit" && r.Width * r.Height > 0.35 * area) continue;                                  // a frame around everything
                all.Add(e);
            }
            // The same thing twice, such as a list entry and the link that fills it: the inner one, unless only the outer one has a name.
            all = all.OrderBy(delegate(UiElement e) { return e.Bounds.Width * e.Bounds.Height; }).ToList(); var kept = new List<UiElement>();
            foreach (UiElement e in all)
            {
                double mine = e.Bounds.Width * e.Bounds.Height; Point m = Middle(e.Bounds);
                bool twice = kept.Exists(delegate(UiElement o) { Rect both = Rect.Intersect(o.Bounds, e.Bounds); return !both.IsEmpty && both.Width * both.Height > 0.72 * mine; });
                if (!twice && (reachable == null || reachable(m))) kept.Add(e);
            }
            if (kept.Count > Most) kept = kept.OrderBy(delegate(UiElement e) { return e.Kind == "link" || e.Kind == "item" ? 1 : 0; }).ThenBy(delegate(UiElement e) { return e.Bounds.Top; }).ThenBy(delegate(UiElement e) { return e.Bounds.Left; }).Take(Most).ToList();
            var badges = new List<NumberBadge>(); foreach (UiElement e in Reading(kept)) badges.Add(new NumberBadge { Number = badges.Count + 1, Element = e }); return badges;
        }

        /// <summary>Line by line, from the left. Controls whose middles are nearly at the same height are one line.</summary>
        static List<UiElement> Reading(List<UiElement> l)
        {
            var rest = l.OrderBy(delegate(UiElement e) { return Middle(e.Bounds).Y; }).ToList(); var r = new List<UiElement>();
            while (rest.Count > 0)
            {
                Rect a = rest[0].Bounds; double y = Middle(a).Y, near = Math.Max(6, Math.Min(a.Height, 40) * 0.5); var row = rest.TakeWhile(delegate(UiElement e) { return Middle(e.Bounds).Y - y <= near; }).ToList();
                rest.RemoveRange(0, row.Count); r.AddRange(row.OrderBy(delegate(UiElement e) { return e.Bounds.Left; }));
            }
            return r;
        }
        internal static Point Middle(Rect r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }

        public static Size SizeOf(int number) { return new Size(number < 10 ? 18 : 24, 18); }

        /// <summary>A place for every badge: at the upper left corner of its control where possible, never on another badge, and on small controls not over what they show.</summary>
        public static void Place(List<NumberBadge> badges, Func<Point, UiMonitor> screenAt)
        {
            var taken = new List<Rect>();
            foreach (NumberBadge b in badges)
            {
                Rect t = b.Element.Bounds; UiMonitor m = screenAt(Middle(t)); double k = m == null ? 1 : m.Scale; Size z = SizeOf(b.Number); double w = Math.Round(z.Width * k), h = Math.Round(z.Height * k), cy = t.Y + (t.Height - h) / 2, cx = t.X + (t.Width - w) / 2; Rect screen = m == null ? Rect.Empty : m.Bounds;
                bool small = t.Width < 2.4 * w; var tries = new List<Point>();
                if (!small) { tries.Add(new Point(t.Left - w * 0.5, t.Top - h * 0.5)); tries.Add(new Point(t.Left - w * 0.7, cy)); tries.Add(new Point(t.Left - w * 0.3, t.Top - h * 0.3)); tries.Add(new Point(t.Right - w * 0.7, t.Top - h * 0.3)); tries.Add(new Point(t.Left - w * 0.3, t.Bottom - h * 0.7)); tries.Add(new Point(t.Right - w * 0.7, t.Bottom - h * 0.7)); }
                else { tries.Add(new Point(t.Left - w * 0.55, t.Top - h * 0.55)); tries.Add(new Point(t.Right - w * 0.45, t.Top - h * 0.55)); tries.Add(new Point(t.Left - w * 0.55, t.Bottom - h * 0.45)); tries.Add(new Point(t.Right - w * 0.45, t.Bottom - h * 0.45)); }
                tries.Add(new Point(t.Left - w - k, cy)); tries.Add(new Point(t.Right + k, cy)); tries.Add(new Point(cx, t.Top - h - k)); tries.Add(new Point(cx, t.Bottom + k)); tries.Add(new Point(cx, cy));
                // Crowded: rings around the corner until there is room.
                for (int ring = 1; ring <= 12; ring++) for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; tries.Add(new Point(t.Left + Math.Cos(a) * ring * w * 0.6, t.Top + Math.Sin(a) * ring * h * 0.6)); }
                Rect best = Rect.Empty;
                foreach (Point p in tries)
                {
                    var r = new Rect(Math.Round(p.X), Math.Round(p.Y), w, h); if (!screen.IsEmpty) r = LabelPlacer.Into(r, screen); var air = r; air.Inflate(k, k); if (best.IsEmpty) best = r;
                    if (!taken.Exists(delegate(Rect o) { return LabelPlacer.Cuts(air, o); })) { best = r; break; }
                }
                b.Card = best; taken.Add(best);
            }
        }
    }

    /// <summary>The badges in the drawing layer. Used by the thread of the layer only.</summary>
    public sealed class NumberLayer
    {
        List<NumberBadge> badges = new List<NumberBadge>(); double born, gone = double.MaxValue; const double In = 130, Out = 110;
        static readonly Color ink = Color.FromRgb(9, 34, 34), sun = Color.FromRgb(255, 182, 55);

        public void Show(List<NumberBadge> l, double now)
        {
            if (l == null || l.Count == 0) { if (badges.Count > 0) gone = Math.Min(gone, now); return; }
            badges = l; born = now; gone = double.MaxValue;
        }
        public void Drop() { badges = new List<NumberBadge>(); }
        /// <summary>ms until the picture changes: 0 = now, -1 = there is nothing.</summary>
        public double Next(double now)
        {
            if (badges.Count == 0) return -1; if (now >= gone + (Theme.Motion ? Out : 0)) { Drop(); return -1; }
            return Theme.Motion && (now < born + In + 40 || gone < double.MaxValue) ? 0 : 60000;
        }

        public void Draw(DrawingContext dc, UiMonitor s, double now)
        {
            if (badges.Count == 0) return; double a = !Theme.Motion ? 1 : Math.Min(Math.Max(0, Math.Min(1, (now - born) / In)), gone == double.MaxValue ? 1 : Math.Max(0, 1 - (now - gone) / Out)); if (a <= 0) return;
            Theme t = Theme.Current; bool strong = t.Kind == ThemeKind.HighContrast; Brush face = strong ? t["Fill"] : Solid(sun), text = strong ? t["OnFill"] : Solid(ink); var rim = new Pen(strong ? t["Ink"] : Solid(ink), 1.5); rim.Freeze(); var halo = new Pen(Solid(Color.FromArgb(150, 255, 255, 255)), 1); halo.Freeze();
            var type = new Typeface(Theme.TextFont, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal); dc.PushOpacity(a);
            foreach (NumberBadge b in badges)
            {
                if (!b.Card.IntersectsWith(s.Bounds)) continue; Rect r = s.ToLocal(b.Card); r.Inflate(-0.75, -0.75);
                var f = new FormattedText(b.Number.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, type, 12, text, s.Scale); Rect o = r; o.Inflate(1.25, 1.25);
                dc.DrawRoundedRectangle(null, halo, o, 6.4, 6.4); dc.DrawRoundedRectangle(face, rim, r, 5.2, 5.2); dc.DrawText(f, new Point(r.X + (r.Width - f.WidthIncludingTrailingWhitespace) / 2, r.Y + (r.Height - f.Height) / 2 - 0.3));
            }
            dc.Pop();
        }
        static Brush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    }

    /// <summary>The numbers that are on the screen now. Safe from any thread.</summary>
    public sealed class NumberBoard : IDisposable
    {
        internal int LifeMs = 30000, EveryMs = 350;
        readonly INumberLayer layer; readonly object gate = new object(); List<NumberBadge> badges = new List<NumberBadge>(); Func<bool> still; Timer timer; int began, version; bool looking;
        static volatile int count;

        public NumberBoard(INumberLayer layer) { this.layer = layer; }
        /// <summary>How many numbers are on the screen; 0: none.</summary>
        public static int Count { get { return count; } }

        /// <summary>stays: asked every moment on another thread, false when the numbers no longer fit what is on the screen.</summary>
        public void Show(List<NumberBadge> list, Func<bool> stays)
        {
            lock (gate) { badges = list; still = stays; began = Environment.TickCount; version++; count = list.Count; if (timer == null) timer = new Timer(delegate { Look(); }, null, EveryMs, EveryMs); else timer.Change(EveryMs, EveryMs); }
            if (layer != null) layer.ShowNumbers(list);
        }

        public void Hide()
        {
            lock (gate) { if (badges.Count == 0) return; badges = new List<NumberBadge>(); still = null; version++; count = 0; if (timer != null) timer.Change(Timeout.Infinite, Timeout.Infinite); }
            if (layer != null) layer.ShowNumbers(null);
        }

        /// <summary>The control with this number, null when there is none.</summary>
        public UiElement Find(int number) { lock (gate) { NumberBadge b = badges.Find(delegate(NumberBadge x) { return x.Number == number; }); return b == null ? null : b.Element; } }

        /// <summary>There are numbers of this board, and how far they go.</summary>
        public bool Any { get { lock (gate) return badges.Count > 0; } }
        public int Last { get { lock (gate) return badges.Count; } }

        internal void Look()
        {
            Func<bool> ask; int mine; bool old; lock (gate) { if (looking || badges.Count == 0) return; looking = true; ask = still; mine = version; old = unchecked(Environment.TickCount - began) >= LifeMs; }
            try { if (!old) try { old = ask != null && !ask(); } catch (Exception e) { ErrorLog.Write("numbers", e); old = true; } bool same; lock (gate) same = mine == version; if (old && same) Hide(); }
            finally { lock (gate) looking = false; }
        }

        public void Dispose() { Hide(); lock (gate) { if (timer != null) timer.Dispose(); timer = null; } }
    }
}
