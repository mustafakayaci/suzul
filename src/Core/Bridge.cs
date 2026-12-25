// The door for Claude: a small HTTP server that only this computer and this user can use.
// Port and key are new at every start and are written to bridge.json, which only the current user may read.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Suzul
{
    public sealed class Bridge : IDisposable
    {
        const int BodyLimit = 64 * 1024, MaxCalls = 32, MaxWaitMs = 600000;

        /// <summary>A request whose caller waits for a long time; the watcher notices when it hangs up.</summary>
        sealed class LongCall { public IPEndPoint Caller; public readonly CancellationTokenSource Gone = new CancellationTokenSource(); }

        readonly Assistant assistant; readonly Action show;
        readonly List<LongCall> waiting = new List<LongCall>();
        readonly SemaphoreSlim places = new SemaphoreSlim(MaxCalls);
        readonly byte[] token; readonly string tokenText;
        HttpListener listener; Timer watcher; string file; volatile bool closing; int running;

        public int Port { get; private set; }
        internal string Token { get { return tokenText; } }

        /// <summary>show: brings Süzül's window up when Claude or a second start asks for it; may be null.</summary>
        public Bridge(Assistant assistant, Action show)
        {
            this.assistant = assistant; this.show = show;
            var b = new byte[32]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b);
            tokenText = BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); token = Encoding.ASCII.GetBytes(tokenText);
        }

        public void Start()
        {
            for (int tries = 0; ; tries++)
            {
                int port = FreePort(); var l = new HttpListener();
                string at = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + "/";
#if MAC
                Door.At(l, at);
#else
                l.Prefixes.Add(at);
#endif
                l.IgnoreWriteExceptions = false;
                try { l.Start(); }
                catch (HttpListenerException) { l.Close(); if (tries >= 20) throw; continue; }   // someone took the port in between
#if MAC
                l.TimeoutManager.DrainEntityBody = TimeSpan.FromSeconds(10);       // the listener of .NET outside Windows has only this one and throws at the others
#else
                l.TimeoutManager.EntityBody = l.TimeoutManager.DrainEntityBody = l.TimeoutManager.HeaderWait = TimeSpan.FromSeconds(10);
#endif
                listener = l; Port = port; break;
            }
            WriteFile();
            watcher = new Timer(delegate { Watch(); }, null, Timeout.Infinite, Timeout.Infinite);
            new Thread(Accept) { IsBackground = true, Name = "Suzul bridge" }.Start();
        }

        static int FreePort()
        {
            var t = new TcpListener(IPAddress.Loopback, 0); t.Start();
            try { return ((IPEndPoint)t.LocalEndpoint).Port; } finally { t.Stop(); }
        }

        /// <summary>The file is created with its final access list, so the key is never readable by others, not even for a moment.</summary>
        void WriteFile()
        {
            file = Path.Combine(Settings.Home, "bridge.json");
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
#if !MAC
            var access = new FileSecurity(); access.SetAccessRuleProtection(true, false);
            using (var me = WindowsIdentity.GetCurrent())
            {
                access.SetOwner(me.User);
                access.AddAccessRule(new FileSystemAccessRule(me.User, FileSystemRights.FullControl, AccessControlType.Allow));
            }
#endif
            // Process ids are used again, so after a crash only the start time tells whether this file is still ours.
            int pid; long started; using (var p = System.Diagnostics.Process.GetCurrentProcess()) { pid = p.Id; started = p.StartTime.ToFileTimeUtc(); }
            byte[] text = new UTF8Encoding(false).GetBytes("{\"port\":" + Port.ToString(CultureInfo.InvariantCulture) + ",\"token\":\"" + tokenText + "\",\"pid\":" + pid.ToString(CultureInfo.InvariantCulture) + ",\"started\":" + started.ToString(CultureInfo.InvariantCulture) + "}");
            try
            {
#if MAC
                var o = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, Share = FileShare.None }; if (!OperatingSystem.IsWindows()) o.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                using (var f = new FileStream(temp, o)) f.Write(text, 0, text.Length);
#else
                using (var f = new FileStream(temp, FileMode.CreateNew, FileSystemRights.WriteData | FileSystemRights.AppendData | FileSystemRights.Synchronize, FileShare.None, 4096, FileOptions.None, access)) f.Write(text, 0, text.Length);
#endif
                if (File.Exists(file)) File.Delete(file);
                File.Move(temp, file);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        void Accept()
        {
            while (!closing)
            {
                HttpListenerContext c;
                try { c = listener.GetContext(); }
                catch (Exception e)
                {
                    if (closing) return;
                    if (e is HttpListenerException && listener.IsListening) continue;            // one broken connection
                    ErrorLog.Write("bridge", e); return;
                }
                if (!places.Wait(0)) { try { Send(c, 503, "too many calls"); } catch (Exception e) { if (!IsHangUp(e)) ErrorLog.Write("bridge", e); c.Response.Abort(); } continue; }
                Interlocked.Increment(ref running);
                try { new Thread(Handle) { IsBackground = true, Name = "Suzul bridge call" }.Start(c); }
                catch (OutOfMemoryException e) { ErrorLog.Write("bridge", e); c.Response.Abort(); places.Release(); Interlocked.Decrement(ref running); }
            }
        }

        void Handle(object state)
        {
            var c = (HttpListenerContext)state;
            try { Answer(c); }
            catch (OperationCanceledException) { c.Response.Abort(); }
            catch (Exception e)
            {
                if (!IsHangUp(e)) { ErrorLog.Write("bridge", e); try { Send(c, 500, "ERROR: " + e.Message); } catch (Exception x) { if (!IsHangUp(x)) ErrorLog.Write("bridge", x); } }
                c.Response.Abort();
            }
            finally { places.Release(); Interlocked.Decrement(ref running); }
        }
        static bool IsHangUp(Exception e) { return e is HttpListenerException || e is IOException || e is ObjectDisposedException || (e is InvalidOperationException && e.TargetSite != null && e.TargetSite.DeclaringType == typeof(HttpListenerResponse)); }

        void Answer(HttpListenerContext c)
        {
            HttpListenerRequest q = c.Request;
            if (!Allowed(q)) { Send(c, 403, "forbidden"); return; }
            string path = q.Url.AbsolutePath; bool reads = path == "/status" || path == "/look";
            if (q.HttpMethod != "POST" && !(reads && q.HttpMethod == "GET")) { Send(c, 405, "use POST"); return; }
            string body; if (!Body(q, out body)) { Send(c, 413, "too long, the limit is 64 KB"); return; }
            string brain = q.Headers["X-Suzul-Brain"] ?? ""; if (brain.Length > 100) brain = brain.Substring(0, 100);
            switch (path)
            {
                case "/wait": Long(c, delegate(CancellationToken t) { return q.QueryString["wake"] == "1" ? assistant.WakeFor(brain, WaitMs(q), t) : assistant.WaitFor(brain, WaitMs(q), t); }); break;
                case "/rest": Long(c, delegate(CancellationToken t) { return assistant.RestFor(brain, t); }); break;
                case "/plan": Long(c, delegate(CancellationToken t) { return assistant.RunFor(brain, body, WaitMs(q), t); }); break;
                case "/look":
                    BrainPicture p = assistant.LookFor(brain);
                    if (p == null) { Send(c, 409, "NO COMMAND: the screen can only be seen while a command is open."); return; }
                    c.Response.AddHeader("X-Suzul-Width", p.Width.ToString(CultureInfo.InvariantCulture)); c.Response.AddHeader("X-Suzul-Height", p.Height.ToString(CultureInfo.InvariantCulture));
                    Send(c, 200, "image/jpeg", p.Jpeg); break;
                case "/status":
                    Send(c, 200, "application/json", new UTF8Encoding(false).GetBytes(new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "app", "Süzül" }, { "busy", assistant.Busy }, { "brain", assistant.BrainConnected }, { "resting", assistant.Resting }, { "last", assistant.LastStatus } }))); break;
                case "/submit":
                    if (body.Trim().Length == 0) { Send(c, 400, "no words"); return; }
                    assistant.Submit(body, InputSource.Test); Send(c, 200, "OK"); break;
                case "/show": if (show != null) show(); Send(c, 200, "OK"); break;
                default: Send(c, 404, "unknown path"); break;
            }
        }

        /// <summary>Browsers always send Origin or Sec-Fetch-Site from pages, and a rebound DNS name shows up in Host.</summary>
        bool Allowed(HttpListenerRequest q)
        {
            if (!q.IsLocal || q.Headers["Origin"] != null || q.Headers["Sec-Fetch-Site"] != null || q.Headers["Referer"] != null) return false;
            string host = q.UserHostName ?? ""; int colon = host.LastIndexOf(':'); if (colon > 0) host = host.Substring(0, colon);
            if (host != "127.0.0.1" && !host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return false;
            return SameKey(q.Headers["X-Suzul-Token"]);
        }

        /// <summary>Takes the same time however much of the key is right.</summary>
        bool SameKey(string given)
        {
            byte[] g = Encoding.UTF8.GetBytes(given ?? ""); int diff = g.Length ^ token.Length;
            for (int i = 0; i < token.Length; i++) diff |= token[i] ^ (g.Length == 0 ? 0 : g[i % g.Length]);
            return diff == 0;
        }

        static bool Body(HttpListenerRequest q, out string text)
        {
            text = ""; if (!q.HasEntityBody) return true;
            if (q.ContentLength64 > BodyLimit) return false;
            var all = new MemoryStream(); var part = new byte[8192]; int n;
            using (Stream s = q.InputStream)
                while ((n = s.Read(part, 0, part.Length)) > 0) { all.Write(part, 0, n); if (all.Length > BodyLimit) return false; }
            text = Encoding.UTF8.GetString(all.GetBuffer(), 0, (int)all.Length).TrimStart('\uFEFF'); return true;
        }

        static int WaitMs(HttpListenerRequest q)
        {
            int ms; return int.TryParse(q.QueryString["ms"], NumberStyles.None, CultureInfo.InvariantCulture, out ms) ? Math.Min(ms, MaxWaitMs) : 100000;
        }

        void Long(HttpListenerContext c, Func<CancellationToken, BrainAnswer> work)
        {
            var call = new LongCall { Caller = c.Request.RemoteEndPoint };
            lock (waiting) { waiting.Add(call); if (waiting.Count == 1) watcher.Change(1000, 1000); }
            try
            {
                BrainAnswer a = work(call.Gone.Token);
                // Writing to a caller that has just gone can look like success, so ask Windows first.
                if (a.Delivery != 0 && !Alive(new[] { call })[0]) { assistant.GiveBack(a.Delivery); c.Response.Abort(); return; }
                if (a.Text.EndsWith(Assistant.NoCommand, StringComparison.Ordinal) && assistant.RestDue) c.Response.AddHeader("X-Suzul-Rest", "1");
                try { Send(c, 200, a.Text + "\n"); }
                catch (Exception) { assistant.GiveBack(a.Delivery); throw; }
            }
            finally { lock (waiting) { waiting.Remove(call); if (waiting.Count == 0 && !closing) watcher.Change(Timeout.Infinite, Timeout.Infinite); } }
        }

        /// <summary>Once a second while someone waits: HttpListener does not tell when a caller hangs up, the connection table does.</summary>
        void Watch()
        {
            LongCall[] calls; lock (waiting) calls = waiting.ToArray(); if (calls.Length == 0) return;
            try { bool[] alive = Alive(calls); for (int i = 0; i < calls.Length; i++) if (!alive[i]) calls[i].Gone.Cancel(); }
            catch (Exception e) { ErrorLog.Write("bridge watcher", e); }
        }

#if MAC
        bool[] Alive(LongCall[] calls)
        {
            var open = new HashSet<int>(); foreach (var c in System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpConnections()) if (c.LocalEndPoint.Port == Port && c.State == System.Net.NetworkInformation.TcpState.Established) open.Add(c.RemoteEndPoint.Port);
            return calls.Select(x => x.Caller == null || open.Contains(x.Caller.Port)).ToArray();
        }
#else
        bool[] Alive(LongCall[] calls)
        {
            byte[] table = ConnectionTable(); if (table == null) return calls.Select(x => true).ToArray();
            // Rows of five numbers: state, local address, local port, remote address, remote port (ports with swapped bytes).
            var open = new HashSet<int>(); int rows = BitConverter.ToInt32(table, 0);
            for (int i = 0, at = 4; i < rows && at + 20 <= table.Length; i++, at += 20)
                if (table[at] == Established && ((table[at + 8] << 8) | table[at + 9]) == Port) open.Add((table[at + 16] << 8) | table[at + 17]);
            return calls.Select(x => x.Caller == null || open.Contains(x.Caller.Port)).ToArray();
        }

        const int Established = 5, BufferTooSmall = 122;
        [DllImport("iphlpapi.dll")] static extern int GetTcpTable(byte[] table, ref int size, bool sorted);

        /// <summary>Null when Windows does not give it; then every caller counts as present. Read directly: .NET's own call is several times slower and runs before every command.</summary>
        static byte[] ConnectionTable()
        {
            int size = 64 * 1024, code = BufferTooSmall; byte[] b = null;
            for (int i = 0; i < 6 && code == BufferTooSmall; i++) { size += 4096; b = new byte[size]; code = GetTcpTable(b, ref size, false); }   // the table may grow between two calls
            if (code == 0) return b;
            ErrorLog.Write("connection table", new Win32Exception(code)); return null;
        }
#endif

        static void Send(HttpListenerContext c, int code, string text) { Send(c, code, "text/plain; charset=utf-8", new UTF8Encoding(false).GetBytes(text)); }
        static void Send(HttpListenerContext c, int code, string type, byte[] body)
        {
            HttpListenerResponse r = c.Response; r.StatusCode = code; r.ContentType = type; r.AddHeader("Cache-Control", "no-store"); r.AddHeader("X-Content-Type-Options", "nosniff");
            r.ContentLength64 = body.Length; r.OutputStream.Write(body, 0, body.Length); r.Close();
        }

        /// <summary>Close the assistant first: its waiting calls then get their last answer before the door shuts.</summary>
        public void Dispose()
        {
            if (closing) return; closing = true;
            try { RemoveFile(); } catch (IOException e) { ErrorLog.Write("bridge file", e); } catch (UnauthorizedAccessException e) { ErrorLog.Write("bridge file", e); }
            for (int i = 0; i < 50 && Volatile.Read(ref running) > 0; i++) Thread.Sleep(10);
            if (watcher != null) watcher.Dispose();
            lock (waiting) foreach (LongCall w in waiting) w.Gone.Cancel();
            if (listener != null) listener.Close();
        }

        void RemoveFile()
        {
            // A newer Süzül may already have written its own file.
            if (file != null && File.Exists(file) && File.ReadAllText(file).Contains(tokenText)) File.Delete(file);
        }
    }
}
