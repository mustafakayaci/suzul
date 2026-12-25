// The commands of single programs: every table, how people say them, that they stay in their program, and the steps that carry them out.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;

namespace Suzul
{
    public static class PacksTests
    {
        static readonly Intents intents = new Intents();
        const string Tube = "chrome|Kedi videosu - YouTube - Google Chrome", Pr = "adobe premiere pro|Adobe Premiere Pro 2027 - kurgu.prproj *", Ae = "afterfx|Adobe After Effects 2027 - proje.aep", Ps = "photoshop|resim.psd @ 66,7% (RGB/8)", Cap = "capcut|CapCut", Ex = "explorer|İndirilenler", Wd = "winword|Belge1 - Word", Xl = "excel|Kitap1 - Excel", Vs = "code|a.cs - proje - Visual Studio Code", Me = "adobe media encoder|Adobe Media Encoder 2027";

        static IntentContext In(string window, InputSource source = InputSource.Typed)
        {
            var w = window.Split('|'); var c = new IntentContext { Source = source, Program = w[0], Title = w.Length > 1 ? w[1] : "", Now = new DateTime(2026, 3, 4, 14, 5, 0) };
            foreach (string a in "Google Chrome|Spotify|Word|Excel|Adobe Premiere Pro 2027|Adobe Photoshop 2027|Not Defteri".Split('|')) c.Apps.Add(new AppEntry { Name = a, Id = a }); c.WindowNames = delegate { return new List<string> { "Chrome", "Word", "Spotify" }; };
            var l = new List<UiElement>(); if (w[0] == "winword") foreach (string n in new[] { "Kalın", "İtalik", "Ortala", "Sola Hizala", "Sağa Hizala", "İki Yana Yasla" }) l.Add(new UiElement { Name = n, Norm = TextTools.Norm(n), Kind = "button", Bounds = new Rect(l.Count * 30, 0, 20, 20) }); c.Elements = delegate { return l; }; return c;
        }
        static string Of(string words, string window, InputSource source = InputSource.Typed) { return Show(intents.Resolve(words, In(window, source))); }
        static string Show(IntentResult r) { if (r.Act != null) return "act"; return r.Plan != null ? r.Plan.Replace("\n", " ; ") : r.Reply != null ? "reply" : "-"; }

        static readonly string[] premiere = {
            "buradan kes => key: Ctrl+K", "Buradan kes.", "burdan kes", "şuradan kes", "buradan keser misin", "buradan kesebilir misin lütfen", "kanka buradan kes", "burayı kes", "klibi buradan kes", "klibi böl", "klibi ikiye böl", "kes", "buradan böl", "cut here", "split the clip", "add an edit", "Premiere'de buradan kes", "kes buradan",
            "bütün katmanları kes => key: Ctrl+Shift+K", "tüm katmanları kes", "bütün izleri kes", "hepsini kes", "bütün katmanları buradan kes", "cut all tracks", "split all layers here",
            "sil ve boşluğu kapat => key: Alt+Backspace", "bunu sil ve boşluğu kapat", "klibi sil ve boşluğu kapat", "ripple delete", "boşluk bırakmadan sil", "delete it and close the gap", "silip boşluğu kapat",
            "klibi sil => key: Delete", "seçili klibi sil", "delete this clip", "boşluğu kapat => menu: Sequence > Close Gap", "aradaki boşluğu sil",
            "oynat => key: K ; key: L", "videoyu oynat", "oynatır mısın", "play", "durdur => key: K", "videoyu durdur", "duraklat", "stop", "oynat durdur => key: Space", "geri sar => key: K ; key: J", "videoyu geri sar", "geri sarar mısın", "rewind", "ileri sar => key: K ; key: L x2",
            "başa git => key: Home", "en başa git", "başa dön", "go to the beginning", "sona git => key: End", "en sona git", "videonun sonuna git", "go to the end",
            "sonraki kesime git => key: Down", "bir sonraki klibe geç", "next cut", "önceki kesime git => key: Up", "önceki klibe dön",
            "5 kare ileri => key: Right x5", "bir kare ileri => key: Right", "10 kare ileri git => key: Right x10", "üç kare geri => key: Left x3", "5 frames back => key: Left x5",
            "giriş noktası koy => key: I", "buraya giriş noktası koy", "giriş noktasını belirle", "set the in point", "mark in", "çıkış noktası koy => key: O", "buraya çıkış noktası koy", "mark out", "işaret koy => key: M", "buraya işaret koy", "buraya bir işaret koyar mısın", "marker ekle", "add a marker here", "sonraki işarete git => key: Shift+M",
            "yakınlaştır => menu: Sequence > Zoom In", "zaman çizelgesini yakınlaştır", "timeline'ı yakınlaştır", "zoom in", "uzaklaştır => menu: Sequence > Zoom Out", "biraz yakınlaştır => menu: Sequence > Zoom In",
            "seçim aracı => key: V", "seçim aracını seç", "seçim aracına geç", "select the selection tool", "jilet aracı => key: C", "jilet aracını aç", "kesme aracı", "razor tool", "switch to the razor tool", "yazı aracı => key: T", "kalem aracını al => key: P",
            "geçiş ekle => key: Ctrl+D", "buraya geçiş koy", "bir geçiş ekle", "add a transition", "ses geçişi ekle => key: Ctrl+Shift+D", "yazı ekle => key: Ctrl+T", "klibin hızını değiştir => key: Ctrl+R", "sesi videodan ayır => menu: Clip > Unlink",
            "dışa aktar => key: Ctrl+M", "videoyu dışa aktar", "videoyu dışa aktarır mısın", "export et", "export the video", "bu kareyi dışa aktar => key: Ctrl+Shift+E", "projeyi kaydet => key: Ctrl+S", "kaydet => key: ctrl+s", "geri al => key: ctrl+z",
            // general commands whose keys mean something else there
            "yinele => key: ctrl+shift+z", "ileri al => key: ctrl+shift+z", "yeni sekme aç => -", "geri git => -", "yenile => -", "tam ekran => -", "ctrl t'ye bas => key: ctrl+t", "3 kez geri al => key: ctrl+z x3",
            // several at once
            "buradan kes ve oynat => key: Ctrl+K ; key: K ; key: L", "başa git ve oynat => key: Home ; key: K ; key: L", "sesi kıs ve buradan kes => key: volumedown x5 ; key: Ctrl+K", "giriş noktası koy, sona git ve çıkış noktası koy => key: I ; key: End ; key: O", "Chrome'u aç ve buradan kes => -",
            // not certain, or something else
            "buradan kesme => -", "altyazı ekle => -", "altyazıyı kes => -", "bana bir intro yap => -", "sesi kes => key: mute", "videonun ilk 5 saniyesini kes => -", "kes yapıştır => -", "sesi yüzde 30 yap => key: volume 30", "müziği durdur => key: pause", "Spotify'ı aç => open: Spotify", "bunu kes => key: ctrl+x" };
        static readonly string[] after = {
            "önizle => key: Space", "önizler misin", "oynat", "önizlemeyi durdur => key: Esc", "yeni katı katman => key: Ctrl+Y", "yeni solid ekle", "new solid layer", "ayarlama katmanı ekle => key: Ctrl+Alt+Y", "null ekle => key: Ctrl+Alt+Shift+Y", "yeni metin katmanı => key: Ctrl+Alt+Shift+T",
            "katmanı çoğalt => key: Ctrl+D", "katmanı çoğaltır mısın", "bunu çoğalt", "katmanı buradan böl => key: Ctrl+Shift+D", "buradan kes", "ön kompozisyon yap => key: Ctrl+Shift+C", "precomp yap",
            "konumu aç => key: P", "konumu göster", "pozisyonu aç", "show position", "ölçeği aç => key: S", "döndürmeyi aç => key: R", "opaklığı aç => key: T", "saydamlığı göster", "bağlantı noktasını aç => key: A", "anahtar kareleri göster => key: U", "keyframeleri aç",
            "konuma anahtar kare ekle => key: Alt+Shift+P", "opaklığa keyframe koy => key: Alt+Shift+T", "add a scale keyframe => key: Alt+Shift+S", "anahtar kareleri yumuşat => key: F9", "easy ease uygula", "sonraki anahtar kareye git => key: K",
            "anahtar kare ekle => menu: Animation > Add Keyframe | Animation > Add * Keyframe | Animation > Set Keyframe", "buraya bir anahtar kare ekle",
            "kompozisyon ayarları => key: Ctrl+K", "kompozisyon ayarlarını aç", "comp settings", "yeni kompozisyon => key: Ctrl+N", "yeni bir kompozisyon oluştur", "render kuyruğuna ekle => key: Ctrl+M", "5 kare ileri => key: PageDown x5", "kalem aracı => key: G", "yazı aracı => key: Ctrl+T", "seçim aracı => key: V",
            "yakınlaştır => menu: View > Zoom In", "2 kez yakınlaştır => menu: View > Zoom In ; menu: View > Zoom In", "yinele => key: ctrl+shift+z", "yeni sekme aç => -", "yazdır => -", "en başa git => key: Home", "kaydet => key: ctrl+s", "bu katmana gölge ekle => -" };
        static readonly string[] photoshop = {
            "arka planı sil => act", "arka planı siler misin", "arkaplanı sil", "resmin arka planını kaldır", "remove the background", "remove background", "yeni katman => act", "yeni katman ekle", "new layer", "katmanı çoğalt => key: Ctrl+J", "duplicate the layer", "seçimi kaldır => key: Ctrl+D", "seçimi kaldırır mısın", "deselect", "tersini seç => key: Ctrl+Shift+I",
            "fırçayı büyüt => key: * x5", "fırçayı biraz büyüt => key: * x2", "biraz fırçayı büyüt", "fırçayı büyütür müsün => key: * x5", "bigger brush", "fırçayı küçült => key: Ü x5", "fırça boyutunu azalt", "fırça aracı => act", "fırça aracını seç", "brush tool", "silgi aracı", "taşıma aracına geç",
            "serbest dönüştür => key: Ctrl+T", "serbest dönüştürme", "free transform", "özneyi seç => menu: Seç > Özne | Select > Subject", "select subject", "web için kaydet => key: Ctrl+Alt+Shift+S", "save for web", "katmanı sil => key: Delete", "dışa aktar => menu: Dosya > Dışa Aktar > Farklı Dışa Aktar | File > Export > Export As", "düzeyleri aç => key: Ctrl+L", "eğrileri aç => key: Ctrl+M",
            "yinele => key: ctrl+shift+z", "yakınlaştır => menu: Görünüm > Yakınlaştır | View > Zoom In", "tümünü seç => key: ctrl+a", "bunu kopyala => key: ctrl+c", "arka planı mavi yap => -", "özneyi seç ve katmanı çoğalt => menu: Seç > Özne | Select > Subject ; key: Ctrl+J" };
        static readonly string[] tube = {
            "10 saniye ileri => key: L", "10 saniye ileri sar", "on saniye ileri git", "30 saniye ileri => key: L x3", "skip 20 seconds => key: L x2", "20 saniye geri => key: J x2", "10 saniye geri sar => key: J", "7 saniye ileri => -", "altyazıyı aç => key: C", "altyazıları kapat", "turn on the subtitles", "hızlandır => key: Shift+.", "videoyu hızlandır", "videoyu hızlandırır mısın", "yavaşlat => key: Shift+,",
            "videoyu tam ekran yap => key: F", "tam ekrandan çık => key: Esc", "videoyu baştan başlat => key: 0 x1", "videoyu durdur => key: pause", "sonraki video => key: next", "sesi kıs => key: volumedown x5", "yeni sekme aç => key: ctrl+t", "aşağı kaydır => scroll: down 5", "tam ekran => key: f11", "geri git => key: alt+left", "kedi videosu ara => open: https://www.google.com/search?q=kedi%20videosu" };
        static readonly string[] others = {
            Ex + "~yeni klasör => key: Ctrl+Shift+N", Ex + "~yeni klasör oluştur", Ex + "~buraya yeni bir klasör aç", Ex + "~adını değiştir => key: F2", Ex + "~üst klasöre git => key: Alt+Up", Ex + "~geri git => key: alt+left",
            Wd + "~kalın yap => on: Kalın", Wd + "~bunu kalın yap", Wd + "~yazıyı ortala => on: Ortala", Wd + "~make it bold => on: Kalın", Wd + "~kalınlığı kaldır => off: Kalın", Wd + "~yazım denetimi yap => key: F7", Wd + "~sola hizala => on: Sola Hizala", Wd + "~yeni sekme aç => -", Wd + "~buradan kes => -",
            Xl + "~satırı seç => key: Shift+Space", Xl + "~filtre ekle => key: Ctrl+Shift+L", Xl + "~sonraki sayfaya geç => key: Ctrl+PageDown", Xl + "~yeni sayfa ekle => key: Shift+F11",
            Vs + "~kodu biçimlendir => key: Shift+Alt+F", Vs + "~120. satıra git => key: Ctrl+G ; type: 120\\n", Vs + "~go to line 45 => key: Ctrl+G ; type: 45\\n", Vs + "~yorum satırı yap => key: Ctrl+K ; key: Ctrl+C", Vs + "~satırı yukarı taşı => key: Alt+Up", Vs + "~yenile => -",
            Cap + "~buradan kes => key: Ctrl+B", Cap + "~sil ve boşluğu kapat => key: Ctrl+Shift+D", Cap + "~dışa aktar => key: Ctrl+E", Cap + "~bütün katmanları kes => key: Ctrl+Shift+B", Me + "~kuyruğu başlat => menu: File > Start Queue" };
        /// <summary>Slips of the small speech model.</summary>
        static readonly string[] slips = {
            Pr + "~Buradan kess => key: Ctrl+K", Pr + "~Bura dan kes. => key: Ctrl+K", Pr + "~jilet aracı ne geç => key: C", Pr + "~gecis ekle => key: Ctrl+D", Pr + "~geçişi ekle => key: Ctrl+D", Pr + "~giriş noktasi koy. => key: I", Pr + "~Dışa akter => key: Ctrl+M", Pr + "~sonraki kesim'e git => key: Down", Pr + "~işaret goy => key: M", Pr + "~bütün katmanlari kes => key: Ctrl+Shift+K", Pr + "~buradan kesme => -", Pr + "~klibi sill => -",
            Ae + "~yeni kati katman => key: Ctrl+Y", Ae + "~kompozisyon ayarlari => key: Ctrl+K", Ae + "~anahtar karelari göster => key: U", Ps + "~arka plani sil => act", Ps + "~serbest donuştur => key: Ctrl+T", Ps + "~seçimi kaldir => key: Ctrl+D", Tube + "~alt yazıyı aç => key: C", Tube + "~10 saniye ileri. => key: L" };

        static void Rows(Check c, string[] rows, string window, InputSource source)
        {
            string want = null; foreach (string row in rows)
            {
                string r = row, w = window; int t = r.IndexOf('~'); if (t > 0) { w = r.Substring(0, t); r = r.Substring(t + 1); } int i = r.IndexOf(" => ", StringComparison.Ordinal); if (i > 0) { want = r.Substring(i + 4); r = r.Substring(0, i); }
                string got = Of(r, w, source); c.Equal(want, got, w.Split('|')[0] + " " + source + " \"" + r + "\"");
            }
        }

        public static void Run(Check c)
        {
            string language = Settings.Current.Language; var turkish = ProgramPacks.Turkish; var script = ProgramPacks.Photoshop; Settings.Current.Language = "tr";
            try
            {
                ProgramPacks.Turkish = delegate { return true; }; ProgramPacks.Photoshop = delegate { return null; };
                Tables(c);
                foreach (var by in new[] { InputSource.Typed, InputSource.Voice }) { Rows(c, premiere, Pr, by); Rows(c, after, Ae, by); Rows(c, photoshop, Ps, by); Rows(c, tube, Tube, by); Rows(c, others, "", by); }
                Rows(c, slips, "", InputSource.Voice); int n = premiere.Length + after.Length + photoshop.Length + tube.Length + others.Length + slips.Length; c.That(n >= 200, "enough sentences: " + n);
                Foreign(c); Details(c); Steps(c); Native_(c); Whole(c);
            }
            finally { Settings.Current.Language = language; ProgramPacks.Turkish = turkish; ProgramPacks.Photoshop = script; }
        }

        // ---- the tables themselves

        /// <summary>General commands that these programs do in their own way on purpose. Everything else must keep its meaning.</summary>
        static readonly HashSet<string> taken = new HashSet<string> { "key: ctrl+x", "key: pause", "key: play", "key: playpause", "key: ctrl+home", "key: ctrl+end", "key: ctrl++", "key: ctrl+-", "key: f11", "type: tool" };

        static void Tables(Check c)
        {
            foreach (Pack p in ProgramPacks.All)
            {
                c.Equal("", string.Join(" | ", p.Conflicts.ToArray()), p.Name + ": one meaning per sentence"); c.That(p.Hints.Length <= 560 && ProgramPacks.HintFor(p.Processes.First(), p.Name == "YouTube" ? "a - YouTube" : "x").Length <= 600, p.Name + ": the note for Claude is short: " + p.Hints.Length);
                foreach (var k in p.Commands)
                {
                    foreach (string plan in new[] { k.Plan, k.PlanTurkish }) if (plan != null)
                    {
                        string ready = plan.Replace("#/10", "3").Replace("#", "3"); if (ready.StartsWith("on: ") || ready.StartsWith("off: ")) ready = ready.Split('|')[0];
                        try { var steps = PlanParser.Parse(ready); c.That(steps.Count > 0, p.Name + ": " + plan); } catch (PlanException e) { c.That(false, p.Name + ": " + plan + ": " + e.Message); }
                        foreach (string line in plan.Split('\n')) if (line.StartsWith("key: "))
                        {
                            c.That(!p.Changed.Contains(line) && ProgramPacks.IsOwn(line), p.Name + ": \"" + line + "\" is written as a shortcut of its own");
                            var s = PlanParser.ParseKey(line.Substring(5).Replace("#/10", "3").Replace("#", "3")); c.That(s.Sign == 0 || ".,*ü".IndexOf(s.Sign) >= 0, p.Name + ": the sign in \"" + line + "\" is one key on a Turkish keyboard");
                            c.That(!(s.Has(0x57) && s.Has(0x11)) && !(s.Has(0x51) && s.Has(0x11)) && !(s.Has(0x73) && s.Has(0x12)), p.Name + ": \"" + line + "\" closes nothing");
                        }
                    }
                    c.That(k.Script == null || k.DoneTr != null && k.DoneEn != null, p.Name + ": what is said after " + k.Tr);
                }
                c.That(p.Card().Length <= 1500, p.Name + ": the card is not too long: " + p.Card().Length);
            }
            c.That(ProgramPacks.All.SelectMany(p => p.Processes).All(x => x == x.ToLowerInvariant()), "names of programs are small");

            // no sentence of a program takes away what the same words do elsewhere, except the ones above
            foreach (Pack p in ProgramPacks.All) foreach (string s in p.Sentences) { var r = intents.Resolve(s, In("notepad|x")); if (r.Plan == null) continue; foreach (string line in r.Plan.Split('\n')) c.That(taken.Contains(line) || p.Name == "Excel" && line == "key: alt+left" || p.Name == "VS Code" && line.StartsWith("open: https://www.google.com/search"), p.Name + ": \"" + s + "\" already means " + r.Plan.Replace("\n", " ; ")); }
            foreach (Pack p in ProgramPacks.All) foreach (string s in p.Sentences) { var r = intents.Resolve(s, In(p.Name == "YouTube" ? Tube : p.Processes.First() + "|x")); c.That(r.IsLocal || p.Name == "Word", p.Name + ": \"" + s + "\" is understood"); }
        }

        // ---- in other windows everything is as before

        static void Foreign(Check c)
        {
            var before = new Intents(); int same = 0;
            foreach (string window in new[] { "notepad|Adsız", "whatsapp|Ayşe", "chrome|Gmail - Google Chrome", "winword|Belge1 - Word", "spotify|Spotify", "" })
                foreach (string row in premiere.Concat(after).Concat(photoshop))
                {
                    string words = row.Split(new[] { " => " }, StringSplitOptions.None)[0]; var plain = In("|"); var here = In(window); if (window.StartsWith("winword")) here.Elements = plain.Elements; string a = Show(before.Resolve(words, plain)), b = Show(intents.Resolve(words, here));
                    if (window.StartsWith("winword") && (a == "key: ctrl+t" || words.IndexOf("ortala") >= 0)) continue; if (a == b) same++; else c.Equal(a, b, "\"" + words + "\" in " + window);
                }
            c.That(same > 1000, "sentences compared: " + same);
            foreach (string s in new[] { "buradan kes", "klibi sil", "sil ve boşluğu kapat", "konumu aç", "arka planı sil", "dışa aktar", "10 saniye ileri", "jilet aracı", "yeni katman" }) foreach (string w in new[] { "whatsapp|Ayşe", "notepad|x", "chrome|YouTube - Google Chrome", "chrome|YouTube nedir - Google'da Ara - Google Chrome" }) c.Equal("-", Of(s, w), "\"" + s + "\" is for Claude in " + w);
            c.Equal("-", Of("buradan kes", Ae.Replace("afterfx", "blender")), "an unknown program"); c.Equal("-", Of("konumu aç", Pr), "a sentence of another program");
            c.Equal("key: Ctrl+K", Of("buradan kes", "adobe premiere pro (beta)|x"), "the test version of a program"); c.That(ProgramPacks.For("msedge", "Kedi - YouTube ve 3 sayfa daha - Kişisel - Microsoft Edge") != null, "YouTube in Edge"); c.That(ProgramPacks.For("firefox", "Kedi - YouTube — Mozilla Firefox") != null, "YouTube in Firefox"); c.That(ProgramPacks.For("notepad", "a - YouTube") == null, "a text file with that name");
            Settings.Current.ProgramCommands = false; try { c.Equal("-", Of("buradan kes", Pr), "switched off"); c.Equal("key: ctrl+y", Of("yinele", Pr), "and nothing is changed then"); c.Equal("", ProgramPacks.HintFor("photoshop", ""), "nor told to Claude"); } finally { Settings.Current.ProgramCommands = true; }
        }

        static void Details(Check c)
        {
            foreach (string s in new[] { "bu programda neler yapabilirsin", "burada ne yapabilirsin?", "bu programın komutları neler", "what can you do in this program", "what can I say here" }) { var r = intents.Resolve(s, In(Pr)); c.That(r.Reply != null && r.Reply.Contains("buradan kes") && r.Reply.Contains("**Kesme:**"), "the list: " + s); }
            c.That(intents.Resolve("bu programda neler yapabilirsin", In("notepad|x")).Reply == null, "no list for a program without commands"); c.That(intents.Resolve("neler yapabilirsin", In(Pr)).Reply.Contains("Chrome"), "the general question stays");
            Settings.Current.Language = "en"; try { string t = intents.Resolve("what can you do here", In(Ps)).Reply; c.That(t.Contains("remove the background") && t.Contains("**Brush and tools:**"), "the English list"); } finally { Settings.Current.Language = "tr"; }

            // the language of Photoshop decides about the keys that are not letters
            ProgramPacks.Turkish = delegate { return false; }; c.Equal("-", Of("fırçayı büyüt", Ps), "an English Photoshop has no certain key for this"); ProgramPacks.Turkish = delegate { return null; }; c.Equal("-", Of("fırçayı küçült", Ps), "language unknown"); ProgramPacks.Turkish = delegate { return true; };

            // Photoshop's own scripts, and shortcuts when it cannot be reached
            string sent = null, answer = ""; ProgramPacks.Photoshop = delegate(string s, Func<bool> stop) { sent = s; return answer; };
            Func<string, IntentResult> act = delegate(string s) { return intents.Resolve(s, In(Ps)).Act(new ActContext()); };
            var done = act("arka planı sil"); c.That(sent.Contains("removeBackground") && done.Reply.StartsWith("Arka planı kaldırdım") && done.Plan == null, "background removed"); answer = "busy"; done = act("arka planı sil"); c.That(done.Plan == null && done.Reply.Contains("yapamadı"), "a failure is told"); answer = null; done = act("arka planı sil"); c.That(done.Plan.StartsWith("key: Ctrl+D\nmenu: Seç > Özne") && done.Reply == null, "without scripts: menus");
            done = act("fırça aracını seç"); c.Equal("key: B", done.Plan, "without scripts: the letter"); var blocked = Settings.Current.BlockedPrograms; Settings.Current.BlockedPrograms = new List<string> { "photoshop" }; try { sent = null; act("arka planı sil"); c.Equal(null, sent, "a blocked program gets no script"); } finally { Settings.Current.BlockedPrograms = blocked; ProgramPacks.Photoshop = delegate { return null; }; }
            c.Equal("key: Ctrl+D ; menu: Seç > Özne | Select > Subject ; menu: Katman > Katman Maskesi > Seçimi Göster | Layer > Layer Mask > Reveal Selection ; key: Ctrl+T", Of("arka planı sil ve serbest dönüştür", Ps), "as a part of a sentence");

            // "once more" only where it was done
            using (var h = new Helpers(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "suzul-packs-" + Guid.NewGuid().ToString("N"))))
            {
                var with = new Intents(h); with.Starting("key: Ctrl+K", true); with.Ended(true); c.Equal("key: Ctrl+K", Show(with.Resolve("tekrar", In(Pr))), "again, in Premiere"); c.Equal("-", Show(with.Resolve("tekrar", In("winword|x"))), "never again in Word"); c.Equal("-", Show(with.Resolve("bir daha yap", In(Ae.Replace("afterfx", "photoshop")))), "nor in Photoshop"); c.Equal("key: ctrl+z", Show(with.Resolve("geri al", In(Pr))), "back");
                with.Starting("key: ctrl+z", true); with.Ended(true); c.Equal("key: ctrl+shift+z", Show(with.Resolve("tersini yap", In(Ae))), "the other way round, with the keys of After Effects");
                with.Starting("key: 0 x1", true); with.Ended(true); c.Equal("-", Show(with.Resolve("tekrar", In("notepad|x"))), "no digit into a text");
            }
            c.That(intents.Resolve("buradan kes", In(Pr)).Complete && !intents.Resolve("kes", In(Pr)).Complete && !intents.Resolve("oynat", In(Pr)).Complete, "when a sentence is over");
            var clock = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 300; i++) intents.Resolve("bana bu videonun kurgusunu anlat", In(Pr, InputSource.Voice)); double per = clock.Elapsed.TotalMilliseconds / 300; c.That(per < 15, "time for a sentence that is none of them: " + per.ToString("0.00") + " ms");
            clock.Restart(); for (int i = 0; i < 1000; i++) intents.Resolve("buradan keser misin", In(Pr)); Console.WriteLine("  a program command: " + (clock.Elapsed.TotalMilliseconds / 1000).ToString("0.000") + " ms, a foreign sentence by voice: " + per.ToString("0.00") + " ms");
        }

        // ---- the hands

        static readonly IntPtr Main = new IntPtr(700);
        sealed class FakeDesk : Desk
        {
            public List<string> Log = new List<string>(); public string Program_ = "photoshop"; public FocusInfo At = new FocusInfo { Kind = "" }; public Dictionary<string, MenuEntry> Menus = new Dictionary<string, MenuEntry>(); public int GreyFor; public bool Open;
            public override int Patience(int ms) { return ms / 10; } public override bool UserActive(int ms) { return false; } public override IntPtr Foreground() { return Main; } public override bool Exists(IntPtr h) { return h == Main; } public override bool Shown(IntPtr h) { return h == Main; } public override bool Minimized(IntPtr h) { return false; } public override bool Maximized(IntPtr h) { return false; }
            public override bool Enabled(IntPtr h) { return true; } public override bool Hung(IntPtr h) { return false; } public override string Process(IntPtr h) { return Program_; } public override string Title(IntPtr h) { return "x"; } public override bool Blocked(IntPtr h) { return Safety.IsBlockedWindow(Program_, "", "x"); } public override bool IsWeb(IntPtr h) { return false; } public override bool RunsAbove(IntPtr h) { return false; }
            public override Rect Bounds(IntPtr h) { return new Rect(0, 0, 800, 600); } public override HashSet<IntPtr> ShownWindows() { return new HashSet<IntPtr> { Main }; } public override IntPtr FrontWindow(IntPtr h) { return h; } public override string FrontTitle(IntPtr h) { return "x"; } public override bool TakesLetters(IntPtr h) { return Open; } public override string DefaultButton(IntPtr h) { return ""; } public override bool IsInFront(IntPtr h) { return true; } public override void Activate(IntPtr h) { }
            public override Point Cursor() { return new Point(5, 5); } public override void Move(Point p) { } public override void Keys(IList<ushort> k) { Log.Add("keys " + string.Join("+", k.Select(x => x.ToString("X2")).ToArray())); } public override int KeyFor(char ch, IntPtr h) { return ch == '*' ? 0xDF : ch == 'ü' ? 0xDD : ch == '.' ? 0xBE : -1; } public override FocusInfo Focus(Func<bool> s) { return At; } public override FocusInfo ClassicFocus(IntPtr h) { return null; }
            public override MenuEntry FindMenu(IntPtr h, string[] path) { MenuEntry e; if (!Menus.TryGetValue(string.Join(" > ", path), out e)) return null; if (GreyFor > 0 && --GreyFor == 0) e.Grey = false; return e; } public override void GiveMenu(IntPtr h, MenuEntry e) { Log.Add("menu " + e.Path); }
            public FakeDesk Menu(string path, bool grey = false) { Menus[path] = new MenuEntry { Path = path, Leaf = path.Substring(path.LastIndexOf('>') + 1).Trim(), Grey = grey }; return this; }
        }
        sealed class FakeEyes : IEyes
        {
            public IntPtr Target { get; set; } public CaptureInfo LastCapture { get { return null; } } public List<UiElement> List(bool t) { return new List<UiElement>(); } public UiElement Find(string n, bool e, int ms, Func<bool> s) { return null; } public string Describe() { return "WINDOW: x"; } public byte[] Capture(int m) { return null; } public List<IntPtr> Windows(string p) { return new List<IntPtr>(); } public List<string> OpenWindowNames() { return new List<string>(); } public bool IsUsable(IntPtr w) { return true; }
        }
        sealed class NoOverlay : IOverlay { public void Glide(Point a, Point b, int ms) { } public void Ripple(Point p) { } public void Box(Rect r, string s, int ms) { } public void Circle(Rect r, string s, int ms) { } public void Arrow(Point p, string s, int ms) { } public void Note(string s, Rect? r, int ms) { } public void HidePointer() { } public void Clear() { } public bool IsOwnWindow(IntPtr h) { return false; } }

        static PlanResult Do(FakeDesk d, string plan, List<string> asked = null, bool yes = true)
        {
            var h = new Hands(new FakeEyes { Target = Main }, new NoOverlay(), delegate(string q, Func<bool> s) { if (asked != null) asked.Add(q); return yes; }, d); return h.Run(plan, new PlanContext());
        }
        static string Did(FakeDesk d) { return string.Join("; ", d.Log.ToArray()); }

        static void Steps(Check c)
        {
            var d = new FakeDesk(); d.Menu("Seç > Özne"); d.Menu("Katman > Katman Maskesi > Seçimi Göster", true); d.GreyFor = 3; var r = Do(d, "key: Ctrl+D\nmenu: Seç > Özne | Select > Subject\nmenu: Katman > Katman Maskesi > Seçimi Göster | Layer > Layer Mask > Reveal Selection");
            c.That(r.Ok, "background by menus: " + r.Error); c.Equal("keys 11+44; menu Seç > Özne; menu Katman > Katman Maskesi > Seçimi Göster", Did(d), "in this order, and it waits for the selection");
            d = new FakeDesk().Menu("Select > Subject", true); r = Do(d, "menu: Seç > Özne | Select > Subject"); c.That(!r.Ok && r.Error.Contains("grey") && Did(d) == "", "a grey entry: " + r.Error); r = Do(new FakeDesk(), "menu: Yok > Böyle"); c.That(!r.Ok && r.Error.Contains("not found"), "no such menu: " + r.Error);
            var asked = new List<string>(); d = new FakeDesk().Menu("Katman > Sil > Katman"); r = Do(d, "menu: Katman > Sil > Katman", asked, false); c.That(!r.Ok && asked.Count == 1 && Did(d) == "", "deleting by a menu asks first"); r = Do(d, "menu: Katman > Sil > Katman", asked); c.That(r.Ok && Did(d) == "menu Katman > Sil > Katman", "and is done after a yes");
            foreach (string bad in new[] { "menu: Dosya", "menu: > a", "menu: a > b |" }) { r = Do(new FakeDesk(), bad); c.That(!r.Ok && r.Error.Contains("menu needs"), "refused: " + bad); }

            // a letter must not land in a text
            d = new FakeDesk { Program_ = "adobe premiere pro" }; r = Do(d, "key: C"); c.That(r.Ok && Did(d) == "keys 43", "razor: " + r.Error + Did(d)); d.Log.Clear(); d.At = new FocusInfo { Kind = "edit", Name = "Ad" };
            foreach (string k in new[] { "key: C", "key: Space", "key: K\nkey: L" }) { r = Do(d, k); c.That(!r.Ok && r.Error.Contains("text is being edited") && Did(d) == "", k.Replace("\n", " ") + " while a name is typed"); } r = Do(d, "key: Ctrl+K"); c.That(r.Ok && Did(d) == "keys 11+4B", "with Ctrl it is no text");
            d = new FakeDesk { Program_ = "notepad", At = new FocusInfo { Kind = "edit" } }; r = Do(d, "key: c"); c.That(r.Ok, "elsewhere as before"); d = new FakeDesk { Program_ = "chrome", At = new FocusInfo { Kind = "edit", ClassName = "Chrome_RenderWidgetHostHWND" } };
#if MAC
            d.At.IsPage = true;
#endif
            c.Equal(null, ProgramPacks.Writing("chrome", "a - YouTube - Google Chrome", d.At), "the page itself is no text box"); c.That(ProgramPacks.Writing("chrome", "a - YouTube - Google Chrome", new FocusInfo { Kind = "edit", ClassName = "x" }) != null, "the comment box is one");
            d = new FakeDesk(); r = Do(d, "key: * x2\nkey: Ü"); c.That(r.Ok && Did(d) == "keys DF; keys DF; keys DD", "brush size on a Turkish keyboard: " + r.Error + Did(d)); d = new FakeDesk { Program_ = "chrome" }; r = Do(d, "key: Shift+."); c.That(r.Ok && Did(d) == "keys 10+BE", "faster: " + r.Error + Did(d));
            d = new FakeDesk { Program_ = "adobe premiere pro" }; asked.Clear(); r = Do(d, "key: Delete", asked, false); c.That(!r.Ok && asked.Count == 1, "delete asks"); asked.Clear(); r = Do(d, "key: Alt+Backspace", asked); c.That(r.Ok && asked.Count == 0 && Did(d) == "keys 12+08", "ripple delete can be undone and does not ask: " + Did(d));
            c.That(PlanText.Acts("menu: a > b"), "a menu command acts");
        }

        // ---- a real menu bar, in a window that is never shown

#if !MAC
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool AppendMenu(IntPtr menu, uint flags, IntPtr id, string text);
        [DllImport("user32.dll")] static extern IntPtr CreateMenu(); [DllImport("user32.dll")] static extern IntPtr CreatePopupMenu(); [DllImport("user32.dll")] static extern bool SetMenu(IntPtr h, IntPtr menu); [DllImport("user32.dll")] static extern bool EnableMenuItem(IntPtr menu, uint item, uint flags);
        sealed class Bar : System.Windows.Forms.NativeWindow
        {
            public List<int> Given = new List<int>(); public IntPtr Fresh; public bool Ready; public int Opened;
            protected override void WndProc(ref System.Windows.Forms.Message m) { if (m.Msg == 0x117) { Opened++; if (m.WParam == Fresh) EnableMenuItem(Fresh, 3, Ready ? 0u : 1u); } if (m.Msg == 0x111) { lock (Given) Given.Add((int)((long)m.WParam & 0xFFFF)); return; } base.WndProc(ref m); }
        }
#endif

#if !MAC
        static void Native_(Check c)
        {
            var b = new Bar(); IntPtr top = IntPtr.Zero; var up = new System.Threading.ManualResetEvent(false); IntPtr window = IntPtr.Zero;
            var t = new System.Threading.Thread(delegate()
            {
                b.CreateHandle(new System.Windows.Forms.CreateParams { Caption = "suzul menu test", X = -9000, Y = -9000, Width = 300, Height = 200, Style = 0x00CF0000 }); top = CreateMenu(); IntPtr file = CreatePopupMenu(), edit = CreatePopupMenu(), group = CreatePopupMenu();
                AppendMenu(file, 0, new IntPtr(1), "&Kaydet\tCtrl+S"); AppendMenu(file, 0, new IntPtr(2), "Farklı Dışa Aktar..."); AppendMenu(edit, 0, new IntPtr(3), "Se&çimi Kaldır"); AppendMenu(edit, 0x800, IntPtr.Zero, null); AppendMenu(edit, 0, new IntPtr(4), "Add Position Keyframe"); AppendMenu(edit, 0x10, group, "Edit Actions"); AppendMenu(group, 0, new IntPtr(5), "Close Gap");
                AppendMenu(top, 0x10, file, "&Dosya"); AppendMenu(top, 0x10, edit, "Dü&zenle"); SetMenu(b.Handle, top); b.Fresh = edit; window = b.Handle; up.Set(); System.Windows.Forms.Application.Run();
            }) { IsBackground = true }; t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); if (!up.WaitOne(5000)) { c.That(false, "the test window did not start"); return; }
            try
            {
                Func<string, MenuEntry> find = delegate(string s) { return NativeMenu.Find(window, s.Split('>').Select(x => x.Trim()).ToArray()); };
                var e = find("Dosya > Kaydet"); c.That(e != null && !e.Grey && e.Path == "Dosya > Kaydet", "found without & and shortcut"); if (e != null) NativeMenu.Give(window, e); e = find("dosya > farkli disa aktar"); c.That(e != null, "without accents and dots"); if (e != null) NativeMenu.Give(window, e);
                e = find("Düzenle > Seçimi Kaldır"); c.That(e != null && e.Grey, "grey as the program says when it opens"); b.Ready = true; e = find("Düzenle > Seçimi Kaldır"); c.That(e != null && !e.Grey, "and not grey later"); e = find("Düzenle > Add * Keyframe"); c.That(e != null && e.Leaf == "Add Position Keyframe", "any words between"); if (e != null) NativeMenu.Give(window, e); e = find("Düzenle > Close Gap"); c.That(e != null && e.Path == "Düzenle > Close Gap", "moved into a group"); if (e != null) NativeMenu.Give(window, e);
                c.That(find("Düzenle > Yapıştır") == null && find("Yok > Kaydet") == null && find("Dosya > Düzenle") == null, "what is not there"); c.That(NativeMenu.Top(window).Contains("dosya"), "the language of the bar"); c.Equal(true, (object)turkishOf(window), "Turkish by its menu");
                for (int i = 0; i < 100; i++) { lock (b.Given) if (b.Given.Count >= 4) break; System.Threading.Thread.Sleep(10); } lock (b.Given) c.Equal("1,2,4,5", string.Join(",", b.Given.ConvertAll(x => x.ToString()).ToArray()), "the commands arrive");
                c.That(NativeMenu.Find(new IntPtr(1), new[] { "a", "b" }) == null, "a window that is gone");
            }
            finally { Native.Post(window, 0x12, IntPtr.Zero, IntPtr.Zero); t.Join(2000); }
        }
#else
        static void Native_(Check c) { }
#endif
        static readonly Func<IntPtr, bool?> turkishOf = ProgramPacks.Turkish;        // the real one, before the tests put theirs in its place

        // ---- through the assistant

        sealed class Shell : IShell { public List<string> Said = new List<string>(); public volatile string Last = ""; public void Status(StatusKind k, string t) { if (k == StatusKind.Done || k == StatusKind.Warning || k == StatusKind.Error) Last = t; } public void Partial(string w) { } public void Level(double l) { } public void Activity(string s) { } public void Brain(bool on) { } public bool Confirm(string q, Func<bool> s) { return false; } public void Answer(string t, Rect? about) { lock (Said) Said.Add(t); } }
        sealed class Mute : ISpeaker { public void Say(string t) { } public void Stop() { } }
        sealed class Record : IHands { public List<string> Plans = new List<string>(); readonly List<AppEntry> apps = new List<AppEntry>(); public List<AppEntry> Apps { get { return apps; } } public PlanResult Run(string plan, PlanContext x) { lock (Plans) Plans.Add(plan); return new PlanResult { Ok = true }; } }

        static void Whole(Check c)
        {
            var shell = new Shell(); var hands = new Record(); var eyes = new FakeEyes { Target = Main }; string program = "adobe premiere pro"; string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "suzul-packs-" + Guid.NewGuid().ToString("N") + ".json");
            using (var a = new Assistant(eyes, hands, intents, new PlanMemory(file), shell, new Mute()) { Foreground = delegate { return Main; }, ProgramOf = delegate { return program; }, TitleOf = delegate { return "kurgu"; } })
            {
                Action<string> say = delegate(string s) { shell.Last = ""; a.Submit(s, InputSource.Typed); for (int i = 0; i < 300 && (a.Busy || shell.Last == ""); i++) System.Threading.Thread.Sleep(10); };
                say("buradan kes"); lock (hands.Plans) c.Equal("key: Ctrl+K", string.Join(";", hands.Plans.ToArray()), "Premiere in front"); c.That(a.Preview("jilet aracı", InputSource.Voice).Plan == "key: C", "while speaking"); c.That(a.SpeechHint().Contains("buradan kes"), "speech recognition knows the words");
                say("bu programda neler yapabilirsin"); lock (shell.Said) c.That(shell.Said.Count == 1 && shell.Said[0].StartsWith("Premiere açıkken"), "the list on the card");
                var brain = System.Threading.Tasks.Task.Run(delegate { return a.Wait(8000, System.Threading.CancellationToken.None); }); for (int i = 0; i < 200 && !a.BrainConnected; i++) System.Threading.Thread.Sleep(5);
                a.Submit("altyazı ekle", InputSource.Typed); c.That(brain.Wait(8000), "Claude is asked"); string text = brain.IsCompleted ? brain.Result : ""; c.That(text.Contains("COMMAND: altyazı ekle") && text.Contains("HINTS (Premiere, from Süzül)") && text.Contains("Captions"), "with the note about the program: " + text); a.Stop(null);
                program = "notepad"; brain = System.Threading.Tasks.Task.Run(delegate { return a.Wait(8000, System.Threading.CancellationToken.None); }); System.Threading.Thread.Sleep(50); a.Submit("buradan kes", InputSource.Typed); c.That(brain.Wait(8000) && brain.Result.Contains("COMMAND: buradan kes") && !brain.Result.Contains("HINTS"), "another program: Claude decides, without a note"); a.Stop(null); lock (hands.Plans) c.Equal(1, hands.Plans.Count, "nothing was pressed there");
            }
        }
    }
}
