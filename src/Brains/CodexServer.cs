// OpenAI's Codex as a program without a window that answers questions: "codex app-server --stdio", one JSON message a line in both directions.
// learn.chatgpt.com/docs/app-server and the schema that codex-cli 0.178.0 writes about itself (codex app-server generate-json-schema --experimental). The idea to ask the plan
// this way comes from Opensky (app/codex.js). Codex can do a great deal more than answer; here all of it is off, and what asks for permission gets a no.
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Suzul
{
    /// <summary>Codex turned a request down, was silent, or ended. The message goes to errors.log, so it holds names and numbers only.</summary>
    sealed class CodexFault : Exception
    {
        public int Code; public bool Ended, Late;
        /// <summary>The words of Codex. Only to recognize something in them, never to show or to log.</summary>
        public string Said = "";
        public CodexFault(string what) : base(what) { }
    }

    sealed class CodexServer : IDisposable
    {
        const int Most = 64 * 1024 * 1024;
        readonly Stream to, from; readonly Action end; readonly object gate = new object(); readonly BlockingCollection<byte[]> mail = new BlockingCollection<byte[]>(); readonly Dictionary<int, Action<object, CodexFault>> waiting = new Dictionary<int, Action<object, CodexFault>>();
        int number; bool over; Func<string> complaint = delegate { return ""; }, exit = delegate { return ""; };
        /// <summary>News of Codex, in their order. On the thread that reads, so it must not wait there.</summary>
        public Action<string, Dictionary<string, object>> Heard = delegate { };
        /// <summary>Codex wanted to do something and was told no.</summary>
        public Action<string, Dictionary<string, object>> Refused = delegate { };
        /// <summary>It is gone, whoever ended it. Once.</summary>
        public Action Over = delegate { };
        public bool IsOver { get { lock (gate) return over; } }

        /// <summary>to: what Codex reads. from: what it writes. end: ends the program, on any thread, once.</summary>
        internal CodexServer(Stream to, Stream from, Action end)
        {
            this.to = to; this.from = from; this.end = end;
            new Thread(Write) { IsBackground = true, Name = "Suzul Codex out" }.Start(); new Thread(Read) { IsBackground = true, Name = "Suzul Codex in" }.Start();
        }

        // ---------------------------------------------------------------- the messages

        /// <summary>then: on the reading thread, exactly once, with the result or the fault.</summary>
        public void Begin(string method, object parameters, Action<object, CodexFault> then)
        {
            int id; lock (gate) { id = over ? 0 : ++number; if (id > 0) waiting[id] = then; } if (id == 0) { then(null, Gone(method)); return; }
            Send(new Dictionary<string, object> { { "id", id }, { "method", method }, { "params", parameters } });
        }
        public void Notify(string method, object parameters) { Send(new Dictionary<string, object> { { "method", method }, { "params", parameters } }); }

        /// <summary>Waits for the answer. Throws CodexFault or OperationCanceledException.</summary>
        public Dictionary<string, object> Ask(string method, object parameters, int ms, CancellationToken cancel)
        {
            object result = null; CodexFault bad = null; var ready = new ManualResetEventSlim(); Begin(method, parameters, delegate(object r, CodexFault f) { result = r; bad = f; ready.Set(); });
            if (!ready.Wait(ms, cancel)) throw new CodexFault(method + ": no answer in " + ms + " ms") { Late = true };
            if (bad != null) throw bad; return result as Dictionary<string, object> ?? new Dictionary<string, object>();
        }

        void Send(Dictionary<string, object> message)
        {
            byte[] b = new UTF8Encoding(false).GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(message) + "\n");      // the serializer writes a line end inside a text as \n, so one message is one line
            try { mail.Add(b); } catch (InvalidOperationException) { }      // it has ended meanwhile, and whoever waits hears that from Close
        }
        void Write() { try { foreach (byte[] b in mail.GetConsumingEnumerable()) { to.Write(b, 0, b.Length); to.Flush(); } to.Dispose(); } catch (IOException) { Close(); } catch (ObjectDisposedException) { Close(); } }

        void Read()
        {
            var line = new MemoryStream(); var part = new byte[65536];
            try
            {
                for (int n; (n = from.Read(part, 0, part.Length)) > 0; )
                {
                    int at = 0;
                    for (int i; (i = Array.IndexOf(part, (byte)'\n', at, n - at)) >= 0; at = i + 1) { line.Write(part, at, i - at); Take(line); line.SetLength(0); if (line.Capacity > 1 << 20) line.Capacity = 0; }
                    line.Write(part, at, n - at); if (line.Length > Most) { ErrorLog.Write("codex", new CodexFault("a line without an end")); break; }
                }
            }
            catch (IOException) { } catch (ObjectDisposedException) { }
            Close();
        }

        void Take(MemoryStream line)
        {
            if (line.Length < 2) return; Dictionary<string, object> m;
            try { m = ChatGptWire.Parse(Encoding.UTF8.GetString(line.GetBuffer(), 0, (int)line.Length).TrimStart('\uFEFF')); } catch (FormatException) { return; }      // not a message, so nothing of it is anybody's answer
            string method = ChatGptWire.Text(m, "method"); object id; m.TryGetValue("id", out id); Dictionary<string, object> p = ChatGptWire.Child(m, "params");
            try
            {
                if (method.Length > 0 && id != null) { Send(No(id, method)); Refused(method, p); return; }
                if (method.Length > 0) { Heard(method, p); return; }
                Action<object, CodexFault> then = null; if (id is int) lock (gate) if (waiting.TryGetValue((int)id, out then)) waiting.Remove((int)id); if (then == null) return;
                object result; if (m.TryGetValue("result", out result)) { then(result, null); return; }
                Dictionary<string, object> e = ChatGptWire.Child(m, "error"); long code; ChatGptWire.Number(e, "code", out code); then(null, new CodexFault("answered with error " + code) { Code = (int)code, Said = ChatGptWire.Text(e, "message") });
            }
            catch (Exception e) { ErrorLog.Write("codex", e); }      // one message that could not be used must not end the others
        }

        /// <summary>The answer to everything Codex wants from Süzül: to run something, to change a file, to use a tool, to ask the user. The words for a no are those of the schema; what is unknown here gets an error.</summary>
        static Dictionary<string, object> No(object id, string method)
        {
            Dictionary<string, object> no = null;
            switch (method)
            {
                case "item/commandExecution/requestApproval": case "item/fileChange/requestApproval": no = new Dictionary<string, object> { { "decision", "cancel" } }; break;
                case "execCommandApproval": case "applyPatchApproval": no = new Dictionary<string, object> { { "decision", "abort" } }; break;
                case "mcpServer/elicitation/request": no = new Dictionary<string, object> { { "action", "cancel" } }; break;
                case "item/tool/call": no = new Dictionary<string, object> { { "success", false }, { "contentItems", new object[0] } }; break;
            }
            return no != null ? new Dictionary<string, object> { { "id", id }, { "result", no } } : new Dictionary<string, object> { { "id", id }, { "error", new Dictionary<string, object> { { "code", -32601 }, { "message", "Not allowed here." } } } };
        }

        CodexFault Gone(string method) { return new CodexFault(method + ": Codex has ended") { Ended = true }; }
        void Close()
        {
            List<Action<object, CodexFault>> left; lock (gate) { if (over) return; over = true; left = waiting.Values.ToList(); waiting.Clear(); } mail.CompleteAdding();
            try { end(); } catch (Exception e) { ErrorLog.Write("codex", e); }
            foreach (var then in left) try { then(null, Gone("a request")); } catch (Exception e) { ErrorLog.Write("codex", e); }
            try { Over(); } catch (Exception e) { ErrorLog.Write("codex", e); }
        }
        public void Dispose() { Close(); }

        // ---------------------------------------------------------------- the program

        /// <summary>All that Codex could do besides answering, and what it would add to the question by itself. Only for this one start; the settings of the user's Codex stay as they are.</summary>
        static readonly string[] off = new[] { "notify=[]", "developer_instructions=\"\"", "project_doc_max_bytes=0", "include_environment_context=false", "include_permissions_instructions=false", "include_apps_instructions=false", "include_collaboration_mode_instructions=false",
            "skills.include_instructions=false", "skills.bundled.enabled=false", "agents.enabled=false", "memories.use_memories=false", "memories.generate_memories=false", "analytics.enabled=false", "otel.exporter=\"none\"", "otel.trace_exporter=\"none\"", "otel.metrics_exporter=\"none\"", "otel.log_user_prompt=false", "service_tier=\"default\"", "history.persistence=\"none\"", "check_for_update_on_startup=false" }
            .Concat(("shell_tool unified_exec apps plugins remote_plugin hooks memories multi_agent multi_agent_v2 view_image image_generation browser_use browser_use_external in_app_browser computer_use code_mode_host goals sleep_tool tool_suggest skill_mcp_dependency_install "
                + "auth_elicitation tool_call_mcp_elicitation shell_snapshot daemon_auto_start daemon_updates workspace_dependencies model_catalog_in_context unbounded_connection_retries").Split(' ').Select(f => "features." + f + "=false")).ToArray();
        /// <summary>What this version of Codex does not know. It refuses to start with an unknown name, so the name is left out from then on.</summary>
        static readonly HashSet<string> unknown = new HashSet<string>(); static int open;

        /// <summary>What Codex gets of the environment: where things are and the way to the network. No keys, whoever they belong to: with one of OpenAI it would work on the bill of the user.</summary>
        static readonly HashSet<string> needed = new HashSet<string>(("ALLUSERSPROFILE APPDATA COMPUTERNAME COMSPEC HOMEDRIVE HOMEPATH LOCALAPPDATA NUMBER_OF_PROCESSORS OS PATH PATHEXT PROCESSOR_ARCHITECTURE PROCESSOR_IDENTIFIER PROGRAMDATA PROGRAMFILES PROGRAMFILES(X86) PROGRAMW6432 SYSTEMDRIVE SYSTEMROOT TEMP TMP USERDOMAIN USERNAME USERPROFILE WINDIR "
            + "CODEX_HOME CODEX_CA_CERTIFICATE SSL_CERT_FILE SSL_CERT_DIR HTTP_PROXY HTTPS_PROXY ALL_PROXY NO_PROXY").Split(' '), StringComparer.OrdinalIgnoreCase);
        internal static bool Passes(string variable) { return needed.Contains(variable); }

        /// <summary>Starts the first program of the list that is really from OpenAI, and says hello. Throws ModelException, CodexFault or OperationCanceledException.</summary>
        public static CodexServer Start(List<string> places, CancellationToken cancel)
        {
            foreach (string program in places)
            {
                FileStream held; try { held = new FileStream(program, FileMode.Open, FileAccess.Read, FileShare.Read); } catch (IOException e) { ErrorLog.Write("codex", e); continue; } catch (UnauthorizedAccessException e) { ErrorLog.Write("codex", e); continue; }
                using (held)      // nobody can change the file between the look at its signature and the start
                {
                    string wrong = CodexProgram.Wrong(held, CodexProgram.OpenAi); if (wrong != null) { ErrorLog.Write("codex", new CodexFault("not started: " + wrong)); continue; }
                    string real; try { real = CodexProgram.Real(held); } catch (IOException e) { ErrorLog.Write("codex", e); continue; }
                    return Begin(real, cancel);
                }
            }
            throw new ModelException(ModelTrouble.Refused, places.Count == 0 ? Settings.L("Bilgisayarında OpenAI'nin Codex programı bulunamadı. Ayarlarda kurulum sayfası var.", "OpenAI's Codex program was not found on your PC. The settings show the page to install it.") : Settings.L("Bulduğum Codex programında OpenAI'nin geçerli imzası yok, bu yüzden çalıştırmadım. Codex'i OpenAI'nin sayfasından yeniden kur.", "The Codex program I found has no valid OpenAI signature, so I did not start it. Install Codex again from OpenAI's page."));
        }

        /// <summary>Starts it without a look at who made it; only Start and the tests may do that.</summary>
        internal static CodexServer Begin(string program, CancellationToken cancel)
        {
            for (int tries = 0; ; tries++)
            {
                cancel.ThrowIfCancellationRequested(); CodexServer s = Launch(program);
                try { s.Hello(cancel); return s; }
                catch (Exception e)
                {
                    s.Dispose(); var f = e as CodexFault; if (f == null || !f.Ended || tries > 40) throw;
                    string name = Regex.Match(s.complaint(), "unknown configuration field `([a-z0-9_.]+)`").Groups[1].Value; if (name.Length == 0 || !off.Any(x => x.StartsWith(name + "=", StringComparison.Ordinal))) throw new CodexFault("Codex ended at the start" + s.exit()) { Ended = true };
                    lock (unknown) if (!unknown.Add(name)) throw;
                }
            }
        }

        void Hello(CancellationToken cancel)
        {
            Ask("initialize", new Dictionary<string, object> { { "clientInfo", new Dictionary<string, object> { { "name", "suzul" }, { "title", "Süzül" }, { "version", typeof(CodexServer).Assembly.GetName().Version.ToString(3) } } }, { "capabilities", new Dictionary<string, object> { { "experimentalApi", true } } } }, 15000, cancel);
            Notify("initialized", new Dictionary<string, object>());
        }

        static CodexServer Launch(string program)
        {
            Tidy(true); string own = Path.Combine(Settings.Home, "codex", Guid.NewGuid().ToString("N")), room = Path.Combine(own, "empty"), state = Path.Combine(own, "state");
            // Codex keeps notes about its work in databases. Here they go into a folder that is deleted afterwards instead of between those of the user.
            string[] left; lock (unknown) left = off.Where(x => !unknown.Contains(x.Substring(0, x.IndexOf('=')))).ToArray();
            IEnumerable<string> all = new[] { "model_provider=\"openai\"", "web_search=\"disabled\"", "sqlite_home=" + Toml(state), "log_dir=" + Toml(state) }.Concat(left);
            var info = new ProcessStartInfo(program, "app-server --stdio " + string.Join(" ", all.Select(x => "-c " + Quote(x)))) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = room };
            info.EnvironmentVariables.Clear(); foreach (DictionaryEntry e in Environment.GetEnvironmentVariables()) if (Passes((string)e.Key)) info.EnvironmentVariables[(string)e.Key] = (string)e.Value;
            Suzul.WhisperServer.KillOnCloseJob job = null; Process p = null;      // it can start no other program, whatever the settings of the user's Codex or the model want, and it never outlives Süzül
            try { Directory.CreateDirectory(room); Directory.CreateDirectory(state); job = new Suzul.WhisperServer.KillOnCloseJob(1); NoMark(); p = Process.Start(info); job.Add(p); }
            catch (Exception e) { if (job != null) job.Dispose(); if (p != null) p.Dispose(); Delete(own); Interlocked.Decrement(ref open); if (e is Win32Exception) throw new ModelException(ModelTrouble.Refused, Settings.L("Codex programı başlatılamadı. Bir güvenlik programı engellemiş olabilir.", "The Codex program could not be started. A security program may have blocked it."), 0, e); throw; }
            var said = new StringBuilder(); var quiet = new ManualResetEventSlim(); var gone = new ManualResetEventSlim(); string code = ""; StreamReader errors = p.StandardError;      // taken now: p is given back as soon as it has ended, and its last words may still be on the way
            new Thread(delegate()
            {
                // Read, so that it never waits for us, and forgotten: it may hold what the user said. Only the first lines are kept, for the one complaint that Start understands.
                try { var b = new char[4096]; for (int n; (n = errors.Read(b, 0, b.Length)) > 0; ) lock (said) if (said.Length < 4096) said.Append(b, 0, n); } catch (IOException) { } finally { quiet.Set(); }
            }) { IsBackground = true, Name = "Suzul Codex errors" }.Start();
            Stream to = p.StandardInput.BaseStream;
            return new CodexServer(to, p.StandardOutput.BaseStream, delegate
            {
                // Its input ends, and it goes by itself within some ms. It may be writing down a renewed sign-in of the user just now, so it gets the time for that.
                new Thread(delegate() { try { try { to.Dispose(); } catch (IOException) { } p.WaitForExit(2000); job.Dispose(); if (p.WaitForExit(2000)) code = ", exit code 0x" + p.ExitCode.ToString("X"); gone.Set(); p.Dispose(); Delete(own); } catch (Exception e) { ErrorLog.Write("codex", e); } finally { Interlocked.Decrement(ref open); } }) { IsBackground = true, Name = "Suzul Codex end" }.Start();
            }) { complaint = delegate { quiet.Wait(1000); lock (said) return said.ToString(); }, exit = delegate { gone.Wait(1000); return code; } };
        }
        /// <summary>Where Windows is set to UTF-8 everywhere, Process.Start writes the mark of that encoding (EF BB BF) to the new program before anything else, and Codex cannot read its first message then.
        /// .NET Framework has no setting for it: it takes the encoding from this field of Console, which nothing else here uses.</summary>
        static void NoMark() { System.Reflection.FieldInfo f = typeof(Console).GetField("_inputEncoding", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static); if (f != null) f.SetValue(null, new UTF8Encoding(false)); }
        /// <summary>For the end of Süzül: waits until the programs are gone.</summary>
        public static void Settle(int ms) { for (var s = Stopwatch.StartNew(); Volatile.Read(ref open) > 0 && s.ElapsedMilliseconds < ms; ) Thread.Sleep(10); }

        static readonly object broom = new object();
        /// <summary>Deletes what is left of a start that ended together with the PC; parts of questions can be in there. begin: a new one starts, and its folder is safe from now on.</summary>
        public static void Tidy(bool begin = false) { string home = Path.Combine(Settings.Home, "codex"); lock (broom) { if (Volatile.Read(ref open) == 0 && Directory.Exists(home)) foreach (string d in Directory.GetDirectories(home)) Delete(d); if (begin) Interlocked.Increment(ref open); } }
        static void Delete(string folder) { for (int i = 0; ; i++) try { if (Directory.Exists(folder)) Directory.Delete(folder, true); return; } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; if (i == 20) { ErrorLog.Write("codex", e); return; } Thread.Sleep(50); } }

        internal static string Toml(string s) { return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\""; }
        /// <summary>One word of a command line as every Windows program reads it (learn.microsoft.com/cpp/c-language/parsing-c-command-line-arguments).</summary>
        internal static string Quote(string s) { return "\"" + Regex.Replace(Regex.Replace(s, "(\\\\*)\"", "$1$1\\\""), "(\\\\+)$", "$1$1") + "\""; }
    }
}
