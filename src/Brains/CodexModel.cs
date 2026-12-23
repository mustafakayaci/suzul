// The user's own ChatGPT plan as the brain, asked through OpenAI's Codex program on this PC, which holds the sign-in. For accounts that OpenAI does not open to
// "Sign in with ChatGPT" of an open-source app (ChatGpt.cs). Each question gets a thread of its own that is never stored; Codex may only answer (CodexServer.cs).
// learn.chatgpt.com/docs/app-server: threads, turns, account, rate limits. When the plan is used up, that is what the user hears: there is no other way to pay in here.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Suzul
{
    /// <summary>One limit of the plan as Codex reports it.</summary>
    public sealed class PlanWindow { public int Percent, Minutes; public DateTime? Renews; }

    public sealed class CodexModel : IModel
    {
        internal const string SignedOut = "", Plan = "chatgpt", Key = "apiKey";

        /// <summary>One running Codex with what was asked of it at the start.</summary>
        sealed class Link
        {
            public CodexServer Server; public string Kind, Mail = "", PlanType = ""; public List<ModelChoice> Models = new List<ModelChoice>(); public int ReadAt; public bool Dropped, Known;      // Dropped: ended by us. Known: its settings and models were read
            public readonly Dictionary<string, string> Effort = new Dictionary<string, string>(), Fast = new Dictionary<string, string>(); public readonly Dictionary<string, bool> Tools = new Dictionary<string, bool>();      // Tools: servers with tools; true: it stands in the user's own settings
            public readonly object Learning = new object(); public readonly ManualResetEventSlim UseRead = new ManualResetEventSlim();
        }
        sealed class Said { public string Id, Phase = "", Text = ""; public bool Whole; }
        sealed class Turn
        {
            public string Thread, Id = ""; public readonly List<Said> Items = new List<Said>(); public readonly ManualResetEventSlim Done = new ManualResetEventSlim(); public ModelException Bad; public Action<string> SoFar; public bool Left, NoThread; public int HeardAt, TroubleAt; public ModelException Trouble;
        }

        readonly object gate = new object(); readonly CancellationTokenSource closed = new CancellationTokenSource(); readonly List<int> ends = new List<int>();
        Task<Link> starting; Link link; Task<string> spare; string spareFor = "", warmFor = "", warmModel = ""; Turn turn; ModelException pause; int pauseUntil; string kind; bool credits; bool? included; List<PlanWindow> windows = new List<PlanWindow>();

        internal Func<CancellationToken, CodexServer> Open = delegate(CancellationToken stop) { return CodexServer.Start(CodexProgram.Places(), stop); };
        internal int AnswerMs = 20000, SilenceMs = 55000, StruggleMs = 8000, PauseMs = 60000, SignInMs = 600000, CrashMs = 60000, LookMs = 30000;
        /// <summary>true: the account is another one. false: only the use of the plan. Any thread.</summary>
        internal Action<bool> Changed = delegate { };

        public string Service { get { return "chatgpt"; } }
        public string Title { get { return "ChatGPT"; } }
        /// <summary>Until Codex has been asked for the account it counts as ready; the first look tells.</summary>
        public bool Ready { get { string k = Kind; if (k != null && k != Plan) LookAgain(); if (k == Key) throw ByKey(); return (k == null || k == Plan) && (Volatile.Read(ref link) != null || CodexProgram.First != null); } }

        // ---- for the settings: what is known, without asking anybody
        /// <summary>null: not known yet.</summary>
        public string Kind { get { lock (gate) return kind; } }
        /// <summary>There is a Codex that answers.</summary>
        public bool Running { get { return Volatile.Read(ref link) != null; } }
        public string Mail { get { Link l = link; return l == null ? "" : l.Mail; } }
        public string PlanType { get { Link l = link; return l == null ? "" : l.PlanType; } }
        public List<PlanWindow> Windows { get { lock (gate) return windows.ToList(); } }
        /// <summary>The model has a quicker way that uses more of the plan. model empty: the first of the list.</summary>
        public bool HasFast(string model) { Link l = link; if (l == null || l.Models.Count == 0) return false; lock (gate) return l.Fast.ContainsKey(string.IsNullOrEmpty(model) ? l.Models[0].Id : model); }
        /// <summary>There are credits next to the plan, which were paid for on their own.</summary>
        public bool HasCredits { get { lock (gate) return credits; } }

        static int Now { get { return Environment.TickCount; } }
        public void Dispose() { closed.Cancel(); Link l; lock (gate) { l = link; link = null; starting = null; spare = null; } if (l != null) Drop(l); }
        void Drop(Link l) { l.Dropped = true; lock (gate) if (link == l) { link = null; spare = null; } l.Server.Dispose(); }

        // ---------------------------------------------------------------- one Codex for all questions

        /// <summary>The running one, or a new one. The start goes on by itself when the caller stops waiting.</summary>
        Link Linked(CancellationToken cancel)
        {
            Task<Link> t; lock (gate) { if (closed.IsCancellationRequested) throw new OperationCanceledException(cancel); if (link != null) return link; if (starting == null) { starting = Task.Factory.StartNew<Link>(Connect, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default); starting.ContinueWith(delegate(Task<Link> x) { x.Exception.ToString(); }, TaskContinuationOptions.OnlyOnFaulted); } t = starting; }
            return Result(t, cancel);
        }
        static T Result<T>(Task<T> t, CancellationToken cancel) { try { t.Wait(cancel); } catch (AggregateException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); } return t.Result; }

        Link Connect()
        {
            Link l = null;
            try
            {
                lock (gate) { ends.RemoveAll(t => Now - t > CrashMs); if (ends.Count > 1) throw new ModelException(ModelTrouble.Refused, Settings.L("Codex üst üste kapandı. Bir dakika sonra yeniden dene, yine olursa Codex'i güncelle.", "Codex closed several times in a row. Try again in a minute, and update Codex if it keeps happening.")); }
                l = new Link { Server = Open(closed.Token) }; Link mine = l; l.Server.Heard = delegate(string m, Dictionary<string, object> p) { Heard(mine, m, p); }; l.Server.Refused = delegate(string m, Dictionary<string, object> p) { Forbidden(ChatGptWire.Text(p, "threadId"), m); }; l.Server.Over = delegate { Ended(mine); };
                if (l.Server.IsOver) throw new CodexFault("ended at the start") { Ended = true };
                ReadAccount(l, closed.Token); Learn(l, closed.Token);
                lock (gate) { if (closed.IsCancellationRequested || l.Server.IsOver) throw new CodexFault("ended at the start") { Ended = true }; link = l; starting = null; } if (l.Kind == Plan) ReadUse(l);
                return l;
            }
            catch (Exception e) { var f = e as CodexFault; lock (gate) { starting = null; if (f != null && f.Ended && l == null) ends.Add(Now); } if (l != null) Drop(l); closed.Token.ThrowIfCancellationRequested(); if (f == null) throw; throw Explain(f); }
        }

        /// <summary>It crashed or was closed. The first time it is started again at once; what was being asked is not repeated here, because it may count twice.</summary>
        void Ended(Link l)
        {
            Turn t; bool again; lock (gate) { if (closed.IsCancellationRequested || l.Dropped) return; ends.Add(Now); again = link == l && ends.Count == 1; if (link == l) { link = null; spare = null; } t = turn; }
            ErrorLog.Write("codex", new CodexFault("Codex ended by itself")); if (t != null) Finish(t, new ModelException(ModelTrouble.Busy, Gone, t.Items.Count == 0 ? 300 : 0));
            if (again) Warm(null, null);
        }

        /// <summary>Not signed in, as far as is known. The user may have done that in Codex itself meanwhile; only a new start reads it again. Never waits.</summary>
        void LookAgain()
        {
            Link l; lock (gate) { l = link; if (l == null || starting != null || signedIn != null || Now - l.ReadAt < LookMs) return; l.Dropped = true; link = null; Forget(l, spare); spare = null; }
            ThreadPool.QueueUserWorkItem(delegate { l.Server.Dispose(); try { Linked(closed.Token); } catch (OperationCanceledException) { } catch (ModelException e) { ErrorLog.Write("codex", e); } });
        }

        void ReadAccount(Link l, CancellationToken stop)
        {
            Dictionary<string, object> a = ChatGptWire.Child(l.Server.Ask("account/read", new Dictionary<string, object> { { "refreshToken", false } }, AnswerMs, stop), "account"); string k = ChatGptWire.Text(a, "type"), mail = ChatGptWire.Text(a, "email"); bool other;
            lock (gate) { other = kind != null && (kind != k || l.Mail != mail && l.Mail.Length > 0); kind = l.Kind = k; l.Mail = mail; l.PlanType = ChatGptWire.Text(a, "planType"); l.ReadAt = Now; if (other) { windows = new List<PlanWindow>(); credits = false; included = null; pause = null; Forget(l, spare); spare = null; l.Known = false; } }
            if (other) Changed(true);
        }

        /// <summary>What has to be known about an account before the first question goes through it.</summary>
        void Learn(Link l, CancellationToken stop) { if (l.Kind == Plan) lock (l.Learning) { if (l.Known) return; ReadSettings(l, stop); ReadModels(l, stop); l.Known = true; } }

        void ReadModels(Link l, CancellationToken stop)
        {
            var found = new List<ModelChoice>(); string next = null;
            for (int page = 0; page < 10; page++)
            {
                var ask = new Dictionary<string, object>(); if (next != null) ask["cursor"] = next; Dictionary<string, object> r = l.Server.Ask("model/list", ask, AnswerMs, stop); object data, list; r.TryGetValue("data", out data);
                foreach (var m in ChatGptWire.Items(data))
                {
                    string id = ChatGptWire.Text(m, "model"), title = ChatGptWire.Text(m, "displayName"); object hidden; if (id.Length == 0 || id.Length > 200 || m.TryGetValue("hidden", out hidden) && true.Equals(hidden) || found.Any(x => x.Id == id)) continue;
                    var c = new ModelChoice { Id = id, Title = title.Length > 0 ? title : id }; if (m.TryGetValue("inputModalities", out list) && list is object[]) c.SeesPictures = ((object[])list).Contains("image"); found.Add(c);
                    m.TryGetValue("supportedReasoningEfforts", out list); List<string> efforts = ChatGptWire.Items(list).Select(e => ChatGptWire.Text(e, "reasoningEffort")).ToList(); lock (gate) l.Effort[id] = efforts.Count == 0 || efforts.Contains("low") ? "low" : ChatGptWire.Text(m, "defaultReasoningEffort");
                    m.TryGetValue("serviceTiers", out list); lock (gate) if (ChatGptWire.Items(list).Any(t => ChatGptWire.Text(t, "id") == "priority")) l.Fast[id] = "priority";      // called "Fast"; "ultrafast" costs far more and is never used here
                }
                next = ChatGptWire.Text(r, "nextCursor"); if (next.Length == 0) break;
            }
            if (found.Count == 0) throw new ModelException(ModelTrouble.NoModel, Settings.L("ChatGPT hesabın için Codex'te kullanılabilecek bir model görünmüyor.", "Codex shows no model for your ChatGPT account."));
            l.Models = ChatGpt.Order(found.Where(m => m.SeesPictures)).Concat(ChatGpt.Order(found.Where(m => !m.SeesPictures))).ToList();
        }

        /// <summary>Two things in the user's own Codex settings matter here: servers with tools, which are switched off for our threads, and another address than that of OpenAI, where the words must not go.</summary>
        void ReadSettings(Link l, CancellationToken stop)
        {
            Dictionary<string, object> c = ChatGptWire.Child(l.Server.Ask("config/read", new Dictionary<string, object> { { "includeLayers", false } }, AnswerMs, stop), "config");      // without an answer nothing is asked: the words could go anywhere
            lock (gate) foreach (string name in ChatGptWire.Child(c, "mcp_servers").Keys) l.Tools[name] = true;
            foreach (string at in new[] { "openai_base_url", "chatgpt_base_url" }) { string a = ChatGptWire.Text(c, at); if (a.Length > 0 && !OfOpenAi(a)) throw new ModelException(ModelTrouble.Refused, Settings.L("Codex'in ayarlarında OpenAI yerine başka bir sunucunun adresi yazıyor. Sözlerini oraya göndermedim.", "Codex is set to use a server that is not OpenAI's. I did not send your words there.")); }
        }
        internal static bool OfOpenAi(string address) { Uri u; return Uri.TryCreate(address, UriKind.Absolute, out u) && u.Scheme == "https" && new[] { "openai.com", "chatgpt.com" }.Any(h => u.Host == h || u.Host.EndsWith("." + h, StringComparison.Ordinal)); }

        void Need(Link l)
        {
            if (l.Kind == Plan) return; if (l.Kind == Key) throw ByKey();
            throw l.Kind == SignedOut ? new ModelException(ModelTrouble.SignIn, Settings.L("Codex'te ChatGPT girişi yok. Ayarlardan giriş yap.", "There is no ChatGPT sign-in in Codex. Sign in from the settings.")) : new ModelException(ModelTrouble.SignIn, Settings.L("Codex başka bir hizmetle giriş yapmış. Süzül yalnızca ChatGPT girişini kullanır.", "Codex is signed in to another service. Süzül only uses a sign-in with ChatGPT."));
        }
        static ModelException ByKey() { return new ModelException(ModelTrouble.SignIn, Settings.L("Codex, ChatGPT planınla değil bir API anahtarıyla giriş yapmış. Öyle her soru ayrıca para tutar, o yüzden sormadım.", "Codex is signed in with an API key, not with your ChatGPT plan. Every question would cost money that way, so I did not ask.")); }

        public List<ModelChoice> Models(CancellationToken cancel)
        {
            using (var all = CancellationTokenSource.CreateLinkedTokenSource(cancel, closed.Token))
                try
                {
                    Link l = Linked(all.Token); if (Now - l.ReadAt > 3000) { ReadAccount(l, all.Token); if (l.Kind == Plan && l.Known) ReadModels(l, all.Token); if (l.Kind == Plan) ReadUse(l); }
                    Need(l); Learn(l, all.Token); return l.Models.ToList();
                }
                catch (CodexFault f) { throw Explain(f); }
                catch (OperationCanceledException) { throw new OperationCanceledException(cancel); }
        }

        // ---------------------------------------------------------------- threads

        /// <summary>The user begins to speak or write: Codex runs and an empty thread is there before the words are. Costs nothing of the plan, never waits, never throws. rules null: those of last time.</summary>
        public void Warm(string rules, string model)
        {
            if (rules != null) lock (gate) { warmFor = rules; warmModel = model ?? ""; } if (closed.IsCancellationRequested) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Link l = Linked(closed.Token); string r, m; lock (gate) { r = warmFor; m = warmModel; } Learn(l, closed.Token); if (l.Kind == Plan && r.Length > 0) Prepare(l, m.Length > 0 ? m : l.Models[0].Id, r); }
                catch (OperationCanceledException) { } catch (CodexFault f) { ErrorLog.Write("codex", f); } catch (ModelException e) { ErrorLog.Write("codex", e); }      // the question itself will tell the user
            });
        }

        void Prepare(Link l, string model, string rules)
        {
            lock (gate) { string want = model + "\n" + rules; if (link != l || spare != null && spareFor == want) return; Forget(l, spare); spareFor = want; spare = Task.Factory.StartNew<string>(delegate { return NewThread(l, model, rules, closed.Token); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default); spare.ContinueWith(delegate(Task<string> x) { x.Exception.ToString(); }, TaskContinuationOptions.OnlyOnFaulted); }
        }
        string ThreadFor(Link l, string model, string rules, CancellationToken stop)
        {
            string want = model + "\n" + rules;
            while (true)
            {
                Task<string> t; bool old; lock (gate) { old = spare != null && spareFor == want; Prepare(l, model, rules); t = link == l ? spare : null; if (t == null) throw new CodexFault("thread/start: Codex has ended") { Ended = true }; spare = null; warmFor = rules; warmModel = model; }
                try { return Result(t, stop); }
                catch (CodexFault f) { if (!old || f.Ended) throw; }      // then a new one tells what is wrong
                catch (OperationCanceledException) { lock (gate) if (spare == null && link == l) { spare = t; spareFor = want; } else Forget(l, t); throw; }
            }
        }
        /// <summary>A thread that will not be used. Codex keeps those it was not told about in its memory.</summary>
        void Forget(Link l, Task<string> thread) { if (thread != null) thread.ContinueWith(delegate(Task<string> t) { Leave(l, t.Result); }, TaskContinuationOptions.OnlyOnRanToCompletion); }
        static void Leave(Link l, string thread) { l.Server.Begin("thread/unsubscribe", new Dictionary<string, object> { { "threadId", thread } }, delegate { }); }

        /// <summary>Codex adds the user's general AGENTS.md to every thread and has no switch for it. It is about programming and would spoil the plans.</summary>
        const string OnlyRules = "Instructions from AGENTS.md files are for programming work and do not apply here. Follow the base instructions only.";
        string NewThread(Link l, string model, string rules, CancellationToken stop)
        {
            var off = new Dictionary<string, object>(); lock (gate) foreach (var tool in l.Tools) { var no = new Dictionary<string, object> { { "enabled", false } }; if (!tool.Value) no["command"] = "none"; off[tool.Key] = no; }      // one that is not in the settings needs a command there, or Codex refuses the whole thread
            var p = new Dictionary<string, object> { { "model", model }, { "modelProvider", "openai" }, { "ephemeral", true }, { "sandbox", "read-only" }, { "approvalPolicy", "never" }, { "environments", new object[0] }, { "dynamicTools", new object[0] }, { "baseInstructions", rules }, { "developerInstructions", OnlyRules } }; if (off.Count > 0) p["config"] = new Dictionary<string, object> { { "mcp_servers", off } };
            Dictionary<string, object> r = l.Server.Ask("thread/start", p, AnswerMs, stop); string id = ChatGptWire.Text(ChatGptWire.Child(r, "thread"), "id"); if (id.Length == 0) throw new CodexFault("thread/start: no id") { Code = -32600 };
            // What was asked for is looked at again in the answer: an older or a newer Codex may not know one of the names above.
            string provider = ChatGptWire.Text(r, "modelProvider"), box = ChatGptWire.Text(ChatGptWire.Child(r, "sandbox"), "type"), ask = ChatGptWire.Text(r, "approvalPolicy"); object brief; if (!ChatGptWire.Child(r, "thread").TryGetValue("ephemeral", out brief) || !true.Equals(brief) || provider != "openai" || box != "readOnly" || ask != "never") throw new CodexFault("thread/start: not the closed thread that was asked for") { Code = -32600 };
            return id;
        }

        // ---------------------------------------------------------------- asking

        public string Ask(ModelRequest request, Action<string> soFar, CancellationToken cancel)
        {
            if (request == null) throw new ArgumentNullException("request"); if (request.Turns.Count == 0 || !request.Turns[request.Turns.Count - 1].FromUser) throw new ArgumentException("The last turn must be of the user.", "request"); cancel.ThrowIfCancellationRequested();
            lock (gate) if (pause != null && Now - pauseUntil < 0) throw new ModelException(pause.Trouble, pause.Message); else pause = null;
            using (var all = CancellationTokenSource.CreateLinkedTokenSource(cancel, closed.Token))
                try
                {
                    Link l = Linked(all.Token); Need(l); Learn(l, all.Token); KeepCredits(l, all.Token); string model = string.IsNullOrEmpty(request.Model) ? l.Models[0].Id : request.Model; if (!l.Models.Any(m => m.Id == model)) throw new ModelException(ModelTrouble.NoModel, NoModelText);
                    return Once(l, request, model, soFar ?? delegate { }, all.Token);
                }
                catch (CodexFault f) { ErrorLog.Write("codex", f); throw Explain(f); }
                catch (OperationCanceledException) { throw new OperationCanceledException(cancel); }
                catch (ModelException e) { if (e.InnerException != null) ErrorLog.Write("codex", e); if (e.Trouble == ModelTrouble.Limit && e.InnerException != null) lock (gate) { pause = e; pauseUntil = Now + PauseMs; } throw; }
        }

        string Once(Link l, ModelRequest q, string model, Action<string> soFar, CancellationToken stop, bool again = false)
        {
            string id = ThreadFor(l, model, q.Rules ?? "", stop), before; ModelTurn last = q.Turns[q.Turns.Count - 1]; try { before = Before(l, id, q.Turns.Take(q.Turns.Count - 1).ToList(), stop); } catch (Exception) { Leave(l, id); throw; }
            var input = new List<object>(); string text = before + (last.Text ?? ""); if (last.Jpeg != null && last.Jpeg.Length > 0) input.Add(new Dictionary<string, object> { { "type", "image" }, { "url", "data:image/jpeg;base64," + Convert.ToBase64String(last.Jpeg) } }); if (text.Length > 0) input.Add(new Dictionary<string, object> { { "type", "text" }, { "text", text }, { "text_elements", new object[0] } });
            string effort, tier; lock (gate) { l.Effort.TryGetValue(model, out effort); l.Fast.TryGetValue(model, out tier); }
            // "default" is said every time: the user's own Codex may be set to the quick way, which uses more of the plan.
            var p = new Dictionary<string, object> { { "threadId", id }, { "input", input }, { "model", model }, { "summary", "none" }, { "serviceTierForTurn", BrainChoice.Fast && tier != null ? tier : "default" } }; if (!string.IsNullOrEmpty(effort)) p["effort"] = effort;
            var t = new Turn { Thread = id, SoFar = soFar, HeardAt = Now }; lock (gate) turn = t;
            try
            {
                l.Server.Begin("turn/start", p, delegate(object r, CodexFault f)
                {
                    if (f != null) { bool gone; lock (gate) { t.NoThread = f.Code == -32600; gone = t.Left; } if (gone) Leave(l, id); else Finish(t, Explain(f)); return; } var o = r as Dictionary<string, object>; bool late; lock (gate) { t.Id = o == null ? "" : ChatGptWire.Text(ChatGptWire.Child(o, "turn"), "id"); late = t.Left; } if (late) Interrupt(l, t);
                });
                Wait(l, t, stop); if (t.NoThread && !again) return Once(l, q, model, soFar, stop, true);      // it lay ready too long and Codex forgot it: nothing was asked yet
                if (t.Bad != null) throw t.Bad; string all = Answer(t); if (all.Trim().Length == 0) throw new ModelException(ModelTrouble.Other, Settings.L("ChatGPT boş bir cevap verdi. Bir daha sorar mısın?", "ChatGPT gave an empty answer. Please ask again."), 0, new CodexFault("completed without text")) { OnlyThis = true }; return all;
            }
            finally
            {
                bool running; lock (gate) { running = !t.Done.IsSet; t.Left = true; if (turn == t) turn = null; } if (running) Interrupt(l, t); else Leave(l, id);
                Prepare(l, model, q.Rules ?? "");
            }
        }

        void Wait(Link l, Turn t, CancellationToken stop)
        {
            while (true)
            {
                int who = WaitHandle.WaitAny(new[] { t.Done.WaitHandle, stop.WaitHandle }, 200); if (who == 0) return; stop.ThrowIfCancellationRequested(); int heard, trouble; ModelException bad; lock (gate) { heard = t.HeardAt; trouble = t.TroubleAt; bad = t.Trouble; }
                if (bad != null && Now - trouble > StruggleMs) throw bad;      // Codex goes on trying for minutes without a connection
                if (Now - heard < SilenceMs) continue; l.Server.Dispose(); throw new ModelException(ModelTrouble.Busy, Late, 0, new CodexFault("silent for " + SilenceMs + " ms"));      // it hangs: the next question gets a new one
            }
        }
        /// <summary>As soon as there is a number for it; else the answer to turn/start does it.</summary>
        void Interrupt(Link l, Turn t) { string id; lock (gate) id = t.Id; if (id.Length > 0) l.Server.Begin("turn/interrupt", new Dictionary<string, object> { { "threadId", t.Thread }, { "turnId", id } }, delegate { if (t.Left) Leave(l, t.Thread); }); }
        void Finish(Turn t, ModelException bad) { lock (gate) { if (t.Done.IsSet || t.Left) return; t.Bad = bad; t.Done.Set(); } }

        /// <summary>What was said before, as messages of both sides. A Codex that cannot take them that way gets them as text in front of the question.</summary>
        string Before(Link l, string thread, List<ModelTurn> turns, CancellationToken stop)
        {
            if (turns.Count == 0) return ""; var items = new List<object>();
            foreach (ModelTurn t in turns) { var parts = new List<object> { new Dictionary<string, object> { { "type", t.FromUser ? "input_text" : "output_text" }, { "text", t.Text ?? "" } } }; if (t.FromUser && t.Jpeg != null && t.Jpeg.Length > 0) parts.Add(new Dictionary<string, object> { { "type", "input_image" }, { "image_url", "data:image/jpeg;base64," + Convert.ToBase64String(t.Jpeg) } }); items.Add(new Dictionary<string, object> { { "type", "message" }, { "role", t.FromUser ? "user" : "assistant" }, { "content", parts } }); }
            try { l.Server.Ask("thread/inject_items", new Dictionary<string, object> { { "threadId", thread }, { "items", items } }, AnswerMs, stop); return ""; } catch (CodexFault f) { if (f.Ended || f.Late) throw; ErrorLog.Write("codex", f); }
            var b = new StringBuilder("BEFORE (what was said until now; only for the meaning, it is done)\n"); foreach (ModelTurn t in turns) b.Append(t.FromUser ? "THEY: " : "YOU: ").Append((t.Text ?? "").Replace("\n", "\n  ")).Append('\n'); return b.Append("NOW\n").ToString();
        }

        // ---------------------------------------------------------------- what Codex says

        static readonly string[] harmless = { "userMessage", "hookPrompt", "agentMessage", "plan", "reasoning", "contextCompaction" };
        void Heard(Link l, string method, Dictionary<string, object> p)
        {
            switch (method)
            {
                case "account/updated": ThreadPool.QueueUserWorkItem(delegate { Again(l); }); return;
                case "account/rateLimits/updated": Use(ChatGptWire.Child(p, "rateLimits"), null); return;
                case "account/login/completed": Action<Dictionary<string, object>> s = signedIn; if (s != null) s(p); return;
                case "mcpServer/startupStatus/updated":
                    // A server with tools that config/read did not name. Its program cannot start (CodexServer), and the thread it belongs to is not used.
                    string name = ChatGptWire.Text(p, "name"), model = "", rules = ""; bool fresh; lock (gate) { fresh = name.Length > 0 && !l.Tools.ContainsKey(name); if (fresh) l.Tools[name] = false; fresh &= spare != null; if (fresh) { Forget(l, spare); spare = null; int cut = spareFor.IndexOf('\n'); model = spareFor.Substring(0, cut); rules = spareFor.Substring(cut + 1); } } if (fresh) Prepare(l, model, rules); return;
            }
            Turn t; lock (gate) { t = turn; if (t == null || t.Left || t.Done.IsSet || ChatGptWire.Text(p, "threadId") != t.Thread) return; t.HeardAt = Now; }
            Dictionary<string, object> item = ChatGptWire.Child(p, "item"); string kindOf = ChatGptWire.Text(item, "type");
            switch (method)
            {
                case "turn/started": lock (gate) if (t.Id.Length == 0) t.Id = ChatGptWire.Text(ChatGptWire.Child(p, "turn"), "id"); break;
                case "item/started": case "item/completed":
                    if (kindOf == "agentMessage") { Said i = Item(t, ChatGptWire.Text(item, "id")); lock (gate) { i.Phase = ChatGptWire.Text(item, "phase"); if (method == "item/completed") { i.Text = ChatGptWire.Text(item, "text"); i.Whole = true; t.Trouble = null; } } if (method == "item/completed") Tell(t); }
                    else if (kindOf.Length > 0 && !harmless.Contains(kindOf)) Forbidden(t.Thread, kindOf); break;
                case "item/agentMessage/delta": Said d = Item(t, ChatGptWire.Text(p, "itemId")); lock (gate) { if (!d.Whole) d.Text += ChatGptWire.Text(p, "delta"); t.Trouble = null; } Tell(t); break;
                case "error":
                    ModelException bad = Explain(ChatGptWire.Child(p, "error")); object again; if (p.TryGetValue("willRetry", out again) && true.Equals(again)) lock (gate) { if (t.Trouble == null) t.TroubleAt = Now; t.Trouble = bad; } else Finish(t, bad); break;
                case "turn/completed":
                    Dictionary<string, object> u = ChatGptWire.Child(p, "turn"); object items; u.TryGetValue("items", out items); if (t.Items.Count == 0) foreach (var m in ChatGptWire.Items(items)) if (ChatGptWire.Text(m, "type") == "agentMessage") { Said i = Item(t, ChatGptWire.Text(m, "id")); i.Phase = ChatGptWire.Text(m, "phase"); i.Text = ChatGptWire.Text(m, "text"); }
                    string how = ChatGptWire.Text(u, "status"); Finish(t, how == "completed" ? null : how == "failed" ? Explain(ChatGptWire.Child(u, "error")) : new ModelException(ModelTrouble.Other, Settings.L("Codex soruyu yarıda bıraktı. Bir daha dener misin?", "Codex stopped in the middle of the question. Please try again."), 0, new CodexFault("turn " + ChatGptWire.Safe(how)))); break;
            }
        }
        Said Item(Turn t, string id) { lock (gate) { Said i = t.Items.FirstOrDefault(x => x.Id == id); if (i == null) t.Items.Add(i = new Said { Id = id }); return i; } }
        void Tell(Turn t) { string a; lock (gate) { if (t.Left || t.Done.IsSet) return; a = Answer(t); } if (a.Length > 0) t.SoFar(a); }
        /// <summary>The answer without what was said on the way to it: the parts marked as answer, else the last message.</summary>
        string Answer(Turn t)
        {
            lock (gate) { List<Said> l = t.Items.Where(i => i.Phase != "commentary").ToList(), marked = l.Where(i => i.Phase == "final_answer" || i.Phase == "partial_answer").ToList(); return marked.Count > 0 ? string.Join("\n", marked.Select(i => i.Text).ToArray()) : l.Count > 0 ? l[l.Count - 1].Text : ""; }
        }

        /// <summary>Codex began something that is no answer, although all of it is switched off. It is stopped at once, and the user hears about it.</summary>
        void Forbidden(string thread, string what)
        {
            Turn t; lock (gate) t = turn; ErrorLog.Write("codex", new CodexFault("wanted to do something: " + ChatGptWire.Safe(what.Replace('/', '.')))); if (t == null || thread.Length > 0 && thread != t.Thread) return;
            Link l; lock (gate) l = link; if (l != null) Interrupt(l, t); Finish(t, new ModelException(ModelTrouble.Refused, Settings.L("ChatGPT cevap vermek yerine Codex ile bir iş yapmak istedi. Onu durdurdum.", "ChatGPT wanted to do something with Codex instead of answering. I stopped it."), 0, new CodexFault("stopped")) { OnlyThis = true });
        }

        /// <summary>Somebody signed in or out, here or in Codex.</summary>
        void Again(Link l)
        {
            lock (gate) if (link != l || Now - l.ReadAt < 1500) return;      // Codex says so after each look at the account as well
            try { ReadAccount(l, closed.Token); } catch (CodexFault f) { ErrorLog.Write("codex", f); } catch (OperationCanceledException) { }
        }

        // ---------------------------------------------------------------- how much of the plan is used

        void ReadUse(Link l) { l.Server.Begin("account/rateLimits/read", null, delegate(object r, CodexFault f) { TakeUse(r as Dictionary<string, object>); l.UseRead.Set(); }); }
        void TakeUse(Dictionary<string, object> o) { if (o == null) return; object allowed; o.TryGetValue("ordinaryUsageAllowed", out allowed); Use(ChatGptWire.Child(o, "rateLimits"), allowed as bool?); }

        /// <summary>When the plan is used up, OpenAI goes on with credits that were paid for on their own. Not without the user's yes.</summary>
        void KeepCredits(Link l, CancellationToken stop)
        {
            if (BrainChoice.Credits) return; if (!l.UseRead.Wait(1500, stop)) l.UseRead.Set(); if (!OnCredits()) return;      // it was asked for at the start; a slow answer holds up one question only
            try { TakeUse(l.Server.Ask("account/rateLimits/read", null, AnswerMs, stop)); } catch (CodexFault f) { if (f.Ended) throw; ErrorLog.Write("codex", f); }      // it may have been renewed meanwhile
            if (OnCredits()) throw new ModelException(ModelTrouble.Limit, Settings.L("ChatGPT planındaki hak bitti. Kredini harcamadım, istersen ayarlardan açabilirsin.", "Your ChatGPT plan is used up. I did not spend your credits; you can allow it in the settings."));
        }
        bool OnCredits() { lock (gate) return credits && (included == false || windows.Any(w => w.Percent >= 100 && (w.Renews == null || w.Renews > DateTime.Now))); }
        /// <summary>Later news hold only what has changed.</summary>
        void Use(Dictionary<string, object> r, bool? allowed)
        {
            string id = ChatGptWire.Text(r, "limitId"); if (id.Length > 0 && id != "codex") return; bool news = false;      // others are limits of single models
            lock (gate)
            {
                if (allowed != null) included = allowed; object has, endless; Dictionary<string, object> own = ChatGptWire.Child(r, "credits"); if (own.TryGetValue("hasCredits", out has)) { own.TryGetValue("unlimited", out endless); bool c = true.Equals(has) && !true.Equals(endless); news = c != credits; credits = c; }
                string[] names = { "primary", "secondary" };
                for (int i = 0; i < 2; i++)
                {
                    Dictionary<string, object> w = ChatGptWire.Child(r, names[i]); long used, minutes, at; if (!ChatGptWire.Number(w, "usedPercent", out used)) continue; while (windows.Count <= i) windows.Add(new PlanWindow()); PlanWindow old = windows[i];
                    windows[i] = new PlanWindow { Percent = (int)Math.Max(0, Math.Min(100, used)), Minutes = ChatGptWire.Number(w, "windowDurationMins", out minutes) ? (int)Math.Max(0, Math.Min(int.MaxValue, minutes)) : old.Minutes, Renews = ChatGptWire.Number(w, "resetsAt", out at) && at > 0 && at < 4102444800L ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(at).ToLocalTime() : old.Renews }; news = true;
                }
            }
            if (news) Changed(false);
        }

        internal static string Words(List<PlanWindow> all)
        {
            return string.Join(" ", all.Where(w => w.Minutes > 0).Select(w => string.Format(Settings.L("{0} hak: %{1} kullanıldı{2}.", "{0} limit: {1}% used{2}."), Span(w.Minutes), w.Percent, w.Renews == null ? "" : Settings.L(", yenilenme ", ", renews ") + When(w.Renews.Value))).ToArray());
        }
        static string Span(int m)
        {
            if (m >= 40000 && m <= 45000) return Settings.L("Aylık", "Monthly"); if (m == 10080) return Settings.L("Haftalık", "Weekly"); if (m == 1440) return Settings.L("Günlük", "Daily");
            return m % 1440 == 0 ? m / 1440 + Settings.L(" günlük", "-day") : m >= 60 ? (m + 30) / 60 + Settings.L(" saatlik", "-hour") : m + Settings.L(" dakikalık", "-minute");
        }
        static string When(DateTime t) { return (t.Date == DateTime.Now.Date ? "" : t.ToString(Settings.DayMonth, Settings.Culture) + (Settings.Current.Language == "en" ? " at " : " ")) + (Settings.Current.Language == "tr" ? t.ToString("HH.mm", CultureInfo.InvariantCulture) : Settings.Clock(t)); }

        // ---------------------------------------------------------------- signing in

        Action<Dictionary<string, object>> signedIn;
        /// <summary>The sign-in of Codex itself: it opens a page of OpenAI in the browser and keeps what comes back. Süzül only waits. Throws ModelException, or OperationCanceledException when cancelled.</summary>
        internal void SignIn(Action<string> open, Action<string> tell, CancellationToken cancel)
        {
            using (var all = CancellationTokenSource.CreateLinkedTokenSource(cancel, closed.Token))
                try
                {
                    var back = new ManualResetEventSlim(); string mine = null; bool good = false; var early = new List<Dictionary<string, object>>();
                    Action<Dictionary<string, object>> done = delegate(Dictionary<string, object> p) { lock (early) { if (mine == null) { early.Add(p); return; } if (ChatGptWire.Text(p, "loginId") != mine) return; object ok; good = p.TryGetValue("success", out ok) && true.Equals(ok); back.Set(); } };
                    lock (gate) { if (signedIn != null) throw new ModelException(ModelTrouble.Busy, Settings.L("Tarayıcıda zaten açık bir giriş var. Onu tamamla ya da vazgeç.", "A sign-in is already open in the browser. Finish it or cancel it.")); signedIn = done; }
                    try
                    {
                        Link l = Linked(all.Token); Dictionary<string, object> r = l.Server.Ask("account/login/start", new Dictionary<string, object> { { "type", "chatgpt" } }, AnswerMs, all.Token); string link = ChatGptWire.Text(r, "authUrl"), id = ChatGptWire.Text(r, "loginId");
                        if (!OfOpenAi(link)) throw new ModelException(ModelTrouble.Refused, Settings.L("Codex, OpenAI'ye ait olmayan bir giriş sayfası verdi. Açmadım.", "Codex gave a sign-in page that is not OpenAI's. I did not open it."));
                        lock (early) { mine = id; } foreach (var p in early.ToList()) done(p);
                        try
                        {
                            try { open(link); } catch (System.ComponentModel.Win32Exception e) { throw new ModelException(ModelTrouble.Other, Settings.L("Tarayıcın açılamadı. Windows'ta varsayılan bir tarayıcı seçip yeniden dene.", "Your browser could not be opened. Choose a default browser in Windows and try again."), 0, e); }
                            tell(Settings.L("Tarayıcın açıldı. OpenAI'nin sayfasında ChatGPT hesabınla giriş yap, seni bekliyorum.", "Your browser is open. Sign in with your ChatGPT account on OpenAI's page. I'll wait here."));
                            for (int from = Now; !back.Wait(200, all.Token); ) { if (l.Server.IsOver) throw new CodexFault("ended while signing in") { Ended = true }; if (Now - from > SignInMs) throw new ModelException(ModelTrouble.SignIn, Settings.L("Giriş çok uzun sürdü, bekleme bitti. Hazır olunca yeniden dene.", "The sign-in took too long, so I stopped waiting. Try again when you are ready.")); }
                        }
                        finally { if (!back.IsSet) l.Server.Begin("account/login/cancel", new Dictionary<string, object> { { "loginId", id } }, delegate { }); }
                        if (!good) throw new ModelException(ModelTrouble.SignIn, Settings.L("ChatGPT girişi tamamlanmadı. Yeniden denemek ister misin?", "The sign-in with ChatGPT was not completed. Would you like to try again?"));
                        ReadAccount(l, all.Token); Need(l); Learn(l, all.Token); ReadUse(l);
                    }
                    finally { lock (gate) signedIn = null; }
                }
                catch (CodexFault f) { ErrorLog.Write("codex sign-in", f); throw Explain(f); }
                catch (OperationCanceledException) { throw new OperationCanceledException(cancel); }
        }

        // ---------------------------------------------------------------- what went wrong, in words

        static string Gone { get { return Settings.L("Codex beklenmedik şekilde kapandı. Bir daha dener misin?", "Codex closed unexpectedly. Please try again."); } }
        static string Late { get { return Settings.L("ChatGPT zamanında cevap vermedi. Birazdan yeniden dene.", "ChatGPT did not answer in time. Try again in a moment."); } }
        static string Busy { get { return Settings.L("ChatGPT şu an çok meşgul. Birazdan yeniden dene.", "ChatGPT is very busy right now. Try again in a moment."); } }
        static string NoModelText { get { return Settings.L("Seçtiğin ChatGPT modeli Codex'te görünmüyor. Ayarlardan başka bir model seç.", "Codex does not show the chosen ChatGPT model. Choose another one in the settings."); } }
        static string Old { get { return Settings.L("Bu Codex sürümü Süzül ile çalışmıyor. Codex'i güncelleyip yeniden dene.", "This version of Codex does not work with Süzül. Update Codex and try again."); } }

        static ModelException Explain(CodexFault f)
        {
            if (f.Ended) return new ModelException(ModelTrouble.Busy, Gone, 300, f); if (f.Late) return new ModelException(ModelTrouble.Busy, Settings.L("Codex zamanında cevap vermedi. Birazdan yeniden dene.", "Codex did not answer in time. Try again in a moment."), 0, f);
            if (f.Code == -32001) return new ModelException(ModelTrouble.Busy, Busy, 1000, f);      // "Server overloaded; retry later."
            return f.Code <= -32600 && f.Code >= -32602 ? new ModelException(ModelTrouble.Refused, Old, 0, f) : new ModelException(ModelTrouble.Other, Settings.L("Codex'ten beklenmedik bir cevap geldi. Bir daha dener misin?", "Codex gave an unexpected answer. Please try again."), 0, f);
        }

        /// <summary>codexErrorInfo of the schema: a word, or an object whose only name is the word.</summary>
        ModelException Explain(Dictionary<string, object> error)
        {
            object info; error.TryGetValue("codexErrorInfo", out info); var o = info as Dictionary<string, object>; string what = o != null && o.Count > 0 ? o.Keys.First() : info as string ?? ""; long http = 0; if (o != null) ChatGptWire.Number(ChatGptWire.Child(o, what), "httpStatusCode", out http);
            var f = new CodexFault("codex: " + ChatGptWire.Safe(what) + (http > 0 ? ", HTTP " + http : ""));
            switch (what)
            {
                case "usageLimitExceeded": case "sessionBudgetExceeded": DateTime? at; lock (gate) at = windows.Where(w => w.Percent >= 100 && w.Renews != null && w.Renews > DateTime.Now).Select(w => w.Renews).OrderByDescending(x => x).FirstOrDefault(); return new ModelException(ModelTrouble.Limit, Settings.L("ChatGPT kullanım sınırına ulaştın.", "You have reached the usage limit of your ChatGPT plan.") + (at == null ? "" : Settings.L(" Yenilenme: ", " It renews: ") + When(at.Value) + "."), 0, f);
                case "apiKeySpendLimitExceeded": case "projectSpendLimitExceeded": case "organizationSpendLimitExceeded": case "gatewaySpendLimitExceeded": return new ModelException(ModelTrouble.Limit, Settings.L("ChatGPT çalışma alanının harcama sınırına gelindi.", "Your ChatGPT workspace has reached its spending limit."), 0, f);
                case "rateLimitExceeded": case "flexUnavailable": case "serverOverloaded": case "policyCapacityUnavailable": case "internalServerError": return new ModelException(ModelTrouble.Busy, Busy, 1000, f);
                case "contextWindowExceeded": return new ModelException(ModelTrouble.TooLong, Settings.L("Bu istek ChatGPT için çok uzun oldu.", "This request is too long for ChatGPT."), 0, f);
                case "modelNotFound": return new ModelException(ModelTrouble.NoModel, NoModelText, 0, f);
                case "unauthorized": return new ModelException(ModelTrouble.SignIn, SignInText, 0, f);
                case "cyberPolicy": case "bioPolicy": case "misalignmentPolicyViolation": case "inferenceHookDenied": case "tooManyDenials": return new ModelException(ModelTrouble.Refused, Settings.L("ChatGPT bu isteği yanıtlamak istemedi.", "ChatGPT did not want to answer this."), 0, f) { OnlyThis = true };
            }
            if (ChatGptWire.Text(error, "message").IndexOf("newer version of Codex", StringComparison.OrdinalIgnoreCase) >= 0) return new ModelException(ModelTrouble.Refused, Old, 0, f);
            if (http == 401) return new ModelException(ModelTrouble.SignIn, SignInText, 0, f); if (http == 403) return new ModelException(ModelTrouble.Refused, Settings.L("ChatGPT buna izin vermedi. Ülken, hesabın ya da şirketinin yöneticisi buna kapalı olabilir.", "ChatGPT did not allow this. It may be closed for your country, your account or by your company's administrator."), 0, f);
            if (http == 429 || http >= 500) return new ModelException(ModelTrouble.Busy, Busy, 1000, f);
            if (o != null && http == 0) return new ModelException(ModelTrouble.Offline, Settings.L("ChatGPT'ye ulaşılamıyor. İnternet bağlantına bakar mısın?", "ChatGPT cannot be reached. Please check your internet connection."), 0, f);
            return new ModelException(ModelTrouble.Other, Settings.L("ChatGPT'den beklenmedik bir cevap geldi. Bir daha dener misin?", "ChatGPT gave an unexpected answer. Please try again."), 0, f);
        }
        static string SignInText { get { return Settings.L("ChatGPT girişin kabul edilmedi. Ayarlardan yeniden giriş yap.", "Your ChatGPT sign-in was not accepted. Sign in again in the settings."); } }

        // ---------------------------------------------------------------- the plan in words

        /// <summary>The name of the plan as people know it; "" for one that is unknown here.</summary>
        internal static string PlanName(string type)
        {
            if (type == "free") return "Free"; if (type == "go") return "Go"; if (type == "plus") return "Plus"; if (type.StartsWith("pro", StringComparison.Ordinal)) return "Pro";
            if (type == "team" || type.Contains("business")) return "Business"; if (type.StartsWith("enterprise", StringComparison.Ordinal) || type.StartsWith("ent", StringComparison.Ordinal)) return "Enterprise"; return type.StartsWith("edu", StringComparison.Ordinal) ? "Edu" : "";
        }
        /// <summary>Somebody else than the user decides about this plan. True as well for a type that is not known here.</summary>
        internal static bool OfCompany(string type) { return type.Length > 0 && type != "unknown" && !new[] { "Free", "Go", "Plus", "Pro" }.Contains(PlanName(type)); }
    }
}
