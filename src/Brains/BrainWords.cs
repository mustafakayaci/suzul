// "Hangi beyni kullanıyorsun", "ChatGPT'ye geç", "beynini değiştir": answered here, because nobody else can. It changes only to what the user agreed to
// before and what is ready now; a service that is paid for by use is asked about every time. For everything else it opens the page of the settings.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace Suzul
{
    static class BrainWords
    {
        const string Gpt = "chatgpt/chat gpt/chat cpt/çet gpt/çetgpt/çet cipiti/gpt";
        static readonly Sentences phrases = Fill();
        static Sentences Fill()
        {
            var s = new Sentences()
                .Add("which", "(sen/şu an/şu anda/şimdi/) hangi (beyni/beyinle/beyin ile/beyin/yapay zekayı/yapay zekayla/yapay zeka ile/yapay zeka/modeli/modelle) (kullanıyorsun/kullanıyosun/çalışıyorsun/düşünüyorsun); (sen/) (hangi/ne) (yapay zekasın/modelsin); (senin/şu an/şu anda/süzül'ün/) beynin (ne/kim/hangisi/nedir); süzül'ün beyni (ne/kim/hangisi/nedir)")
                .Add("which", "(beynin/beyninde/arkanda/içinde) (hangi yapay zeka/hangi model/kim/ne) var; (kiminle/neyle) düşünüyorsun; (sen/) (claude/chatgpt/chat gpt/gemini) (musun/mısın/misin); (sen/) (claude'u/chatgpt'yi/chat gpt'yi/gemini'yi) mu kullanıyorsun; (sen/) (chatgpt'yi/chat gpt'yi/gemini'yi) mi kullanıyorsun")
                .Add("which", "(which/what) (brain/ai/model/ai model) (are you/do you use/are you using/are you running on/are you on); (what is/what's/which is/who is) your brain; (what/which) (ai/model/brain) is (this/that/behind this/behind you/in use/active); who (are you using/do you ask); what (are you running on/powers you); are you (claude/chatgpt/chat gpt/gemini)")
                .Add("page", "(beynini/süzül'ün beynini/yapay zekanı/yapay zekayı) (değiştir/seç/ayarla); (başka/başka bir) (beyne/yapay zekaya) geç; (başka/başka bir) (beyin/yapay zeka) (kullan/seç); (beyin/beyninin/beynin) (ayarları/ayarlarını aç/ayarlarını göster/ayarlarına gir)")
                .Add("page", "(change/switch/choose/pick/select/set up) (your/the/a/my) (brain/ai/model/ai model); (use/switch to/choose/try) (another/a different) (brain/ai/model); (open/show/show me) (your/the/) brain settings; (use/add/enter/connect/set/change) my (own/) (key/api key); (use/add/enter) an api key; where do i (put/enter/add) (my/the/an) (key/api key)");
            To(s, "claude", "claude/klod/claude uygulaması", "a/na"); To(s, "chatgpt", Gpt, "ye"); To(s, "openai", "openai/open ai", "ye"); To(s, "anthropic", "anthropic", "e"); To(s, "gemini", "gemini", "ye"); To(s, "openrouter", "openrouter/open router", "a");
            To(s, "local", "bilgisayarımdaki model/bilgisayardaki model/yerel model/kendi modelim/ollama/lm studio/the model on my pc/the model on my computer/the model on this pc/the local model/my local model/a local model/my own model", "e/ya/a");
            return s;
        }
        static void To(Sentences s, string service, string names, string endings)
        {
            foreach (string n in names.Split('/')) s.Add(service, "(beynini/) " + n + " (yap/olsun); " + n + " (kullan/ile düşün/ile çalış/ile devam et); (beynini/tekrar/yeniden/geri/) " + n + " (" + endings + ") (geç/geçir/geri dön/dön); (switch/go back/change/switch over/switch back/go) to " + n + "; (use/think with/work with/go with/try) " + n + "; (use/try) " + n + " (instead/from now on/again/as your brain); (switch/change/set) (your/the) brain to " + n);
        }

        /// <summary>Opens the page of the settings, at the question for this service; null: only the page.</summary>
        internal static Action<string> OpenPage = delegate { };
        /// <summary>null: it can answer now. Else why not, for the user.</summary>
        internal static Func<string, string> Missing = Lacks;

        /// <summary>null: these words are about something else.</summary>
        public static IntentResult Resolve(List<Word> all, IntentContext context)
        {
            if (context.Due || all.Count > 9) return null; var l = Polite.Strip(all); string what = phrases.Find(l); if (what == null) return null;
            if (what == "which") return Helpers.Say(Which(), true);
            if (what == "page") return Helpers.Do(delegate { OpenPage(null); return Settings.L("Ayarları açtım. Beynimi oradan seçebilirsin, şu an " + BrainNames.Within + ".", "I opened the settings. Choose my brain there; right now it is " + BrainNames.Within + "."); }, true);
            // A window of that name is open: "ChatGPT'ye geç" then means the window. Claude's own window is never touched, so there the words can only mean the brain.
            if (what != BrainNames.Claude && !TextTools.Norm(Polite.Join(l)).Contains("bey") && context.WindowNames().Any(n => Names(n, what))) return null;
            return Helpers.Do(delegate(ActContext c) { return Switch(what, c); }, true);
        }
        static bool Names(string window, string service)
        {
            string w = TextTools.Compact(window); return (service == BrainNames.Local ? new[] { "ollama", "lmstudio" } : new[] { TextTools.Compact(BrainNames.Title(service)) }).Any(w.Contains);
        }

        static string Which()
        {
            string s = BrainChoice.Service, how = !BrainNames.IsDirect(s) ? Settings.L("kendi üyeliğinle", "with your own plan") : s == "chatgpt" ? Settings.L("kendi planınla", "with your own plan") : BrainNames.CostsMoney(s) ? Settings.L("kendi anahtarınla", "with your own key") : "";
            return Settings.L("Ben Süzül. Kısa komutları kendim yaparım, geri kalanını " + BrainNames.To + " sorarım" + (how.Length > 0 ? ", " + how : "") + ". Değiştirmek istersen “beynini değiştir” de.", "I'm Süzül. I do short commands by myself. For the rest I ask " + BrainNames.Within + (how.Length > 0 ? ", " + how : "") + ". Say “change your brain” to choose another.");
        }

        static string Switch(string to, ActContext c)
        {
            string name = to == BrainNames.Local ? Settings.L("bilgisayarındaki model", "the model on your PC") : BrainNames.Title(to);
            if (BrainChoice.Service == to) return Settings.L("Zaten beynim " + name + ".", "My brain is " + name + " already.");
            if (to != BrainNames.Claude)
            {
                if (!BrainChoice.Agreed(BrainServices.Agreement(to))) { OpenPage(to); return Settings.L("Bunu önce senin onaylaman gerekiyor. Ayarları açtım, sorum orada.", "You need to agree to this first. I opened the settings; the question is there."); }
                string why = Missing(to); if (c.Cancelled()) return ""; if (why != null) { OpenPage(null); return why.TrimEnd('.', '。') + Settings.L(". Geçmedim, ayarları açtım.", ". I did not switch. The settings are open."); }
                if (BrainNames.CostsMoney(to) && !c.Ask(string.Format(Settings.L("Beynim {0} olsun mu? Kullandıkça kendi anahtarınla ödersin.", "Use {0} as my brain? You pay for what you use, with your own key."), name))) return Settings.L("Tamam, geçmedim.", "All right, I did not switch.");
                if (c.Cancelled()) return "";
            }
            string note = ""; BrainChoice.Service = to;
            try { Settings.Current.Save(); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; ErrorLog.Write("settings", e); note = Settings.L(" Bunu kaydedemedim, Süzül kapanana kadar geçerli.", " I could not save this, so it lasts until Süzül closes."); }
            if (SettingsWindow.Direct != null) SettingsWindow.Direct.Apply();
            return (to == BrainNames.Claude ? Settings.L("Tamam, beynim yeniden Claude. Bağlı değilse çubuktaki “Bağla”ya bas.", "All right, my brain is Claude again. If it is not connected, press “Connect” in the bar.") : Settings.L("Tamam, beynim artık " + name + ".", "All right, my brain is " + name + " now.")) + note;
        }

        static string Lacks(string service)
        {
            if (service == "chatgpt" && BrainChoice.ByCodex)
            {
                if (CodexProgram.First == null) return BrainServices.NotReady(service);
                try { using (var stop = new CancellationTokenSource(10000)) using (IModel m = BrainServices.Make(service)) { m.Models(stop.Token); return null; } } catch (ModelException e) { return e.Message; } catch (OperationCanceledException) { return Settings.L("Codex zamanında cevap vermedi", "Codex did not answer in time"); }
            }
            if (service == "chatgpt") return ChatGptSignIn.Shared.Ready ? null : Settings.L("ChatGPT'ye giriş yapılmamış", "You are not signed in to ChatGPT");
            if (service != BrainNames.Local) return ModelServices.HasKey(service) ? null : string.Format(Settings.L("{0} anahtarı yok", "There is no key for {0}"), BrainNames.Title(service));
            try { using (var stop = new CancellationTokenSource(3000)) using (IModel m = BrainServices.Make(service)) return m.Models(stop.Token).Count > 0 ? null : BrainServices.NotReady(service); }
            catch (ModelException e) { return e.Message; } catch (OperationCanceledException) { return Settings.L("Bilgisayarındaki model programı cevap vermedi", "The model program on your PC did not answer"); }
        }
    }
}
