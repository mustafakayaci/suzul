// The user's own ChatGPT plan as the brain, asked directly. What may be sent and what comes back: developers.openai.com/siwc/token-sharing-open-source/models-and-inference,
// preview-limitations and errors-and-recovery; the events: developers.openai.com/api/docs/guides/streaming-responses. When the plan is used up, that is what the user
// hears: there is no other way to pay in here, on purpose.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Suzul
{
    public sealed class ChatGpt : IModel
    {
        readonly ChatGptSignIn who; readonly object gate = new object();
        readonly CancellationTokenSource closed = new CancellationTokenSource(); CancellationTokenSource session = new CancellationTokenSource();
        readonly HashSet<string> without = new HashSet<string>();       // "model field" that a model has refused
        List<ModelChoice> choices; ModelException pause; long pauseUntil; int warming;

        internal int HeaderMs = 45000, SilenceMs = 60000, PauseMs = 60000; internal int[] RetryWaits = { 500 }; const int LongestWaitMs = 3000;
        /// <summary>"Efficient reasoning with a modest latency increase" (guides/reasoning). none would be faster still, but GPT-6.2 Sol and every Astra refuse it.</summary>
        internal string Effort = "low";

        public ChatGpt() : this(ChatGptSignIn.Shared) { }
        internal ChatGpt(ChatGptSignIn signIn) { who = signIn; who.Ending += Ending; who.Changed += SomebodyElse; }

        public string Service { get { return "chatgpt"; } }
        public string Title { get { return "ChatGPT"; } }
        public bool Ready { get { return who.Ready; } }

        void Ending(string account) { CancellationTokenSource old; lock (gate) { old = session; session = new CancellationTokenSource(); } old.Cancel(); }
        void SomebodyElse() { lock (gate) { choices = null; pause = null; } }
        public void Dispose() { who.Ending -= Ending; who.Changed -= SomebodyElse; closed.Cancel(); }

        /// <summary>Call when the user begins to speak or write: the way to OpenAI is open then, and a token that has ended is new, before the words are there. Costs nothing of the plan, never waits and never throws.</summary>
        public void Warm()
        {
            if (!Ready || closed.IsCancellationRequested || !ChatGptWire.Cold(who.Places.Api) || Interlocked.Exchange(ref warming, 1) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate { try { Models(closed.Token); } catch (OperationCanceledException) { } catch (ModelException e) { ErrorLog.Write("chatgpt", e); } finally { Interlocked.Exchange(ref warming, 0); } });      // the question itself will tell the user
        }

        // ---------------------------------------------------------------- models

        public List<ModelChoice> Models(CancellationToken cancel)
        {
            using (var all = Linked(cancel))
                try
                {
                    string account; ChatGptReply r = WithToken(all.Token, delegate(string token) { ChatGptReply x = ChatGptWire.Read(who.Places.Api + "/models", token, 15000, all.Token); if (x.Status != 200) throw ChatGptWire.Trouble(x, false); return x; }, out account);
                    List<ModelChoice> list = Rank(r.Json()); if (list.Count == 0) throw new ModelException(ModelTrouble.NoModel, Settings.L("ChatGPT hesabın için kullanılabilecek bir model görünmüyor.", "There is no model available for your ChatGPT account."));
                    if (who.Remember(account, list[0].Id)) lock (gate) choices = list; return list.ToList();
                }
                catch (OperationCanceledException) { throw Ended(cancel); }
        }

        /// <summary>The families as OpenAI describes them (developers.openai.com/api/docs/models and guides/model-selection, December 2026). Terra: "Fast responses", "a fast, efficient model for visual
        /// reasoning, precise computer use", suggested for "Navigating desktop apps", which is what Süzül does. Luna: "our most efficient model for focused, high-volume tasks". Then Sol, "everyday work", and Astra, "your hardest projects".
        /// These are only places in the order: a model is offered only when the account's own list has it, and one with an unknown name keeps its place behind them.</summary>
        static readonly string[] families = { "terra", "luna", "sol", "astra" };
        internal static List<ModelChoice> Rank(Dictionary<string, object> answer)
        {
            object models; answer.TryGetValue("models", out models); var found = new List<ModelChoice>();
            foreach (var m in ChatGptWire.Items(models))
            {
                string id = ChatGptWire.Text(m, "slug"), title = ChatGptWire.Text(m, "display_name"); if (id.Length == 0 || id.Length > 200 || ChatGptWire.Text(m, "visibility") != "list" || found.Any(x => x.Id == id)) continue;
                found.Add(new ModelChoice { Id = id, Title = title.Length > 0 ? title : id });
            }
            return Order(found).ToList();
        }
        internal static IEnumerable<ModelChoice> Order(IEnumerable<ModelChoice> found) { return found.OrderBy(m => Place(m.Id)).ThenByDescending(m => Place(m.Id) < families.Length ? Version(m.Id) : 0); }      // OrderBy keeps the order of the server for equals
        static int Place(string id)
        {
            string[] w = id.ToLowerInvariant().Split('-'); if (w.Contains("pro") || w.Contains("cyber")) return families.Length + 1;      // slower by design, or for one trade only
            for (int i = 0; i < families.Length; i++) if (w.Contains(families[i])) return i; return families.Length;
        }
        static double Version(string id) { foreach (string w in id.Split('-')) { double v; if (double.TryParse(w, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out v)) return v; } return 0; }

        string Choose(CancellationToken cancel) { lock (gate) if (choices != null) return choices[0].Id; string known = who.BestModel; return known.Length > 0 ? known : Models(cancel)[0].Id; }

        // ---------------------------------------------------------------- asking

        public string Ask(ModelRequest request, Action<string> soFar, CancellationToken cancel)
        {
            if (request == null) throw new ArgumentNullException("request"); cancel.ThrowIfCancellationRequested();
            lock (gate) if (pause != null && Environment.TickCount - pauseUntil < 0) throw new ModelException(pause.Trouble, pause.Message, 0, pause.InnerException); else pause = null;      // "Pause new requests": the plan does not come back within a minute
            using (var all = Linked(cancel))
                try { return AskAll(request, soFar, all.Token); }
                catch (OperationCanceledException) { throw Ended(cancel); }
                catch (ModelException e)
                {
                    if (e.InnerException != null) ErrorLog.Write("chatgpt", e);
                    if (e.Trouble == ModelTrouble.Limit) lock (gate) { pause = e; pauseUntil = Environment.TickCount + PauseMs; }
                    throw;
                }
        }
        CancellationTokenSource Linked(CancellationToken cancel) { lock (gate) return CancellationTokenSource.CreateLinkedTokenSource(cancel, closed.Token, session.Token); }
        /// <summary>The user stopped it, or signed out while it ran.</summary>
        Exception Ended(CancellationToken cancel) { return cancel.IsCancellationRequested || closed.IsCancellationRequested ? (Exception)new OperationCanceledException(cancel) : new ModelException(ModelTrouble.SignIn, Settings.L("ChatGPT'den çıkış yaptın, soru yarıda kaldı.", "You signed out of ChatGPT, so the question was stopped.")); }

        string AskAll(ModelRequest q, Action<string> soFar, CancellationToken cancel)
        {
            bool chosen = !string.IsNullOrEmpty(q.Model), other = false; string model = chosen ? q.Model : Choose(cancel), account;
            for (int busy = 0, fields = 0; ; )
            {
                bool begun = false; Action<string> heard = delegate(string t) { begun = true; if (soFar != null) soFar(t); };
                try { return WithToken(cancel, delegate(string token) { return Stream(Body(q, model), token, heard, cancel); }, out account); }
                catch (ModelException e)
                {
                    var f = e.InnerException as ChatGptFault; if (begun || f == null) throw;
                    // The body is changed before it is sent again; the page forbids to repeat the same one.
                    if (f.Status == 400 && fields < 2 && Drop(model, f.Param)) { fields++; continue; }
                    if (e.Trouble == ModelTrouble.NoModel && !chosen && !other) { other = true; string now = Models(cancel)[0].Id; if (now != model) { model = now; continue; } }
                    if (e.Trouble != ModelTrouble.Busy || !f.MayRetry || busy >= RetryWaits.Length) throw;
                    int wait = Math.Max(RetryWaits[busy++], f.WaitMs); if (wait > LongestWaitMs) throw;
                    if (cancel.WaitHandle.WaitOne(wait)) throw new OperationCanceledException(cancel);
                }
            }
        }

        /// <summary>Once more with a new token when the old one is turned down. Nothing was carried out in that case, so nothing is asked twice.</summary>
        T WithToken<T>(CancellationToken cancel, Func<string, T> work, out string account)
        {
            string token = who.Access(null, cancel, out account);
            try { return work(token); }
            catch (ModelException e) { var f = e.InnerException as ChatGptFault; if (f == null || f.Status != 401) throw; }
            return work(who.Access(token, cancel, out account));
        }

        bool Drop(string model, string param)
        {
            string field = (param ?? "").Split('.')[0]; if (field != "reasoning" && field != "text") return false;
            lock (gate) return without.Add(model + " " + field);
        }

        /// <summary>Only documented fields. max_output_tokens is on the list of fields that must be left out here, so MostTokens cannot be sent; the manual keeps answers short.</summary>
        internal byte[] Body(ModelRequest q, string model)
        {
            var input = new List<object>();
            // First and as a developer message, not as "instructions": those are put behind the input from GPT-6.2 on and are never cached (guides/prompt-caching).
            if (!string.IsNullOrEmpty(q.Rules)) input.Add(Message("developer", new object[] { Part("input_text", "text", q.Rules) }));
            foreach (ModelTurn t in q.Turns)
            {
                if (!t.FromUser) { input.Add(Message("assistant", t.Text ?? "")); continue; }
                var parts = new List<object>(); if (!string.IsNullOrEmpty(t.Text)) parts.Add(Part("input_text", "text", t.Text));
                if (t.Jpeg != null && t.Jpeg.Length > 0) { var p = Part("input_image", "image_url", "data:image/jpeg;base64," + Convert.ToBase64String(t.Jpeg)); p["detail"] = "auto"; parts.Add(p); }      // auto keeps the size of the picture, so positions in it stay right (guides/images-vision)
                if (parts.Count > 0) input.Add(Message("user", parts));
            }
            var o = new Dictionary<string, object> { { "model", model }, { "input", input }, { "store", false }, { "stream", true } };
            lock (gate)
            {
                if (!without.Contains(model + " reasoning")) o["reasoning"] = new Dictionary<string, object> { { "effort", Effort } };
                if (!without.Contains(model + " text")) o["text"] = new Dictionary<string, object> { { "verbosity", "low" } };
            }
            return new UTF8Encoding(false).GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(o));
        }
        static Dictionary<string, object> Message(string role, object content) { return new Dictionary<string, object> { { "type", "message" }, { "role", role }, { "content", content } }; }
        static Dictionary<string, object> Part(string type, string name, string value) { return new Dictionary<string, object> { { "type", type }, { name, value } }; }

        string Stream(byte[] body, string token, Action<string> soFar, CancellationToken cancel)
        {
            return ChatGptWire.Run<string>(delegate { HttpWebRequest r = ChatGptWire.New("POST", who.Places.Api + "/responses", token, HeaderMs); r.ReadWriteTimeout = SilenceMs; r.ContentType = "application/json"; r.Accept = "text/event-stream"; return r; }, cancel, delegate(HttpWebRequest r, Action<string> done, Func<bool> gone)
            {
                using (HttpWebResponse a = ChatGptWire.Answer(r, body))
                {
                    if (a.StatusCode != HttpStatusCode.OK) throw ChatGptWire.Trouble(ChatGptWire.Whole(a), false);
                    using (Stream s = a.GetResponseStream())
                    {
                        var events = new ChatGptEvents(a.Headers["x-request-id"], delegate(string t) { if (!gone()) soFar(t); }); var part = new byte[16384]; int n = 0;
                        try { while (!events.Done && (n = s.Read(part, 0, part.Length)) > 0) events.Feed(part, n); events.End(); }
                        catch (Exception e) { if (!(e is IOException || e is WebException)) throw; if (!events.Done) throw ChatGptWire.Broken(e); }
                        done(events.Text); ChatGptWire.Drain(r, s);
                    }
                }
            });
        }
    }

    /// <summary>The stream of a response: server-sent events, put together from pieces that may be cut anywhere, even inside a letter.</summary>
    sealed class ChatGptEvents
    {
        const int Most = 32 * 1024 * 1024;
        readonly Action<string> soFar; readonly string request; readonly MemoryStream line = new MemoryStream(); readonly StringBuilder data = new StringBuilder(), text = new StringBuilder(), refusal = new StringBuilder();
        readonly HashSet<string> asides = new HashSet<string>(); bool afterCr, any; long total; string last;
        public bool Done { get; private set; }
        public string Text { get { return text.ToString(); } }
        public ChatGptEvents(string request, Action<string> soFar) { this.request = request; this.soFar = soFar; }

        public void Feed(byte[] b, int n)
        {
            if ((total += n) > Most) throw new ModelException(ModelTrouble.TooLong, Settings.L("ChatGPT'nin cevabı çok uzun oldu.", "ChatGPT's answer got too long."));
            int from = 0;
            for (int i = 0; i < n && !Done; i++)
            {
                if (b[i] == '\n' && afterCr) { afterCr = false; from = i + 1; continue; }        // CR LF is one end of a line
                afterCr = b[i] == '\r'; if (b[i] != '\n' && b[i] != '\r') continue;
                line.Write(b, from, i - from); from = i + 1; Line(Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length)); line.SetLength(0);
            }
            if (from < n && !Done) line.Write(b, from, n - from);
            if (!Done && last != null) { string t = last; last = null; soFar(t); }     // once for each piece that arrived, not for each word in it
        }

        void Line(string l)
        {
            if (l.Length == 0) { if (!any) return; string d = data.ToString(); data.Clear(); any = false; Event(d); return; }
            if (l[0] == '\uFEFF') l = l.Substring(1); if (!l.StartsWith("data", StringComparison.Ordinal) || l.Length > 4 && l[4] != ':') return;      // comments, event names (they are in the data too), ids
            string v = l.Length > 5 ? l.Substring(l[5] == ' ' ? 6 : 5) : ""; if (any) data.Append('\n'); data.Append(v); any = true;
        }

        void Event(string d)
        {
            if (d == "[DONE]") return;
            Dictionary<string, object> e; try { e = ChatGptWire.Parse(d); } catch (FormatException) { throw ChatGptWire.Broken(new ChatGptFault("an event that is not JSON, request " + ChatGptWire.Safe(request))); }
            switch (ChatGptWire.Text(e, "type"))
            {
                case "response.output_item.added":
                    var item = ChatGptWire.Child(e, "item"); if (ChatGptWire.Text(item, "phase") == "commentary") asides.Add(Index(e)); break;      // said on the way, not the answer (guides/reasoning, phase)
                case "response.output_text.delta":
                    if (asides.Contains(Index(e))) return; text.Append(ChatGptWire.Text(e, "delta")); last = text.ToString(); break;
                case "response.refusal.delta": refusal.Append(ChatGptWire.Text(e, "delta")); break;
                case "response.completed":
                    if (text.Length == 0) { text.Append(Said(ChatGptWire.Child(e, "response"))); last = text.ToString(); }
                    if (text.ToString().Trim().Length == 0) throw new ModelException(refusal.Length > 0 ? ModelTrouble.Refused : ModelTrouble.Other, refusal.Length > 0 ? Settings.L("ChatGPT bu isteği yanıtlamak istemedi.", "ChatGPT did not want to answer this.") : Settings.L("ChatGPT boş bir cevap verdi. Bir daha sorar mısın?", "ChatGPT gave an empty answer. Please ask again."), 0, new ChatGptFault("completed without text, request " + ChatGptWire.Safe(request))) { OnlyThis = true };
                    Done = true; if (last != null) { string t = last; last = null; soFar(t); } break;
                case "response.incomplete":
                    string why = ChatGptWire.Text(ChatGptWire.Child(ChatGptWire.Child(e, "response"), "incomplete_details"), "reason"); var fault = new ChatGptFault("incomplete: " + ChatGptWire.Safe(why) + ", request " + ChatGptWire.Safe(request));
                    if (why == "content_filter") throw new ModelException(ModelTrouble.Refused, Settings.L("ChatGPT bu isteği yanıtlamak istemedi.", "ChatGPT did not want to answer this."), 0, fault) { OnlyThis = true };
                    throw new ModelException(why == "max_output_tokens" ? ModelTrouble.TooLong : ModelTrouble.Other, Settings.L("ChatGPT cevabı yarıda bıraktı. Daha kısa bir istekle yeniden dene.", "ChatGPT stopped in the middle of the answer. Try again with a shorter request."), 0, fault);
                case "response.failed": throw ChatGptWire.Trouble(Failed(ChatGptWire.Child(ChatGptWire.Child(e, "response"), "error")), false);
                case "error": var inner = ChatGptWire.Child(e, "error"); throw ChatGptWire.Trouble(Failed(inner.Count > 0 ? inner : e), false);
            }
        }
        static string Index(Dictionary<string, object> e) { long n; return ChatGptWire.Number(e, "output_index", out n) ? n.ToString(CultureInfo.InvariantCulture) : ""; }
        /// <summary>An error inside the stream has no HTTP status; the code decides then.</summary>
        ChatGptReply Failed(Dictionary<string, object> error) { return new ChatGptReply { Status = 0, Error = error, Request = request }; }
        static string Said(Dictionary<string, object> response)
        {
            object o; response.TryGetValue("output", out o); var b = new StringBuilder();
            foreach (var item in ChatGptWire.Items(o)) if (ChatGptWire.Text(item, "type") == "message" && ChatGptWire.Text(item, "phase") != "commentary") { object c; item.TryGetValue("content", out c); foreach (var p in ChatGptWire.Items(c)) if (ChatGptWire.Text(p, "type") == "output_text") b.Append(ChatGptWire.Text(p, "text")); }
            return b.ToString();
        }
        /// <summary>The server has nothing more to say. "Treat inference as successful only after receiving response.completed."</summary>
        public void End() { if (Done) return; if (any || line.Length > 0) { byte[] b = { (byte)'\n', (byte)'\n' }; afterCr = false; Feed(b, 2); } if (!Done) throw ChatGptWire.Broken(new ChatGptFault("the stream ended without response.completed, request " + ChatGptWire.Safe(request))); }
    }

    /// <summary>What went wrong, for errors.log: numbers and codes, never the words of the server, which may repeat what the user said.</summary>
    sealed class ChatGptFault : Exception
    {
        public int Status, WaitMs; public string Code = "", Param = ""; public bool MayRetry;
        public ChatGptFault(string what) : base(what) { }
    }

    sealed class ChatGptReply
    {
        public int Status, RetryAfterMs; public string Body = "", Request = ""; public bool NoRetry; public long? Date; public Dictionary<string, object> Error;
        /// <summary>Empty when it is not JSON.</summary>
        public Dictionary<string, object> Json() { try { return ChatGptWire.Parse(Body); } catch (FormatException) { return new Dictionary<string, object>(); } }
        /// <summary>{"error":{"code":..}} of the API, {"error":"code"} of OAuth, or neither, as with {"detail":..}.</summary>
        Dictionary<string, object> Inner { get { if (Error != null) return Error; Dictionary<string, object> o = Json(), e = ChatGptWire.Child(o, "error"); return e.Count > 0 ? e : new Dictionary<string, object> { { "code", ChatGptWire.Text(o, "error").Length > 0 ? ChatGptWire.Text(o, "error") : ChatGptWire.Text(o, "code") } }; } }
        public string Code { get { return ChatGptWire.Text(Inner, "code"); } }
        public ChatGptFault Fault()
        {
            var e = Inner; string code = ChatGptWire.Safe(ChatGptWire.Text(e, "code")), param = ChatGptWire.Safe(ChatGptWire.Text(e, "param")), shape = Error != null ? "event" : Json().Count == 0 ? "no JSON" : string.Join(",", Json().Keys.Take(5).Select(ChatGptWire.Safe));
            return new ChatGptFault("HTTP " + Status.ToString(CultureInfo.InvariantCulture) + ", code " + code + ", param " + param + ", body: " + shape + ", request " + ChatGptWire.Safe(Request)) { Status = Status, Code = code, Param = param, MayRetry = !NoRetry, WaitMs = RetryAfterMs };
        }
    }

    /// <summary>The way to OpenAI: HttpWebRequest, because Abort ends a request at once in every state and a finished one leaves its connection open for the next.</summary>
    static class ChatGptWire
    {
        static readonly string agent = "Suzul/" + typeof(ChatGptWire).Assembly.GetName().Version.ToString(2) + " (Windows; free local app)"; const int BodyLimit = 4 * 1024 * 1024;
        static readonly Dictionary<string, int> lastUse = new Dictionary<string, int>();

        /// <summary>The connection was not used for some time, so it is worth to open it before it is needed.</summary>
        public static bool Cold(string address) { int t; lock (lastUse) return !lastUse.TryGetValue(new Uri(address).Authority, out t) || Environment.TickCount - t > 40000; }
        static void Used(Uri u) { lock (lastUse) lastUse[u.Authority] = Environment.TickCount; }

        public static HttpWebRequest New(string method, string address, string token, int timeoutMs)
        {
            var u = new Uri(address); IPAddress ip; bool here = u.Host == "localhost" || IPAddress.TryParse(u.Host.Trim('[', ']'), out ip) && IPAddress.IsLoopback(ip);
            if (u.Scheme != "https" && !(u.Scheme == "http" && here)) throw new InvalidOperationException("Only https is allowed here.");       // a token must never travel in the open
            var r = (HttpWebRequest)WebRequest.Create(u); r.Method = method; r.AllowAutoRedirect = false; r.UserAgent = agent; r.Timeout = timeoutMs; r.ReadWriteTimeout = timeoutMs; r.KeepAlive = true; r.Pipelined = false; r.Accept = "application/json";
            r.Proxy = here ? null : proxy;
            r.ServicePoint.Expect100Continue = false; r.ServicePoint.UseNagleAlgorithm = false; if (r.ServicePoint.ConnectionLimit < 8) r.ServicePoint.ConnectionLimit = 8; r.ServicePoint.MaxIdleTime = 300000;
            if (token != null) r.Headers[HttpRequestHeader.Authorization] = "Bearer " + token; return r;
        }
        static readonly IWebProxy proxy = WebRequest.GetSystemWebProxy();
        static ChatGptWire()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288;       // and 1.3; without this line a program built by csc still offers TLS 1.0
            proxy.Credentials = CredentialCache.DefaultNetworkCredentials;                                          // the proxy of Windows, with the sign-in of Windows where a company wants it
        }

        public static ChatGptReply Form(string address, int timeoutMs, CancellationToken cancel, params string[] fields)
        {
            var b = new StringBuilder(); for (int i = 0; i < fields.Length; i += 2) b.Append(i == 0 ? "" : "&").Append(fields[i]).Append('=').Append(Uri.EscapeDataString(fields[i + 1]));
            return Simple(delegate { HttpWebRequest r = New("POST", address, null, timeoutMs); r.ContentType = "application/x-www-form-urlencoded"; return r; }, Encoding.ASCII.GetBytes(b.ToString()), cancel);
        }
        public static ChatGptReply Read(string address, string token, int timeoutMs, CancellationToken cancel) { return Simple(delegate { return New("GET", address, token, timeoutMs); }, null, cancel); }
        static ChatGptReply Simple(Func<HttpWebRequest> make, byte[] body, CancellationToken cancel)
        {
            return Run<ChatGptReply>(make, cancel, delegate(HttpWebRequest r, Action<ChatGptReply> done, Func<bool> gone) { using (HttpWebResponse a = Answer(r, body)) try { done(Whole(a)); } catch (Exception e) { if (!(e is IOException || e is WebException)) throw; throw Broken(e); } });
        }

        /// <summary>The work goes on a thread of its own and the caller leaves at once when it is cancelled, even while Windows still looks for the proxy or the address. done gives the result before the connection is tidied up.</summary>
        public static T Run<T>(Func<HttpWebRequest> make, CancellationToken cancel, Action<HttpWebRequest, Action<T>, Func<bool>> work)
        {
            cancel.ThrowIfCancellationRequested(); HttpWebRequest r = null; T result = default(T); ExceptionDispatchInfo fault = null; bool finished = false, left = false; var ready = new ManualResetEventSlim();
            new Thread((ThreadStart)delegate
            {
                try { HttpWebRequest x = make(); Interlocked.Exchange(ref r, x); if (!Volatile.Read(ref left)) work(x, delegate(T t) { result = t; finished = true; ready.Set(); }, delegate { return Volatile.Read(ref left); }); }
                catch (Exception e) { if (!finished) fault = ExceptionDispatchInfo.Capture(e); else ErrorLog.Write("chatgpt", e); if (r != null) r.Abort(); }
                finally { ready.Set(); }
            }) { IsBackground = true, Name = "Suzul ChatGPT" }.Start();
            try { ready.Wait(cancel); }
            catch (OperationCanceledException) { Volatile.Write(ref left, true); Thread.MemoryBarrier(); HttpWebRequest open = Volatile.Read(ref r); if (open != null) ThreadPool.QueueUserWorkItem(delegate { open.Abort(); }); throw; }
            if (fault != null) { cancel.ThrowIfCancellationRequested(); fault.Throw(); }
            return result;
        }

        /// <summary>Every answer of a server, also a refusal. No answer at all becomes a ModelException. A connection that the server had closed while it was idle is opened again, once.</summary>
        public static HttpWebResponse Answer(HttpWebRequest r, byte[] body)
        {
            try
            {
                if (body != null) { r.ContentLength = body.Length; using (Stream s = r.GetRequestStream()) s.Write(body, 0, body.Length); }
                var a = (HttpWebResponse)r.GetResponse(); Used(r.RequestUri); return a;
            }
            catch (WebException e)
            {
                var a = e.Response as HttpWebResponse; if (a != null) { Used(r.RequestUri); return a; }
                throw NoAnswer(e);
            }
            catch (IOException e) { throw Broken(e); }
        }

        static ModelException NoAnswer(WebException e)
        {
            switch (e.Status)
            {
                case WebExceptionStatus.NameResolutionFailure: case WebExceptionStatus.ConnectFailure: case WebExceptionStatus.ProxyNameResolutionFailure:
                    return new ModelException(ModelTrouble.Offline, Settings.L("ChatGPT'ye ulaşılamıyor. İnternet bağlantına bakar mısın?", "ChatGPT cannot be reached. Please check your internet connection."), 0, e);
                case WebExceptionStatus.TrustFailure: case WebExceptionStatus.SecureChannelFailure:
                    return new ModelException(ModelTrouble.Offline, Settings.L("ChatGPT'ye güvenli bir bağlantı kurulamadı, bu yüzden hiçbir şey gönderilmedi.", "No secure connection to ChatGPT was possible, so nothing was sent."), 0, e);
                case WebExceptionStatus.Timeout: return new ModelException(ModelTrouble.Busy, Settings.L("ChatGPT zamanında cevap vermedi. Birazdan yeniden dene.", "ChatGPT did not answer in time. Try again in a moment."), 2000, e);
                default: return Broken(e);
            }
        }
        /// <summary>Not repeated here: the server may have taken the question already, and it would count twice.</summary>
        public static ModelException Broken(Exception why) { return new ModelException(ModelTrouble.Offline, Settings.L("ChatGPT ile bağlantı yarıda koptu. Bir daha dener misin?", "The connection to ChatGPT broke off. Please try again."), 1000, why); }

        public static ChatGptReply Whole(HttpWebResponse a)
        {
            var all = new MemoryStream(); var part = new byte[16384]; int n;
            using (Stream s = a.GetResponseStream()) while ((n = s.Read(part, 0, part.Length)) > 0) { all.Write(part, 0, n); if (all.Length > BodyLimit) break; }
            var r = new ChatGptReply { Status = (int)a.StatusCode, Body = Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length), Request = a.Headers["x-request-id"] ?? "", NoRetry = a.Headers["x-should-retry"] == "false" }; DateTime d; double ms;
            if (DateTime.TryParse(a.Headers["Date"], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d)) r.Date = ChatGptSignIn.Unix(d);
            // guides/error-codes: Retry-After-Ms first, then Retry-After in seconds or as a date.
            string after = a.Headers["Retry-After"];
            if (double.TryParse(a.Headers["Retry-After-Ms"], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out ms) || double.TryParse(after, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out ms) && (ms *= 1000) >= 0) r.RetryAfterMs = (int)Math.Min(ms, 86400000);
            else if (after != null && DateTime.TryParse(after, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d)) r.RetryAfterMs = (int)Math.Max(0, Math.Min((d - DateTime.UtcNow).TotalMilliseconds, 86400000));
            return r;
        }

        /// <summary>After the last event only the end of the body is missing. Read it, so that the connection can be used again.</summary>
        public static void Drain(HttpWebRequest r, Stream s)
        {
            try { s.ReadTimeout = 2000; var part = new byte[4096]; for (int i = 0; i < 64; i++) if (s.Read(part, 0, part.Length) <= 0) return; } catch (IOException) { } catch (WebException) { }       // the answer is there already
            r.Abort();
        }

        /// <summary>The errors of errors-and-recovery and guides/error-codes in words for the user. signIn: an answer of the sign-in service.</summary>
        public static ModelException Trouble(ChatGptReply r, bool signIn)
        {
            ChatGptFault f = r.Fault(); int later = r.NoRetry ? 0 : r.RetryAfterMs > 0 ? r.RetryAfterMs : 1000; string c = r.Code;
            string busy = Settings.L("ChatGPT şu an çok meşgul. Birazdan yeniden dene.", "ChatGPT is very busy right now. Try again in a moment.");
            switch (c)
            {
                case "subscription_sharing_usage_limit_exceeded": case "credit_balance_exhausted": case "insufficient_quota": case "organization_spend_limit_exceeded": case "project_spend_limit_exceeded": case "organization_usage_limit_exceeded":
                    return new ModelException(ModelTrouble.Limit, Settings.L("ChatGPT kullanım sınırına ulaştın. ChatGPT ayarlarındaki Kullanım sayfasından bakabilirsin.", "You have reached a ChatGPT usage limit. You can see it on the Usage page of your ChatGPT settings."), 0, f);
                case "subscription_sharing_user_not_eligible": return new ModelException(ModelTrouble.Refused, Settings.L("Bu ChatGPT hesabında ya da çalışma alanında plan Süzül ile kullanılamıyor.", "The plan of this ChatGPT account or workspace cannot be used with Süzül."), 0, f);
                case "chatpass_v2_scope_not_authorized": case "chatpass_v2_invalid_authorization_context": case "subscription_sharing_route_not_supported":
                    return new ModelException(ModelTrouble.Refused, Settings.L("ChatGPT, Süzül'ün planını kullanmasına şu an izin vermiyor.", "ChatGPT does not let Süzül use your plan right now."), 0, f);
                case "subscription_sharing_usage_unavailable": case "subscription_sharing_user_unavailable": case "server_is_overloaded": case "slow_down": case "rate_limit_exceeded": case "server_error":
                    return new ModelException(ModelTrouble.Busy, busy, later, f);
                case "model_not_found": return new ModelException(ModelTrouble.NoModel, NoModelText, 0, f);
                case "context_length_exceeded": return new ModelException(ModelTrouble.TooLong, TooLongText, 0, f);
                case "invalid_prompt": return new ModelException(ModelTrouble.Refused, Settings.L("ChatGPT bu isteği yanıtlamak istemedi.", "ChatGPT did not want to answer this."), 0, f) { OnlyThis = true };
                case "subscription_sharing_unsupported_capability": if (f.Param == "model") return new ModelException(ModelTrouble.NoModel, NoModelText, 0, f); break;
                case "subscription_sharing_invalid_user": return new ModelException(ModelTrouble.SignIn, SignInText, 0, f);
            }
            if (signIn && r.Status == 400) return new ModelException(ModelTrouble.SignIn, Settings.L("ChatGPT girişi kabul etmedi. Yeniden giriş yapmayı dener misin?", "ChatGPT did not accept the sign-in. Please sign in once more."), 0, f);
            switch (r.Status)
            {
                case 401: return new ModelException(ModelTrouble.SignIn, SignInText, 0, f);
                case 403: return new ModelException(ModelTrouble.Refused, Settings.L("ChatGPT buna izin vermedi. Ülken, hesabın ya da çalışma alanın için kapalı olabilir.", "ChatGPT did not allow this. It may be closed for your country, account or workspace."), 0, f);
                case 404: return new ModelException(ModelTrouble.Other, Odd, 0, f);
                case 413: return new ModelException(ModelTrouble.TooLong, TooLongText, 0, f);
                case 429: return new ModelException(ModelTrouble.Busy, busy, later, f);
            }
            return r.Status >= 500 ? new ModelException(ModelTrouble.Busy, busy, later, f) : new ModelException(ModelTrouble.Other, Odd, 0, f);
        }
        static string NoModelText { get { return Settings.L("Seçtiğin ChatGPT modeli bu hesapta kullanılamıyor. Ayarlardan başka bir model seç.", "The chosen ChatGPT model is not available for this account. Choose another one in the settings."); } }
        static string TooLongText { get { return Settings.L("Bu istek ChatGPT için çok uzun oldu.", "This request is too long for ChatGPT."); } }
        static string SignInText { get { return Settings.L("ChatGPT girişin kabul edilmedi. Ayarlardan yeniden giriş yap.", "Your ChatGPT sign-in was not accepted. Sign in again in the settings."); } }
        static string Odd { get { return Settings.L("ChatGPT'den beklenmedik bir cevap geldi. Bir daha dener misin?", "ChatGPT gave an unexpected answer. Please try again."); } }

        // ---------------------------------------------------------------- reading JSON that may be anything

        /// <summary>Throws FormatException, without the text in it.</summary>
        public static Dictionary<string, object> Parse(string json)
        {
            object o; try { o = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json); } catch (ArgumentException) { throw new FormatException("not JSON"); } catch (InvalidOperationException) { throw new FormatException("not JSON"); }
            var d = o as Dictionary<string, object>; if (d == null) throw new FormatException("not a JSON object"); return d;
        }
        public static string Text(Dictionary<string, object> o, string name) { object v; return o.TryGetValue(name, out v) && v is string ? (string)v : ""; }
        public static Dictionary<string, object> Child(Dictionary<string, object> o, string name) { object v; return o.TryGetValue(name, out v) && v is Dictionary<string, object> ? (Dictionary<string, object>)v : new Dictionary<string, object>(); }
        public static IEnumerable<Dictionary<string, object>> Items(object list) { var a = list as object[]; return a == null ? new Dictionary<string, object>[0] : a.OfType<Dictionary<string, object>>(); }
        public static bool Number(Dictionary<string, object> o, string name, out long n)
        {
            object v; n = 0; if (!o.TryGetValue(name, out v) || !(v is int || v is long || v is decimal || v is double)) return false; double d = Convert.ToDouble(v, CultureInfo.InvariantCulture); if (!(Math.Abs(d) < 1e15)) return false; n = (long)d; return true;
        }
        /// <summary>A code of the server for the log: only plain letters, never more than a few.</summary>
        public static string Safe(string s) { if (string.IsNullOrEmpty(s)) return "-"; if (s.Length > 80) s = s.Substring(0, 80); return new string(s.Select(c => c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.' || c == '[' || c == ']') ? c : '?').ToArray()); }
    }
}
