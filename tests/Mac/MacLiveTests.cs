// The real thing: programs of a real Mac are opened, read, clicked and written in. Runs only when it is asked for by name, because it takes over the mouse:
//   suzul-tests MacLive
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    static class MacLiveTests
    {
        sealed class Blank : IOverlay
        {
            public void Glide(Point from, Point to, int ms) { } public void Ripple(Point at) { } public void Box(Rect area, string label, int ms) { } public void Circle(Rect area, string label, int ms) { } public void Arrow(Point to, string label, int ms) { } public void Note(string text, Rect? near, int ms) { } public void HidePointer() { } public void Clear() { } public bool IsOwnWindow(IntPtr h) { return false; }
        }

        public static void Run(Check c)
        {
            if (!OperatingSystem.IsMacOS() || !Environment.GetCommandLineArgs().Skip(1).Any(a => a.StartsWith("MacLive", StringComparison.OrdinalIgnoreCase))) { c.That(true, "only on a Mac, by name"); return; }
            Say("may use the computer: " + Mac.Trusted() + ", may see the screen: " + Mac.MaySee() + ", may hear: " + Mac.sz_may_hear()); Settings.Current.Language = "en";
            Part(c, "Pieces", Pieces); if (!Mac.Trusted()) { c.That(false, "this Mac does not let the test use other programs"); return; }
            Part(c, "Writing", Writing); Part(c, "Calculator", Calculator); Part(c, "Menus", Menus); Part(c, "Windows", Windows); Part(c, "Pictures", Seeing); Part(c, "Files", Files); Part(c, "SettingsPages", Pages); Part(c, "Safari", delegate(Check k) { Browser(k, "Safari"); }); Part(c, "Chrome", delegate(Check k) { Browser(k, "Google Chrome"); }); Part(c, "Finder", Finder); Picture("the end");
        }
        static void Say(string s) { Console.WriteLine("  " + s); }
        static void Part(Check c, string name, Action<Check> work)
        {
            var clock = Stopwatch.StartNew(); try { work(c); } catch (Exception e) { c.That(false, name + " crashed: " + e); Picture(name); } Say(name + ": " + clock.ElapsedMilliseconds + " ms");
        }
        static void Picture(string name) { string folder = Environment.GetEnvironmentVariable("SUZUL_PICTURES"); if (string.IsNullOrEmpty(folder)) return; Directory.CreateDirectory(folder); try { if (!Mac.SavePicture(Path.Combine(folder, new string(name.Select(x => char.IsAsciiLetterOrDigit(x) ? x : '-').ToArray()) + ".png"))) Say("no picture: " + name); } catch (Exception e) { Say("no picture: " + e.Message); } }

        static void Pieces(Check c)
        {
            List<ScreenArea> s = new Placer().Screens(); c.That(s.Count > 0 && s[0].Bounds.Width > 300 && s[0].Bounds.X == 0 && s[0].Bounds.Y == 0 && s[0].Work.Height < s[0].Bounds.Height, "screens: " + string.Join(" | ", s.Select(x => x.Bounds + " work " + x.Work)));
            Say("windows: " + string.Join(", ", Native.TopWindows().Take(12).Select(h => Native.ProcessName(h) + " “" + Native.Title(h) + "” " + Native.Area(h))));
            var apps = new Desk().ReadApps(); c.That(apps.Count > 20, "programs: " + apps.Count); foreach (string n in new[] { "Calculator", "TextEdit", "System Settings", "Finder", "Notepad", "File Explorer" }) c.That(apps.Exists(a => a.Name == n), "a program called " + n);
            Point before = Mac.Cursor(); Mac.sz_move(300, 300); Thread.Sleep(60); Point now = Mac.Cursor(); c.That(Math.Abs(now.X - 300) < 2 && Math.Abs(now.Y - 300) < 2, "the mouse goes there: " + now); Mac.sz_move(before.X, before.Y);
            c.That(ClipboardWork.Set("Süzül ışığı 😀"), "a text goes on the clipboard"); c.Equal("Süzül ışığı 😀", Mac.ClipText(), "and comes back"); int kept = Mac.sz_clip_keep(); c.That(kept != 0 && Mac.ClipSet("secret for a moment", true) && Mac.ClipSecret(), "lent for a moment"); Mac.ClipBack(kept, true); c.Equal("Süzül ışığı 😀", Mac.ClipText(), "as it was before");
            byte[] secret = Mac.Crypt(new byte[] { 1, 2, 3 }, "a", true); c.That(secret != null && secret.Length > 3, "the keychain has a key for Süzül"); if (secret != null) { byte[] open = Mac.Crypt(secret, "a", false); c.That(open != null && open.SequenceEqual(new byte[] { 1, 2, 3 }), "and opens what it closed"); c.That(Mac.Crypt(secret, "b", false) == null, "under its own name only"); }
            c.Equal("后视窗", Mac.Simplified("後視窗"), "Chinese letters"); c.That(Mac.LastWord("我喜欢北京") == 2, "the last Chinese word: " + Mac.LastWord("我喜欢北京"));
            var m = new Machine(); int p, left; bool plugged; m.Battery(out p, out plugged, out left); Say("battery " + p + " " + plugged + ", loudness " + m.Loudness() + ", disks " + string.Join(", ", m.Disks().Select(d => d.Name + " " + Math.Round(d.Free / 1e9) + " GB free")) + ", up " + Math.Round(m.UpSeconds()) + " s, voice for en-US " + Mac.HasVoice("en-US") + ", tr-TR " + Mac.HasVoice("tr-TR"));
            foreach (string k in new[] { "a", "ç", "+", "[", "/", "?" }) Say("key for " + k + ": " + Mac.sz_key_for(k[0]));
            c.Equal(true, Spelling.Knows("window"), "a word that exists"); c.Equal(false, Spelling.Knows("wimdxow"), "a word that does not");
        }

        // ---- a whole Süzül without its windows
        sealed class Room { public readonly Eyes Eyes = new Eyes(h => false); public readonly Hands Hands; public readonly List<string> Asked = new List<string>(); public bool Yes = true; public Room() { Hands = new Hands(Eyes, new Blank(), delegate(string q, Func<bool> stop) { Asked.Add(q); return Yes; }); } }
        static PlanResult Do(Check c, Room r, string plan, string name)
        {
            var clock = Stopwatch.StartNew(); PlanResult x = r.Hands.Run(plan, new PlanContext()); Say((x.Ok ? "ok   " : "NOT  ") + clock.ElapsedMilliseconds + " ms  " + plan.Replace("\n", " · ") + (x.Ok ? "" : "   -> " + x.Error)); c.That(x.Ok, name + ": " + x.Error); if (!x.Ok) { Picture(name); Say("  sees: " + string.Join(", ", r.Eyes.List(false).Take(40).Select(e => e.Kind + " " + e.Name))); } return x;
        }
        static string InBox(Room r) { FocusInfo f = new Desk().Focus(null); return f == null ? null : new Desk().Read(f.Source, null); }

        static void Writing(Check c)
        {
            var r = new Room(); Do(c, r, "open: TextEdit", "opens TextEdit"); Thread.Sleep(800); Do(c, r, "key: ctrl+n", "a new document"); Thread.Sleep(700);
            Do(c, r, "type: Merhaba dünya, çığ öşü 😀 teh acn", "writes"); string s = InBox(r); c.That(s != null && s.StartsWith("Merhaba dünya, çığ öşü 😀 teh acn", StringComparison.Ordinal), "the text is there, and nobody corrected it: [" + s + "]"); Do(c, r, "key: enter\ntype: ikinci satır\nkey: ctrl+a", "a second line"); Picture("textedit");
            Do(c, r, "key: ctrl+a\nread: selection", "reads the selection"); PlanResult p = r.Hands.Run("key: ctrl+a\nread: selection", new PlanContext()); c.That((p.Read ?? "").Contains("çığ öşü"), "the selection: " + p.Read + " " + p.Error);
            Do(c, r, "replace: İkinci metin, daha uzun bir cümle.", "replaces it"); Thread.Sleep(200); c.That((InBox(r) ?? "").Contains("İkinci metin"), "the new text: " + InBox(r)); Do(c, r, "key: ctrl+z", "takes it back"); Do(c, r, "key: end\ntype:  Son.", "goes to the end"); c.That((InBox(r) ?? "").EndsWith("Son.", StringComparison.Ordinal), "at the end: " + InBox(r));
            c.That(r.Eyes.List(false).Count > 5, "controls of TextEdit: " + r.Eyes.List(false).Count);
        }

        static void Calculator(Check c)
        {
            var r = new Room(); Do(c, r, "open: Calculator", "opens the calculator"); Thread.Sleep(600); List<UiElement> l = r.Eyes.List(false); Say("calculator: " + string.Join(", ", l.Take(40).Select(e => e.Kind + " " + e.Name + (e.Bounds.Width > 0 ? "" : " (no size)"))));
            Do(c, r, "key: esc\nclick: 7\nclick: 5", "presses numbers"); Picture("calculator"); List<string> t = new Desk().TextsNear(new Desk().Focus(null) == null ? null : new Desk().Focus(null).Source, null); Say("near: " + string.Join(" | ", t.Take(12))); var words = r.Eyes.List(true).Where(e => e.Kind == "text").Select(e => e.Name).ToList(); c.That(l.Count > 10, "buttons of the calculator: " + l.Count); Say("read: " + string.Join(" | ", words.Take(20))); c.That(words.Concat(t).Any(w => w.Replace(",", "").Contains("75")), "it shows 75");
        }

        static void Menus(Check c)
        {
            var r = new Room(); Do(c, r, "open: TextEdit", "TextEdit to the front"); c.That(NativeMenu.Top(new Desk().Foreground()).Contains("file"), "the menu bar: " + string.Join(", ", NativeMenu.Top(new Desk().Foreground())));
            Do(c, r, "menu: Edit > Select All", "a command of the menu bar"); Do(c, r, "menu: Format > Font > Bold", "one that lies deeper"); PlanResult p = r.Hands.Run("menu: File > Fly to the moon", new PlanContext()); c.That(!p.Ok, "one that does not exist: " + p.Error);
        }

        static void Windows(Check c)
        {
            var r = new Room(); Do(c, r, "open: TextEdit\nwindow: left", "to the left half"); Thread.Sleep(300); IntPtr h = r.Eyes.Target; Rect a = Native.Area(h), w = new Placer().Screens()[0].Work; c.That(Math.Abs(a.Width - w.Width / 2) < 30 && a.X < 10, "left half: " + a + " of " + w); Do(c, r, "window: maximize", "large"); Thread.Sleep(600); Say("large: " + Native.Area(h)); Do(c, r, "window: restore", "as before"); Thread.Sleep(600); Rect back = Native.Area(h); c.That(Layout.Near(back, a), "it is where it was: " + back + ", before " + a);
            Do(c, r, "arrange: TextEdit | Calculator", "side by side"); Thread.Sleep(400); IntPtr k = r.Eyes.Windows("Calculator").FirstOrDefault(); back = Native.Area(h); c.That(back.X < 10 && back.Width < w.Width * 0.6 && Native.Area(k).Right > w.Width * 0.9, "both are seen: " + back + " and " + Native.Area(k)); Picture("side-by-side"); Do(c, r, "window: minimize", "small"); Thread.Sleep(700); Do(c, r, "open: TextEdit", "back again"); IntPtr now = new Desk().Foreground(); c.That(Native.ProcessName(now) == "textedit" && !Native.IsIconic(now), "TextEdit is back: " + Native.ProcessName(now) + " “" + Native.Title(now) + "”");
        }

        static void Seeing(Check c)
        {
            var r = new Room(); Do(c, r, "open: TextEdit", "TextEdit to the front"); byte[] j = r.Eyes.Capture(1200); c.That(j != null && j.Length > 3000 && j[0] == 0xFF && j[1] == 0xD8, "a picture of the window: " + (j == null ? 0 : j.Length)); string folder = Environment.GetEnvironmentVariable("SUZUL_PICTURES"); if (j != null && !string.IsNullOrEmpty(folder)) File.WriteAllBytes(Path.Combine(folder, "window.jpg"), j);
            var clock = Stopwatch.StartNew(); List<OcrLine> l = Mac.Read(r.Eyes.Target.ToInt64(), null, "tr-TR"); c.That(l != null && l.Count > 0, "words in the picture"); if (l != null) Say("read in " + clock.ElapsedMilliseconds + " ms: " + string.Join(" / ", l.Take(8).Select(x => x.Text + " " + x.Bounds))); int[] tiny = Mac.Tiny(new Placer().Screens()[0].Bounds, 96, 54); c.That(tiny != null && tiny.Distinct().Count() > 3, "the tiny picture of the screen");
        }

        static void Files(Check c)
        {
            string down = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"); Directory.CreateDirectory(down); string f = Path.Combine(down, "suzul-deneme-belgesi.txt"); File.WriteAllText(f, "deneme"); var clock = Stopwatch.StartNew(); List<FoundFile> l = new FileFinder().Find(new FileWish { Name = "suzul deneme belgesi", Where = "downloads" }, null); c.That(l.Exists(x => x.Name == "suzul-deneme-belgesi.txt"), "finds a new file: " + string.Join(", ", l.Take(5).Select(x => x.Name))); Say("files in " + clock.ElapsedMilliseconds + " ms"); File.Delete(f);
        }

        /// <summary>A small page with a form, in a browser that is on the Mac.</summary>
        static void Browser(Check c, string browser)
        {
            if (!Directory.Exists("/Applications/" + browser + ".app")) { Say(browser + " is not here"); return; } string f = Path.Combine(Path.GetTempPath(), "suzul-form.html");
            File.WriteAllText(f, "<!doctype html><meta charset=utf-8><title>Deneme formu</title><style>body{font:18px sans-serif;padding:40px}input,button{font-size:18px;margin:8px}</style><h1>Deneme formu</h1><label>Adın <input id=a></label><br><label><input type=checkbox id=b> Haber ver</label><br><button onclick=\"document.getElementById('c').textContent='Merhaba '+document.getElementById('a').value+(document.getElementById('b').checked?', haber verilecek':'')\">Selamla</button><p id=c>Boş</p><div style='height:1600px'></div><button>En alttaki</button>");
            bool came = Process.Start(new ProcessStartInfo("/usr/bin/open") { ArgumentList = { "-a", browser, f }, UseShellExecute = false }).WaitForExit(40000); if (!came) { Picture(browser + " does not open"); c.That(false, browser + " did not open within 40 s"); return; } var r = new Room(); for (int i = 0; i < 40 && !Native.Title(new Desk().Foreground()).Contains("Deneme formu"); i++) Thread.Sleep(300); Thread.Sleep(1200); IntPtr h = new Desk().Foreground(); Say(browser + ": “" + Native.Title(h) + "” " + Native.ProcessName(h) + " " + Native.Area(h)); r.Eyes.Target = h;
            Say("  sees: " + string.Join(", ", r.Eyes.List(false).Take(60).Select(e => e.Kind + " " + e.Name))); Rect full = Native.Area(h); int hit, layer; long top = Mac.WindowAt(full.X + full.Width / 2, full.Y + full.Height / 2, out hit, out layer); for (int i = 0; i < 25 && !r.Eyes.List(false).Exists(e => e.Name == "Selamla"); i++) Thread.Sleep(300); Say("  page: " + string.Join(", ", r.Eyes.List(false).Take(60).Select(e => e.Kind + " " + e.Name))); Say("  in front: " + Native.NameOf(Native.FrontPid())); Say("  in the middle: " + Mac.Stack(full.X + full.Width / 2, full.Y + full.Height / 2) + "; a click reaches " + top + " layer " + layer + ", the page is " + h); Do(c, r, "type: [Adın] = Ayşe", browser + ": fills a box by its name"); Do(c, r, "on: Haber ver", browser + ": ticks a box"); Do(c, r, "on: Haber ver", browser + ": and leaves it so"); Do(c, r, "click: Selamla", browser + ": presses a button"); Thread.Sleep(400);
            var all = Mac.Controls(h.ToInt64(), 2, false, 3000).Select(d => Mac.Text(d, "n")).ToList(); c.That(all.Any(t => t.Contains("Merhaba Ayşe, haber verilecek")), browser + ": the page says: " + string.Join(" | ", all.Take(12))); Do(c, r, "scroll: down 10", browser + ": scrolls"); Do(c, r, "key: ctrl+l", browser + ": goes to the address bar"); Picture(browser); Do(c, r, "key: esc", browser + ": and out of it"); Do(c, r, "close: " + browser, browser + ": is closed");
        }

        static void Finder(Check c)
        {
            var r = new Room(); Do(c, r, "open: File Explorer", "the file explorer of Windows is Finder"); Thread.Sleep(900); c.That(Native.ProcessName(new Desk().Foreground()) == "finder", "Finder is in front: " + Native.ProcessName(new Desk().Foreground())); Do(c, r, "menu: Go > Downloads", "a folder by the menu bar"); Thread.Sleep(900); Picture("finder"); Say("  sees: " + string.Join(", ", r.Eyes.List(false).Take(40).Select(e => e.Kind + " " + e.Name)));
        }

        static void Pages(Check c) { var r = new Room(); Do(c, r, "open: ms-settings:display", "a page of the settings"); Thread.Sleep(1500); Picture("settings"); c.That(Native.ProcessName(new Desk().Foreground()) == "systemsettings", "the settings are in front: " + Native.ProcessName(new Desk().Foreground())); Do(c, r, "close: System Settings", "and closed"); }
    }
}
