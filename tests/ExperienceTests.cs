// How it feels for somebody who speaks Turkish: several hundred sentences as people say them, questions that can be answered, reminders that stay to be read.
// "say": Süzül answers itself. "act": it does something of its own. "-": Claude gets the sentence.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Threading;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public static class ExperienceTests
    {
        static readonly string[] apps = "Google Chrome|Not Defteri|Hesap Makinesi|Ayarlar|Dosya Gezgini|Spotify|Word|Excel|PowerPoint|WhatsApp|Discord|Steam|Paint|Takvim|Saat|Kamera|VLC media player|Visual Studio Code|Outlook|Microsoft Edge|Görev Yöneticisi".Split('|');
        static readonly DateTime now = new DateTime(2026, 3, 4, 14, 5, 0); static Helpers shared;

        static IntentContext Context(InputSource source, DateTime at)
        {
            var c = new IntentContext { Source = source, Now = at }; foreach (var x in apps) c.Apps.Add(new AppEntry { Name = x, Id = x }); c.WindowNames = delegate { return new List<string> { "Chrome", "Not Defteri", "Spotify", "WhatsApp" }; };
            c.Elements = delegate { return "Kaydet:button|Gönder:button|Ara:edit|Sepete ekle:button|Yorumlar:tab|Beğen:button|Abone ol:button|Oynat:button".Split('|').Select(delegate(string n) { var p = n.Split(':'); return new UiElement { Name = p[0], Norm = TextTools.Norm(p[0]), Kind = p[1], Bounds = new Rect(10, 10 + p[0].Length * 40, 60, 20) }; }).ToList(); }; return c;
        }
        static Helpers Fresh() { return new Helpers(Path.Combine(Settings.Home, "experience", Guid.NewGuid().ToString("N").Substring(0, 8))); }

        /// <summary>What becomes of a sentence that comes out of the blue.</summary>
        public static string Outcome(string words, InputSource source)
        {
            if (shared == null) shared = Fresh(); var c = Context(source, now); var r = new Intents(shared).Resolve(words, c);
            return r.Plan != null ? r.Plan.Replace("\n", " ; ") : r.Reply != null ? "say" : r.Act != null ? shared.Timers.Step(Word.Read(words), words, c) ?? "act" : r.Instead != null ? "instead" : "-";
        }

        public static void Run(Check c)
        {
            string language = Settings.Current.Language; Settings.Current.Language = "tr";
            try { Everyday(c); Talk(c); Waiting(c); Again(c); Notices(c); Look(c); } finally { Settings.Current.Language = language; if (shared != null) shared.Dispose(); shared = null; }
        }

        static void Everyday(Check c)
        {
            c.That(sentences.Length >= 300, "enough sentences: " + sentences.Length);
            foreach (var row in sentences)
            {
                int i = row.LastIndexOf(" => ", StringComparison.Ordinal); string words = row.Substring(0, i), want = row.Substring(i + 4); c.Equal(want, Outcome(words, InputSource.Typed), "\"" + words + "\"");
                string heard = Outcome(words, InputSource.Voice); c.That(heard == want || heard == "-" || want == "-", "\"" + words + "\" heard means nothing else: " + heard);
            }
        }

        /// <summary>One conversation; the clock stands still unless it is moved.</summary>
        sealed class Chat : IDisposable
        {
            public DateTime Utc = new DateTime(2026, 3, 4, 11, 5, 0, DateTimeKind.Utc); long ms = 1000000; readonly TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time"); public readonly Helpers H; readonly Intents intents; public readonly List<string> Rang = new List<string>();
            public Chat()
            {
                string home = Path.Combine(Settings.Home, "experience", Guid.NewGuid().ToString("N").Substring(0, 8)); H = new Helpers(new Timers(Path.Combine(home, "t.json"), delegate { return Utc; }, zone), new Routines(Path.Combine(home, "r.json")), new FileFinder(), new FollowUps());
                H.Timers.Clock = H.Follow.Clock = H.Files.Clock = delegate { return ms; }; H.Follow.Loudness = delegate { return 50; }; H.Timers.Due += delegate(string s, bool late) { Rang.Add(s); }; intents = new Intents(H);
            }
            public string Say(string words) { var r = intents.Resolve(words, Context(InputSource.Typed, TimeZoneInfo.ConvertTimeFromUtc(Utc, zone))); if (r.Act != null) r = r.Act(new ActContext { Ask = delegate { return true; } }) ?? new IntentResult(); return r.Plan != null ? r.Plan.Replace("\n", " ; ") : r.Reply ?? "-"; }
            public void Ran(string plan) { intents.Starting(plan, true); intents.Ended(true); }
            public void Pass(double minutes) { Utc = Utc.AddMinutes(minutes); ms += (long)(minutes * 60000); H.Timers.Check(); }
            public void Dispose() { H.Dispose(); }
        }

        static void Talk(Check c)
        {
            using (var t = new Chat())
            {
                c.That(!t.Say("ne yapıyorsun").Contains("•"), "a greeting is no request for a manual"); c.That(t.Say("iyiyim sen nasılsın").StartsWith("Ben de iyiyim"), "it does not ask back what was just answered"); c.That(t.Say("Selaaam") != "-" && t.Say("merhabaa") != "-" && t.Say("naberrr") != "-", "letters drawn out"); c.Equal("-", t.Say("saat"), "a word with two equal letters stays");
                c.Equal("Tamam.", t.Say("boşver"), "nothing is wanted any more"); c.Equal("-", t.Say("tamam"), "that may be an answer for Claude"); c.Equal("-", t.Say("hayır"), "and that");
            }
            foreach (var s in "vazgeçtim|iptal|iptal et|boşver|boş ver|gerek yok|tamam yeter|never mind|cancel that".Split('|')) c.Equal(FollowUp.No, Correction.Of(s), "stops what runs: " + s); foreach (var s in "alarmı iptal et|yeterli mi|bırak onu oraya|gerek yok dedi".Split('|')) c.That(Correction.Of(s) != FollowUp.No, "is more than a stop: " + s);
            c.That(Selection.IsMeant("bu ne demek") && Selection.IsMeant("bu ne diyor") && !Selection.IsMeant("bu ne") && !Selection.IsMeant("bu film ne zaman çıktı"), "what does this mean: the selected text"); c.That(Dictation.IsStart("dikte et") && Dictation.IsStart("diktasyon başlat") && !Dictation.IsStart("dikte ettiği yazı"), "other words for dictation");
        }

        /// <summary>A question of Süzül can be answered in one word, and only for a minute.</summary>
        static void Waiting(Check c)
        {
            Action<string, string, string> ask = delegate(string first, string answer, string want) { using (var t = new Chat()) { string q = t.Say(first); c.That(q.IndexOf('?') > 0 && t.H.Timers.All().Count == 0, "asks: " + first + ": " + q); c.Equal(want, t.Say(answer), first + " / " + answer); } };
            ask("çöpü atmayı unutturma", "akşam 8'de", "Hatırlatacağım: çöpü at · bugün 20:00"); ask("annemi aramamı hatırlat", "10 dakika", "Hatırlatacağım: annemi ara · bugün 14:15"); ask("toplantıyı hatırlat", "yarım saat sonra", "Hatırlatacağım: toplantı · bugün 14:35"); ask("doktoru aramamı hatırlat", "yarın sabah 9", "Hatırlatacağım: doktoru ara · yarın 09:00"); ask("bugün faturayı hatırlat", "17'de", "Hatırlatacağım: fatura · bugün 17:00");
            ask("alarm kur", "7'ye", "Alarm kuruldu: yarın 07:00"); ask("zamanlayıcı kur", "5 dakika", "Zamanlayıcı başladı: 5 dakika · bitiş bugün 14:10"); ask("remind me to call mom", "in 10 minutes", "Hatırlatacağım: call mom · bugün 14:15"); ask("set an alarm", "7", "Alarm kuruldu: yarın 07:00"); ask("start a timer", "5 minutes", "Zamanlayıcı başladı: 5 dakika · bitiş bugün 14:10"); ask("çöpü atmamı hatırlat", "boşver", "Tamam."); ask("çöpü atmamı hatırlat", "Chrome'u aç", "open: Google Chrome"); ask("çöpü atmamı hatırlat", "bana fıkra anlat", "-");
            using (var t = new Chat()) { t.Say("çöpü atmamı hatırlat"); t.Pass(2); c.Equal("-", t.Say("akşam 8'de"), "a late answer is a sentence of its own"); } using (var t = new Chat()) { c.Equal("-", t.Say("akşam 8'de"), "nobody asked"); t.Say("çöpü atmamı hatırlat"); t.Say("akşam 8'de"); c.Equal("-", t.Say("akşam 9'da"), "answered once"); c.Equal(1, t.H.Timers.All().Count, "one reminder"); }
            using (var t = new Chat())
            {
                t.Say("yarın 7'ye alarm kur"); t.Say("10 dakikaya zamanlayıcı kur"); c.Equal("İptal edildi: 10 dakika", t.Say("vazgeçtim"), "takes back the last one, no matter how many there are"); t.Say("geri al"); t.Say("20 dakikaya zamanlayıcı kur");
                c.Equal("İptal edildi: alarm", t.Say("alarmı iptal et"), "the only alarm among other things"); c.That(t.Say("zamanlayıcıyı iptal et").StartsWith("Hangisi?"), "two timers: which one"); c.Equal(2, t.H.Timers.All().Count, "both are left");
            }
            using (var t = new Chat())
            {
                c.Equal("Tamam, her 2 saatte bir: su iç", t.Say("iki saatte bir su içmemi hatırlat"), "again and again"); c.Equal("Tamam, her saat: kalk", t.Say("her saat başı kalkmamı hatırlat"), "every hour"); t.Pass(61); c.Equal("Hatırlatma: kalk", string.Join("|", t.Rang.ToArray()), "the first"); t.Pass(60); c.Equal(2, t.Rang.Count, "both at one moment are one message"); c.That(t.Rang[1].Contains("su iç") && t.Rang[1].Contains("kalk"), "with both in it: " + t.Rang[1]);
                t.Pass(60 * 24 * 3); c.Equal(3, t.Rang.Count, "after three days asleep it comes once, not seventy times"); c.Equal(2, t.H.Timers.All().Count, "and goes on"); t.H.Timers.All().ForEach(delegate(TimerItem i) { c.That(i.Due > t.Utc && i.Due <= t.Utc.AddHours(2), "next one: " + i.Due); });
                c.Equal("Tamam, her 45 dakikada bir: mola ver", t.H.Timers.Remind("every 45 minutes | mola ver"), "the step of a plan"); bool bad = false; try { t.H.Timers.Remind("every 5 seconds | x"); } catch (PlanException) { bad = true; } c.That(bad, "nobody is told something every five seconds");
            }
            string file = Path.Combine(Settings.Home, "experience", "every.json"); using (var a = new Timers(file)) a.Add("reminder", "su iç", 7200, null, "every"); using (var a = new Timers(file)) c.Equal("every", a.All()[0].Repeat, "repeats after a restart as well");
        }

        static void Again(Check c)
        {
            Action<string, string, string> after = delegate(string plan, string words, string want) { using (var t = new Chat()) { t.Ran(plan); c.Equal(want, t.Say(words), plan + " / " + words); } };
            after("key: volumeup x5", "biraz daha kıs", "key: volumedown x2"); after("key: volumedown x5", "bir tık daha aç", "key: volumeup x2"); after("key: volumeup x5", "çok oldu", "key: volumedown x2"); after("scroll: down 5", "biraz daha aşağı", "scroll: down 2"); after("scroll: down 5", "biraz daha yukarı", "scroll: up 2"); after("close: Spotify", "geri aç", "open: Spotify"); after("open: Spotify", "geri aç", "-"); after("open: Spotify", "biraz daha aç", "-"); after("key: ctrl+s", "çok oldu", "-");
        }

        sealed class Shell : IShell, IAnnouncer
        {
            public readonly List<string> Log = new List<string>(); void Add(string s) { lock (Log) Log.Add(s); } public string All { get { lock (Log) return string.Join("|", Log.ToArray()); } }
            public void Status(StatusKind kind, string text) { } public void Partial(string words) { } public void Level(double level) { } public void Brain(bool connected) { } public void Activity(string step) { } public bool Confirm(string question, Func<bool> cancelled) { return false; } public void Answer(string text, Rect? about) { Add("answer: " + text); } public void Announce(string text) { Add("notice: " + text); }
        }
        sealed class Mute : ISpeaker { public void Say(string text) { } public void Stop() { } }
        sealed class NoHands : IHands { public List<AppEntry> Apps { get { return new List<AppEntry>(); } } public PlanResult Run(string plan, PlanContext context) { return new PlanResult { Ok = true }; } }
        sealed class NoEyes : IEyes { public IntPtr Target { get; set; } public CaptureInfo LastCapture { get { return null; } } public List<UiElement> List(bool includeText) { return new List<UiElement>(); } public UiElement Find(string name, bool editOnly, int timeoutMs, Func<bool> cancelled) { return null; } public string Describe() { return ""; } public byte[] Capture(int maxEdge) { return null; } public List<IntPtr> Windows(string programName) { return new List<IntPtr>(); } public List<string> OpenWindowNames() { return new List<string>(); } public bool IsUsable(IntPtr window) { return false; } }

#if !MAC
        /// <summary>What comes by itself stays long enough for somebody who was looking elsewhere.</summary>
        static void Notices(Check c)
        {
            var shell = new Shell(); using (var a = new Assistant(new NoEyes(), new NoHands(), new Intents(), new PlanMemory(Path.Combine(Settings.Home, "experience", "m.json")), shell, new Mute()) { Foreground = delegate { return IntPtr.Zero; }, ProgramOf = delegate { return ""; } })
            {
                a.Announce("Süre doldu: çay"); var told = System.Diagnostics.Stopwatch.StartNew(); while (shell.All.Length == 0 && told.ElapsedMilliseconds < 5000) Thread.Sleep(1); c.Equal("notice: Süre doldu: çay", shell.All, "a timer is a notice"); a.Submit("merhaba", InputSource.Typed); var w = System.Diagnostics.Stopwatch.StartNew(); while (!shell.All.Contains("answer: ") && w.ElapsedMilliseconds < 5000) Thread.Sleep(2); c.That(shell.All.Contains("|answer: "), "a reply is an answer: " + shell.All);
            }
            UiNative.PretendMonitors = delegate { return new List<UiMonitor> { new UiMonitor { Device = "X", Bounds = new Rect(-20000, -20000, 1920, 1080), Work = new Rect(-20000, -20000, 1920, 1032), Scale = 1, Primary = true } }; };
            try
            {
                using (var card = new AnswerCard { Front = delegate { return IntPtr.Zero; } })
                {
                    card.Announce("Süre doldu: çay"); Pump(delegate { return !card.ScreenRect.IsEmpty; }); c.That(card.Clock.Left > AnswerText.NoticeMs - 5000, "a reminder stays a minute: " + card.Clock.Left); card.Answer("Merhaba! Ne yapalım?", null); Pump(delegate { return card.View.Page.Plain.StartsWith("Merhaba"); }); c.That(card.Clock.Left < 10000, "the next answer only as long as it takes to read: " + card.Clock.Left);
                }
            }
            finally { UiNative.PretendMonitors = null; }
        }
#else
        static void Notices(Check c) { }
#endif
#if !MAC
        static void Pump(Func<bool> done) { var w = System.Diagnostics.Stopwatch.StartNew(); while (!done() && w.ElapsedMilliseconds < 8000) { var f = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { f.Continue = false; })); Dispatcher.PushFrame(f); Thread.Sleep(1); } }
#endif

        static void Look(Check c)
        {
            c.Equal("Kurulu olanlar…", AnswerText.Echo("Kurulu olanlar:\n1. çay"), "no colon before the dots in the bar"); c.Equal("Selam!", AnswerText.Echo("Selam! Ne yapalım?"), "a whole sentence has none");
            foreach (var n in new[] { 20, 80, 230, 500, 1500 }) { double perSecond = n / (AnswerText.StayMs(n) / 1000.0); c.That(perSecond < 17, "time to read " + n + " letters: " + AnswerText.StayMs(n) + " ms"); }
            c.That(Routines.Steps("window: desktop\ntarget: Chrome\nwindow: left").SequenceEqual(new[] { "Bütün pencereleri küçült", "Sola yasla: Chrome" }), "a routine says what it will do");
        }

        static readonly string[] sentences = {
            "merhabaa => say", "selam canım => say", "merhaba süzül nasıl gidiyor => say", "naber nasılsın => say", "ne yapıyorsun => say", "napıyorsun => say", "iyidir senden naber => say", "iyi, sen => -", "iyi akşamlar süzül => say",
            "günaydın dostum => say", "hayırlı sabahlar => say", "hayırlı geceler => say", "kolay gelsin => say", "çok sağ ol canım => say", "tamam teşekkürler => say", "teşekkürler süzül harikasın => say", "süper oldu => say",
            "aferin lan => say", "seni seviyorum => -", "kaç yaşındasın => -", "sen gerçek misin => -", "beni duyabiliyor musun => say", "sesimi duyuyor musun => say", "bana yardım et => say", "yardım eder misin => say",
            "yardıma ihtiyacım var => say", "ne yapabiliyorsun => say", "neler biliyorsun => say", "seninle ne yapabilirim => say", "canım sıkılıyor => -", "bir şey soracağım => -", "hoşçakal süzül => say", "iyi uykular => say",
            "yatıyorum ben iyi geceler => say", "bana bir fıkra anlat => -", "saat kaç => say", "saat kaç oldu => say", "bugün ayın kaçı => say", "bugün günlerden ne => say",
            "hava nasıl => open: https://www.google.com/search?q=hava%20durumu", "bugün hava nasıl olacak => open: https://www.google.com/search?q=bug%C3%BCn%20hava%20durumu",
            "İstanbul'da hava nasıl => open: https://www.google.com/search?q=%C4%B0stanbul%20hava%20durumu", "45 çarpı 12 => say", "yüzde 18 kdv 2500 lira => -", "2500'ün yüzde 20'si kaç => say", "150 dolar kaç tl => -",
            "12 artı 7 bölü 2 kaç eder => say", "10 dakika sonra beni uyar => remind: 600 seconds", "çay için 5 dakika kur => remind: 300 seconds | çay", "beş dakikalık zamanlayıcı başlat => remind: 300 seconds",
            "15 dakikaya alarm kur => remind: 900 seconds", "20 dakika sonra fırını kapatmamı hatırlatır mısın => remind: 1200 seconds | fırını kapat",
            "bana yarım saat sonra çamaşırları asmamı hatırlat => remind: 1800 seconds | çamaşırları as", "akşam 6'da spora gitmemi hatırlat => remind: 2026-03-04 18:00 | spora git",
            "yarın sabah 8 buçukta doktoru aramamı hatırlat => remind: 2026-03-05 08:30 | doktoru ara", "saat 17:45'te toplantım var hatırlat => remind: 2026-03-04 17:45 | toplantım var",
            "bir saat sonra toplantı var hatırlat bana => remind: 3600 seconds | toplantı var", "yarın öğlen Ali'yi aramayı unutturma => remind: 2026-03-05 12:00 | Ali'yi ara", "çöpü atmayı unutturma => act",
            "cuma akşamı pazar alışverişini hatırlat => remind: 2026-03-06 19:00 | pazar alışverişi", "haftaya salı saat 11'de diş randevumu hatırlat => remind: 2026-03-10 11:00 | diş randevum",
            "her akşam 10'da ilacımı içmemi hatırlat => remind: 2026-03-04 22:00 day | ilacımı iç", "her pazar annemi aramamı hatırlat => remind: 2026-03-08 09:00 week | annemi ara",
            "iki saatte bir su içmemi hatırlat => remind: every 7200 seconds | su iç", "sabah 6'da kaldır beni => remind: 2026-03-05 06:00", "beni yarım saat sonra uyandır => remind: 1800 seconds", "3 dakika tut => remind: 180 seconds",
            "kronometre başlat => -", "süre tut => -", "zamanlayıcı kaç dakika kaldı => act", "ne kadar kaldı => -", "alarmı iptal et => act", "bütün alarmları sil => act", "çay zamanlayıcısını iptal et => say", "5 dakika ertele => -",
            "hatırlatıcılarım neler => act", "bugün ne hatırlatacaktın => -", "alarmlarımı göster => act", "2 saat 15 dakika sonra maçı hatırlat => remind: 8100 seconds | maç", "maç başlayınca haber ver => -",
            "yarın hatırlat => remind: 2026-03-05 09:00", "bana hatırlat => -", "bir dakika => -", "45 saniye say => remind: 45 seconds", "gece 11'de bilgisayarı kapatmamı hatırlat => remind: 2026-03-04 23:00 | bilgisayarı kapat",
            "23.30'da yatmamı söyle => remind: 2026-03-04 23:30 | yat", "ders için 40 dakikalık bir sayaç => -", "oyun modu dediğimde Discord ve Steam'i aç => act", "oyun modu => -", "oyun modunu aç => -", "oyun moduna geç => -",
            "oyun modunu başlat => -", "film gecesi dediğim zaman sesi yüzde 70 yap ve Netflix'i aç => act", "film gecesi => -", "çalışma vakti deyince Word'ü aç ve sesi kapat => act", "çalışma vakti => -",
            "sabah rutini: Outlook'u aç, takvimi aç => act", "sabah rutini => -", "rutinlerimi göster => act", "oyun modunu sil => -", "geri al => key: ctrl+z", "ben kahve molası dersem sesi kapat ve bütün pencereleri küçült => act",
            "kahve molası => -", "rutinler => act", "oyun modu ne yapıyor => -", "hangi komutları öğrettim sana => -", "hatırlat bana => -", "akşam 8'de => -", "annemi aramayı unutturma => act", "10 dakika => -", "alarm kur => act",
            "7'ye => -", "zamanlayıcı kur => act", "5 dakika => -", "toplantıyı hatırlat => act", "yarım saat sonra => -", "doktoru aramamı hatırlat => act", "yarın sabah 9 => -", "bugün faturayı hatırlat => act", "17'de => -",
            "çöpü atmamı hatırlat => act", "boşver => say", "Chrome'u aç => open: Google Chrome", "beni kaldır => -", "her saat başı kalkmamı hatırlat => remind: every 3600 seconds | kalk",
            "45 dakikada bir mola vermemi hatırlat => remind: every 2700 seconds | mola ver", "her 2 günde bir çiçekleri sulamamı hatırlat => remind: every 172800 seconds | çiçekleri sula",
            "yarım saatte bir gözlerimi dinlendirmemi hatırlat => remind: every 1800 seconds | gözlerimi dinlendir", "hatırlatmalarım neler => act", "hepsini iptal et => -", "remind me to call mom => act", "in 10 minutes => -",
            "remind me every 2 hours to drink water => remind: every 7200 seconds | drink water", "remind me every hour to stand up => remind: every 3600 seconds | stand up", "merhabaaa => say", "selaaam => say", "naberr => say",
            "iyiyim sen nasılsın => say", "tamam => -", "süper => say", "boş ver => say", "vazgeçtim => say", "neyse => say", "gerek yok => say", "hayır => -", "biraz daha kıs => -", "çok oldu => -", "biraz daha aşağı => -",
            "biraz daha yukarı => -", "geri aç => -", "hep üstte kalsın => window: on-top", "bu pencere hep üstte kalsın => window: on-top", "her zaman üstte olmasın => window: normal",
            "Chrome ve Not Defteri yan yana olsun => arrange: Chrome | Not Defteri", "indirdiğim pdf'i aç => act", "en son indirdiğim şeyi aç => act", "dün indirdiğim dosya nerede => act", "fatura adlı dosya nerede => act",
            "Kaydet nerede => point: Kaydet | Burada", "anahtarlarım nerede => -", "dikte et => -", "bu ne demek => -", "Chrome'u ekranın soluna al => target: Chrome ; window: left",
            "Chrome'u sağ tarafa koy => target: Chrome ; window: right", "WhatsApp'ı sağa yasla => target: WhatsApp ; window: right", "spotify'ı sol tarafa at => target: Spotify ; window: left",
            "Not Defteri'ni sola, Chrome'u sağa koy => target: Not Defteri ; window: left ; target: Chrome ; window: right", "Chrome ile WhatsApp'ı yan yana aç => arrange: Chrome | WhatsApp", "ekranı ikiye böl Chrome ve WhatsApp => -",
            "pencereyi sola yasla => window: left", "bu pencereyi sağ yarıya al => window: right", "bunu öbür ekrana gönder => window: next-screen", "pencereyi diğer monitöre taşı => window: next-screen",
            "Chrome'u ikinci ekrana at => target: Chrome ; window: next-screen", "Spotify hep üstte dursun => -", "tüm pencereleri küçült => window: desktop", "hepsini küçült => -", "masaüstünü göster => window: desktop",
            "pencereleri geri getir => window: all", "bütün pencereleri kapat => -", "pencereyi eski haline getir => window: restore", "bunu küçült => -", "bunu büyüt => -", "WhatsApp'ı tam ekran yap => target: WhatsApp ; window: maximize",
            "Spotify'ı öne getir => target: Spotify ; window: front", "Spotify'a geç => target: Spotify ; window: front", "pencereyi ortala => -", "pencereyi biraz küçült => -", "ekranı kilitle => system: lock", "bilgisayarı kapat => -",
            "bilgisayarı yeniden başlat => -", "bilgisayarı uyku moduna al => system: sleep", "son indirdiğim dosyayı aç => act", "bugün indirdiğim faturayı aç => -", "fatura pdf'ini aç => act", "özgeçmişimi aç => -", "cv'mi bul => -",
            "cv adlı dosyayı aç => act", "masaüstündeki rapor dosyasını aç => act", "geçen hafta yazdığım word belgesini aç => -", "son ekran görüntümü aç => act", "son çektiğim fotoğrafı aç => -", "kira sözleşmesini bul => -",
            "tatil fotoğraflarını göster => -", "indirilenler klasörünü aç => -", "belgeleri aç => -", "son açtığım dosyayı aç => act", "bütçe tablosunu aç => -", "ödev sunumunu aç => act", "ödev.docx dosyasını aç => act", "biraz daha => -",
            "biraz daha aç => -", "az daha => -", "devam et => -", "yukarı => scroll: up 5", "eski haline getir => -", "boşver geri al => -", "bir daha => -", "bir öncekine dön => -", "tekrar et => -", "kapat onu => -", "kapat => -",
            "sesi kıs => key: volumedown x5", "sesi biraz kıs => key: volumedown x2", "ses çok yüksek => -", "sesi yarıya indir => act", "sesi fulle => key: volume 100", "sesi sonuna kadar aç => key: volume 100",
            "sesi %30 yap => key: volume 30", "ses kapansın => -", "sessize al => key: mute", "sesi geri aç => key: unmute", "müziği durdur => key: pause", "müzik çal => key: play", "şarkıyı değiştir => key: next", "sonraki şarkı => key: next",
            "önceki şarkıya dön => key: previous", "bir sonraki şarkıya geç => key: next", "videoyu durdur => key: pause", "videoyu devam ettir => key: play", "10 saniye ileri sar => -", "parlaklığı artır => system: brightness up", "ekran parlaklığını kıs => system: brightness down",
            "wifi'yi kapat => -", "bluetooth'u aç => -", "karanlık moda geç => -", "YouTube'u aç => open: https://www.youtube.com", "YouTube'da Tarkan aç => open: https://www.youtube.com/results?search_query=Tarkan",
            "YouTube'da son dakika haberleri ara => open: https://www.youtube.com/results?search_query=son%20dakika%20haberleri", "Google'da en yakın eczane ara => open: https://www.google.com/search?q=en%20yak%C4%B1n%20eczane",
            "en yakın eczaneyi bul => -", "hava durumunu aç => open: https://www.google.com/search?q=hava%20durumu", "Trendyol'a gir => open: https://www.trendyol.com", "instagramı aç => open: https://www.instagram.com",
            "WhatsApp'tan Ayşe'ye geliyorum yaz => -", "Ayşe'ye mesaj at => -", "Not Defteri'ni aç ve alışveriş listesi yaz => -", "yeni sekme aç => key: ctrl+t", "sekmeyi kapat => key: ctrl+w",
            "kapattığım sekmeyi geri aç => key: ctrl+shift+t", "sayfayı yenile => key: f5", "aşağı in => scroll: down 5", "en üste çık => key: ctrl+home", "biraz aşağı kaydır => scroll: down 2", "yakınlaştır => key: ctrl++",
            "yazıyı büyüt => key: ctrl++", "kopyala => key: ctrl+c", "yapıştır => key: ctrl+v", "hepsini seç => key: ctrl+a", "kaydet => key: ctrl+s", "farklı kaydet => system: save-as", "ekran görüntüsü al => key: printscreen",
            "ekranın fotoğrafını çek => key: printscreen", "Kaydet'e bas => click: Kaydet", "sepete ekle => -", "sepete ekleye tıkla => click: Sepete ekle", "gönder => -", "gönder tuşuna bas => click: Gönder", "yorumlara bak => -",
            "abone ol => -", "beğen => -", "oynat => -", "oynata bas => click: Oynat", "hesap makinesini aç => open: Hesap Makinesi", "krom aç => open: Google Chrome", "Chrome'u kapat => close: Chrome", "Spotify'ı kapat => close: Spotify",
            "Spotify'ı aç ve sesi kıs => open: Spotify ; key: volumedown x5", "Chrome'u aç sonra trendyola gir => open: Google Chrome ; open: https://www.trendyol.com", "Word'ü aç, yeni belge oluştur => -",
            "görev yöneticisini aç => open: Görev Yöneticisi", "kamera izinlerini aç => -", "ayarları aç => open: Ayarlar", "duvar kağıdını değiştir => -", "ekran ölçeği nerede => -", "yazıcı ayarlarını aç => open: ms-settings:printers",
            "numaraları göster => numbers: show", "numaralandır => -", "sayıları göster => numbers: show", "numaraları kaldır => numbers: hide", "düğmelere numara ver => -", "dikte başlat => dictation: start", "söylediklerimi yaz => -",
            "yazmaya başla => -", "diktasyon başlat => -", "dikteyi kapat => dictation: stop", "bunu düzelt => -", "bunu İngilizceye çevir => -", "şunu özetle => -", "bu yazıyı daha kibar yaz => -", "seçtiğim yeri çevir => -",
            "bu cümleyi kısalt => -", "İngilizceye çevir => -", "bu kelime ne demek => -", "bunu açıkla => -", "bunu kopyala => key: ctrl+c", "bunu sil => -", "bunu oku => -", "bunu sesli oku => -", "yazım hatalarını düzelt => -",
            "bu maile cevap yaz => -", "bunu aç => -", "bu sayfayı özetle => -", "bu ekranda ne var => -", "bu hatayı açıkla => -", "panodakini yapıştır => key: ctrl+v", "kopyaladığımı özetle => -", "hayır sağdaki => -",
            "yok öyle değil => -", "hayır Chrome'da => -", "yanlış pencere => -", "o değil diğeri => -", "bir de sesi kıs => -", "bir de Spotify'ı aç => -", "ayrıca yeni sekme aç => -", "yanlış oldu => -", "yanlış => -", "dur => -",
            "dur dur => -", "tamam yeter => -", "iptal => -", "sus => -", "kapa çeneni => -", "bekle => -", "sen bilirsin => -", "evet => -", "olmadı => -", "bir daha dene => -", "bana fotosentezi anlat => -",
            "Türkiye'nin başkenti neresi => -", "bu film güzel mi => -", "bana kısa bir hikaye yaz => -", "yarın toplantım var ne giysem => -", "matematik sınavına nasıl çalışmalıyım => -",
            "Chrome'u aç ve 25 dakikalık zamanlayıcı kur => open: Google Chrome ; remind: 1500 seconds", "müziği kapat ve yarım saat sonra beni uyandır => key: pause ; remind: 1800 seconds",
            "Spotify'ı aç sola yasla => open: Spotify ; window: left", "Word'ü aç sağa yasla ve sesi kıs => open: Word ; window: right ; key: volumedown x5", "Chrome'u kapatır mısın => close: Chrome",
            "Chrome'u kapatabilir misin lütfen => close: Chrome", "şu müziği biraz kıs => -", "sesi azıcık açsana => key: volumeup x2", "ya sesi kıs biraz => key: volumedown x2", "kanka chrome aç => open: Google Chrome",
            "hadi YouTube'u aç => open: https://www.youtube.com", "bir saniye => -", "abi sesi kapat ya => key: mute", "Spotify'ı açıp sesi yüzde 20 yap => open: Spotify ; key: volume 20", "haberleri aç => -",
            "bana Chrome'u aç => open: Google Chrome", "Süzül Chrome'u aç => open: Google Chrome", "şimdi Not Defteri'ni aç => open: Not Defteri", "ekranı büyüt => -", "sayfanın en altına in => key: ctrl+end", "arka plana at => -",
            "alta al => -", "Chrome'u alta al => -", "simge durumuna küçült => window: minimize", "tam ekran yap => key: f11", "tam ekrandan çık => -", "bir önceki sekmeye geç => key: ctrl+shift+tab", "üçüncü sekmeye geç => -",
            "yer imlerine ekle => -", "bu sekmeyi kapat => key: ctrl+w", "pencereyi kapat => key: alt+f4", "uygulamayı kapat => -", "indirilenleri aç => -", "yarın sabah 7'de alarm kur => remind: 2026-03-05 07:00",
            "yarım saate alarm kur => remind: 1800 seconds", "bir saate kadar hatırlat => remind: 3600 seconds", "öğleden sonra ilacımı hatırlat => remind: 2026-03-04 15:00 | ilacım",
            "bu akşam maçı hatırlat => remind: 2026-03-04 19:00 | maç", "ayın 20'sinde kirayı hatırlat => remind: 2026-03-20 09:00 | kira", "on beş dakika sonra yemeğe bak diye hatırlat => remind: 900 seconds | yemeğe bak",
            "yirmi dakikaya pizza zamanlayıcısı kur => remind: 1200 seconds | pizza", "hatırlatmayı iptal et => act", "zamanlayıcıyı durdur => act", "alarmı kapat => act", "open chrome => open: Google Chrome",
            "open spotify and set volume to 30 => open: Spotify ; key: volume 30", "snap chrome to the left => target: Chrome ; window: left", "set a timer for 5 minutes => remind: 300 seconds",
            "remind me tomorrow at 9 to call the bank => remind: 2026-03-05 09:00 | call the bank", "what time is it => say", "show numbers => numbers: show", "click 5 => -", "hello süzül => say", "thanks a lot => say", "never mind => say",
            "what's 15 percent of 240 => say", "undo => key: ctrl+z", "mute => key: mute", "play music => key: play", "next song => key: next", "open my last download => act", "where is my last download => act",
            "start dictation => dictation: start", "translate this to English => -", "write hello => type: hello", "turn the volume down a bit => key: volumedown x2", "bi tık daha kıs sesi => -", "sesi biraz daha aç => key: volumeup x2",
            "sesi biraz daha kıs => key: volumedown x2", "biraz daha ses aç => -", "sesi 10 yap => key: volume 10", "sesi on arttır => key: volumeup x5", "çok sesli => -", "kısar mısın şunu => -",
        };
    }
}
