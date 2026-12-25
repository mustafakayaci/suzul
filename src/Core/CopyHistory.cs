// The last texts the user copied: "ondan önceki kopyaladığımı yapıştır", "kopyaladığım linki yapıştır", "3'ü yapıştır".
// Windows tells when something was copied, nobody asks for it again and again. The texts live in memory only: never on the disk, never in what
// Claude gets, and gone when Süzül closes. Passwords, private windows and terminals are left out.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace Suzul
{
    /// <summary>What kind of thing a text is, or has in it.</summary>
    static class TextKinds
    {
        const string Tops = "com|net|org|edu|gov|io|dev|ai|app|co|tr|me|tv|info|de|uk|fr|nl|it|es|eu|us|biz|xyz|shop|store|online|site|gg|ly|be|gl";
        static readonly Regex link = new Regex(@"(?<![\w@./])(?:https?://[^\s<>""“”]+|www\.[^\s<>""“”]+|(?:[a-z0-9\-]+\.)+(?:" + Tops + @")(?![\w@.\-]*@)(?:/[^\s<>""“”]*)?)(?![\w@])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex mail = new Regex(@"(?<![\w.+\-])[\w.+\-]+@[\w\-]+(?:\.[\w\-]+)+", RegexOptions.CultureInvariant);
        static readonly Regex phone = new Regex(@"(?<![\w.,/:\-])\+?\(?\d[\d \t\u00A0().\-/]{5,}\d(?!\w)", RegexOptions.CultureInvariant), date = new Regex(@"^\(?\d{1,4}[./\-]\d{1,2}[./\-]\d{1,4}\b", RegexOptions.CultureInvariant);
        static readonly Regex number = new Regex(@"(?<!\w)[+\-]?\d(?:[\d., \t\u00A0()/\-]*\d)?(?!\w)", RegexOptions.CultureInvariant);
        static readonly Regex street = new Regex(@"(?<![\p{L}\p{N}])(mah|mahalle|mahallesi|cad|cadde|caddesi|cd|sok|sokak|sokagi|sk|bulvar|bulvari|blv|apt|apartmani|sitesi|street|avenue|road|lane|drive|boulevard|st|ave|rd|blvd)(?![\p{L}\p{N}])", RegexOptions.CultureInvariant);

        static bool IsPhone(string s) { int n = s.Count(char.IsDigit); string d = new string(s.Where(char.IsDigit).ToArray()); return !date.IsMatch(s) && (n >= 10 && n <= 14 || n == 7 && (d.StartsWith("444", StringComparison.Ordinal) || s.IndexOf(' ') > 0)); }
        static string Trimmed(string s) { s = s.TrimEnd('.', ',', ';', ':', '!', '?', '\'', '’'); while (s.EndsWith(")", StringComparison.Ordinal) && s.IndexOf('(') < 0) s = s.Substring(0, s.Length - 1); return s; }
        /// <summary>Everything of this kind in the text, each once: link, mail, phone, number.</summary>
        public static List<string> All(string text, string kind)
        {
            var r = new List<string>(); foreach (Match m in (kind == "link" ? link : kind == "mail" ? mail : kind == "phone" ? phone : number).Matches(text ?? "")) { string s = kind == "link" || kind == "mail" ? Trimmed(m.Value) : m.Value.Trim(); if (kind == "phone" && !IsPhone(s) || kind == "number" && s.Count(char.IsDigit) < 2 || s.Length == 0 || r.Contains(s)) continue; r.Add(s); } return r;
        }
        /// <summary>The first one, "" when there is none. address: a web, mail or street address, whatever comes first.</summary>
        public static string First(string text, string kind)
        {
            if (kind == "address") { string a = First(text, "link"); if (a.Length > 0) return a; a = First(text, "mail"); if (a.Length > 0) return a; return text != null && text.Length <= 400 && text.Any(char.IsDigit) && street.IsMatch(TextTools.Norm(text)) ? text.Trim() : ""; }
            if (kind == "number") { string p = First(text, "phone"); if (p.Length > 0) return p; }
            List<string> l = All(text, kind); return l.Count == 0 ? "" : l[0];
        }
    }

    /// <summary>Private browsing says so in its title.</summary>
    static class PrivateWindow
    {
        static readonly Regex title = new Regex(@"\[inprivate\]|(?:firefox|browser|opera|vivaldi|brave|chrome|edge) ?[\-(—]? ?\(?(?:private browsing|gizli gezinti|gizli pencere|gizli mod|inprivate|incognito|gizli|private)\)?$", RegexOptions.CultureInvariant);
        public static bool IsTitle(string process, string text) { return Safety.IsBrowser(process) && (title.IsMatch(TextTools.Norm(text)) || Labels.Ends("private-window", text)); }
        public static bool Is(IntPtr h) { return IsTitle(Native.ProcessName(h), Native.Title(h)); }
        /// <summary>Chrome says it only to screen readers. Asked before a picture of the window is read, not for every copy.</summary>
        public static bool IsAnnounced(IntPtr h) { return Announced(h) == true; }
        /// <summary>null: the browser did not answer in time.</summary>
        public static bool? Announced(IntPtr h)
        {
            string p = Native.ProcessName(h); if (!Safety.IsBrowser(p)) return false; if (Is(h)) return true; string name = null;
            try { Patient.Run(delegate { name = AutomationElement.FromHandle(h).Current.Name ?? ""; }, 500, null); } catch (InvalidOperationException) { return null; } catch (TimeoutException) { return null; } return name == null ? (bool?)null : IsTitle(p, name);
        }
    }

    public sealed class CopyHistory : IDisposable
    {
        public const int Longest = 20000, Most = 50, Listed = 12;
        const int ShownMs = 600000;              // "3'ü yapıştır" means the list that was on the screen this short ago
        readonly object gate = new object(); readonly List<string> items = new List<string>(); List<string> shown; long shownAt; Thread thread; Listener listener; bool closed;
        internal Func<long> Clock = delegate { return System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency; };
        /// <summary>Nothing that is copied from this window is kept.</summary>
        internal Func<IntPtr, bool> Private = delegate(IntPtr h) { return Safety.IsBlockedWindow(h) || PrivateWindow.Is(h); }; internal Func<IntPtr, string> Program = Native.ProcessName; internal Func<IntPtr> Front = Native.GetForegroundWindow;
        /// <summary>The text that Ctrl+V would paste now; null: none, or nobody may read it.</summary>
        internal Func<string> Now = delegate { string why; return ClipboardWork.Peek(out why); };
        internal int Seen; internal uint SeenNumber;      // events that were dealt with, and Windows' number of the clipboard at the last one; for the tests

        public bool On { get { lock (gate) return thread != null; } }
        public int Count { get { lock (gate) return items.Count; } }

        /// <summary>Follows the setting: when it is off, Windows is not even asked to tell.</summary>
        public void Apply() { if (Settings.Current.KeepCopies) Start(); else Stop(); }

        void Start()
        {
            var ready = new ManualResetEvent(false);
            lock (gate)
            {
                if (thread != null || closed) return; Listener l = null;
                thread = new Thread(delegate()
                {
                    try { if (ClipboardWork.BeforeWork != null) ClipboardWork.BeforeWork(); l = new Listener(this); lock (gate) listener = l; ready.Set(); System.Windows.Forms.Application.Run(); }
                    catch (Exception e) { ErrorLog.Write("copies", e); lock (gate) thread = null; }                     // the rest of Süzül works without it
                    finally { ready.Set(); if (l != null) l.Dispose(); }
                }) { IsBackground = true, Name = "Suzul copies" };
                thread.SetApartmentState(ApartmentState.STA); thread.Start();
            }
            ready.WaitOne(3000);
        }
        void Stop()
        {
            Thread t; Listener l; lock (gate) { t = thread; l = listener; thread = null; listener = null; items.Clear(); shown = null; } if (l != null) l.Quit(); if (t != null && t != Thread.CurrentThread) t.Join(2000);
        }
        public void Clear() { lock (gate) { items.Clear(); shown = null; } }
        public void Dispose() { lock (gate) closed = true; Stop(); }

        internal void Add(string text)
        {
            text = Selection.Plain(text); if (text.Trim().Length == 0 || text.Length > Longest) return;
            lock (gate) { if (thread == null && !Testing) return; items.Remove(text); items.Insert(0, text); if (items.Count > Most) items.RemoveAt(Most); }
        }
        internal bool Testing;                   // takes texts without listening

        /// <summary>An invisible window that Windows tells about every copy.</summary>
        sealed class Listener : System.Windows.Forms.NativeWindow, IDisposable
        {
            const int Update = 0x31D, Leave = 0x8001, SettleMs = 40; readonly CopyHistory owner; readonly System.Windows.Forms.Timer soon = new System.Windows.Forms.Timer { Interval = SettleMs }; bool secret; int tries; readonly IntPtr window;
            public Listener(CopyHistory owner)
            {
                this.owner = owner; CreateHandle(new System.Windows.Forms.CreateParams { Caption = "Suzul copies", Parent = new IntPtr(-3) }); window = Handle; soon.Tick += delegate { Look(); };       // HWND_MESSAGE
                if (!AddClipboardFormatListener(Handle)) throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            protected override void WndProc(ref System.Windows.Forms.Message m)
            {
                // Office fills the clipboard in several steps; the text is asked for once, when it is quiet.
                if (m.Msg == Update) { IntPtr by = ClipboardWork.OwnerNow(), front = owner.Front(); secret |= by != IntPtr.Zero && owner.Private(by) || front != IntPtr.Zero && owner.Private(front) || FromTerminalInside(front); tries = 0; soon.Stop(); soon.Interval = SettleMs; soon.Start(); return; }
                if (m.Msg == Leave) { System.Windows.Forms.Application.ExitThread(); return; } base.WndProc(ref m);
            }
            /// <summary>Editors such as VS Code have a terminal inside. What comes from their text carries a format of its own; everything else there may be a command or its output.</summary>
            bool FromTerminalInside(IntPtr front) { return front != IntPtr.Zero && codeEditors.Contains(owner.Program(front)) && !ClipboardWork.FromCodeEditor; }
            static readonly HashSet<string> codeEditors = new HashSet<string>(new[] { "code", "code - insiders", "vscodium", "codium", "cursor", "windsurf" });

            void Look()
            {
                soon.Stop(); if (ClipboardWork.Working && ++tries < 200) { soon.Interval = 60; soon.Start(); return; }         // Süzül itself uses it for a moment and puts the old content back
                bool hidden = secret; secret = false; uint number = ClipboardWork.GetClipboardSequenceNumber();
                // What carries these marks is not even opened: a password, or Süzül's own text for one paste, which counts who fetches it.
                if (!hidden && !ClipboardWork.Marked)
                {
                    string why = null, s = null; try { s = ClipboardWork.Peek(out why); } catch (InvalidOperationException e) { ErrorLog.Write("copies", e); }
                    if (s != null) owner.Add(s); else if (why == ClipboardWork.Busy && ++tries < 20) { soon.Interval = 50; soon.Start(); return; }
                }
                owner.SeenNumber = number; Interlocked.Increment(ref owner.Seen);
            }
            public void Quit() { PostMessage(window, Leave, IntPtr.Zero, IntPtr.Zero); }
            public void Dispose() { soon.Dispose(); RemoveClipboardFormatListener(window); DestroyHandle(); }
            [DllImport("user32.dll", SetLastError = true)] static extern bool AddClipboardFormatListener(IntPtr h);
            [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr h);
            [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        }

        // ---------------------------------------------------------------- finding one

        /// <summary>For the step "paste: ...": previous, previous 2, link, mail, phone, number, address, or a number of the list. null: there is none.</summary>
        internal string Find(string what)
        {
            what = TextTools.Norm(what); int n; List<string> l; string now = what.StartsWith("previous", StringComparison.Ordinal) ? Selection.Plain(Now()) : null; lock (gate) l = new List<string>(shown != null && int.TryParse(what, out n) && Clock() - shownAt <= ShownMs ? shown : items);
            if (int.TryParse(what, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return n >= 1 && n <= l.Count ? l[n - 1] : null;
            if (now != null)
            {
                // "The one before" counts from what is on the clipboard now. That may be a picture or a password, which is not in the list.
                n = 1; if (what.Length > 9 && !int.TryParse(what.Substring(9), NumberStyles.None, CultureInfo.InvariantCulture, out n)) return null; int at = now.Length > 0 && l.Count > 0 && l[0] == now ? n : n - 1; return n >= 1 && at < l.Count ? l[at] : null;
            }
            if (!IsKind(what)) return null; string part = null; foreach (string s in l) { string f = TextKinds.First(s, what); if (f.Length == 0) continue; if (f == s.Trim()) return f; if (part == null) part = f; } return part;       // a text that is nothing else was copied for this
        }
        internal static bool IsKind(string s) { return s == "link" || s == "mail" || s == "phone" || s == "number" || s == "address"; }
        internal static bool Knows(string what) { return Regex.IsMatch(TextTools.Norm(what), @"^(previous( [1-9]\d?)?|[1-9]\d?|link|mail|phone|number|address)$"); }

        static string Line(string s) { s = Regex.Replace(s, @"\s+", " ").Trim(); return s.Length <= 64 ? s : s.Substring(0, char.IsHighSurrogate(s[62]) ? 62 : 63).TrimEnd() + "…"; }
        string List()
        {
            List<string> l; lock (gate) { l = shown = new List<string>(items); shownAt = Clock(); } if (l.Count == 0) return Settings.L("Süzül açıldığından beri bir yazı kopyalamadın.", "You have not copied any text since Süzül started.");
            var b = new StringBuilder(Settings.L("Kopyaladıkların:", "What you copied:")); for (int i = 0; i < l.Count && i < Listed; i++) b.Append('\n').Append(i + 1).Append(". ").Append(Line(l[i])); if (l.Count > Listed) b.Append(Settings.L("\n\nBunlardan önce " + (l.Count - Listed) + " tane daha var.", "\n\nThere are " + (l.Count - Listed) + " more before these."));
            return b.Append(Settings.L("\n\n“2'yi yapıştır” demen yeter.", "\n\nJust say “paste number 2”.")).ToString();
        }
        static string Off { get { return Settings.L("Kopyaladıklarını hatırlamam kapalı. Ayarlar > Gizlilik ve güvenlik sayfasından açabilirsin.", "Remembering what you copy is off. You can turn it on in Settings > Privacy and safety."); } }

        // ---------------------------------------------------------------- commands

        static readonly Sentences whole = new Sentences()
            .Add("list", "(kopyaladıklarımı/son kopyaladıklarımı/en son kopyaladıklarımı/bütün kopyaladıklarımı) (göster/listele/söyle/say); (neler/ne/en son neler/son olarak neler/bugün neler) kopyaladım; kopyaladıklarım (/neler/ne/nerede); (kopyalama/kopya/pano) (geçmişini/geçmişimi) (göster/aç/listele); (kopyalama/kopya/pano) (geçmişi/geçmişim); show (/me )(what i copied/everything i copied/my copies/the copy history/my copy history/the clipboard history/clipboard history/my clipboard history); what (did i copy/have i copied) (before/earlier/today/last/recently/so far/); (show/show me/list) (what i've copied/the things i copied/the last things i copied/my copied texts/my last copies/everything i've copied); (show me/open) (my/the/) (clipboard/copy) history; (clipboard/copy) history; open (/the )clipboard history")
            .Add("clear", "(kopyalama/kopya/pano) (geçmişini/geçmişimi) (sil/temizle/unut); (/bütün /tüm )kopyaladıklarımı (sil/unut/temizle); (clear/delete/forget) (/the /my )(clipboard history/copy history); forget (what i copied/everything i copied/what i've copied/everything i've copied/my copies/all my copies); (empty/wipe) (/the /my )(clipboard history/copy history)")
            .Add("now", "(az önce/demin/biraz önce/son/en son/şimdi/az evvel/yeni) kopyaladığımı yapıştır; (az önce/demin/biraz önce/son/en son) kopyaladığım (şeyi/metni/yazıyı) yapıştır; kopyaladığım (şeyi/metni/yazıyı) yapıştır; paste what i (just/last) copied; paste what i copied; paste what i just copied; paste (the/) last copied text; paste the (text/thing/last text/last thing) i (/just )copied; paste what i copied (last/just now); paste what i've (just/) copied; paste my last copy");
        const string Lately = @"(?:(?:az once|demin|biraz once|az evvel|en son|son|bugun|onceden|daha once|buraya|suraya) )*";
        static readonly Regex before = new Regex("^" + Lately + @"(?:(?:ondan|bundan) (?:bir )?once(?:ki|kini)?|(?:bir|bi) once(?:ki|kini)|onceki|oncekini|daha once|daha onceki|(?<n>iki|uc|dort|bes|\d) onceki(?:ni)?|sondan (?<o>ikinci|ucuncu|dorduncu|besinci)(?:yi|yu)?)(?: (?:kopyaladigimi|kopyaladigim (?:seyi|metni|yaziyi)|kopyayi|kopyalanani))?$", RegexOptions.CultureInvariant);
        static readonly Regex beforeEn = new Regex(@"^paste (?:(?:what|the (?:text|thing|one)) i(?:'?ve)? (?:had )?copied (?:before(?: that| this| it)?|earlier|previously)|my (?:previous|earlier|second last) copy|the (?:previous|second last|last but one)(?: (?:one|copy|text|thing))?(?: i copied)?|the one before(?: that| this)?|the (?:text|thing) before(?: that)?)$", RegexOptions.CultureInvariant);
        static readonly Regex kind = new Regex("^" + Lately + @"kopyaladigim " + Lately + @"(?<k>.+)$|^" + Lately + @"kopyalanan (?<k>.+)$", RegexOptions.CultureInvariant), kindEn = new Regex(@"^paste (?:the|that|my) (?:last )?(?:(?<k>[a-z\- ]+?) (?:that )?i (?:have )?(?:just |last )?copied(?: before| earlier| last)?|copied (?<k>[a-z\- ]+))$", RegexOptions.CultureInvariant);
        static readonly Regex picked = new Regex(@"^(?:kopyaladiklarimdan )?(?<n>.+)$", RegexOptions.CultureInvariant), pickedEn = new Regex(@"^paste (?:the )?(?<n>(?:number |no )?\d{1,2}|(?:first|second|third|fourth|fifth|sixth|seventh|eighth|ninth)(?: one| copy)?)$", RegexOptions.CultureInvariant);
        static readonly string[] counted = { "biri", "ikiyi", "ucu", "dordu", "besi", "altiyi", "yediyi", "sekizi", "dokuzu" };

        static string KindOf(string s)
        {
            switch (s)
            {
                case "linki": case "baglantiyi": case "url'yi": case "urlyi": case "urli": case "siteyi": case "web adresini": case "internet adresini": case "site adresini": case "link": case "url": case "web address": case "website": case "site": return "link";
                case "adresi": case "address": case "ev adresini": case "acik adresi": return "address";
                case "maili": case "mail adresini": case "e-postayi": case "epostayi": case "e-posta adresini": case "eposta adresini": case "mail": case "email": case "e-mail": case "mail address": case "email address": case "e-mail address": return "mail";
                case "telefonu": case "telefon numarasini": case "telefon numarami": case "cep numarasini": case "phone number": case "phone": return "phone";
                case "numarayi": case "sayiyi": case "kodu": case "number": case "code": return "number"; default: return null;
            }
        }

        static bool Pastes(List<Word> l, out int verb)
        {
            string v; verb = 0; int n = l.Count; if (n < 2 || l[n - 1].Quoted) return false; if (Phrases.Imperative.TryGetValue(l[n - 1].Plain, out v) && v == "yapistir") { verb = 1; return true; }
            if (n > 2 && !l[n - 2].Quoted && (Phrases.QuestionTail.Contains(l[n - 1].Plain) && Phrases.Asked.TryGetValue(l[n - 2].Plain, out v) || l[n - 1].Plain == "istiyorum" && Phrases.Wished.TryGetValue(l[n - 2].Plain, out v)) && v == "yapistir") { verb = 2; return true; } return false;
        }

        /// <summary>The step for these words, or null. "key: ctrl+v" when that is what they mean.</summary>
        internal static string Step(List<Word> l)
        {
            if (l.Count < 2 || l.Count > 9 || Polite.Quotes(l)) return null; string all = Polite.Join(l); int verb; Match m; string k;
            if (At(l, 0) == "paste")
            {
                if (whole.Find(all) == "now") return "key: ctrl+v"; if (beforeEn.IsMatch(all)) return "paste: previous"; if ((m = kindEn.Match(all)).Success && (k = KindOf(m.Groups["k"].Value)) != null) return "paste: " + k;
                if ((m = pickedEn.Match(all)).Success) { string s = m.Groups["n"].Value; if (s.StartsWith("no ", StringComparison.Ordinal)) s = s.Substring(3); int d = Digits(s) ?? Ordinal.Of(Word.Read(s)); return d > 0 ? "paste: " + d : null; } return null;
            }
            if (!Pastes(l, out verb)) return null; string body = Polite.Join(l, 0, l.Count - verb); if (whole.Find(body + " yapistir") == "now") return "key: ctrl+v";
            if ((m = before.Match(body)).Success)
            {
                int n = 1; string g = m.Groups["n"].Value, o = m.Groups["o"].Value; if (g.Length > 0) n = g == "iki" ? 2 : g == "uc" ? 3 : g == "dort" ? 4 : g == "bes" ? 5 : int.Parse(g, CultureInfo.InvariantCulture); if (o.Length > 0) n = o == "ikinci" ? 1 : o == "ucuncu" ? 2 : o == "dorduncu" ? 3 : 4; return n < 1 ? null : n == 1 ? "paste: previous" : "paste: previous " + n;
            }
            if ((m = kind.Match(body)).Success && (k = KindOf(m.Groups["k"].Value)) != null) return "paste: " + k;
            if (!picked.IsMatch(body) || l.Count - verb > 4) return null; if (At(l, 0) == "kopyaladiklarimdan") l = l.GetRange(1, l.Count - 1); if (l.Count - verb < 1) return null; int c = Array.IndexOf(counted, Polite.Join(l, 0, l.Count - verb)) + 1; if (c == 0) c = Digits(l[0].Norm) != null && l.Count - verb == 1 ? Digits(l[0].Norm).Value : Ordinal.Of(l.GetRange(0, l.Count - verb)); return c > 0 && c <= Most ? "paste: " + c : null;
        }
        static string At(List<Word> l, int i) { return i < l.Count && !l[i].Quoted ? l[i].Plain : ""; }
        /// <summary>"12", "12'yi", "number 12"; null: no number, or "12.500".</summary>
        static int? Digits(string s) { Match m = Regex.Match(s, @"^(?:number |no )?(\d{1,2})(?:'?(?:i|u|yi|yu))?$"); return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : (int?)null; }

        /// <summary>null: not about something that was copied.</summary>
        internal IntentResult Resolve(List<Word> l)
        {
            string what = l.Count <= 9 && !Polite.Quotes(l) ? whole.Find(l) : null;
            if (what == "list") return Helpers.Do(delegate { return On || Testing ? List() : Off; }, true);
            if (what == "clear") return Helpers.Do(delegate { bool any = Count > 0; Clear(); return any ? Settings.L("Kopyaladıklarını unuttum. Şu an panoda duran yerinde.", "I forgot what you copied. What is on the clipboard now stays.") : Settings.L("Aklımda kopyaladığın bir şey yoktu.", "There was nothing to forget."); }, true);
            string step = Step(l); if (step == null) return null; if (step == "key: ctrl+v") return new IntentResult { Plan = step, Complete = true }; string arg = step.Substring(7);
            return new IntentResult { Complete = !char.IsDigit(arg[0]) || l[0].Norm.IndexOf('\'') > 0, Act = delegate(ActContext c) { return !On && !Testing ? Helpers.Say(Off, true) : Find(arg) != null ? new IntentResult { Plan = step, Complete = true } : Helpers.Say(Missing(arg), true); } };
        }

        string Missing(string arg)
        {
            if (Count == 0) return Settings.L("Süzül açıldığından beri bir yazı kopyalamadın.", "You have not copied any text since Süzül started.");
            switch (arg)
            {
                case "link": return Settings.L("Kopyaladıklarının içinde bir bağlantı yok.", "There is no link in what you copied."); case "mail": return Settings.L("Kopyaladıklarının içinde bir mail adresi yok.", "There is no email address in what you copied.");
                case "phone": return Settings.L("Kopyaladıklarının içinde bir telefon numarası yok.", "There is no phone number in what you copied."); case "number": return Settings.L("Kopyaladıklarının içinde bir numara yok.", "There is no number in what you copied."); case "address": return Settings.L("Kopyaladıklarının içinde bir adres yok.", "There is no address in what you copied.");
            }
            return arg.StartsWith("previous", StringComparison.Ordinal) ? Settings.L("Ondan önce kopyaladığın bir yazı aklımda yok.", "I don't have anything you copied before that.") : Settings.L("Listede " + arg + " numara yok. “Kopyaladıklarımı göster” dersen hepsini görürsün.", "There is no number " + arg + " in the list. Say “show what I copied” to see it.");
        }
    }

    // ---------------------------------------------------------------- the clipboard, what this file needs of it
    static partial class ClipboardWork
    {
        internal const string Busy = "another program is using the clipboard";
        static int working;
        /// <summary>Süzül lets a program copy its selection and puts the old content back; what is on the clipboard meanwhile is not the user's copy.</summary>
        internal static bool Working { get { return Volatile.Read(ref working) > 0; } }
        /// <summary>Password managers mark what they copy, and Süzül its own. This can be asked without opening the clipboard.</summary>
        internal static bool Marked { get { return IsClipboardFormatAvailable(Secret) || IsClipboardFormatAvailable(NoMonitor); } }
        internal static bool FromCodeEditor { get { return IsClipboardFormatAvailable(CodeData) || IsClipboardFormatAvailable(WebData); } }
        internal static IntPtr OwnerNow() { return GetClipboardOwner(); }

        /// <summary>Puts a text on the clipboard for good, because the user asked for it. False: another program holds the clipboard.</summary>
        public static bool Set(string text)
        {
            bool done = false; Interlocked.Increment(ref turn);
            InStation(delegate { using (var w = new Owner()) { if (!Open(w.Handle, 1500)) return; try { EmptyClipboard(); done = Put(Text, Bytes(text)); } finally { CloseClipboard(); } } }); return done;
        }
    }

    // ---------------------------------------------------------------- the step "paste: previous"
    public sealed partial class Hands
    {
        /// <summary>What the user copied; null: nobody keeps it.</summary>
        public CopyHistory Copies;
        /// <summary>The texts the user keeps under a name; null: there are none.</summary>
        public SavedTexts Saved;

        /// <summary>Pastes an older copy at the cursor. The clipboard is the same afterwards, and the text appears in no message: the brain never gets it. True: into a search box.</summary>
        bool PasteCopied(string what)
        {
            string text; bool saved = SavedTexts.IsTicket(what);
            if (saved) { text = Saved == null ? null : Saved.Of(what); if (text == null) throw new PlanException("the user has no saved text of that name"); }
            else { if (Copies == null || !Copies.On && !Copies.Testing) throw new PlanException("remembering what was copied is switched off in the settings"); text = Copies.Find(what); if (text == null) throw new PlanException("nothing of that kind was copied"); }
            Rest(); if (saved) { string name = SavedTexts.NameIn(what); if (!context.Here && !Saved.IsNamed(what, context.Words)) Ask("“" + name + "” adlı hazır metnini buraya yapıştırayım mı?", "Paste your saved text “" + name + "” here?", "pasting a saved text"); }
            else if (!OfClipboard.IsMatch(TextTools.Norm(context.Words))) Ask("Daha önce kopyaladığın bir yazıyı buraya yapıştırayım mı?", "Paste a text here that you copied earlier?", "pasting an earlier copy");
            IntPtr h = Window(); BringToFront(h); GiveCursor(); FocusInfo f = TypingPlace(h, text.TrimEnd('\n')); string process = desk.Process(h); bool sends = Sends(h), search = IsSearch(f);
            if (desk.IsLocked(f, Cancelled)) { Check(); throw new PlanException("nothing can be written there"); }
            if (f.OneLine || search) text = text.Trim().Replace('\n', ' '); CheckAddress(h, process, f.Name, f.Source, text); WaitForModifiers();
            AutomationElement box = f.Source; string old = desk.Read(box, Cancelled); IntPtr front = desk.Foreground(); Stay(h, front); bool taken;
            Func<bool?> arrived = delegate { string now = desk.Read(box, Cancelled); if (now == null || old == null) return null; return now != old && Judge(text, old, now, null) == Seen.Yes; };
            if (!desk.PasteText(text, arrived, Cancelled, out taken))
            {
                // Something is on the clipboard that could not be put back, so it stays there and the text goes another way.
                if (sends || !desk.Insert(h, text)) throw new PlanException("the clipboard holds something that must not be lost, so nothing was pasted");
            }
            else if (!taken) { Acted(true); Check(); throw new PlanException("the program did not take the text"); }
            Acted(true); if (!search) typedText = true; Seen s = Verify(box, old, text.TrimEnd('\n')); if (s == Seen.No) throw new PlanException("the text did not appear"); if (s == Seen.Unknown) result.Verified = false; return search;
        }
    }
}
