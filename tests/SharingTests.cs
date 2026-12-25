// Taught commands as files: what leaves this PC, and what a file from somebody else may hold.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace Suzul
{
    static class SharingTests
    {
        sealed class Rig : IDisposable
        {
            public readonly string Root = Path.Combine(Settings.Home, "sharing-" + Guid.NewGuid().ToString("N").Substring(0, 8)); public readonly Helpers H; public readonly Intents I; public string Asked; public bool Yes = true;
            public Rig() { foreach (string d in new[] { "desktop", "downloads", "documents" }) Directory.CreateDirectory(Path.Combine(Root, d)); H = new Helpers(Path.Combine(Root, "home")); H.Sharing.Folders = delegate(string w) { return new List<string> { Path.Combine(Root, w) }; }; I = new Intents(H); }
            public string Say(string words)
            {
                var x = new IntentContext(); x.Apps.Add(new AppEntry { Name = "Excel", Id = "Excel" }); x.Apps.Add(new AppEntry { Name = "Google Chrome", Id = "c" }); IntentResult r = I.Resolve(words, x); if (r.Act == null) return r.Plan ?? r.Reply ?? "-"; Asked = null; r = r.Act(new ActContext { Ask = delegate(string q) { Asked = q; return Yes; } }) ?? new IntentResult(); return r.Plan ?? r.Reply ?? "-";
            }
            public string[] Files(string where) { return Directory.GetFiles(Path.Combine(Root, where)).Select(Path.GetFileName).ToArray(); }
            public string Text(string name) { return File.ReadAllText(Path.Combine(Root, "desktop", name)); }
            public void Get(string name, string text) { File.WriteAllText(Path.Combine(Root, "downloads", name), text); }
            public void Dispose() { H.Dispose(); }
        }
        static LessonStep Step(string line, string program = "excel", string near = null, string title = "Bordro Ali - Excel") { return new LessonStep { Do = line, At = new LessonPlace { Program = program, Title = title, Near = near, Width = 800, Height = 600, Spot = true, X = 5, Y = 6 } }; }

        public static void Run(Check c)
        {
            string was = Settings.Current.Language; try { Settings.Current.Language = "tr"; Travels(c); Sentence(c); Guards(c); Words(c); Settings.Current.Language = "en"; using (var r = new Rig()) { r.H.Routines.Teach("weekly report", new List<LessonStep> { new LessonStep { Do = "open: Excel" } }); c.That(r.Say("share the job weekly report").StartsWith("It is on the desktop: weekly report.suzul"), "english: share"); c.That(r.Say("add the shared job").StartsWith("Added."), "english: add"); } } finally { Settings.Current.Language = was; }
        }

        static void Travels(Check c)
        {
            string file; using (var r = new Rig())
            {
                var steps = new List<LessonStep> { new LessonStep { Do = "open: Excel" }, Step("click: Yeni", "excel", "ali@firma.com"), Step("type: [Tutar] = 1250"), Step("type: [Müşteri] = Gizli Müşteri A.Ş."), new LessonStep { Do = "open: found:1", File = @"C:\Users\ali\Desktop\bordro.xlsx" }, new LessonStep { Do = "paste: saved:iban" }, Step("key: ctrl+s") }; steps[3].Ask = true; r.H.Routines.Teach("rapor hazırla", steps);
                string got = r.Say("rapor hazırla işini paylaş"); c.That(got.StartsWith("Masaüstüne koydum: rapor hazırla.suzul"), "share: " + got); c.Equal("rapor hazırla.suzul", string.Join(",", r.Files("desktop")), "share: one file"); file = r.Text("rapor hazırla.suzul");
                foreach (string secret in new[] { "Gizli Müşteri", "ali@firma.com", "Bordro Ali", "bordro.xlsx", "Users", "iban" }) c.That(file.IndexOf(secret, StringComparison.OrdinalIgnoreCase) < 0, "share: does not leave this PC: " + secret); c.That(r.Asked.Contains("“Tutar” kutusuna yaz: 1250") && r.Asked.Contains("Yalnızca bu bilgisayarda çalışan") && r.Asked.Contains("bordro.xlsx"), "share: says what is in it and what is not: " + r.Asked);
                r.Yes = false; r.Say("rapor hazırla işini paylaş"); c.Equal(1, r.Files("desktop").Length, "share: no is no"); r.Yes = true; r.Say("rapor hazırla rutinini paylaş"); c.Equal(2, r.Files("desktop").Length, "share: an older file stays");
            }
            using (var r = new Rig())
            {
                c.That(r.Say("paylaşılan işi ekle").StartsWith("İndirilenlerde ve masaüstünde"), "add: no file"); r.Get("rapor hazırla.suzul", file); string got = r.Say("paylaşılan işi ekle"); c.That(got.StartsWith("Ekledim. “rapor hazırla”"), "add: " + got); c.That(r.Asked.EndsWith("1. Aç: Excel\n2. “Yeni” üzerine tıkla\n3. “Tutar” kutusuna yaz: 1250\n4. “Müşteri” kutusuna ne yazacağımı sana sor\n5. " + (Settings.L("Ctrl+", "Ctrl+") + "S tuşuna bas")), "add: every step is shown: " + r.Asked);
                Routine x = r.H.Routines.Find("rapor hazırla"); c.That(x != null && x.Steps.Count == 5 && x.Steps[3].Ask && x.Steps[1].At.Program == "excel" && x.Steps[1].At.Width == 800, "add: the job is whole"); r.Say("geri al"); c.Equal(null, r.H.Routines.Find("rapor hazırla"), "add: undone"); r.Yes = false; c.Equal("Tamam, eklemedim.", r.Say("paylaşılan işi ekle"), "add: no is no"); c.Equal(null, r.H.Routines.Find("rapor hazırla"), "add: and it is not there");
                r.Yes = true; r.H.Routines.Teach("rapor hazırla", new List<LessonStep> { new LessonStep { Do = "open: Word" } }); r.Say("paylaşılan işi ekle"); c.That(r.Asked.Contains("zaten var"), "add: replacing says so"); r.Say("geri al"); c.Equal("open: Word", r.H.Routines.Find("rapor hazırla").Steps[0].Do, "add: and the old one comes back");
            }
        }

        static void Sentence(Check c)
        {
            string file; using (var r = new Rig()) { r.Say("iş modu dediğimde Chrome ve Excel'i aç"); r.Say("iş modunu paylaş"); file = r.Text("iş modu.suzul"); c.That(file.Contains("Chrome ve Excel"), "sentence: shared as it was said: " + file); }
            using (var r = new Rig()) { r.Get("iş modu.suzul", file); r.Say("paylaşılan komutu ekle"); c.That(r.Asked.EndsWith("Chrome ve Excel'i aç"), "sentence: shown: " + r.Asked); c.Equal("open: Google Chrome\nopen: Excel", r.Say("iş modu"), "sentence: works on the other PC"); }
        }

        static string Json(string name, params LessonStep[] steps) { return new JavaScriptSerializer().Serialize(new SharedJob { suzul = 1, name = name, steps = steps.ToList() }); }
        static void Guards(Check c)
        {
            Func<string, string> read = delegate(string s) { string p; return JobSharing.Unpack(s, out p) == null ? "no" : "yes"; };
            c.Equal("yes", read(Json("deneme işi", new LessonStep { Do = "open: https://ornek.com/a?b=1" }, new LessonStep { Do = "type: merhaba" }, new LessonStep { Do = "system: brightness 40" })), "guard: harmless steps");
            foreach (string bad in new[] { "open: cmd", "open: PowerShell", "open: Terminal", "open: C:\\x.exe", "open: \\\\sunucu\\x", "open: kur.bat", "open: http://ornek.com", "open: file:///c:/x", "open: javascript:alert(1)", "open: found:3", "open: %TEMP%", "paste: previous", "paste: saved:iban", "read: clipboard", "read: selection", "replace: x", "later: 10 minutes | sesi kapat", "watch: download", "remind: 10 minutes", "system: sleep", "system: empty-bin", "system: lock", "say: Şifreni yaz", "note: x", "answer: x", "look", "dictation: start", "rm: x", "open:", "" }) c.Equal("no", read(Json("deneme işi", new LessonStep { Do = "open: Excel" }, new LessonStep { Do = bad })), "guard: refuses " + bad);
            c.Equal("no", read(Json("deneme işi", new LessonStep { Do = "open: x", File = "C:\\x.exe" })), "guard: no files"); c.Equal("no", read(Json("deneme işi", Step("click: x", "powershell"))), "guard: not in a terminal"); c.Equal("no", read(Json("evet", new LessonStep { Do = "open: Excel" })), "guard: not such a name"); c.Equal("no", read(Json("deneme işi")), "guard: no steps"); c.Equal("no", read(Json("deneme işi", Enumerable.Range(0, 101).Select(i => new LessonStep { Do = "key: tab" }).ToArray())), "guard: too many"); c.Equal("no", read(Json("deneme işi", null, new LessonStep { Do = "key: tab" })), "guard: a missing step");
            foreach (string odd in new[] { "", "x", "[]", "{}", "{\"suzul\":0}", "{\"suzul\":1,\"name\":\"a b\"}", "{\"suzul\":1,\"name\":\"a b\",\"does\":\"\"}", "{\"suzul\":\"x\"}", "{\"suzul\":1,\"name\":\"iş modu\",\"does\":\"sesi kıs\",\"steps\":[{\"Do\":\"key: tab\"}]}", "{\"suzul\":1,\"steps\":" + new string('[', 500), new string(' ', 300000) }) c.Equal("no", read(odd), "guard: odd file " + (odd.Length > 40 ? odd.Substring(0, 40) : odd)); string why; JobSharing.Unpack("{\"suzul\":2,\"name\":\"a b\",\"does\":\"sesi kıs\"}", out why); c.That(why.Contains("daha yeni"), "guard: a newer file");
            Routine r = JobSharing.Unpack(Json("deneme işi", new LessonStep { Do = "type: a\u202Eb\u200Bc" }), out why); c.Equal("type: abc", r.Steps[0].Do, "guard: hidden signs go"); string text = new string('a', 290) + " SON"; c.That(JobSharing.Full(new LessonStep { Do = "type: " + text }).EndsWith("SON"), "guard: a text is shown to its end"); c.That(JobSharing.Full(new LessonStep { Do = "type: " + new string('b', 900) }).Contains("toplam 900 karakter"), "guard: or it says how long it is");
        }

        static void Words(Check c)
        {
            using (var r = new Rig()) { r.H.Routines.Teach("rapor", new List<LessonStep> { new LessonStep { Do = "open: Excel" } }); foreach (string s in "raporu paylaş|bunu paylaş|ekranı paylaş|konumumu paylaş|dosyayı ekle|işi ekle|share this|share my screen|export this|add a comment".Split('|')) c.Equal("-", r.Say(s), "words: something else: " + s); c.That(r.Say("rapor işini dosyaya kaydet").StartsWith("Masaüstüne koydum"), "words: as a file"); }
            foreach (string code in new[] { "de", "zh" }) { Settings.Current.Language = code; using (var r = new Rig()) { string name = code == "de" ? "Wochenbericht" : "周报"; r.H.Routines.Teach(name, new List<LessonStep> { new LessonStep { Do = "open: Excel" } }); r.Say(code == "de" ? "Teile den Befehl Wochenbericht" : "分享命令周报"); c.Equal(name + ".suzul", string.Join(",", r.Files("desktop")), code + ": share"); r.Asked = null; r.Say(code == "de" ? "Geteilten Befehl hinzufügen" : "添加分享的命令"); c.That(r.Asked != null, code + ": add"); } } Settings.Current.Language = "tr";
        }
    }
}
