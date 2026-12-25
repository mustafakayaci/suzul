// "Masaüstündeki pdf'leri Faturalar klasörüne topla", "indirilenleri düzenle", "masaüstündeki resimleri Tatil diye adlandır".
// First the list, then a question, then the work. Nothing is ever written over or deleted, and "dosyaları geri al" puts everything back.
// Names of files stay here: neither the brain nor a log gets them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Suzul
{
    /// <summary>What shall happen to which files.</summary>
    internal sealed class FileTask
    {
        public string Do;                                    // move, copy, tidy, rename
        public string Where = "";                            // desktop, downloads, documents, pictures, videos, music
        public string[] Types;                               // null: every document, picture, film ...
        public string Name = "";                             // part of the name: "fatura dosyaları"
        public DateTime? From, To;                           // local time
        public string To_ = "";                              // move, copy: the folder as it was said. rename: the new name
        public string Known;                                 // the folder is one of Windows: "desktop", ...
    }

    public sealed class FileJobs
    {
        public const int Most = 2000; const int Listed = 5;
        internal FollowUps Follow; internal Func<string, List<string>> Folders = Usual;
        readonly object gate = new object();
        sealed class Moved { public string From, To; public bool Copy; }
        sealed class Done { public List<Moved> Files = new List<Moved>(); public List<string> Made = new List<string>(); }
        Done last;                                           // the last job, until Süzül closes

        static List<string> Usual(string where)
        {
            Environment.SpecialFolder? f = where == "music" ? Environment.SpecialFolder.MyMusic : where == "videos" ? Environment.SpecialFolder.MyVideos : where == "pictures" ? Environment.SpecialFolder.MyPictures : (Environment.SpecialFolder?)null;
            if (f == null) return new FileFinder().Folders(where); string p = Environment.GetFolderPath(f.Value); return string.IsNullOrEmpty(p) || !Directory.Exists(p) ? new List<string>() : new List<string> { p };
        }

        // ---- kinds ---------------------------------------------------------------------------------------------------
        const string Pictures = "jpg jpeg png gif webp bmp heic tif tiff svg raw cr2 nef arw", Documents = "pdf docx doc rtf odt txt md xlsx xls csv ods xlsm pptx ppt odp epub", Videos = "mp4 mkv mov avi webm wmv m4v", Music = "mp3 m4a flac wav ogg aac wma", Archives = "zip rar 7z tar gz", Installers = "exe msi msix appx iso dmg pkg";
        static readonly string[][] kinds = {
            new[] { "pdf", "pdf" }, new[] { "word", "docx doc rtf odt" }, new[] { "excel", "xlsx xls csv ods xlsm" }, new[] { "powerpoint", "pptx ppt odp" }, new[] { "sunum", "pptx ppt odp" }, new[] { "presentation", "pptx ppt odp" }, new[] { "spreadsheet", "xlsx xls csv ods" }, new[] { "txt", "txt" }, new[] { "zip", "zip" }, new[] { "arsiv", Archives }, new[] { "archive", Archives },
            new[] { "resim", Pictures }, new[] { "fotograf", Pictures }, new[] { "foto", Pictures }, new[] { "gorsel", Pictures }, new[] { "picture", Pictures }, new[] { "photo", Pictures }, new[] { "image", Pictures }, new[] { "jpg", "jpg jpeg" }, new[] { "png", "png" }, new[] { "ekran goruntu", "?shot" }, new[] { "screenshot", "?shot" },
            new[] { "video", Videos }, new[] { "film", Videos }, new[] { "mp4", "mp4" }, new[] { "movie", Videos }, new[] { "muzik", Music }, new[] { "sarki", Music }, new[] { "ses dosya", Music }, new[] { "song", Music }, new[] { "mp3", "mp3" }, new[] { "belge", Documents }, new[] { "dokuman", Documents }, new[] { "document", Documents }, new[] { "kurulum dosya", Installers }, new[] { "installer", Installers }, new[] { "dosya", "?any" }, new[] { "file", "?any" }, new[] { "everything", "?any" }, new[] { "her sey", "?any" }, new[] { "hepsi", "?any" } };
        static readonly HashSet<string> plural = Phrases.Set("leri lari lerini larini lerin larin s es ler lar i yi ni");
        /// <summary>"pdf'leri", "resimleri", "word dosyalarını", "photos": which files, and how many words it took; null: no such word.</summary>
        static string Kind(List<Word> l, int at, out int took)
        {
            took = 0; string w = At(l, at), two = w + " " + At(l, at + 1); if (w == "") return null;
            foreach (string[] k in kinds) if (k[0].IndexOf(' ') > 0 && two.StartsWith(k[0], StringComparison.Ordinal) && (two.Length == k[0].Length || plural.Contains(two.Substring(k[0].Length)) || k[0] == "ekran goruntu" && plural.Contains(two.Substring(k[0].Length).TrimStart('s', 'u')))) { took = 2; return k[1]; }
            foreach (string[] k in kinds) if (k[0].IndexOf(' ') < 0 && w.StartsWith(k[0], StringComparison.Ordinal))
                {
                    string end = w.Substring(k[0].Length); bool many = plural.Contains(end) && end != "i" && end != "yi" && end != "ni" || k[0] == "everything" || k[0] == "hepsi" && (end == "ni" || end == ""); string next = At(l, at + 1);
                    if (end == "" && k[1] != "?any" && (next == "dosyalarini" || next == "dosyalari" || next == "files" || next == "belgelerini" || next == "documents")) { took = 2; return k[1]; } if (many) { took = 1; return k[1]; }
                }
            return null;
        }

        // ---- places --------------------------------------------------------------------------------------------------
        static readonly string[][] places = {
            new[] { "desktop", "masaustu", "desktop" }, new[] { "downloads", "indirilenler", "indirdiklerim", "downloads", "download" }, new[] { "documents", "belgeler", "belgelerim", "documents" }, new[] { "pictures", "resimler", "resimlerim", "pictures" }, new[] { "videos", "videolar", "videolarim", "videos" }, new[] { "music", "muzik", "muzikler", "music" } };
        static readonly HashSet<string> inIt = Phrases.Set("ndeki deki daki nden den dan ndan nde de da"), toIt = Phrases.Set("ne e a na ye ya"), itself = Phrases.Set("nu ni i u n"), ofIt = Phrases.Set("nin nun in un");
        static string At(List<Word> l, int i) { if (i < 0) i += l.Count; return i >= 0 && i < l.Count && !l[i].Quoted ? l[i].Plain : ""; }
        /// <summary>A folder of Windows with one of these endings, also as "indirilenler klasöründeki"; null: none.</summary>
        static string Place(List<Word> l, int at, HashSet<string> ends, out int took)
        {
            took = 0; string w = At(l, at), next = At(l, at + 1); if (w == "") return null; if (w == "masa" && next.StartsWith("ustu", StringComparison.Ordinal)) { int none; var joined = new List<Word> { Word.As(l[at], "masa" + next) }; string p = Place(joined, 0, ends, out none); if (p != null) took = 2; return p; }
            foreach (string[] p in places) for (int i = 1; i < p.Length; i++)
                {
                    if (!w.StartsWith(p[i], StringComparison.Ordinal)) continue; string end = w.Substring(p[i].Length); if (end == "" && next.StartsWith("klasor", StringComparison.Ordinal)) { string e = next.Substring(6); if (e.StartsWith("u", StringComparison.Ordinal)) e = e.Substring(1); if (ends.Contains(e)) { took = 2; return p[0]; } } if (ends.Contains(end)) { took = 1; return p[0]; }
                }
            return null;
        }

        // ---- sentences -----------------------------------------------------------------------------------------------
        static readonly HashSet<string> moves = Phrases.Set("tasi topla koy at al aktar gotur gonder"), all = Phrases.Set("butun tum her"), tidies = Phrases.Set("duzenle topla toparla duzelt derle"), forbiddenName = Phrases.Set("bu su o bunu sunu secili secilen acik en son ilk eski yeni buyuk kucuk ve veya ile icin sayfa mail");
        static readonly Sentences undo = new Sentences().Add("undo", "(taşıdığın/taşınan/düzenlediğin/adlandırdığın/) dosyaları (geri al/geri koy/geri taşı/eski yerine koy/eski haline getir); dosyaları (eski yerlerine/yerlerine) (koy/taşı/geri koy); (put/move) the files back; undo the (file move/file moves/files/renaming/sorting); put the files back where they were");

        internal static FileTask Parse(List<Word> words, string source, DateTime now)
        {
            List<Word> l = Polite.Strip(words); int n = l.Count; if (n < 2 || n > 16) return null; return English(l, source, now) ?? Turkish(l, source, now);
        }
        static string Raw(List<Word> l, int from, int to, string source)
        {
            if (from >= to) return ""; Word last = l[to - 1]; string s = source.Substring(l[from].Start, last.TextEnd - l[from].Start); if (!last.Quoted && last.Ending.Length > 0) { int q = s.LastIndexOfAny(new[] { '\'', '’' }); if (q > 0) s = s.Substring(0, q); } return s.Trim(' ', '"', '“', '”', '„', ',', '.');
        }
        /// <summary>"dün", "bu hafta": how many words it took, 0: none.</summary>
        static int Day(List<Word> l, int i, DateTime now, FileTask t)
        {
            string p = At(l, i), x = At(l, i + 1); DateTime today = now.Date; if (t.From != null) return 0;
            if (p == "dun" || p == "dunku" || p == "yesterday" || p == "yesterdays") { t.From = today.AddDays(-1); t.To = today; return 1; } if (p == "bugun" || p == "bugunku" || p == "today" || p == "todays") { t.From = today; t.To = today.AddDays(1); return 1; }
            bool before = p == "gecen" || p == "last"; if (!before && p != "bu" && p != "this") return 0; int monday = ((int)today.DayOfWeek + 6) % 7;
            if (x == "hafta" || x == "haftaki" || x == "week") { t.From = today.AddDays(-monday - (before ? 7 : 0)); t.To = t.From.Value.AddDays(7); return 2; } if (x == "ay" || x == "ayki" || x == "month") { t.From = new DateTime(today.Year, today.Month, 1).AddMonths(before ? -1 : 0); t.To = t.From.Value.AddMonths(1); return 2; } return 0;
        }

        static FileTask Turkish(List<Word> l, string source, DateTime now)
        {
            string v; int k = Verbs.End(l, out v), n = l.Count; if (k == 0) { string w = At(l, -1), own; k = Phrases.Imperative.TryGetValue(w, out own) ? 1 : 0; v = own; string bare = w; foreach (string e in new[] { "sana", "sene", "r misin", "yin", "in" }) if (bare.EndsWith(e, StringComparison.Ordinal)) bare = bare.Substring(0, bare.Length - e.Length); if (n > 2 && Phrases.QuestionTail.Contains(w)) { bare = At(l, -2).TrimEnd('r'); k = 2; } if (tidies.Contains(bare) || bare == "adlandir" || bare == "kopyala" || bare == "tasi") { v = bare; k = Math.Max(k, 1); } if (v == null) return null; }
            var t = new FileTask(); int i = 0, end = n - k, took; string where;
            // "Masaüstünü toparla", "indirilenler klasörünü düzenle"
            if (tidies.Contains(v)) { where = Place(l, 0, itself, out took); if (where != null && (took == end || took == end - 1 && (At(l, end - 1) == "bir" || At(l, end - 1) == "biraz"))) { t.Do = "tidy"; t.Where = where; return t; } }
            bool rename = v == "adlandir", copy = v == "kopyala"; if (!rename && !copy && !moves.Contains(v) && v != "yap" && v != "degistir") return null; if (rename && At(l, end - 1) == "yeniden") end--;
            bool named = false; var name = new List<Word>();
            for (; i < end; )
            {
                int d = Day(l, i, now, t); if (d > 0) { i += d; continue; } string p = At(l, i); if (all.Contains(p) && !At(l, i + 1).StartsWith("sey", StringComparison.Ordinal)) { i++; continue; }
                if (t.Where == "" && (where = Place(l, i, inIt, out took)) != null) { t.Where = where; i += took; continue; } if (p == "indirdigim" || p == "indirilen") { t.Where = "downloads"; i++; continue; }
                string types = Kind(l, i, out took); if (types != null) { Set(t, types); i += took; named = true; break; } if (l[i].Quoted || forbiddenName.Contains(p) || name.Count >= 3 || p.Length < 2) return null; name.Add(l[i]); i++;
            }
            if (!named || t.Where == "" && t.Do == null) return null; if (name.Count > 0) t.Name = Raw(name, 0, name.Count, source); if (i >= end) return null;
            if (rename || v == "yap" || v == "degistir")
            {
                // "... Tatil diye adlandır", "... adını Tatil yap"
                if (!rename) { if (At(l, i) != "adini" && At(l, i) != "adlarini" && At(l, i) != "isimlerini" && At(l, i) != "ismini") return null; i++; } if (rename || At(l, end - 1) == "olarak" || At(l, end - 1) == "diye") { if (At(l, end - 1) != "diye" && At(l, end - 1) != "olarak") return null; end--; }
                if (i >= end) return null; t.Do = "rename"; t.To_ = Raw(l, i, end, source); return t;
            }
            t.Do = copy ? "copy" : "move"; where = Place(l, i, toIt, out took); if (where != null && i + took == end) { t.Known = where; return t; }
            string last = At(l, end - 1); if (last != "klasorune" && last != "klasore" && last != "klasorunun" || end - 1 <= i) { if (last == "icine" && At(l, end - 2) == "klasorunun" && end - 2 > i) end--; else return null; } int to = end - 1, from = i; if (At(l, from) == "yeni" && to - from > 1) from++; if (At(l, from) == "bir" && to - from > 1) from++; if (to - from > 1 && (At(l, to - 1) == "adli" || At(l, to - 1) == "isimli")) to--; if (to - from > 5) return null; t.To_ = Raw(l, from, to, source); return t.To_.Length == 0 ? null : t;
        }

        static FileTask English(List<Word> l, string source, DateTime now)
        {
            string v = At(l, 0), where; int n = l.Count, i = 1, took; var t = new FileTask(); if (v == "tidy" || v == "clean" || v == "sort" || v == "organize" || v == "organise")
            {
                if (At(l, i) == "up" || At(l, i) == "out") i++; if (At(l, i) == "my" || At(l, i) == "the") i++; where = Bare(l, i, out took); if (where != null) { i += took; if (At(l, i) == "folder") i++; if (At(l, i) == "up") i++; if (i == n) { t.Do = "tidy"; t.Where = where; return t; } } if (v != "sort") return null; i = 1;
            }
            if (v != "move" && v != "put" && v != "collect" && v != "gather" && v != "copy" && v != "sort" && v != "rename") return null; bool known = false, named = false; var name = new List<Word>();
            for (; i < n; )
            {
                string p = At(l, i); if (p == "all" || p == "the" || p == "my" || p == "of" || p == "every") { i++; continue; } string types = Kind(l, i, out took); if (types != null) { Set(t, types); i += took; named = true; break; } if (l[i].Quoted || forbiddenName.Contains(p) || name.Count >= 3 || p == "to" || p == "on" || p == "in" || p == "into" || p == "this" || p == "it" || p == "that") return null; name.Add(l[i]); i++;
            }
            if (!named) return null; if (name.Count > 0) t.Name = Raw(name, 0, name.Count, source);
            while (i < n)
            {
                int d = Day(l, i, now, t); if (d > 0) { i += d; continue; } string p = At(l, i); if (p == "i" && At(l, i + 1) == "downloaded") { t.Where = "downloads"; known = true; i += 2; continue; } if (p == "from" && Day(l, i + 1, now, new FileTask()) > 0) { i++; continue; }
                if (p == "on" || p == "in" || p == "from") { int a = i + 1; if (At(l, a) == "my" || At(l, a) == "the") a++; where = Bare(l, a, out took); if (where == null || known) break; t.Where = where; known = true; i = a + took; if (At(l, i) == "folder") i++; continue; } break;
            }
            string to = At(l, i); if (!known || to != "to" && to != "into" && to != "in") return null; i++; if (v == "rename") { if (i >= n) return null; t.Do = "rename"; t.To_ = Raw(l, i, n, source); return t; }
            t.Do = v == "copy" ? "copy" : "move"; if (At(l, i) == "my" || At(l, i) == "the" || At(l, i) == "a") i++; if (At(l, i) == "new") i++; if ((where = Bare(l, i, out took)) != null && (i + took == n || At(l, i + took) == "folder" && i + took + 1 == n)) { t.Known = where; return t; }
            if (At(l, i) == "folder" && i + 1 < n) { i++; if ((At(l, i) == "called" || At(l, i) == "named") && i + 1 < n) i++; } int end = At(l, n - 1) == "folder" && n - 1 > i ? n - 1 : n; if (i >= end || end - i > 5) return null; t.To_ = Raw(l, i, end, source); return t;
        }
        static string Bare(List<Word> l, int at, out int took) { took = 0; string w = At(l, at); if (w == "") return null; foreach (string[] p in places) for (int i = 1; i < p.Length; i++) if (w == p[i]) { took = 1; return p[0]; } return null; }
        static void Set(FileTask t, string types) { if (types == "?any") { t.Types = null; return; } if (types == "?shot") { t.Types = "png jpg jpeg".Split(' '); if (t.Name == "") t.Name = "?shot"; return; } t.Types = types.Split(' '); }

        /// <summary>null: these words are about something else.</summary>
        internal IntentResult Resolve(List<Word> words, string source, IntentContext context)
        {
            if (context.Due) return null; List<Word> l = Polite.Strip(words);
            if (undo.Find(l) != null) return new IntentResult { Complete = true, Act = delegate { return Helpers.Say(Back(), true); } };
            FileTask t = Parse(words, source, context.Now); if (t == null) return null; return new IntentResult { Complete = true, Act = delegate(ActContext c) { return Helpers.Say(Work(t, c), true); } };
        }

        // ---- choosing the files --------------------------------------------------------------------------------------
        static readonly string[] shots = { "ekran goruntusu", "ekran alintisi", "screenshot", "screen shot", "bildschirmfoto", "屏幕截图", "屏幕快照", "截屏", "截图", "snip" };
        static bool IsHidden(FileSystemInfo f) { return (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0 || f.Name.StartsWith(".", StringComparison.Ordinal) || f.Name.StartsWith("~$", StringComparison.Ordinal); }
        static readonly HashSet<string> unfinished = Phrases.Set("crdownload part tmp partial download opdownload"), never = Phrases.Set("lnk url ini website appref-ms");
        static string Type(string name) { return Path.GetExtension(name).TrimStart('.').ToLowerInvariant(); }
        /// <summary>Files that lie in the folder itself, not deeper. Shortcuts and downloads that still run are left where they are.</summary>
        internal static List<FileInfo> Choose(string folder, FileTask t)
        {
            var r = new List<FileInfo>(); foreach (FileInfo f in new DirectoryInfo(folder).EnumerateFiles())
            {
                string type = Type(f.Name); if (IsHidden(f) || unfinished.Contains(type) || never.Contains(type)) continue; if (t.Types != null && Array.IndexOf(t.Types, type) < 0) continue;
                if (t.From != null) { DateTime at = t.Where == "downloads" ? f.CreationTime : f.LastWriteTime; if (at < t.From || at >= t.To) continue; }
                if (t.Name == "?shot") { string s = TextTools.Norm(f.Name); if (!shots.Any(delegate(string x) { return s.IndexOf(x, StringComparison.Ordinal) >= 0; })) continue; } else if (t.Name != "") { string s = TextTools.Compact(f.Name); if (!TextTools.Norm(t.Name).Split(' ').All(delegate(string x) { return s.IndexOf(TextTools.Compact(x), StringComparison.Ordinal) >= 0; })) continue; }
                r.Add(f); if (r.Count >= Most) break;
            }
            r.Sort(delegate(FileInfo a, FileInfo b) { int c = a.LastWriteTime.CompareTo(b.LastWriteTime); return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); }); return r;
        }

        static readonly HashSet<string> reserved = Phrases.Set("con prn aux nul com1 com2 com3 com4 com5 com6 com7 com8 com9 lpt1 lpt2 lpt3 lpt4 lpt5 lpt6 lpt7 lpt8 lpt9");
        /// <summary>A name that a folder or file can have; never a path.</summary>
        internal static bool IsName(string s) { return !string.IsNullOrWhiteSpace(s) && s.Length <= 80 && s.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && s.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }) < 0 && !s.EndsWith(".", StringComparison.Ordinal) && !reserved.Contains(s.Split('.')[0].Trim().ToLowerInvariant()) && s.Trim('.', ' ').Length > 0; }

        /// <summary>A folder with this name: beside the files, then in the usual places. Else a new one beside the files.</summary>
        string Target(string folder, FileTask t, out bool fresh)
        {
            fresh = false; if (t.Known != null) return Folders(t.Known).FirstOrDefault(); var where = new List<string> { folder }; foreach (string p in new[] { "desktop", "documents", "pictures", "downloads" }) where.AddRange(Folders(p)); string k = TextTools.Norm(t.To_);
            foreach (string w in where.Distinct(StringComparer.OrdinalIgnoreCase)) if (Directory.Exists(w)) foreach (DirectoryInfo d in new DirectoryInfo(w).EnumerateDirectories()) if (!IsHidden(d) && TextTools.Norm(d.Name) == k) return d.FullName; fresh = true; return Path.Combine(folder, t.To_);
        }

        static string PlaceName(string where) { return where == "desktop" ? Settings.L("Masaüstü", "Desktop") : where == "downloads" ? Settings.L("İndirilenler", "Downloads") : where == "documents" ? Settings.L("Belgeler", "Documents") : where == "pictures" ? Settings.L("Resimler", "Pictures") : where == "videos" ? Settings.L("Videolar", "Videos") : Settings.L("Müzik", "Music"); }
        static string Files(int n) { return Settings.L(n + " dosya", n == 1 ? "one file" : n + " files"); }
        static void Show(StringBuilder b, List<string> lines) { for (int i = 0; i < lines.Count && i < Listed; i++) b.Append("\n• ").Append(lines[i]); if (lines.Count > Listed) b.Append(Settings.L("\nve " + (lines.Count - Listed) + " tane daha", "\nand " + (lines.Count - Listed) + " more")); }

        // ---- doing it ------------------------------------------------------------------------------------------------
        sealed class Plan { public List<Moved> Files = new List<Moved>(); public List<string> Folders = new List<string>(); }

        internal string Work(FileTask t, ActContext c)
        {
            string folder = Folders(t.Where).FirstOrDefault(); if (folder == null) return Settings.L("Bu klasörü bulamadım.", "I could not find this folder.");
            try
            {
                if (t.To_ != "" && !IsName(t.To_)) return Settings.L("“" + t.To_ + "” bir klasör ya da dosya adı olamaz. Başka bir ad söyle.", "“" + t.To_ + "” cannot be the name of a folder or file. Choose another one."); c.Tell(Settings.L("Dosyalara bakıyorum", "Looking at the files")); if (t.Do == "tidy") return Tidy(folder, t, c);
                List<FileInfo> files = Choose(folder, t); if (files.Count == 0) return Settings.L(PlaceName(t.Where) + " klasöründe böyle bir dosya yok.", "There is no such file in " + PlaceName(t.Where) + "."); var b = new StringBuilder(); var p = new Plan(); string shown = null;
                if (t.Do == "rename")
                {
                    // Numbered from the oldest to the newest; the numbers all have the same length, so that Explorer sorts them.
                    int width = files.Count.ToString(CultureInfo.InvariantCulture).Length, number = 1; var taken = new HashSet<string>(new DirectoryInfo(folder).EnumerateFileSystemInfos().Select(delegate(FileSystemInfo f) { return f.Name; }), StringComparer.OrdinalIgnoreCase); foreach (FileInfo f in files) taken.Remove(f.Name);
                    foreach (FileInfo f in files) { string to; do { to = t.To_ + (files.Count == 1 ? number == 1 ? "" : " " + number : " " + number.ToString("D" + width, CultureInfo.InvariantCulture)) + f.Extension; number++; } while (!taken.Add(to)); if (to != f.Name) p.Files.Add(new Moved { From = f.FullName, To = Path.Combine(folder, to) }); }
                    if (p.Files.Count == 0) return Settings.L("Dosyaların adı zaten böyle.", "The files already have these names."); b.Append(Settings.L(PlaceName(t.Where) + " klasöründeki " + Files(p.Files.Count) + " yeniden adlandırılsın mı?", "Rename " + Files(p.Files.Count) + " in " + PlaceName(t.Where) + "?")); Show(b, p.Files.ConvertAll(delegate(Moved m) { return FileFinder.Shown(Path.GetFileName(m.From), 40) + " → " + FileFinder.Shown(Path.GetFileName(m.To), 40); }));
                }
                else
                {
                    bool fresh; string to = Target(folder, t, out fresh); if (to == null) return Settings.L("Bu klasörü bulamadım.", "I could not find this folder."); if (string.Equals(Path.GetFullPath(to).TrimEnd('\\', '/'), Path.GetFullPath(folder).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) return Settings.L("Dosyalar zaten orada.", "The files are there already."); if (fresh) p.Folders.Add(to);
                    foreach (FileInfo f in files) p.Files.Add(new Moved { From = f.FullName, To = Path.Combine(to, f.Name), Copy = t.Do == "copy" }); shown = t.Known != null ? PlaceName(t.Known) : Path.GetFileName(to); string beside = Path.GetFileName(Path.GetDirectoryName(to)), where = fresh ? Settings.L("“" + shown + "” adında yeni bir klasöre", "a new folder “" + shown + "”") : t.Known != null ? Settings.L("“" + shown + "” klasörüne", "“" + shown + "”") : Settings.L("“" + shown + "” klasörüne (" + beside + " içinde)", "the folder “" + shown + "” (in " + beside + ")");
                    b.Append(t.Do == "copy" ? Settings.L(PlaceName(t.Where) + " klasöründeki " + Files(files.Count) + " " + where + " kopyalansın mı?", "Copy " + Files(files.Count) + " from " + PlaceName(t.Where) + " to " + where + "?") : Settings.L(PlaceName(t.Where) + " klasöründeki " + Files(files.Count) + " " + where + " taşınsın mı?", "Move " + Files(files.Count) + " from " + PlaceName(t.Where) + " to " + where + "?")); Show(b, files.ConvertAll(delegate(FileInfo f) { return FileFinder.Shown(f.Name, 60); }));
                }
                if (!c.Ask(b.ToString())) return Settings.L("Tamam, dosyalara dokunmadım.", "All right, I did not touch the files."); return Carry(p, t.Do, shown, c);
            }
            catch (UnauthorizedAccessException) { return NotAllowed; } catch (IOException e) { ErrorLog.Write("files", new IOException(e.GetType().Name)); return Settings.L("Klasöre ulaşamadım, dosyalara dokunmadım.", "I could not reach the folder, so I did not touch the files."); }
        }
        static string NotAllowed { get { return Settings.L("Windows bu klasöre dokunmama izin vermedi.", "Windows did not let me touch this folder."); } }

        /// <summary>Every kind into a folder of its own. What has no kind stays.</summary>
        string Tidy(string folder, FileTask t, ActContext c)
        {
            var groups = new[] { new { Name = Settings.L("Resimler", "Pictures"), Types = Pictures }, new { Name = Settings.L("Belgeler", "Documents"), Types = Documents }, new { Name = Settings.L("Videolar", "Videos"), Types = Videos }, new { Name = Settings.L("Müzik", "Music"), Types = Music }, new { Name = Settings.L("Arşivler", "Archives"), Types = Archives }, new { Name = Settings.L("Kurulumlar", "Installers"), Types = Installers } };
            var p = new Plan(); var lines = new List<string>(); int left = 0; List<FileInfo> files = Choose(folder, t);
            foreach (var g in groups) { string[] types = g.Types.Split(' '); List<FileInfo> l = files.FindAll(delegate(FileInfo f) { return Array.IndexOf(types, Type(f.Name)) >= 0; }); if (l.Count == 0) continue; string to = Path.Combine(folder, g.Name); if (!Directory.Exists(to)) p.Folders.Add(to); foreach (FileInfo f in l) p.Files.Add(new Moved { From = f.FullName, To = Path.Combine(to, f.Name) }); lines.Add(g.Name + ": " + Files(l.Count)); } left = files.Count - p.Files.Count;
            if (p.Files.Count == 0) return Settings.L(PlaceName(t.Where) + " zaten düzenli, taşınacak dosya yok.", PlaceName(t.Where) + " is tidy already, there is nothing to move.");
            var b = new StringBuilder(Settings.L(PlaceName(t.Where) + " klasöründeki " + Files(p.Files.Count) + " türüne göre klasörlere ayrılsın mı?", "Sort " + Files(p.Files.Count) + " in " + PlaceName(t.Where) + " into folders by kind?")); foreach (string s in lines) b.Append("\n• ").Append(s); b.Append(Settings.L("\nKısayollara ve klasörlere dokunmam.", "\nI leave shortcuts and folders alone.")); if (left > 0) b.Append(Settings.L(" Türünü bilmediğim " + Files(left) + " yerinde kalır.", " " + Files(left) + " of a kind I don't know stays."));
            return c.Ask(b.ToString()) ? Carry(p, "tidy", null, c) : Settings.L("Tamam, dosyalara dokunmadım.", "All right, I did not touch the files.");
        }

        /// <summary>A name that is still free: "Fatura.pdf", "Fatura (2).pdf".</summary>
        static string Free(string path) { if (!File.Exists(path) && !Directory.Exists(path)) return path; string f = Path.GetDirectoryName(path), n = Path.GetFileNameWithoutExtension(path), e = Path.GetExtension(path); for (int i = 2; ; i++) { string p = Path.Combine(f, n + " (" + i + ")" + e); if (!File.Exists(p) && !Directory.Exists(p)) return p; } }

        string Carry(Plan p, string what, string to, ActContext c)
        {
            var done = new Done(); var stuck = new List<string>(); bool stopped = false;
            foreach (string f in p.Folders) { Directory.CreateDirectory(f); done.Made.Add(f); }
            // New names can be the old names of other files ("Tatil 2" becomes "Tatil 1"), so all of them step aside first.
            var steps = new List<Moved>(); if (what == "rename" && p.Files.Any(delegate(Moved m) { return p.Files.Any(delegate(Moved o) { return o != m && string.Equals(o.From, m.To, StringComparison.OrdinalIgnoreCase); }); }))
            {
                string mark = ".suzul-" + Guid.NewGuid().ToString("N").Substring(0, 8); foreach (Moved m in p.Files) { string aside = m.From + mark; string why = Move(m.From, aside, false); if (why != null) { stuck.Add(Path.GetFileName(m.From)); continue; } steps.Add(new Moved { From = aside, To = m.To, Copy = false }); done.Files.Add(new Moved { From = m.From, To = aside }); }
                for (int i = 0; i < steps.Count; i++) { string target = Free(steps[i].To); if (Move(steps[i].From, target, false) == null) done.Files[i].To = target; else { stuck.Add(Path.GetFileName(done.Files[i].From)); if (Move(steps[i].From, done.Files[i].From, false) == null) done.Files[i].To = done.Files[i].From; } } done.Files.RemoveAll(delegate(Moved m) { return m.From == m.To; });
            }
            else for (int i = 0; i < p.Files.Count; i++)
                {
                    if (c.Cancelled()) { stopped = true; break; } if (i % 20 == 19) c.Tell(Settings.L(i + 1 + " / " + p.Files.Count + " dosya", (i + 1) + " of " + p.Files.Count + " files")); Moved m = p.Files[i]; string target = Free(m.To); if (Move(m.From, target, m.Copy) != null) { stuck.Add(Path.GetFileName(m.From)); continue; } done.Files.Add(new Moved { From = m.From, To = target, Copy = m.Copy });
                }
            if (done.Files.Count == 0) { foreach (string f in done.Made) Remove(f); return stopped ? Settings.L("Durdum, dosyalara dokunmadım.", "I stopped and did not touch the files.") : Settings.L("Hiçbirini yapamadım, dosyalar başka bir programda açık olabilir.", "None of them worked; the files may be open in another program."); }
            lock (gate) last = done; if (Follow != null) Follow.CanUndo(Back); int n = done.Files.Count; var b = new StringBuilder(stopped ? Settings.L("Durdum. ", "I stopped. ") : "");
            b.Append(what == "rename" ? Settings.L(Files(n) + " yeniden adlandırıldı.", Files(n) + " renamed.") : what == "copy" ? Settings.L(Files(n) + " “" + to + "” klasörüne kopyalandı.", Files(n) + " copied to “" + to + "”.") : what == "tidy" ? Settings.L(Files(n) + " klasörlere ayrıldı.", Files(n) + " sorted into folders.") : Settings.L(Files(n) + " “" + to + "” klasörüne taşındı.", Files(n) + " moved to “" + to + "”."));
            if (stuck.Count > 0) { b.Append(Settings.L("\n" + Files(stuck.Count) + " yerinde kaldı, başka bir programda açık olabilir:", "\n" + Files(stuck.Count) + " stayed, maybe open in another program:")); Show(b, stuck.ConvertAll(delegate(string s) { return FileFinder.Shown(s, 60); })); } return b.Append(Settings.L("\n“Dosyaları geri al” dersen eski haline getiririm.", "\nSay “put the files back” to undo it.")).ToString();
        }
        /// <summary>null when it worked. Nothing is ever written over.</summary>
        static string Move(string from, string to, bool copy)
        {
            try { if (copy) File.Copy(from, to, false); else File.Move(from, to); return null; } catch (IOException e) { return e.GetType().Name; } catch (UnauthorizedAccessException e) { return e.GetType().Name; } catch (NotSupportedException e) { return e.GetType().Name; }
        }
        static void Remove(string folder) { try { if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder); } catch (IOException) { } catch (UnauthorizedAccessException) { } }       // only when it is empty again

        string Back()
        {
            Done d; lock (gate) { d = last; last = null; } if (d == null) return Settings.L("Geri alacak bir dosya işi yok.", "There is no file job to undo."); int good = 0, gone = 0; var stuck = new List<string>(); string mark = ".suzul-" + Guid.NewGuid().ToString("N").Substring(0, 8);
            // The last one first. A copy that nobody changed goes away again; one that was changed stays.
            var back = new List<Moved>(); for (int i = d.Files.Count - 1; i >= 0; i--)
            {
                Moved m = d.Files[i]; if (!File.Exists(m.To)) { gone++; continue; } if (m.Copy) { try { var a = new FileInfo(m.From); var x = new FileInfo(m.To); if (a.Exists && a.Length == x.Length && a.LastWriteTimeUtc == x.LastWriteTimeUtc) { x.Delete(); good++; } else stuck.Add(x.Name); } catch (IOException) { stuck.Add(Path.GetFileName(m.To)); } catch (UnauthorizedAccessException) { stuck.Add(Path.GetFileName(m.To)); } continue; }
                string aside = m.To + mark; if (Move(m.To, aside, false) != null) { stuck.Add(Path.GetFileName(m.To)); continue; } back.Add(new Moved { From = aside, To = m.From });
            }
            foreach (Moved m in back) { if (Directory.Exists(Path.GetDirectoryName(m.To)) && Move(m.From, Free(m.To), false) == null) good++; else { string was = m.From.Substring(0, m.From.Length - mark.Length); Move(m.From, Free(was), false); stuck.Add(Path.GetFileName(was)); } } foreach (string f in d.Made) Remove(f);
            var b = new StringBuilder(Settings.L("Geri aldım, " + Files(good) + " eski yerinde.", "Undone, " + Files(good) + " back in place.")); if (gone > 0) b.Append(Settings.L(" " + Files(gone) + " artık yok.", " " + Files(gone) + " no longer there.")); if (stuck.Count > 0) { b.Append(Settings.L("\nŞunları geri alamadım:", "\nI could not bring these back:")); Show(b, stuck.ConvertAll(delegate(string s) { return FileFinder.Shown(s, 60); })); } return b.ToString();
        }
    }
}
