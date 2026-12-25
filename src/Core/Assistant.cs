// The life of a command: words -> local intent -> memory -> Claude -> one final status.
//
// Threads: one worker runs everything that touches the desktop. Bridge threads only hand over text and wait.
// All state lives under one lock (gate). Nothing outside this class is ever called while the lock is held:
// messages for the shell and the speaker go through "outbox", which keeps their order.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Suzul
{
    /// <summary>What a waiting brain gets. Delivery is not 0 when the text hands over a command.</summary>
    public sealed class BrainAnswer { public string Text = ""; public int Delivery; }

    public sealed class BrainPicture { public byte[] Jpeg; public int Width, Height; }

    public sealed partial class Assistant : IAssistant, IDisposable
    {
        enum Stage { New, Local, NeedsBrain, WithBrain, PlanReady, Running, Over }
        enum By { Here, Memory, Claude }

        sealed class Command
        {
            public string Words, Norm, Program;      // Program: where the user was, part of the memory key
            public InputSource Source;
            public IntPtr Window;
            public Stopwatch Clock = Stopwatch.StartNew();
            public Stage Stage = Stage.New;
            public long Since;                       // when Stage last changed
            public volatile bool Stopped;            // read by the hands between steps
            public bool IsDraft;
            public int Rounds;                       // times it was handed to Claude
            public int Delivery;                     // id of the latest hand-over
            public int Runs;                         // plans carried out
            public bool Failed;                      // the latest acting plan did not reach its end
            public bool Unverified;
            public By Who = By.Here;
            public bool Owed;                        // Claude left before hearing how its plan ended
            public string Plan;                      // from Claude, not run yet
            public string Message;                   // why Claude has to answer again; null: first time
            public string Outcome = "";              // for Claude, once Over
            public LessonRun Lesson;                 // the job that was learned by watching, when these words are its name
            public Command Before;                   // the command that these words correct or add to; Words are its words then
            public string Added;                     // and this is what the user said after them
            public bool Late, Relearn;               // Late: Before was done already. Relearn: its plan came from the memory and was wrong
            public readonly List<string> Did = new List<string>();      // steps carried out so far
            public DueWork Due;                      // set when nobody gave it just now but its time has come, see Errands.cs
            public Task<SelectedText> Selected;      // what is selected, when the words are about that
            public volatile string Shown;            // and what of it Claude was given
        }

        /// <summary>One brain call that is waiting for text. Only the newest one is served.</summary>
        sealed class Call { public bool Replaced, Rests; }

        // Limits; the tests shorten them.
        internal int CorrectMs = 10000;              // "hayır, sağdaki" belongs to a command that ended this short ago
        internal int NoBrainMs = 60000;              // a command waits this long for a brain
        internal int SilenceMs = 120000;             // a brain may think this long
        internal int GraceMs = 20000;                // still "connected" between two calls
        internal int LostGraceMs = 3000;             // the same after a broken connection
        internal int DraftGapMs = 1500, DraftLifeMs = 60000, DraftMinLength = 8;
        internal const int MaxRounds = 10;
        const int PictureEdge = 1280;

        internal Func<IntPtr> Foreground = Native.GetForegroundWindow;
        internal Func<IntPtr, string> ProgramOf = Native.ProcessName, TitleOf = Native.Title; internal Func<IntPtr, IntPtr> OwnerOf = Native.BubbleOwner;
        internal Func<IntPtr, SelectedText> Peek = delegate(IntPtr h) { return Selection.Read(h, 500, null); };
        /// <summary>A command was given while this window was worked on. Called at once, on the thread of the caller; it must not wait.</summary>
        public Action<IntPtr> Began = delegate { };
        /// <summary>Typed words that another part does, such as "dikte başlat", with the window the user was in. True: it took them.</summary>
        public Func<string, IntPtr, bool> Elsewhere = delegate { return false; };

        public const string NoCommand = "NO COMMAND YET";
        public const string Replaced = "REPLACED: a newer call or another Claude took over. Stop here unless you made that newer call yourself.";
        public const string Closed = "CLOSED: Süzül was closed. Stop.";
        const string NotRun = "NO COMMAND: this plan was not run, nothing was asked.\n";
        public const string StillRunning = "STILL RUNNING";

        readonly IEyes eyes; readonly IHands hands; readonly IIntents intents; readonly PlanMemory memory; readonly IShell shell; readonly ISpeaker speaker;
        readonly object gate = new object(), lookGate = new object();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Thread worker;

        Command current, draft, holder;              // holder: the command Claude was given last
        Call active; string owner = "";
        string wanted; InputSource wantedSource; string lastDraft = ""; long lastDraftAt = long.MinValue / 2;
        long brainUntil = -1; bool brainShown, closing; int deliveries; string lastStatus = "";
        readonly Queue<Action> outbox = new Queue<Action>(); bool draining;

        public Assistant(IEyes eyes, IHands hands, IIntents intents, PlanMemory memory, IShell shell, ISpeaker speaker)
        {
            this.eyes = eyes; this.hands = hands; this.intents = intents; this.memory = memory; this.shell = shell; this.speaker = speaker;
            worker = new Thread(Work) { IsBackground = true, Name = "Suzul worker" };
            worker.TrySetApartmentState(ApartmentState.MTA);
            worker.Start();
        }

        // ---------------------------------------------------------------- called by the shell and the voice loop

        public bool Busy { get { lock (gate) return current != null; } }
        public bool BrainConnected { get { lock (gate) return ShownAsConnected(); } }
        /// <summary>The bridge tells it. Only its first line: without the card the lines below are what was copied or read for the user alone.</summary>
        internal string LastStatus { get { lock (gate) return lastStatus; } }

        public void Submit(string words, InputSource source)
        {
            words = (words ?? "").Trim(); if (words.Length == 0) return;
            string norm = TextTools.Norm(words); IntPtr window = CurrentWindow(); if (source == InputSource.Typed && Elsewhere(words, window)) return;
            Began(window);
            FollowUp follow = IsWrong(norm) ? FollowUp.New : Correction.Of(words); if (follow == FollowUp.No && Busy) { Stop(null); return; }
            lock (gate)
            {
                if (closing) return;
                Command root = Follows(follow); bool late = root != null && root != current, relearn = follow == FollowUp.Corrects && root != null && root == lastRepeatable;
                if (root != null && !late) { End(root, "STOPPED: the user added something to this command; the next COMMAND holds both."); current = null; if (root.Due != null) { DueWork due = root.Due; outbox.Enqueue(delegate { due.End(StatusKind.Warning, "", Errands.TakenOver); }); } }      // whoever set it off waits for its end
                if (!IsWrong(norm)) lastRepeatable = null;
                if (current != null) Finish(current, StatusKind.Warning, Settings.L("Yarıda bırakıldı, yeni komut geldi", "Stopped for your new command"), "STOPPED: the user gave a new command.", null);
                outbox.Enqueue(speaker.Stop);
                Command c = draft; draft = null; wanted = null; lastDraft = "";
                if (root != null)
                {
                    if (c != null) Drop(c, "STOPPED: the user went on with other words.");
                    c = new Command { Words = root.Words, Added = root.Added == null ? words : root.Added + " / " + words, Before = root, Late = late, Relearn = relearn, Norm = TextTools.Norm(root.Words + " " + words), Source = source, Window = window, Since = Now };
                }
                else if (c != null && c.Stage != Stage.Over && c.Norm == norm && c.Window == window)
                {
                    // Claude already has these words, maybe even the plan is here.
                    c.IsDraft = false; c.Words = words; c.Source = source; c.Clock = Stopwatch.StartNew(); c.Since = Now; c.Who = By.Claude;
                }
                else
                {
                    if (c != null) Drop(c, "STOPPED: the user went on with other words.");
                    c = new Command { Words = words, Norm = norm, Source = source, Window = window, Since = Now };
                }
                current = c;
                if (c.Stage != Stage.New && c.Stage != Stage.PlanReady) ShowThinking();
                Changed();
            }
            Flush();
        }

        public void Draft(string words, InputSource source)
        {
            Began(CurrentWindow());                      // the user is about to finish: whatever answers can look at the screen now
            words = (words ?? "").Trim();
            if (words.Length < DraftMinLength || !Settings.Current.PrepareEarly) return;
            string norm = TextTools.Norm(words);
            lock (gate)
            {
                if (closing || current != null || !Connected() || active != null && active.Rests && source == InputSource.Voice && Settings.Current.HandsFree) return;      // talk in the room does not wake a resting Claude
                if (IsWrong(norm)) { wanted = null; return; }                 // done here at once
                if (norm == lastDraft || Follows(Correction.Of(words)) != null) { wanted = null; return; }
                wanted = words; wantedSource = source; Monitor.PulseAll(gate);
            }
        }

        public Action<bool> Halted = delegate { };   // the user stopped; true: by saying so
        public void Stop(string reason)
        {
            Halted(!string.IsNullOrEmpty(reason));
            lock (gate)
            {
                outbox.Enqueue(speaker.Stop); wanted = null; lastDraft = "";
                if (draft != null) { Drop(draft, "STOPPED: the user stopped."); draft = null; }
                if (current != null) Finish(current, StatusKind.Warning, string.IsNullOrEmpty(reason) ? Settings.L("Durduruldu", "Stopped") : reason, "STOPPED: the user stopped this command.", null);
                Changed();
            }
            Flush();
        }

        /// <summary>Something Süzül says by itself, such as a timer that is due. It belongs to no command and leaves a running one alone.</summary>
        public void Announce(string text)
        {
            lock (gate)
            {
                if (closing || string.IsNullOrWhiteSpace(text)) return; string all = WithNews(text); news = all; newsAt = Now; outbox.Enqueue(delegate { var a = shell as IAnnouncer; if (a != null) a.Announce(all); else shell.Answer(all, null); });
                if (current == null) Post(StatusKind.Done, Echo(all)); else if (!Settings.Current.AnswerCard) { unsaid = unsaid == null ? text : unsaid + "\n" + text; Monitor.PulseAll(gate); }
                if (Settings.Current.SpeakReplies) { string s = AnswerText.Spoken(text); outbox.Enqueue(delegate { speaker.Say(s); }); }
            }
            Flush();
        }

        // A reminder must not vanish because something else is said right after it: the card shows both. Without the card it waits until the command that runs is over.
        string news, unsaid; long newsAt; const int NewsMs = 10000; internal int UnsaidMs = 2500;
        string WithNews(string text) { return news != null && Now - newsAt < NewsMs && news.Length < 600 ? news + "\n" + text : text; }
        bool NewsDue() { return unsaid != null && current == null && Now - finishedAt >= UnsaidMs; }

        public IntentResult Preview(string words, InputSource source)
        {
            words = (words ?? "").Trim(); if (words.Length == 0) return new IntentResult();
            string norm = TextTools.Norm(words); if (IsWrong(norm)) return new IntentResult { Complete = norm.IndexOf(' ') > 0 };   // "yanlış" alone may be the start of a sentence
            lock (gate) if (current != null && Follows(Correction.Of(words)) != null) return new IntentResult();      // the whole sentence goes to Claude, with the command that runs
            var r = Resolve(words, source, CurrentWindow());
            if (r.IsLocal || !Settings.Current.Memory) return r;
            string plan = Recall(words, SafeProgram(CurrentWindow()));
            return plan == null ? r : new IntentResult { Plan = plan, Complete = true, Heard = r.Heard };
        }

        public string SpeechHint()
        {
            var b = new StringBuilder(Settings.L("Türkçe bilgisayar komutları: Chrome'u aç, kaydet, sesi kıs, bunu düzelt, dikte başlat. ", "Computer commands: open Chrome, save, volume down, fix this, start dictation. "));
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                var own = intents as Intents; if (own != null) foreach (string n in own.RoutineNames()) if (!AddHint(b, seen, n, 200)) break;       // words that only this user says
                int taught = b.Length; foreach (string n in OwnWords()) if (!AddHint(b, seen, n, taught + 150)) break; taught = b.Length - taught;       // and names that Whisper gets wrong without help
                IntPtr at = CurrentWindow(); Pack here = ProgramPacks.For(SafeProgram(at), TitleOf(at)); int from = b.Length; if (here != null) foreach (string n in here.Words) if (!AddHint(b, seen, n, from + 160)) break; taught += b.Length - from;      // "jilet aracı"
                foreach (string n in eyes.OpenWindowNames() ?? new List<string>()) if (!AddHint(b, seen, n, 300 + taught)) break;
                foreach (UiElement e in eyes.List(false) ?? new List<UiElement>()) if (!e.IsPassword && !AddHint(b, seen, e.Name, 600)) break;
            }
            catch (Exception e) { ErrorLog.Write("speech hint", e); }   // the hint only improves recognition
            return b.ToString().TrimEnd(' ', ',') + ".";
        }
        /// <summary>Words the user taught, the most used first.</summary>
        public Func<List<string>> OwnWords = delegate { return new List<string>(); };
        static bool AddHint(StringBuilder b, HashSet<string> seen, string name, int limit)
        {
            name = (name ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (name.Length < 2 || name.Length > 40 || !seen.Add(name)) return true;
            if (Han.Length(b.ToString()) + Han.Length(name) > limit) return false;           // Whisper counts a Chinese letter like a word
            b.Append(name).Append(", "); return true;
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (closing) return;
                if (draft != null) { Drop(draft, Closed); draft = null; }
                if (current != null) Finish(current, StatusKind.Warning, Settings.L("Süzül kapanıyor", "Süzül is closing"), Closed, null);
                closing = true; Monitor.PulseAll(gate);
            }
            Flush();
            if (Thread.CurrentThread != worker && !worker.Join(3000)) ErrorLog.Write("closing", new TimeoutException("The last action did not stop within 3 s."));
        }

        // ---------------------------------------------------------------- the worker

        void Work()
        {
            while (true)
            {
                Command c = null; string plan = null, next = null; InputSource nextSource = InputSource.Typed; bool talk = false;
                lock (gate)
                {
                    while (true)
                    {
                        if (closing) return;
                        CheckTimes();
                        if (outbox.Count > 0 && !draining) { talk = true; break; }
                        if (NewsDue()) { Post(StatusKind.Done, Echo(unsaid)); unsaid = null; continue; }
                        if (current != null && current.Stage == Stage.New) { c = current; SetStage(c, Stage.Local); break; }
                        if (current != null && current.Stage == Stage.PlanReady) { c = current; plan = c.Plan; c.Plan = null; SetStage(c, Stage.Running); break; }
                        if (DraftDue()) { next = wanted; nextSource = wantedSource; wanted = null; lastDraftAt = Now; break; }
                        Monitor.Wait(gate, NextCheck());
                    }
                }
                try
                {
                    if (talk) Flush();
                    else if (next != null) PrepareDraft(next, nextSource);
                    else if (plan != null) RunPlan(c, plan, By.Claude);
                    else TryHere(c);
                }
                catch (Exception e)
                {
                    // Never let one bad command end the worker, and never hide it.
                    ErrorLog.Write("command", e);
                    if (c != null) { lock (gate) Finish(c, StatusKind.Error, Settings.L("Beklenmeyen hata: ", "Unexpected error: ") + e.Message, "STOPPED: internal error: " + e.Message, null); }
                }
                Flush();
            }
        }

        void TryHere(Command c)
        {
            PointAt(c); c.Program = SafeProgram(c.Window); if (c.Due != null && !Countdown(c)) return;
            if (IsWrong(c.Norm)) { ForgetLast(c); return; }
            if (c.Before != null && AskTogether(c)) return;
            var r = Resolve(c.Words, c.Source, default(IntPtr), c.Due != null);
            if (c.Stopped) return;
            if (r.Act != null) { r = r.Act(new ActContext { Ask = delegate(string q) { var gentle = shell as IAsker; Func<bool> over = delegate { return c.Stopped; }; return gentle == null ? shell.Confirm(q, over) : gentle.Ask(q, over); }, Tell = delegate(string s) { Show(c, StatusKind.Working, s); }, Cancelled = delegate { return c.Stopped; } }) ?? new IntentResult(); if (c.Stopped) return; }
            if (r.Instead != null) lock (gate) { c.Words = r.Instead; c.Norm = TextTools.Norm(c.Words); }          // a routine of the user: its own sentence counts
            if (r.Plan != null)
            {
                if (!string.IsNullOrEmpty(r.Heard)) Show(c, StatusKind.Working, r.Heard);
                c.Lesson = r.Lesson; RunPlan(c, r.Plan, By.Here); return;
            }
            if (r.Reply != null) { lock (gate) { Reply(c, r.Reply, null); Finish(c, StatusKind.Done, Echo(r.Reply), "DONE", r.Reply); } return; }
            if (Settings.Current.Memory)
            {
                string plan = Recall(c.Words, c.Program);
                if (plan != null) { RunPlan(c, plan, By.Memory); return; }
            }
            LookAtSelection(c); lock (gate) Ask(c, null);
        }

        /// <summary>The command that these words correct or add to; null: they stand alone. Lock held.</summary>
        Command Follows(FollowUp f)
        {
            if (f != FollowUp.Corrects && f != FollowUp.Adds || !Connected()) return null;       // only Claude can put the two together
            return current != null ? current : f == FollowUp.Corrects && finished != null && Now - finishedAt < CorrectMs ? finished : null;
        }
        Command finished; long finishedAt;           // the last command that ended

        /// <summary>"Hayır, sağdaki": Claude gets the first words, these ones and what was done already. False: they are a command of their own after all.</summary>
        bool AskTogether(Command c)
        {
            if (c.Late && Resolve(c.Added, c.Source).IsLocal) { c.Words = c.Added; c.Norm = TextTools.Norm(c.Words); c.Before = null; c.Added = null; return false; }      // "aslında Chrome'u aç"
            Command b = c.Before; string[] did; lock (gate) { c.Did.AddRange(b.Did); did = c.Did.Select(OneLine).ToArray(); c.Before = null; }
            if (c.Relearn) try { memory.Forget(b.Words, b.Program); } catch (Exception e) { ErrorLog.Write("memory", e); }
            LookAtSelection(c);
            lock (gate) Ask(c, (did.Length == 0 ? "NOTHING WAS DONE YET\n" : "ALREADY DONE: " + string.Join("; ", did) + "\n") + "Do what both mean together. Steps that are done and still right are not repeated.\n");
            return true;
        }

        /// <summary>"Bunu düzelt": what is selected goes along with the words, so one answer is enough. It is read while the window is described, so nobody waits for it.</summary>
        void LookAtSelection(Command c)
        {
            if (!Selection.IsMeant(c.Words) && (c.Added == null || !Selection.IsMeant(c.Added))) return; IntPtr h = eyes.Target;
            c.Selected = Task.Factory.StartNew<SelectedText>(delegate { return Peek(h); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        static string SelectionOf(Command c)
        {
            if (c.Selected == null) return "";
            try { if (c.Selected.Wait(250) && c.Selected.Result != null) { SelectedText t = c.Selected.Result; if (t.State == Picked.Text) c.Shown = t.Text; return t.State == Picked.Text ? "\n" + Selection.Describe("SELECTION", t) : t.State == Picked.Private ? "" : "\n" + Selection.NotSeen; } }
            catch (AggregateException e) { ErrorLog.Write("selection", e); }
            return "\n" + Selection.NotSeen;
        }

        static readonly HashSet<string> WrongWords = new HashSet<string> { "yanlis", "yanlis oldu", "yanlis yaptin", "bu yanlis", "bunu unut", "bu yanlisti", "wrong", "that was wrong", "that is wrong", "forget that", "that's wrong", "thats wrong", "you did it wrong", "you got it wrong", "you got that wrong", "that's not right", "thats not right", "that was not right", "that wasn't right", "that's not what i meant", "thats not what i meant", "that's not what i wanted", "thats not what i wanted", "not what i meant", "not what i wanted", "that was a mistake" };
        Command lastRepeatable;                      // the last command, when it was learned or came from memory; else null

        static bool IsWrong(string norm)
        {
            string s = Foreign.EnglishOr(norm).Replace(",", "").TrimEnd('!', '?', '.', ' ');
            return WrongWords.Contains(s.StartsWith("hayir ", StringComparison.Ordinal) ? s.Substring(6) : s.StartsWith("no ", StringComparison.Ordinal) ? s.Substring(3) : s);
        }

        /// <summary>"Yanlış yaptın": when the last command is remembered, its plan is forgotten, so that Claude thinks about it again next time.
        /// Never an older one, and never a guess by Claude at what was wrong.</summary>
        void ForgetLast(Command c)
        {
            Command last; lock (gate) { last = lastRepeatable; lastRepeatable = null; }
            bool known = last != null && last.Clock.ElapsedMilliseconds <= 10 * 60000;
            if (known) memory.Forget(last.Words, last.Program);
            string text = known ? Settings.L("Unuttum. Aynısını söylersen " + BrainNames.To + " yeniden sorarım", "Forgotten. Say it again and I'll ask " + BrainNames.Within + " afresh")
                                : Settings.L("Son yaptığım hafızamda değil. Ne istediğini söyle", "I had not remembered the last thing I did. Tell me what you want");
            lock (gate) { Reply(c, text, null); Finish(c, known ? StatusKind.Done : StatusKind.Warning, Echo(text), "DONE", text); }
        }

        void RunPlan(Command c, string plan, By who)
        {
            bool first;
            lock (gate) { if (c.Stage == Stage.Over) return; first = c.Runs++ == 0; c.Who = who; SetStage(c, Stage.Running); if (who == By.Memory) lastRepeatable = c; }
            if (first) { PointAt(c); if (c.Program == null) c.Program = SafeProgram(c.Window); }
            var context = new PlanContext { Here = who == By.Here, Agreed = c.Due == null ? null : c.Due.Agreed, FirstRunOfCommand = first, Words = c.Added == null ? c.Words : c.Words + " " + c.Added, Shown = c.Shown, Cancelled = delegate { return c.Stopped; }, Progress = delegate(string s) { if (!string.IsNullOrEmpty(s)) Show(c, StatusKind.Working, s); } };
            context.Doing = delegate(string step) { lock (gate) { if (c.Stage == Stage.Over || c != current) return; Act(step); } Flush(); };
            string told = null; context.Said = delegate(string s, System.Windows.Rect? about) { told = s; lock (gate) Reply(c, s, about); Flush(); };      // on the screen while the rest of the plan runs
            LessonRun lesson = who == By.Here ? c.Lesson : null; context.Lesson = lesson;
            PlanResult r; var follow = intents as Intents; if (follow != null) follow.Starting(plan, who != By.Claude, lesson);
            try { r = hands.Run(plan, context) ?? new PlanResult { Error = "The plan gave no result." }; }
            catch (Exception e) { ErrorLog.Write("plan", e); r = new PlanResult { Error = e.GetType().Name + ": " + e.Message }; }
            if (follow != null) follow.Ended(r.Ok && !r.WantsLook);
            if (r.Done == null) r.Done = new List<string>();

            bool acts = PlanText.Acts(plan), learn = false, forget = false;
            lock (gate)
            {
                c.Did.AddRange(r.Done);
                if (c.Stage == Stage.Over) return;                       // stopped meanwhile; that was its final status
                if (r.Say != told) Reply(c, r.Say, null);
                bool good = r.Ok && !r.WantsLook;
                if (!r.Ok || acts) c.Failed = !r.Ok;
                if (r.Ok && !r.Verified) c.Unverified = true;
                if (!r.Ok && PlanText.IsRefusal(r.Error)) { Finish(c, StatusKind.Warning, Settings.L("Vazgeçildi, senden onay gelmedi", "Not done, you did not approve it"), "STOPPED: the user did not approve this. Do not try another way.", null); return; }
                if (who == By.Claude)
                {
                    if (!r.Ok) Ask(c, "ERROR: " + OneLine(r.Error ?? "unknown") + "\n" + Steps(r));
                    else if (r.WantsLook) Ask(c, (r.Read == null ? "LOOK\n" : "READ\n" + r.Read + "\n") + Steps(r));
                    else learn = c.Runs == 1 && c.Added == null && !Selection.IsMeant(c.Words) && (r.Verified || PlanText.Repeatable(plan)) && Settings.Current.Memory;                             // the memory itself refuses plans that are wrong or risky to repeat
                    if (learn) lastRepeatable = c;
                }
                else if (!good)
                {
                    forget = who == By.Memory; if (forget) lastRepeatable = null;
                    if (lesson != null) { string why = lesson.Why(r); if (!Connected() || unwell) { Reply(c, why, null); Finish(c, StatusKind.Warning, Echo(why), "STOPPED: this learned job could not be finished.", why); return; } Post(StatusKind.Working, Echo(why)); }
                    Ask(c, "ALREADY TRIED WITHOUT YOU: " + (r.Ok ? "it needs your eyes" : OneLine(r.Error ?? "unknown error")) + "\n" + Steps(r) + (lesson == null ? "" : lesson.Rest(r.Done.Count)) + "Continue from here, do not repeat finished steps.\n");
                }
                if (good) FinishPlan(c, r, acts);
            }
            if (learn && !Remember(c, plan)) lock (gate) if (lastRepeatable == c) lastRepeatable = null;
            if (forget) try { memory.Forget(c.Words, c.Program); } catch (Exception e) { ErrorLog.Write("memory", e); }
        }

        /// <summary>The plan reached its end. That alone does not make the command a success. Lock held.</summary>
        void FinishPlan(Command c, PlanResult r, bool acts)
        {
            bool said = !string.IsNullOrEmpty(r.Say);
            if (c.Failed) Finish(c, StatusKind.Warning, said ? Echo(r.Say) : Settings.L("Tamamlanamadı", "Could not be completed"), "DONE", r.Say);
            else if (c.Unverified) Finish(c, StatusKind.Done, said ? Echo(r.Say) : Settings.L("Adımlar yapıldı", "Steps done"),     // honest: carried out, the effect was not seen
                     "DONE, but not verified", r.Say);
            else if (!acts && !said && c.Runs == 1) Finish(c, StatusKind.Warning, Settings.L("Hiçbir şey yapılmadı", "Nothing was done"), "DONE", null);
            else Finish(c, StatusKind.Done, said ? Echo(r.Say) : Settings.L("Bitti", "Done"), "DONE", r.Say);
        }

        static string Steps(PlanResult r)
        {
            return r.Done.Count == 0 ? "NOTHING WAS DONE YET\n" : "DONE SO FAR: " + string.Join("; ", r.Done.Select(OneLine).ToArray()) + "\n";
        }

        bool Remember(Command c, string plan)
        {
            try { return memory.Learn(c.Words, c.Program, plan); } catch (Exception e) { ErrorLog.Write("memory", e); return false; }
        }

        /// <summary>Claude has to answer (again). Lock held.</summary>
        void Ask(Command c, string message)
        {
            if (c.Stage == Stage.Over) return;
            c.Who = By.Claude; c.Message = message;
            if (c.Rounds >= MaxRounds) { TooMany(c); return; }
            SetStage(c, Stage.NeedsBrain); if (c == current) ShowThinking(); Changed();
        }
        void TooMany(Command c)
        {
            Finish(c, StatusKind.Error, Settings.L(BrainNames.Now + " " + MaxRounds + " denemede bitiremedi", BrainNames.Now + " could not finish in " + MaxRounds + " tries"), "STOPPED: " + MaxRounds + " tries were used, the command was given up.", null);
        }

        // ---------------------------------------------------------------- drafts

        // Lock held.
        bool DraftDue() { return wanted != null && current == null && active != null && Now - lastDraftAt >= DraftGapMs; }

        void PrepareDraft(string words, InputSource source)
        {
            string norm = TextTools.Norm(words); IntPtr window = CurrentWindow();
            var c = new Command { Words = words, Norm = norm, Source = source, Window = window, IsDraft = true, Who = By.Claude };
            PointAt(c); c.Program = SafeProgram(window); LookAtSelection(c);
            bool local = Resolve(words, source).IsLocal || (Settings.Current.Memory && Recall(words, c.Program) != null);
            lock (gate)
            {
                if (closing || current != null) return;
                if (active == null) { if (wanted == null) { wanted = words; wantedSource = source; } return; }          // the brain left just now: when it is back
                lastDraft = norm;
                if (draft != null) { Drop(draft, "STOPPED: the user is still changing the words."); draft = null; }
                if (local) { Changed(); return; }         // will be done here at once, Claude is not needed
                draft = c; SetStage(c, Stage.NeedsBrain); Changed();
            }
        }

        /// <summary>Ends a draft. The user never saw it, so there is no status. Lock held.</summary>
        void Drop(Command c, string outcome)
        {
            if (c.Stage == Stage.Over) return;
            End(c, outcome); Monitor.PulseAll(gate);
        }

        // ---------------------------------------------------------------- the brain API

        public string Wait(int maxMs, CancellationToken cancel) { return WaitFor("", maxMs, cancel).Text; }
        public string Plan(string plan, int waitMs, CancellationToken cancel) { return RunFor("", plan, waitMs, cancel).Text; }
        public byte[] Look() { var p = LookFor(""); return p == null ? null : p.Jpeg; }

        /// <summary>brain: name of the calling Claude session, "" when unknown. Throws OperationCanceledException when the caller is gone.</summary>
        internal BrainAnswer WaitFor(string brain, int maxMs, CancellationToken cancel)
        {
            string shut; var call = new Call(); Command own = null;
            lock (gate)
            {
                cancel.ThrowIfCancellationRequested(); if ((shut = Shut(brain)) != null) return new BrainAnswer { Text = shut };
                Register(call); if (brain.Length > 0) { if (owner != brain) lastUse = Now; owner = brain; }
                if (holder != null && holder.Owed) own = holder;
                // Asking for a command while one is open: a new Claude, or one that lost the text. Hand it out again.
                foreach (Command c in new[] { current, draft }) if (c != null && c.Stage == Stage.WithBrain) SetStage(c, Stage.NeedsBrain);
                Changed();
            }
            return DevLog.Sent(Serve(call, own, "", maxMs, cancel));
        }

        internal BrainAnswer RunFor(string brain, string plan, int waitMs, CancellationToken cancel)
        {
            DevLog.Write("PLAN", plan);
            string shut; var call = new Call(); Command own = null; string before = "";
            lock (gate)
            {
                cancel.ThrowIfCancellationRequested(); if ((shut = Shut(brain)) != null) return new BrainAnswer { Text = shut };
                if (closing) return new BrainAnswer { Text = Closed };
                if (brain.Length > 0) { if (owner.Length > 0 && owner != brain) return new BrainAnswer { Text = Replaced }; owner = brain; }
                Register(call);
                Command h = holder;
                if (h == null) before = NotRun;
                else if (h.Stage == Stage.Over) { before = h.Outcome.StartsWith("DONE") ? NotRun : h.Outcome + "\n"; holder = null; }
                else if (h.Stage == Stage.WithBrain || h.Stage == Stage.NeedsBrain || (h.Stage == Stage.PlanReady && h.IsDraft))
                {
                    own = h;
                    if (string.IsNullOrWhiteSpace(plan)) Ask(h, "ERROR: the plan was empty\n");
                    else { h.Plan = plan; SetStage(h, Stage.PlanReady); }
                }
                else { own = h; before = "IGNORED: the plan before this one is still running.\n"; }
                Changed();
            }
            Flush();
            return DevLog.Sent(Serve(call, own, before, waitMs, cancel));
        }

        /// <summary>The picture of the window being worked on. Null when no command is open: Claude only sees the screen while the user wants something.</summary>
        internal BrainPicture LookFor(string brain)
        {
            lock (gate)
            {
                if (Shut(brain) != null || closing || holder == null || holder.Stage == Stage.Over || (brain.Length > 0 && owner.Length > 0 && brain != owner)) return null;
                holder.Since = Now;                      // it is alive and working on it
                Act("look");
            }
            Flush();
            lock (lookGate)
            {
                byte[] jpeg = eyes.Capture(PictureEdge); if (jpeg == null || jpeg.Length == 0) throw new InvalidOperationException("The window could not be captured.");
                CaptureInfo i = eyes.LastCapture; return new BrainPicture { Jpeg = jpeg, Width = i == null ? 0 : i.ImageWidth, Height = i == null ? 0 : i.ImageHeight };
            }
        }

        /// <summary>The text did not reach the brain: the command goes back to the queue.</summary>
        internal void GiveBack(int delivery)
        {
            lock (gate)
            {
                if (delivery < 0) WakeFailed(); Command h = holder; if (delivery == 0 || h == null || h.Delivery != delivery || h.Stage != Stage.WithBrain) return;
                h.Rounds--; SetStage(h, Stage.NeedsBrain); Lost(); Changed();
            }
            Flush();
        }

        // Lock held. The newest call is the one that gets served.
        void Register(Call call) { if (active != null) active.Replaced = true; active = call; waking = -1; }
        void Leave(Call call, int grace) { if (active == call) { active = null; brainUntil = Now + grace; } Changed(); }
        void Lost() { if (active == null) brainUntil = Now + LostGraceMs; }

        /// <summary>Waits until there is something to say to this caller. own: the command whose plan came with this call.</summary>
        BrainAnswer Serve(Call call, Command own, string before, int maxMs, CancellationToken cancel)
        {
            long end = Now + Math.Max(0, maxMs);
            using (cancel.Register(delegate { lock (gate) Monitor.PulseAll(gate); }))
                while (true)
                {
                    Command c = null; string message = null, answer = null; int delivery = 0; bool same = false, gone = false;
                    lock (gate)
                    {
                        while (true)
                        {
                            if (own != null && own.Stage == Stage.Over) { before = own.Outcome + "\n"; if (holder == own) holder = null; own = null; }
                            if (closing) { answer = Closed; break; }
                            if (call.Replaced) { answer = before + Replaced; break; }
                            if (cancel.IsCancellationRequested) { Leave(call, LostGraceMs); gone = true; break; }
                            c = current ?? draft;
                            if (c != null && c.Stage == Stage.NeedsBrain)
                            {
                                if (c.Rounds >= MaxRounds) { TooMany(c); continue; }
                                c.Owed = false; c.Rounds++; c.Delivery = delivery = ++deliveries; message = c.Message; same = own == c;
                                holder = c; SetStage(c, Stage.WithBrain); active = null; Awake(); Changed(); break;
                            }
                            long left = end - Now;
                            if (left <= 0)
                            {
                                bool running = own != null && !own.IsDraft; if (running) own.Owed = true;
                                Leave(call, GraceMs); answer = before + (running ? StillRunning : NoCommand); break;
                            }
                            Monitor.Wait(gate, (int)Math.Min(left, 3600000));
                        }
                    }
                    Flush();
                    if (gone) throw new OperationCanceledException(cancel);
                    if (answer != null) return new BrainAnswer { Text = answer };

                    // Reading the window takes a while, so it happens outside the lock and the command may end meanwhile.
                    // Only the user's own words may hold an e-mail address; names in error texts lose theirs like those in the description.
                    string text = Eyes.HideAddresses(before) + (same ? "" : "COMMAND: " + OneLine(c.Words) + "\n" + (c.Added == null ? "" : (c.Late ? "SAID RIGHT AFTER IT: " : "SAID WHILE IT RAN: ") + OneLine(c.Added) + "\n")) + Eyes.HideAddresses(message ?? "") + Describe() + (same ? "" : ProgramPacks.HintFor(c.Program ?? SafeProgram(c.Window), TitleOf(eyes.Target)) + SelectionOf(c));
                    lock (gate)
                    {
                        if (cancel.IsCancellationRequested) gone = true;
                        else if (closing) return new BrainAnswer { Text = Closed };
                        else if (c.Delivery != delivery || (c.Stage == Stage.Over && active != null)) return new BrainAnswer { Text = Replaced };   // someone else got it
                        else if (c.Stage != Stage.Over) return new BrainAnswer { Text = text, Delivery = delivery };
                        else { before = c.Outcome + "\n"; own = null; if (holder == c) holder = null; Register(call); Changed(); }   // ended while reading: wait on
                    }
                    if (gone) { GiveBack(delivery); throw new OperationCanceledException(cancel); }
                }
        }

        string Describe()
        {
            try { return eyes.Describe() ?? ""; }
            catch (Exception e) { ErrorLog.Write("describe", e); return "WINDOW: could not be read (" + OneLine(e.Message) + ")"; }
        }

        // ---------------------------------------------------------------- state helpers, lock held

        long Now { get { return clock.ElapsedMilliseconds; } }
        void SetStage(Command c, Stage s) { c.Stage = s; c.Since = Now; }

        bool Connected()
        {
            if (closing) return false;
            if (active != null || Now < brainUntil) return true;
            return holder != null && holder.Stage == Stage.WithBrain && Now - holder.Since < SilenceMs;
        }

        void Changed()
        {
            bool on = ShownAsConnected();
            if (on != brainShown)
            {
                brainShown = on; outbox.Enqueue(delegate { shell.Brain(on); });
                if (current != null && current.Stage == Stage.NeedsBrain) ShowThinking();
            }
            Monitor.PulseAll(gate);
        }

        void CheckTimes()
        {
            Command c = current;
            if (c != null && c.Stage == Stage.NeedsBrain && Now - c.Since >= NoBrainMs)
                Finish(c, StatusKind.Error, Connected() ? Settings.L(BrainNames.Now + " yanıt vermedi", BrainNames.Now + " did not answer") : NotConnected(c), "STOPPED: nobody took this command in time.", null);
            else if (c != null && c.Stage == Stage.WithBrain && Now - c.Since >= SilenceMs)
            {
                Finish(c, StatusKind.Error, Settings.L(BrainNames.Now + " yanıt vermedi", BrainNames.Now + " did not answer"), "STOPPED: your answer came too late, the command was given up.", null);
                brainUntil = Now;
            }
            if (draft != null && Now - draft.Since >= DraftLifeMs) { Drop(draft, "STOPPED: the user did not finish this command."); draft = null; lastDraft = ""; }
            CheckWaking(); if (ShownAsConnected() != brainShown) Changed();
        }

        int NextCheck()
        {
            long next = long.MaxValue, now = Now;
            if (current != null && current.Stage == Stage.NeedsBrain) next = Math.Min(next, current.Since + NoBrainMs);
            if (current != null && current.Stage == Stage.WithBrain) next = Math.Min(next, current.Since + SilenceMs);
            if (draft != null) next = Math.Min(next, draft.Since + DraftLifeMs); if (unsaid != null && current == null) next = Math.Min(next, finishedAt + UnsaidMs);
            if (wanted != null && current == null && active != null) next = Math.Min(next, lastDraftAt + DraftGapMs);
            if (active == null && brainUntil > now) next = Math.Min(next, brainUntil); next = Math.Min(next, WakeNews());
            if (holder != null && holder.Stage == Stage.WithBrain) next = Math.Min(next, holder.Since + SilenceMs);
            return next == long.MaxValue ? Timeout.Infinite : (int)Math.Max(1, Math.Min(next - now, 3600000));
        }

        static string NotConnected(Command c)
        {
            if (BrainNames.IsDirect(BrainChoice.Service)) return c.Runs > 0 ? Settings.L("Kendim bitiremedim. ", "I could not finish it here. ") + BrainNames.Away : BrainNames.Away + Settings.L(". Nedenini ayarlarda görebilirsin", ". The settings show why");
            return c.Runs > 0 ? Settings.L("Kendim bitiremedim, Claude da bağlı değil", "I could not finish it here and Claude is not connected")
                              : Settings.L("Claude bağlı değil. Bağlamak için “Bağla”ya bas", "Claude is not connected. Press “Connect”");
        }

        void ShowThinking()
        {
            Post(StatusKind.Thinking, wakeSaid && waking >= 0 ? Settings.L(BrainNames.Now + " uyanıyor…", BrainNames.Now + " is waking up…") : Connected() ? Settings.L(BrainNames.Now + " düşünüyor…", BrainNames.Now + " is thinking…") : Settings.L(BrainNames.Now + " bekleniyor. Bağlanınca yapılacak", "Waiting for " + BrainNames.Within + ". It will be done once connected"));
        }

        /// <summary>The only way a command ends. The first caller wins, so there is exactly one final status. Lock held.</summary>
        void Finish(Command c, StatusKind kind, string text, string outcome, string speak)
        {
            if (c.Stage == Stage.Over) return;
            if (c.IsDraft) { Drop(c, outcome); if (draft == c) draft = null; Changed(); return; }       // the user never submitted it
            End(c, outcome); finished = c; finishedAt = Now; if (c.Due != null) { DueWork due = c.Due; outbox.Enqueue(delegate { due.End(kind, text, outcome); }); }
            if (current == c) current = null;
            Post(kind, text + " · " + Seconds(c.Clock.ElapsedMilliseconds) + " · " + Name(c.Who));
            if (!string.IsNullOrEmpty(speak) || kind == StatusKind.Error)
                if (Settings.Current.SpeakReplies) { string s = AnswerText.Spoken(string.IsNullOrEmpty(speak) ? text : speak); outbox.Enqueue(delegate { speaker.Say(s); }); }
            Changed();
        }

        void End(Command c, string outcome)
        {
            if (c.Stage == Stage.WithBrain) brainUntil = Math.Max(brainUntil, Now + GraceMs);   // Claude is still busy with it and will be back
            c.Stopped = true; c.Plan = null; c.Outcome = outcome; SetStage(c, Stage.Over);
        }

        /// <summary>Something said to the user: the card on the screen. The status of the bar only echoes it. Lock held.</summary>
        void Reply(Command c, string text, System.Windows.Rect? about)
        {
            if (c.Stage == Stage.Over || c.IsDraft || string.IsNullOrWhiteSpace(text)) return; string all = news != null && Now - newsAt < NewsMs ? WithNews("\n" + text) : text; outbox.Enqueue(delegate { shell.Answer(all, about); });
        }
        static string Echo(string text) { return Settings.Current.AnswerCard ? AnswerText.Echo(text) : AnswerText.Plain(text); }

        /// <summary>For the picture in the bar: the kind of step that begins. Lock held.</summary>
        void Act(string step) { outbox.Enqueue(delegate { shell.Activity(step); }); }
        void Post(StatusKind kind, string text) { int end = text.IndexOf('\n'); lastStatus = end < 0 ? text : text.Substring(0, end); outbox.Enqueue(delegate { shell.Status(kind, text); }); }

        // ---------------------------------------------------------------- helpers without the lock

        void Show(Command c, StatusKind kind, string text)
        {
            lock (gate) { if (c.Stage == Stage.Over || c != current) return; Post(kind, text); }
            Flush();
        }

        /// <summary>Delivers queued messages in order. One thread at a time; the others leave theirs in the queue.</summary>
        void Flush()
        {
            lock (gate) { if (draining || outbox.Count == 0) return; draining = true; }
            while (true)
            {
                Action a;
                lock (gate) { if (outbox.Count == 0) { draining = false; return; } a = outbox.Dequeue(); }
                try { a(); } catch (Exception e) { ErrorLog.Write("shell", e); }
            }
        }

        IntPtr CurrentWindow()
        {
            try
            {
                IntPtr f = Foreground(); if (f == IntPtr.Zero || !eyes.IsUsable(f)) return eyes.Target;
                // A browser puts bubbles in front of its page by itself; the user still means the page. What is in the bubble is read together with the page.
                if (Safety.IsBrowser(ProgramOf(f))) { IntPtr o = OwnerOf(f); if (o != IntPtr.Zero && eyes.IsUsable(o)) return o; } return f;
            }
            catch (Exception e) { ErrorLog.Write("window", e); return IntPtr.Zero; }
        }

        void PointAt(Command c) { if (c.Window != IntPtr.Zero && eyes.Target != c.Window && eyes.IsUsable(c.Window)) eyes.Target = c.Window; }

        string SafeProgram(IntPtr window) { try { return ProgramOf(window) ?? ""; } catch (Exception e) { ErrorLog.Write("program name", e); return ""; } }

        string Recall(string words, string program)
        {
            if (Selection.IsMeant(words)) return null;           // another text is selected this time
            try { string p = memory.Recall(words, program); return string.IsNullOrWhiteSpace(p) ? null : p; } catch (Exception e) { ErrorLog.Write("memory", e); return null; }
        }

        /// <summary>Never null. A fault in the local rules must not cost the user the command: Claude gets it instead.</summary>
        IntentResult Resolve(string words, InputSource source, IntPtr window = default(IntPtr), bool due = false)
        {
            List<string> names = null; List<UiElement> elements = null;
            try
            {
                var context = new IntentContext { Source = source, Due = due, Apps = hands.Apps ?? new List<AppEntry>(), Numbers = NumberBoard.Count };
                context.Window = window == IntPtr.Zero ? eyes.Target : window; context.Program = SafeProgram(context.Window); context.Title = TitleOf(context.Window) ?? "";
                context.WindowNames = delegate { return names ?? (names = eyes.OpenWindowNames() ?? new List<string>()); };
                context.Elements = delegate { return elements ?? (elements = eyes.List(false) ?? new List<UiElement>()); };
                return intents.Resolve(words, context) ?? new IntentResult();
            }
            catch (Exception e) { ErrorLog.Write("intents", e); return new IntentResult(); }
        }

        static string Name(By who) { return who == By.Claude ? BrainNames.Now : who == By.Memory ? Settings.L("hafıza", "memory") : Settings.L("burada", "here"); }
        static string Seconds(long ms)
        {
            return (ms / 1000.0).ToString(ms < 10000 ? "0.0" : "0", Settings.Culture) + Settings.L(" sn", " s");
        }
        static string OneLine(string s) { return (s ?? "").Replace("\r\n", "\\n").Replace('\r', '\n').Replace("\n", "\\n"); }
    }

    /// <summary>What can be told about a plan without running it.</summary>
    static class PlanText
    {
        static readonly HashSet<string> Passive = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "say", "answer", "look", "read", "done", "wait" };

        static IEnumerable<string> Lines(string plan)
        {
            foreach (string l in (plan ?? "").Split('\n')) { string t = l.Trim(); if (t.Length > 0 && t[0] != '#') yield return t; }
        }
        static string Verb(string line) { int i = line.IndexOf(':'); return (i < 0 ? line : line.Substring(0, i)).Trim(); }

        /// <summary>False for plans that only talk, wait or stop.</summary>
        public static bool Acts(string plan) { return Lines(plan).Any(l => !Passive.Contains(Verb(l))); }

        static readonly HashSet<string> Usual = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "open", "target", "click", "on", "off", "type", "key", "scroll", "wait", "window", "arrange", "point", "box", "circle", "note", "say", "done" };
        /// <summary>Plain steps may be repeated even when their effect could not be seen. The memory still refuses risky ones.</summary>
        public static bool Repeatable(string plan) { return Acts(plan) && Lines(plan).All(l => Usual.Contains(Verb(l))); }

        /// <summary>The hands put these words in Error when the user answered No to their question; then no other way may be tried.</summary>
        public static bool IsRefusal(string error)
        {
            return error != null && error.IndexOf("the user said no", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }

    /// <summary>For developers: with SUZUL_TRACE=1 everything exchanged with Claude goes to trace.log. Off otherwise, because it holds what was on the screen.</summary>
    static class DevLog
    {
        static readonly object gate = new object();
        public static readonly bool On = Environment.GetEnvironmentVariable("SUZUL_TRACE") == "1";
        public static BrainAnswer Sent(BrainAnswer a) { Write("SENT", a.Text); return a; }
        public static void Write(string kind, string text)
        {
            if (!On) return;
            // A log that cannot be written must not cost a command.
            lock (gate) try { File.AppendAllText(Path.Combine(Settings.Home, "trace.log"), DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " " + kind + "\r\n" + text + "\r\n\r\n", new UTF8Encoding(false)); } catch (IOException e) { Trace.WriteLine(e); } catch (UnauthorizedAccessException e) { Trace.WriteLine(e); }
        }
    }

    /// <summary>Faults that do not stop a command are written to errors.log in the settings folder, so they can be found.</summary>
    static class ErrorLog
    {
        static readonly object gate = new object();
        public static void Write(string where, Exception e)
        {
            lock (gate)
            {
                try
                {
                    string f = Path.Combine(Settings.Home, "errors.log");
                    if (File.Exists(f) && new FileInfo(f).Length > 256 * 1024) { File.Delete(f + ".old"); File.Move(f, f + ".old"); }
                    File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "  " + where + ": " + e + "\r\n", new UTF8Encoding(false));
                }
                catch (IOException) { Trace.WriteLine(e); }
                catch (UnauthorizedAccessException) { Trace.WriteLine(e); }
            }
        }
    }
}
