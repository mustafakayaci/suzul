// What people say to Süzül in English, on an English Windows, and the first hour of somebody who has just installed it: English is the language Süzül starts with.
// A row is "sentence => what happens", and behind a second "=>" what happens when it was heard and not typed, because then small slips are repaired.
// "yt:" before a sentence means that YouTube is in front. EnglishSentences.cs has the sentences.
//   a plan as it is     open: Calculator        say       Süzül answers by itself           -    the brain gets it, in the user's own words
//   file, timers ...    the part of Süzül that takes it   remind, later, watch               what would be set
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
#if !MAC
using System.Windows.Controls;
#endif
using System.Windows.Media;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public static partial class EnglishTests
    {
        static readonly string[] apps = "Google Chrome|Notepad|Calculator|Settings|File Explorer|Spotify|Word|Excel|PowerPoint|WhatsApp|Discord|Steam|Paint|Calendar|Camera|Photos|Clock|Weather|Control Panel|Task Manager|Sticky Notes|Media Player|Snipping Tool|Microsoft Store|VLC media player|Visual Studio Code|Outlook|Microsoft Edge|Firefox|Zoom Workplace|Microsoft Teams|OneNote|Adobe Premiere Pro 2027|Adobe After Effects 2027|Adobe Photoshop 2027|Adobe Media Encoder 2027".Split('|');
        static readonly DateTime now = new DateTime(2026, 3, 4, 14, 5, 0);                    // a Wednesday
        static readonly Dictionary<string, string> places = new Dictionary<string, string> { { "pr", "adobe premiere pro|Adobe Premiere Pro 2027 - Edit.prproj *" }, { "ae", "afterfx|Adobe After Effects 2027 - project.aep" }, { "ps", "photoshop|picture.psd @ 66.7% (RGB/8)" }, { "yt", "chrome|Cat video - YouTube - Google Chrome" }, { "ch", "chrome|News - Google Chrome" }, { "wd", "winword|Document1 - Word" }, { "me", "adobe media encoder|Adobe Media Encoder 2027" }, { "ex", "explorer|Downloads" }, { "vs", "code|main.cs - Visual Studio Code" }, { "xl", "excel|Book1 - Excel" } };

        sealed class Quiet : Sights
        {
            public override List<string> Unfinished() { return new List<string> { @"C:\Downloads\film.mp4.crdownload" }; } public override Dictionary<string, long> FilesIn(string folder) { return new Dictionary<string, long>(); } public override long SizeOf(string path) { return 1000000; } public override List<string> FreshMedia() { return new List<string>(); } protected override string LogFile() { return null; }
            public override List<Proc> Programs() { return new List<Proc>(); } public override List<IntPtr> Copying() { return new List<IntPtr>(); } public override IntPtr Named(string program) { return IntPtr.Zero; }
        }
        sealed class Shown : IRecording
        {
            public Action<int, string> Changed { get; set; } public Action Ended { get; set; } public void Start() { } public void Own(string plan) { } public bool DropLast() { return true; } public void Dispose() { }
            public Recorded End() { return new Recorded { Steps = new List<LessonStep> { new LessonStep { Do = "open: Chrome" }, new LessonStep { Do = "click: Reports", At = new LessonPlace { Program = "chrome", Kind = "button" } }, new LessonStep { Do = "type: [Month] = March 2026" } }, Missed = new List<string>(), Why = "asked" }; }
        }

        /// <summary>Everything Süzül has, connected as in Program.cs, on a PC that speaks English.</summary>
        sealed class Room : IDisposable
        {
            public readonly Helpers H; readonly Intents I;
            public Room()
            {
                string home = Path.Combine(Settings.Home, "english-" + Guid.NewGuid().ToString("N").Substring(0, 8)); H = new Helpers(home); I = new Intents(H);
                H.Watch.ByHand = true; H.Watch.Look = new Quiet(); H.Learner = new Learner(H.Routines) { Begin = delegate { return new Shown(); } }; H.Names = new NameBook(Path.Combine(home, "names.json")) { Follow = H.Follow }; H.Names.IsCommand = delegate(string s) { return NameBook.Means(s, I, Context("", InputSource.Typed)); }; H.Copies = new CopyHistory { Testing = true }; H.Pictures = new PictureText(null);
            }
            static IntentContext Context(string place, InputSource source)
            {
                var c = new IntentContext { Source = source, Now = now }; string w; if (places.TryGetValue(place, out w)) { c.Program = w.Split('|')[0]; c.Title = w.Substring(c.Program.Length + 1); } foreach (string x in apps) c.Apps.Add(new AppEntry { Name = x, Id = x });
                c.WindowNames = delegate { return new List<string> { "Chrome", "Notepad", "Spotify", "WhatsApp", "Adobe Premiere Pro 2027" }; };
                c.Elements = delegate { return "Save:button|Send:button|Search:edit|Add to cart:button|Comments:tab|Like:button|File name:edit".Split('|').Select(delegate(string n, int i) { string[] p = n.Split(':'); return new UiElement { Name = p[0], Norm = TextTools.Norm(p[0]), Kind = p[1], Bounds = new Rect(10, 10 + i * 40, 60, 20) }; }).ToList(); }; return c;
            }
            public string Of(string words, InputSource source)
            {
                string place = ""; if (words.Length > 4 && words[2] == ':' && places.ContainsKey(words.Substring(0, 2))) { place = words.Substring(0, 2); words = words.Substring(3).Trim(); }
                IntentContext c = Context(place, source); IntentResult r = I.Resolve(words, c); if (r.Plan != null) return r.Plan.Replace("\n", " ; "); if (r.Reply != null) return "say"; if (r.Instead != null) return "instead"; if (r.Act == null) return "-";
                foreach (string way in new[] { words }.Concat(Spoken.Ways(words))) { string part = Part(way, c); if (part != null) return part; } return "pc";
            }
            string Part(string words, IntentContext c)
            {
                List<Word> l = Polite.Strip(Word.Read(words));
                if (H.Watch.Resolve(l, words, c) != null) { WatchWish w = H.Watch.Parse(l, words, c); return w == null ? "watch" : "watch: " + (w.Renderer != null ? w.Renderer.Name : w.Kind == "percent" ? w.Percent + "%" : w.Kind + (w.Program != null ? " " + w.Program : w.Text != null ? " " + w.Text : "")) + (w.Then == null ? "" : " | " + w.Then.Words); }
                if (H.Timers.Resolve(l, words, c) != null) return H.Timers.Step(l, words, c) ?? H.Timers.LaterStep(l, words, c) ?? "timers"; if (BrainWords.Resolve(Word.Read(words), c) != null) return "brain";
                return H.Learner.Resolve(l, words, I, c) != null ? "learn" : H.Names.Resolve(l, words, I, c) != null ? "word" : H.Copies.Resolve(l) != null ? CopyHistory.Step(l) ?? "copies" : H.Pictures.Resolve(l) != null ? "picture" : H.Routines.Teaching(l, words, I, c) != null || H.Routines.Managing(l, words, I, c) != null ? "routine" : H.Files.Resolve(l, words, c) != null || H.Files.Choice(l) != null ? "file" : null;
            }
            /// <summary>Says it and carries it out; the user agrees to every question.</summary>
            public string Say(string words)
            {
                IntentContext c = Context("", InputSource.Typed); c.Now = DateTime.Now; IntentResult r = I.Resolve(words, c); if (r.Act != null) r = r.Act(new ActContext { Ask = delegate { return true; } }) ?? new IntentResult(); if (r.Plan != null) { I.Starting(r.Plan, true, r.Lesson); I.Ended(true); } return r.Plan != null ? r.Plan.Replace("\n", " ; ") : r.Reply ?? r.Instead ?? "-";
            }
            public void Dispose() { H.Dispose(); }
        }

        public static void Run(Check c)
        {
            Settings was = Settings.Current; string language = was.Language; bool program = was.ProgramCommands; was.Language = "en"; was.ProgramCommands = true;
            try { Meaning(c); Readings(c); Files(c); Talk(c); Heard(c); Readme(c); Region(c); FirstHour(c); }
            finally { was.Language = language; was.ProgramCommands = program; }
        }

        static void Meaning(Check c)
        {
            c.That(sentences.Length >= 900, "enough sentences: " + sentences.Length);
            using (var r = new Room())
            {
                foreach (string row in sentences)
                {
                    string[] p = row.Split(new[] { " => " }, StringSplitOptions.None); c.Equal(p[1], r.Of(p[0], InputSource.Typed), "\"" + p[0] + "\""); c.Equal(p[p.Length - 1], r.Of(p[0], InputSource.Voice), "heard: \"" + p[0] + "\"");
                    c.That(p.Length < 3 || p[1] == "-" || p[2] == "-", "a sentence means the same typed and spoken: " + p[0]);
                }
                foreach (string s in brain.Split('|')) foreach (var by in new[] { InputSource.Typed, InputSource.Voice }) c.Equal("-", r.Of(s, by), "for the brain: " + s + ", " + by);
            }
        }

        /// <summary>Another wording is only tried when the rules knew nothing, and what the user dictates is never shortened.</summary>
        static void Readings(Check c)
        {
            Action<string, string> way = delegate(string said, string plain) { var l = Spoken.Ways(said); c.That(plain == "" ? l.Count == 0 : l.Contains(plain), "\"" + said + "\" is read as: " + string.Join(" / ", l)); };
            way("would you mind closing this window please", "close this window"); way("right, open Spotify", "open Spotify"); way("Could you fire up Word for me?", "open Word"); way("bring Chrome up", "open Chrome"); way("shut Spotify down", "close Spotify"); way("turn it up a notch", "turn it up a bit"); way("open Chrome and then fire up Word", "open Chrome and then open Word");
            way("open Chrome", ""); way("right click Save", ""); way("shut down the computer", ""); way("shut down my laptop", ""); way("kill everything", ""); way("write see you tomorrow mate", ""); way("so write see you tomorrow mate", "write see you tomorrow mate"); way("type thanks for me", ""); way("", "");
        }

        /// <summary>What a sentence about a file looks for. "Just" and "a" were once taken for a part of its name.</summary>
        static void Files(Check c)
        {
            foreach (string row in new[] { "open the pdf I just downloaded|pdf||downloads|latest", "open the file I just downloaded|||downloads|latest", "find a file called budget||budget||", "open the invoice I downloaded||invoice|downloads|", "open what I downloaded|||downloads|latest", "find the pdf called tax return|pdf|tax return||", "open the screenshot I just took|png||screenshots|latest", "where is my last screenshot|png||screenshots|latest", "open the budget file||budget||" })
            {
                string[] p = row.Split('|'); FileWish w = FileFinder.Parse(Word.Read(p[0]), p[0], now); c.Equal(string.Join("|", p.Skip(1)), w == null ? null : (w.Types == null ? "" : w.Types[0]) + "|" + w.Name + "|" + w.Where + "|" + (w.Latest ? "latest" : ""), "looks for: " + p[0]);
            }
            FileWish day = FileFinder.Parse(Word.Read("find the photo I took yesterday"), "find the photo I took yesterday", now); c.That(day != null && day.Name == "" && day.From == now.Date.AddDays(-1) && day.To == now.Date, "looks for: the photo of yesterday");
        }

        /// <summary>Whole conversations: every word that comes back is English.</summary>
        static void Talk(Check c)
        {
            using (var r = new Room())
            {
                Action<string, string> says = delegate(string words, string want) { string got = r.Say(words).Replace("\n", " / "); c.That(Regex.IsMatch(got, "^" + want + "$", RegexOptions.CultureInvariant), "\"" + words + "\" says: " + got); };
                says("do I have any reminders", @"No timers or reminders are set\."); says("remind me in 10 minutes to check the oven", @"I will remind you: check the oven · (today|tomorrow) at \d\d:\d\d"); says("set an alarm for 7", @"Alarm set: (today|tomorrow) at 07:00"); says("remind me to call mom at 5 pm on Friday", @"I will remind you: call mom · (\w+ at|\w+ \d+ at) 17:00"); says("remind me every weekday at 9 to stand up", "OK, every weekday at 09:00: stand up"); says("remind me every weekend at 10 to call Dad", "OK, on Saturdays and Sundays at 10:00: call Dad");
                says("what are my reminders", "These are set: / 1\\. .*"); says("cancel the alarm for 7", "Cancelled: alarm"); says("undo", "It is back: alarm .*"); says("cancel the reminder to call mom", "Cancelled: call mom"); says("clear all reminders", @"\d cancelled\."); says("remind me about this", "Remind you of what\\? .*");
                says("remind me to buy milk", "When shall I remind you\\? .*"); says("tomorrow at half past nine", "I will remind you: buy milk · tomorrow at 09:30"); says("set a timer", "How long\\? .*"); says("90 seconds", "Timer started: 1 minute 30 seconds · ends .*"); says("how much time is left", "These are set: / .*"); says("delete all timers", @"\d cancelled\.");
                says("open Spotify tomorrow at 8", "I will do it: “open Spotify” · tomorrow at 08:00"); says("what's scheduled", "“open Spotify” · tomorrow at 08:00"); says("cancel my scheduled commands", @"1 cancelled\.");
                says("tell me when the download is done", @"I am watching the download and will tell you when it is done\."); says("is the download done yet", "I am watching: download .*"); says("stop watching", "OK, I stopped watching: download .*");
                says("when I say work mode, open Chrome and Spotify", "Learned\\. Just say “work mode”\\."); says("start work mode", "open: Google Chrome ; open: Spotify"); says("rename work mode to office", "It is called “office” now\\."); says("what are my routines", "Your routines: / • office .*"); says("office", "open: Google Chrome ; open: Spotify"); says("delete the routine office", "I deleted the routine “office”.*"); says("undo", "“office” is back\\."); says("what does office do", "When you say “office” I do this: open Chrome and Spotify");
                says("when I say movie time turn the brightness down", "Learned\\. Just say “movie time”\\."); says("movie time", "system: brightness down");          // nobody says the comma
                says("watch me and learn", "I'm watching\\. .*"); says("done", @"\*\*Got it\.\*\* .* 1\. Open “Chrome” / 2\. Press “Reports” / 3\. Type “March 2026” into “Month” .*"); says("weekly report", "Saved\\. From now on, just say “weekly report”.*"); says("delete step 3", "Removed: .*"); says("yes", "open: Chrome ; click: Reports");
                says("when I say premier, I mean Premiere", "All right, when I hear “premier” I understand Premiere.*"); says("you misheard, I said open Spotify", "open: Spotify"); says("what words do you know", "Words I learned: / • Premiere .*");
                says("turn the brightness up", "system: brightness up"); says("a bit more", "system: brightness up 7"); says("close Chrome", "close: Chrome"); says("open it again", "open: Chrome");
                says("what's 45 times 12", "45 × 12 = 540"); says("what is 1,250 times 2.5", @"1,250 × 2\.5 = 3,125"); says("what have I copied", "You have not copied any text since Süzül started\\."); says("thanks", "(You're welcome|Any time|My pleasure|Glad to help)\\."); says("open your settings", "Press the slider icon in the bar.*");
            }
        }

        /// <summary>What the microphone brings: words that stop, what Whisper makes up in silence, the name, and the words that switch dictation.</summary>
        static void Heard(Check c)
        {
            foreach (string s in "Stop.|Stop it!|okay, stop|Stop, stop.|please stop|Stop talking.|stop listening".Split('|')) c.That(Transcript.IsStop(s), "stops: " + s); foreach (string s in "stop the music|stop the timer|stop watching|don't stop|bus stop|stop dictation".Split('|')) c.That(!Transcript.IsStop(s), "does not stop everything: " + s);
            foreach (string s in "Thanks for watching!|Thank you.|So.|Um.|you|Please like and subscribe.|I'll see you in the next video.|[Music]".Split('|')) c.Equal("", Transcript.Clean(s, ""), "nobody said that: " + s); foreach (string s in "So open Chrome.|Thank you, that's great.|Subscribe to this channel|The time".Split('|')) c.That(Transcript.Clean(s, "") != "", "somebody said that: " + s);
            foreach (string s in "Süzül, open Chrome|Hey Suzul, open Chrome.|Suzool open Chrome|Sue Zool, open Chrome|open Chrome, Süzül|Hi Suzuel open Chrome|Alright Süzül, open Chrome".Split('|')) { string rest; c.That(WakeName.Find(s, out rest) && rest == "open Chrome", "the name in: " + s + " -> " + rest); } foreach (string s in "open Chrome|Susan called|the soul of it|Sue is here".Split('|')) { string rest; c.That(!WakeName.Find(s, out rest), "no name in: " + s); }
            foreach (string s in "Start dictation.|Take dictation|Dictate.|Let me dictate|Type what I say".Split('|')) c.That(Dictation.IsStart(s), "starts dictation: " + s); foreach (string s in "I dictated a letter|the dictionary|type hello|dictators".Split('|')) c.That(!Dictation.IsStart(s), "no dictation: " + s);
            string before; c.Equal(DictationOrder.End, Dictation.Order("Stop dictation.", out before), "ends dictation"); c.Equal(DictationOrder.End, Dictation.Order("See you tomorrow. Stop dictation.", out before), "ends behind a text"); c.Equal("See you tomorrow.", before, "the text before it"); c.Equal(DictationOrder.DropPiece, Dictation.Order("Scratch that.", out before), "takes back"); c.Equal(DictationOrder.None, Dictation.Order("Delete it from the list", out before), "a sentence like any other");
        }

        /// <summary>What README.md and README.tr.md tell people to say is really understood here, but for the few sentences that are meant for the brain.</summary>
        static void Readme(Check c)
        {
            string repo = LanguageTests.Repo(); if (repo == null) return; Dictionary<string, string> front = new Dictionary<string, string> { { "Skip 10 seconds", "yt:" }, { "cut here", "pr:" }, { "buradan kes", "Pr@" }, { "arka planı sil", "Ps@" }, { "10 saniye ileri", "Yt@" } };
            string brains = "|Write a short thank-you note in Notepad|Show me where display scaling is|Tell me about the speed of light|translate this into Turkish|That was wrong|Not Defteri'ne kısa bir teşekkür mesajı yaz|Ekran ölçeği nerede, göster|Bana ışık hızını anlat|bunu İngilizceye çevir|Yanlış yaptın|";       // "that was wrong" is heard by the assistant itself, see BridgeTests
            foreach (string file in new[] { "README.md|## Try saying|en", "README.tr.md|## Neler diyebilirsin?|tr" })
            {
                string[] p = file.Split('|'); string text = File.ReadAllText(Path.Combine(repo, p[0])).Replace("\r", ""); int from = text.IndexOf(p[1], StringComparison.Ordinal), to = from < 0 ? -1 : text.IndexOf("\n## ", from + 5, StringComparison.Ordinal); c.That(to > 0, "the table of sentences in " + p[0]); if (to < 0) continue; int n = 0; Settings.Current.Language = p[2];
                using (var r = new Room()) using (var turkish = new SentencesTests.Room())
                    {
                    foreach (Helpers h in new[] { r.H, turkish.H })          // what the user has saved and taught before these sentences make sense
                    {
                        h.Saved = new SavedTexts(Path.Combine(Settings.Home, "readme-" + Guid.NewGuid().ToString("N") + ".json")); foreach (string name in new[] { "signature", "address", "imzam", "adresim" }) h.Saved.Add(name, "x"); foreach (string name in new[] { "weekly report", "rapor hazırla" }) h.Routines.Teach(name, new List<LessonStep> { new LessonStep { Do = "open: Excel" } });
                    }
                    foreach (string row in text.Substring(from, to - from).Split('\n').Where(x => x.StartsWith("|", StringComparison.Ordinal))) foreach (Match m in Regex.Matches(row.Split('|')[1], "“([^”]+)”"))
                        {
                            string s = m.Groups[1].Value, at; if (!front.TryGetValue(s, out at)) at = ""; n++; string got = p[2] == "en" ? r.Of(at + s, InputSource.Typed) : turkish.Of(s, at.TrimEnd('@'), InputSource.Typed); c.That((got == "-") == brains.Contains("|" + s + "|"), p[0] + " says “" + s + "”: " + got);
                        }
                    }
                c.That(n > 15, "sentences in " + p[0] + ": " + n); Settings.Current.Language = "en";
            }
        }

        /// <summary>Times and dates are written as Windows does in the country of the user, as far as it speaks English.</summary>
        static void Region(Check c)
        {
            var was = Settings.Region; DateTime t = new DateTime(2026, 3, 4, 14, 5, 0);
            try
            {
                foreach (string row in new[] { "en-US|2:05 PM|March 4|Wednesday, March 4, 2026", "en-GB|14:05|4 March|Wednesday, 4 March 2026", "tr-TR|14:05|March 4|Wednesday, March 4, 2026", "de-DE|14:05|March 4|Wednesday, March 4, 2026" })
                {
                    string[] p = row.Split('|'); var region = new CultureInfo(p[0], false); Settings.Region = delegate { return region; };
                    c.Equal(p[1], Settings.Clock(t), "time in " + p[0]); c.Equal(p[2], t.ToString(Settings.DayMonth, Settings.Culture), "day in " + p[0]); c.Equal(p[3], t.ToString(Settings.FullDate, Settings.Culture), "date in " + p[0]);
                }
                Settings.Region = delegate { return new CultureInfo("en-US", false); }; Settings.Current.Language = "de"; c.Equal("14:05", Settings.Clock(t), "German keeps its own time"); Settings.Current.Language = "en";
            }
            finally { Settings.Region = was; Settings.Current.Language = "en"; }
        }

        // ---- the first hour ------------------------------------------------------------------------------------------
#if !MAC
        /// <summary>A home without a file, everything as it comes: no word of another language in what is shown, said, listened for or told to the brain. Then the language is changed while it runs, and back.</summary>
        static void FirstHour(Check c)
        {
            c.Equal("en", new Settings().Language, "Süzül begins in English"); c.That(Dictation.Hint.StartsWith("English dictation"), "dictation begins in English");
            string repo = LanguageTests.Repo(); if (repo == null) { c.That(false, "the repository is found: start the tests in its folder"); return; } var own = new Dictionary<string, HashSet<string>>(); foreach (string code in new[] { "en", "tr", "de", "zh" }) own[code] = new HashSet<string>();
            foreach (var t in TextFinder.All(repo)) { own["en"].Add(t.En); own["tr"].Add(t.Tr); } foreach (string code in new[] { "de", "zh" }) own[code].UnionWith(Tongue.Open(code).Texts.Values);
            Exception bad = null; int seen = 0;
            var thread = new Thread(delegate()
            {
                try
                {
                    Theme.Force(ThemeKind.Light, false);
                    foreach (string code in new[] { "en", "de", "zh", "tr", "en" })
                    {
                        Settings.Current.Language = code; var foreign = new HashSet<string>(own.Where(x => x.Key != code).SelectMany(x => x.Value)); foreign.ExceptWith(own[code]);
                        foreach (string s in Seen()) { seen++; string t = Regex.Replace(s, "[Ss]üzül", ""); c.That(!foreign.Contains(s) && (code != "en" || !Regex.IsMatch(t, "[ıİşŞğĞ]|[\u3400-\u9FFF]") || s == "Türkçe" || s == "中文"), "shown in " + code + ", but it is another language: " + s); }
                    }
                    Settings.Current.Language = "en"; foreach (double width in new[] { 940.0, 720.0 }) foreach (string page in SettingsWindow.Pages) { var w = Page(page); Lay(w.Root, width, 2400); GermanTests.Whole(c, w.Root, page + " " + width); }          // nothing is cut off
                    Settings.Current.Language = "tr"; int caught = Seen().Count(x => own["tr"].Contains(x) && !own["en"].Contains(x)); c.That(caught > 100, "Turkish texts would have been noticed: " + caught);
                }
                catch (Exception e) { bad = e; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            }); thread.SetApartmentState(ApartmentState.STA); thread.Start(); thread.Join(); c.That(bad == null, "drawing: " + bad); c.That(seen > 600, "texts looked at: " + seen); Settings.Current.Language = "en";
        }
#else
        static void FirstHour(Check c) { }
#endif

#if !MAC
        /// <summary>The texts of the settings, the bar in all its states, and the cards.</summary>
        static IEnumerable<string> Seen()
        {
            var l = new List<string>();
            foreach (string page in SettingsWindow.Pages) { var w = Page(page); Lay(w.Root, 940, 2400); Texts(w.Root, l); }
            foreach (Action<BarModel> set in new Action<BarModel>[] { m => m.Hover = true, m => { m.Focused = true; m.Brain = false; }, m => { m.MicOn = true; m.Kind = StatusKind.Listening; }, m => m.Kind = StatusKind.Thinking, m => m.Kind = StatusKind.Working, m => m.Asked = new Question("?") }) { var v = new BarView(); v.Model.Brain = true; set(v.Model); if (v.Model.Asked != null) v.Model.Asked.Show(0); v.Refresh(100000, delegate { return 0; }, false); Lay(v.Root, 720, 360); Texts(v.Root, l); }
            foreach (Pack p in ProgramPacks.All) l.AddRange(p.Card().Split('\n').Where(x => x.StartsWith("- ", StringComparison.Ordinal)).SelectMany(x => x.Substring(2).Split(new[] { ", ", "、", "**: ", "**：", "**" }, StringSplitOptions.RemoveEmptyEntries)).Select(x => x.Trim()).Where(x => x.Length > 3));
            return l;
        }
        static SettingsWindow Page(string page) { var w = new SettingsWindow(new SettingsOptions { MemoryCount = delegate { return 23; }, ClearMemory = delegate { }, BrainConnected = delegate { return false; }, ResetBarPlace = delegate { }, ResetCardPlaces = delegate { }, ProjectUrl = "x" }); w.Go(page); return w; }
        static void Lay(FrameworkElement r, double w, double h) { r.Measure(new Size(w, h)); r.Arrange(new Rect(0, 0, w, h)); r.UpdateLayout(); }
        static void Texts(DependencyObject o, List<string> to)
        {
            var t = o as TextBlock; if (t != null) { string s = (t.Text.Length > 0 ? t.Text : new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text).Trim(); if (s.Any(char.IsLetter)) to.Add(s); }
            var f = o as FrameworkElement; if (f != null) { string tip = f.ToolTip as string; if (!string.IsNullOrEmpty(tip)) to.Add(tip); string name = System.Windows.Automation.AutomationProperties.GetName(f); if (!string.IsNullOrEmpty(name)) to.Add(name); }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Texts(VisualTreeHelper.GetChild(o, i), to);
        }
#endif
    }
}
