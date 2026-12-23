// The shared way to the services that answer with a key, and to a model server on this PC. HttpWebRequest and not HttpClient: Abort ends it at once in
// every state, and a finished answer leaves its connection open for the next command.
// Events: html.spec.whatwg.org/multipage/server-sent-events.html (fields, comments, line ends). Ollama sends one JSON object per line instead.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Suzul
{
    internal enum FaultKind { Status, Offline, Proxy, Certificate, Clock, Timeout, Cut, Odd }

    /// <summary>What went wrong on the way or at the server. Body is for reading codes only: it is never shown, logged or put into Message.</summary>
    internal sealed class HttpFault : Exception
    {
        public readonly FaultKind Kind; public readonly int Status, RetryAfterMs; public readonly bool MayRetry; public readonly string Body, Code;
        public HttpFault(FaultKind kind, int status = 0, string body = "", int retryAfterMs = 0, bool mayRetry = false, string code = "", Exception cause = null)
            : base("model service: " + kind + (status > 0 ? " " + status.ToString(CultureInfo.InvariantCulture) : "") + (code.Length > 0 ? " " + Safe(code) : ""), cause)
        { Kind = kind; Status = status; Body = body ?? ""; Code = code; RetryAfterMs = retryAfterMs; MayRetry = mayRetry; }
        /// <summary>A code such as rate_limit_error may be logged; anything that does not look like one may not.</summary>
        static string Safe(string code) { return code.Length <= 60 && code.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.')) ? code : "?"; }
    }

    internal sealed class HttpCall
    {
        public string Method = "GET", Address = ""; public byte[] Body; public int FirstMs = 30000, QuietMs = 60000;      // until the answer begins, and between two parts of it
        /// <summary>One JSON object per line instead of events.</summary>
        public bool Lines;
        public readonly Dictionary<string, string> Headers = new Dictionary<string, string>();
    }

    internal static class Http
    {
        const int BodyLimit = 16 * 1024 * 1024, FaultLimit = 64 * 1024, KeepOpenMs = 300000, ColdMs = 40000;
        static readonly string agent = "Suzul/" + typeof(Http).Assembly.GetName().Version.ToString(2);
        static readonly Dictionary<string, int> used = new Dictionary<string, int>();
        static readonly ConditionalWeakTable<object, object> late = new ConditionalWeakTable<object, object>();      // requests whose certificate is not valid at the time of this PC
        static readonly IWebProxy proxy = WebRequest.GetSystemWebProxy();      // one for all: finding it can take seconds in some networks
        internal static int DrainMs = 2000;

        // TLS 1.2 and 1.3: a program built by csc would still offer TLS 1.0. There is no public setting for a single request.
        static Http() { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; proxy.Credentials = CredentialCache.DefaultNetworkCredentials; }      // some companies want the sign-in of Windows at the proxy

        /// <summary>The whole answer as text.</summary>
        public static string Read(HttpCall call, CancellationToken cancel)
        {
            string text = null; Run(call, cancel, delegate(HttpWebRequest r, HttpWebResponse a, Func<bool> gone, Action done)
            {
                bool whole; text = Text(a, BodyLimit, out whole); if (!whole) throw new HttpFault(FaultKind.Odd, code: "too_long"); done();
            }); return text;
        }

        /// <summary>Every event of the answer: its name and its data. take returns true with the last one, and the caller gets its result before the connection is tidied up.
        /// Nothing new is handed over after a cancel, but a call of take that has begun may still end.</summary>
        public static void Stream(HttpCall call, Func<string, string, bool> take, CancellationToken cancel)
        {
            Run(call, cancel, delegate(HttpWebRequest r, HttpWebResponse a, Func<bool> gone, Action done)
            {
                string type = (a.ContentType ?? "").ToLowerInvariant(); if (type.Contains("text/html")) throw new HttpFault(FaultKind.Odd, code: "web_page");      // a hotel sign-in page, a proxy
                if (type.StartsWith("application/json", StringComparison.Ordinal)) { bool whole; string all = Text(a, BodyLimit, out whole); if (gone()) return; if (take("", all)) { done(); return; } throw new HttpFault(FaultKind.Cut); }
                var events = new EventReader(call.Lines, delegate(string name, string data) { return gone() || take(name, data); });
                using (Stream s = a.GetResponseStream())
                {
                    s.ReadTimeout = call.QuietMs; var part = new byte[16384]; int n;
                    while ((n = s.Read(part, 0, part.Length)) > 0) if (events.Feed(part, n)) { if (gone()) return; done(); Drain(r, s, part); return; }
                    if (!events.End()) throw new HttpFault(FaultKind.Cut); done();
                }
            });
        }

        /// <summary>Opens the connection without a key and without asking anything, so that the next question finds it open. Never waits, never throws.</summary>
        public static void Warm(string address)
        {
            if (!Cold(address)) return; Touch(new Uri(address));
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { Read(new HttpCall { Address = address, FirstMs = 10000, QuietMs = 5000 }, CancellationToken.None); }
                catch (HttpFault e) { if (e.Kind != FaultKind.Status) lock (used) used.Remove(new Uri(address).Authority); }      // "not found" is fine, the way is open; otherwise the question itself will tell the user
            });
        }
        static bool Cold(string address) { int t; lock (used) return !used.TryGetValue(new Uri(address).Authority, out t) || Environment.TickCount - t > ColdMs; }
        static void Touch(Uri u) { lock (used) used[u.Authority] = Environment.TickCount; }

        /// <summary>127.0.0.1, ::1 and localhost: the only places where http is allowed, and where no proxy is asked.</summary>
        public static bool IsHere(Uri u) { return u.Host == "127.0.0.1" || u.Host == "localhost" || u.Host == "[::1]"; }

        static HttpWebRequest New(HttpCall call)
        {
            var u = new Uri(call.Address); var r = (HttpWebRequest)WebRequest.Create(u); r.Method = call.Method; r.AllowAutoRedirect = false; r.UserAgent = agent; r.Timeout = call.FirstMs; r.ReadWriteTimeout = call.QuietMs; r.Accept = call.Body == null ? "application/json" : "text/event-stream, application/json, application/x-ndjson";
            r.Proxy = IsHere(u) ? null : proxy;
            ServicePoint way = r.ServicePoint; way.Expect100Continue = false; way.UseNagleAlgorithm = false; way.MaxIdleTime = KeepOpenMs; if (way.ConnectionLimit < 8) way.ConnectionLimit = 8;
            r.ServerCertificateValidationCallback = Trusted; foreach (var h in call.Headers) r.Headers[h.Key] = h.Value;
            if (call.Body != null) r.ContentType = "application/json"; return r;
        }

        static bool Trusted(object request, X509Certificate certificate, X509Chain chain, SslPolicyErrors errors)
        {
            if (errors == SslPolicyErrors.None) return true;
            if (chain != null && request != null && chain.ChainStatus.Any(s => s.Status == X509ChainStatusFlags.NotTimeValid)) { object o; if (!late.TryGetValue(request, out o)) late.Add(request, request); }
            return false;
        }

        /// <summary>On a thread of its own, so that the caller can leave at once, even while Windows still looks for the proxy or the address.</summary>
        static void Run(HttpCall call, CancellationToken cancel, Action<HttpWebRequest, HttpWebResponse, Func<bool>, Action> work)
        {
            var u = new Uri(call.Address); if (u.Scheme != "https" && !(u.Scheme == "http" && IsHere(u))) throw new InvalidOperationException("http is only allowed on this PC.");
            cancel.ThrowIfCancellationRequested(); HttpWebRequest r = null; Exception fault = null; bool finished = false, left = false; var ready = new ManualResetEventSlim();
            new Thread((ThreadStart)delegate
            {
                try { HttpWebRequest made = New(call); Interlocked.Exchange(ref r, made); if (Volatile.Read(ref left)) return; using (HttpWebResponse a = Answer(r, call)) work(r, a, delegate { return Volatile.Read(ref left); }, delegate { finished = true; ready.Set(); }); }
                catch (Exception e) { if (r != null) r.Abort(); if (!finished) fault = e is ModelException ? e : Explain(r, e); }      // after the last event only tidying up can fail
                finally { ready.Set(); }
            }) { IsBackground = true, Name = "Suzul model" }.Start();
            try { ready.Wait(cancel); } catch (OperationCanceledException) { Volatile.Write(ref left, true); Thread.MemoryBarrier(); HttpWebRequest open = Volatile.Read(ref r); if (open != null) ThreadPool.QueueUserWorkItem(delegate { open.Abort(); }); throw; }
            if (fault != null) { cancel.ThrowIfCancellationRequested(); throw fault; }
        }

        static HttpWebResponse Answer(HttpWebRequest r, HttpCall call)
        {
            if (call.Body != null) { r.ContentLength = call.Body.Length; using (Stream s = r.GetRequestStream()) s.Write(call.Body, 0, call.Body.Length); }
            HttpWebResponse a; try { a = (HttpWebResponse)r.GetResponse(); } catch (WebException e) { a = e.Response as HttpWebResponse; if (a == null) throw; }
            Touch(r.RequestUri); int status = (int)a.StatusCode; if (status >= 200 && status < 300) return a;
            using (a)
            {
                string body = ""; bool whole; if (status >= 400) try { body = Text(a, FaultLimit, out whole); } catch (IOException) { } catch (WebException) { }      // the status alone says enough
                if (status == 407) throw new HttpFault(FaultKind.Proxy, 407);
                throw new HttpFault(status < 400 ? FaultKind.Odd : FaultKind.Status, status, body, Wait(a.Headers), status >= 400 && a.Headers["x-should-retry"] != "false", CodeIn(body));      // a redirect is never followed: it would take the key along
            }
        }

        static Exception Explain(HttpWebRequest r, Exception e)
        {
            var known = e as HttpFault; if (known != null) return known; object o; bool clock = r != null && late.TryGetValue(r, out o); var w = e as WebException ?? e.InnerException as WebException;
            if (w == null) return e is IOException ? new HttpFault(FaultKind.Cut, mayRetry: true, cause: e) : (Exception)new InvalidOperationException("reading the answer of a model service", e);
            switch (w.Status)
            {
                case WebExceptionStatus.NameResolutionFailure: case WebExceptionStatus.ConnectFailure: return new HttpFault(FaultKind.Offline, cause: w);
                case WebExceptionStatus.ProxyNameResolutionFailure: case WebExceptionStatus.RequestProhibitedByProxy: return new HttpFault(FaultKind.Proxy, cause: w);
                case WebExceptionStatus.TrustFailure: case WebExceptionStatus.SecureChannelFailure: return new HttpFault(clock ? FaultKind.Clock : FaultKind.Certificate, cause: w);
                case WebExceptionStatus.Timeout: return new HttpFault(FaultKind.Timeout, cause: w);
                default: return new HttpFault(FaultKind.Cut, mayRetry: true, cause: w);
            }
        }

        static string Text(HttpWebResponse a, int limit, out bool whole)
        {
            var all = new MemoryStream(); var part = new byte[16384]; int n; whole = true;
            using (Stream s = a.GetResponseStream()) while ((n = s.Read(part, 0, part.Length)) > 0) { if (all.Length + n > limit) { whole = false; break; } all.Write(part, 0, n); }
            return Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length);
        }

        /// <summary>Only the end of the body is missing. When it comes the connection is used again.</summary>
        static void Drain(HttpWebRequest r, Stream s, byte[] part)
        {
            s.ReadTimeout = DrainMs; for (int i = 0; i < 64; i++) if (s.Read(part, 0, part.Length) <= 0) return;
            r.Abort();
        }

        /// <summary>Retry-After-Ms first, then Retry-After in seconds or as a date (developers.openai.com/api/docs/guides/rate-limits; the others send Retry-After).</summary>
        internal static int Wait(WebHeaderCollection h)
        {
            double n; DateTime d; const NumberStyles plain = NumberStyles.AllowDecimalPoint; string after = h["Retry-After"]; const int day = 86400000;
            if (double.TryParse(h["Retry-After-Ms"], plain, CultureInfo.InvariantCulture, out n)) return (int)Math.Min(n, day);
            if (double.TryParse(after, plain, CultureInfo.InvariantCulture, out n)) return (int)Math.Min(n * 1000, day);
            if (after != null && DateTime.TryParse(after, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d)) return (int)Math.Max(0, Math.Min((d - DateTime.UtcNow).TotalMilliseconds, day));
            return 0;
        }

        /// <summary>The machine-readable name of the error, the same places for all services: error.details.error_code, error.metadata.error_type, error.code, error.type, error.status.</summary>
        internal static string CodeIn(string body)
        {
            object e = Json.At(Json.Try(body), "error"); string s = Json.Text(e, "details", "error_code"); if (s.Length == 0) s = Json.Text(e, "metadata", "error_type");
            if (s.Length == 0) s = Json.Text(e, "code"); if (s.Length == 0) s = Json.Text(e, "type"); return s.Length > 0 ? s : Json.Text(e, "status");
        }
    }

    /// <summary>Cuts bytes that arrive in any pieces into events. Letters of several bytes and line ends may be cut in the middle.</summary>
    internal sealed class EventReader
    {
        const int Most = 8 * 1024 * 1024;
        readonly bool lines; readonly Func<string, string, bool> take; readonly Decoder decoder = new UTF8Encoding(false).GetDecoder(); readonly StringBuilder line = new StringBuilder(), data = new StringBuilder();
        char[] chars = new char[4096]; string name = ""; bool some, lf, first = true;
        public EventReader(bool lines, Func<string, string, bool> take) { this.lines = lines; this.take = take; }

        /// <summary>true: that was the last event.</summary>
        public bool Feed(byte[] bytes, int count)
        {
            int most = decoder.GetCharCount(bytes, 0, count); if (chars.Length < most) chars = new char[most]; int n = decoder.GetChars(bytes, 0, count, chars, 0), from = 0;
            if (n > 0 && first) { first = false; if (chars[0] == '\uFEFF') from = 1; }
            for (int i = from; i < n; i++)
            {
                char c = chars[i]; if (lf) { lf = false; if (c == '\n') { from = i + 1; continue; } }      // the second half of \r\n
                if (c != '\n' && c != '\r') continue;
                line.Append(chars, from, i - from); from = i + 1; lf = c == '\r'; string whole = line.ToString(); line.Clear(); if (Line(whole)) return true;
            }
            line.Append(chars, from, n - from); if (line.Length + data.Length > Most) throw new HttpFault(FaultKind.Odd, code: "too_long"); return false;
        }

        /// <summary>The body has ended. Some servers forget the empty line after the last event.</summary>
        public bool End() { string rest = line.ToString(); line.Clear(); return rest.Length > 0 && Line(rest) || !lines && Line(""); }

        bool Line(string s)
        {
            if (lines) return s.Trim().Length > 0 && take("", s);
            if (s.Length == 0) { if (!some) { name = ""; return false; } string n = name, d = data.ToString(); name = ""; data.Clear(); some = false; return take(n, d); }
            if (s[0] == ':') return false; int colon = s.IndexOf(':'); string field = colon < 0 ? s : s.Substring(0, colon), value = colon < 0 ? "" : s.Substring(colon + (colon + 1 < s.Length && s[colon + 1] == ' ' ? 2 : 1));
            if (field == "event") name = value; else if (field == "data") { if (some) data.Append('\n'); data.Append(value); some = true; }
            return false;
        }
    }

    /// <summary>Reads JSON that may be anything, without ever failing on a missing or odd field.</summary>
    internal static class Json
    {
        /// <summary>null when it is not JSON.</summary>
        public static object Try(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(text); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; }
        }
        public static byte[] Bytes(object value) { return new UTF8Encoding(false).GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(value)); }
        /// <summary>Of("model", "x", "stream", true): an object with these fields, in this order.</summary>
        public static Dictionary<string, object> Of(params object[] fields) { var d = new Dictionary<string, object>(); for (int i = 0; i < fields.Length; i += 2) d[(string)fields[i]] = fields[i + 1]; return d; }
        public static object At(object from, params string[] path)
        {
            foreach (string p in path) { var d = from as Dictionary<string, object>; if (d == null || !d.TryGetValue(p, out from)) return null; }
            return from;
        }
        public static string Text(object from, params string[] path) { return At(from, path) as string ?? ""; }
        public static bool Yes(object from, params string[] path) { return At(from, path) is bool && (bool)At(from, path); }
        public static double Number(object from, params string[] path) { object o = At(from, path); return o is int || o is long || o is decimal || o is double ? Convert.ToDouble(o, CultureInfo.InvariantCulture) : 0; }
        public static object[] List(object from, params string[] path) { return At(from, path) as object[] ?? new object[0]; }
        public static bool Holds(object from, string word, params string[] path) { return List(from, path).Any(x => word.Equals(x as string, StringComparison.Ordinal)); }
    }
}
