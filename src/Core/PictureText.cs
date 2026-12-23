// "Şu resimdeki yazıyı kopyala": text out of a picture, a video or a place the user draws. Windows' own recognition reads it on this PC,
// it goes to the clipboard and onto the card. Claude gets it only when the user goes on with it ("bunu çevir").
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using System.Windows.Automation;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    /// <summary>Recognised lines in the order a person reads them.</summary>
    static class ReadingOrder
    {
        /// <summary>Words that stand together on one height.</summary>
        sealed class Bit { public string Text; public double L, T, R, B; public double H { get { return B - T; } } public double Mid { get { return (T + B) / 2; } } }

        static double Median(IEnumerable<double> v) { var l = v.OrderBy(delegate(double x) { return x; }).ToList(); return l.Count == 0 ? 0 : l[(l.Count - 1) / 2]; }

        public static string Text(IEnumerable<OcrLine> lines)
        {
            var bits = new List<Bit>(); foreach (OcrLine l in lines) Cut(l, bits); bits.RemoveAll(delegate(Bit b) { return !b.Text.Any(char.IsLetterOrDigit) && b.Text.Length < 3; });      // a dot or a line of the drawing
            if (bits.Count == 0) return ""; if (bits.Count > 1500) bits = bits.GetRange(0, 1500);
            var b0 = new StringBuilder(); Block(bits, Median(bits.Select(delegate(Bit b) { return b.H; })), b0, 0); return string.Join("\n", Joined(b0.ToString()).Split('\n').Select(Han.Join).ToArray());
        }

        /// <summary>The recogniser sometimes reads straight across two columns; a wide gap ends the piece.</summary>
        static void Cut(OcrLine line, List<Bit> to)
        {
            List<OcrWord> w = line.Words.OrderBy(delegate(OcrWord x) { return x.Bounds.X; }).ToList(); if (w.Count == 0) return; double h = Median(w.Select(delegate(OcrWord x) { return x.Bounds.Height; })); Bit b = null; double end = 0;
            foreach (OcrWord x in w)
            {
                if (b != null && x.Bounds.X - end > 1.9 * h) { to.Add(b); b = null; }
                if (b == null) b = new Bit { Text = x.Text, L = x.Bounds.Left, T = x.Bounds.Top, R = x.Bounds.Right, B = x.Bounds.Bottom }; else { b.Text += " " + x.Text; b.T = Math.Min(b.T, x.Bounds.Top); b.B = Math.Max(b.B, x.Bounds.Bottom); b.R = Math.Max(b.R, x.Bounds.Right); }
                end = x.Bounds.Right;
            }
            to.Add(b);
        }

        static List<List<Bit>> Rows(List<Bit> bits)
        {
            var rows = new List<List<Bit>>(); foreach (Bit b in bits.OrderBy(delegate(Bit x) { return x.Mid; }))
            {
                List<Bit> r = rows.Count == 0 ? null : rows[rows.Count - 1]; if (r != null) { double t = r.Average(delegate(Bit x) { return x.T; }), e = r.Average(delegate(Bit x) { return x.B; }), over = Math.Min(e, b.B) - Math.Max(t, b.T); if (over < 0.5 * Math.Min(e - t, b.H)) r = null; } if (r == null) rows.Add(r = new List<Bit>()); r.Add(b);
            }
            foreach (List<Bit> r in rows) r.Sort(delegate(Bit x, Bit y) { return x.L.CompareTo(y.L); }); return rows;
        }

        // From top to bottom: as many rows as possible that stand in columns are read column by column, everything else row by row.
        static void Block(List<Bit> bits, double h, StringBuilder to, int depth)
        {
            List<List<Bit>> rows = Rows(bits); double last = double.NaN; List<double> steps = new List<double>(); for (int i = 1; i < rows.Count; i++) { double g = rows[i].Min(delegate(Bit x) { return x.T; }) - rows[i - 1].Max(delegate(Bit x) { return x.B; }); if (g > 0) steps.Add(g); } double step = Median(steps);
            for (int i = 0; i < rows.Count; i++)
            {
                double x = 0; int j = depth > 5 ? i : Math.Min(rows.Count, i + 160) - 1; for (; j > i; j--) if (Gutter(rows, i, j, h, out x)) break;
                double top = rows[i].Min(delegate(Bit b) { return b.T; });
                if (to.Length > 0) { to.Append('\n'); if (!double.IsNaN(last) && top - last > Math.Max(0.75 * h, 1.7 * step)) to.Append('\n'); }
                if (j > i)
                {
                    List<Bit> all = rows.GetRange(i, j - i + 1).SelectMany(delegate(List<Bit> r) { return r; }).ToList(); double at = x;
                    var one = new StringBuilder(); Block(all.Where(delegate(Bit b) { return (b.L + b.R) / 2 < at; }).ToList(), h, one, depth + 1); var two = new StringBuilder(); Block(all.Where(delegate(Bit b) { return (b.L + b.R) / 2 >= at; }).ToList(), h, two, depth + 1);
                    to.Append(one).Append("\n\n").Append(two); last = all.Max(delegate(Bit b) { return b.B; }); i = j; continue;
                }
                for (int k = 0; k < rows[i].Count; k++) { if (k > 0) to.Append(rows[i][k].L - rows[i][k - 1].R > 1.5 * h ? '\t' : ' '); to.Append(rows[i][k].Text); } last = rows[i].Max(delegate(Bit b) { return b.B; });
            }
        }

        /// <summary>A free strip from the first of these rows to the last, with running text on both sides. A table has short entries that stand on the same height, so it stays row by row.</summary>
        static bool Gutter(List<List<Bit>> rows, int from, int to, double h, out double at)
        {
            at = 0; var l = new List<Bit>(); for (int i = from; i <= to; i++) l.AddRange(rows[i]); if (l.Count < 4) return false; l.Sort(delegate(Bit a, Bit b) { return a.L.CompareTo(b.L); }); double end = l[0].R;
            for (int i = 1; i < l.Count; i++)
            {
                if (l[i].L - end >= 1.0 * h)
                {
                    double x = (l[i].L + end) / 2; List<Bit> left = l.GetRange(0, i), right = l.GetRange(i, l.Count - i); if (left.Count >= 2 && right.Count >= 2 && Side(rows[from], x) && Side(rows[to], x))
                    {
                        int pairs = 0, level = 0; for (int r = from; r <= to; r++) { Bit a = rows[r].LastOrDefault(delegate(Bit b) { return b.R < x; }), c = rows[r].FirstOrDefault(delegate(Bit b) { return b.L > x; }); if (a == null || c == null) continue; pairs++; if (Math.Abs(a.Mid - c.Mid) < 0.22 * h) level++; }
                        bool prose = Median(left.Select(delegate(Bit b) { return b.R - b.L; })) > 7 * h && Median(right.Select(delegate(Bit b) { return b.R - b.L; })) > 7 * h;
                        if (prose && Math.Min(Extent(left), Extent(right)) > 0.4 * Math.Max(Extent(left), Extent(right)) || level * 2 < pairs && pairs > 1) { at = x; return true; }
                    }
                }
                end = Math.Max(end, l[i].R);
            }
            return false;
        }
        static bool Side(List<Bit> row, double x) { return row.Count > 1 || row[0].R < x || row[0].L > x; }
        static double Extent(List<Bit> l) { return l.Max(delegate(Bit b) { return b.B; }) - l.Min(delegate(Bit b) { return b.T; }); }

        static readonly Regex split = new Regex(@"(?<=\p{L}{2})[-‐¬\u00AD][ \t]*\n+[ \t]*(\p{Ll}+[.,;:!?]?)[ \t]?(\n?)", RegexOptions.CultureInvariant);
        /// <summary>"bilgi-" at the end of a line and "sayar" on the next are one word. "e-posta" and "Ankara-İstanbul" keep their sign.</summary>
        internal static string Joined(string s) { return split.Replace(s, delegate(Match m) { return m.Groups[1].Value + "\n"; }).Trim('\n', ' ', '\t'); }
    }

    /// <summary>Safe from any thread; one picture at a time.</summary>
    public sealed class PictureText
    {
        const int KeepMs = 180000;               // "bunu çevir" means the text of the picture for this long, in the same window
        const double Tall = 19;                  // pixels of a word at which the recogniser is at its best, see TextTests
        readonly Eyes eyes; readonly object gate = new object(); string last; IntPtr lastWindow; long lastAt; string lastWant; long askedAt = long.MinValue / 2;

        /// <summary>Lets the user draw a rectangle; null when it was given up.</summary>
        public Func<Func<bool>, Rect?> Pick; internal int AgainMs = 400;
        /// <summary>The coarse map of the screen around this point: it knows where a film runs. May be null.</summary>
        public Func<IntPtr, ScreenMap> Map = delegate { return null; };
        internal Func<Shot> Whole; internal Func<Func<bool>, List<Rect>> Places; internal Func<Point?> Pointer; internal Func<Rect, Shot> Screen; internal Func<IntPtr, string> Hidden; internal Func<IntPtr> Target; internal Func<IntPtr, Rect> Bounds = delegate(IntPtr h) { Native.RECT r = Native.VisibleBounds(h); return new Rect(r.Left, r.Top, Math.Max(0, r.Width), Math.Max(0, r.Height)); }; internal Func<string, bool> Copy = ClipboardWork.Set; internal Func<Bitmap, Func<bool>, string> Reads;
        internal Func<long> Clock = delegate { return System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency; };

        /// <summary>A picture and where it stands on the screen.</summary>
        internal sealed class Shot : IDisposable { public Bitmap Picture; public Rect Area; public void Dispose() { if (Picture != null) Picture.Dispose(); } }

        public PictureText(Eyes eyes)
        {
            this.eyes = eyes; Target = delegate { return eyes.Target; }; Reads = Read; Screen = OffScreen;
            Whole = delegate { Rect a; Bitmap b = eyes.Picture(out a); return b == null ? null : new Shot { Picture = b, Area = a }; };
            Places = delegate(Func<bool> stop) { return eyes.PicturePlaces(stop); };
            Pointer = delegate { try { Native.POINT p = Native.Cursor(); return new Point(p.X, p.Y); } catch (System.ComponentModel.Win32Exception) { return null; } };
            Hidden = delegate(IntPtr h) { return Safety.IsBlockedWindow(h) || PrivateWindow.IsAnnounced(h) ? "private" : null; };
        }

        // ---------------------------------------------------------------- words

        enum Where { Picture, Video, Screen, Drawn }
        const string Things = @"(?<t>yazi(?:yi|lari|larini|sini)?|metni|metinleri|yazanlari|yazani|yazilanlari|sozleri|sozu|cumleyi|cumleleri|numara(?:yi|lari|sini)|telefon numarasini|telefonu|linki|baglantiyi|adresi|web adresini|mail adresini|maili|e-postayi|e-posta adresini|kodu)";
        const string Does = @"(?<v>kopyala|al|cikar|cikart|yakala|ver|oku|goster|metne cevir|yaziya cevir|metne donustur|yaziya donustur)";
        static readonly Regex tr = new Regex(@"^(?:(?:ekrandaki|buradaki|suradaki) )?(?:(?:su|bu|o|acik|acik olan) )?(?<p>(?:resim|fotograf|foto|gorsel|afis|poster|slayt|karikatur|ekran goruntusun)(?:deki|daki|taki|teki|de|da|ta|te|den|dan|tan|ten)|(?:resmin|fotografin|fotonun|gorselin|afisin|slaytin|videonun|filmin|ekranin)(?: (?:icindeki|ustundeki|uzerindeki))?|(?:video|film|klip|dizi)(?:deki|daki|taki|teki|de|da|den|dan)|ekran(?:daki|da|dan)|(?:sectigim|sececegim|cizdigim|cizecegim|isaretledigim) (?:yerdeki|alandaki|kisimdaki|bolgedeki|yerden|alandan))(?: (?:olan|yazan|gecen|gorunen|butun|tum))* " + Things + "(?<s> secerek)? " + Does + "$", RegexOptions.CultureInvariant);
        static readonly Regex en = new Regex(@"^(?<v>copy|get|grab|extract|take|read|show|pull|scan)(?: me)?(?: all)?(?: (?:the|this|that))? (?<t>text|words|writing|letters|numbers?|phone number|link|web address|address|email(?: address)?|code)(?: (?:that is|that's|shown|written))? (?:in|from|on|of|off|off of|out of|inside)(?: (?:the|this|that|my))? (?<p>picture|pic|image|photo|photograph|screenshot|poster|sign|slide|video|movie|film|clip|screen|area i (?:select|choose|draw|pick)|place i (?:select|choose|draw|pick)|area)$", RegexOptions.CultureInvariant);
        static readonly Sentences draw = new Sentences().Add("draw", "(ekrandan/ekranda) (yazı/metin/yazıyı) (seçeyim/seçeceğim); (yazıyı/yazının yerini/yerini) (ben /)seçeyim; (kopyalanacak/okunacak) (yazıyı/yeri) (ben /)seçeyim; (yazıyı/metni) seçerek kopyala; let me (select/choose/draw) (the text/the area/the place); (select/choose) (the/an) area to copy").Add("again", "(ben/dur ben/yok ben/hayır ben/) (seçeyim/çizeyim/göstereyim); (yeri/başka yer/başka bir yer) seçeyim; let me (select/choose/draw) (it/)");

        /// <summary>Speech recognition writes "resim deki".</summary>
        static readonly Regex split = new Regex(@"\b(resim|fotograf|foto|gorsel|afis|poster|video|film|klip|ekran) ([dt][ea]ki)\b", RegexOptions.CultureInvariant);
        /// <summary>null: not about text in a picture.</summary>
        internal IntentResult Resolve(List<Word> l)
        {
            if (l.Count > 12 || Polite.Quotes(l)) return null; string special = draw.Find(l); Where w; string want = "text"; bool copy = true;
            if (special == "again") { string before; lock (gate) before = Clock() - askedAt < 60000 ? lastWant : null; if (before == null) return null; want = before; w = Where.Drawn; }
            else if (special == "draw") w = Where.Drawn;
            else
            {
                string s = split.Replace(Polite.Join(Verbs.Plain(l)), "$1$2"), raw = split.Replace(Polite.Join(Plain(l)), "$1$2"); Match m = tr.Match(raw); if (!m.Success) m = tr.Match(s); bool turkish = m.Success; if (!turkish) m = en.Match(Polite.Join(l)); if (!m.Success) return null; string p = m.Groups["p"].Value, t = m.Groups["t"].Value, v = m.Groups["v"].Value;
                w = m.Groups["s"].Success || p.StartsWith("sec", StringComparison.Ordinal) || p.StartsWith("ciz", StringComparison.Ordinal) || p.StartsWith("isaret", StringComparison.Ordinal) || p.StartsWith("area", StringComparison.Ordinal) || p.StartsWith("place", StringComparison.Ordinal) ? Where.Drawn : p.StartsWith("ekran", StringComparison.Ordinal) && !p.StartsWith("ekran goruntusu", StringComparison.Ordinal) || p == "screen" ? Where.Screen : Regex.IsMatch(p, "^(video|film|klip|dizi|movie|clip)") ? Where.Video : Where.Picture;
                want = Regex.IsMatch(t, "^(telefon|phone)") ? "phone" : Regex.IsMatch(t, "^(numara|number|kod|code)") ? "number" : Regex.IsMatch(t, "^(link|baglanti|web)") ? "link" : Regex.IsMatch(t, "^(mail|e-posta|email)") ? "mail" : Regex.IsMatch(t, "^(adres|address)") ? "address" : "text"; copy = v != "oku" && v != "goster" && v != "read" && v != "show";
            }
            return new IntentResult { Complete = true, Act = delegate(ActContext c) { return Helpers.Say(Work(w, want, copy, c), true); } };
        }
        /// <summary>The words with "kopyalar mısın" as "kopyala": the helpers' own verbs do not know that one.</summary>
        static List<Word> Plain(List<Word> l)
        {
            int n = l.Count; string v; if (n > 1 && Phrases.QuestionTail.Contains(l[n - 1].Plain) && Phrases.Asked.TryGetValue(l[n - 2].Plain, out v)) { var r = l.GetRange(0, n - 1); r[n - 2] = Word.As(l[n - 2], v); return r; }
            if (n > 1 && l[n - 1].Plain == "istiyorum" && Phrases.Wished.TryGetValue(l[n - 2].Plain, out v)) { var r = l.GetRange(0, n - 1); r[n - 2] = Word.As(l[n - 2], v); return r; }
            if (Phrases.Imperative.TryGetValue(l[n - 1].Plain, out v)) { var r = l.GetRange(0, n); r[n - 1] = Word.As(l[n - 1], v); return r; } return l;
        }

        // ---------------------------------------------------------------- work

        static string No(string tr, string en) { return Settings.L(tr, en); }
        string Work(Where where, string want, bool copy, ActContext c)
        {
            if (!PixelReader.Available) return No("Windows'un yazı okuma özelliği bu bilgisayarda yok. Ayarlar > Zaman ve dil > Dil sayfasından Türkçe için “Optik karakter tanıma”yı ekleyebilirsin.", "Windows cannot read text in pictures on this PC. Add “Optical character recognition” for your language in Settings > Time & language > Language.");
            IntPtr h = Target(); lock (gate) { lastWant = want; askedAt = Clock(); }
            if (where != Where.Drawn) { if (h == IntPtr.Zero) return No("Önce yazının olduğu pencereyi aç.", "Open the window with the text first."); if (Hidden(h) != null) return No("Bu pencere özel, içini okumam.", "This window is private, I don't read it."); }
            Rect? place = null; List<Rect> found = null;
            if (where == Where.Picture || where == Where.Video)
            {
                c.Tell(where == Where.Video ? No("Videoya bakıyorum", "Looking at the video") : No("Resme bakıyorum", "Looking at the picture")); found = Candidates(h, where == Where.Video, c.Cancelled);
                for (int i = 0; i < 2 && found.Count == 0 && !c.Cancelled(); i++) { Thread.Sleep(AgainMs); found = Candidates(h, where == Where.Video, c.Cancelled); }      // browsers name what they show only after the first question
                if (c.Cancelled()) return ""; place = Choose(found, Pointer()); if (place == null) where = Where.Drawn;
            }
            Shot shot = null; Rect area = Rect.Empty;
            try
            {
                if (where == Where.Drawn)
                {
                    if (Pick == null) return No("Hangi resim olduğunu bulamadım.", "I could not tell which picture you mean."); c.Tell(No("Yazının çevresini çiz. Esc vazgeçer", "Draw around the text. Esc cancels")); Rect? r = Pick(c.Cancelled); if (c.Cancelled()) return ""; if (r == null) return No("Tamam, vazgeçtim.", "All right, never mind."); area = r.Value; shot = Screen(area); h = Target();
                }
                else
                {
                    shot = Whole(); area = place ?? (shot == null ? Rect.Empty : shot.Area); if (shot != null) { Shot part = CutOut(shot, area); shot.Dispose(); shot = part; if (part != null && Pictures.IsBlack(part.Picture)) { part.Dispose(); shot = Screen(area); } }            // some players show nothing when their window is asked for a picture
                }
                if (shot == null) return No("Orayı göremiyorum. Pencere küçültülmüş ya da ekran kilitli olabilir.", "I cannot see that place. The window may be minimized or the screen locked.");
                c.Tell(No("Yazıyı okuyorum", "Reading the text")); string text = Reads(shot.Picture, c.Cancelled); if (c.Cancelled()) return ""; lock (gate) askedAt = Clock();
                string hint = WindowsParts.OwnLetters && WindowsParts.NoReading != null ? "\n\n" + WindowsParts.NoReading : "";       // Chinese letters read as Turkish ones are only noise, and the user should know why
                if (string.IsNullOrEmpty(text)) return (where == Where.Drawn ? No("Orada okuyabildiğim bir yazı yok.", "There is no text there that I can read.") : No("Okuyabildiğim bir yazı bulamadım. “Seçeyim” dersen yerini sen çizersin.", "I found no text that I can read. Say “let me select” and draw the place yourself.")) + hint;
                return Told(text, want, copy, h) + hint;
            }
            finally { if (shot != null) shot.Dispose(); }
        }

        string Told(string text, string want, bool copy, IntPtr window)
        {
            string head = null; if (want != "text") { string part = want == "address" ? TextKinds.First(text, want) : string.Join("\n", TextKinds.All(text, want == "number" && TextKinds.All(text, "phone").Count > 0 ? "phone" : want).ToArray()); if (part.Length > 0) text = part; else head = No("Aradığını seçemedim, oradaki yazının hepsi bu", "I could not pick that out, so this is all the text there"); }
            lock (gate) { last = text; lastWindow = window; lastAt = Clock(); }
            if (copy && !Copy(text)) { copy = false; head = No("Panoyu başka bir program tutuyor, kopyalayamadım. Yazı bu", "Another program holds the clipboard, so I could not copy it. This is the text"); }
            string shown = text.Length <= 1500 ? text : text.Substring(0, char.IsHighSurrogate(text[1499]) ? 1499 : 1500).TrimEnd() + "…"; bool cut = shown.Length != text.Length;
            return (head != null ? head + (copy ? No(". Kopyalandı", ". It is copied") : "") : copy ? No("Kopyalandı, istediğin yere yapıştırabilirsin", "Copied, paste it where you like") : No("Burada yazan", "It says")) + (cut && copy ? No(" (kutuda başı görünüyor, tamamı panoda)", " (the card shows the beginning, all of it is on the clipboard)") : "") + ":\n\n" + shown;
        }

        /// <summary>For "bunu çevir" right after a picture: its text, when nothing is selected in that window. It cannot be edited there.</summary>
        public SelectedText OrLast(SelectedText selected, IntPtr window)
        {
            if (selected != null && (selected.State == Picked.Text || selected.State == Picked.Private)) return selected; string s; lock (gate) s = last != null && lastWindow == window && Clock() - lastAt <= KeepMs ? last : null; if (s == null) return selected; SelectedText t = SelectedText.Of(s); t.Fixed = true; return t;
        }

        // ---------------------------------------------------------------- which picture

        List<Rect> Candidates(IntPtr h, bool video, Func<bool> cancelled)
        {
            var l = new List<Rect>(); ScreenMap map = Map(h); Rect window = Bounds(h); Predicate<Rect> elsewhere = delegate(Rect r) { Rect both = Rect.Intersect(r, window); return both.IsEmpty || both.Width * both.Height < 0.7 * r.Width * r.Height; };
            if (map != null) { l.AddRange(Regions(map, video)); l.RemoveAll(elsewhere); if (video && l.Count == 0) { l.AddRange(Regions(map, false)); l.RemoveAll(elsewhere); } if (video && l.Count > 0) return l; }          // a film that stands still looks like a photo
            foreach (Rect r in Places(cancelled)) if (r.Width >= 90 && r.Height >= 50) l.Add(r); return l;
        }

        /// <summary>The one under the pointer, the innermost when several lie over each other; else the largest, when it stands out clearly. null: nobody can tell.</summary>
        internal static Rect? Choose(List<Rect> all, Point? pointer)
        {
            if (all == null || all.Count == 0) return null; var l = all.OrderByDescending(delegate(Rect r) { return r.Width * r.Height; }).ToList();
            if (pointer != null) { List<Rect> under = l.Where(delegate(Rect r) { return r.Contains(pointer.Value); }).ToList(); if (under.Count > 0) { Rect inner = under[under.Count - 1]; return inner.Width * inner.Height * 25 < under[0].Width * under[0].Height && under.Count > 1 ? under[under.Count - 2] : inner; } }       // a small sign on a large picture is not the picture
            Rect most = l[0]; double size = most.Width * most.Height; foreach (Rect r in l.Skip(1)) { Rect both = Rect.Intersect(r, most); if (!both.IsEmpty && both.Width * both.Height > 0.7 * r.Width * r.Height) continue; if (r.Width * r.Height > 0.6 * size) return null; } return most;
        }

        /// <summary>Films and photos that the map of the screen shows, in screen pixels.</summary>
        internal static List<Rect> Regions(ScreenMap m, bool video)
        {
            var found = new List<Rect>(); int w = m.Columns, h = m.Rows; var done = new bool[w * h]; double cw = m.Area.Width / w, ch = m.Area.Height / h;
            Func<int, int, bool> on = delegate(int x, int y) { return m.At(MapLayer.Motion, x, y) >= 0.9 || !video && m.At(MapLayer.Picture, x, y) >= 0.9; };
            for (int i = 0; i < w * h; i++)
            {
                if (done[i] || !on(i % w, i / w)) continue; int l = w, r = -1, t = h, b = -1, n = 0; var next = new Stack<int>(); next.Push(i); done[i] = true;
                while (next.Count > 0) { int a = next.Pop(), x = a % w, y = a / w; n++; l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y); foreach (int o in new[] { x > 0 ? a - 1 : -1, x < w - 1 ? a + 1 : -1, y > 0 ? a - w : -1, y < h - 1 ? a + w : -1 }) if (o >= 0 && !done[o] && on(o % w, o / w)) { done[o] = true; next.Push(o); } }
                int cells = (r - l + 1) * (b - t + 1); if (cells < 60 || n < 0.6 * cells || r - l < 6 || b - t < 4) continue; found.Add(Rect.Intersect(new Rect(m.Area.X + (l - 0.5) * cw, m.Area.Y + (t - 0.5) * ch, (r - l + 2) * cw, (b - t + 2) * ch), m.Area));      // half a cell more: the edge lies somewhere in it
            }
            return found;
        }

        // ---------------------------------------------------------------- pixels

        static Shot CutOut(Shot all, Rect area)
        {
            Rect r = Rect.Intersect(area, all.Area); if (r.IsEmpty || r.Width < 4 || r.Height < 4) return null; var p = Rectangle.Intersect(new Rectangle((int)(r.X - all.Area.X), (int)(r.Y - all.Area.Y), (int)Math.Ceiling(r.Width), (int)Math.Ceiling(r.Height)), new Rectangle(0, 0, all.Picture.Width, all.Picture.Height)); if (p.Width < 4 || p.Height < 4) return null;
            return new Shot { Picture = all.Picture.Clone(p, PixelFormat.Format32bppRgb), Area = new Rect(all.Area.X + p.X, all.Area.Y + p.Y, p.Width, p.Height) };
        }

        /// <summary>A place on the screen as the user sees it. What can be seen of private windows there is black.</summary>
        static Shot OffScreen(Rect area)
        {
            var r = new Rectangle((int)area.X, (int)area.Y, (int)Math.Round(area.Width), (int)Math.Round(area.Height)); if (r.Width < 4 || r.Height < 4 || r.Width > 16000 || r.Height > 16000) return null; var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb); bool good = false;
            try
            {
                using (Graphics g = Graphics.FromImage(b)) { IntPtr dc = g.GetHdc(); try { good = Native.CopyScreen(dc, 0, 0, r.Width, r.Height, r.X, r.Y); } finally { g.ReleaseHdc(dc); } if (good) Blacken(g, r, Native.TopWindows()); }
                return good ? new Shot { Picture = b, Area = area } : null;
            }
            finally { if (!good) b.Dispose(); }
        }
        static void Blacken(Graphics g, Rectangle area, List<IntPtr> windows)
        {
            using (var open = new Region(area))                       // what no window in front covers yet
                foreach (IntPtr h in windows)
                {
                    if (!Native.Shown(h) || Native.IsIconic(h) || (Native.ExStyle(h) & 0x20) != 0) continue; Native.RECT v = Native.VisibleBounds(h); var w = Rectangle.Intersect(area, new Rectangle(v.Left, v.Top, Math.Max(0, v.Width), Math.Max(0, v.Height))); if (w.Width <= 0 || w.Height <= 0) continue;
                    if (Safety.IsBlockedWindow(h) || PrivateWindow.IsAnnounced(h)) using (Region part = open.Clone()) { part.Intersect(w); part.Translate(-area.X, -area.Y); g.FillRegion(Brushes.Black, part); }
                    if ((Native.ExStyle(h) & 0x80000) == 0) open.Exclude(w);                    // one that can be seen through does not hide what is behind it
                }
        }

        /// <summary>The text in a picture, lines and columns as they are read. "" when there is none.</summary>
        internal static string Read(Bitmap b, Func<bool> cancelled)
        {
            int most = Math.Max(b.Width, b.Height); double limit = Math.Min(4, Math.Min(9000.0 / most, Math.Sqrt(3e7 / (b.Width * (double)b.Height)))), first = Math.Min(limit, b.Width * (double)b.Height < 2600000 ? 2 : 1); List<OcrLine> best = PixelReader.Read(b, 0, 0, cancelled, first); if (best == null) return "";
            // The first look tells how large the letters are; then they are read at the size that suits the recogniser.
            double tall = Height(best), size = Math.Min(limit, best.Count == 0 ? 3 : Math.Max(1, Tall / Math.Max(3, tall)));
            using (var words = new Judge())
            {
                double value = words.Value(best); if (Math.Abs(size / first - 1) > 0.15) { List<OcrLine> again = PixelReader.Read(b, 0, 0, cancelled, size); double v = again == null ? 0 : words.Value(again); if (v >= value) { best = again; value = v; } }
                // Much of it makes no sense: letters over a film or a photo. Only the light or only the dark parts of it may read better.
                if (value < 0.85 * Letters(best) || best.Count == 0)
                    foreach (bool light in new[] { true, false })
                    {
                        if (cancelled != null && cancelled()) return ""; using (Bitmap only = Only(b, light)) { List<OcrLine> other = PixelReader.Read(only, 0, 0, cancelled, size); double v = other == null ? 0 : words.Value(other); if (v > 1.05 * value) { best = other; value = v; } }
                    }
                if (best.Count > 0 && value < 0.3 * Letters(best)) return "";                  // leaves and bricks that look like letters
            }
            return ReadingOrder.Text(best);
        }

        /// <summary>How much of a recognised text makes sense, in letters.</summary>
        sealed class Judge : IDisposable
        {
            static readonly Regex word = new Regex(@"^[(""“'‘\[]*(?:\p{L}+(?:['’\-/]\p{L}+)*|[+\-]?[\d][\d.,:/%\-]*(?:['’]?\p{L}{1,4})?|[#@]?[\w.\-]+@?[\w.\-/]+\.\p{Ll}{2,}\S*)[)""”'’\].,;:!?…]*$", RegexOptions.CultureInvariant); static readonly char[] signs = " .,;:!?…()[]\"“”'’‘".ToCharArray();
            readonly Spelling.Dictionary own = new Spelling.Dictionary(Settings.Culture.Name), other = new Spelling.Dictionary(Settings.Culture.Name == "en-US" ? PixelReader.Reads == "tr" ? "tr-TR" : PixelReader.Reads : "en-US");
            public double Value(List<OcrLine> lines)
            {
                double v = 0; foreach (OcrLine l in lines) foreach (OcrWord w in l.Words)
                {
                    int n = w.Text.Count(char.IsLetterOrDigit); if (n == 0) { v -= 0.3; continue; } if (!word.IsMatch(w.Text)) { v -= 0.5 * n; continue; } string s = w.Text.Trim(signs); if (n < 3 || !s.All(char.IsLetter)) { v += n < 3 && s.All(char.IsLetter) ? 0.5 * n : n; continue; }
                    bool? a = own.Knows(s), b = a == true ? null : other.Knows(s); v += a == true || b == true ? n : a == null && b == null ? n : char.IsUpper(s[0]) ? 0.7 * n : 0.35 * n;          // a name is no mistake
                }
                return v;
            }
            public void Dispose() { own.Dispose(); other.Dispose(); }
        }

        /// <summary>Light letters, or dark ones, black on white; everything else goes.</summary>
        static Bitmap Only(Bitmap b, bool light)
        {
            byte[] p = Pictures.Bytes(b); var r = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppRgb); BitmapData d = r.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
            for (int i = 0; i + 3 < p.Length; i += 4) { int v = (p[i] * 29 + p[i + 1] * 150 + p[i + 2] * 77) >> 8, x = light ? 255 - (v - 165) * 255 / 60 : (v - 30) * 255 / 60; p[i] = p[i + 1] = p[i + 2] = (byte)Math.Max(0, Math.Min(255, x)); }
            try { System.Runtime.InteropServices.Marshal.Copy(p, 0, d.Scan0, p.Length); } finally { r.UnlockBits(d); } return r;
        }
        static double Height(List<OcrLine> l) { var h = l.SelectMany(delegate(OcrLine x) { return x.Words; }).Where(delegate(OcrWord w) { return w.Text.Length > 1; }).Select(delegate(OcrWord w) { return w.Bounds.Height; }).OrderBy(delegate(double x) { return x; }).ToList(); return h.Count == 0 ? 0 : h[h.Count / 2]; }
        static int Letters(List<OcrLine> l) { return l.Sum(delegate(OcrLine x) { return x.Text.Count(char.IsLetterOrDigit); }); }
    }
}
