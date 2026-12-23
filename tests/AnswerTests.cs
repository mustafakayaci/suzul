// The answer card and the numbers: what a text becomes, how long it stays, where it stands, which control has which number. Windows stand on a screen that does not exist.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Suzul
{
    public static class AnswerTests
    {
        public static void Run(Check c)
        {
            string language = Settings.Current.Language; bool card = Settings.Current.AnswerCard, stays = Settings.Current.AnswerStays, free = Settings.Current.HandsFree, speak = Settings.Current.SpeakReplies, pixels = Settings.Current.ReadPixels, early = Settings.Current.PrepareEarly, keys = Bar.TakeKeys; string mouse = Settings.Current.Mouse; int glide = Settings.Current.GlideMs;
            try
            {
                Settings.Current.Language = "tr"; Settings.Current.AnswerCard = true; Settings.Current.AnswerStays = false; Settings.Current.HandsFree = false; Settings.Current.Mouse = "real"; Settings.Current.GlideMs = 0; Settings.Current.ReadPixels = true; Bar.TakeKeys = false;
                Words(c); Echoes(c); Times(c); Clock(c); Places(c); Plans(c); Picking(c); Badges(c); Board(c); Numbers(c); Once(c);
                Exception bad = null; var t = new Thread(delegate() { try { Views(c); Window(c); } catch (Exception x) { bad = x; } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } });
                t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); c.That(bad == null, "the card is built and shown" + (bad == null ? "" : ": " + bad));
            }
            finally { Settings.Current.Language = language; Settings.Current.AnswerCard = card; Settings.Current.AnswerStays = stays; Settings.Current.HandsFree = free; Settings.Current.SpeakReplies = speak; Settings.Current.ReadPixels = pixels; Settings.Current.PrepareEarly = early; Settings.Current.Mouse = mouse; Settings.Current.GlideMs = glide; Bar.TakeKeys = keys; Theme.Force(null, null); }
        }

        // ---- words

        static string Show(string s)
        {
            return string.Join("|", AnswerText.Parse(s).Select(delegate(AnswerBlock b) { return (b.Gap ? "~" : "") + (b.Marker == null ? "" : b.Marker + " ") + string.Concat(b.Runs.Select(delegate(AnswerRun r) { return r.Bold && r.Code ? "{" + r.Text + "}" : r.Bold ? "<" + r.Text + ">" : r.Code ? "[" + r.Text + "]" : r.Text; }).ToArray()); }).ToArray());
        }
        static void Words(Check c)
        {
            string[,] all = {
                { "Merhaba", "Merhaba" }, { "  a \r\n b\rc  ", "a|b|c" }, { "a\n\n\nb", "a|~b" }, { "\n\na", "a" }, { "", "" }, { " \n ", "" }, { null, "" },
                { "- bir\n* iki\n• üç\n– dört", "• bir|• iki|• üç|• dört" }, { "1. bir\n2) iki", "1. bir|2. iki" }, { "  - içeride", "• içeride" }, { "-5 derece", "-5 derece" }, { "- ", "-" }, { "14.30 toplantı", "14.30 toplantı" }, { "2026. yıl", "2026. yıl" }, { "a - b", "a - b" },
                { "**kalın** yazı", "<kalın> yazı" }, { "a **b** c **d**", "a <b> c <d>" }, { "**yarım", "**yarım" }, { "2 ** 3 ** 4", "2 ** 3 ** 4" }, { "x**y**z", "x**y**z" }, { "****", "****" }, { "** a **", "** a **" }, { "*eğik*", "*eğik*" }, { "***a***", "***a***" },
                { "`ls -l` yaz", "[ls -l] yaz" }, { "tek ` işaret", "tek ` işaret" }, { "``", "``" }, { "**a `b` c**", "<a >{b}< c>" }, { "`**a**`", "[**a**]" }, { "- **a**: b", "• <a>: b" },
                { "# Başlık\nmetin", "<Başlık>|metin" }, { "a\n## **B**", "a|~<B>" }, { "#5", "#5" }, { "```\nkod\n```", "kod" },
                { "<b>x</b> <script>alert(1)</script>", "<b>x</b> <script>alert(1)</script>" }, { "[tıkla](https://a.b)", "[tıkla](https://a.b)" }, { "https://a.b/c", "https://a.b/c" }, { "a\u0007\u202Eb\u200F", "ab" }, { "a\tb", "a b" } };
            for (int i = 0; i < all.GetLength(0); i++) c.Equal(all[i, 1], Show(all[i, 0]), "text of '" + all[i, 0] + "'");
            string big = AnswerText.Plain(new string('a', 9000)); c.That(big.Length == AnswerText.Longest + 1 && big.EndsWith("…"), "an endless text is cut and says so"); string pair = AnswerText.Plain(new string('a', AnswerText.Longest - 1) + "😀b"); c.That(!char.IsHighSurrogate(pair[pair.Length - 2]), "not through a character");
            c.Equal("Bak:\n- kalın ve kod\n2. iki\n\nson", AnswerText.Plain("Bak:\n* **kalın** ve `kod`\n2) iki\n\n\nson"), "the clipboard gets the words without the marks");
            var random = new Random(3); string signs = "**``- 1.#\n\nab ç"; bool lost = false;
            for (int i = 0; i < 3000; i++) { var b = new System.Text.StringBuilder(); for (int n = random.Next(24); n > 0; n--) b.Append(signs[random.Next(signs.Length)]); string s = b.ToString(), letters = string.Concat(s.Where(char.IsLetter).Select(delegate(char x) { return x.ToString(); }).ToArray()), kept = string.Concat(AnswerText.Plain(s).Where(char.IsLetter).Select(delegate(char x) { return x.ToString(); }).ToArray()); if (kept != letters && !s.Contains("```")) { lost = true; c.That(false, "letters lost in '" + s.Replace("\n", "\\n") + "'"); break; } AnswerText.Echo(s); AnswerText.Spoken(s); }
            c.That(!lost, "no letter is lost whatever the marks are");
        }

        static void Echoes(Check c)
        {
            string[,] all = { { "14.30", "14.30" }, { "Merhaba! Ne yapalım?", "Merhaba!" }, { "Kaydettim", "Kaydettim" }, { "Kaydettim.", "Kaydettim." }, { "Bak:\n- a\n- b", "Bak…" }, { "**Evet**, doğru", "Evet, doğru" }, { "", "" }, { "Sonuç 3.5 kg", "Sonuç 3.5 kg" }, { "3. kata çık", "3. kata çık" }, { "Tamam… Şimdi bak", "Tamam…" }, { "rapor.txt dosyası hazır. Açayım mı?", "rapor.txt dosyası hazır." } };
            for (int i = 0; i < all.GetLength(0); i++) c.Equal(all[i, 1], AnswerText.Echo(all[i, 0]), "echo of '" + all[i, 0] + "'");
            string e = AnswerText.Echo("Fotosentez, bitkinin ışıkla kendi besinini yapmasıdır ve bütün yaşamı besler."); c.That(e.Length <= 37 && e.EndsWith("…") && e.StartsWith("Fotosentez, bitkinin"), "a long sentence is cut at a word: " + e); c.That(AnswerText.Echo(new string('x', 200)).Length <= 37, "one endless word too");
            c.Equal("Bak: bir. iki", AnswerText.Spoken("Bak:\n- **bir**\n- iki"), "a list read aloud"); c.Equal("14.30", AnswerText.Spoken("14.30"), "a time read aloud"); string s = ""; for (int i = 0; i < 40; i++) s += "Bu cümle okunuyor. "; string said = AnswerText.Spoken(s); c.That(said.Length > 200 && said.Length <= 420 && said.EndsWith("okunuyor."), "only whole sentences from the beginning are read aloud, " + said.Length); c.That(AnswerText.Spoken(new string('x', 2000)).Length <= 420, "an endless word is not");
        }

        static void Times(Check c)
        {
            bool rising = true, whole = true; for (int n = 1; n < 4000; n = n * 3 / 2 + 1) { double before = -1; for (double t = 0; t <= 1300; t += 10) { double w = AnswerText.Written(t, n); if (w < before - 1e-9 || w > n + 1e-9) rising = false; before = w; } if (before < n) whole = false; }
            c.That(rising, "the text only grows"); c.That(whole, "any answer is complete after 1.2 s"); c.That(AnswerText.Written(0, 1500) >= 10 && AnswerText.Written(50, 1500) > 60, "the first words are there at once"); c.Equal(3.0, AnswerText.Written(0, 3), "a tiny word too");
            c.That(AnswerText.StayMs(8) == 4000 && AnswerText.StayMs(200) > 14000 && AnswerText.StayMs(1500) > 80000 && AnswerText.StayMs(100000) == 120000 && AnswerText.StayMs(-1) == 4000, "it stays for the time it takes to read");
        }

        static void Clock(Check c)
        {
            var k = new AnswerClock(); k.Start(1000, 5000, false); c.That(!k.Over(5999), "not yet"); c.That(k.Over(6000), "over");
            k.Start(0, 5000, false); k.Mouse(true, 1000); c.That(!k.Over(60000), "the mouse holds it"); k.Mouse(false, 60000); c.That(!k.Over(63999) && k.Over(64000), "then the rest of the time");
            k.Start(0, 5000, false); k.Mouse(true, 4900); k.Mouse(false, 5000); c.That(!k.Over(7900) && k.Over(8000), "at least a moment after the mouse left");
            k.Start(0, 1000, false); k.Pin(true, 500); c.That(!k.Over(900000) && k.Pinned, "pinned"); k.Pin(false, 900000); c.That(!k.Over(902000) && k.Over(903100), "let go again"); k.Start(0, 1000, false); c.That(!k.Pinned, "a new answer is not pinned"); k.Start(0, 1000, true); c.That(!k.Over(long.MaxValue / 2), "stays when the user wants it so");
            k = new AnswerClock(); k.Start(5000, 1000, false); c.That(!k.Over(4000) && !k.Over(5999) && k.Over(6000), "the time while it is still being written does not count");
        }

        // ---- places

        static UiMonitor Screen(double x, double y, double w, double h, double k) { return new UiMonitor { Device = "D" + x, Bounds = new Rect(x, y, w, h), Work = new Rect(x, y, w, h - 40 * k), Scale = k, Primary = x == 0 }; }
        static void Places(Check c)
        {
            var random = new Random(11); int off = 0, onBar = 0, onTarget = 0, tried = 0, outside = 0, could = 0;
            foreach (UiMonitor m in new[] { Screen(0, 0, 1920, 1080, 1), Screen(-2560, -300, 2560, 1440, 1.5), Screen(1920, 0, 1080, 1920, 1), Screen(0, 0, 3840, 2160, 2), Screen(0, 0, 1366, 768, 1) })
                for (int i = 0; i < 400; i++)
                {
                    double k = m.Scale, w = AnswerPlace.Narrow + random.NextDouble() * (AnswerPlace.Widest(m) - AnswerPlace.Narrow), h = 66 + random.NextDouble() * (AnswerPlace.Highest(m) * (i % 2 == 0 ? 0.4 : 1) - 66), bw = 156 * k + random.NextDouble() * 400 * k, bh = 34 * k + random.NextDouble() * 60 * k;
                    Rect bar = i % 5 == 0 ? Rect.Empty : i % 5 < 3 ? new Rect(m.Work.X + (m.Work.Width - bw) / 2, m.Work.Bottom - 12 * k - bh, bw, bh) : new Rect(m.Work.X + random.NextDouble() * (m.Work.Width - bw), m.Work.Y + random.NextDouble() * (m.Work.Height - bh), bw, bh);
                    Rect about = i % 3 == 0 ? Rect.Empty : new Rect(m.Work.X + random.NextDouble() * (m.Work.Width - 200 * k), m.Work.Y + random.NextDouble() * (m.Work.Height - 40 * k), 40 * k + random.NextDouble() * 160 * k, 24 * k + random.NextDouble() * 40 * k);
                    Rect r = AnswerPlace.Place(m, new Size(w, h), bar, about), f = AnswerPlace.Window(m, r); tried++;
                    if (r.Left < m.Work.Left - 1 || r.Right > m.Work.Right + 1 || r.Top < m.Work.Top - 1 || r.Bottom > m.Work.Bottom + 1) off++; if (!f.Contains(r) || !m.Bounds.Contains(f)) outside++;
                    bool low = h < 0.3 * m.Work.Height / k && w < 0.45 * m.Work.Width / k; if (!low) continue; could++; if (!bar.IsEmpty && LabelPlacer.Cuts(r, bar)) onBar++; if (!about.IsEmpty && LabelPlacer.Cuts(r, about)) onTarget++;
                }
            c.Equal(0, off, "never off the screen, of " + tried); c.Equal(0, outside, "the window holds the card and stays on its screen"); c.That(could > 300, "enough small cards: " + could); c.Equal(0, onTarget, "never over what is pointed at, when there is room"); c.Equal(0, onBar, "nor over the bar");
            UiMonitor s = Screen(0, 0, 1920, 1080, 1); var rest = new Rect(882, 994, 156, 34); Rect p = AnswerPlace.Place(s, new Size(400, 100), rest, Rect.Empty); c.That(p.X == 760 && p.Bottom <= 1028 - 86 && p.Bottom > 900, "lower middle, with room for the bar to open: " + p);
            c.Equal(p, AnswerPlace.Place(s, new Size(400, 100), rest, new Rect(100, 100, 50, 20)), "something far away changes nothing"); c.Equal(p, AnswerPlace.Place(s, new Size(400, 100), rest, new Rect(0, 0, 1920, 1040)), "a whole window is no place to avoid"); Rect q = AnswerPlace.Place(s, new Size(400, 100), rest, new Rect(900, 850, 100, 30)); c.That(q.X != p.X || q.Bottom < 850, "it steps beside a button in the lower middle: " + q);
            c.Equal(p, AnswerPlace.Place(s, new Size(400, 100), rest, new Rect(-900, 850, 100, 30)), "a place on another screen does not count"); c.That(AnswerPlace.Place(s, new Size(400, 100), new Rect(882, 12, 156, 34), Rect.Empty).Bottom > 1000, "a bar at the top leaves the lower edge");
            c.Equal(new Rect(0, 0, 10, 10), AnswerPlace.Free(new Rect(0, 0, 10, 10), Rect.Empty), "notes: only the bar"); c.Equal(new Rect(0, 0, 10, 60), AnswerPlace.Free(new Rect(0, 50, 10, 10), new Rect(0, 0, 10, 40)), "notes: bar and card"); c.Equal(new Rect(5000, 0, 10, 10), AnswerPlace.Free(new Rect(0, 0, 10, 10), new Rect(5000, 0, 10, 10)), "notes: a card on another screen");
        }

        // ---- plans

        static string Fault(string plan) { try { PlanParser.Parse(plan); return null; } catch (PlanException e) { return e.Message; } }
        static void Plans(Check c)
        {
            var l = PlanParser.Parse("answer: Bir.\\n\\n- **iki**\nsay: üç\nlook"); c.That(l.Count == 3 && l[0].Op == "answer" && l[0].Name == "Bir.\n\n- **iki**" && l[0].More && !l[1].More, "answer: is read, lines of talk belong together");
            c.That(!PlanParser.Parse("say: a\nclick: B\nsay: c")[0].More, "not across another step"); c.That(PlanParser.Parse("answer: C:\\new\\notlar içinde")[0].Name == "C:\\new\\notlar içinde", "a path keeps its \\n");
            c.Equal("show", PlanParser.Parse("numbers: Show")[0].Name, "numbers: show"); foreach (string s in new[] { "numbers: 5", "numbers:", "numbers", "answer:", "answer", "numbers: show me" }) c.That(Fault(s) != null, "wrong: " + s);
            int n; foreach (string s in new[] { "#5", "# 12", "#60" }) c.That(PlanParser.TryNumber(s, out n) && n > 0, s + " is a number"); foreach (string s in new[] { "5", "#", "#a", "#123", "# 5 yorum", "a#5", "", null, "#5'e" }) c.That(!PlanParser.TryNumber(s, out n), "'" + s + "' is none");
            c.That(!PlanText.Acts("answer: a") && !PlanText.Acts("say: a\nanswer: b") && PlanText.Acts("numbers: show"), "answers do nothing, numbers do"); c.That(!PlanText.Repeatable("open: A\nanswer: b"), "an answer is not repeated");
            var memory = new PlanMemory(System.IO.Path.Combine(Settings.Home, "answer-memory.json")); foreach (string s in new[] { "answer: x", "open: Rapor\nanswer: x", "click: #5", "open: Rapor\nclick: #5", "numbers: show", "open: Rapor\nnumbers: show", "drag: #3 > #4" }) c.That(!memory.Learn("raporu göster", "test", s), "not remembered: " + s.Replace('\n', ' ')); c.That(memory.Learn("raporu göster", "test", "open: Rapor\nsay: x"), "a plan with a remark still is");
        }

        static UiElement E(string name, string kind, double x, double y, double w, double h) { return new UiElement { Name = name, Norm = TextTools.Norm(name), Kind = kind, Bounds = new Rect(x, y, w, h), Source = AutomationElement.RootElement }; }
        static string Names(List<NumberBadge> l) { return string.Join(",", l.Select(delegate(NumberBadge b) { return b.Number + b.Element.Name; }).ToArray()); }
        static void Picking(Check c)
        {
            var window = new Rect(0, 0, 1000, 700); Func<IEnumerable<UiElement>, string> pick = delegate(IEnumerable<UiElement> l) { return Names(NumberPick.Choose(l, window, null)); };
            c.Equal("1a,2b,3c,4d", pick(new[] { E("d", "button", 10, 60, 40, 20), E("b", "button", 100, 12, 40, 20), E("c", "link", 200, 8, 40, 20), E("a", "button", 10, 10, 40, 20) }), "numbered line by line, slightly different heights are one line");
            c.Equal("1a", pick(new[] { E("a", "button", 10, 10, 40, 20), E("yazı", "text", 100, 10, 40, 20), E("nokta", "button", 200, 10, 3, 3), E("boş", "button", 0, 0, 0, 0), new UiElement { Kind = "edit", Name = "parola", IsPassword = true, Bounds = new Rect(300, 10, 80, 20) } }), "no texts, dots, hidden things or passwords");
            c.Equal("1içi", pick(new[] { E("dışı", "item", 10, 10, 200, 30), E("içi", "link", 12, 11, 195, 28) }), "the same thing twice has one number"); c.Equal("1satır,2sil", pick(new[] { E("satır", "item", 10, 10, 400, 30), E("sil", "button", 380, 14, 24, 22) }), "a button inside an entry has its own"); c.Equal("1a", pick(new[] { E("çerçeve", "item", 0, 0, 990, 690), E("a", "button", 10, 10, 40, 20) }), "no number for a frame around everything"); c.Equal("1", pick(new[] { E("", "button", 10, 10, 24, 24) }), "a button without a name gets one"); c.Equal("1kağıt", pick(new[] { E("kağıt", "edit", 0, 40, 1000, 640) }), "a large text box too");
            var many = new List<UiElement>(); for (int i = 0; i < 100; i++) many.Add(E("l" + i, "link", 10 + i % 10 * 90, 10 + i / 10 * 30, 60, 18)); for (int i = 0; i < 20; i++) many.Add(E("b" + i, "button", 10 + i * 45, 500, 30, 20)); var sixty = NumberPick.Choose(many, window, null);
            c.That(sixty.Count == 60 && sixty.Count(delegate(NumberBadge b) { return b.Element.Kind == "button"; }) == 20 && sixty[59].Element.Name == "b19" && sixty[0].Element.Name == "l0", "too many: buttons before links, still in reading order"); c.Equal("1b", Names(NumberPick.Choose(new[] { E("a", "button", 10, 10, 40, 20), E("b", "button", 100, 10, 40, 20) }, window, delegate(Point p) { return p.X > 60; })), "nothing that is covered"); c.Equal(0, NumberPick.Choose(new UiElement[0], window, null).Count, "nothing there");
        }

        static void Badges(Check c)
        {
            var random = new Random(4); int cut = 0, off = 0;
            foreach (UiMonitor m in new[] { Screen(0, 0, 1366, 768, 1), Screen(-1920, 0, 1920, 1080, 1.5) })
                for (int round = 0; round < 25; round++)
                {
                    var l = new List<NumberBadge>(); for (int i = 0; i < 60; i++) l.Add(new NumberBadge { Number = i + 1, Element = E("x", "button", m.Bounds.X + (round % 5 == 0 ? random.Next(200) : random.Next((int)m.Bounds.Width - 30)), m.Bounds.Y + (round % 5 == 0 ? random.Next(60) : random.Next((int)m.Bounds.Height - 20)), 12 + random.Next(150), 12 + random.Next(30)) });
                    NumberPick.Place(l, delegate { return m; }); for (int i = 0; i < 60; i++) { if (!m.Bounds.Contains(l[i].Card)) off++; for (int j = 0; j < i; j++) if (round % 5 != 0 && LabelPlacer.Cuts(l[i].Card, l[j].Card)) cut++; }
                }
            c.Equal(0, off, "badges stay on the screen"); c.Equal(0, cut, "badges do not cover each other");
            var bar = new List<NumberBadge>(); for (int i = 0; i < 20; i++) bar.Add(new NumberBadge { Number = i + 1, Element = E("x", "button", 100 + i * 28, 300, 24, 24) }); UiMonitor s = Screen(0, 0, 1366, 768, 1); NumberPick.Place(bar, delegate { return s; }); bool near = true; for (int i = 0; i < 20; i++) { for (int j = 0; j < i; j++) if (LabelPlacer.Cuts(bar[i].Card, bar[j].Card)) near = false; Rect r = bar[i].Element.Bounds; r.Inflate(3, 3); if (!r.IntersectsWith(bar[i].Card) || bar[i].Card.Contains(new Point(112 + i * 28, 312))) near = false; } c.That(near, "a row of tool buttons: every badge at its own button, the icons stay visible");
            Theme.Force(ThemeKind.Dark, true); var layer = new NumberLayer(); c.Equal(-1.0, layer.Next(0), "no numbers, nothing to draw"); layer.Show(bar, 0); c.Equal(0.0, layer.Next(10), "they appear"); c.That(layer.Next(1000) > 1000, "then the layer rests"); layer.Show(null, 2000); c.Equal(0.0, layer.Next(2010), "they fade"); c.Equal(-1.0, layer.Next(2500), "and are gone"); layer.Show(null, 2600); c.Equal(-1.0, layer.Next(2600), "hidden twice"); Theme.Force(ThemeKind.HighContrast, false); layer.Show(bar, 0); c.That(layer.Next(0) > 0, "without motion there is nothing to wait for"); layer.Show(null, 5); c.Equal(-1.0, layer.Next(5), "and they go at once"); Theme.Force(null, null);
            var scene = new OverlayScene(); scene.Numbers.Show(bar, 0); c.That(scene.Next(5000) > 0, "the drawing layer stays while there are numbers"); scene.Clear(); c.That(scene.Next(5000) > 0, "drawings go without the numbers"); scene.Numbers.Drop(); c.Equal(-1.0, scene.Next(5000), "nothing left");
        }

        sealed class Layer : IOverlay, INumberLayer
        {
            public List<NumberBadge> Now; public int Shows, Hides; public readonly List<string> Log = new List<string>();
            public void ShowNumbers(List<NumberBadge> l) { lock (Log) { Now = l; if (l == null) Hides++; else Shows++; } }
            public void Glide(Point a, Point b, int ms) { } public void Ripple(Point p) { } public void Box(Rect r, string s, int ms) { Log.Add("box " + r.X + "," + r.Y); } public void Circle(Rect r, string s, int ms) { } public void Arrow(Point p, string s, int ms) { Log.Add("arrow"); } public void Note(string s, Rect? r, int ms) { } public void HidePointer() { } public void Clear() { } public bool IsOwnWindow(IntPtr h) { return false; }
        }
        static void Board(Check c)
        {
            var l = new Layer(); var b = new NumberBoard(l) { EveryMs = 100000 }; var list = new List<NumberBadge> { new NumberBadge { Number = 1, Element = E("a", "button", 0, 0, 20, 20) }, new NumberBadge { Number = 2, Element = E("b", "button", 50, 0, 20, 20) } }; bool ok = true;
            c.That(b.Find(1) == null && !b.Any && NumberBoard.Count == 0, "no numbers at the start"); b.Show(list, delegate { return ok; }); c.That(b.Find(2).Name == "b" && b.Find(3) == null && b.Find(0) == null && NumberBoard.Count == 2, "which number is what"); b.Look(); c.That(b.Any, "stay while the window is the same"); ok = false; b.Look(); c.That(!b.Any && l.Now == null && NumberBoard.Count == 0, "go when it is not"); b.Hide(); c.Equal(1, l.Hides, "hidden once");
            b.Show(list, null); b.LifeMs = 0; b.Look(); c.That(!b.Any, "go after their time"); b.LifeMs = 30000; b.Show(list, delegate { throw new InvalidOperationException("weg"); }); b.Look(); c.That(!b.Any, "go when the window cannot be asked");
            b.Show(list, delegate { b.Show(list, null); return false; }); b.Look(); c.That(b.Any, "new numbers are not hidden by an old look"); b.Dispose(); c.Equal(0, NumberBoard.Count, "nothing is left behind"); b.EveryMs = 15; b = new NumberBoard(l) { EveryMs = 15 }; b.Show(list, delegate { return false; }); c.That(Until(delegate { return NumberBoard.Count == 0; }, 3000), "the board looks by itself"); b.Dispose();
        }

        // ---- the hands with numbers

        static readonly IntPtr Main = new IntPtr(77);
        sealed class Desktop : Desk
        {
            public readonly List<string> Log = new List<string>(); public Rect Window = new Rect(0, 0, 800, 600); public Point Hand = new Point(5, 5); public HashSet<string> Gone = new HashSet<string>(); public double Moved; public IntPtr Front = Main; public Func<Point, bool> Free = delegate { return true; }; public bool WebPage;
            public override int Patience(int ms) { return Math.Min(ms, 5); } public override bool UserActive(int ms) { return false; } public override IntPtr Foreground() { return Front; } public override bool Exists(IntPtr h) { return h == Main; } public override bool Shown(IntPtr h) { return true; } public override bool Minimized(IntPtr h) { return false; } public override bool Maximized(IntPtr h) { return false; } public override bool Enabled(IntPtr h) { return true; } public override bool Hung(IntPtr h) { return false; }
            public override string Process(IntPtr h) { return WebPage ? "chrome" : "ornek"; } public override string Title(IntPtr h) { return "Örnek"; } public override bool Blocked(IntPtr h) { return false; } public override bool IsWeb(IntPtr h) { return WebPage; } public override bool RunsAbove(IntPtr h) { return false; } public override Rect Bounds(IntPtr h) { return Window; } public override HashSet<IntPtr> ShownWindows() { return new HashSet<IntPtr> { Main }; } public override IntPtr FrontWindow(IntPtr h) { return h; } public override string FrontTitle(IntPtr h) { return "Örnek"; } public override bool TakesLetters(IntPtr h) { return false; } public override string DefaultButton(IntPtr h) { return ""; }
            public override bool IsInFront(IntPtr h) { return Front == h; } public override void Activate(IntPtr h) { Front = h; } public override bool Reaches(Point p, IntPtr h) { return Free(p); } public override Point Cursor() { return Hand; } public override void Move(Point p) { Hand = p; } public override bool ButtonHeld() { return false; }
            public override void Click(Point p, bool right, int times) { Log.Add((right ? "right " : times > 1 ? "double " : "click ") + p.X + "," + p.Y); }
            public override Rect? Now(UiElement e, string wanted, int worst, Func<bool> stop) { if (Gone.Contains(e.Kind + e.Bounds.X)) return null; Rect r = e.Bounds; r.Y += Moved; return r; }
            public override string State(UiElement e, Func<bool> stop) { return null; } public override List<string> TextsNear(AutomationElement e, Func<bool> stop) { return new List<string>(); } public override PressResult Press(UiElement e, bool twice, IntPtr h, Func<bool> stop) { return PressResult.No; } public override List<AppEntry> ReadApps() { return new List<AppEntry>(); }
        }
        sealed class Sight : IEyes, IControlReader, IPointReader
        {
            public List<UiElement> Items = new List<UiElement>(); public string Pixels; public IntPtr Target { get; set; } public CaptureInfo LastCapture { get { return null; } } public int Finds;
            public List<UiElement> Controls() { return Items; } public List<UiElement> List(bool text) { return Items.Where(delegate(UiElement e) { return e.Name.Length > 0; }).ToList(); }
            public UiElement Find(string name, bool edit, int ms, Func<bool> stop) { Finds++; string n = NameMatch.Query(name); return Items.Find(delegate(UiElement e) { return e.Name.Length > 0 && e.Norm == n; }); }
            public string Describe() { return ""; } public byte[] Capture(int edge) { return null; } public List<IntPtr> Windows(string n) { return new List<IntPtr> { Main }; } public List<string> OpenWindowNames() { return new List<string>(); } public bool IsUsable(IntPtr h) { return h == Main; }
            public bool NamelessAt(Point p) { return true; } public UiElement TextAt(Point p) { return Pixels == null ? null : E(Pixels, "text", p.X - 10, p.Y - 10, 20, 20); }
        }
        static void Numbers(Check c)
        {
            var desk = new Desktop(); var eyes = new Sight { Target = Main }; var layer = new Layer(); var questions = new List<string>(); bool answer = true; Action asked = delegate { }; var ways = new List<Point?>();
            var hands = new Hands(eyes, layer, delegate(string q, Func<bool> stop) { questions.Add(q); asked(); return answer; }, desk) { MakeWay = delegate(Point? p) { ways.Add(p); } }; Func<string, PlanResult> run = delegate(string plan) { desk.Log.Clear(); questions.Clear(); return hands.Run(plan, new PlanContext()); }; Func<string> did = delegate { return string.Join("; ", desk.Log.ToArray()); };
            eyes.Items.Add(E("Sil", "button", 100, 100, 40, 20)); eyes.Items.Add(E("", "button", 200, 100, 40, 20)); eyes.Items.Add(E("Aç", "button", 300, 100, 40, 20)); eyes.Items.Add(E("Aç", "button", 300, 200, 40, 20)); eyes.Items.Add(E("Ara", "edit", 100, 300, 200, 20));

            PlanResult r = run("click: #3"); c.That(!r.Ok && r.Error.Contains("no numbers") && did() == "", "without numbers there is no #3: " + r.Error);
            r = run("numbers: show"); c.That(r.Ok && r.Verified && layer.Now != null && layer.Now.Count == 5 && NumberBoard.Count == 5, "five numbers: " + r.Error); c.That(ways.Count == 1 && ways[0] == null, "the card goes before numbers are put on the window");
            r = run("click: #9"); c.That(!r.Ok && r.Error.Contains("the last one is 5") && NumberBoard.Count == 5, "a number that does not exist: " + r.Error);
            ways.Clear(); r = run("click: #3"); c.That(r.Ok && did() == "click 320,110" && NumberBoard.Count == 0 && layer.Now == null, "number 3 is pressed and the numbers go: " + did() + r.Error); c.That(ways.Count > 0 && ways[0] == new Point(320, 110), "the way to it is made free");
            run("numbers: show"); r = run("click: #4"); c.That(r.Ok && did() == "click 320,210", "of two with one name the right one: " + did());
            run("numbers: show"); r = run("click: #2"); c.That(r.Ok && did() == "click 220,110" && questions.Count == 0, "one without a name: " + did() + r.Error); run("numbers: show"); eyes.Pixels = "Gönder"; answer = false; r = run("click: #2"); c.That(!r.Ok && PlanText.IsRefusal(r.Error) && did() == "" && questions.Count == 1, "the pixels say Send, so it asks: " + r.Error); eyes.Pixels = null;
            c.Equal(5, NumberBoard.Count, "after a No the numbers are still there"); r = run("click: #1"); c.That(!r.Ok && did() == "" && questions.Count == 1 && questions[0].Contains("Sil"), "delete asks as always"); answer = true; r = run("click: #1"); c.That(r.Ok && did() == "click 120,110", "and is pressed after a Yes");
            run("numbers: show"); asked = delegate { desk.Gone.Add("button100"); }; r = run("click: #1"); c.That(!r.Ok && did() == "", "gone while the question was open: " + r.Error); asked = delegate { }; desk.Gone.Clear(); run("numbers: show"); desk.Gone.Add("button300"); r = run("click: #3"); c.That(!r.Ok && did() == "", "a button that is gone is not replaced by another of the same name: " + r.Error); desk.Gone.Clear();
            run("numbers: show"); r = run("double: #3"); c.That(r.Ok && did() == "double 320,110", "double"); run("numbers: show"); r = run("right: #3"); c.That(r.Ok && did() == "right 320,110", "right"); run("numbers: show"); r = run("box: #3 | burası\nsay: bu"); c.That(r.Ok && layer.Log.Contains("box 300,100") && NumberBoard.Count == 5, "pointing at a number keeps the numbers");
            r = run("type: [#1] = x"); c.That(!r.Ok && r.Error.Contains("not a text box"), "only a box takes text: " + r.Error); r = run("numbers: hide"); c.That(r.Ok && NumberBoard.Count == 0, "hide"); c.That(run("numbers: hide").Ok, "hide twice"); run("numbers: show"); r = run("click: Ara"); c.That(r.Ok && NumberBoard.Count == 0, "any other step takes them away"); run("numbers: show"); run("clear"); c.Equal(0, NumberBoard.Count, "clear too");
            eyes.Items.Add(E("#7", "link", 500, 100, 40, 20)); r = run("click: #7"); c.That(r.Ok && did() == "click 520,110", "a page that really shows #7: " + r.Error); desk.Free = delegate { return false; }; r = run("numbers: show"); c.That(!r.Ok && NumberBoard.Count == 0 && r.Error.Contains("no controls"), "nothing to number: " + r.Error); desk.Free = delegate { return true; };

            // What takes the numbers away by itself.
            Func<bool> fits = delegate { return (bool)typeof(Hands).GetMethod("NumbersFit", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(hands, new object[] { Main, new Rect(0, 0, 800, 600), new List<UiElement> { eyes.Items[0], eyes.Items[4] } }); };
            c.That(fits(), "nothing changed"); desk.Moved = 2; c.That(fits(), "a pixel or two do not matter"); desk.Moved = 40; c.That(!fits(), "the page was scrolled"); desk.Moved = 0; desk.Window = new Rect(10, 0, 800, 600); c.That(!fits(), "the window was moved"); desk.Window = new Rect(0, 0, 800, 600); desk.Front = new IntPtr(5); c.That(!fits(), "another window is in front"); desk.Front = Main; desk.Gone.Add("edit100"); c.That(!fits(), "a control is gone"); desk.Gone.Clear();

            var said = new List<KeyValuePair<string, Rect?>>(); Func<string, PlanResult> talk = delegate(string plan) { said.Clear(); return hands.Run(plan, new PlanContext { Said = delegate(string s, Rect? a) { said.Add(new KeyValuePair<string, Rect?>(s, a)); } }); };
            r = talk("say: a\nbox: Ara | x\nsay: b\nanswer: c\\nd\nlook"); c.That(said.Count == 2 && said[0].Key == "a" && said[0].Value == null && said[1].Key == "b\nc\nd" && said[1].Value == eyes.Items[4].Bounds && r.Say == "b\nc\nd", "talk is told when it is reached, with what was pointed at"); r = talk("say: a\nclick: Yok"); c.That(said.Count == 1 && !r.Ok && r.Say == "a", "also when a later step fails"); r = talk("click: Yok\nsay: Tamam"); c.That(said.Count == 0 && r.Say == null, "not before the steps in front of it worked"); talk("box: Ara | x\nclear\nsay: a"); c.That(said[0].Value == null, "after clear nothing is pointed at");
            r = hands.Run("say: x", new PlanContext { Said = null }); c.That(r.Ok && r.Say == "x", "nobody listens");
        }

        // ---- exactly once

        sealed class Quiet : IEyes { public IntPtr Target { get; set; } public CaptureInfo LastCapture { get { return null; } } public List<UiElement> List(bool t) { return new List<UiElement>(); } public UiElement Find(string n, bool e, int ms, Func<bool> s) { return null; } public string Describe() { return "WINDOW: x"; } public byte[] Capture(int m) { return null; } public List<IntPtr> Windows(string p) { return new List<IntPtr>(); } public List<string> OpenWindowNames() { return new List<string>(); } public bool IsUsable(IntPtr w) { return true; } }
        sealed class Rules : IIntents { public int Numbers = -1; public IntentResult Resolve(string w, IntentContext c) { Numbers = c.Numbers; return w == "saat" ? new IntentResult { Reply = "14.30" } : w.StartsWith("yap ") ? new IntentResult { Plan = w.Substring(4) } : new IntentResult(); } }
        sealed class Worker : IHands
        {
            public List<AppEntry> Apps { get { return new List<AppEntry>(); } }
            public PlanResult Run(string plan, PlanContext x)
            {
                var r = new PlanResult { Ok = !plan.Contains("fail"), WantsLook = plan.Contains("look"), Error = plan.Contains("fail") ? "nichts" : null }; foreach (string s in plan.Split('\n')) if (s.StartsWith("say: ")) { r.Say = s.Substring(5); if (!plan.Contains("old")) x.Said(r.Say, null); } return r;
            }
        }
        sealed class Screen_ : IShell { public readonly List<string> Log = new List<string>(); void Add(string s) { lock (Log) Log.Add(s); } public void Status(StatusKind k, string t) { if (BarModel.IsResult(k)) Add(k + " " + t.Split('·')[0].Trim()); } public void Partial(string w) { } public void Level(double l) { } public void Activity(string step) { } public void Brain(bool c) { } public bool Confirm(string q, Func<bool> s) { return false; } public void Answer(string t, Rect? a) { Add("card " + t); } public string All { get { lock (Log) return string.Join("; ", Log.ToArray()); } } }
        sealed class Voice_ : ISpeaker { public readonly List<string> Said = new List<string>(); public void Say(string t) { lock (Said) Said.Add(t); } public void Stop() { } }
        static void Once(Check c)
        {
            Settings.Current.PrepareEarly = false; Settings.Current.SpeakReplies = true; var shell = new Screen_(); var rules = new Rules(); var voice = new Voice_();
            using (var a = new Assistant(new Quiet { Target = Main }, new Worker(), rules, new PlanMemory(System.IO.Path.Combine(Settings.Home, "answer-once.json")), shell, voice) { Foreground = delegate { return Main; }, ProgramOf = delegate { return "x"; } })
            {
                Func<string, string> tell = delegate(string words) { lock (shell.Log) shell.Log.Clear(); a.Submit(words, InputSource.Typed); Until(delegate { return !a.Busy && shell.All.Contains("Done") || shell.All.Contains("Warning"); }, 3000); Thread.Sleep(5); return shell.All; };
                c.Equal("card 14.30; Done 14.30", tell("saat"), "a local answer: once on the card, short in the bar"); c.Equal("14.30", string.Join("|", voice.Said.ToArray()), "and read aloud"); c.Equal("card Kaydettim; Done Kaydettim", tell("yap click: A\nsay: Kaydettim"), "say: exactly once"); c.Equal("card old Kaydettim; Done old Kaydettim", tell("yap click: A\nsay: old Kaydettim"), "also when the hands only report it at the end"); c.Equal("Done Bitti", tell("yap click: A"), "a technical status is no answer");
                c.Equal("card Fotosentez, bitkinin ışıkla kendi besinini yapmasıdır. Çok önemlidir.; Done Fotosentez, bitkinin ışıkla kendi…", tell("yap say: Fotosentez, bitkinin ışıkla kendi besinini yapmasıdır. Çok önemlidir."), "a long one is only echoed"); Settings.Current.AnswerCard = false; c.That(tell("yap say: Fotosentez, bitkinin **ışıkla** kendi besinini yapmasıdır. Çok önemlidir.").EndsWith("Done Fotosentez, bitkinin ışıkla kendi besinini yapmasıdır. Çok önemlidir."), "without the card the bar has it all: " + shell.All); Settings.Current.AnswerCard = true;
                c.Equal(0, rules.Numbers, "the rules hear that there are no numbers"); foreach (string hello in new[] { "merhaba", "Merhaba!", "hello" }) { string reply = new Intents().Resolve(hello, new IntentContext()).Reply; c.That(!string.IsNullOrEmpty(reply), "a greeting is answered here, without Claude: " + hello); } lock (shell.Log) shell.Log.Clear(); a.Submit("yap say: bakıyorum\nlook", InputSource.Typed); c.That(Until(delegate { return shell.All.Length > 0; }, 3000), "an answer in the middle"); Thread.Sleep(20); c.Equal("card bakıyorum", shell.All, "is shown while the command goes on"); a.Stop("");
            }
            Settings.Current.SpeakReplies = false;
        }

        // ---- the picture

        static bool Until(Func<bool> done, int ms)
        {
            var s = Stopwatch.StartNew(); bool ui = Thread.CurrentThread.GetApartmentState() == ApartmentState.STA && Dispatcher.FromThread(Thread.CurrentThread) != null;
            while (!done()) { if (s.ElapsedMilliseconds > ms) return false; if (ui) { var f = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { f.Continue = false; })); Dispatcher.PushFrame(f); } Thread.Sleep(1); } return true;
        }
        static readonly string page = string.Concat(Enumerable.Repeat("Yapraktaki **klorofil** güneş ışığını tutar ve bu enerjiyle suyu parçalar. Açığa çıkan `oksijen` havaya verilir.\n\n- bir\n- iki\n\n", 9).ToArray());
        static void Views(Check c)
        {
            int wrong = 0, drawn = 0; foreach (ThemeKind k in new[] { ThemeKind.Light, ThemeKind.Dark, ThemeKind.HighContrast }) foreach (double scale in new[] { 1, 1.5, 2 })
                {
                    Theme.Force(k, true); var v = new AnswerView(); UiMonitor m = Screen(0, 0, 1920, 1080, scale);
                    foreach (string s in new[] { "14.30", "Merhaba! Ne yapalım?", page.Substring(0, 180), page, new string('x', 900), "1. a\n2. b", "😀👍🏽 e\u0301 ağ" })
                    {
                        Size z = v.Set(s, m); if (z.Width < AnswerPlace.Narrow || z.Width > AnswerPlace.Wide + 0.1 || z.Height > AnswerPlace.Highest(m) + 0.1 || z.Height < 50 || v.HeightAt(0) > z.Height || v.HeightAt(99999) != z.Height || v.Page.Widest > z.Width - 40) { wrong++; c.That(false, "size of '" + s.Substring(0, Math.Min(12, s.Length)) + "' " + z + " widest " + v.Page.Widest); }
                        v.Pose(new Rect(20, 60, z.Width, z.Height), 1, 0, v.Page.Characters / 2.0, 0.3, 1); v.Root.Measure(new Size(700, 700)); v.Root.Arrange(new Rect(0, 0, 700, 700)); v.Root.UpdateLayout(); new RenderTargetBitmap(700, 700, 96, 96, PixelFormats.Pbgra32).Render(v.Root); drawn++;
                    }
                    c.Equal(true, v.Set(page, m).Height >= AnswerPlace.Highest(m) - 1 && v.Scrolls, "a page scrolls instead of growing for ever"); c.That(v.Set("kısa", m).Height < 100 && !v.Scrolls, "a word does not");
                }
            c.Equal(0, wrong, "every length has a good size, of " + drawn); Theme.Force(ThemeKind.Dark, true);
            var w = new AnswerView(); UiMonitor a = Screen(0, 0, 1920, 1080, 1); w.Set("Merhaba", a); FrameworkElement who = new Border(); w.Take(who); c.That(w.Seat.Children.Count == 1 && w.Seat.Children[0] == who, "a character takes the place of the ball"); var other = new Grid(); w.Seat.Children.Clear(); other.Children.Add(who); w.Take(null); w.Take(who); c.That(other.Children.Count == 0 && w.Seat.Children[0] == who, "also when it stood somewhere else"); w.Take(null); c.That(w.Seat.Children[0] is AnswerBall, "without one the ball is back");
            foreach (Button b in new[] { w.Copy, w.Pin, w.Close }) c.That(!b.Focusable && AutomationProperties.GetName(b).Length > 3, "the buttons have names and take no keyboard"); c.Equal(0, w.Root.Children.OfType<UIElement>().Count(delegate(UIElement e) { return e.Focusable; }), "nothing in the card takes the keyboard");
            w.Set(page, a); w.Set(page, a); var time = Stopwatch.StartNew(); for (int i = 0; i < 10; i++) w.Set(page + i, a); double lay = time.Elapsed.TotalMilliseconds / 10; c.That(lay < 60, "a page is laid out in " + lay.ToString("0.0") + " ms");
        }

        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint a);
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        static void Window(Check c)
        {
            Theme.Force(ThemeKind.Dark, true); double scale = 1; UiNative.PretendMonitors = delegate { return new List<UiMonitor> { new UiMonitor { Device = "X", Bounds = new Rect(-20000, -20000, 1920, 1080), Work = new Rect(-20000, -20000, 1920, 1032), Scale = scale, Primary = true } }; };
            string heard = null; Action<string> before = ScreenReader.Heard; ScreenReader.Heard = delegate(string s) { heard = s; }; IntPtr front = UiNative.GetForegroundWindow(); var bar = new Rect(-19118, -19014, 156, 34); long now = 0; string copied = null; var talks = new List<bool>();
            try
            {
                using (var card = new AnswerCard { Bar = delegate { return bar; }, Front = delegate { return IntPtr.Zero; }, ToClipboard = delegate(string s) { copied = s; } })
                {
                    card.Talking = delegate(bool on) { talks.Add(on); }; card.Prepare(); c.That(card.Handle != IntPtr.Zero && !IsWindowVisible(card.Handle) && card.ScreenRect.IsEmpty, "nothing is visible before the first answer");
                    int ex = GetWindowLong(card.Handle, -20); c.That((ex & 0x08000000) != 0 && (ex & 0x80) != 0 && (ex & 0x40000) == 0 && (ex & 8) != 0, "never active, not in the taskbar, always in front"); uint hidden; c.That(!GetWindowDisplayAffinity(card.Handle, out hidden) || hidden == 0x11 || hidden == 0, "affinity"); c.Equal(hidden == 0x11, AnswerCard.IsHidden(card.Handle), "in no picture of the screen"); c.That(!AnswerCard.IsHidden(IntPtr.Zero) && !AnswerCard.IsHidden(new IntPtr(12)), "other windows are in it");
                    var clock = Stopwatch.StartNew(); long first = -1; card.Drawn = delegate { if (first < 0) first = clock.ElapsedMilliseconds; now++; }; card.Answer("Merhaba! **Ne** yapalım?", null); c.That(Until(delegate { return first >= 0 && IsWindowVisible(card.Handle); }, 3000), "the card comes"); c.That(first < 400, "the first words after " + first + " ms");
                    c.That(!card.ScreenRect.IsEmpty && !LabelPlacer.Cuts(card.ScreenRect, bar) && card.View.Page.Plain == "Merhaba! Ne yapalım?", "above the bar"); c.Equal("Merhaba! Ne yapalım?", heard, "a screen reader hears the words"); c.That(Until(delegate { return talks.Count == 2; }, 3000) && talks[0] && !talks[1], "the companion talks and stops"); c.That(Until(delegate { return !card.Moving; }, 3000), "then nothing moves any more"); long frames = now; Thread.Sleep(60); Until(delegate { return false; }, 30); c.Equal(frames, now, "and nothing is drawn");
                    UiNative.RECT r; UiNative.GetWindowRect(card.Handle, out r); c.That(UiNative.ToRect(r).Contains(card.ScreenRect), "the window holds the card"); c.Equal(new IntPtr(3), SendMessage(card.Handle, 0x21, IntPtr.Zero, IntPtr.Zero), "a click does not make it active");

                    Rect one = card.ScreenRect; card.Answer(page, null); c.That(Until(delegate { return card.View.Scrolls && !card.Moving; }, 4000) && card.ScreenRect.Bottom == one.Bottom && card.ScreenRect.Height > one.Height, "the next answer takes its place"); card.View.Scroll.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, -120) { RoutedEvent = UIElement.PreviewMouseWheelEvent }); c.That(Until(delegate { return Math.Abs(card.View.Scroll.VerticalOffset - 72) < 1 && !card.Moving; }, 3000), "the wheel scrolls: " + card.View.Scroll.VerticalOffset); var spot = VisualTreeHelper.HitTest(card.View.Root, card.View.Scroll.TranslatePoint(new Point(120, 60), card.View.Root)); c.That(spot != null && card.View.Scroll.IsAncestorOf(spot.VisualHit), "also between the letters"); card.View.Copy.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); c.That(copied != null && copied.StartsWith("Yapraktaki klorofil") && !copied.Contains("**"), "copy takes all of it"); card.View.Pin.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); c.That(card.Clock.Pinned, "pinned"); Until(delegate { return !card.Moving; }, 2000);
                    bar = new Rect(-19260, -19200, 440, 220); card.Status(StatusKind.Working); c.That(Until(delegate { return !LabelPlacer.Cuts(card.ScreenRect, bar); }, 3000), "the card makes room for a bar that grows"); bar = new Rect(-19118, -19014, 156, 34);
                    card.MakeWay(new Point(-19990, -19990)); c.Equal(0, GetWindowLong(card.Handle, -20) & 0x20, "a click elsewhere does not concern it"); Rect s = card.ScreenRect; card.MakeWay(new Point(s.X + 20, s.Y + 20)); c.That((GetWindowLong(card.Handle, -20) & 0x20) != 0, "a click under it goes through at once"); c.That(Until(delegate { return (GetWindowLong(card.Handle, -20) & 0x20) == 0; }, 4000) && !card.ScreenRect.IsEmpty, "then it can be used again");
                    scale = 1.5; SendMessage(card.Handle, UiNative.WM_DISPLAYCHANGE, IntPtr.Zero, IntPtr.Zero); c.That(Until(delegate { UiNative.GetWindowRect(card.Handle, out r); return r.Right - r.Left == 1014; }, 3000), "another scale"); c.That(UiNative.ToRect(r).Contains(card.ScreenRect), "the card fits again");
                    card.View.Close.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); c.That(card.ScreenRect.IsEmpty, "closed at once for everybody who asks"); c.That(Until(delegate { return !IsWindowVisible(card.Handle); }, 3000), "and gone after it faded"); card.Close(); card.MakeWay(new Point(0, 0)); card.MakeWay(null); card.Status(StatusKind.Done); Until(delegate { return false; }, 20);
                    card.Answer("  ", null); card.Answer(null, null); Until(delegate { return false; }, 30); c.That(!IsWindowVisible(card.Handle), "nothing to say, no card"); card.Answer("bir", null); card.Answer("iki", new Rect(-19100, -19900, 50, 20)); c.That(Until(delegate { return IsWindowVisible(card.Handle) && card.View.Page.Plain == "iki"; }, 3000), "two at once: the newer one"); card.MakeWay(null); c.That(Until(delegate { return !IsWindowVisible(card.Handle); }, 3000), "it goes when the whole window is needed");
                    Theme.Force(ThemeKind.Light, false); talks.Clear(); card.Answer("Hareket yok", null); c.That(Until(delegate { return IsWindowVisible(card.Handle); }, 3000) && !card.Moving && card.View.Root.Opacity == 1, "without motion it simply stands there"); c.Equal("True False", string.Join(" ", talks.Select(delegate(bool b) { return b.ToString(); }).ToArray()), "the companion too"); card.Close(); c.That(Until(delegate { return !IsWindowVisible(card.Handle); }, 3000), "and goes at once");
                    TextBlock echo = new TextBlock { Text = "Hareket yok" }; heard = null; ScreenReader.Told = "Hareket yok"; ScreenReader.Say(echo); c.Equal(null, heard, "the echo in the bar is not read a second time"); ScreenReader.Say(echo); c.Equal("Hareket yok", heard, "later the same words are"); ScreenReader.Told = "x"; heard = null; ScreenReader.Say(echo); c.Equal("Hareket yok", heard, "other words are read");
                    bool shows = true; card.Through = delegate { return shows; }; card.Answer("Seni izliyorum", null); c.That(Until(delegate { return !card.ScreenRect.IsEmpty && (GetWindowLong(card.Handle, -20) & 0x20) != 0; }, 3000), "while the user shows a job every click goes through the card");
                    shows = false; c.That(Until(delegate { return (GetWindowLong(card.Handle, -20) & 0x20) == 0; }, 3000), "afterwards it can be used again"); card.Close(); Until(delegate { return !IsWindowVisible(card.Handle); }, 3000);
                    // dragged by the user
                    string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "suzul-places-" + Guid.NewGuid().ToString("N") + ".json");
                    try
                    {
                        scale = 1; card.Places = new ChosenPlaces(file); card.Working = delegate { return card.Handle; }; card.Answer("Sürükle beni", null); c.That(Until(delegate { return !card.ScreenRect.IsEmpty && card.View.Page.Plain == "Sürükle beni"; }, 3000), "a card to drag"); Rect at = card.ScreenRect;
                        card.Drag(new Vector(2, 1)); card.Drop(); c.That(card.ScreenRect == at && card.Places.Count == 0, "a click with a shaking hand moves nothing"); card.Drag(new Vector(-300, -200)); c.That(card.ScreenRect.X == at.X - 300 && card.ScreenRect.Y == at.Y - 200, "it follows the hand");
                        card.Drag(new Vector(-9000, -9000)); c.That(card.ScreenRect.X == -20000 && card.ScreenRect.Y == -20000, "never beyond the screen"); card.Drag(new Vector(-300, -200)); Rect put = card.ScreenRect; card.Drop(); c.Equal(1, card.Places.Count, "the place is remembered for this program");
                        UiNative.GetWindowRect(card.Handle, out r); c.That(UiNative.ToRect(r).Contains(put), "the window went with it"); card.Close(); Until(delegate { return !IsWindowVisible(card.Handle); }, 3000); card.Answer("Yine ben", null); c.That(Until(delegate { return !card.ScreenRect.IsEmpty; }, 3000), "it comes again");
                        c.That(Math.Abs(card.ScreenRect.X - put.X) < 40 && Math.Abs(card.ScreenRect.Y - put.Y) < 40, "at the place the user chose: " + card.ScreenRect + " for " + put); c.Equal(1, new ChosenPlaces(file).Count, "also after a restart");
                    }
                    finally { System.IO.File.Delete(file); }
                }
                uint owner; IntPtr active = UiNative.GetForegroundWindow(); c.That(active == front || UiNative.GetWindowThreadProcessId(active, out owner) == 0 || owner != (uint)Process.GetCurrentProcess().Id, "it never becomes the active window");
            }
            finally { UiNative.PretendMonitors = null; ScreenReader.Heard = before; ScreenReader.Told = null; }
        }
    }
}
