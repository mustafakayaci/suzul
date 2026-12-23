// Hello, thanks, who are you: answered here at once. Only when every word belongs to such a phrase; anything longer is Claude's.
using System;
using System.Collections.Generic;

namespace Suzul
{
    internal static class SmallTalk
    {
        static readonly Sentences phrases = new Sentences()
            .Add("hello", "merhaba; merhabalar; selam; selamlar; slm; mrb; mrhb; selamün aleyküm; selamun aleykum; hi; hello; hi there; hello there; hey there; howdy; hiya; heya; hey you; greetings; (hi/hello) again")
            .Add("morning", "günaydın; hayırlı sabahlar; good morning; morning").Add("day", "iyi günler; hayırlı günler; tünaydın; good afternoon; good day; have a (nice/good/great/lovely) day").Add("evening", "iyi akşamlar; hayırlı akşamlar; good evening").Add("night", "iyi geceler; hayırlı geceler; iyi uykular; tatlı rüyalar; (ben/) (yatıyorum/uyuyorum/yatıyorum ben); good night; night night; sweet dreams; sleep (well/tight); (i'm/i am) (going to bed/off to bed/going to sleep)").Add("ease", "kolay gelsin; hayırlı işler; iyi çalışmalar")
            .Add("how", "nasılsın; nasılsınız; nasılsın bugün; bugün nasılsın; sen nasılsın; naber; ne haber; nasıl gidiyor; nasıl gidiyo; işler nasıl; keyifler nasıl; keyfin nasıl; ne var ne yok; n'aber; (sen/senden/sende) (naber/ne haber/ne var ne yok); (sen/) (neler/ne) (yapıyorsun/yapıyosun); napıyorsun; napıyosun; napıyon; iyi misin; how are you; how are you (doing/today/doing today); how is it going; how's it going; what's up; how do you do; how have you been; how are things; how's things; how do you feel; how are you feeling; are you (ok/okay/all right/alright); you (ok/okay/all right/alright); how is your day (going/); how's your day (going/); what's new; sup")
            .Add("fine", "iyiyim; ben de iyiyim; ben iyiyim; iyiyim sen; iyidir; iyiyim sağ ol; i'm (good/fine/great); i am (good/fine/great); fine; doing well; i'm (ok/okay/all right/alright/not bad/doing well/doing fine/very well/pretty good); (not bad/not too bad/pretty good/very well); (good/fine/great) thanks")
            .Add("thanks", "teşekkürler; teşekkür ederim; çok teşekkürler; çok teşekkür ederim; teşekkür ettim; sağ ol; çok sağ ol; sağ olasın; sağ olun; eyvallah; eline sağlık; ellerine sağlık; süpersin; harikasın; aferin; aferin sana; bravo; çok iyisin; işini iyi yapıyorsun; thanks; thank you; thanks a lot; thank you (so/very) much; many thanks; well done; good job; great job; nice work; good work; nicely done; nice one; you're (great/awesome/the best/amazing/brilliant/a star/a lifesaver/a legend); thanks so much; (thx/ty/cheers/ta); (much/really/i) (appreciated/appreciate it/appreciate that); appreciate it; i really appreciate it; that's (very/) kind (of you/)")
            .Add("who", "sen kimsin; kimsin; kimsin sen; sen kimsin ki; adın ne; senin adın ne; ismin ne; sen nesin; sen ne işe yararsın; kendini tanıt; bana kendini tanıt; who are you; what are you; what's your name; what is your name; introduce yourself; who is suzul; what is suzul; what's suzul; tell me about yourself; who am i talking to; what (does/do) (suzul/you) do")
            .Add("what", "(sen/) (neler/ne/daha neler/başka neler) (yapabilirsin/yapabiliyorsun/yaparsın/biliyorsun); (bana/) (neler/ne) yapabildiğini (söyle/anlat/göster); (neler/ne) (söyleyebilirim/diyebilirim/yaptırabilirim); ne işe yarıyorsun; seninle (neler/ne) (yapabilirim/yapabiliriz); (bana/) yardım (/et/eder misin/edebilir misin/lazım); yardıma ihtiyacım var; komutlar; komutlar neler; örnek ver; hangi komutları biliyorsun; what can you do; what else can you do; help; help me; what can i (say/ask); show me what you can do; commands; i need (some/) help; can you help (me/); could you help (me/); what (can/could) you do for me; what are you able to do; what (can/could/should) i (say to you/tell you/ask you/ask you to do/do with you/use you for); what should i (say/ask); how (do/can) i use (you/this/suzul); how (do you/does this/does suzul) work; (give me/show me/) (some/) examples; what commands (do you know/are there/can i use/can i say/do you understand); which commands (do you know/are there/can i use/do you understand); (show me/list/show/what are) (all/) (your/the/all the) commands; what else can i (say/ask/do)")
            .Add("here", "orada mısın; burada mısın; (beni/sesimi/) (duyuyor/duyabiliyor/duyuyo) musun; duyuyor musun beni; sesim geliyor mu; hazır mısın; uyanık mısın; are you there; can you hear me; do you hear me; are you ready; you there; are you (still/) (awake/there/alive/up); can you still hear me; can you hear me now")
            .Add("bye", "görüşürüz; sonra görüşürüz; görüşmek üzere; hoşça kal; hoşçakal; kendine iyi bak; bay bay; bye; bye bye; goodbye; good bye; see you; see you (later/soon/tomorrow); take care; yarın görüşürüz; bye for now; see ya; cya; catch you later; talk (to you/) (later/soon); (so long/ciao/cheerio/farewell); (that's all/that will be all) for (today/now); have a (good/nice/great) (evening/night/weekend/one)")
            .Add("glad", "süper; süper oldu; harika; harika oldu; mükemmel; mükemmel oldu; çok (güzel/iyi) oldu; (tam/işte) istediğim gibi; (tam/işte) bu; great; perfect; awesome; excellent; brilliant; lovely; amazing; wonderful; fantastic; superb; nice; cool; sweet; that's (great/perfect/lovely/better/brilliant/amazing/awesome/good/nice/much better/exactly right/exactly what i wanted); (that/it) worked; it works; love it; i (love/like) it")
            .Add("settings", "(süzül/süzül'ün/süzülün/senin/kendi) (ayarları/ayarların/ayarlarını aç/ayarlarını göster/ayarlarına gir/ayarları nerede/ayarların nerede/ayarlarını açar mısın); ayarların nerede; ayarlarını nereden açıyorum; (yılbaşı/) (şapkasını/şapkanı/şapkayı) (çıkar/kaldır/kapat/tak/giy); (suzul/your) settings; (open/show/show me) (suzul/your) settings; open the suzul settings; (open/show/show me) (your/suzul's/the suzul) (settings/options/preferences); (your/suzul's) (options/preferences/settings); where (are/can i find/do i find) (your/the suzul/suzul's) (settings/options); (change/adjust) your settings; (take off/remove/put on/lose) (the/your/the new year/your new year) hat; (take/put) (the/your) hat (off/on/back on); (turn/switch) (the/your) hat (off/on); (no/enough) hat; your character; change your character")
            .Add("sorry", "özür dilerim; kusura bakma; pardon; affedersin; sorry; i'm sorry; my bad; my mistake; my apologies; oops; whoops; sorry about that; i apologize; i apologise; excuse me; pardon me");
        static readonly HashSet<string> fillers = Phrases.Set("suzul hey kanka kanki hocam abi abla aga reis usta bro dostum canim ya be eee ee e o oo ooo peki tamam tamamdir ok okay lan kardesim lutfen buddy dude mate my friend please");

        /// <summary>"Selaaam", "merhabaa", "naberrr": letters that were only drawn out.</summary>
        static string Calm(string s)
        {
            var b = new System.Text.StringBuilder(s.Length); for (int i = 0; i < s.Length; i++) { int n = 1; while (i + n < s.Length && s[i + n] == s[i]) n++; b.Append(s[i], n == 1 || n == 2 && i + 2 < s.Length ? n : 1); i += n - 1; } return b.ToString();
        }

        static readonly Sentences dropped = new Sentences().Add("dropped", "(neyse/tamam/yok/) (boş ver/boşver); vazgeçtim; (neyse/yok/) vazgeç; (neyse/tamam/yok/) gerek (yok/kalmadı); yok bir şey; bir şey yok; bir şey değil; neyse; (never mind/nevermind/forget it/no need/no thanks/no thank you/nothing/not now/leave it/it's nothing/it's fine/it's ok/it's okay/don't worry/don't worry about it/don't bother/forget about it)");
        /// <summary>"Boşver": nothing is wanted any more. Asked after everything that these words could cancel.</summary>
        public static string Dropped(List<Word> words) { return words.Count > 5 || Polite.Quotes(words) || dropped.Find(Polite.Join(words)) == null && dropped.Find(Polite.Join(Polite.Strip(words))) == null ? null : Settings.L("Tamam.", "All right."); }

        /// <summary>null: this is not small talk. complete: nobody goes on after these words.</summary>
        public static string Reply(List<Word> words, DateTime now, out bool complete)
        {
            complete = false; if (words.Count == 0 || words.Count > 9 || Polite.Quotes(words)) return null;
            string all = Polite.Join(words); if (all == "suzul" || all == "hey" || all == "hey suzul" || all == "alo") return Pick(now, "Buradayım.|Buyur.|Dinliyorum.", "I'm here.|Yes?|Listening.");
            var kinds = new List<string>(); int i = 0;
            while (i < words.Count)
            {
                string kind = null; int n = Math.Min(6, words.Count - i); for (; n > 0; n--) { string s = Polite.Join(words, i, i + n), calm; if ((kind = phrases.Find(s)) != null || (calm = Calm(s)) != s && (kind = phrases.Find(calm)) != null) break; }
                if (kind != null) { if (!kinds.Contains(kind)) kinds.Add(kind); i += n; continue; }
                if (!fillers.Contains(words[i].Plain) && !fillers.Contains(Calm(words[i].Plain))) return null; i++;
            }
            if (kinds.Count == 0 || kinds.Count > 3) return null; string first = kinds[0], main = first; foreach (var k in new[] { "bye", "thanks", "glad", "ease", "sorry", "fine", "here", "how", "who", "what", "settings" }) if (kinds.Contains(k)) main = k;
            complete = words.Count > 1 && Array.IndexOf(new[] { "hello", "morning", "day", "evening", "fine", "glad", "thanks", "sorry" }, kinds[kinds.Count - 1]) < 0;
            string text = main == "how" && kinds.Contains("fine") ? Pick(now, "Ben de iyiyim, sağ ol. Ne yapalım?|Ben de iyiyim, hazırım.", "I'm fine too, thanks. What shall we do?|I'm fine too, and ready.") : Text(main, now); if (main != first && Greets(first)) text = Greeting(first, now) + Settings.Gap + text; return text;
        }

        static bool Greets(string kind) { return kind == "hello" || kind == "morning" || kind == "day" || kind == "evening" || kind == "night"; }
        static string Pick(DateTime now, string tr, string en) { var l = Settings.L(tr, en).Split('|'); return l[(now.Hour * 7 + now.Minute * 3 + now.Second) % l.Length]; }

        static string Greeting(string kind, DateTime now)
        {
            int h = now.Hour;
            if (kind == "morning") return Settings.L("Günaydın!", "Good morning!"); if (kind == "day") return Settings.L("İyi günler!", "Have a nice day!"); if (kind == "evening") return Settings.L("İyi akşamlar!", "Good evening!"); if (kind == "night") return Settings.L("İyi geceler!", "Good night!");
            if (h >= 5 && h < 11) return Pick(now, "Günaydın!|Merhaba, günaydın!", "Good morning!|Hello, good morning!"); if (h >= 18 && h < 23) return Pick(now, "İyi akşamlar!|Merhaba!|Selam!", "Good evening!|Hello!|Hi!"); return Pick(now, "Merhaba!|Selam!", "Hello!|Hi!");
        }

        static string Text(string kind, DateTime now)
        {
            int h = now.Hour; bool late = h >= 23 || h < 5;
            switch (kind)
            {
                case "hello": return Greeting(kind, now) + Settings.Gap + (late ? Pick(now, "Bu saatte de buradayım.|Geç oldu ama hazırım.", "Still here at this hour.|It is late, but I'm ready.") : Pick(now, "Ne yapalım?|Senin için ne yapabilirim?|Hazırım.|Buyur.", "What shall we do?|What can I do for you?|Ready when you are.|How can I help?"));
                case "morning": return h >= 4 && h < 12 ? Pick(now, "Günaydın! Güne neyle başlayalım?|Günaydın! Hazırım.|Günaydın, güzel bir gün olsun.", "Good morning! What shall we start with?|Good morning! Ready when you are.|Good morning, have a lovely day.") : Settings.L("Sana da günaydın! Saat " + Settings.Clock(now) + " oldu ama olsun.", "Good morning to you too! It is " + Settings.Clock(now) + ", but who's counting?");
                case "day": return Pick(now, "İyi günler!|Sana da iyi günler.", "Good day to you too!|Thanks, you have a nice day too."); case "evening": return Pick(now, "İyi akşamlar! Ne yapalım?|İyi akşamlar, buyur.", "Good evening! What shall we do?|Good evening, how can I help?");
                case "night": return Pick(now, "İyi geceler, güzel uyu.|İyi geceler, yarın görüşürüz.|Tatlı rüyalar.", "Good night, sleep well.|Good night, see you tomorrow.|Sweet dreams.");
                case "how": return Pick(now, "İyiyim, teşekkürler. Sen nasılsın?|Keyfim yerinde. Ne yapalım?|İyiyim, hazırım. Senin için ne yapabilirim?", "I'm fine, thanks. How are you?|Feeling good. What shall we do?|All good and ready. What can I do for you?");
                case "fine": return Pick(now, "Sevindim. Ne yapalım?|Güzel. Bir şey lazım olursa söyle.", "Glad to hear it. What shall we do?|Good. Tell me when you need something.");
                case "thanks": return Pick(now, "Rica ederim.|Ne demek.|Her zaman.|Sevindim.", "You're welcome.|Any time.|My pleasure.|Glad to help."); case "sorry": return Pick(now, "Sorun değil.|Hiç önemli değil.", "No problem.|Never mind.");
                case "glad": return Pick(now, "Sevindim.|Güzel!|Beğenmene sevindim.", "Glad to hear it.|Good!|Glad you like it."); case "ease": return Pick(now, "Sağ ol!|Sağ ol, sana da.", "Thank you!|Thanks, you too.");
                case "here": return Pick(now, "Buradayım.|Evet, seni duyuyorum.|Hazırım, söyle.", "I'm here.|Yes, I hear you.|Ready, go ahead.");
                case "bye": return h >= 21 || h < 4 ? Pick(now, "Görüşürüz, iyi geceler.|Hoşça kal, iyi geceler.", "See you, good night.|Bye, good night.") : Pick(now, "Görüşürüz!|Hoşça kal!|Kendine iyi bak.", "See you!|Bye!|Take care.");
                case "settings": return Settings.L("Ayarlarım çubuktaki ayar simgesinde. Karakterim, yılbaşı şapkam, ses ve kısayollar hep orada.", "Press the slider icon in the bar to see my settings. My character, the New Year hat, voice and shortcuts are all there.");
                case "who": return Settings.L("Ben Süzül. Bilgisayarında söylediğini yaparım: program açar, tıklar, yazar, hatırlatırım. Bilmediğimi " + BrainNames.To + " sorarım.", "I'm Süzül. I do what you say on this computer: open programs, click, type, remind you. What I don't know, I ask " + BrainNames.Within + ".");
                default: return Settings.L("Şunları deneyebilirsin:\n• Chrome'u aç, sola yasla\n• Sesi yüzde 40 yap\n• Yarım saat sonra çayı kapatmamı hatırlat\n• Render bitince haber ver\n• Dün indirdiğim pdf'i aç\n• İş modu dediğimde Chrome ve Spotify'ı aç\n• Beni izle, öğren\n• Ekran ölçeği nerede, göster\n• Bu sayfayı özetle", "Try one of these:\n• Open Chrome and snap it to the left\n• Set the volume to 40\n• Remind me in half an hour to turn off the stove\n• Tell me when the render is done\n• Open the pdf I downloaded yesterday\n• When I say work mode, open Chrome and Spotify\n• Watch me and learn\n• Show me where display scaling is\n• Summarize this page");
            }
        }
    }
}
