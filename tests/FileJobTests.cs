// Moving, sorting and renaming files: first what the sentences mean, then real files in a folder of the test. "=> -" is about something else.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Suzul
{
    static class FileJobTests
    {
        static readonly DateTime now = new DateTime(2026, 3, 4, 14, 5, 0);        // a Wednesday
        static string Task(string s)
        {
            FileTask t = FileJobs.Parse(Word.Read(s), s, now); if (t == null) return "-"; return t.Do + " " + t.Where + " " + (t.Types == null ? "*" : t.Types[0]) + (t.Name == "" ? "" : " '" + t.Name + "'") + (t.From == null ? "" : " " + t.From.Value.ToString("MM-dd") + ".." + t.To.Value.ToString("MM-dd")) + (t.Known != null ? " > [" + t.Known + "]" : t.To_ == "" ? "" : " > " + t.To_);
        }
        static void Rows(Check c, string part, string rows, Func<string, string> ask) { foreach (string row in rows.Split('|')) { int i = row.LastIndexOf(" => ", StringComparison.Ordinal); string s = row.Substring(0, i).Trim(); c.Equal(row.Substring(i + 4).Trim(), ask(s), part + " \"" + s + "\""); } }

        sealed class Rig : IDisposable
        {
            public readonly string Root = Path.Combine(Settings.Home, "jobs-" + Guid.NewGuid().ToString("N").Substring(0, 8)); public readonly Helpers H; public readonly Intents I; public string Asked; public bool Yes = true; public int CancelAfter = -1; public long Ms = 1000000; int looked;
            public Rig()
            {
                foreach (string d in new[] { "desktop", "downloads", "documents", "pictures", "videos", "music" }) Directory.CreateDirectory(In(d)); H = new Helpers(Path.Combine(Root, "home")); H.Follow.Clock = delegate { return Ms; }; H.Jobs.Folders = delegate(string w) { return Directory.Exists(In(w)) ? new List<string> { In(w) } : new List<string>(); }; I = new Intents(H);
            }
            public string In(string where, string name = "") { return Path.Combine(Root, where, name.Replace('\\', Path.DirectorySeparatorChar)); }
            public void Put(string where, params string[] names) { for (int i = 0; i < names.Length; i++) { string p = In(where, names[i]); File.WriteAllText(p, names[i]); File.SetCreationTime(p, now.AddDays(-1).AddMinutes(i)); File.SetLastWriteTime(p, now.AddDays(-1).AddMinutes(i)); } }
            public string Say(string words)
            {
                var x = new IntentContext { Now = now }; IntentResult r = I.Resolve(words, x); if (r.Act == null) return r.Plan ?? r.Reply ?? "-"; looked = 0; Asked = null; r = r.Act(new ActContext { Ask = delegate(string q) { Asked = q; return Yes; }, Cancelled = delegate { return CancelAfter >= 0 && ++looked > CancelAfter; } }) ?? new IntentResult(); return r.Plan ?? r.Reply ?? "-";
            }
            public string All(string where) { return string.Join(",", Directory.GetFileSystemEntries(In(where), "*", SearchOption.AllDirectories).Where(File.Exists).Select(p => p.Substring(In(where).Length).TrimStart('\\', '/').Replace('\\', '/')).OrderBy(p => p, StringComparer.Ordinal)); }
            /// <summary>Every file still has what was in it when it was made: its first name.</summary>
            public bool Whole(int count) { string[] f = Directory.GetFiles(Root, "*", SearchOption.AllDirectories).Where(p => p.Replace('\\', '/').IndexOf("/home/", StringComparison.Ordinal) < 0).ToArray(); return f.Length == count && f.Select(File.ReadAllText).Distinct().Count() == count; }
            public void Dispose() { H.Dispose(); }
        }

        public static void Run(Check c)
        {
            string was = Settings.Current.Language; try { Settings.Current.Language = "tr"; Words(c); Moves(c); Tidies(c); Renames(c); Trouble(c); Settings.Current.Language = "en"; EnglishWords(c); Others(c); } finally { Settings.Current.Language = was; }
        }

        static void Words(Check c)
        {
            Rows(c, "words", "masaüstündeki pdf'leri Faturalar klasörüne topla => move desktop pdf > Faturalar|masaüstündeki bütün pdfleri Faturalar klasörüne taşır mısın => move desktop pdf > Faturalar|masaüstünden resimleri Tatil 2026 klasörüne koy => move desktop jpg > Tatil 2026|masa üstündeki resimleri belgelere taşı => move desktop jpg > [documents]|indirilenlerdeki resimleri resimler klasörüne taşı => move downloads jpg > [pictures]|indirilenler klasöründeki word dosyalarını İş klasörüne at => move downloads docx > İş|bugün indirdiğim dosyaları Proje klasörüne taşı => move downloads * 03-04..03-05 > Proje|dün indirdiğim pdf'leri masaüstüne taşı => move downloads pdf 03-03..03-04 > [desktop]|masaüstündeki fatura dosyalarını Muhasebe klasörüne topla => move desktop * 'fatura' > Muhasebe|masaüstündeki ekran görüntülerini Ekranlar klasörüne taşı => move desktop png '?shot' > Ekranlar|belgelerdeki excel dosyalarını yeni bir Tablolar klasörüne kopyala => copy documents xlsx > Tablolar|masaüstündeki bu haftaki videoları \"Ham Çekim\" klasörüne taşı => move desktop mp4 03-02..03-09 > Ham Çekim|geçen ay indirdiğim zipleri Arşiv klasörüne taşı => move downloads zip 02-01..03-01 > Arşiv|masaüstündeki her şeyi Eski klasörüne taşı => move desktop * > Eski", Task);
            Rows(c, "words", "masaüstünü topla => tidy desktop *|masaüstünü düzenle => tidy desktop *|masaüstümü toparla => -|masaüstünü toparlar mısın => tidy desktop *|indirilenleri düzenle => tidy downloads *|indirilenler klasörünü düzenler misin => tidy downloads *|belgeler klasörünü topla => tidy documents *|masaüstündeki resimleri Tatil diye adlandır => rename desktop jpg > Tatil|masaüstündeki resimleri Yaz Tatili olarak yeniden adlandır => rename desktop jpg > Yaz Tatili|masaüstündeki fotoğrafların adını Düğün yap => rename desktop jpg > Düğün", Task);
            Rows(c, "words", "pdf'i Faturalar klasörüne taşı => -|bu dosyayı Faturalar klasörüne taşı => -|seçili dosyaları X klasörüne taşı => -|dosyaları taşı => -|resimleri yan yana koy => -|masaüstünü göster => -|masaüstüne dön => -|masaüstündeki pdf'i aç => -|masaüstündeki dosyaları sil => -|Chrome'u sola taşı => -|bunu diğer ekrana taşı => -|sayıları topla => -|5 ile 3'ü topla => -|odamı topla => -|metni düzenle => -|bu metni düzelt => -|masaüstündeki resimleri göster => -|takvimi düzenle => -|bilgisayarı yeniden adlandır => -|masaüstündeki pdf'leri birleştir => -|masaüstündeki pdf'leri Ali'ye gönder => -|resimleri klasöre taşı => -", Task);
        }

        static void EnglishWords(Check c)
        {
            Rows(c, "english", "move the pdfs on my desktop to Invoices => move desktop pdf > Invoices|move all pictures from my downloads into the folder Holiday 2026 => move downloads jpg > Holiday 2026|put the photos on my desktop in a new folder called Trip => move desktop jpg > Trip|copy the excel files in my documents to the Backup folder => copy documents xlsx > Backup|move the files I downloaded today to Project => move downloads * 03-04..03-05 > Project|move the invoice files on the desktop to Accounts => move desktop * 'invoice' > Accounts|move my screenshots from the desktop to my pictures => move desktop png '?shot' > [pictures]|tidy up my desktop => tidy desktop *|clean up my downloads folder => tidy downloads *|organize my desktop => tidy desktop *|rename the pictures on my desktop to Wedding => rename desktop jpg > Wedding|move the file to the left => -|move chrome to the left => -|put it in the bin => -|sort the list => -|move this to my documents => -|clean my windows => -|copy this file to the desktop => -|rename this file to report => -|put on some music => -", Task);
        }

        static void Moves(Check c)
        {
            using (var r = new Rig())
            {
                r.Put("desktop", "a.pdf", "b.PDF", "c.jpg", "Program.lnk", "yarım.pdf.crdownload", "Fatura Ocak.docx"); string got = r.Say("masaüstündeki pdf'leri Faturalar klasörüne topla"); c.Equal("Masaüstü klasöründeki 2 dosya “Faturalar” adında yeni bir klasöre taşınsın mı?\n• a.pdf\n• b.PDF", r.Asked, "move: asks with the list"); c.That(got.StartsWith("2 dosya “Faturalar” klasörüne taşındı."), "move: " + got); c.Equal("Fatura Ocak.docx,Faturalar/a.pdf,Faturalar/b.PDF,Program.lnk,c.jpg,yarım.pdf.crdownload", r.All("desktop"), "move: only these files");
                r.Put("desktop", "x.pdf"); File.WriteAllText(r.In("desktop", "a.pdf"), "yeni a"); r.Say("masaüstündeki pdf'leri faturalar klasörüne topla"); c.That(r.Asked.Contains("“Faturalar” klasörüne (desktop içinde)"), "move: into the folder that is there: " + r.Asked); c.Equal("a.pdf|yeni a", File.ReadAllText(r.In("desktop", "Faturalar\\a.pdf")) + "|" + File.ReadAllText(r.In("desktop", "Faturalar\\a (2).pdf")), "move: nothing is written over");
                got = r.Say("dosyaları geri al"); c.That(got.StartsWith("Geri aldım, 2 dosya eski yerinde."), "move: back: " + got); c.That(File.ReadAllText(r.In("desktop", "a.pdf")) == "yeni a" && File.Exists(r.In("desktop", "Faturalar\\a.pdf")), "move: each file at its own place"); c.Equal("Geri alacak bir dosya işi yok.", r.Say("dosyaları geri al"), "move: only once"); c.That(r.Whole(8), "move: no file is lost");
                r.Yes = false; string before = r.All("desktop"); c.Equal("Tamam, dosyalara dokunmadım.", r.Say("masaüstündeki resimleri Yeni klasörüne taşı"), "move: no is no"); c.Equal(before, r.All("desktop"), "move: and nothing happened"); c.That(!Directory.Exists(r.In("desktop", "Yeni")), "move: not even a folder"); r.Yes = true;
                r.Say("masaüstündeki resimleri belgelere kopyala"); c.That(File.Exists(r.In("desktop", "c.jpg")) && File.Exists(r.In("documents", "c.jpg")), "copy: both are there"); c.That(r.Say("geri al").StartsWith("Geri aldım, 1 dosya") && !File.Exists(r.In("documents", "c.jpg")) && File.Exists(r.In("desktop", "c.jpg")), "copy: undone, the first one stays"); c.Equal("Masaüstü klasöründe böyle bir dosya yok.", r.Say("masaüstündeki videoları X klasörüne taşı"), "move: none there"); c.Equal(null, r.Asked, "move: then nobody is asked");
                r.Say("masaüstündeki fatura dosyalarını belgelere taşı"); c.Equal("Fatura Ocak.docx", r.All("documents"), "move: by a part of the name");
            }
            using (var r = new Rig()) { r.Put("downloads", Enumerable.Range(1, 9).Select(i => "resim" + i + ".png").ToArray()); r.Say("indirilenlerdeki resimleri resimlere taşı"); c.That(r.Asked.EndsWith("• resim5.png\nve 4 tane daha"), "move: a long list is cut: " + r.Asked); c.Equal(9, Directory.GetFiles(r.In("pictures")).Length, "move: all of them"); r.Ms += 60000; c.Equal("key: ctrl+z", r.Say("geri al"), "move: a bare undo later means the program in front"); c.That(r.Say("dosyaları geri koy").StartsWith("Geri aldım, 9 dosya"), "move: said in full it still works"); }
        }

        static void Tidies(Check c)
        {
            using (var r = new Rig())
            {
                r.Put("desktop", "a.pdf", "b.docx", "c.jpg", "d.mp4", "e.zip", "f.xyz", "Oyun.lnk", "kur.exe"); Directory.CreateDirectory(r.In("desktop", "Proje")); Directory.CreateDirectory(r.In("desktop", "Resimler")); string got = r.Say("masaüstünü düzenle"); c.Equal("Masaüstü klasöründeki 6 dosya türüne göre klasörlere ayrılsın mı?\n• Resimler: 1 dosya\n• Belgeler: 2 dosya\n• Videolar: 1 dosya\n• Arşivler: 1 dosya\n• Kurulumlar: 1 dosya\nKısayollara ve klasörlere dokunmam. Türünü bilmediğim 1 dosya yerinde kalır.", r.Asked, "tidy: asks");
                c.Equal("Arşivler/e.zip,Belgeler/a.pdf,Belgeler/b.docx,Kurulumlar/kur.exe,Oyun.lnk,Resimler/c.jpg,Videolar/d.mp4,f.xyz", r.All("desktop"), "tidy: " + got); c.Equal("Masaüstü zaten düzenli, taşınacak dosya yok.", r.Say("masaüstünü topla"), "tidy: again"); r.Say("dosyaları geri al"); c.Equal("Oyun.lnk,a.pdf,b.docx,c.jpg,d.mp4,e.zip,f.xyz,kur.exe", r.All("desktop"), "tidy: back"); c.That(!Directory.Exists(r.In("desktop", "Belgeler")) && Directory.Exists(r.In("desktop", "Resimler")) && Directory.Exists(r.In("desktop", "Proje")), "tidy: new folders go again, old ones stay");
            }
        }

        static void Renames(Check c)
        {
            using (var r = new Rig())
            {
                r.Put("desktop", "IMG_9.jpg", "IMG_1.jpg", "IMG_5.png", "not.txt"); r.Say("masaüstündeki resimleri Tatil diye adlandır"); c.That(r.Asked.Contains("• IMG_9.jpg → Tatil 1.jpg\n• IMG_1.jpg → Tatil 2.jpg\n• IMG_5.png → Tatil 3.png"), "rename: oldest first: " + r.Asked); c.Equal("Tatil 1.jpg,Tatil 2.jpg,Tatil 3.png,not.txt", r.All("desktop"), "rename"); c.Equal("Dosyaların adı zaten böyle.", r.Say("masaüstündeki resimleri Tatil diye adlandır"), "rename: twice");
                File.SetLastWriteTime(r.In("desktop", "Tatil 3.png"), now.AddDays(-9)); File.Move(r.In("desktop", "Tatil 3.png"), r.In("desktop", "Tatil 3.jpg")); r.Say("masaüstündeki resimleri Tatil diye adlandır"); c.Equal("IMG_5.png,IMG_9.jpg,IMG_1.jpg", string.Join(",", new[] { 1, 2, 3 }.Select(i => File.ReadAllText(r.In("desktop", "Tatil " + i + ".jpg")))), "rename: names change places and nothing is lost"); c.That(r.Say("geri al").StartsWith("Geri aldım, 3 dosya"), "rename: back"); c.Equal("IMG_9.jpg,IMG_1.jpg,IMG_5.png", string.Join(",", new[] { 1, 2, 3 }.Select(i => File.ReadAllText(r.In("desktop", "Tatil " + i + ".jpg")))), "rename: as before"); c.That(r.Whole(4), "rename: every file is there");
            }
            using (var r = new Rig()) { r.Put("desktop", Enumerable.Range(1, 12).Select(i => "x" + i + ".jpg").ToArray()); File.WriteAllText(r.In("desktop", "Gezi 03.jpg.txt"), "başka"); r.Say("masaüstündeki resimleri Gezi diye adlandır"); c.That(File.Exists(r.In("desktop", "Gezi 01.jpg")) && File.Exists(r.In("desktop", "Gezi 12.jpg")), "rename: numbers of the same length: " + r.All("desktop")); }
            using (var r = new Rig()) { r.Put("desktop", "tek.pdf"); r.Say("masaüstündeki pdf'leri Sözleşme diye adlandır"); c.Equal("Sözleşme.pdf", r.All("desktop"), "rename: a single file needs no number"); }
        }

        static void Trouble(Check c)
        {
            foreach (string bad in new[] { "a/b", "a\\b", "..", "con", "a:b", "x?", "son.", new string('x', 90), " " }) c.That(!FileJobs.IsName(bad), "names: refuses " + bad); foreach (string good in new[] { "Faturalar", "2026 Ocak", "C++ dersleri", "发票", "a.b" }) c.That(FileJobs.IsName(good), "names: " + good);
#if !MAC           // an open file keeps its place on Windows; on a Mac it may be moved, and that harms nothing
            using (var r = new Rig()) { r.Put("desktop", "a.pdf", "b.pdf"); c.That(r.Say("masaüstündeki pdf'leri ..\\gizli klasörüne taşı").Contains("olamaz"), "trouble: a path is no name"); using (File.Open(r.In("desktop", "a.pdf"), FileMode.Open, FileAccess.Read, FileShare.None)) { string got = r.Say("masaüstündeki pdf'leri Kutu klasörüne taşı"); c.That(got.StartsWith("1 dosya “Kutu” klasörüne taşındı.\n1 dosya yerinde kaldı") && got.Contains("• a.pdf"), "trouble: a file that is open stays: " + got); } c.That(r.Whole(2), "trouble: both are there"); }
            using (var r = new Rig()) { r.Put("desktop", "a.pdf"); using (File.Open(r.In("desktop", "a.pdf"), FileMode.Open, FileAccess.Read, FileShare.None)) c.That(r.Say("masaüstündeki pdf'leri Kutu klasörüne taşı").StartsWith("Hiçbirini yapamadım"), "trouble: none worked"); c.That(!Directory.Exists(r.In("desktop", "Kutu")), "trouble: the empty folder goes again"); }
#else
            using (var r = new Rig()) { r.Put("desktop", "a.pdf"); c.That(r.Say("masaüstündeki pdf'leri ..\\gizli klasörüne taşı").Contains("olamaz"), "trouble: a path is no name"); }
#endif
            using (var r = new Rig()) { r.Put("desktop", Enumerable.Range(1, 6).Select(i => i + ".pdf").ToArray()); r.CancelAfter = 3; string got = r.Say("masaüstündeki pdf'leri Kutu klasörüne taşı"); c.That(got.StartsWith("Durdum. 3 dosya"), "trouble: Esc stops it: " + got); r.CancelAfter = -1; r.Say("dosyaları geri al"); c.Equal("1.pdf,2.pdf,3.pdf,4.pdf,5.pdf,6.pdf", r.All("desktop"), "trouble: and it can be undone"); }
            using (var r = new Rig()) { r.Put("desktop", "a.pdf"); r.Say("masaüstündeki pdf'leri Kutu klasörüne taşı"); File.Delete(r.In("desktop", "Kutu\\a.pdf")); c.That(r.Say("dosyaları geri al").Contains("1 dosya artık yok"), "trouble: a file that was deleted meanwhile"); }
        }

        static void Others(Check c)
        {
            foreach (string code in new[] { "de", "zh" })
            {
                Settings.Current.Language = code; bool de = code == "de"; using (var r = new Rig())
                {
                    r.Put("desktop", "a.pdf", "b.jpg", "c.jpg"); string folder = de ? "Rechnungen" : "发票"; r.Say(de ? "Verschiebe die PDFs auf dem Desktop in den Ordner Rechnungen" : "把桌面上的PDF文件移到发票文件夹"); c.That(File.Exists(r.In("desktop", folder + "\\a.pdf")), code + ": move: " + r.All("desktop") + " | " + r.Asked); r.Say(de ? "Leg die Dateien zurück" : "把文件放回去"); c.That(File.Exists(r.In("desktop", "a.pdf")), code + ": back");
                    r.Say(de ? "Benenne die Bilder auf meinem Schreibtisch in Urlaub um" : "把桌面上的图片重命名为旅行"); c.That(File.Exists(r.In("desktop", (de ? "Urlaub" : "旅行") + " 1.jpg")), code + ": rename: " + r.All("desktop")); r.Say(de ? "Räum meinen Desktop auf" : "整理一下桌面"); c.That(r.Asked != null && r.All("desktop").Split(',').All(p => p.Contains("/")), code + ": tidy: " + r.All("desktop"));
                    if (!de) { r.Put("downloads", "d.png"); r.Say("把下载文件夹里的图片移到桌面"); c.That(File.Exists(r.In("desktop", "d.png")), "zh: to a folder of Windows: " + r.Asked); } else { r.Put("downloads", "d.png"); r.Say("Verschieb die Bilder in meinen Downloads auf den Desktop"); c.That(File.Exists(r.In("desktop", "d.png")), "de: to a folder of Windows: " + r.Asked); }
                }
            }
        }
    }
}
