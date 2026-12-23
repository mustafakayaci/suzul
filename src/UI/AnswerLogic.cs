// Decisions of the answer card that need no window: what the text says, how fast it is written, how long it stays, where it stands.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;

namespace Suzul
{
    /// <summary>A piece of a paragraph with one look.</summary>
    public sealed class AnswerRun { public string Text = ""; public bool Bold, Code; }

    /// <summary>A paragraph or one entry of a list.</summary>
    public sealed class AnswerBlock
    {
        public string Marker;                     // "•" or "2."; null: a normal paragraph
        public bool Gap;                          // an empty line stands before it
        public readonly List<AnswerRun> Runs = new List<AnswerRun>();
        public string Text { get { var b = new StringBuilder(); foreach (AnswerRun r in Runs) b.Append(r.Text); return b.ToString(); } }
    }

    /// <summary>The words of an answer. Only paragraphs, lists, **bold** and `code` mean something; everything else, HTML and links too, is shown as the plain characters it is.</summary>
    public static class AnswerText
    {
        public const int Longest = 4000;          // the brain is asked for 1500 at most; anything longer than this is cut
        const int EchoLength = 36, SpokenLength = 420;
        static readonly Regex item = new Regex(@"^\s{0,8}[-*•–]\s+(?=\S)", RegexOptions.CultureInvariant), number = new Regex(@"^\s{0,8}(\d{1,2})[.)]\s+(?=\S)", RegexOptions.CultureInvariant), fence = new Regex(@"^\s*```\s*[\w#+-]*\s*$", RegexOptions.CultureInvariant), heading = new Regex(@"^\s{0,3}#{1,6}\s+(?=\S)", RegexOptions.CultureInvariant);

        /// <summary>Without characters that are not text: control codes, and the marks that turn the reading direction and can hide what is said.</summary>
        static string Clean(string s)
        {
            var b = new StringBuilder(); s = (s ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Replace('\t', ' ');
            foreach (char c in s) if (c == '\n' || !(char.IsControl(c) || c >= '\u202A' && c <= '\u202E' || c >= '\u2066' && c <= '\u2069' || c == '\uFEFF' || c == '\u200E' || c == '\u200F')) b.Append(c);
            s = b.ToString().Trim(); if (s.Length <= Longest) return s;
            int n = Longest; if (char.IsHighSurrogate(s[n - 1])) n--; return s.Substring(0, n).TrimEnd() + "…";
        }

        public static List<AnswerBlock> Parse(string text)
        {
            var l = new List<AnswerBlock>(); bool gap = false; int counted = 0;       // counted: the last number of a list; "3. adımdaki yazı ..." after a list of four is a sentence
            foreach (string line in Clean(text).Split('\n'))
            {
                string s = line.TrimEnd(); if (s.Trim().Length == 0) { gap = l.Count > 0; continue; }
                if (fence.IsMatch(s)) continue;                       // the fence of a code block says nothing
                var b = new AnswerBlock { Gap = gap }; gap = false; Match m = item.Match(s), n = m.Success ? Match.Empty : number.Match(s), h = heading.Match(s); bool bold = false;
                if (m.Success) { b.Marker = "•"; s = s.Substring(m.Length); }
                else if (n.Success && Counts(n.Groups[1].Value, ref counted, !b.Gap && l.Count > 0 && l[l.Count - 1].Marker != null)) { b.Marker = n.Groups[1].Value + "."; s = s.Substring(n.Length); }
                else if (h.Success) { s = s.Substring(h.Length).Replace("**", ""); bold = true; b.Gap = l.Count > 0; }
                else s = s.Trim();
                Inline(b.Runs, s, bold); if (b.Text.Trim().Length > 0) l.Add(b); else gap = l.Count > 0;
            }
            return l;
        }

        /// <summary>A list begins at 0 or 1 and goes on with the next number. inside: the line before is an entry already.</summary>
        static bool Counts(string number, ref int counted, bool inside) { int n = int.Parse(number, System.Globalization.CultureInfo.InvariantCulture); if (n > 1 && n != counted + 1 && !inside) return false; counted = n; return true; }

        // A mark counts only when its partner follows and there is text between them: "2 ** 3" and a lone ` stay as they are.
        static void Inline(List<AnswerRun> runs, string s, bool bold)
        {
            int from = 0, i = 0;
            while (i < s.Length)
            {
                int end = -1, mark = 0; bool code = false;
                if (s[i] == '`') { end = s.IndexOf('`', i + 1); mark = 1; code = true; if (end == i + 1) end = -1; }
                else if (s[i] == '*' && i + 2 < s.Length && s[i + 1] == '*' && s[i + 2] != '*' && !char.IsWhiteSpace(s[i + 2]) && (i == 0 || !char.IsLetterOrDigit(s[i - 1]) && s[i - 1] != '*'))
                {
                    end = s.IndexOf("**", i + 2, StringComparison.Ordinal); mark = 2; if (end >= 0 && char.IsWhiteSpace(s[end - 1])) end = -1;
                }
                if (end < 0) { i++; continue; }
                Add(runs, s.Substring(from, i - from), bold, false); string inner = s.Substring(i + mark, end - i - mark);
                if (code) Add(runs, inner, bold, true); else Inline(runs, inner, true);
                i = from = end + mark;
            }
            Add(runs, s.Substring(from), bold, false);
        }
        static void Add(List<AnswerRun> runs, string s, bool bold, bool code) { if (s.Length > 0) runs.Add(new AnswerRun { Text = s, Bold = bold, Code = code }); }

        /// <summary>The words without their marks: for the clipboard and for screen readers.</summary>
        public static string Plain(string text)
        {
            var b = new StringBuilder();
            foreach (AnswerBlock x in Parse(text)) { if (b.Length > 0) b.Append(x.Gap ? "\n\n" : "\n"); if (x.Marker != null) b.Append(x.Marker == "•" ? "-" : x.Marker).Append(' '); b.Append(x.Text); }
            return b.ToString();
        }

        /// <summary>What the bar shows while the card has the whole answer: the first sentence, short.</summary>
        public static string Echo(string text)
        {
            List<AnswerBlock> l = Parse(text); if (l.Count == 0) return ""; string s = (l[0].Marker == null || l[0].Marker == "•" ? "" : l[0].Marker + " ") + l[0].Text.Trim(); int stop = SentenceEnd(s, 0);
            bool more = l.Count > 1 || stop < s.Length; if (Wide(s.Substring(0, stop)) <= EchoLength) return more && !Ends(s[stop - 1]) ? s.Substring(0, stop).TrimEnd(Loose) + "…" : s.Substring(0, stop);
            int most = 0; for (int w = 0; most < s.Length && (w += Han.Is(s[most]) || Han.Sign(s[most]) ? 2 : 1) < EchoLength; most++) { } int cut = s.LastIndexOf(' ', Math.Min(most, s.Length - 1)); if (cut < most / 2) { cut = most; if (char.IsHighSurrogate(s[cut - 1])) cut--; }
            return s.Substring(0, cut).TrimEnd(Loose) + "…";
        }
        static readonly char[] Loose = " ,;:-，、；：".ToCharArray();
        /// <summary>The room it takes: a Chinese letter is twice as wide.</summary>
        static int Wide(string s) { int n = s.Length; foreach (char c in s) if (Han.Is(c) || Han.Sign(c)) n++; return n; }

        /// <summary>What is read aloud: whole sentences from the beginning. Nobody wants to hear a page before the next command.</summary>
        public static string Spoken(string text)
        {
            var b = new StringBuilder();
            foreach (AnswerBlock x in Parse(text))
            {
                string s = x.Text.Trim(); if (b.Length > 0 && Han.Length(b.ToString()) + Han.Length(s) > SpokenLength) break;
                if (Han.Length(s) > SpokenLength) { int most = Han.Fit(s, SpokenLength), at = 0, next; while (at < s.Length && (next = SentenceEnd(s, at)) <= most) at = next; if (at == 0) { at = s.LastIndexOf(' ', most); if (at <= most / 2) at = most; } return b.Append(s.Substring(0, at).Trim()).ToString(); }
                if (b.Length > 0) { char end = b[b.Length - 1]; b.Append(Han.Sign(end) ? "" : Han.Is(end) ? "。" : Ends(end) || end == ':' ? " " : ". "); } b.Append(s);
            }
            return b.ToString();
        }

        static bool Ends(char c) { return c == '.' || c == '!' || c == '?' || c == '…' || c == '。' || c == '！' || c == '？'; }
        /// <summary>After the next end of a sentence. "14.30", "3. kat" and "dosya.txt" have none inside.</summary>
        static int SentenceEnd(string s, int from)
        {
            for (int i = from; i < s.Length; i++)
            {
                if (!Ends(s[i])) continue; int e = i + 1; while (e < s.Length && (Ends(s[e]) || s[e] == '"' || s[e] == '”' || s[e] == ')' || s[e] == '）' || s[e] == '」')) e++;
                if (e >= s.Length) return s.Length; if (Han.Sign(s[i])) return e;                    // Chinese has no space behind its full stop
                int n = e; while (n < s.Length && s[n] == ' ') n++;
                if (n > e && n < s.Length && !(s[i] == '.' && i > 0 && char.IsDigit(s[i - 1])) && !(s[i] == '.' && i > 1 && !char.IsLetterOrDigit(s[i - 2])) && !char.IsLower(s[n])) return e;
                i = e - 1;
            }
            return s.Length;
        }

        /// <summary>Time to read it, after it is written. A calm reader manages about 17 characters a second.</summary>
        public static int StayMs(int characters) { return (int)Math.Min(120000, 4000 + Math.Max(0, characters - 12) * 60L); }

        /// <summary>A reminder comes while the user looks elsewhere.</summary>
        public const int NoticeMs = 60000;
        /// <summary>The whole answer is there after this time, however long it is.</summary>
        public static int WriteMs(int characters) { return Math.Max(220, Math.Min(1100, 160 + characters * 6)); }
        /// <summary>How many characters stand there after so many ms. The first words are there at once; it slows down a little towards the end.</summary>
        public static double Written(double ms, int characters)
        {
            double t = Math.Max(0, Math.Min(1, ms / WriteMs(characters))), first = Math.Min(characters, 10); return first + (characters - first) * (0.75 * t + 0.25 * (1 - (1 - t) * (1 - t)));
        }
    }

    /// <summary>How long the card stays: the time to read counts down, but not while the mouse is on it or it is pinned.</summary>
    public sealed class AnswerClock
    {
        public const int AfterMouseMs = 3000;     // the mouse left: enough to notice that it was too early
        double left; long last; bool hover, pinned, open;
        public double Left { get { return left; } }
        public bool Hover { get { return hover; } }
        public bool Pinned { get { return pinned; } }

        public void Start(long now, double ms, bool stays) { left = ms; last = now; pinned = false; open = stays; }
        /// <summary>The user is reading: moved the mouse over it, or scrolled.</summary>
        public void Mouse(bool on, long now) { Count(now); if (hover && !on) left = Math.Max(left, AfterMouseMs); hover = on; }
        public void Pin(bool on, long now) { Count(now); if (pinned && !on) left = Math.Max(left, AfterMouseMs); pinned = on; }
        void Count(long now) { if (now <= last) return; if (!hover && !pinned && !open) left -= Math.Max(0, now - last); last = now; }
        /// <summary>True when it may go.</summary>
        public bool Over(long now) { Count(now); return !hover && !pinned && !open && left <= 0; }
    }

    /// <summary>Where the card stands. Everything in physical pixels, sizes of the card in units of its screen.</summary>
    public static class AnswerPlace
    {
        public const double Narrow = 360, Wide = 620, PadX = 28, PadTop = 58, PadBottom = 30;       // Pad: room of the window around the card, for the companion, the buttons and the shadow
        /// <summary>The bar opens to this height when it has something to say; the card leaves room for it from the start.</summary>
        const double BarHeight = 86, Gap = 10, Edge = 16, Label = 96;

        /// <summary>The widest a text of this length should run: a few words stay a small card, a long answer gets readable lines.</summary>
        public static double WidthFor(int characters) { return characters <= 110 ? 440 : characters <= 320 ? 520 : Wide; }
        public static double Highest(UiMonitor m) { return Math.Max(120, Math.Floor(m.Work.Height / m.Scale * 0.5)); }
        public static double Widest(UiMonitor m) { return Math.Min(Wide, m.Work.Width / m.Scale - 2 * Edge); }

        /// <summary>Lower middle, above the bar. When that would lie on what was pointed at, the nearest place beside or above it.</summary>
        public static Rect Place(UiMonitor m, Size card, Rect bar, Rect about)
        {
            double k = m.Scale, w = Math.Round(card.Width * k), h = Math.Round(card.Height * k), top = (PadTop - 14) * k; Rect work = m.Work; work.Inflate(-Edge * k, -Edge * k); if (work.IsEmpty || work.Width < w) work = new Rect(m.Work.X + (m.Work.Width - w) / 2, m.Work.Y, w, m.Work.Height);
            bool here = !bar.IsEmpty && bar.IntersectsWith(m.Bounds); Rect keep = here ? Grown(bar, m) : Rect.Empty;
            Rect far = about.IsEmpty || !about.IntersectsWith(m.Bounds) ? Rect.Empty : Rect.Intersect(about, m.Bounds);
            if (!far.IsEmpty && far.Width * far.Height > 0.45 * m.Bounds.Width * m.Bounds.Height) far = Rect.Empty;             // the whole window was meant: no place is clear of that
            Rect near = far; if (!far.IsEmpty) near.Inflate(Label * k, Label * 0.7 * k);                                        // the arrow or the frame, and its words
            double low = work.Bottom - h; if (here && keep.Top > m.Work.Y + m.Work.Height / 2 && keep.Top - Gap * k - h > work.Top) low = keep.Top - Gap * k - h;
            double high = work.Top + top, mid = work.X + (work.Width - w) / 2, left = work.Left, right = work.Right - w, centre = work.Y + (work.Height - h) / 2;
            var tries = new List<Point> { new Point(mid, low), new Point(left, low), new Point(right, low), new Point(mid, near.IsEmpty || near.Top - h - 4 * k < high ? high : near.Top - h - 4 * k), new Point(mid, high), new Point(left, centre), new Point(right, centre), new Point(left, high), new Point(right, high) };
            foreach (Rect clear in far.IsEmpty ? new[] { Rect.Empty } : new[] { near, far })
                foreach (Point p in tries) { var r = new Rect(Math.Round(p.X), Math.Round(p.Y), w, h); if (!LabelPlacer.Cuts(r, clear) && !Hits(r, keep)) return r; }
            return LabelPlacer.Into(new Rect(Math.Round(mid), Math.Round(low), w, h), m.Work);
        }
        static bool Hits(Rect r, Rect bar) { return !bar.IsEmpty && LabelPlacer.Cuts(r, bar); }

        /// <summary>The bar as high as it gets with one line of text. It grows away from the edge it stands at.</summary>
        static Rect Grown(Rect bar, UiMonitor m)
        {
            double h = Math.Max(bar.Height, BarHeight * m.Scale); bool down = bar.Y + bar.Height / 2 < m.Work.Y + m.Work.Height / 3; return new Rect(bar.X, down ? bar.Top : bar.Bottom - h, bar.Width, h);
        }

        /// <summary>The window around a card: the same size for every answer on a screen, so that one answer can turn into the next. It stays on its screen, else Windows would scale it for the neighbour.</summary>
        public static Rect Window(UiMonitor m, Rect card)
        {
            double k = m.Scale, w = Math.Min(m.Bounds.Width, Math.Round((Wide + 2 * PadX) * k)), h = Math.Min(m.Bounds.Height, Math.Round((Highest(m) + PadTop + PadBottom) * k));
            double x = card.X + (card.Width - w) / 2, y = card.Bottom + PadBottom * k - h;
            return new Rect(Math.Round(Math.Max(m.Bounds.Left, Math.Min(m.Bounds.Right - w, x))), Math.Round(Math.Max(m.Bounds.Top, Math.Min(m.Bounds.Bottom - h, y))), w, h);
        }

        /// <summary>What notes on the screen keep free: the bar, together with the card that stands on it.</summary>
        public static Rect Free(Rect bar, Rect card)
        {
            if (card.IsEmpty) return bar; if (bar.IsEmpty) return card;
            bool stacked = card.Left < bar.Right && bar.Left < card.Right && Math.Abs(bar.Top - card.Bottom) < 160; return stacked ? Rect.Union(bar, card) : card;
        }
    }
}
