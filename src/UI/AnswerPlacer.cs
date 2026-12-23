// Where the answer card stands: at the place where it covers the least of what the user is doing right now.
// AnswerPlacer only calculates. PlaceScene is everything it knows about the screen; ChosenPlaces remembers where the user put the card himself.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;

namespace Suzul
{
    /// <summary>What lies on one screen at this moment. Rectangles in physical screen pixels; Rect.Empty: there is none.</summary>
    public sealed class PlaceScene
    {
        public Rect Monitor, Work; public double Scale = 1;
        public Rect Bar = Rect.Empty;             // never covered; it is counted as high as it gets with a line of text
        public Rect About = Rect.Empty;           // what the answer is about
        public Rect Focus = Rect.Empty;           // the text box that has the cursor
        public Rect Caret = Rect.Empty;           // the cursor in the text
        public Rect Selection = Rect.Empty;
        public Rect Main = Rect.Empty;            // the middle of the window that is worked on
        public Point? Pointer;
        public List<Rect> Dialogs = new List<Rect>();       // dialogs and menus of the program
        public List<Rect> Boxes = new List<Rect>();         // other text boxes
        public ScreenMap Map;                     // null: nothing is known about the picture
        public bool FullScreen;                   // a film, a game or a presentation
        public Point? Chosen;                     // where the user wants the card in this program: 0..1 of the room it has, from the left and from the top

        [StructLayout(LayoutKind.Sequential)] struct GUITHREADINFO { public int Size, Flags; public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret; public Native.RECT CaretRect; }
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref GUITHREADINFO info);
        [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref Native.POINT p);

        /// <summary>Gathers the scene from what Windows answers at once and from what is known already; asks no other program. Any thread.</summary>
        public static PlaceScene Read(PlaceInput i)
        {
            UiMonitor m = i.Monitor; IntPtr target = i.Window; if (m == null) return null;
            var s = new PlaceScene { Monitor = m.Bounds, Work = m.Work, Scale = m.Scale, Bar = On(m, i.Bar), About = On(m, i.About ?? Rect.Empty), Selection = On(m, i.Selection ?? Rect.Empty), Focus = On(m, i.Focus ?? Rect.Empty), Map = i.Map };
            UiNative.POINT p; if (UiNative.GetCursorPos(out p)) s.Pointer = new Point(p.X, p.Y);
            s.FullScreen = UiNative.Covers(target, m) || UiNative.Covers(UiNative.GetForegroundWindow(), m); if (target == IntPtr.Zero || !Native.IsWindow(target)) return s;
            Rect window = On(m, ToRect(Native.VisibleBounds(target)));
            if (!window.IsEmpty) s.Main = new Rect(window.X + window.Width * 0.2, window.Y + window.Height * 0.2, window.Width * 0.6, window.Height * 0.65);
            // The cursor, and the box it stands in: a classic one by its window, else the smallest known one around it.
            var g = new GUITHREADINFO(); g.Size = Marshal.SizeOf(typeof(GUITHREADINFO));
            if (GetGUIThreadInfo(Native.ThreadId(Native.ProgramWindow(target)), ref g))
            {
                if (g.Caret != IntPtr.Zero) { var c = new Native.POINT(g.CaretRect.Left, g.CaretRect.Top); if (ClientToScreen(g.Caret, ref c)) s.Caret = On(m, new Rect(c.X, c.Y, Math.Max(2, g.CaretRect.Width), Math.Max(8, g.CaretRect.Height))); }
                if (s.Focus.IsEmpty && g.Focus != IntPtr.Zero && Native.IsEditClass(Native.ClassName(g.Focus))) s.Focus = On(m, ToRect(Native.Bounds(g.Focus)));
            }
            if (i.Known != null) foreach (UiElement e in i.Known) if (e.Kind == "edit") { Rect r = On(m, e.Bounds); if (!r.IsEmpty) s.Boxes.Add(r); }
            if (s.Focus.IsEmpty && !s.Caret.IsEmpty) foreach (Rect r in s.Boxes) if (r.Contains(new Point(s.Caret.X, s.Caret.Y + s.Caret.Height / 2)) && (s.Focus.IsEmpty || r.Width * r.Height < s.Focus.Width * s.Focus.Height)) s.Focus = r;
            Rect f = s.Focus; s.Boxes.RemoveAll(delegate(Rect r) { return r == f; });
            // Dialogs, menus and lists that the program has open. A dialog that is worked on itself counts as well.
            uint pid = Native.ProcessId(target); double all = window.IsEmpty ? 0 : window.Width * window.Height, screen = m.Bounds.Width * m.Bounds.Height;
            foreach (IntPtr h in Native.TopWindows())
            {
                if (h == target || !Native.IsWindowVisible(h)) continue; bool owned = Native.BelongsTo(h, target); if (!owned && Native.ProcessId(h) != pid) continue; string name = Native.ClassName(h);
                if (!owned && name != "#32768" && name != "#32770" && name != "Xaml_WindowedPopupClass" || name == "tooltips_class32" || (Native.ExStyle(h) & 0x20) != 0 || !Native.Shown(h)) continue;
                Rect r = On(m, ToRect(Native.VisibleBounds(h))); if (r.IsEmpty || r.Width < 60 || r.Height < 24 || r.Width * r.Height > 0.7 * screen) continue; s.Dialogs.Add(r); if (s.Dialogs.Count >= 8) break;
            }
            if (all > 0 && all < 0.35 * screen && (Native.ClassName(target) == "#32770" || Native.GetAncestor(target, 3) != target)) s.Dialogs.Add(window);
            if (i.Places != null) s.Chosen = i.Places.Get(i.Program ?? Native.ProcessName(target));
            return s;
        }
        static Rect ToRect(Native.RECT r) { return new Rect(r.Left, r.Top, Math.Max(0, r.Width), Math.Max(0, r.Height)); }
        static Rect On(UiMonitor m, Rect r) { if (r.IsEmpty) return r; r.Intersect(m.Bounds); return r.IsEmpty || r.Width <= 0 && r.Height <= 0 ? Rect.Empty : r; }
    }

    /// <summary>What PlaceScene.Read is told.</summary>
    public sealed class PlaceInput
    {
        public UiMonitor Monitor;                 // where the card will stand
        public IntPtr Window;                     // the window that is worked on
        public Rect Bar = Rect.Empty;
        public Rect? About, Selection, Focus;
        public IList<UiElement> Known;            // controls of the window, if a list is there already
        public ScreenMap Map; public ChosenPlaces Places;
        public string Program;                    // null: asked from Windows
    }

    /// <summary>Finds the place. Pure: the same scene gives the same place.</summary>
    public static class AnswerPlacer
    {
        /// <summary>In front of a film or a game the card is asked to be this narrow at most, in units.</summary>
        public const double Small = 360;
        const double Edge = 16, Head = 44, Gap = 10, BarHeight = 86, Never = 1e6;      // Head: the companion on the upper edge of the card
        const double Stay = 40;                   // a new place must be this much better than the last one
        const int Across = 9, Down = 7;

        /// <summary>The best place for a card of this size (units of its screen). last: where it stood before. In physical pixels.</summary>
        public static Rect Best(PlaceScene s, Size card, Rect? last) { double cost; return Best(s, card, last, out cost); }

        /// <summary>How wide the card should be at most, in units: narrower than wanted when it would lie on something important then. The caller lays the text out anew only when the answer is smaller than what it has.</summary>
        public static double Widest(PlaceScene s, Size card, Rect? last)
        {
            if (s.FullScreen) return Math.Min(card.Width, Small); if (card.Width <= AnswerPlace.Narrow) return card.Width;
            double best, area = card.Width * card.Height, wide = card.Width; Best(s, card, last, out best);
            foreach (double w in new[] { 520.0, 440, AnswerPlace.Narrow })
            {
                double cost, h = area / w; if (w >= card.Width || h > s.Work.Height / s.Scale * 0.5) continue; Best(s, new Size(w, h), last, out cost); if (cost < best - 60) { best = cost; wide = w; }
            }
            return wide;
        }

        internal static Rect Best(PlaceScene s, Size card, Rect? last, out double cost)
        {
            double k = s.Scale, w = Math.Round(card.Width * k), h = Math.Round(card.Height * k), edge = (s.FullScreen ? 28 : Edge) * k;
            // The card may stand between these upper left corners.
            double l = s.Work.Left + edge, r = s.Work.Right - edge - w, t = s.Work.Top + edge + Head * k, b = s.Work.Bottom - edge - h; if (r < l) l = r = s.Work.X + (s.Work.Width - w) / 2; if (b < t) t = b = Math.Max(s.Work.Top, Math.Min(t, s.Work.Bottom - h));
            var room = new Rect(l, t, r - l, b - t); var tries = new List<Rect>(); Rect about = Clear(s);
            if (s.Chosen.HasValue && !s.FullScreen)
            {
                Rect c = OffBar(s, At(s.Chosen.Value, room, w, h), room);
                if (Hits(c, Grown(s)) == false && Moving(s, c) < 0.02 && Typed(s, c) < 0.02 && (about.IsEmpty || !LabelPlacer.Cuts(c, about))) { cost = 0; return c; }
            }
            if (s.FullScreen) foreach (double y in new[] { t, b }) foreach (double x in new[] { r, l }) tries.Add(new Rect(Math.Round(x), Math.Round(y), w, h));
            else for (int y = 0; y < Down; y++) for (int x = 0; x < Across; x++) tries.Add(new Rect(Math.Round(l + (r - l) * x / (Across - 1)), Math.Round(t + (b - t) * y / (Down - 1)), w, h));
            if (s.FullScreen && s.Chosen.HasValue) tries.Add(At(s.Chosen.Value, room, w, h));
            Rect bar = Grown(s); if (!bar.IsEmpty && !s.FullScreen) for (int x = 0; x < Across; x++) { double at = Math.Round(l + (r - l) * x / (Across - 1)); Add(tries, room, at, bar.Top - Gap * k - h - 1, w, h); Add(tries, room, at, bar.Bottom + (Gap + Head) * k + 1, w, h); }
            if (!about.IsEmpty)
                for (int far = 0; far < 2; far++)
                {
                    double dx = (far == 0 ? 14 : 100) * k, dy = (far == 0 ? 14 : 70) * k, cx = about.X + (about.Width - w) / 2, cy = about.Y + (about.Height - h) / 2;
                    foreach (double y in new[] { cy, about.Top, about.Bottom - h }) { Add(tries, room, about.Right + dx, y, w, h); Add(tries, room, about.Left - dx - w, y, w, h); }
                    foreach (double x in new[] { cx, about.Left, about.Right - w }) { Add(tries, room, x, about.Bottom + dy + Head * k, w, h); Add(tries, room, x, about.Top - dy - h, w, h); }
                }
            Rect best = Rect.Empty; cost = double.MaxValue;
            foreach (Rect c in tries) { double v = Cost(s, c, room); if (v < cost - 0.001) { cost = v; best = c; } }
            // From the coarse place a little to the sides, where the edge of a video or a text ends between two tries.
            if (!s.FullScreen)
                for (double step = 0.5; step > 0.1; step /= 2)
                {
                    Rect from = best; double had = cost, sx = room.Width / (Across - 1) * step, sy = room.Height / (Down - 1) * step;
                    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) { Rect c = Within(new Rect(Math.Round(from.X + x * sx), Math.Round(from.Y + y * sy), w, h), room); double v = Cost(s, c, room); if (v < had - 6 && v < cost) { cost = v; best = c; } }
                }
            if (last.HasValue && !last.Value.IsEmpty && s.Monitor.IntersectsWith(last.Value))
            {
                // The same place for a card of another size: the side it stood at stays, and the lower edge if there is room.
                Rect o = last.Value; double x = Math.Abs(o.Right - (s.Work.Right - edge)) < 3 * k ? o.Right - w : Math.Abs(o.Left - (s.Work.Left + edge)) < 3 * k ? o.Left : o.X + (o.Width - w) / 2; Rect stay = Rect.Empty; double least = double.MaxValue;
                foreach (double y in new[] { o.Bottom - h, o.Top, o.Y + (o.Height - h) / 2 }) { Rect c = Within(new Rect(Math.Round(x), Math.Round(y), w, h), room); double v = Cost(s, c, room); if (v < least - Stay) { least = v; stay = c; } }
                if (least <= cost + Stay) { cost = least; best = stay; }
            }
            return best;
        }

        static void Add(List<Rect> tries, Rect room, double x, double y, double w, double h)
        {
            x = Math.Round(x); y = Math.Round(y); if (x < room.Left - 1 || x > room.Right + 1 || y < room.Top - 1 || y > room.Bottom + 1) return; tries.Add(new Rect(x, y, w, h));
        }
        static Rect At(Point part, Rect room, double w, double h) { return new Rect(Math.Round(room.X + room.Width * Hold(part.X)), Math.Round(room.Y + room.Height * Hold(part.Y)), w, h); }
        static double Hold(double v) { return double.IsNaN(v) ? 0.5 : Math.Max(0, Math.Min(1, v)); }
        static Rect Within(Rect r, Rect room) { return new Rect(Math.Max(room.Left, Math.Min(room.Right, r.X)), Math.Max(room.Top, Math.Min(room.Bottom, r.Y)), r.Width, r.Height); }
        static Rect Bigger(Rect r, double left, double top, double right, double bottom) { return new Rect(r.X - left, r.Y - top, r.Width + left + right, r.Height + top + bottom); }
        static bool Hits(Rect card, Rect bar) { return !bar.IsEmpty && LabelPlacer.Cuts(card, bar); }

        static Rect OffBar(PlaceScene s, Rect c, Rect room)
        {
            Rect bar = Grown(s); double k = s.Scale; if (!Hits(Bigger(c, 0, Head * k, 0, 0), bar)) return c; double up = bar.Top - Gap * k - c.Height, down = bar.Bottom + (Gap + Head) * k; bool above = up >= room.Top, below = down <= room.Bottom; if (!above && !below) return c;
            return new Rect(c.X, Math.Round(above && (!below || Math.Abs(up - c.Y) <= Math.Abs(down - c.Y)) ? up - 1 : down + 1), c.Width, c.Height);
        }

        /// <summary>The bar as high as it gets with one line of text. It grows away from the edge it stands at.</summary>
        static Rect Grown(PlaceScene s)
        {
            Rect b = s.Bar; if (b.IsEmpty || !b.IntersectsWith(s.Monitor)) return Rect.Empty; double h = Math.Max(b.Height, BarHeight * s.Scale); bool down = b.Y + b.Height / 2 < s.Work.Y + s.Work.Height / 3; return new Rect(b.X, down ? b.Top : b.Bottom - h, b.Width, h);
        }
        /// <summary>What to keep clear of; empty when nearly the whole window was meant.</summary>
        static Rect Clear(PlaceScene s) { Rect a = s.About; if (a.IsEmpty) return a; a.Intersect(s.Monitor); return a.IsEmpty || a.Width * a.Height > 0.45 * s.Monitor.Width * s.Monitor.Height ? Rect.Empty : a; }

        /// <summary>How much two rectangles have in common, as a part of the smaller one: a small box under the card is covered completely.</summary>
        static double Touch(Rect card, Rect o)
        {
            if (o.IsEmpty) return 0; Rect i = Rect.Intersect(card, o); if (i.IsEmpty) return 0; return i.Width * i.Height / Math.Max(1, Math.Min(card.Width * card.Height, o.Width * o.Height));
        }
        static double Moving(PlaceScene s, Rect card) { if (s.Map == null) return 0; double k = s.Scale; return Math.Max(s.Map.Share(MapLayer.Motion, Bigger(card, 4 * k, 0, 4 * k, 4 * k)), 0.7 * s.Map.Share(MapLayer.Motion, new Rect(card.X, card.Y - Head * k, Math.Min(card.Width, 110 * k), Head * k)) * (110 * Head * k * k) / Math.Max(1, card.Width * card.Height)); }

        /// <summary>The text box that has the cursor and the lines around the cursor. A box as large as a page counts only around the cursor.</summary>
        static double Typed(PlaceScene s, Rect card)
        {
            double k = s.Scale, v = 0; Rect full = Bigger(card, 0, 0.5 * Head * k, 0, 0);
            if (!s.Focus.IsEmpty && !Page(s)) v = Touch(full, Bigger(s.Focus, 24 * k, 18 * k, 24 * k, 40 * k));
            if (!s.Caret.IsEmpty) v = Math.Max(v, Touch(full, Bigger(s.Caret, 260 * k, 90 * k, 260 * k, 130 * k)));       // the next lines come below
            return v;
        }
        static bool Page(PlaceScene s) { return s.Focus.Width * s.Focus.Height > 0.25 * s.Work.Width * s.Work.Height; }

        internal static double Cost(PlaceScene s, Rect card, Rect room)
        {
            double k = s.Scale, v = 0, m; Rect head = Bigger(card, 0, Head * k, 0, 0), bar = Grown(s); if (Hits(Bigger(card, 0, (Gap + Head) * k, 0, Gap * k), bar)) v += Never * (1 + Touch(card, bar));
            double fx = room.Width < 1 ? 1 : (card.X - room.X) / room.Width, fy = room.Height < 1 ? 0.5 : (card.Y - room.Y) / room.Height;
            if (s.Map != null)
            {
                m = Moving(s, card); double detail = s.Map.Share(MapLayer.Detail, card), picture = s.Map.Share(MapLayer.Picture, card);
                if (s.FullScreen) v += 160 * m + 220 * detail; else { if (m > 0.004) v += 150 + 900 * m; v += 170 * detail + 90 * s.Map.Share(MapLayer.Blank, card); if (picture > 0.01) v += 90 + 260 * picture; }
            }
            if ((m = Typed(s, card)) > 0) v += 80 + 520 * m;
            if ((m = Touch(head, s.Selection)) > 0) v += 60 + 380 * m;
            foreach (Rect d in s.Dialogs) if ((m = Touch(head, Bigger(d, 8 * k, 8 * k, 8 * k, 8 * k))) > 0) v += 100 + 420 * m;
            m = 0; foreach (Rect o in s.Boxes) if (o.Width * o.Height < 0.25 * s.Work.Width * s.Work.Height) m = Math.Max(m, Touch(card, o)); v += 90 * m;
            Rect about = Clear(s);
            if (!about.IsEmpty)
            {
                if ((m = Touch(head, about)) > 0) v += 200 + 600 * m; v += 110 * Touch(card, Bigger(about, 90 * k, 60 * k, 90 * k, 60 * k));         // the arrow or the frame, and its words
                v += 130 * Math.Min(1, Distance(card, about) / (0.5 * (s.Monitor.Width + s.Monitor.Height) / 2));
            }
            if (s.Pointer.HasValue) { double d = Distance(card, new Rect(s.Pointer.Value, new Size(0, 0))) / (150 * k); if (d < 1) v += 50 + 130 * (1 - d); }
            if (s.FullScreen)
            {
                // Subtitles stand in the lower middle, the controls of a player along the lower edge.
                Rect low = new Rect(s.Monitor.X + s.Monitor.Width * 0.18, s.Monitor.Y + s.Monitor.Height * 0.68, s.Monitor.Width * 0.64, s.Monitor.Height * 0.32); if ((m = Touch(card, low)) > 0) v += 250 + 500 * m; if (fy > 0.5) v += 50; v += 10 * (1 - fx);
                if (s.Chosen.HasValue && Math.Abs(fx - s.Chosen.Value.X) < 0.02 && Math.Abs(fy - s.Chosen.Value.Y) < 0.02) v -= 80; return v;
            }
            v += (s.Map == null ? 90 : 30) * Touch(card, s.Main);
            return v + (fx >= 0.5 ? 52 * (1 - fx) : 14 + 24 * fx) + 12 * Math.Abs(fy - 0.7);          // right, then left; the middle last. A little low, so that a longer answer can grow upwards from the same line
        }
        static double Distance(Rect a, Rect b) { double x = Math.Max(0, Math.Max(b.Left - a.Right, a.Left - b.Right)), y = Math.Max(0, Math.Max(b.Top - a.Bottom, a.Top - b.Bottom)); return Math.Sqrt(x * x + y * y); }

        /// <summary>Where a card that the user let go of stands, as a part of the room it has. For ChosenPlaces.Set.</summary>
        public static Point PartOf(UiMonitor m, Rect card)
        {
            double k = m.Scale, l = m.Work.Left + Edge * k, r = m.Work.Right - Edge * k - card.Width, t = m.Work.Top + (Edge + Head) * k, b = m.Work.Bottom - Edge * k - card.Height; return new Point(r <= l ? 0.5 : Hold((card.X - l) / (r - l)), b <= t ? 0.5 : Hold((card.Y - t) / (b - t)));
        }
    }

    /// <summary>Where the user dragged the card, for each program. Only the name of the program and two numbers are stored. Safe from any thread.</summary>
    public sealed class ChosenPlaces
    {
        public sealed class Place { public double X { get; set; } public double Y { get; set; } public long Used { get; set; } }
        public const int Most = 50;
        readonly object gate = new object(); readonly string file; readonly Dictionary<string, Place> all = new Dictionary<string, Place>(); long clock;

        public ChosenPlaces() : this(Path.Combine(Settings.Home, "places.json")) { }
        public ChosenPlaces(string file)
        {
            this.file = file;
            try
            {
                if (!File.Exists(file)) return; var read = new JavaScriptSerializer().Deserialize<Dictionary<string, Place>>(File.ReadAllText(file, Encoding.UTF8)); if (read == null) return;
                foreach (var e in read) if (e.Value != null && Good(e.Value.X) && Good(e.Value.Y) && Key(e.Key).Length > 0) { all[Key(e.Key)] = e.Value; clock = Math.Max(clock, e.Value.Used); } Trim();
            }
            catch (Exception e) { ErrorLog.Write("card places", e); }                 // the card then finds its places by itself
        }
        static bool Good(double v) { return v >= 0 && v <= 1; }
        static string Key(string program) { return (program ?? "").Trim().ToLowerInvariant(); }

        public int Count { get { lock (gate) return all.Count; } }
        public Point? Get(string program) { lock (gate) { Place p; if (!all.TryGetValue(Key(program), out p)) return null; return new Point(p.X, p.Y); } }

        /// <summary>The user let go of the card here. Programs that Süzül must not touch are not written down.</summary>
        public void Set(string program, UiMonitor m, Rect card)
        {
            string key = Key(program); if (key.Length == 0 || key.Length > 100 || card.IsEmpty || Safety.IsBlockedProcess(key)) return; Point p = AnswerPlacer.PartOf(m, card);
            lock (gate) { all[key] = new Place { X = Math.Round(p.X, 4), Y = Math.Round(p.Y, 4), Used = ++clock }; Trim(); Save(); }
        }
        /// <summary>The card finds its place by itself again: in this program, or everywhere.</summary>
        public void Forget(string program) { lock (gate) if (all.Remove(Key(program))) Save(); }
        public void Forget() { lock (gate) { all.Clear(); Save(); } }

        // Lock held.
        void Trim() { while (all.Count > Most) { string oldest = null; long t = long.MaxValue; foreach (var e in all) if (e.Value.Used < t) { t = e.Value.Used; oldest = e.Key; } all.Remove(oldest); } }
        void Save()
        {
            try
            {
                string t = file + ".tmp"; byte[] b = new UTF8Encoding(false).GetBytes(new JavaScriptSerializer().Serialize(all)); using (var f = File.Create(t)) { f.Write(b, 0, b.Length); f.Flush(true); }
                if (File.Exists(file)) File.Replace(t, file, null); else File.Move(t, file);
            }
            catch (Exception e) { ErrorLog.Write("card places", e); }                 // it still counts until Süzül closes
        }
    }
}
