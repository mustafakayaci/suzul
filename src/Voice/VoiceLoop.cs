// Microphone -> SpeechGate -> Whisper -> assistant. One thread per listening session runs everything in order,
// so the gate needs no locks. Transcribing happens on other threads and comes back through the same queue.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Suzul
{
    /// <summary>Where the voice loop gets its blocks from. Events arrive on the source's own thread.</summary>
    public interface IBlockSource
    {
        event Action<byte[]> Block;
        event Action<string> Lost;               // message for the user; no more blocks follow
        void Open();                             // throws VoiceException
        void Close();
    }

    public sealed class VoiceLoop : IVoice
    {
        /// <summary>Turns one clip into clean words, "" when it is not speech. Runs on a worker thread.</summary>
        public delegate string Recognizer(SpeechRequest request, string language, string hint);

        readonly IAssistant assistant;
        readonly IShell shell;
        readonly Func<IBlockSource> openSource;
        readonly Recognizer recognizer;          // null: the packaged server
        readonly object gate = new object();
        readonly Loudness loudness = new Loudness(); // it knows the room, so it outlives a session
        internal int SteadyMs = 10000;           // a microphone that is lost sooner than this is not opened again
        internal int RetryMs = 500;              // between ten more tries to open one that was lost
        WhisperServer server;
        string serverModel;
        Session session;
        bool disposed;

        public VoiceLoop(IAssistant assistant, IShell shell) : this(assistant, shell, delegate { return new Microphone(); }, null) { }

        /// <summary>For tests: other sources of sound and words.</summary>
        public VoiceLoop(IAssistant assistant, IShell shell, Func<IBlockSource> source, Recognizer recognizer)
        {
            this.assistant = assistant; this.shell = shell; openSource = source; this.recognizer = recognizer;
        }

        /// <summary>
        /// A yes/no question is on the screen. Only a hand may answer it, because a video could say "yes" too. Other words are
        /// ignored meanwhile, so that they don't end the command that asks. Stop words still work.
        /// </summary>
        public Func<bool> Asking = delegate { return false; };
        /// <summary>Puts names right that Whisper writes wrong. null: every transcript stays as it is.</summary>
        public NameBook Names;
        string Right(string words) { return Names == null ? words : Names.Correct(words); }

        public bool Available { get { return Problem == null; } }
        public string Problem { get { if (recognizer != null) return null; lock (gate) if (disposed) return Closing; return Server().Problem; } }
        /// <summary>What types while somebody dictates; the tests give another desk.</summary>
        internal Func<Desk> DictationDesk = delegate { return new Desk(); };

        /// <summary>"Dikte başlat" typed into the bar. window: where the user was before. False: these are other words.</summary>
        public bool TakeTyped(string words, IntPtr window)
        {
            if (!Dictation.IsStart(words)) return false;
            Start(); Session s; lock (gate) s = session; if (s != null) s.Dictate(window); return true;         // else Start has said why not
        }

        /// <summary>A plan switches dictation: its own command ends first. Ending it leaves hands-free listening as it was.</summary>
        public void DictateFromPlan(bool on, IntPtr window)
        {
            Session s; if (!on) { lock (gate) s = session; if (s != null) s.EndDictate(); return; }
            Start(); lock (gate) s = session; if (s != null) s.DictateAfter(window);
        }

        static string Closing { get { return Settings.L("Süzül kapanıyor.", "Süzül is closing."); } }
        public bool Listening { get { lock (gate) return session != null; } }

        // The server for the model chosen in Settings. Replaced when that choice changes, or when missing files may have arrived.
        WhisperServer Server()
        {
            WhisperServer old = null, now;
            lock (gate)
            {
                if (disposed) throw new VoiceException(Closing);
                string model = Settings.Current.Model ?? "";
                if (server == null || serverModel != model || !server.Available) { old = server; server = new WhisperServer(WhisperServer.DefaultFolder, model); serverModel = model; }
                now = server;
            }
            if (old != null) old.Dispose();
            return now;
        }

        /// <summary>Loads the speech model in the background, so that the first command is as quick as the others. Optional.</summary>
        public void Prepare()
        {
            if (recognizer != null || !Available) return;
            Worker(delegate { try { Server().Start(CancellationToken.None); } catch (VoiceException) { } }); // Start reports it when voice is wanted
        }

        public void Start()
        {
            string problem = Problem;
            if (problem != null) { shell.Status(StatusKind.Error, problem); return; }
            Speaker.Silence();
            Session s;
            lock (gate)
            {
                if (disposed || session != null) return;
                session = s = new Session(this);
            }
            s.Begin();
        }

        public void Stop()
        {
            Session s; lock (gate) { s = session; session = null; }
            if (s == null) return;
            s.End();
            shell.Partial("");
            if (!assistant.Busy) shell.Status(StatusKind.Idle, "");
        }

        public void Dispose()
        {
            Session s; WhisperServer w;
            lock (gate) { if (disposed) return; disposed = true; s = session; session = null; w = server; server = null; }
            if (s != null) { s.End(); s.Join(); }
            if (w != null) w.Dispose();
        }

        // Only the current session may change what the app shows.
        bool Leave(Session s) { lock (gate) { if (session != s) return false; session = null; return true; } }
        bool IsCurrent(Session s) { lock (gate) return session == s; }

        static void Worker(Action work) { Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default); }

        sealed class Session
        {
            readonly VoiceLoop loop;
            readonly IAssistant assistant;
            readonly IShell shell;
            readonly SpeechGate speech;
            readonly Queue<Action> work = new Queue<Action>();
            readonly List<SpeechRequest> finals = new List<SpeechRequest>();   // clips that are over, oldest first
            readonly Dictionary<SpeechRequest, byte[]> wholeClips = new Dictionary<SpeechRequest, byte[]>(); // for an early attempt that comes back with nothing after its clip is over
            readonly CancellationTokenSource ended = new CancellationTokenSource();
            readonly Thread thread;
            readonly object hintGate = new object();
            Task hintTask;
            volatile string hint = "";
            IBlockSource source;
            bool closed;                         // guarded by work
            const int WarmUp = 25;               // 0.5 s
            const int OneShotWait = 750;         // 15 s
            bool muted, taking, heard, warned;
            int blocks, failures, openedAt, waited;
            DictationPen pen; int elsewhere;     // pen: null when nobody dictates. elsewhere: how often another window was in front
            bool meant; int awake;               // the running clip may be a command without Süzül's name; blocks left after the name alone
            const int DictationWait = 3000;      // 60 s
            double level;

            public Session(VoiceLoop loop)
            {
                this.loop = loop; assistant = loop.assistant; shell = loop.shell;
                speech = new SpeechGate(OnStart, Recognize, IsComplete, OnPartial, OnClip, loop.loudness);
                thread = new Thread(Run) { IsBackground = true, Name = "Suzul voice" };
            }
            public void Begin() { thread.Start(); }
            public void Dictate(IntPtr window) { Post(delegate { DropClips(); StartDictation(window); }); }
            public void DictateAfter(IntPtr window) { Post(delegate { for (int i = 0; i < 200 && assistant.Busy && !ended.IsCancellationRequested; i++) Thread.Sleep(10); DropClips(); StartDictation(window); }); }
            public void EndDictate() { Post(delegate { if (pen != null) EndDictation(StatusKind.Done, Settings.L("Dikte bitti", "Dictation ended")); }); }
            /// <summary>What was said before dictation was asked for by hand is neither text nor a command any more.</summary>
            void DropClips() { if (pen != null) return; speech.Reset(); foreach (SpeechRequest r in finals) r.Cancel(); finals.Clear(); wholeClips.Clear(); }
            /// <summary>Goes on listening after a sentence.</summary>
            bool Stays { get { return Settings.Current.HandsFree || pen != null; } }
            /// <summary>Only sentences with Süzül's name count now.</summary>
            bool Named { get { return Settings.Current.WakeName && Settings.Current.HandsFree && pen == null; } }
            public void End() { lock (work) { if (closed) return; closed = true; work.Clear(); Monitor.PulseAll(work); } ended.Cancel(); }
            public void Join() { if (thread != Thread.CurrentThread && thread.IsAlive) thread.Join(4000); }

            void Post(Action a) { lock (work) { if (closed) return; work.Enqueue(a); Monitor.Pulse(work); } }

            void Run()
            {
                try
                {
                    OpenSource();
                    Say(StatusKind.Listening, Listening());
                    RefreshHint();
                    if (loop.recognizer == null) Worker(StartEngine);
                    for (; ; )
                    {
                        Action a;
                        lock (work) { while (work.Count == 0 && !closed) Monitor.Wait(work); if (closed) break; a = work.Dequeue(); }
                        a();
                    }
                }
                catch (Exception e) { Fail(e is VoiceException ? e.Message : Settings.L("Ses durdu: ", "Voice stopped: ") + e.Message); }
                finally
                {
                    End(); speech.Reset(); if (pen != null) { pen = null; Dictation.On = false; }
                    foreach (SpeechRequest r in finals) r.Cancel();
                    CloseSource();
                    if (!loop.Listening) shell.Level(0);
                }
            }

            string Listening() { return pen != null ? Dictation.Status : Named ? Settings.L("“Süzül” dersen dinlerim", "Say “Süzül” and I listen") : Settings.L("Dinliyorum", "Listening"); }
            StatusKind Resting { get { return pen != null ? StatusKind.Working : StatusKind.Listening; } }

            // The assistant shows its own progress while it works. Listening goes on quietly then.
            void Say(StatusKind kind, string text) { if (loop.IsCurrent(this) && !assistant.Busy) shell.Status(kind, text); }

            void Fail(string message)
            {
                if (!loop.Leave(this)) return;
                shell.Partial(""); shell.Status(StatusKind.Error, message);
                End();
            }

            // ---- sound ----
            void OpenSource()
            {
                IBlockSource s = loop.openSource();
                s.Block += delegate(byte[] b) { Post(delegate { if (s == source) OnBlock(b); }); };
                s.Lost += delegate(string message) { Post(delegate { if (s == source) OnLost(message); }); };
                source = s; openedAt = Environment.TickCount;
                s.Open();
            }
            void CloseSource() { var s = source; source = null; if (s != null) s.Close(); }

            // Unplugging a headset leaves another microphone behind more often than not. After sleep, or when a wireless headset
            // changes its mode, Windows needs a few seconds until the same one is back.
            void OnLost(string message)
            {
                CloseSource(); speech.Reset(); loop.loudness.Forget(); shell.Partial("");
                if (unchecked(Environment.TickCount - openedAt) < loop.SteadyMs) throw new VoiceException(message);
                for (int left = 10; ; left--)
                {
                    try { OpenSource(); break; }
                    catch (VoiceException) { CloseSource(); if (left == 0) throw; } // the last reason says most
                    if (left == 10) Say(StatusKind.Warning, Settings.L("Mikrofonun bağlantısı kesildi, yeniden deniyorum", "The microphone was lost, trying again"));
                    if (!Pause(loop.RetryMs)) return;
                }
                blocks = 0; heard = warned = false;
                Say(Resting, Listening());
            }
            // False when the session ended meanwhile.
            bool Pause(int ms)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                lock (work) { for (int left; !closed && (left = ms - (int)clock.ElapsedMilliseconds) > 0; ) Monitor.Wait(work, left); return !closed; }
            }

            void OnBlock(byte[] block)
            {
                // Süzül never listens to itself.
                if (Speaker.Speaking)
                {
                    if (!muted) { muted = true; bool words = speech.Active; speech.Reset(); level = 0; shell.Level(0); if (words) { shell.Partial(""); Say(Resting, Listening()); } }
                    return;
                }
                muted = false;
                level = Math.Max(level, Pcm.Level(block));
                if (++blocks % 2 == 0) { shell.Level(level); level = 0; }
                if (!heard)
                {
                    foreach (byte b in block) if (b != 0) { heard = true; break; }
                    if (!heard && !warned && blocks > 250) { warned = true; Say(StatusKind.Warning, NoSound()); }
                    if (!heard && blocks <= WarmUp) return; // a device that is starting gives zeros, which say nothing about the room
                }
                if (taking) return;
                if (awake > 0 && !speech.Active && --awake == 0) Say(StatusKind.Listening, Listening());
                speech.Push(block);
                if (pen != null) { WatchDictation(); return; }
                if (Settings.Current.HandsFree || speech.Active || finals.Count > 0) waited = 0;
                else if (++waited >= OneShotWait) NobodySpoke();
            }
            static string NoSound() { return Settings.L("Mikrofondan hiç ses gelmiyor. Kapalı, kısık ya da izinsiz olabilir.", "No sound at all from the microphone. It may be muted or not allowed."); }

            // Asked to listen once, but the user changed their mind. What is said in the room later is not meant for Süzül.
            void NobodySpoke()
            {
                if (!loop.Leave(this)) return;
                End(); shell.Partial("");
                if (assistant.Busy) return;
                if (heard) shell.Status(StatusKind.Idle, Settings.L("Bir şey duymadım, mikrofonu kapattım", "I heard nothing and turned the microphone off"));
                else shell.Status(StatusKind.Warning, NoSound());
            }

            // ---- words ----
            void OnStart() { meant = !Named || awake > 0; awake = 0; RefreshHint(); if (meant) Say(StatusKind.Hearing, Settings.L("Seni duyuyorum", "I hear you")); }
            // What is said in the room without the name is not even shown.
            void OnPartial(string words) { string rest; if (loop.IsCurrent(this) && (meant || !Named || WakeName.Find(words, out rest))) shell.Partial(words); }

            // Asked once for every early transcript. Nothing is done with the words yet, but Claude may get ready.
            bool IsComplete(string words)
            {
                if (pen != null) { string typed; return Dictation.Order(words, out typed) != DictationOrder.None; }
                if (Named)
                {
                    string rest; bool called = WakeName.Find(words, out rest); if (!called && !meant) return assistant.Busy && Transcript.IsStop(words);
                    if (called) { if (rest.Length == 0) return false; words = rest; }                      // the name alone: the command may still follow
                }
                if (Transcript.IsStop(words) || Dictation.IsStart(words)) return true;
                IntentResult r = assistant.Preview(words, InputSource.Voice);
                if (r != null && r.Complete) return true;
                if (Settings.Current.PrepareEarly) assistant.Draft(words, InputSource.Voice);
                return false;
            }

            void OnClip(byte[] wave, SpeechRequest request)
            {
                bool mine = meant || !Named; meant = false; taking = !Stays; // one command only: ignore what comes after it
                if (request == null || (request.Settled && request.NeedsAnotherTry)) request = Again(wave, mine);
                else if (request.NeedsAnotherTry) wholeClips[request] = wave;
                request.Meant = mine; finals.Add(request);
                if (!mine || pen != null) { TakeFinals(); return; }
                if (wave.Length >= 44 + SpeechGate.MaxBlocks * Pcm.BlockBytes) Say(StatusKind.Warning, Settings.L("Yalnızca ilk 30 saniyeyi aldım. Kalanını ayrı söyle.", "I took only the first 30 seconds. Say the rest separately."));
                else if (!request.Settled) Say(StatusKind.Thinking, Settings.L("Yazıya çeviriyorum", "Turning it into text"));
                TakeFinals();
            }
            SpeechRequest Again(byte[] wave, bool meant) { var r = new SpeechRequest(SpeechRequestKind.Final, wave) { Meant = meant }; Recognize(r); return r; }

            void Recognize(SpeechRequest request)
            {
                request.Dictated = pen != null;
                Worker(delegate
                {
                    string text = null; Exception error = null;
                    try { text = Words(request); }
                    catch (OperationCanceledException) { return; } // nobody waits for it any more
                    catch (Exception e) { error = e; }
                    Post(delegate { Settle(request, text, error); });
                });
            }
            string Words(SpeechRequest request)
            {
                string language = Settings.Current.Language, h = request.Dictated ? Dictation.Hint : Hint(request.Token);
                if (loop.recognizer != null) return loop.Right(loop.recognizer(request, language, h));
                if (request.Dictated) return loop.Right(Dictation.Clean(loop.Server().Transcribe(Pcm.Normalize(request.Wave), language, h, request.Token), h, request.Wave));
                return loop.Right(Transcript.Clean(loop.Server().Transcribe(Pcm.Normalize(request.Wave), language, h, request.Token), h));
            }

            void Settle(SpeechRequest request, string text, Exception error)
            {
                if (speech.Settle(request, text, error)) return;
                int i = finals.IndexOf(request); if (i < 0) return;
                request.Settle(text, error);
                byte[] wave;
                if (wholeClips.TryGetValue(request, out wave)) { wholeClips.Remove(request); if (request.NeedsAnotherTry) finals[i] = Again(wave, request.Meant); }
                TakeFinals();
            }

            void TakeFinals()
            {
                while (finals.Count > 0 && finals[0].Settled && loop.IsCurrent(this))
                {
                    SpeechRequest r = finals[0]; finals.RemoveAt(0);
                    if (r.Error != null) { Failed(r.Error); continue; }
                    failures = 0;
                    if (string.IsNullOrEmpty(r.Text)) Missed(r.Meant); else if (pen != null) Write(r.Text); else Take(r.Dictated ? r.Text.TrimEnd('.', '!', '?', '…', '。', '！', '？', ' ') : r.Text, r.Meant);
                }
            }

            void Take(string words, bool mine)
            {
                if (Named)
                {
                    string rest; bool called = WakeName.Find(words, out rest);
                    if (!called && !mine)
                    {
                        // Nobody spoke to Süzül: the words end here. Only "dur" is heard while something runs.
                        if (Transcript.IsStop(words) && assistant.Busy) assistant.Stop(Settings.L("Durduruldu", "Stopped"));
                        shell.Partial(""); return;
                    }
                    if (called && rest.Length == 0) { shell.Partial(""); Awake(); return; }
                    if (called) words = rest;
                }
                shell.Partial(words);
                if (Transcript.IsStop(words))
                {
                    if (Named && assistant.Busy) { assistant.Stop(Settings.L("Durduruldu", "Stopped")); shell.Partial(""); return; }      // what runs, not the listening
                    if (!loop.Leave(this)) return;
                    End(); assistant.Stop(Settings.L("Durduruldu", "Stopped"));
                    shell.Partial(""); shell.Status(StatusKind.Idle, Settings.L("Durduruldu", "Stopped"));
                    return;
                }
                if (loop.Asking()) { taking = false; shell.Partial(""); return; }
                if (Dictation.IsStart(words)) { StartDictation(IntPtr.Zero); return; }
                if (!Settings.Current.HandsFree)
                {
                    if (!loop.Leave(this)) return; // Stop came first
                    End();
                    IBlockSource s = source; source = null;
                    if (s != null) Worker(s.Close); // turning the device off must not hold the command up
                }
                if (loop.Names != null) loop.Names.Said(words); assistant.Submit(words, InputSource.Voice);
            }

            /// <summary>"Süzül" alone: the next sentence is meant, when it begins within a few seconds. It may have begun already.</summary>
            void Awake()
            {
                if (speech.Active) meant = true; else if (finals.Count > 0) finals[0].Meant = true; else awake = WakeName.OpenBlocks;
                Say(StatusKind.Listening, Settings.L("Efendim? Dinliyorum", "Yes? I'm listening"));
            }

            // ---- dictation ----
            void StartDictation(IntPtr window)
            {
                taking = false; shell.Partial(""); if (assistant.Busy) assistant.Stop(null);
                if (pen != null) { Say(Resting, Listening()); return; }
                var p = new DictationPen(loop.DictationDesk(), delegate { return ended.IsCancellationRequested; }); string problem = p.Begin(window);
                pen = p; elsewhere = waited = 0; if (problem != null) { EndDictation(StatusKind.Warning, problem); return; }
                Dictation.On = true; speech.Continuous = true; speech.EndPause = 45; Say(Resting, Listening());
            }

            /// <summary>Listening goes on afterwards when it did before.</summary>
            void EndDictation(StatusKind kind, string text)
            {
                pen = null; Dictation.On = false; speech.Continuous = false; speech.EndPause = SpeechGate.LongPause; waited = 0; speech.Reset(); foreach (SpeechRequest r in finals) r.Cancel(); finals.Clear(); wholeClips.Clear();
                if (!Settings.Current.HandsFree) { if (!loop.Leave(this)) return; End(); }
                shell.Partial(""); if (loop.IsCurrent(this) || !loop.Listening) shell.Status(kind, text);
            }

            void Write(string words)
            {
                string before; DictationOrder order = Dictation.Order(words, out before), drop = order; string problem = null;
                if (order == DictationOrder.None || before.Length > 0) problem = pen.Write(before, Settings.Current.Language); else if (order != DictationOrder.End) problem = pen.Drop(drop);
                if (ended.IsCancellationRequested) return; shell.Partial("");
                if (order == DictationOrder.End) { EndDictation(problem == null ? StatusKind.Done : StatusKind.Warning, problem ?? Settings.L("Dikte bitti", "Dictation ended")); return; }
                // A piece that could not be typed ends it: the next ones would be lost as well. One that could not be taken back only gets a word.
                if (problem != null && (order == DictationOrder.None || pen.Moved)) EndDictation(StatusKind.Warning, problem); else Say(Resting, problem ?? Listening());
            }

            void WatchDictation()
            {
                waited = speech.Active || finals.Count > 0 ? 0 : waited + 1; if (waited >= DictationWait) { EndDictation(StatusKind.Done, Settings.L("Bir dakikadır konuşmadın, dikteyi bitirdim", "Nobody spoke for a minute, so I ended dictation")); return; }
                if (blocks % 25 != 0) return; elsewhere = pen.Moved ? elsewhere + 1 : 0; if (elsewhere >= 2) EndDictation(StatusKind.Warning, Settings.L("Pencere değişti, dikteyi bitirdim", "The window changed, so I ended dictation"));
            }

            // Clear the provisional words, so that they don't look like an accepted command.
            void Missed(bool mine)
            {
                taking = false; shell.Partial(""); if (!mine) return; if (pen != null) { Say(Resting, Listening()); return; }
                if (Named) { awake = WakeName.OpenBlocks / 2; return; }        // a cough after "Süzül" is not the sentence that was waited for
                // While it listens all day, most of these are a cough or a door, and nobody wants to be asked about them.
                Say(StatusKind.Listening, Settings.Current.HandsFree ? Listening() : Settings.L("Anlayamadım. Tekrar söyler misin?", "Didn't catch that. Try again?"));
            }

            // The next clip restarts a server that stopped. Give up when that doesn't help either.
            void Failed(Exception e)
            {
                taking = false;
                if (++failures > 1) throw e is VoiceException ? e : new VoiceException(e.Message, false, e);
                shell.Partial(""); Say(StatusKind.Warning, e.Message);
            }

            void StartEngine()
            {
                try { loop.Server().Start(ended.Token); }
                catch (OperationCanceledException) { }
                catch (VoiceException e) { Post(delegate { Fail(e.Message); }); }
            }

            // Reading names from the screen can take a moment. It happens when somebody starts to speak, never in the way of a clip.
            void RefreshHint()
            {
                lock (hintGate)
                {
                    if (hintTask != null && !hintTask.IsCompleted) return;
                    hintTask = Task.Factory.StartNew(delegate { hint = WithStop((Named ? "Süzül, " : "") + Short(assistant.SpeechHint())); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                }
            }
            string Hint(CancellationToken cancel)
            {
                Task t; lock (hintGate) t = hintTask;
                // Without a fresh hint the last one still helps, and speech works without any.
                try { if (t != null) t.Wait(60, cancel); } catch (AggregateException) { }
                return hint;
            }
            // Without the word in its hint, Whisper writes a short "Dur" as the name of something on the screen. It has to come last.
            static string WithStop(string text) { return text.Length == 0 ? "" : text.TrimEnd(' ', ',', ';', '.', '，', '、', '。') + Settings.L(". Dur.", ". Stop."); }
            // Whisper only reads the end of a long hint. Keep the beginning, which has the language and the nearest names.
            static string Short(string text)
            {
                if (text == null || Han.Length(text) <= 600) return text ?? "";
                int most = Han.Fit(text, 600), cut = text.LastIndexOfAny(new[] { ',', '.', ';', '，', '、', '。' }, most);
                return text.Substring(0, cut > 0 ? cut : most);
            }
        }
    }
}
