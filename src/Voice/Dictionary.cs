// Names and words that the small Whisper model writes wrong. The user corrects one once; from then on it is part of the hint for Whisper,
// and what was heard instead is put right in the transcript: whole words only, with their Turkish endings. Everything stays in one file on this PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Suzul
{
    /// <summary>One word as it is written, and what Whisper made of it.</summary>
    public sealed class NameEntry { public string Word { get; set; } public List<string> Heard { get; set; } public int Used { get; set; } public long Order { get; set; } }

    /// <summary>The user's own words. Safe from any thread.</summary>
    public sealed class NameBook
    {
        public const int Most = 300, LongestWord = 40, MostHeard = 8;
        const int HintLength = 140;              // characters of the hint for Whisper that these words may take
        readonly object gate = new object(); readonly ListFile<NameEntry> file; readonly List<NameEntry> items = new List<NameEntry>();
        long order; bool dirty; long savedAt = long.MinValue / 2;

        /// <summary>"Geri al" takes a lesson back.</summary>
        internal FollowUps Follow;
        /// <summary>Do these words mean something to Süzül already? Such words must never be heard as something else.</summary>
        internal Func<string, bool> IsCommand = delegate { return false; };
        /// <summary>For IsCommand: commands, and the names of the programs on this PC.</summary>
        internal static bool Means(string words, Intents intents, IntentContext context)
        {
            string f = Flat(words); foreach (AppEntry a in context.Apps) { if (Flat(a.Name) == f) return true; foreach (string w in Flat(a.Name).Split(' ')) if (w == f && w.Length > 2) return true; } foreach (string w in context.WindowNames()) if (Flat(w) == f) return true;
            return Phrases.Sites.ContainsKey(TextTools.Norm(words)) || intents.IsCommand(words, context);
        }
        /// <summary>Claude is there: it gets a correction of the last command together with that command.</summary>
        internal Func<bool> Connected = delegate { return false; };
        internal Func<long> Clock = delegate { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; };
        /// <summary>Is it a word of the language? null: nobody knows.</summary>
        internal Func<string, bool?> IsWord = Spelling.Knows;

        public event Action Changed;
        public string Problem { get { return file.Problem; } }

        public NameBook() : this(Path.Combine(Settings.Home, "names.json")) { }
        public NameBook(string path)
        {
            file = new ListFile<NameEntry>(path);
            foreach (NameEntry e in file.Load())
            {
                if (e == null || items.Count >= Most || WordProblem(e.Word) != null || Get(e.Word) != null) continue;
                var heard = new List<string>(); foreach (string h in e.Heard ?? new List<string>()) if (HeardProblem(h) == null && heard.Count < MostHeard && Flat(h) != Flat(e.Word)) heard.Add(h);
                items.Add(new NameEntry { Word = e.Word, Heard = heard, Used = Math.Max(0, e.Used), Order = e.Order }); order = Math.Max(order, e.Order);
            }
        }

        // ---------------------------------------------------------------- the list

        static NameEntry Copy(NameEntry e) { return new NameEntry { Word = e.Word, Heard = new List<string>(e.Heard), Used = e.Used, Order = e.Order }; }
        /// <summary>By alphabet, for the settings.</summary>
        public List<NameEntry> All() { lock (gate) { List<NameEntry> l = items.ConvertAll(Copy); l.Sort(delegate(NameEntry a, NameEntry b) { return string.Compare(a.Word, b.Word, Settings.Culture, CompareOptions.IgnoreCase); }); return l; } }
        /// <summary>For the hint of Whisper: what is said most comes first, and only as much as the hint can hold.</summary>
        public List<string> Hints()
        {
            List<NameEntry> l; lock (gate) l = new List<NameEntry>(items); l.Sort(delegate(NameEntry a, NameEntry b) { return a.Used != b.Used ? b.Used.CompareTo(a.Used) : b.Order.CompareTo(a.Order); });
            var r = new List<string>(); int size = 0; foreach (NameEntry e in l) { if (size + e.Word.Length + 2 > HintLength) continue; size += e.Word.Length + 2; r.Add(e.Word); } return r;
        }

        /// <summary>null when it was learned, else why not, for the user. heard: what was understood instead, several with commas between; may be empty.</summary>
        public string Add(string word, string heard)
        {
            word = Tidy(word); string problem = WordProblem(word); if (problem != null) return problem; var forms = new List<string>();
            foreach (string part in (heard ?? "").Split(','))
            {
                string h = Tidy(part); if (h.Length == 0 || Flat(h) == Flat(word)) continue;
                if ((problem = HeardProblem(h)) != null) return problem; if (IsCommand(h)) return Taken(h); if (IsAnotherWord(h, word)) return Settings.L("“" + h + "” da öğrendiğin bir kelime. Önce onu sil.", "“" + h + "” is also a learned word. Delete that one first."); forms.Add(h);
            }
            return Put(word, forms) ? null : Settings.L("En fazla " + Most + " kelime tutabilirim. Önce birkaçını sil.", "I can keep at most " + Most + " words. Delete some first.");
        }
        public bool Delete(string word) { lock (gate) { NameEntry e = Get(word); if (e == null) return false; items.Remove(e); Save(); } Raise(); return true; }
        public void Clear() { lock (gate) { items.Clear(); Save(); } Raise(); }

        NameEntry Get(string word) { string k = Flat(word); return items.Find(delegate(NameEntry e) { return Flat(e.Word) == k; }); }
        bool IsAnotherWord(string heard, string word) { string h = Flat(heard), w = Flat(word); lock (gate) return h != w && Get(heard) != null; }
        bool Put(string word, List<string> heard)
        {
            lock (gate)
            {
                NameEntry e = Get(word); if (e == null) { if (items.Count >= Most) return false; items.Add(e = new NameEntry { Word = word, Heard = new List<string>() }); } e.Word = word; e.Order = ++order;
                foreach (string h in heard)
                {
                    string k = Flat(h); foreach (NameEntry other in items) other.Heard.RemoveAll(delegate(string x) { return Flat(x) == k; });       // the newest lesson counts
                    e.Heard.Add(h); if (e.Heard.Count > MostHeard) e.Heard.RemoveAt(0);
                }
                NameEntry self = e; foreach (NameEntry other in items) if (other != self) other.Heard.RemoveAll(delegate(string x) { return Flat(x) == Flat(word); });   // it is right as it is
                Save();
            }
            Raise(); return true;
        }
        void Save() { file.Save(items); dirty = false; savedAt = Clock(); }
        void Raise() { Action c = Changed; if (c != null) c(); }
        /// <summary>How often the words were said is only worth writing now and then.</summary>
        public void Flush() { lock (gate) if (dirty) Save(); }

        static string Taken(string h) { return Settings.L("“" + h + "” zaten bildiğim bir söz. Onu başka türlü anlarsam komutların karışır.", "“" + h + "” already means something to me. Hearing it as something else would mix up your commands."); }

        // ---------------------------------------------------------------- what may be learned

        static readonly char[] quotes = { ' ', '"', '“', '”', '„', '«', '»', '\'', '’', '‘', '.', ',', ';', ':', '!', '?' };
        static string Tidy(string s) { var b = new StringBuilder(); foreach (string w in (s ?? "").Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)) { if (b.Length > 0) b.Append(' '); b.Append(w); } return b.ToString().Trim(quotes); }
        static string WordProblem(string word)
        {
            if (string.IsNullOrEmpty(word) || Flat(word).Length < 2) return Settings.L("Bu kelime çok kısa.", "This word is too short."); if (word.Length > LongestWord || word.Split(' ').Length > 4) return Settings.L("Bu çok uzun, en fazla dört kelime olsun.", "This is too long, four words at most.");
            bool letter = false; foreach (char c in word) { if (char.IsLetter(c)) letter = true; else if (!char.IsDigit(c) && " -'’&+.".IndexOf(c) < 0) return Settings.L("Bu yazılışı kullanamam, yalnızca harf ve rakam olsun.", "I cannot use this spelling. Letters and digits only."); } return letter ? null : Settings.L("Bunun içinde harf yok.", "There is no letter in it.");
        }
        /// <summary>A word that people say anyway is never taken for a mistake.</summary>
        static string HeardProblem(string heard)
        {
            if (string.IsNullOrEmpty(heard)) return Settings.L("Bu kelime çok kısa.", "This word is too short."); string f = Flat(heard); bool han = Han.In(f); string[] w = Han.Words(f); if (f.Length < (han ? 2 : 3)) return Settings.L("“" + heard + "” çok kısa, başka kelimelerle karışır.", "“" + heard + "” is too short, it would be mixed up with other words.");
            if (heard.Length > LongestWord || w.Length > (han ? 12 : 4)) return Settings.L("Bu çok uzun, en fazla dört kelime olsun.", "This is too long, four words at most."); if (Phrases.Find(TextTools.Compact(heard)) != null || Transcript.IsStop(heard) || f == "suzul" || Foreign.Is("everyday", heard) || Foreign.English(heard) != null) return Taken(heard);
            foreach (string x in w) if (!IsCommon(x)) return null; return Taken(heard);
        }

        static HashSet<string> common;
        /// <summary>Words of commands and of every day, without accents.</summary>
        internal static bool IsCommon(string flat)
        {
            HashSet<string> c = common; if (c == null)
            {
                c = new HashSet<string>(everyday.Split(' ')); foreach (IEnumerable<string> set in new IEnumerable<string>[] { Phrases.Vocabulary, Phrases.TurkishVerbs, Phrases.Imperative.Keys, Phrases.Asked.Keys, Phrases.Joining.Keys, Phrases.Wished.Keys, Phrases.Negated, Phrases.QuestionTail, Phrases.CommandWords, Phrases.Created, Phrases.Vague, Phrases.Greetings, Phrases.CallTargets, Phrases.OnPage, Phrases.Ordinals, Phrases.Changing, Phrases.Generic, Phrases.PageTail, Phrases.Joiners, Phrases.JoinerHelpers, Phrases.Lead, Phrases.Trail, Phrases.LeadFiller, Phrases.TrailFiller, Phrases.OwnText })
                    foreach (string s in set) foreach (string w in s.Split(' ')) c.Add(w.Replace("'", ""));
                c.Remove("suzul"); common = c;           // the name itself may well be heard wrong
            }
            return c.Contains(flat) || Foreign.Now != null && (Foreign.Is("everyday", flat) || Foreign.Now.Uses(flat));
        }
        const string everyday = "ben sen biz siz onlar bende sende benim senin onun bizim sizin bunun beni seni onu bizi sizi ve veya yada ama fakat cunku gibi icin kadar daha az var yok evet hayir nasil neden niye nicin nerede nerde kim kime hangi kac zaman gun gunu hafta ay yil bugun yarin dun simdi sonra once sabah aksam gece ogle ogleden saat saati dakika saniye ev eve evde evden is isi ise iste okul yol su ekmek cay kahve yemek para araba telefon bilgisayar ekran ses muzik film video resim foto fotograf yazi kitap kalem kagit masa oda kapi pencere anne annem baba babam abla abi kardes kardesim cocuk arkadas arkadasim insan adam kadin isim ismi soru cevap iyi kotu guzel buyuk kucuk yeni eski uzun kisa yuksek alcak sicak soguk kolay zor hizli yavas acik kapali sag sol ust alt orta ilk son bas basla bitir bitti oldu olur olmaz olsun yap yapma et ettim ettin yaptim yaptin geldi geldim gelir gelsin gitti gittim gider gitsin baslar basladi istiyorum istemiyorum lazim gerek belki sanki bile sadece yalnizca hemen artik henuz hala yine tekrar biraz birazdan cokca hepsi hicbir hic bazi baska diger obur ayni farkli dogru yanlis tamam peki lutfen tesekkurler merhaba selam gunaydin bir iki uc dort bes alti yedi sekiz dokuz on yirmi otuz kirk elli altmis yetmis seksen doksan yuz bin milyon pazartesi sali carsamba persembe cuma cumartesi pazar ocak subat mart nisan mayis haziran temmuz agustos eylul ekim kasim aralik kis yaz bahar guz kirmizi mavi yesil sari beyaz siyah mor pembe turuncu gri kar yagmur hava gunes deniz dag gol nehir agac cicek kedi kopek kus balik elma armut uzum kana kanal kanat kapak kapan karar karsi kart kas kat kaz sagdaki soldaki ustteki alttaki ortadaki yandaki buradaki suradaki oradaki sagda solda ustte altta ortada kez kira kol konu kopru kural mal mesaj mail metin not oyun oyuncu haber hesap liste dosya klasor sayfa sekme site link adres sifre parola program uygulama ayar ayarlar internet ag yazici kamera mikrofon hoparlor kulaklik pil sarj sesi muzigi ekrani pencereyi sekmeyi dosyayi sayfayi mesaji maili " +
            "the a an and or but if then this that these those here there what when where which who whom whose why how i you he she it we they me him her us them my your his its our their is are was were be been being am do does did have has had can could will would shall should may might must not no yes to of in on at by for from with about into over under up down left right open close click press type search play pause stop start next previous back forward save copy paste cut undo redo delete send new tab window page file folder screen volume sound music video picture photo mail message text time date day week month year today tomorrow yesterday now later first last one two three four five six seven eight nine ten good bad big small high low fast slow show hide find look see read write make take give get put go come say tell ask call work home name word";

        // ---------------------------------------------------------------- putting the transcript right

        /// <summary>Lower case without accents, letter for letter, so that places in it are places in the original. Apostrophes and dots go.</summary>
        internal static string Flat(string s) { return TextTools.Norm(s).Replace("'", "").Replace(".", "").Replace("-", " "); }
        static char FlatLetter(char c) { string n = c < 128 ? null : TextTools.Norm(c.ToString()); return n == null ? char.ToLowerInvariant(c) : n.Length > 0 ? n[0] : '\u0001'; }

        sealed class Token { public int Start, Length, Stem; public string Flat; public bool Apart; }      // Stem: letters before the apostrophe. Apart: something other than one space stands before it
        static List<Token> Tokens(string s)
        {
            var l = new List<Token>(); int i = 0, end = -1;
            while (i < s.Length)
            {
                if (!char.IsLetterOrDigit(s[i])) { i++; continue; }
                int start = i, stem = -1; var b = new StringBuilder(); if (Han.Is(s[i])) { b.Append(Han.Simple(s[i++].ToString())); l.Add(new Token { Start = start, Length = 1, Stem = -1, Flat = b.ToString(), Apart = !(end >= 0 && start == end) }); end = i; continue; }
                while (i < s.Length && !Han.Is(s[i])) { if (char.IsLetterOrDigit(s[i]) || CharUnicodeInfo.GetUnicodeCategory(s[i]) == UnicodeCategory.NonSpacingMark) b.Append(FlatLetter(s[i++])); else if (stem < 0 && (s[i] == '\'' || s[i] == '’') && i + 1 < s.Length && char.IsLetter(s[i + 1])) { stem = i - start; i++; } else break; }
                l.Add(new Token { Start = start, Length = i - start, Stem = stem, Flat = b.ToString(), Apart = !(end >= 0 && (start == end + 1 && (s[end] == ' ' || s[end] == '-') || start == end)) }); end = i;
            }
            return l;
        }

        const string AfterVowel = " yi yu ye ya nin nun yle yla de da den dan deki daki ni nu ne na nde nda nden ndan ", AfterConsonant = " i u e a in un le la de da te ta den dan ten tan deki daki teki taki ";
        static bool IsVowel(char c) { return "aeiouöüı".IndexOf(c) >= 0; }
        /// <summary>A case ending that fits behind this word, both without accents.</summary>
        static bool IsEnding(string stem, string rest, int least)
        {
            if (Foreign.Now != null) return stem.Length >= least && Foreign.Is("ending", rest);
            if (stem.Length < least || (IsVowel(stem[stem.Length - 1]) ? AfterVowel : AfterConsonant).IndexOf(" " + rest + " ", StringComparison.Ordinal) < 0) return false; char v = '\0', e = '\0';
            foreach (char c in stem) if (IsVowel(c)) v = c; foreach (char c in rest) if (IsVowel(c)) { e = c; break; } if (v == '\0') return true;
            return e == 'i' ? v != 'o' && v != 'u' : e == 'u' ? v == 'o' || v == 'u' : e == 'a' ? v != 'e' : v != 'a';
        }

        /// <summary>How many tokens from here on are this form (0: they are not), and how many letters at the end are an ending.</summary>
        static int Fits(List<Token> t, int at, string[] form, out int ending)
        {
            ending = 0; if (at + form.Length > t.Count) return 0;
            for (int i = 0; i < form.Length; i++)
            {
                Token w = t[at + i]; if (i > 0 && w.Apart) return 0;
                if (i < form.Length - 1) { if (w.Stem >= 0 || w.Flat != form[i]) return 0; continue; }
                if (w.Stem >= 0) { if (w.Stem != form[i].Length || !w.Flat.StartsWith(form[i], StringComparison.Ordinal) || w.Flat.Length - w.Stem > 5) return 0; ending = w.Flat.Length - w.Stem; }
                else if (w.Flat != form[i]) { if (!w.Flat.StartsWith(form[i], StringComparison.Ordinal) || !IsEnding(form[i], w.Flat.Substring(form[i].Length), form.Length > 1 ? 3 : 4) || form.Length == 1 && IsCommon(w.Flat)) return 0; ending = w.Flat.Length - form[i].Length; }
            }
            return form.Length;
        }
        static string[] Forms(string word) { return Han.Words(Han.Simple(Flat(word))); }
        /// <summary>Is this word in the sentence, with or without an ending?</summary>
        static bool Contains(string sentence, string word) { if (string.IsNullOrEmpty(sentence)) return false; var t = Tokens(sentence); string[] f = Forms(word); int e; for (int i = 0; i < t.Count; i++) if (Fits(t, i, f, out e) > 0) return true; return false; }

        /// <summary>The transcript with the learned words in place of what was heard for them. A sentence that teaches or corrects stays as it was heard.</summary>
        public string Correct(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length > 2000) return text; List<NameEntry> l; lock (gate) { if (!items.Exists(delegate(NameEntry e) { return e.Heard.Count > 0; })) return text; l = items.ConvertAll(Copy); }
            if (Transcript.IsStop(text) || Teaches(text)) return text; List<Token> t = Tokens(text); var right = new bool[t.Count]; int none;
            foreach (NameEntry e in l) { string[] f = Forms(e.Word); for (int i = 0; i < t.Count; i++) for (int n = Fits(t, i, f, out none), k = 0; k < n; k++) right[i + k] = true; }        // written well already, also as a part of a longer name
            var forms = new List<KeyValuePair<string[], NameEntry>>(); foreach (NameEntry e in l) foreach (string h in e.Heard) forms.Add(new KeyValuePair<string[], NameEntry>(Forms(h), e));
            forms.Sort(delegate(KeyValuePair<string[], NameEntry> a, KeyValuePair<string[], NameEntry> b) { int d = b.Key.Length.CompareTo(a.Key.Length); return d != 0 ? d : string.Join(" ", b.Key).Length.CompareTo(string.Join(" ", a.Key).Length); });
            var r = new StringBuilder(); int from = 0;
            for (int i = 0; i < t.Count; i++)
                foreach (var form in forms)
                {
                    int end, n = Fits(t, i, form.Key, out end); if (n == 0) continue; bool free = true; for (int k = 0; k < n; k++) free &= !right[i + k]; if (!free) continue; Token last = t[i + n - 1];
                    string whole = text.Substring(last.Start, last.Length), tail = end == 0 ? "" : last.Stem >= 0 ? whole.Substring(last.Stem + 1) : whole.Substring(whole.Length - end), heard = last.Stem >= 0 ? whole.Substring(0, last.Stem) : whole.Substring(0, whole.Length - end);
                    r.Append(text, from, t[i].Start - from).Append(With(form.Value.Word, heard, tail)); from = last.Start + last.Length; i += n - 1; break;
                }
            return from == 0 ? text : r.Append(text, from, text.Length - from).ToString();
        }

        /// <summary>The word with the ending that was heard behind the other one: "prömiyeri" gives "Premiere'i". Between Turkish names the vowels follow the new one: "Ayşegül'e", "Ayşenur'a".</summary>
        internal static string With(string word, string heard, string ending)
        {
            if (ending.Length == 0) return word; if (Foreign.Now != null) return word + ending; string low = word.Replace('I', 'ı').Replace('İ', 'i').ToLowerInvariant(), was = heard.Replace('I', 'ı').Replace('İ', 'i').ToLowerInvariant(); char lw = low[low.Length - 1], lh = was[was.Length - 1];
            if (SoundsTurkish(low) && SoundsTurkish(was) && IsVowel(lw) == IsVowel(lh))
            {
                char v = '\0'; foreach (char c in low) if (IsVowel(c)) v = c; var b = new StringBuilder(ending); bool back = "aıou".IndexOf(v) >= 0, round = "oöuü".IndexOf(v) >= 0;
                for (int i = 0; i < b.Length && v != '\0'; i++) { if (!IsVowel(b[i])) continue; b[i] = "aeAE".IndexOf(b[i]) >= 0 ? back ? 'a' : 'e' : back ? round ? 'u' : 'ı' : round ? 'ü' : 'i'; break; }
                if (b[0] == 'd' || b[0] == 't' && b.Length > 1) b[0] = "fstkçşhp".IndexOf(lw) >= 0 ? 't' : 'd'; ending = b.ToString();
            }
            return word + (char.IsUpper(word[0]) || char.IsUpper(word[word.Length - 1]) || char.IsDigit(word[0]) ? "'" : "") + ending;
        }
        /// <summary>Written as it is spoken. "Premiere" and "Spotify" are not, so the ending that was heard says more than their letters.</summary>
        static bool SoundsTurkish(string low)
        {
            foreach (string s in new[] { "q", "w", "x", "th", "ph", "sh", "ch", "ck", "oo", "ee", "ou", "ea", "ie" }) if (low.IndexOf(s, StringComparison.Ordinal) >= 0) return false;
            return !(low.Length > 1 && low[low.Length - 1] == 'y' && !IsVowel(low[low.Length - 2]));
        }

        // ---------------------------------------------------------------- understanding a lesson

        enum What { Wrong, Words, Told, Alone, List, Forget, ForgetAll }
        /// <summary>Wrong: Heard should have been Right. Told: Right is the whole sentence that was meant. Clear: said in words that mean nothing else.</summary>
        sealed class Lesson { public What What; public string Heard, Right; public List<string> Words; public bool Clear; }

        static readonly HashSet<string> refusals = Phrases.Set("hayir yok yo no nope ben pardon"), when = Phrases.Set("deyince dedigimde dersem duyunca duyarsan duydugunda soyleyince soyledigimde yazinca"), understand = Phrases.Set("anla anlayacaksin anlamalisin anlarsin anlayasin kastediyorum"), kinds = Phrases.Set("ismi isim adi ad kelimeyi kelime kelimesini sozcugu sozcuk isimleri adlari kelimeleri sozcukleri ismini adini sozcugunu"), pointing = Phrases.Set("su bu yeni bir sunu");
        static readonly Sentences whole = new Sentences()
            .Add("list", "(öğrendiğin/bildiğin/sana öğrettiğim) (kelimeler/isimler/sözcükler/kelimeleri/isimleri) (/neler/ne/hangileri/göster/listele/söyle/say); (hangi/ne) (kelimeleri/isimleri) (öğrendin/biliyorsun); (kelime/isim) (sözlüğünü/listesini/sözlüğümü/listemi) göster; (kelime/isim) (sözlüğü/sözlüğüm/listem); sözlüğü göster; sözlüğümü göster; what words (have you learned/do you know/did you learn); which words (have you learned/did you learn); show (/me )(my/the/your) (dictionary/learned words/word list); (list/show) the words you (learned/know); my dictionary")
            .Add("clear", "öğrendiğin (bütün/tüm/) (kelimeleri/isimleri) (sil/unut); (bütün/tüm) öğrendiğin (kelimeleri/isimleri) (sil/unut); (kelime/isim) sözlüğünü (sil/temizle); sözlüğü (sil/temizle); forget all (the/my/) words; (clear/delete) (my/the) dictionary")
            .Add("alone", "yanlış (duydun/anladın/duymuşsun/anlamışsın/yazdın); öyle demedim; onu demedim; beni yanlış (duydun/anladın); you misheard (/me); you heard (me/that) wrong; that is not what i said; that's not what i said");

        static bool Teaches(string text) { if (text.Length > 300) return false; text = Foreign.EnglishOr(text); List<Word> l = Word.Read(text); if (l == null || l.Count < 2) return false; Lesson t = Read(Polite.Strip(l), text); return t != null && t.What != What.List; }

        /// <summary>null: these words teach nothing.</summary>
        static Lesson Read(List<Word> l, string source)
        {
            Lesson t = Parse(l, source); if (t != null) return t;
            // "Süsül değil Süzül": elsewhere the name at the end only calls Süzül, here it is what the sentence is about.
            List<Word> all = Word.Read(source); if (all == null || all.Count == l.Count || all.Count > 12 || !all.Exists(delegate(Word w) { return w.Plain == "suzul"; })) return null;
            foreach (Word w in all) if (w.Plain == "suzul") { w.Norm = w.Plain = w.Stem = "suzul*"; } return Parse(Polite.Strip(all), source);
        }
        static Lesson Parse(List<Word> l, string source)
        {
            string fixedOne = whole.Find(l); if (fixedOne != null) return new Lesson { What = fixedOne == "list" ? What.List : fixedOne == "clear" ? What.ForgetAll : What.Alone, Clear = true };
            if (l.Count < 2 || l.Count > 40) return null; Lesson told = Told(l, source); if (told != null && told.Clear) return told; return Meant(l, source) ?? Learn(l, source) ?? Forgetting(l, source) ?? Not(l, source) ?? told;
        }
        static string At(List<Word> l, int i) { return i >= 0 && i < l.Count && !l[i].Quoted ? l[i].Plain : ""; }
        /// <summary>These words as they were written, without an ending behind an apostrophe.</summary>
        static string Piece(List<Word> l, int from, int to, string source)
        {
            if (from >= to || to - from > 4) return ""; Word last = l[to - 1]; string s = source.Substring(l[from].Start, last.TextEnd - l[from].Start);
            if (!last.Quoted && last.Ending.Length > 0 && Phrases.IsCase(last.Ending)) { int q = s.LastIndexOfAny(new[] { '\'', '’' }); if (q > 0) s = s.Substring(0, q); } return Tidy(s);
        }
        static bool Is(List<Word> l, int from, string words) { string[] w = words.Split(' '); for (int i = 0; i < w.Length; i++) if (At(l, from + i) != w[i]) return false; return true; }

        /// <summary>"Yanlış duydun, Premiere'i aç dedim", "you misheard, I said open Premiere".</summary>
        static Lesson Told(List<Word> l, string source)
        {
            int from = 0, to = l.Count; while (from < to && refusals.Contains(At(l, from))) from++; bool wrong = false, said = false;
            foreach (string s in new[] { "beni yanlis duydun", "beni yanlis anladin", "yanlis duydun", "yanlis anladin", "yanlis duymussun", "yanlis anlamissin", "yanlis yazdin", "oyle demedim", "onu demedim", "you misheard me", "you misheard", "you heard me wrong", "you heard wrong", "you heard that wrong" }) if (Is(l, from, s)) { from += s.Split(' ').Length; wrong = true; break; }
            while (from < to && (At(l, from) == "ben" || At(l, from) == "sana" || refusals.Contains(At(l, from)))) from++;
            if (Is(l, from, "i said") || Is(l, from, "i meant")) { from += 2; said = true; }
            foreach (string s in new[] { "dedim sana", "demek istedim", "demek istemistim", "dedim", "demistim", "diyecektim", "diyorum" }) { int n = s.Split(' ').Length; if (to - n > from && Is(l, to - n, s)) { to -= n; said = true; break; } }
            if (from >= to || !wrong && !said) return null;
            return new Lesson { What = What.Told, Right = source.Substring(l[from].Quoted ? l[from].Start - 1 : l[from].Start, l[to - 1].End + (l[to - 1].Quoted ? 1 : 0) - (l[from].Quoted ? l[from].Start - 1 : l[from].Start)).Trim(' ', ',', '.', ';', ':'), Clear = wrong };
        }

        /// <summary>"Bundan sonra 'prömiyer' deyince Premiere anla", "when you hear X, write Y".</summary>
        static Lesson Meant(List<Word> l, string source)
        {
            int from = 0; if (Is(l, 0, "bundan sonra") || Is(l, 0, "from now")) from = 2; if (from == 2 && At(l, 2) == "on") from = 3; while (At(l, from) == "ben" || At(l, from) == "sen" || At(l, from) == "artik" || At(l, from) == "eger") from++; int n = l.Count, k = -1, to = n;
            if ((At(l, from) == "when" || At(l, from) == "whenever" || At(l, from) == "if") && (Is(l, from + 1, "i say") || Is(l, from + 1, "you hear")))
            {
                bool hear = At(l, from + 1) == "you"; int a = from + 3; for (int i = a + 1; i < n && k < 0; i++) if (At(l, i) == "understand" || At(l, i) == "mean" && At(l, i - 1) == "i" || At(l, i) == "means" && At(l, i - 1) == "it" || hear && At(l, i) == "write") k = i;
                if (k < 0) return null; int end = At(l, k) == "mean" || At(l, k) == "means" ? k - 1 : k; string x = Piece(l, a, end, source), y = Piece(l, k + 1, n, source); return x == "" || y == "" ? null : new Lesson { What = What.Wrong, Heard = x, Right = y, Clear = true };
            }
            for (int i = from + 1; i < n - 1 && k < 0; i++) if (when.Contains(At(l, i))) k = i; if (k < 0) return null; bool hears = At(l, k).StartsWith("duy", StringComparison.Ordinal);
            if (Is(l, n - 2, "demek istiyorum") || Is(l, n - 2, "demek istedim")) to = n - 2; else if (understand.Contains(At(l, n - 1)) || hears && At(l, n - 1) == "yaz") to = n - 1; else return null;
            int last = k; if (At(l, last - 1) == "diye" || kinds.Contains(At(l, last - 1))) last--; int first = k + 1; if (At(l, first) == "sen" || At(l, first) == "bunu" || At(l, first) == "onu") first++; if (At(l, to - 1) == "diye" || At(l, to - 1) == "olarak" || kinds.Contains(At(l, to - 1))) to--;
            string heard = Piece(l, from, last, source), right = Piece(l, first, to, source); return heard == "" || right == "" ? null : new Lesson { What = What.Wrong, Heard = heard, Right = right, Clear = true };
        }

        /// <summary>"Şu ismi öğren: Kağan Yılmaz", "Ayşenur ismini öğren", "learn the name X".</summary>
        static Lesson Learn(List<Word> l, string source)
        {
            int n = l.Count, from = -1, to = n; string v;
            for (int i = 1; i < n - 1 && i < 6 && from < 0; i++) if (At(l, i) == "ogren" && kinds.Contains(At(l, i - 1)) && (i == 1 || pointing.Contains(At(l, i - 2)))) from = i + 1;
            if (from < 0 && At(l, 0) == "learn") { int i = 1; while (i < n && (At(l, i) == "this" || At(l, i) == "the" || At(l, i) == "these" || At(l, i) == "a" || At(l, i) == "new" || At(l, i) == "my")) i++; if (At(l, i) == "name" || At(l, i) == "word" || At(l, i) == "names" || At(l, i) == "words") from = i + 1; }
            if (from < 0 && At(l, 0) == "add" && n > 3 && (At(l, n - 1) == "dictionary" || Is(l, n - 2, "word list"))) { from = 1; to = n - 1; while (to > from && (At(l, to - 1) == "my" || At(l, to - 1) == "the" || At(l, to - 1) == "to" || At(l, to - 1) == "your" || At(l, to - 1) == "word")) to--; }
            if (from < 0) { int k = Verbs.End(l, out v); if (k > 0 && v == "ogren" && n > k + 1 && kinds.Contains(At(l, n - k - 1))) { from = 0; to = n - k - 1; while (from < to && pointing.Contains(At(l, from))) from++; } else if (k > 0 && v == "ekle" && n > k + 1 && At(l, n - k - 1).StartsWith("sozlu", StringComparison.Ordinal)) { from = 0; to = n - k - 1; } else if (k > 0 && v == "ekle" && n > k + 1 && At(l, 0).StartsWith("sozlu", StringComparison.Ordinal)) { from = 1; to = n - k; } }
            if (from < 0 || from >= to) return null; var words = new List<string>(); int a = from;
            for (int i = from; i < to; i++)
            {
                bool and = At(l, i) == "ve" || At(l, i) == "and" || Foreign.Is("and", At(l, i)); if (and || l[i].Break || i == to - 1) { int end = and ? i : i + 1; if (end > a) { string w = Piece(l, a, end, source); if (w == "") return null; words.Add(w); } a = i + 1; }
            }
            return words.Count == 0 || words.Count > 20 ? null : new Lesson { What = What.Words, Words = words, Clear = true };
        }

        /// <summary>"Premiere kelimesini unut", "forget the word X".</summary>
        static Lesson Forgetting(List<Word> l, string source)
        {
            string v; int n = l.Count, k = Verbs.End(l, out v); if (k > 0 && (v == "unut" || v == "sil") && n > k + 1 && kinds.Contains(At(l, n - k - 1)) && !pointing.Contains(At(l, 0))) { string w = Piece(l, 0, n - k - 1, source); return w == "" ? null : new Lesson { What = What.Forget, Right = w }; }
            if ((At(l, 0) == "forget" || At(l, 0) == "delete") && At(l, 1) == "the" && (At(l, 2) == "word" || At(l, 2) == "name") && n > 3) { string w = Piece(l, 3, n, source); return w == "" ? null : new Lesson { What = What.Forget, Right = w }; } return null;
        }

        /// <summary>"Hayır, Ayşegül değil Ayşenur", "Ayşenur, Ayşegül değil", "not X, Y".</summary>
        static Lesson Not(List<Word> l, string source)
        {
            int from = 0, to = l.Count, k = -1; while (from < to && (refusals.Contains(At(l, from)) || At(l, from) == "sadece")) from++; if (to - from < 3 || to - from > 9) return null; string x, y;
            foreach (string s in new[] { "demek istedim", "demek istemistim", "dedim", "demistim", "diyecektim", "olacak", "olacakti", "yani", "instead" }) { int n = s.Split(' ').Length; if (to - n > from + 2 && Is(l, to - n, s)) { to -= n; break; } }
            for (int i = from; i < to; i++) if (At(l, i) == "degil") { if (k >= 0) return null; k = i; }
            if (k == to - 1) { int b = -1; for (int i = from; i < k - 1; i++) if (l[i].Break || At(l, i) == "dedim") { if (b >= 0) return null; b = i; } if (b < 0) return null; y = Piece(l, from, At(l, b) == "dedim" ? b : b + 1, source); x = Piece(l, b + 1, k, source); }
            else if (k > from) { x = Piece(l, from, k, source); y = Piece(l, k + 1, to, source); }
            else if (k < 0)
            {
                int not = -1; for (int i = from; i < to; i++) if (At(l, i) == "not") { if (not >= 0) return null; not = i; } if (not < 0) return null;
                if (not > from) { int a = from; if (At(l, a) == "its" || At(l, a) == "i") a++; if (At(l, a) == "is" || At(l, a) == "said" || At(l, a) == "meant") a++; y = Piece(l, a, not, source); x = Piece(l, not + 1, to, source); if (a == from && !l[not - 1].Break) return null; }
                else { int b = -1; for (int i = not + 1; i < to - 1 && b < 0; i++) if (l[i].Break || At(l, i + 1) == "but") b = i; if (b < 0) return null; int a = At(l, b + 1) == "but" ? b + 2 : b + 1; x = Piece(l, not + 1, b + 1, source); y = Piece(l, a, to, source); }
            }
            else return null;
            if (x == "" || y == "" || x.Split(' ').Length > 3 || y.Split(' ').Length > 3 || Flat(x) == Flat(y)) return null; return new Lesson { What = What.Wrong, Heard = x, Right = y, Clear = l.Exists(delegate(Word w) { return w.Quoted; }) };
        }

        static double Alike(string a, string b) { return TextTools.Similarity(TextTools.Compact(a), TextTools.Compact(b)); }
        static bool AllCommon(string s) { if (Foreign.Is("everyday", s)) return true; foreach (string w in Flat(s).Split(' ')) if (!IsCommon(w)) return false; return true; }

        readonly HashSet<string> wished = new HashSet<string>();        // corrections that were made for the moment only; the second time Süzül asks whether that is always so

        // ---------------------------------------------------------------- what was said lately

        readonly List<KeyValuePair<long, string>> said = new List<KeyValuePair<long, string>>(); internal Task Quiet;
        /// <summary>The last command that was spoken, not these words themselves; null: none in this time.</summary>
        string Before(string words, int ms) { lock (gate) for (int i = said.Count - 1; i >= 0; i--) if (Flat(said[i].Value) != Flat(words)) return Clock() - said[i].Key <= ms ? said[i].Value : null; return null; }

        /// <summary>A spoken command is about to be carried out. Counts the words in it, and learns from a correction when there is no doubt about it.</summary>
        public void Said(string words)
        {
            if (string.IsNullOrWhiteSpace(words) || words.Length > 600) return; string before = Before(words, 20000);
            lock (gate)
            {
                said.Add(new KeyValuePair<long, string>(Clock(), words)); if (said.Count > 6) said.RemoveAt(0); foreach (NameEntry e in items) if (Contains(words, e.Word)) { e.Used++; dirty = true; }
                if (dirty && Clock() - savedAt > 300000) Save();
            }
            words = Foreign.EnglishOr(words); List<Word> l = Word.Read(words); Lesson t = before == null || l == null || l.Count < 2 ? null : Read(Polite.Strip(l), words); if (t == null || t.What != What.Wrong && t.What != What.Told) return;
            // Asking Windows about the spelling takes a moment, and the command must not wait for it.
            Quiet = Task.Factory.StartNew(delegate { try { Lesson w = t.What == What.Told ? Difference(before, t.Right) : t; if (w != null && (t.What == What.Told || Contains(before, w.Heard))) Sure(w.Heard, w.Right); } catch (Exception e) { ErrorLog.Write("names", e); } });
        }

        /// <summary>Learns quietly: the mistake only when it is no word of its own and sounds like the right one, a name as it is written always.</summary>
        void Sure(string heard, string right)
        {
            if (AllCommon(right) || WordProblem(right) != null) return; bool sure = Alike(heard, right) >= 0.5 && HeardProblem(heard) == null && IsWord(heard) == false && !IsCommand(heard) && !IsAnotherWord(heard, right);
            if (sure || char.IsUpper(right[0])) Put(right, sure ? new List<string> { heard } : new List<string>());
        }

        /// <summary>What differs between the sentence that was understood and the one that was meant; null when that is not one short place.</summary>
        static Lesson Difference(string before, string now)
        {
            List<Token> a = Tokens(before ?? ""), b = Tokens(now ?? ""); int i = 0, ea = a.Count, eb = b.Count; while (i < ea && i < eb && a[i].Flat == b[i].Flat) i++; while (ea > i && eb > i && a[ea - 1].Flat == b[eb - 1].Flat) { ea--; eb--; }
            int most = Han.In(now) ? 8 : 3; if (ea == i || eb == i || ea - i > most || eb - i > most) return null; Token la = a[ea - 1], lb = b[eb - 1]; string x = before.Substring(a[i].Start, la.Start + la.Length - a[i].Start), y = now.Substring(b[i].Start, lb.Start + lb.Length - b[i].Start);
            string end = lb.Stem >= 0 ? lb.Flat.Substring(lb.Stem) : ""; if (end.Length > 0) y = y.Substring(0, y.Length - end.Length - 1);                                       // "Premiere'i" and "prömiyeri": the ending belongs to neither
            if (la.Stem >= 0) x = x.Substring(0, x.Length - (la.Length - la.Stem)); else if (end.Length > 0 && la.Flat.Length > end.Length + 2 && la.Flat.EndsWith(end, StringComparison.Ordinal)) x = x.Substring(0, x.Length - end.Length);
            x = Tidy(x); y = Tidy(y); return x == "" || y == "" || Flat(x) == Flat(y) || Alike(x, y) < 0.5 ? null : new Lesson { What = What.Wrong, Heard = x, Right = y };
        }
        /// <summary>The sentence with the right word in it, null when the wrong one is not there.</summary>
        static string Repaired(string sentence, string heard, string right)
        {
            var one = new List<Token>(Tokens(sentence)); string[] f = Forms(heard); for (int i = 0; i < one.Count; i++)
            {
                int end, n = Fits(one, i, f, out end); if (n == 0) continue; Token last = one[i + n - 1]; string all = sentence.Substring(last.Start, last.Length), tail = end == 0 ? "" : last.Stem >= 0 ? all.Substring(last.Stem + 1) : all.Substring(all.Length - end), stem = last.Stem >= 0 ? all.Substring(0, last.Stem) : all.Substring(0, all.Length - end);
                return sentence.Substring(0, one[i].Start) + With(right, stem, tail) + sentence.Substring(last.Start + last.Length);
            }
            return null;
        }

        // ---------------------------------------------------------------- commands

        /// <summary>null: these words are about something else.</summary>
        internal IntentResult Resolve(List<Word> l, string source, Intents intents, IntentContext context)
        {
            Lesson t = Read(l, source); if (t == null) return null; source = Foreign.Said ?? source;       // from here on it is compared with what was said before
            switch (t.What)
            {
                case What.List: return Helpers.Do(delegate { return List(); }, true);
                case What.ForgetAll: return new IntentResult { Complete = true, Act = delegate(ActContext c) { return Helpers.Say(ForgetAll(c), true); } };
                case What.Forget: string gone = t.Right; lock (gate) if (Get(gone) == null) return Helpers.Say(Settings.L("“" + gone + "” diye bir kelime öğrenmemiştim.", "I had not learned the word “" + gone + "”."), true); return Helpers.Do(delegate { return Forget(gone); }, true);
                case What.Words: List<string> all = t.Words; return Helpers.Do(delegate { return LearnWords(all); }, false);
                case What.Alone: return Helpers.Say(Settings.L("Ne demiştin? Şöyle söyle: “yanlış duydun, Premiere'i aç dedim”.", "What did you say? Tell me like this: “you misheard, I said open Premiere”."), false);
                case What.Told:
                    if (!t.Clear) { Lesson d = Difference(Before(source, 60000), t.Right); if (d == null) return null; }          // "Ali'ye gel dedim" tells something else
                    return new IntentResult { Act = delegate(ActContext c) { return Again(source, t.Right, intents, context); } };
            }
            // "X değil Y" may also be about anything in the world. It is a lesson when it is said so, or when X was just heard.
            bool heardNow = Contains(Before(source, 10000), t.Heard), heardLately = heardNow || Contains(Before(source, 60000), t.Heard);
            if (!t.Clear) { if (heardNow && Connected()) return null; if (AllCommon(t.Heard) || AllCommon(t.Right)) return null; if (!heardLately && !(char.IsUpper(t.Right[0]) && Alike(t.Heard, t.Right) >= 0.5)) return null; }
            return new IntentResult { Complete = t.Clear, Act = delegate(ActContext c) { return Corrected(t, source, heardLately, intents, context, c); } };
        }

        IntentResult Corrected(Lesson t, string source, bool heardLately, Intents intents, IntentContext context, ActContext c)
        {
            string again = heardLately ? Repaired(Before(source, 60000), t.Heard, t.Right) : null; bool map = t.Clear;
            if (!map)
            {
                // "Ayşegül" is a name of its own. It is only heard as another one when the user wants that.
                map = Alike(t.Heard, t.Right) >= 0.5 && IsWord(t.Heard) == false; string pair = Flat(t.Heard) + "=" + Flat(t.Right); bool twice; lock (gate) twice = !wished.Add(pair); if (!map && (again == null || twice)) map = c.Ask(Settings.L("Bundan sonra “" + t.Heard + "” duyunca “" + t.Right + "” anlayayım mı?", "From now on, shall I understand “" + t.Right + "” when I hear “" + t.Heard + "”?"));
            }
            NameEntry old; lock (gate) { old = Get(t.Right); if (old != null) old = Copy(old); } string problem = Add(t.Right, map ? t.Heard : ""); if (problem != null && again == null) return Helpers.Say(problem, true);
            if (problem == null) CanUndo(t.Right, old); if (again != null) return Run(again, intents, context);
            return Helpers.Say(map ? Settings.L("Tamam, “" + t.Heard + "” duyunca " + t.Right + " anlarım. İstemezsen “geri al” de.", "All right, when I hear “" + t.Heard + "” I understand " + t.Right + ". Say “undo” if you don't want that.") + Kept() : Settings.L("Tamam, " + t.Right + " adını aklımda tutarım.", "All right, I will remember the name " + t.Right + "."), true);
        }

        /// <summary>"Yanlış duydun, ... dedim": learns what differs, and does what was meant.</summary>
        IntentResult Again(string source, string now, Intents intents, IntentContext context)
        {
            string before = Before(source, 60000); Lesson d = before == null ? null : Difference(before, now); if (d != null) Sure(d.Heard, d.Right); return Run(now, intents, context);
        }
        static IntentResult Run(string sentence, Intents intents, IntentContext context)
        {
            IntentResult r = intents == null ? new IntentResult() : intents.Resolve(sentence, context); if (!r.IsLocal || r.Act != null) return new IntentResult { Instead = sentence, Complete = true, Heard = sentence }; r.Heard = r.Heard ?? sentence; return r;
        }

        string Kept() { return Problem == null ? "" : Settings.L("\nDosyaya yazılamadı, Süzül kapanınca unutulur.", "\nIt could not be saved, so it is lost when Süzül closes."); }
        void CanUndo(string word, NameEntry old)
        {
            if (Follow != null) Follow.CanUndo(delegate { lock (gate) { NameEntry e = Get(word); if (e != null) items.Remove(e); if (old != null) items.Add(Copy(old)); Save(); } Raise(); return Settings.L("Geri aldım, “" + word + "” eskisi gibi.", "Undone, “" + word + "” is as it was."); });
        }
        string LearnWords(List<string> words)
        {
            var done = new List<string>(); string last = null; foreach (string w in words) { NameEntry old; lock (gate) { old = Get(w); if (old != null) old = Copy(old); } string p = Add(w, ""); if (p != null) return p; done.Add(w); last = w; if (words.Count == 1) CanUndo(last, old); }
            return Settings.L("Öğrendim: " + string.Join(", ", done.ToArray()) + ". Yanlış duyarsam “yanlış duydun, … dedim” de.", "Learned: " + string.Join(", ", done.ToArray()) + ". If I still get it wrong, say “you misheard, I said …”.") + Kept();
        }
        string Forget(string word)
        {
            NameEntry old; lock (gate) { old = Get(word); if (old != null) old = Copy(old); } if (old == null || !Delete(word)) return Settings.L("O kelime zaten yok.", "That word is already gone.");
            if (Follow != null) Follow.CanUndo(delegate { lock (gate) { if (Get(old.Word) == null) items.Add(Copy(old)); Save(); } Raise(); return Settings.L("“" + old.Word + "” geri geldi.", "“" + old.Word + "” is back."); }); return Settings.L("“" + old.Word + "” kelimesini unuttum. Geri istersen “geri al” de.", "I forgot the word “" + old.Word + "”. Say “undo” to get it back.");
        }
        string ForgetAll(ActContext c)
        {
            List<NameEntry> all = All(); if (all.Count == 0) return Nothing; if (!c.Ask(Settings.L("Öğrendiğim " + all.Count + " kelimenin hepsini unutayım mı?", "Forget all " + all.Count + " words I learned?"))) return Settings.L("Tamam, hepsi duruyor.", "All right, I keep them."); Clear(); return Settings.L("Hepsini unuttum.", "I forgot them all.");
        }
        static string Nothing { get { return Settings.L("Henüz bir kelime öğrenmedim. Şöyle öğretebilirsin: “şu ismi öğren: Ayşenur” ya da “bundan sonra 'prömiyer' deyince Premiere anla”.", "I have not learned any words yet. Teach me like this: “learn this name: Siobhan” or “when I say 'premier', I mean Premiere”."); } }
        string List()
        {
            List<NameEntry> l = All(); if (l.Count == 0) return Nothing; var b = new StringBuilder(Settings.L("Öğrendiğim kelimeler:", "Words I learned:"));
            for (int i = 0; i < l.Count && i < 20; i++) { b.Append("\n• ").Append(l[i].Word); if (l[i].Heard.Count > 0) b.Append(Settings.L(" (duyduğum: ", " (heard as: ")).Append(string.Join(Settings.Comma, l[i].Heard.ToArray())).Append(Settings.Close); }
            if (l.Count > 20) b.Append(Settings.L("\nve " + (l.Count - 20) + " tane daha. Hepsi Ayarlar > Ses sayfasında.", "\nand " + (l.Count - 20) + " more. All of them are in Settings > Voice.")); return b.ToString();
        }
    }

    /// <summary>Windows' own spelling check, on this PC. It tells whether a misheard word is a word that people really say.</summary>
    static class Spelling
    {
        [ComImport, Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC")] class Factory { }
        [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFactory { [PreserveSig] int Languages(out IntPtr list); [PreserveSig] int IsSupported([MarshalAs(UnmanagedType.LPWStr)] string tag, [MarshalAs(UnmanagedType.Bool)] out bool yes); [PreserveSig] int Create([MarshalAs(UnmanagedType.LPWStr)] string tag, out IChecker checker); }
        [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IChecker { [PreserveSig] int Language(out IntPtr tag); [PreserveSig] int Check([MarshalAs(UnmanagedType.LPWStr)] string text, out IErrors errors); }
        [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IErrors { [PreserveSig] int Next(out IntPtr error); }

        /// <summary>null: Windows has no dictionary for this language.</summary>
        public static bool? Knows(string words) { using (var c = new Dictionary(Settings.Culture.Name)) return c.Knows(words); }

        /// <summary>One language, for many questions in a row. Stays on the thread that made it.</summary>
        public sealed class Dictionary : IDisposable
        {
            readonly object factory; readonly IChecker checker;
            public Dictionary(string tag)
            {
                bool yes; try { factory = new Factory(); if (((IFactory)factory).IsSupported(tag, out yes) == 0 && yes) ((IFactory)factory).Create(tag, out checker); } catch (COMException) { checker = null; } catch (InvalidCastException) { checker = null; }       // Windows without the spelling check
            }
            public bool? Knows(string words)
            {
                IErrors e = null; if (checker == null || checker.Check(words, out e) != 0) return null;
                try { IntPtr error; int r = e.Next(out error); if (error != IntPtr.Zero) Marshal.Release(error); return r == 0 ? false : r == 1 ? true : (bool?)null; } finally { Marshal.ReleaseComObject(e); }        // 0: a mistake was found
            }
            public void Dispose() { if (checker != null) Marshal.ReleaseComObject(checker); if (factory != null) Marshal.ReleaseComObject(factory); }
        }
    }
}
