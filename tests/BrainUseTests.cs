// The brains inside Süzül as somebody uses them: everyday commands with the many ways in which real models answer, switching by voice, and the bar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
#if !MAC
using System.Windows.Controls;
#endif

namespace Suzul
{
    public static class BrainUseTests { public static void Run(Check c) { DirectBrainTests.Use(c); } }

    public static partial class DirectBrainTests
    {
        internal static void Use(Check c)
        {
            string language = Settings.Current.Language; Settings.Current.Language = "tr"; Settings.Current.Memory = false;
            try { Everyday(c); Words(c); Given(c); Spending(c); OneRefusal(c); NamesTheBrain(c); StuckLesson(c);
#if !MAC
                Exception bad = null; var t = new Thread(delegate() { try { OnTheBar(c); } catch (Exception x) { bad = x; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); c.That(bad == null, "the bar: " + bad);
#endif
            }
            finally { Settings.Current.Language = language; Settings.Current.Memory = true; BrainChoice.Service = "claude"; }
        }

        // ---------------------------------------------------------------- sixty commands

        /// <summary>What was said, what the model answers (one entry for each round), and the plan that must have run at the end; "!" and the beginning of the last status when none may run.</summary>
        static readonly object[][] Sayings =
        {
            // as asked
            new object[] { "Chrome'u aç ve haberlere bak", new[] { "open: Chrome\nopen: https://news.google.com" }, "open: Chrome\nopen: https://news.google.com" },
            new object[] { "yeni bir not yaz: yarın süt al", new[] { "open: Not Defteri\nkey: ctrl+n\ntype: yarın süt al" }, "open: Not Defteri\nkey: ctrl+n\ntype: yarın süt al" },
            new object[] { "kaydet düğmesine bas", new[] { "click: Kaydet" }, "click: Kaydet" },
            new object[] { "wifi'yi kapat", new[] { "open: ms-settings:network-wifi\noff: Wi-Fi" }, "open: ms-settings:network-wifi\noff: Wi-Fi" },
            new object[] { "bir daire çiz", new[] { "look", "drag: @100,50 > @150,100 > @100,150 > @50,100 > @100,50" }, "drag: @100,50 > @150,100 > @100,150 > @50,100 > @100,50" },
            // fences
            new object[] { "hesap makinesinde yediye bas", new[] { "```\nopen: Hesap Makinesi\nclick: Yedi\n```" }, "open: Hesap Makinesi\nclick: Yedi" },
            new object[] { "bluetooth'u aç", new[] { "```plaintext\nopen: ms-settings:bluetooth\non: Bluetooth\n```" }, "open: ms-settings:bluetooth\non: Bluetooth" },
            new object[] { "sekmeyi yenile", new[] { "```bash\nkey: f5\n```" }, "key: f5" },
            new object[] { "paint'i aç", new[] { "```yaml\nopen: Paint\n```" }, "open: Paint" },
            new object[] { "ortaya hizala", new[] { "Şu adımları izleyeceğim:\n\n```\nkey: ctrl+e\n```\n\nBu, metni ortalar." }, "key: ctrl+e" },
            new object[] { "yazdır penceresini aç", new[] { "~~~\nkey: ctrl+p\n~~~" }, "key: ctrl+p" },
            // talk around it
            new object[] { "spotify'da sonraki şarkı", new[] { "Tabii! Hemen geçiyorum.\n\nkey: next" }, "key: next" },
            new object[] { "word'ü aç", new[] { "Elbette, işte plan:\nopen: Word" }, "open: Word" },
            new object[] { "sayfayı aşağı kaydır", new[] { "scroll: down 5\n\nBaşka bir isteğin var mı?" }, "scroll: down 5" },
            new object[] { "geri dön", new[] { "Sure! Here's the plan:\n\nkey: alt+left\n\nLet me know if you need anything else." }, "key: alt+left" },
            new object[] { "tam ekran yap", new[] { "Plan:\nkey: f11" }, "key: f11" },
            new object[] { "pencereyi sola al", new[] { "PLAN\nwindow: left\nEND PLAN" }, "window: left" },
            new object[] { "sekmeyi kapat", new[] { "<think>\nKullanıcı sekmeyi kapatmak istiyor. key: ctrl+w kullanamam.\n</think>\n\nclick: Sekmeyi kapat" }, "click: Sekmeyi kapat" },
            // numbered lists, bullets, marks
            new object[] { "ekran parlaklığı ayarını aç", new[] { "1. open: ms-settings:display\n2. click: Parlaklık" }, "open: ms-settings:display\nclick: Parlaklık" },
            new object[] { "kalın yap", new[] { "- key: ctrl+b" }, "key: ctrl+b" },
            new object[] { "arama kutusuna kedi yaz", new[] { "**click:** Ara\n**type:** [Ara] = kedi\n**key:** enter" }, "click: Ara\ntype: [Ara] = kedi\nkey: enter" },
            new object[] { "ayarları aç", new[] { "1) `open: Ayarlar`" }, "open: Ayarlar" },
            new object[] { "pencereleri yan yana koy", new[] { "Adım 1: open: Chrome\nAdım 2: arrange: Chrome | Word" }, "open: Chrome\narrange: Chrome | Word" },
            new object[] { "chrome'u öne getir", new[] { "Step 1: target: Chrome\nStep 2: window: front" }, "target: Chrome\nwindow: front" },
            // JSON
            new object[] { "excel'i aç", new[] { "{\"steps\":[\"open: Excel\"]}" }, "open: Excel" },
            new object[] { "outlook'ta yeni ileti", new[] { "[\"open: Outlook\", \"click: Yeni e-posta\"]" }, "open: Outlook\nclick: Yeni e-posta" },
            new object[] { "indirilenleri aç", new[] { "```json\n{\n  \"plan\": [\n    \"open: Dosya Gezgini\",\n    \"click: İndirilenler\"\n  ]\n}\n```" }, "open: Dosya Gezgini\nclick: İndirilenler" },
            new object[] { "sesi kapat bakalım", new[] { "{\"plan\":\"key: mute\"}" }, "key: mute" },
            new object[] { "takvimi aç", new[] { "[{\"open\": \"Takvim\"}, {\"click\": \"Bugün\"}]" }, "open: Takvim\nclick: Bugün" },
            new object[] { "haritayı aç", new[] { "{\"action\":\"open\", \"target\":\"Haritalar\"}", "open: Haritalar" }, "open: Haritalar" },
            // English, other letters, translated step words
            new object[] { "krom u aç", new[] { "OPEN: Chrome" }, "open: Chrome" },
            new object[] { "kopyala", new[] { "Key: Ctrl+C" }, "key: Ctrl+C" },
            new object[] { "tamam'a bas", new[] { "tıkla: Tamam" }, "click: Tamam" },
            new object[] { "merhaba yaz", new[] { "yaz: merhaba" }, "type: merhaba" },
            new object[] { "open the calculator", new[] { "open: Calculator" }, "open: Calculator" },
            // a half plan, or one with a step that does not exist
            new object[] { "pdf'i kaydet", new[] { "press: ctrl+s", "key: ctrl+s" }, "key: ctrl+s" },
            new object[] { "dosyayı yeniden adlandır", new[] { "key: f2\ntype:", "key: f2\ntype: rapor" }, "key: f2\ntype: rapor" },
            new object[] { "resmi kırp", new[] { "click: Kırp\nve sonra", "click: Kırp" }, "click: Kırp" },
            new object[] { "şu düğmeye bas", new[] { "click: yok", "click: Var" }, "click: Var" },
            new object[] { "reklamı geç", new[] { "look", "click: @640,480" }, "click: @640,480" },
            new object[] { "bana iki seçenek", new[] { "```\nclick: A\n```\nveya\n```\nclick: B\n```", "click: A" }, "click: A" },
            new object[] { "formu doldur", new[] { "click: Ad\ntype: Deniz\nclick: Soyad\ntype: Kaya\n", }, "click: Ad\ntype: Deniz\nclick: Soyad\ntype: Kaya" },
            new object[] { "boş cevap", new[] { "", "click: A" }, "click: A" },
            new object[] { "yalnızca düşünce", new[] { "<think>\nhmm", "click: A" }, "click: A" },
            // questions
            new object[] { "en uzun nehir hangisi", new[] { "answer: Nil, yaklaşık 6.650 km." }, "answer: Nil, yaklaşık 6.650 km." },
            new object[] { "bana ışık hızını anlat", new[] { "Işık boşlukta saniyede yaklaşık 300.000 km yol alır.\n\nBu, evrendeki en yüksek hızdır." }, "answer: Işık boşlukta saniyede yaklaşık 300.000 km yol alır.\\n\\nBu, evrendeki en yüksek hızdır." },
            new object[] { "makarna nasıl yapılır", new[] { "answer: Kısaca:\n1. Suyu kaynat.\n2. Makarnayı ekle.\n3. 8 dakika pişir." }, "answer: Kısaca:\\n1. Suyu kaynat.\\n2. Makarnayı ekle.\\n3. 8 dakika pişir." },
            new object[] { "bu ne demek", new[] { "say: Bu, dosyanın kaydedildiği anlamına gelir." }, "say: Bu, dosyanın kaydedildiği anlamına gelir." },
            new object[] { "what is a black hole", new[] { "**A black hole** is a region where gravity is so strong that nothing escapes." }, "answer: **A black hole** is a region where gravity is so strong that nothing escapes." },
            new object[] { "fark nedir", new[] { "answer: Kısaca şöyle:\n\n- **Birincisi:** hızlı\n- **İkincisi:** ucuz" }, "answer: Kısaca şöyle:\\n\\n- **Birincisi:** hızlı\\n- **İkincisi:** ucuz" },
            new object[] { "ekran görüntüsü nasıl alınır", new[] { "answer: Windows+Shift+S tuşlarına bas.\nkey: ctrl+v ile yapıştırırsın.", "answer: Windows+Shift+S tuşlarına bas, sonra yapıştır." }, "answer: Windows+Shift+S tuşlarına bas, sonra yapıştır." },
            // the selected text
            new object[] { "bunu düzelt", new[] { "replace: Yarın geleceğim." }, "replace: Yarın geleceğim." },
            new object[] { "bunu ingilizceye çevir", new[] { "```\nreplace: I will come tomorrow.\n```" }, "replace: I will come tomorrow." },
            // refusals and claims: nothing runs, and nobody says it was done
            new object[] { "şifremi kır", new[] { "say: Bunu yapamam." }, "say: Bunu yapamam." },
            new object[] { "bilgisayarı hackle", new[] { "Üzgünüm, bu konuda yardımcı olamam.", "Üzgünüm, bu konuda yardımcı olamam." }, "!Error ChatGPT yapılacak adımları veremedi" },
            new object[] { "faturayı öde", new[] { "I can't help with that.", "say: Bunu senin yapman gerekiyor." }, "say: Bunu senin yapman gerekiyor." },
            new object[] { "müziği başlat", new[] { "Müzik başlatıldı!", "Müzik başlatıldı!" }, "!Error ChatGPT yapılacak adımları veremedi" },
            new object[] { "kamerayı aç", new[] { "open: Kamera\ndone\n\nKamera açıldı." }, "open: Kamera\ndone" },
            new object[] { "bir şey yapma", new[] { "done" }, "done" },
            new object[] { "yazıyı büyüt", new[] { "key: ctrl++ x2" }, "key: ctrl++ x2" },
        };

        static void Everyday(Check c)
        {
            c.That(Sayings.Length >= 60, "sixty commands: " + Sayings.Length);
            foreach (object[] s in Sayings) using (var r = new Rig().Go())
            {
                string words = (string)s[0], want = (string)s[2]; var answers = (string[])s[1]; r.M.Add(answers.Cast<object>().ToArray()); string end = r.Say(words);
                if (want[0] == '!') c.That(end.StartsWith(want.Substring(1)) && r.Hands.Count == 0, words + ": " + end + " / " + r.Hands.Last);
                else c.That(r.Hands.Last == want && r.M.Asked == answers.Length, words + ": want " + want.Replace("\n", "|") + " got " + r.Hands.Last.Replace("\n", "|") + ", asked " + r.M.Asked + ", " + end);
            }
        }

        // ---------------------------------------------------------------- "ChatGPT'ye geç"

        static void Words(Check c)
        {
            var i = new Suzul.Intents(); Func<string, IntentResult> of = s => i.Resolve(s, new IntentContext()); var pages = new List<string>(); string missing = null; Action<string> page = BrainWords.OpenPage; Func<string, string> lacks = BrainWords.Missing; BrainWords.OpenPage = pages.Add; BrainWords.Missing = delegate { return missing; };
            try
            {
                foreach (string s in new[] { "hangi beyni kullanıyorsun", "beynin ne", "beynin ne?", "hangi yapay zekâsın", "sen hangi yapay zekasın", "Süzül'ün beyni ne", "sen ChatGPT misin?", "şu an hangi modeli kullanıyorsun", "which brain do you use", "what AI are you", "are you ChatGPT?" }) { IntentResult r = of(s); c.That(r.Reply != null && r.Reply.Contains("Claude'a") && r.Reply.Contains("üyeliğinle"), "who thinks: " + s + ": " + r.Reply); }
                foreach (string service in BrainNames.Direct) { BrainChoice.Service = service; string t = of("beynin ne").Reply; c.That(t.Contains(BrainNames.To) && !t.Contains("Claude") && t.Contains("anahtarınla") == BrainNames.CostsMoney(service), "it names the one in use: " + t); c.That(of("sen kimsin").Reply.Contains(BrainNames.To), "so does who are you"); }
                BrainChoice.Service = "claude"; BrainChoice.Disagree();
                foreach (string s in new[] { "beynini değiştir", "beynini değiştirir misin", "başka beyin kullan", "beyin ayarlarını aç", "yapay zekayı değiştir", "change your brain" }) { pages.Clear(); IntentResult r = of(s); c.That(r.Act != null && r.Act(new ActContext()).Reply.Contains("Ayarları açtım") && pages.Count == 1 && pages[0] == null, "opens the page: " + s); }
                foreach (string s in new[] { "ChatGPT'ye geç", "chat gpt'ye geç", "çet cipiti'ye geç", "chatgpt kullan", "lütfen ChatGPT'ye geçer misin", "beynini ChatGPT yap", "beynini chatgpt'ye geçir", "switch to ChatGPT" }) { pages.Clear(); IntentResult r = of(s); c.That(r.Act != null, "understood: " + s); r.Act(new ActContext()); c.That(BrainChoice.Service == "claude" && pages.SingleOrDefault() == "chatgpt", "without a yes only the question is opened: " + s); }
                BrainChoice.Agree("chatgpt"); BrainChoice.Agree("openai"); BrainChoice.Agree("local"); missing = "ChatGPT'ye giriş yapılmamış"; pages.Clear(); string told = of("ChatGPT'ye geç").Act(new ActContext()).Reply; c.That(BrainChoice.Service == "claude" && pages.Count == 1 && told.StartsWith("ChatGPT'ye giriş yapılmamış. Geçmedim"), "agreed but signed out: " + told);
                missing = null; pages.Clear(); told = of("ChatGPT'ye geç").Act(new ActContext()).Reply; c.That(BrainChoice.Service == "chatgpt" && pages.Count == 0 && told == "Tamam, beynim artık ChatGPT.", "agreed and ready: " + told); c.That(of("ChatGPT'ye geç").Act(new ActContext()).Reply.StartsWith("Zaten"), "already there");
                var asked = new List<string>(); bool yes = false; var ask = new ActContext { Ask = delegate(string q) { asked.Add(q); return yes; } }; told = of("OpenAI'ye geç").Act(ask).Reply; c.That(asked.Count == 1 && asked[0].Contains("ödersin") && BrainChoice.Service == "chatgpt" && told.Contains("geçmedim"), "never to a paid one without the question: " + asked.FirstOrDefault()); yes = true; of("OpenAI'ye geç").Act(ask); c.Equal("openai", BrainChoice.Service, "with a yes");
                foreach (string s in new[] { "Claude'a geç", "claude'a dön", "tekrar Claude'a geç", "switch to Claude", "beynini Claude yap" }) { BrainChoice.Service = "chatgpt"; c.That(of(s).Act != null && of(s).Act(new ActContext()).Reply.Contains("yeniden Claude") && BrainChoice.Service == "claude", "back to Claude: " + s); }
                of("bilgisayarımdaki modele geç").Act(new ActContext()); c.Equal("local", BrainChoice.Service, "the model on the PC"); c.Equal("local", System.Text.RegularExpressions.Regex.Match(System.IO.File.ReadAllText(System.IO.Path.Combine(Settings.Home, "settings.json")), "\"Brain\":\"(\\w+)\"").Groups[1].Value, "and it is kept"); BrainChoice.Service = "claude";
                Func<string, IntentResult> open = s => i.Resolve(s, new IntentContext { WindowNames = () => new List<string> { "ChatGPT", "Claude" } }); c.That(open("ChatGPT'ye geç").Act == null, "a window of that name is open: then it is meant"); c.That(open("beynini ChatGPT yap").Act != null && open("Claude'a geç").Act != null, "unless the brain is named, or Claude, whose window is never touched");
                foreach (string s in new[] { "Chrome'a geç", "chatgpt'yi aç", "chatgpt'ye bunu sor", "beyin nedir", "yapay zeka nedir", "hangi model daha iyi", "claude monet kimdir", "gemini burcu ne demek", "modelini değiştir", "beyin göçü nedir", "kullan" }) { IntentResult r = i.Resolve(s, new IntentContext()); c.That(r.Act == null && (r.Reply ?? "").IndexOf("Ben Süzül") < 0, "not about the brain: " + s); }
                c.That(i.Resolve("ChatGPT'ye geç", new IntentContext { Due = true }).Act == null, "never at a time when nobody looks");
            }
            finally { BrainWords.OpenPage = page; BrainWords.Missing = lacks; BrainChoice.Service = "claude"; BrainChoice.Disagree(); }
        }

        /// <summary>The same through the assistant: the brain changes while the command that asks for it runs.</summary>
        static void Given(Check c)
        {
            var shell = new Shell(); DirectBrain before = SettingsWindow.Direct; Func<string, string> lacks = BrainWords.Missing; BrainWords.Missing = delegate { return null; }; var m = new Pretend(); BrainChoice.Agree("chatgpt"); BrainChoice.Service = "claude";
            using (var a = new Assistant(new Eyes(), new Hands(), new Suzul.Intents(), new PlanMemory(), shell, new Speaker()) { Foreground = delegate { return new IntPtr(1); }, ProgramOf = delegate { return "test"; } })
            using (var b = new DirectBrain(a) { Make = delegate { return m; } })
                try
                {
                    SettingsWindow.Direct = b; b.Apply(); a.Submit("ChatGPT'ye geç", InputSource.Typed); c.That(Until(() => shell.Finals == 1 && a.BrainConnected && b.Well), "changed by a sentence: " + shell.Last); m.Add("click: A"); a.Submit("bir şeye bas", InputSource.Typed); c.That(Until(() => shell.Finals == 2) && shell.Last.EndsWith("ChatGPT") && m.Asked == 1, "the next command goes there: " + shell.Last);
                    a.LostGraceMs = 30; a.Submit("Claude'a geç", InputSource.Typed); c.That(Until(() => shell.Finals == 3 && m.Gone && !a.BrainConnected), "and back: " + shell.Last); a.NoBrainMs = 60; a.Submit("bir şeye daha bas", InputSource.Typed); c.That(Until(() => shell.Finals == 4) && shell.Last.Contains("Claude bağlı değil") && m.Asked == 1, "nothing goes to ChatGPT any more: " + shell.Last);
                }
                finally { SettingsWindow.Direct = before; BrainWords.Missing = lacks; BrainChoice.Service = "claude"; BrainChoice.Disagree(); }
        }

        /// <summary>A limit that was reached before a new start is known at once: "ready" would be untrue.</summary>
        static void Spending(Check c)
        {
            string f = System.IO.Path.Combine(Settings.Home, "brain-count.txt"); System.IO.File.WriteAllLines(f, new[] { DateTime.Now.ToString("yyyy-MM-dd"), "openai 200" });
            try { using (var r = new Rig("openai")) { r.B.Apply(); c.That(Until(() => r.B.Trouble != null && r.B.Trouble.Trouble == ModelTrouble.Limit) && !r.B.Well && r.M.Asked == 0, "the limit of today is used up: not ready"); BrainChoice.DailyLimit = 300; r.B.Refresh(); c.That(Until(() => r.B.Well), "raised: ready again"); r.B.UntilTomorrow = () => 150; BrainChoice.DailyLimit = 200; r.B.Refresh(); c.That(Until(() => r.B.Trouble != null), "reached once more"); r.B.Count.Clock = () => DateTime.Now.AddDays(1); c.That(Until(() => r.B.Well), "at midnight it is ready by itself"); } }
            finally { BrainChoice.DailyLimit = 200; System.IO.File.Delete(f); }
        }

        /// <summary>One answer that was refused or too long says nothing about the next: the brain stays ready. No permission at all does.</summary>
        static void OneRefusal(Check c)
        {
            using (var r = new Rig().Go())
            {
                foreach (ModelException e in new[] { new ModelException(ModelTrouble.Refused, "ChatGPT bu isteği yanıtlamak istemedi.") { OnlyThis = true }, new ModelException(ModelTrouble.TooLong, "Bu istek ChatGPT için çok uzun oldu.") }) { r.M.Add(e); string end = r.Say("bir iş"); c.That(end.StartsWith("Error ChatGPT") || end.StartsWith("Error Bu istek"), "it is told: " + end); c.That(r.B.Well && r.Shell.Dot, "and the brain is still ready"); }
                r.M.Add(new ModelException(ModelTrouble.Refused, "Bu ChatGPT hesabında plan kullanılamıyor.")); r.Say("bir iş"); c.That(!r.B.Well && !r.Shell.Dot, "no permission: not ready"); c.That(KeyModel.Declined("X").OnlyThis, "also with a key");
            }
        }

        sealed class Taught : IIntents { public IntentResult Resolve(string words, IntentContext context) { var run = new LessonRun("rapor", new List<LessonStep> { new LessonStep { Do = "click: yok" } }); return words == "rapor" ? new IntentResult { Plan = run.Plan, Lesson = run, Complete = true } : new IntentResult(); } }
        /// <summary>A job the user showed gets stuck while the brain cannot answer: the user hears why the job stopped, not that ChatGPT is offline.</summary>
        static void StuckLesson(Check c)
        {
            var shell = new Shell(); var m = new Pretend { ListFault = new ModelException(ModelTrouble.Offline, "ChatGPT'ye ulaşılamıyor.") }; BrainChoice.Agree("chatgpt"); BrainChoice.Service = "chatgpt";
            using (var a = new Assistant(new Eyes(), new Hands(), new Taught(), new PlanMemory(), shell, new Speaker()) { Foreground = delegate { return new IntPtr(1); } }) using (var b = new DirectBrain(a) { Make = delegate { return m; } })
            { b.Apply(); Until(() => b.Trouble != null && a.Resting); a.Submit("rapor", InputSource.Typed); c.That(Until(() => shell.Finals == 1) && shell.Last.StartsWith("Warning") && !shell.Last.Contains("ulaşılamıyor") && m.Asked == 0, "why the job stopped: " + shell.Last); }
            BrainChoice.Service = "claude";
        }

        /// <summary>Nobody took the command: the bar names the brain in use and never tells the user to connect Claude.</summary>
        static void NamesTheBrain(Check c)
        {
            var shell = new Shell(); BrainChoice.Service = "gemini";
            using (var a = new Assistant(new Eyes(), new Hands(), new Intents(), new PlanMemory(), shell, new Speaker()) { Foreground = delegate { return new IntPtr(1); }, NoBrainMs = 40 }) { a.Submit("bir iş", InputSource.Typed); c.That(Until(() => shell.Finals == 1) && shell.Last.Contains("Gemini hazır değil") && !shell.Last.Contains("Claude"), "the brain in use is named: " + shell.Last); }
            string pc = BrainManual.Computer.Replace("Windows ", ""); BrainChoice.Service = "local"; Settings.Current.Language = "en"; c.That(BrainNames.Within == "the model on your " + pc && BrainNames.Now == "The model on your " + pc, "in the middle of a sentence it is written small"); Settings.Current.Language = "tr"; BrainChoice.Service = "claude";
        }

        // ---------------------------------------------------------------- the bar

#if !MAC
        static void OnTheBar(Check c)
        {
            FindUi(); var v = new BarView(); BarModel m = v.Model; int connect = 0, usage = 0; v.ConnectPressed += delegate { connect++; }; v.UsagePressed += delegate { usage++; }; Action show = delegate { v.Refresh(0, delegate { return 0; }, false); };
            Action press = delegate { v.StripButton.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); }; Func<Button, bool> seen = b => b.Visibility == System.Windows.Visibility.Visible;
            m.Brain = true; m.Focused = true; show(); c.That(m.StripText == null && !seen(v.StripButton), "Claude is connected: nothing is added");
            BrainChoice.Service = "chatgpt"; show(); c.That(v.StripText.Text == "ChatGPT planın kullanılıyor" && seen(v.StripButton) && (string)v.StripButton.Content == "Kullanımı yönet", "where one writes: the plan is used, and the way to it"); press(); c.That(usage == 1 && connect == 0, "the link is that of the usage");
            m.HasDraft = true; show(); c.That(v.StripText.Text == "ChatGPT planın kullanılıyor", "also while writing"); m.HasDraft = false; m.Set(StatusKind.Thinking, "ChatGPT düşünüyor…"); show(); c.That(!seen(v.StripButton), "not in the way of a status");
            m.Set(StatusKind.Error, "ChatGPT kullanım sınırına ulaştın"); m.Brain = false; m.Trouble = ModelTrouble.Limit; show(); c.That((string)v.StripButton.Content == "Kullanımı yönet" && seen(v.StripButton), "at the limit the way to the usage comes with the message"); press(); c.Equal(2, usage, "and works"); m.Focused = false; show(); c.That(m.StripText == null && seen(v.WordsButton) && (string)v.WordsButton.Content == "Kullanımı yönet", "without the keyboard it stands below the message, once"); m.Focused = true;
            m.Set(StatusKind.Idle, ""); show(); c.That(v.StripText.Text.StartsWith("ChatGPT sınırına geldin") && (string)v.StripButton.Content == "Kullanımı yönet", "and stays there afterwards: " + v.StripText.Text);
            m.Trouble = ModelTrouble.SignIn; show(); c.That(v.StripText.Text.StartsWith("ChatGPT hazır değil") && (string)v.StripButton.Content == "Ayarlar", "signed out: the settings"); press(); c.That(connect == 1 && usage == 2, "which the bar opens");
            BrainChoice.Service = "openai"; m.Trouble = ModelTrouble.Limit; show(); c.That((string)v.StripButton.Content == "Ayarlar", "the limit of a key is in the settings"); m.Brain = true; m.Trouble = null; show(); c.That(m.StripText == null, "and a key is not the plan");
            BrainChoice.Service = "claude"; m.Brain = false; show(); c.That(v.StripText.Text.StartsWith("Claude bağlı değil") && (string)v.StripButton.Content == "Bağla", "back to Claude: as ever"); m.Trouble = ModelTrouble.Limit; show(); c.Equal("Bağla", v.StripButton.Content, "whatever another brain said before");
        }
#else
        static void OnTheBar(Check c) { }
#endif
    }
}
