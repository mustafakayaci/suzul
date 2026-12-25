// "İmzamı yapıştır", "IBAN'ımı yaz", "what is my address": texts the user keeps under a name. They stand in one file on this PC. A plan only
// holds the name ("paste: saved:imzam"), so neither the brain nor a log ever gets the text. Passwords and card numbers are refused.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    public sealed class SavedText { public string Name { get; set; } public string Text { get; set; } internal string Key { get { return TextTools.Compact(Name); } } }

    /// <summary>Safe from any thread.</summary>
    public sealed class SavedTexts
    {
        public const int Most = 100, LongestName = 40, LongestText = 4000;
        readonly object gate = new object(); readonly ListFile<SavedText> file; readonly List<SavedText> items = new List<SavedText>();
        internal FollowUps Follow;
        /// <summary>The text that is selected now, and the one that was copied last; null: there is none. Asked only when the words mean it.</summary>
        internal Func<string> Selected = delegate { return null; }, Copied = delegate { return null; };

        public event Action Changed;
        public string Problem { get { return file.Problem; } }
        public SavedTexts(string path)
        {
            file = new ListFile<SavedText>(path); foreach (SavedText t in file.Load()) if (t != null && Refused(t.Name, t.Text) == null && Get(t.Name) == null && items.Count < Most) items.Add(new SavedText { Name = t.Name.Trim(), Text = Selection.Plain(t.Text) });
        }

        // ---- the list ------------------------------------------------------------------------------------------------
        static SavedText Copy(SavedText t) { return new SavedText { Name = t.Name, Text = t.Text }; }
        public List<SavedText> All() { lock (gate) { List<SavedText> l = items.ConvertAll(Copy); l.Sort(delegate(SavedText a, SavedText b) { return string.Compare(a.Name, b.Name, Settings.Culture, CompareOptions.IgnoreCase); }); return l; } }
        /// <summary>null when it was saved, else why not, for the user.</summary>
        public string Add(string name, string text) { name = Tidy(name); string why = Refused(name, text); if (why != null) return why; return Put(name, text) ? null : Settings.L("En fazla " + Most + " metin tutabilirim. Önce birkaçını sil.", "I can keep at most " + Most + " texts. Delete some first."); }
        public bool Delete(string name) { lock (gate) { SavedText t = Get(name); if (t == null) return false; items.Remove(t); file.Save(items); } Raise(); return true; }
        SavedText Get(string name) { string k = TextTools.Compact(name); return items.Find(delegate(SavedText t) { return t.Key == k; }); }
        bool Put(string name, string text)
        {
            lock (gate) { SavedText t = Get(name); if (t == null) { if (items.Count >= Most) return false; items.Add(t = new SavedText()); } t.Name = name; t.Text = Selection.Plain(text); file.Save(items); } Raise(); return true;
        }
        void Raise() { Action c = Changed; if (c != null) c(); }
        static string Tidy(string s) { return Regex.Replace(s ?? "", @"\s+", " ").Trim(' ', '"', '“', '”', '„', '\'', '’', ':', '.', ','); }

        // ---- what may be kept ----------------------------------------------------------------------------------------
        static readonly Regex secret = new Regex(@"(?<![\p{L}])(sifre\w*|parola\w*|password\w*|passcode|passwort\w*|kennwort\w*|pin|pin kod\w*|cvv|cvc|(kredi |banka )?kart(i|im|imin)? (numara\w*|no)|(credit |debit )?card number|kartennummer|密码|卡号)(?![\p{L}])", RegexOptions.CultureInvariant);
        static readonly Regex longNumber = new Regex(@"(?<![\w])\d(?:[ \-]?\d){12,18}(?![\w])", RegexOptions.CultureInvariant);
        /// <summary>A number that passes the check of payment cards and has their length.</summary>
        internal static bool HasCard(string text)
        {
            foreach (Match m in longNumber.Matches(text ?? "")) { string d = new string(m.Value.Where(char.IsDigit).ToArray()); if (d.Length < 13 || d[0] < '3' || d[0] > '6') continue; int sum = 0; for (int i = 0; i < d.Length; i++) { int n = d[d.Length - 1 - i] - '0'; if (i % 2 == 1) { n *= 2; if (n > 9) n -= 9; } sum += n; } if (sum % 10 == 0) return true; } return false;
        }
        /// <summary>Why this cannot be kept, for the user; null when it can.</summary>
        internal static string Refused(string name, string text)
        {
            name = Tidy(name); if (TextTools.Compact(name).Length < 2 || !name.Any(char.IsLetter)) return Settings.L("Bu ad çok kısa.", "This name is too short."); if (name.Length > LongestName || name.Split(' ').Length > 5) return Settings.L("Bu ad çok uzun, en fazla beş sözcük olsun.", "This name is too long, five words at most.");
            if (secret.IsMatch(TextTools.Norm(name)) || HasCard(text)) return Settings.L("Şifre ve kart numarası saklamam. Onlar için bir şifre yöneticisi daha güvenli.", "I do not keep passwords or card numbers. A password manager is safer for them.");
            if (string.IsNullOrWhiteSpace(text)) return Settings.L("Saklanacak bir yazı yok.", "There is no text to keep."); return text.Length > LongestText ? Settings.L("Bu yazı çok uzun, en fazla " + LongestText + " karakter olsun.", "This text is too long, " + LongestText + " characters at most.") : null;
        }

        // ---- the step "paste: saved:..." -----------------------------------------------------------------------------
        const string Mark = "saved:";
        public static bool IsTicket(string arg) { return arg != null && arg.StartsWith(Mark, StringComparison.Ordinal) && arg.Length > Mark.Length; }
        /// <summary>The text behind the step; null when it was deleted meanwhile.</summary>
        internal string Of(string ticket) { lock (gate) { SavedText t = IsTicket(ticket) ? Get(ticket.Substring(Mark.Length)) : null; return t == null ? null : t.Text; } }
        internal static string NameIn(string ticket) { return ticket.Substring(Mark.Length).Trim(); }

        // ---- finding one by what was said ----------------------------------------------------------------------------
        static readonly string[] endings = "i u yi yu ni nu si su sini sunu m im um mi mu imi umu miz imiz umuz mizi muzu imizi umuzu ini unu n in un nin nun s".Split(' ');
        /// <summary>"imzamı", "imzam" and "imza" have one form in common, so have "kitabım" and "kitap".</summary>
        static HashSet<string> Stems(string words)
        {
            string s = TextTools.Compact(words); var r = new HashSet<string> { s }; foreach (string e in endings) if (s.Length - e.Length >= 2 && s.EndsWith(e, StringComparison.Ordinal)) { string t = s.Substring(0, s.Length - e.Length); r.Add(t); char l = t[t.Length - 1]; if (l == 'b' || l == 'd' || l == 'g') r.Add(t.Substring(0, t.Length - 1) + (l == 'b' ? 'p' : l == 'd' ? 't' : 'k')); } return r;
        }
        SavedText Said(string words)
        {
            if (words.Length == 0) return null; lock (gate) { SavedText t = Get(words); if (t != null) return Copy(t); HashSet<string> s = Stems(words); t = items.Find(delegate(SavedText x) { return s.Overlaps(Stems(x.Name)); }); return t == null ? null : Copy(t); }
        }
        /// <summary>Do these words name the text themselves? Else somebody other than the user wants it.</summary>
        internal bool IsNamed(string ticket, string words) { string all = TextTools.Compact(words); return Stems(NameIn(ticket)).Any(delegate(string s) { return s.Length > 2 && all.IndexOf(s, StringComparison.Ordinal) >= 0; }); }

        // ---- sentences -----------------------------------------------------------------------------------------------
        static readonly Sentences lists = new Sentences().Add("list", "(hazır/kayıtlı/sakladığın/sakladığım) (metinlerim/metinler/metinleri/metinlerimi/yazılarım/yazılar/yazıları/yazılarımı) (/neler/ne/hangileri/göster/listele/söyle/say); (hangi/ne) metinleri sakladın; (hangi/kaç) hazır (metin/metnim) var; (show/show me/list/what are) (my/the) (saved/ready/stored) (texts/snippets); my (saved/stored) (texts/snippets); (which/what) texts (did i save/have i saved/do you keep)");
        // The last word of what people keep: only then "adresim şu: ..." is meant for keeping, and "sorum şu: ..." is not.
        static readonly HashSet<string> things = Phrases.Set("imza adres iban telefon numara mail e-posta eposta email e-mail hesap link baglanti site sayfa sablon metin yazi unvan slogan kunye imzalar signature address phone number website url link template text title slogan bio");
        static readonly HashSet<string> pointed = Phrases.Set("bunu|sunu|bu metni|su metni|bu yaziyi|su yaziyi|secili metni|secili yaziyi|secileni|sectigimi|sectigim metni|sectigim yaziyi".Replace(' ', '_').Replace('|', ' ')), copied = Phrases.Set("kopyaladigimi|kopyaladigim metni|kopyaladigim yaziyi|kopyaladigim seyi|panodakini|panodaki metni|panodaki yaziyi".Replace(' ', '_').Replace('|', ' '));
        static readonly HashSet<string> keep = Phrases.Set("kaydet sakla ekle hatirla tut"), typing = Phrases.Set("yaz ekle koy"), itself = Phrases.Set("metnini metnimi metni yazisini yazimi sablonunu sablonumu"), mine = Phrases.Set("mi mu");

        static string At(List<Word> l, int i) { if (i < 0) i += l.Count; return i >= 0 && i < l.Count && !l[i].Quoted ? l[i].Plain : ""; }
        static bool IsThing(string word) { return Stems(word).Overlaps(things); }
        static bool Owned(string word) { return word.Length > 3 && (word.EndsWith("m", StringComparison.Ordinal) || word.EndsWith("miz", StringComparison.Ordinal) || word.EndsWith("muz", StringComparison.Ordinal)); }
        static bool OwnedIt(string word) { return word.Length > 4 && (word.EndsWith("mi", StringComparison.Ordinal) || word.EndsWith("mu", StringComparison.Ordinal) || word.EndsWith("mizi", StringComparison.Ordinal) || word.EndsWith("muzu", StringComparison.Ordinal)); }
        static string Raw(List<Word> l, int from, int to, string source) { return from >= to ? "" : Tidy(source.Substring(l[from].Start, l[to - 1].TextEnd - l[from].Start)); }

        /// <summary>The verb at the end in its plain form, and how many words it takes; 0: none.</summary>
        static int Verb(List<Word> l, out string verb)
        {
            int n = Verbs.End(l, out verb); if (n > 0) return n; verb = null; int c = l.Count; if (c == 0 || l[c - 1].Quoted) return 0; string w = l[c - 1].Plain;
            if (c > 1 && !l[c - 2].Quoted && (Phrases.QuestionTail.Contains(w) && Phrases.Asked.TryGetValue(l[c - 2].Plain, out verb) || w == "istiyorum" && Phrases.Wished.TryGetValue(l[c - 2].Plain, out verb))) return 2; return Phrases.Imperative.TryGetValue(w, out verb) ? 1 : 0;
        }

        /// <summary>What shall be kept: Name may be empty. From: "given" (the words themselves), "selected" or "copied". null: no such sentence.</summary>
        sealed class Wish { public string Name = "", Text, From; }
        static Wish Keeping(List<Word> l, string source)
        {
            int n = l.Count; if (n < 2) return null; int colon = -1; for (int i = 0; i < n - 1 && i < 9 && colon < 0; i++) if (!l[i].Quoted && l[i].Colon) colon = i;
            if (colon >= 0)
            {
                string name = Given(l, colon, source); if (name == null) return null; int from = l[colon].End; string text = source.Substring(from).Trim(); if (l.Count == colon + 2 && l[colon + 1].Quoted) text = source.Substring(l[colon + 1].Start, l[colon + 1].End - l[colon + 1].Start); return text.Length == 0 ? null : new Wish { Name = name, Text = text, From = "given" };
            }
            // "Bu metni imza olarak sakla", "save this as my signature"
            string v; int k = Verb(l, out v), as_ = -1; if (k > 0 && keep.Contains(v)) for (int i = 1; i < n - k; i++) if (At(l, i) == "olarak" || At(l, i) == "diye" || At(l, i) == "adiyla") as_ = i;
            if (as_ == n - k - 1 && as_ > 0)
            {
                int start = 0; string what = null; foreach (int two in new[] { 2, 1 }) { if (as_ < two || what != null) continue; string head = two == 2 ? At(l, 0) + "_" + At(l, 1) : At(l, 0); what = pointed.Contains(head) ? "selected" : copied.Contains(head) ? "copied" : null; if (what != null) start = two; } if (what == null) return null;
                bool ready = At(l, as_ - 1) == "metin" && At(l, as_ - 2) == "hazir"; string name = ready ? "" : Raw(l, start, as_, source), last = At(l, as_ - 1);
                // "Bunu rapor olarak kaydet" is about a file. "Sakla" is not, and neither is "imzam".
                return start == 1 && what == "selected" && (v == "kaydet" || v == "ekle") && !ready && !(Owned(last) || IsThing(last)) || start == as_ ? null : new Wish { Name = name, From = what };
            }
            if (At(l, 0) == "save" || At(l, 0) == "keep" || At(l, 0) == "remember" || At(l, 0) == "store")
            {
                int as2 = -1; for (int i = 1; i < n - 1 && i < 6 && as2 < 0; i++) if (At(l, i) == "as") as2 = i; if (as2 < 0) return null; string what = Polite.Join(l, 1, as2), from = what == "this" || what == "this text" || what == "that text" || what == "the selection" || what == "the selected text" || what == "what i selected" ? "selected" : what == "what i copied" || what == "the copied text" ? "copied" : null; if (from == null) return null;
                int a = as2 + 1; bool sure = At(l, a) == "my"; if (sure) a++; if (At(l, a) == "text" && a < n - 1) { a++; sure = true; } else if (At(l, a) == "a" && At(l, a + 1) == "saved" && At(l, a + 2) == "text") return new Wish { From = from }; return sure && a < n ? new Wish { Name = Raw(l, a, n, source), From = from } : null;
            }
            return null;
        }
        /// <summary>The name in front of a colon; null when the words before it do not say that something shall be kept.</summary>
        static string Given(List<Word> l, int colon, string source)
        {
            string last = At(l, colon), first = At(l, 0); int to = colon + 1; bool english = first == "my" || first == "save" || first == "remember" || first == "keep";
            if (english)
            {
                int a = 1; if (first != "my") { if (At(l, a) == "my") a++; else if (At(l, a) == "text" || At(l, a) == "this" && At(l, a + 1) == "text") { a += At(l, a) == "text" ? 1 : 2; if (At(l, a) == "as") a++; } else return null; } if (last == "is") to--; if (a >= to) return null; return first == "my" && !IsThing(At(l, to - 1)) ? null : Raw(l, a, to, source);
            }
            if (first == "hazir" && At(l, 1) == "metin") { int a = At(l, 2) == "ekle" || At(l, 2) == "kaydet" ? 3 : 2; return a < to ? Raw(l, a, to, source) : null; }
            if (keep.Contains(last)) { int e = to - 1; if (At(l, e - 1) == "sunu" || At(l, e - 1) == "bunu") e--; if (At(l, e - 1) != "olarak" && At(l, e - 1) != "diye" && At(l, e - 1) != "adiyla") return null; e--; int a = At(l, 0) == "sunu" || At(l, 0) == "bunu" ? 1 : At(l, 1) == "metni" || At(l, 1) == "yaziyi" ? 2 : 0; return a < e ? Raw(l, a, e, source) : null; }       // "şunu imza olarak kaydet: ...", "imza olarak şunu sakla: ..."
            bool said = false; if (last == "olsun") { to--; said = true; } if (At(l, to - 1) == "su" || At(l, to - 1) == "bu") { to--; said = true; } if (to < 1) return null; string name = At(l, to - 1); if (name == "metni" && to > 1) return Raw(l, 0, to - 1, source);
            return IsThing(name) && (said || Owned(name)) ? Raw(l, 0, to, source) : null;
        }

        /// <summary>A name and nothing else: no second command in front of it.</summary>
        static bool Alone(List<Word> l, int from, int to) { if (to - from > 3) return false; for (int i = from; i < to; i++) if (Phrases.Joiners.Contains(l[i].Plain) || i < to - 1 && l[i].Break) return false; return true; }
        /// <summary>Which text shall be written at the cursor. name: as it was said, for the answer when there is none; sure: the words can mean nothing else.</summary>
        SavedText Writing(List<Word> l, out string name, out bool sure)
        {
            name = null; sure = false; int n = l.Count; if (n < 2 || n > 9 || Polite.Quotes(l)) return null; string first = At(l, 0);
            if (first == "paste" || first == "type" || first == "insert" || first == "write" || first == "put" || first == "add" || first == "enter")
            {
                int a = 1, to = n; while (to > 2 && (At(l, to - 1) == "here" || At(l, to - 1) == "in" || At(l, to - 1) == "text" && At(l, 1) != "saved")) to--; bool my = At(l, a) == "my"; if (my) a++; else { if (At(l, a) == "the") a++; if (At(l, a) == "saved") a++; if (At(l, a) == "text" && a > 1) { a++; my = true; } else if (first != "paste" && first != "insert" && At(l, a - 1) != "saved") return null; }
                if (a >= to) return null; name = Polite.Join(l, a, to); sure = my && IsThing(At(l, to - 1)) && (first == "paste" || first == "insert") && Alone(l, a, to); return Said(name);
            }
            string v; int k = Verb(l, out v); if (k == 0 || v != "yapistir" && !typing.Contains(v)) return null; int from = first == "buraya" || first == "suraya" ? 1 : 0, end = n - k; if (At(l, from) == "hazir" && At(l, from + 1) == "metinlerimden") from += 2; if (from >= end) return null;
            bool whole = end - from > 1 && itself.Contains(At(l, end - 1)); string last = At(l, end - 1); if (whole) { end--; if (At(l, end - 1) == "hazir" && end - from > 1) end--; } name = Polite.Join(l, from, end);
            if (v != "yapistir" && !whole && !OwnedIt(last)) return null;            // "imza yaz" types the word
            sure = !whole && OwnedIt(last) && IsThing(last) && Alone(l, from, end); return Said(name);
        }
        /// <summary>The step for these words; null: they are about something else.</summary>
        internal string Step(List<Word> l) { string name; bool sure; SavedText t = Writing(l, out name, out sure); return t == null ? null : "paste: " + Mark + t.Key; }

        /// <summary>"IBAN'ım ne?", "adresimi göster", "what is my address": only when there is such a text.</summary>
        SavedText Asking(List<Word> l)
        {
            int n = l.Count; if (n < 2 || n > 8 || Polite.Quotes(l)) return null; string last = At(l, -1), v;
            if (At(l, 0) == "whats" && At(l, 1) == "my" && n > 2) return Said(Polite.Join(l, 2, n)); if (At(l, 0) == "what" && At(l, 1) == "is" && At(l, 2) == "my" && n > 3) return Said(Polite.Join(l, 3, n)); if (At(l, 0) == "show" || At(l, 0) == "tell") { int a = At(l, 1) == "me" ? 2 : 1; return At(l, a) == "my" && a + 1 < n ? Said(Polite.Join(l, a + 1, n)) : null; }
            if ((last == "ne" || last == "neydi" || last == "nedir" || last == "kac" || last == "kacti" || last == "neresi") && Owned(At(l, -2))) return Said(Polite.Join(l, 0, n - 1)); int k = Verb(l, out v); return k > 0 && n > k && (v == "goster" || v == "soyle") && (OwnedIt(At(l, n - k - 1)) || itself.Contains(At(l, n - k - 1)) && n - k > 1) ? Said(Polite.Join(l, 0, itself.Contains(At(l, n - k - 1)) ? n - k - 1 : n - k)) : null;
        }
        SavedText Forgetting(List<Word> l)
        {
            int n = l.Count; if (n < 2 || n > 8) return null; string v; if (At(l, 0) == "delete" || At(l, 0) == "forget" || At(l, 0) == "remove") { int a = 1; if (At(l, a) == "the") a++; bool saved = At(l, a) == "saved"; if (saved) a++; if (At(l, a) == "text" && a + 1 < n) { a++; saved = true; } if (At(l, a) == "my") { a++; saved = At(l, 0) == "forget" || saved; } return saved && a < n ? Said(Polite.Join(l, a, n)) : null; }
            int k = Verb(l, out v), from = At(l, 0) == "hazir" && At(l, 1) == "metin" ? 2 : 0; if (k == 0 || v != "sil" && v != "unut" && v != "kaldir" || n - k <= from) return null; bool whole = itself.Contains(At(l, n - k - 1)) && n - k - from > 1; int to = whole ? n - k - 1 : n - k; return whole || from > 0 || v == "unut" && OwnedIt(At(l, to - 1)) ? Said(Polite.Join(l, from, to)) : null;
        }

        /// <summary>null: these words are about something else.</summary>
        internal IntentResult Resolve(List<Word> l, string source)
        {
            if (lists.Find(l) != null) return Helpers.Do(delegate { return List(); }, true);
            Wish w = Keeping(l, source); if (w != null) return new IntentResult { Complete = w.From != "given", Act = delegate(ActContext c) { return Helpers.Say(Keep(w, c), true); } };
            string name; bool sure; SavedText t = Writing(l, out name, out sure); if (t != null) return new IntentResult { Plan = "paste: " + Mark + t.Key, Complete = true };
            if (sure) return Helpers.Say(Settings.L("Bu yazı bende yok. Şöyle öğretebilirsin: “imzam şu: Saygılarımla, …”. Ya da yazıyı seçip “bunu imzam olarak sakla” de.", "I don't have that text yet. Teach me like this: “my signature is: Best regards, …”. Or select the text and say “save this as my signature”."), true);
            t = Asking(l); if (t != null) { SavedText shown = t; return Helpers.Do(delegate { return "**" + shown.Name + "**\n" + shown.Text; }, true); }
            t = Forgetting(l); if (t == null) return null; string gone = t.Name; return Helpers.Do(delegate { return Forget(gone); }, true);
        }

        string Keep(Wish w, ActContext c)
        {
            string text = w.From == "given" ? w.Text : w.From == "copied" ? Copied() : Selected(); if (string.IsNullOrWhiteSpace(text)) return w.From == "copied" ? Settings.L("Kopyaladığın bir yazı göremedim.", "I see no copied text.") : Settings.L("Seçili bir yazı göremedim. Yazıyı seçip tekrar söyle.", "I see no selected text. Select the text and say it again.");
            if (w.Name.Length == 0) return Settings.L("Adı ne olsun? Yazı seçiliyken şöyle söyle: “bunu imzam olarak sakla”.", "What shall I call it? With the text selected, say: “save this as my signature”."); string why = Refused(w.Name, text); if (why != null) return why;
            SavedText old; lock (gate) { old = Get(w.Name); if (old != null) old = Copy(old); } string shown = text.Length > 400 ? text.Substring(0, char.IsHighSurrogate(text[398]) ? 398 : 399) + "…" : text;
            if (!c.Ask((old == null ? Settings.L("Bunu “" + w.Name + "” adıyla saklayayım mı?", "Keep this as “" + w.Name + "”?") : Settings.L("“" + w.Name + "” zaten var. Yerine bunu koyayım mı?", "“" + w.Name + "” already exists. Replace it with this?")) + "\n" + shown)) return Settings.L("Tamam, saklamadım.", "All right, I did not keep it.");
            why = Add(w.Name, text); if (why != null) return why; string name = w.Name;
            if (Follow != null) Follow.CanUndo(delegate { if (old == null) { Delete(name); return Settings.L("“" + name + "” metnini unuttum.", "I forgot the text “" + name + "”."); } Put(old.Name, old.Text); return Settings.L("“" + old.Name + "” eskisi gibi.", "“" + old.Name + "” is as it was."); });
            return Settings.L("Sakladım. “" + name + "” metnini istediğin yere yapıştırabilirim, bu bilgisayardan çıkmaz.", "Saved. I can paste “" + name + "” wherever you like. It stays on this PC.") + (Problem == null ? "" : Settings.L("\nDosyaya yazılamadı, Süzül kapanırsa unutulur.", "\nIt could not be saved, so it is lost when Süzül closes."));
        }
        string Forget(string name)
        {
            SavedText old; lock (gate) { old = Get(name); if (old != null) old = Copy(old); } if (old == null || !Delete(name)) return Settings.L("O metin zaten yok.", "That text is already gone.");
            if (Follow != null) Follow.CanUndo(delegate { Put(old.Name, old.Text); return Settings.L("“" + old.Name + "” geri geldi.", "“" + old.Name + "” is back."); }); return Settings.L("“" + old.Name + "” metnini sildim. Geri istersen “geri al” de.", "I deleted the text “" + old.Name + "”. Say “undo” to get it back.");
        }
        internal static string Line(string s) { s = Regex.Replace(s, @"\s+", " ").Trim(); return s.Length <= 60 ? s : s.Substring(0, char.IsHighSurrogate(s[58]) ? 58 : 59).TrimEnd() + "…"; }
        string List()
        {
            List<SavedText> l = All(); if (l.Count == 0) return Settings.L("Henüz hazır metnin yok. Şöyle ekleyebilirsin: “imzam şu: Saygılarımla, …”.", "You have no saved texts yet. Add one like this: “my signature is: Best regards, …”.");
            var b = new StringBuilder(Settings.L("Hazır metinlerin:", "Your saved texts:")); for (int i = 0; i < l.Count && i < 12; i++) b.Append("\n• ").Append(l[i].Name).Append(" → ").Append(Line(l[i].Text)); if (l.Count > 12) b.Append(Settings.L("\nve " + (l.Count - 12) + " tane daha", "\nand " + (l.Count - 12) + " more")); return b.ToString();
        }
    }
}
