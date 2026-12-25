// Text in pictures, what was copied, and names for speech recognition. Nothing here touches the user's clipboard, screen or files: the clipboard is
// that of a desktop of its own, pictures are drawn in memory, windows stand on a screen that does not exist.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public static class TextTests
    {
        static readonly IntPtr Main = new IntPtr(0x111);
        static string Folder() { return Path.Combine(Settings.Home, "texts", Guid.NewGuid().ToString("N").Substring(0, 8)); }

        public static void Run(Check c)
        {
            Settings s = Settings.Current; string language = s.Language; bool copies = s.KeepCopies, card = s.AnswerCard, hands = s.HandsFree;
            try
            {
                s.Language = "tr"; s.KeepCopies = true; Fixing(c); Lessons(c); Quietly(c); BookFile(c); Speech_(c); Steals(c);
                Kinds(c); Copies(c); PasteWords(c); PasteStep(c); OwnClipboard(c);
                Order(c); PictureWords(c); PictureWork(c); Reading(c); Picker(c); Pages(c);
            }
            finally { s.Language = language; s.KeepCopies = copies; s.AnswerCard = card; s.HandsFree = hands; }
        }

        // ---------------------------------------------------------------- names for speech recognition

        static readonly string[] real = "aysegul aysenur mehmet ahmet ankara antalya elma armut kapi".Split(' ');
        /// <summary>A book that knows a few words of the language, so that the result does not depend on this PC.</summary>
        static NameBook Book(params string[] entries)
        {
            var b = new NameBook(Path.Combine(Folder(), "names.json")) { IsWord = delegate(string w) { return real.Contains(TextTools.Compact(w)); } }; b.IsCommand = delegate(string w) { return NameBook.Means(w, new Intents(), Apps()); };
            foreach (string e in entries) { string[] p = e.Split('='); string problem = b.Add(p[0], p.Length > 1 ? p[1] : ""); if (problem != null) throw new InvalidOperationException(e + ": " + problem); } return b;
        }
        static IntentContext Apps() { var c = new IntentContext { Now = new DateTime(2026, 3, 4, 14, 5, 0) }; foreach (string a in "Google Chrome|Adobe Premiere Pro 2025|Not Defteri|Spotify|Hesap Makinesi|WhatsApp|Ayarlar|Dosya Gezgini".Split('|')) c.Apps.Add(new AppEntry { Name = a, Id = a }); c.WindowNames = delegate { return new List<string> { "Chrome", "Not Defteri" }; }; return c; }

        static void Fixing(Check c)
        {
            NameBook b = Book("Premiere=prömiyer,prim yer", "Ayşenur=ayşe nur", "Kağan Yılmaz=kaan yılmaz", "Süzül=süsül", "Kubernetes=kubernetis", "Spotify=ispotifay", "WhatsApp=vatsap", "Çiğdem=çidem", "Mert Can=mercan", "mikroservis=mikro servis");
            foreach (string row in new[] {
                "prömiyeri aç => Premiere'i aç", "Prömiyer'i aç => Premiere'i aç", "prömiyer aç => Premiere aç", "prömiyerde yeni proje aç => Premiere'de yeni proje aç", "prim yeri kapat => Premiere'i kapat", "sesi kıs ve prömiyere geç => sesi kıs ve Premiere'e geç", "Prömiyer, sonra Chrome => Premiere, sonra Chrome",
                "ayşe nura mesaj yaz => Ayşenur'a mesaj yaz", "Ayşe Nur'un doğum günü => Ayşenur'un doğum günü", "kaan yılmazı ara => Kağan Yılmaz'ı ara", "süsül chrome'u aç => Süzül chrome'u aç", "kubernetisi aç => Kubernetes'i aç", "ispotifayı aç => Spotify'ı aç", "vatsaptan yaz => WhatsApp'tan yaz", "vatsapa gir => WhatsApp'a gir", "çidemi ara => Çiğdem'i ara", "mercanı ara => Mert Can'ı ara", "mikro servisi anlat => mikroservisi anlat",
                // these stay as they are
                "prömiyerci geldi => prömiyerci geldi", "süsülcü => süsülcü", "Premiere'i aç => Premiere'i aç", "kaan geldi => kaan geldi", "ayşe geldi, nur gitti => ayşe geldi, nur gitti", "Kağan Yılmaz'ı ara => Kağan Yılmaz'ı ara", "dur => dur", "Hayır, prömiyer değil Premiere => Hayır, prömiyer değil Premiere", "bundan sonra prömiyer deyince Premiere anla => bundan sonra prömiyer deyince Premiere anla", " => " })
            { int i = row.LastIndexOf(" => ", StringComparison.Ordinal); string from = row.Substring(0, i), want = row.Substring(i + 4); c.Equal(want, b.Correct(from), "put right: " + from); }
            c.Equal("Ayşenur'a", NameBook.With("Ayşenur", "Ayşegül", "e"), "the vowels follow the new name"); c.Equal("Ayşegül'ün", NameBook.With("Ayşegül", "Ayşenur", "un"), "and the other way"); c.Equal("Mehmet'ten", NameBook.With("Mehmet", "Muhammed", "den"), "so does the first letter"); c.Equal("Premiere'i", NameBook.With("Premiere", "prömiyer", "i"), "a foreign name keeps what was heard"); c.Equal("Chrome'u", NameBook.With("Chrome", "krom", "u"), "also this one");
            NameBook two = Book("Ayşe Gül=ayşegülü"); c.Equal("Ayşe Gül'ü ara", two.Correct("Ayşe Gül'ü ara"), "what is right already is left alone"); two = Book("Gülay=gülo", "Ayşe Gülo"); c.Equal("Ayşe Gülo geldi, Gülay gitti", two.Correct("Ayşe Gülo geldi, gülo gitti"), "a part of another learned name is no mistake");
            var clock = Stopwatch.StartNew(); NameBook many = Book(); for (int i = 0; i < NameBook.Most; i++) many.Add("Kelimecik" + i, "kelmecik" + i + ",kelimçik" + i); c.That(many.Add("Fazla", "") != null, "300 at most"); clock.Restart(); for (int i = 0; i < 50; i++) many.Correct("Chrome'u aç ve kelmecik299 için bugün hava nasıl diye ara sonra bana Ankara'daki otelleri göster"); double ms = clock.Elapsed.TotalMilliseconds / 50; Console.WriteLine("putting a sentence right with 300 words: {0:0.00} ms", ms); c.That(ms < 60, "quick enough: " + ms); c.That(many.Hints().Count > 5 && string.Join(", ", many.Hints().ToArray()).Length <= 142, "the hint takes only what fits");
        }

        static void Lessons(Check c)
        {
            foreach (string bad in new[] { "aç", "ses", "kapat", "yeni sekme", "chrome", "premiere", "spotify", "dur", "sesi aç", "kaydet", "o", "müzik", "bugün", "ve", "YouTube", "not defteri" }) { NameBook b0 = Book(); c.That(b0.Add("Örnekçe", bad) != null && b0.All().Count == 0, "never heard as something else: " + bad); }
            c.That(Book().Add("a", "") != null && Book().Add("", "") != null && Book().Add("bir iki üç dört beş", "") != null && Book().Add("1234", "") != null && Book().Add("<b>", "") != null && Book().Add(new string('a', 41), "") != null, "what is no name"); c.That(Book().Add("Kağan Yılmaz", "") == null, "a plain name");

            foreach (string row in new[] {
                "bundan sonra 'prömiyer' deyince Premiere anla => Premiere:prömiyer", "prömiyer deyince Premiere anla => Premiere:prömiyer", "“prömiyer” dediğimde Premiere'i anla => Premiere:prömiyer", "prömiyer duyunca Premiere yaz => Premiere:prömiyer", "bundan sonra ben prömiyer dersem sen Premiere anla lütfen => Premiere:prömiyer", "when I say prömiyer, I mean Premiere => Premiere:prömiyer", "from now on when you hear prömiyer write Premiere => Premiere:prömiyer",
                "'süsül' değil Süzül => Süzül:süsül", "süsül değil Süzül => Süzül:süsül", "hayır, süsül değil Süzül dedim => Süzül:süsül", "Süzül, süsül değil => Süzül:süsül", "not süsül but Süzül => Süzül:süsül", "it's Süzül, not süsül => Süzül:süsül",
                "şu ismi öğren: Kağan Yılmaz => Kağan Yılmaz:", "bu kelimeyi öğren: Kubernetes => Kubernetes:", "Ayşenur ismini öğren => Ayşenur:", "şu isimleri öğren: Ayşenur, Kağan Yılmaz ve Mert Can => Ayşenur: Kağan Yılmaz: Mert Can:", "learn this name: Kağan Yılmaz => Kağan Yılmaz:", "Kubernetes kelimesini öğrenir misin => Kubernetes:", "sözlüğe Kubernetes ekle => Kubernetes:", "add Kubernetes to my dictionary => Kubernetes:",
                "Hayır, Ayşegül değil Ayşenur => Ayşenur:Ayşegül" })
            {
                int i = row.LastIndexOf(" => ", StringComparison.Ordinal); string words = row.Substring(0, i); foreach (InputSource by in new[] { InputSource.Typed, InputSource.Voice }) { NameBook b = Book(); var h = new Helpers(Folder()) { Names = b }; b.Follow = h.Follow; IntentContext x = Apps(); x.Source = by; IntentResult r = new Intents(h).Resolve(words, x); string told = r.Act == null ? "nothing: " + Meaning(r) : r.Act(new ActContext { Ask = delegate { return true; } }).Reply; c.Equal(row.Substring(i + 4), string.Join(" ", b.All().Select(delegate(NameEntry e) { return e.Word + ":" + string.Join(",", e.Heard.ToArray()); }).ToArray()), words + " [" + told + "]"); h.Dispose(); }
            }
            // About the world, not about a word.
            foreach (string s in new[] { "kırmızı değil mavi", "sağdaki değil soldaki", "bugün değil yarın", "bu iyi değil", "hava güzel değil bugün", "Chrome değil Spotify", "hayır, sağdaki", "not this but that", "python öğren", "bana İngilizce öğret", "iş modu dediğimde Chrome'u aç", "ona geliyorum dedim", "notu sil", "şu dosyayı unut", "Ali geldi dedim", "bilgisayarım hızlı değil ama iyi", "Excel'de toplama nasıl yapılır" })
            { var h = new Helpers(Folder()) { Names = Book() }; List<Word> l = Polite.Strip(Word.Read(s)); c.That(h.Names.Resolve(l, s, new Intents(h), Apps()) == null, "no lesson: " + s); h.Dispose(); }

            // A name of its own is only mapped when the user says yes. The answer is about this one question.
            NameBook n = Book(); string asked = null; var hh = new Helpers(Folder()) { Names = n }; n.Follow = hh.Follow; var intents = new Intents(hh); IntentResult a = intents.Resolve("Hayır, Ayşegül değil Ayşenur", Apps()).Act(new ActContext { Ask = delegate(string q) { asked = q; return false; } }); c.That(asked != null && asked.Contains("Ayşegül") && n.All()[0].Heard.Count == 0, "asked first: " + asked);
            Func<string, string> say = delegate(string s) { IntentResult r = intents.Resolve(s, Apps()); if (r.Act != null) r = r.Act(new ActContext { Ask = delegate { return true; } }); return r.Plan ?? r.Instead ?? r.Reply; };
            c.That(say("öğrendiğin kelimeler neler").Contains("Ayşenur"), "the list"); say("Ayşenur kelimesini unut"); c.Equal(0, n.All().Count, "forgotten"); say("geri al"); c.Equal(1, n.All().Count, "and back"); say("süsül değil Süzül"); say("geri al"); c.Equal(1, n.All().Count, "a lesson can be taken back"); c.That(say("Zeynep kelimesini unut").Contains("öğrenmemiştim"), "a word nobody taught"); c.That(say("öğrendiğin kelimeleri unut").Contains("unuttum") && n.All().Count == 0, "all of them");
            c.That(say("öğrendiğin kelimeler neler").Contains("öğret"), "an empty list says how to begin"); c.That(say("yanlış duydun").Contains("dedim"), "alone it asks for the words"); Settings.Current.Language = "en"; c.That(say("what words have you learned").Contains("Teach me"), "in English"); Settings.Current.Language = "tr"; hh.Dispose();
        }

        static void Quietly(Check c)
        {
            long now = 1000000; Func<NameBook, string> all = delegate(NameBook x) { return string.Join(" ", x.All().Select(delegate(NameEntry e) { return e.Word + ":" + string.Join(",", e.Heard.ToArray()); }).ToArray()); };
            Action<NameBook, string> speak = delegate(NameBook x, string s) { x.Quiet = null; x.Said(s); if (x.Quiet != null) x.Quiet.Wait(5000); now += 3000; };
            NameBook b = Book(); b.Clock = delegate { return now; }; speak(b, "prömiyeri aç"); speak(b, "hayır, prömiyer değil Premiere"); c.Equal("Premiere:prömiyer", all(b), "learned from a correction"); c.Equal("Premiere'i aç", b.Correct("prömiyeri aç"), "and used");
            b = Book(); b.Clock = delegate { return now; }; speak(b, "Ayşegül'e yaz"); speak(b, "hayır, Ayşegül değil Ayşenur"); c.Equal("Ayşenur:", all(b), "a name of its own is never taken for a mistake"); c.Equal("Ayşegül'e yaz", b.Correct("Ayşegül'e yaz"), "it stays itself");
            b = Book(); b.Clock = delegate { return now; }; speak(b, "Ankara hava durumu"); speak(b, "hayır Ankara değil Antalya"); c.Equal("Ankara hava durumu", b.Correct("Ankara hava durumu"), "nor a place"); speak(b, "sağdaki düğmeye bas"); speak(b, "hayır sağdaki değil soldaki"); speak(b, "müziği aç"); speak(b, "hayır müziği değil videoyu"); c.Equal("Antalya:", all(b), "nor everyday words");
            b = Book(); b.Clock = delegate { return now; }; speak(b, "prömiyeri aç"); now += 60000; speak(b, "hayır, prömiyer değil Premiere"); c.Equal("", all(b), "a minute later it is about something else"); speak(b, "hava nasıl"); speak(b, "prömiyer değil Premiere"); c.Equal("", all(b), "nor when nobody said it before");
            b = Book(); b.Clock = delegate { return now; }; speak(b, "prömiyeri aç"); speak(b, "yanlış duydun, Premiere'i aç dedim"); c.Equal("Premiere:prömiyer", all(b), "from the whole sentence"); b = Book(); b.Clock = delegate { return now; }; speak(b, "hava nasıl"); speak(b, "yanlış duydun, Chrome'u kapat dedim"); c.Equal("", all(b), "two different sentences teach nothing");
            b = Book("Ayşenur=Ayşegül"); b.Clock = delegate { return now; }; c.Equal("hayır Ayşenur değil Ayşegül", b.Correct("hayır Ayşenur değil Ayşegül"), "a correction is heard as it was said"); speak(b, "Ayşenur'u ara"); speak(b, "hayır Ayşenur değil Ayşegül"); c.Equal("Ayşegül: Ayşenur:", all(b), "and undoes the mistake");

            // What the sentence then does.
            b = Book(); b.Clock = delegate { return now; }; var h = new Helpers(Folder()) { Names = b }; var intents = new Intents(h); Func<string, IntentResult> run = delegate(string s) { IntentResult r = intents.Resolve(s, Apps()); return r.Act == null ? r : r.Act(new ActContext()); };
            b.Said("prömiyeri aç"); now += 3000; IntentResult x0 = run("yanlış duydun, Premiere'i aç dedim"); c.That(x0.Plan != null && x0.Plan.StartsWith("open: Adobe Premiere", StringComparison.Ordinal), "does what was meant: " + x0.Plan); x0 = run("yanlış duydun, bana fotosentezi anlat dedim"); c.Equal("bana fotosentezi anlat", x0.Instead, "Claude gets the sentence that was meant");
            b.Said("Ayşegül'e geliyorum yaz"); now += 3000; x0 = run("hayır, Ayşegül değil Ayşenur"); c.That((x0.Instead ?? x0.Plan ?? "").Contains("Ayşenur'e") || (x0.Instead ?? x0.Plan ?? "").Contains("Ayşenur'a"), "the last command again with the right name: " + x0.Instead + x0.Plan); b.Connected = delegate { return true; }; b.Said("Ayşegül'ü ara"); now += 3000; c.That(!intents.Resolve("hayır, Ayşegül değil Ayşenur", Apps()).IsLocal, "with Claude there it gets both sentences, as before"); now += 20000; c.That(intents.Resolve("hayır, Ayşegül değil Ayşenur", Apps()).IsLocal, "later it is a command of its own"); h.Dispose();
        }

        static void BookFile(Check c)
        {
            string file = Path.Combine(Folder(), "names.json"); var b = new NameBook(file); c.That(b.Add("Premiere", "prömiyer, prömyer") == null, "added"); b.Said("Premiere'i aç"); b.Flush(); var again = new NameBook(file); NameEntry e = again.All()[0]; c.That(e.Word == "Premiere" && e.Heard.Count == 2 && e.Used == 1, "kept on disk"); b.Add("Kağan", "prömyer"); c.That(b.All().First(delegate(NameEntry x) { return x.Word == "Premiere"; }).Heard.Count == 1, "one mistake stands for one word"); c.That(!File.Exists(file + ".tmp"), "no half file is left");
            File.WriteAllText(file, "[{\"Word\":\"Premiere\",\"Heard\":[\"aç\",\"prömiyer\"]},{\"Word\":null},null,{\"Word\":\"<x>\"}]", Encoding.UTF8); again = new NameBook(file); c.That(again.All().Count == 1 && again.All()[0].Heard.Count == 1, "a file changed by hand cannot turn a command into another word"); File.WriteAllText(file, "bozuk", Encoding.UTF8); again = new NameBook(file); c.That(again.All().Count == 0 && again.Problem != null && File.Exists(file + ".bad"), "a damaged file is kept and told");
            bool? known = Spelling.Knows("kapı"), wrong = Spelling.Knows("kapzıçu"); Console.WriteLine("Windows' spelling: kapı {0}, kapzıçu {1}, prömiyer {2}, Ayşegül {3}, süsül {4}", known, wrong, Spelling.Knows("prömiyer"), Spelling.Knows("Ayşegül"), Spelling.Knows("süsül")); c.That(known == null || known == true && wrong == false, "Windows' spelling check knows words from mistakes");
        }

        /// <summary>The way from the microphone: a transcript is put right before anything else sees it.</summary>
        static void Speech_(Check c)
        {
            var a = new Assistant(new NoEyes(), new NoHands(), new Intents(), new PlanMemory(Path.Combine(Folder(), "m.json")), new NoShell(), null); NameBook b = Book("Premiere=prömiyer", "Kağan Yılmaz"); b.Said("Kağan Yılmaz'ı ara"); a.OwnWords = b.Hints; string hint = a.SpeechHint();
            c.That(hint.Contains("Kağan Yılmaz, Premiere") && hint.IndexOf("Kağan", StringComparison.Ordinal) < hint.IndexOf("Pencere", StringComparison.Ordinal) && hint.Length < 620, "learned words stand in the hint, the most used first: " + hint); a.Dispose();
        }
        sealed class NoEyes : IEyes
        {
            public IntPtr Target { get; set; } public CaptureInfo LastCapture { get { return null; } } public List<UiElement> List(bool t) { return new List<UiElement>(); } public UiElement Find(string n, bool e, int ms, Func<bool> c) { return null; } public string Describe() { return ""; } public byte[] Capture(int e) { return null; }
            public List<IntPtr> Windows(string n) { return new List<IntPtr>(); } public List<string> OpenWindowNames() { return new List<string> { "Pencere" }; } public bool IsUsable(IntPtr h) { return h == Main; }
        }
        sealed class NoHands : IHands { public PlanResult Run(string p, PlanContext c) { return new PlanResult { Ok = true }; } public List<AppEntry> Apps { get { return new List<AppEntry>(); } } }
        sealed class NoShell : IShell { public void Status(StatusKind k, string t) { } public void Partial(string w) { } public void Level(double l) { } public void Activity(string s) { } public void Brain(bool c) { } public bool Confirm(string q, Func<bool> c) { return false; } public void Answer(string t, Rect? r) { } }

        /// <summary>Every sentence of the other suites means the same with these parts as without them, and no learned word changes one of them.</summary>
        static void Steals(Check c)
        {
            var all = new HashSet<string>(); foreach (Type t in new[] { typeof(IntentsTests), typeof(ExperienceTests), typeof(HelpersTests), typeof(PacksTests), typeof(RecorderTests), typeof(WatchTests) }) foreach (FieldInfo f in t.GetFields(BindingFlags.NonPublic | BindingFlags.Static)) { var rows = f.FieldType == typeof(string[]) ? (string[])f.GetValue(null) : null; if (rows != null) foreach (string r in rows) { int i = r.LastIndexOf(" => ", StringComparison.Ordinal); if (i > 0) all.Add(r.Substring(0, i)); } }
            c.That(all.Count > 900, "enough sentences: " + all.Count); NameBook b = Book("Premiere=prömiyer,premyer", "Süzül=süsül,suzil", "Kağan=kagen", "Ayşenur=ayşe nur", "Şule=şülle", "Kemal=kemel", "Seda=sedda", "Aça=açça", "Kübra=kübrü", "Ses Tolga=sestolga", "Mavi=mavvi", "Kapadokya=kapadoky", "Klose=kloz", "Openoffice=openofis");
            foreach (string s in all) c.Equal(s, b.Correct(s), "stays: " + s);
            var plain = new Helpers(Folder()); var full = new Helpers(Folder()) { Names = b, Copies = new CopyHistory { Testing = true }, Pictures = new PictureText(null) }; Intents i1 = new Intents(plain), i2 = new Intents(full);
            foreach (string s in all) foreach (InputSource by in new[] { InputSource.Typed, InputSource.Voice }) { IntentContext x = Apps(); x.Source = by; string one = Meaning(i1.Resolve(s, x)), two = Meaning(i2.Resolve(s, x)); if (one != two) c.Equal(one, two, "means the same as before: " + s); else c.That(true, s); }
            plain.Dispose(); full.Dispose();
        }
        static string Meaning(IntentResult r) { return r.Plan ?? (r.Reply != null ? "say" : r.Act != null ? "act" : r.Instead ?? "-"); }

        // ---------------------------------------------------------------- what was copied

        static void Kinds(Check c)
        {
            foreach (string row in new[] { "link|Bak: https://example.com/a?b=1. Güzel|https://example.com/a?b=1", "link|www.ornek.com.tr adresinde|www.ornek.com.tr", "link|ornek.com/sayfa|ornek.com/sayfa", "link|yarın geliyorum.tamam mı|", "link|ali@ornek.com|", "link|rapor.docx|", "mail|Yaz: ali.veli@ornek.com.tr, olur mu|ali.veli@ornek.com.tr", "mail|@kullanici|",
                "phone|Tel: 0532 123 45 67|0532 123 45 67", "phone|+90 (532) 123-45-67 ara|+90 (532) 123-45-67", "phone|444 0 123|444 0 123", "phone|12.03.2026 14:00|", "phone|TR12 0006 4000 0011 2345 6789 01|", "phone|Tutar 1.250,00 TL|", "phone|05321234567|05321234567", "number|Sipariş no 482913 hazır|482913", "number|Fiyat 5|", "address|Atatürk Mah. Gül Sok. No: 5 Kadıköy|Atatürk Mah. Gül Sok. No: 5 Kadıköy", "address|https://a.com|https://a.com", "address|bugün hava güzel 5|", "address|221B Baker Street, London|221B Baker Street, London" })
            { string[] p = row.Split('|'); c.Equal(p[2], TextKinds.First(p[1], p[0]), p[0] + " in: " + p[1]); }
            foreach (string t in new[] { "Yeni sekme - [InPrivate] - Microsoft\u200b Edge", "Örnek — Mozilla Firefox (Gizli Gezinti)", "Mozilla Firefox Private Browsing", "Yeni gizli sekme - Google Chrome (Gizli)", "New tab - Google Chrome (Incognito)", "Speed Dial - Opera (Private)" }) c.That(PrivateWindow.IsTitle("msedge", t), "private: " + t); foreach (string t in new[] { "What is private browsing - Google Chrome", "Gizli Bahçe - YouTube - Google Chrome", "Örnek - Microsoft Edge" }) c.That(!PrivateWindow.IsTitle("chrome", t), "not private: " + t); c.That(!PrivateWindow.IsTitle("notepad", "a [InPrivate]"), "only browsers");
        }

        static CopyHistory Filled(params string[] oldestFirst) { var h = new CopyHistory { Testing = true, Now = delegate { return oldestFirst.Length == 0 ? null : oldestFirst[oldestFirst.Length - 1]; } }; foreach (string s in oldestFirst) h.Add(s); return h; }
        static void Copies(Check c)
        {
            CopyHistory h = Filled("bir", "iki", "üç", "bir"); c.Equal(3, h.Count, "the same text is kept once"); c.Equal("üç", h.Find("previous"), "the one before the clipboard"); c.Equal("iki", h.Find("previous 2"), "and before that"); c.Equal(null, h.Find("previous 3"), "no more"); c.Equal("bir", h.Find("1"), "number 1 is the newest"); h.Now = delegate { return null; }; c.Equal("bir", h.Find("previous"), "a picture was copied after it: the newest text is the one before");
            h.Add(new string('a', CopyHistory.Longest)); h.Add(new string('b', CopyHistory.Longest + 1)); h.Add("  \r\n "); h.Add(null); c.Equal(4, h.Count, "20,000 characters at most, and no empty ones"); for (int i = 0; i < 80; i++) h.Add("metin " + i); c.Equal(CopyHistory.Most, h.Count, "the last 50"); c.Equal("metin 79", h.Find("1"), "newest first");
            h = Filled("https://eski.com", "Selam, https://uzun.com/x sitesine bak", "ali@ornek.com", "0532 123 45 67", "sıradan"); c.Equal("https://eski.com", h.Find("link"), "a text that is only the link comes first"); c.Equal("ali@ornek.com", h.Find("mail"), "mail"); c.Equal("0532 123 45 67", h.Find("phone"), "phone"); c.Equal("0532 123 45 67", h.Find("number"), "number"); c.Equal("ali@ornek.com", h.Find("address"), "the newest address of any kind"); c.Equal(null, Filled("a", "b").Find("link"), "none");
            // The numbers are those of the list on the screen, also when something was copied since.
            h = Filled("bir", "iki", "üç\nsatır"); long now = 5000; h.Clock = delegate { return now; }; IntentResult r = h.Resolve(Word.Read("kopyaladıklarımı göster")).Act(new ActContext()); c.That(r.Reply.Contains("1. üç satır") && r.Reply.Contains("3. bir"), "the list: " + r.Reply); h.Add("dört"); c.Equal("iki", h.Find("2"), "number 2 of the list that was shown"); now += 700000; c.Equal("üç\nsatır", h.Find("2"), "later it counts from now"); h.Clear(); c.That(h.Count == 0 && h.Find("1") == null, "cleared");
            var off = new CopyHistory(); c.That(off.Resolve(Word.Read("kopyaladıklarımı göster")).Act(new ActContext()).Reply.Contains("kapalı"), "when it is off it says so"); off.Add("x"); c.Equal(0, off.Count, "and keeps nothing"); c.That(Filled().Resolve(Word.Read("ondan önceki kopyaladığımı yapıştır")).Act(new ActContext()).Reply.Contains("kopyalamadın"), "nothing there yet");
        }

        static void PasteWords(Check c)
        {
            foreach (string row in new[] { "az önce kopyaladığımı yapıştır => key: ctrl+v", "son kopyaladığımı yapıştırır mısın => key: ctrl+v", "paste what I just copied => key: ctrl+v", "ondan önceki kopyaladığımı yapıştır => paste: previous", "bir önceki kopyaladığımı yapıştır => paste: previous", "ondan öncekini yapıştır => paste: previous", "daha önce kopyaladığımı yapıştır => paste: previous", "iki önceki kopyaladığımı yapıştır => paste: previous 2", "paste what I copied before => paste: previous", "paste the previous one => paste: previous",
                "3'ü yapıştır => paste: 3", "üçüncüyü yapıştır => paste: 3", "üçü yapıştır => paste: 3", "3 numarayı yapıştır => paste: 3", "12'yi yapıştır => paste: 12", "kopyaladıklarımdan ikincisini yapıştır => paste: 2", "paste number 3 => paste: 3", "paste the second one => paste: 2", "kopyaladığım linki yapıştır => paste: link", "az önce kopyaladığım adresi yapıştır => paste: address", "kopyaladığım telefon numarasını yapıştır => paste: phone", "kopyaladığım son mail adresini yapıştırsana => paste: mail", "paste the link I copied => paste: link", "paste the phone number I copied before => paste: phone",
                "yapıştır => ", "bunu yapıştır => ", "resmi yapıştır => ", "kopyaladığım resmi yapıştır => ", "merhaba yapıştır => ", "3'ü sil => ", "sonuncuyu yapıştır => ", "onu yapıştır => ", "linki yapıştır => ", "paste => ", "paste the picture => " })
            { int i = row.LastIndexOf(" => ", StringComparison.Ordinal); string s = row.Substring(0, i); c.Equal(row.Substring(i + 4), CopyHistory.Step(Polite.Strip(Word.Read(s))) ?? "", s); }
            var h = new Helpers(Folder()) { Copies = Filled("bir", "iki") }; var all = new Intents(h); c.That(all.Resolve("kopyalama geçmişini sil", Apps()).Act != null && all.Resolve("neler kopyaladım", Apps()).Act != null && all.Resolve("show me my clipboard history", Apps()).Act != null, "list and clear"); c.Equal("paste: previous", all.Resolve("Süzül, ondan önceki kopyaladığımı yapıştırır mısın lütfen", Apps()).Act(new ActContext()).Plan, "politely"); c.Equal("open: Not Defteri\npaste: previous", all.Resolve("Not Defteri'ni aç ve ondan önceki kopyaladığımı yapıştır", Apps()).Plan, "as a part of a longer command"); h.Dispose();
            foreach (string bad in new[] { "paste:", "paste: clipboard", "paste: 0", "paste: previous x" }) { bool threw = false; try { PlanParser.Parse(bad); } catch (PlanException) { threw = true; } c.That(threw, "no such step: " + bad); }
        }

        /// <summary>One window with a text box.</summary>
        sealed class Desk1 : Desk
        {
            public string All = "", Pasted, Program = "notepad"; public FocusInfo At = new FocusInfo { Kind = "edit", Name = "Belge" }; public bool Private_, Full, Dead;
            public override int Patience(int ms) { return ms / 10; } public override bool UserActive(int ms) { return false; } public override IntPtr Foreground() { return Main; } public override bool Exists(IntPtr h) { return h == Main; } public override bool Shown(IntPtr h) { return true; } public override bool Minimized(IntPtr h) { return false; } public override bool Enabled(IntPtr h) { return true; } public override bool Hung(IntPtr h) { return false; }
            public override string Process(IntPtr h) { return Program; } public override string Title(IntPtr h) { return "Belge"; } public override bool Blocked(IntPtr h) { return Private_; } public override bool IsWeb(IntPtr h) { return false; } public override bool RunsAbove(IntPtr h) { return false; } public override Rect Bounds(IntPtr h) { return new Rect(0, 0, 900, 700); } public override bool IsInFront(IntPtr h) { return true; } public override void Activate(IntPtr h) { }
            public override Point Cursor() { return new Point(5, 5); } public override void Move(Point p) { } public override bool ModifierHeld() { return false; } public override IntPtr FrontWindow(IntPtr h) { return h; } public override string FrontTitle(IntPtr h) { return "Belge"; } public override string DefaultButton(IntPtr h) { return ""; }
            public override FocusInfo Focus(Func<bool> c) { return new FocusInfo { Kind = At.Kind, Name = At.Name, ClassName = At.ClassName, IsPassword = At.IsPassword, OneLine = At.OneLine, Source = AutomationElement.RootElement }; } public override FocusInfo ClassicFocus(IntPtr h) { return null; } public override bool IsCommandBox(IntPtr h, string n, AutomationElement b, Func<bool> c) { return Program == "explorer"; } public override bool IsLocked(FocusInfo f, Func<bool> c) { return false; }
            public override string Read(AutomationElement e, Func<bool> c) { return All; } public override string BeforeCursor(AutomationElement e, int n, Func<bool> c) { return All.Substring(Math.Max(0, All.Length - n)); } public override bool Insert(IntPtr h, string s) { All += s; return true; }
            public override bool PasteText(string text, Func<bool?> arrived, Func<bool> c, out bool taken) { taken = false; if (Full) return false; taken = !Dead; if (taken) { Pasted = text; All += text; } return true; }
        }
        sealed class NoOverlay : IOverlay { public void Glide(Point a, Point b, int ms) { } public void Ripple(Point p) { } public void Box(Rect r, string s, int ms) { } public void Circle(Rect r, string s, int ms) { } public void Arrow(Point p, string s, int ms) { } public void Note(string s, Rect? r, int ms) { } public void HidePointer() { } public void Clear() { } public bool IsOwnWindow(IntPtr h) { return false; } }

        static void PasteStep(Check c)
        {
            Func<Desk1, string, string, List<string>, PlanResult> run = delegate(Desk1 d, string plan, string words, List<string> asked) { var hands = new Hands(new NoEyes { Target = Main }, new NoOverlay(), delegate(string q, Func<bool> x) { asked.Add(q); return false; }, d) { Copies = Filled("gizli eski yazı", "iki\nsatır", "yeni") }; return hands.Run(plan, new PlanContext { Words = words }); };
            var q0 = new List<string>(); var desk = new Desk1(); PlanResult r = run(desk, "paste: previous", "ondan önceki kopyaladığımı yapıştır", q0); c.That(r.Ok && r.Verified && desk.Pasted == "iki\nsatır" && q0.Count == 0, "pasted: " + r.Error); c.That(!string.Join("|", r.Done.ToArray()).Contains("satır") && r.Say == null && r.Read == null, "the text is in nothing that Claude gets");
            desk = new Desk1 { At = new FocusInfo { Kind = "edit", Name = "Ad", OneLine = true } }; run(desk, "paste: previous", "öncekini yapıştır", q0); c.Equal("iki satır", desk.Pasted, "one line in a box of one line");
            desk = new Desk1(); r = run(desk, "paste: previous", "bu formu doldur", q0); c.That(!r.Ok && q0.Count == 1 && desk.Pasted == null && !q0[0].Contains("satır") && !r.Error.Contains("satır"), "a plan that nobody asked to paste asks first: " + r.Error); q0.Clear();
            desk = new Desk1 { At = new FocusInfo { Kind = "edit", IsPassword = true } }; r = run(desk, "paste: previous", "öncekini yapıştır", q0); c.That(!r.Ok && desk.Pasted == null, "never into a password box"); desk = new Desk1 { At = new FocusInfo { Kind = "edit", ClassName = "xterm-helper-textarea" } }; r = run(desk, "paste: previous", "öncekini yapıştır", q0); c.That(!r.Ok && desk.Pasted == null, "nor into a terminal"); desk = new Desk1 { Private_ = true }; r = run(desk, "paste: previous", "öncekini yapıştır", q0); c.That(!r.Ok && desk.Pasted == null, "nor into a private window");
            desk = new Desk1 { Program = "explorer", At = new FocusInfo { Kind = "edit", Name = "Adres" } }; r = run(desk, "paste: previous", "öncekini yapıştır", q0); c.That(!r.Ok && desk.Pasted == null && !r.Error.Contains("satır"), "nor as a command: " + r.Error); desk = new Desk1 { Dead = true }; r = run(desk, "paste: 3", "3'ü yapıştır", q0); c.That(!r.Ok && !r.Error.Contains("gizli"), "a program that takes nothing is an error"); desk = new Desk1 { Full = true }; r = run(desk, "paste: 3", "3'ü yapıştır", q0); c.That(r.Ok && desk.All == "gizli eski yazı", "a clipboard that cannot be put back is left alone"); r = run(new Desk1(), "paste: mail", "kopyaladığım maili yapıştır", q0); c.That(!r.Ok && r.Error.Contains("nothing of that kind"), "none of that kind");
            // Texts under a name go the same way; the step holds only the name.
            var kept = new SavedTexts(Path.Combine(Folder(), "texts.json")); kept.Add("IBAN", "TR33 0006\ngizli"); var q1 = new List<string>(); Func<Desk1, string, bool, PlanResult> saved = delegate(Desk1 d, string words, bool here) { return new Hands(new NoEyes { Target = Main }, new NoOverlay(), delegate(string q, Func<bool> x) { q1.Add(q); return false; }, d) { Saved = kept }.Run("paste: saved:iban", new PlanContext { Words = words, Here = here }); };
            desk = new Desk1(); r = saved(desk, "ibanımı yaz", true); c.That(r.Ok && r.Verified && desk.Pasted == "TR33 0006\ngizli" && q1.Count == 0 && string.Join("|", r.Done.ToArray()).IndexOf("TR33", StringComparison.Ordinal) < 0, "saved text: pasted, and only its name is told: " + r.Error); desk = new Desk1(); r = saved(desk, "mail sonu", true); c.That(r.Ok && q1.Count == 0, "saved text: a routine of the user needs no question");
            desk = new Desk1(); r = saved(desk, "bu formu doldur", false); c.That(!r.Ok && q1.Count == 1 && desk.Pasted == null && q1[0].IndexOf("TR33", StringComparison.Ordinal) < 0 && r.Error.IndexOf("TR33", StringComparison.Ordinal) < 0, "saved text: the brain cannot take it without a yes: " + r.Error); desk = new Desk1 { At = new FocusInfo { Kind = "edit", IsPassword = true } }; c.That(!saved(desk, "ibanımı yaz", true).Ok && desk.Pasted == null, "saved text: never into a password box"); kept.Delete("IBAN"); r = saved(new Desk1(), "ibanımı yaz", true); c.That(!r.Ok && r.Error.Contains("no saved text"), "saved text: deleted meanwhile");
            var memory = new PlanMemory(Path.Combine(Folder(), "m.json")); c.That(!memory.Learn("imzamı yapıştır", "notepad", "open: Not Defteri\npaste: previous"), "never remembered as a way to do something");
        }

        // ---------------------------------------------------------------- the clipboard of a desktop without a user

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowStation(string name, uint flags, uint access, IntPtr security);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr mode, uint flags, uint access, IntPtr security);
        [DllImport("user32.dll")] static extern IntPtr GetProcessWindowStation();
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetProcessWindowStation(IntPtr h);
        [DllImport("user32.dll", SetLastError = true)] static extern bool SetThreadDesktop(IntPtr h);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
        [DllImport("user32.dll")] static extern bool CloseWindowStation(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h, int index, StringBuilder text, int size, out int needed);

        static void OwnClipboard(Check c) { SpeechTests.InTurn(delegate { OnItsClipboard(c); }); }
        static void OnItsClipboard(Check c)
        {
            IntPtr mine = GetProcessWindowStation(), station = CreateWindowStation(null, 0, 0x37F, IntPtr.Zero), desktop = IntPtr.Zero; uint users = ClipboardWork.GetClipboardSequenceNumber(); if (station == IntPtr.Zero) { c.That(true, "no desktop of its own here, listening is not tested"); return; }
            try
            {
                if (!SetProcessWindowStation(station)) { c.That(true, "the same"); return; } var b = new StringBuilder(260); int n; string name = GetUserObjectInformation(GetProcessWindowStation(), 2, b, 520, out n) ? b.ToString() : ""; if (name.Length == 0 || name.Equals("WinSta0", StringComparison.OrdinalIgnoreCase)) { c.That(false, "the tests must never use the user's clipboard: '" + name + "'"); return; }
                desktop = CreateDesktop("suzul-texts", IntPtr.Zero, IntPtr.Zero, 0, 0x1FF, IntPtr.Zero); if (desktop == IntPtr.Zero) { c.That(false, "no desktop: " + Marshal.GetLastWin32Error()); return; } IntPtr d = desktop; ClipboardWork.BeforeWork = delegate { if (!SetThreadDesktop(d)) throw new System.ComponentModel.Win32Exception(); }; Listening(c);
            }
            finally { ClipboardWork.BeforeWork = null; SetProcessWindowStation(mine); if (desktop != IntPtr.Zero) CloseDesktop(desktop); CloseWindowStation(station); }
            c.Equal(users, ClipboardWork.GetClipboardSequenceNumber(), "the user's clipboard was not touched");
        }
        static byte[] W(string s) { return Encoding.Unicode.GetBytes(s + "\0"); }
        static void Fill(string text, string mark = null, int value = 0) { var d = new Dictionary<string, byte[]> { { "text", W(text) } }; if (mark != null) d[mark] = BitConverter.GetBytes(value); ClipboardWork.Fill(d); }
        static bool Until(Func<bool> ok) { var sw = Stopwatch.StartNew(); while (!ok()) { if (sw.ElapsedMilliseconds > 8000) return false; Thread.Sleep(5); } return true; }

        static void Listening(Check c)
        {
            IntPtr front = Main; string program = "notepad"; IntPtr secretWindow = new IntPtr(0x999); var h = new CopyHistory { Front = delegate { return front; }, Private = delegate(IntPtr w) { return w == secretWindow; }, Program = delegate { return program; } };
            Settings.Current.KeepCopies = false; h.Apply(); Fill("kapalıyken"); Thread.Sleep(120); c.That(!h.On && h.Count == 0 && h.Seen == 0, "switched off nothing listens"); Settings.Current.KeepCopies = true; h.Apply(); c.That(h.On, "listening");
            Action<Action> copy = delegate(Action a) { int before = h.Seen, waited = 0; a(); if (!Until(delegate { return h.Seen > before; })) c.That(false, "Windows told nothing"); int seen; do { seen = h.Seen; Thread.Sleep(90); } while (h.Seen != seen || h.SeenNumber != ClipboardWork.GetClipboardSequenceNumber() && waited++ < 60); };          // one copy may be told twice, and on a busy PC the second word about the last one comes before the first about this one
            copy(delegate { Fill("bir"); }); c.Equal("bir", h.Find("1"), "a copy is noticed"); copy(delegate { Fill("iki\r\nsatır"); }); c.Equal("iki\nsatır", h.Find("1"), "the next one"); c.Equal("bir", h.Find("previous"), "and the one before"); copy(delegate { Fill("bir"); }); c.That(h.Count == 2 && h.Find("1") == "bir", "the same again moves up");
            copy(delegate { Fill("parola1", "ExcludeClipboardContentFromMonitorProcessing"); }); copy(delegate { Fill("parola2", "CanIncludeInClipboardHistory", 0); }); copy(delegate { Fill("parola3", "Clipboard Viewer Ignore"); }); c.Equal(2, h.Count, "what is marked as secret is left out"); copy(delegate { Fill("açık", "CanIncludeInClipboardHistory", 1); }); c.Equal("açık", h.Find("1"), "but not what may be kept");
            front = secretWindow; copy(delegate { Fill("terminalden"); }); front = Main; c.Equal("açık", h.Find("1"), "nothing from private windows"); program = "code"; copy(delegate { Fill("terminal içinden"); }); c.Equal("açık", h.Find("1"), "nor from the terminal inside an editor"); copy(delegate { Fill("kod", "vscode-editor-data", 1); }); c.Equal("kod", h.Find("1"), "its text is fine"); program = "notepad";
            // Süzül's own use of the clipboard: reading a selection and pasting.
            int count = h.Count; SelectedText t = null; copy(delegate { t = ClipboardWork.Copy(delegate { new Thread(delegate() { Fill("seçili yazı"); }).Start(); }, 2000); }); Thread.Sleep(150); c.That(t.State == Picked.Text && t.Text == "seçili yazı", "a selection was read: " + t.Problem); c.That(h.Count == count && h.Find("1") == "kod", "and is not taken for a copy of the user: " + h.Find("1"));
            int asked; copy(delegate { using (var p = new ClipboardWork.Paste("eski kopya")) { Thread.Sleep(200); asked = p.Taken ? 1 : 0; c.Equal(0, asked, "the listener does not fetch what is offered for one paste"); } }); Thread.Sleep(120); c.That(h.Count == count && h.Find("1") == "kod", "nor kept"); c.Equal("kod", h.Now(), "the clipboard is as it was");
            copy(delegate { c.That(ClipboardWork.Set("resimdeki yazı"), "a text can be put there for good"); }); c.Equal("resimdeki yazı", h.Now(), "it is there"); c.Equal("resimdeki yazı", h.Find("1"), "and can be pasted again later");
            // What it costs: nothing while nobody copies, and little when somebody does.
            Process me = Process.GetCurrentProcess(); TimeSpan start = me.TotalProcessorTime; Thread.Sleep(1500); me.Refresh(); double idle = (me.TotalProcessorTime - start).TotalMilliseconds; start = me.TotalProcessorTime; for (int i = 0; i < 40; i++) { int before = h.Seen; Fill("ölçü " + i); Until(delegate { return h.Seen > before; }); } me.Refresh(); double busy = (me.TotalProcessorTime - start).TotalMilliseconds / 40; Console.WriteLine("copy history: {0:0.0} ms CPU in 1.5 s without a copy, {1:0.0} ms per copy (with the test's own part)", idle, busy);
            Settings.Current.KeepCopies = false; h.Apply(); c.That(!h.On && h.Count == 0, "switching it off forgets everything at once"); Fill("sonra"); Thread.Sleep(120); c.Equal(0, h.Count, "and stops listening"); Settings.Current.KeepCopies = true; h.Apply(); c.That(h.On, "on again"); h.Dispose(); c.That(!h.On && h.Count == 0, "gone with Süzül"); h.Apply(); c.That(!h.On, "for good");
        }

        // ---------------------------------------------------------------- text in pictures

        static OcrLine L(double x, double y, string text, double h = 20)
        {
            var l = new OcrLine { Text = text, Bounds = Rect.Empty }; foreach (string w in text.Split(' ')) { if (w == "|") { x += 60; continue; } var r = new Rect(x, y, w.Length * h * 0.5, h); l.Words.Add(new OcrWord { Text = w, Norm = TextTools.Norm(w), Bounds = r }); l.Bounds.Union(r); x += r.Width + h * 0.35; } return l;
        }
        static void Order(Check c)
        {
            c.Equal("bir\niki\nüç", ReadingOrder.Text(new[] { L(10, 70, "üç"), L(10, 10, "bir"), L(10, 40, "iki") }), "from top to bottom"); c.Equal("başlık\n\nbir\niki", ReadingOrder.Text(new[] { L(10, 10, "başlık"), L(10, 90, "bir"), L(10, 120, "iki") }), "a gap is a new paragraph"); c.Equal("bir iki", ReadingOrder.Text(new[] { L(60, 11, "iki"), L(10, 10, "bir") }), "pieces of one line");
            c.Equal("Bütün dünyada görülen kuşlar\n\nburada ilk sütun başlıyor\nve ikinci satır geliyor\nson satır da burada\n\nburada öbür sütun var artık\nonun da ikinci satırı\nburası da sonu olsun", ReadingOrder.Text(new[] { L(10, 0, "Bütün dünyada görülen kuşlar", 20), L(10, 50, "burada ilk sütun başlıyor"), L(400, 50, "burada öbür sütun var artık"), L(10, 80, "ve ikinci satır geliyor"), L(400, 80, "onun da ikinci satırı"), L(10, 110, "son satır da burada"), L(400, 110, "burası da sonu olsun") }), "a heading over two columns");
            c.Equal("burada ilk sütun başlıyor\nve ikinci satır geliyor\n\nburada öbür sütun var artık\nonun da ikinci satırı", ReadingOrder.Text(new[] { L(10, 50, "burada ilk sütun başlıyor | burada öbür sütun var artık"), L(10, 80, "ve ikinci satır geliyor | | onun da ikinci satırı") }), "also when the recogniser reads across them");
            c.Equal("Çay\t15 TL\nKahve\t40 TL\nSu\t5 TL", ReadingOrder.Text(new[] { L(10, 10, "Çay"), L(300, 10, "15 TL"), L(10, 40, "Kahve"), L(300, 40, "40 TL"), L(10, 70, "Su"), L(300, 70, "5 TL") }), "a table stays row by row");
            c.Equal("bilgisayar\nbugün", ReadingOrder.Joined("bilgi-\nsayar bugün"), "a word split at the end of a line"); c.Equal("e-\nposta", ReadingOrder.Joined("e-\nposta"), "not this one"); c.Equal("Ankara-\nİstanbul", ReadingOrder.Joined("Ankara-\nİstanbul"), "nor names"); c.Equal("bilgisayar.\nYeni", ReadingOrder.Joined("bilgi-\nsayar.\nYeni"), "with a full stop"); c.Equal("", ReadingOrder.Text(new OcrLine[0]), "nothing"); c.Equal("Tamam", ReadingOrder.Text(new[] { L(10, 10, "."), L(10, 50, "Tamam") }), "a dot of the drawing is no text");
        }

        static readonly Func<string, IntentResult> ask = delegate(string s) { return new PictureText(null).Resolve(Polite.Strip(Word.Read(s))); };
        static void PictureWords(Check c)
        {
            foreach (string s in new[] { "Şu resimdeki yazıyı kopyala", "videodaki yazıyı kopyala", "ekrandaki yazıyı kopyala", "bu fotoğraftaki numarayı kopyala", "seçtiğim yerdeki yazıyı al", "resimdeki yazıyı kopyalar mısın", "resimdeki metni metne çevir", "fotoğraftaki telefon numarasını al", "görseldeki linki kopyala", "ekran görüntüsündeki yazıyı kopyala", "videoda yazanları kopyala", "resmin içindeki yazıyı çıkar", "bu resimdeki yazıyı oku", "yazıyı seçeyim", "yazıyı ben seçeyim", "ekrandaki yazıyı seçerek kopyala", "copy the text in this picture", "copy the text from this image please", "get the text from the video", "copy the phone number in the photo", "read the text on the screen", "copy the text in the area I select", "let me select the text" }) c.That(ask(s) != null && ask(s).Act != null, "text in a picture: " + s);
            foreach (string s in new[] { "resmi kopyala", "videoyu kopyala", "yazıyı kopyala", "seçtiğim yazıyı kopyala", "bu resmi aç", "resimdeki kediyi sil", "copy this picture", "copy the text", "ekranı kopyala", "bu resimde ne var", "resimdeki yazıyı çevir", "ekrandaki düğmeye bas", "videoyu oku", "seçeyim" }) c.That(ask(s) == null, "something else: " + s);
        }

        static Bitmap Page(int w, int h, Color back, Action<Graphics> draw) { var b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb); using (Graphics g = Graphics.FromImage(b)) { g.Clear(back); g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; draw(g); } return b; }
        static void PictureWork(Check c)
        {
            if (!PixelReader.Available) { c.That(true, "no text recognition on this PC"); return; }
            var p = new PictureText(null) { Target = delegate { return Main; }, Hidden = delegate { return null; }, Places = delegate { return new List<Rect> { new Rect(100, 100, 400, 300) }; }, Pointer = delegate { return new Point(5, 5); } }; string clip = null, said = null; int shots = 0; bool drawn = false; long now = 1000; p.Clock = delegate { return now; }; p.Copy = delegate(string s) { clip = s; return true; }; p.Reads = delegate(Bitmap b, Func<bool> x) { said = b.Width + "x" + b.Height; return "Tel: 0532 123 45 67\nMerhaba dünya"; };
            p.Bounds = delegate { return new Rect(0, 0, 800, 600); }; p.Whole = delegate { shots++; return new PictureText.Shot { Picture = Page(800, 600, Color.White, delegate { }), Area = new Rect(0, 0, 800, 600) }; }; p.Screen = delegate(Rect r) { shots++; return new PictureText.Shot { Picture = Page((int)r.Width, (int)r.Height, Color.White, delegate { }), Area = r }; }; p.Pick = delegate { drawn = true; return new Rect(10, 10, 60, 40); };
            Func<string, string> run = delegate(string s) { clip = said = null; drawn = false; return p.Resolve(Polite.Strip(Word.Read(s))).Act(new ActContext()).Reply; };
            string t = run("şu resimdeki yazıyı kopyala"); c.That(clip == "Tel: 0532 123 45 67\nMerhaba dünya" && t.StartsWith("Kopyalandı", StringComparison.Ordinal) && t.EndsWith("Merhaba dünya", StringComparison.Ordinal) && said == "400x300" && !drawn, "the picture: " + said + " " + t); run("bu fotoğraftaki numarayı kopyala"); c.Equal("0532 123 45 67", clip, "only the number"); t = run("bu resimdeki yazıyı oku"); c.That(clip == null && t.StartsWith("Burada yazan", StringComparison.Ordinal), "reading leaves the clipboard alone"); run("ekrandaki yazıyı kopyala"); c.Equal("800x600", said, "the whole window");
            t = run("resimdeki linki kopyala"); c.That(t.StartsWith("Aradığını seçemedim", StringComparison.Ordinal) && clip != null, "says honestly that there is none: " + t); run("seçtiğim yerdeki yazıyı al"); c.That(drawn && said == "60x40", "the drawn place"); run("yok ben seçeyim"); c.That(drawn, "then another place"); now += 61000; c.That(p.Resolve(Word.Read("ben seçeyim")) == null, "a minute later these words mean nothing here");
            { int asked = 0; p.AgainMs = 1; drawn = false; p.Places = delegate { return ++asked < 2 ? new List<Rect>() : new List<Rect> { new Rect(0, 100, 400, 300) }; }; run("resimdeki yazıyı kopyala"); c.That(!drawn && asked == 2, "a browser that names its picture late is asked again: " + asked); }
            p.Places = delegate { return new List<Rect> { new Rect(0, 100, 300, 200), new Rect(400, 0, 300, 210) }; }; run("resimdeki yazıyı kopyala"); c.That(drawn, "two pictures of one size: the user draws"); p.Pick = delegate { return null; }; t = run("resimdeki yazıyı kopyala"); c.That(clip == null && t.Contains("vazgeçtim"), "given up"); p.Pointer = delegate { return new Point(500, 50); }; run("resimdeki yazıyı kopyala"); c.Equal("300x210", said, "the one under the pointer");
            p.Copy = delegate { return false; }; t = run("ekrandaki yazıyı kopyala"); c.That(t.StartsWith("Panoyu", StringComparison.Ordinal) && !t.StartsWith("Kopyalandı", StringComparison.Ordinal), "no false success: " + t); p.Reads = delegate { return ""; }; t = run("ekrandaki yazıyı kopyala"); c.That(t.Contains("bulamadım") && clip == null, "nothing found"); int before = shots; p.Hidden = delegate { return "private"; }; t = run("ekrandaki yazıyı kopyala"); c.That(t.Contains("özel") && shots == before, "a private window is not even looked at");
            // "Bunu çevir" right after it.
            p.Hidden = delegate { return null; }; p.Copy = delegate { return true; }; p.Reads = delegate { return "Guten Tag"; }; run("ekrandaki yazıyı kopyala"); SelectedText u = p.OrLast(new SelectedText(Picked.None), Main); c.That(u.State == Picked.Text && u.Text == "Guten Tag" && u.Fixed, "the text goes with the next command"); c.Equal("seçili", p.OrLast(SelectedText.Of("seçili"), Main).Text, "a real selection counts more"); c.That(p.OrLast(new SelectedText(Picked.None), new IntPtr(5)).State == Picked.None && p.OrLast(new SelectedText(Picked.Private), Main).State == Picked.Private, "not in another window, not in a password box"); now += 200000; c.That(p.OrLast(new SelectedText(Picked.None), Main).State == Picked.None, "nor much later");

            c.Equal(null, PictureText.Choose(new List<Rect>(), null), "no picture"); c.Equal(new Rect(0, 0, 500, 400), PictureText.Choose(new List<Rect> { new Rect(600, 0, 100, 80), new Rect(0, 0, 500, 400) }, null), "the large one"); c.Equal(new Rect(50, 50, 200, 200), PictureText.Choose(new List<Rect> { new Rect(0, 0, 500, 400), new Rect(50, 50, 200, 200) }, new Point(100, 100)), "the inner one"); c.Equal(new Rect(0, 0, 900, 700), PictureText.Choose(new List<Rect> { new Rect(0, 0, 900, 700), new Rect(90, 90, 100, 60) }, new Point(100, 100)), "but not a small sign on it");
        }

        // ---- how well it reads

        const string Turkish = "Bugün hava çok güzel, dışarı çıkıp yürüyelim.\nŞişli'deki ığdır çayı içilir mi, bilmiyorum.\nÖğleden sonra saat 15.30'da görüşürüz!\nToplam tutar: 1.249,90 TL (KDV dahil)", English = "The quick brown fox jumps over the lazy dog.\nPlease send me the invoice before Friday.\nI think it will be ready in 15 minutes.\nWindow size: 1920 x 1080, 60 Hz";
        static double Right(string want, string got) { string a = System.Text.RegularExpressions.Regex.Replace(want, @"\s+", " "), b = System.Text.RegularExpressions.Regex.Replace(got, @"\s+", " "); int n = a.Length, m = b.Length; var row = new int[m + 1]; for (int j = 0; j <= m; j++) row[j] = j; for (int i = 1; i <= n; i++) { int d = row[0]; row[0] = i; for (int j = 1; j <= m; j++) { int t = row[j]; row[j] = Math.Min(Math.Min(row[j] + 1, row[j - 1] + 1), d + (a[i - 1] == b[j - 1] ? 0 : 1)); d = t; } } return 1 - (double)row[m] / Math.Max(n, m); }
        static Bitmap Written(string text, float px, Color ink, Color back, string font, bool noisy)
        {
            string[] l = text.Split('\n'); int w = (int)(px * 28) + 60, h = (int)(l.Length * px * 1.6) + 50; Bitmap b = Page(w, h, back, delegate(Graphics g) { });
            if (noisy) { var r = new Random(7); for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int v = (int)(70 + 40 * Math.Sin(x / 37.0) + 30 * Math.Cos(y / 23.0) + r.Next(24)); b.SetPixel(x, y, Color.FromArgb(v, Math.Min(255, v + 15), Math.Min(255, v + 30))); } }
            using (Graphics g = Graphics.FromImage(b)) using (var f = new Font(font, px, GraphicsUnit.Pixel)) using (var k = new SolidBrush(ink)) { g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; for (int i = 0; i < l.Length; i++) { if (noisy) for (int dx = -2; dx <= 2; dx++) for (int dy = -2; dy <= 2; dy++) g.DrawString(l[i], f, Brushes.Black, 24 + dx, 20 + i * px * 1.6f + dy); g.DrawString(l[i], f, k, 24, 20 + i * px * 1.6f); } } return b;
        }
        static void Reading(Check c)
        {
            if (!PixelReader.Available) { c.That(true, "no text recognition on this PC"); return; } double worst = 1;
            foreach (float px in new[] { 10f, 12f, 15f, 20f, 32f, 110f }) foreach (string text in new[] { Turkish, English }) foreach (int look in new[] { 0, 1, 2 })
            {
                if (look == 1 && text == English || text == Turkish && !PixelReader.Reads.StartsWith("tr", StringComparison.Ordinal)) continue;      // a Windows without Turkish cannot read its letters
                using (Bitmap b = Written(text, px, look == 0 ? Color.FromArgb(30, 30, 30) : Color.White, look == 0 ? Color.White : Color.FromArgb(24, 26, 30), look == 2 ? "Arial" : "Segoe UI", look == 2))
                {
                    if (Environment.GetEnvironmentVariable("SUZUL_OCR_TABLE") == "1") { var line = new StringBuilder(); foreach (double z in new[] { 1.0, 1.5, 2, 3, 4 }) if (Math.Max(b.Width, b.Height) * z < 9500) line.AppendFormat(" x{0}:{1:0.00}", z, Right(text, ReadingOrder.Text(PixelReader.Read(b, 0, 0, null, z)))); Console.WriteLine("{0,4}px {1} {2}: {3}", px, text == Turkish ? "tr" : "en", look, line); }
                    var sw = Stopwatch.StartNew(); string got = PictureText.Read(b, null); double r = Right(text, got); if (px >= 12) worst = Math.Min(worst, r); if (r < 0.93) Console.WriteLine("{0}px {1} {2}: {3:0.00} {4}", px, text == Turkish ? "tr" : "en", look, r, got.Replace("\n", " / ")); c.That(r >= (px < 12 ? 0.8 : look == 2 ? 0.85 : 0.93), px + " px, " + (text == Turkish ? "Turkish" : "English") + ", look " + look + ": " + r.ToString("0.00") + " in " + sw.ElapsedMilliseconds + " ms");
                }
            }
            Console.WriteLine("text in pictures: at least {0:0.0} % of the characters from 12 pixels on", worst * 100); using (Bitmap b = Page(1920, 1080, Color.White, delegate(Graphics g) { using (var f = new Font("Segoe UI", 16, GraphicsUnit.Pixel)) for (int i = 0; i < 40; i++) g.DrawString(Turkish.Split('\n')[i % 4] + "  " + English.Split('\n')[i % 4], f, Brushes.Black, 40, 20 + i * 26); })) { var sw = Stopwatch.StartNew(); string t = PictureText.Read(b, null); Console.WriteLine("a full screen of text: {0} ms, {1} characters", sw.ElapsedMilliseconds, t.Length); c.That(t.Split('\n').Length >= 40 && sw.ElapsedMilliseconds < 6000, "a full screen: " + sw.ElapsedMilliseconds + " ms"); }
            using (Bitmap b = Page(400, 300, Color.SteelBlue, delegate { })) c.Equal("", PictureText.Read(b, null), "a picture without text");
        }

        // ---------------------------------------------------------------- windows nobody sees

        static void Picker(Check c)
        {
            var d = new RegionDrag { Screen = new System.Windows.Size(1000, 600) }; d.Begin(new Point(300, 200)); d.Move(new Point(100, 100)); c.Equal(new Rect(100, 100, 200, 100), d.Area, "drawn backwards"); c.That(d.End(new Point(-50, 9000)) && d.Area == new Rect(0, 200, 300, 400), "never outside the screen: " + d.Area); d.Begin(new Point(5, 5)); c.That(!d.End(new Point(8, 9)) && !d.Down, "a click is no choice");
            Rect? got = null; var screen = new UiMonitor { Bounds = new Rect(-20000, -20000, 1920, 1080), Scale = 1.5 }; var veil = new RegionPicker.Veil(screen, delegate(Rect? r) { got = r; }); veil.Press(new Point(100, 100)); veil.Release(new Point(300, 200)); c.Equal(new Rect(-19850, -19850, 300, 150), got, "in pixels of the screen");
            foreach (string language in new[] { "tr", "en" }) { Settings.Current.Language = language; var v = new System.Windows.Media.DrawingVisual(); using (System.Windows.Media.DrawingContext dc = v.RenderOpen()) RegionPicker.Veil.Draw(dc, new System.Windows.Size(800, 450), System.Windows.Rect.Empty); c.That(v.ContentBounds.Width >= 800, "the veil is drawn"); } Settings.Current.Language = "tr";
            UiNative.PretendMonitors = delegate { return new List<UiMonitor> { new UiMonitor { Device = "X", Bounds = new Rect(-20000, -20000, 1920, 1080), Work = new Rect(-20000, -20000, 1920, 1032), Scale = 1, Primary = true } }; };
            try
            {
                IntPtr front = Native.GetForegroundWindow(); var p = new RegionPicker(System.Windows.Threading.Dispatcher.CurrentDispatcher); Rect? r = new Rect(1, 1, 1, 1); bool over = false; var sw = Stopwatch.StartNew(); var t = new Thread(delegate() { r = p.Pick(delegate { return sw.ElapsedMilliseconds > 300; }); over = true; }); t.Start(); while (!over && sw.ElapsedMilliseconds < 10000) { System.Windows.Forms.Application.DoEvents(); var frame = new System.Windows.Threading.DispatcherFrame(); System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, (Action)delegate { frame.Continue = false; }); System.Windows.Threading.Dispatcher.PushFrame(frame); Thread.Sleep(5); }
                c.That(over && r == null, "Esc ends it"); c.That(sw.ElapsedMilliseconds < 5000, "at once: " + sw.ElapsedMilliseconds + " ms");
            }
            finally { UiNative.PretendMonitors = null; }
        }

        /// <summary>For a look by eye, only when a folder is named.</summary>
        static void Save(string name, System.Windows.Media.Visual v, int w, int h)
        {
            string folder = Environment.GetEnvironmentVariable("SUZUL_TEST_PICTURES"); if (string.IsNullOrEmpty(folder)) return; Directory.CreateDirectory(folder); var b = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32); b.Render(v); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(b)); using (FileStream f = File.Create(Path.Combine(folder, "text-" + name + ".png"))) e.Save(f);
        }

        static void Pages(Check c)
        {
            Theme.Force(ThemeKind.Dark, false); NameBook b = Book("Premiere=prömiyer", "Kağan"); foreach (string language in new[] { "tr", "en" })
            {
                Settings.Current.Language = language; var w = new SettingsWindow(new SettingsOptions { Names = b }); w.Go("voice"); w.Root.Measure(new System.Windows.Size(924, 640)); w.Root.Arrange(new Rect(0, 0, 924, 640)); w.Root.UpdateLayout(); string say = language == "tr" ? "Sil: Kağan" : "Delete: Kağan"; c.That(w.Controls().OfType<Button>().Any(delegate(Button x) { return AutomationProperties.GetName(x) == say; }), "a learned word can be deleted there: " + language);
                w.Go("privacy"); string keep = language == "tr" ? "Kopyaladıklarımı hatırla" : "Remember what I copy"; CheckBox s = w.Controls().OfType<CheckBox>().FirstOrDefault(delegate(CheckBox x) { return AutomationProperties.GetName(x) == keep; }); c.That(s != null && s.IsChecked == true, "the switch for copies: " + language);
            }
            foreach (string at in new[] { "voice", "privacy" }) { Settings.Current.Language = "tr"; var w = new SettingsWindow(new SettingsOptions { Names = b }); w.Go(at); w.Root.Measure(new System.Windows.Size(924, 1500)); w.Root.Arrange(new Rect(0, 0, 924, 1500)); w.Root.UpdateLayout(); Save(at, w.Root, 924, 1500); }
            foreach (int n in new[] { 0, 1 }) { var v = new System.Windows.Media.DrawingVisual(); using (System.Windows.Media.DrawingContext dc = v.RenderOpen()) { dc.DrawRectangle(System.Windows.Media.Brushes.WhiteSmoke, null, new Rect(0, 0, 960, 540)); dc.DrawRectangle(System.Windows.Media.Brushes.SteelBlue, null, new Rect(200, 150, 400, 250)); RegionPicker.Veil.Draw(dc, new System.Windows.Size(960, 540), n == 0 ? Rect.Empty : new Rect(240, 200, 300, 120)); } Save("veil" + n, v, 960, 540); }
            Settings.Current.Language = "tr"; var page = new SettingsWindow(new SettingsOptions { Names = b }); page.Go("voice"); List<TextBox> boxes = page.Controls().OfType<TextBox>().ToList(); Func<string, Button> button = delegate(string n) { return page.Controls().OfType<Button>().First(delegate(Button x) { return (string)x.Content == n || AutomationProperties.GetName(x) == n; }); }; boxes[0].Text = "Çiğdem"; boxes[1].Text = "çidem, aç"; button("Ekle").RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent)); c.Equal(2, b.All().Count, "a command is refused here as well");
            boxes[1].Text = "çidem"; button("Ekle").RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent)); c.Equal("Çiğdem'i ara", b.Correct("çidemi ara"), "added by hand"); button("Sil: Çiğdem").RaiseEvent(new System.Windows.RoutedEventArgs(ButtonBase.ClickEvent)); c.Equal(2, b.All().Count, "and deleted"); Theme.Force(null, null);
        }
    }
}
