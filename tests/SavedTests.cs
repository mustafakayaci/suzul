// Texts under a name: "imzamı yapıştır". "=> -" is about something else and must stay what it was.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Suzul
{
    static class SavedTests
    {
        static readonly string[] apps = "Google Chrome|Not Defteri|Word|Spotify".Split('|');
        sealed class Rig : IDisposable
        {
            public readonly Helpers H; public readonly Intents I; public readonly string Home; public readonly List<string> Asked = new List<string>(); public bool Yes = true; public string Selected, Copied; public long Ms = 1000000;
            public Rig(string home = null)
            {
                Home = home ?? Path.Combine(Settings.Home, "saved-" + Guid.NewGuid().ToString("N").Substring(0, 8)); H = new Helpers(Home); H.Follow.Clock = delegate { return Ms; };
                H.Saved = new SavedTexts(Path.Combine(Home, "texts.json")) { Follow = H.Follow, Selected = delegate { return Selected; }, Copied = delegate { return Copied; } }; I = new Intents(H);
            }
            public static IntentContext Context(InputSource source) { var c = new IntentContext { Source = source, Now = new DateTime(2026, 3, 4, 14, 5, 0) }; foreach (string a in apps) c.Apps.Add(new AppEntry { Name = a, Id = a }); return c; }
            public string Say(string words, InputSource source = InputSource.Typed)
            {
                IntentResult r = I.Resolve(words, Context(source)); if (r.Act != null) r = r.Act(new ActContext { Ask = delegate(string q) { Asked.Add(q); return Yes; } }) ?? new IntentResult();
                return r.Plan != null ? r.Plan.Replace("\n", " ; ") : r.Reply ?? (r.Instead != null ? "Claude: " + r.Instead : "-");
            }
            public void Dispose() { H.Dispose(); }
        }
        static void Rows(Check c, string part, Rig r, string rows) { foreach (string row in rows.Split('|')) { int i = row.LastIndexOf(" => ", StringComparison.Ordinal); c.Equal(row.Substring(i + 4).Trim(), r.Say(row.Substring(0, i).Trim()), part + " \"" + row.Substring(0, i).Trim() + "\""); } }

        public static void Run(Check c)
        {
            string was = Settings.Current.Language;
            try { Settings.Current.Language = "tr"; Keeps(c); Writes(c); Leaves(c); Refuses(c); Settings.Current.Language = "en"; English(c); Others(c); }
            finally { Settings.Current.Language = was; }
        }

        static void Keeps(Check c)
        {
            string home; using (var r = new Rig())
            {
                home = r.Home; c.That(r.Say("imzam şu: Saygılarımla, Ali Veli").StartsWith("Sakladım."), "keep: given: " + r.Say("imzamı göster")); c.Equal("Bunu “imzam” adıyla saklayayım mı?\nSaygılarımla, Ali Veli", r.Asked[0], "keep: shows what it keeps"); c.Equal("Saygılarımla, Ali Veli", r.H.Saved.Of("saved:imzam"), "keep: the text as it was written");
                foreach (string s in "adresim şu olsun: Atatürk Cad. No: 5, İzmir~IBAN'ım şu: TR33 0006 1005 1978 6457 8413 26~hazır metin kargo: Kargonuz yola çıktı.~teşekkür metni: Bizi seçtiğiniz için teşekkürler!~şunu toplantı daveti olarak kaydet: Yarın 10'da görüşelim.~web sitem: https://ornek.com".Split('~')) c.That(r.Say(s).StartsWith("Sakladım."), "keep: " + s + " -> " + r.Say(s)); c.Equal(7, r.H.Saved.All().Count, "keep: " + string.Join(",", r.H.Saved.All().Select(x => x.Name)));
                c.Equal("Atatürk Cad. No: 5, İzmir", r.H.Saved.Of("saved:adresim"), "keep: a colon inside"); c.Equal("https://ornek.com", r.H.Saved.Of("saved:websitem"), "keep: a link");
                r.Selected = "Satır bir\r\nSatır iki"; c.That(r.Say("bu metni kapanış olarak kaydet").StartsWith("Sakladım."), "keep: selected"); c.Equal("Satır bir\nSatır iki", r.H.Saved.Of("saved:kapanış"), "keep: lines"); c.That(r.Say("bunu imzam olarak kaydet").StartsWith("Sakladım."), "keep: this as my signature"); c.That(r.Asked.Last().StartsWith("“imzam” zaten var."), "keep: replacing says so"); c.Equal("“imzam” eskisi gibi.", r.Say("geri al"), "keep: and back"); c.Equal("Saygılarımla, Ali Veli", r.H.Saved.Of("saved:imzam"), "keep: the old text is back");
                r.Copied = "kopya"; c.That(r.Say("kopyaladığımı deneme metni olarak sakla").StartsWith("Sakladım."), "keep: copied"); r.Selected = null; c.That(r.Say("bunu imzam olarak sakla").StartsWith("Seçili bir yazı göremedim"), "keep: nothing selected"); c.That(r.Say("bunu hazır metin olarak kaydet").StartsWith("Seçili bir yazı"), "keep: without a name"); r.Yes = false; c.Equal("Tamam, saklamadım.", r.Say("sloganım şu: deneme"), "keep: no is no");
            }
            using (var r = new Rig(home)) { c.Equal(9, r.H.Saved.All().Count, "keep: after a restart"); c.That(r.Say("hazır metinlerim neler").StartsWith("Hazır metinlerin:\n• adresim → Atatürk Cad."), "keep: list: " + r.Say("hazır metinlerim neler")); c.That(r.Say("kargo metnini sil").StartsWith("“kargo” metnini sildim"), "keep: delete"); c.Equal("“kargo” geri geldi.", r.Say("geri al"), "keep: undelete"); }
            using (var r = new Rig()) c.That(r.Say("hazır metinlerimi göster").StartsWith("Henüz hazır metnin yok"), "keep: none yet");
        }

        static void Writes(Check c)
        {
            using (var r = new Rig())
            {
                r.H.Saved.Add("imzam", "A"); r.H.Saved.Add("IBAN", "TR1"); r.H.Saved.Add("ev adresi", "B"); r.H.Saved.Add("teşekkür", "C"); r.H.Saved.Add("kitabım", "D");
                Rows(c, "write", r, "imzamı yapıştır => paste: saved:imzam|İmzamı yapıştırır mısın? => paste: saved:imzam|buraya imzamı yapıştır => paste: saved:imzam|imzamı yaz => paste: saved:imzam|imzamı ekle => paste: saved:imzam|imza yapıştır => paste: saved:imzam|imza metnini yapıştır => paste: saved:imzam|IBAN'ımı yaz => paste: saved:iban|ibanımı yapıştır => paste: saved:iban|ıbanımı yapıştır lütfen => paste: saved:iban|ev adresimi yaz => paste: saved:evadresi|teşekkür metnini yaz => paste: saved:tesekkur|teşekkür hazır metnini yapıştır => paste: saved:tesekkur|kitabımı yapıştır => paste: saved:kitabim|kitap metnini yapıştır => paste: saved:kitabim");
                Rows(c, "write: together", r, "yeni satıra geç ve imzamı yapıştır => -|Word'ü aç ve imzamı yapıştır => open: Word ; paste: saved:imzam|her şeyi seç ve imzamı yapıştır => key: ctrl+a ; paste: saved:imzam");
                c.Equal("**IBAN**\nTR1", r.Say("IBAN'ım ne?"), "ask: my number"); c.Equal("**imzam**\nA", r.Say("imzamı göster"), "ask: show"); c.Equal("-", r.Say("telefonum ne"), "ask: not kept"); r.Say("mail sonu dediğimde imzamı yapıştır"); c.Equal("paste: saved:imzam", r.Say("mail sonu"), "write: from a routine"); c.That(r.Asked.Last().Contains("• Hazır metni yapıştır: imzam"), "write: a routine says it: " + r.Asked.Last());
                c.That(r.H.Saved.IsNamed("saved:imzam", "mailin sonuna imzamı koy") && !r.H.Saved.IsNamed("saved:iban", "şu formu doldur"), "write: named by the user, or by somebody else");
            }
            using (var r = new Rig()) { c.That(r.Say("imzamı yapıştır").StartsWith("Bu yazı bende yok"), "write: tells how to teach it"); Rows(c, "write: none kept", r, "merhaba yaz => type: merhaba|resmi yapıştır => -|yapıştır => key: ctrl+v"); }
        }

        static void Leaves(Check c)
        {
            using (var r = new Rig())
            {
                r.H.Saved.Add("imza", "A"); r.H.Saved.Add("rapor", "B"); r.Selected = "seçili"; Rows(c, "leave", r, "imza yaz => -|rapor yaz => -|bunu rapor olarak kaydet => -|sorum şu: fotosentez nedir => -|isteğim şu: bana bir şiir yaz => -|imza at => -|imzala => -|raporu sil => -|raporu göster => -|rapor ne => -|not: süt al => -|yaz: imzam şu => type: imzam şu|bunu düzelt => -|bunu kopyala => key: ctrl+c|adresi yapıştır => -");
                c.Equal(0, r.Asked.Count, "leave: nobody was asked");
            }
        }

        static void Refuses(Check c)
        {
            using (var r = new Rig())
            {
                foreach (string s in "şifrem metni: 12345~hazır metin wifi şifresi: abc~hazır metin pin: 1234~hazır metin kartım: 4111 1111 1111 1111~hazır metin kart numaram: 12".Split('~')) c.That(r.Say(s).StartsWith("Şifre ve kart numarası saklamam"), "refuse: " + s + " -> " + r.Say(s)); c.Equal(0, r.H.Saved.All().Count, "refuse: nothing is kept");
                c.That(!SavedTexts.HasCard("TR33 0006 1005 1978 6457 8413 26") && !SavedTexts.HasCard("0532 111 22 33") && !SavedTexts.HasCard("4111 1111 1111 1112") && SavedTexts.HasCard("no 4111-1111-1111-1111."), "refuse: only card numbers"); c.That(r.H.Saved.Add("a", "x") != null && r.H.Saved.Add("ad", " ") != null && r.H.Saved.Add("ad", new string('x', 4001)) != null && r.H.Saved.Add("bir iki üç dört beş altı", "x") != null && r.H.Saved.Add("ad", new string('x', 4000)) == null, "refuse: too short, empty, too long");
            }
            string full = Path.Combine(Settings.Home, "saved-full"); Directory.CreateDirectory(full); File.WriteAllText(Path.Combine(full, "texts.json"), "[" + string.Join(",", Enumerable.Range(0, 120).Select(i => "{\"Name\":\"metin " + i + "\",\"Text\":\"x\"}")) + "]"); using (var r = new Rig(full)) c.That(r.H.Saved.All().Count == SavedTexts.Most && r.H.Saved.Add("bir tane daha", "x") != null, "refuse: not without end");
            string bad = Path.Combine(Settings.Home, "saved-bad"); Directory.CreateDirectory(bad); File.WriteAllText(Path.Combine(bad, "texts.json"), "[{\"Name\":\"iyi\",\"Text\":\"x\"},null,{\"Name\":\"şifre\",\"Text\":\"y\"},{\"Name\":\"iyi\",\"Text\":\"z\"}]"); using (var r = new Rig(bad)) c.Equal("iyi=x", string.Join(",", r.H.Saved.All().Select(x => x.Name + "=" + x.Text)), "refuse: odd entries of the file");
            File.WriteAllText(Path.Combine(bad, "routines.json"), "[{\"Name\":\"iş modu\",\"Does\":\"sesi kıs\",\"Steps\":[{\"Do\":\"key: tab\",\"At\":{\"Width\":\"geniş\"}}]}]"); using (var r = new Rig(bad)) c.That(r.H.Problem != null && r.H.Routines.All().Count == 0, "refuse: a file with a word where a number belongs does not stop Süzül");
            foreach (string p in new[] { "paste: saved:imza", "paste: previous" }) c.Equal("paste", PlanParser.Parse(p)[0].Op, "step: " + p); foreach (string p in new[] { "paste: saved:", "paste: imza" }) { bool no = false; try { PlanParser.Parse(p); } catch (PlanException) { no = true; } c.That(no, "step: refuses " + p); }
        }

        static void English(Check c)
        {
            using (var r = new Rig())
            {
                foreach (string s in "my signature is: Best regards, Ann~my address: 5 High Street~save text invoice note: Payable in 14 days.".Split('~')) c.That(r.Say(s).StartsWith("Saved."), "english: " + s + " -> " + r.Say(s)); r.Selected = "sel"; c.That(r.Say("save this as my slogan").StartsWith("Saved."), "english: selected");
                Rows(c, "english", r, "paste my signature => paste: saved:signature|insert my signature here => paste: saved:signature|type my address => paste: saved:address|paste the saved text invoice note => paste: saved:invoicenote|paste signature => paste: saved:signature|type signature => type: signature|save this as report => -|my question is: what is light => -|paste this => key: ctrl+v"); c.Equal("**address**\n5 High Street", r.Say("what is my address"), "english: ask"); c.Equal("**address**\n5 High Street", r.Say("what's my address?"), "english: ask, short"); c.That(r.Say("delete the saved text slogan").StartsWith("I deleted"), "english: delete"); c.That(r.Say("show my saved texts").StartsWith("Your saved texts:"), "english: list"); c.That(r.Say("paste my phone number").StartsWith("I don't have that text"), "english: how to teach");
            }
        }

        static void Others(Check c)
        {
            foreach (string code in new[] { "de", "zh" })
            {
                Settings.Current.Language = code; using (var r = new Rig())
                {
                    bool de = code == "de"; string name = de ? "Unterschrift" : "签名"; r.Selected = "sel"; r.Say(de ? "Speichere das als meine Unterschrift" : "把这个存为我的签名"); c.Equal(name, string.Join(",", r.H.Saved.All().Select(x => x.Name)), code + ": keep"); string step = "paste: saved:" + TextTools.Compact(name);
                    foreach (string s in de ? new[] { "Füge meine Unterschrift ein", "füg bitte meine Unterschrift hier ein", "meine Unterschrift einfügen" } : new[] { "粘贴我的签名", "把我的签名粘贴上", "请粘贴我的签名" }) c.Equal(step, r.Say(s), code + ": " + s); c.That(r.Say(de ? "Zeig meine gespeicherten Texte" : "我保存的文字有哪些").Contains(name), code + ": list");
                }
            }
        }
    }
}
