// "Dün indirdiğim pdf'i aç", "fatura adlı dosyayı bul": finds files on this PC. Names of files stay here: a plan only holds a ticket
// ("open: found:3"), so neither Claude nor a log ever gets a path. Programs and scripts are never opened without a question.
using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Suzul
{
    internal sealed class FoundFile { public string Path; public DateTime Time; public string Name { get { return System.IO.Path.GetFileName(Path); } } }

    /// <summary>What the user is looking for.</summary>
    internal sealed class FileWish
    {
        public string Name = "";                             // part of the name, as said; "" for "the latest pdf"
        public string[] Types;                               // extensions; null: any document
        public string Where = "";                            // "", downloads, screenshots, desktop, documents, pictures, videos
        public DateTime? From, To;                           // local time
        public bool Latest, Sure;                            // Sure: it can only mean a file on disk, so "not found" is an answer. Else Claude may know better
        public bool Show;                                    // "bul", "göster"
        public bool Place;                                  // "nerede": the place is the answer, nothing is opened
    }

    public sealed class FileFinder
    {
        internal const int IndexMs = 700, WalkMs = 900, WalkMost = 40000, ListMs = 60000, TicketMs = 90000, MostShown = 6;
        readonly object gate = new object(); List<string> shown = new List<string>(); long shownAt = long.MinValue / 2;

        // The tests put pretend ones in their place.
        internal Func<FileWish, Func<bool>, List<FoundFile>> Index = AskIndex;
        internal Func<string, List<string>> Folders = KnownFolders;
        internal Func<long> Clock = Ticks;
        static long Ticks() { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; }

        // ---- tickets -------------------------------------------------------------------------------------------------
        sealed class Ticket { public string Path; public long At; }
        static readonly Dictionary<int, Ticket> tickets = new Dictionary<int, Ticket>(); static int lastTicket;
        internal static string NewTicket(string path)
        {
            lock (tickets) { long now = Ticks(); var old = new List<int>(); foreach (var t in tickets) if (now - t.Value.At > TicketMs) old.Add(t.Key); foreach (int o in old) tickets.Remove(o); tickets[++lastTicket] = new Ticket { Path = path, At = now }; return "found:" + lastTicket; }
        }
        /// <summary>The file behind a ticket; null when it was never given out or is too old.</summary>
        internal static string PathOf(string ticket)
        {
            int n; if (!IsTicket(ticket) || !int.TryParse(ticket.Substring(6), NumberStyles.None, CultureInfo.InvariantCulture, out n)) return null; lock (tickets) { Ticket t; return tickets.TryGetValue(n, out t) && Ticks() - t.At <= TicketMs ? t.Path : null; }
        }
        public static bool IsTicket(string s) { return s != null && s.StartsWith("found:", StringComparison.Ordinal); }

        static readonly HashSet<string> runs = Phrases.Set("lnk url js py pyw pyz sh jnlp ws wsc msc com application gadget chm hlp inf settingcontent-ms library-ms search-ms vb psm1 psd1 ps1xml rb pl jar appref-ms website scf iso img vhd vhdx docm xlsm pptm xlam dotm xll one xlsb xltm xla ppam ppsm potm sldm ppa wbk wll msp mst sct wsb shb shs diagcab diagcfg diagpkg theme themepack deskthemepack rdp ade adp accde accdb mdb mde application vsto vsix osd crx xpi ps2 ps1xml pssc cdxml mof csh ksh fxp prg xbap xap air appcontent-ms searchconnector-ms desklink mapimail printerexport cer crt der p7b pfx p12 inf ins isp job lib dll sys ocx drv ax desktop oxt action workflow command reg jse vbe");
        /// <summary>Opening it would start something, or could.</summary>
        internal static bool Runs(string path) { string e = Path.GetExtension((path ?? "").TrimEnd(' ', '.')).TrimStart('.').Trim().ToLowerInvariant(); return Safety.RunsWhenOpened(path) || runs.Contains(e) || e == ""; }

        /// <summary>A name as the user may see it. "rapor.pdf (many spaces) .exe" has to show its end, and signs that turn the direction of writing would show "fdp.exe" as "exe.pdf".</summary>
        internal static string Shown(string name, int most)
        {
            var b = new StringBuilder(); foreach (char c in name ?? "") { UnicodeCategory u = CharUnicodeInfo.GetUnicodeCategory(c); if (u == UnicodeCategory.Format || u == UnicodeCategory.Control || c == '\u2800' || c == '\u3164') continue; if (char.IsWhiteSpace(c)) { if (b.Length > 0 && b[b.Length - 1] != ' ') b.Append(' '); } else b.Append(c); }
            string s = b.ToString(); if (s.Length <= most) return s; int end = Math.Min(most / 2, 24), start = most - end - 1; if (char.IsHighSurrogate(s[start - 1])) start--; int from = s.Length - end; if (char.IsLowSurrogate(s[from])) from++; return s.Substring(0, start) + "…" + s.Substring(from);
        }

        // ---- sentences -----------------------------------------------------------------------------------------------
        static readonly string[][] kinds = {
            new[] { "pdf", "pdf" }, new[] { "word", "docx doc rtf odt" }, new[] { "excel", "xlsx xls csv ods xlsm" }, new[] { "powerpoint", "pptx ppt odp" }, new[] { "sunum", "pptx ppt odp pdf" }, new[] { "presentation", "pptx ppt odp pdf" }, new[] { "spreadsheet", "xlsx xls csv ods" }, new[] { "zip", "zip rar 7z" }, new[] { "txt", "txt md" },
            new[] { "resim", "jpg jpeg png gif webp bmp heic tif tiff svg" }, new[] { "fotograf", "jpg jpeg png webp heic" }, new[] { "gorsel", "jpg jpeg png gif webp bmp svg" }, new[] { "picture", "jpg jpeg png gif webp bmp heic" }, new[] { "photo", "jpg jpeg png webp heic" }, new[] { "image", "jpg jpeg png gif webp bmp svg" }, new[] { "video", "mp4 mkv mov avi webm wmv m4v" }, new[] { "mp3", "mp3" }, new[] { "song", "mp3 m4a flac wav ogg aac wma" } };
        static readonly HashSet<string> any = Phrases.Set("dosya dosyayi dosyasi dosyasini belge belgeyi belgesi belgesini dokuman dokumani dokumanini file document files documents"), forbidden = Phrases.Set("bu su o bunu sunu yeni bir ilk secili acik birkac butun tum her burada buradaki this that these new open all every here selected first ve and ile icin sayfa sayfayi klasor klasoru klasorunu mail maili maildeki mesaj mesaji gelen giden");
        static readonly HashSet<string> weakKinds = Phrases.Set("resim fotograf gorsel video picture photo image mp3 song word");      // "profil resmini aç" is more often something on the screen
        static readonly HashSet<string> extensions = Phrases.Set("pdf docx doc xlsx xls pptx ppt txt csv jpg jpeg png gif mp4 mp3 zip rar odt ods rtf md webp");

        /// <summary>"pdf'i", "pdfini", "excelini", "resmi" -> which kind; -1: no such word.</summary>
        static int Kind(Word w)
        {
            if (w.Quoted) return -1; string p = w.Plain; if (p.StartsWith("resmi", StringComparison.Ordinal)) p = "resim"; if (p.StartsWith("fotografi", StringComparison.Ordinal) || p == "foto" || p == "fotoyu") p = "fotograf"; if (p == "photos" || p == "pictures" || p == "images" || p == "videos" || p == "pdfs") p = p.Substring(0, p.Length - 1);
            for (int i = 0; i < kinds.Length; i++) { string k = kinds[i][0]; if (p == k || p.StartsWith(k, StringComparison.Ordinal) && " i u yi yu ini unu sini sunu si su ".IndexOf(" " + p.Substring(k.Length) + " ", StringComparison.Ordinal) >= 0) return i; } return -1;
        }

        static readonly HashSet<string> Made = Phrases.Set("downloaded took made saved created edited wrote opened used changed got worked was");          // "the photo I took yesterday"
        static string At(List<Word> l, int i) { return i >= 0 && i < l.Count && !l[i].Quoted ? l[i].Plain : ""; }
        /// <summary>null: these words do not ask for a file.</summary>
        internal static FileWish Parse(List<Word> words, string source, DateTime now)
        {
            var l = Verbs.Plain(Polite.Strip(words)); int n = l.Count; if (n < 2 || n > 14) return null; string v = l[n - 1].Quoted ? "" : l[n - 1].Plain, first = l[0].Quoted ? "" : l[0].Plain; var r = new FileWish(); bool english = false;
            if (v == "ac" || v == "bul" || v == "goster") { r.Show = v != "ac"; l = l.GetRange(0, n - 1); } else if (first == "open" || first == "find" || first == "show") { english = true; r.Show = first != "open"; l = l.GetRange(1, n - 1); if (l.Count > 1 && l[0].Plain == "me") l.RemoveAt(0); if (l.Count > 1 && (l[0].Plain == "the" || l[0].Plain == "my" || l[0].Plain == "that" && l.Exists(delegate(Word d) { return d.Plain == "downloaded"; }))) l.RemoveAt(0); } else if (n > 3 && first == "where" && l[1].Plain == "is") { english = r.Show = r.Place = true; l = l.GetRange(2, n - 2); if (l[0].Plain == "the" || l[0].Plain == "my") l.RemoveAt(0); } else if (v == "nerede" || v == "nerde") { r.Show = r.Place = true; l = l.GetRange(0, n - 1); } else return null;
            if (l.Count == 0) return null; bool file = false, named = false, down = false, shot = false; int kind = -1; var name = new List<Word>(); DateTime today = now.Date;
            for (int i = 0; i < l.Count; i++)
            {
                Word w = l[i]; string p = w.Quoted ? "" : w.Plain, x = i + 1 < l.Count && !l[i + 1].Quoted ? l[i + 1].Plain : ""; if (w.Quoted) { name.Add(w); named = true; continue; } if (w.Break && i + 1 < l.Count) return null;
                if (p == "ekran" && (x.StartsWith("goruntu", StringComparison.Ordinal) || x.StartsWith("alinti", StringComparison.Ordinal) || x.StartsWith("resmi", StringComparison.Ordinal))) { shot = true; i++; continue; } if (p == "screenshot" || p == "screenshots" || p == "ss'i") { shot = true; continue; } if (p == "screen" && x == "shot") { shot = true; i++; continue; }
                if (p == "dun" || p == "dunku" || p == "yesterday" || p == "yesterdays") { if (r.From != null) return null; r.From = today.AddDays(-1); r.To = today; continue; } if (p == "bugun" || p == "bugunku" || p == "today" || p == "todays") { if (r.From != null) return null; r.From = today; r.To = today.AddDays(1); continue; }
                if ((p == "gecen" || p == "last") && (x == "hafta" || x == "haftaki" || x == "week") || (p == "bu" || p == "this") && (x == "hafta" || x == "haftaki" || x == "week")) { int monday = ((int)today.DayOfWeek + 6) % 7; r.From = today.AddDays(-monday - (p == "gecen" || p == "last" ? 7 : 0)); r.To = r.From.Value.AddDays(7); i++; continue; }
                if (p == "az" && x == "once") { r.From = now.AddHours(-2); r.To = now.AddMinutes(5); r.Latest = true; i++; continue; } if (p == "just" && x == "now") { r.Latest = true; i++; continue; }
                if (p == "en" && x == "son") continue; if (p == "son" || p == "sonuncu" || p == "last" || p == "latest" || p == "newest" || p == "most" && x == "recent") { r.Latest = true; if (p == "most") i++; continue; }
                if (english && (p == "just" || p == "recently" || p == "lately")) { r.Latest = true; continue; } if (english && name.Count == 0 && (p == "a" || p == "an" || p == "any") && i + 1 < l.Count) continue;
                if (english && (p == "thing" || p == "one") && l.Exists(delegate(Word d) { return d.Plain == "downloaded"; }) || english && p == "what" && x == "i") { file = true; continue; } if (english && i > 0 && (At(l, i - 1) == "i" || i > 1 && At(l, i - 1) == "just" && At(l, i - 2) == "i") && Made.Contains(p)) { if (p == "downloaded") { down = file = true; } if (p == "worked" && x == "on" || p == "was" && x == "working") { i++; if (p == "was" && i + 1 < l.Count && At(l, i + 1) == "on") i++; } if (kind >= 0) file = true; continue; }
                if (p == "indirdigim" || p == "indirilen" || p == "inen" || p == "downloaded" || p == "download" || p == "downloads") { down = true; if (p == "download") file = true; continue; } if (p == "indirilenlerdeki" || p == "indirilenlerden") { down = true; continue; } if (p == "masaustundeki") { r.Where = "desktop"; continue; } if (p == "belgelerdeki" || p == "belgelerimdeki") { r.Where = "documents"; continue; }
                if ((p == "aldigim" || p == "cektigim") && i > 0) { if (l.Count < 3) return null; continue; } if (p == "adli" || p == "isimli" || p == "adindaki" || p == "ismindeki") { if (name.Count == 0) return null; named = true; continue; } if (english && (p == "called" || p == "named")) { named = true; continue; } if (english && (p == "i" || p == "that" && x == "i" || p == "from" || p == "the" || p == "which" || p == "on" && name.Count == 0)) continue;
                if (down && (p == "sey" || p == "seyi")) { file = true; continue; }
                if (any.Contains(p)) { if (i + 1 < l.Count && !english && Kind(l[i + 1]) < 0 && l[i + 1].Plain != "adli") return null; file = true; continue; } int k = Kind(w); if (k >= 0 && (kind < 0 || kinds[kind][0] == "word")) { bool end = true; for (int j = i + 1; j < l.Count && !english; j++) end &= any.Contains(l[j].Plain) || Kind(l[j]) >= 0; if (end) { kind = k; continue; } }
                if (forbidden.Contains(p) || Phrases.CommandWords.Contains(p) && !named || (p.EndsWith("digim", StringComparison.Ordinal) || p.EndsWith("dugum", StringComparison.Ordinal) || p.EndsWith("digi", StringComparison.Ordinal) || p.EndsWith("dugu", StringComparison.Ordinal) || p.EndsWith("tigi", StringComparison.Ordinal)) && !named) return null; name.Add(w);
            }
            if (shot) { if (name.Count > 0 || kind >= 0) return null; r.Where = "screenshots"; r.Types = "png jpg jpeg".Split(' '); if (r.From == null && !r.Latest) return null; r.Sure = true; return r; }       // "ekran görüntüsünü aç" alone may be a button
            if (name.Count > 6) return null; if (kind >= 0) r.Types = kinds[kind][1].Split(' ');
            if (name.Count == 1 && !name[0].Quoted) { string s = name[0].Stem; int dot = s.LastIndexOf('.'); if (dot > 0 && extensions.Contains(s.Substring(dot + 1))) { file = named = true; } else if (dot >= 0) return null; }
            var b = new StringBuilder(); for (int i = 0; i < name.Count; i++) { if (b.Length > 0) b.Append(' '); string t = source.Substring(name[i].Start, name[i].TextEnd - name[i].Start); int a = t.LastIndexOfAny(new[] { '\'', '’' }); b.Append(!name[i].Quoted && name[i].Ending != "" && a > 0 ? t.Substring(0, a) : t); } r.Name = b.ToString().Trim();
            if (down) { r.Where = "downloads"; if (english && file && kind < 0 && r.Name == "" && r.From == null) r.Latest = true;          // "open what I downloaded"
                if (r.Name == "" && r.From == null && !r.Latest && kind < 0) return null; if (kind < 0 && !file && !(english && r.From != null)) return null; r.Sure = true; return r; }
            if (r.Name == "") { if (kind < 0 || weakKinds.Contains(kinds[kind][0]) && !file && r.From == null && kinds[kind][0] != "word") return null; if (r.From == null && !r.Latest && r.Where == "") return null; r.Sure = true; return r; }        // "dünkü pdf'i aç", "son pdf'i aç"; "son dosyayı aç" may be about the program in front
            if (TextTools.Compact(r.Name).Length < 2 || kind < 0 && !file && !named) return null; if (kind >= 0 && weakKinds.Contains(kinds[kind][0]) && !file && !named) return null; if (named && kind < 0 && !file) return null; r.Sure = named || r.Where != ""; if (!r.Sure && english && r.Name.IndexOf(' ') < 0 && kind < 0 && first == "open" && !(any.Contains(l[l.Count - 1].Plain) && n > 3 && r.Name.Length > 3 && (words.Exists(delegate(Word w) { return w.Plain == "the" || w.Plain == "my"; })))) return null; return r;
        }

        /// <summary>"İkinciyi aç" after a list, for a minute.</summary>
        internal IntentResult Choice(List<Word> l)
        {
            List<string> files; lock (gate) { if (shown.Count == 0 || Clock() - shownAt > ListMs) return null; files = shown; } var p = Verbs.Plain(l); int n = p.Count; if (n < 1 || n > 5) return null; string v = p[n - 1].Plain, f = p[0].Plain; List<Word> o = v == "ac" ? p.GetRange(0, n - 1) : f == "open" ? p.GetRange(1, n - 1) : null; if (o == null) return null; int k = files.Count == 1 && (o.Count == 0 || o.Count == 1 && Array.IndexOf(new[] { "onu", "bunu", "dosyayi", "it" }, o[0].Plain) >= 0) ? 1 : Ordinal.Of(o); if (k < 0) k = files.Count; if (k == 0) return null;
            if (k > files.Count) return Helpers.Say(Settings.L("Listede o kadar dosya yok.", "The list is not that long."), true); string path = files[k - 1]; return new IntentResult { Complete = true, Act = delegate { return new IntentResult { Plan = "open: " + NewTicket(path) }; } };
        }

        internal IntentResult Resolve(List<Word> words, string source, IntentContext context)
        {
            var wish = Parse(words, source, context.Now); if (wish == null || wish.Place && !wish.Sure) return null; DateTime now = context.Now; return new IntentResult { Complete = true, Act = delegate(ActContext c) { return Answer(wish, now, c); } };
        }

        IntentResult Answer(FileWish wish, DateTime now, ActContext c)
        {
            c.Tell(Settings.L("Dosyayı arıyorum", "Looking for the file")); var found = Find(wish, c.Cancelled); if (c.Cancelled()) return new IntentResult();
            if (found.Count == 0) return wish.Sure ? Helpers.Say(Missing(wish), true) : new IntentResult(); int clear = Clear(found, wish); if (wish.Place) { if (clear >= 0) found = new List<FoundFile> { found[clear] }; } else if (clear >= 0) return new IntentResult { Plan = "open: " + NewTicket(found[clear].Path) };
            var b = new StringBuilder(found.Count > MostShown ? Settings.L("Birçok dosya buldum, en yenileri:", "I found many files, these are the newest:") : found.Count == 1 ? Settings.L("Burada:", "Here it is:") : Settings.L(found.Count + " dosya buldum:", "I found " + found.Count + " files:")); var list = new List<string>();
            for (int i = 0; i < found.Count && i < MostShown; i++) { list.Add(found[i].Path); b.Append('\n').Append(i + 1).Append(". ").Append(Shown(found[i].Name, 80)).Append(" · ").Append(Path.GetFileName(Path.GetDirectoryName(found[i].Path))).Append(" · ").Append(Ago(found[i].Time, now)); }
            lock (gate) { shown = list; shownAt = Clock(); } return Helpers.Say(b.Append(list.Count == 1 ? Settings.L("\n\n“Aç” dersen açarım.", "\n\nSay “open it” and I'll open it.") : Settings.L("\n\n“İkinciyi aç” gibi söyle.", "\n\nSay “open the second one”, for example.")).ToString(), true);
        }
        static string Missing(FileWish w) { return w.Where == "screenshots" ? Settings.L("Böyle bir ekran görüntüsü bulamadım.", "I found no screenshot like that.") : w.Name != "" ? Settings.L("“" + w.Name + "” adında bir dosya bulamadım.", "I found no file called “" + w.Name + "”.") : Settings.L("Böyle bir dosya bulamadım.", "I found no file like that."); }
        static string Ago(DateTime t, DateTime now)
        {
            int d = (int)(now.Date - t.Date).TotalDays; string h = Settings.Clock(t); return d == 0 ? Settings.L("bugün ", "today ") + h : d == 1 ? Settings.L("dün ", "yesterday ") + h : t.ToString(t.Year == now.Year ? Settings.DayMonth : Settings.DayMonthYear, Settings.Culture);
        }

        /// <summary>The one that was certainly meant, or -1. The list is sorted, best and newest first.</summary>
        internal static int Clear(List<FoundFile> l, FileWish w)
        {
            if (l.Count == 1 || w.Latest) return 0; if (w.Name == "") return -1; int one = -1; string n = TextTools.Compact(w.Name);
            for (int i = 0; i < l.Count; i++) if (TextTools.Compact(l[i].Name) == n || TextTools.Compact(Path.GetFileNameWithoutExtension(l[i].Name)) == n) { if (one >= 0) return -1; one = i; } return one;
        }

        // ---- searching -----------------------------------------------------------------------------------------------
        /// <summary>The index and a walk through the usual folders start together. The index has 700 ms; when it knows nothing, the walk counts.</summary>
        internal List<FoundFile> Find(FileWish wish, Func<bool> cancelled)
        {
            var clock = Stopwatch.StartNew(); List<FoundFile> indexed = null, walked = null; bool narrow = wish.Where != ""; var done = new object(); bool stop = false, walkOver = false, indexOver = narrow;
            Func<bool> end = delegate { return Volatile.Read(ref stop) || cancelled != null && cancelled(); };
            Spawn(delegate { List<FoundFile> r = null; try { r = Walk(wish, end); } catch (Exception e) { ErrorLog.Write("file search", new IOException(e.GetType().Name)); } lock (done) { walked = r; walkOver = true; Monitor.PulseAll(done); } });
            if (!narrow) Spawn(delegate { List<FoundFile> r = null; try { r = Index(wish, end); } catch (Exception e) { if (!(e is OleDbException || e is COMException || e is InvalidOperationException)) ErrorLog.Write("search index", new IOException(e.GetType().Name)); } lock (done) { indexed = r; indexOver = true; Monitor.PulseAll(done); } });      // switched off or not there: the walk does it
            lock (done)
                while (true)
                {
                    long t = clock.ElapsedMilliseconds; if (cancelled != null && cancelled()) break; if (indexOver && (narrow || indexed != null && indexed.Count > 0)) { if (!narrow || walkOver) break; } if (walkOver && (indexOver || t > IndexMs)) break; if (t > (wish.Sure ? IndexMs + WalkMs : IndexMs)) break;
                    Monitor.Wait(done, 20);
                }
            lock (done) { stop = true; var all = new List<FoundFile>(); if (indexed != null) all.AddRange(indexed); if (walked != null) all.AddRange(walked); return Sort(all, wish); }
        }
        static void Spawn(ThreadStart work) { new Thread(work) { IsBackground = true, Name = "Suzul files", Priority = ThreadPriority.AboveNormal }.Start(); }

        internal static List<FoundFile> Sort(List<FoundFile> all, FileWish wish)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var l = new List<FoundFile>(); foreach (var f in all) if (Fits(f, wish) && !Private(f.Path) && seen.Add(f.Path)) l.Add(f); string n = TextTools.Compact(wish.Name);
            // A program is only meant when nothing else has that name.
            var quiet = l.FindAll(delegate(FoundFile f) { return !Runs(f.Path); }); if (quiet.Count > 0 && !wish.Latest || !wish.Sure) l = quiet;
            l.Sort(delegate(FoundFile a, FoundFile b) { if (n != "" && !wish.Latest) { int c = Rank(a, n).CompareTo(Rank(b, n)); if (c != 0) return c; } return b.Time.CompareTo(a.Time); }); return l;
        }
        static int Rank(FoundFile f, string n) { string c = TextTools.Compact(Path.GetFileNameWithoutExtension(f.Name)); return c == n || TextTools.Compact(f.Name) == n ? 0 : c.StartsWith(n, StringComparison.Ordinal) ? 1 : 2; }
        static bool Fits(FoundFile f, FileWish w)
        {
            if (w.Types != null && Array.IndexOf(w.Types, Path.GetExtension(f.Path).TrimStart('.').ToLowerInvariant()) < 0) return false; if (w.From != null && (f.Time < w.From || f.Time >= w.To)) return false; string name = f.Name; if (name.StartsWith("~$", StringComparison.Ordinal) || name.StartsWith(".", StringComparison.Ordinal) || name.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".part", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) || name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) return false;
            if (w.Name == "") return true; string c = TextTools.Compact(name); if (c.IndexOf(TextTools.Compact(w.Name), StringComparison.Ordinal) >= 0) return true; foreach (string p in TextTools.Norm(w.Name).Split(' ')) { string q = TextTools.Compact(p); if (q != "" && c.IndexOf(q, StringComparison.Ordinal) < 0) return false; } return true;
        }
        static readonly string[] hidden = { "\\appdata\\", "\\windows\\", "\\program files\\", "\\program files (x86)\\", "\\programdata\\", "\\$recycle.bin\\", "\\node_modules\\", "\\.git\\", "\\.ssh\\", "\\.suzul\\" };
        static bool Private(string path) { string p = path.ToLowerInvariant(); foreach (var h in hidden) if (p.IndexOf(h, StringComparison.Ordinal) >= 0 && !p.StartsWith(Path.GetTempPath().ToLowerInvariant() + "suzul-tests", StringComparison.Ordinal)) return true; return false; }

        /// <summary>The usual folders, near ones first, never deeper than five levels, never through a link.</summary>
        List<FoundFile> Walk(FileWish wish, Func<bool> end)
        {
            var r = new List<FoundFile>(); var clock = Stopwatch.StartNew(); int seen = 0; var queue = new Queue<KeyValuePair<string, int>>(); foreach (string f in Folders(wish.Where)) queue.Enqueue(new KeyValuePair<string, int>(f, 0)); bool download = wish.Where == "downloads"; int deepest = wish.Where == "" ? 5 : 2;
            while (queue.Count > 0)
            {
                var d = queue.Dequeue(); IEnumerator<FileSystemInfo> all; try { all = new DirectoryInfo(d.Key).EnumerateFileSystemInfos().GetEnumerator(); } catch (IOException) { continue; } catch (UnauthorizedAccessException) { continue; }
                using (all) while (true)
                {
                    try { if (!all.MoveNext()) break; } catch (IOException) { break; } catch (UnauthorizedAccessException) { break; } if ((++seen & 63) == 0 && (end() || clock.ElapsedMilliseconds > IndexMs + WalkMs || seen > WalkMost)) return r;
                    FileSystemInfo i = all.Current; FileAttributes a = i.Attributes; if ((a & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue; if ((a & FileAttributes.Directory) != 0) { if (d.Value < deepest && (a & FileAttributes.ReparsePoint) == 0 && !Skip(i.Name)) queue.Enqueue(new KeyValuePair<string, int>(i.FullName, d.Value + 1)); continue; }
                    var f = new FoundFile { Path = i.FullName, Time = download || wish.Where == "screenshots" ? (i.CreationTime > i.LastWriteTime || download ? i.CreationTime : i.LastWriteTime) : i.LastWriteTime }; if (Fits(f, wish)) r.Add(f);
                }
            }
            return r;
        }
        static bool Skip(string folder) { return folder.Length > 0 && folder[0] == '.' || folder.Equals("node_modules", StringComparison.OrdinalIgnoreCase) || folder.Equals("bin", StringComparison.OrdinalIgnoreCase) || folder.Equals("obj", StringComparison.OrdinalIgnoreCase); }

        // ---- Windows -------------------------------------------------------------------------------------------------
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);
        static string Known(string id) { IntPtr p; if (SHGetKnownFolderPath(new Guid(id), 0, IntPtr.Zero, out p) != 0) { if (p != IntPtr.Zero) Marshal.FreeCoTaskMem(p); return null; } try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); } }
        static List<string> KnownFolders(string where)
        {
            const string downloads = "374DE290-123F-4565-9164-39C4925E467B", screenshots = "B7BEDE81-DF94-4682-A7D8-57A52620B86F"; string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            string[] l = where == "downloads" ? new[] { Known(downloads) } : where == "screenshots" ? new[] { Known(screenshots), Path.Combine(pictures, "Screenshots"), Path.Combine(pictures, "Ekran Görüntüleri") } : where == "desktop" ? new[] { desktop } : where == "documents" ? new[] { documents } : new[] { Known(downloads), desktop, documents, pictures, Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) };
            var r = new List<string>(); foreach (string f in l) if (!string.IsNullOrEmpty(f) && Directory.Exists(f) && !r.Exists(delegate(string x) { return x.Equals(f, StringComparison.OrdinalIgnoreCase); })) r.Add(f); return r;
        }

        /// <summary>The index of Windows. Letters that Turkish and English write differently are sent as "any letter" and compared here.</summary>
        internal static string Sql(FileWish w)
        {
            var b = new StringBuilder("SELECT TOP 200 System.ItemUrl, System.DateModified FROM SystemIndex WHERE scope='file:'");
            foreach (string part in TextTools.Norm(w.Name).Split(' ')) { var p = new StringBuilder(); foreach (char c in part) p.Append(c < 128 && char.IsLetterOrDigit(c) && "cgiosu".IndexOf(c) < 0 ? c : '_'); if (p.Length > 0 && p.ToString().Trim('_') != "") b.Append(" AND System.FileName LIKE '%").Append(p).Append("%'"); }
            if (w.Types != null) { b.Append(" AND ("); for (int i = 0; i < w.Types.Length; i++) b.Append(i > 0 ? " OR " : "").Append("System.FileExtension = '.").Append(w.Types[i]).Append('\''); b.Append(')'); }
            if (w.From != null) b.Append(" AND System.DateModified >= '").Append(w.From.Value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append("' AND System.DateModified < '").Append(w.To.Value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append('\'');
            return b.Append(" ORDER BY System.DateModified DESC").ToString();
        }
        /// <summary>"file:C:/Users/x/a.pdf". The path that Windows shows people is translated ("C:\Kullanıcılar") and leads nowhere.</summary>
        internal static string PathOfUrl(string url) { return url != null && url.StartsWith("file:", StringComparison.OrdinalIgnoreCase) ? url.Substring(5).TrimStart('/').Replace('/', '\\') : null; }
        static List<FoundFile> AskIndex(FileWish wish, Func<bool> end)
        {
            var r = new List<FoundFile>(); using (var c = new OleDbConnection("Provider=Search.CollatorDSO;Extended Properties='Application=Windows';")) { c.Open(); using (var q = new OleDbCommand(Sql(wish), c)) using (var read = q.ExecuteReader()) while (read.Read() && !end()) { string p = PathOfUrl(read[0] as string); if (p == null || p.IndexOf(":\\", StringComparison.Ordinal) != 1) continue; object t = read[1]; r.Add(new FoundFile { Path = p, Time = t is DateTime ? DateTime.SpecifyKind((DateTime)t, DateTimeKind.Utc).ToLocalTime() : DateTime.MinValue }); } } 
            return r.FindAll(delegate(FoundFile f) { return !Private(f.Path) && File.Exists(f.Path); });
        }
    }

    // ---------------------------------------------------------------- the step "open: found:3"
    public sealed partial class Hands
    {
        void OpenFound(string ticket)
        {
            string path = FileFinder.PathOf(ticket); if (path == null) throw new PlanException("this file is not known any more"); string name = Path.GetFileName(path), bare = TextTools.Norm(Path.GetFileNameWithoutExtension(path)); string seen = FileFinder.Shown(name, 60); Tell("Açıyorum: " + seen, "Opening " + seen);
            if (FileFinder.Runs(path)) Ask("“" + seen + "” bir program veya komut dosyası olabilir. Açayım mı?", "“" + seen + "” may be a program or a script. Open it?", "opening this file");
            var before = new Dictionary<IntPtr, string>(); foreach (IntPtr h in desk.ShownWindows()) before[h] = TextTools.Norm(desk.Title(h));
            try { desk.OpenAddress(path); } catch (System.ComponentModel.Win32Exception) { throw new PlanException("Windows could not open this file"); } catch (FileNotFoundException) { throw new PlanException("this file is gone"); }
            Acted(false); lastApp = null; lastField = null; background = false; var sw = Stopwatch.StartNew(); IntPtr candidate = IntPtr.Zero; long since = 0;
            while (sw.ElapsedMilliseconds < desk.Patience(8000))
            {
                Check(); IntPtr front = desk.Foreground(), found = IntPtr.Zero; string old;
                if (eyes.IsUsable(front) && bare.Length > 0 && TextTools.Norm(desk.Title(front)).Contains(bare)) found = front;
                if (found == IntPtr.Zero && bare.Length > 0) foreach (IntPtr h in desk.ShownWindows()) if (eyes.IsUsable(h) && TextTools.Norm(desk.Title(h)).Contains(bare) && !(before.TryGetValue(h, out old) && old.Contains(bare))) { found = h; break; }
                if (found == IntPtr.Zero && front != IntPtr.Zero && !before.ContainsKey(front) && eyes.IsUsable(front)) { if (front != candidate) { candidate = front; since = sw.ElapsedMilliseconds; } else if (sw.ElapsedMilliseconds - since > 350) found = front; }       // a viewer that does not show the name
                if (found != IntPtr.Zero) { if (desk.Blocked(found)) return; eyes.Target = found; BringToFront(found); return; }
                Thread.Sleep(20);
            }
            result.Verified = false;                          // opened somewhere without a window of its own
        }
    }
}
