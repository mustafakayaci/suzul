// Runs the packaged whisper-server and sends it clips. Audio never leaves this computer.
// Ported from Opensky (MIT, github.com/saadkamal/opensky v0.9.9, app/whisper.js and app/local-services.js).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace Suzul
{
    /// <summary>
    /// One local server for as long as Süzül is open. It starts on first use, and a later request restarts it when it has stopped.
    /// Every method blocks and belongs on a worker thread, except Dispose and the properties.
    /// </summary>
    public sealed class WhisperServer : IDisposable
    {
        public const string BundledModel = "ggml-base-q5_1.bin";
#if MAC
        const string Engine = "whisper-server", CompatEngine = "whisper-server-compat";
#else
        const string Engine = "whisper-server.exe", CompatEngine = "whisper-server-compat.exe";
#endif
        const int IllegalInstruction = unchecked((int)0xC000001D);
        const int StartLimitMs = 60000, ClipLimitMs = 30000;

        readonly object gate = new object();
        readonly string modelFolder, modelName;
        readonly List<string> engines = new List<string>();
        readonly string problem;
        KillOnCloseJob job;
        Process child;
        string url;
        Task<string> starting;
        bool closed;

        public static string DefaultFolder { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "voice"); } }
        /// <summary>null when everything needed is there, else a message for the user.</summary>
        public string Problem { get { return problem; } }
        public bool Available { get { return problem == null; } }
        /// <summary>Process id of the running engine, or 0.</summary>
        public int ProcessId { get { lock (gate) return Alive() ? child.Id : 0; } }

        /// <param name="model">Full path of another model file, or empty for the bundled one.</param>
        public WhisperServer(string folder, string model)
        {
            foreach (string name in new[] { Engine, CompatEngine }) if (File.Exists(Path.Combine(folder, name))) engines.Add(Path.Combine(folder, name));
            string path;
            try { path = string.IsNullOrWhiteSpace(model) ? Path.Combine(folder, BundledModel) : Path.GetFullPath(Path.Combine(folder, model.Trim().Trim('"'))); }
            catch (ArgumentException) { path = null; }
            catch (NotSupportedException) { path = null; }
            if (engines.Count == 0 || (string.IsNullOrWhiteSpace(model) && !File.Exists(path)))
                problem = Settings.L("Sesin bir parçası eksik. Sesi kullanmak için Süzül'ü yeniden kur. Yazarak kullanmaya devam edebilirsin.",
                    "Part of the voice is missing. Install Süzül again to use it. You can still type.");
            else if (path == null || !File.Exists(path)) problem = Settings.L("Ayarlarda seçilen ses modeli bulunamadı: ", "The speech model chosen in Settings was not found: ") + model;
            else
            {
                // The engine opens the model by its relative name, because it can't open a full path with letters outside the
                // Windows code page, like some account names. A name of its own with such letters needs its short form.
                modelFolder = Path.GetDirectoryName(path); modelName = Path.GetFileName(path);
#if !MAC
                if (!Ascii(modelName)) { var s = new StringBuilder(1024); modelName = GetShortPathName(path, s, s.Capacity) > 0 ? Path.GetFileName(s.ToString()) : modelName; }
                if (!Ascii(modelName)) problem = Settings.L("Ses modelinin dosya adında yalnızca İngilizce harfler olmalı: ", "The speech model's file name may only have English letters: ") + modelName;
#endif
            }
        }
        static bool Ascii(string s) { foreach (char c in s) if (c > 126) return false; return true; }

        bool Alive() { return child != null && !child.HasExited; }

        /// <summary>Returns once a server has proved that it works.</summary>
        public void Start(CancellationToken cancel) { Address(cancel); }

        string Address(CancellationToken cancel)
        {
            if (problem != null) throw new VoiceException(problem);
            Task<string> t;
            lock (gate)
            {
                if (closed) throw Closing();
                if (url != null && Alive()) return url;
                if (starting == null) starting = Task.Factory.StartNew<string>(Launch, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                t = starting;
            }
            try { t.Wait(cancel); }
            catch (AggregateException e) { throw new VoiceException(e.InnerException.Message, false, e.InnerException); }
            return t.Result;
        }

        string Launch()
        {
            try
            {
                Exception failure = null;
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    int exit = 0;
                    try { return Open(engines[0], out exit); }
                    catch (TimeoutException e) { failure = e; break; } // it already had a full minute
                    catch (Exception e)
                    {
                        lock (gate) if (closed) throw;
                        failure = e;
                        // This PC can't run the faster build. Stay on the compatible one.
                        if (exit == IllegalInstruction && engines.Count > 1) engines.RemoveAt(0);
                    }
                }
                throw new VoiceException(Settings.L("Ses başlatılamadı. Yeniden dene ya da Süzül'ü kapatıp aç. Yazarak kullanmaya devam edebilirsin. (", "Voice couldn't start. Try again, or reopen Süzül. You can still type. (") + failure.Message + Settings.Close, false, failure);
            }
            finally { lock (gate) starting = null; }
        }

        string Open(string program, out int exit)
        {
            exit = 0;
            int port = FreePort();
            // Web pages can send requests to a local port, so the path is a secret.
            var secret = new byte[16]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(secret);
            string path = "/" + BitConverter.ToString(secret).Replace("-", "").ToLowerInvariant(), address = "http://127.0.0.1:" + port + path;
            var info = new ProcessStartInfo(program, "--host 127.0.0.1 --port " + port + " --request-path " + path + " --model \"" + modelName + "\"")
            {
                WorkingDirectory = modelFolder, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true,    // the server exits when this pipe closes, even if Süzül crashes
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            var p = new Process { StartInfo = info };
            lock (gate)
            {
                if (closed) { p.Dispose(); throw Closing(); }
                CloseChild();
                if (job == null) job = new KillOnCloseJob();
                try { p.Start(); } catch (Win32Exception) { p.Dispose(); throw; }
                child = p;
                job.Add(p);                      // second safety net next to the pipe
            }
            p.OutputDataReceived += Ignore; p.ErrorDataReceived += Ignore; // keep both pipes empty
            p.BeginOutputReadLine(); p.BeginErrorReadLine();
            try
            {
                Check(p, port, address);
                lock (gate) { if (closed || child != p) throw Closing(); url = address; }
                return address;
            }
            catch (Exception)
            {
                // A crash can break the connection before its exit code arrives. The code decides which build to try next.
                try { if (p.WaitForExit(500)) exit = p.ExitCode; } catch (InvalidOperationException) { }
                lock (gate) if (child == p) CloseChild();
                if (exit != 0) throw new VoiceException(Path.GetFileName(program) + ": 0x" + exit.ToString("X8"));
                throw;
            }
        }
        static void Ignore(object sender, DataReceivedEventArgs e) { }

        void Check(Process p, int port, string address)
        {
            var clock = Stopwatch.StartNew();
            for (; ; )
            {
                if (p.WaitForExit(20)) throw new VoiceException("whisper-server: 0x" + p.ExitCode.ToString("X8"));
                if (clock.ElapsedMilliseconds > StartLimitMs) throw new TimeoutException(Settings.L("60 saniyede hazır olmadı", "not ready after 60 seconds"));
                // Connecting to a port nobody listens on takes Windows a second or two, so look first.
                if (!Listening(port)) continue;
                try { if (Json(Send(address + "/health", null, null, 3000, CancellationToken.None), "status") == "ok") break; }
                catch (WebException) { }         // still loading the model
            }
            // Transcribe silence once. This finds an unsupported processor before anyone speaks.
            try { Infer(address, Pcm.Wave(new byte[Pcm.Rate * 2]), null, null, StartLimitMs, CancellationToken.None); }
            catch (WebException e) { if (e.Status == WebExceptionStatus.Timeout) throw new TimeoutException(e.Message, e); throw; }
        }

        /// <summary>The raw words for one clip. Throws VoiceException, or OperationCanceledException when cancelled.</summary>
        public string Transcribe(byte[] wave, string language, string hint, CancellationToken cancel)
        {
            string address = Address(cancel);    // the time limit of a clip begins when the server is ready
            try { return Infer(address, wave, language, hint, ClipLimitMs, cancel); }
            catch (WebException e)
            {
                cancel.ThrowIfCancellationRequested();
                if (e.Status == WebExceptionStatus.Timeout)
                    throw new VoiceException(Settings.L("Sesi yazıya çevirmek 30 saniyeden uzun sürdü. Daha kısa bir komut dene.", "Turning speech into text took more than 30 seconds. Try a shorter command."), true, e);
                if (e.Response != null) throw new VoiceException(Settings.L("Ses yazıya çevrilemedi. Yeniden dene.", "Speech recognition failed. Try again."), false, e);
                throw new VoiceException(Settings.L("Ses beklenmedik şekilde durdu. Yeniden dene.", "Voice stopped unexpectedly. Try again."), false, e);
            }
        }

        /// <summary>
        /// How much sound the engine looks at, in units of 20 ms; 0 is all 30 s. The one addition to what Opensky sends: Whisper
        /// otherwise pads every clip to 30 s, which makes a two-second command about three times slower on a PC without a fast
        /// graphics chip. A window much shorter than this, or one shorter than the clip, makes it repeat itself.
        /// </summary>
        public static int AudioContext(int waveBytes)
        {
            double seconds = (waveBytes - 44) / (Pcm.Rate * 2.0);
            return seconds <= 8 ? 512 : seconds <= 12.5 ? 768 : 0;
        }

        static string Infer(string address, byte[] wave, string language, string hint, int limitMs, CancellationToken cancel)
        {
            string boundary = "----suzul" + Guid.NewGuid().ToString("N");
            var body = new MemoryStream(wave.Length + 2048);
            Field(body, boundary, "response_format", "json");
            Field(body, boundary, "temperature", "0");
            Field(body, boundary, "translate", "false");
            if (language != null) Field(body, boundary, "language", language);
            int context = AudioContext(wave.Length);
            if (context > 0) Field(body, boundary, "audio_ctx", context.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(hint)) Field(body, boundary, "prompt", hint.Replace('\r', ' ').Replace('\n', ' '));
            Write(body, "--" + boundary + "\r\nContent-Disposition: form-data; name=\"file\"; filename=\"command.wav\"\r\nContent-Type: audio/wav\r\n\r\n");
            body.Write(wave, 0, wave.Length);
            Write(body, "\r\n--" + boundary + "--\r\n");
            string text = Json(Send(address + "/inference", body.ToArray(), "multipart/form-data; boundary=" + boundary, limitMs, cancel), "text");
            if (text == null) throw new VoiceException(Settings.L("Ses yazıya çevrilemedi. Yeniden dene.", "Speech recognition failed. Try again."));
            return text;
        }
        static void Field(Stream s, string boundary, string name, string value) { Write(s, "--" + boundary + "\r\nContent-Disposition: form-data; name=\"" + name + "\"\r\n\r\n" + value + "\r\n"); }
        static void Write(Stream s, string text) { byte[] b = Encoding.UTF8.GetBytes(text); s.Write(b, 0, b.Length); }

        static string Json(string text, string key)
        {
            try
            {
                var d = new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>; object v;
                return d != null && d.TryGetValue(key, out v) ? v as string : null;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        // Cancelling closes the connection, and the engine then drops the work at once.
        static string Send(string address, byte[] body, string contentType, int limitMs, CancellationToken cancel)
        {
            var r = (HttpWebRequest)WebRequest.Create(address);
            r.Proxy = null; r.AllowAutoRedirect = false; r.KeepAlive = false; r.Timeout = r.ReadWriteTimeout = limitMs;
            r.ServicePoint.Expect100Continue = false; r.ServicePoint.UseNagleAlgorithm = false; r.ServicePoint.ConnectionLimit = 16;
            using (cancel.Register(r.Abort))
            {
                try
                {
                    if (body != null)
                    {
                        r.Method = "POST"; r.ContentType = contentType; r.ContentLength = body.Length;
                        using (Stream s = r.GetRequestStream()) s.Write(body, 0, body.Length);
                    }
                    using (var response = (HttpWebResponse)r.GetResponse())
                    using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    {
                        if (response.StatusCode != HttpStatusCode.OK) throw new WebException("HTTP " + (int)response.StatusCode, WebExceptionStatus.ProtocolError);
                        return reader.ReadToEnd();
                    }
                }
                catch (WebException e) { if (e.Response != null) e.Response.Close(); cancel.ThrowIfCancellationRequested(); throw; }
                catch (IOException e) { cancel.ThrowIfCancellationRequested(); throw new WebException(e.Message, e, WebExceptionStatus.ReceiveFailure, null); }
            }
        }

        static int FreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            try { return ((IPEndPoint)l.LocalEndpoint).Port; } finally { l.Stop(); }
        }
        static bool Listening(int port)
        {
            foreach (IPEndPoint e in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()) if (e.Port == port) return true;
            return false;
        }

        static VoiceException Closing() { return new VoiceException(Settings.L("Süzül kapanıyor.", "Süzül is closing.")); }

        // Call inside the lock.
        void CloseChild()
        {
            var p = child; child = null; url = null;
            if (p == null) return;
            try { p.StandardInput.Close(); } catch (IOException) { } // already broken when the server died first
            try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (Win32Exception) { } // it is already ending
            p.Dispose();
        }

        public void Dispose()
        {
            lock (gate)
            {
                if (closed) return;
                closed = true; CloseChild();
                if (job != null) job.Dispose();
            }
        }

#if MAC
        /// <summary>Ends what is in it when it is closed. After a crash of Süzül the program notices by itself that its pipe is gone.</summary>
        internal sealed class KillOnCloseJob : IDisposable
        {
            readonly List<Process> all = new List<Process>(); public KillOnCloseJob(int most = 0) { } public void Add(Process p) { lock (all) all.Add(p); }
            public void Dispose() { lock (all) { foreach (Process p in all) try { if (!p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (Win32Exception) { } all.Clear(); } }
        }
#else
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern int GetShortPathName(string path, StringBuilder result, int size);

        /// <summary>Windows ends every process in it when Süzül ends in any way.</summary>
        internal sealed class KillOnCloseJob : SafeHandleZeroOrMinusOneIsInvalid
        {
            /// <summary>most: so many processes may live in it at once; with 1 the program in it can start no other one. 0: any number.</summary>
            public KillOnCloseJob(int most = 0) : base(true)
            {
                SetHandle(CreateJobObject(IntPtr.Zero, null));
                var limits = new ExtendedLimits(); limits.Basic.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                if (most > 0) { limits.Basic.LimitFlags |= 8 | 0x400; limits.Basic.ActiveProcesses = most; } // ..ACTIVE_PROCESS, and no box of Windows when it crashes
                if (IsInvalid || !SetInformationJobObject(this, 9, ref limits, Marshal.SizeOf(limits))) throw new Win32Exception();
            }
            public void Add(Process p) { if (!AssignProcessToJobObject(this, p.Handle) && !p.HasExited) throw new Win32Exception(); }
            protected override bool ReleaseHandle() { return CloseHandle(handle); }

            [StructLayout(LayoutKind.Sequential)]
            struct BasicLimits { public long ProcessTime, JobTime; public int LimitFlags; public UIntPtr MinWorkingSet, MaxWorkingSet; public int ActiveProcesses; public UIntPtr Affinity; public int Priority, Scheduling; }
            [StructLayout(LayoutKind.Sequential)]
            struct IoCounters { public ulong A, B, C, D, E, F; }
            [StructLayout(LayoutKind.Sequential)]
            struct ExtendedLimits { public BasicLimits Basic; public IoCounters Io; public UIntPtr ProcessMemory, JobMemory, PeakProcess, PeakJob; }
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateJobObject(IntPtr security, string name);
            [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(KillOnCloseJob job, int kind, ref ExtendedLimits limits, int size);
            [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(KillOnCloseJob job, IntPtr process);
            [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        }
#endif
    }
}
