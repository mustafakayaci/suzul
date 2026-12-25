// Dictation: what is spoken is typed at the cursor of the window in front, until "dikte bitir", Esc or another window.
// Dictation: the words that switch it. DictationText: spoken punctuation, capitals, spaces; no window, no state of its own.
// DictationPen: the safety rules of one window, typing and taking back.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace Suzul
{
    public enum DictationOrder { None, End, DropPiece, DropSentence, DropWord }

    public static class Dictation
    {
        /// <summary>Dictation is running. The bar keeps Esc for it.</summary>
        public static volatile bool On;

        static readonly string[] Starts = { "dikte baslat", "dikteyi baslat", "dikteye basla", "dikte basla", "dikte ac", "dikteyi ac", "dikte modu", "dikte modunu ac", "dikte et", "dikte yap", "diktasyon baslat", "diktasyonu baslat", "yazmaya basla", "soylediklerimi yaz", "dediklerimi yaz", "start dictation", "start dictating", "begin dictation", "dictation mode", "start typing", "take dictation", "take a dictation", "begin dictating", "dictation on", "open dictation", "turn on dictation", "let me dictate", "i want to dictate", "dictate", "type what i say", "write what i say", "write down what i say", "voice typing" };
        static readonly string[] Ends = { "dikte bitir", "dikteyi bitir", "dikte bitti", "dikteyi durdur", "dikte durdur", "dikteyi kapat", "dikte kapat", "dikteyi birak", "diktasyonu bitir", "diktasyonu kapat", "diktasyonu durdur", "yazmayi birak", "yazmayi bitir", "yazmayi durdur", "yazmayi kes", "stop dictation", "end dictation", "finish dictation", "stop dictating", "stop typing", "stop writing", "end dictating", "finish dictating", "exit dictation", "turn off dictation", "dictation off", "im done dictating" };
        static readonly string[] Pieces = { "sil onu", "onu sil", "sil bunu", "bunu sil", "son yazdigini sil", "son dedigimi sil", "geri al", "delete that", "scratch that", "undo that", "remove that", "erase that", "no scratch that" };
        static readonly string[] Sentences = { "son cumleyi sil", "cumleyi sil", "delete the last sentence", "delete last sentence", "scratch the last sentence", "remove the last sentence", "erase the last sentence" };
        static readonly string[] Words = { "son kelimeyi sil", "kelimeyi sil", "delete the last word", "delete last word", "scratch the last word", "remove the last word", "erase the last word" };

        static readonly Regex Polite = new Regex(@"^(?:(?:hey |ey )?suzul |hadi |tamam |simdi |lutfen |please |ok |okay )+|(?: lutfen| please| artik| simdi| now| suzul)+$", RegexOptions.CultureInvariant);
        static string Core(string words) { return Bare(Foreign.EnglishOr(words ?? "")); }
        static string Bare(string words) { return Polite.Replace(Transcript.Fold(words), ""); }

        // Whisper writes "dikte" as "dikde", "dik te", "tikte": near is enough, because all of these are whole sentences of two or three words.
        static bool Is(string core, string[] list, double near)
        {
            if (core.Length == 0 || core.Length > 28) return false; string c = core.Replace(" ", "");
            // Only the unusual word may be misheard; "yazmaya başladı" is a sentence like any other.
            foreach (string s in list) { if (core == s) return true; string t = s.Replace(" ", ""); if (c == t || (t.IndexOf("dikt", StringComparison.Ordinal) >= 0 || t.IndexOf("dictat", StringComparison.Ordinal) >= 0) && (c[0] == t[0] || t[0] == 'd' && c[0] == 't') && TextTools.Similarity(c, t) >= near) return true; }
            return false;
        }

        // "Dikte başlığınız", "dikte başlant": nobody says anything else that begins like this.
        static readonly Regex NearStart = new Regex(@"^(dik ?te|tikte|dikde)(yi|ye)? ?basl[a-z]{0,8}$", RegexOptions.CultureInvariant);
        public static bool IsStart(string words) { string c = Core(words); return (NearStart.IsMatch(c) || Is(c, Starts, 0.86) || Heard("start dictation", words)) && !Is(c, Ends, 0.95); }
        static bool Heard(string what, string words) { return Foreign.Contains("dictation", words) && Foreign.Now.Near(what, words); }

        /// <summary>What a piece asks for besides being typed. Only a whole piece counts; "dikteyi bitir" also at the end of one, before is then what comes before it.</summary>
        public static DictationOrder Order(string words, out string before)
        {
            before = ""; string c = Core(words);
            if (Transcript.IsStop(words) || Is(c, Ends, 0.86) || Heard("stop dictation", words)) return DictationOrder.End;
            if (Array.IndexOf(Pieces, c) >= 0) return DictationOrder.DropPiece;
            if (Array.IndexOf(Sentences, c) >= 0) return DictationOrder.DropSentence;
            if (Array.IndexOf(Words, c) >= 0) return DictationOrder.DropWord;
            if (OwnEnd(words, out before)) return DictationOrder.End; string[] w = (words ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int n = 3; n >= 2; n--)
            {
                if (w.Length <= n) continue; string last = Bare(string.Join(" ", w, w.Length - n, n)), first = string.Join(" ", w, 0, w.Length - n);
                bool own = ".!?…,;".IndexOf(first[first.Length - 1]) >= 0, clear = last.StartsWith("dikte", StringComparison.Ordinal) || last.EndsWith("dictation", StringComparison.Ordinal);
                if ((own || clear) && Array.IndexOf(Ends, last) >= 0) { before = first; return DictationOrder.End; }
            }
            before = words; return DictationOrder.None;
        }

        /// <summary>"Das war alles. Diktat beenden", "今天就到这里，停止听写" in the languages of lang/: behind a sign, or with the word for dictation in it.</summary>
        static bool OwnEnd(string words, out string before)
        {
            before = ""; if (Foreign.Now == null || string.IsNullOrWhiteSpace(words)) return false; string t = words.TrimEnd(' ', '.', '!', '?', '。', '！', '？'); int least = Math.Max(1, t.Length - 30);
            for (int i = t.Length - 2; i >= least; i--)
            {
                bool sign = ".!?…,;。！？，；、".IndexOf(t[i - 1]) >= 0 || t[i - 1] == ' ' && i > 1 && ".!?…,;".IndexOf(t[i - 2]) >= 0; if (!sign && t[i - 1] != ' ' && !Han.Is(t[i])) continue; string last = t.Substring(i);
                if (!sign && !Foreign.Contains("dictation", last) || Foreign.English(last) != "stop dictation") continue; before = t.Substring(0, i).TrimEnd(); return true;
            }
            return false;
        }

        // Thanks and goodbyes are what Whisper makes up from a cough, but also how letters end.
        static readonly HashSet<string> Courtesy = new HashSet<string>(new[] { "tesekkurler", "tesekkur ederim", "tesekkur ederiz", "cok tesekkurler", "gorusmek uzere", "thank you", "you" });
        /// <summary>The words with their punctuation, or "" when they are no speech.</summary>
        public static string Clean(string text, string hint, byte[] wave)
        {
            string line = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            if (Transcript.Clean(line, hint).Length > 0) return line;
            return (Courtesy.Contains(Transcript.Fold(line)) || Foreign.Is("phantom-thanks", line)) && Voiced(wave) >= 25 ? line : "";
        }
        /// <summary>Blocks of 20 ms that are clearly louder than the quietest ones of the clip.</summary>
        internal static int Voiced(byte[] wave)
        {
            var l = new List<double>(); for (int at = 44; at + Pcm.BlockBytes <= wave.Length; at += Pcm.BlockBytes) { var b = new byte[Pcm.BlockBytes]; Buffer.BlockCopy(wave, at, b, 0, b.Length); l.Add(Pcm.Rms(b)); }
            if (l.Count == 0) return 0; var s = l.OrderBy(delegate(double x) { return x; }).ToList(); double limit = Math.Max(110, Math.Max(3 * s[s.Count / 10], 0.15 * s[s.Count - 1])); return l.Count(delegate(double x) { return x > limit; });
        }

        /// <summary>What the speech model reads before a clip: with these words in it, it writes them as they are said.</summary>
        public static string Hint { get { return Settings.L("Türkçe dikte: Merhaba, nasılsın? Virgül, nokta, soru işareti, yeni satır, yeni paragraf, tırnak aç. Sil onu. Son cümleyi sil. Yazmayı bırak. Dikteyi bitir.", "English dictation: Hello, how are you? Comma, period, question mark, new line, new paragraph, open quote. Scratch that. Stop typing. Stop dictation."); } }

        public static string Status { get { return Settings.L("Dikte açık, söylediğini yazıyorum. “Dikte bitir” ya da Esc bitirir", "Dictating: I type what you say. “Stop dictation” or Esc ends it"); } }
    }

    /// <summary>One piece to type. Erase: characters before it that go first.</summary>
    public struct DictationPiece { public int Erase; public string Text; public bool SoftDot, Open; }

    public static class DictationText
    {
        enum M { Mark, Line, OpenQuote, CloseQuote, OpenBrace }
        sealed class Spoken { public string[] Words; public M Kind; public string Sign; }
        static readonly List<Spoken> Turkish = Make("uc nokta=…|iki nokta ust uste=:|iki nokta=:|noktali virgul=;|nokta=.|nukta=.|virgul=,|virgil=,|wilgul=,|vilgul=,|soru isareti=?|sorun isareti=?|soru isaret=?|unlem isareti=!|unlem=!|parantez kapat=)|parantezi kapat=)", "yeni satir=\n|yeni satira gec=\n|alt satir=\n|alt satira gec=\n|yeni paragraf=\n\n|yeni para graf=\n\n", "tirnak ac|tirnagi ac|tirnak isareti ac", "tirnak kapat|tirnagi kapat|tirnak kapa|tirnak isareti kapat", "parantez ac|parantezi ac");
        static readonly List<Spoken> English = Make("dot dot dot=…|ellipsis=…|semicolon=;|semi colon=;|colon=:|full stop=.|period=.|comma=,|question mark=?|exclamation mark=!|exclamation point=!|close parenthesis=)|close bracket=)", "new line=\n|newline=\n|next line=\n|new paragraph=\n\n", "open quote|open quotes|open quotation marks", "close quote|close quotes|close quotation marks|end quote|unquote", "open parenthesis|open bracket");
        static List<Spoken> Make(string marks, string lines, string open, string close, string brace)
        {
            var l = new List<Spoken>(); Action<string, M, string> add = delegate(string words, M kind, string sign) { l.Add(new Spoken { Words = words.Split(' '), Kind = kind, Sign = sign }); };
            foreach (string s in marks.Split('|')) { int i = s.IndexOf('='); add(s.Substring(0, i), M.Mark, s.Substring(i + 1)); } foreach (string s in lines.Split('|')) { int i = s.IndexOf('='); add(s.Substring(0, i), M.Line, s.Substring(i + 1)); }
            foreach (string s in open.Split('|')) add(s, M.OpenQuote, "\""); foreach (string s in close.Split('|')) add(s, M.CloseQuote, "\""); foreach (string s in brace.Split('|')) add(s, M.OpenBrace, "(");
            l.Sort(delegate(Spoken a, Spoken b) { return b.Words.Length - a.Words.Length; }); return l;
        }

        // "Bu nokta önemli", "a period of time": then it is a word.
        static readonly HashSet<string> Before = new HashSet<string>("bu su o bir her hangi hicbir son ilk ayni tek kac kritik onemli ortak baslangic bitis bulusma zayif guclu iki uc dort bes ana cikis varis kilit can alici hassas en a an the this that each every same long short trial grace first last no any of which".Split(' '));
        static readonly HashSet<string> After = new HashSet<string>("atisi atislari koy koydu koyalim koyun olarak var yok arasinda arasindaki of".Split(' '));

        const string Marks = ",.;:!?…，。；：！？、", Terminal = ".!?…。！？";
        static bool Dot(char c) { return c == '.' || c == '。'; }

        /// <summary>The signs of the languages in lang/, from the part @sign: of their file.</summary>
        static Spoken Own(string sign)
        {
            string s = sign == "new line" ? "\n" : sign == "new paragraph" ? "\n\n" : sign.Substring(sign.LastIndexOf(' ') + 1); bool quote = "\"“”„«»「」『』".IndexOf(s[0]) >= 0;
            return new Spoken { Words = new string[1], Sign = s, Kind = s[0] == '\n' ? M.Line : sign.StartsWith("open ", StringComparison.Ordinal) ? quote ? M.OpenQuote : M.OpenBrace : sign.StartsWith("close ", StringComparison.Ordinal) && quote ? M.CloseQuote : M.Mark };
        }
        /// <summary>The signs that close something. “ closes in German and opens in English.</summary>
        static string Closers(Foreign.Speech own) { return own == null ? "" : string.Concat(own.Fixed("sign").Values.Where(delegate(string s) { return s.StartsWith("close ", StringComparison.Ordinal); }).Select(delegate(string s) { return s.Substring(6); }).ToArray()); }

        /// <summary>raw: what was heard. tail: the text before the cursor, as far as it is known; "" at the beginning. softDot: the last full stop there was made by Whisper, so a spoken mark may take its place. open: a quotation is open.</summary>
        public static DictationPiece Shape(string raw, string tail, bool softDot, bool open, string language)
        {
            var culture = Tongue.Culture(language); List<Spoken> list = language == "tr" ? Turkish : English; tail = tail ?? ""; char[] gaps = { ' ', '\n', '\t' };
            string[] w = (raw ?? "").Split(gaps, StringSplitOptions.RemoveEmptyEntries); var f = w.Select(delegate(string x) { return Transcript.Fold(x); }).ToArray(); Foreign.Speech own = language == "tr" || language == "en" ? null : Foreign.Open(language); List<Spoken> signs = null; string closers = Closers(own);
            if (own != null)
            {
                var all = new List<string>(); signs = new List<Spoken>(); bool after = false;
                foreach (var h in own.Signs(raw ?? "")) { if (h.Sign != null) { all.Add(""); signs.Add(Own(h.Sign)); after = true; continue; } string t = after ? h.Text.TrimStart(Marks.ToCharArray()).TrimStart() : h.Text; after = false; foreach (string x in t.Split(gaps, StringSplitOptions.RemoveEmptyEntries)) { all.Add(x); signs.Add(null); } } w = all.ToArray();
            }
            var b = new StringBuilder(); var r = new DictationPiece { Open = open }; bool glue = false, capital = false, soft = false, first = true;      // glue: no space before the next word; soft: the last sign in b is Whisper's
            for (int i = 0; i < w.Length; )
            {
                Spoken s = signs != null ? signs[i] : At(list, w, f, i);
                if (s == null)
                {
                    string word = w[i++], bare = word.TrimEnd(Marks.ToCharArray()); if (bare.Length == 0 && b.Length == 0 && tail.Length == 0) continue;
                    if (first) word = First(word, tail, culture, own, closers); if (capital) word = Upper(word, culture);
                    if (!glue && (NeedsSpace(b.Length > 0 ? b.ToString() : tail, word, closers) || b.Length > 0 && i > 1 && (signs == null || signs[i - 2] == null) && Mixed(b[b.Length - 1], word[0]))) b.Append(' ');
                    b.Append(word); glue = capital = first = false; soft = Marks.IndexOf(word[word.Length - 1]) >= 0; continue;
                }
                i += s.Words.Length; char last = b.Length > 0 ? b[b.Length - 1] : '\0';
                if (s.Kind == M.Mark)
                {
                    if (b.Length > 0) { if (soft && Marks.IndexOf(last) >= 0) while (b.Length > 0 && Marks.IndexOf(b[b.Length - 1]) >= 0) b.Length--; b.Append(s.Sign); }
                    else if (softDot && tail.Length > 0 && Dot(tail[tail.Length - 1])) { if (Dot(s.Sign[0])) { first = false; capital = true; softDot = false; continue; } r.Erase = 1; b.Append(s.Sign); }
                    else b.Append(s.Sign);
                    capital = Terminal.IndexOf(s.Sign[0]) >= 0; glue = false;
                }
                else if (s.Kind == M.Line) { if (soft && (last == ',' || last == ';' || last == ':')) b.Length--; while (b.Length > 0 && b[b.Length - 1] == ' ') b.Length--; b.Append(s.Sign); capital = glue = true; }
                else if (s.Kind == M.CloseQuote) { if (soft && last == ',') b.Length--; b.Append(s.Sign); r.Open = false; glue = false; }
                else { if (soft && last == ',') b.Length--; if (NeedsSpace(b.Length > 0 ? b.ToString() : tail, "a", closers)) b.Append(' '); b.Append(s.Sign); if (s.Kind == M.OpenQuote) r.Open = true; glue = true; }
                soft = false; first = false;
            }
            r.Text = b.ToString(); r.SoftDot = soft && b.Length > 0 && Dot(b[b.Length - 1]) && !(b.Length > 1 && b[b.Length - 2] == '.'); return r;
        }

        static Spoken At(List<Spoken> list, string[] w, string[] f, int i)
        {
            foreach (Spoken s in list)
            {
                int n = s.Words.Length; if (i + n > w.Length) continue; bool same = true; for (int k = 0; k < n && same; k++) same = f[i + k] == s.Words[k]; if (!same) continue;
                if (s.Kind != M.Mark || s.Sign == ")" || s.Words[n - 1] == "isareti" || s.Words[n - 1] == "mark") return s;
                // Whisper puts its own signs around a spoken one, and that settles it.
                bool set = (i > 0 && Marks.IndexOf(w[i - 1][w[i - 1].Length - 1]) >= 0) && (i + n >= w.Length || Marks.IndexOf(w[i + n - 1][w[i + n - 1].Length - 1]) >= 0);
                if (!set && ((i > 0 && Before.Contains(f[i - 1])) || (i + n < w.Length && After.Contains(f[i + n])))) continue;
                return s;
            }
            return null;
        }

        /// <summary>"用 Chrome 打开": where the speech model put a space between Chinese and Latin letters, it stays.</summary>
        static bool Mixed(char a, char b) { return Han.Is(a) && b < 0x250 && char.IsLetterOrDigit(b) || Han.Is(b) && a < 0x250 && char.IsLetterOrDigit(a); }
        static bool NeedsSpace(string before, string word, string closers)
        {
            if (before.Length == 0 || word.Length == 0) return false; char a = before[before.Length - 1], c = word[0]; if (Han.Is(a) || Han.Is(c) || Han.Sign(a) || Han.Sign(c) || closers.IndexOf(c) >= 0) return false; if (closers.IndexOf(a) >= 0) return Marks.IndexOf(c) < 0;
            if (char.IsWhiteSpace(a) || a == '„' || a == '(' || a == '[' || a == '{' || a == '“' || a == '/' || a == '@') return false;
            return Marks.IndexOf(c) < 0 && c != ')' && c != '”' && c != '%';
        }

        /// <summary>The first word after what stands there already: a capital at the start of a sentence, a small letter in the middle of one.</summary>
        static string First(string word, string tail, CultureInfo culture, Foreign.Speech own, string closers)
        {
            string t = tail.TrimEnd((" \t\"”’)" + closers).ToCharArray()); bool start = t.Length == 0 || t[t.Length - 1] == '\n' || Terminal.IndexOf(t[t.Length - 1]) >= 0;
            if (start) return Upper(word, culture);
            // A name keeps its capital when that can be seen: "Ahmet'e", "NASA", the English "I".
            string bare = word.Trim(Marks.ToCharArray()); if (bare.Length == 0 || bare.IndexOfAny(new[] { '\'', '’' }) >= 0 || (bare == "I" && culture.Name == "en-US") || bare.Skip(1).Any(char.IsUpper)) return word;
            if (own != null && (Han.Is(t[t.Length - 1]) || Han.Sign(t[t.Length - 1]) || own.List("small").Count > 0 && !own.Is("small", bare))) return word;      // German nouns begin big wherever they stand
            return char.ToLower(word[0], culture) + word.Substring(1);
        }
        static string Upper(string word, CultureInfo culture)
        {
            for (int i = 0; i < word.Length; i++) { if (char.IsLetter(word[i])) return word.Substring(0, i) + char.ToUpper(word[i], culture) + word.Substring(i + 1); if (char.IsDigit(word[i])) break; }
            return word;
        }

        /// <summary>The end of the text that goes when the last sentence or word is taken back.</summary>
        public static int LastPart(string text, bool sentence)
        {
            string t = text.TrimEnd(); int i = t.Length;
            if (sentence) { while (i > 0 && Terminal.IndexOf(t[i - 1]) >= 0) i--; while (i > 0 && t[i - 1] != '\n' && !(Terminal.IndexOf(t[i - 1]) >= 0 && i < t.Length && (char.IsWhiteSpace(t[i]) || Han.Sign(t[i - 1])))) i--; }
            else if (i > 0 && (Han.Is(t[i - 1]) || Han.Sign(t[i - 1]))) { while (i > 1 && Han.Sign(t[i - 1])) i--; i -= LastWord(t.Substring(0, i)); }
            else while (i > 0 && !char.IsWhiteSpace(t[i - 1]) && !Han.Is(t[i - 1]) && !Han.Sign(t[i - 1])) i--;
            if (!(i > 0 && t[i - 1] == '\n')) while (i > 0 && t[i - 1] == ' ') i--;
            return text.Length - i;
        }
        /// <summary>How long the last Chinese word is. Windows knows that when it has Chinese; otherwise one letter goes, which is never too much.</summary>
#if MAC
        static int LastWord(string t) { return Math.Max(1, Mac.LastWord(t)); }
#else
        static int LastWord(string t)
        {
            try { var s = new Windows.Data.Text.WordsSegmenter("zh-CN"); if (s.ResolvedLanguage.StartsWith("zh", StringComparison.OrdinalIgnoreCase)) { var all = s.GetTokens(t); string last = all.Count == 0 ? "" : all[all.Count - 1].Text; if (last.Length > 0 && t.EndsWith(last, StringComparison.Ordinal)) return last.Length; } }
            catch (System.Runtime.InteropServices.COMException e) { ErrorLog.Write("words", e); }
            return 1;
        }
#endif
    }

    /// <summary>Types into the one window where dictation began. All answers are sentences for the user; null: it went well.</summary>
    public sealed class DictationPen
    {
        readonly Desk desk; readonly Func<bool> stopped; IntPtr window; string process = ""; bool sends;
        sealed class Written { public string Text; public bool SoftDot, Open; }      // the two as they were before it
        readonly List<Written> done = new List<Written>(); bool softDot, open; int typedAt; string memory = "";

        public DictationPen(Desk desk, Func<bool> stopped) { this.desk = desk; this.stopped = stopped; }

        static string NoBox { get { return Settings.L("İmleç bir yazı alanında değil. Yazılacak yere tıkla, sonra dikteyi başlat", "The cursor is not in a text box. Click where to write, then start dictation"); } }
        static string Changed { get { return Settings.L("Pencere değişti, dikteyi bitirdim", "The window changed, so I ended dictation"); } }

        /// <summary>wanted: where the user was before the bar took the keyboard; zero: the window in front.</summary>
        public string Begin(IntPtr wanted)
        {
            window = desk.Foreground();
            if (wanted != IntPtr.Zero && wanted != window && desk.Exists(wanted))
            {
                if (desk.Blocked(wanted)) return Private; desk.Activate(wanted);
                for (int i = 0; i < 60 && !desk.IsInFront(wanted); i++) Thread.Sleep(10); window = desk.Foreground(); if (!desk.IsInFront(wanted)) return NoBox;
            }
            if (window == IntPtr.Zero) return NoBox; if (desk.Blocked(window)) return Private;
            if (desk.RunsAbove(window)) return Settings.L("Bu pencere yönetici olarak çalışıyor, Windows oraya yazmama izin vermiyor", "This window runs as administrator, Windows does not let me type there");
            process = desk.Process(window); sends = Safety.EnterCanSend(process, desk.IsWeb(window)); FocusInfo f; return Place(out f);
        }
        static string Private { get { return Settings.L("Bu pencere özel, buraya yazmam", "This window is private, I do not type here"); } }

        /// <summary>In a browser everything one can write in says so. Anything else that has the keyboard there, such as a player or a list, takes letters as shortcuts.</summary>
        bool NoText(FocusInfo f) { return f.Kind.Length == 0 && (Safety.IsBrowser(process) || desk.IsWeb(window)); }

        /// <summary>Another window is in front. Asked twice a second.</summary>
        public bool Moved { get { return desk.Foreground() != window; } }

        string Place(out FocusInfo f)
        {
            f = desk.Focus(stopped); FocusInfo classic = desk.ClassicFocus(window); if (f == null) f = classic; else if (classic != null) { f.IsPassword |= classic.IsPassword; f.OneLine = classic.OneLine; }
            if (f == null) return NoBox;
            if (f.IsPassword) return Settings.L("Burası şifre alanı, buraya yazmam", "This is a password box, I do not type here");
            if (Safety.IsTerminalFocus(f.ClassName, f.Name)) return Settings.L("Burası bir terminal, buraya yazmam", "This is a terminal, I do not type here");
            if (NoText(f) || f.Kind == "button" || f.Kind == "menu" || (f.Kind == "item" && process != "excel" && process != "soffice.bin") || desk.IsLocked(f, stopped) || desk.IsCommandBox(window, f.Name, f.Source, stopped)) return NoBox;
            return null;
        }

        /// <summary>Types what was heard. wrote: what now stands there, null when nothing was typed.</summary>
        public string Write(string raw, string language)
        {
            if (Moved) return Changed; if (desk.Blocked(window)) return Private; FocusInfo f; string no = Place(out f); if (no != null) return no;
            string caret = desk.BeforeCursor(f.Source, 40, stopped); string tail = caret == null ? memory : Selection.Plain(caret); bool same = memory.Length > 0 && Same(tail, memory);
            // Where the cursor went somewhere else, what Whisper put at the old place says nothing.
            DictationPiece p = DictationText.Shape(raw, tail, softDot && same, open, language); if (p.Text.Length == 0) { if (same) softDot = false; return null; }
            if (p.Erase > 0 && !(caret != null || Untouched)) p.Erase = 0;
            string text = f.OneLine || (sends && p.Text.IndexOf('\n') >= 0 && desk.IsFormField(f, stopped)) ? p.Text.Replace("\n\n", " ").Replace('\n', ' ') : p.Text; if (!Modifiers()) return Settings.L("Bir tuş basılı kalmış, yazamadım", "A key is held down, I could not type");
            var w = new Written { Text = text, SoftDot = softDot, Open = open };
            if (p.Erase > 0 && !Back(p.Erase)) return Changed;
            if (!Put(text, f)) return stopped() ? null : Changed;
            typedAt = Environment.TickCount; softDot = p.SoftDot; open = p.Open; done.Add(w); if (done.Count > 50) done.RemoveAt(0);
            memory = End((caret == null && !Untouched ? "" : tail.Substring(0, Math.Max(0, tail.Length - p.Erase))) + text); return null;
        }

        static string End(string s) { return s.Length <= 80 ? s : s.Substring(s.Length - 80); }
        static bool Same(string a, string b) { a = TextTools.Compact(a); b = TextTools.Compact(b); int n = Math.Min(a.Length, b.Length); return n > 0 ? a.Substring(a.Length - n) == b.Substring(b.Length - n) : a == b; }
        bool Untouched { get { return done.Count == 0 || !desk.UserActive(Math.Max(1, unchecked(Environment.TickCount - typedAt) - 40)); } }

        bool Modifiers() { for (int i = 0; i < 250; i++) { if (!desk.ModifierHeld()) return true; if (stopped()) return false; Thread.Sleep(10); } return false; }
        bool Go() { return !stopped() && desk.Foreground() == window; }

        bool Put(string text, FocusInfo f)
        {
            if (!Go()) return false; if (!sends && desk.Insert(window, text)) return true;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (i > 0) { if (!Go()) return false; desk.Keys(sends || (f.Kind != "edit" && f.Kind != "item") ? new ushort[] { 0x10, 0x0D } : new ushort[] { 0x0D }); }      // Shift+Enter never sends
                if (lines[i].Length > 0 && !desk.Text(lines[i], Go)) return false;
            }
            return true;
        }
        bool Back(int n) { for (int i = 0; i < n; i++) { if (!Go()) return false; desk.Keys(new ushort[] { 8 }); if (i % 4 == 3) Thread.Sleep(1); } return true; }

        /// <summary>Takes back the last piece, its last sentence or its last word. Only when it still stands right before the cursor.</summary>
        public string Drop(DictationOrder what)
        {
            if (Moved) return Changed; FocusInfo f; string no = Place(out f); if (no != null) return no;
            if (done.Count == 0) return Settings.L("Silecek bir şey yok", "There is nothing to take back");
            Written w = done[done.Count - 1]; string caret = desk.BeforeCursor(f.Source, w.Text.Length, stopped);
            if (caret == null ? !Untouched : !EndsLike(caret, w.Text)) return Settings.L("İmleç yazdığımın sonunda değil, bir şey silmedim", "The cursor is not right after what I typed, so I deleted nothing");
            int cut = what == DictationOrder.DropPiece ? w.Text.Length : DictationText.LastPart(w.Text, what == DictationOrder.DropSentence); if (cut <= 0) cut = w.Text.Length;
            if (!Modifiers() || !Back(new StringInfo(w.Text.Substring(w.Text.Length - cut)).LengthInTextElements)) return Changed;
            typedAt = Environment.TickCount; memory = memory.Length >= cut ? memory.Substring(0, memory.Length - cut) : "";
            if (cut == w.Text.Length) { done.RemoveAt(done.Count - 1); softDot = w.SoftDot; open = w.Open; } else { w.Text = w.Text.Substring(0, w.Text.Length - cut); softDot = false; }
            return null;
        }
        // Programs change quotes and capitals while typing, so signs do not count.
        static bool EndsLike(string caret, string text) { string a = TextTools.Compact(Selection.Plain(caret)), b = TextTools.Compact(text); return b.Length == 0 ? Selection.Plain(caret).TrimEnd('\n', ' ').EndsWith(text.Trim(), StringComparison.Ordinal) : a.EndsWith(b, StringComparison.Ordinal); }
    }
}
