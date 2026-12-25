// All abilities in one room: what a sentence means when every part listens at the same time. A sentence of one ability must never go to another.
// "watch: ...", "remind: ...", "later: ..." and other plans are what would be done; "say" is an answer, "routine", "learn", "word", "copies", "picture",
// "file", "timers" name the part that takes it, "-" is Claude.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
#if !MAC
using System.Windows.Controls;
#endif
using Rect = System.Windows.Rect;

namespace Suzul
{
    public static class SentencesTests
    {
        static readonly string[] apps = "Google Chrome|Not Defteri|Hesap Makinesi|Ayarlar|Dosya Gezgini|Spotify|Word|Excel|WhatsApp|Discord|Steam|Paint|VLC media player|Visual Studio Code|Outlook|Adobe Premiere Pro 2027|Adobe After Effects 2027|Adobe Photoshop 2027|Adobe Media Encoder 2027|Görev Yöneticisi".Split('|');
        static readonly DateTime now = new DateTime(2026, 3, 4, 14, 5, 0);                    // a Wednesday
        static readonly Dictionary<string, string> places = new Dictionary<string, string> { { "Pr", "adobe premiere pro|Adobe Premiere Pro 2027 - kurgu.prproj *" }, { "Ae", "afterfx|Adobe After Effects 2027 - proje.aep" }, { "Ps", "photoshop|resim.psd @ 66,7% (RGB/8)" }, { "Yt", "chrome|Kedi videosu - YouTube - Google Chrome" }, { "Wd", "winword|Belge1 - Word" }, { "Me", "adobe media encoder|Adobe Media Encoder 2027" }, { "Ex", "explorer|İndirilenler" } };

        /// <summary>One download is on its way; nothing of this PC is looked at.</summary>
        sealed class Quiet : Sights
        {
            public override List<string> Unfinished() { return new List<string> { @"C:\indirilenler\film.mp4.crdownload" }; } public override Dictionary<string, long> FilesIn(string folder) { return new Dictionary<string, long>(); } public override long SizeOf(string path) { return 1000000; } public override List<string> FreshMedia() { return new List<string>(); } protected override string LogFile() { return null; }
            public override List<Proc> Programs() { return new List<Proc>(); } public override List<IntPtr> Copying() { return new List<IntPtr>(); } public override IntPtr Named(string program) { return IntPtr.Zero; }
        }
        /// <summary>A job that was shown: two steps.</summary>
        sealed class Shown : IRecording
        {
            public Action<int, string> Changed { get; set; } public Action Ended { get; set; } public void Start() { } public void Own(string plan) { } public bool DropLast() { return true; } public void Dispose() { }
            public Recorded End() { return new Recorded { Steps = new List<LessonStep> { new LessonStep { Do = "open: Chrome" }, new LessonStep { Do = "click: Raporlar", At = new LessonPlace { Program = "chrome", Kind = "button" } } }, Missed = new List<string>(), Why = "asked" }; }
        }

        /// <summary>Everything Süzül has, connected as in Program.cs, with pretended eyes.</summary>
        internal sealed class Room : IDisposable
        {
            public readonly Helpers H; public readonly Intents I;
            public Room()
            {
                string home = Path.Combine(Settings.Home, "sentences-" + Guid.NewGuid().ToString("N").Substring(0, 8)); H = new Helpers(home); I = new Intents(H);
                H.Watch.ByHand = true; H.Watch.Look = new Quiet(); H.Learner = new Learner(H.Routines) { Begin = delegate { return new Shown(); } }; H.Names = new NameBook(Path.Combine(home, "names.json")) { Follow = H.Follow }; H.Names.IsCommand = delegate(string s) { return NameBook.Means(s, I, Context("", InputSource.Typed)); }; H.Copies = new CopyHistory { Testing = true }; H.Pictures = new PictureText(null);
            }
            public static IntentContext Context(string place, InputSource source)
            {
                var c = new IntentContext { Source = source, Now = now }; string w; if (places.TryGetValue(place, out w)) { c.Program = w.Split('|')[0]; c.Title = w.Substring(c.Program.Length + 1); } foreach (string x in apps) c.Apps.Add(new AppEntry { Name = x, Id = x });
                c.WindowNames = delegate { return new List<string> { "Chrome", "Not Defteri", "Spotify", "WhatsApp", "Adobe Premiere Pro 2027" }; };
                c.Elements = delegate { return "Kaydet:button|Gönder:button|Ara:edit|Oynat:button".Split('|').Select(delegate(string n, int i) { string[] p = n.Split(':'); return new UiElement { Name = p[0], Norm = TextTools.Norm(p[0]), Kind = p[1], Bounds = new Rect(10, 10 + i * 40, 60, 20) }; }).ToList(); }; return c;
            }
            public string Of(string words, string place, InputSource source)
            {
                IntentContext c = Context(place, source); IntentResult r = I.Resolve(words, c); if (r.Plan != null) return r.Plan.Replace("\n", " ; "); if (r.Reply != null) return "say"; if (r.Instead != null) return "instead"; if (r.Act == null) return "-";
                List<Word> l = Polite.Strip(Word.Read(words));
                if (H.Learner.Resolve(l, words, I, c) != null) return "learn"; if (H.Names.Resolve(l, words, I, c) != null) return "word"; if (H.Copies.Resolve(l) != null) return CopyHistory.Step(l) ?? "copies"; if (H.Pictures.Resolve(l) != null) return "picture"; if (H.Routines.Teaching(l, words, I, c) != null) return "routine";
                if (H.Watch.Resolve(l, words, c) != null) { WatchWish w = H.Watch.Parse(l, words, c); return w == null ? "watch" : "watch: " + (w.Renderer != null ? w.Renderer.Name : w.Kind == "percent" ? w.Percent + "%" : w.Kind + (w.Program != null ? " " + w.Program : w.Text != null ? " " + w.Text : "")) + (w.Then == null ? "" : " | " + w.Then.Words); }
                if (H.Timers.Resolve(l, words, c) != null) return H.Timers.Step(l, words, c) ?? H.Timers.LaterStep(l, words, c) ?? "timers"; return H.Files.Resolve(l, words, c) != null || H.Files.Choice(l) != null ? "file" : H.Routines.Managing(l, words, I, c) != null ? "routine" : "act";
            }
            /// <summary>Says it and carries it out; the user agrees to every question.</summary>
            public string Say(string words, List<string> asked = null)
            {
                IntentContext c = Context("", InputSource.Typed); c.Now = DateTime.Now; IntentResult r = I.Resolve(words, c); if (r.Act != null) r = r.Act(new ActContext { Ask = delegate(string q) { if (asked != null) asked.Add(q); return true; } }) ?? new IntentResult(); return r.Plan != null ? r.Plan.Replace("\n", " ; ") : r.Reply ?? "-";
            }
            public void Dispose() { H.Dispose(); }
        }
        public static void Run(Check c)
        {
            string language = Settings.Current.Language; bool program = Settings.Current.ProgramCommands; Settings.Current.Language = "tr"; Settings.Current.ProgramCommands = true;
            try { Meaning(c); Together(c); Told(c); } finally { Settings.Current.Language = language; Settings.Current.ProgramCommands = program; }
        }

        /// <summary>"sentence => what it does", and behind a second "=>" what it does when it was heard and not typed: then small slips are repaired.</summary>
        static void Meaning(Check c)
        {
            c.That(sentences.Length >= 1000, "enough sentences: " + sentences.Length);
            using (var r = new Room()) foreach (string row in sentences)
            {
                string[] p = row.Split(new[] { " => " }, StringSplitOptions.None); int at = p[0].IndexOf('@'); string place = at == 2 ? p[0].Substring(0, 2) : "", words = at == 2 ? p[0].Substring(3) : p[0];
                c.Equal(p[1], r.Of(words, place, InputSource.Typed), "\"" + p[0] + "\""); c.Equal(p.Length > 2 ? p[2] : p[1], r.Of(words, place, InputSource.Voice), "heard: \"" + p[0] + "\"");
                c.That(p.Length < 3 || p[1] == "-", "a sentence means the same typed and spoken: " + p[0]);
            }
        }

        /// <summary>Where two abilities meet in one conversation.</summary>
        static void Together(Check c)
        {
            using (var r = new Room())
            {
                r.Say("10 dakika sonra sesi kıs"); r.Say("yarın 9'da toplantıyı hatırlat"); r.Say("bütün hatırlatmaları sil"); c.Equal("command", string.Join(",", r.H.Timers.All().Select(delegate(TimerItem i) { return i.Kind; }).ToArray()), "the reminders go, the command for later stays");
                r.Say("yarın 9'da toplantıyı hatırlat"); r.Say("planlı komutları iptal et"); c.Equal("reminder", string.Join(",", r.H.Timers.All().Select(delegate(TimerItem i) { return i.Kind; }).ToArray()), "and the other way round");
                r.Say("10 dakika sonra sesi kıs"); r.Say("neler planlı"); r.Say("hepsini iptal et"); c.Equal(0, r.H.Timers.All().Count, "\"all of them\" after the list is all of them");
            }
            using (var r = new Room())
            {
                r.Say("indirme bitince haber ver"); System.Threading.Thread.Sleep(20); r.Say("10 dakika sonra sesi kıs"); System.Threading.Thread.Sleep(20); r.Say("vazgeç"); c.That(r.Say("neyi izliyorsun").Contains("film.mp4") && r.H.Timers.All().Count == 0, "\"never mind\" is about the newest of both");
            }
            using (var r = new Room())
            {
                var asked = new List<string>(); r.Say("mola modu dediğimde Chrome'u kapat ve 10 dakika sonra sesi aç", asked); c.That(asked.Count == 1 && asked[0].Contains("• 10 dakika sonra: sesi aç") && !asked[0].Contains("later"), "a step for later in words: " + string.Join("|", asked.ToArray())); c.That(r.Say("mola modu ne yapıyor").Contains("Chrome'u kapat"), "what a routine does"); c.That(r.Say("neler öğrendin").Contains("mola modu"), "what was learned");
                r.Say("iş modu dediğimde Chrome'u aç"); c.That(r.Say("her sabah 9'da iş modunu aç").Contains("her gün 09:00"), "a routine at a time");
            }
            foreach (string s in new[] { "watch: render", "watch: render | Premiere'i kapat", "later: 2026-03-05 09:00 day | x", "later: every 7200 seconds | x", "paste: previous", "menu: File > Export", "dictation: start", "numbers: hide", "clear" }) { string w = string.Join("|", Routines.Steps(s).ToArray()); c.That(w.Length > 3 && !w.StartsWith(s.Split(':')[0], StringComparison.OrdinalIgnoreCase), "a step in words: " + s + ": " + w); }
            using (var r = new Room())
            {
                r.Say("beni izle, öğren"); string card = r.Say("bitti"); c.That(card.Contains("“2. adımı sil”") && !card.Contains("3. adım"), "the example names a step that is there: " + card); card = r.Say("son adımı sil"); c.That(!card.Contains("adımı sil”"), "one step alone cannot be deleted, so nobody is told to: " + card);
            }
        }

#if !MAC
        /// <summary>What the user sees of it: lists on the card, the warning under a question, words that fit into the bar, English that is English.</summary>
        static void Told(Check c)
        {
            Func<string, string> marks = delegate(string t) { return string.Join(",", AnswerText.Parse(t).Select(delegate(AnswerBlock b) { return b.Marker ?? "-"; }).ToArray()); };
            c.Equal("1.,2.,3.,4.,-", marks("1. a\n2. b\n3. c\n4. d\n\n3. adımdaki yazı değişiyorsa “her seferinde sor” de."), "a sentence that begins with a number is no entry of the list"); c.Equal("-", marks("3. adımda durdum: x"), "also alone"); c.Equal("1.,-,2.,1.,2.", marks("1. a\n\nb\n\n2. c\n1. d\n2. e"), "a list goes on after a sentence, and another one begins");
            var v = new BarView(); v.Model.Touched = 0; TextBlock note = UiFiles.Find<TextBlock>(v.Root, "AskNote"); foreach (bool acts in new[] { true, false }) { v.Model.Asked = new Question("Yapayım mı?") { Acts = acts }; v.Refresh(1000, delegate { return 0; }, false); c.Equal(acts ? Visibility.Visible : Visibility.Collapsed, note.Visibility, "\"it may not be undone\" stands only under what may not be undone"); } v.Model.Asked = null;
            foreach (string language in new[] { "tr", "en" }) foreach (string why in new[] { null, "password", "above", "private" })
            {
                Settings.Current.Language = language; v.Model.Watch = new WatchState { On = true, Steps = 100, Paused = Learner.Reason(why) }; v.Refresh(100000, delegate { return 0; }, false); v.Root.Measure(new Size(700, 300)); v.Root.Arrange(new Rect(0, 0, 700, 300)); v.Root.UpdateLayout();
                TextBlock w = v.Mark.Words; var free = new TextBlock { Text = w.Text, FontFamily = w.FontFamily, FontSize = w.FontSize, FontWeight = w.FontWeight }; free.Measure(new Size(double.PositiveInfinity, 100)); c.That(w.ActualWidth > 0 && free.DesiredSize.Width <= w.ActualWidth + 0.5, "it fits into the bar: " + w.Text + " " + free.DesiredSize.Width + " of " + w.ActualWidth);
            }
            Settings.Current.Language = "en"; using (var r = new Room()) foreach (string s in new[] { "tell me when the download is done", "what are you watching", "stop watching", "in 10 minutes turn the volume down", "every day at 9 open Chrome", "show my reminders", "when I say work mode, open Chrome and Spotify", "what have you learned", "watch me and learn", "done", "learn this name: Kubernetes", "what words have you learned", "show what I copied", "paste the link I copied", "open your settings", "what can you do", "cancel all reminders" })
            { var asked = new List<string>(); string t = r.Say(s, asked); foreach (string x in asked) t += "\n" + x; c.That(t.Length > 2 && t.IndexOfAny("ışğİŞĞ".ToCharArray()) < 0, "English: " + s + ": " + t); }
            Settings.Current.Language = "tr";
        }
#else
        static void Told(Check c) { }
#endif
        // Pr: Premiere, Ae: After Effects, Ps: Photoshop, Yt: YouTube, Wd: Word, Me: Media Encoder, Ex: Explorer is the window worked on.
        static readonly string[] sentences = {
            "İndirme bitince haber ver => watch: download", "indirme bitince bana haber verir misin => watch: download", "indirme bittiğinde söyle => watch: download", "şu indirme bitince bi seslen => watch: download",
            "dosya inince haber ver => watch: download", "oyun inince söyle => watch: download", "film indiğinde haber ver kanka => watch: download", "indirmeler bitince haber ver => watch: download", "indirme bitti mi => -",
            "indirme tamamlanınca haber ver => watch: download", "video inince bana söyle => watch: download", "render bitince haber ver => watch: render", "render bitince söyle => watch: render",
            "render bitince bana bi haber ver => watch: render", "render'ım bitince haber ver lütfen => watch: render", "renderlama bitince haber ver => watch: render", "render alma bitince haber versen => watch: render",
            "dışa aktarma bitince haber ver => watch: render", "video dışa aktarılınca haber ver => watch: render", "export bitince haber ver => watch: render", "Premiere bitince haber ver => watch: Premiere Pro",
            "After Effects bitince haber ver => watch: After Effects", "after effects renderı bitince söyle => watch: After Effects", "Media Encoder bitince haber ver => watch: Media Encoder",
            "Media Encoder işi bitirince haber ver => watch: Media Encoder", "bu bitince haber ver => watch: window", "bu iş bitince bana söyle => watch: window", "bu işlem tamamlanınca haber ver => watch: window",
            "şu bitince haber ver => watch: window", "bittiğinde haber ver => watch: window", "bitince haber ver => watch: window", "bitince söyle => watch: window", "bitince bana haber ver => watch: window",
            "hazır olunca haber ver => watch: window", "bu hazır olunca haber ver => watch: window", "yükleme bitince haber ver => watch: window", "kurulum bitince haber ver => watch: window",
            "güncelleme bitince haber ver => watch: window", "kopyalama bitince haber ver => watch: copy", "kopyalama tamamlanınca söyle => watch: copy", "dosyalar kopyalanınca haber ver => watch: copy",
            "yüzde yüz olunca haber ver => watch: window", "yüzde 100 olunca söyle => watch: window", "yüzde elli olunca haber ver => watch: 50%", "%80 olunca haber ver => watch: 80%",
            "bu pencere kapanınca haber ver => watch: closed", "Spotify kapanınca haber ver => watch: closed Spotify", "ekranda \"Tamamlandı\" yazınca haber ver => watch: text Tamamlandı",
            "ekranda tamamlandı yazınca söyle => watch: text tamamlandı", "\"Bitti\" yazısı çıkınca haber ver => watch: text Bitti", "render bitince bilgisayarı kapat => -",
            "render bitince bilgisayarı uyku moduna al => watch: render | bilgisayarı uyku moduna al", "render bitince Premiere'i kapat => watch: render | Premiere'i kapat",
            "indirme bitince bilgisayarı uyut => watch: download | bilgisayarı uyut", "indirme bitince ekranı kapat => watch: download | ekranı kapat", "indirme bitince Spotify'ı aç => watch: download | Spotify'ı aç",
            "render bitince müzik çal => watch: render | müzik çal", "render bitince sesi aç ve müzik çal => watch: render | sesi aç ve müzik çal", "indirme bitince indirilenler klasörünü aç => -", "indirme bitince mail at => -",
            "render bitince patrona mesaj gönder => -", "neyi izliyorsun => watch", "izlemeyi bırak => watch", "render'ı izlemeyi bırak => watch", "render ne durumda => -", "render yüzde kaç => -", "render bitti mi => -",
            "maç bitince haber ver => -", "yemek bitince haber ver => -", "toplantı bitince haber ver => -", "çamaşır bitince haber ver => -", "şarkı bitince durdur => -", "film bitince haber ver => -",
            "video bitince haber ver => -", "ders bitince hatırlat => timers", "render bitince hatırlat => watch: render", "indirme bitince hatırlat => watch: download", "tell me when the download is done => watch: download",
            "let me know when the render is finished => watch: render", "tell me when it's done => watch: window", "tell me when this is finished => watch: window", "let me know when it is ready => watch: window",
            "when the render is done, lock the computer => watch: render | lock the computer", "when the download finishes put the computer to sleep => watch: download | put the computer to sleep",
            "notify me when the export is complete => watch: render", "tell me when it reaches 50 percent => watch: 50%", "tell me when the match is over => -", "what are you watching => watch", "stop watching => watch",
            "stop watching the render => watch", "is the render done => -", "render biter bitmez haber ver => watch: render", "render bitinçe haber ver => watch: render", "indirne bitince haber ver => - => watch",
            "rendır bitince haber ver => watch: render", "indirme bitince haber vermeyi unutma => -", "bu video işlenince haber ver => watch: window", "dönüştürme bitince haber ver => watch: window",
            "bana render bitince haber ver => watch: render", "haber ver render bitince => watch: render", "render bittikten sonra haber ver => watch: render",
            "render bittikten sonra bilgisayarı kilitle => watch: render | bilgisayarı kilitle", "işlem bitince haber ver ve ekranı kapat => -", "bu sayfa açılınca haber ver => -", "Ali gelince haber ver => -",
            "saat 5 olunca haber ver => remind: 2026-03-04 17:00", "saat 5'te haber ver => remind: 2026-03-04 17:00", "10 dakika sonra haber ver => remind: 600 seconds", "yarım saat sonra bana haber ver => remind: 1800 seconds",
            "şarj yüzde 80 olunca haber ver => -", "pil yüzde 20 olunca haber ver => -", "Her sabah 9'da iş modunu aç => -", "her sabah 9'da Chrome'u aç => later: 2026-03-05 09:00 day | Chrome'u aç",
            "her gün saat 9'da Spotify'ı aç => later: 2026-03-05 09:00 day | Spotify'ı aç", "yarın 8'de Spotify'ı aç => later: 2026-03-05 08:00 | Spotify'ı aç",
            "yarın sabah 8'de Outlook'u aç => later: 2026-03-05 08:00 | Outlook'u aç", "10 dakika sonra sesi kıs => later: 600 seconds | sesi kıs", "yarım saat sonra müziği durdur => later: 1800 seconds | müziği durdur",
            "bir saat sonra bilgisayarı uyku moduna al => later: 3600 seconds | bilgisayarı uyku moduna al", "1 saat sonra bilgisayarı kapat => -", "gece 12'de bilgisayarı kapat => -",
            "gece 12'de bilgisayarı uyut => later: 2026-03-05 00:00 | bilgisayarı uyut", "akşam 7'de parlaklığı kıs => later: 2026-03-04 19:00 | parlaklığı kıs",
            "hafta içi her gün 9'da Outlook'u aç => later: 2026-03-05 09:00 workday | Outlook'u aç", "hafta sonu 10'da müzik çal => later: 2026-03-07 10:00 | müzik çal",
            "pazartesi 9'da Word'ü aç => later: 2026-03-09 09:00 | Word'ü aç", "20 dakika sonra ekranı kilitle => later: 1200 seconds | ekranı kilitle", "5 dakika sonra ekranı kapat => later: 300 seconds | ekranı kapat",
            "sesi 10 dakika sonra kıs => later: 600 seconds | sesi kıs", "müziği yarım saat sonra durdur => later: 1800 seconds | müziği durdur", "Chrome'u 5 dakika sonra kapat => later: 300 seconds | Chrome'u kapat",
            "Chrome'u aç ve 10 dakika sonra sesi kıs => open: Google Chrome ; later: 600 seconds | sesi kıs", "2 saatte bir su içmemi hatırlat => remind: every 7200 seconds | su iç",
            "2 saatte bir sesi kıs => later: every 7200 seconds | sesi kıs", "yarın Spotify'ı aç => timers", "yarın 8'de Spotify'ı açmamı hatırlat => remind: 2026-03-05 08:00 | Spotify'ı aç",
            "10 dakika sonra ocağı kapatmamı hatırlat => remind: 600 seconds | ocağı kapat", "10 dakika sonra ocağı kapat => -", "yarın 8'de toplantı => -", "saat 6'da alarm kur => remind: 2026-03-05 06:00",
            "10 dakika sonra bunu gönder => -", "10 dakika sonra Ali'ye mesaj at => -", "10 dakika sonra kaydet => -", "10 dakika sonra geri al => -", "akşam 8'de YouTube'u aç => later: 2026-03-04 20:00 | YouTube'u aç",
            "akşam 8'de haberleri aç => -", "yarın hava nasıl => open: https://www.google.com/search?q=yar%C4%B1n%20hava%20durumu",
            "yarın 9'da hava nasıl olacak => open: https://www.google.com/search?q=yar%C4%B1n%209%20hava%20durumu", "her saat başı saati söyle => -",
            "her sabah hava durumunu söyle => later: 2026-03-05 09:00 day | hava durumunu söyle", "planlı işlerim neler => timers", "neler planlı => timers", "zamanlanmış komutlarımı göster => timers",
            "bütün planlı komutları iptal et => timers", "every day at 9 open Chrome => later: 2026-03-05 09:00 day | open Chrome", "open Spotify tomorrow at 8 => later: 2026-03-05 08:00 | open Spotify",
            "turn the volume down in 10 minutes => later: 600 seconds | turn the volume down", "in ten minutes lock the computer => later: 600 seconds | lock the computer",
            "remind me tomorrow at 8 to open Spotify => remind: 2026-03-05 08:00 | open Spotify", "at 11 pm put the computer to sleep => later: 2026-03-04 23:00 | put the computer to sleep",
            "on dakika sonra sesi kıssana => later: 600 seconds | sesi kıssana", "yarım saat sonra bilgisayarı uyku moduna alır mısın => later: 1800 seconds | bilgisayarı uyku moduna alır mısın", "beni izle, öğren => learn",
            "beni izle ve öğren => learn", "beni izle => learn", "bunu öğren => learn", "şunu öğren => learn", "bana bak öğren => -", "sana bir şey öğreteyim => learn", "sana bir iş öğreteyim => learn",
            "sana bir şey göstereyim => -", "bak şimdi ne yapıyorum öğren => -", "yaptığımı öğren => learn", "bunu öğren: rapor hazırla => learn", "bunu rapor hazırla olarak öğren => learn", "yeni bir iş öğren => learn",
            "öğren => -", "iş modu dediğimde Chrome'u aç => routine", "iş modu dediğimde Chrome ve Spotify'ı aç => routine", "iş modu deyince Chrome'u aç => routine", "oyun modu dersem Steam'i aç => routine",
            "bundan sonra 'prömiyer' deyince Premiere anla => word", "bundan sonra prömiyer deyince Premiere anla => word", "prömiyer dediğimde Premiere'i aç => routine", "prömiyer deyince Premiere'i anla => word",
            "şu ismi öğren: Kağan Yılmaz => word", "bu ismi öğren: Ayşenur => word", "Ayşenur ismini öğren => word", "Kubernetes kelimesini öğren => word", "bu kelimeyi öğren => -", "yeni kelime öğren: Kubernetes => word",
            "İngilizce öğren => -", "bana python öğret => -", "bana İngilizce kelime öğret => -", "yanlış duydun, Premiere'i aç dedim => word", "yanlış duydun => say", "yanlış anladın => say", "yanlış yaptın => -",
            "yanlış oldu => -", "Hayır, Ayşegül değil Ayşenur => word", "süsül değil Süzül => word", "hayır, sağdaki => -", "hayır Chrome değil Edge => -", "öğrendiğin kelimeler neler => word",
            "öğrendiğin işler neler => routine", "neler öğrendin => routine", "ne öğrendin => routine", "sana öğrettiklerimi göster => routine", "Premiere kelimesini unut => say", "iş modunu unut => -",
            "rutinlerimi göster => routine", "iş modunu sil => -", "öğrendiklerini göster => routine", "bitti => -", "tamam öğrendin mi => -", "kaç adım oldu => -", "son adımı sil => -", "3. adımı sil => -",
            "rapor hazırla adımlarını göster => -", "bunu unut => -", "bunu unutma => -", "öğrendiğin her şeyi unut => -", "watch me and learn => learn", "watch me => learn", "learn this => learn",
            "learn this as weekly report => learn", "learn this name: Kağan Yılmaz => word", "when I say work mode, open Chrome and Spotify => routine", "when I say premier, I mean Premiere => word",
            "you misheard, I said open Premiere => word", "what words have you learned => word", "forget the word Premiere => say", "show my routines => routine", "teach you something => -", "let me teach you something => learn",
            "bana çay yapmayı öğret => -", "bak ve öğren => -", "izle öğren => learn", "izle ve öğren kanka => learn", "bi izle beni öğren => -", "beni takip et ve öğren => -", "kaydetmeye başla => -", "yaptıklarımı kaydet => -",
            "yaptıklarımı izle => -", "makro kaydet => -", "bunu kopyala => key: ctrl+c", "kopyala => key: ctrl+c", "yazıyı kopyala => -", "şu yazıyı kopyala => -", "seçili yazıyı kopyala => key: ctrl+c",
            "bu yazıyı kopyala => -", "şu resimdeki yazıyı kopyala => picture", "resimdeki yazıyı kopyala => picture", "videodaki yazıyı kopyala => picture", "ekrandaki yazıyı kopyala => picture",
            "ekrandaki yazıyı oku => picture", "bu fotoğraftaki numarayı kopyala => picture", "görseldeki linki kopyala => picture", "seçtiğim yerdeki yazıyı al => picture", "yazıyı seçeyim => picture", "ben seçeyim => -",
            "resmi kopyala => -", "resimdeki yazıyı çevir => -", "ekrandaki yazıyı çevir => -", "videodaki yazıyı yapıştır => -", "resimdeki yazıyı metne çevir => picture", "resimdeki yazıyı Word'e yapıştır => -",
            "linki kopyala => -", "adresi kopyala => -", "az önce kopyaladığımı yapıştır => key: ctrl+v", "az önce kopyaladığım adresi yapıştır => paste: address", "kopyaladığım linki yapıştır => paste: link",
            "kopyaladığımı yapıştır => key: ctrl+v", "yapıştır => key: ctrl+v", "bunu yapıştır => key: ctrl+v", "ondan önceki kopyaladığımı yapıştır => paste: previous", "bir öncekini yapıştır => paste: previous",
            "iki önceki kopyaladığımı yapıştır => paste: previous 2", "kopyaladıklarımı göster => copies", "3'ü yapıştır => paste: 3", "üçüncüyü yapıştır => paste: 3", "2'yi yapıştır => paste: 2", "5'e bas => -", "3'e bas => -",
            "son kopyaladığım numarayı yapıştır => paste: number", "kopyaladığım mail adresini yapıştır => paste: mail", "kopyalama geçmişini sil => copies", "neler kopyaladım => copies",
            "Not Defteri'ni aç ve ondan önceki kopyaladığımı yapıştır => open: Not Defteri ; paste: previous", "Not Defteri'ni aç ve yapıştır => open: Not Defteri ; key: ctrl+v",
            "hepsini seç ve kopyala => key: ctrl+a ; key: ctrl+c", "hepsini seç kopyala => -", "panoyu göster => -", "pano geçmişini aç => copies", "copy the text in this picture => picture", "copy this => key: ctrl+c",
            "copy the text => -", "copy the link => -", "paste what I copied before => paste: previous", "paste the link I copied => paste: link", "show what I copied => copies", "paste number 3 => paste: 3",
            "paste => key: ctrl+v", "get the text from the video => picture", "let me select the text => picture", "kopyaladığım metni İngilizceye çevir => -", "kopyaladığım şeyi özetle => -", "faturadaki numarayı kopyala => -",
            "şu fotodaki yazıyı alsana => picture", "fotoğraftaki yazıyı kopyalar mısın => picture", "resimde ne yazıyor => -", "ekranda ne yazıyor => -", "videoda ne yazıyor => -", "parlaklığı artır => system: brightness up",
            "parlaklığı biraz kıssana => system: brightness down 7", "ekran çok parlak => -", "ekran çok karanlık => -", "ekranı biraz karart => system: brightness down", "parlaklığı yüzde elli yap => system: brightness 50",
            "parlaklığı fulle => system: brightness 100", "parlaklığı sonuna kadar kıs => system: brightness 0", "ekranı kilitle => system: lock", "bilgisayarı kilitle => system: lock", "ekranı kapat => system: screen-off",
            "ekranı kapatıp kilitle => -", "bilgisayarı kilitle ve ekranı kapat => system: lock ; system: screen-off", "bilgisayarı kapat => -", "bilgisayarı yeniden başlat => -", "oturumu kapat => -",
            "bilgisayarı uyku moduna alsana => system: sleep", "uyku moduna geç => system: sleep", "çöpü boşalt => system: empty-bin", "çöpü boşaltmamı hatırlat => timers", "geri dönüşüm kutusunu boşalt => system: empty-bin",
            "farklı kaydet => system: save-as", "sesi yarıya indir => act", "sesi yarısına indir => act", "müzik çal => key: play", "müzik aç => key: play", "bana müzik aç => key: play", "müziği aç => key: play",
            "müziği durdur => key: pause", "müziği kapat => key: pause", "Spotify'da müzik çal => -", "şarkıyı durdur => key: pause", "bir şarkı aç => key: play", "pil yüzde kaç => act", "pilim ne kadar => act",
            "şarj yüzde kaç => act", "şarjım ne kadar kaldı => act", "kaç şarj var => -", "şarjım kaç => act", "pil ne kadar kaldı => act", "diskte ne kadar yer var => act", "D diskinde ne kadar yer var => act",
            "bilgisayarda ne kadar yer kaldı => act", "hafıza doldu mu => -", "internet var mı => act", "internet gitti mi => act", "internet yavaş => -", "ip adresim ne => act", "ipim ne => -",
            "bilgisayar ne zamandır açık => act", "bugün günlerden ne => say", "bugün ne => -", "hangi gündeyiz => say", "saat kaç => say", "saat kaçı gösteriyor => -", "tüm ekranın görüntüsünü al => system: screenshot",
            "ekran görüntüsü al => key: printscreen", "ekran görüntüsünü kaydet => system: screenshot", "ekran görüntüsü al ve kaydet => -", "bunu ekran görüntüsü al => -", "ekranı kaydet => -",
            "wifi ayarları => open: ms-settings:network-wifi", "wifi'yi aç => -", "increase the brightness => system: brightness up", "lock the computer => system: lock", "how much battery is left => act",
            "is the internet working => act", "take a screenshot => key: printscreen", "play some music => key: play", "what day is it => say", "empty the recycle bin => system: empty-bin",
            "turn off the screen => system: screen-off", "shut down the computer => -", "buradan kes => -", "Wd@buradan kes => -", "Pr@buradan kes => key: Ctrl+K", "Pr@burdan kes => key: Ctrl+K",
            "Pr@şurdan kes => - => key: Ctrl+K", "Pr@buradan kessene => key: Ctrl+K", "Pr@kes => key: Ctrl+K", "Wd@kes => key: ctrl+x", "kes => key: ctrl+x", "bunu kes => key: ctrl+x", "Pr@bunu kes => key: ctrl+x",
            "sesi kes => key: mute", "Pr@sesi kes => key: mute", "Pr@bütün katmanları kes => key: Ctrl+Shift+K", "Pr@sil ve boşluğu kapat => key: Alt+Backspace", "Pr@sil => -", "Pr@boşluğu sil => menu: Sequence > Close Gap",
            "Pr@oynat => key: K ; key: L", "Pr@videoyu durdur => key: K", "Pr@durdur => key: K", "Pr@başa git => key: Home", "Pr@başa sar => key: Home", "Pr@5 kare ileri => key: Right x5",
            "Pr@beş kare ileri git => key: Right x5", "Pr@geri al => key: ctrl+z", "Pr@bunu geri al => key: ctrl+z", "Pr@render al => -", "Pr@dışa aktar => key: Ctrl+M", "Pr@render bitince haber ver => watch: render",
            "Pr@dışa aktar ve bitince haber ver => -", "Pr@dışa aktarma bitince haber ver => watch: render", "Pr@sesi kıs => key: volumedown x5", "Pr@klibin sesini kıs => -", "Pr@müzik çal => key: play",
            "Pr@yakınlaştır => menu: Sequence > Zoom In", "Pr@jilet aracı => key: C", "Pr@jilet aracını seç => key: C", "Pr@altyazı ekle => -", "Pr@kaydet => key: ctrl+s", "Pr@farklı kaydet => system: save-as",
            "Pr@bu programda neler yapabilirsin => say", "Pr@neler yapabilirsin => say", "bu programda neler yapabilirsin => -", "Wd@bu programda neler yapabilirsin => say", "Ae@konumu aç => key: P", "Ae@konumu göster => key: P",
            "Ae@yeni katı katman => key: Ctrl+Y", "Ae@anahtar kare ekle => menu: Animation > Add Keyframe | Animation > Add * Keyframe | Animation > Set Keyframe", "Ae@önizle => key: Space",
            "Ae@kompozisyon ayarları => key: Ctrl+K", "Ae@render kuyruğuna ekle => key: Ctrl+M", "Ae@yakınlaştır => menu: View > Zoom In", "Ae@yinele => key: ctrl+shift+z", "Ae@render al => -", "Ps@arka planı sil => act",
            "Ps@arka planı siler misin lütfen => act", "Ps@arka planı temizle => act", "Ps@özneyi seç => menu: Seç > Özne | Select > Subject", "Ps@fırçayı büyüt => -", "Ps@fırçayı biraz büyüt => -", "Ps@yeni katman => act",
            "Ps@geri al => key: ctrl+z", "Ps@web için kaydet => key: Ctrl+Alt+Shift+S", "Ps@bunu kopyala => key: ctrl+c", "Ps@resimdeki yazıyı kopyala => picture", "Yt@10 saniye ileri => key: L",
            "Yt@on saniye geri sar => key: J", "Yt@altyazıyı aç => key: C", "Yt@hızlandır => key: Shift+.", "Yt@videoyu tam ekran yap => key: F", "Yt@videoyu durdur => key: pause", "Yt@videodaki yazıyı kopyala => picture",
            "Yt@sesi kıs => key: volumedown x5", "Yt@biraz ileri sar => key: L", "Yt@sonraki video => key: next", "Yt@video bitince haber ver => -", "Yt@şarkıyı değiştir => key: next", "Yt@başa sar => key: 0 x1",
            "Yt@bu videoyu özetle => -", "Ex@yeni klasör => key: Ctrl+Shift+N", "Ex@yeni klasör aç => key: Ctrl+Shift+N", "Ex@yeni klasör oluştur => key: Ctrl+Shift+N", "Ex@yeniden adlandır => key: F2", "Ex@bunu sil => -",
            "Ex@kopyalama bitince haber ver => watch: copy", "Wd@kalın yap => -", "Wd@bunu kalın yap => -", "Wd@yazıyı büyüt => key: ctrl++", "Me@kuyruğu başlat => menu: File > Start Queue",
            "Me@render bitince haber ver => watch: render", "Me@kuyruğu başlat ve bitince haber ver => -", "Me@başlat => -", "Me@durdur => -", "Pr@cut here => key: Ctrl+K", "Pr@ripple delete => key: Alt+Backspace",
            "Pr@what can you do here => say", "Ps@remove the background => act", "Spotify'ı aç ve parlaklığı kıs => open: Spotify ; system: brightness down", "sesi kıs ve render bitince haber ver => -",
            "render bitince haber ver ve sesi kıs => -", "Chrome'u aç, sesi kıs, ekranı kilitle => open: Google Chrome ; key: volumedown x5 ; system: lock",
            "Premiere'i aç ve 1 saat sonra mola vermemi hatırlat => open: Adobe Premiere Pro 2027 ; remind: 3600 seconds | mola ver", "indirme bitince haber ver sonra bilgisayarı uyut => -",
            "Word'ü aç ve kopyaladığım linki yapıştır => open: Word ; paste: link", "hepsini seç, kopyala, Not Defteri'ni aç ve yapıştır => key: ctrl+a ; key: ctrl+c ; open: Not Defteri ; key: ctrl+v",
            "Pr@buradan kes ve oynat => key: Ctrl+K ; key: K ; key: L", "Pr@buradan kes, 5 kare ileri git ve buradan kes => key: Ctrl+K ; key: Right x5 ; key: Ctrl+K", "Pr@kaydet ve dışa aktar => key: ctrl+s ; key: Ctrl+M",
            "pili söyle ve sesi kıs => -", "müziği durdur ve ekranı kilitle => key: pause ; system: lock", "bilgisayarı kilitle 10 dakika sonra => later: 600 seconds | bilgisayarı kilitle",
            "sesi kapat ve yarın 9'da toplantıyı hatırlat => key: mute ; remind: 2026-03-05 09:00 | toplantı", "bunu kopyala ve Not Defteri'ne yapıştır => -", "hava nasıl olacak yarın => -", "yarın yağmur yağacak mı => -",
            "google'da kedi maması ara => open: https://www.google.com/search?q=kedi%20mamas%C4%B1", "youtube'dan barış manço aç => open: https://www.youtube.com/results?search_query=bar%C4%B1%C5%9F%20man%C3%A7o",
            "youtube'da lofi aç => open: https://www.youtube.com/results?search_query=lofi", "gmail'e gir => open: https://mail.google.com", "e-postalarımı aç => -", "twitter'ı aç => open: https://x.com",
            "netflix aç => open: https://www.netflix.com", "chrome aç => open: Google Chrome", "Chrome'u açar mısın canım => open: Google Chrome", "bana Chrome'u aç => open: Google Chrome",
            "hadi Spotify'ı açalım => open: Spotify", "Word aç => open: Word", "word'ü kapat => -", "Excel'i aç da bakalım => -", "hesap makinesi => -", "not defterini açıver => open: Not Defteri",
            "paint'i açsana => open: Paint", "discord'a geç => open: Discord", "whatsapp'ı öne getir => target: WhatsApp ; window: front", "şu pencereyi kapat => key: alt+f4", "pencereyi büyüt => window: maximize",
            "bunu tam ekran yap => -", "Chrome'u sağa yasla => target: Chrome ; window: right", "Chrome ve Spotify'ı yan yana koy => arrange: Chrome | Spotify", "bunu diğer ekrana taşı => window: next-screen",
            "pencereleri eski haline getir => -", "geri al => key: ctrl+z", "bunu geri al => key: ctrl+z", "tekrar yap => -", "aşağı kaydır => scroll: down 5", "biraz aşağı in => scroll: down 2",
            "sayfanın sonuna git => key: ctrl+end", "sayfayı yenile => key: f5", "yeni sekme => key: ctrl+t", "sekmeyi kapat => key: ctrl+w", "kapattığım sekmeyi aç => key: ctrl+shift+t",
            "önceki sekmeye geç => key: ctrl+shift+tab", "sesi kapat => key: mute", "sesi aç => key: unmute ; key: volumeup x5", "sesi yüzde yetmiş yap => key: volume 70", "sesi 20 yap => key: volume 20",
            "sesi biraz aç => key: volumeup x2", "bilgisayarın sesini kıs => key: volumedown x5", "Kaydet'e tıkla => click: Kaydet", "gönder düğmesine bas => click: Gönder", "arama kutusuna kedi yaz => type: [Ara] = kedi",
            "kedi yaz => type: kedi", "buraya merhaba yaz => type: merhaba", "merhaba dünya yaz => type: merhaba dünya", "numaraları göster => numbers: show", "5'e tıkla => -", "dikte başlat => dictation: start",
            "dikteyi bitir => dictation: stop", "10 dakika zamanlayıcı => remind: 600 seconds", "10 dakikaya zamanlayıcı kur => remind: 600 seconds", "yarım saate alarm => remind: 1800 seconds",
            "yarın 7'de beni uyandır => remind: 2026-03-05 07:00", "yarın 9'da faturayı ödememi hatırlat => remind: 2026-03-05 09:00 | faturayı öde",
            "her pazartesi 10'da toplantıyı hatırlat => remind: 2026-03-09 10:00 week | toplantı", "15 dakika sonra çayı hatırlat => remind: 900 seconds | çay", "dün indirdiğim pdf'i aç => file",
            "son indirdiğim dosyayı aç => file", "rapor adlı dosyayı bul => file", "son ekran görüntüsünü aç => file", "bilgisayarda kaç tane pdf var => -", "45 çarpı 12 => say", "yüzde 20'si 350'nin => -",
            "1500'ün yüzde 18'i => say", "kaç gün kaldı yılbaşına => -", "dolar kaç tl => -", "bugün ayın kaçı => say", "saati söyle => say", "Türkiye'nin başkenti neresi => -", "bana bir şiir yaz => -",
            "bana ışık hızını anlat => -", "bu sayfayı özetle => -", "bunu İngilizceye çevir => -", "bunu düzelt => -", "şunu daha kibar yaz => -", "Ali'ye geliyorum yaz => -", "bunu gönder => -", "maili gönder => -",
            "sepete ekle => -", "ses ayarlarını aç => open: ms-settings:sound", "ekran ayarlarını aç => open: ms-settings:display", "bluetooth ayarlarını aç => open: ms-settings:bluetooth", "bildirimleri kapat => -",
            "gece modunu aç => -", "karanlık modu aç => -", "ekran ölçeği nerede göster => -", "Kaydet nerede => point: Kaydet | Burada", "masaüstünü göster => window: desktop", "her şeyi küçült => window: desktop",
            "bu pencereyi kapat => key: alt+f4", "tüm pencereleri kapat => -", "Chrome hariç hepsini kapat => -", "nasılsın süzül => say", "teşekkür ederim süzül => say", "süzül => say",
            "süzül chrome'u aç => open: Google Chrome", "süzül sesi kıs lütfen => key: volumedown x5", "ya şu sesi bi kıs => key: volumedown x5", "abi müziği kapat ya => key: pause", "şey, Spotify'ı aç => open: Spotify",
            "ııı sesi kıs => key: volumedown x5", "neler yapabilirsin => say", "bana yardım et => say", "yılbaşı şapkasını çıkar => say", "şapkayı kapat => say", "barı yukarı al => -", "çubuğu alta al => -",
            "ayarları aç => open: Ayarlar", "süzül ayarlarını aç => say", "Claude'a bağlan => -", "Claude'u aç => -", "bağlan => -", "seni kapat => - => key: mute", "süzül'ü kapat => -", "kendini kapat => -", "iptal => -",
            "dur => -", "sus => -", "vazgeç => say", "hello => say", "open chrome => open: Google Chrome", "open calculator please => open: Hesap Makinesi", "close spotify => close: Spotify", "volume up => key: volumeup x5",
            "set the volume to 30 => key: volume 30", "mute => key: mute", "scroll down => scroll: down 5", "new tab => key: ctrl+t", "undo => key: ctrl+z",
            "remind me in 10 minutes to check the oven => remind: 600 seconds | check the oven", "set a timer for 5 minutes => remind: 300 seconds", "wake me up at 7 => remind: 2026-03-05 07:00",
            "open the pdf I downloaded yesterday => file", "search google for cats => open: https://www.google.com/search?q=cats", "go to youtube => open: https://www.youtube.com", "play lofi on youtube => -",
            "write hello => type: hello", "click save => -", "put chrome on the left => target: Chrome ; window: left", "minimize everything => window: desktop", "translate this into Turkish => -", "summarize this page => -",
            "what time is it => say", "12 times 15 => say", "thanks => say", "show desktop => window: desktop", "type good morning => type: good morning", "go back => key: alt+left", "next song => key: next",
            "pause the music => key: pause", "start dictation => dictation: start", "show numbers => numbers: show", "where is the save button => -", "save this => key: ctrl+s", "print this page => key: ctrl+p",
            "kes sesini => -", "kes artık => key: ctrl+x", "yeter => -", "bunu nasıl yapacağımı öğret => -", "bana piyano öğretir misin => -", "dosyayı indirince aç => -", "indirme klasörünü aç => -", "indirilenleri aç => -",
            "indirmeleri göster => -", "son indirme bitti mi => -", "ne zaman biter => -", "bu ne zaman biter => -", "Yt@5 dakika ileri sar => -", "Yt@10 dakika sonrasına git => -", "Yt@10 dakika ileri git => -",
            "yarınki toplantıyı aç => -", "saat 9 haberlerini aç => -", "YouTube'da saat 9 haberlerini aç => open: https://www.youtube.com/results?search_query=saat%209%20haberlerini", "9'da başlayan maçı aç => -",
            "her gün yaptığım gibi Chrome'u aç => -", "Google'da yarın 8'de açık eczane ara => open: https://www.google.com/search?q=yar%C4%B1n%208%27de%20a%C3%A7%C4%B1k%20eczane",
            "Google'da 10 dakika sonra ne olur ara => open: https://www.google.com/search?q=10%20dakika%20sonra%20ne%20olur",
            "YouTube'da 10 dakikalık egzersiz aç => open: https://www.youtube.com/results?search_query=10%20dakikal%C4%B1k%20egzersiz",
            "YouTube'da render nasıl alınır ara => open: https://www.youtube.com/results?search_query=render%20nas%C4%B1l%20al%C4%B1n%C4%B1r",
            "Google'da indirme bitince ne yapılır ara => open: https://www.google.com/search?q=indirme%20bitince%20ne%20yap%C4%B1l%C4%B1r", "render bitince haber ver yaz => type: render bitince haber ver",
            "Not Defteri'ne render bitince haber ver yaz => -", "buraya her sabah 9'da kalk yaz => -", "10 dakika sonra geliyorum yaz => -", "yaz: 10 dakika sonra geliyorum => type: 10 dakika sonra geliyorum",
            "yaz: indirme bitince haber ver => type: indirme bitince haber ver", "\"beni izle öğren\" yaz => type: beni izle öğren", "yarın 8'de geliyorum yaz => -", "Ali'ye 10 dakika sonra geliyorum yaz => -",
            "5 dakika sonra görüşürüz => -", "birazdan geliyorum => -", "sonra bakarız => -", "yarın görüşürüz => say", "yarın sabah görüşürüz => -", "yarın hatırlat bana => remind: 2026-03-05 09:00", "yarın bunu yaparız => -",
            "bir saat sonra => -", "yarım saat sonra çıkıyorum => -", "akşam 8'de maç var => -", "akşam 8'de maç var hatırlat => remind: 2026-03-04 20:00 | maç var", "akşam 8'de maçı aç => -", "şu işi bitir => -",
            "bu işi bitir => -", "kopyala bunu => key: ctrl+c", "kopyalamayı durdur => -", "kopyalamayı bırak => -", "kopyalama => -", "indir => -", "indirmeyi başlat => -", "indirmeyi durdur => -", "indirmeyi iptal et => -",
            "render'ı durdur => -", "render'ı başlat => -", "render nasıl alınır => -", "render ne demek => -", "izle => -", "bunu izle => -", "filmi izle => -", "YouTube'da izle => -", "maçı izlemek istiyorum => -",
            "takip et => -", "Chrome'u izle => -", "beni takip et => -", "Premiere'i izle => -", "Premiere'i öğren => -", "Photoshop öğren => -", "yaz tatili ne zaman => -", "yazıyı kes => -", "resmi kes => -",
            "videoyu kes => -", "videoyu kesip kaydet => -", "kenarını kes => -", "Pr@videoyu kes => -", "Pr@klibi kes => key: Ctrl+K", "Pr@klibi sil => key: Delete", "Pr@hepsini seç => key: ctrl+a",
            "Pr@geri sar => key: K ; key: J", "Pr@durdur müziği => key: pause", "Pr@müziği durdur => key: pause", "Pr@şarkıyı durdur => key: pause", "Pr@5 dakika sonra haber ver => remind: 300 seconds", "Pr@5 saniye ileri => -",
            "Pr@bunu öğren => learn", "Pr@buradan kes yaz => type: buradan kes", "Pr@yazı ekle => key: Ctrl+T", "Pr@yazıyı kopyala => -", "Pr@ekrandaki yazıyı kopyala => picture", "Pr@Chrome'u aç => open: Google Chrome",
            "Pr@pencereyi kapat => key: alt+f4", "Pr@sekmeyi kapat => key: ctrl+w", "Pr@kapat => -", "Pr@küçült => -", "Pr@büyüt => -", "Pr@ekranı büyüt => -", "Pr@tam ekran yap => -", "Pr@ses geçişi ekle => key: Ctrl+Shift+D",
            "Pr@sesi kapat => key: mute", "Pr@sesi aç => key: unmute ; key: volumeup x5", "Pr@sesi yarıya indir => act", "Pr@başla => -", "Pr@bitti => -", "Ae@sil => -", "Ae@konumu kopyala => -", "Ae@ölçeği yüzde 50 yap => -",
            "Ae@parlaklığı artır => system: brightness up", "Ps@parlaklığı artır => system: brightness up", "Ps@parlaklığı aç => system: brightness up", "Pr@parlaklığı artır => system: brightness up",
            "Yt@parlaklığı artır => system: brightness up", "Yt@kes => key: ctrl+x", "Yt@geri al => key: ctrl+z", "Yt@ileri => key: alt+right", "Yt@geri => key: alt+left", "Yt@geri sar => key: J", "Yt@ileri sar => key: L",
            "Yt@durdur => -", "Yt@oynat => -", "Yt@başlat => -", "Yt@sessize al => key: mute", "Yt@yorumları aç => -", "Yt@abone ol => -", "Yt@saat kaç => say", "Yt@sonraki => -", "Yt@hızı 2 yap => -",
            "Yt@10 saniye sonra durdur => -", "Yt@10 dakika sonra durdur => -", "Yt@10 dakika sonra videoyu durdur => later: 600 seconds | videoyu durdur", "Yt@video bitince bilgisayarı kapat => -",
            "Yt@video bitince bilgisayarı uyut => -", "parlaklık => -", "ışığı kıs => -", "ışığı kapat => -", "ekranı aç => -", "ekranı temizle => clear", "ekranı ikiye böl => -", "ekranı büyüt => -", "ekranı küçült => -",
            "ekranı kapatma => -", "bilgisayarı kapatma => -", "kilidi aç => -", "çöpü at => -", "çöpü çıkarmamı hatırlat => timers", "klasörü boşalt => -", "şarja takmamı hatırlat => timers", "şarj aletim nerede => -",
            "pilli radyo aç => -", "diski temizle => -", "disk temizleme aç => -", "diski biçimlendir => -", "interneti kapat => -", "internet hızımı ölç => -", "interneti aç => -", "internet sitesi yap => -",
            "IP nedir => - => act", "ses kaydı başlat => -", "sesimi kaydet => -", "müziği kaydet => -", "kaydı başlat => -", "kaydı durdur => -", "müzik klasörünü aç => -", "şarkıyı baştan başlat => -",
            "şarkı sözlerini aç => -", "adını değiştir => -", "adın Ali olsun => -", "adımı öğren => -", "benim adım Ali => -", "adım Ali => -", "şunu ezberle => -", "bunu hatırla => -", "bunu aklında tut => -",
            "şunu unutma yarın toplantı var => -", "beni 5 dakika sonra ara => -", "annemi ara => -", "5 dakika sonra annemi ara => -", "5 dakika sonra annemi aramamı hatırlat => remind: 300 seconds | annemi ara",
            "Ali değil Veli => word", "hayır, Ali değil Veli => word", "sola değil sağa => -", "bugün değil yarın hatırlat => -", "sesi değil parlaklığı kıs => -", "sesi kısma parlaklığı kıs => -",
            "Chrome'u değil Edge'i aç => -", "ismini Kaya yap => -", "Word'de tablo ekle => -", "Excel'de toplama yap => -", "tell me when it's finished => watch: window", "tell me when the file is downloaded => watch: download",
            "let me know once the copy is done => watch: copy", "notify me when this window closes => watch: closed", "tell me when Premiere is done => watch: Premiere Pro",
            "let me know when Media Encoder finishes => watch: Media Encoder", "when the export is done put the computer to sleep => watch: render | put the computer to sleep",
            "when the render finishes close Premiere => watch: render | close Premiere", "when the download is done open Spotify => watch: download | open Spotify", "tell me when it says \"Complete\" => watch: text Complete",
            "ping me when the installation is finished => watch: window", "tell me when dinner is ready => -", "tell me when the game starts => -", "tell me when Ali comes => -", "what is still running => -",
            "what are you waiting for => watch", "every morning at 9 open Outlook => later: 2026-03-05 09:00 day | open Outlook", "every weekday at 6 pm lock the computer => later: 2026-03-04 18:00 workday | lock the computer",
            "every hour lock the computer => later: every 3600 seconds | lock the computer", "open work mode every day at 9 => -", "in half an hour pause the music => later: 1800 seconds | pause the music",
            "pause the music in half an hour => later: 1800 seconds | pause the music", "lock the computer after 20 minutes => later: 1200 seconds | lock the computer",
            "close Chrome in 5 minutes => later: 300 seconds | close Chrome", "mute at 11 pm => later: 2026-03-04 23:00 | mute", "tomorrow open Spotify => timers", "what is the weather tomorrow => open: https://www.google.com/search?q=weather%20tomorrow",
            "play music at 8 am tomorrow => later: 2026-03-05 08:00 | play music", "remind me to open Spotify in 10 minutes => remind: 600 seconds | open Spotify", "remind me when the render is done => watch: render",
            "cancel the reminder => timers", "cancel all reminders => timers", "show my scheduled commands => timers", "show my reminders => timers", "half the volume => act",
            "turn the brightness up a bit => system: brightness up 7", "set the brightness to 40 percent => system: brightness 40", "make the screen darker => system: brightness down", "the screen is too bright => -",
            "go to sleep => -", "put my laptop to sleep => system: sleep", "restart the computer => -", "sign out => -", "battery level => act", "how long has my computer been on => act", "how much space is left on D => act",
            "what's my IP address => act", "am i online => act", "save a screenshot => system: screenshot", "save as => system: save-as", "wifi settings => open: ms-settings:network-wifi",
            "copy the text from the image => picture", "read the text on the screen => picture", "copy the phone number in the photo => picture", "copy the text on this page => -", "copy that => key: ctrl+c",
            "copy everything => key: ctrl+a ; key: ctrl+c", "copy the text in the video please => picture", "paste the previous one => paste: previous", "paste what I copied earlier => paste: previous",
            "paste the last thing I copied => key: ctrl+v", "paste the second one => paste: 2", "paste the email I copied => paste: mail", "paste it in Word => -", "clear my clipboard history => copies",
            "what did I copy => copies", "learn the word Kubernetes => word", "when I say night mode, turn the volume down => routine", "when I hear this song I cry => -", "i said open Chrome => -", "no, not Chrome, Edge => -",
            "not that one => -", "no the one on the right => -", "that was wrong => -", "you did it wrong => -", "stop => -", "done => -", "finished => -", "watch this video => -", "watch a movie => -",
            "watch this and learn it => -", "learn from me => learn", "record what i do => -", "teach me piano => -", "show me how to do this => -", "show me the steps => -", "undo the last step => -",
            "Pr@split the clip => key: Ctrl+K", "Pr@cut => key: Ctrl+K", "Pr@play => key: K ; key: L", "Pr@stop => key: K", "Pr@next cut => key: Down", "Pr@zoom in => menu: Sequence > Zoom In",
            "Pr@export the video => key: Ctrl+M", "Pr@add captions => -", "Pr@razor tool => key: C", "Pr@undo => key: ctrl+z", "Pr@go to the start => key: Home", "Pr@go back 5 frames => key: Left x5",
            "Ae@new solid => key: Ctrl+Y", "Ae@show position => key: P", "Ae@easy ease => key: F9", "Ps@select the subject => menu: Seç > Özne | Select > Subject", "Ps@new layer => act", "Ps@brush tool => act",
            "Yt@skip 10 seconds => key: L", "Yt@go back 10 seconds => key: J", "Yt@turn on subtitles => key: C", "Yt@faster => -", "Yt@full screen => key: f11", "Yt@pause => key: pause", "Ex@new folder => key: Ctrl+Shift+N",
            "Ex@rename this => key: F2", "Wd@make it bold => -", "Wd@cut this => key: ctrl+x", "cut here => -", "delete this => -", "delete the clip => -", "open the export folder => -",
            "could you please turn it down => key: volumedown x5", "can you open chrome for me => open: Google Chrome", "hey suzul what time is it => say", "open notepad and write hello => open: Not Defteri ; type: hello",
            "type tell me when the download is done => type: tell me when the download is done", "write in 10 minutes i will be there => -",
            "search youtube for how to render => open: https://www.youtube.com/results?search_query=how%20to%20render", "what can you do here => -", "connect to claude => -", "open your settings => say",
            "take off the hat => say", "bring back my windows => window: all", "put it back => -", "again => -", "a bit more => -", "the other way round => -", "snooze => -", "yes => -", "no => -", "okay => -",
            "good night => say", "indirme bitinçe haber ver => watch: download", "indirme bitince haber fer => -", "indirme bitince aber ver => - => watch", "indirme bitti haber ver => -", "render bitince söle => watch: render",
            "renter bitince haber ver => - => watch", "rander bitince haber ver => - => watch", "dışa aktarma bitince haberver => watch: render", "dışarı aktarma bitince haber ver => watch: render",
            "kopya bitince haber ver => watch: copy", "yüzde ellide haber ver => -", "beni izle ögren => learn", "beni izle örgen => - => learn", "beni izle öğrenn => - => learn", "beni izle öyren => - => learn",
            "benı izle öğren => learn", "beni izleyip öğren => learn", "bunu ögren => learn", "parlaklığ artır => - => system: brightness up", "parlaklı artır => - => system: brightness up",
            "parlaklıgı kıs => system: brightness down", "parlaklığı yüzde kırk yap => system: brightness 40", "ekran parlaklığı kıs => system: brightness down", "bilgisayarı kitle => - => system: lock",
            "bilgisayarı kilitli => - => system: lock", "ekranı kapa => system: screen-off", "sesi yariya indir => act", "müzik cal => key: play", "pil yüzde kaçta => -", "pili yüzde kaç => - => act",
            "diskte ne kadar yer kalmış => - => act", "internet varmı => act", "her sabah dokuzda Chrome'u aç => later: 2026-03-05 09:00 day | Chrome'u aç", "her sabah dokuzda iş modunu aç => -",
            "on dakka sonra sesi kıs => later: 600 seconds | sesi kıs", "10 dk sonra sesi kıs => later: 600 seconds | sesi kıs", "yarım saat sonra bilgisayarı uyku moduna al => later: 1800 seconds | bilgisayarı uyku moduna al",
            "yarın sekizde Spotify aç => later: 2026-03-05 08:00 | Spotify aç", "yarın sekiz buçukta Spotify'ı aç => later: 2026-03-05 08:30 | Spotify'ı aç",
            "akşam yedi buçukta parlaklığı kıs => later: 2026-03-04 19:30 | parlaklığı kıs", "sesi kıs on dakika sonra => later: 600 seconds | sesi kıs", "bir saat sonra ekranı kapat => later: 3600 seconds | ekranı kapat",
            "resimdeki yazıyı kopyalasana => picture", "resimdeki yazıları kopyala => picture", "resim deki yazıyı kopyala => picture", "resmdeki yazıyı kopyala => -", "video daki yazıyı kopyala => picture",
            "ekran daki yazıyı kopyala => picture", "ekrandaki yazıları oku => picture", "ekrandaki numarayı kopyala => picture", "az önce kopyaladığım yapıştır => -", "az önce kopyaladığımı yapıştırır mısın => key: ctrl+v",
            "ondan önce kopyaladığımı yapıştır => paste: previous", "bundan önceki kopyaladığımı yapıştır => paste: previous", "kopyaladıklarım göster => -", "kopyaladığım link yapıştır => paste: link", "linki yapıştır => -",
            "adresi yapıştır => -", "yazıyı seçim => -", "bundan sonra prömiyer deyince premier anla => word", "prömiyer değil Premiere => word", "yanlış duydun chrome'u aç dedim => word",
            "yanlış duydun Premiere aç dedim => word", "öğrendiğin kelimeleri göster => word", "Pr@buradan kez => - => key: Ctrl+K", "Pr@bura dan kes => key: Ctrl+K", "Pr@burdan keser misin => key: Ctrl+K",
            "Pr@bütün katmanlar kes => - => key: Ctrl+Shift+K", "Pr@boşluğu kapa => menu: Sequence > Close Gap", "Pr@sil ve boşluk kapat => -", "Pr@jilet arası => - => key: C", "Pr@seçim aracını al => key: V",
            "Pr@dişa aktar => key: Ctrl+M", "Pr@videoyu durdurur musun => key: K", "Pr@bir kare geri => key: Left", "Pr@işaret koyar mısın => key: M", "Pr@geçiş ekler misin => key: Ctrl+D",
            "Pr@yakınlaştırsana => menu: Sequence > Zoom In", "Ae@konum aç => - => key: P", "Ae@konumunu aç => -",
            "Ae@anahtar kare ekler misin => menu: Animation > Add Keyframe | Animation > Add * Keyframe | Animation > Set Keyframe",
            "Ae@keyframe ekle => menu: Animation > Add Keyframe | Animation > Add * Keyframe | Animation > Set Keyframe", "Ae@yeni solid => key: Ctrl+Y", "Ae@katmanı çoğaltsana => key: Ctrl+D",
            "Ps@arka plan sil => - => key: Ctrl+D ; menu: Seç > Özne | Select > Subject ; menu: Katman > Katman Maskesi > Seçimi Göster | Layer > Layer Mask > Reveal Selection", "Ps@arkaplanı sil => act",
            "Ps@arka planı silsene => act", "Ps@özne seç => -", "Ps@yeni bir katman ekle => act", "Yt@on saniye ileri sar => key: L", "Yt@10 saniye geri al => key: J", "Yt@altyazı aç => key: C", "Yt@alt yazıyı aç => key: C",
            "Yt@alt yazıları kapat => key: C", "Yt@videoyu hızlandır => key: Shift+.", "Yt@videoyu yavaşlat => key: Shift+,", "Yt@normal hıza dön => -", "Yt@tam ekrandan çık => key: Esc",
            "kanka indirme bitince bi haber ver ya => watch: download", "hocam render bitince bilgisayarı uyku moduna alır mısın lütfen => watch: render | bilgisayarı uyku moduna alır mısın",
            "canım süzül her sabah 9'da Chrome'u açar mısın => later: 2026-03-05 09:00 day | Chrome'u açar mısın", "ya şu resimdeki yazıyı kopyalasana => picture", "bi zahmet ekranı kilitle => system: lock",
            "hadi beni izle öğren => learn", "süzül beni izle öğren => learn", "süzül render bitince haber ver => watch: render", "süzül buradan kes => -", "Pr@süzül buradan kes => key: Ctrl+K",
            "Pr@hadi buradan kes bakalım => key: Ctrl+K", "tamam şimdi ekranı kilitle => system: lock", "bu ekrandaki yazıyı kopyala => picture", "şu görseldeki yazıyı metne çevir => picture", "ekrandaki kodu kopyala => picture",
            "yazıyı büyüt => key: ctrl++", "yazıyı küçült => key: ctrl+-", "yazıyı oku => -", "bunu oku => -", "render'ı başlat ve bitince haber ver => -", "bu bitince Chrome'u kapat => watch: window | Chrome'u kapat",
            "indirme bitince haber ver lütfen => watch: download", "indirme bitince lütfen haber ver => watch: download", "film indikten sonra haber ver => watch: download", "render bittiği an haber ver => watch: render",
            "render tamam olunca haber ver => watch: render", "yüzde 90'a gelince haber ver => watch: 90%", "Blender bitince haber ver => watch: Blender", "Chrome kapanınca haber ver => watch: closed Chrome",
            "kurulum tamamlanınca söyle => watch: window", "yedekleme bitince haber ver => watch: window", "bu bitince ekranı kilitle => watch: window | ekranı kilitle",
            "render bitince sesi yüzde 50 yap => watch: render | sesi yüzde 50 yap", "indirme bitince müziği durdur => watch: download | müziği durdur", "kopyalama bitince Spotify'ı kapat => watch: copy | Spotify'ı kapat",
            "indirme bitince hatırlat bana => watch: download", "her akşam 7'de parlaklığı yüzde 30 yap => later: 2026-03-04 19:00 day | parlaklığı yüzde 30 yap",
            "her gün 18'de Outlook'u kapat => later: 2026-03-04 18:00 day | Outlook'u kapat", "her cuma 17'de Spotify'ı aç => later: 2026-03-06 17:00 week | Spotify'ı aç",
            "hafta içi her gün 9'da Chrome'u aç => later: 2026-03-05 09:00 workday | Chrome'u aç", "yarın öğlen Spotify'ı aç => later: 2026-03-05 12:00 | Spotify'ı aç",
            "öğleden sonra 3'te müziği durdur => later: 2026-03-04 15:00 | müziği durdur", "gece yarısı bilgisayarı uyku moduna al => later: 2026-03-05 00:00 | bilgisayarı uyku moduna al",
            "15 dakika sonra bilgisayarı kilitle => later: 900 seconds | bilgisayarı kilitle", "saat 22'de ekranı kapat => later: 2026-03-04 22:00 | ekranı kapat",
            "45 dakika sonra Chrome'u kapat => later: 2700 seconds | Chrome'u kapat", "yarım saat sonra müzik çal => later: 1800 seconds | müzik çal", "iki saat sonra sesi yüzde 20 yap => later: 7200 seconds | sesi yüzde 20 yap",
            "20 dakika sonra YouTube'u aç => later: 1200 seconds | YouTube'u aç", "akşam 9'da Netflix'i aç => later: 2026-03-04 21:00 | Netflix'i aç",
            "10 dakika sonra parlaklığı kıs ve sesi kıs => later: 600 seconds | parlaklığı kıs ve sesi kıs", "10 dakika sonra mola vermemi hatırlat => remind: 600 seconds | mola ver",
            "10 dakika sonra beni uyar => remind: 600 seconds", "bir saat sonra bilgisayarı kapatmamı hatırlat => remind: 3600 seconds | bilgisayarı kapat",
            "bilgisayarı 10 dakika sonra kilitle => later: 600 seconds | bilgisayarı kilitle", "ekranı kapatmamı hatırlat => timers", "çalışma modu dediğimde Word'ü aç ve parlaklığı yüzde 70 yap => routine",
            "akşam modu dediğimde parlaklığı kıs ve müzik çal => routine", "kapanış dediğimde bilgisayarı kilitle => routine", "render modu dediğimde Premiere'i aç => routine", "bunu her gün yap => -", "bunu her sabah yap => -",
            "bunu her sabah 9'da yap => -", "bunu yarın yap => -", "yarın devam ederiz => -", "bana yarını hatırlat => timers", "dikte et bunu => -", "şu kelimeyi düzelt => -", "bu kelimeyi sil => -", "bu yazıyı sil => -",
            "kelimeyi unut => -", "adımları göster => -", "adım adım anlat => -", "son adımı geri al => -", "bir adım geri al => key: ctrl+z", "ilk adımı sil => -", "izlemeye başla => -", "beni izlemeye başla => -",
            "beni dinle => -", "beni dinleme => -", "kaydı bitir => -", "Pr@bitince haber ver => watch: window", "Pr@bu bitince haber ver => watch: window",
            "Pr@render bitince bilgisayarı uyku moduna al => watch: render | bilgisayarı uyku moduna al", "Pr@dışa aktarma bitince Premiere'i kapat => watch: render | Premiere'i kapat", "Pr@10 dakika sonra kaydet => -",
            "Pr@her 10 dakikada bir kaydet => -", "Pr@her 10 dakikada bir kaydetmemi hatırlat => remind: every 600 seconds | kaydet", "Pr@buradan kesmemi hatırlat => timers", "Pr@beni izle, öğren => learn",
            "Pr@iş modu dediğimde Spotify'ı aç => routine", "Pr@ekran görüntüsü al => key: printscreen", "Pr@5'e bas => -", "Pr@kopyala => key: ctrl+c", "Pr@yapıştır => key: ctrl+v",
            "Pr@ondan önceki kopyaladığımı yapıştır => paste: previous", "Pr@kopyaladıklarımı göster => copies", "Pr@merhaba => say", "Pr@saat kaç => say", "Pr@bu klibi yavaşlat => -", "Pr@hızlandır => -", "Pr@ses ekle => -",
            "Pr@müzik ekle => -", "Pr@klibin rengini düzelt => -", "Pr@başını buraya kadar kırp => key: Q", "Pr@sonunu buraya kadar kırp => key: W", "Pr@çıkış noktası koy => key: O", "Pr@giriş noktası koy => key: I",
            "Pr@projeyi kaydet => key: Ctrl+S", "Pr@görüntüyü sığdır => key: Ctrl+Shift+0", "Ae@media encoder kuyruğuna ekle => key: Ctrl+Alt+M", "Ae@opaklığı aç => key: T", "Ae@ölçeği aç => key: S",
            "Ae@anahtar kareleri göster => key: U", "Ae@anahtar kareleri yumuşat => key: F9", "Ae@sesi kıs => key: volumedown x5", "Ae@geri al => key: ctrl+z", "Ps@seçimi kaldır => key: Ctrl+D", "Ps@kaydet => key: ctrl+s",
            "Ps@farklı kaydet => system: save-as", "Ps@ekrana sığdır => key: Ctrl+0", "Ps@silgi aracı => act", "Ps@kırpma aracı => act", "Ps@sesi aç => key: unmute ; key: volumeup x5", "Yt@geç => -", "Yt@reklamı geç => -",
            "Yt@videoyu kaydet => -", "Yt@videoyu indir => -", "Yt@indirme bitince haber ver => watch: download", "Yt@video indirmesi bitince haber ver => watch: download", "Yt@Tarkan aç => -",
            "Yt@YouTube'da Tarkan aç => open: https://www.youtube.com/results?search_query=Tarkan", "Yt@sekmeyi kapat => key: ctrl+w", "Yt@bu sekmeyi kapat => key: ctrl+w", "Yt@kedi yaz => type: kedi",
            "Ex@geri git => key: alt+left", "Ex@üst klasöre git => key: Alt+Up", "Ex@kopyala => key: ctrl+c", "Ex@yapıştır => key: ctrl+v", "Ex@adını değiştir => key: F2", "Wd@kaydet => key: ctrl+s", "Wd@geri al => key: ctrl+z",
            "Wd@yazdır => key: ctrl+p", "Wd@bunu kopyala => key: ctrl+c", "Wd@merhaba yaz => type: merhaba", "Wd@resimdeki yazıyı kopyala => picture", "Me@kuyruğu durdur => menu: File > Stop Queue",
            "Me@sesi kıs => key: volumedown x5", "indirme bitince haber ver bana => watch: download", "render bitince lütfen bana haber ver => watch: render"
        };
    }
}
