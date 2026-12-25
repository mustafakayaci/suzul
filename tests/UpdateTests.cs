// News about a newer Süzül: asked once a day, told once, and nothing when it is switched off. Nobody is asked for real here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Suzul
{
    static class UpdateTests
    {
        const string Project = "https://github.com/x/y", Tag = Project + "/releases/tag/v";
        sealed class Rig : IDisposable
        {
            public DateTime Now = new DateTime(2026, 3, 4, 11, 0, 0, DateTimeKind.Utc); public string Newest = Tag + "1.3.0"; public int Asked; public readonly List<string> Told = new List<string>(); public readonly UpdateNews U; public readonly Intents I; public readonly Helpers H; public readonly string Home;
            public Rig(string home = null, string project = Project) { Home = home ?? Path.Combine(Settings.Home, "updates-" + Guid.NewGuid().ToString("N").Substring(0, 8)); H = new Helpers(Home); U = H.Updates = new UpdateNews(Path.Combine(Home, "updates.json"), project) { Clock = delegate { return Now; }, Mine = new Version(1, 3, 0, 0), Tell = Told.Add, Ask = delegate(string p) { Asked++; if (p != Project + "/releases/latest") Told.Add("asked " + p); return Newest; } }; I = new Intents(H); }
            public string Say(string words) { IntentResult r = I.Resolve(words, new IntentContext()); if (r.Act != null) r = r.Act(new ActContext()) ?? new IntentResult(); return r.Plan ?? r.Reply ?? "-"; }
            public void Dispose() { H.Dispose(); }
        }

        public static void Run(Check c)
        {
            string was = Settings.Current.Language; bool on = Settings.Current.TellUpdates; try
            {
                Settings.Current.Language = "tr"; c.That(new Settings().TellUpdates, "on for a new Süzül"); foreach (string s in new[] { Tag + "1.4.0", Tag.Replace("tag/v", "tag/") + "1.4.0" }) c.Equal(new Version(1, 4, 0), UpdateNews.In(s), "version in " + s); foreach (string s in new[] { null, "", Project + "/releases", Tag + "1.4", Tag + "1.4.0-beta", Tag + "1.4.0/x", "https://github.com/login" }) c.Equal(null, UpdateNews.In(s), "no version in " + s);
                string home; using (var r = new Rig())
                {
                    home = r.Home; r.U.Check(); c.That(r.Asked == 1 && r.Told.Count == 0, "the same version is no news"); r.U.Check(); r.Now = r.Now.AddHours(23); r.U.Check(); c.Equal(1, r.Asked, "once a day"); r.Newest = Tag + "1.4.0"; r.Now = r.Now.AddHours(2); r.U.Check(); c.Equal("Süzül 1.4.0 çıktı, sende 1.3.0 var. “Süzül'ü güncelle” dersen indirme sayfasını açarım.", string.Join("|", r.Told), "a new one is told"); r.Now = r.Now.AddDays(2); r.U.Check(); c.That(r.Asked == 3 && r.Told.Count == 1, "each version once");
                }
                using (var r = new Rig(home)) { r.Now = r.Now.AddDays(9); r.Newest = Tag + "1.4.0"; r.U.Check(); c.Equal(0, r.Told.Count, "also after a restart"); r.Newest = Tag + "1.10.0"; r.Now = r.Now.AddDays(2); r.U.Check(); c.That(r.Told.Count == 1 && r.Told[0].StartsWith("Süzül 1.10.0"), "ten comes after nine"); r.Newest = Tag + "1.2.0"; r.Now = r.Now.AddDays(2); r.U.Check(); c.Equal(1, r.Told.Count, "an older one is no news"); }
                using (var r = new Rig()) { r.Newest = null; r.U.Check(); r.U.Check(); c.That(r.Asked == 2 && r.Told.Count == 0, "without internet it asks again an hour later and says nothing"); c.That(r.Say("yeni sürüm var mı").StartsWith("Yeni sürüm var mı bakamadım"), "asked by the user it says so"); }
                using (var r = new Rig()) { Settings.Current.TellUpdates = false; r.Newest = Tag + "9.0.0"; r.U.Check(); c.Equal(0, r.Asked, "off: nobody is asked"); c.That(r.Say("güncel misin").StartsWith("Süzül 9.0.0 çıktı") && r.Asked == 1, "off: only when the user asks"); Settings.Current.TellUpdates = true; }
                using (var r = new Rig(null, null)) { r.U.Check(); c.That(r.Asked == 0 && r.Say("yeni sürüm var mı") == "-", "without an address nothing is asked"); }
                using (var r = new Rig())
                {
                    foreach (string s in "Süzül'ün yeni sürümü var mı?|yeni sürüm çıktı mı|süzül güncel mi|güncel misin|is there a new version of süzül|are you up to date".Split('|')) c.Equal("Sende en yenisi var: Süzül 1.3.0.", r.Say(s), "words: " + s); foreach (string s in "süzül'ü güncelle|Süzül'ü günceller misin|kendini güncelle|yeni sürümü indir|update süzül".Split('|')) c.Equal("open: " + Project + "/releases/latest", r.Say(s), "words: " + s); foreach (string s in "hangi sürümsün|sürümün ne|what version are you".Split('|')) c.Equal("Süzül 1.3.0", r.Say(s), "words: " + s);
                    foreach (string s in "Windows'u güncelle|güncelleme var mı|Chrome'u güncelle|uygulamaları güncelle|update windows|update this|yeni sürümü yaz".Split('|')) c.That(!r.Say(s).StartsWith("open: https") && !r.Say(s).StartsWith("Sende"), "words: something else: " + s + " " + r.Say(s));
                }
                foreach (string code in new[] { "de", "zh" }) { Settings.Current.Language = code; using (var r = new Rig()) { r.Say(code == "de" ? "Gibt es eine neue Version?" : "有新版本吗"); c.Equal(1, r.Asked, code + ": looks"); c.That(r.Say(code == "de" ? "Aktualisiere Süzül" : "更新Süzül").StartsWith("open: https://github.com/"), code + ": opens the page"); } }
            }
            finally { Settings.Current.Language = was; Settings.Current.TellUpdates = on; }
        }
    }
}
