// The web classes of .NET Framework that the shared code uses, on the client of today's .NET. The two things that code relies on are kept:
// Abort ends a request at once in every state, and a finished answer leaves its connection open for the next one.
// They stand in the namespace of Süzül, so they come before the old ones of the same name that .NET still has.
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Threading;
using System.Threading.Tasks;

namespace Suzul
{
    /// <summary>The address of a listener, without the question that .NET asks for each: what is the name of this Mac? macOS takes that for a search in the local network and asks the user to allow it.</summary>
    static class Door
    {
        static readonly System.Reflection.FieldInfo addresses = typeof(HttpListener).GetField("_uriPrefixes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        public static void At(HttpListener l, string address) { var all = addresses == null ? null : addresses.GetValue(l) as System.Collections.IDictionary; if (all == null) l.Prefixes.Add(address); else all.Add(address, address); }
    }

    static class ServicePointManager { public static SecurityProtocolType SecurityProtocol; }
    sealed class ServicePoint { public bool Expect100Continue, UseNagleAlgorithm; public int MaxIdleTime, ConnectionLimit = 8; }

    sealed class WebException : InvalidOperationException
    {
        public readonly WebExceptionStatus Status; public readonly WebResponse Response;
        public WebException(string message, WebExceptionStatus status) : this(message, null, status, null) { }
        public WebException(string message, Exception inner, WebExceptionStatus status, WebResponse response) : base(message, inner) { Status = status; Response = response; }
    }

    abstract class WebRequest
    {
        public static WebRequest Create(string address) { return Create(new Uri(address)); }
        public static WebRequest Create(Uri address) { return new HttpWebRequest(address); }
        public static IWebProxy GetSystemWebProxy() { return HttpClient.DefaultProxy; }
        public abstract WebResponse GetResponse();
    }

    abstract class WebResponse : IDisposable { public WebHeaderCollection Headers = new WebHeaderCollection(); public abstract void Close(); public void Dispose() { Close(); } }

    sealed class HttpWebRequest : WebRequest
    {
        public string Method = "GET", UserAgent = "", Accept = "", ContentType; public bool AllowAutoRedirect = true, KeepAlive = true, Pipelined, SendChunked, AllowWriteStreamBuffering = true; public int Timeout = 100000, ReadWriteTimeout = 300000; public long ContentLength = -1;
        public IWebProxy Proxy = HttpClient.DefaultProxy; public DecompressionMethods AutomaticDecompression; public RemoteCertificateValidationCallback ServerCertificateValidationCallback; public CookieContainer CookieContainer;
        public readonly WebHeaderCollection Headers = new WebHeaderCollection(); public readonly ServicePoint ServicePoint = new ServicePoint(); public readonly Uri RequestUri;
        MemoryStream body; readonly CancellationTokenSource end = new CancellationTokenSource(); internal CancellationToken Ended { get { return end.Token; } }
        internal HttpWebRequest(Uri u) { RequestUri = u; }
        public Stream GetRequestStream() { return new Kept(body = new MemoryStream()); }
        public void Abort() { try { end.Cancel(); } catch (ObjectDisposedException) { } }
        sealed class Kept : Stream      // stays readable after it was closed
        {
            readonly MemoryStream m; public Kept(MemoryStream m) { this.m = m; } public override bool CanRead { get { return false; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return true; } } public override long Length { get { return m.Length; } } public override long Position { get { return m.Position; } set { throw new NotSupportedException(); } }
            public override void Flush() { } public override int Read(byte[] b, int o, int n) { throw new NotSupportedException(); } public override long Seek(long o, SeekOrigin s) { throw new NotSupportedException(); } public override void SetLength(long v) { throw new NotSupportedException(); } public override void Write(byte[] b, int o, int n) { m.Write(b, o, n); }
        }

        // ---- one client with the proxy of the system and one without; both keep their connections for five minutes
        static readonly ConcurrentDictionary<string, HttpWebRequest> newest = new ConcurrentDictionary<string, HttpWebRequest>(StringComparer.OrdinalIgnoreCase);      // whose question a certificate belongs to
        static HttpMessageInvoker Make(IWebProxy proxy)
        {
            var h = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = proxy != null, Proxy = proxy, MaxConnectionsPerServer = 16, PooledConnectionIdleTimeout = TimeSpan.FromMinutes(5), AutomaticDecompression = DecompressionMethods.None, ConnectTimeout = TimeSpan.FromSeconds(30) };
            h.SslOptions.RemoteCertificateValidationCallback = delegate(object sender, System.Security.Cryptography.X509Certificates.X509Certificate c, System.Security.Cryptography.X509Certificates.X509Chain chain, SslPolicyErrors errors)
            {
                if (errors == SslPolicyErrors.None) return true; HttpWebRequest r; var s = sender as SslStream; if (s == null || !newest.TryGetValue(s.TargetHostName ?? "", out r) || r.ServerCertificateValidationCallback == null) return false; return r.ServerCertificateValidationCallback(r, c, chain, errors);
            };
            return new HttpMessageInvoker(h);
        }
        static readonly Lazy<HttpMessageInvoker> straight = new Lazy<HttpMessageInvoker>(delegate { return Make(null); }), usual = new Lazy<HttpMessageInvoker>(delegate { return Make(HttpClient.DefaultProxy); });

        public override WebResponse GetResponse()
        {
            var m = new HttpRequestMessage(new HttpMethod(Method), RequestUri); if (UserAgent.Length > 0) m.Headers.TryAddWithoutValidation("User-Agent", UserAgent); if (Accept.Length > 0) m.Headers.TryAddWithoutValidation("Accept", Accept); if (!KeepAlive) m.Headers.ConnectionClose = true;
            foreach (string k in Headers.AllKeys) m.Headers.TryAddWithoutValidation(k, Headers[k]); if (body != null) { m.Content = new ByteArrayContent(body.GetBuffer(), 0, (int)body.Length); if (ContentType != null) m.Content.Headers.TryAddWithoutValidation("Content-Type", ContentType); } else if (Method == "POST") m.Content = new ByteArrayContent(new byte[0]);
            newest[RequestUri.Host] = this; bool here = Proxy == null || Proxy.IsBypassed(RequestUri); HttpResponseMessage a; var late = new CancellationTokenSource(); if (Timeout > 0) late.CancelAfter(Timeout);
            using (late) using (var both = CancellationTokenSource.CreateLinkedTokenSource(end.Token, late.Token))
                try { a = Task.Run(() => (here ? straight : usual).Value.SendAsync(m, both.Token)).GetAwaiter().GetResult(); }
                catch (OperationCanceledException e) { throw new WebException(end.IsCancellationRequested ? "The request was aborted." : "The operation has timed out", e, end.IsCancellationRequested ? WebExceptionStatus.RequestCanceled : WebExceptionStatus.Timeout, null); }
                catch (HttpRequestException e) { throw new WebException(e.Message, e, Reason(e), null); }
            var r = new HttpWebResponse(this, a); int s = (int)a.StatusCode; if (s >= 400) throw new WebException("The remote server returned an error: (" + s + ").", null, WebExceptionStatus.ProtocolError, r); return r;
        }
        static WebExceptionStatus Reason(HttpRequestException e)
        {
            switch (e.HttpRequestError)
            {
                case HttpRequestError.NameResolutionError: return WebExceptionStatus.NameResolutionFailure; case HttpRequestError.ConnectionError: return WebExceptionStatus.ConnectFailure; case HttpRequestError.SecureConnectionError: return e.InnerException is System.Security.Authentication.AuthenticationException ? WebExceptionStatus.TrustFailure : WebExceptionStatus.SecureChannelFailure;
                case HttpRequestError.ProxyTunnelError: return WebExceptionStatus.RequestProhibitedByProxy; case HttpRequestError.InvalidResponse: return WebExceptionStatus.ServerProtocolViolation; case HttpRequestError.ResponseEnded: return WebExceptionStatus.ConnectionClosed; default: return e.InnerException is TimeoutException ? WebExceptionStatus.Timeout : WebExceptionStatus.ReceiveFailure;
            }
        }
    }

    sealed class HttpWebResponse : WebResponse
    {
        readonly HttpResponseMessage a; readonly HttpWebRequest r; Stream s; public HttpStatusCode StatusCode { get { return a.StatusCode; } } public string ContentType { get { return Headers["Content-Type"] ?? ""; } } public long ContentLength { get { return a.Content.Headers.ContentLength ?? -1; } }
        internal HttpWebResponse(HttpWebRequest r, HttpResponseMessage a)
        {
            this.r = r; this.a = a; foreach (var h in a.Headers) Add(h.Key, string.Join(", ", h.Value)); foreach (var h in a.Content.Headers) Add(h.Key, string.Join(", ", h.Value));
        }
        void Add(string k, string v) { try { Headers[k] = v; } catch (ArgumentException) { } }
        public Stream GetResponseStream() { return s ?? (s = new Timed(r, a.Content.ReadAsStream())); }
        public override void Close() { if (s != null) s.Dispose(); a.Dispose(); }

        /// <summary>Reading waits no longer than ReadTimeout, and ends when the request is aborted.</summary>
        sealed class Timed : Stream
        {
            readonly HttpWebRequest r; readonly Stream s; int most; public Timed(HttpWebRequest r, Stream s) { this.r = r; this.s = s; most = r.ReadWriteTimeout; }
            public override bool CanTimeout { get { return true; } } public override int ReadTimeout { get { return most; } set { most = value; } } public override bool CanRead { get { return true; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } } public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } } public override void Flush() { } public override long Seek(long o, SeekOrigin k) { throw new NotSupportedException(); } public override void SetLength(long v) { throw new NotSupportedException(); } public override void Write(byte[] b, int o, int n) { throw new NotSupportedException(); }
            public override int Read(byte[] b, int o, int n)
            {
                using (var late = new CancellationTokenSource()) using (var both = CancellationTokenSource.CreateLinkedTokenSource(r.Ended, late.Token))
                {
                    if (most > 0) late.CancelAfter(most); try { ValueTask<int> t = s.ReadAsync(b.AsMemory(o, n), both.Token); return t.IsCompletedSuccessfully ? t.Result : t.AsTask().GetAwaiter().GetResult(); }
                    catch (OperationCanceledException e) { throw new WebException(r.Ended.IsCancellationRequested ? "The request was aborted." : "The operation has timed out.", e, r.Ended.IsCancellationRequested ? WebExceptionStatus.RequestCanceled : WebExceptionStatus.Timeout, null); }
                    catch (HttpRequestException e) { throw new IOException(e.Message, e); }
                }
            }
            protected override void Dispose(bool all) { if (all) s.Dispose(); base.Dispose(all); }
        }
    }
}
