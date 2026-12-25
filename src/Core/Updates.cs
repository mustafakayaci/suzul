// "Süzül 1.4.0 çıktı": once a day Süzül looks at the page of its releases on GitHub and tells about a new version, one time for each. Nothing about the
// user or this PC goes along, not even which version it is. Nothing is downloaded or installed: "Süzül'ü güncelle" opens the page. Off in Settings > About.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace Suzul
{
    /// <summary>What is remembered about it. Looked: when it was asked last, UTC. Told: the version the user has heard about.</summary>
    public sealed class UpdateNote { public string Looked { get; set; } public string Told { get; set; } }

    public sealed class UpdateNews : IDisposable
    {
        internal const int FirstMs = 180000, AgainMs = 3600000; const double Hours = 24;
        readonly string page; readonly ListFile<UpdateNote> file; readonly object gate = new object(); UpdateNote note; Timer timer; bool closed;
        internal Func<DateTime> Clock = delegate { return DateTime.UtcNow; };
        internal Version Mine = typeof(UpdateNews).Assembly.GetName().Version;
        /// <summary>Where the page of the newest release leads to; null: nobody could be reached. The tests put their own here.</summary>
        internal Func<string, string> Ask = Look;
        /// <summary>A new version, said once. Any thread.</summary>
        public Action<string> Tell = delegate { };

        /// <summary>project: the address of the source, "https://github.com/x/y"; null: there is none, and nothing is ever asked.</summary>
        public UpdateNews(string path, string project)
        {
            page = project == null ? null : project.TrimEnd('/') + "/releases/latest"; file = new ListFile<UpdateNote>(path); note = file.Load().FirstOrDefault(delegate(UpdateNote n) { return n != null; }) ?? new UpdateNote();
        }
        public void Start() { lock (gate) if (page != null && timer == null && !closed) timer = new Timer(delegate { try { Check(); } catch (Exception e) { ErrorLog.Write("updates", e); } }, null, FirstMs, AgainMs); }
        public void Dispose() { lock (gate) { closed = true; if (timer != null) timer.Dispose(); timer = null; } }

        /// <summary>Asks when it is time and the user wants it.</summary>
        internal void Check()
        {
            if (!Settings.Current.TellUpdates || page == null) return; DateTime last, now = Clock(); lock (gate) if (DateTime.TryParse(note.Looked, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out last) && last <= now && (now - last).TotalHours < Hours) return;
            Version v = Newest(); if (v == null) return; string say = null; lock (gate) { if (closed) return; note.Looked = now.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture); if (v > Three(Mine) && note.Told != v.ToString()) { note.Told = v.ToString(); say = Out(v); } file.Save(new List<UpdateNote> { note }); } if (say != null) Tell(say);
        }

        static Version Three(Version v) { return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }
        static readonly Regex tag = new Regex(@"/releases/tag/v?(\d{1,4}\.\d{1,4}\.\d{1,4})$", RegexOptions.CultureInvariant);
        /// <summary>The version in ".../releases/tag/v1.4.0"; null for every other address.</summary>
        internal static Version In(string address) { Match m = tag.Match(address ?? ""); return m.Success ? new Version(m.Groups[1].Value) : null; }
        Version Newest() { return page == null ? null : In(Ask(page)); }

        /// <summary>GitHub answers with the address of the newest release; the page itself is not fetched.</summary>
        static string Look(string page)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var r = (HttpWebRequest)WebRequest.Create(page); r.Method = "HEAD"; r.AllowAutoRedirect = false; r.UserAgent = "Suzul"; r.Timeout = r.ReadWriteTimeout = 15000;
            try { using (WebResponse a = r.GetResponse()) return a.Headers["Location"]; } catch (WebException) { return null; } catch (IOException) { return null; }
        }

        string Out(Version v) { return Settings.L("Süzül " + v + " çıktı, sende " + Three(Mine) + " var. “Süzül'ü güncelle” dersen indirme sayfasını açarım.", "Süzül " + v + " is out, you have " + Three(Mine) + ". Say “update Süzül” and I'll open the download page."); }
        /// <summary>For the user who asked. It takes a moment, so not on the thread of the window.</summary>
        public string Answer()
        {
            Version v = Newest(); if (v == null) return Settings.L("Yeni sürüm var mı bakamadım, GitHub'a ulaşamadım. Sende Süzül " + Three(Mine) + " var.", "I could not reach GitHub to look for a new version. You have Süzül " + Three(Mine) + ".");
            if (v <= Three(Mine)) return Settings.L("Sende en yenisi var: Süzül " + Three(Mine) + ".", "You have the newest one: Süzül " + Three(Mine) + "."); lock (gate) { note.Told = v.ToString(); file.Save(new List<UpdateNote> { note }); } return Out(v);
        }

        static readonly Sentences words = new Sentences()
            .Add("check", "(süzül'ün/senin/süzül için/) yeni (sürümün/sürümü/bir sürümün/bir sürümü/sürüm/bir sürüm) (var mı/çıktı mı); (süzül/sen) güncel (mi/misin); güncel misin; (süzül'ün/süzül için/) güncellemesi var mı; süzül (güncellemesi/güncellemelerini) (var mı/kontrol et); (is there/do you have) (a new version/an update) (/of süzül/for süzül); (are you/is süzül) up to date; check for (süzül updates/updates of süzül/a new version/a new version of süzül); (any/) (new version/updates) (of/for) süzül")
            .Add("open", "süzül'ü (güncelle/güncelleştir/yenile); kendini (güncelle/güncelleştir); (süzül'ün/) yeni (sürümünü/sürümü) (indir/aç/göster/kur); update (süzül/yourself); (get/download/open/show/install) the (new/newest/latest) version (/of süzül)")
            .Add("mine", "(sen/süzül/) (hangi/kaçıncı) sürüm (/sün/bu); hangi sürümsün; (senin/süzül'ün/) (sürümün/sürümü) (ne/kaç/nedir); süzül sürümü; (what/which) version (are you/is this/of süzül is this/do i have/of süzül do i have); (what's/what is) your version");
        /// <summary>null: these words are about something else.</summary>
        internal IntentResult Resolve(List<Word> l, string source)
        {
            string what = words.Find(l); if (what == null) { List<Word> all = Word.Read(source); what = all == null || all.Count > 9 ? null : words.Find(all); } if (what == null || page == null) return null;           // the name at the beginning or the end was taken for a greeting
            if (what == "open") return new IntentResult { Plan = "open: " + page, Complete = true }; if (what == "mine") return Helpers.Say("Süzül " + Three(Mine), true); return new IntentResult { Complete = true, Act = delegate(ActContext c) { c.Tell(Settings.L("GitHub'a bakıyorum", "Looking at GitHub")); return Helpers.Say(Answer(), true); } };
        }
    }
}
