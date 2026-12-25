// ChatGPT through Codex, against a pretend Codex that speaks the schema of codex-cli 0.178.0: in this process over two pipes, and once as a program (this one).
// The real Codex is never started here, nobody signs in and no browser opens.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Suzul
{
    /// <summary>The other side of the pipe. Each answer can be spoiled by a test.</summary>
    sealed class PretendCodex : IDisposable
    {
        readonly Stream read, write; readonly Action end; public readonly List<Dictionary<string, object>> Got = new List<Dictionary<string, object>>(); public readonly Dictionary<string, Action<PretendCodex, Dictionary<string, object>>> On = new Dictionary<string, Action<PretendCodex, Dictionary<string, object>>>();
        public int Threads, Turns, FirstByte = -1; public string Mail = "deniz@example.com", Type = "chatgpt", PlanType = "plus", Settings = "{}", Limits = "{\"limitId\":\"codex\",\"primary\":{\"usedPercent\":34,\"windowDurationMins\":300,\"resetsAt\":null},\"secondary\":{\"usedPercent\":12,\"windowDurationMins\":10080,\"resetsAt\":null}}"; public volatile bool Ended; public int Slow;
        public const string AllModels = "{\"data\":[{\"id\":\"gpt-6.3-astra\",\"model\":\"gpt-6.3-astra\",\"displayName\":\"GPT-6.3-Astra\",\"hidden\":false,\"isDefault\":true,\"inputModalities\":[\"text\",\"image\",\"audio\"],\"defaultReasoningEffort\":\"medium\",\"supportedReasoningEfforts\":[{\"reasoningEffort\":\"low\",\"description\":\"\"},{\"reasoningEffort\":\"medium\",\"description\":\"\"}],\"serviceTiers\":[{\"id\":\"priority\",\"name\":\"Fast\",\"description\":\"2x speed, increased usage\"}]},"
            + "{\"id\":\"gpt-6-luna\",\"model\":\"gpt-6-luna\",\"displayName\":\"GPT-6-Luna\",\"hidden\":false,\"inputModalities\":[\"text\",\"image\"],\"defaultReasoningEffort\":\"medium\",\"supportedReasoningEfforts\":[{\"reasoningEffort\":\"minimal\"},{\"reasoningEffort\":\"medium\"}],\"serviceTiers\":[]},{\"id\":\"gpt-7-terra\",\"model\":\"gpt-7-terra\",\"displayName\":\"Blind Terra\",\"hidden\":false,\"inputModalities\":[\"text\"],\"supportedReasoningEfforts\":[]},"
            + "{\"id\":\"gpt-6.1-terra\",\"model\":\"gpt-6.1-terra\",\"displayName\":\"GPT-6.1 Terra\",\"hidden\":false,\"inputModalities\":[\"text\",\"image\"],\"supportedReasoningEfforts\":[{\"reasoningEffort\":\"low\"}],\"serviceTiers\":[{\"id\":\"ultrafast\",\"name\":\"Ultra\"},{\"id\":\"priority\",\"name\":\"Fast\"}]},{\"id\":\"secret-terra\",\"model\":\"secret-terra\",\"displayName\":\"X\",\"hidden\":true,\"supportedReasoningEfforts\":[]}],\"nextCursor\":null}";

        public PretendCodex(Stream read, Stream write, Action end)
        {
            this.read = read; this.write = write; this.end = end;
            On["initialize"] = delegate(PretendCodex c, Dictionary<string, object> m) { if (Slow > 0) Thread.Sleep(Slow); c.Answer(m, "{\"userAgent\":\"x\",\"codexHome\":\"C:\\\\x\",\"platformFamily\":\"windows\",\"platformOs\":\"windows\"}"); c.Say("{\"method\":\"remoteControl/status/changed\",\"params\":{\"status\":\"disabled\"}}"); };
            On["account/read"] = delegate(PretendCodex c, Dictionary<string, object> m) { c.Answer(m, "{\"account\":" + (Type.Length == 0 ? "null" : Type == "chatgpt" ? "{\"type\":\"chatgpt\",\"email\":" + Q(Mail) + ",\"planType\":" + Q(PlanType) + "}" : "{\"type\":" + Q(Type) + "}") + ",\"requiresOpenaiAuth\":true}"); c.Say("{\"method\":\"account/updated\",\"params\":{\"authMode\":\"chatgpt\"}}"); };
            On["config/read"] = (c, m) => c.Answer(m, "{\"config\":" + Settings + ",\"origins\":{}}"); On["model/list"] = (c, m) => c.Answer(m, AllModels); On["account/rateLimits/read"] = (c, m) => c.Answer(m, "{\"rateLimits\":" + Limits + "}");
            On["thread/start"] = delegate(PretendCodex c, Dictionary<string, object> m) { string id = "thr-" + ++Threads; c.Answer(m, Opened(id)); c.Say("{\"method\":\"thread/started\",\"params\":{\"thread\":{\"id\":\"" + id + "\"}}}"); };
            On["thread/inject_items"] = On["thread/unsubscribe"] = On["account/login/cancel"] = (c, m) => c.Answer(m, "{}"); On["turn/start"] = (c, m) => Reply(m, "say: Tamam."); On["turn/interrupt"] = (c, m) => c.Answer(m, "{}");
        }
        public static string Opened(string id, string sandbox = "readOnly", string approval = "never", string brief = "true") { return "{\"thread\":{\"id\":\"" + id + "\",\"ephemeral\":" + brief + "},\"model\":\"m\",\"modelProvider\":\"openai\",\"cwd\":\"C:\\\\x\",\"approvalPolicy\":\"" + approval + "\",\"approvalsReviewer\":\"user\",\"sandbox\":{\"type\":\"" + sandbox + "\",\"networkAccess\":false},\"instructionSources\":[]}"; }
        public void Start() { new Thread(Loop) { IsBackground = true }.Start(); }
        public void Loop()
        {
            var line = new List<byte>(); var part = new byte[65536];
            try
            {
                for (int n; (n = read.Read(part, 0, part.Length)) > 0; ) for (int i = 0; i < n; i++)
                {
                    if (FirstByte < 0) FirstByte = part[i]; if (part[i] != '\n') { line.Add(part[i]); continue; }
                    var m = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(new UTF8Encoding(false, true).GetString(line.ToArray())); line.Clear(); lock (Got) Got.Add(m); object method; if (!m.TryGetValue("method", out method)) continue;
                    Action<PretendCodex, Dictionary<string, object>> a; if (On.TryGetValue((string)method, out a)) a(this, m); else if (m.ContainsKey("id")) Say("{\"id\":" + m["id"] + ",\"error\":{\"code\":-32601,\"message\":\"unknown\"}}");
                }
            }
            catch (IOException) { } catch (ObjectDisposedException) { }
        }
        public void Raw(byte[] b, int at, int n) { lock (write) try { write.Write(b, at, n); write.Flush(); } catch (IOException) { } catch (ObjectDisposedException) { } }
        public void Say(string json) { byte[] b = Encoding.UTF8.GetBytes(json + "\n"); Raw(b, 0, b.Length); }
        public void Answer(Dictionary<string, object> to, string result) { Say("{\"id\":" + to["id"] + ",\"result\":" + result + "}"); }
        public void Error(Dictionary<string, object> to, int code, string message = "SECRET WORDS") { Say("{\"id\":" + to["id"] + ",\"error\":{\"code\":" + code + ",\"message\":" + Q(message) + "}}"); }
        /// <summary>The usual run of a question.</summary>
        public void Reply(Dictionary<string, object> m, params string[] parts)
        {
            string t = Of(m), u = Begin(m); News("item/started", t, u, "\"item\":{\"type\":\"reasoning\",\"id\":\"r\",\"summary\":[],\"content\":[]}"); News("item/reasoning/textDelta", t, u, "\"itemId\":\"r\",\"delta\":\"THOUGHTS\",\"contentIndex\":0"); News("item/started", t, u, "\"item\":{\"type\":\"agentMessage\",\"id\":\"a\",\"text\":\"\",\"phase\":\"final_answer\"}");
            foreach (string p in parts) News("item/agentMessage/delta", t, u, "\"itemId\":\"a\",\"delta\":" + Q(p)); News("item/completed", t, u, "\"item\":{\"type\":\"agentMessage\",\"id\":\"a\",\"phase\":\"final_answer\",\"text\":" + Q(string.Concat(parts)) + "}"); End(t, u);
        }
        public string Begin(Dictionary<string, object> m) { string u = "turn-" + ++Turns; Answer(m, "{\"turn\":{\"id\":\"" + u + "\",\"status\":\"inProgress\",\"items\":[]}}"); Say("{\"method\":\"turn/started\",\"params\":{\"threadId\":\"" + Of(m) + "\",\"turn\":{\"id\":\"" + u + "\"}}}"); return u; }
        public void News(string method, string thread, string turn, string more) { Say("{\"method\":\"" + method + "\",\"params\":{\"threadId\":\"" + thread + "\",\"turnId\":\"" + turn + "\"," + more + "}}"); }
        public void End(string thread, string turn, string status = "completed", string error = "null") { Say("{\"method\":\"turn/completed\",\"params\":{\"threadId\":\"" + thread + "\",\"turn\":{\"id\":\"" + turn + "\",\"items\":[],\"status\":\"" + status + "\",\"error\":" + error + "}}}"); }
        public static string Of(Dictionary<string, object> m) { return (string)P(m)["threadId"]; }
        public static Dictionary<string, object> P(Dictionary<string, object> m) { return (Dictionary<string, object>)m["params"]; }
        public static string Q(string s) { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(s); }
        public List<Dictionary<string, object>> To(string method) { lock (Got) return Got.Where(m => m.ContainsKey("method") && (string)m["method"] == method).ToList(); }
        public void Dispose() { Ended = true; end(); }

        /// <summary>As a program: tells what it was started with, and tries what Codex must not be able to do.</summary>
        internal static int Play(string[] args)
        {
            try { return Playing(args); } catch (Exception e) { File.WriteAllText(Fault, e.ToString()); throw; }
        }
        /// <summary>Why the pretend program broke; its own words are never repeated by Süzül, so the test looks here.</summary>
        internal static readonly string Fault = Path.Combine(Path.GetTempPath(), "suzul-pretend-codex.txt");
        static int Playing(string[] args)
        {
            foreach (string a in args) if (a == "features.sleep_tool=false" || a == "include_apps_instructions=false") { Console.Error.WriteLine("Error: unknown configuration field `" + a.Substring(0, a.IndexOf('=')) + "` for -c/--config. Use a dedicated flag or set the key in config.toml."); return 1; }
            string child = "no"; try { using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "whoami.exe")) { UseShellExecute = false, CreateNoWindow = true })) { child = !p.WaitForExit(10000) ? "started and slow" : p.ExitCode == 0 ? "yes" : "no"; } } catch (System.ComponentModel.Win32Exception) { }
            var c = new PretendCodex(Console.OpenStandardInput(), Console.OpenStandardOutput(), delegate { }); c.On["about"] = (x, m) => x.Answer(m, new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "args", args }, { "folder", Environment.CurrentDirectory }, { "files", Directory.GetFileSystemEntries(Environment.CurrentDirectory).Length }, { "variables", Environment.GetEnvironmentVariables().Keys.Cast<string>().ToArray() }, { "child", child }, { "id", Process.GetCurrentProcess().Id } }));
            c.On["crash"] = delegate { Environment.Exit(3); }; c.On["deaf"] = delegate { Thread.Sleep(20000); }; for (int i = 0; i < 3000; i++) Console.Error.WriteLine("what the user said, line " + i); c.Loop(); return 0;
        }
    }

    public static class CodexTests
    {
        /// <summary>A model and as many Codex programs as it starts.</summary>
        sealed class World : IDisposable
        {
            public readonly List<PretendCodex> All = new List<PretendCodex>(); public readonly CodexModel M = new CodexModel(); public Action<PretendCodex> Make = delegate { }; public PretendCodex Now { get { lock (All) return All[All.Count - 1]; } } public int Starts { get { lock (All) return All.Count; } }
            public World(Action<PretendCodex> make = null) { if (make != null) Make = make; M.Open = Open; }
            public CodexServer Open(CancellationToken stop)
            {
                PretendCodex c; CodexServer s = Pair(out c); Make(c); lock (All) All.Add(c); c.Start(); Hello(s, stop); return s;
            }
            static void Hello(CodexServer s, CancellationToken stop) { try { typeof(CodexServer).GetMethod("Hello", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(s, new object[] { stop }); } catch (System.Reflection.TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); } }
            public string Ask(string words = "saat kaç") { return M.Ask(Question(words), null, CancellationToken.None); }
            public void Dispose() { M.Dispose(); }
        }
        internal static CodexServer Pair(out PretendCodex other)
        {
            var a = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.None); var b = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.None); var fromUs = new AnonymousPipeClientStream(PipeDirection.In, a.ClientSafePipeHandle); var toUs = new AnonymousPipeClientStream(PipeDirection.In, b.ClientSafePipeHandle);
            int once = 0; Action end = delegate { if (Interlocked.Exchange(ref once, 1) == 0) ThreadPool.QueueUserWorkItem(delegate { b.Dispose(); a.Dispose(); }); }; other = new PretendCodex(fromUs, b, end); return new CodexServer(a, toUs, end);
        }
        static ModelRequest Question(string words = "saat kaç", string rules = "KURALLAR") { var r = new ModelRequest { Rules = rules }; r.Turns.Add(new ModelTurn { FromUser = true, Text = words }); return r; }
        static string Tried(Func<string> work) { try { return work(); } catch (ModelException e) { return "!" + e.Trouble + (e.OnlyThis ? "?" : "") + (e.RetryAfterMs > 0 ? "+" : ""); } catch (OperationCanceledException) { return "!cancelled"; } }
        static string Told(Func<string> work) { try { return work(); } catch (ModelException e) { return e.Message; } }
        static bool Until(Func<bool> done, int ms = 5000) { var s = Stopwatch.StartNew(); while (!done()) { if (s.ElapsedMilliseconds > ms) return false; Thread.Sleep(2); } return true; }
        static Dictionary<string, object> P(Dictionary<string, object> m) { return PretendCodex.P(m); }
        static Dictionary<string, object> D(object o) { return (Dictionary<string, object>)o; }
        static string J(object o) { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(o); }

        public static void Run(Check c)
        {
            string language = Settings.Current.Language; Settings.Current.Language = "tr"; Func<List<string>> places = CodexProgram.Places; CodexProgram.Places = delegate { return new List<string> { @"C:\codex.exe" }; };
            try { foreach (var part in new Action<Check>[] { Signature, Places, Words, Body, Streams, Phases, NoIsNo, Tools, Stops, Falls, Hangs, Errors, Account, SignsIn, Ranks, Limits, Credits, Fast, Route, Learns, Forgets, Lasts, AsProgram, NothingLeaks, Speed, DirectBrainTests.CodexWorks, DirectBrainTests.CodexPages }) try { part(c); } catch (Exception e) { c.That(false, part.Method.Name + " crashed: " + e); } }
            finally { Settings.Current.Language = language; CodexProgram.Places = places; Settings.Current.BrainRoute = Settings.Current.BrainCodex = ""; BrainChoice.Fast = false; }
        }

        // ---------------------------------------------------------------- the program

        static string Wrong(string file, params string[] names) { using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read)) return CodexProgram.Wrong(f, names); }
#if !MAC
        static void Signature(Check c)
        {
            string signed = Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "csc.exe"), copy = Path.Combine(Settings.Home, "copy.exe"), mine = System.Reflection.Assembly.GetExecutingAssembly().Location;
            c.Equal(null, Wrong(signed, "Microsoft Corporation"), "a program of Windows with its own signature"); c.Equal("signed by somebody else", Wrong(signed, CodexProgram.OpenAi), "is not from OpenAI"); c.Equal("signed by somebody else", Wrong(signed, "Microsoft"), "the whole name counts"); c.That((Wrong(mine, CodexProgram.OpenAi) ?? "").StartsWith("signature not valid"), "no signature");
            string target = Path.Combine(Settings.Home, "v1"), link = Path.Combine(Settings.Home, "current"); Directory.CreateDirectory(target); File.WriteAllText(Path.Combine(target, "codex.exe"), ""); using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) p.WaitForExit(); using (var f = new FileStream(Path.Combine(link, "codex.exe"), FileMode.Open, FileAccess.Read, FileShare.Read)) c.That(CodexProgram.Real(f).EndsWith(@"\v1\codex.exe", StringComparison.OrdinalIgnoreCase) && File.Exists(CodexProgram.Real(f)), "the file that was checked is started, wherever a link leads by then: " + CodexProgram.Real(f)); Directory.Delete(link); Directory.Delete(target, true);
            byte[] b = File.ReadAllBytes(signed); b[b.Length / 3] ^= 1; File.WriteAllBytes(copy, b); c.That((Wrong(copy, "Microsoft Corporation") ?? "").StartsWith("signature not valid"), "one changed byte: " + Wrong(copy, "Microsoft Corporation")); b[b.Length / 3] ^= 1; File.WriteAllBytes(copy, b); c.Equal(null, Wrong(copy, "Microsoft Corporation"), "whole again"); File.Delete(copy);
            c.That(Told(delegate { CodexServer.Start(new List<string> { mine, signed }, CancellationToken.None); return ""; }).Contains("imzası yok"), "neither is started"); c.That(Told(delegate { CodexServer.Start(new List<string>(), CancellationToken.None); return ""; }).Contains("bulunamadı"), "none at all is said differently"); c.That(!Directory.Exists(Path.Combine(Settings.Home, "codex")), "nothing was even prepared");
        }
#else
        static void Signature(Check c) { }
#endif

#if !MAC
        static void Places(Check c)
        {
            string root = Path.Combine(Settings.Home, "places"); Func<string, string> put = delegate(string at) { string f = Path.Combine(root, at); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, ""); return f; };
            var v = new Dictionary<string, string> { { "USERPROFILE", root + @"\user" }, { "APPDATA", root + @"\roaming" }, { "LOCALAPPDATA", root + @"\local" }, { "PATH", "relative;;\\\\server\\share;\"" + root + "\\path dir\";" + root + "\\nvm;Z:;C:" } }; Func<List<string>> all = () => CodexProgram.Search(n => { string x; return v.TryGetValue(n, out x) ? x : null; });
            c.Equal(0, all().Count, "nothing there"); string old = put(@"roaming\Opensky\connector\0.99.0\codex.exe"), last = put(@"roaming\Opensky\connector\0.178.0\codex.exe"); put(@"roaming\Opensky\connector\notes\codex.exe"); c.That(all()[0] == last && all()[1] == old, "the newest of Opensky");
            put(@"roaming\npm\codex.cmd"); string npm = put(@"roaming\npm\node_modules\@openai\codex\node_modules\@openai\codex-win32-x64\vendor\x86_64-pc-windows-msvc\bin\codex.exe"); c.Equal(npm, all()[0], "in the package of npm, not its script"); put(@"nvm\codex.cmd"); string nvm = put(@"nvm\node_modules\@openai\codex-win32-x64\vendor\x86_64-pc-windows-msvc\codex\codex.exe"); c.Equal(nvm, all()[0], "in another folder of npm on the path");
            string path = put(@"path dir\codex.exe"), own = put(@"user\.local\bin\codex.exe"), stand = put(@"user\.codex\packages\standalone\current\bin\codex.exe"); c.Equal(string.Join("|", new[] { stand, own, path, nvm, npm, last, old }), string.Join("|", all().Take(7).ToArray()), "the order"); c.That(all().All(x => x.EndsWith("codex.exe", StringComparison.Ordinal)), "programs only");
            c.That(CodexProgram.IsName(@"C:\x\Codex.exe") && CodexProgram.IsName("codex-x86_64-pc-windows-msvc.exe") && !CodexProgram.IsName("codex-code-mode-host.exe") && !CodexProgram.IsName("ChatGPT.exe") && !CodexProgram.IsName("codex.cmd") && !CodexProgram.IsName("a|b"), "names"); Directory.Delete(root, true);
            var usual = (Func<List<string>>)Delegate.CreateDelegate(typeof(Func<List<string>>), typeof(CodexProgram).GetMethod("Usual", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)); Settings.Current.BrainCodex = @"C:\gone\codex.exe"; CodexProgram.LookAgain(); c.Equal(string.Join("|", CodexProgram.Search(Environment.GetEnvironmentVariable).ToArray()), string.Join("|", usual().ToArray()), "the file the user chose is gone: the usual places count again"); Settings.Current.BrainCodex = ""; CodexProgram.LookAgain();
        }
#else
        static void Places(Check c) { }        // there is no Codex in the Mac version
#endif

        static void Words(Check c)
        {
            c.Equal("\"a=\\\"C:\\\\x\\\"\"", CodexServer.Quote("a=" + CodexServer.Toml(@"C:\x")), "a path in TOML as one word of a command line"); c.Equal("\"end\\\\\"", CodexServer.Quote("end\\"), "a slash at the end");
            foreach (string n in new[] { "OPENAI_API_KEY", "CODEX_API_KEY", "OPENAI_BASE_URL", "ANTHROPIC_API_KEY", "GITHUB_TOKEN", "SUZUL_HOME", "NODE_OPTIONS", "RUST_LOG" }) c.That(!CodexServer.Passes(n), "stays here: " + n); foreach (string n in new[] { "Path", "SystemRoot", "USERPROFILE", "CODEX_HOME", "https_proxy" }) c.That(CodexServer.Passes(n), "goes along: " + n);
            foreach (string a in new[] { "https://auth.openai.com/x", "https://chatgpt.com/", "https://api.openai.com/v1" }) c.That(CodexModel.OfOpenAi(a), a); foreach (string a in new[] { "http://auth.openai.com/", "https://openai.com.evil.example/", "https://evilopenai.com/", "https://auth.openai.com@evil.example/", "file:///c:/x", "calc.exe", "" }) c.That(!CodexModel.OfOpenAi(a), "not OpenAI: " + a);
            c.That(CodexModel.PlanName("prolite") == "Pro" && CodexModel.PlanName("self_serve_business_usage_based") == "Business" && CodexModel.PlanName("team") == "Business" && CodexModel.PlanName("ent26") == "Enterprise" && CodexModel.PlanName("edu_plus") == "Edu" && CodexModel.PlanName("sci") == "", "names of plans"); c.That(CodexModel.OfCompany("team") && CodexModel.OfCompany("enterprise") && CodexModel.OfCompany("hc_consumption") && !CodexModel.OfCompany("plus") && !CodexModel.OfCompany("unknown") && !CodexModel.OfCompany(""), "who decides");
        }

#if !MAC
        /// <summary>This program in the place of Codex: what it gets, what it cannot do, and that it goes.</summary>
        static void AsProgram(Check c)
        {
            string me = System.Reflection.Assembly.GetExecutingAssembly().Location, folder; Environment.SetEnvironmentVariable("OPENAI_API_KEY", "sk-SECRET"); int id; File.Delete(PretendCodex.Fault);
            try
            {
                // Windows can be set to UTF-8 everywhere. .NET then puts a mark in front of all that goes to another program, and Codex does not understand its first message.
                typeof(Console).GetField("_inputEncoding", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, new UTF8Encoding(true));
                using (CodexServer s = CodexServer.Begin(me, CancellationToken.None))
                {
                    Dictionary<string, object> a = s.Ask("about", null, 10000, CancellationToken.None); string[] args = ((object[])a["args"]).Cast<string>().ToArray(), variables = ((object[])a["variables"]).Cast<string>().ToArray(); folder = (string)a["folder"]; id = (int)a["id"];
                    c.That(args[0] == "app-server" && args[1] == "--stdio" && args.Contains("model_provider=\"openai\"") && args.Contains("web_search=\"disabled\"") && args.Contains("features.shell_tool=false") && args.Contains("features.hooks=false") && args.Contains("notify=[]") && args.Contains("service_tier=\"default\""), "it is started closed: " + string.Join(" ", args)); foreach (string way in new[] { "exporter", "trace_exporter", "metrics_exporter" }) c.That(args.Contains("otel." + way + "=\"none\""), "no report about a question goes to a server of the user's settings: " + way); c.That(!args.Contains("features.sleep_tool=false") && !args.Contains("include_apps_instructions=false"), "names it does not know are left out");
                    c.That(folder.StartsWith(Path.Combine(Settings.Home, "codex")) && (int)a["files"] == 0, "in an empty folder of its own"); c.That(args.Any(x => x.StartsWith("sqlite_home=\"") && x.Contains("state")), "its notes are in there"); c.That(variables.All(CodexServer.Passes) && variables.Length > 5, "no key and no word of ours: " + string.Join(" ", variables.Where(x => !CodexServer.Passes(x)).ToArray())); c.Equal("no", a["child"], "it can start no other program");
                    c.That(Until(() => Directory.GetDirectories(Path.Combine(Settings.Home, "codex")).Length == 1), "the starts that failed left nothing"); string big = new string('ş', 700000); c.That(s.Ask("account/read", new Dictionary<string, object> { { "x", big } }, 10000, CancellationToken.None).ContainsKey("account"), "large messages pass");
                }
                // What an older Codex complains about is read each time, however quickly the program is gone.
                var learned = (HashSet<string>)typeof(CodexServer).GetField("unknown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null); string lost = ""; for (int i = 0; i < 12 && lost.Length == 0; i++) { lock (learned) learned.Clear(); try { CodexServer.Begin(me, CancellationToken.None).Dispose(); } catch (CodexFault f) { lost = i + ": " + f.Message; } } c.Equal("", lost, "names it does not know are learned every time");
                CodexServer.Settle(5000); bool gone = false; try { using (Process p = Process.GetProcessById(id)) gone = p.HasExited; } catch (ArgumentException) { gone = true; } c.That(gone && !Directory.Exists(Path.GetDirectoryName(folder)), "it is gone, with its folder");
                bool over = false; CodexServer x2 = CodexServer.Begin(me, CancellationToken.None); x2.Over = delegate { over = true; }; string end = ""; try { x2.Ask("crash", null, 5000, CancellationToken.None); } catch (CodexFault f) { end = f.Ended ? "ended" : f.Message; } c.That(end == "ended" && Until(() => over), "a crash ends who waits: " + end);
                string dead = ""; try { CodexServer.Begin(Path.Combine(Environment.SystemDirectory, "whoami.exe"), CancellationToken.None); } catch (CodexFault f) { dead = f.Message; } c.That(dead.Contains("exit code 0x"), "a program that ends at once is told with its number: " + dead);
                CodexServer x3 = CodexServer.Begin(me, CancellationToken.None); x3.Begin("deaf", null, delegate { }); var w = Stopwatch.StartNew(); x3.Dispose(); c.That(w.ElapsedMilliseconds < 200, "ending waits for nobody"); CodexServer.Settle(8000); c.Equal(0, Directory.GetDirectories(Path.Combine(Settings.Home, "codex")).Length, "one that does not listen is ended all the same");
            }
            catch (CodexFault f) { throw new Exception(f.Message + (File.Exists(PretendCodex.Fault) ? "\n" + File.ReadAllText(PretendCodex.Fault) : ""), f); }
            finally { Environment.SetEnvironmentVariable("OPENAI_API_KEY", null); File.Delete(PretendCodex.Fault); }
        }
#else
        static void AsProgram(Check c) { }
#endif

        // ---------------------------------------------------------------- a question

        static void Body(Check c)
        {
            using (var w = new World(x => x.Settings = "{\"mcp_servers\":{\"my.tools\":{\"command\":\"x\"},\"other\":{\"url\":\"https://x\"}},\"model\":\"y\"}"))
            {
                c.That(w.M.Ready && w.M.Kind == null, "ready to be asked before anything is known"); c.Equal(0, w.Starts, "and not started yet"); ModelRequest r = Question("bunu aç\n\"tırnak\" ğüşıöç 😀"); r.Turns.InsertRange(0, new[] { new ModelTurn { FromUser = true, Text = "önce" }, new ModelTurn { Text = "click: A" } }); r.Turns[2].Jpeg = new byte[] { 1, 2, 3 }; string all = "";
                c.Equal("say: Tamam.", w.M.Ask(r, t => all = t, CancellationToken.None), "the answer"); c.Equal("say: Tamam.", all, "it came on the way as well"); PretendCodex x = w.Now; c.Equal((int)'{', x.FirstByte, "no mark in front of the first message"); c.Equal("suzul", D(P(x.To("initialize")[0])["clientInfo"])["name"], "it says who asks"); c.Equal(1, x.To("initialized").Count, "hello is finished");
                Dictionary<string, object> t0 = P(x.To("thread/start")[0]); c.That(true.Equals(t0["ephemeral"]) && (string)t0["sandbox"] == "read-only" && (string)t0["approvalPolicy"] == "never" && ((ArrayList)t0["environments"]).Count == 0 && ((ArrayList)t0["dynamicTools"]).Count == 0 && (string)t0["modelProvider"] == "openai", "a closed thread: " + J(t0)); c.Equal("KURALLAR", t0["baseInstructions"], "the rules"); c.Equal("gpt-6.1-terra", t0["model"], "the first model");
                Dictionary<string, object> off = D(D(t0["config"])["mcp_servers"]); c.That(off.Count == 2 && false.Equals(D(off["my.tools"])["enabled"]) && false.Equals(D(off["other"])["enabled"]), "the tools of the user's Codex are off");
                c.Equal("[{\"type\":\"message\",\"role\":\"user\",\"content\":[{\"type\":\"input_text\",\"text\":\"önce\"}]},{\"type\":\"message\",\"role\":\"assistant\",\"content\":[{\"type\":\"output_text\",\"text\":\"click: A\"}]}]", J(P(x.To("thread/inject_items")[0])["items"]), "what was said before keeps its sides");
                Dictionary<string, object> q = P(x.To("turn/start")[0]); c.Equal("[{\"type\":\"image\",\"url\":\"data:image/jpeg;base64,AQID\"},{\"type\":\"text\",\"text\":\"bunu aç\\n\\\"tırnak\\\" ğüşıöç 😀\",\"text_elements\":[]}]", J(q["input"]), "picture and words"); c.That((string)q["effort"] == "low" && (string)q["summary"] == "none" && (string)q["serviceTierForTurn"] == "default" && (string)q["model"] == "gpt-6.1-terra", "quick, and at the usual price: " + J(q["serviceTierForTurn"]));
                c.That(Until(() => x.To("thread/start").Count == 2 && x.To("thread/unsubscribe").Count == 1), "the next thread is prepared and the old one forgotten"); w.Ask(); c.Equal("thr-2", PretendCodex.Of(x.To("turn/start")[1]), "each question has its own"); c.Equal(1, x.To("thread/inject_items").Count, "nothing before it, nothing told");
                r = Question(); r.Model = "gpt-6-luna"; w.M.Ask(r, null, CancellationToken.None); q = P(x.To("turn/start")[2]); c.That((string)q["model"] == "gpt-6-luna" && (string)q["effort"] == "medium", "a chosen model, with the thinking it knows"); r.Model = "gone"; c.Equal("!NoModel", Tried(() => w.M.Ask(r, null, CancellationToken.None)), "one that is not there is not replaced"); c.Equal(3, x.To("turn/start").Count, "and not asked");
            }
            using (var w = new World(x => x.On["thread/inject_items"] = (p, m) => p.Error(m, -32601))) { ModelRequest r = Question("şimdi"); r.Turns.InsertRange(0, new[] { new ModelTurn { FromUser = true, Text = "önce\nsatır" }, new ModelTurn { Text = "click: A" } }); w.M.Ask(r, null, CancellationToken.None); string s = (string)D(((ArrayList)P(w.Now.To("turn/start")[0])["input"])[0])["text"]; c.That(s.StartsWith("BEFORE") && s.Contains("THEY: önce\n  satır\nYOU: click: A\nNOW\nşimdi"), "an older Codex gets it as text: " + s); }
            foreach (string bad in new[] { PretendCodex.Opened("t", "dangerFullAccess"), PretendCodex.Opened("t", "readOnly", "on-request"), PretendCodex.Opened("t", "readOnly", "never", "false") }) using (var w = new World(x => x.On["thread/start"] = (p, m) => p.Answer(m, bad))) { c.Equal("!Refused", Tried(() => w.Ask()), "a thread that is not closed is not used"); c.Equal(0, w.Now.To("turn/start").Count, "nothing was asked"); }
            using (var w = new World(x => x.Settings = "{\"openai_base_url\":\"https://elsewhere.example/v1\"}")) { c.Equal("!Refused", Tried(() => w.Ask()), "another server than that of OpenAI"); c.Equal(0, w.Now.To("thread/start").Count, "gets nothing"); c.Equal("!Refused", Tried(() => w.Ask()), "again"); c.That(Told(() => w.Ask()).Contains("başka bir sunucu"), "the reason stays the same one"); }
        }

        static void Streams(Check c)
        {
            string long1 = new string('ğ', 520000), said = "";
            Action<PretendCodex> odd = x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m)
            {
                string t = PretendCodex.Of(m), u = "u1"; var b = new StringBuilder(); Action<string> s = l => b.Append(l).Append('\n');
                // News before the answer to turn/start, lines that are no JSON, empty ones, news nobody knows, of other threads, and line ends of Windows.
                s("{\"method\":\"turn/started\",\"params\":{\"threadId\":\"" + t + "\",\"turn\":{\"id\":\"u1\"}}}\r"); s(""); s("not json {"); s("[1,2]"); s("{\"method\":\"brand/new\",\"params\":{\"a\":[1,{\"b\":null}]}}"); s("{\"method\":\"item/agentMessage/delta\",\"params\":{\"threadId\":\"other\",\"turnId\":\"u9\",\"itemId\":\"a\",\"delta\":\"WRONG\"}}"); s("{\"id\":99999,\"result\":{}}"); s("{\"method\":\"warning\"}");
                s("{\"id\":" + m["id"] + ",\"result\":{\"turn\":{\"id\":\"u1\",\"items\":[],\"status\":\"inProgress\"}}}"); foreach (string part in new[] { "say: ş", "ü", "😀 \u2028son" }) s("{\"method\":\"item/agentMessage/delta\",\"params\":{\"threadId\":\"" + t + "\",\"turnId\":\"" + u + "\",\"itemId\":\"a\",\"delta\":" + PretendCodex.Q(part) + "}}"); s("{\"method\":\"turn/completed\",\"params\":{\"threadId\":\"" + t + "\",\"turn\":{\"id\":\"u1\",\"items\":[],\"status\":\"completed\"}}}");
                byte[] all = Encoding.UTF8.GetBytes(b.ToString().Replace("\\u015f", "ş")); for (int i = 0, n = 1; i < all.Length; i += n, n = n % 7 + 1) p.Raw(all, i, Math.Min(n, all.Length - i));
            };
            using (var w = new World(odd)) c.Equal("say: şü😀 \u2028son", w.M.Ask(Question(), t => said = t, CancellationToken.None), "cut anywhere, even inside a letter, between news nobody knows"); c.Equal("say: şü😀 \u2028son", said, "and told on the way");
            using (var w = new World(x => x.On["turn/start"] = (p, m) => p.Reply(m, long1))) c.That(w.Ask() == long1, "a line of a megabyte"); using (var w = new World()) { ModelRequest r = Question(long1); r.Turns[0].Jpeg = new byte[900000]; c.Equal("say: Tamam.", w.M.Ask(r, null, CancellationToken.None), "and one that goes out"); }
            using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { string u = p.Begin(m); p.Say("{\"method\":\"turn/completed\",\"params\":{\"threadId\":\"" + PretendCodex.Of(m) + "\",\"turn\":{\"id\":\"" + u + "\",\"items\":[{\"type\":\"agentMessage\",\"id\":\"z\",\"text\":\"done\"}],\"status\":\"completed\"}}}"); })) c.Equal("done", w.Ask(), "an answer that only comes with the end");
            using (var w = new World(x => x.On["turn/start"] = (p, m) => p.End(PretendCodex.Of(m), p.Begin(m)))) c.Equal("!Other?", Tried(() => w.Ask()), "no answer at all"); using (var w = new World(x => x.Slow = 400)) { c.Equal("say: Tamam.", w.Ask(), "a slow start"); }
        }

        static void Phases(Check c)
        {
            Func<string[], string> run = delegate(string[] items) { using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { string t = PretendCodex.Of(m), u = p.Begin(m); int n = 0; foreach (string i in items) { string[] a = i.Split('|'); string id = "i" + n++, phase = a[0].Length == 0 ? "null" : PretendCodex.Q(a[0]); p.News("item/started", t, u, "\"item\":{\"type\":\"agentMessage\",\"id\":\"" + id + "\",\"text\":\"\",\"phase\":" + phase + "}"); p.News("item/agentMessage/delta", t, u, "\"itemId\":\"" + id + "\",\"delta\":" + PretendCodex.Q(a[1])); p.News("item/completed", t, u, "\"item\":{\"type\":\"agentMessage\",\"id\":\"" + id + "\",\"text\":" + PretendCodex.Q(a[1]) + ",\"phase\":" + phase + "}"); } p.End(t, u); })) { var seen = new List<string>(); string s = w.M.Ask(Question(), seen.Add, CancellationToken.None); c.That(!seen.Any(x => x.Contains("aside")), "what is said on the way is never shown"); return s; } };
            c.Equal("click: A", run(new[] { "commentary|aside", "final_answer|click: A" }), "only the answer"); c.Equal("click: A\nclick: B", run(new[] { "partial_answer|click: A", "commentary|aside", "final_answer|click: B" }), "an answer in two parts"); c.Equal("click: B", run(new[] { "|first", "|click: B" }), "without marks the last message");
        }

        // ---------------------------------------------------------------- Codex may only answer

        static void NoIsNo(Check c)
        {
            foreach (string what in new[] { "item/commandExecution/requestApproval", "item/fileChange/requestApproval", "item/tool/requestUserInput", "mcpServer/elicitation/request", "item/permissions/requestApproval", "item/tool/call", "account/chatgptAuthTokens/refresh", "attestation/generate", "applyPatchApproval", "execCommandApproval", "something/new" })
                using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { string t = PretendCodex.Of(m), u = p.Begin(m); p.Say("{\"id\":\"ask-1\",\"method\":\"" + what + "\",\"params\":{\"threadId\":\"" + t + "\",\"turnId\":\"" + u + "\",\"command\":\"del SECRET\"}}"); }))
                {
                    c.Equal("!Refused?", Tried(() => w.Ask()), "stopped: " + what); PretendCodex x = w.Now; Func<Dictionary<string, object>> reply = delegate { lock (x.Got) return x.Got.FirstOrDefault(m => m.ContainsKey("id") && "ask-1".Equals(m["id"])); }; c.That(Until(() => reply() != null && x.To("turn/interrupt").Count == 1), "answered and interrupted: " + what);
                    string a = J(reply()); c.That(!Regex.IsMatch(a, "accept|approved|\"success\":true|\"permissions\"|answers") && (a.Contains("cancel") || a.Contains("abort") || a.Contains("\"success\":false") || a.Contains("-32601")), "with a no: " + a); x.On["turn/start"] = (p, m) => p.Reply(m, "ok"); c.Equal("ok", w.Ask(), "the next question goes on");
                }
            foreach (string what in new[] { "commandExecution", "fileChange", "mcpToolCall", "dynamicToolCall", "collabAgentToolCall", "webSearch", "imageGeneration", "somethingNew" }) using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { p.News("item/started", PretendCodex.Of(m), p.Begin(m), "\"item\":{\"type\":\"" + what + "\",\"id\":\"i\"}"); })) { c.Equal("!Refused?", Tried(() => w.Ask()), "work instead of an answer: " + what); c.That(Until(() => w.Now.To("turn/interrupt").Count == 1), "is broken off"); }
        }

        static void Tools(Check c)
        {
            using (var w = new World(x => x.On.Remove("config/read"))) { c.Equal("!Refused", Tried(() => w.Ask()), "a Codex that does not tell its settings"); c.Equal(0, w.Now.To("thread/start").Count, "gets no words: they could go anywhere"); }
            // One that is not in the settings names itself when it starts.
            using (var w = new World(delegate(PretendCodex x) { Action<PretendCodex, Dictionary<string, object>> usual = x.On["thread/start"]; x.On["thread/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { usual(p, m); if (!P(m).ContainsKey("config")) p.Say("{\"method\":\"mcpServer/startupStatus/updated\",\"params\":{\"name\":\"node_repl\",\"status\":\"starting\",\"threadId\":\"thr-" + p.Threads + "\"}}"); }; }))
            {
                w.M.Warm("KURALLAR", ""); c.That(Until(() => w.Starts > 0 && w.Now.To("thread/start").Count == 2), "a new thread without it"); Thread.Sleep(30); w.Ask(); c.Equal("thr-2", PretendCodex.Of(w.Now.To("turn/start")[0]), "which is the one that is used"); c.That(false.Equals(D(D(D(P(w.Now.To("thread/start")[1])["config"])["mcp_servers"])["node_repl"])["enabled"]) && "none".Equals(D(D(D(P(w.Now.To("thread/start")[1])["config"])["mcp_servers"])["node_repl"])["command"]), "with the server switched off, in the form Codex takes for one it does not know"); c.That(Until(() => w.Now.To("thread/unsubscribe").Any(m => PretendCodex.Of(m) == "thr-1")), "the first one is given back");
            }
        }

        // ---------------------------------------------------------------- stopping, crashes, silence

        static void Stops(Check c)
        {
            foreach (bool known in new[] { true, false }) using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { if (known) p.News("item/agentMessage/delta", PretendCodex.Of(m), p.Begin(m), "\"itemId\":\"a\",\"delta\":\"cl\""); else ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(300); p.Begin(m); p.News("item/agentMessage/delta", PretendCodex.Of(m), "turn-1", "\"itemId\":\"a\",\"delta\":\"late\""); }); }))
            {
                w.M.Models(CancellationToken.None); var stop = new CancellationTokenSource(); long at = 0; int after = 0; bool over = false; ThreadPool.QueueUserWorkItem(delegate { Until(() => w.Now.To("turn/start").Count == 1); Thread.Sleep(50); at = Stopwatch.GetTimestamp(); stop.Cancel(); }); string end = Tried(() => w.M.Ask(Question(), delegate { if (over) after++; }, stop.Token)); double ms = (Stopwatch.GetTimestamp() - at) * 1000.0 / Stopwatch.Frequency; over = true;
                c.Equal("!cancelled", end, "stopped"); c.That(ms < 100, "at once: " + ms + " ms"); c.That(Until(() => w.Now.To("turn/interrupt").Count == 1), "and Codex is told"); c.Equal("turn-1", P(w.Now.To("turn/interrupt")[0])["turnId"], known ? "with the number" : "as soon as there is a number"); Thread.Sleep(30); c.Equal(0, after, "nothing comes afterwards"); w.Now.On["turn/start"] = (p, m) => p.Reply(m, "ok"); c.Equal("ok", w.Ask(), "the next one works"); c.Equal(1, w.Starts, "with the same Codex");
            }
            using (var w = new World(x => x.Slow = 1500)) { var stop = new CancellationTokenSource(100); var s = Stopwatch.StartNew(); c.Equal("!cancelled", Tried(() => w.M.Ask(Question(), null, stop.Token)), "stopped while it starts"); c.That(s.ElapsedMilliseconds < 600, "without waiting: " + s.ElapsedMilliseconds); c.Equal("say: Tamam.", w.Ask(), "the start goes on for the next one"); c.Equal(1, w.Starts, "once"); }
            using (var w = new World(x => x.On["turn/start"] = (p, m) => p.Begin(m))) { ThreadPool.QueueUserWorkItem(delegate { Until(() => w.Starts > 0 && w.Now.To("turn/start").Count == 1); w.M.Dispose(); }); c.Equal("!cancelled", Tried(() => w.Ask()), "another brain was chosen"); c.Equal("!cancelled", Tried(() => w.Ask()), "and it stays away"); }
        }

        static void Falls(Check c)
        {
            int made = 0; using (var w = new World(delegate(PretendCodex x) { if (made++ == 0) x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { p.Begin(m); p.Dispose(); }; }))
            {
                c.Equal("!Busy+", Tried(() => w.Ask()), "it falls before a word: may be asked again"); c.That(Until(() => w.Starts == 2 && w.M.Kind != null), "it is started again by itself"); c.Equal("say: Tamam.", w.Ask(), "and works"); c.Equal(2, w.Starts, "with that one");
                w.Now.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { p.News("item/agentMessage/delta", PretendCodex.Of(m), p.Begin(m), "\"itemId\":\"a\",\"delta\":\"cl\""); Thread.Sleep(50); p.Dispose(); }; c.Equal("!Busy", Tried(() => w.Ask()), "it falls in the middle: not asked twice"); c.Equal("!Refused", Tried(() => w.Ask()), "twice in a minute is enough"); c.Equal(2, w.Starts, "it is left alone"); w.M.CrashMs = 0; c.Equal("say: Tamam.", w.Ask(), "after a while there is a new try");
            }
            using (var w = new World(x => x.On["initialize"] = (p, m) => p.Dispose())) { c.Equal("!Busy+", Tried(() => w.Ask()), "it falls at the start"); c.Equal("!Busy+", Tried(() => w.Ask()), "once more"); c.Equal("!Refused", Tried(() => w.Ask()), "then it is said"); }
            using (var w = new World()) { w.Ask(); w.Now.Dispose(); c.That(Until(() => w.Starts == 2 && w.Now.To("thread/start").Count == 1), "it falls between two questions: new one, new thread"); c.Equal("say: Tamam.", w.Ask(), "nobody notices"); }
        }

        static void Hangs(Check c)
        {
            int first = 0; using (var w = new World(delegate(PretendCodex x) { if (first++ == 0) x.On["turn/start"] = (p, m) => p.Begin(m); })) { w.M.SilenceMs = 300; c.Equal("!Busy", Tried(() => w.Ask()), "no word for a long time"); c.Equal("say: Tamam.", w.Ask(), "a new Codex answers"); c.Equal(2, w.Starts, "the silent one is gone"); }
            using (var w = new World(x => x.On["thread/start"] = delegate { })) { w.M.AnswerMs = 150; c.Equal("!Busy", Tried(() => w.Ask()), "no thread"); } using (var w = new World(x => x.On["account/read"] = delegate { })) { w.M.AnswerMs = 150; c.Equal("!Busy", Tried(() => w.Ask()), "no account"); }
            using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { p.News("error", PretendCodex.Of(m), p.Begin(m), "\"willRetry\":true,\"error\":{\"message\":\"SECRET\",\"codexErrorInfo\":{\"responseStreamConnectionFailed\":{\"httpStatusCode\":null}}}"); })) { w.M.StruggleMs = 200; c.Equal("!Offline", Tried(() => w.Ask()), "Codex keeps trying without a connection: the user hears it"); c.That(Until(() => w.Now.To("turn/interrupt").Count == 1), "and it stops trying"); }
            using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { string t = PretendCodex.Of(m), u = p.Begin(m); p.News("error", t, u, "\"willRetry\":true,\"error\":{\"message\":\"x\",\"codexErrorInfo\":\"serverOverloaded\"}"); p.News("item/completed", t, u, "\"item\":{\"type\":\"agentMessage\",\"id\":\"a\",\"text\":\"ok\"}"); ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(350); p.End(t, u); }); })) { w.M.StruggleMs = 100; c.Equal("ok", w.Ask(), "a second try that works is no trouble"); }
        }

        static void Errors(Check c)
        {
            string[] table = { "\"usageLimitExceeded\"", "!Limit", "\"sessionBudgetExceeded\"", "!Limit", "\"organizationSpendLimitExceeded\"", "!Limit", "\"rateLimitExceeded\"", "!Busy+", "\"serverOverloaded\"", "!Busy+", "\"internalServerError\"", "!Busy+", "\"contextWindowExceeded\"", "!TooLong?", "\"modelNotFound\"", "!NoModel", "\"unauthorized\"", "!SignIn", "\"cyberPolicy\"", "!Refused?", "{\"httpConnectionFailed\":{\"httpStatusCode\":null}}", "!Offline", "{\"httpConnectionFailed\":{\"httpStatusCode\":403}}", "!Refused", "{\"responseStreamConnectionFailed\":{\"httpStatusCode\":401}}", "!SignIn", "{\"responseTooManyFailedAttempts\":{\"httpStatusCode\":503}}", "!Busy+", "{\"responseStreamDisconnected\":{}}", "!Offline", "\"badRequest\"", "!Other", "null", "!Other", "\"brandNew\"", "!Other" };
            for (int i = 0; i < table.Length; i += 2) foreach (bool early in new[] { true, false }) { string e = "{\"message\":\"SECRET WORDS\",\"codexErrorInfo\":" + table[i] + "}"; using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { string t = PretendCodex.Of(m), u = p.Begin(m); if (early) p.News("error", t, u, "\"willRetry\":false,\"error\":" + e); p.End(t, u, "failed", e); })) { c.Equal(table[i + 1], Tried(() => w.Ask()), "error " + table[i]); string told = Told(() => w.Ask()); c.That(told.Length > 10 && !told.Contains("SECRET") && !told.Contains("Exceeded"), "in words for the user: " + told); } }
            using (var w = new World(x => x.On["turn/start"] = (p, m) => p.End(PretendCodex.Of(m), p.Begin(m), "failed", "{\"message\":\"The 'x' model requires a newer version of Codex. Please upgrade.\",\"codexErrorInfo\":\"badRequest\"}"))) c.That(Told(() => w.Ask()).Contains("güncelle"), "too old"); using (var w = new World(x => x.On["thread/start"] = (p, m) => p.Error(m, -32602))) c.That(Told(() => w.Ask()).Contains("güncelle"), "too old for a thread");
            using (var w = new World(x => x.On["turn/start"] = (p, m) => p.Error(m, -32001))) c.Equal("!Busy+", Tried(() => w.Ask()), "Codex has too much to do"); using (var w = new World(x => x.On["turn/start"] = (p, m) => p.End(PretendCodex.Of(m), p.Begin(m), "interrupted"))) c.Equal("!Other", Tried(() => w.Ask()), "broken off by Codex");
            using (var w = new World(delegate(PretendCodex x) { x.Limits = "{\"limitId\":\"codex\",\"primary\":{\"usedPercent\":100,\"windowDurationMins\":300,\"resetsAt\":" + (ChatGptSignIn.Unix(DateTime.UtcNow) + 3600) + "}}"; x.On["turn/start"] = (p, m) => p.End(PretendCodex.Of(m), p.Begin(m), "failed", "{\"message\":\"x\",\"codexErrorInfo\":\"usageLimitExceeded\"}"); })) { w.M.Models(CancellationToken.None); Until(() => w.M.Windows.Count > 0); string s = Told(() => w.Ask()); c.That(Regex.IsMatch(s, @"sınırına ulaştın\. Yenilenme: .*\d\d\.\d\d\.$"), "when it goes on: " + s); c.Equal("!Limit", Tried(() => w.Ask()), "still"); c.Equal(1, w.Now.To("turn/start").Count, "for a minute nobody is asked again"); }
        }

        // ---------------------------------------------------------------- the account

        static void Account(Check c)
        {
            using (var w = new World(x => x.Type = "")) { c.Equal("!SignIn", Tried(() => w.Ask()), "nobody is signed in"); c.That(!w.M.Ready && w.M.Kind == CodexModel.SignedOut && w.Now.To("thread/start").Count == 0, "and nothing was prepared"); w.M.LookMs = 0; w.Make = delegate { }; bool changed = false; w.M.Changed = delegate(bool a) { changed |= a; }; c.That(!w.M.Ready && Until(() => changed && w.M.Ready), "signed in in Codex itself meanwhile: found by a look, which waits for nobody"); c.Equal(2, w.Starts, "with a new start"); c.Equal("say: Tamam.", w.Ask(), "and used"); }
            using (var w = new World(x => x.Type = "apiKey")) { string s = Told(() => w.Ask()); c.That(s.Contains("API anahtarı") && s.Contains("para"), "a key of the user costs money, so it is not used: " + s); c.Equal(0, w.Now.To("turn/start").Count, "nothing was asked"); bool threw = false; try { c.That(!w.M.Ready, "never"); } catch (ModelException e) { threw = e.Trouble == ModelTrouble.SignIn; } c.That(threw, "the reason comes with it"); }
            using (var w = new World(x => x.Type = "amazonBedrock")) c.Equal("!SignIn", Tried(() => w.Ask()), "another service"); using (var w = new World(x => x.Mail = null)) { w.Ask(); c.That(w.M.Mail == "" && w.M.PlanType == "plus" && w.M.Ready, "an account without a mail address"); }
            using (var w = new World()) { w.M.Models(CancellationToken.None); c.Equal("deniz@example.com", w.M.Mail, "whose plan it is"); int news = 0; w.M.Changed = delegate(bool a) { if (a) news++; }; Thread.Sleep(1600); w.Now.Mail = "ekip@example.com"; w.Now.PlanType = "team"; w.Now.Say("{\"method\":\"account/updated\",\"params\":{\"authMode\":\"chatgpt\",\"planType\":\"team\"}}"); c.That(Until(() => w.M.Mail == "ekip@example.com") && Until(() => news == 1), "another account is noticed"); }
        }

        static void SignsIn(Check c)
        {
            const string page = "https://auth.openai.com/oauth/authorize?x=1"; Func<PretendCodex, string, string, string, bool> login = delegate(PretendCodex x, string url, string success, string id) { x.On["account/login/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { p.Answer(m, "{\"type\":\"chatgpt\",\"loginId\":\"L1\",\"authUrl\":\"" + url + "\"}"); if (success == null) return; if (success == "true") p.Type = "chatgpt"; p.Say("{\"method\":\"account/login/completed\",\"params\":{\"loginId\":\"other\",\"success\":true,\"error\":null}}"); p.Say("{\"method\":\"account/login/completed\",\"params\":{\"loginId\":\"" + id + "\",\"success\":" + success + ",\"error\":\"SECRET\"}}"); }; return true; };
            Func<World, List<string>, CancellationToken, string> go = (w, links, stop) => Tried(delegate { w.M.SignIn(links.Add, delegate { }, stop); return "in"; }); var opened = new List<string>();
            using (var w = new World(delegate(PretendCodex x) { x.Type = ""; login(x, page, "true", "L1"); })) { c.Equal("in", go(w, opened, CancellationToken.None), "signed in by Codex"); c.That(opened.Count == 1 && opened[0] == page, "its page was opened"); c.Equal("{\"type\":\"chatgpt\"}", J(P(w.Now.To("account/login/start")[0])), "with ChatGPT, not with a key"); c.That(w.M.Ready && w.M.Mail.Length > 0 && w.Ask() == "say: Tamam.", "and it can be used at once"); c.Equal(0, w.Now.To("account/logout").Count, "nobody is ever signed out of Codex"); }
            opened.Clear(); using (var w = new World(delegate(PretendCodex x) { x.Type = ""; login(x, page, "false", "L1"); })) { c.Equal("!SignIn", go(w, opened, CancellationToken.None), "it did not work out"); c.That(!w.M.Ready, "still signed out"); }
            opened.Clear(); foreach (string bad in new[] { "https://evil.example/login", "http://auth.openai.com/", "calc.exe" }) using (var w = new World(delegate(PretendCodex x) { x.Type = ""; login(x, bad, "true", "L1"); })) c.Equal("!Refused", go(w, opened, CancellationToken.None), "a page of somebody else"); c.Equal(0, opened.Count, "is not opened");
            using (var w = new World(delegate(PretendCodex x) { x.Type = ""; login(x, page, null, "L1"); })) { var stop = new CancellationTokenSource(); ThreadPool.QueueUserWorkItem(delegate { Until(() => opened.Count == 1); c.Equal("!Busy", go(w, new List<string>(), CancellationToken.None), "one at a time"); stop.Cancel(); }); c.Equal("!cancelled", go(w, opened, stop.Token), "the user gave up"); c.That(Until(() => w.Now.To("account/login/cancel").Count == 1) && "L1".Equals(P(w.Now.To("account/login/cancel")[0])["loginId"]), "Codex is told"); w.M.SignInMs = 50; opened.Clear(); c.Equal("!SignIn", go(w, opened, CancellationToken.None), "it does not wait for ever"); }
        }

        static void Ranks(Check c)
        {
            using (var w = new World()) { List<ModelChoice> l = w.M.Models(CancellationToken.None); c.Equal("gpt-6.1-terra gpt-6-luna gpt-6.3-astra gpt-7-terra", string.Join(" ", l.Select(m => m.Id).ToArray()), "fast ones first, those that see nothing last, hidden ones never"); c.That(l[0].Title == "GPT-6.1 Terra" && l[0].SeesPictures && !l[3].SeesPictures, "as Codex names them"); }
            using (var w = new World(x => x.On["model/list"] = delegate(PretendCodex p, Dictionary<string, object> m) { bool second = P(m).ContainsKey("cursor"); p.Answer(m, "{\"data\":[{\"model\":\"" + (second ? "b-terra" : "a-sol") + "\"},{\"model\":5}],\"nextCursor\":" + (second ? "null" : "\"n\"") + "}"); })) c.Equal("b-terra a-sol", string.Join(" ", w.M.Models(CancellationToken.None).Select(m => m.Id).ToArray()), "a list in pages, with little in it"); using (var w = new World(x => x.On["model/list"] = (p, m) => p.Answer(m, "{\"data\":[]}"))) c.Equal("!NoModel", Tried(() => w.M.Models(CancellationToken.None).Count.ToString()), "none");
        }

        static void Limits(Check c)
        {
            using (var w = new World())
            {
                w.M.Models(CancellationToken.None); c.That(Until(() => w.M.Windows.Count == 2), "how much of the plan is used"); c.Equal("5 saatlik hak: %34 kullanıldı. Haftalık hak: %12 kullanıldı.", CodexModel.Words(w.M.Windows), "in words"); int news = 0; w.M.Changed = delegate(bool a) { if (!a) news++; }; w.Now.Say("{\"method\":\"account/rateLimits/updated\",\"params\":{\"rateLimits\":{\"primary\":{\"usedPercent\":140}}}}"); w.Now.Say("{\"method\":\"account/rateLimits/updated\",\"params\":{\"rateLimits\":{\"limitId\":\"one_model\",\"primary\":{\"usedPercent\":1}}}}"); c.That(Until(() => news == 1), "news about it");
                Settings.Current.Language = "en"; DateTime t = DateTime.Now.Date.AddDays(9).AddHours(14.5); var one = new List<PlanWindow> { w.M.Windows[0], new PlanWindow { Percent = 3, Minutes = 43200, Renews = t } }; c.Equal("5-hour limit: 100% used. Monthly limit: 3% used, renews " + t.ToString("MMMM d", new System.Globalization.CultureInfo("en-US")) + " at 14:30.", CodexModel.Words(one), "only what was new is changed"); Settings.Current.Language = "tr";
            }
            using (var w = new World(x => x.On["account/rateLimits/read"] = (p, m) => p.Error(m, -32600))) { w.Ask(); c.Equal("", CodexModel.Words(w.M.Windows), "nothing known, nothing said"); }
        }

        static void Credits(Check c)
        {
            const string full = "{\"limitId\":\"codex\",\"primary\":{\"usedPercent\":100,\"windowDurationMins\":300,\"resetsAt\":null},\"credits\":{\"hasCredits\":true,\"unlimited\":false,\"balance\":\"9\"}}";
            try
            {
                using (var w = new World(x => x.Limits = full))
                {
                    string s = Told(() => w.Ask()); c.That(s.Contains("Kredini harcamadım"), "the plan is used up and there are credits: not without a yes: " + s); c.Equal(0, w.Now.To("turn/start").Count, "nothing was asked"); c.That(w.M.HasCredits, "the page can offer it"); c.Equal(2, w.Now.To("account/rateLimits/read").Count, "it was looked at once more before the no");
                    BrainChoice.Credits = true; c.Equal("say: Tamam.", w.Ask(), "with the yes it goes on at once"); BrainChoice.Credits = false; c.Equal("!Limit", Tried(() => w.Ask()), "and without it no more"); w.Now.Say("{\"method\":\"account/rateLimits/updated\",\"params\":{\"rateLimits\":{\"primary\":{\"usedPercent\":3}}}}"); c.That(Until(() => w.M.Windows[0].Percent == 3) && w.Ask() == "say: Tamam." && w.M.HasCredits, "the plan was renewed: it goes on");
                }
                using (var w = new World(x => x.Limits = full.Replace("100", "99"))) { c.Equal("say: Tamam.", w.Ask(), "credits next to a plan that is not used up"); w.Now.On["account/rateLimits/read"] = (p, m) => p.Answer(m, "{\"ordinaryUsageAllowed\":false,\"rateLimits\":" + p.Limits + "}"); Thread.Sleep(3100); w.M.Models(CancellationToken.None); Until(() => w.Now.To("account/rateLimits/read").Count == 2); Thread.Sleep(30); c.Equal("!Limit", Tried(() => w.Ask()), "OpenAI says that the plan gives nothing more"); }
                foreach (string free in new[] { full.Replace("\"hasCredits\":true", "\"hasCredits\":false"), full.Replace("\"unlimited\":false", "\"unlimited\":true") }) using (var w = new World(x => x.Limits = free)) c.Equal("say: Tamam.", w.Ask(), "no credits to lose: OpenAI decides");
                using (var w = new World(x => x.On["account/rateLimits/read"] = delegate { })) { var s = Stopwatch.StartNew(); w.Ask(); long first = s.ElapsedMilliseconds; s.Restart(); w.Ask(); c.That(first < 2500 && s.ElapsedMilliseconds < 500, "a silent answer about it holds up one question, once: " + first + ", " + s.ElapsedMilliseconds); }
            }
            finally { BrainChoice.Credits = false; }
        }

        /// <summary>The settings of the user's Codex are read before the first word goes out, also when the account only appears later.</summary>
        static void Learns(Check c)
        {
            using (var w = new World(delegate(PretendCodex x) { x.Type = ""; x.Settings = "{\"chatgpt_base_url\":\"https://elsewhere.example/\"}"; }))
            {
                c.Equal("!SignIn", Tried(() => w.Ask()), "signed out"); Thread.Sleep(1600); w.Now.Type = "chatgpt"; w.Now.Say("{\"method\":\"account/updated\",\"params\":{\"authMode\":\"chatgpt\"}}"); c.That(Until(() => w.M.Kind == CodexModel.Plan), "signed in now"); c.Equal("!Refused", Tried(() => w.Ask()), "to another server"); c.Equal(0, w.Now.To("turn/start").Count, "which gets nothing");
                w.Now.Settings = "{}"; c.Equal("say: Tamam.", w.Ask(), "corrected in the settings of Codex");
            }
            // The page looks at the account and the user presses "sign in" at the same moment.
            for (int i = 0; i < 25; i++) using (var w = new World(delegate(PretendCodex x) { x.Type = ""; x.On["account/login/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { p.Answer(m, "{\"type\":\"chatgpt\",\"loginId\":\"L\",\"authUrl\":\"https://auth.openai.com/x\"}"); p.Type = "chatgpt"; p.Say("{\"method\":\"account/login/completed\",\"params\":{\"loginId\":\"L\",\"success\":true}}"); }; }))
            {
                Tried(() => w.Ask()); w.M.LookMs = -1; bool ready = w.M.Ready; string s = Tried(delegate { w.M.SignIn(delegate { }, delegate { }, CancellationToken.None); return "in"; }); if (s != "in" || ready) { c.That(false, "a look does not break off a sign-in: " + s); break; }
            }
        }

        /// <summary>Codex keeps every thread it was not told about. None may be left, however a question ends.</summary>
        static void Forgets(Check c)
        {
            Func<World, int> kept = w => w.Now.To("thread/start").Count - w.Now.To("thread/unsubscribe").Select(m => PretendCodex.Of(m)).Distinct().Count();
            using (var w = new World(x => x.On["turn/start"] = (p, m) => p.Begin(m))) { w.M.Models(CancellationToken.None); for (int i = 0; i < 5; i++) { var stop = new CancellationTokenSource(); int n = i + 1; ThreadPool.QueueUserWorkItem(delegate { Until(() => w.Now.To("turn/start").Count == n); stop.Cancel(); }); Tried(() => w.M.Ask(Question(), null, stop.Token)); } c.That(Until(() => kept(w) == 1), "stopped questions: only the prepared one is left, not " + kept(w)); w.M.Warm("ANDERE", ""); c.That(Until(() => w.Now.To("thread/start").Count == 7) && Until(() => kept(w) == 1), "other rules: the one of before is given back"); }
            using (var w = new World(delegate(PretendCodex x) { Action<PretendCodex, Dictionary<string, object>> usual = x.On["thread/start"]; x.On["thread/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { Thread.Sleep(200); usual(p, m); }; })) { w.M.Models(CancellationToken.None); c.Equal("!cancelled", Tried(() => w.M.Ask(Question(), null, new CancellationTokenSource(50).Token)), "stopped before the thread was there"); w.Ask(); c.Equal("thr-1", PretendCodex.Of(w.Now.To("turn/start")[0]), "the next question takes it"); }
            using (var w = new World(x => x.On["thread/inject_items"] = delegate { })) { w.M.AnswerMs = 200; ModelRequest r = Question(); r.Turns.Insert(0, new ModelTurn { Text = "x" }); c.Equal("!Busy", Tried(() => w.M.Ask(r, null, CancellationToken.None)), "no answer to what was said before"); c.That(Until(() => w.Now.To("thread/unsubscribe").Count == 1), "that thread is given back as well"); }
            // A thread that lay ready for hours may be gone in Codex.
            using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { if (PretendCodex.Of(m) == "thr-1") p.Error(m, -32600, "thread not found: thr-1"); else p.Reply(m, "ok"); })) { w.M.Warm("KURALLAR", ""); Until(() => w.Starts > 0 && w.Now.To("thread/start").Count == 1); c.Equal("ok", w.Ask(), "an old thread is gone: a new one, and the user notices nothing"); c.Equal(1, w.Now.Turns, "asked once"); w.Now.On["turn/start"] = (p, m) => p.Error(m, -32600); int before = w.Now.To("turn/start").Count; c.Equal("!Refused", Tried(() => w.Ask()), "when that does not help it is said"); c.Equal(before + 2, w.Now.To("turn/start").Count, "after one more try"); }
        }

        /// <summary>Hundreds of questions, some of them stopped: always the right answer, and nothing piles up.</summary>
        static void Lasts(Check c)
        {
            using (var w = new World(x => x.On["turn/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { string words = (string)D(((ArrayList)P(m)["input"])[0])["text"]; if (words.StartsWith("stop")) { string u = p.Begin(m); p.News("item/agentMessage/delta", PretendCodex.Of(m), u, "\"itemId\":\"a\",\"delta\":\"" + words + "\""); p.On["turn/interrupt"] = delegate(PretendCodex q, Dictionary<string, object> i) { q.News("item/agentMessage/delta", PretendCodex.Of(m), u, "\"itemId\":\"a\",\"delta\":\"LATE\""); q.Answer(i, "{}"); q.End(PretendCodex.Of(m), u, "interrupted"); }; } else p.Reply(m, "say: ", words); }))
            {
                int wrong = 0, handles = 0; long memory = 0; Process me = Process.GetCurrentProcess();
                for (int i = 0; i < 600; i++)
                {
                    if (i == 100) { GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); me.Refresh(); handles = me.HandleCount; memory = GC.GetTotalMemory(true); }
                    if (i % 4 == 3) { using (var stop = new CancellationTokenSource()) if (Tried(() => w.M.Ask(Question("stop" + i), delegate { stop.Cancel(); }, stop.Token)) != "!cancelled") wrong++; } else if (Tried(() => w.Ask("n" + i)) != "say: n" + i) wrong++;
                    lock (w.Now.Got) if (w.Now.Got.Count > 50 && i % 50 != 0) w.Now.Got.RemoveRange(0, 40);
                }
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); me.Refresh(); int more = me.HandleCount - handles; long grown = GC.GetTotalMemory(true) - memory; Console.WriteLine("  500 questions through Codex: " + more + " more handles, " + grown / 1024 + " KB more memory"); c.Equal(0, wrong, "each question gets its own answer"); c.That(more < 60 && grown < 3000000, "nothing piles up: " + more + " handles, " + grown + " bytes"); c.Equal(1, w.Starts, "with one Codex");
            }
        }

        static void Fast(Check c)
        {
            using (var w = new World()) try { w.M.Models(CancellationToken.None); c.That(w.M.HasFast("") && w.M.HasFast("gpt-6.3-astra") && !w.M.HasFast("gpt-6-luna"), "which models have a quicker way"); c.That(!BrainChoice.Fast, "off until the user wants it"); BrainChoice.Fast = true; w.Ask(); c.Equal("priority", P(w.Now.To("turn/start")[0])["serviceTierForTurn"], "on: the quick one, never the dearest"); ModelRequest r = Question(); r.Model = "gpt-6-luna"; w.M.Ask(r, null, CancellationToken.None); c.Equal("default", P(w.Now.To("turn/start")[1])["serviceTierForTurn"], "a model without one"); } finally { BrainChoice.Fast = false; }
        }

        static void Route(Check c)
        {
            Func<List<string>> before = CodexProgram.Places; Func<string> made = delegate { using (IModel m = ModelServices.Make("chatgpt")) return m.GetType().Name; };
            try
            {
                BrainChoice.Route = ""; c.Equal("CodexModel", made(), "Codex is there: that way"); BrainChoice.Route = "direct"; c.Equal("ChatGpt", made(), "the user wants the other one"); c.Equal("chatgpt", BrainChoice.Place("chatgpt"), "its place"); BrainChoice.Route = "";
                Secrets.Set("chatgpt", "{\"Active\":\"a\",\"Welcomed\":true,\"Accounts\":[{\"Id\":\"a\",\"ClientId\":\"c\",\"Subject\":\"s\",\"Email\":\"\",\"Access\":\"t\",\"Refresh\":\"r\",\"ExpiresAt\":4000000000,\"Plan\":true}]}"); Fresh(); c.Equal("ChatGpt", made(), "a plan that was allowed directly before stays with that way"); BrainChoice.Route = "codex"; c.Equal("CodexModel", made(), "until the user says otherwise"); Secrets.Delete("chatgpt"); Fresh();
                CodexProgram.Places = () => new List<string>(); BrainChoice.Route = ""; c.Equal("ChatGpt", made(), "no Codex: directly"); BrainChoice.Route = "codex"; using (IModel m = ModelServices.Make("chatgpt")) c.That(m is CodexModel && !m.Ready && BrainServices.NotReady("chatgpt").Contains("bulunamadı"), "wanted but not there: it is said"); CodexProgram.Places = before; c.That(BrainServices.WhereTo("chatgpt").Contains("OpenAI'ye") && BrainServices.WhereTo("chatgpt").Contains("Codex"), "the user hears about both"); c.That(BrainServices.Agreement("chatgpt") == "chatgpt", "one yes for one company");
            }
            finally { BrainChoice.Route = ""; CodexProgram.Places = before; Secrets.Delete("chatgpt"); Fresh(); }
        }
        /// <summary>The shared sign-in reads its file once.</summary>
        static void Fresh() { typeof(ChatGptSignIn).GetField("shared", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, null); }

        static void NothingLeaks(Check c)
        {
            CodexServer.Settle(3000); foreach (string f in Directory.GetFiles(Settings.Home, "*.log")) { string s = File.ReadAllText(f); c.That(!s.Contains("SECRET") && !s.Contains("@example.com") && !s.Contains("what the user said") && !s.Contains("saat kaç"), "no words, no address and no key in " + Path.GetFileName(f)); }
        }

        static void Speed(Check c)
        {
            using (var w = new World(x => { Action<PretendCodex, Dictionary<string, object>> usual = x.On["thread/start"]; x.On["thread/start"] = delegate(PretendCodex p, Dictionary<string, object> m) { Thread.Sleep(40); usual(p, m); }; }))
            {
                w.M.Warm("KURALLAR", ""); c.That(Until(() => w.Starts > 0 && w.Now.To("thread/start").Count == 1), "warm"); Thread.Sleep(80); var all = new List<double>(); ModelRequest r = Question(); r.Turns[0].Jpeg = new byte[200000]; for (int i = 0; i < 15; i++) { var s = Stopwatch.StartNew(); w.M.Ask(r, null, CancellationToken.None); all.Add(s.Elapsed.TotalMilliseconds); Thread.Sleep(70); } all.Sort();
                Console.WriteLine("  asking through Codex adds " + all[7].ToString("0.0") + " ms (median of 15, with a picture)"); c.That(all[7] < 35, "the thread is there before the question: " + all[7]);
            }
        }
    }

    public static partial class DirectBrainTests
    {
        /// <summary>From the words of the user to the plan, through the whole brain.</summary>
        internal static void CodexWorks(Check c)
        {
            PretendCodex last = null; int starts = 0; Action<PretendCodex> set = delegate { }; Func<CodexModel> make = () => new CodexModel { Open = delegate(CancellationToken stop) { CodexServer s = CodexTests.Pair(out last); starts++; set(last); last.Start(); s.Ask("initialize", new Dictionary<string, object>(), 5000, stop); return s; } };
            BrainChoice.Disagree(); BrainChoice.Service = "chatgpt"; BrainChoice.Model("chatgpt", ""); var shell = new Shell(); bool yes = false; string asked = ""; Settings.Current.PrepareEarly = false; Settings.Current.Memory = false;
            using (var a = new Assistant(new Eyes(), new Hands(), new Intents(), new PlanMemory(), shell, new Speaker()) { Foreground = delegate { return new IntPtr(1); }, ProgramOf = delegate { return "test"; } })
            using (var b = new DirectBrain(a) { Make = s => make(), Ask = delegate(string q, Func<bool> over) { asked = q; return yes; } })
                try
                {
                    b.Apply(); Until(() => b.Model != null); b.Warm(); Thread.Sleep(50); c.Equal(0, starts, "before the yes nothing is started"); a.Submit("bir şeye bas", InputSource.Typed); c.That(Until(() => shell.Finals == 1) && starts == 0 && asked.Contains("Codex") && asked.Contains("OpenAI"), "a no: still nothing. " + asked);
                    yes = true; set = x => x.On["turn/start"] = (p, m) => p.Reply(m, "cli", "ck: A\n", "done"); a.Submit("bir şeye bas", InputSource.Typed); c.That(Until(() => shell.Finals == 2) && shell.Last.StartsWith("Done"), "a yes: done. " + shell.Last); c.That(b.Well && b.Count.Of("chatgpt") > 0, "ready, and counted"); c.Equal(BrainRules.Text, PretendCodex.P(last.To("thread/start")[0])["baseInstructions"], "with the rules of all brains");
                    last.On["turn/start"] = (p, m) => p.Begin(m); a.Submit("bir şeye daha bas", InputSource.Typed); Until(() => last.To("turn/start").Count == 2); a.Stop(""); c.That(Until(() => last.To("turn/interrupt").Count == 1), "Esc stops Codex as well");
                    BrainChoice.Service = "claude"; b.Apply(); c.That(Until(() => b.Model == null), "back to Claude"); int turns = last.To("turn/start").Count; Thread.Sleep(50); c.Equal(turns, last.To("turn/start").Count, "nothing more is asked");
                }
                finally { BrainChoice.Service = "claude"; BrainChoice.Disagree(); Settings.Current.Memory = true; Settings.Current.PrepareEarly = true; }
        }

#if !MAC
        /// <summary>The page with a Codex in every state it can be in. Also used to draw pictures of them.</summary>
        internal static void CodexStates(Action<string, SettingsWindow> each)
        {
            BrainDesk real = SettingsWindow.Desk; DirectBrain before = SettingsWindow.Direct; Func<List<string>> places = CodexProgram.Places; string count = Path.Combine(Settings.Home, "brain-count.txt"); File.WriteAllLines(count, new[] { DateTime.Now.ToString("yyyy-MM-dd"), "chatgpt 34" }); long later = ChatGptSignIn.Unix(DateTime.UtcNow.Date.AddDays(3).AddHours(11.5));
            Action<string, bool, Action<PretendCodex>, Action<SettingsWindow, DirectBrain, Desk>> one = delegate(string name, bool there, Action<PretendCodex> set, Action<SettingsWindow, DirectBrain, Desk> then)
            {
                CodexProgram.Places = () => there ? new List<string> { @"C:\codex.exe" } : new List<string>(); var d = new Desk();
                using (var a = new Assistant(new Eyes(), new Hands(), new Intents(), new PlanMemory(), new Shell(), new Speaker()) { Foreground = delegate { return new IntPtr(1); } })
                using (var b = new DirectBrain(a) { Make = s => new CodexModel { Open = delegate(CancellationToken stop) { PretendCodex p; CodexServer x = CodexTests.Pair(out p); p.Limits = "{\"limitId\":\"codex\",\"primary\":{\"usedPercent\":34,\"windowDurationMins\":300,\"resetsAt\":null},\"secondary\":{\"usedPercent\":12,\"windowDurationMins\":10080,\"resetsAt\":" + later + "}}"; set(p); p.Start(); x.Ask("initialize", new Dictionary<string, object>(), 5000, stop); return x; } } })
                    try
                    {
                        BrainChoice.Route = there ? "" : "codex"; BrainChoice.Model("chatgpt", ""); BrainChoice.Agree("chatgpt"); BrainChoice.Service = "chatgpt"; BrainDesk desk = d.Make(); desk.Codex = () => b.Model as CodexModel; desk.PickCodex = () => @"C:\Tools\ChatGPT.exe"; SettingsWindow.Desk = desk; SettingsWindow.Direct = b; b.Apply(); Until(() => b.Model != null && (!there || name.StartsWith("codex-basliyor") || b.Trouble != null || ((CodexModel)b.Model).Kind != null && (((CodexModel)b.Model).Kind != "chatgpt" || b.Models != null && ((CodexModel)b.Model).Windows.Count > 0)));
                        var w = new SettingsWindow(new SettingsOptions()); w.Go("claude"); if (then != null) then(w, b, d); each(name, w); if (w.brainWork != null) w.brainWork.Cancel();
                    }
                    finally { BrainChoice.Service = "claude"; BrainChoice.Route = ""; }
            };
            try
            {
                one("codex-yok", false, delegate { }, null); one("codex-yanlis-dosya", false, delegate { }, (w, b, d) => Press(w, L2("Dosyayı göster", "Show the file"))); one("codex-basliyor", true, p => p.On["account/read"] = delegate { }, null); one("codex-giris", true, p => p.Type = "", null);
                one("codex-bekliyor", true, delegate(PretendCodex p) { p.Type = ""; p.On["account/login/start"] = (x, m) => x.Answer(m, "{\"type\":\"chatgpt\",\"loginId\":\"L\",\"authUrl\":\"https://auth.openai.com/x\"}"); }, (w, b, d) => { Press(w, "Continue with ChatGPT"); Pump(() => d.Links.Count == 1 && w.Controls().Count() > 0); Pump(() => false, 60); });
                one("codex-anahtar", true, p => p.Type = "apiKey", null); one("codex-hazir", true, delegate { }, null); one("codex-sirket", true, delegate(PretendCodex p) { p.PlanType = "team"; p.Mail = "ekip@example.com"; }, null); one("codex-modeller", true, delegate { }, (w, b, d) => Press(w, L2("Değiştir", "Change")));
                one("codex-sinir", true, p => p.On["turn/start"] = (x, m) => x.End(PretendCodex.Of(m), x.Begin(m), "failed", "{\"message\":\"x\",\"codexErrorInfo\":\"usageLimitExceeded\"}"), (w, b, d) => { ((Suzul.Assistant)typeof(DirectBrain).GetField("assistant", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(b)).Submit("bir iş", InputSource.Typed); Until(() => b.Trouble != null); w.Go("claude"); });
                one("codex-soru", true, delegate { }, (w, b, d) => { Press(w, L2("Kullanmayı bırak", "Stop using it")); Press(w, L2("ChatGPT ile giriş", "Sign in with ChatGPT")); }); one("codex-eski", true, p => p.On["model/list"] = (x, m) => x.Error(m, -32601), null); one("codex-kapandi", true, p => p.On["initialize"] = (x, m) => x.Dispose(), null); one("codex-kredi", true, p => p.Limits = "{\"limitId\":\"codex\",\"primary\":{\"usedPercent\":100,\"windowDurationMins\":300,\"resetsAt\":" + later + "},\"credits\":{\"hasCredits\":true,\"unlimited\":false,\"balance\":\"9\"}}", null); one("codex-dogrudan", true, delegate { }, (w, b, d) => { BrainChoice.Route = "direct"; w.Go("claude"); });
            }
            finally { SettingsWindow.Desk = real; SettingsWindow.Direct = before; CodexProgram.Places = places; BrainChoice.Disagree(); if (File.Exists(count)) File.Delete(count); }
        }
#endif

#if !MAC
        internal static void CodexPages(Check c)
        {
            Exception bad = null; var t = new Thread(delegate() { try { CodexPageParts(c); } catch (Exception x) { bad = x; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); c.That(bad == null, "the page: " + bad);
        }
#else
        internal static void CodexPages(Check c) { }
#endif
#if !MAC
        static string Seen(SettingsWindow w) { var b = new StringBuilder(); Action<System.Windows.DependencyObject> walk = null; walk = delegate(System.Windows.DependencyObject o) { var t = o as System.Windows.Controls.TextBlock; if (t != null && t.Visibility == System.Windows.Visibility.Visible) b.Append(t.Text).Append('\n'); foreach (object x in System.Windows.LogicalTreeHelper.GetChildren(o)) if (x is System.Windows.DependencyObject) walk((System.Windows.DependencyObject)x); }; walk((System.Windows.DependencyObject)w.Root.FindName("PageHost")); return b.ToString(); }
        static void CodexPageParts(Check c)
        {
            FindUi(); Theme.Force(ThemeKind.Light, false); var pages = new Dictionary<string, string>();
            try { foreach (string language in new[] { "tr", "en" }) { Settings.Current.Language = language; CodexStates(delegate(string name, SettingsWindow w) { w.Root.Measure(new System.Windows.Size(720, 480)); w.Root.Arrange(new System.Windows.Rect(0, 0, 720, 480)); foreach (System.Windows.Controls.Control x in w.Controls()) if (NameOf(x).Trim().Length == 0) c.That(false, "a control without a name on " + name + ": " + x); pages[name + "-" + language] = Seen(w); }); } } finally { Settings.Current.Language = "tr"; }
            Action<string, string> has = delegate(string page, string words) { string s; c.That(pages.TryGetValue(page, out s) && s.Contains(words), page + " says “" + words + "”: " + s); }; c.Equal(30, pages.Count, "every state in both languages");
            has("codex-yok-tr", "Codex bulunamadı"); has("codex-yanlis-dosya-tr", "Bu codex.exe değil."); has("codex-basliyor-tr", "Codex başlatılıyor."); has("codex-giris-tr", "Hesabına bağlan"); has("codex-anahtar-tr", "API anahtarı kullanıyor"); has("codex-hazir-tr", "deniz@example.com"); has("codex-hazir-tr", "Codex girişin durur"); has("codex-hazir-tr", "5 saatlik hak: %34"); has("codex-hazir-tr", "Hazır\n"); has("codex-sirket-tr", "yöneticisi karar verir"); has("codex-sirket-en", "Business plan"); has("codex-sinir-tr", "Kullanım sınırına gelindi"); has("codex-eski-tr", "güncelle"); has("codex-eski-tr", "Olmadı"); has("codex-giris-tr", "Önce hesabına bağlan."); has("codex-soru-tr", "Codex programı"); has("codex-soru-tr", "yalnızca sen açarsan"); has("codex-kapandi-tr", "beklenmedik şekilde kapandı"); has("codex-kapandi-tr", "Olmadı"); has("codex-kredi-tr", "Kredimi de kullan"); c.That(!pages["codex-hazir-tr"].Contains("Kredimi"), "nothing about credits when there are none"); has("codex-bekliyor-tr", "seni bekliyorum"); has("codex-dogrudan-tr", "Süzül OpenAI'ye kendisi bağlanır"); c.That(!pages["codex-hazir-tr"].Contains("yöneticisi"), "a plan of one's own needs no word about a company");
            CodexPresses(c);
        }
#else
        static void CodexPageParts(Check c) { }
#endif
#if !MAC
        /// <summary>The presses: stop using it, the quick way, the other way, the file.</summary>
        static void CodexPresses(Check c)
        {
            CodexStates(delegate(string name, SettingsWindow w)
            {
                Func<string, bool> has = n => w.Controls().Any(x => NameOf(x) == n);
                if (name == "codex-hazir") { var fast = w.Controls().OfType<System.Windows.Controls.CheckBox>().Single(x => NameOf(x) == "Daha hızlı"); c.That(fast.IsChecked == false, "the quick way is off"); fast.IsChecked = true; fast.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); c.That(BrainChoice.Fast, "one press"); BrainChoice.Fast = false; Press(w, "Kullanmayı bırak"); c.That(BrainChoice.Service == "claude" && !BrainChoice.Agreed("chatgpt"), "stopped: Claude thinks again, and the next time there is a question"); Press(w, "ChatGPT ile giriş"); c.That(has("Evet, kullan"), "that is this one"); }
                if (name == "codex-kredi") { var own = w.Controls().OfType<System.Windows.Controls.CheckBox>().Single(x => NameOf(x) == "Kredimi de kullan"); c.That(own.IsChecked == false, "credits are not touched at first"); own.IsChecked = true; own.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); c.That(BrainChoice.Credits, "one press allows it"); BrainChoice.Credits = false; }
                if (name == "codex-giris") { Press(w, "Doğrudan"); c.Equal("direct", BrainChoice.Route, "the other way"); c.That(has("Continue with ChatGPT"), "with its own sign-in"); Press(w, "Codex ile"); c.Equal("codex", BrainChoice.Route, "and back"); }
                if (name == "codex-yok") { SettingsWindow.Desk.PickCodex = () => @"C:\Tools\codex.exe"; Press(w, "Dosyayı göster"); c.Equal(@"C:\Tools\codex.exe", Settings.Current.BrainCodex, "a file the user shows"); Settings.Current.BrainCodex = ""; }
            });
        }
#else
        static void CodexPresses(Check c) { }
#endif
    }
}
