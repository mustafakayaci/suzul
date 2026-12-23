// The words Süzül knows by itself: fixed commands, verbs, Windows settings pages, sites and sums. Data only; the reasoning is in Intents.cs.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Suzul
{
    /// <summary>One fixed command. Plans that start with "?" are answered as text (time, date).</summary>
    internal sealed class Phrase
    {
        public string Text, Norm, Compact, Plan;
        public bool Complete;                    // nothing longer in the table starts with these words
        public bool Risky { get { return Plan == "key: ctrl+w" || Plan == "key: alt+f4" || Plan == "key: ctrl+x" || Plan == "system: screen-off"; } }
    }

    internal static class Phrases
    {
        static readonly Dictionary<string, Phrase> table = new Dictionary<string, Phrase>();
        public static readonly List<Phrase> All = new List<Phrase>();
        public static readonly List<string> Conflicts = new List<string>();     // same words, two meanings: a mistake in the table, checked by the tests

        /// <summary>Every word used in the fixed commands.</summary>
        public static readonly HashSet<string> Vocabulary = new HashSet<string>();

        public static readonly HashSet<string> Lead = Set("lutfen once hadi haydi hey bana bi acaba simdi hemen peki tamam ok okay suzul please just kindly");
        public static readonly HashSet<string> Trail = Set("lutfen hemen simdi bakalim hadi haydi acaba tesekkurler sagol please thanks now suzul");
        /// <summary>How people start and end a sentence when they talk: "aga", "hocam", "umm". Not politeness that could be left out of a text, see Run.Clean.</summary>
        public static readonly HashSet<string> LeadFiller = Set("aga abi abla kanka kanki hocam reis bro usta lan ya e ee eee eh ii iii sey um umm uh uhh yo dude"), TrailFiller = Set("aga abi abla kanka kanki hocam reis bro usta lan canim ya be artik iste bi pls plz dude");
        /// <summary>Politeness that nobody means as part of a text, and words that are a usual text of their own ("tamam yaz").</summary>
        public static readonly HashSet<string> NeverText = Set("lutfen suzul bana canim zahmet olmazsa rica etsem senden ricam"), OwnText = Set("tamam ok okay peki tesekkurler sagol thanks thank you tesekkur ederim please");
        public static readonly string[][] LeadGroups = Groups("bir zahmet|bi zahmet|zahmet olmazsa|bi dakka|bir dakika|bir saniye|bi saniye|ilk once|i need you to|can you|could you|would you|will you|i want you to|i want to|i would like you to|i would like to|i'd like you to|i'd like to|senden ricam|rica etsem|canim suzul");
        public static readonly string[][] TrailGroups = Groups("for me|right now|olur mu|tamam mi|rica etsem|bir zahmet|bi zahmet|zahmet olmazsa|thank you|tesekkur ederim|rica ediyorum");
        public static readonly HashSet<string> Joiners = Set("ve sonra ardindan and then");
        public static readonly HashSet<string> JoinerHelpers = Set("ondan daha hemen bunun de da bir after that ve and");

        // Turkish verbs in every polite form -> the plain command, for example "acar misin", "acabilir misin", "acsana" -> "ac".
        public static readonly Dictionary<string, string> Imperative = new Dictionary<string, string>(), Asked = new Dictionary<string, string>(), Joining = new Dictionary<string, string>(), Wished = new Dictionary<string, string>();
        public static readonly HashSet<string> TurkishVerbs = new HashSet<string>(), Negated = Set("degil sakin yapma yapmayin don't dont never iptal vazgec bosver unutma cancel nevermind");
        public static readonly HashSet<string> QuestionTail = Set("misin misiniz musun musunuz miyiz muyuz");
        /// <summary>Any of these inside unquoted free text means the sentence holds another command or asks for something to be made.</summary>
        public static readonly HashSet<string> CommandWords = Set("gonder yolla sil kaydet oku cevir ozetle hazirla ekle degistir duzelt indir yukle paylas soyle cevapla yanitla olustur kopyala yapistir baslat calistir durdur kaldir satin send delete save read translate summarize create open close click press type search copy paste launch start quit switch scroll reply install remove buy");
        public static readonly HashSet<string> Created = Set("siir mesaj mesaji mektup mektubu e-posta eposta mail maili e-mail email emails messages letters rapor raporu kod kodu yazi yaziyi yazisi hikaye hikayesi cevap cevabi yanit yaniti ozet ozeti liste listesi makale makalesi metin metni program programi script paragraf cumle not notu dilekce dilekcesi basit kisa uzun guzel komik hakkinda ilgili bir birkac anlatan iceren tarif tarifi plan plani tweet yorum yorumu baslik slogan ozgecmis cv poem story essay letter message note reply answer code function summary list article paragraph sentence about a an some short long nice joke bi isim ismi ad adi adlari tane fikra fikrasi espri saka formul formulu fonksiyon fonksiyonu sarki sarkisi soz sozu sozleri sifre random jokes names caption tests loop numbers words wishes");
        public static readonly HashSet<string> Vague = Set("bunu sunu onu bunlari sunlari bu su o ayni aynisini aynisi tekrar yeniden bastan duzgun buyuk kucuk kalin italik hizli yavas ingilizce turkce almanca fransizca altina ustune sonuna basina yanina uzerine oraya devamini gerisini ne neden niye kim hangi nasil kac bana benim yerime adima ona onlara gecen gelecek onumuzdeki her butun size sana herkese gruba patrona hocaya it this that these those me my him her them us in into on to again here there today tomorrow bugunun icin gibi ile");
        public static readonly HashSet<string> Greetings = Set("merhaba dunya deneme hosca tamamdir simdi kendi hadi yeni iyi peki belli elbette tabii tabi merhabalar kolay");
        public static readonly HashSet<string> CallTargets = Set("annemi babami esimi kardesimi ablami abimi polisi doktoru ambulansi itfaiyeyi taksi");
        /// <summary>"mehmet beye ...", "ilk satira ...": the second word says who or where the text is for.</summary>
        public static readonly HashSet<string> ForWhom = Set("beye hanima abiye ablaya hocaya amcaya dayiya teyzeye halaya ustaya mudure satira hucreye basliga kutuya sayfaya belgeye tabloya listeye notlara");
        /// <summary>Things on a video page. "YouTube'da sesi ac" is about the player, not a search.</summary>
        public static readonly HashSet<string> OnPage = Set("ekran ekrani sesi sesini altyazi altyaziyi altyazilari altyazisini sekme sekmeyi pencere mod modu modunu ayarlari ayarlarini bildirimleri yorumlari menuyu muzigi sarkiyi mikrofonu profilimi kutuphaneyi oynatmayi trendleri indirilenleri abonelikler listeleri hesabimi");

        public static readonly HashSet<string> Ordinals = Set("ilk birinci ikinci ucuncu dorduncu besinci altinci yedinci sekizinci dokuzuncu onuncu ilkine birincisi birincisine ikincisi ikincisine ucuncusu ucuncusune sonuncu sonuncusu sonuncusuna first second third fourth fifth sixth seventh eighth ninth tenth last");
        /// <summary>Words that point at something that changes: a remembered plan would be wrong the next time.</summary>
        public static readonly HashSet<string> Changing = Set("bu bunu buna bunun bunlari su sunu suna o onu ona son sonuncu ilk birinci ikinci ucuncu siradaki burada buradaki surada secili secileni bugun bugunku bugunun yarin yarinki dun simdi simdiki cevapla yanitla cevap ozetle ozet cevir this that these those it its first second third last latest newest next current selected today tomorrow yesterday now reply answer summarize summary translate here");

        // On top of the buttons that Safety asks about: they end something, agree to something or start a command line.
        static readonly string[] dangerous = { "siliver", "oturum", "cikis", "kabul", "kapat", "accept", "logout", "powershell", "terminal", "regedit", "registry", "komut istemi", "command prompt", "kayit defteri" };
        static readonly HashSet<string> dangerousWhole = Set("al evet yes ok cmd close sign log yok hayir no");

        public static readonly Dictionary<string, string> Pages = new Dictionary<string, string>();     // norm -> ms-settings page
        static readonly HashSet<string> pageAlone = new HashSet<string>();                              // clear without the word "settings"
        public static readonly HashSet<string> PageTail = Set("ayar ayari ayarini ayarina ayarlar ayarlari ayarlarini ayarlarina sayfasi sayfasini sayfasina bolumu bolumunu settings setting page options preferences");
        public static readonly Dictionary<string, string> Sites = new Dictionary<string, string>();     // norm -> address
        public static readonly List<string[]> SameProgram = new List<string[]>();                        // names of one program in both languages
        /// <summary>How people write or call some programs -> the name in the Start menu.</summary>
        public static readonly string[][] Nicknames = Groups("wp whatsapp|dc discord|dcyi discord|vlcyi vlc|obsyi obs|lol league of legends|lolu league of legends|valo valorant|fotosop photoshop|fotoshop photoshop|premier premiere|premier_pro premiere pro|crome chrome");
        /// <summary>Too common to name a program by themselves.</summary>
        public static readonly HashSet<string> Generic = Set("video muzik oyun dosya dosyalar belge belgeler resim resimler foto fotograf yeni windows microsoft google adobe uygulama uygulamalar program programlar mail posta web internet help yardim visual pro free player oynatici editor duzenleyici manager yonetici tool tools arac araci and for app apps center merkezi desktop masaustu studio game games music photo photos file files document documents new home ana the pencere sekme sayfa ekran ses bilgisayar client server online setup update x64 x86 64-bit 32-bit software yazilim nvidia intel amd hp dell lenovo asus samsung apple my open live media medya control kontrol panel paneli system sistem hesap hava sesli yonetim defteri gezgini makinesi makine notlar kaydedici store magaza team world cloud desk creative suite pack kit core 音乐 视频 文件 图片 照片 游戏 软件 应用 程序 电脑 系统 窗口 网页 浏览器 文档 助手 工具 管理器 播放器 编辑器 输入法 中心 专业版");
        static readonly HashSet<string> tlds = Set("com net org edu gov io dev ai app co tr me tv info de uk fr nl it es eu us ca biz xyz shop store online site");

        public static HashSet<string> Set(string words) { return new HashSet<string>(words.Split(' ')); }
        static string[][] Groups(string s) { var r = new List<string[]>(); foreach (var g in s.Split('|')) r.Add(g.Split(' ')); return r.ToArray(); }

        static Phrases()
        {
            Verb("ac", "acar", 'a', 'i'); Verb("kapat", "kapatir", 'a', 'i'); Verb("tikla", "tiklar", 'a', 'i'); Verb("bas", "basar", 'a', 'i'); Verb("yaz", "yazar", 'a', 'i');
            Verb("ara", "arar", 'a', 'i'); Verb("kaydir", "kaydirir", 'a', 'i'); Verb("kucult", "kucultur", 'e', 'u'); Verb("buyut", "buyutur", 'e', 'u'); Verb("goster", "gosterir", 'e', 'i');
            Verb("gec", "gecer", 'e', 'i'); Verb("don", "doner", 'e', 'u'); Verb("gir", "girer", 'e', 'i'); Verb("in", "iner", 'e', 'i'); Verb("cik", "cikar", 'a', 'i');
            Verb("baslat", "baslatir", 'a', 'i'); Verb("calistir", "calistirir", 'a', 'i'); Verb("durdur", "durdurur", 'a', 'u'); Verb("duraklat", "duraklatir", 'a', 'i'); Verb("oynat", "oynatir", 'a', 'i');
            Verb("artir", "artirir", 'a', 'i'); Verb("arttir", "arttirir", 'a', 'i'); Verb("azalt", "azaltir", 'a', 'i'); Verb("kis", "kisar", 'a', 'i'); Verb("yukselt", "yukseltir", 'e', 'i'); Verb("dusur", "dusurur", 'e', 'u'); Verb("alcalt", "alcaltir", 'a', 'i');
            Verb("temizle", "temizler", 'e', 'i'); Verb("yenile", "yeniler", 'e', 'i'); Verb("kopyala", "kopyalar", 'a', 'i'); Verb("yapistir", "yapistirir", 'a', 'i'); Verb("kaydet", "kaydeder", 'e', 'i'); Verb("sec", "secer", 'e', 'i'); Verb("al", "alir", 'a', 'i'); Verb("getir", "getirir", 'e', 'i'); Verb("bul", "bulur", 'a', 'u'); Verb("yap", "yapar", 'a', 'i');
            Verb("carp", "carpar", 'a', 'i'); Verb("topla", "toplar", 'a', 'i'); Verb("bol", "boler", 'e', 'u'); Verb("cikar", "cikarir", 'a', 'i'); Verb("ekle", "ekler", 'e', 'i'); Verb("hesapla", "hesaplar", 'a', 'i'); Verb("dokun", "dokunur", 'a', 'u'); Verb("soyle", "soyler", 'e', 'i'); Verb("yazdir", "yazdirir", 'a', 'i'); Verb("degistir", "degistirir", 'e', 'i'); Verb("cek", "ceker", 'e', 'i');
            Verb("git", "gider", 'e', 'i'); Asked["gidebilir"] = "git"; Imperative["gidin"] = "git"; Imperative["gidelim"] = "git"; Joining["gidip"] = "git"; Imperative["kapa"] = "kapat";
            foreach (var v in TurkishVerbs) if (v != "al" && v != "in" && v != "don" && v != "bol" && v != "kis" && v != "cik" && v != "gir" && v != "gec" && v != "yap" && v != "topla" && v != "cek") CommandWords.Add(v);
            foreach (var v in Joining.Keys) CommandWords.Add(v);
            foreach (var f in new[] { "acin", "kapatin", "tiklayin", "basin", "yazin", "arayin", "kaydirin" }) CommandWords.Add(f);
            FillPhrases(); FillPages(); FillPrograms(); FillSites(); MarkComplete();
        }

        static void Verb(string v, string asked, char a, char i)
        {
            bool open = "aeiou".IndexOf(v[v.Length - 1]) >= 0; string y = open ? "y" : "";
            TurkishVerbs.Add(v); Imperative[v] = v; Asked[asked] = v; Asked[v + y + a + "bilir"] = v;
            foreach (var f in new[] { v + "s" + a + "n" + a, v + y + i + "n", v + y + i + "n" + i + "z", v + y + i + "ver", v + y + a + "l" + "im" }) if (!Imperative.ContainsKey(f)) Imperative[f] = v;
            Joining[v + y + i + "p"] = v; Wished[v + "m" + a + "n" + i] = v; Wished[v + "m" + a + "k"] = v;
            if (v != "ara" && v != "sec" && v != "don" && v != "bas" && v != "al") Negated.Add(v + "m" + a);         // "arama" is also "search", "seçme" "choice"
            Negated.Add(v + "m" + a + "y" + i + "n"); Negated.Add(v + "m" + a + "s" + a + "n" + a);
        }

        // ---- fixed commands -------------------------------------------------------------------------------------------
        static void Add(string plan, string patterns)
        {
            foreach (var p in patterns.Split(';'))
                foreach (var raw in Expand(p.Trim()))
                {
                    string text = Squeeze(raw); if (text == "") continue;
                    string norm = TextTools.Norm(text), key = TextTools.Compact(text); Phrase old;
                    if (table.TryGetValue(key, out old)) { if (old.Plan != plan) Conflicts.Add(text + ": " + old.Plan + " / " + plan); continue; }
                    var f = new Phrase { Text = text, Norm = norm, Compact = key, Plan = plan }; table[key] = f; All.Add(f); foreach (var w in norm.Split(' ')) Vocabulary.Add(w);
                }
        }
        static string Squeeze(string s) { var b = new StringBuilder(); foreach (var w in s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { if (b.Length > 0) b.Append(' '); b.Append(w); } return b.ToString(); }
        /// <summary>"(a/b/) c" -> "a c", "b c", " c". Groups do not nest.</summary>
        internal static IEnumerable<string> Expand(string p)
        {
            int i = p.IndexOf('('); if (i < 0) { yield return p; yield break; }
            int j = p.IndexOf(')', i);
            foreach (var o in p.Substring(i + 1, j - i - 1).Split('/')) foreach (var rest in Expand(p.Substring(j + 1))) yield return p.Substring(0, i) + o + rest;
        }
        public static Phrase Find(string compact) { Phrase p; return compact.Length > 0 && table.TryGetValue(compact, out p) ? p : null; }

        public const string SoundOn = "key: unmute\nkey: volumeup x5";
        static void FillPhrases()
        {
            // sound. "Sesi aç" is said when it is off and when it is too low, so it does both. States and levels are absolute: said twice they stay right.
            Add(SoundOn, "(bilgisayarın /)(sesi/sesini) aç; ses aç");
            Add("key: volumeup x5", "(bilgisayarın /)(sesi/sesini) (yükselt/artır/arttır); ses (yükselt/artır/arttır); volume up; (turn/) (the/) volume up; turn up (the/) volume; turn it up; turn up the (music/sound); turn the (music/sound) up; (increase/raise) (the/) volume; louder; make it louder");
            Add("key: volumeup x2", "sesi (biraz/az/bir az/azıcık/bir tık/birazcık) (daha/) (aç/yükselt/artır/arttır); (biraz/azıcık) sesi (aç/yükselt/artır/arttır); volume up a (bit/little/little bit); turn (the/) volume up a (bit/little/little bit); turn up the volume a (bit/little/little bit); turn it up a (bit/little/little bit); a (bit/little/little bit) louder");
            Add("key: volumeup x10", "sesi (çok/iyice/bayağı) (aç/yükselt/artır/arttır); turn (the/) volume up a lot");
            Add("key: volume 100", "sesi (sonuna kadar/tamamen/en yükseğe/full/fulle/köküne kadar) (aç/yükselt/artır/çıkar); sesi fulle; (sesi/ses) (maksimuma getir/maksimuma çıkar/maksimum yap/max yap); (set the /set /turn the /turn /)volume (max/to max/to maximum/to full/all the way up); (max/full) volume");
            Add("key: volume 0", "sesi (sonuna kadar/en aza/en kısığa/sıfıra) (kıs/indir/düşür/getir); sesi sıfırla");
            Add("key: volumedown x5", "(bilgisayarın /)(sesi/sesini) (kıs/azalt/düşür/alçalt); ses (kıs/azalt/düşür); volume down; (turn/) (the/) volume down; turn down (the/) volume; turn it down; turn down the (music/sound); turn the (music/sound) down; (decrease/lower/reduce) (the/) volume; quieter; make it quieter");
            Add("key: volumedown x2", "sesi (biraz/az/bir az/azıcık/bir tık/birazcık) (daha/) (kıs/azalt/düşür/alçalt); (biraz/azıcık) sesi (kıs/azalt/düşür); volume down a (bit/little/little bit); turn (the/) volume down a (bit/little/little bit); turn down the volume a (bit/little/little bit); turn it down a (bit/little/little bit)");
            Add("key: volumedown x10", "sesi (çok/iyice/bayağı) (kıs/azalt/düşür); turn (the/) volume down a lot");
            Add("key: mute", "(bilgisayarın /)(sesi/sesini) (kapat/kes/sustur); sesi (tamamen/komple) (kapat/kes); (bilgisayarı/) sessize al; mute; mute (the/) (sound/volume/audio/computer); mute (it/this); turn off (the/) (sound/volume); turn (the/) (sound/volume) off; (sound/volume) off");
            Add("key: unmute", "sesi (geri/tekrar/yeniden) aç; sessizden çıkar; sessiz modu kapat; unmute; unmute (the/) (sound/volume/audio/computer); turn (the/) (sound/volume) (back/) on; turn (back/) on (the/) (sound/volume); (sound/volume) on");
            // media
            Add("key: pause", "(müziği/şarkıyı/videoyu/medyayı/parçayı/filmi/diziyi) (durdur/duraklat); (müziği/şarkıyı) kapat; duraklat; pause; (pause/stop) (the/) (music/song/video/playback)");
            Add("key: play", "(müziği/şarkıyı/videoyu/medyayı/parçayı/filmi/diziyi) (devam ettir/sürdür/oynat); (müziği/şarkıyı/videoyu) başlat; play; play (the/some/) (music/song/video); resume; resume (the/) (music/song/video/playback)");
            Add("key: playpause", "oynat duraklat; play pause; toggle (the/) (playback/music/video)");      // says neither of the two
            Add("key: next", "(sonraki/bir sonraki/sıradaki) video; (sonraki/bir sonraki/sıradaki) videoya geç; next video; (sonraki/bir sonraki/sıradaki) (şarkı/parça/müzik); (sonraki/bir sonraki/sıradaki) (şarkıya/parçaya) geç; (sonraki/sıradaki) (şarkıyı/parçayı) (aç/çal); (bu/) (şarkıyı/parçayı) (geç/atla/değiştir); next (song/track); skip (this/the/) (song/track); (play/go to) the next (song/track)");
            Add("key: previous", "(önceki/bir önceki) video; (önceki/bir önceki) videoya (geç/dön); previous video; (önceki/bir önceki) (şarkı/parça/müzik); (önceki/bir önceki) (şarkıya/parçaya) (geç/dön); (önceki/bir önceki) (şarkıyı/parçayı) (aç/çal); (previous/prev/last) (song/track); (play/go to) the previous (song/track)");
            // scrolling
            Add("scroll: down 5", "aşağı; aşağıya; aşşağı (in/kaydır); (sayfayı/ekranı/) (aşağı/aşağıya/aşağı doğru) (kaydır/in/indir/git); sayfada aşağı (in/kaydır); scroll down; (scroll/move) (the page/) down; go down; page down");
            Add("scroll: down 2", "(biraz/azıcık) (aşağı/aşağıya); (sayfayı/ekranı/) (biraz/azıcık/birazcık/hafif) (daha/) (aşağı/aşağıya) (kaydır/in/indir/git); (sayfayı/) (aşağı/aşağıya) (biraz/azıcık) (kaydır/in); scroll down a (bit/little/little bit); scroll a (bit/little/little bit) down; go down a (bit/little/little bit)");
            Add("scroll: down 15", "(sayfayı/ekranı/) (çok/iyice/bayağı/epey) (aşağı/aşağıya) (kaydır/in/indir/git); (sayfayı/) (aşağı/aşağıya) (çok/iyice/epey) (kaydır/in); scroll down (a lot/more)");
            Add("scroll: up 5", "yukarı; yukarıya; (sayfayı/ekranı/) (yukarı/yukarıya/yukarı doğru) (kaydır/çık/çıkar/git); sayfada yukarı (çık/kaydır); scroll up; (scroll/move) (the page/) up; go up; page up");
            Add("scroll: up 2", "(biraz/azıcık) (yukarı/yukarıya); (sayfayı/ekranı/) (biraz/azıcık/birazcık/hafif) (daha/) (yukarı/yukarıya) (kaydır/çık/çıkar/git); (sayfayı/) (yukarı/yukarıya) (biraz/azıcık) (kaydır/çık); scroll up a (bit/little/little bit); scroll a (bit/little/little bit) up; go up a (bit/little/little bit)");
            Add("scroll: up 15", "(sayfayı/ekranı/) (çok/iyice/bayağı/epey) (yukarı/yukarıya) (kaydır/çık/çıkar/git); (sayfayı/) (yukarı/yukarıya) (çok/iyice/epey) (kaydır/çık); scroll up (a lot/more)");
            Add("scroll: right 5", "(sayfayı/ekranı/) sağa (doğru/) kaydır; scroll (to the/) right"); Add("scroll: left 5", "(sayfayı/ekranı/) sola (doğru/) kaydır; scroll (to the/) left");
            Add("key: ctrl+end", "(sayfayı/) en (alta/aşağı/aşağıya/sona) (in/kaydır/git/indir); (sayfayı/) en alta; (sayfanın/sayfada) (en altına/en alta/altına/sonuna/en sonuna/dibine) (in/kaydır/git); sayfa sonuna (in/git); (en /)sona git; (scroll/go) (down/) to the (bottom/end) (of the page/); scroll to bottom; scroll all the way down");
            Add("key: ctrl+home", "(sayfayı/) en (üste/yukarı/yukarıya/başa) (çık/kaydır/git/dön); (sayfayı/) en üste; (sayfanın/sayfada) (en üstüne/en üste/üstüne/başına/en başına/tepesine) (çık/kaydır/git/dön); sayfa başına (çık/git/dön); (scroll/go) (up/back/) to the (top/beginning) (of the page/); scroll to top; scroll all the way up");
            // editing
            Add("key: ctrl+c", "kopyala; (bunu/şunu/seçileni/seçili metni/seçili yazıyı/seçtiğimi) kopyala; copy; copy (this/that/it/the selection/selected text)");
            Add("key: ctrl+v", "yapıştır; (bunu/buraya/şuraya/kopyaladığımı/panodakini) yapıştır; paste; paste (it/this/here/it here/that)");
            Add("key: ctrl+x", "kes; (bunu/şunu/seçileni/seçili metni/seçili yazıyı/seçtiğimi) kes; cut; cut (this/that/it/the selection/selected text)");
            Add("key: ctrl+z", "geri al; (bunu/son işlemi/son yaptığımı/yaptığımı/yaptığım değişikliği/son değişikliği/bir adım) geri al; undo; undo (that/this/it/the last action)");
            Add("key: ctrl+y", "yinele; ileri al; (geri aldığımı/son işlemi) yinele; redo; redo (that/this/it)");
            Add("key: ctrl+a", "(tümünü/hepsini/her şeyi/tüm metni/bütün metni/tamamını) seç; select (all/everything); select all (text/of it)");
            Add("key: ctrl+a\nkey: ctrl+c", "(hepsini/tümünü/her şeyi/tamamını) kopyala; copy (all/everything)");
            Add("key: ctrl+s", "kaydet; (bunu/şunu/dosyayı/belgeyi/bu dosyayı/bu belgeyi/değişiklikleri) kaydet; save; save (this/it/the file/the document/this file/file/changes/the changes)");
            Add("key: ctrl+f", "(sayfada/belgede/metinde/burada) (bul/ara); arama kutusunu aç; bul; find; find (in page/on page/on this page/in this page)");
            Add("key: ctrl+p", "yazdır; (bunu/şunu/sayfayı/bu sayfayı/belgeyi/bu belgeyi/dosyayı) yazdır; print; print (this/it/this page/the page/the document/this document)");
            Add("key: ctrl+n", "yeni pencere (aç/); yeni bir pencere aç; (open/) (a/) new window");
            // tabs and pages
            Add("key: ctrl+t", "yeni sekme (aç/); yeni bir sekme aç; sekme aç; bir sekme daha aç; (open/) (a/) new tab");
            Add("key: ctrl+w", "(sekmeyi/bu sekmeyi/açık sekmeyi/şu sekmeyi/şu anki sekmeyi) kapat; close (the/this/current/the current/) tab");
            Add("key: ctrl+shift+t", "(kapattığım/kapanan/kapatılan/son kapatılan/son kapattığım/kapalı) sekmeyi (geri/tekrar/yeniden/) aç; son sekmeyi (geri/tekrar/yeniden) aç; sekmeyi (geri/tekrar/yeniden) aç; reopen (the/) (closed/last/) tab; reopen (the/) last closed tab; reopen closed tab");
            Add("key: ctrl+tab", "(sonraki/bir sonraki/diğer/öbür) sekme; (sonraki/bir sonraki/diğer/öbür) sekmeye (geç/git); (sekme/sekmeyi) değiştir; next tab; (go/switch) to (the/) next tab");
            Add("key: ctrl+shift+tab", "(önceki/bir önceki) sekme; (önceki/bir önceki) sekmeye (geç/git/dön); previous tab; (go/switch) (back/) to (the/) previous tab");
            Add("key: f5", "yenile; (şunu/bunu/sayfayı/bu sayfayı/siteyi) yenile; refresh; reload; (refresh/reload) (the/this/) page");
            Add("key: alt+left", "geri; geri (git/dön/gel); geriye (git/dön); bir geri git; (önceki/bir önceki) sayfaya (dön/git/geç); go back; back; go back to the previous page");
            Add("key: alt+right", "ileri; ileri git; go forward; forward");
            Add("key: f11", "tam ekran; tam ekran (yap/moduna geç/aç); (sayfayı/tarayıcıyı) tam ekran yap; tam ekrana geç; full screen; fullscreen; go full screen; make it full screen; toggle full screen");
            Add("key: ctrl++", "yakınlaştır; (sayfayı/ekranı/bunu) yakınlaştır; (sayfayı/yazıyı/yazıları) büyüt; biraz yakınlaştır; zoom in; zoom in a (bit/little/little bit)");
            Add("key: ctrl+-", "uzaklaştır; (sayfayı/ekranı/bunu) uzaklaştır; (sayfayı/yazıyı/yazıları) küçült; biraz uzaklaştır; zoom out; zoom out a (bit/little/little bit)");
            Add("key: ctrl+0", "yakınlaştırmayı sıfırla; normal boyuta (dön/getir); reset (the/) zoom");
            // keys said alone
            Add("key: enter", "enter; enter yap; entera bas; (enter/giriş) tuşuna bas; (press/hit) (the/) enter (key/)"); Add("key: esc", "esc; escape; (esc/escape/iskeyp) (tuşuna/) bas; esceye bas; escye bas; (press/hit) (the/) (escape/esc) (key/)"); Add("key: tab", "taba bas; tab tuşuna bas; (press/hit) (the/) tab (key/)");
            Add("key: printscreen", "ekran görüntüsü (al/çek/); (ekran resmi/ekranın resmini/ekranın fotoğrafını/ekranın görüntüsünü) (al/çek); ss (al/çek); (take/) (a/) (screenshot/screen shot); take a screenshot of (the/my) screen");
            // the window in front. Closing it goes through alt+f4, which the hands ask about.
            Add("key: alt+f4", "(pencereyi/bu pencereyi/şu pencereyi/açık pencereyi/şu anki pencereyi/bu uygulamayı/bu programı) kapat; close (the/this/the current/current/) window; close this (app/program)");
            Add("window: minimize", "(pencereyi/bu pencereyi/uygulamayı/bu uygulamayı) (küçült/simge durumuna küçült/simge durumuna getir/simge durumuna al/alta al/aşağı al/indir); simge durumuna küçült; minimize; minimize (the/this/) window; minimize (it/this)");
            Add("window: maximize", "(pencereyi/bu pencereyi/uygulamayı/bu uygulamayı) (büyüt/tam ekran yap/ekranı kapla/ekranı kaplat/tam boy yap); ekranı kapla; maximize; maximize (the/this/) window; maximize (it/this)");
            Add("window: desktop", "masaüstünü (göster/aç); masaüstüne (dön/geç/git); (her şeyi/tüm pencereleri/bütün pencereleri) (küçült/simge durumuna küçült); show (me/) (the/) desktop; minimize (everything/all); minimize all (the/) windows");
            Add("window: restore", "(pencereyi/bu pencereyi) (geri yükle/eski haline getir/önceki boyutuna getir/eski boyutuna getir/normal boyuta getir); restore (the/this/) window");
            // drawings on the screen
            Add("clear", "ekranı temizle; ekrandakileri (temizle/kaldır); (çizimleri/çizimi/işaretleri/okları) (temizle/kaldır/sil); ekrandaki (çizimleri/yazıları/notları/işaretleri/yazıyı/notu) (temizle/kaldır/sil); clear (the/) (screen/drawings/drawing); clear (all/) annotations; remove the drawings");
            // web and settings without a name
            Add("open: https://www.google.com/search?q=hava%20durumu", "hava durumu; (bugün/) hava nasıl; hava bugün nasıl; (bugün/bugünkü) hava durumu; hava durumu nasıl; hava durumunu (göster/aç/söyle); hava kaç derece; bugün hava kaç derece");
            Add("open: https://www.google.com/search?q=weather", "weather; the weather; (what is/what's/how is/how's) the weather (today/like/like today/); show (me/) the weather; weather forecast; is it raining");
            // answers
            Add("?time", "saat kaç; saat kaç oldu; şu an saat kaç; şimdi saat kaç; saat kaç şu an; saat şu an kaç; saati söyle; saat ne; saat kaçtır; what time is it; (what is/what's) the time; what time is it now; tell me the time; current time");
            Add("?date", "bugün ayın kaçı; ayın kaçı; tarih ne; bugünün tarihi (ne/nedir/); tarih nedir; bugün tarih ne; bugünün tarihini söyle; tarihi söyle; bugün hangi tarih; (what is/what's) (the/today's) date; (what is/what's) the date today; today's date; what date is it (today/)");
            Add("?day", "bugün günlerden ne; bugün hangi gün; bugün ne günü; hangi gündeyiz; günlerden ne; what day is it (today/); what day is today");
            Add("?tomorrow", "yarın günlerden ne; yarın hangi gün; yarın ayın kaçı; yarın ne günü; what day is (it/) tomorrow; what is (the/) tomorrow's date");
            Add("?year", "hangi yıldayız; bu yıl hangi yıl; (what/which) year is it");
            foreach (var t in InstantWords.Table()) Add(t[0], t[1]); foreach (var t in SpokenWords.Table()) Add(t[0], t[1]);
        }

        /// <summary>Single words that are a whole command. "kaydet" is not: "kaydet düğmesine bas" starts the same way.</summary>
        static readonly HashSet<string> alone = Set("yenile duraklat yakinlastir uzaklastir refresh reload louder quieter unmute fullscreen");
        static void MarkComplete()
        {
            var keys = new List<string>(); foreach (var p in All) keys.Add(p.Norm); keys.Sort(StringComparer.Ordinal);
            foreach (var p in All)
            {
                // Sorted ordinally, everything that starts with "x " directly follows that place in the list.
                int i = keys.BinarySearch(p.Norm + " ", StringComparer.Ordinal); if (i < 0) i = ~i;
                p.Complete = !(i < keys.Count && keys[i].StartsWith(p.Norm + " ", StringComparison.Ordinal)) && (p.Norm.IndexOf(' ') > 0 || alone.Contains(p.Norm));
            }
        }

        // ---- settings pages, programs and sites ----------------------------------------------------------------------
        static void Page(string page, string names)
        {
            foreach (var n in names.Split(';')) { string t = n.Trim(); bool alone = t.StartsWith("!"); if (alone) t = t.Substring(1); foreach (var e in Expand(t)) { string k = TextTools.Norm(Squeeze(e)); if (!Pages.ContainsKey(k)) Pages[k] = page; if (alone) pageAlone.Add(k); } }
        }
        /// <summary>null when the words name no page. Without "settings" only names that cannot mean anything else count: "bluetooth'u aç" asks to switch it on.</summary>
        public static string FindPage(string norm, bool hasTail) { string p; return Pages.TryGetValue(norm, out p) && (hasTail || pageAlone.Contains(norm)) ? p : null; }

        static void FillPages()
        {
            Page("display", "ekran; görüntü; parlaklık; ekran parlaklığı; ekran çözünürlüğü; çözünürlük; monitör; display; screen; brightness; screen brightness; resolution; screen resolution");
            Page("nightlight", "gece ışığı; night light"); Page("bluetooth", "bluetooth; blutut; bluetooth ve cihaz; bluetooth cihazları; bluetooth devices");
            Page("network-wifi", "wifi; wi-fi; wi fi; kablosuz; kablosuz ağ; vayfay; wireless"); Page("network-status", "ağ; internet; ağ ve internet; network; network and internet");
            Page("network-vpn", "vpn"); Page("network-airplanemode", "uçak modu; airplane mode"); Page("network-proxy", "proxy; vekil sunucu"); Page("network-mobilehotspot", "mobil etkin nokta; hotspot; mobile hotspot");
            Page("sound", "ses; sound; audio; hoparlör; volume"); Page("windowsupdate", "güncelleme; güncelleştirme; güncellemeler; windows güncelleme; windows güncellemeleri; !windows update; !windows updates; update; updates");
            Page("personalization-background", "arka plan; masaüstü arka planı; duvar kağıdı; background; wallpaper; desktop background"); Page("personalization", "kişiselleştirme; personalization"); Page("themes", "tema; temalar; theme; themes");
            Page("colors", "renk; renkler; color; colors; dark mode; karanlık mod; koyu mod"); Page("lockscreen", "kilit ekranı; lock screen"); Page("taskbar", "görev çubuğu; taskbar"); Page("fonts", "yazı tipi; yazı tipleri; font; fonts");
            Page("powersleep", "güç; pil; batarya; güç ve pil; uyku; battery; power; power and battery; sleep; pil tasarrufu; battery saver"); Page("appsfeatures", "uygulama; uygulamalar; !yüklü uygulamalar; !yüklü uygulamaları; !yüklü programlar; !yüklü programları; apps; !installed apps; installed programs");
            Page("defaultapps", "varsayılan uygulama; varsayılan uygulamalar; varsayılan tarayıcı; default apps; default browser"); Page("startupapps", "başlangıç; başlangıç uygulamaları; startup; startup apps");
            Page("printers", "yazıcı; yazıcılar; yazıcı ve tarayıcı; printer; printers"); Page("regionlanguage", "dil; dil ve bölge; bölge; language; region; language and region"); Page("dateandtime", "tarih; saat; tarih ve saat; saat ve tarih; date; time; date and time");
            Page("privacy-microphone", "mikrofon gizlilik; mikrofon gizliliği; mikrofon izni; mikrofon izinleri; mikrofon erişimi; microphone privacy; microphone permission; microphone access"); Page("privacy-webcam", "kamera gizlilik; kamera gizliliği; kamera izni; kamera izinleri; camera privacy; camera permission; camera access"); Page("privacy", "gizlilik; gizlilik ve güvenlik; privacy; privacy and security");
            Page("mousetouchpad", "fare; mouse"); Page("devices-touchpad", "dokunmatik yüzey; touchpad"); Page("typing", "klavye; yazma; keyboard; typing"); Page("notifications", "bildirim; bildirimler; notification; notifications");
            Page("storagesense", "depolama; disk; storage"); Page("about", "sistem bilgisi; bilgisayar bilgisi; sistem hakkında; about"); Page("signinoptions", "oturum açma; parmak izi; sign-in; sign in; windows hello"); Page("yourinfo", "hesap; hesabım; kullanıcı hesabı; account; my account");
            Page("easeofaccess", "erişilebilirlik; accessibility"); Page("gaming-gamemode", "oyun modu; game mode"); Page("multitasking", "çoklu görev; multitasking"); Page("clipboard", "pano; clipboard"); Page("project", "yansıtma; projection"); Page("troubleshoot", "sorun giderme; troubleshoot"); Page("recovery", "kurtarma; recovery"); Page("speech", "konuşma; speech");
        }

        static void Same(string names) { var l = names.Split(';'); for (int i = 0; i < l.Length; i++) l[i] = TextTools.Norm(l[i].Trim()); SameProgram.Add(l); }
        static void FillPrograms()
        {
            Same("chrome; google chrome; krom"); Same("edge; microsoft edge"); Same("firefox; mozilla firefox"); Same("not defteri; notepad"); Same("hesap makinesi; calculator"); Same("ayarlar; settings; windows ayarları; windows settings");
            Same("dosya gezgini; file explorer; windows gezgini; explorer"); Same("paint; microsoft paint; mspaint"); Same("takvim; calendar"); Same("kamera; camera"); Same("microsoft store; mağaza; store"); Same("ekran alıntısı aracı; snipping tool");
            Same("fotoğraflar; photos; microsoft fotoğraflar"); Same("görev yöneticisi; task manager"); Same("denetim masası; control panel"); Same("word; microsoft word"); Same("excel; microsoft excel; eksel"); Same("whatsapp; vatsap; vatsapp; watsap"); Same("discord; diskort; diskord"); Same("powerpoint; microsoft powerpoint"); Same("outlook; microsoft outlook; outlook (new)");
            // The names in a German Windows.
            foreach (string s in ("calculator; hesap makinesi; rechner; taschenrechner|notepad; not defteri; editor; windows-editor|settings; ayarlar; einstellungen|file explorer; dosya gezgini; datei-explorer; dateiexplorer|calendar; takvim; kalender|camera; kamera|photos; fotoğraflar; fotos; fotoanzeige|task manager; görev yöneticisi; task-manager|control panel; denetim masası; systemsteuerung|snipping tool; ekran alıntısı aracı; ausschneiden und skizzieren|" +
                "sticky notes; yapışkan notlar; kurznotizen|sound recorder; voice recorder; ses kaydedici; audiorekorder; sprachrekorder|media player; windows media player; medya oynatıcı; medienwiedergabe|weather; hava durumu; wetter; msn wetter|clock; saat; uhr; alarm & uhr").Split('|')) Same(s);
            // Chinese Windows and Chinese programs, by the names people say.
            foreach (string s in ("chrome; google chrome; 谷歌浏览器; 谷歌|edge; microsoft edge; edge浏览器; 微软浏览器|firefox; mozilla firefox; 火狐; 火狐浏览器|notepad; not defteri; 记事本|calculator; hesap makinesi; 计算器; 小算盘|settings; ayarlar; 设置; windows设置; 系统设置|file explorer; dosya gezgini; 文件资源管理器; 资源管理器; 文件管理器; 档案总管|paint; 画图|" +
                "calendar; takvim; 日历|camera; kamera; 相机; 摄像头|microsoft store; 微软商店; 应用商店|snipping tool; ekran alıntısı aracı; 截图工具|photos; fotoğraflar; 照片; 相册|task manager; görev yöneticisi; 任务管理器|control panel; denetim masası; 控制面板|powerpoint; ppt; 幻灯片|sticky notes; yapışkan notlar; 便笺; 便签|sound recorder; voice recorder; ses kaydedici; 录音机|media player; windows media player; medya oynatıcı; 媒体播放器|weather; hava durumu; 天气|clock; saat; 时钟; 闹钟和时钟|" +
                "微信; wechat; weixin|qq; 腾讯qq|钉钉; dingtalk|企业微信; wecom; wxwork|飞书; feishu; lark|网易云音乐; netease cloud music; cloudmusic; 网易云|qq音乐; qq music; qqmusic|哔哩哔哩; bilibili; b站; 比站|腾讯会议; tencent meeting; voov meeting|腾讯视频; tencent video|爱奇艺; iqiyi|百度网盘; baidu netdisk|剪映专业版; 剪映; jianying|wps office; wps|telegram; telegram desktop; 电报").Split('|')) Same(s);
            Same("teams; microsoft teams"); Same("vs code; vscode; visual studio code"); Same("yapışkan notlar; sticky notes"); Same("ses kaydedici; sound recorder; voice recorder"); Same("medya oynatıcı; media player; windows media player"); Same("hava durumu; weather; msn hava durumu; msn weather"); Same("saat; clock; alarmlar ve saat"); Same("telegram; telegram desktop"); Same("obs; obs studio"); Same("vlc; vlc media player");
        }

        const string ChineseSites = "https://www.google.com|谷歌;https://www.youtube.com|油管;https://www.wikipedia.org|维基百科;https://www.baidu.com|百度;https://www.bing.com|必应;https://www.bilibili.com|b站|哔哩哔哩|bilibili;https://www.zhihu.com|知乎;https://www.taobao.com|淘宝;https://www.tmall.com|天猫;https://www.jd.com|京东;https://www.pinduoduo.com|拼多多;https://weibo.com|微博;https://www.xiaohongshu.com|小红书;https://www.douyin.com|抖音;https://www.douban.com|豆瓣;https://tieba.baidu.com|贴吧|百度贴吧;https://map.baidu.com|百度地图;https://www.amap.com|高德地图;https://fanyi.baidu.com|百度翻译;https://mail.qq.com|qq邮箱;https://mail.163.com|163邮箱|网易邮箱;https://www.iqiyi.com|爱奇艺;https://v.qq.com|腾讯视频;https://www.youku.com|优酷;https://www.12306.cn|12306|铁路12306;https://www.ctrip.com|携程;https://www.deepseek.com|deepseek";
        static void Site(string url, string names) { foreach (var n in names.Split(';')) Sites[TextTools.Norm(n.Trim())] = url; }
        static void FillSites()
        {
            Site("https://www.youtube.com", "youtube; you tube; youtub; yutub; yutup"); Site("https://www.google.com", "google; gugıl"); Site("https://mail.google.com", "gmail; g mail; google mail"); Site("https://www.google.com/maps", "google haritalar; google maps; haritalar; maps; google harita");
            Site("https://drive.google.com", "google drive"); Site("https://translate.google.com", "google çeviri; google translate"); Site("https://calendar.google.com", "google takvim; google calendar"); Site("https://docs.google.com", "google docs; google dokümanlar"); Site("https://photos.google.com", "google fotoğraflar; google photos");
            foreach (string s in ChineseSites.Split(';')) { string[] p = s.Split('|'); for (int i = 1; i < p.Length; i++) Site(p[0], p[i]); }
            Site("https://x.com", "twitter"); Site("https://www.instagram.com", "instagram; insta"); Site("https://www.facebook.com", "facebook"); Site("https://web.whatsapp.com", "whatsapp web; whatsapp"); Site("https://www.netflix.com", "netflix"); Site("https://www.linkedin.com", "linkedin"); Site("https://www.reddit.com", "reddit");
            Site("https://www.tiktok.com", "tiktok"); Site("https://www.twitch.tv", "twitch"); Site("https://www.pinterest.com", "pinterest"); Site("https://github.com", "github"); Site("https://stackoverflow.com", "stack overflow; stackoverflow"); Site("https://chatgpt.com", "chatgpt"); Site("https://www.canva.com", "canva"); Site("https://open.spotify.com", "spotify web; spotify");
            Site("https://www.amazon.com.tr", "amazon türkiye"); Site("https://www.trendyol.com", "trendyol"); Site("https://www.hepsiburada.com", "hepsiburada; hepsi burada"); Site("https://www.sahibinden.com", "sahibinden"); Site("https://eksisozluk.com", "ekşi sözlük; ekşisözlük"); Site("https://www.turkiye.gov.tr", "e-devlet; e devlet; edevlet"); Site("https://www.wikipedia.org", "wikipedia; vikipedi");
        }

        // ---- small questions about words -----------------------------------------------------------------------------
        /// <summary>Buttons and programs whose name must be said exactly; a guess is never good enough. Everything that Safety asks about is among them.</summary>
        public static bool IsDangerous(string norm)
        {
            if (Safety.IsDangerousNorm(norm)) return true;
            foreach (var w in norm.Split(' ')) { if (dangerousWhole.Contains(w)) return true; foreach (var d in dangerous) if (w.StartsWith(d, StringComparison.Ordinal)) return true; }
            foreach (var d in dangerous) if (d.IndexOf(' ') > 0 && norm.IndexOf(d, StringComparison.Ordinal) >= 0) return true;
            return false;
        }

        static readonly HashSet<string> cases = Set("i u yi yu ni nu e a ye ya ne na ini unu sini sunu ine una sine suna");
        static readonly HashSet<string> places = Set("de da te ta nde nda");
        public static bool IsCase(string s) { return cases.Contains(s); }
        public static bool IsPlace(string s) { return places.Contains(s); }
        /// <summary>Is "said" this name, alone or with a Turkish case ending? ("chromeu", "chrome u", "not defterini", "kitapligi")</summary>
        public static bool Names(string said, string name)
        {
            if (said == name) return true; int n = name.Length; if (n < 3 || said.Length <= n - 1) return false;
            string rest;
            if (said.StartsWith(name, StringComparison.Ordinal)) { rest = said.Substring(n); if (rest[0] == ' ') return IsCase(rest.Substring(1)); return n > 3 && IsCase(rest); }
            char last = name[n - 1], soft = last == 'k' ? 'g' : last == 'p' ? 'b' : last == 't' ? 'd' : '\0';
            return soft != '\0' && n > 4 && said.Length > n && said[n - 1] == soft && string.CompareOrdinal(said, 0, name, 0, n - 1) == 0 && IsCase(said.Substring(n));
        }

        static readonly HashSet<string> knownHosts = new HashSet<string>();
        /// <summary>Is this the address of a site in the list above? A domain that was only heard must be one of them: one wrong letter opens a stranger's page.</summary>
        public static bool IsKnownHost(string url)
        {
            lock (knownHosts) { if (knownHosts.Count == 0) foreach (var a in Sites.Values) knownHosts.Add(Host(a)); return knownHosts.Contains(Host(url)); }
        }
        static string Host(string url) { string h = new Uri(url).Host; return h.StartsWith("www.", StringComparison.Ordinal) ? h.Substring(4) : h; }

        /// <summary>https address for a word that is clearly a domain, else null. Letters outside ASCII are refused: a guess could lead to a look-alike.</summary>
        public static string Address(string raw)
        {
            string s = raw.Trim().TrimEnd('.', ',', '!', '?', ';', ':'); int q = s.IndexOfAny(new[] { '\'', '’' }); if (q > 0) { if (!IsCase(TextTools.Norm(s.Substring(q + 1)))) return null; s = s.Substring(0, q); }
            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(8); else if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(7);
            int slash = s.IndexOf('/'); string host = (slash < 0 ? s : s.Substring(0, slash)).ToLowerInvariant(), path = slash < 0 ? "" : s.Substring(slash);
            var parts = host.Split('.'); if (parts.Length < 2 || !tlds.Contains(parts[parts.Length - 1])) return null; bool letters = false;
            foreach (var p in parts) { if (p.Length == 0 || p[0] == '-' || p[p.Length - 1] == '-') return null; foreach (char c in p) { if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-')) return null; if (c >= 'a') letters = true; } }
            foreach (char c in path) if (c <= ' ' || c == '"' || c == '<' || c == '>' || c > 126) return null;
            return letters ? "https://" + host + path : null;
        }
    }

    /// <summary>Arithmetic in words or signs, with an own small parser. Returns null unless the whole text is one sum.</summary>
    internal static class Sums
    {
        enum T { Number, Op, Open, Close, Word }
        sealed class Piece { public T Type; public decimal Value; public string Text = "", Ending = ""; }
        sealed class NoSum : Exception { }

        static readonly Dictionary<string, int> numbers = new Dictionary<string, int>();
        static readonly Dictionary<string, char> operators = new Dictionary<string, char> { { "arti", '+' }, { "eksi", '-' }, { "carpi", '*' }, { "bolu", '/' }, { "plus", '+' }, { "minus", '-' }, { "times", '*' }, { "x", '*' }, { "kere", '*' } };
        static readonly HashSet<string> fromThe = Phrases.Set("dan den tan ten"), toThe = Phrases.Set("a e ya ye"), it = Phrases.Set("i u yi yu"), of = Phrases.Set("in un nin nun"), with = Phrases.Set("le la yle yla"), itsPart = Phrases.Set("i u si su");
        static Sums()
        {
            Fill("sifir bir iki uc dort bes alti yedi sekiz dokuz on", 0, 1); Fill("on yirmi otuz kirk elli altmis yetmis seksen doksan yuz", 10, 10); numbers["bin"] = 1000;
            Fill("zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty", 0, 1); Fill("thirty forty fifty sixty seventy eighty ninety hundred", 30, 10); numbers["thousand"] = 1000;
        }
        static void Fill(string names, int from, int step) { foreach (var n in names.Split(' ')) { numbers[n] = from; from += step; } }

        public static bool Whole(string raw, out string reply, out bool finished)
        {
            reply = null; finished = false; bool any = false; foreach (char c in raw) if (char.IsDigit(c)) { any = true; break; }
            if (!any && raw.IndexOf(' ') < 0 || raw.Length > 160) return false;
            try
            {
                var p = Read(raw); if (p == null || p.Count == 0) return false; finished = Trim(p); if (p.Count < 2) return false;
                string shown; decimal v = Solve(p, raw, ref finished, out shown);
                if (Math.Abs(v) > 1000000000000000m) return false;
                decimal round = Math.Round(v, 6); reply = shown + (round == v ? " = " : " ≈ ") + Show(round); return true;
            }
            catch (NoSum) { return false; }
            catch (DivideByZeroException) { reply = Settings.L("Sıfıra bölünemez.", "You can't divide by zero."); return true; }
            catch (OverflowException) { return false; }
        }
        static CultureInfo Culture { get { return Settings.Culture; } }
        static string Show(decimal v) { return v.ToString("#,0.######", Culture); }

        static List<Piece> Read(string s)
        {
            var r = new List<Piece>(); int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c >= '0' && c <= '9')
                {
                    int j = i; while (j < s.Length && (char.IsDigit(s[j]) || ((s[j] == '.' || s[j] == ',') && j + 1 < s.Length && char.IsDigit(s[j + 1])))) j++;
                    decimal v; if (!Number(s.Substring(i, j - i), out v)) return null; i = j; string end = "";
                    if (i < s.Length && (s[i] == '\'' || s[i] == '’')) i++;
                    j = i; while (j < s.Length && char.IsLetter(s[j])) j++;
                    if (j > i) { end = TextTools.Norm(s.Substring(i, j - i)); if (end == "x" && j < s.Length) end = ""; else i = j; }      // "45x12"
                    r.Add(new Piece { Type = T.Number, Value = v, Ending = end }); continue;
                }
                if (char.IsLetter(c))
                {
                    int j = i; while (j < s.Length && (char.IsLetter(s[j]) || s[j] == '\'' || s[j] == '’')) j++;
                    r.Add(new Piece { Type = T.Word, Text = TextTools.Norm(s.Substring(i, j - i)).Replace("'", "").Replace("’", "") }); i = j; continue;
                }
                i++;
                if (c == '(') r.Add(new Piece { Type = T.Open }); else if (c == ')') r.Add(new Piece { Type = T.Close });
                else if (c == '+' || c == '*' || c == '/' || c == '-' || c == '%' || c == '=') r.Add(new Piece { Type = T.Op, Text = c.ToString() });
                else if (c == '×') r.Add(new Piece { Type = T.Op, Text = "*" }); else if (c == '÷') r.Add(new Piece { Type = T.Op, Text = "/" }); else if (c == '−') r.Add(new Piece { Type = T.Op, Text = "-" });
                else if ((c == '?' || c == '.' || c == '!') && s.Substring(i).Trim(' ', '?', '.', '!') == "") continue;
                else return null;
            }
            for (int k = 1; k < r.Count; k++) if (r[k].Type == T.Word && r[k - 1].Type == T.Number && r[k - 1].Ending == "" && (it.Contains(r[k].Text) || toThe.Contains(r[k].Text) || fromThe.Contains(r[k].Text) || of.Contains(r[k].Text) || with.Contains(r[k].Text) || r[k].Text == "si" || r[k].Text == "su")) { r[k - 1].Ending = r[k].Text; r.RemoveAt(k); }     // "12 yi"
            for (int k = 1; k < r.Count; k++) if (r[k].Type == T.Word && (r[k].Text == "bin" || r[k].Text == "thousand") && r[k - 1].Type == T.Number && r[k - 1].Ending == "" && r[k - 1].Value > 0 && r[k - 1].Value < 1000) { r[k - 1].Value *= 1000; r.RemoveAt(k); if (k < r.Count && r[k].Type == T.Number && r[k].Value > 0 && r[k].Value < 1000) { r[k - 1].Value += r[k].Value; r[k - 1].Ending = r[k].Ending; r.RemoveAt(k); } }     // "15 bin", "3 bin 500'ü"
            return Spoken(r);
        }

        /// <summary>1.250,5 in Turkish, 1,250.5 in English. A leading zero is a code or a phone number, not a sum.</summary>
        static bool Number(string s, out decimal v)
        {
            v = 0; if (s.Length > 18 || (s.Length > 1 && s[0] == '0' && char.IsDigit(s[1]))) return false;
            bool comma = Settings.Culture.NumberFormat.NumberDecimalSeparator == ","; char group = comma ? '.' : ',', point = comma ? ',' : '.'; int p = s.IndexOf(point); string whole = p < 0 ? s : s.Substring(0, p), part = p < 0 ? "" : s.Substring(p + 1);
            if (part.IndexOf(point) >= 0 || part.IndexOf(group) >= 0) return false;
            var g = whole.Split(group); bool grouped = g.Length > 1; for (int i = 1; i < g.Length; i++) if (g[i].Length != 3 || g[0].Length > 3) grouped = false;
            if (g.Length > 1 && !grouped) { if (g.Length == 2 && p < 0) return decimal.TryParse(g[0] + "." + g[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v); return false; }     // "12.5" is clear in any language
            return decimal.TryParse(string.Join("", g) + (part == "" ? "" : "." + part), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v);
        }

        /// <summary>Number words to numbers: "yüz yirmi beşi" -> 125 with the ending "i".</summary>
        static List<Piece> Spoken(List<Piece> l)
        {
            var r = new List<Piece>(); int i = 0;
            while (i < l.Count)
            {
                int v; string e; if (l[i].Type != T.Word || !SpokenPart(l[i].Text, out v, out e)) { r.Add(l[i++]); continue; }
                int total = 0, now = 0, lastSize = int.MaxValue;
                while (true)
                {
                    if (v == 1000) { if (total > 0) return null; total = Math.Max(1, now) * 1000; now = 0; lastSize = 1000; }
                    else if (v == 100) { if (now > 9 || lastSize <= 100 && now == 0) return null; now = Math.Max(1, now) * 100; lastSize = 100; }
                    else { int size = v >= 10 ? 10 : 1; if (size >= lastSize || (v > 10 && v < 20 && lastSize <= 10)) return null; now += v; lastSize = v > 10 && v < 20 ? 1 : size; }
                    i++; int next; string e2; if (e == "" && (lastSize == 100 || lastSize == 1000) && i + 1 < l.Count && l[i].Type == T.Word && l[i].Text == "and" && SpokenPart(l[i + 1].Text, out next, out e2) && next < 100) i++;          // "one hundred and twenty"
                    if (e != "" || i >= l.Count || l[i].Type != T.Word || !SpokenPart(l[i].Text, out next, out e2)) break;
                    if (next == 100 && now > 0 && now < 10) lastSize = 1000; v = next; e = e2;
                }
                r.Add(new Piece { Type = T.Number, Value = total + now, Ending = e });
            }
            return r;
        }
        static bool SpokenPart(string w, out int v, out string ending)
        {
            ending = ""; if (numbers.TryGetValue(w, out v)) return true;
            if (w == "onu" || w == "ona" || w == "bine" || w == "birin") return false;                                  // "it", "to it", "get on"
            foreach (var n in numbers)
            {
                if (n.Key.Length < 2 || w.Length <= n.Key.Length) { continue; } string rest = null;
                if (w.StartsWith(n.Key, StringComparison.Ordinal)) rest = w.Substring(n.Key.Length); else if (n.Key == "dort" && w.StartsWith("dord", StringComparison.Ordinal)) rest = w.Substring(4);
                if (rest != null && (it.Contains(rest) || toThe.Contains(rest) || fromThe.Contains(rest) || of.Contains(rest) || with.Contains(rest) || rest == "si")) { v = n.Value; ending = rest; return true; }
            }
            return false;
        }

        static readonly string[] before = { "what is", "whats", "how much is", "how much are", "what are", "what does", "how much does", "work out", "calculate", "hesapla", "sonuc" };
        static readonly string[] after = { "kac eder", "kac yapar", "kac ediyor", "kac yapiyor", "kac", "kactir", "ne eder", "ne kadar", "ne kadar eder", "nedir", "esittir kac", "esittir", "eder", "hesapla", "equals", "equal", "make", "come to" };
        /// <summary>Removes the question around the sum; true when there was one, so the sum is over.</summary>
        static bool Trim(List<Piece> p)
        {
            foreach (var b in before) { var w = b.Split(' '); if (Match(p, 0, w)) { p.RemoveRange(0, w.Length); break; } }
            bool end = false, again = true;
            while (again) { again = false; if (p.Count > 0 && p[p.Count - 1].Type == T.Op && p[p.Count - 1].Text == "=") { p.RemoveAt(p.Count - 1); end = again = true; } foreach (var a in after) { var w = a.Split(' '); if (p.Count > w.Length && Match(p, p.Count - w.Length, w)) { p.RemoveRange(p.Count - w.Length, w.Length); end = again = true; break; } } }
            return end;
        }
        static bool Match(List<Piece> p, int at, string[] w) { if (at < 0 || at + w.Length > p.Count) return false; for (int i = 0; i < w.Length; i++) if (p[at + i].Type != T.Word || p[at + i].Text != w[i]) return false; return true; }
        static string W(List<Piece> p, int i) { return i < p.Count && p[i].Type == T.Word ? p[i].Text : ""; }
        static bool N(List<Piece> p, int i) { return i < p.Count && p[i].Type == T.Number; }
        static bool N(List<Piece> p, int i, HashSet<string> ending) { return N(p, i) && (ending == null ? p[i].Ending == "" : ending.Contains(p[i].Ending)); }

        static decimal Two(char op, decimal a, decimal b, out string shown)
        {
            shown = Show(a) + " " + (op == '*' ? "×" : op == '/' ? "÷" : op == '-' ? "−" : "+") + " " + (b < 0 ? "(" + Show(b) + ")" : Show(b));
            return op == '+' ? a + b : op == '-' ? a - b : op == '*' ? a * b : a / b;
        }
        static decimal Percent(decimal of, decimal p, out string shown) { shown = Settings.L(Show(of) + " × %" + Show(p), Show(p) + "% of " + Show(of)); return of * p / 100m; }

        static decimal Solve(List<Piece> p, string raw, ref bool finished, out string shown)
        {
            int n = p.Count; string last = W(p, n - 1), first = W(p, 0); bool whole = finished; finished = true;
            if (n == 4 && N(p, 0) && N(p, 2) && (W(p, 1) == "ile" || W(p, 1) == "ve") && p[0].Ending == "" && it.Contains(p[2].Ending)) { if (last == "carp") return Two('*', p[0].Value, p[2].Value, out shown); if (last == "topla") return Two('+', p[0].Value, p[2].Value, out shown); }
            if (n == 4 && N(p, 0, it) && N(p, 1, null) && W(p, 2) == "ile") { if (last == "carp") return Two('*', p[0].Value, p[1].Value, out shown); if (last == "topla") return Two('+', p[0].Value, p[1].Value, out shown); }
            if (n == 3 && N(p, 0) && N(p, 1))
            {
                if (with.Contains(p[0].Ending) && it.Contains(p[1].Ending) || it.Contains(p[0].Ending) && with.Contains(p[1].Ending)) { if (last == "carp") return Two('*', p[0].Value, p[1].Value, out shown); if (last == "topla") return Two('+', p[0].Value, p[1].Value, out shown); }
                if (it.Contains(p[0].Ending) && toThe.Contains(p[1].Ending) && last == "bol") return Two('/', p[0].Value, p[1].Value, out shown);
                if (fromThe.Contains(p[0].Ending) && (it.Contains(p[1].Ending) || p[1].Ending == "") && last == "cikar") return Two('-', p[0].Value, p[1].Value, out shown);
                if (it.Contains(p[0].Ending) && fromThe.Contains(p[1].Ending) && last == "cikar") return Two('-', p[1].Value, p[0].Value, out shown);
                if (toThe.Contains(p[0].Ending) && (it.Contains(p[1].Ending) || p[1].Ending == "") && last == "ekle") return Two('+', p[0].Value, p[1].Value, out shown);
                if (it.Contains(p[0].Ending) && toThe.Contains(p[1].Ending) && last == "ekle") return Two('+', p[1].Value, p[0].Value, out shown);
            }
            if (n == 4 && N(p, 0, null) && (W(p, 1) == "ile" || W(p, 1) == "ve") && N(p, 2, of)) { if (last == "carpimi") return Two('*', p[0].Value, p[2].Value, out shown); if (last == "toplami") return Two('+', p[0].Value, p[2].Value, out shown); if (last == "farki") return Two('-', p[0].Value, p[2].Value, out shown); }
            if (n == 3 && N(p, 0, of) && (W(p, 1) == "yuzde" || p[1].Text == "%") && N(p, 2) && (p[2].Ending == "" ? whole : itsPart.Contains(p[2].Ending))) return Percent(p[0].Value, p[2].Value, out shown);
            if (n == 2 && N(p, 0, of))
            {
                decimal v = p[0].Value;
                if (last == "karesi") return Two('*', v, v, out shown); if (last == "yarisi") return Two('/', v, 2, out shown);
                if (last == "kupu") { shown = Show(v) + "³"; return v * v * v; } if (last == "karekoku") return Root(v, out shown);
            }
            if (n == 2 && N(p, 0, null)) { decimal v = p[0].Value; if (last == "squared") return Two('*', v, v, out shown); if (last == "cubed") { shown = Show(v) + "³"; return v * v * v; } }
            if (n > 2 && n < 6 && N(p, n - 1, null) && W(p, n - 2) == "of")          // "half of 90", "a quarter of 80", "the square of 5"
            {
                string part = W(p, n - 3); decimal v = p[n - 1].Value; bool alone = n == 3 || n == 4 && (first == "a" || first == "the" || first == "one"); int by = !alone ? 0 : part == "half" ? 2 : part == "third" ? 3 : part == "quarter" ? 4 : part == "tenth" ? 10 : 0;
                if (by > 0) return Two('/', v, by, out shown); if (alone && part == "square") return Two('*', v, v, out shown); if (alone && part == "cube") { shown = Show(v) + "³"; return v * v * v; }
            }
            if (n == 4 && N(p, 1, null) && N(p, 3, null))
            {
                string m = W(p, 2); if (first == "multiply" && (m == "by" || m == "and")) return Two('*', p[1].Value, p[3].Value, out shown); if (first == "divide" && m == "by") return Two('/', p[1].Value, p[3].Value, out shown);
                if (first == "add" && (m == "and" || m == "to")) return Two('+', p[1].Value, p[3].Value, out shown); if (first == "subtract" && m == "from") return Two('-', p[3].Value, p[1].Value, out shown);
            }
            if (n == 4 && N(p, 0, null) && (W(p, 1) == "percent" || p[1].Text == "%") && W(p, 2) == "of" && N(p, 3, null)) return Percent(p[3].Value, p[0].Value, out shown);
            if ((n == 4 || n == 5) && N(p, n - 1, null) && Match(p, n == 5 ? 1 : 0, new[] { "square", "root", "of" }) && (n == 4 || first == "the")) return Root(p[n - 1].Value, out shown);

            // a b c with signs or their names; the numbers carry no endings
            int at = 0; bool spoken = false; var b = new StringBuilder(); var q = new List<Piece>();
            for (int i = 0; i < n; i++)
            {
                char op; if (p[i].Type == T.Word && operators.TryGetValue(p[i].Text, out op)) { spoken = true; q.Add(new Piece { Type = T.Op, Text = op.ToString() }); }
                else if (Match(p, i, new[] { "divided", "by" }) || Match(p, i, new[] { "multiplied", "by" })) { spoken = true; q.Add(new Piece { Type = T.Op, Text = p[i].Text == "divided" ? "/" : "*" }); i++; }
                else if (p[i].Type == T.Word || p[i].Text == "%" || p[i].Text == "=" || p[i].Ending != "") throw new NoSum(); else q.Add(p[i]);
            }
            finished = whole; int signs = 0; bool sure = spoken || whole; foreach (var x in q) if (x.Type == T.Op) { signs++; if (x.Text == "*" || x.Text == "+") sure = true; }
            if (raw.IndexOf(" - ", StringComparison.Ordinal) > 0 || raw.IndexOf(" / ", StringComparison.Ordinal) > 0) sure = true;
            if (signs == 0 || !sure) throw new NoSum();                                  // "12/5" or "555-1234" may be a date or a number to dial
            decimal r = Sum(q, ref at, b, 0); if (at != q.Count) throw new NoSum(); shown = b.ToString(); return r;
        }
        static decimal Root(decimal v, out string shown) { if (v < 0) throw new NoSum(); shown = "√" + Show(v); decimal r = (decimal)Math.Sqrt((double)v), near = Math.Round(r); return near * near == v ? near : r; }

        static decimal Sum(List<Piece> q, ref int i, StringBuilder b, int depth)
        {
            decimal v = Product(q, ref i, b, depth);
            while (i < q.Count && q[i].Type == T.Op && (q[i].Text == "+" || q[i].Text == "-")) { bool add = q[i++].Text == "+"; b.Append(add ? " + " : " − "); decimal w = Product(q, ref i, b, depth); v = add ? v + w : v - w; }
            return v;
        }
        static decimal Product(List<Piece> q, ref int i, StringBuilder b, int depth)
        {
            decimal v = One(q, ref i, b, depth);
            while (i < q.Count && q[i].Type == T.Op && (q[i].Text == "*" || q[i].Text == "/")) { bool times = q[i++].Text == "*"; b.Append(times ? " × " : " ÷ "); decimal w = One(q, ref i, b, depth); v = times ? v * w : v / w; }
            return v;
        }
        static decimal One(List<Piece> q, ref int i, StringBuilder b, int depth)
        {
            if (i >= q.Count || depth > 20) throw new NoSum(); var p = q[i++];
            if (p.Type == T.Number) { b.Append(Show(p.Value)); return p.Value; }
            if (p.Type == T.Op && p.Text == "-") { b.Append('−'); return -One(q, ref i, b, depth + 1); }
            if (p.Type == T.Open) { b.Append('('); decimal v = Sum(q, ref i, b, depth + 1); if (i >= q.Count || q[i++].Type != T.Close) throw new NoSum(); b.Append(')'); return v; }
            throw new NoSum();
        }
    }
}
