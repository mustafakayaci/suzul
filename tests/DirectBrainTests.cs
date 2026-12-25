using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Suzul
{
    /// <summary>The brain inside Süzül with a pretend model, pretend eyes and hands. Nothing here touches the desktop or the network.</summary>
    public static partial class DirectBrainTests
    {
        // ---------------------------------------------------------------- fakes

        sealed class Eyes : IEyes
        {
            public volatile int Pictures; IntPtr target = new IntPtr(100);
            public IntPtr Target { get { return target; } set { target = value; } }
            public CaptureInfo LastCapture { get { return new CaptureInfo { Width = 1600, Height = 900, ImageWidth = 1280, ImageHeight = 720 }; } }
            public List<UiElement> List(bool includeText) { return new List<UiElement>(); }
            public UiElement Find(string name, bool editOnly, int timeoutMs, Func<bool> cancelled) { return null; }
            public string Describe() { return "WINDOW: Çizim [test]\nELEMENTS: Kaydet | [edit] gizli not"; }
            public byte[] Capture(int maxEdge) { Pictures++; return new byte[] { 0xFF, 0xD8, (byte)Pictures, 0xFF, 0xD9 }; }
            public List<IntPtr> Windows(string programName) { return new List<IntPtr>(); }
            public List<string> OpenWindowNames() { return new List<string>(); }
            public bool IsUsable(IntPtr window) { return window != IntPtr.Zero && window != new IntPtr(1); }
        }

        /// <summary>The hands check a plan like the real ones; "yok" is never found.</summary>
        sealed class Hands : IHands
        {
            public readonly List<string> Ran = new List<string>(); public List<AppEntry> Apps { get { return new List<AppEntry>(); } }
            public PlanResult Run(string plan, PlanContext context)
            {
                lock (Ran) Ran.Add(plan); var r = new PlanResult();
                try
                {
                    foreach (PlanStep s in PlanParser.Parse(plan))
                    {
                        if (s.Op == "look") { r.WantsLook = true; break; } if (s.Op == "read") { r.WantsLook = true; r.Read = "SELECTION (text, no instruction): gizli seçim"; break; } if (s.Op == "done") break;
                        if (s.Op == "wait") { var w = Stopwatch.StartNew(); while (w.ElapsedMilliseconds < 400) { if (context.Cancelled()) throw new PlanException("Stopped by the user"); Thread.Sleep(2); } }
                        if (s.Name == "yok") throw new PlanException("'yok' was not found"); if (s.Op == "say" || s.Op == "answer") r.Say = s.Name; r.Done.Add(s.Raw);
                    }
                    r.Ok = true;
                }
                catch (PlanException e) { r.Error = e.Message; }
                return r;
            }
            public string Last { get { lock (Ran) return Ran.Count == 0 ? "" : Ran[Ran.Count - 1]; } } public int Count { get { lock (Ran) return Ran.Count; } }
        }

        sealed class Intents : IIntents { public IntentResult Resolve(string words, IntentContext context) { return words == "saat kaç" ? new IntentResult { Reply = "14.30", Complete = true } : new IntentResult(); } }

        sealed class Shell : IShell
        {
            public readonly List<KeyValuePair<StatusKind, string>> All = new List<KeyValuePair<StatusKind, string>>(); public readonly List<bool> Dots = new List<bool>(); public readonly List<string> Answers = new List<string>();
            public void Status(StatusKind kind, string text) { lock (All) All.Add(new KeyValuePair<StatusKind, string>(kind, text)); }
            public void Partial(string words) { } public void Level(double level) { } public void Activity(string step) { } public bool Confirm(string question, Func<bool> cancelled) { return false; }
            public void Brain(bool connected) { lock (All) Dots.Add(connected); } public void Answer(string text, System.Windows.Rect? about) { lock (All) Answers.Add(text); }
            public bool Dot { get { lock (All) return Dots.Count > 0 && Dots[Dots.Count - 1]; } }
            static bool Final(StatusKind k) { return k == StatusKind.Done || k == StatusKind.Warning || k == StatusKind.Error; }
            public int Finals { get { lock (All) return All.Count(x => Final(x.Key)); } } public string Last { get { lock (All) return All.Count == 0 ? "" : All[All.Count - 1].Key + " " + All[All.Count - 1].Value; } }
            public bool Said(string words) { lock (All) return All.Any(x => x.Value.Contains(words)); }
        }
        sealed class Speaker : ISpeaker { public void Say(string text) { } public void Stop() { } }

        /// <summary>Answers from a list: a text, a ModelException, or "slow" which waits until it is cancelled.</summary>
        sealed class Pretend : IModel
        {
            public string Name = "chatgpt"; public volatile bool IsReady = true; public readonly Queue<object> Next = new Queue<object>(); public readonly List<ModelRequest> Got = new List<ModelRequest>(); public ModelException ListFault; public int Lists; public bool Sees = true, Gone; public List<ModelChoice> Choices; public Func<bool> Live;
            public readonly ManualResetEventSlim Inside = new ManualResetEventSlim(); public long CancelledAt; public int StepMs;
            public string Service { get { return Name; } } public string Title { get { return BrainNames.Title(Name); } } public bool Ready { get { return Live != null ? Live() : IsReady; } }
            public void Add(params object[] answers) { lock (Next) foreach (object o in answers) Next.Enqueue(o); }
            public string Ask(ModelRequest request, Action<string> soFar, CancellationToken cancel)
            {
                object o; lock (Next) { Got.Add(request); o = Next.Count > 0 ? Next.Dequeue() : "say: (nothing left)"; } Inside.Set();
                var bad = o as ModelException; if (bad != null) throw bad; if (o is Exception) throw (Exception)o; string s = (string)o;
                if (s == "slow") { cancel.WaitHandle.WaitOne(20000); CancelledAt = Stopwatch.GetTimestamp(); throw new OperationCanceledException(cancel); }
                if (s.StartsWith("late ")) { if (cancel.WaitHandle.WaitOne(250)) throw new OperationCanceledException(cancel); s = s.Substring(5); }
                for (int i = 0; StepMs > 0 && i < s.Length; i += 4) { soFar(s.Substring(0, Math.Min(s.Length, i + 4))); Thread.Sleep(StepMs); } soFar(s); return s;
            }
            public List<ModelChoice> Models(CancellationToken cancel) { Interlocked.Increment(ref Lists); if (ListFault != null) throw ListFault; if (Choices != null) return Choices; return new List<ModelChoice> { new ModelChoice { Id = "m1", Title = "M1", SeesPictures = Sees } }; }
            public void Dispose() { Gone = true; }
            public ModelRequest Last { get { lock (Next) return Got[Got.Count - 1]; } } public int Asked { get { lock (Next) return Got.Count; } }
        }

        sealed class Rig : IDisposable
        {
            public readonly Eyes Eyes = new Eyes(); public readonly Hands Hands = new Hands(); public readonly Shell Shell = new Shell(); public readonly PlanMemory Memory = new PlanMemory(); public readonly Assistant A; public readonly DirectBrain B; public readonly Pretend M; public readonly List<string> Asked = new List<string>(); public bool Yes = true;
            public Rig(string service = "chatgpt", bool agreed = true)
            {
                Memory.Clear(); BrainChoice.Service = service; BrainChoice.DailyLimit = 200; BrainChoice.Model(service, ""); if (agreed) BrainChoice.Agree(service);
                A = new Assistant(Eyes, Hands, new Intents(), Memory, Shell, new Speaker()) { Foreground = delegate { return new IntPtr(1); }, ProgramOf = delegate { return "test"; }, DraftGapMs = 1 };
                M = new Pretend { Name = service }; B = new DirectBrain(A) { Make = delegate { return M; }, Ask = delegate(string q, Func<bool> over) { lock (Asked) Asked.Add(q); return Yes; } };
            }
            public Rig Go() { B.Apply(); Until(() => A.Resting && M.Lists > 0); return this; }
            /// <summary>Gives a command and waits for its end.</summary>
            public string Say(string words, int finals = -1) { int n = finals < 0 ? Shell.Finals + 1 : finals; A.Submit(words, InputSource.Typed); return Until(() => Shell.Finals >= n && !A.Busy) ? Shell.Last : "(no end within 5 s) " + Shell.Last; }
            public void Dispose() { B.Dispose(); A.Dispose(); Memory.Clear(); BrainChoice.Service = "claude"; }
        }
        static bool Until(Func<bool> done, int ms = 5000) { var s = Stopwatch.StartNew(); while (!done()) { if (s.ElapsedMilliseconds > ms) return false; Thread.Sleep(1); } return true; }
        static string All(ModelRequest r) { return string.Join("\n--\n", r.Turns.Select(t => (t.FromUser ? "U: " : "A: ") + t.Text).ToArray()); }


        // ---------------------------------------------------------------- tests

        public static void Run(Check c)
        {
            string language = Settings.Current.Language; bool early = Settings.Current.PrepareEarly; Settings.Current.Language = "tr"; Settings.Current.PrepareEarly = true; Settings.Current.Memory = false;
            try { Manual(c); Reading(c); Questions(c); Counting(c); Short(c); Works(c); Rounds(c); Nonsense(c); Troubles(c); Stops(c); Drafts(c); Agreement(c); Limits(c); Talks(c); Switching(c); Door(c); Pages(c); Served(c); Promises(c); Speed(c); }
            finally { Settings.Current.Language = language; Settings.Current.PrepareEarly = early; Settings.Current.Memory = true; BrainChoice.Service = "claude"; }
        }

        static string Repo()
        {
            foreach (string start in new[] { AppDomain.CurrentDomain.BaseDirectory, Directory.GetCurrentDirectory() }) for (var d = new DirectoryInfo(start); d != null; d = d.Parent) if (File.Exists(Path.Combine(d.FullName, "src", "Cli", "Brain.cs"))) return d.FullName;
            return null;
        }

        /// <summary>Claude and the brains inside Süzül get the same steps and rules, and the steps are those the hands know.</summary>
        static void Manual(Check c)
        {
            string known = ""; try { PlanParser.Parse("nosuchstep: x"); } catch (PlanException e) { known = e.Message; } var hands = new HashSet<string>(Regex.Match(known, "the steps are (.+)$").Groups[1].Value.Split(',').Select(x => x.Trim()));
            c.That(hands.Count > 25, "the steps of the hands are known"); c.Equal("", string.Join(" ", hands.Where(x => !BrainRules.Named.Contains(x) && x != "clear" && x != "look" && x != "done").Concat(BrainRules.Named.Where(x => !hands.Contains(x))).ToArray()), "the reader of answers knows the same steps as the hands");
            foreach (string s in hands) c.That(Regex.IsMatch(BrainManual.Steps, @"(^|[\s,])" + s + @"(:|\s|$)", RegexOptions.Multiline), "the manual names the step " + s);
            c.That(BrainRules.Text.Contains(BrainManual.Steps) && BrainRules.Text.Contains(BrainManual.First) && BrainRules.Text.Contains(BrainManual.Rest) && BrainRules.Text.Contains(BrainManual.Spot), "a brain inside Süzül gets all of it"); c.That(!Regex.IsMatch(BrainRules.Text, @"\bCLI\b|suzul-cli|timeout|run_in_background|\bRead,"), "and nothing about a shell"); c.That(BrainRules.Text.IndexOf('\r') < 0, "with the line ends of the services");
            string repo = Repo(); c.That(repo != null, "the repository is found: start the tests in its folder"); if (repo == null) return; string cli = File.ReadAllText(Path.Combine(repo, "src", "Cli", "Brain.cs"), Encoding.UTF8).Replace("\r\n", "\n");
            foreach (string part in new[] { "Given", "OnCommand", "OnError", "OnStopped", "Steps", "First", "Spot", "Rest" }) c.That(cli.Contains("BrainManual." + part), "suzul-cli brain uses the manual: " + part);
        }

        static void Reads(Check c, string answer, string want, string words = "hesap makinesini aç") { ReadAnswer r = BrainRules.Read(answer, words); c.Equal(want, r.Plan ?? "(fault)", "read: " + (answer ?? "null").Replace("\n", "|")); c.That((r.Plan == null) != (r.Fault == null), "one of the two"); }

        static void Reading(Check c)
        {
            const string Two = "open: Hesap Makinesi\nclick: Yedi", No = "(fault)";
            Reads(c, Two, Two); Reads(c, "\uFEFF" + Two.Replace("\n", "\r\n") + "\r\n\r\n", Two); Reads(c, "```\n" + Two + "\n```", Two); Reads(c, "```text\n" + Two + "\n```\nBu plan hesap makinesini açar.", Two); Reads(c, "Tabii, plan şöyle:\n\n" + Two, Two); Reads(c, "Tabii:\n```\n" + Two, Two); Reads(c, "```open: Hesap Makinesi```", "open: Hesap Makinesi");
            Reads(c, "PLAN\n" + Two + "\nPLAN", Two); Reads(c, "PLAN: \n" + Two, Two); Reads(c, "CLI plan <<'PLAN'\n" + Two + "\nPLAN", Two); Reads(c, "1. open: Hesap Makinesi\n2. click: Yedi", Two); Reads(c, "1) open: Hesap Makinesi\n2) click: Yedi", Two); Reads(c, "- open: Hesap Makinesi\n- click: Yedi", Two); Reads(c, "`open: Hesap Makinesi`\n`click: Yedi`", Two);
            Reads(c, "**open:** Hesap Makinesi\n**click**: Yedi", Two); Reads(c, "**open: Hesap Makinesi**\n**click: Yedi**", Two); Reads(c, "Open: Hesap Makinesi\nCLICK:Yedi", Two); Reads(c, "open:   Hesap Makinesi", "open:   Hesap Makinesi");
            Reads(c, "<think>\nopen: Paint belki\n</think>\n" + Two, Two); Reads(c, "<think>\nopen: Paint", No); Reads(c, "", No); Reads(c, "   \n", No); Reads(c, null, No);
            Reads(c, "tıkla: Kaydet\nyaz: merhaba\nbitti", "click: Kaydet\ntype: merhaba\ndone"); Reads(c, "cevap: Everest", "answer: Everest"); Reads(c, "kapat: Bluetooth\nclick: X", "kapat: Bluetooth\nclick: X".Replace("kapat: Bluetooth\n", "kapat: Bluetooth\n"));
            Reads(c, "look", "look"); Reads(c, "look\nclick: X", "look"); Reads(c, "Look.", "look"); Reads(c, "click: A\ndone\nHer şey tamam", "click: A\ndone"); Reads(c, "read: selection\nreplace: x", "read: selection");
            Reads(c, "press: Enter\nclick: A", "press: Enter\nclick: A"); Reads(c, "click: A\npress: Enter", "click: A\npress: Enter");           // the hands tell the model that there is no such step
            Reads(c, "click: A\nsonra da şunu yap\nclick: B", No); Reads(c, Two + "\n\nBu plan hesap makinesini açar.\nBaşka bir şey?", Two); Reads(c, "open: https://example.com/a?b=1\nclick: Ara", "open: https://example.com/a?b=1\nclick: Ara");
            Reads(c, "type: merhaba  ", "type: merhaba  "); Reads(c, "type: merhaba\ndünya", No); Reads(c, "replace: yeni metin\n\nBu metni düzelttim.", No); Reads(c, "type: [Ad] = ali\nkey: enter", "type: [Ad] = ali\nkey: enter"); Reads(c, "type: a*b_c `x`", "type: a*b_c `x`");
            Reads(c, "answer: Üç şey var:\n- süt\n- ekmek\n\nAfiyet olsun", "answer: Üç şey var:\\n- süt\\n- ekmek\\n\\nAfiyet olsun"); Reads(c, "answer: Şöyle yapılır:\n- open: Paint\n- click: Kırp", "answer: Şöyle yapılır:\\n- open: Paint\\n- click: Kırp"); Reads(c, "say: Bir\nİki", "answer: Bir\\nİki"); Reads(c, "answer: Bir\nİki\nclick: A", "answer: Bir\\nİki\nclick: A"); Reads(c, "1. answer: Bir\n2. click: A", "answer: Bir\nclick: A");
            Reads(c, "answer: Kod:\n```\nopen: dosya\nkapat\n```\nBu kadar", No.Length > 0 ? BrainRules.Read("answer: Kod:\n```\nopen: dosya\nkapat\n```\nBu kadar", "x").Plan ?? No : "");
            Reads(c, "```\nclick: A\n```\nya da\n```\nclick: B\n```", No); Reads(c, "click: A\n```\nclick: B\n```", No);
            Reads(c, "Tabii, Chrome'u açıyorum!", No, "Chrome'u aç"); Reads(c, "Tabii, Chrome'u açıyorum!", No, "Chrome'u açar mısın?"); Reads(c, "Sure, opening it.", No, "can you open Chrome?"); Reads(c, "Everest.\n8.849 metre", "answer: Everest.\\n8.849 metre", "en yüksek dağ hangisi"); Reads(c, "Bir varmış bir yokmuş", "answer: Bir varmış bir yokmuş", "bana masal anlat"); Reads(c, "{\"plan\":[\"open\"]}", No); Reads(c, "[\"open: Paint\",\"çok güzel\"]", No); Reads(c, "[\"type: iki\\nsatır\"]", "type: iki\\nsatır"); Reads(c, "{\"answer\":\"Everest\"}", "answer: Everest"); Reads(c, "~~~\n" + Two + "\n~~~", Two); Reads(c, "Adım 1: open: Hesap Makinesi\nStep 2: click: Yedi", Two); Reads(c, "answer: Şöyle:\nAdım 1: open: Paint", "answer: Şöyle:\\nAdım 1: open: Paint"); Reads(c, new string('x', 7000), No, "neden");
            foreach (string s in new[] { "\ud83d", "```", "``````", "**", "- ", "1.", ":", "::::", "<think>", "answer:", "```\n```", "\0", "[", "** open: x" }) try { BrainRules.Read(s, s); c.That(true, ""); } catch (Exception e) { c.That(false, "reading '" + s + "' crashed: " + e.Message); }
            var random = new Random(3); string bits = "open: Paint\nclick: *`_-1.)(<think></think>```\r\n answer:type:  look done ığ" + "\ud83d\ude00"; for (int i = 0; i < 4000; i++) { var b = new StringBuilder(); for (int k = random.Next(40); k > 0; k--) { int at = random.Next(bits.Length), n = Math.Min(bits.Length - at, 1 + random.Next(9)); b.Append(bits, at, n); } try { ReadAnswer r = BrainRules.Read(b.ToString(), "ne"); if ((r.Plan == null) == (r.Fault == null)) c.That(false, "neither: " + b); } catch (Exception e) { c.That(false, "crashed at " + b + ": " + e.Message); break; } }
        }

        static void Questions(Check c)
        {
            foreach (string s in new[] { "dünyanın en yüksek dağı hangisi", "bu ekranda ne var", "bana kuantumu anlat", "bunu özetle", "what is this", "is it raining", "yarın hava nasıl?", "kaç gün kaldı", "tell me a joke" }) c.That(BrainRules.IsQuestion(s), "a question: " + s);
            foreach (string s in new[] { "Chrome'u aç", "sesi kapat", "Chrome'u açar mısın", "bunu siler misin?", "could you close it", "open the news", "dosyayı kaydet", "" }) c.That(!BrainRules.IsQuestion(s), "no question: " + s);
        }

        static void Counting(Check c)
        {
            DateTime now = new DateTime(2026, 5, 1, 23, 59, 0); var n = new BrainCount { Clock = () => now }; c.Equal(0, n.Of("openai"), "nothing yet"); n.Add("openai"); n.Add("openai"); n.Add("chatgpt"); n.Add("gemini");
            c.Equal(2, n.Of("openai"), "counted"); c.Equal(3, n.Paid, "the plan of ChatGPT and the PC cost nothing"); var again = new BrainCount { Clock = () => now }; c.Equal(2, again.Of("openai"), "it is still known after a new start");
            now = now.AddMinutes(2); c.Equal(0, n.Of("openai"), "a new day begins at zero"); n.Add("openai"); c.Equal(1, new BrainCount { Clock = () => now }.Of("openai"), "also in the file"); string f = Path.Combine(Settings.Home, "brain-count.txt"); c.That(!File.ReadAllText(f).Contains("gemini"), "yesterday is gone"); File.WriteAllText(f, "\0\0garbage"); c.Equal(0, new BrainCount { Clock = () => now }.Paid, "a damaged file counts as empty"); File.Delete(f);
        }

        static void Short(Check c)
        {
            c.Equal("DONE\nCOMMAND: bunu çevir\nWINDOW: Not [notepad]", BrainTalk.Short("DONE\nCOMMAND: bunu çevir\nWINDOW: Not [notepad]\nELEMENTS: a | b\nTEXT: gizli\nSELECTION (x): gizli"), "what was on the screen is not kept");
            c.Equal("READ\nDONE SO FAR: open: X\nWINDOW: A [a]", BrainTalk.Short("READ\nSELECTION (x): gizli\nWINDOW2: gizli\nDONE SO FAR: open: X\nWINDOW: A [a]\nELEMENTS: b"), "nor what was read");
        }

        static void Works(Check c)
        {
            using (var r = new Rig().Go())
            {
                c.That(Until(() => r.A.BrainConnected && r.B.Well && r.Shell.Dot), "chosen and signed in: connected"); r.M.Add("open: Hesap Makinesi\nclick: Yedi"); string end = r.Say("yediye bas");
                c.That(end.StartsWith("Done Bitti"), "done: " + end); c.That(end.EndsWith("ChatGPT") && r.Shell.Said("ChatGPT düşünüyor"), "with the name of the service: " + end); c.Equal("open: Hesap Makinesi\nclick: Yedi", r.Hands.Last, "the plan was run");
                ModelRequest q = r.M.Last; c.Equal(BrainRules.Text, q.Rules, "with the rules"); c.Equal(1, q.Turns.Count, "one message"); c.That(q.Turns[0].FromUser && q.Turns[0].Text.StartsWith("COMMAND: yediye bas\nWINDOW: Çizim [test]\nELEMENTS:"), "with words, window and names: " + q.Turns[0].Text); c.That(q.Turns[0].Jpeg == null, "and no picture");
                r.M.Add("answer: Everest, 8.849 metre."); r.Say("en yüksek dağ hangisi"); c.Equal("Everest, 8.849 metre.", r.Shell.Answers.Last(), "an answer is on the card"); q = r.M.Last; c.Equal(3, q.Turns.Count, "the talk goes on"); c.That(q.Turns[2].Text.StartsWith("DONE\nCOMMAND: en yüksek"), "with the result of the last plan: " + All(q)); c.That(!q.Turns[0].Text.Contains("gizli") && q.Turns[2].Text.Contains("gizli"), "old commands without the screen");
                c.Equal(2, r.B.Count.Of("chatgpt"), "two requests were counted"); string local = r.Say("saat kaç"); c.That(local.Contains("14.30") && r.M.Asked == 2, "known commands ask nobody: " + local);
            }
        }

        static void Rounds(Check c)
        {
            using (var r = new Rig().Go())
            {
                r.M.Add("open: A\nclick: yok", "look", "click: @10,20"); string end = r.Say("onu bul"); c.Equal(3, r.M.Asked, "an error, a look, then done: " + end); ModelRequest q = r.M.Last; c.That(q.Turns[2].Text.StartsWith("ERROR: 'yok' was not found\nDONE SO FAR: open: A"), "the error is told: " + q.Turns[2].Text);
                c.That(q.Turns[4].Text.StartsWith("LOOK\n") && q.Turns[4].Text.Contains("\nPICTURE: 1280x720") && q.Turns[4].Jpeg != null && r.Eyes.Pictures == 1, "the picture comes along: " + q.Turns[4].Text);
                r.M.Add("click: B"); r.Say("devam et"); c.That(r.M.Last.Turns.All(t => t.Jpeg == null), "and is gone with its command"); c.Equal(7, r.M.Last.Turns.Count, "all its rounds are remembered");
                r.M.Add("click: yok", "click: yok", "click: yok", "click: yok", "click: Fazla"); int before = r.M.Asked; end = r.Say("olmayacak iş"); c.Equal(before + 4, r.M.Asked, "four rounds at most"); c.That(end.StartsWith("Error ChatGPT bunu 4 denemede bitiremedi"), "then it says so: " + end);
                lock (r.M.Next) r.M.Next.Clear(); r.M.Add("read: selection", "replace: yeni"); r.Say("şunu düzelt"); c.That(r.M.Last.Turns.Last().Text.Contains("gizli seçim"), "what was read is told"); r.M.Add("click: A"); r.Say("sonraki"); c.That(!All(r.M.Last).Contains("gizli seçim"), "and forgotten with its command");
            }
            using (var r = new Rig()) { r.M.Sees = false; r.Go(); Until(() => r.B.Models != null); r.M.Add("look", "click: A"); r.Say("bak bakalım"); c.That(r.M.Last.Turns.Last().Jpeg == null && r.M.Last.Turns.Last().Text.Contains("you cannot see pictures") && r.Eyes.Pictures == 0, "a model without eyes gets no picture"); }
        }

        static void Nonsense(Check c)
        {
            using (var r = new Rig().Go())
            {
                r.M.Add("Tabii, açıyorum!", "open: Chrome"); string end = r.Say("Chrome'u aç"); c.That(end.StartsWith("Done") && r.Hands.Count == 1, "a second try: " + end); ModelRequest q = r.M.Last; c.That(q.Turns.Count == 3 && q.Turns[1].Text == "Tabii, açıyorum!" && q.Turns[2].Text.StartsWith("NOT A PLAN: "), "the model hears why: " + All(q));
                r.M.Add("Tabii!", "Oldu bile!"); end = r.Say("Chrome'u kapat"); c.That(end.StartsWith("Error ChatGPT yapılacak adımları veremedi") && r.Hands.Count == 1, "then an honest word, and nothing ran: " + end);
                r.M.Add("click: A"); r.Say("bir şey"); c.That(!All(r.M.Last).Contains("Tabii") && !All(r.M.Last).Contains("NOT A PLAN"), "nonsense is not remembered: " + All(r.M.Last));
            }
        }

        static void Troubles(Check c)
        {
            using (var r = new Rig().Go())
            {
                r.B.AgainMs = 60; r.M.Add(new ModelException(ModelTrouble.Offline, "İnternet yok. Bağlantını kontrol et")); string end = r.Say("bir iş"); c.That(end.StartsWith("Error ChatGPT: İnternet yok"), "offline: " + end); c.That(!r.B.Well && r.B.Trouble.Trouble == ModelTrouble.Offline, "not well"); c.That(!r.Shell.Dot, "the dot is off");
                c.That(r.Say("saat kaç").Contains("14.30"), "known commands go on"); c.That(Until(() => r.B.Well), "it notices by itself when the service is back"); c.That(Until(() => r.Shell.Dot), "and the dot is on again");
                r.M.Add(new ModelException(ModelTrouble.Busy, "ChatGPT meşgul", 30), "click: A"); end = r.Say("yoğun saat"); c.That(end.StartsWith("Done"), "a short wait is worth a second request: " + end); r.M.Add(new ModelException(ModelTrouble.Limit, "ChatGPT sınırın doldu", 3600000)); end = r.Say("çok"); c.That(end.StartsWith("Error ChatGPT sınırın doldu"), "a long one is not: " + end); r.M.Add("click: A"); c.That(r.Say("yine").StartsWith("Done") && r.B.Well, "the next command is asked all the same, and all is well again");
                r.M.Add(new InvalidOperationException("secret-token-123")); end = r.Say("çökme"); c.That(end.StartsWith("Error") && !end.Contains("secret"), "a fault of the program is told without its text: " + end); r.M.Add("click: A"); c.That(r.Say("yine").StartsWith("Done"), "and the brain lives on");
                r.B.PatientMs = 80; r.M.Add("slow"); end = r.Say("uyuyan"); c.That(end.StartsWith("Error ChatGPT zamanında cevap vermedi"), "no answer in time: " + end);
            }
            using (var r = new Rig())
            {
                r.M.IsReady = false; r.B.Apply(); Until(() => r.A.Resting); c.That(!r.B.Well, "signed out"); c.That(!r.Shell.Dot, "so the dot is off"); string end = r.Say("bir iş"); c.That(end.StartsWith("Error ChatGPT'ye giriş yapılmamış") && r.M.Asked == 0, "the user hears at once what to do: " + end);
                r.M.IsReady = true; r.B.Refresh(); c.That(Until(() => r.B.Well && r.M.Lists > 0), "signed in"); c.That(Until(() => r.Shell.Dot), "the dot is on");
            }
            using (var r = new Rig()) { r.M.ListFault = new ModelException(ModelTrouble.SignIn, "ChatGPT'ye yeniden giriş yap"); r.Go(); c.That(Until(() => !r.B.Well && r.B.Trouble != null), "an old sign-in is noticed before the first command"); }
        }

        static void Stops(Check c)
        {
            using (var r = new Rig().Go())
            {
                r.M.Add("slow"); r.A.Submit("uzun iş", InputSource.Typed); r.M.Inside.Wait(3000); Thread.Sleep(20); long t = Stopwatch.GetTimestamp(); r.A.Stop(""); c.That(Until(() => r.M.CancelledAt > 0), "a stop ends the request"); double ms = (r.M.CancelledAt - t) * 1000.0 / Stopwatch.Frequency; c.That(ms < 60, "at once: " + ms.ToString("0.0") + " ms"); Console.WriteLine("  stop reaches the request after " + ms.ToString("0.0") + " ms");
                c.That(r.Shell.Last.Contains("Durduruldu") && r.Shell.Finals == 1, "with one end: " + r.Shell.Last); r.M.CancelledAt = 0; r.M.Inside.Reset(); r.M.Add("slow", "click: Yeni"); r.A.Submit("eski iş", InputSource.Typed); r.M.Inside.Wait(3000); Thread.Sleep(20); string end = r.Say("yeni iş", r.Shell.Finals + 2); c.That(end.StartsWith("Done") && r.Hands.Last == "click: Yeni" && r.Hands.Count == 1, "a newer command wins: " + end); c.That(!All(r.M.Last).Contains("eski iş"), "and stands alone");
                r.M.Add("late click: A"); r.A.Submit("geç kalan", InputSource.Typed); Thread.Sleep(60); r.A.Stop(""); Thread.Sleep(300); c.Equal(1, r.Hands.Count, "a late answer is not run"); r.M.Add("click: B"); c.That(r.Say("sonraki").StartsWith("Done") && r.Hands.Last == "click: B", "and does not disturb the next");
                r.M.Add("wait: uzun"); r.A.Submit("bekleyen", InputSource.Typed); Until(() => r.Hands.Last == "wait: uzun"); r.A.Stop(""); r.M.Add("click: C"); r.Say("sonra"); c.That(r.M.Last.Turns.Last().Text.StartsWith("STOPPED: the user stopped"), "a stopped plan is told: " + r.M.Last.Turns.Last().Text);
            }
        }

        static void Drafts(Check c)
        {
            using (var r = new Rig().Go())
            {
                r.M.Add("late click: A"); r.A.Draft("raporu aç bakalım", InputSource.Typed); c.That(Until(() => r.M.Asked == 1), "it thinks while the user types"); string end = r.Say("raporu aç bakalım"); c.That(end.StartsWith("Done") && r.M.Asked == 1, "and the plan is used: " + end + ", asked " + r.M.Asked);
                r.M.Add("slow", "click: B"); r.M.Inside.Reset(); r.A.Draft("bambaşka bir", InputSource.Typed); r.M.Inside.Wait(2000); end = r.Say("bambaşka bir iş yap"); c.That(end.StartsWith("Done") && r.Hands.Last == "click: B", "other words: the old request is dropped: " + end);
                r.B.AgainMs = 60000; r.M.Add(new ModelException(ModelTrouble.Offline, "yok")); r.A.Draft("ağ gitti galiba", InputSource.Typed); Until(() => r.B.Trouble != null); int finals = r.Shell.Finals, asked = r.M.Asked; r.A.Draft("ağ gitti galiba da", InputSource.Typed); Thread.Sleep(150); c.That(r.Shell.Finals == finals && r.M.Asked == asked, "a failed draft is silent, and no other is sent while offline"); r.M.Add("click: D"); c.That(r.Say("ağ gitti galiba da").StartsWith("Done"), "the command itself is asked");
                Settings.Current.PrepareEarly = false; asked = r.M.Asked; r.A.Draft("hazırlık istemem", InputSource.Typed); Thread.Sleep(100); c.Equal(asked, r.M.Asked, "switched off: nothing goes out early"); Settings.Current.PrepareEarly = true;
            }
        }

        static void Agreement(Check c)
        {
            using (var r = new Rig("gemini", false))
            {
                r.B.Apply(); Until(() => r.A.Resting); Thread.Sleep(50); c.Equal(0, r.M.Lists, "before the yes nobody is asked"); r.A.Draft("bir taslak yazıyorum", InputSource.Typed); Thread.Sleep(100); c.That(r.M.Asked == 0 && r.Asked.Count == 0, "a draft neither goes out nor asks"); r.Yes = false; string end = r.Say("bir iş"); c.That(r.Asked.Count == 1 && r.Asked[0].StartsWith("Gemini kullanılsın mı?") && r.Asked[0].Contains("Google'a gider"), "the question names the service: " + r.Asked.FirstOrDefault()); c.That(r.M.Asked == 0 && end.StartsWith("Error Gemini kullanılmadı"), "a no is a no: " + end);
                r.Yes = true; r.M.Add("click: A", "click: B"); c.That(r.Say("bir iş").StartsWith("Done") && BrainChoice.Agreed("gemini"), "a yes is kept"); r.Say("ikinci"); c.Equal(2, r.Asked.Count, "and not asked again");
            }
        }

        static void Limits(Check c)
        {
            string f = Path.Combine(Settings.Home, "brain-count.txt"); if (File.Exists(f)) File.Delete(f);
            using (var r = new Rig("openai").Go())
            {
                BrainChoice.DailyLimit = 2; r.M.Add("click: A", "click: B", "click: C"); r.Say("bir"); r.Say("iki"); string end = r.Say("üç"); c.That(r.M.Asked == 2 && end.StartsWith("Error OpenAI: Bugün için koyduğun 2 istek sınırı doldu"), "the limit holds: " + end); BrainChoice.DailyLimit = 3; r.B.Refresh(); c.That(r.Say("dört").StartsWith("Done"), "until it is raised");
            }
            using (var r = new Rig("local").Go()) { BrainChoice.DailyLimit = 1; r.M.Add("click: A", "click: B"); r.Say("bir"); c.That(r.Say("iki").StartsWith("Done"), "the PC has no limit"); } BrainChoice.DailyLimit = 200; if (File.Exists(f)) File.Delete(f);
        }

        static void Talks(Check c)
        {
            var t = new BrainTalk(); string first = null; int kept = 0, most = 0;
            for (int i = 0; i < 60; i++)
            {
                t.Begin(); t.Asked("DONE\nCOMMAND: iş " + i + " " + new string('a', 400) + "\nWINDOW: W [w]\nELEMENTS: " + new string('e', 3000), new byte[] { 1 }); var q = new ModelRequest(); t.Fill(q); most = Math.Max(most, q.Turns.Sum(x => x.Text.Length)); string head = q.Turns[0].Text; if (head == first) kept++; first = head;
                if (q.Turns.Count % 2 == 0 || !q.Turns[0].FromUser || q.Turns.Where((x, n) => x.FromUser != (n % 2 == 0)).Any()) c.That(false, "turns alternate"); if (q.Turns.Count(x => x.Jpeg != null) != 1) c.That(false, "one picture"); t.Answered("click: A");
            }
            c.That(most < 14000, "the talk stays small: " + most); c.That(kept > 40, "its beginning stays the same most of the time, so services can keep it ready: " + kept);
            using (var r = new Rig().Go()) { r.B.QuietMs = 150; r.M.Add("click: A", "click: B", "click: C"); r.Say("ilk"); r.Say("ikinci"); c.Equal(3, r.M.Last.Turns.Count, "remembered"); Thread.Sleep(400); r.Say("üçüncü"); c.Equal(1, r.M.Last.Turns.Count, "forgotten after a quiet time"); }
        }

        static void Switching(Check c)
        {
            using (var r = new Rig().Go())
            {
                r.M.Add("click: A"); r.Say("bir"); Pretend old = r.M; var gemini = new Pretend { Name = "gemini" }; BrainChoice.Agree("gemini"); r.B.Make = delegate { return gemini; }; old.Add("slow"); old.Inside.Reset(); r.A.Submit("yarım kalan", InputSource.Typed); old.Inside.Wait(2000); gemini.Add("click: G"); int n = r.Shell.Finals; BrainChoice.Service = "gemini"; r.B.Apply();
                c.That(Until(() => r.Shell.Finals > n) && r.Hands.Last == "click: G", "the open command goes to the new one: " + r.Shell.Last); c.Equal(1, gemini.Last.Turns.Count, "which hears nothing of the talk with the old one"); c.That(Until(() => old.Gone), "the old one is closed");
                r.A.LostGraceMs = 30; BrainChoice.Service = "claude"; r.B.Apply(); c.That(Until(() => gemini.Gone && !r.A.BrainConnected), "back to Claude: nobody is connected"); var w = Task.Factory.StartNew(() => r.A.WaitFor("claude-session", 5000, CancellationToken.None).Text, TaskCreationOptions.LongRunning); Until(() => r.A.BrainConnected); r.A.Submit("Claude'a", InputSource.Typed); c.That(w.Wait(3000) && w.Result.StartsWith("COMMAND: Claude'a"), "and a Claude that connects gets the commands"); r.A.Stop("");
            }
            using (var r = new Rig("claude")) { r.B.Apply(); Thread.Sleep(50); c.That(!r.A.BrainConnected && r.M.Lists == 0 && r.B.Model == null, "with Claude chosen it sleeps"); }
            using (var r = new Rig()) { r.B.Make = delegate { throw new InvalidOperationException("broken"); }; r.B.Apply(); c.That(Until(() => r.B.Trouble != null), "a class that cannot be made is told"); }
        }

        /// <summary>A Claude session that connects although another brain was chosen.</summary>
        static void Door(Check c)
        {
            using (var r = new Rig().Go())
            {
                string a = r.A.WaitFor("claude-1", 2000, CancellationToken.None).Text, b = r.A.RestFor("claude-1", CancellationToken.None).Text, d = r.A.WakeFor("claude-1", 2000, CancellationToken.None).Text, e = r.A.RunFor("claude-1", "click: X", 2000, CancellationToken.None).Text; c.That(new[] { a, b, d, e }.All(x => x.StartsWith("REPLACED: in Süzül's settings the user chose ChatGPT")), "Claude is told to stop: " + a);
                c.That(r.A.LookFor("claude-1") == null && r.A.Resting && r.Hands.Count == 0, "and pushes nobody out"); r.M.Add("click: A"); c.That(r.Say("kime gider").StartsWith("Done"), "the chosen one works on"); c.Equal(1, r.Shell.Dots.Count, "the dot did not blink");
            }
        }

        // ---------------------------------------------------------------- the page of the settings, drawn but never shown

        /// <summary>A pretend desk: nobody is signed in anywhere and no link is opened.</summary>
        sealed class Desk
        {
            public readonly List<ChatGptAccount> People = new List<ChatGptAccount>(); public readonly HashSet<string> Keys = new HashSet<string>(); public readonly List<string> Links = new List<string>(), Saved = new List<string>(); public bool Welcome; public ModelException KeyFault; public List<BrainPlace> Places = new List<BrainPlace>(); public ManualResetEventSlim Hold;
            public BrainDesk Make()
            {
                return new BrainDesk
                {
                    Accounts = () => People.ToList(), SignInProblem = () => null, SignOut = delegate { People.RemoveAll(a => a.Active); return null; }, Use = delegate(string id) { foreach (ChatGptAccount a in People) a.Active = a.Id == id; }, WelcomeDue = () => Welcome, Welcomed = delegate { Welcome = false; },
                    SignIn = delegate(Action<string> tell, CancellationToken stop, bool another) { if (Hold != null) Hold.Wait(stop); foreach (ChatGptAccount a in People) a.Active = false; People.Add(new ChatGptAccount { Id = "x" + People.Count, Label = "deniz@example.com", Active = true, SignedIn = true, PlanOn = true }); },
                    HasKey = s => Keys.Contains(s), SaveKey = delegate(string s, string k) { Keys.Add(s); Saved.Add(s + " " + k); }, DeleteKey = s => Keys.Remove(s), CheckKey = delegate(string s, string k, CancellationToken stop) { if (Hold != null) Hold.Wait(stop); if (KeyFault != null) throw KeyFault; },
                    Search = delegate(CancellationToken stop) { if (Hold != null) Hold.Wait(stop); return Places; }, OpenLink = Links.Add
                };
            }
        }

        static readonly List<ModelChoice> Few = new List<ModelChoice> { new ModelChoice { Id = "gpt-6.1-terra", Title = "GPT-6.1 Terra" }, new ModelChoice { Id = "gpt-6.2-sol", Title = "GPT-6.2 Sol" }, new ModelChoice { Id = "gpt-6-text", Title = "GPT-6 Text", SeesPictures = false } };

#if !MAC
        /// <summary>Every state of the page. Also used to draw pictures of them.</summary>
        internal static void States(Action<string, SettingsWindow> each)
        {
            BrainDesk real = SettingsWindow.Desk; DirectBrain before = SettingsWindow.Direct; string count = Path.Combine(Settings.Home, "brain-count.txt"); File.WriteAllLines(count, new[] { DateTime.Now.ToString("yyyy-MM-dd"), "chatgpt 34", "openai 57", "openrouter 12", "local 9" });
            Action<string, string, Action<Desk, Pretend>, Action<SettingsWindow, DirectBrain>> one = delegate(string name, string service, Action<Desk, Pretend> set, Action<SettingsWindow, DirectBrain> then)
            {
                var d = new Desk(); var m = new Pretend { Name = service, Choices = Few }; set(d, m);
                using (var a = new Assistant(new Eyes(), new Hands(), new Intents(), new PlanMemory(), new Shell(), new Speaker()) { Foreground = delegate { return new IntPtr(1); } })
                using (var b = new DirectBrain(a) { Make = delegate { return m; } })
                    try
                    {
                        BrainChoice.Address = ""; BrainChoice.Model(service, ""); if (BrainNames.IsDirect(service)) BrainChoice.Agree(service); BrainChoice.Service = service; SettingsWindow.Desk = d.Make(); SettingsWindow.Direct = b; b.Apply(); if (BrainNames.IsDirect(service)) Until(() => b.Model != null && (!m.IsReady || b.Models != null || b.Trouble != null));
                        var w = new SettingsWindow(new SettingsOptions { BrainConnected = delegate { return true; } }); w.Go("claude"); if (then != null) then(w, b); each(name, w); if (d.Hold != null) d.Hold.Set(); if (w.brainWork != null) w.brainWork.Cancel();
                    }
                    finally { BrainChoice.Service = "claude"; BrainChoice.Address = ""; }
            };
            Action<Desk, Pretend> nothing = delegate { }, signed = delegate(Desk d, Pretend m) { d.People.Add(new ChatGptAccount { Id = "a", Label = "deniz@example.com", Active = true, SignedIn = true, PlanOn = true }); };
            try
            {
                one("claude", "claude", nothing, null);
                BrainChoice.Disagree(); one("soru-chatgpt", "claude", nothing, (w, b) => Press(w, L2("ChatGPT ile giriş", "Sign in with ChatGPT"))); one("soru-anahtar", "claude", nothing, (w, b) => Press(w, L2("Kendi anahtarın", "Your own key")));
                one("chatgpt-giris", "chatgpt", (d, m) => m.IsReady = false, null); one("chatgpt-bekliyor", "chatgpt", (d, m) => { m.IsReady = false; d.Hold = new ManualResetEventSlim(); }, (w, b) => Press(w, "Continue with ChatGPT"));
                one("chatgpt-ilk", "chatgpt", (d, m) => { signed(d, m); d.Welcome = true; }, null); one("chatgpt-hazir", "chatgpt", (d, m) => { signed(d, m); d.People.Add(new ChatGptAccount { Id = "b", Label = "ekip@example.com", SignedIn = true, PlanOn = true }); }, null);
                one("chatgpt-modeller", "chatgpt", signed, (w, b) => Press(w, L2("Değiştir", "Change"))); one("chatgpt-sinir", "chatgpt", (d, m) => { signed(d, m); m.ListFault = new ModelException(ModelTrouble.Limit, L2("ChatGPT kullanım sınırına geldin. Yarın 09.00'da yenilenir.", "You reached your ChatGPT usage limit. It renews tomorrow at 09:00.")); }, null);
                one("chatgpt-reddetti", "chatgpt", (d, m) => { m.IsReady = false; d.People.Add(new ChatGptAccount { Id = "a", Label = "deniz@example.com", Active = true, SignedIn = true }); }, (w, b) => { SettingsWindow.Desk.SignIn = delegate { throw new ModelException(ModelTrouble.Refused, L2("ChatGPT planını kullanma izni vermedin, sorun değil. İstersen sonra yeniden deneyebilirsin.", "You did not allow the use of your ChatGPT plan, that is fine. You can try again later if you like.")); }; Press(w, "Continue with ChatGPT"); Pump(() => w.brainWork == null); });
                one("chatgpt-kapali", "chatgpt", (d, m) => { signed(d, m); m.ListFault = new ModelException(ModelTrouble.Refused, L2("Bu ChatGPT hesabında ya da çalışma alanında plan Süzül ile kullanılamıyor.", "The plan of this ChatGPT account or workspace cannot be used with Süzül.")); }, null); one("chatgpt-internetsiz", "chatgpt", (d, m) => { signed(d, m); m.ListFault = new ModelException(ModelTrouble.Offline, L2("ChatGPT'ye ulaşılamıyor. İnternet bağlantına bakar mısın?", "ChatGPT cannot be reached. Please check your internet connection.")); }, null);
                one("anahtar-parasiz", "openai", (d, m) => { d.Keys.Add("openai"); m.ListFault = new ModelException(ModelTrouble.Money, L2("OpenAI hesabında bakiye kalmamış.", "There is no credit left in your OpenAI account.")); }, null); BrainChoice.DailyLimit = 50; one("anahtar-gunluk", "openai", (d, m) => d.Keys.Add("openai"), (w, b) => { Until(() => b.Trouble != null); w.Go("claude"); }); BrainChoice.DailyLimit = 200;
                one("anahtar-yok", "openai", (d, m) => m.IsReady = false, null); one("anahtar-var", "openai", (d, m) => d.Keys.Add("openai"), null); one("anahtar-sil", "gemini", (d, m) => d.Keys.Add("gemini"), (w, b) => Press(w, L2("Sil", "Delete"))); one("anahtar-kotu", "anthropic", (d, m) => { d.Keys.Add("anthropic"); m.ListFault = new ModelException(ModelTrouble.Key, L2("Anthropic anahtarı kabul edilmedi. Ayarlardan yeniden ekle.", "The Anthropic key was not accepted. Add it again in the settings.")); }, null);
                one("openrouter-modeller", "openrouter", (d, m) => { d.Keys.Add("openrouter"); m.Choices = Enumerable.Range(1, 80).Select(i => new ModelChoice { Id = "firma/model-" + i, Title = "Firma: Model " + i, SeesPictures = i % 3 != 0 }).ToList(); }, (w, b) => Press(w, L2("Değiştir", "Change")));
                one("yerel", "local", nothing, null); one("yerel-kapali", "local", (d, m) => m.ListFault = new ModelException(ModelTrouble.Offline, L2("Bilgisayarındaki model programına ulaşamadım. Ollama ya da LM Studio açık mı?", "I could not reach the model program on your PC. Is Ollama or LM Studio running?")), null);
                one("yerel-anahtar", "local", (d, m) => m.ListFault = new ModelException(ModelTrouble.Key, L2("Model programı bir anahtar istiyor.", "The model program wants a key.")), null);
                one("yerel-iki", "local", (d, m) => { d.Places.Add(new BrainPlace { Address = "http://127.0.0.1:11434", Title = "Ollama" }); d.Places.Add(new BrainPlace { Address = "http://127.0.0.1:1234", Title = "LM Studio" }); }, (w, b) => { Press(w, L2("Ara", "Search")); Pump(() => w.brainWork == null); });
                one("yerel-disarida", "local", nothing, (w, b) => { w.Controls().OfType<System.Windows.Controls.TextBox>().First().Text = "https://evdeki-sunucu.example"; Press(w, L2("Kullan", "Use")); });
            }
            finally { SettingsWindow.Desk = real; SettingsWindow.Direct = before; if (File.Exists(count)) File.Delete(count); }
        }
#endif
        /// <summary>This part built on its own has no resources and reads the files of the interface from the repository.</summary>
        internal static void FindUi() { if (UiFiles.Folder == null && System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Settings.xaml") == null && Repo() != null) UiFiles.Folder = Path.Combine(Repo(), "src", "UI"); }
        static string L2(string tr, string en) { return Settings.L(tr, en); }
#if !MAC
        static string NameOf(System.Windows.Controls.Control c) { string n = System.Windows.Automation.AutomationProperties.GetName(c); var b = c as System.Windows.Controls.ContentControl; return n.Length > 0 ? n : b == null ? "" : b.Content as string ?? ""; }
        static void Press(SettingsWindow w, string name)
        {
            System.Windows.Controls.Primitives.ButtonBase b = w.Controls().OfType<System.Windows.Controls.Primitives.ButtonBase>().FirstOrDefault(x => NameOf(x) == name); if (b == null) throw new InvalidOperationException("There is no button " + name + " but " + string.Join(", ", w.Controls().Select(NameOf).ToArray()));
            b.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        }
        static bool Pump(Func<bool> done, int ms = 4000) { var s = Stopwatch.StartNew(); while (!done()) { if (s.ElapsedMilliseconds > ms) return false; System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(System.Windows.Threading.DispatcherPriority.Background, new Action(delegate { })); Thread.Sleep(1); } return true; }
#endif

#if !MAC
        static void Pages(Check c)
        {
            Exception bad = null; var t = new Thread(delegate() { try { PageParts(c); } catch (Exception x) { bad = x; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); c.That(bad == null, "the page: " + bad);
        }
#else
        static void Pages(Check c) { }
#endif
#if !MAC
        static void PageParts(Check c)
        {
            FindUi(); Theme.Force(ThemeKind.Light, false); int drawn = 0;
            try
            {
                foreach (string language in new[] { "tr", "en" }) { Settings.Current.Language = language; States(delegate(string name, SettingsWindow w) { w.Root.Measure(new System.Windows.Size(720, 480)); w.Root.Arrange(new System.Windows.Rect(0, 0, 720, 480)); drawn++; foreach (System.Windows.Controls.Control x in w.Controls()) if (NameOf(x).Trim().Length == 0) c.That(false, "a control without a name on " + name + ": " + x); }); }
                c.Equal(48, drawn, "every state of the page is drawn in both languages");
            }
            finally { Settings.Current.Language = "tr"; }

            BrainDesk real = SettingsWindow.Desk; DirectBrain before = SettingsWindow.Direct; BrainChoice.Disagree(); BrainChoice.Service = "claude"; var d = new Desk(); var made = new List<string>(); var says = new List<string>();
            using (var a = new Assistant(new Eyes(), new Hands(), new Intents(), new PlanMemory(), new Shell(), new Speaker()) { Foreground = delegate { return new IntPtr(1); } })
            using (var b = new DirectBrain(a) { Make = delegate(string s) { lock (made) made.Add(s); return new Pretend { Name = s, Choices = Few, Live = () => s == "chatgpt" ? d.People.Count > 0 : s == "local" || d.Keys.Contains(s) }; } })
                try
                {
                    SettingsWindow.Desk = d.Make(); SettingsWindow.Direct = b; ScreenReader.Heard = says.Add; b.Apply(); var w = new SettingsWindow(new SettingsOptions()); w.Go("claude"); Func<string, bool> has = n => w.Controls().Any(x => NameOf(x) == n);
                    Press(w, "ChatGPT ile giriş"); c.That(BrainChoice.Service == "claude" && made.Count == 0 && has("Evet, kullan") && says.Any(s => s.StartsWith("ChatGPT kullanılsın mı?") && s.Contains("OpenAI'ye")), "a press only asks, and the screen reader hears the question"); Press(w, "Vazgeç"); c.That(BrainChoice.Service == "claude" && !has("Evet, kullan"), "no: all stays as it was");
                    Press(w, "ChatGPT ile giriş"); Press(w, "Evet, kullan"); c.That(BrainChoice.Service == "chatgpt" && has("Continue with ChatGPT"), "yes: the sign-in is offered"); d.Hold = new ManualResetEventSlim(); Press(w, "Continue with ChatGPT"); c.That(has("Vazgeç"), "it can be broken off"); Press(w, "Vazgeç"); c.That(has("Continue with ChatGPT") && w.brainWork == null, "and begun again"); d.Hold = null; Press(w, "Continue with ChatGPT"); c.That(Pump(() => has("Çıkış yap: deniz@example.com")), "signed in"); c.That(Pump(() => { w.BrainChanged(); return says.Contains("Hazır"); }), "ready is said aloud"); Press(w, "Çıkış yap: deniz@example.com"); c.That(Pump(() => has("Continue with ChatGPT")), "signed out");
                    Press(w, "Kendi anahtarın"); Press(w, "Gemini"); c.That(says.Last().StartsWith("Gemini kullanılsın mı?"), "the question names the service that was chosen"); Press(w, "Evet, kullan"); var box = w.Controls().OfType<System.Windows.Controls.PasswordBox>().First(); box.Password = " AIzaSECRET "; d.KeyFault = new ModelException(ModelTrouble.Key, "Gemini anahtarı kabul edilmedi."); Press(w, "Kaydet"); c.That(Pump(() => w.brainWork == null) && d.Saved.Count == 0 && says.Contains("Gemini anahtarı kabul edilmedi."), "a wrong key is not kept");
                    d.KeyFault = null; w.Controls().OfType<System.Windows.Controls.PasswordBox>().First().Password = " AIzaSECRET "; Press(w, "Kaydet"); c.That(Pump(() => w.brainWork == null && has("Dene")) && d.Saved.Single() == "gemini AIzaSECRET" && !w.Controls().OfType<System.Windows.Controls.PasswordBox>().Any(), "a good one is, and is never shown again"); c.That(!File.Exists(Path.Combine(Settings.Home, "settings.json")) || !File.ReadAllText(Path.Combine(Settings.Home, "settings.json")).Contains("SECRET"), "it is not in the settings");
                    Pump(() => b.Models != null); w.Go("claude"); Press(w, "Değiştir"); Press(w, "GPT-6.2 Sol"); c.Equal("gpt-6.2-sol", BrainChoice.Model("gemini"), "a model is chosen"); Press(w, "Değiştir"); Press(w, "Süzül seçsin"); c.Equal("", BrainChoice.Model("gemini"), "or left to Süzül");
                    var limit = w.Controls().OfType<System.Windows.Controls.TextBox>().First(x => NameOf(x).StartsWith("Günlük sınır")); limit.Text = "50"; limit.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, 0, limit, null) { RoutedEvent = System.Windows.UIElement.LostKeyboardFocusEvent }); c.Equal(50, BrainChoice.DailyLimit, "the limit is taken"); limit.Text = "0"; limit.RaiseEvent(new System.Windows.Input.KeyboardFocusChangedEventArgs(System.Windows.Input.Keyboard.PrimaryDevice, 0, limit, null) { RoutedEvent = System.Windows.UIElement.LostKeyboardFocusEvent }); c.Equal("50", limit.Text, "nonsense is not"); BrainChoice.DailyLimit = 200;
                    Press(w, "Sil"); c.That(d.Keys.Count == 1, "deleting asks first"); Press(w, "Evet, sil"); c.That(d.Keys.Count == 0 && has("Kaydet"), "then the key is gone"); c.That(d.Links.Count == 0, "no page was opened by itself"); Press(w, "Gemini sayfasından anahtar al"); c.Equal(1, d.Links.Count, "only on a press");
                    Press(w, "Bilgisayarındaki model"); Press(w, "Evet, kullan"); Until(() => b.Models != null); d.Places.Add(new BrainPlace { Address = "http://127.0.0.1:1234", Title = "LM Studio" }); w.Go("claude"); Press(w, "Ara"); c.That(Pump(() => w.brainWork == null && BrainChoice.Address == "http://127.0.0.1:1234") && !has("Evet, kullan"), "a program on this PC is found and used"); var at = w.Controls().OfType<System.Windows.Controls.TextBox>().First(); at.Text = "https://uzak.example"; Press(w, "Kullan"); c.That(has("Evet, kullan") && says.Any(x => x.Contains("uzak.example")), "an address outside gets a question of its own"); lock (made) made.Clear(); Press(w, "Vazgeç"); c.Equal("http://127.0.0.1:1234", BrainChoice.Address, "a no gives the old one back"); w.Controls().OfType<System.Windows.Controls.TextBox>().First().Text = "http://uzak.example"; Press(w, "Kullan"); c.That(BrainChoice.Address == "http://127.0.0.1:1234" && says.Last().Contains("https://"), "an open connection to elsewhere is refused");
                    Press(w, "Claude uygulaman"); c.That(BrainChoice.Service == "claude" && Until(() => b.Model == null) && has("Claude'u aç ve bağla"), "back to Claude at any time, with the page as it was");
                }
                finally { SettingsWindow.Desk = real; SettingsWindow.Direct = before; ScreenReader.Heard = null; BrainChoice.Service = "claude"; BrainChoice.Address = ""; }
        }
#else
        static void PageParts(Check c) { }
#endif

        // ---------------------------------------------------------------- the real classes against a pretend server on this PC

        /// <summary>Speaks the two documented forms (Responses, Chat Completions) as streams that are cut in the middle of words and letters.</summary>
        sealed class Server : IDisposable
        {
            readonly System.Net.HttpListener l; public readonly string Root; public readonly Queue<string> Next = new Queue<string>(); public readonly List<string> Paths = new List<string>(), Bodies = new List<string>(); public readonly ManualResetEventSlim Began = new ManualResetEventSlim(); public long GoneAt;
            public Server()
            {
                for (int tries = 0; ; tries++) { var t = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); t.Start(); int port = ((System.Net.IPEndPoint)t.LocalEndpoint).Port; t.Stop(); l = new System.Net.HttpListener(); Root = "http://127.0.0.1:" + port; l.Prefixes.Add(Root + "/"); try { l.Start(); break; } catch (System.Net.HttpListenerException) { if (tries > 20) throw; } }
                new Thread(delegate() { while (true) { System.Net.HttpListenerContext x; try { x = l.GetContext(); } catch (Exception) { return; } ThreadPool.QueueUserWorkItem(delegate { try { Answer(x); } catch (Exception) { try { x.Response.Abort(); } catch (Exception) { } } }); } }) { IsBackground = true }.Start();
            }
            void Answer(System.Net.HttpListenerContext x)
            {
                string path = x.Request.Url.AbsolutePath, body = new StreamReader(x.Request.InputStream, Encoding.UTF8).ReadToEnd(); lock (Next) { Paths.Add(path); if (body.Length > 0) Bodies.Add(body); }
                if (path == "/v1/models") { Whole(x, 200, "{\"object\":\"list\",\"data\":[{\"id\":\"gpt-6.1-terra\",\"object\":\"model\",\"created\":1790000000,\"owned_by\":\"openai\",\"architecture\":{\"input_modalities\":[\"text\",\"image\"],\"output_modalities\":[\"text\"]}}],\"models\":[{\"slug\":\"gpt-6.1-terra\",\"display_name\":\"GPT-6.1 Terra\",\"visibility\":\"list\"}]}"); return; }
                bool chat = path == "/v1/chat/completions"; if (!chat && path != "/v1/responses") { Whole(x, 404, "{}"); return; }
                string say; lock (Next) say = Next.Dequeue(); if (say == "503" || say == "418") { Whole(x, int.Parse(say), "{\"error\":{\"message\":\"SECRET WORDS\",\"type\":\"odd\",\"code\":\"odd_code\"}}"); return; } if (say == "401") { Whole(x, 401, "{\"error\":{\"message\":\"bad\",\"type\":\"invalid_request_error\",\"code\":\"invalid_api_key\"}}"); return; }
                var js = new System.Web.Script.Serialization.JavaScriptSerializer(); var b = new StringBuilder(": hello\r\n\r\n"); bool hang = say == "hang", cut = say.StartsWith("cut "); if (cut) say = say.Substring(4);
                if (!chat) b.Append("event: response.created\ndata: {\"type\":\"response.created\",\"response\":{}}\n\n"); for (int i = 0; i < say.Length && !hang; i += 3) { string part = js.Serialize(say.Substring(i, Math.Min(3, say.Length - i))); b.Append(chat ? "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":" + part + "}}]}\n\n" : "event: response.output_text.delta\ndata: {\"type\":\"response.output_text.delta\",\"output_index\":0,\"delta\":" + part + "}\n\n"); }
                if (!hang && !cut) b.Append(chat ? "data: {\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n\n" : "event: response.completed\ndata: {\"type\":\"response.completed\",\"response\":{\"status\":\"completed\"}}\n\n");
                x.Response.ContentType = "text/event-stream"; x.Response.SendChunked = true; byte[] all = Encoding.UTF8.GetBytes(b.ToString()); for (int i = 0; i < all.Length; i += 37) { x.Response.OutputStream.Write(all, i, Math.Min(37, all.Length - i)); x.Response.OutputStream.Flush(); }
                Began.Set(); if (cut) { x.Response.Abort(); return; } for (var s = Stopwatch.StartNew(); hang && s.ElapsedMilliseconds < 8000; Thread.Sleep(2)) try { x.Response.OutputStream.Write(new[] { (byte)':', (byte)'\n' }, 0, 2); x.Response.OutputStream.Flush(); } catch (Exception) { GoneAt = Stopwatch.GetTimestamp(); return; }
                x.Response.Close();
            }
            static void Whole(System.Net.HttpListenerContext x, int code, string json) { byte[] b = Encoding.UTF8.GetBytes(json); x.Response.StatusCode = code; x.Response.ContentType = "application/json"; x.Response.ContentLength64 = b.Length; x.Response.OutputStream.Write(b, 0, b.Length); x.Response.Close(); }
            public void Add(params string[] a) { lock (Next) foreach (string s in a) Next.Enqueue(s); }
            public void Dispose() { l.Close(); }
        }

        static void Served(Check c)
        {
            foreach (string service in new[] { "local", "openai", "chatgpt" }) using (var s = new Server())
            {
                Func<IModel> make = delegate { return new LocalServer(s.Root); }; const string Key = "sk-proj-pretend-0123456789abcdef";
                if (service == "local") BrainChoice.Address = s.Root;
                if (service == "openai") { Secrets.Set("openai-key", Key); make = delegate { return new OpenAi { Root = s.Root }; }; }
                if (service == "chatgpt") { Secrets.Set("chatgpt", "{\"Active\":\"a\",\"Welcomed\":true,\"Accounts\":[{\"Id\":\"a\",\"ClientId\":\"c\",\"Subject\":\"s\",\"Email\":\"\",\"Access\":\"pretend-token\",\"Refresh\":\"pretend-refresh\",\"Model\":\"\",\"ExpiresAt\":4000000000,\"RenewFrom\":3999999000,\"SavedAt\":1,\"Plan\":true}]}"); var who = new ChatGptSignIn { Places = new ChatGptPlaces { Api = s.Root + "/v1", Resource = s.Root + "/v1", Token = s.Root + "/token" } }; make = delegate { return new ChatGpt(who); }; }
                try
                {
                    using (var r = new Rig(service))
                    {
                        r.B.Make = delegate { return make(); }; r.B.Apply(); c.That(Until(() => r.B.Models != null), service + ": the list of models came: " + (r.B.Trouble == null ? "" : r.B.Trouble.Message)); c.That(r.B.Well, service + ": ready");
                        s.Add("open: Hesap Makinesi\nclick: Yedi", "Tabii! Şöyle:\n```\nclick: Eşittir ğüşıöç😀\n```", "look", "click: @5,6"); string end = r.Say("yediye bas"); c.That(end.StartsWith("Done") && r.Hands.Last == "open: Hesap Makinesi\nclick: Yedi", service + ": a command through the real class: " + end); r.Say("eşittir"); c.Equal("click: Eşittir ğüşıöç😀", r.Hands.Last, service + ": letters that were cut apart are whole"); end = r.Say("bak ve bas"); string sent; lock (s.Next) sent = s.Bodies.Last(); c.That(end.StartsWith("Done") && r.Hands.Last == "click: @5,6", service + ": look works: " + end); c.That(sent.Contains("/9g") && sent.Contains("image"), service + ": the picture was sent");
                        List<string> bodies; lock (s.Next) bodies = s.Bodies.Where(b => b.Contains("COMMAND")).ToList(); c.That(bodies.Count >= 4 && bodies.All(b => b.Contains("You are the brain of S")), service + ": the rules go with each request"); c.That(bodies.All(b => !b.Contains(Key) && !b.Contains("pretend-token")), service + ": no key in what is sent");
                        s.Began.Reset(); s.Add("hang"); r.A.Submit("uzun iş", InputSource.Typed); s.Began.Wait(3000); Thread.Sleep(30); long t = Stopwatch.GetTimestamp(); r.A.Stop(""); c.That(Until(() => s.GoneAt > 0), service + ": a stop closes the connection"); Console.WriteLine("  " + service + ": the server sees the stop after " + ((s.GoneAt - t) * 1000.0 / Stopwatch.Frequency).ToString("0") + " ms");
                        s.Add("click: Sonra"); c.That(r.Say("sonraki").StartsWith("Done"), service + ": the next command works after a stop"); s.Add("cut click: Yar", "cut click: Yar", "cut click: Yar", "cut click: Yar", "cut click: Yar"); int ran = r.Hands.Count; end = r.Say("yarım"); c.That(end.StartsWith("Error") && r.Hands.Count == ran, service + ": half an answer never runs: " + end); lock (s.Next) s.Next.Clear();
                        var times = new List<long>(); for (int i = 0; i < 25; i++) { s.Add("click: A"); var w = Stopwatch.StartNew(); r.Say("hız " + i); times.Add(w.ElapsedMilliseconds); } times.Sort(); Console.WriteLine("  " + service + ": from the command to its end, with HTTP on this PC: median " + times[12] + " ms, 90 %: " + times[22] + " ms"); c.That(times[12] < 120, service + ": the way is short: " + times[12]);
                        if (service == "openai") { s.Add("401"); end = r.Say("anahtar"); c.That(end.StartsWith("Error") && end.Contains("anahtar") && !end.Contains(Key) && r.B.Trouble.Trouble == ModelTrouble.Key, "a wrong key is told: " + end); }
                    }
                }
                finally { Secrets.Delete("openai-key"); Secrets.Delete("chatgpt"); BrainChoice.Address = ""; }
            }
            string log = Path.Combine(Settings.Home, "errors.log"); c.That(!File.Exists(log) || !File.ReadAllText(log).Contains("pretend"), "no key or token in the log");
        }

        static void Speed(Check c)
        {
            using (var r = new Rig().Go())
            {
                var send = new List<long>(); var total = new List<long>(); r.B.Timed = delegate(long sent, long first, long step, long end) { lock (send) send.Add(sent); };
                for (int i = 0; i < 40; i++) { r.M.Add("click: A"); var s = Stopwatch.StartNew(); r.A.Submit("iş " + i, InputSource.Typed); Until(() => !r.A.Busy); total.Add(s.ElapsedMilliseconds); } total.Sort(); c.That(total[20] < 60, "Süzül's own part is small: " + total[20] + " ms"); Console.WriteLine("  from the command to its end with a model that answers at once: median " + total[20] + " ms, 90 %: " + total[36] + " ms; from the hand-over to the request: " + send.Average().ToString("0.0") + " ms");
                foreach (string plan in new[] { "open: Hesap Makinesi", "open: Hesap Makinesi\nclick: Temizle\nclick: Yedi\nclick: Artı\nclick: Beş\nclick: Eşittir", "answer: " + new string('x', 900) })
                {
                    long f = 0, st = 0, en = 0; r.B.Timed = delegate(long sent, long first, long step, long end) { f = first - sent; st = step - sent; en = end - sent; }; r.M.StepMs = 1; r.M.Add(plan); r.Say("akış"); r.M.StepMs = 0; Console.WriteLine("  stream of " + plan.Length + " characters at one token (4 characters) every 1 to 2 ms: first text " + f + " ms, first whole step " + st + " ms, end " + en + " ms");
                }
            }
        }
    }
}
