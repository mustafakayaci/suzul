// What Germans say to Süzül, on a German Windows. A row is "sentence => what happens"; "pr:" before a sentence means that Premiere is in front.
//   a plan as it is     open: Rechner           say       Süzül answers by itself           -    the brain gets it, in the user's own words
//   file, timers ...    the part of Süzül that takes it   remind, later, watch               what would be set
// GermanSentences.cs has the sentences.
using System;
using System.Collections.Generic;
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
    public static partial class GermanTests
    {
        static readonly string[] apps = "Google Chrome|Editor|Rechner|Einstellungen|Datei-Explorer|Spotify|Word|Excel|PowerPoint|WhatsApp|Discord|Steam|Paint|Kalender|Kamera|Fotos|Uhr|Wetter|Systemsteuerung|Task-Manager|Kurznotizen|Medienwiedergabe|Snipping Tool|Microsoft Store|VLC media player|Visual Studio Code|Outlook|Microsoft Edge|Adobe Premiere Pro 2027|Adobe After Effects 2027|Adobe Photoshop 2027|Adobe Media Encoder 2027".Split('|');
        internal static readonly DateTime Now = new DateTime(2026, 3, 4, 14, 5, 0);                    // a Wednesday
        static readonly Dictionary<string, string> places = new Dictionary<string, string> { { "pr", "adobe premiere pro|Adobe Premiere Pro 2027 - Schnitt.prproj *" }, { "ae", "afterfx|Adobe After Effects 2027 - Projekt.aep" }, { "ps", "photoshop|Bild.psd @ 66,7% (RGB/8)" }, { "yt", "chrome|Katzenvideo - YouTube - Google Chrome" }, { "wd", "winword|Dokument1 - Word" }, { "me", "adobe media encoder|Adobe Media Encoder 2027" }, { "ex", "explorer|Downloads" }, { "vs", "code|main.cs - Visual Studio Code" }, { "xl", "excel|Mappe1 - Excel" } };

        sealed class Quiet : Sights
        {
            public override List<string> Unfinished() { return new List<string> { @"C:\Downloads\film.mp4.crdownload" }; } public override Dictionary<string, long> FilesIn(string folder) { return new Dictionary<string, long>(); } public override long SizeOf(string path) { return 1000000; } public override List<string> FreshMedia() { return new List<string>(); } protected override string LogFile() { return null; }
            public override List<Proc> Programs() { return new List<Proc>(); } public override List<IntPtr> Copying() { return new List<IntPtr>(); } public override IntPtr Named(string program) { return IntPtr.Zero; }
        }
        sealed class Shown : IRecording
        {
            public Action<int, string> Changed { get; set; } public Action Ended { get; set; } public void Start() { } public void Own(string plan) { } public bool DropLast() { return true; } public void Dispose() { }
            public Recorded End() { return new Recorded { Steps = new List<LessonStep> { new LessonStep { Do = "open: Chrome" }, new LessonStep { Do = "click: Berichte", At = new LessonPlace { Program = "chrome", Kind = "button" } } }, Missed = new List<string>(), Why = "asked" }; }
        }

        /// <summary>Everything Süzül has, connected as in Program.cs, on a PC that speaks German.</summary>
        internal sealed class Room : IDisposable
        {
            public readonly Helpers H; public readonly Intents I;
            public Room()
            {
                string home = Path.Combine(Settings.Home, "german-" + Guid.NewGuid().ToString("N").Substring(0, 8)); H = new Helpers(home); I = new Intents(H);
                H.Watch.ByHand = true; H.Watch.Look = new Quiet(); H.Learner = new Learner(H.Routines) { Begin = delegate { return new Shown(); } }; H.Names = new NameBook(Path.Combine(home, "names.json")) { Follow = H.Follow }; H.Names.IsCommand = delegate(string s) { return NameBook.Means(s, I, Context("", InputSource.Typed)); }; H.Copies = new CopyHistory { Testing = true }; H.Pictures = new PictureText(null);
            }
            public static IntentContext Context(string place, InputSource source)
            {
                var c = new IntentContext { Source = source, Now = Now }; string w; if (places.TryGetValue(place, out w)) { c.Program = w.Split('|')[0]; c.Title = w.Substring(c.Program.Length + 1); } foreach (string x in apps) c.Apps.Add(new AppEntry { Name = x, Id = x });
                c.WindowNames = delegate { return new List<string> { "Chrome", "Editor", "Spotify", "WhatsApp", "Adobe Premiere Pro 2027" }; };
                c.Elements = delegate { return ((place == "wd" ? "Fett:button|Kursiv:button|Zentriert:button|Linksbündig:button|Rechtsbündig:button|Blocksatz:button|" : "") + "Speichern:button|Senden:button|Suche:edit|In den Warenkorb:button|Kommentare:tab|Gefällt mir:button|Dateiname:edit").Split('|').Select(delegate(string n, int i) { string[] p = n.Split(':'); return new UiElement { Name = p[0], Norm = TextTools.Norm(p[0]), Kind = p[1], Bounds = new Rect(10, 10 + i * 40, 60, 20) }; }).ToList(); }; return c;
            }
            public string Of(string words, InputSource source = InputSource.Typed)
            {
                string place = ""; if (words.Length > 4 && words[2] == ':' && places.ContainsKey(words.Substring(0, 2))) { place = words.Substring(0, 2); words = words.Substring(3).Trim(); }
                IntentContext c = Context(place, source); IntentResult r = I.Resolve(words, c); if (r.Plan != null) return r.Plan.Replace("\n", " ; "); if (r.Reply != null) return "say"; if (r.Instead != null) return "instead " + r.Instead; if (r.Act == null) return "-";
                string e = Foreign.English(words) ?? words; List<Word> l = Polite.Strip(Word.Read(e));
                if (H.Watch.Resolve(l, e, c) != null) { WatchWish w = H.Watch.Parse(l, e, c); return w == null ? "watch" : "watch: " + (w.Renderer != null ? w.Renderer.Name : w.Kind == "percent" ? w.Percent + "%" : w.Kind + (w.Program != null ? " " + w.Program : w.Text != null ? " " + w.Text : "")) + (w.Then == null ? "" : " | " + w.Then.Words); }
                if (H.Timers.Resolve(l, e, c) != null) return H.Timers.Step(l, e, c) ?? H.Timers.LaterStep(l, e, c) ?? "timers"; if (BrainWords.Resolve(Word.Read(e), c) != null) return "brain";
                return H.Learner.Resolve(l, e, I, c) != null ? "learn" : H.Names.Resolve(l, e, I, c) != null ? "word" : H.Copies.Resolve(l) != null ? CopyHistory.Step(l) ?? "copies" : H.Pictures.Resolve(l) != null ? "picture" : H.Routines.Teaching(l, e, I, c) != null || H.Routines.Managing(l, e, I, c) != null ? "routine" : H.Files.Resolve(l, e, c) != null || H.Files.Choice(l) != null ? "file" : "pc";
            }
            /// <summary>Says it and carries it out; the user agrees to every question.</summary>
            public string Say(string words, List<string> asked = null)
            {
                IntentContext c = Context("", InputSource.Typed); c.Now = DateTime.Now; IntentResult r = I.Resolve(words, c); if (r.Act != null) r = r.Act(new ActContext { Ask = delegate(string q) { if (asked != null) asked.Add(q); return true; } }) ?? new IntentResult(); return r.Plan != null ? r.Plan.Replace("\n", " ; ") : r.Reply ?? "-";
            }
            public void Dispose() { H.Dispose(); }
        }

        public static void Run(Check c)
        {
            string language = Settings.Current.Language; bool program = Settings.Current.ProgramCommands; Settings.Current.Language = "de"; Settings.Current.ProgramCommands = true;
            try { Meaning(c); Brain(c); Programs(c); Quotes(c); Lists(c); Dictates(c); Titles(c); Talk(c); Looks(c); }
            finally { Settings.Current.Language = language; Settings.Current.ProgramCommands = program; }
        }

        static void Meaning(Check c)
        {
            c.That(Foreign.Now.Conflicts.Count == 0, "sentences with two meanings: " + string.Join(" || ", Foreign.Now.Conflicts.Take(5))); c.That(sentences.Length >= 350, "enough sentences: " + sentences.Length);
            using (var r = new Room()) foreach (string row in sentences)
                {
                    int i = row.LastIndexOf(" => ", StringComparison.Ordinal); string words = row.Substring(0, i), want = row.Substring(i + 4); c.Equal(want, r.Of(words), "\"" + words + "\""); string heard = r.Of(words, InputSource.Voice); c.That(heard == want, "\"" + words + "\" heard means nothing else: " + heard);
                }
        }
        static void Brain(Check c)
        {
            c.That(forBrain.Length >= 80, "enough sentences for the brain: " + forBrain.Length);
            using (var r = new Room()) foreach (string words in forBrain) foreach (var by in new[] { InputSource.Typed, InputSource.Voice }) c.Equal("-", r.Of(words, by), "the brain gets \"" + words + "\", " + by);
        }

        /// <summary>What a program can do stands in de.txt. Exactly these words must do it, and no two of one program may be the same.</summary>
        static void Programs(Check c)
        {
            int n = 0; foreach (Pack p in ProgramPacks.All) { var seen = new HashSet<string>(); foreach (PackCommand x in p.Commands) { string own = Settings.L(x.Tr, x.En); n++; c.That(own != x.En || x.En == "Video", p.Name + ": not translated: " + own); c.That(seen.Add(TextTools.Compact(own)), p.Name + ": twice: " + own); c.Equal(x.En.Replace("#", "7"), Foreign.English(own.Replace("#", "7")), p.Name + ": " + own); } }
            c.That(n > 150, "commands of programs: " + n);
        }

        /// <summary>Texts in „quotes“ that the user should say are sentences Süzül knows; the others are names of buttons and pages.</summary>
        static void Quotes(Check c)
        {
            var names = new HashSet<string>("Suchen|Verbinden|Verbunden|Nutzung|Automatisch|Süzül|suzul|Speichern unter|Optische Zeichenerkennung|Ja|{a}|{b}|gleite|wenn das Rendern fertig ist|wenn der Download fertig ist|Wenn ich {c} sage, …|du hast dich verhört, ich sagte …|nenn es …".Split('|')); int n = 0; var b = Tongue.Open("de");
            foreach (var t in b.Texts) if (t.Key.IndexOf("subagent", StringComparison.Ordinal) < 0) foreach (Match m in Regex.Matches(t.Value, "„([^“]+)“"))
                    {
                        string s = m.Groups[1].Value.Replace("{a}", "2"); if (names.Contains(m.Groups[1].Value)) continue; n++; c.That(Foreign.English(s) != null, "Süzül tells people to say this and does not know it: " + s);
                    }
            foreach (string s in b.Of("Try one of these:\n• Open Chrome and snap it to the left\n• Set the volume to 40\n• Remind me in half an hour to turn off the stove\n• Tell me when the render is done\n• Open the pdf I downloaded yesterday\n• When I say work mode, open Chrome and Spotify\n• Watch me and learn\n• Show me where display scaling is\n• Summarize this page").Split('\n').Skip(1).Take(7)) c.That(Foreign.English(s.Substring(2)) != null, "an example that does not work: " + s);
            c.That(n > 40, "sentences in quotes: " + n);
        }

        static void Lists(Check c)
        {
            foreach (string s in "Stopp|stop!|Halt|hör auf|Stopp stopp|Hör sofort auf".Split('|')) c.That(Transcript.IsStop(s), "stop: " + s); foreach (string s in "Haltbar|Stopp die Musik|Hör mir zu|weiter".Split('|')) c.That(!Transcript.IsStop(s), "not stop: " + s);
            foreach (string s in "Nein|nee|nein nein|vergiss es|abbrechen|lass es|doch nicht|egal".Split('|')) c.Equal(FollowUp.No, Correction.Of(s), "no more: " + s);
            foreach (string s in "Nein, das rechte|nicht das|ich meinte Chrome|das andere|den zweiten|falsch, im anderen Fenster|nein in Word".Split('|')) if (s != "nicht das") c.Equal(FollowUp.Corrects, Correction.Of(s), "corrects: " + s);
            foreach (string s in "und mach leiser|außerdem speichern|und dann schließ es".Split('|')) c.Equal(FollowUp.Adds, Correction.Of(s), "adds: " + s);
            foreach (string s in "Also öffne Chrome|Öffne Word|Wie spät ist es|Was ist das für ein Programm".Split('|')) c.Equal(FollowUp.New, Correction.Of(s), "a new command: " + s);
            foreach (string s in "Übersetze das ins Englische|Korrigier das bitte|Fass den Text zusammen|Mach das förmlicher|Was bedeutet das|Kürze den markierten Text|Schreib das um|Formulier das freundlicher|Beantworte die Mail|Erklär mir das|Lies mir das vor".Split('|')) c.That(Selection.IsMeant(s), "about the selected text: " + s);
            foreach (string s in "Öffne Chrome|Schreib eine Mail an Anna|Was ist die Hauptstadt von Peru|Mach leiser".Split('|')) c.That(!Selection.IsMeant(s), "not about the selected text: " + s);
            foreach (string s in "Untertitel der Amara.org-Community|Vielen Dank fürs Zuschauen!|Untertitelung des ZDF, 2020|Untertitel im Auftrag des ZDF für funk, 2017|Bis zum nächsten Mal.".Split('|')) c.Equal("", Transcript.Clean(s, ""), "nobody said this: " + s);
            foreach (string s in "Öffne den Untertitel|Vielen Dank für die Blumen, schreib ihr das".Split('|')) c.That(Transcript.Clean(s, "").Length > 0, "somebody said this: " + s);
            string rest; foreach (var p in new[] { "Süzül, öffne Chrome|öffne Chrome", "Hey Süzül mach leiser|mach leiser", "Süsül öffne Chrome|öffne Chrome", "mach leiser, Süzül|mach leiser", "Hallo Süzül|" }) { string[] a = p.Split('|'); c.That(WakeName.Find(a[0], out rest), "called: " + a[0]); c.Equal(a[1], rest, "what is wanted: " + a[0]); } c.That(!WakeName.Find("Das ist ein süßes Bild", out rest), "not the name");
            foreach (string s in "Speichern|speichern unter".Split('|')) c.That(!Labels.Has("danger", s), "harmless: " + s); foreach (string s in "Senden|Endgültig löschen|Zahlungspflichtig bestellen|Jetzt kaufen|Konto löschen|Nicht speichern|Deinstallieren|Unterschreiben".Split('|')) c.That(Safety.IsDangerousName(s), "asked about first: " + s);
        }

        static void Dictates(Check c)
        {
            foreach (string s in "Diktat starten|diktiere|schreib mit|ich möchte diktieren|starte das Diktat|Diktat".Split('|')) c.That(Dictation.IsStart(s), "starts dictation: " + s); foreach (string s in "Das Diktat war schwer|schreib einen Brief".Split('|')) c.That(!Dictation.IsStart(s), "no start: " + s); string before;
            foreach (string s in "Diktat beenden|beende das Diktat|hör auf zu schreiben|Diktat aus|Stopp".Split('|')) c.Equal(DictationOrder.End, Dictation.Order(s, out before), "ends dictation: " + s); c.Equal(DictationOrder.End, Dictation.Order("Bis morgen dann. Diktat beenden.", out before), "ends behind a sentence"); c.Equal("Bis morgen dann.", before, "what was said before");
            foreach (var p in new[] { "Lösch das|DropPiece", "streich das|DropPiece", "Lösch den letzten Satz|DropSentence", "letztes Wort löschen|DropWord", "Das ist gut|None", "Wir haben das Diktat geschrieben|None", "Ich höre auf|None" }) c.Equal(p.Split('|')[1], Dictation.Order(p.Split('|')[0], out before).ToString(), "in dictation: " + p.Split('|')[0]);
            Action<string, string, string> types = (heard, tail, want) => c.Equal(want, DictationText.Shape(heard, tail, false, false, "de").Text, "types: " + heard);
            types("Hallo Komma wie geht es dir Fragezeichen", "", "Hallo, wie geht es dir?"); types("Liebe Grüße neue Zeile Anna", "", "Liebe Grüße\nAnna"); types("neuer Absatz", "Bis dann.", "\n\n"); types("Und wir gehen heute", "Es regnet", " und wir gehen heute"); types("Haus und Garten", "Wir haben ein", " Haus und Garten"); types("Der Hund schläft", "Es ist spät.", " Der Hund schläft");
            types("Er sagte Doppelpunkt Anführungszeichen auf Guten Tag Anführungszeichen zu", "", "Er sagte: „Guten Tag“"); types("Das ist ein wichtiger Punkt für uns", "", "Das ist ein wichtiger Punkt für uns"); types("Wir kommen Klammer auf vielleicht Klammer zu Punkt", "", "Wir kommen (vielleicht)."); types("das Wetter ist schön Ausrufezeichen", "Hallo, ", "das Wetter ist schön!");
        }

        static void Titles(Check c)
        {
            foreach (var p in new[] { "den Müll rauszubringen|Müll rausbringen", "die Rechnung zu bezahlen|Rechnung bezahlen", "dass ich Mama anrufe|Mama anrufen", "dass ich Mama anrufen soll|Mama anrufen", "Wasser zu trinken|Wasser trinken", "Müll|Müll", "Annas Geburtstag|Annas Geburtstag", "das Meeting mit Peter|Das Meeting mit Peter", "die Mail an Anna zu schreiben|Mail an Anna schreiben", "Peter zurückzurufen|Peter zurückrufen", "das Buch zu benutzen|Buch benutzen", "dass ich krank bin|Dass ich krank bin", "dass wir einkaufen müssen|Einkaufen", "|", "Tür zu|Tür zu", "neues Zuhause suchen|Neues Zuhause suchen" }) { string[] a = p.Split('|'); c.Equal(a[1], German.Title(a[0]), "a title: " + a[0]); }
        }

        // German words are long. The windows are drawn off the screen, and no text in them may be cut off.
#if !MAC
        static void Looks(Check c)
        {
            Exception bad = null; string home = Path.Combine(Settings.Home, "looks"); Directory.CreateDirectory(home);
            var t = new Thread(delegate()
            {
                try
                {
                    Theme.Force(ThemeKind.Light, false); int seen = 0;
                    foreach (double width in new[] { 940.0, 720.0 }) foreach (string page in SettingsWindow.Pages)
                        {
                            var w = new SettingsWindow(new SettingsOptions { MemoryCount = delegate { return 23; }, ClearMemory = delegate { }, BrainConnected = delegate { return false; }, ResetBarPlace = delegate { }, ResetCardPlaces = delegate { }, ProjectUrl = "x" }); w.Go(page); Lay(w.Root, width, 2400); seen += Whole(c, w.Root, page + " " + width);
                        }
                    c.That(seen > 150, "texts in the settings: " + seen); string ask = string.Format(Settings.L("“{0}” düğmesine basayım mı? ({1})", "Press “{0}”? ({1})"), "Zahlungspflichtig bestellen", "Warenkorb");
                    foreach (Action<BarModel> set in new Action<BarModel>[] { m => m.Hover = true, m => { m.Focused = true; m.Brain = false; }, m => { m.MicOn = true; m.Kind = StatusKind.Listening; }, m => m.Kind = StatusKind.Thinking, m => m.Kind = StatusKind.Working, m => m.Asked = new Question(ask) }) { var v = new BarView(); v.Model.Brain = true; set(v.Model); if (v.Model.Asked != null) v.Model.Asked.Show(0); v.Refresh(100000, delegate { return 0; }, false); Lay(v.Root, 720, 360); Whole(c, v.Root, "bar"); }
                    foreach (Pack p in ProgramPacks.All) { var v = new AnswerView(); Size z = v.Set(p.Card(), new UiMonitor { Bounds = new Rect(0, 0, 1366, 768), Work = new Rect(0, 0, 1366, 728) }); v.Pose(new Rect(20, 30, z.Width, z.Height), 1, 0, 9999, 1, 1); Lay(v.Root, z.Width + 40, z.Height + 60); Whole(c, v.Root, "card of " + p.Name); }
                }
                catch (Exception e) { bad = e; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); c.That(bad == null, "drawing: " + bad);
        }
#else
        static void Looks(Check c) { }
#endif
#if !MAC
        static void Lay(FrameworkElement r, double w, double h) { r.Measure(new Size(w, h)); r.Arrange(new Rect(0, 0, w, h)); r.UpdateLayout(); }
        internal static int Whole(Check c, DependencyObject o, string where)
        {
            int n = 0; var t = o as TextBlock;
            if (t != null && t.Visibility == Visibility.Visible && t.ActualWidth > 0)
            {
                n++; string s = t.Text.Length > 0 ? t.Text : new System.Windows.Documents.TextRange(t.ContentStart, t.ContentEnd).Text;
                for (FrameworkElement q = t; q != null && !(q is ScrollViewer); q = VisualTreeHelper.GetParent(q) as FrameworkElement)
                {
                    Geometry k = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(q); if (k == null) continue; Rect r = t.TransformToAncestor(q).TransformBounds(new Rect(0, 0, t.ActualWidth, t.ActualHeight)); c.That(r.Right <= k.Bounds.Right + 1 && r.Bottom <= k.Bounds.Bottom + 1.5, "cut off in " + where + ": " + s); break;
                }
                if (t.TextWrapping == TextWrapping.NoWrap) { var free = new TextBlock { Text = s, FontFamily = t.FontFamily, FontSize = t.FontSize, FontWeight = t.FontWeight, Padding = t.Padding }; free.Measure(new Size(9999, 9999)); c.That(free.DesiredSize.Width <= t.ActualWidth + 1.5, "too long in " + where + ": " + s); }
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) n += Whole(c, VisualTreeHelper.GetChild(o, i), where); return n;
        }
#endif

        /// <summary>Whole conversations: what Süzül says is German too, from the first to the last word.</summary
        static void Talk(Check c)
        {
            using (var r = new Room())
            {
                Action<string, string> says = delegate(string words, string want) { string got = r.Say(words).Replace("\n", " / "); c.That(Regex.IsMatch(got, "^" + want + "$", RegexOptions.CultureInvariant), "\"" + words + "\" says: " + got); };
                says("Erinnere mich in 10 Minuten an den Müll", @"Ich erinnere dich: Müll · (heute|morgen) um \d\d:\d\d"); says("Erinnere mich jeden Freitag um 18 Uhr daran, die Blumen zu gießen", "Gut, jeden Freitag um 18:00: Blumen gießen"); says("erinnere mich jede Stunde ans Trinken", "Gut, jede Stunde: Trinken"); says("alle Erinnerungen löschen", @"\d gelöscht\.");
                says("Erinnere mich an den Zahnarzt", "Wann soll ich dich erinnern\\? .*"); says("in einer Stunde", @"Ich erinnere dich: Zahnarzt · (heute|morgen) um \d\d:\d\d"); says("Stell einen Wecker auf 7 Uhr", @"Wecker gestellt: (heute|morgen) um 07:00"); says("Wecker löschen", "Gelöscht: Wecker"); says("rückgängig", "Wieder da: .*"); says("stell einen Timer auf 90 Sekunden für die Eier", @"Timer läuft: Eier · 1 Minute 30 Sekunden · endet .*");
                says("schließ Spotify in 10 Minuten", @"Das mache ich: „schließ Spotify“ · .*"); says("Welche Timer habe ich", "Das ist gestellt: / 1\\. .*"); says("lösch alle Timer", @"\d gelöscht\.");
                says("Wenn ich Arbeitsmodus sage, öffne Chrome und Spotify", "Gelernt\\. Sag einfach „Arbeitsmodus“\\."); says("Arbeitsmodus", "open: Google Chrome ; open: Spotify"); says("meine Routinen", "Deine Routinen: / • Arbeitsmodus .*"); says("lösch die Routine Arbeitsmodus", "Die Routine „Arbeitsmodus“ ist gelöscht.*"); says("rückgängig", "„Arbeitsmodus“ ist wieder da\\.");
                says("schau mir zu und lern", "Ich schaue zu\\. .*"); says("fertig", @"\*\*Verstanden\.\*\* .* 1\. „Chrome“ öffnen / 2\. „Berichte“ drücken .*"); says("nenn es Bericht", "Gemerkt\\. Ab jetzt sagst du einfach „Bericht“.*"); says("lösche Schritt 2", "Entfernt: .*"); says("ja", "open: Chrome");
                says("wenn ich 'premier' sage, meine ich Premiere", "Gut, wenn ich „premier“ höre, verstehe ich Premiere.*"); says("Du hast dich verhört, ich sagte öffne Spotify", "open: Spotify"); says("vergiss das Wort Premiere", "Das Wort „Premiere“ habe ich vergessen.*"); says("sag Bescheid, wenn der Download fertig ist", "Ich beobachte den Download und sage dir Bescheid, wenn es fertig ist\\."); says("was beobachtest du", "Ich beobachte: Download .*"); says("hör auf zu beobachten", "Gut, das beobachte ich nicht mehr: .*");
                says("welcher Tag ist heute", @"Heute ist \w+, \d+\. \w+ \d{4}"); says("was ist 1000 mal 2,5", "1.000 × 2,5 = 2.500"); says("Hallo", "(Hallo|Hi|Guten|Es|Auch).*"); says("danke", "(Gern geschehen|Jederzeit|Gerne|Freut mich)\\."); says("was habe ich kopiert", "Seit Süzül läuft, hast du noch keinen Text kopiert\\.");
            }
        }
    }
}
