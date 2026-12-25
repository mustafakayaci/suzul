// The connection to the running Süzül: finds it, starts it when allowed, sends one request.
// A plain socket instead of HttpWebRequest: this program starts anew for every step of Claude, and that saves about 0.1 s each time.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Suzul.Cli
{
    class BridgeException : Exception { public BridgeException(string m) : base(m) { } }

    /// <summary>Süzül is not there, or it went away during the call.</summary>
    sealed class NotRunningException : BridgeException { public NotRunningException(string m) : base(m) { } }

    sealed class Door { public int Port, Pid; public string Token; }

    sealed class Reply
    {
        public int Code; public byte[] Body = new byte[0]; public readonly Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string Text { get { return Encoding.UTF8.GetString(Body); } }
        public string Header(string name) { string v; return Headers.TryGetValue(name, out v) ? v : ""; }
    }

    /// <summary>Lets another thread end a request by closing its socket.</summary>
    sealed class Hangup
    {
        readonly object gate = new object(); Socket socket; bool done;
        public bool Done { get { lock (gate) return done; } }
        public void Attach(Socket s) { lock (gate) { socket = s; if (done) s.Close(); } }
        public void Now() { lock (gate) { done = true; if (socket != null) socket.Close(); } }
    }

    static class Link
    {
        public const string NoCommand = "NO COMMAND YET", StillRunning = "STILL RUNNING";
        const string Gone = "CLOSED: Süzül is not running. Stop.";

        /// <summary>Tells Süzül which Claude is calling, so a second one can take over cleanly. The MCP server sets its own name.</summary>
        public static string Brain = Environment.GetEnvironmentVariable("CLAUDE_CODE_SESSION_ID") ?? "";

        // The same rule as Settings.Home in Süzül.
        public static string Home
        {
            get
            {
                string h = Environment.GetEnvironmentVariable("SUZUL_HOME"), here = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrEmpty(h)) return h;
                return File.Exists(Path.Combine(here, "portable.txt")) ? Path.Combine(here, "data") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".suzul");
            }
        }

        /// <summary>The running Süzül. Starts it when it is not running and mayStart is true.</summary>
        public static Door Find(bool mayStart)
        {
            Door d = Read(); if (d != null) return d;
#if MAC
            const string Name = "Suzul", Own = "suzul-cli";
#else
            const string Name = "Suzul.exe", Own = "suzul-cli.exe";
#endif
            string app = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Name);
            if (!mayStart || Environment.GetEnvironmentVariable("SUZUL_NO_START") == "1") throw new NotRunningException(Gone);
            if (!File.Exists(app)) throw new NotRunningException("CLOSED: Süzül is not running and " + Name + " was not found beside " + Own + ". Stop.");
            // Through the shell, so that it does not inherit our standard output and keep the pipe to Claude open.
#if MAC
            string bundle = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('/'); for (int i = 0; i < 2; i++) bundle = Path.GetDirectoryName(bundle) ?? "";       // Süzül.app/Contents/MacOS
            using (Process.Start(new ProcessStartInfo("/usr/bin/open") { ArgumentList = { "-g", bundle.EndsWith(".app", StringComparison.Ordinal) ? bundle : app, "--args", "--background" }, UseShellExecute = false })) { }
#else
            using (Process.Start(new ProcessStartInfo(app, "--background") { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(app) })) { }
#endif
            for (var clock = Stopwatch.StartNew(); clock.ElapsedMilliseconds < 20000; Thread.Sleep(50)) if ((d = Read()) != null) return d;
            throw new NotRunningException("CLOSED: Süzül was started but did not get ready within 20 s. Stop.");
        }

        /// <summary>The running Süzül, null when there is none.</summary>
        public static Door Current() { return Read(); }
        /// <summary>For Post: the answer may take for ever.</summary>
        public const int Endless = -1;

        static Door Read()
        {
            string file = Path.Combine(Home, "bridge.json"), t;
            try { t = File.ReadAllText(file, Encoding.UTF8); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (IOException) { return null; }                       // being replaced right now
            var d = new Door { Token = Field(t, "token") };
            if (!int.TryParse(Field(t, "port"), NumberStyles.None, CultureInfo.InvariantCulture, out d.Port) || !int.TryParse(Field(t, "pid"), NumberStyles.None, CultureInfo.InvariantCulture, out d.Pid) || d.Token.Length == 0) return null;
            // Left behind by a Süzül that was ended by force? Asking a dead port would take two seconds, and its process id may belong to another program by now.
            try { using (var p = Process.GetProcessById(d.Pid)) return p.StartTime.ToFileTimeUtc().ToString(CultureInfo.InvariantCulture) == Field(t, "started") ? d : null; }
            catch (ArgumentException) { return null; }                 // no such process
            catch (InvalidOperationException) { return null; }         // it has just ended
            catch (Win32Exception) { return null; }                    // closed to us, so not the user's Süzül
        }

        /// <summary>Süzül writes this file itself in one fixed form; a JSON reader would cost 50 ms at every start.</summary>
        static string Field(string json, string name)
        {
            int i = json.IndexOf("\"" + name + "\":", StringComparison.Ordinal); if (i < 0) return "";
            i += name.Length + 3; int end = json.IndexOfAny(new[] { ',', '}' }, i); return end < 0 ? "" : json.Substring(i, end - i).Trim(' ', '"');
        }

        /// <summary>One request. seconds: how long the answer may be held back; a running plan may add to that.</summary>
        public static Reply Post(Door d, string path, string body, int seconds, Hangup hangup)
        {
            byte[] b = new UTF8Encoding(false).GetBytes(body);
            foreach (char c in Brain) if (c < 33 || c > 126) { Brain = ""; break; }
            byte[] head = Encoding.ASCII.GetBytes("POST " + path + " HTTP/1.1\r\nHost: 127.0.0.1:" + d.Port.ToString(CultureInfo.InvariantCulture) + "\r\nX-Suzul-Token: " + d.Token + "\r\n" + (Brain.Length > 0 ? "X-Suzul-Brain: " + Brain + "\r\n" : "") +
                "Content-Type: text/plain; charset=utf-8\r\nContent-Length: " + b.Length.ToString(CultureInfo.InvariantCulture) + "\r\nConnection: close\r\n\r\n");
            var all = new byte[head.Length + b.Length]; Buffer.BlockCopy(head, 0, all, 0, head.Length); Buffer.BlockCopy(b, 0, all, head.Length, b.Length);
            var answer = new MemoryStream(); bool sent = false;
            using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true, ReceiveTimeout = seconds == Endless ? 0 : (seconds + 900) * 1000 })
            {
                if (hangup != null) hangup.Attach(s);
                try
                {
                    s.Connect(new IPEndPoint(IPAddress.Loopback, d.Port));
                    for (int n = 0; n < all.Length;) n += s.Send(all, n, all.Length - n, SocketFlags.None);
                    sent = true; var part = new byte[16384]; int got;
                    while ((got = s.Receive(part)) > 0) answer.Write(part, 0, got);
                }
                catch (SocketException e)
                {
                    if (hangup != null && hangup.Done) throw new OperationCanceledException();
                    if (e.SocketErrorCode == SocketError.TimedOut && sent) throw new BridgeException("Süzül did not answer in time.");
                    if (answer.Length == 0) throw new NotRunningException(Gone);
                }
                catch (ObjectDisposedException) { throw new OperationCanceledException(); }
            }
            if (hangup != null && hangup.Done) throw new OperationCanceledException();
            return Parse(answer.ToArray());
        }

        static Reply Parse(byte[] a)
        {
            if (a.Length == 0) throw new NotRunningException(Gone);
            int end = -1; for (int i = 0; i + 3 < a.Length; i++) if (a[i] == 13 && a[i + 1] == 10 && a[i + 2] == 13 && a[i + 3] == 10) { end = i; break; }
            if (end < 0) throw new BridgeException("Süzül's answer was cut off.");
            string[] lines = Encoding.ASCII.GetString(a, 0, end).Split(new[] { "\r\n" }, StringSplitOptions.None); string[] first = lines[0].Split(' ');
            var r = new Reply(); if (first.Length < 2 || !int.TryParse(first[1], out r.Code)) throw new BridgeException("Süzül's answer could not be read.");
            for (int i = 1; i < lines.Length; i++) { int c = lines[i].IndexOf(':'); if (c > 0) r.Headers[lines[i].Substring(0, c)] = lines[i].Substring(c + 1).Trim(); }
            int have = a.Length - end - 4, want; if (!int.TryParse(r.Header("Content-Length"), out want)) want = have;
            if (have < want) throw new BridgeException("Süzül's answer was cut off.");
            r.Body = new byte[want]; Buffer.BlockCopy(a, end + 4, r.Body, 0, want); return r;
        }
    }
}
