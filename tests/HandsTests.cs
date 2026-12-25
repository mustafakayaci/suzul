using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    /// <summary>The hands and eyes without a desktop: nothing here moves the mouse, types or opens a window.</summary>
    public static class HandsTests
    {
        static readonly IntPtr Main = new IntPtr(0x111), Other = new IntPtr(0x222), Third = new IntPtr(0x333);

        // ---- pretend parts

        sealed class FakeDesk : Desk
        {
            public List<string> Log = new List<string>();
            public Dictionary<IntPtr, string> Programs = new Dictionary<IntPtr, string>(), Titles = new Dictionary<IntPtr, string>();
            public IntPtr Front = Main; public Point Mouse = new Point(100, 100); public FocusInfo Cursor_ = new FocusInfo { Kind = "edit", Name = "Belge" };
            public string Content = ""; public bool Swallow, CanSetValue = true, Reach_ = true, Stubborn, Admin, CanFocus = true; public PressResult Pressing = PressResult.Pressed;
            public Func<Point, Point> Push; public List<AppEntry> Menu = new List<AppEntry>(); public Action<string> OnApp; public HashSet<IntPtr> Min = new HashSet<IntPtr>();
            public int Holding; public List<Point> Track = new List<Point>(); public Func<UiElement, Rect?> Where; public string PopupTitle; public Action OnKeys; public Action<char> OnLetter;
            public Func<UiElement, string> States; public bool Web, Dialog; public string Default = "", Over; public FocusInfo Classic; public Dictionary<string, string> Letters = new Dictionary<string, string>(); public List<string> Near = new List<string>();

            public List<Point> Nudges = new List<Point>(); public Action OnNudge; public int DoubleMs = 60, Haste = 10; public Func<bool> Popup; public List<long> When = new List<long>(); readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            public override void Nudge(Point p) { Nudges.Add(p); When.Add(-1); if (OnNudge != null) OnNudge(); }
            public override int DoubleClickMs() { return DoubleMs; }
            public override bool PopupOpen(IntPtr h) { return Popup != null && Popup(); }
            /// <summary>Between the last two presses.</summary>
            public long Gap { get { List<long> l = When.Where(delegate(long w) { return w >= 0; }).ToList(); return l[l.Count - 1] - l[l.Count - 2]; } }

            public Action OnWheel; public Action<bool> OnHold; public int FailUps; public IntPtr DialogOf; public Func<PlayerResult> Player_;
            public Func<Point, bool> Hidden; public bool SoundWorks = true, SoundOff; public int Loud = 30; public PlayerResult Playing = PlayerResult.Done; public Action OnDesktop;

            // The sound, the player and the desktop of the person who runs the tests stay as they are.
            public override void ZoomWheel(int n, Func<bool> go) { if (OnWheel != null) OnWheel(); if (go()) Log.Add("zoom " + n + " at " + Mouse.X + "," + Mouse.Y); }
            public override bool Mute(bool off, Func<bool> c) { if (!SoundWorks) return false; SoundOff = off; Log.Add(off ? "sound off" : "sound on"); return true; }
            public override bool Volume(int n, Func<bool> c) { if (!SoundWorks) return false; Loud = n; Log.Add("volume " + n); return true; }
            public override PlayerResult Player(bool play, Func<bool> c) { Log.Add(play ? "play" : "pause"); return Player_ == null ? Playing : Player_(); }
            public override void ShowDesktop() { Log.Add("desktop"); if (OnDesktop != null) OnDesktop(); }

            public FakeDesk() { Programs[Main] = "notepad"; Titles[Main] = "Adsız - Not Defteri"; }
            public override int Patience(int ms) { return ms / Haste; }
            public override bool UserActive(int ms) { return false; }
            public override IntPtr Foreground() { return Front; }
            public override bool Exists(IntPtr h) { return Programs.ContainsKey(h); }
            public override bool Shown(IntPtr h) { return Programs.ContainsKey(h); }
            public override bool Minimized(IntPtr h) { return Min.Contains(h); }
            public override bool Maximized(IntPtr h) { return false; }
            public override bool Enabled(IntPtr h) { return true; }
            public override bool Hung(IntPtr h) { return false; }
            public override string Process(IntPtr h) { string s; return Programs.TryGetValue(h, out s) ? s : ""; }
            public override string Title(IntPtr h) { string s; return Titles.TryGetValue(h, out s) ? s : ""; }
            public override bool Blocked(IntPtr h) { return Safety.IsBlockedWindow(Process(h), "", Title(h)); }
            public override bool RunsAbove(IntPtr h) { return Admin; }
            public override Rect Bounds(IntPtr h) { return Place_ == null ? new Rect(0, 0, 1000, 800) : Place_(); }
            public override HashSet<IntPtr> ShownWindows() { return new HashSet<IntPtr>(Programs.Keys); }
            public Func<Rect> Place_;
            public override string FrontTitle(IntPtr h) { return PopupTitle ?? Title(h); }
            public override bool IsInFront(IntPtr h) { return Front == h; }
            public override void Activate(IntPtr h) { Log.Add("front " + h.ToInt64().ToString("x")); Min.Remove(h); if (!Stubborn) Front = h; }
            public override void Show(IntPtr h, int c) { Log.Add("show " + c); if (c == Native.SW_MINIMIZE) Min.Add(h); else Min.Remove(h); }
            public override void Close(IntPtr h) { Log.Add("close " + h.ToInt64().ToString("x")); if (!Stubborn) Programs.Remove(h); }
            public override Point Cursor() { return Mouse; }
            public override void Move(Point p) { Track.Add(p); Mouse = Push == null ? p : Push(p); }
            public override bool ButtonHeld() { return Holding > 0; }           // like Windows: our own held button counts as well
            public override bool ModifierHeld() { return false; }
            public override bool Reaches(Point p, IntPtr h) { return Reach_ && Front == h && (Hidden == null || !Hidden(p)); }
            public override void Click(Point at, bool right, int times) { Mouse = at; When.Add(clock.ElapsedMilliseconds); Log.Add((right ? "right" : times == 2 ? "double" : "click") + " " + Mouse.X + "," + Mouse.Y); }
            public override void Hold(bool down, Point? at) { if (!down && FailUps > 0) { FailUps--; throw new System.ComponentModel.Win32Exception(5); } if (at != null) Mouse = at.Value; if (down) When.Add(clock.ElapsedMilliseconds); Holding += down ? 1 : -1; Log.Add(down ? "down " + Mouse.X + "," + Mouse.Y : "up " + Mouse.X + "," + Mouse.Y); if (OnHold != null) OnHold(down); }
            public override void Wheel(bool side, int n) { Log.Add("wheel " + (side ? "x" : "y") + n); }
            public override bool Insert(IntPtr h, string s) { return false; }
            public override bool Text(string s, Func<bool> go)
            {
                var b = new System.Text.StringBuilder(); bool fine = true;
                foreach (char ch in s) { if (!go()) { fine = false; break; } b.Append(ch); if (OnLetter != null) OnLetter(ch); }
                Log.Add("text " + b); if (!Swallow) Content += b; return fine;
            }
            public override void SelectAll(IntPtr h) { Log.Add("all"); Content = ""; }
            public override void Keys(IList<ushort> k) { Log.Add("keys " + string.Join("+", k.Select(delegate(ushort v) { return v.ToString("X2"); }).ToArray())); if (k.Contains(0x0D) && !Swallow) Content += "\n"; if (OnKeys != null) OnKeys(); }
            public override int KeyFor(char c, IntPtr h) { return c == '+' ? 0xBB : c == '?' ? 0x1BF : -1; }
            public override FocusInfo Focus(Func<bool> c) { if (OnFocus != null) OnFocus(); return Cursor_; } public Action OnFocus;
            public override Rect? Now(UiElement e, string wanted, int worst, Func<bool> c) { return Where == null ? e.Bounds : Where(e); }
            public override string State(UiElement e, Func<bool> c) { return States == null ? null : States(e); }
            public override bool IsWeb(IntPtr h) { return Web; }
            public override IntPtr FrontWindow(IntPtr h) { return DialogOf == IntPtr.Zero ? h : DialogOf; }
            public override bool TakesLetters(IntPtr h) { return Dialog; }
            public override string DefaultButton(IntPtr h) { return Default; }
            public override FocusInfo ClassicFocus(IntPtr h) { return Classic; }
            public override bool IsCommandBox(IntPtr h, string name, AutomationElement box, Func<bool> c) { return Process(h) == "explorer" && name.StartsWith("Adres", StringComparison.Ordinal); }
            public override bool IsFolder(string p) { return p == "C:\\Users"; }
            public override string Covering(UiElement e, Point p, Func<bool> c) { return Over; }
            public override string AccessKey(UiElement e, Func<bool> c) { string k; return Letters.TryGetValue(e.Name, out k) ? k : ""; }
            public override List<string> TextsNear(AutomationElement e, Func<bool> c) { return Near; }
            public override bool HasCursor(UiElement e, Func<bool> c) { return true; }
            public override PressResult Press(UiElement e, bool twice, IntPtr t, Func<bool> c) { if (Pressing != PressResult.No) Log.Add((twice ? "press2 " : "press ") + e.Name); return Pressing; }
            public override bool SetValue(UiElement e, string s, bool web, Func<bool> c) { if (!CanSetValue) return false; Log.Add("set " + e.Name + "=" + s); if (!Swallow) Content = s; return true; }
            public override bool SetFocus(UiElement e, Func<bool> c) { if (CanFocus) Log.Add("focus " + e.Name); return CanFocus; }
            public bool Unreadable; public override string Read(AutomationElement e, Func<bool> c) { return Unreadable ? null : Content; }
            public override string BeforeCursor(AutomationElement e, int n, Func<bool> c) { return null; }
            public override bool ScrollQuiet(IntPtr h, bool side, int n, Func<bool> c) { Log.Add("quietscroll " + n); return true; }
            public override void OpenAddress(string a) { Log.Add("address " + a); if (OnApp != null) OnApp(a); }
            public override void OpenApp(string id) { Log.Add("app " + id); if (OnApp != null) OnApp(id); }
            public override List<AppEntry> ReadApps() { return Menu; }
        }

        sealed class FakeEyes : IEyes, IPointReader
        {
            public List<Rect> Nameless = new List<Rect>();
            public bool NamelessAt(Point p) { return Nameless.Any(delegate(Rect r) { return r.Contains(p); }); }
            public UiElement TextAt(Point p) { return Items.FirstOrDefault(delegate(UiElement e) { return e.Kind == "text" && e.Bounds.Contains(p); }); }
            public FakeDesk Desk; public List<UiElement> Items = new List<UiElement>(); public CaptureInfo Picture; public int Finds, Lists;
            public IntPtr Target { get; set; }
            public CaptureInfo LastCapture { get { return Picture; } }
            public List<UiElement> List(bool text) { Lists++; return Items.Where(delegate(UiElement e) { return text || e.Kind != "text"; }).ToList(); }
            public UiElement Find(string name, bool edit, int ms, Func<bool> cancelled)
            {
                Finds++; string n = NameMatch.Query(name);
                return Items.Where(delegate(UiElement e) { return (!edit || e.Kind == "edit") && NameMatch.Rank(e.Norm, n) < NameMatch.None; }).OrderBy(delegate(UiElement e) { return NameMatch.Rank(e.Norm, n); }).FirstOrDefault();
            }
            public string Describe() { return ""; }
            public byte[] Capture(int edge) { return null; }
            public List<IntPtr> Windows(string name) { return Desk.Programs.Keys.Where(delegate(IntPtr h) { return Eyes.NameLevel(Eyes.NamesOf(Desk.Process(h), "", "", Desk.Title(h)), name) < 9; }).ToList(); }
            public List<string> OpenWindowNames() { return new List<string>(); }
            public bool IsUsable(IntPtr h) { return Desk.Programs.ContainsKey(h); }
        }

        sealed class FakeOverlay : IOverlay
        {
            public List<string> Log = new List<string>();
            public void Glide(Point a, Point b, int ms) { Log.Add("glide " + b.X + "," + b.Y); }
            public void Ripple(Point p) { Log.Add("ripple"); }
            public void Box(Rect r, string s, int ms) { Log.Add("box " + s); }
            public void Circle(Rect r, string s, int ms) { Log.Add("circle " + s); }
            public void Arrow(Point p, string s, int ms) { Log.Add("arrow " + p.X + "," + p.Y + " " + s); }
            public void Note(string s, Rect? r, int ms) { Log.Add("note " + s); }
            public void HidePointer() { }
            public void Clear() { Log.Add("clear"); }
            public bool IsOwnWindow(IntPtr h) { return false; }
        }

        sealed class Scene
        {
            public FakeDesk Desk = new FakeDesk(); public FakeEyes Eyes = new FakeEyes(); public FakeOverlay Overlay = new FakeOverlay();
            public List<string> Questions = new List<string>(); public bool Answer = true; public bool Cancel; public Action OnAsk; public Hands Hands;
            public Scene()
            {
                Eyes.Desk = Desk; Eyes.Target = Main;
                Hands = new Hands(Eyes, Overlay, delegate(string q, Func<bool> c) { Questions.Add(q); if (OnAsk != null) OnAsk(); return Answer; }, Desk);
            }
            public UiElement Add(string name, string kind, double x, double y)
            {
                // Any real element will do as a source: the pretend desk never uses it.
                var e = new UiElement { Name = name, Norm = TextTools.Norm(name), Kind = kind, Bounds = new Rect(x, y, 80, 20), Source = kind == "text" ? null : AutomationElement.RootElement };
                Eyes.Items.Add(e); return e;
            }
            public PlanResult Run(string plan) { return Hands.Run(plan, new PlanContext { Cancelled = delegate { return Cancel; } }); }
            public string Did { get { return string.Join("; ", Desk.Log.ToArray()); } }
        }

        public static void Run(Check c)
        {
            c.Equal("Ayşe (e-mail) | Giriş @ev", Eyes.HideAddresses("Ayşe ayse.k-1@mail.ornek.com.tr | Giriş @ev"), "mail addresses are hidden");
            Settings s = Settings.Current; string mouse = s.Mouse, language = s.Language; int glide = s.GlideMs; bool pixels = s.ReadPixels; List<string> blocked = s.BlockedPrograms;
            try
            {
                s.Mouse = "real"; s.Language = "tr"; s.GlideMs = 0; s.ReadPixels = true; s.BlockedPrograms = new List<string>();
                Words(c); Danger(c); Blocking(c); Parsing(c); Keys(c); Matching(c); Geometry(c); Apps(c);
                Clicking(c); Asking(c); Typing(c); KeyRules(c); Windows(c); Opening(c); Stopping(c); Pointer(c);
                Names(c); Stale(c); Hand(c); Unseen(c); Boxes(c); Commands(c); Letters(c); Repeats(c); Effects(c); Addresses(c); Paths(c); Strokes(c); Arriving(c); Rough(c); Players_(c); Zooming(c); Sounds(c); Switches(c); Controls(c);
            }
            finally { s.Mouse = mouse; s.Language = language; s.GlideMs = glide; s.ReadPixels = pixels; s.BlockedPrograms = blocked; }
        }

        static void Words(Check c)
        {
            c.Equal("farkli kaydet", TextTools.Norm("  FARKLI   Kaydet…\tCtrl+S"), "Norm: case, spaces, dots, shortcut");
            c.Equal("iptal igusoc", TextTools.Norm("İPTAL ığüşöç"), "Norm: Turkish letters");
            c.Equal("don't \"a\" - b", TextTools.Norm("Don’t “a” – b"), "Norm: quotes and dashes");
            c.Equal("...", TextTools.Norm("..."), "Norm: only dots stay");
            c.Equal("", TextTools.Norm(null), "Norm: null");
            c.Equal("ab", TextTools.Norm("a\u200Eb"), "Norm: invisible marks");
            c.That(TextTools.Norm("\uD800x").Length == 2, "Norm: broken surrogate does not throw");
            c.Equal("whatsapp", TextTools.Compact("Whats App!"), "Compact"); c.Equal("c++", TextTools.Compact("C++"), "Compact keeps signs");
            c.Equal(1.0, TextTools.Similarity("Kaydet", "KAYDET"), "Similarity: same"); c.Equal(0.0, TextTools.Similarity("a", ""), "Similarity: empty");
            c.That(Math.Abs(TextTools.Similarity("kaydet", "kadyet") - 5.0 / 6) < 1e-9, "Similarity: swapped letters are one mistake");
            string[,] cut = { { "Kaydet'e", "Kaydet" }, { "Spotify’ı", "Spotify" }, { "chrome u", "chrome" }, { "chromeu", "chrome" }, { "hesap makinesini", "hesap makinesi" }, { "hesap makinesinden", "hesap makinesi" }, { "Dosyayı", "Dosya" }, { "Ayarları", "Ayarlar" }, { "başlığı", "başlık" }, { "ekranda", "ekran" }, { "Excel'den", "Excel" }, { "Kaydet", "Kaydet" }, { "Dosya", "Dosya" }, { "hesap makinesi", "hesap makinesi" }, { "Google", "Google" }, { "a", "a" }, { "", "" } };
            for (int i = 0; i < cut.GetLength(0); i++) c.Equal(cut[i, 1], TextTools.StripSuffix(cut[i, 0]), "StripSuffix " + cut[i, 0]);
        }

        static void Danger(Check c)
        {
            foreach (string n in new[] { "Gönder", "Gönderin", "GÖNDER", "Şimdi gönder", "Gönder (Ctrl+Enter)", "Siparişi tamamla", "Siparişi onayla", "Sipariş ver", "Hesabı sil", "Sil", "Silin", "Öde", "Ödemeyi tamamla ve öde", "Ödeme yap", "Onayla ve öde", "Kalıcı olarak sil", "Satın al", "Hemen Al", "Kaldır", "Yayınla", "Paylaş", "Biçimlendir", "Sıfırla", "Kaydetme", "Geri Dönüşüm Kutusunu Boşalt", "Çöp kutusuna taşı", "Aboneliği iptal et", "Para gönder", "Yeniden başlat",
                "Send", "Send now", "Delete account", "Delete", "Buy now", "Pay", "Pay $5.00", "Place order", "Place your order", "Uninstall", "Submit", "Publish", "Post", "Remove", "Format", "Reset", "Don't save", "Don’t save", "Empty Recycle Bin", "Checkout", "Confirm purchase", "Sil..." })
                c.That(Safety.IsDangerousName(n), "asks for " + n);
            foreach (string n in new[] { "Silindir", "Ödev", "Ödevler", "Gönderilenler", "Gönderen", "Gönderiler", "Silinen Öğeler", "Siparişlerim", "Ödeme yöntemi", "Paylaşılanlar", "Onaylananlar", "Kaldıraç", "Posta", "Post Office", "Posts", "Sender", "Sent", "PayPal", "Payload", "Kaydet", "Farklı kaydet", "İptal", "Kapat", "Aç", "Yeni", "Biçim", "Formatting", "Information", "Resetler", "Buyer guide", "Sepete ekle", "Temizle", "Yedi", "Reset zoom", "Orders", "", "7" })
                c.That(!Safety.IsDangerousName(n), "quiet about " + n);
            c.That(!Safety.IsDangerousName("Merhaba dün konuştuğumuz dosyayı bana sonra sil diye yazmıştın ya onu hallettim"), "a sentence is not a button");
            c.That(!Safety.IsDangerousPress("Gönder", "edit", "chrome", ""), "a text box is not a button");
            c.That(!Safety.IsDangerousPress("Format", "menu", "notepad", ""), "Format menu of an editor"); c.That(Safety.IsDangerousPress("Format...", "menu", "explorer", ""), "Format in Explorer");
            c.That(Safety.IsDangerousPress("Evet", "button", "explorer", "Dosyayı Sil"), "Yes in a delete dialog"); c.That(!Safety.IsDangerousPress("Evet", "button", "notepad", "Not Defteri"), "Yes elsewhere");
            c.That(Safety.IsSearchBox("Adres ve arama çubuğu") && Safety.IsSearchBox("Search or enter address") && Safety.IsSearchBox("Ara") && !Safety.IsSearchBox("Mesaj yazın") && !Safety.IsSearchBox("Araba"), "search boxes");
            c.That(Safety.IsBin("Geri Dönüşüm Kutusu") && Safety.IsBin("Recycle Bin") && !Safety.IsBin("Belgeler"), "bins");
        }

        static void Blocking(Check c)
        {
            foreach (string p in new[] { "cmd", "powershell", "WindowsTerminal", "regedit", "KeePassXC", "1Password", "claude", "SecHealthUI" }) c.That(Safety.IsBlockedProcess(p), "never touches " + p);
            foreach (string p in new[] { "notepad", "chrome", "explorer", "", null }) c.That(!Safety.IsBlockedProcess(p), "may touch " + p);
            c.That(Safety.IsBlockedWindow("python", "ConsoleWindowClass", "x"), "a console by its class"); c.That(Safety.IsBlockedWindow("applicationframehost", "ApplicationFrameWindow", "Windows Güvenliği"), "Windows Security by title"); c.That(!Safety.IsBlockedWindow("chrome", "Chrome_WidgetWin_1", "Windows Security"), "a page about security is fine");
            foreach (string a in new[] { "Windows PowerShell", "Komut İstemi", "Terminal", "Kayıt Defteri Düzenleyicisi", "Çalıştır", "Run", "Claude", "Bitwarden" }) c.That(Safety.IsBlockedApp(a), "does not open " + a);
            foreach (string a in new[] { "Temple Run", "Not Defteri", "Google Chrome", "Discord" }) c.That(!Safety.IsBlockedApp(a), "opens " + a);
            Settings.Current.BlockedPrograms.AddRange(new[] { "WhatsApp.exe", "Not Defteri" });
            c.That(Safety.IsBlockedProcess("whatsapp.root") && Safety.IsBlockedProcess("whatsapp") && Safety.IsBlockedApp("not defteri"), "the user's own list"); Settings.Current.BlockedPrograms.Clear();
            c.That(Safety.IsTerminalFocus("xterm-helper-textarea", "") && Safety.IsTerminalFocus("", "Terminal 1, bash") && !Safety.IsTerminalFocus("Edit", "Konu"), "terminals inside editors");
        }

        static string Fails(string plan) { try { PlanParser.Parse(plan); return null; } catch (PlanException e) { return e.Message; } }

        static void Parsing(Check c)
        {
            List<PlanStep> p = PlanParser.Parse("# not\r\n\r\nopen: https://a.b/c?d=1\nCLICK: Kaydet: tümü\ntype: [Konu] = a = b\ntype:  iki boşluk \nscroll: Down\ndrag: A > @3,4\npoint: Kaydet | şuna\\nbas\nclear\nlook\nbozuk satır");
            c.Equal(9, p.Count, "nothing after look is read"); c.Equal("https://a.b/c?d=1", p[0].Name, "only the first colon splits"); c.Equal("Kaydet: tümü", p[1].Name, "names may have a colon");
            c.Equal("Konu", p[2].Name, "field"); c.Equal("a = b", p[2].Second, "field text"); c.Equal(" iki boşluk ", p[3].Second, "spaces in typed text stay"); c.Equal(5, p[4].Amount, "scroll default");
            c.Equal("@3,4", p[5].Second, "drag target"); c.Equal("şuna\nbas", p[6].Second, "new line in a label"); c.Equal(3, p[0].Line, "line numbers");
            c.Equal("a\nb \\n C:\\new", PlanParser.Parse("type: a\\nb \\\\n C:\\\\new")[0].Second, "\\n and \\\\n");
            c.Equal("", PlanParser.Parse("type: [Ad] =")[0].Second, "an empty field value clears");
            foreach (string bad in new[] { "uç: x", "click:", "click: @5", "scroll: down 31", "scroll: 5", "drag: A", "window: yok", "key: win+r", "key: ctrl+a+?+b", "key: foo", "key: down x0", "key: volumeup+a", "key: ctrl+alt+delete", "key: volume", "key: volume 101", "key: ctrl+mute", "key: ctrl+pause", "drag: @1,2 >", "drag: @1,2 > B > @3,4", "drag: A > B > C", "drag: @1,2 > @3 > @5,6", "on:", "off: @3,4", "type:", "point: | x" })
                c.That(Fails(bad) != null, "refuses '" + bad + "'");
            c.That(Fails("clear\nclick:").StartsWith("Line 2", StringComparison.Ordinal), "says which line");
            c.Equal(0, PlanParser.Parse(null).Count, "an empty plan is fine");
            double x, y; c.That(PlanParser.TrySpot("@12.5, 7", out x, out y) && x == 12.5 && y == 7, "position"); c.That(!PlanParser.TrySpot("@ali", out x, out y), "@ali is a name");
        }

        static string K(string s) { KeyStroke k = PlanParser.ParseKey(s); return string.Join("+", k.Keys.Select(delegate(ushort v) { return v.ToString("X2"); }).ToArray()) + (k.Sign != 0 ? "'" + k.Sign : "") + (k.Times > 1 ? "x" + k.Times : "") + (k.Media ? "m" : ""); }
        static void Keys(Check c)
        {
            string[,] t = { { "ctrl+s", "11+53" }, { "Ctrl + Shift + T", "11+10+54" }, { "shift+ctrl+t", "11+10+54" }, { "down x3", "28x3" }, { "f12", "7B" }, { "ctrl++", "11'+" }, { "+", "'+" }, { "ctrl+i", "11+49" }, { "volumeup x5", "AFx5m" }, { "esc", "1B" }, { "7", "37" }, { "x", "58" }, { "ctrl+x", "11+58" } };
            for (int i = 0; i < t.GetLength(0); i++) c.Equal(t[i, 1], K(t[i, 0]), "key " + t[i, 0]);
#if !MAC
            c.Equal(40, System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.INPUT)), "INPUT has the x64 size");
            c.Equal(Native.InputMark, Native.Key(0x41, false).u.ki.dwExtraInfo, "keys carry the mark"); c.Equal(Native.InputMark, Native.Mouse(2, 0).u.mi.dwExtraInfo, "clicks carry the mark"); c.That((Native.Key(0x28, false).u.ki.dwFlags & 1) == 1, "arrows are extended keys");
#endif
        }

        static OcrLine Line(string text, double y)
        {
            var l = new OcrLine { Text = text, Bounds = Rect.Empty }; double x = 10;
            foreach (string w in text.Split(' ')) { var o = new OcrWord { Text = w, Norm = TextTools.Norm(w), Bounds = new Rect(x, y, w.Length * 10, 12) }; l.Words.Add(o); l.Bounds.Union(o.Bounds); x += w.Length * 10 + 10; }
            return l;
        }
        static void Matching(Check c)
        {
            Func<string, string, int> r = delegate(string a, string b) { return NameMatch.Rank(TextTools.Norm(a), NameMatch.Query(b)); };
            c.Equal(NameMatch.Exact, r("Kaydet...", "KAYDET"), "exact"); c.Equal(NameMatch.Exact, r("Dosya adı:", "dosya adı"), "a label's colon"); c.Equal(NameMatch.Same, r("Whats App", "whatsapp"), "written apart"); c.Equal(NameMatch.Starts, r("Kaydet ve kapat", "kaydet"), "starts"); c.Equal(NameMatch.WeakStarts, r("Bulut", "bul"), "part of a word is weak"); c.Equal(NameMatch.Has, r("Farklı kaydet", "kaydet"), "has"); c.Equal(NameMatch.WeakHas, r("Arabulucu", "bul"), "inside a word"); c.Equal(NameMatch.None, r("Aç", "kapat"), "none"); c.Equal(NameMatch.None, r("", "x"), "no name");
            var lines = new List<OcrLine> { Line("Hesabı Yönet Yeni Proje Oluştur", 5), Line("Kaydet", 40), Line("Belgeyi Kaydet ve çık", 60) };
            UiElement e = NameMatch.InText(lines, "yeni proje"); c.That(e != null && e.Bounds.X == 140 && e.Bounds.Width == 100 && e.Name == "Yeni Proje" && e.Kind == "text" && e.Source == null, "a phrase inside a line has its own place");
            e = NameMatch.InText(lines, "Kaydet"); c.That(e != null && e.Bounds.Y == 40, "a line of its own wins"); c.That(NameMatch.InText(lines, "yazdır") == null, "text that is not there");
            c.That(NameMatch.InText(new[] { Line("Yenl Projc", 0) }, "Yeni Proje") != null, "small reading mistakes"); c.That(NameMatch.InText(new[] { Line("Sil", 0) }, "Bil") == null, "short words must be right"); c.That(NameMatch.InText(lines, "...") == null, "nothing to look for");
            c.Equal("a | [edit] b | [password] p", Eyes.Names(new[] { new UiElement { Name = "a", Kind = "button" }, new UiElement { Name = "a", Kind = "link" }, new UiElement { Name = "b", Kind = "edit" }, new UiElement { Name = "p", Kind = "edit", IsPassword = true } }), "list for Claude");
            string many = Eyes.Names(Enumerable.Range(0, 150).Select(delegate(int i) { return new UiElement { Name = i + " " + new string('x', 80), Kind = "item" }; })); c.That(many.EndsWith("(+40 more)", StringComparison.Ordinal) && many.Split('|').Max(delegate(string x) { return x.Trim().Length; }) == 50, "at most 110 names of 50 characters");
            c.Equal(0, Eyes.NameLevel(Eyes.NamesOf("chrome", "Google Chrome", "Chrome_WidgetWin_1", "Haberler - Google Chrome"), "Chrome"), "chrome"); c.Equal(1, Eyes.NameLevel(Eyes.NamesOf("chrome", "Google Chrome", "", "Haberler - Google Chrome"), "chrome'u"), "chrome'u");
            c.Equal(9, Eyes.NameLevel(Eyes.NamesOf("chrome", "Google Chrome", "", "Spotify - Google Chrome"), "spotify"), "a page is not the program"); c.Equal(0, Eyes.NameLevel(Eyes.NamesOf("notepad", "Notepad.exe", "", "Adsız - Not Defteri"), "not defteri"), "not defteri"); c.Equal(0, Eyes.NameLevel(Eyes.NamesOf("explorer", "", "CabinetWClass", "Belgeler"), "dosya gezgini"), "dosya gezgini"); c.Equal(0, Eyes.NameLevel(Eyes.NamesOf("applicationframehost", "", "", "Hesap Makinesi"), "calculator"), "names in the other language");
        }

#if !MAC
        static void Geometry(Check c)
        {
            Point p; var i = new CaptureInfo { X = -1920, Y = 100, Width = 2000, Height = 1000, ImageWidth = 1000, ImageHeight = 500 };
            c.That(Eyes.ToScreen(i, 0, 0, out p) && p == new Point(-1919, 101), "first pixel"); c.That(Eyes.ToScreen(i, 999, 499, out p) && p == new Point(79, 1099), "last pixel"); c.That(!Eyes.ToScreen(i, 1000, 0, out p) && !Eyes.ToScreen(i, -1, 0, out p) && !Eyes.ToScreen(null, 1, 1, out p) && !Eyes.ToScreen(i, double.NaN, 1, out p), "outside");
            c.Equal(new Size(1200, 675), Pictures.Fit(1920, 1080, 1200), "scaled"); c.Equal(new Size(300, 200), Pictures.Fit(300, 200, 1200), "never enlarged"); c.Equal(new Size(1, 1200), Pictures.Fit(1, 9000, 1200), "never empty");
            using (var b = new Bitmap(60, 40)) { c.That(Pictures.IsBlack(b), "black"); using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.White); c.That(!Pictures.IsBlack(b), "not black"); byte[] j = Pictures.Jpeg(b, 75); c.That(j.Length > 100 && j[0] == 0xFF && j[1] == 0xD8, "JPEG"); }
        }
#else
        static void Geometry(Check c) { }
#endif

        static void Apps(Check c)
        {
            var l = new[] { "Google Chrome", "Word", "WordPad", "Not Defteri", "Hesap Makinesi", "Uninstall Steam", "Steam", "Visual Studio Code", "Visual Studio 2022", "WhatsApp" }.Select(delegate(string n) { return new AppEntry { Name = n, Id = n }; }).ToList();
            string[,] t = { { "chrome", "Google Chrome" }, { "chrome'u", "Google Chrome" }, { "word", "Word" }, { "notepad", "Not Defteri" }, { "calculator", "Hesap Makinesi" }, { "hesap makinesini", "Hesap Makinesi" }, { "steam", "Steam" }, { "whats app", "WhatsApp" }, { "visual studio code", "Visual Studio Code" }, { "hesap makinasi", "Hesap Makinesi" } };
            for (int i = 0; i < t.GetLength(0); i++) { AppEntry a = Hands.FindApp(l, t[i, 0]); c.Equal(t[i, 1], a == null ? null : a.Name, "program " + t[i, 0]); }
            c.That(Hands.FindApp(l, "photoshop") == null && Hands.FindApp(l, "xy") == null && Hands.FindApp(l, "") == null, "unknown program");
        }

        static void Clicking(Check c)
        {
            var s = new Scene(); s.Add("Kaydet", "button", 200, 100); PlanResult r = s.Run("click: kaydet\ndouble: Kaydet\nright: Kaydet\nhover: Kaydet");
            c.That(r.Ok, "clicks run: " + r.Error); c.Equal("click 240,110; double 240,110; right 240,110", s.Did, "in the middle"); c.Equal(4, r.Done.Count, "steps done"); c.That(r.FirstActionMs >= 0 && !r.Verified, "an unseen effect is not verified");
            s = new Scene(); s.Add("Kaydet", "button", 200, 100); r = s.Run("click: Kaydet\nwait: Kaydet"); c.That(r.Ok && r.Verified, "a wait that succeeds confirms the click");
            s = new Scene(); s.Add("Kaydet", "button", 200, 100); r = s.Run("click: Kaydt et"); c.That(!r.Ok && !r.Verified && r.Error.Contains("was not found") && r.Error.Contains("Kaydet"), "not found names similar ones: " + r.Error);
            s = new Scene(); s.Add("Kaydet", "button", 200, 100); r = s.Run("click: Kaydet\nuçur: x"); c.That(!r.Ok && s.Desk.Log.Count == 0 && r.Error.Contains("Line 2") && r.Error.Contains("the steps are open, target, click"), "a broken plan does nothing at all, and says which steps there are: " + r.Error);
            s = new Scene(); s.Add("Kaydet", "button", 200, 100); s.Desk.Front = Other; r = s.Run("click: Kaydet"); c.Equal("front 111; click 240,110", s.Did, "the window comes to the front only when needed");
            s = new Scene(); s.Add("Kaydet", "button", 200, 100); s.Desk.Reach_ = false; r = s.Run("click: Kaydet"); c.Equal("press Kaydet", s.Did, "covered: pressed without the mouse");
            s = new Scene(); s.Add("Kaydet", "text", 200, 100); s.Desk.Reach_ = false; r = s.Run("click: Kaydet"); c.That(!r.Ok && r.Error.Contains("covered"), "covered text cannot be clicked");
            s = new Scene(); UiElement e = s.Add("Kaydet", "button", 200, 100); int asked = 0; s.Desk.Where = delegate(UiElement x) { return new Rect(++asked == 1 ? 200 : 300, 100, 80, 20); }; r = s.Run("click: Kaydet"); c.Equal("click 340,110", s.Did, "follows a button that moves");
            s = new Scene(); e = s.Add("Parola", "edit", 200, 100); e.IsPassword = true; r = s.Run("click: Parola"); c.That(!r.Ok && s.Desk.Log.Count == 0, "password boxes are left alone");
            s = new Scene(); s.Desk.Programs[Main] = "powershell"; s.Add("Kaydet", "button", 1, 1); r = s.Run("click: Kaydet"); c.That(!r.Ok && r.Error.Contains("private") && s.Desk.Log.Count == 0, "terminals are left alone");
            s = new Scene(); s.Desk.Admin = true; s.Add("Kaydet", "button", 1, 1); r = s.Run("click: Kaydet"); c.That(!r.Ok && r.Error.Contains("administrator"), "windows above us");
            Settings.Current.Mouse = "quiet"; s = new Scene(); s.Desk.Front = Other; s.Add("Kaydet", "button", 200, 100); var sw = System.Diagnostics.Stopwatch.StartNew(); r = s.Run(string.Join("\n", Enumerable.Repeat("click: Kaydet", 10).ToArray())); c.That(r.Ok && s.Desk.Front == Other && s.Desk.Mouse == new Point(100, 100) && s.Desk.Log.Count == 10, "quiet mode moves nothing"); c.That(s.Overlay.Log.Contains("glide 240,110"), "Süzül's own pointer flies there");
            s = new Scene(); s.Add("Kaydet", "button", 200, 100); s.Desk.Pressing = PressResult.No; r = s.Run("click: Kaydet"); c.That(s.Did == "click 240,110" && s.Desk.Mouse == new Point(100, 100), "quiet mode clicks when nothing else works and puts the pointer back"); Settings.Current.Mouse = "real";
            s = new Scene(); s.Eyes.Picture = new CaptureInfo { X = 100, Y = 100, Width = 800, Height = 600, ImageWidth = 400, ImageHeight = 300 }; r = s.Run("click: @10,20"); c.Equal("click 121,141", s.Did, "a position in the picture"); r = s.Run("click: @400,20"); c.That(!r.Ok && r.Error.Contains("outside"), "outside the picture");
            s = new Scene(); r = s.Run("click: @1,1"); c.That(!r.Ok && r.Error.Contains("look first"), "no picture yet");
            s = new Scene(); s.Add("Kutu", "button", 200, 100); s.Add("Belge", "item", 20, 300); r = s.Run("drag: Belge > Kutu"); c.That(r.Ok, "drag: " + r.Error); c.Equal("down 60,310; up 240,110", s.Did, "drag"); c.Equal(0, s.Desk.Holding, "the button is released");
            s = new Scene(); s.Add("Kaydet", "button", 200, 100); r = s.Run("point: Kaydet | Buraya bas\nbox: Kaydet\nnote: Merhaba\nclear\nsay: Bitti\nlook\nclick: Kaydet"); c.Equal("arrow 240,110 Buraya bas; box ; note Merhaba; clear", string.Join("; ", s.Overlay.Log.ToArray()), "drawing"); c.That(r.Ok && r.WantsLook && r.Say == "Bitti" && s.Desk.Log.Count == 0 && r.Verified, "look ends the plan");
        }

        static void Asking(Check c)
        {
            var s = new Scene(); s.Add("Gönder", "button", 200, 100); PlanResult r = s.Run("click: Gönder"); c.That(r.Ok && s.Questions.Count == 1 && s.Questions[0].Contains("Gönder"), "asks before sending"); c.Equal("click 240,110", s.Did, "and then does it");
            s = new Scene { Answer = false }; s.Add("Hesabı sil", "button", 200, 100); r = s.Run("click: Hesabı sil"); c.That(!r.Ok && r.Error.Contains("said no") && s.Desk.Log.Count == 0, "no means no");
            s = new Scene { Answer = false }; s.Add("Hesabı sil", "button", 200, 100); r = s.Run("right: Hesabı sil"); c.That(r.Ok && s.Questions.Count == 0, "a right click does not press");
            s = new Scene { Answer = false }; s.Add("Hesabı sil", "button", 100, 100); s.Eyes.Picture = new CaptureInfo { Width = 1000, Height = 1000, ImageWidth = 1000, ImageHeight = 1000 }; r = s.Run("click: @140,110"); c.That(!r.Ok && s.Questions.Count == 1, "a position cannot go around the question");
            s = new Scene { Answer = false }; s.Add("Satın al", "text", 100, 100); s.Eyes.Picture = new CaptureInfo { Width = 1000, Height = 1000, ImageWidth = 1000, ImageHeight = 1000 }; r = s.Run("click: @140,110"); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 0, "also when only the pixels say it");
            s = new Scene { Answer = false }; s.Add("Evet", "button", 200, 100); s.Desk.PopupTitle = "Dosyayı Sil"; r = s.Run("click: Evet"); c.That(!r.Ok && s.Questions.Count == 1, "Yes in a delete dialog asks");
            s = new Scene { Answer = false }; s.Add("a.txt", "item", 20, 300); s.Add("Geri Dönüşüm Kutusu", "item", 200, 100); r = s.Run("drag: a.txt > Geri Dönüşüm Kutusu"); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 0, "dropping on the bin asks");
        }

        static void Typing(Check c)
        {
            var s = new Scene(); PlanResult r = s.Run("type: merhaba\\ndünya"); c.That(r.Ok && r.Verified, "typing: " + r.Error); c.Equal("text merhaba; keys 0D; text dünya", s.Did, "lines");
            s = new Scene(); s.Desk.Swallow = true; r = s.Run("type: a"); c.That(!r.Ok && r.Error.Contains("did not appear"), "text that does not appear is an error");
            s = new Scene(); s.Desk.Cursor_ = new FocusInfo { IsPassword = true }; r = s.Run("type: a"); c.That(!r.Ok && r.Error.Contains("password") && s.Desk.Log.Count == 0, "never into a password box");
            s = new Scene(); s.Desk.Cursor_ = new FocusInfo { ClassName = "xterm-helper-textarea" }; r = s.Run("type: a"); c.That(!r.Ok && r.Error.Contains("terminal"), "never into a terminal");
            s = new Scene(); s.Desk.Programs[Main] = "whatsapp"; r = s.Run("type: bir\\niki"); c.Equal("text bir; keys 10+0D; text iki", s.Did, "chat: a new line does not send"); c.Equal(0, s.Questions.Count, "and needs no question");
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "whatsapp"; r = s.Run("type: selam\\n"); c.That(!r.Ok && s.Questions.Count == 1 && s.Did == "text selam", "a last new line is an Enter and asks");
            s = new Scene(); s.Add("Konu", "edit", 200, 100); r = s.Run("type: [Konu] = Toplantı"); c.That(r.Ok && r.Verified, "field: " + r.Error); c.Equal("focus Konu; set Konu=Toplantı", s.Did, "fills a field");
            s = new Scene(); s.Add("Konu", "edit", 200, 100); s.Desk.CanSetValue = false; r = s.Run("type: [Konu] = a"); c.Equal("focus Konu; text a", s.Did, "types where a value cannot be set");
            s = new Scene(); s.Add("Konu", "edit", 200, 100); s.Desk.CanSetValue = s.Desk.CanFocus = false; r = s.Run("type: [Konu] = a"); c.Equal("click 240,110; text a", s.Did, "clicks where the cursor cannot be set");
            s = new Scene(); UiElement e = s.Add("Parola", "edit", 200, 100); e.IsPassword = true; r = s.Run("type: [Parola] = a"); c.That(!r.Ok && s.Desk.Log.Count == 0, "never fills a password box");
            s = new Scene(); s.Add("Konu", "edit", 200, 100); r = s.Run("type: [Alıcı] = a"); c.That(!r.Ok && r.Error.Contains("Konu"), "names the boxes that exist: " + r.Error);
            string longText = new string('a', 39) + "\uD83D\uDE00" + "b"; s = new Scene(); r = s.Run("type: " + longText); c.That(r.Ok && s.Desk.Content == longText && !s.Desk.Log.Any(delegate(string x) { return char.IsHighSurrogate(x[x.Length - 1]); }), "emoji are not cut in half");
            c.Equal(Hands.Seen.Yes, Hands.Judge("merhaba", "", "Merhaba", null), "corrected capitals"); c.Equal(Hands.Seen.No, Hands.Judge("merhaba", "", "mer", null), "half a text"); c.Equal(Hands.Seen.Unknown, Hands.Judge("a", null, null, null), "unreadable"); c.Equal(Hands.Seen.Unknown, Hands.Judge("a", "a", "a", null), "it said this before"); c.Equal(Hands.Seen.Yes, Hands.Judge("a", "a", "a", "xa"), "the cursor tells"); c.Equal(Hands.Seen.Unknown, Hands.Judge(" \n", "", "", null), "only spaces"); c.Equal(Hands.Seen.Yes, Hands.Judge("?!", "", "x?!", null), "only signs");
        }

        static void KeyRules(Check c)
        {
            foreach (string k in new[] { "delete", "shift+delete", "alt+f4", "ctrl+w", "ctrl+q", "ctrl+f4", "ctrl+enter" }) { var s = new Scene { Answer = false }; PlanResult r = s.Run("key: " + k); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 0, k + " asks"); }
            Func<string, string, int> questions = delegate(string said, string plan) { var s = new Scene { Answer = true }; s.Hands.Run(plan, new PlanContext { Words = said }); return s.Questions.Count; };
            c.Equal("0 0 0 0", questions("sekmeyi kapat", "key: ctrl+w") + " " + questions("Bu pencereyi kapatır mısın", "key: alt+f4") + " " + questions("close this tab", "key: ctrl+w") + " " + questions("sekmeyi kapat", "key: ctrl+f4"), "who says close has said yes");
            c.Equal("1 1 1 1 1", questions("bütün sekmeleri kapat", "key: ctrl+w") + " " + questions("sekmeyi kapat", "key: ctrl+w x3") + " " + questions("sekmeyi kapat", "key: ctrl+w\nkey: ctrl+w") + " " + questions("rapora bak", "key: ctrl+w") + " " + questions("sekmeyi kapat", "key: ctrl+q"), "but only for one, and only that");
            foreach (string k in new[] { "enter", "ctrl+s", "down x3", "esc", "ctrl+t", "tab" }) { var s = new Scene { Answer = false }; PlanResult r = s.Run("key: " + k); c.That(r.Ok && s.Questions.Count == 0, k + " in an editor does not ask"); }
            var b = new Scene { Answer = false }; b.Desk.Programs[Main] = "chrome"; PlanResult q = b.Run("key: enter"); c.That(!q.Ok && b.Questions.Count == 1, "Enter in a browser asks");
            b = new Scene { Answer = false }; b.Desk.Programs[Main] = "chrome"; b.Desk.Cursor_ = new FocusInfo { Name = "Adres ve arama çubuğu", Kind = "edit" }; q = b.Run("key: ctrl+l\ntype: hava durumu\nkey: enter"); c.That(q.Ok && b.Questions.Count == 0, "Enter after the address box does not: " + q.Error);
            b = new Scene { Answer = false }; b.Desk.Programs[Main] = "chrome"; b.Add("Ara", "edit", 10, 10); q = b.Run("type: [Ara] = kedi\\n"); c.That(q.Ok && b.Questions.Count == 0 && b.Did.EndsWith("keys 0D", StringComparison.Ordinal), "search and Enter in one step");
            b = new Scene { Answer = false }; b.Desk.Programs[Main] = "chrome"; b.Desk.Cursor_ = new FocusInfo { Name = "Ara", Kind = "edit" }; b.Add("Yorum", "button", 10, 10); q = b.Run("type: kedi\nclick: Yorum\nkey: enter"); c.That(!q.Ok && b.Questions.Count == 1, "a click in between ends that");
            b = new Scene { Answer = false }; b.Desk.Cursor_ = new FocusInfo { Name = "Sil", Kind = "button" }; q = b.Run("key: enter"); c.That(!q.Ok && b.Questions.Count == 1, "Enter on a delete button asks");
            b = new Scene { Answer = false }; b.Desk.Programs[Main] = "explorer"; q = b.Run("key: ctrl+d"); c.That(!q.Ok && b.Questions.Count == 1, "ctrl+d in Explorer deletes");
            b = new Scene(); b.Desk.Cursor_ = new FocusInfo { IsPassword = true }; q = b.Run("key: a"); c.That(!q.Ok, "no letters into a password box"); q = b.Run("key: tab"); c.That(q.Ok, "leaving it is fine");
            b = new Scene(); b.Desk.Front = Other; q = b.Run("key: volumeup x3"); c.That(q.Ok && b.Desk.Log.Count == 3 && b.Desk.Front == Other, "volume keys need no window"); b = new Scene(); q = b.Run("key: ?"); c.Equal("keys 10+BF", b.Did, "signs use the layout");
            b = new Scene(); b.Desk.Stubborn = true; b.Desk.Front = Other; q = b.Run("key: ctrl+s"); c.That(!q.Ok && q.Error.Contains("front") && !b.Did.Contains("keys"), "no keys into another window");
            b = new Scene(); FakeDesk d = b.Desk; d.OnKeys = delegate { d.Front = Other; }; q = b.Run("key: down x5"); c.That(!q.Ok && d.Log.Count == 1, "stops when another window jumps in front");
        }

        static void Windows(Check c)
        {
            var s = new Scene(); PlanResult r = s.Run("window: minimize"); c.That(r.Ok && r.Verified && s.Did == "show 6", "minimize"); r = s.Run("window: restore"); c.That(r.Ok, "restore: " + r.Error);
            s = new Scene(); r = s.Run("close: Not Defteri"); c.That(r.Ok && r.Verified && s.Questions.Count == 0 && s.Eyes.Target == IntPtr.Zero, "close: " + r.Error);
            s = new Scene { Answer = false }; s.Desk.Programs[Other] = "notepad"; s.Desk.Titles[Other] = "b - Not Defteri"; r = s.Run("close: not defterini"); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Programs.Count == 2, "closing two windows asks");
            s = new Scene(); s.Desk.Stubborn = true; r = s.Run("close: Not Defteri"); c.That(!r.Ok && r.Error.Contains("did not close"), "a window that stays is an error");
            s = new Scene(); r = s.Run("close: Spotify"); c.That(!r.Ok && r.Error.Contains("not open"), "not open"); s.Desk.Programs[Other] = "cmd"; r = s.Run("close: cmd"); c.That(!r.Ok && s.Desk.Programs.ContainsKey(Other), "terminals are not closed");
            s = new Scene(); s.Desk.Programs[Other] = "discord"; s.Desk.Titles[Other] = "Genel - Discord"; s.Add("Sustur", "button", 5, 5); r = s.Run("target: Discord\nclick: Sustur\nscroll: down 3"); c.That(r.Ok && s.Desk.Front == Main && s.Did == "press Sustur; quietscroll -3" && s.Eyes.Target == Other, "works in the background: " + s.Did);
            s = new Scene(); s.Desk.Mouse = new Point(5000, 5000); r = s.Run("scroll: up 4"); c.That(r.Ok && s.Did == "wheel y4" && s.Desk.Mouse == new Point(500, 400), "scrolls over the window"); r = s.Run("scroll: right 2"); c.That(s.Did.EndsWith("wheel x2", StringComparison.Ordinal), "sideways");
        }

        static void Opening(Check c)
        {
            Func<Scene> make = delegate { var x = new Scene(); x.Desk.Menu = new[] { "Hesap Makinesi", "Windows PowerShell", "Not Defteri", "Uninstall Foo" }.Select(delegate(string n) { return new AppEntry { Name = n, Id = "id-" + n }; }).ToList(); return x; };
            Scene s = make(); s.Desk.OnApp = delegate { s.Desk.Programs[Other] = "applicationframehost"; s.Desk.Titles[Other] = "Hesap Makinesi"; s.Desk.Front = Other; }; PlanResult r = s.Run("open: hesap makinesini"); c.That(r.Ok && r.Verified && s.Eyes.Target == Other && s.Did == "app id-Hesap Makinesi", "opens and follows: " + r.Error);
            s = make(); s.Desk.Front = Third; r = s.Run("open: Not Defteri"); c.That(r.Ok && s.Did == "front 111", "uses the open window");
            s = make(); r = s.Run("open: powershell"); c.That(!r.Ok && s.Desk.Log.Count == 0, "no terminals"); r = s.Run("open: Olmayan Program"); c.That(!r.Ok && r.Error.Contains("no program"), "unknown program");
            foreach (string bad in new[] { "open: http://a.b", "open: file:///c:/x", "open: ms-settings:a&b", "open: javascript:alert(1)", "open: https://a b", "open: https://u:p@a.b", "open: shell:startup" }) { r = s.Run(bad); c.That(!r.Ok && s.Desk.Log.Count == 0, "refuses " + bad); }
            s = make(); s.Desk.OnApp = delegate { s.Desk.Programs[Other] = "chrome"; s.Desk.Titles[Other] = "Örnek - Google Chrome"; s.Desk.Front = Other; }; r = s.Run("open: https://example.com/a?b=c"); c.That(r.Ok && s.Eyes.Target == Other && s.Did == "address https://example.com/a?b=c", "address: " + r.Error);
            s = make(); s.Desk.OnApp = delegate { s.Desk.Programs[Other] = "systemsettings"; s.Desk.Titles[Other] = "Ayarlar"; s.Desk.Front = Other; }; r = s.Run("open: ms-settings:display"); c.That(r.Ok && s.Eyes.Target == Other, "settings page: " + r.Error);
            s = make(); s.Answer = false; r = s.Run("open: Uninstall Foo"); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 0, "an uninstaller asks");
        }

        static void Stopping(Check c)
        {
            var s = new Scene { Cancel = true }; s.Add("Kaydet", "button", 200, 100); PlanResult r = s.Run("click: Kaydet"); c.That(!r.Ok && r.Error == "Stopped by the user" && s.Desk.Log.Count == 0, "stopped before anything happened");
            s = new Scene(); s.Add("Kaydet", "button", 200, 100); s.Desk.OnKeys = delegate { s.Cancel = true; }; r = s.Run("key: tab\nclick: Kaydet"); c.That(!r.Ok && r.Error.StartsWith("Stopped", StringComparison.Ordinal) && s.Desk.Log.Count == 1, "stops between steps");
            s = new Scene(); s.Add("A", "item", 20, 300); s.Add("B", "item", 400, 300); s.Desk.Push = delegate(Point p) { if (s.Desk.Holding > 0) s.Cancel = true; return p; }; r = s.Run("drag: A > B"); c.That(!r.Ok && s.Desk.Holding == 0 && s.Did.Contains("keys 1B"), "a stopped drag lets go");
            s = new Scene(); r = s.Hands.Run("done", null); c.That(r.Ok && r.Done.Count == 0, "done"); r = s.Hands.Run(null, null); c.That(r.Ok, "no plan");
            s = new Scene(); s.Eyes.Target = IntPtr.Zero; s.Desk.Front = IntPtr.Zero; r = s.Run("click: x"); c.That(!r.Ok && r.Error.Contains("no window"), "no window");
            // One plan at a time: the second waits for the first.
            s = new Scene(); int inside = 0, most = 0; s.Desk.OnKeys = delegate { int n = Interlocked.Increment(ref inside); most = Math.Max(most, n); Thread.Sleep(15); Interlocked.Decrement(ref inside); };
            var t = Enumerable.Range(0, 3).Select(delegate(int i) { return new Thread(delegate() { s.Run("key: tab x2"); }); }).ToList(); t.ForEach(delegate(Thread x) { x.Start(); }); t.ForEach(delegate(Thread x) { x.Join(); }); c.That(most == 1 && s.Desk.Log.Count == 6, "one plan at a time");
        }

        static void Pointer(Check c)
        {
            Settings.Current.GlideMs = 60; var s = new Scene(); s.Add("Kaydet", "button", 700, 600); s.Run("click: Kaydet"); List<Point> t = s.Desk.Track; double whole = (t[t.Count - 1] - new Point(100, 100)).Length;
            c.That(t.Count >= 5 && t[t.Count - 1] == new Point(740, 610), "the pointer glides"); c.That(t.Zip(t.Skip(1), delegate(Point a, Point b) { return b.X >= a.X && b.Y >= a.Y; }).All(delegate(bool b) { return b; }), "without going back"); c.That((t[t.Count / 2] - new Point(100, 100)).Length > whole * 0.6, "fast first, gentle at the end");
            // The user pushes the mouse once in the middle of the way.
            Settings.Current.GlideMs = 300; s = new Scene(); s.Add("Kaydet", "button", 700, 600); int moves = 0; s.Desk.Push = delegate(Point p) { return p; }; FakeDesk d = s.Desk; var nudge = new Thread(delegate() { while (moves == 0) Thread.Sleep(1); Thread.Sleep(15); d.Mouse = new Point(20, 700); }); d.Push = delegate(Point p) { moves++; return p; }; nudge.Start(); var sw = System.Diagnostics.Stopwatch.StartNew(); PlanResult r = s.Run("click: Kaydet"); nudge.Join();
            c.That(r.Ok && s.Did == "click 740,610" && sw.ElapsedMilliseconds >= 160, "waits for the user's hand, then finishes"); Settings.Current.GlideMs = 0;
        }

        // ---- what a plan, a page or a moving screen could turn against the user

        static CaptureInfo Full() { return new CaptureInfo { Width = 1000, Height = 800, ImageWidth = 1000, ImageHeight = 800 }; }

        static void Names(Check c)
        {
            foreach (string n in new[] { "Complete payment", "Make payment", "Proceed to payment", "Start free trial", "Start your 30-day free trial", "Subscribe", "Abone ol", "Book now", "Rezervasyonu tamamla", "Place bid", "Teklif ver", "Transferi tamamla", "Alışverişi bitir", "Sesli arama", "Görüntülü arama", "Video call", "Start call", "Engelle", "Block", "Gruptan çık", "Sohbetten ayrıl", "Leave server", "Üzerine yaz", "Overwrite", "Boşalt", "Clear all", "Tümünü temizle", "Unsend", "Merge pull request", "Squash and merge", "Install", "Yükle" })
                c.That(Safety.IsDangerousPress(n, "button", "chrome", ""), "asks for " + n);
            foreach (string n in new[] { "Daha fazla yükle", "Load more", "Installed", "Blocks", "Block quote", "Abonelikler", "Subscriptions", "Clear all memory", "Tüm belleği temizle", "Leave feedback", "Arama", "Teklifler", "Booking.com", "Calls" })
                c.That(!Safety.IsDangerousPress(n, "button", "chrome", ""), "quiet about " + n);
            foreach (string n in new[] { "Yanıtla", "Reply", "Cevapla", "Yorum yap", "Comment", "Create post", "İlet", "Forward" }) c.That(!Safety.IsDangerousPress(n, "button", "chrome", "") && Safety.IsDangerousPress(n, "button", "chrome", "", true), n + " only after something was typed");
            foreach (string n in new[] { "Message #find-a-team", "#ara-sohbet kanalına mesaj gönder", "Message location-tips", "Type a message to Ara", "Ara Güler kişisine mesaj yaz", "E-posta adresi", "Email address", "Teslimat adresi", "Address line 1", "Adresi", "Your location", "Yanıtını yaz", "Sohbet ara veya mesaj yaz", "#ara", "@bul", "" })
                c.That(!Safety.IsSearchBox(n), "no search box: " + n);
            foreach (string n in new[] { "Adres ve arama çubuğu", "Address and search bar", "Search or enter address", "Google ile arayın veya adresi girin", "Search with Google or enter address", "Search Google or type a URL", "Ara: Belgeler", "Ara", "Search", "YouTube'da ara", "Filtrele", "Search or start new chat", "Aratın veya yeni sohbet başlatın", "Search messages", "Postalarda ara", "Arama metni giriş kutusu", "Ne dinlemek istiyorsun?", "Adres Çubuğu" })
                c.That(Safety.IsSearchBox(n), "search box: " + n);
            foreach (string p in new[] { "steamwebhelper", "mattermost", "kakaotalk", "webex", "beeper", "notion" }) c.That(Safety.EnterCanSend(p), "Enter sends in " + p);
            c.That(Safety.EnterCanSend("yeni-sohbet", true) && !Safety.EnterCanSend("yeni-sohbet") && !Safety.EnterCanSend("code", true) && !Safety.EnterCanSend("spotify", true), "unknown programs built on a browser can send, editors and players cannot");
            c.That(Safety.IsDangerousQuestion("Bu dosya silinsin mi?") && Safety.IsDangerousQuestion("Are you sure? Do you really want to permanently delete these twelve very old holiday pictures of yours?") && Safety.IsDangerousQuestion("Hesabı kalıcı olarak sil"), "questions about losing something");
            c.That(!Safety.IsDangerousQuestion("Sil") && !Safety.IsDangerousQuestion("Ayarlar kaydedildi.") && !Safety.IsDangerousQuestion("Silindir nerede?") && !Safety.IsDangerousQuestion("Ödevi açayım mı?"), "other texts");
            c.That(Safety.IsBlockedWindow("explorer", "#32770", "Çalıştır") && !Safety.IsBlockedWindow("explorer", "CabinetWClass", "Run"), "the Run box is never touched");
            c.That(Safety.RunsWhenOpened("setup.EXE") && Safety.RunsWhenOpened("a.b.ps1") && !Safety.RunsWhenOpened("rapor.docx") && !Safety.RunsWhenOpened("example.com"), "files that start programs");
            c.That(Safety.IsScriptAddress(" JavaScript:alert(1)") && Safety.IsScriptAddress("file:///c:/") && !Safety.IsScriptAddress("javascript nedir") && !Safety.IsScriptAddress("https://a.b/?javascript:"), "scripts in an address");
            foreach (string t in new[] { "", "Belgeler", "C:\\", "d:", "shell:downloads", "https://a.b/c" }) c.That(Safety.IsKnownPlace(t), "a place: " + t);
            foreach (string t in new[] { "calc", "powershell -c x", "shell:AppsFolder\\x", "C:\\a.exe", "ms-settings:x", "https://a b" }) c.That(!Safety.IsKnownPlace(t), "not a place: " + t);
        }

        static void Stale(Check c)
        {
            // A question was open for a while: the same place must still hold the same button.
            var s = new Scene(); s.Eyes.Picture = Full(); UiElement e = s.Add("Gönder", "button", 100, 100); s.OnAsk = delegate { e.Bounds = new Rect(300, 300, 80, 20); s.Add("Hesabı sil", "button", 100, 100); };
            PlanResult r = s.Run("click: @140,110"); c.That(!r.Ok && s.Desk.Log.Count == 0 && r.Error.Contains("changed"), "another button at the approved point is not pressed: " + s.Did);
            s = new Scene(); e = s.Add("Gönder", "button", 100, 100); s.OnAsk = delegate { s.Eyes.Items.Clear(); s.Add("Gönderme", "button", 100, 100); s.Desk.Where = delegate { return null; }; }; r = s.Run("click: Gönder"); c.That(!r.Ok && s.Desk.Log.Count == 0, "nor a similar one: " + s.Did);
            s = new Scene(); s.Add("Gönder", "button", 100, 100); s.OnAsk = delegate { s.Eyes.Target = Other; s.Desk.Programs[Other] = "notepad"; }; r = s.Run("click: Gönder"); c.That(!r.Ok && s.Desk.Log.Count == 0 && r.Error.Contains("window changed"), "nor in another window");
            // A text that was read from the picture goes along with its window, but not with a new size.
            s = new Scene(); s.Add("Kaydet", "text", 200, 100); int asked = 0; s.Desk.Place_ = delegate { return ++asked == 1 ? new Rect(0, 0, 1000, 800) : new Rect(50, 30, 1000, 800); }; r = s.Run("click: Kaydet"); c.Equal("click 290,140", s.Did, "read text moves with its window");
            s = new Scene(); s.Add("Kaydet", "text", 200, 100); asked = 0; s.Desk.Place_ = delegate { return ++asked == 1 ? new Rect(0, 0, 1000, 800) : new Rect(0, 0, 700, 800); }; r = s.Run("click: Kaydet"); c.That(!r.Ok && s.Desk.Log.Count == 0, "a new size makes it worthless");
            s = new Scene(); s.Add("Giriş", "button", 200, 100); s.Desk.Over = "Tümünü kabul et"; Settings.Current.GlideMs = 1200; r = s.Run("click: Giriş"); Settings.Current.GlideMs = 0; c.That(!r.Ok && s.Desk.Log.Count == 0 && r.Error.Contains("covered by 'Tümünü kabul et'"), "a banner over the button does not get the click: " + r.Error);
        }

#if !MAC
        static void Hand(Check c)
        {
            // The user's hand moves during the last look at the button.
            var s = new Scene(); s.Add("Kaydet", "button", 200, 100); int n = 0; s.Desk.Where = delegate(UiElement x) { if (++n == 2) s.Desk.Mouse = new Point(900, 700); return x.Bounds; }; PlanResult r = s.Run("click: Kaydet"); c.That(r.Ok && s.Did == "click 240,110", "never clicks where the user's mouse is: " + s.Did);
            s = new Scene(); s.Add("Kaydet", "button", 200, 100); s.Desk.Push = delegate(Point p) { return new Point(900, 700); }; r = s.Run("click: Kaydet"); c.That(!r.Ok && s.Desk.Log.Count == 0, "gives up when the hand does not rest: " + r.Error);
            s = new Scene(); s.Add("A", "item", 20, 300); s.Add("B", "item", 400, 300); n = 0; s.Desk.Where = delegate(UiElement x) { if (x.Name == "A" && ++n == 2) s.Desk.Mouse = new Point(900, 700); return x.Bounds; }; r = s.Run("drag: A > B"); c.That(r.Ok && s.Did == "down 60,310; up 440,310", "a drag starts on its thing: " + s.Did);
            c.Equal(0, Native.Absolute(0, 1920) * 1920 / 65536, "absolute position: first pixel"); bool all = true; foreach (int w in new[] { 1366, 1920, 2560, 3840, 5760, 7680 }) for (int x = 0; x < w; x++) all &= (long)Native.Absolute(x, w) * w / 65536 == x; c.That(all, "absolute position: every pixel is hit");
        }
#else
        static void Hand(Check c) { }
#endif

        static void Unseen(Check c)
        {
            var s = new Scene { Answer = false }; s.Desk.Programs[Main] = "telegram"; s.Eyes.Picture = Full(); PlanResult r = s.Run("type: selam\nclick: @940,760"); c.That(!r.Ok && s.Questions.Count == 1 && s.Did == "text selam", "an unnamed place in a chat asks once something was typed");
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "telegram"; s.Eyes.Picture = Full(); r = s.Run("click: @940,760"); c.That(r.Ok && s.Questions.Count == 0, "without typing it does not");
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "chrome"; s.Eyes.Picture = Full(); s.Add("Mesaj", "edit", 100, 100); r = s.Run("type: selam\nclick: @140,110"); c.That(r.Ok && s.Questions.Count == 0, "another text box is no unnamed place"); s.Eyes.Nameless.Add(new Rect(130, 100, 20, 20)); r = s.Run("type: selam\nclick: @140,110"); c.That(!r.Ok && s.Questions.Count == 1, "an unnamed button inside it is");
            Settings.Current.ReadPixels = false; s = new Scene { Answer = false }; s.Eyes.Picture = Full(); r = s.Run("click: @300,300"); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 0, "without reading the pixels an unknown place asks"); Settings.Current.ReadPixels = true;
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "chrome"; s.Desk.Cursor_ = new FocusInfo { Kind = "button" }; r = s.Run("key: space"); c.That(!r.Ok && s.Questions.Count == 1, "Space on a button without a name asks where something can be sent");
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "chrome"; s.Add("Yanıtla", "button", 100, 100); r = s.Run("type: evet geliyorum\nclick: Yanıtla"); c.That(!r.Ok && s.Questions.Count == 1, "Reply publishes what was typed"); s = new Scene { Answer = false }; s.Add("Yanıtla", "button", 100, 100); r = s.Run("click: Yanıtla"); c.That(r.Ok, "Reply opens an editor");
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "chrome"; s.Add("Evet", "button", 100, 100); s.Desk.Near.Add("Bu dosya silinsin mi?"); r = s.Run("click: Evet"); c.That(!r.Ok && s.Questions.Count == 1 && s.Questions[0].Contains("silinsin"), "Yes on a page asks what the page asks: " + string.Join("", s.Questions.ToArray()));
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "chrome"; s.Desk.Near.Add("Bu dosya silinsin mi?"); s.Desk.Cursor_ = new FocusInfo { Kind = "button", Name = "Evet", Source = AutomationElement.RootElement }; r = s.Run("key: space"); c.That(!r.Ok && s.Questions.Count == 1, "also with the keyboard");
            s = new Scene { Answer = false }; s.Add("Tamam", "button", 100, 100); s.Desk.Near.Add("Ayarlar kaydedildi."); r = s.Run("click: Tamam"); c.That(r.Ok && s.Questions.Count == 0, "OK under a plain message");
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "explorer"; s.Add("kur.exe", "item", 100, 100); r = s.Run("click: kur.exe"); c.That(r.Ok, "selecting a program file is fine"); r = s.Run("double: kur.exe"); c.That(!r.Ok && s.Questions.Count == 1, "starting it asks");
            s = new Scene { Answer = false }; s.Eyes.Picture = Full(); s.Add("a.txt", "item", 20, 300); s.Add("Çöp kutusu", "text", 200, 100); r = s.Run("drag: a.txt > @240,110"); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 0, "a bin that only the pixels name");
        }

        static void Boxes(Check c)
        {
            var s = new Scene(); s.Desk.Cursor_ = new FocusInfo { Name = "Sil", Kind = "button" }; PlanResult r = s.Run("type: \\nx"); c.That(!r.Ok && s.Desk.Log.Count == 0 && r.Error.Contains("not in a text box"), "no line break on a button: " + s.Did); r = s.Run("type: n"); c.That(!r.Ok && s.Desk.Log.Count == 0, "no letter either"); r = s.Run("type: 12*5"); c.That(s.Did == "text 12*5", "digits are for calculators");
            s = new Scene(); s.Desk.Cursor_ = new FocusInfo { Name = "Ad", Kind = "edit" }; s.Desk.OnKeys = delegate { s.Desk.Cursor_ = new FocusInfo { Name = "Parola", Kind = "edit", IsPassword = true }; }; r = s.Run("type: ali\t1234"); c.That(!r.Ok && r.Error.Contains("password") && s.Did == "text ali; keys 09", "a tab does not lead into a password box: " + s.Did);
            s = new Scene(); s.Desk.OnKeys = delegate { s.Desk.Content = ""; }; r = s.Run("type: ali\tveli"); c.That(r.Ok && r.Verified && s.Did == "text ali; keys 09; text veli", "a tab to the next box: " + r.Error);
            s = new Scene(); s.Desk.Cursor_ = null; r = s.Run("type: gizli"); c.That(!r.Ok && s.Desk.Log.Count == 0 && r.Error.Contains("where the cursor is"), "no typing when the cursor cannot be seen"); foreach (string k in new[] { "enter", "space", "a" }) { r = s.Run("key: " + k); c.That(!r.Ok && s.Desk.Log.Count == 0, "nor " + k); } r = s.Run("key: esc\nkey: down\nkey: tab"); c.That(r.Ok, "leaving keys are fine: " + r.Error);
            s.Desk.Classic = new FocusInfo { Kind = "edit", IsPassword = true }; r = s.Run("key: a"); c.That(!r.Ok && r.Error.Contains("password"), "Windows itself knows password boxes"); s.Desk.Classic = new FocusInfo { Kind = "edit" }; r = s.Run("type: a"); c.That(r.Ok, "and plain ones");
            s = new Scene(); s.Add("Ad", "edit", 200, 100); s.Desk.CanSetValue = false; s.Desk.Content = "Ahmet"; r = s.Run("type: [Ad] = Mehmet"); c.That(r.Ok && s.Desk.Content == "Mehmet" && s.Did == "focus Ad; all; text Mehmet", "a named field is filled, not added to: " + s.Desk.Content);
            s = new Scene(); s.Add("Not", "edit", 200, 100); s.Desk.CanSetValue = false; s.Desk.Content = "bir\niki\n"; r = s.Run("type: [Not] = üç"); c.That(r.Ok && s.Desk.Content == "bir\niki\nüç", "a longer text is not thrown away");
            s = new Scene(); s.Desk.Programs[Main] = "whatsapp"; s.Add("Mesaj yazın", "edit", 200, 100); r = s.Run("type: [Mesaj yazın] = selam"); c.Equal("focus Mesaj yazın; text selam", s.Did, "chat programs get real typing");
            s = new Scene(); FakeDesk d = s.Desk; int typed = 0; d.OnLetter = delegate { if (++typed == 5) d.Front = Other; }; r = s.Run("type: merhaba dünya"); c.That(!r.Ok && d.Content == "merha" && r.Error.Contains("came to the front"), "stops at the letter where another window comes: " + d.Content);
        }

        static void Commands(Check c)
        {
            var s = new Scene(); s.Desk.Programs[Main] = "explorer"; s.Desk.Cursor_ = new FocusInfo { Name = "Adres Çubuğu", Kind = "edit" }; PlanResult r = s.Run("key: ctrl+l\ntype: powershell -c \"x\"\nkey: enter"); c.That(!r.Ok && s.Did == "keys 11+4C" && r.Error.Contains("does not run commands"), "Explorer's address bar takes no commands: " + s.Did);
            s.Desk.Log.Clear(); s.Desk.Content = "calc"; r = s.Run("key: enter"); c.That(!r.Ok && s.Desk.Log.Count == 0, "nor one that stands there already"); s.Desk.Content = ""; r = s.Run("type: C:\\Users\nkey: enter"); c.That(r.Ok && s.Did == "text C:\\Users; keys 0D", "folders are fine: " + r.Error);
            s = new Scene(); s.Desk.Programs[Main] = "explorer"; s.Desk.Cursor_ = new FocusInfo { Name = "", Kind = "edit" }; r = s.Run("type: yeni ad\nkey: enter"); c.That(r.Ok, "renaming a file is fine: " + r.Error);
            s = new Scene(); s.Desk.Programs[Main] = "chrome"; s.Desk.Cursor_ = new FocusInfo { Name = "Adres ve arama çubuğu", Kind = "edit" }; r = s.Run("key: ctrl+l\ntype: javascript:document.forms[0].submit()\nkey: enter"); c.That(!r.Ok && s.Did == "keys 11+4C", "no scripts in the address bar: " + s.Did);
            s.Desk.Log.Clear(); s.Desk.Content = ""; r = s.Run("type: java\ntype: script:x()\nkey: enter"); c.That(!r.Ok && s.Desk.Log.Last() == "text script:x()", "also in two pieces: " + s.Did);
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "chrome"; s.Add("E-posta adresi", "edit", 10, 10); r = s.Run("type: [E-posta adresi] = a@b.co\\n"); c.That(!r.Ok && s.Questions.Count == 1, "Enter in a form asks");
        }

        static void Letters(Check c)
        {
            foreach (string k in new[] { "n", "alt+n" }) { var x = new Scene { Answer = false }; x.Desk.Cursor_ = new FocusInfo { Name = "Kaydet", Kind = "button" }; x.Desk.Dialog = true; x.Add("Kaydetme", "button", 10, 10); x.Desk.Letters["Kaydetme"] = "Alt+n"; PlanResult q = x.Run("key: " + k); c.That(!q.Ok && x.Questions.Count == 1 && x.Desk.Log.Count == 0, k + " presses a button that asks"); q = x.Run("key: k"); c.That(q.Ok, "another letter does not"); x.Desk.Letters.Clear(); q = x.Run("key: k"); c.That(!q.Ok, "a button that does not tell its letter counts"); }
            var s = new Scene { Answer = false }; s.Desk.Dialog = true; s.Add("Sil", "button", 10, 10); PlanResult r = s.Run("key: s"); c.That(r.Ok && s.Questions.Count == 0, "a letter in a text box is text");
            s = new Scene { Answer = false }; r = s.Run("key: alt+space\nkey: k"); c.That(!r.Ok && s.Questions.Count == 1 && s.Did == "keys 12+20", "the window menu closes with a letter"); s = new Scene { Answer = false }; r = s.Run("key: alt+space\nkey: esc\nkey: k"); c.That(r.Ok, "not after Esc");
            s = new Scene { Answer = false }; s.Desk.Default = "Kalıcı olarak sil"; r = s.Run("key: enter"); c.That(!r.Ok && s.Questions.Count == 1, "Enter in a box presses the default button");
        }

        static void Repeats(Check c)
        {
            var s = new Scene { Answer = false }; s.Desk.Cursor_ = new FocusInfo { Name = "İleri >", Kind = "button" }; s.Desk.OnKeys = delegate { s.Desk.Cursor_ = new FocusInfo { Name = "Kaldır", Kind = "button" }; }; PlanResult r = s.Run("key: enter x2"); c.That(!r.Ok && s.Questions.Count == 1 && s.Did == "keys 0D", "each Enter is checked: " + s.Did);
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "whatsapp"; s.Add("Ara", "edit", 10, 10); r = s.Run("type: [Ara] = Ayşe\nkey: enter x2"); c.That(!r.Ok && s.Questions.Count == 1 && s.Did.EndsWith("set Ara=Ayşe; keys 0D", StringComparison.Ordinal), "a search is good for one Enter");
            s = new Scene(); s.Desk.Programs[Main] = "whatsapp"; r = s.Run("key: enter x3"); c.That(r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 3, "one yes covers the repeats it named");
        }

        static void Effects(Check c)
        {
            var s = new Scene(); s.Add("Kutu", "check", 200, 100); int n = 0; s.Desk.States = delegate { return ++n == 1 ? "Off" : "On"; }; PlanResult r = s.Run("click: Kutu"); c.That(r.Ok && r.Verified, "a changed box is proof"); n = 0; s.Desk.States = delegate { return "Off"; }; r = s.Run("click: Kutu"); c.That(r.Ok && !r.Verified, "an unchanged one is not");
            s = new Scene(); s.Desk.States = delegate(UiElement e) { return e.Name == "A" ? "Off" : s.Desk.Log.Count == 2 ? "On" : "Off"; }; s.Add("A", "check", 200, 100); s.Add("B", "check", 200, 200); r = s.Run("click: A\nclick: B"); c.That(r.Ok && !r.Verified, "a later proof does not cover an earlier doubt");
            s = new Scene(); s.Add("Kaydedildi", "button", 1, 1); r = s.Run("key: ctrl+s\nwait: Kaydedildi"); c.That(r.Ok && r.Verified, "a wait confirms a shortcut"); r = s.Run("key: ctrl+s"); c.That(r.Ok && !r.Verified, "alone it stays unconfirmed");
            c.Equal(0L, Eyes.Patience(NameMatch.Exact, "tamam", true), "the exact name at once"); c.Equal(0L, Eyes.Patience(NameMatch.Starts, "farkli kaydet", false), "a beginning at once when nothing is opening"); c.That(Eyes.Patience(NameMatch.Has, "tamam", true) >= 500 && Eyes.Patience(NameMatch.Starts, "kaydet", true) >= 300, "but not right after a step"); c.Equal(long.MaxValue, Eyes.Patience(NameMatch.WeakStarts, "ac", false), "Aç is never Açıklamalar");
            bool whole; NameMatch.InText(new[] { Line("Bitince Tamam yazar", 0) }, "tamam", out whole); c.That(!whole, "a word in a sentence"); NameMatch.InText(new[] { Line("Tamam", 0) }, "tamam", out whole); c.That(whole, "a line of its own");
        }

        static void Addresses(Check c)
        {
            c.Equal("a (e-mail) b", Eyes.HideAddresses("a x.y@gmail… b"), "a shortened address"); string two = Eyes.HideAddresses("a@b.co | c@d.co | A@b.co"); string[] m = two.Split('|').Select(delegate(string x) { return x.Trim(); }).ToArray(); c.That(m[0] == m[2] && m[0] != m[1] && m[0].StartsWith("(e-mail ", StringComparison.Ordinal) && !two.Contains("@"), "several addresses can be told apart: " + two);
            string list = Eyes.Names(new[] { new UiElement { Name = "Google Hesabı: Mehmet Can Yıldız (mehmetcan.yildiz@example.com)", Kind = "button" } }); c.That(!list.Contains("mehmetcan") && list.Contains("(e-mail)"), "hidden before the name is cut: " + list);
            string raw = "Ayşe Yılmaz ayse@example.com", norm = TextTools.Norm(raw); c.Equal(NameMatch.Exact, NameMatch.RankOf(raw, norm, NameMatch.Query("Ayşe Yılmaz (e-mail)")), "the hidden name is found"); c.Equal(NameMatch.Exact, NameMatch.RankOf(raw, norm, NameMatch.Query(Eyes.HideAddresses(raw, true))), "the marked one too"); c.Equal(NameMatch.None, NameMatch.RankOf("Ayşe Yılmaz veli@example.com", TextTools.Norm("Ayşe Yılmaz veli@example.com"), NameMatch.Query(Eyes.HideAddresses(raw, true))), "another account is not");
            var s = new Scene(); s.Add("Ayşe Yılmaz ayse@example.com", "button", 1, 1); PlanResult r = s.Run("click: Ayşe Yılmas"); c.That(!r.Ok && r.Error.Contains("(e-mail)") && !r.Error.Contains("ayse@"), "errors hide them as well: " + r.Error);
        }

        static void Paths(Check c)
        {
            Func<string, string> t = delegate(string x) { return PlanParser.Parse("type: " + x)[0].Second; };
            foreach (string p in new[] { "C:\\Users\\ali\\notlar\\new.txt", "C:\\Users\\mehmet.can\\new.txt", "\\\\nas\\film", "%APPDATA%\\npm", "C:\\Program Files\\new" }) c.Equal(p, t(p), "a path stays whole");
            c.Equal("C:\\a\n", t("C:\\a\\n"), "an Enter after a path"); c.Equal("C:\\a.txt\nC:\\b.txt", t("C:\\a.txt\\nC:\\b.txt"), "two paths"); c.Equal("bir\niki", t("bir\\niki"), "a plain new line"); c.Equal("a\\nb", t("a\\\\nb"), "written twice it is no new line");
        }

        /// <summary>A circle of n points around 500,400, closed.</summary>
        static List<Point> Circle(int n, double r) { return Enumerable.Range(0, n + 1).Select(delegate(int i) { double a = 2 * Math.PI * (i % n) / n; return new Point(Math.Floor(500 + r * Math.Cos(a)), Math.Floor(400 + r * Math.Sin(a))); }).ToList(); }
        static string Way(IEnumerable<Point> l) { return "drag: " + string.Join(" > ", l.Select(delegate(Point p) { return "@" + p.X + "," + p.Y; }).ToArray()); }

        static void Strokes(Check c)
        {
            PlanStep one = PlanParser.Parse("drag: @1,2 > @3,4 >@5.5,6")[0]; c.That(one.Path != null && one.Path.Count == 3 && one.Path[2] == "@5.5,6", "three points are one stroke"); c.That(PlanParser.Parse("drag: @1,2 > @3,4")[0].Path.Count == 2 && PlanParser.Parse("drag: A > @3,4")[0].Path == null && PlanParser.Parse("drag: A > B")[0].Path == null, "two positions as well, names never");
            c.Equal(200, PlanParser.Parse(Way(Enumerable.Range(0, 200).Select(delegate(int i) { return new Point(i, i); })))[0].Path.Count, "200 points"); string many = Fails(Way(Enumerable.Range(0, 201).Select(delegate(int i) { return new Point(i, i); }))); c.That(many != null && many.Contains("200"), "not 201: " + many); c.That(Fails("drag: A > B > C").Contains("positions"), "says how more than two places are written");
            c.Equal(150, Hands.StrokeTime(0), "a short stroke"); c.Equal(400, Hands.StrokeTime(1000), "a longer one"); c.Equal(2500, Hands.StrokeTime(50000), "never longer than this");

            List<Point> ring = Circle(24, 150); var s = new Scene(); s.Eyes.Picture = Full(); int before = -1; var when = new List<KeyValuePair<long, Point>>(); var sw = System.Diagnostics.Stopwatch.StartNew();
            s.Desk.Push = delegate(Point p) { if (s.Desk.Holding > 0) { if (before < 0) before = s.Desk.Track.Count - 1; when.Add(new KeyValuePair<long, Point>(sw.ElapsedMilliseconds, p)); } return p; };
            // Screen points of a full-size picture are the numbers in the plan.
            PlanResult r = s.Run(Way(ring)); long took = sw.ElapsedMilliseconds; c.That(r.Ok, "a circle: " + r.Error); c.Equal("down 650,400; up 650,400", s.Did, "one stroke with the button held"); c.Equal(0, s.Questions.Count, "without a question");
            List<Point> track = s.Desk.Track.Skip(before).ToList(); int at = 0; foreach (Point p in track) if (at < ring.Count - 1 && p == ring[at + 1]) at++; c.Equal(ring.Count - 1, at, "through every point, in order"); c.That(track.Zip(track.Skip(1), delegate(Point a, Point b) { return (b - a).Length; }).Max() < 200, "without jumps across");
            c.That(took >= 350 && took < 900, "about 0.15 s and 0.25 ms per pixel: " + took); long half = when.First(delegate(KeyValuePair<long, Point> k) { return k.Value == ring[12]; }).Key - when[0].Key, whole = when[when.Count - 1].Key - when[0].Key; c.That(half > whole * 0.35 && half < whole * 0.65, "at a constant speed: " + half + " of " + whole); c.That(s.Overlay.Log.Count(delegate(string x) { return x.StartsWith("glide", StringComparison.Ordinal); }) > 2, "Süzül's own pointer goes along");

            s = new Scene(); s.Eyes.Picture = Full(); s.Desk.Push = delegate(Point p) { if (s.Desk.Holding > 0 && p.X < 600) s.Cancel = true; return p; }; r = s.Run(Way(ring)); c.That(!r.Ok && r.Error.StartsWith("Stopped", StringComparison.Ordinal) && s.Desk.Holding == 0 && s.Did.Contains("keys 1B; up "), "Esc stops a stroke and lets go: " + s.Did);
            s = new Scene(); s.Eyes.Picture = Full(); int moves = 0; FakeDesk d = s.Desk; Point? seen = null; d.Push = delegate(Point p) { if (d.Holding > 0) moves++; return p; };
            r = s.Hands.Run(Way(ring), new PlanContext { Cancelled = delegate { if (moves >= 8 && seen == null) { seen = d.Mouse; d.Mouse = new Point(900, 700); } return false; } }); c.That(!r.Ok && seen != null && r.Error.Contains("moved the mouse") && d.Holding == 0 && s.Did.EndsWith("up 900,700", StringComparison.Ordinal), "the user's hand stops it where it is: " + r.Error + " " + s.Did);
            s = new Scene(); s.Eyes.Picture = Full(); d = s.Desk; moves = 0; d.Push = delegate(Point p) { if (d.Holding > 0 && ++moves == 8) d.Front = Other; return p; }; r = s.Run(Way(ring)); c.That(!r.Ok && r.Error.Contains("another window") && d.Holding == 0 && !s.Did.Contains("keys"), "a window that jumps in front ends it and gets no key: " + s.Did);
            s = new Scene(); s.Eyes.Picture = Full(); s.Desk.Hidden = delegate(Point p) { return p == ring[7]; }; r = s.Run(Way(ring)); c.That(!r.Ok && r.Error.Contains("covered") && s.Desk.Log.Count == 0, "the whole way is checked before the button goes down"); r = s.Run("drag: @10,10 > @20,20 > @1000,20"); c.That(!r.Ok && r.Error.Contains("outside") && s.Desk.Log.Count == 0, "also the picture's edge");
            s = new Scene(); r = s.Run(Way(ring)); c.That(!r.Ok && r.Error.Contains("look first"), "a stroke needs a picture");

            // Several strokes: the window is read once.
            s = new Scene(); s.Eyes.Picture = Full(); r = s.Run("drag: @100,100 > @200,100\ndrag: @100,200 > @200,200 > @200,300\ndrag: @300,300 > @400,300"); c.Equal("down 100,100; up 200,100; down 100,200; up 200,300; down 300,300; up 400,300", s.Did, "several strokes: " + r.Error); c.Equal(1, s.Eyes.Lists, "what lies in the window is asked once");

            // Down and up on one button is a click.
            foreach (string way in new[] { "drag: @110,105 > @400,400 > @150,115", "drag: @110,105 > @110,105", "drag: @110,105 > @150,115" }) { s = new Scene { Answer = false }; s.Eyes.Picture = Full(); s.Add("Gönder", "button", 100, 100); r = s.Run(way); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 0, "a stroke does not go around the question: " + way); }
            s = new Scene(); s.Eyes.Picture = Full(); s.Add("Gönder", "button", 100, 100); r = s.Run("drag: @110,105 > @400,400 > @150,115"); c.That(r.Ok && s.Questions.Count == 1 && s.Did == "down 110,105; up 150,115", "after a yes it goes on: " + r.Error);
            s = new Scene { Answer = false }; s.Eyes.Picture = Full(); s.Add("Satın al", "text", 100, 100); r = s.Run("drag: @110,105 > @400,400 > @150,115"); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 0, "nor where only the pixels say it");
            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "telegram"; s.Eyes.Picture = Full(); r = s.Run("type: selam\ndrag: @940,760 > @945,762"); c.That(!r.Ok && s.Questions.Count == 1 && s.Did == "text selam", "nor on an unnamed place of a chat");
            s = new Scene { Answer = false }; s.Eyes.Picture = Full(); s.Add("a.txt", "item", 20, 300); s.Add("Çöp kutusu", "text", 200, 100); r = s.Run("drag: @60,310 > @150,200 > @240,110"); c.That(!r.Ok && s.Questions.Count == 1 && s.Questions[0].Contains("a.txt") && s.Desk.Log.Count == 0, "a bin at the end asks");
            s = new Scene(); s.Eyes.Picture = Full(); s.Add("Parola", "edit", 100, 100).IsPassword = true; r = s.Run("drag: @110,105 > @400,400"); c.That(!r.Ok && s.Desk.Log.Count == 0, "no marking in a password box");
            s = new Scene(); s.Add("Gönder", "button", 100, 100); r = s.Run("drag: Gönder > Gönder"); c.That(!r.Ok && r.Error.Contains("use click") && s.Desk.Log.Count == 0, "from a button to itself is a click");
        }

        /// <summary>A stroke right after a click was lost in Paint: the press came before the program was ready, or counted as the second half of a double click.</summary>
        static void Arriving(Check c)
        {
            var s = new Scene(); s.Eyes.Picture = Full(); s.Add("Fırça", "button", 200, 100); PlanResult r = s.Run("click: Fırça"); c.That(r.Ok && s.Desk.Nudges.Count == 0, "a click stays as it is");
            Point where = new Point(); int held = -1; s.Desk.OnNudge = delegate { where = s.Desk.Mouse; held = s.Desk.Holding; }; r = s.Run("drag: @300,300 > @400,300");
            c.That(r.Ok && s.Desk.Nudges.Count == 1 && s.Desk.Nudges[0] == new Point(300, 300) && where == new Point(300, 300) && held == 0, "the program sees the pointer at the start before the button goes down: " + r.Error); c.That(s.Desk.When[s.Desk.When.Count - 2] == -1, "right before it");

            s = new Scene(); s.Eyes.Picture = Full(); s.Add("Fırça", "button", 200, 100); s.Desk.Haste = 1; r = s.Run("click: Fırça\ndrag: @300,300 > @400,300"); c.That(r.Ok && s.Desk.Gap >= 145, "after a click on a tool the program gets time to change it: " + s.Desk.Gap);
            s = new Scene(); s.Eyes.Picture = Full(); s.Desk.DoubleMs = 350; r = s.Run("click: @300,300\ndrag: @302,300 > @400,300"); c.That(r.Ok && s.Desk.Gap >= 350, "a press where the click was is no double click: " + s.Desk.Gap + r.Error);
            s = new Scene(); s.Eyes.Picture = Full(); s.Desk.DoubleMs = 350; r = s.Run("click: @300,300\ndrag: @320,300 > @400,300"); c.That(r.Ok && s.Desk.Gap < 350, "elsewhere nothing waits: " + s.Desk.Gap);
            s = new Scene(); s.Eyes.Picture = Full(); s.Desk.DoubleMs = 500; r = s.Run("drag: @300,300 > @400,300\ndrag: @400,300 > @400,400"); c.That(r.Ok && s.Desk.Gap < 500, "a line that goes on where the last one ended does not wait: " + s.Desk.Gap); r = s.Run("drag: @400,300 > @500,300"); c.That(r.Ok && s.Desk.Gap >= 500, "one with the same start does, also in the next plan: " + s.Desk.Gap);
            s = new Scene(); s.Add("a.txt", "item", 20, 300); s.Add("Belgeler", "item", 20, 500); s.Desk.DoubleMs = 350; r = s.Run("click: a.txt\ndrag: a.txt > Belgeler"); c.That(r.Ok && s.Desk.Gap >= 350, "an item that was just clicked is dragged, not opened: " + r.Error);

            s = new Scene(); s.Eyes.Picture = Full(); int asked = 0; s.Desk.Haste = 1; s.Desk.Popup = delegate { c.That(s.Eyes.Lists == 0 && s.Desk.Log.Count == 0, "nothing is done while a menu closes"); return ++asked < 3; }; r = s.Run("drag: @300,300 > @400,300\ndrag: @300,400 > @400,400"); c.That(r.Ok && asked == 3 && s.Did == "down 300,300; up 400,300; down 300,400; up 400,400", "a closing menu is waited for, once in a series: " + asked + r.Error);
            s = new Scene(); s.Eyes.Picture = Full(); s.Desk.Popup = delegate { return true; }; r = s.Run("drag: @300,300 > @400,300"); c.That(r.Ok && !r.Verified, "one that stays does not stop the stroke: " + r.Error);
            s = new Scene(); s.Eyes.Picture = Full(); s.Desk.OnNudge = delegate { if (s.Desk.Nudges.Count == 1) s.Desk.Mouse = new Point(900, 700); }; r = s.Run("drag: @300,300 > @400,300"); c.That(r.Ok && s.Desk.Nudges.Count == 2 && s.Did == "down 300,300; up 400,300", "the user's hand in the last moment: once more to the start: " + s.Did + r.Error);
            s = new Scene(); s.Eyes.Picture = Full(); r = s.Run("drag: @300,300 > @308,300"); c.That(r.Ok && s.Desk.Track.Count(delegate(Point p) { return p.X >= 300; }) >= 8, "a short stroke has enough movements as well");
        }

        /// <summary>What can go wrong while the button is held: it always comes up, never goes down in a foreign window, and the line is the one that was asked for.</summary>
        static void Rough(Check c)
        {
            var s = new Scene(); s.Eyes.Picture = Full(); PlanResult r = s.Run("drag: @300,300 > @300,300"); c.That(r.Ok && s.Did == "down 300,300; up 300,300", "a dot is a stroke without a way: " + r.Error); s = new Scene(); s.Eyes.Picture = Full(); r = s.Run("drag: @300,300 > @300,300 > @400,300 > @400,300"); c.That(r.Ok && s.Did == "down 300,300; up 400,300", "the same point twice: " + r.Error);

            // Programs only see where the pointer is when they look, so a corner must stay the last place for a moment.
            s = new Scene(); s.Eyes.Picture = Full(); var clock = System.Diagnostics.Stopwatch.StartNew(); var when = new List<KeyValuePair<double, Point>>(); FakeDesk d = s.Desk; d.Push = delegate(Point p) { if (d.Holding > 0) when.Add(new KeyValuePair<double, Point>(clock.Elapsed.TotalMilliseconds, p)); return p; };
            r = s.Run("drag: @300,300 > @700,310 > @690,600 > @310,590 > @320,320"); c.That(r.Ok, "a square: " + r.Error); foreach (Point corner in new[] { new Point(700, 310), new Point(690, 600), new Point(310, 590) }) { int i = when.FindIndex(delegate(KeyValuePair<double, Point> k) { return k.Value == corner; }); c.That(i >= 0 && i + 1 < when.Count && when[i + 1].Key - when[i].Key >= 2, "the corner " + corner + " can be seen: " + (i < 0 || i + 1 >= when.Count ? "missing" : (when[i + 1].Key - when[i].Key).ToString("0.0"))); }
            var zigzag = Enumerable.Range(0, 200).Select(delegate(int i) { return new Point(300 + i, i % 2 == 0 ? 300 : 304); }); clock.Restart(); s = new Scene(); s.Eyes.Picture = Full(); r = s.Run(Way(zigzag)); c.That(r.Ok && clock.ElapsedMilliseconds < 3500, "200 corners take no longer than the longest stroke: " + clock.ElapsedMilliseconds);

            s = new Scene(); s.Eyes.Picture = Full(); s.Desk.Hidden = delegate(Point p) { return p.X > 480 && p.X < 530; }; r = s.Run("drag: @300,300 > @700,300"); c.That(!r.Ok && r.Error.Contains("covered") && s.Desk.Log.Count == 0, "a window over the middle of the way is seen before the button goes down: " + s.Did);
            s = new Scene(); s.Eyes.Picture = Full(); d = s.Desk; bool jumped = false, foreign = false; d.OnNudge = delegate { if (!jumped) { jumped = true; d.Front = Other; } }; d.OnHold = delegate(bool down) { if (down) foreign |= d.Front != Main; }; r = s.Run("drag: @300,300 > @400,300"); c.That(r.Ok && jumped && !foreign && s.Did == "front 111; down 300,300; up 400,300", "a window that jumps in front in the last moment does not get the press: " + s.Did + r.Error);
            s = new Scene(); s.Eyes.Picture = Full(); d = s.Desk; d.OnHold = delegate(bool down) { if (down) d.Mouse = new Point(340, 340); }; r = s.Run("drag: @300,300 > @400,300"); c.That(!r.Ok && r.Error.Contains("moved the mouse") && d.Holding == 0 && d.Track.All(delegate(Point p) { return p.X <= 300; }), "a hand that moves right after the press is noticed: " + r.Error);

            // A locked screen or a question of Windows takes no input; the button comes up as soon as it does again.
            foreach (string way in new[] { "drag: @300,300 > @400,300", "drag: A > B" })
            {
                s = new Scene(); s.Eyes.Picture = Full(); s.Add("A", "item", 20, 300); s.Add("B", "item", 400, 300); d = s.Desk; d.FailUps = 3; r = s.Run(way); var wait = System.Diagnostics.Stopwatch.StartNew(); while (d.Holding > 0 && wait.ElapsedMilliseconds < 3000) Thread.Sleep(10); c.That(!r.Ok && d.Holding == 0, "the button never stays down: " + way);
                s = new Scene(); s.Eyes.Picture = Full(); s.Add("A", "item", 20, 300); s.Add("B", "item", 400, 300); d = s.Desk; d.OnHold = delegate(bool down) { if (down) s.Cancel = true; }; d.OnKeys = delegate { throw new System.ComponentModel.Win32Exception(5); }; r = s.Run(way); c.That(!r.Ok && r.Error.StartsWith("Stopped", StringComparison.Ordinal) && d.Holding == 0, "nor when Esc cannot be sent: " + r.Error);
            }

            // The name of the tool pops up while the pointer rests on it; it goes away with the pointer.
            s = new Scene(); s.Eyes.Picture = Full(); s.Add("Oval", "button", 200, 100); d = s.Desk; d.Haste = 1; d.Popup = delegate { return new Rect(200, 100, 80, 20).Contains(d.Mouse); }; r = s.Run("click: Oval\ndrag: @300,300 > @400,400"); c.That(r.Ok && d.Gap >= 145 && d.Gap < 330, "a tooltip costs no waiting: " + d.Gap);

            s = new Scene { Answer = false }; s.Desk.Programs[Main] = "telegram"; s.Eyes.Picture = Full(); s.Eyes.Nameless.Add(new Rect(900, 740, 60, 40)); r = s.Run("type: selam\ndrag: @905,760 > @950,762"); c.That(!r.Ok && s.Questions.Count == 1 && s.Did == "text selam", "a long stroke inside one unnamed button of a chat is a press as well: " + s.Did);
            s = new Scene { Answer = false }; s.Eyes.Picture = Full(); d = s.Desk; bool opened = false; d.OnHold = delegate(bool down) { if (!down && !opened) { opened = true; d.DialogOf = Third; s.Add("Kaydetme", "button", 300, 300); } }; r = s.Run("drag: @100,100 > @200,100\ndrag: @310,305 > @350,315"); c.That(!r.Ok && s.Questions.Count == 1 && d.Log.Count == 2, "a dialog that opened between two strokes is looked at: " + s.Did);
            s = new Scene { Answer = false }; s.Eyes.Picture = Full(); s.Add("Gönder", "button", 600, 600); d = s.Desk; bool moved = false; d.Place_ = delegate { return moved ? new Rect(50, 0, 1000, 800) : new Rect(0, 0, 1000, 800); }; d.OnHold = delegate(bool down) { if (!down) { moved = true; s.Eyes.Items.Clear(); s.Add("Gönder", "button", 300, 300); } }; r = s.Run("drag: @100,100 > @200,100\ndrag: @310,305 > @350,315"); c.That(!r.Ok && s.Questions.Count == 1, "so is a window that moved: " + s.Did);
        }

#if !MAC
        static void Players_(Check c)
        {
            const PlayerState on = PlayerState.Playing, off = PlayerState.Paused, idle = PlayerState.Idle, unclear = PlayerState.Unclear;
            // takes: what each player answers; the log holds what it was asked.
            Func<bool, PlayerState[], bool?[], bool, PlayerState, string> carry = delegate(bool play, PlayerState[] all, bool?[] takes, bool toggles, PlayerState then)
            {
                var log = new List<string>(); var act = Enumerable.Range(0, all.Length).ToList(); bool told = false;
                PlayerResult x = Players.Carry(play, act, delegate(int i) { return all[i]; }, delegate(int i) { c.That(told, "says that it acts before it does"); log.Add("ask" + i); if (takes[i] == true) all[i] = then; return takes[i]; }, delegate(int i) { log.Add("turn" + i); if (toggles) all[i] = all[i] == on ? off : on; return toggles; }, null, delegate { told = true; });
                return x + " " + string.Join(",", log.ToArray());
            };
            c.Equal("Done ask0,ask1", carry(false, new[] { on, on }, new bool?[] { true, true }, false, off), "both are paused"); c.Equal("Refused ask0,turn0,ask1", carry(false, new[] { on, on }, new bool?[] { false, true }, false, off), "one that refuses does not keep the other one playing");
            c.Equal("Done ask0,turn0", carry(false, new[] { on }, new bool?[] { false }, true, off), "a player with one button for both"); c.Equal("Done ask0", carry(false, new[] { idle }, new bool?[] { false }, true, off), "one that has stopped is not started again"); c.Equal("Done ask0", carry(false, new[] { unclear }, new bool?[] { false }, true, off), "nor one that is between two states"); c.Equal("Done ask0,turn0", carry(true, new[] { off }, new bool?[] { false }, true, on), "play too");

            var s = new Scene(); int asked = 0; s.Desk.Haste = 1; s.Desk.Menu.Add(new AppEntry { Name = "Spotify", Id = "sp" }); s.Desk.OnApp = delegate { s.Desk.Programs[Other] = "spotify"; s.Desk.Titles[Other] = "Spotify"; s.Desk.Front = Other; }; s.Desk.Player_ = delegate { return ++asked < 3 ? PlayerResult.Nothing : PlayerResult.Done; }; PlanResult r = s.Run("open: Spotify\nkey: play"); c.That(r.Ok && r.Verified && asked == 3, "a program that just opened gets time to show its player: " + asked + r.Error);
            s = new Scene(); s.Desk.Haste = 1; s.Desk.Playing = PlayerResult.Nothing; var sw = System.Diagnostics.Stopwatch.StartNew(); r = s.Run("key: play"); c.That(!r.Ok && sw.ElapsedMilliseconds < 300 && s.Did == "play", "without one it is said at once");
        }
#else
        static void Players_(Check c) { }
#endif

        static void Zooming(Check c)
        {
            var s = new Scene(); PlanResult r = s.Run("key: ctrl++\nkey: ctrl+- x2"); c.That(r.Ok && s.Did == "keys 11+6B; keys 11+6D; keys 11+6D", "zoom goes through the number pad: " + s.Did + r.Error); s = new Scene(); r = s.Run("key: +"); c.Equal("keys BB", s.Did, "a plus alone is a letter");
            foreach (string p in new[] { "excel", "winword", "powerpnt" })
            {
                s = new Scene(); s.Desk.Programs[Main] = p; r = s.Run("key: ctrl++ x3\nkey: ctrl+-"); c.That(r.Ok && s.Did == "zoom 3 at 500,500; zoom -1 at 500,500", p + " zooms with the wheel over the page: " + s.Did + r.Error);
                foreach (string k in new[] { "ctrl+0", "f5", "f11" }) { r = s.Run("key: " + k); c.That(!r.Ok && r.Error.Contains(k) && s.Desk.Log.Count == 2, k + " in " + p + " is an error: " + r.Error); }
                r = s.Run("key: shift+f5"); c.That(r.Ok, "other keys stay: " + r.Error);
            }
            s = new Scene(); s.Desk.Programs[Main] = "excel"; s.Desk.OnWheel = delegate { s.Cancel = true; }; r = s.Run("key: ctrl++ x50"); c.That(!r.Ok && s.Desk.Log.Count == 0, "Esc stops a long zoom: " + s.Did);
            s = new Scene(); s.Desk.Programs[Main] = "chrome"; r = s.Run("key: ctrl+0\nkey: f5\nkey: f11"); c.That(r.Ok && s.Did == "keys 11+30; keys 74; keys 7A", "and in a browser they do what they always did: " + s.Did);
            s = new Scene(); s.Desk.OnDesktop = delegate { s.Desk.Min.Add(Main); }; r = s.Run("window: desktop"); c.That(r.Ok && r.Verified && s.Did == "desktop", "the desktop: " + r.Error); s = new Scene(); r = s.Run("window: desktop"); c.That(r.Ok && !r.Verified, "a window that stays is not hidden from the user"); s = new Scene(); s.Eyes.Target = s.Desk.Front = IntPtr.Zero; r = s.Run("window: desktop"); c.That(r.Ok, "needs no window");
        }

#if !MAC
        static void Sounds(Check c)
        {
            c.That(PlanParser.ParseKey("Volume 50%").Level == 50 && PlanParser.ParseKey("volume %7").Level == 7 && PlanParser.ParseKey("volumemute").State == "mute" && PlanParser.ParseKey("volumeup").State == null, "states and levels");
            var s = new Scene(); s.Desk.Front = Other; PlanResult r = s.Run("key: mute\nkey: mute"); c.That(r.Ok && r.Verified && s.Desk.SoundOff && s.Did == "sound off; sound off" && s.Desk.Front == Other, "off stays off, needs no window and is certain"); r = s.Run("key: unmute"); c.That(r.Ok && r.Verified && !s.Desk.SoundOff, "on"); r = s.Run("key: volume 50"); c.That(r.Ok && r.Verified && s.Desk.Loud == 50, "a level");
            s = new Scene(); s.Desk.SoundWorks = false; r = s.Run("key: mute\nkey: unmute"); c.That(r.Ok && !r.Verified && s.Did == "keys AD; keys AF", "without Core Audio the keys are left: " + s.Did); s = new Scene(); s.Desk.SoundWorks = false; r = s.Run("key: volume 5"); c.That(r.Ok && !r.Verified && s.Desk.Log.Count == 53 && s.Desk.Log[49] == "keys AE" && s.Desk.Log[50] == "keys AF", "for a level too");
            foreach (bool play in new[] { false, true })
            {
                string k = play ? "play" : "pause"; s = new Scene(); r = s.Run("key: " + k); c.That(r.Ok && r.Verified && s.Did == k, k + " is certain");
                s = new Scene(); s.Desk.Playing = PlayerResult.Unknown; r = s.Run("key: " + k); c.That(r.Ok && !r.Verified && s.Did == k + "; keys B3", k + ": the key only when the state is unknown"); s = new Scene(); s.Desk.Playing = PlayerResult.Unsure; r = s.Run("key: " + k); c.That(r.Ok && !r.Verified && s.Did == k, k + ": never twice");
                foreach (PlayerResult no in new[] { PlayerResult.Nothing, PlayerResult.Refused }) { s = new Scene(); s.Desk.Playing = no; r = s.Run("key: " + k); c.That(!r.Ok && s.Did == k, k + " " + no + ": " + r.Error); }
            }
            s = new Scene(); s.Desk.Playing = PlayerResult.Nothing; r = s.Run("key: pause"); c.That(r.Error.Contains("nothing is playing"), "says so"); s = new Scene(); r = s.Run("key: playpause"); c.That(r.Ok && s.Did == "keys B3", "the old key stays");

            const PlayerState on = PlayerState.Playing, off = PlayerState.Paused, idle = PlayerState.Idle, unclear = PlayerState.Unclear;
            Func<bool, int, PlayerState[], string> choose = delegate(bool play, int now, PlayerState[] all) { var act = new List<int>(); PlayerResult x = Players.Choose(play, all, now, act); return x + " " + string.Join(",", act.Select(delegate(int i) { return i.ToString(); }).ToArray()); };
            c.Equal("Nothing ", choose(false, -1, new PlayerState[0]), "no player"); c.Equal("Nothing ", choose(true, -1, new PlayerState[0]), "nor to play"); c.Equal("Nothing ", choose(false, 0, new[] { off, idle }), "nothing plays"); c.Equal("Done 1", choose(false, 0, new[] { off, on }), "the one that plays, not the current one"); c.Equal("Done 0,2", choose(false, 0, new[] { on, off, on }), "all that play"); c.Equal("Unknown ", choose(false, 0, new[] { unclear }), "not known");
            c.Equal("Done ", choose(true, 0, new[] { on, off }), "it plays already"); c.Equal("Done 1", choose(true, 1, new[] { idle, off }), "the current one"); c.Equal("Done 1", choose(true, -1, new[] { idle, off }), "without a current one the paused one"); c.Equal("Unknown ", choose(true, 0, new[] { unclear }), "not known either");
        }
#else
        static void Sounds(Check c) { }
#endif

#if !MAC
        static void Switches(Check c)
        {
            c.Equal("[on] Bluetooth | [off] Wi-Fi | [off] a | [edit] a | b", Eyes.Names(new[] { new UiElement { Name = "Bluetooth", Kind = "button", On = true }, new UiElement { Name = "Wi-Fi", Kind = "check", On = false }, new UiElement { Name = "a", Kind = "check", On = false }, new UiElement { Name = "a", Kind = "edit" }, new UiElement { Name = "b", Kind = "check" } }), "the state stands before the name");
            c.That(Eyes.IsOn(ToggleState.On) == true && Eyes.IsOn(ToggleState.Off) == false && Eyes.IsOn(ToggleState.Indeterminate) == null && Eyes.IsOn(true) == true && Eyes.IsOn(false) == false && Eyes.IsOn("Selected") == true && Eyes.IsOn("NotSelected") == false && Eyes.IsOn("Expanded") == null && Eyes.IsOn(null) == null && Eyes.IsOn(AutomationElement.NotSupported) == null, "states of both kinds");
            c.Equal("Bluetooth", PlanParser.Parse("on: [off] Bluetooth")[0].Name, "the mark is not part of the name"); c.Equal("Bluetooth", PlanParser.Parse("click: [on] Bluetooth")[0].Name, "nor in a click"); c.Equal("[on]", PlanParser.Parse("click: [on]")[0].Name, "a name that is only that stays"); PlanStep mark = PlanParser.Parse("type: [[edit] Ara] = kedi")[0]; c.That(PlanParser.Parse("click: [edit] Ara")[0].Name == "Ara" && mark.Name == "Ara" && mark.Second == "kedi" && PlanParser.Parse("drag: [on] A > [edit] B")[0].Second == "B", "the other mark of the list as well");

            Func<bool, Scene> make = delegate(bool on) { var x = new Scene(); x.Add("Wi-Fi", "item", 10, 10); x.Add("Wi-Fi", "button", 200, 100).On = on; x.Desk.States = delegate(UiElement e) { return e.On == null ? null : (e.On.Value ^ x.Desk.Log.Any(delegate(string l) { return l.StartsWith("click", StringComparison.Ordinal) || l.StartsWith("press", StringComparison.Ordinal); })) ? "On" : "Off"; }; return x; };
            Scene s = make(true); PlanResult r = s.Run("on: Wi-Fi"); c.That(r.Ok && r.Verified && s.Desk.Log.Count == 0 && s.Desk.Track.Count == 0, "already on: nothing moves"); s = make(false); r = s.Run("on: wi-fi"); c.That(r.Ok && r.Verified && s.Did == "click 240,110", "one click on the switch, not on the entry beside it: " + s.Did + r.Error); r = s.Run("on: Wi-Fi"); c.That(r.Ok && s.Desk.Log.Count == 1, "again: nothing");
            s = make(true); r = s.Run("off: Wi-Fi\nsay: Kapandı"); c.That(r.Ok && r.Verified && s.Did == "click 240,110", "off"); s = make(false); r = s.Run("off: Wi-Fi"); c.That(r.Ok && s.Desk.Log.Count == 0, "already off");
            s = make(false); s.Desk.States = delegate { return "Off"; }; r = s.Run("on: Wi-Fi"); c.That(!r.Ok && r.Error.Contains("still off") && s.Desk.Log.Count == 1, "a switch that does not move is an error, and is pressed once: " + r.Error);
            s = make(false); s.Desk.States = delegate { return s.Desk.Log.Count == 0 ? "Off" : null; }; r = s.Run("on: Wi-Fi"); c.That(!r.Ok && r.Error.Contains("still off"), "a state that cannot be read again is looked up by name: " + r.Error);
            s = make(false); s.Desk.States = delegate { if (s.Desk.Log.Count == 0) return "Off"; if (s.Eyes.Items.Count > 0) s.Eyes.Items.Clear(); return null; }; r = s.Run("on: Wi-Fi"); c.That(r.Ok && !r.Verified, "a page that went away is unverified: " + r.Error);
            s = make(false); s.Desk.States = delegate { if (s.Desk.Log.Count == 0) return "Off"; s.Eyes.Items[1].On = true; return null; }; r = s.Run("on: Wi-Fi"); c.That(r.Ok && r.Verified, "a page that was built anew is asked by name: " + r.Error);
            s = new Scene(); s.Add("Koyu", "check", 100, 100).On = true; s.Desk.States = delegate { return "Selected"; }; r = s.Run("off: Koyu"); c.That(!r.Ok && r.Error.Contains("another one is chosen") && s.Desk.Log.Count == 0, "a choice is not switched off"); r = s.Run("on: Koyu"); c.That(r.Ok && s.Desk.Log.Count == 0, "but it is on");
            s = new Scene(); s.Add("Kaydet", "button", 100, 100); s.Add("Gece ışığı", "button", 100, 200).On = false; r = s.Run("on: Kaydet"); c.That(!r.Ok && r.Error.Contains("does not say") && r.Error.Contains("[off] Gece ışığı") && s.Desk.Log.Count == 0, "no switch: " + r.Error); r = s.Run("on: Uçak modu"); c.That(!r.Ok && r.Error.Contains("not found as a switch"), "not there: " + r.Error);
            s = make(false); s.Eyes.Items[1].Name = "Herkesle paylaş"; s.Eyes.Items[1].Norm = TextTools.Norm("Herkesle paylaş"); s.Answer = false; r = s.Run("on: Herkesle paylaş"); c.That(!r.Ok && s.Questions.Count == 1 && s.Desk.Log.Count == 0, "a risky switch asks like a click");
            Settings.Current.Mouse = "quiet"; s = make(false); r = s.Run("on: Wi-Fi"); c.That(r.Ok && r.Verified && s.Did == "press Wi-Fi", "without the mouse: " + s.Did); Settings.Current.Mouse = "real";
        }
#else
        static void Switches(Check c) { }
#endif

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string c, string t, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr l);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr CreateDesktop(string n, IntPtr d, IntPtr m, int f, uint access, IntPtr s);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetThreadDesktop(IntPtr d);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr d);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern ushort RegisterClass(ref WNDCLASS c);
        delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)] struct WNDCLASS { public uint style; public WndProc proc; public int a, b; public IntPtr instance, icon, cursor, brush; public string menu, name; }
        static readonly WndProc Plain = delegate(IntPtr h, uint m, IntPtr w, IntPtr l) { return DefWindowProc(h, m, w, l); };

#if !MAC
        /// <summary>Real controls. They are never shown; the windows that must count as visible stand on a desktop of their own that nobody sees.</summary>
        static void Controls(Check c)
        {
            Func<int, string, string, string> put = delegate(int style, string old, string text)
            {
                IntPtr h = CreateWindowEx(0, "EDIT", old, unchecked((int)0x80000000) | style, 0, 0, 200, 40, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                try { bool ok = Native.InsertInto(h, text); var b = new System.Text.StringBuilder(200); GetWindowText(h, b, 200); return ok + " " + b.ToString().Replace("\r\n", "|"); } finally { DestroyWindow(h); }
            };
            c.Equal("True merhaba", put(0, "", "merhaba"), "text into a box"); c.Equal("True bir|iki", put(4, "", "bir\niki"), "lines into a large box"); c.Equal("False sabit", put(0x800, "sabit", "YENI"), "a locked box stays as it is"); c.Equal("False ", put(0, "", "bir\niki"), "no line break into a box of one line"); c.Equal("False ", put(0x20, "", "x"), "never into a password box"); c.Equal("False a", put(0x08000000, "a", "x"), "nor into a disabled one");
            using (var b = new Bitmap(120, 90)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.Black); g.FillRectangle(Brushes.White, 0, 0, 80, 60); } c.That(Pictures.OnlyCorner(b, 1 / 1.5), "a picture in the corner of a scaled window"); using (Graphics g = Graphics.FromImage(b)) g.FillRectangle(Brushes.White, 100, 70, 15, 15); c.That(!Pictures.OnlyCorner(b, 1 / 1.5), "a picture that fills the window"); }

            string problem = "the desktop thread did not run";
            var t = new Thread(delegate()
            {
                IntPtr desk = CreateDesktop("suzul-tests-" + System.Diagnostics.Process.GetCurrentProcess().Id, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero); if (desk == IntPtr.Zero || !SetThreadDesktop(desk)) { problem = null; Console.WriteLine("The PIN dialog test was skipped: no desktop of its own"); return; }      // a build server may not allow it
                var k = new WNDCLASS { proc = Plain, name = "Credential Dialog Xaml Host" }; RegisterClass(ref k); k.name = "SuzulTestWindow"; RegisterClass(ref k); const int style = unchecked((int)0x90C80000);
                IntPtr main = CreateWindowEx(0, "SuzulTestWindow", "Deneme", style, 0, 0, 600, 400, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero), pin = CreateWindowEx(0, "Credential Dialog Xaml Host", "PIN", style, 50, 50, 300, 200, main, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero), plain = CreateWindowEx(0, "SuzulTestWindow", "Onay", style, 60, 60, 300, 200, main, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
                try
                {
                    var eyes = new Eyes(null) { AllowOwnProcess = true }; List<IntPtr> roots = eyes.Roots(main);
                    problem = main == IntPtr.Zero || pin == IntPtr.Zero || plain == IntPtr.Zero ? "windows were not made" : !roots.Contains(main) || !roots.Contains(plain) ? "a plain dialog is missing" : roots.Contains(pin) ? "the PIN dialog is described" : null;
                    if (problem == null) { Native.ShowWindowAsync(plain, 0); if (!new Desk().Blocked(main)) problem = "a window with a PIN dialog may be touched"; }
                }
                finally { DestroyWindow(pin); DestroyWindow(plain); DestroyWindow(main); }
            });
            t.SetApartmentState(ApartmentState.MTA); t.IsBackground = true; t.Start(); t.Join(10000); c.That(problem == null, "a PIN dialog of the program is private: " + problem);
        }
#else
        static void Controls(Check c) { }
#endif
    }
}
