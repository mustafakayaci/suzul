// The services with a key and the model on this PC, against pretend servers on 127.0.0.1 that answer like the documentation. No request leaves this PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;

namespace Suzul
{
    static class ModelTests
    {
        const string OpenAiKey = "sk-proj-PRETEND0000000000000000", ClaudeKey = "sk-ant-api03-PRETEND0000000000", GoogleKey = "AIzaPRETEND00000000000000000", RouterKey = "sk-or-v1-PRETEND000000000000";
        static Check check;

        public static void Run(Check c)
        {
            check = c; KeyModel.ShortWaitMs = 40; Kept(); Reader(); Shapes(); Asked(); Answers(); Troubles(); Again(); Way(); Stops(); Lists(); Local(); Secure(); Quick();
        }

        // ---------------------------------------------------------------- the pretend server

        sealed class Asked1 { public string Method, Path, Head, Body; public object Json; public string Header(string n) { foreach (string l in Head.Split('\n')) if (l.StartsWith(n + ":", StringComparison.OrdinalIgnoreCase)) return l.Substring(n.Length + 1).Trim(); return ""; } }

        sealed class Pretend : IDisposable
        {
            readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0); readonly Action<Asked1, Stream> answer; readonly X509Certificate2 certificate; volatile bool over; readonly List<TcpClient> open = new List<TcpClient>();
            public int Connections; public bool HangsUp; public readonly List<Asked1> Asked = new List<Asked1>(); public string Root;
            public Pretend(Action<Asked1, Stream> answer, X509Certificate2 certificate = null)
            {
                this.answer = answer; this.certificate = certificate; listener.Start(); Root = (certificate == null ? "http" : "https") + "://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
                new Thread(delegate() { try { while (true) { TcpClient t = listener.AcceptTcpClient(); lock (open) open.Add(t); Interlocked.Increment(ref Connections); new Thread(delegate() { Serve(t); }) { IsBackground = true }.Start(); } } catch (SocketException) { } catch (InvalidOperationException) { } }) { IsBackground = true }.Start();
            }
            void Serve(TcpClient t)
            {
                try
                {
                    t.NoDelay = true; Stream s = t.GetStream(); if (certificate != null) { var tls = new SslStream(s); tls.AuthenticateAsServer(certificate); s = tls; }
                    while (!over)
                    {
                        var head = new List<byte>(); int b; while ((b = s.ReadByte()) >= 0) { head.Add((byte)b); int n = head.Count; if (n > 3 && head[n - 1] == 10 && head[n - 3] == 10) break; } if (b < 0) return;
                        var a = new Asked1 { Head = Encoding.ASCII.GetString(head.ToArray()) }; string[] first = a.Head.Split(' '); a.Method = first[0]; a.Path = first[1]; int length; int.TryParse(a.Header("Content-Length"), out length); var body = new byte[length]; for (int i = 0; i < length;) { int n = s.Read(body, i, length - i); if (n <= 0) return; i += n; }
                        a.Body = Encoding.UTF8.GetString(body); a.Json = Json.Try(a.Body); lock (Asked) Asked.Add(a); answer(a, s); s.Flush(); if (HangsUp) return;
                    }
                }
                catch (IOException) { } catch (ObjectDisposedException) { } catch (System.Security.Authentication.AuthenticationException) { } finally { t.Close(); }
            }
            public Asked1 Last { get { lock (Asked) return Asked[Asked.Count - 1]; } }
            public int Count { get { lock (Asked) return Asked.Count; } }
            public void Dispose() { over = true; listener.Stop(); lock (open) foreach (TcpClient t in open) t.Close(); }
        }
        static void Write(Stream s, string text) { byte[] b = Encoding.UTF8.GetBytes(text); s.Write(b, 0, b.Length); s.Flush(); }
        static void Whole(Stream s, int status, string body, string more = "", string type = "application/json") { byte[] b = Encoding.UTF8.GetBytes(body); Write(s, "HTTP/1.1 " + status + " X\r\nContent-Type: " + type + "\r\n" + more + "Content-Length: " + b.Length + "\r\n\r\n" + body); }
        const string StreamHead = "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nTransfer-Encoding: chunked\r\n\r\n";
        /// <summary>Events, cut into pieces of so many bytes, also in the middle of a letter.</summary>
        static void Events(Stream s, string events, int piece = 7, bool end = true)
        {
            Write(s, StreamHead); byte[] b = Encoding.UTF8.GetBytes(events);
            for (int i = 0; i < b.Length; i += piece) { int n = Math.Min(piece, b.Length - i); Write(s, n.ToString("x") + "\r\n"); s.Write(b, i, n); Write(s, "\r\n"); }
            if (end) Write(s, "0\r\n\r\n"); else throw new IOException("cut on purpose");
        }

        static string OpenAiSays(string text) { return "event: response.created\ndata: {\"type\":\"response.created\",\"response\":{\"status\":\"in_progress\"}}\n\nevent: response.output_item.added\ndata: {\"type\":\"response.output_item.added\",\"output_index\":0,\"item\":{\"type\":\"reasoning\"}}\n\n" + Pieces(text, p => "event: response.output_text.delta\ndata: {\"type\":\"response.output_text.delta\",\"output_index\":1,\"delta\":" + p + "}\n\n") + "event: response.completed\ndata: {\"type\":\"response.completed\",\"response\":{\"status\":\"completed\"}}\n\n"; }
        static string ClaudeSays(string text, string stop = "end_turn") { return "event: message_start\ndata: {\"type\":\"message_start\",\"message\":{\"content\":[]}}\n\nevent: ping\ndata: {\"type\": \"ping\"}\n\nevent: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":0,\"delta\":{\"type\":\"thinking_delta\",\"thinking\":\"secret thought\"}}\n\n" + Pieces(text, p => "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"index\":1,\"delta\":{\"type\":\"text_delta\",\"text\":" + p + "}}\n\n") + "event: message_delta\ndata: {\"type\":\"message_delta\",\"delta\":{\"stop_reason\":\"" + stop + "\"}}\n\nevent: message_stop\ndata: {\"type\":\"message_stop\"}\n\n"; }
        static string GeminiSays(string text, string status = "completed") { return "event: interaction.created\ndata: {\"interaction\":{\"status\":\"in_progress\"},\"event_type\":\"interaction.created\"}\n\nevent: step.delta\ndata: {\"index\":0,\"delta\":{\"signature\":\"x\",\"type\":\"thought_signature\"},\"event_type\":\"step.delta\"}\n\n" + Pieces(text, p => "event: step.delta\ndata: {\"index\":1,\"delta\":{\"text\":" + p + ",\"type\":\"text\"},\"event_type\":\"step.delta\"}\n\n") + "event: interaction.completed\ndata: {\"interaction\":{\"status\":\"" + status + "\"},\"event_type\":\"interaction.completed\"}\n\nevent: done\ndata: [DONE]\n\n"; }
        static string ChatSays(string text, string finish = "stop") { return ": OPENROUTER PROCESSING\n\n" + Pieces(text, p => "data: {\"object\":\"chat.completion.chunk\",\"choices\":[{\"index\":0,\"delta\":{\"content\":" + p + "},\"finish_reason\":null}]}\n\n") + "data: {\"choices\":[{\"index\":0,\"delta\":{\"content\":\"\"},\"finish_reason\":\"" + finish + "\"}]}\n\ndata: {\"choices\":[],\"usage\":{\"total_tokens\":5}}\n\ndata: [DONE]\n\n"; }
        static string OllamaSays(string text, string reason = "stop") { return Pieces(text, p => "{\"model\":\"m\",\"message\":{\"role\":\"assistant\",\"content\":" + p + "},\"done\":false}\n") + "{\"model\":\"m\",\"message\":{\"role\":\"assistant\",\"content\":\"\"},\"done\":true,\"done_reason\":\"" + reason + "\"}\n"; }
        static string Pieces(string text, Func<string, string> each) { var b = new StringBuilder(); for (int i = 0, n; i < text.Length; i += n) { n = Math.Min(5, text.Length - i); if (char.IsHighSurrogate(text[i + n - 1])) n++; b.Append(each(Encoding.UTF8.GetString(Json.Bytes(text.Substring(i, n))))); } return b.ToString(); }

        sealed class Kind { public string Name, Key, Path; public Func<KeyModel> Make; public Func<string, string> Says; }
        static readonly Kind[] kinds =
        {
            new Kind { Name = "openai", Key = OpenAiKey, Path = "/v1/responses", Make = () => new OpenAi(), Says = OpenAiSays },
            new Kind { Name = "anthropic", Key = ClaudeKey, Path = "/v1/messages", Make = () => new Anthropic(), Says = t => ClaudeSays(t) },
            new Kind { Name = "gemini", Key = GoogleKey, Path = "/v1/interactions", Make = () => new Gemini(), Says = t => GeminiSays(t) },
            new Kind { Name = "openrouter", Key = RouterKey, Path = "/api/v1/chat/completions", Make = () => new OpenRouter(), Says = t => ChatSays(t) },
        };
        static KeyModel At(Kind k, string root) { ModelServices.SaveKey(k.Name, k.Key); KeyModel m = k.Make(); m.Root = root; return m; }
        static ModelRequest Question(string text = "Hesap makinesini aç", string model = "some-model") { var r = new ModelRequest { Model = model, Rules = "You are the brain." }; r.Turns.Add(new ModelTurn { FromUser = true, Text = text }); return r; }
        static ModelException Fails(Action a) { try { a(); return null; } catch (ModelException e) { return e; } }
        const string Plan = "open: Hesap Makinesi\nclick: Yedi\nsay: Çok güzel, ığüşöç 😀 \"tamam\"";

        // ---------------------------------------------------------------- keys on the disk

        static void Kept()
        {
            string folder = Path.Combine(Settings.Home, "secrets"); check.Equal(null, Secrets.Get("a-key"), "no secret yet"); check.That(!Secrets.Has("a-key"), "Has without one");
            Secrets.Set("a-key", "first ığü secret"); check.Equal("first ığü secret", Secrets.Get("a-key"), "a secret comes back"); Secrets.Set("a-key", "second"); check.Equal("second", Secrets.Get("a-key"), "a newer one takes its place");
            string file = Path.Combine(folder, "a-key.bin"); check.That(!Encoding.UTF8.GetString(File.ReadAllBytes(file)).Contains("second"), "the file does not show it"); check.Equal(1, Directory.GetFiles(folder).Length, "no pieces are left");
            File.Copy(file, Path.Combine(folder, "b-key.bin")); ModelException e = Fails(() => Secrets.Get("b-key")); check.That(e != null && e.Trouble == ModelTrouble.Key, "a file under another name does not open");
            File.WriteAllBytes(file, new byte[] { 1, 2, 3 }); e = Fails(() => Secrets.Get("a-key")); check.That(e != null && e.Trouble == ModelTrouble.Key, "a damaged file is said, not hidden"); Secrets.Set("a-key", "third"); check.Equal("third", Secrets.Get("a-key"), "and can be replaced");
            Secrets.Set("a-key", ""); check.That(!Secrets.Has("a-key"), "an empty one removes it"); Secrets.Delete("a-key"); Secrets.Delete("b-key");
            foreach (string bad in new[] { "", "..\\x", "a/b", "A", "a.b", null }) { bool no = false; try { Secrets.Get(bad); } catch (ArgumentException) { no = true; } check.That(no, "the name is refused: " + bad); }
            var threads = Enumerable.Range(0, 6).Select(i => new Thread(() => { for (int n = 0; n < 15; n++) { Secrets.Set("busy", "value " + i); string v = Secrets.Get("busy"); if (v == null || !v.StartsWith("value ")) check.That(false, "many at once: " + v); } })).ToList(); threads.ForEach(t => t.Start()); threads.ForEach(t => t.Join()); check.That(Secrets.Get("busy").StartsWith("value "), "many at once"); Secrets.Delete("busy");
        }

        // ---------------------------------------------------------------- events

        static void Reader()
        {
            string text = "\uFEFF: hello\r\nevent: a\r\ndata: {\"x\":\"çığ😀\"}\r\n\r\ndata:one\ndata: two\nid: 7\nretry: 5\n\n\n\nevent: nothing\n\nevent: b\rdata\rdata:  x\r\rdata: last\n\n"; byte[] all = Encoding.UTF8.GetBytes(text); string want = "a|{\"x\":\"çığ😀\"} # |one\ntwo # b|\n x # |last";
            for (int cut = 0; cut <= all.Length; cut++)
            {
                var got = new List<string>(); var r = new EventReader(false, (n, d) => { got.Add(n + "|" + d); return false; }); r.Feed(all, cut); r.Feed(all.Skip(cut).ToArray(), all.Length - cut); r.End(); string s = string.Join(" # ", got); if (s != want) { check.Equal(want, s, "events cut at " + cut); break; }
            }
            var each = new List<string>(); var one = new EventReader(false, (n, d) => { each.Add(n + "|" + d); return false; }); foreach (byte b in all) one.Feed(new[] { b }, 1); one.End(); check.Equal(want, string.Join(" # ", each), "events byte by byte");
            var open = new List<string>(); var o = new EventReader(false, (n, d) => { open.Add(d); return true; }); byte[] rest = Encoding.UTF8.GetBytes("data: [DONE]"); check.That(!o.Feed(rest, rest.Length) && o.End() && open[0] == "[DONE]", "the last empty line may be missing");
            var lines = new List<string>(); var l = new EventReader(true, (n, d) => { lines.Add(d); return false; }); byte[] two = Encoding.UTF8.GetBytes("{\"a\":1}\r\n\n{\"a\":2}"); foreach (byte b in two) l.Feed(new[] { b }, 1); l.End(); check.Equal("{\"a\":1};{\"a\":2}", string.Join(";", lines), "one object per line");
        }

        // ---------------------------------------------------------------- what a key looks like

        static void Shapes()
        {
            foreach (Kind k in kinds) { check.Equal(null, ModelServices.Wrong(k.Name, k.Key), k.Name + " takes its own key"); check.Equal(null, ModelServices.Wrong(k.Name, "  " + k.Key + "\r\n"), k.Name + ": spaces around it are fine"); foreach (Kind other in kinds) if (other != k) { string w = ModelServices.Wrong(k.Name, other.Key); check.That(w != null && w.ToLowerInvariant().Contains(other.Name) && !w.Contains("PRETEND"), k.Name + " names the owner of a key of " + other.Name + ": " + w); } }
            check.Equal(null, ModelServices.Wrong("gemini", "AQ.PRETEND000000000000000"), "the newer keys of Google"); check.Equal(null, ModelServices.Wrong("openai", "sk-PRETEND000000000000000"), "the older keys of OpenAI");
            foreach (string s in new[] { "sk-ant-oat01-PRETEND000000000", "sk-ant-ort01-PRETEND000000000", "sk-ant-admin01-PRETEND0000000", "sk-admin-PRETEND00000000000", "eyJhbGciOiJSUzI1NiIsInR5cCI6IkpXVCJ9", "gsk_PRETEND00000000000000", "", "   ", "sk-ab", "sk-proj-abc def0000000000000", "sk-proj-ığü000000000000000" }) foreach (string service in new[] { "openai", "anthropic" }) check.That(ModelServices.Wrong(service, s) != null, service + " refuses " + s);
            check.Equal(null, ModelServices.Wrong("local", "sk-1234"), "a server on this PC may want any key"); check.That(ModelServices.Wrong("local", ClaudeKey) != null && ModelServices.Wrong("local", OpenAiKey) != null, "but not one of a big service");
            using (var p = new Pretend((a, s) => Whole(s, 200, "{\"data\":[]}"))) { KeyModel m = At(kinds[0], p.Root); ModelException e = Fails(() => m.Check(ClaudeKey, CancellationToken.None)); check.That(e != null && e.Trouble == ModelTrouble.Key && p.Count == 0, "a key of another service is not sent"); }
            bool threw = false; try { ModelServices.Make("nobody"); } catch (ArgumentException) { threw = true; } check.That(threw, "an unknown service");
            foreach (string s in new[] { "chatgpt", "openai", "anthropic", "gemini", "openrouter", "local" }) using (IModel m = ModelServices.Make(s)) { check.Equal(s, m.Service, "the factory makes " + s); check.That(s == "chatgpt" || m is IKeyModel && ModelServices.Cost(s).Length > 0, s + " has words"); }
        }

        // ---------------------------------------------------------------- what is sent

        static void Asked()
        {
            foreach (Kind k in kinds) using (var p = new Pretend((a, s) => Events(s, k.Says("tamam"))))
            {
                KeyModel m = At(k, p.Root); ModelRequest r = Question("ilk söz"); r.MostTokens = 900; r.Turns.Add(new ModelTurn { Text = "look" }); r.Turns.Add(new ModelTurn { FromUser = true, Text = "bu ekranda <ne> var", Jpeg = new byte[] { 0xFF, 0xD8, 0xFF, 1 } });
                m.Ask(r, null, CancellationToken.None); Asked1 a = p.Last; object b = a.Json; string n = k.Name + ": ";
                check.Equal("POST " + k.Path, a.Method + " " + a.Path, n + "address"); check.That(!a.Path.Contains("PRETEND") && !a.Body.Contains("PRETEND"), n + "the key is only in a header"); check.Equal("some-model", Json.Text(b, "model"), n + "model"); check.That(Json.Yes(b, "stream"), n + "stream"); check.That(a.Header("User-Agent").StartsWith("Suzul/"), n + "says who asks"); check.That(a.Body.IndexOf("temperature", StringComparison.Ordinal) < 0, n + "no field that newer models refuse"); check.That(a.Header("Expect").Length == 0, n + "no waiting for 100-continue");
                const string picture = "/9j/AQ==";
                if (k.Name == "openai")
                {
                    object[] i = Json.List(b, "input"); check.Equal("Bearer " + k.Key, a.Header("Authorization"), n + "key"); check.That(Json.At(b, "store") is bool && !Json.Yes(b, "store"), n + "nothing is stored"); check.Equal("low", Json.Text(b, "reasoning", "effort"), n + "little thinking"); check.Equal(2900.0, Json.Number(b, "max_output_tokens"), n + "longest answer");
                    check.Equal("developer,user,assistant,user", string.Join(",", i.Select(x => Json.Text(x, "role"))), n + "turns"); check.Equal("You are the brain.", Json.Text(Json.List(i[0], "content")[0], "text"), n + "manual"); check.Equal("data:image/jpeg;base64," + picture, Json.Text(Json.List(i[3], "content")[0], "image_url"), n + "picture"); check.Equal("bu ekranda <ne> var", Json.Text(Json.List(i[3], "content")[1], "text"), n + "words"); check.That(Json.At(b, "prompt_cache_options") == null, n + "no mark for a model that may not know it");
                    m.Ask(Question("x", "gpt-6.1-terra"), null, CancellationToken.None); check.That(Json.Text(Json.List(Json.List(p.Last.Json, "input")[0], "content")[0], "prompt_cache_breakpoint", "mode") == "explicit" && Json.Text(p.Last.Json, "prompt_cache_options", "mode") == "explicit", n + "the manual is marked from GPT-5.6 on"); m.Ask(Question("x", "gpt-5.5"), null, CancellationToken.None); check.That(!p.Last.Body.Contains("prompt_cache_breakpoint"), n + "and not before");
                }
                else if (k.Name == "anthropic")
                {
                    object[] i = Json.List(b, "messages"); check.Equal(k.Key, a.Header("x-api-key"), n + "key"); check.Equal("2026-10-21", a.Header("anthropic-version"), n + "version"); check.Equal("low", Json.Text(b, "output_config", "effort"), n + "little thinking"); check.Equal(2900.0, Json.Number(b, "max_tokens"), n + "longest answer"); check.That(Json.At(b, "thinking") == null, n + "thinking cannot be switched off");
                    check.Equal("ephemeral", Json.Text(Json.List(b, "system")[0], "cache_control", "type"), n + "the manual stays ready"); check.Equal("user,assistant,user", string.Join(",", i.Select(x => Json.Text(x, "role"))), n + "turns"); check.Equal(picture, Json.Text(Json.List(i[2], "content")[0], "source", "data"), n + "picture"); check.Equal("image/jpeg", Json.Text(Json.List(i[2], "content")[0], "source", "media_type"), n + "kind of picture");
                    m.Ask(Question("x", ""), null, CancellationToken.None); check.Equal("claude-sonnet-5-6", Json.Text(p.Last.Json, "model"), n + "the usual model");
                }
                else if (k.Name == "gemini")
                {
                    object[] i = Json.List(b, "input"); check.Equal(k.Key, a.Header("x-goog-api-key"), n + "key"); check.That(Json.At(b, "store") is bool && !Json.Yes(b, "store"), n + "nothing is stored"); check.Equal("low", Json.Text(b, "generation_config", "thinking_level"), n + "little thinking"); check.Equal(2900.0, Json.Number(b, "generation_config", "max_output_tokens"), n + "longest answer"); check.Equal("You are the brain.", Json.Text(b, "system_instruction"), n + "manual");
                    check.Equal("user_input,model_output,user_input", string.Join(",", i.Select(x => Json.Text(x, "type"))), n + "turns"); check.Equal(picture, Json.Text(Json.List(i[2], "content")[0], "data"), n + "picture");
                }
                else
                {
                    object[] i = Json.List(b, "messages"); check.Equal("Bearer " + k.Key, a.Header("Authorization"), n + "key"); check.Equal("low", Json.Text(b, "reasoning", "effort"), n + "little thinking"); check.Equal("system,user,assistant,user", string.Join(",", i.Select(x => Json.Text(x, "role"))), n + "turns"); check.Equal("data:image/jpeg;base64," + picture, Json.Text(Json.List(i[3], "content")[1], "image_url", "url"), n + "picture after the words"); check.That(!a.Body.Contains("cache_control"), n + "no mark for others");
                    m.Ask(Question("x", "anthropic/claude-sonnet-5.5"), null, CancellationToken.None); check.That(p.Last.Body.Contains("cache_control"), n + "Claude gets the mark"); check.That(Json.Text(p.Last.Json, "session_id").StartsWith("suzul-"), n + "one session");
                }
                bool wrong = false; var bad = Question(); bad.Turns.Add(new ModelTurn { Text = "x" }); try { m.Ask(bad, null, CancellationToken.None); } catch (ArgumentException) { wrong = true; } check.That(wrong, n + "the last turn is of the user");
            }
            using (var p = new Pretend((a, s) => Events(s, OpenAiSays("x")))) { KeyModel m = At(kinds[0], p.Root); ModelServices.ForgetKey("openai"); ModelException e = Fails(() => m.Ask(Question(), null, CancellationToken.None)); check.That(!m.Ready && e != null && e.Trouble == ModelTrouble.Key && p.Count == 0, "without a key nobody is asked"); }
        }

        // ---------------------------------------------------------------- what comes back

        static void Answers()
        {
            foreach (Kind k in kinds) foreach (int piece in new[] { 1, 2, 3, 13, 100000 }) using (var p = new Pretend((a, s) => Events(s, k.Says(Plan), piece)))
            {
                var seen = new List<string>(); KeyModel m = At(k, p.Root); string got = m.Ask(Question(), t => seen.Add(t), CancellationToken.None); check.Equal(Plan, got, k.Name + " in pieces of " + piece); check.That(seen.Count > 3 && seen.Last() == Plan && seen.Zip(seen.Skip(1), (x, y) => y.StartsWith(x) && y.Length > x.Length).All(x => x), k.Name + ": it grows");
            }
            Ends("openai", "event: response.output_text.delta\ndata: {\"type\":\"response.output_text.delta\",\"delta\":\"ab\"}\n\ndata: {\"type\":\"response.incomplete\",\"response\":{\"incomplete_details\":{\"reason\":\"max_output_tokens\"}}}\n\n", ModelTrouble.TooLong);
            Ends("openai", "data: {\"type\":\"response.incomplete\",\"response\":{\"incomplete_details\":{\"reason\":\"content_filter\"}}}\n\n", ModelTrouble.Refused); Ends("openai", "data: {\"type\":\"response.refusal.delta\",\"delta\":\"I cannot\"}\n\ndata: {\"type\":\"response.completed\"}\n\n", ModelTrouble.Refused);
            Ends("openai", "data: {\"type\":\"response.failed\",\"response\":{\"error\":{\"code\":\"rate_limit_exceeded\",\"message\":\"m\"}}}\n\n", ModelTrouble.Limit); Ends("openai", "data: {\"type\":\"error\",\"code\":\"server_error\",\"message\":\"m\"}\n\n", ModelTrouble.Busy); Ends("openai", "data: {\"type\":\"response.failed\",\"response\":{\"error\":{\"code\":\"invalid_prompt\"}}}\n\n", ModelTrouble.Refused);
            Ends("anthropic", ClaudeSays("half", "max_tokens"), ModelTrouble.TooLong); Ends("anthropic", ClaudeSays("", "refusal"), ModelTrouble.Refused); Ends("anthropic", ClaudeSays("half", "refusal"), ModelTrouble.Refused); Ends("anthropic", ClaudeSays("half", "model_context_window_exceeded"), ModelTrouble.TooLong); Ends("anthropic", "event: error\ndata: {\"type\": \"error\", \"error\": {\"type\": \"overloaded_error\", \"message\": \"Overloaded\"}}\n\n", ModelTrouble.Busy);
            Ends("gemini", GeminiSays("half", "incomplete"), ModelTrouble.TooLong); Ends("gemini", "event: error\ndata: {\"error\":{\"message\":\"m\",\"code\":\"safety\"},\"event_type\":\"error\"}\n\n", ModelTrouble.Refused); Ends("gemini", "event: error\ndata: {\"error\":{\"message\":\"m\",\"code\":\"quota_exceeded\"},\"event_type\":\"error\"}\n\n", ModelTrouble.Limit); Ends("gemini", "data: {\"error\":{\"message\":\"Deadline\",\"code\":\"gateway_timeout\"},\"event_type\":\"error\"}\n\n", ModelTrouble.Busy);
            Ends("openrouter", ChatSays("half", "length"), ModelTrouble.TooLong); Ends("openrouter", ChatSays("", "content_filter"), ModelTrouble.Refused); Ends("openrouter", "data: {\"error\":{\"code\":429,\"message\":\"m\",\"metadata\":{\"error_type\":\"rate_limit_exceeded\"}},\"choices\":[{\"index\":0,\"delta\":{\"content\":\"\"},\"finish_reason\":\"error\"}]}\n\n", ModelTrouble.Limit); Ends("openrouter", "data: {\"error\":{\"code\":402,\"message\":\"m\"}}\n\n", ModelTrouble.Money);
            foreach (Kind k in kinds) { Ends(k.Name, k.Says(""), ModelTrouble.Other); Ends(k.Name, "data: {\"broken\n\n", ModelTrouble.Offline); Ends(k.Name, "", ModelTrouble.Offline); Ends(k.Name, "data: [1,2]\n\ndata: {}\n\ndata: \"x\"\n\n", ModelTrouble.Offline); }
            using (var p = new Pretend((a, s) => Events(s, "data: {\"type\":\"response.output_item.added\",\"output_index\":0,\"item\":{\"type\":\"message\",\"phase\":\"commentary\"}}\n\ndata: {\"type\":\"response.output_text.delta\",\"output_index\":0,\"delta\":\"I will look\"}\n\n" + OpenAiSays("done")))) check.Equal("done", At(kinds[0], p.Root).Ask(Question(), null, CancellationToken.None), "remarks on the way are not the plan");
            check.Equal("yes", Chat.WithoutThoughts("<think>no\nno</think>\n\nyes"), "thoughts are cut off"); check.Equal("", Chat.WithoutThoughts("<think>not yet"), "open thoughts"); check.Equal("", Chat.WithoutThoughts("<thi"), "a begun mark"); check.Equal("a <think> b", Chat.WithoutThoughts("a <think> b"), "only in front");
        }
        static void Ends(string service, string events, ModelTrouble want)
        {
            Kind k = kinds.First(x => x.Name == service); using (var p = new Pretend((a, s) => Events(s, events))) { ModelException e = Fails(() => At(k, p.Root).Ask(Question(), null, CancellationToken.None)); check.Equal(want, e == null ? (object)"no trouble" : e.Trouble, service + ": " + events.Substring(0, Math.Min(90, events.Length)).Replace("\n", " ")); if (e != null) Clean(e, service); }
        }
        /// <summary>Neither the user nor the log may see a key or the words of a server.</summary>
        static void Clean(ModelException e, string where) { string all = e.ToString(); check.That(!all.Contains("PRETEND") && !all.Contains("SERVERWORDS") && e.Message.Length > 10 && !e.Message.Contains("{"), where + ": clean words: " + e.Message); }

        // ---------------------------------------------------------------- refusals of the server

        static void Troubles()
        {
            Status("openai", 401, "{\"error\":{\"message\":\"Incorrect API key provided: SERVERWORDS\",\"type\":\"invalid_request_error\",\"code\":\"invalid_api_key\"}}", ModelTrouble.Key); Status("openai", 429, "{\"error\":{\"message\":\"SERVERWORDS\",\"type\":\"insufficient_quota\",\"code\":\"credit_balance_exhausted\"}}", ModelTrouble.Money); Status("openai", 429, "{\"error\":{\"message\":\"m\",\"type\":\"insufficient_quota\",\"code\":\"something_new\"}}", ModelTrouble.Money); Status("openai", 429, "{\"error\":{\"code\":\"project_spend_limit_exceeded\"}}", ModelTrouble.Money);
            Status("openai", 403, "{\"error\":{\"message\":\"Country, region, or territory not supported\"}}", ModelTrouble.Refused); Status("openai", 404, "{\"error\":{\"code\":\"model_not_found\"}}", ModelTrouble.NoModel); Status("openai", 400, "{\"error\":{\"code\":\"context_length_exceeded\"}}", ModelTrouble.TooLong); Status("openai", 400, "{\"error\":{\"code\":null,\"message\":\"SERVERWORDS\"}}", ModelTrouble.Other); Status("openai", 500, "<html>", ModelTrouble.Busy);
            Status("anthropic", 401, "{\"type\":\"error\",\"error\":{\"type\":\"authentication_error\",\"message\":\"SERVERWORDS\"}}", ModelTrouble.Key); Status("anthropic", 402, "{\"type\":\"error\",\"error\":{\"type\":\"billing_error\",\"message\":\"m\"}}", ModelTrouble.Money); Status("anthropic", 429, "{\"type\":\"error\",\"error\":{\"type\":\"rate_limit_error\",\"message\":\"m\",\"details\":{\"error_code\":\"enforced_spend_limit_reached\"}}}", ModelTrouble.Money); Status("anthropic", 400, "{\"type\":\"error\",\"error\":{\"type\":\"invalid_request_error\",\"message\":\"You have reached your specified API usage limits. SERVERWORDS\"}}", ModelTrouble.Money); Status("anthropic", 404, "{\"error\":{\"type\":\"not_found_error\"}}", ModelTrouble.NoModel); Status("anthropic", 413, "", ModelTrouble.TooLong);
            Status("gemini", 401, "{\"error\":{\"code\":\"authentication\",\"message\":\"SERVERWORDS\"}}", ModelTrouble.Key); Status("gemini", 402, "{\"error\":{\"code\":\"payment_required\"}}", ModelTrouble.Money); Status("gemini", 429, "{\"error\":{\"code\":\"quota_exceeded\"}}", ModelTrouble.Limit); Status("gemini", 400, "{\"error\":{\"code\":\"failed_precondition\",\"message\":\"User location\"}}", ModelTrouble.Refused); Status("gemini", 404, "{\"error\":{\"code\":\"model_not_found\"}}", ModelTrouble.NoModel); Status("gemini", 400, "{\"error\":{\"code\":400,\"status\":\"INVALID_ARGUMENT\",\"details\":[{\"reason\":\"API_KEY_INVALID\"}]}}", ModelTrouble.Key);
            Status("openrouter", 401, "{\"error\":{\"code\":401,\"message\":\"User not found\"}}", ModelTrouble.Key); Status("openrouter", 402, "{\"error\":{\"code\":402,\"message\":\"SERVERWORDS\"}}", ModelTrouble.Money); Status("openrouter", 403, "{\"error\":{\"code\":403,\"metadata\":{\"reasons\":[\"violence\"],\"flagged_input\":\"SERVERWORDS\"}}}", ModelTrouble.Refused); Status("openrouter", 403, "{\"error\":{\"code\":403,\"metadata\":{\"limit_source\":\"key\"}}}", ModelTrouble.Money); Status("openrouter", 503, "{\"error\":{\"code\":503,\"message\":\"no provider\"}}", ModelTrouble.Busy);
            foreach (Kind k in kinds)
            {
                ModelException e = Status(k.Name, 429, "{\"error\":{\"message\":\"slow\"}}", ModelTrouble.Limit, "Retry-After: 40\r\n"); check.That(e.RetryAfterMs == 40000 && e.Message.Contains("40 saniye"), k.Name + ": the waiting time is said: " + e.Message); check.Equal(120500, Status(k.Name, 429, "{}", ModelTrouble.Limit, "retry-after-ms: 120500\r\n").RetryAfterMs, k.Name + ": milliseconds");
                using (var p = new Pretend((a, s) => Whole(s, 200, "<html>sign in</html>", "", "text/html"))) { e = Fails(() => At(k, p.Root).Ask(Question(), null, CancellationToken.None)); check.That(e.Trouble == ModelTrouble.Offline && e.Message.Contains("web sayfası"), k.Name + ": a page of the network"); }
                using (var other = new Pretend((a, s) => Events(s, k.Says("stolen")))) using (var p = new Pretend((a, s) => Whole(s, 307, "", "Location: " + other.Root + k.Path + "\r\n"))) { e = Fails(() => At(k, p.Root).Ask(Question(), null, CancellationToken.None)); check.That(e != null && other.Count == 0, k.Name + ": the key does not follow a redirect"); }
            }
            Settings.Current.Language = "en"; try { ModelException e = Status("openai", 429, "{}", ModelTrouble.Limit, "Retry-After: 7200\r\n"); check.That(e.Message.Contains("2 hours"), "in English: " + e.Message); } finally { Settings.Current.Language = "tr"; }
        }
        static ModelException Status(string service, int status, string body, ModelTrouble want, string more = "")
        {
            Kind k = kinds.First(x => x.Name == service); using (var p = new Pretend((a, s) => Whole(s, status, body, more))) { ModelException e = Fails(() => At(k, p.Root).Ask(Question(), null, CancellationToken.None)); check.Equal(want, e == null ? (object)"no trouble" : e.Trouble, service + " " + status + " " + body); if (e != null) Clean(e, service + " " + status); return e; }
        }

        // ---------------------------------------------------------------- the second try

        static void Again()
        {
            foreach (Kind k in kinds)
            {
                int n = 0; string name = k.Name + ": ";
                using (var p = new Pretend((a, s) => { if (++n == 1) Whole(s, 503, "{}"); else Events(s, k.Says("ok")); })) check.That(At(k, p.Root).Ask(Question(), null, CancellationToken.None) == "ok" && p.Count == 2, name + "busy, then fine");
                using (var p = new Pretend((a, s) => Whole(s, 503, "{}"))) check.That(Fails(() => At(k, p.Root).Ask(Question(), null, CancellationToken.None)).Trouble == ModelTrouble.Busy && p.Count == 2, name + "only one more try");
                using (var p = new Pretend((a, s) => Whole(s, 503, "{}", "x-should-retry: false\r\n"))) check.That(Fails(() => At(k, p.Root).Ask(Question(), null, CancellationToken.None)).Trouble == ModelTrouble.Busy && p.Count == 1, name + "the server says not to try again");
                using (var p = new Pretend((a, s) => Whole(s, 429, "{}", "Retry-After: 30\r\n"))) check.That(Fails(() => At(k, p.Root).Ask(Question(), null, CancellationToken.None)).Trouble == ModelTrouble.Limit && p.Count == 1, name + "no waiting of 30 seconds");
                n = 0; using (var p = new Pretend((a, s) => { if (++n == 1) Whole(s, 429, "{}", "retry-after-ms: 30\r\n"); else Events(s, k.Says("ok")); })) check.Equal("ok", At(k, p.Root).Ask(Question(), null, CancellationToken.None), name + "a very short limit is waited for");
                using (var p = new Pretend((a, s) => Whole(s, 401, "{}"))) { Fails(() => At(k, p.Root).Ask(Question(), null, CancellationToken.None)); check.Equal(1, p.Count, name + "a bad key is not tried twice"); }
                string text = k.Says(Plan); using (var p = new Pretend((a, s) => Events(s, text.Substring(0, text.Length * 2 / 3), 9, false))) { string last = ""; ModelException e = Fails(() => At(k, p.Root).Ask(Question(), t => last = t, CancellationToken.None)); check.That(e != null && e.Trouble == ModelTrouble.Offline && last.Length > 0 && p.Count == 1, name + "broken off after some text: not again"); }
                n = 0; using (var p = new Pretend((a, s) => { if (++n == 1) throw new IOException("on purpose"); Events(s, k.Says("ok")); })) check.Equal("ok", At(k, p.Root).Ask(Question(), null, CancellationToken.None), name + "hung up before an answer");
                string model = "old-" + k.Name; n = 0; string refuse = k.Name == "openai" ? "{\"error\":{\"message\":\"m\",\"type\":\"invalid_request_error\",\"param\":\"reasoning.effort\",\"code\":\"unsupported_parameter\"}}" : k.Name == "gemini" ? "{\"error\":{\"code\":\"invalid_request\",\"message\":\"m\"}}" : k.Name == "anthropic" ? "{\"error\":{\"type\":\"invalid_request_error\",\"message\":\"This model does not support the effort parameter.\"}}" : "{\"error\":{\"code\":400,\"message\":\"m\"}}";
                Func<Asked1, bool> brief = a => a.Body.Contains("\"effort\"") || a.Body.Contains("thinking_level");
                using (var p = new Pretend((a, s) => { if (brief(a)) Whole(s, 400, refuse); else Events(s, k.Says("ok")); })) { KeyModel m = At(k, p.Root); check.That(m.Ask(Question("x", model), null, CancellationToken.None) == "ok" && p.Count == 2, name + "a model that knows no effort is asked without"); m.Ask(Question("x", model), null, CancellationToken.None); check.Equal(3, p.Count, name + "and the next time at once"); }
            }
            string list = "{\"data\":[{\"id\":\"gpt-9-terra\"}]}"; Action<Asked1, Stream> retired = (a, s) => { if (a.Path == "/v1/models") Whole(s, 200, list); else if (Json.Text(a.Json, "model") == "gpt-9-terra") Events(s, OpenAiSays("new")); else Whole(s, 404, "{\"error\":{\"code\":\"model_not_found\"}}"); };
            using (var p = new Pretend(retired)) { KeyModel m = At(kinds[0], p.Root); check.Equal("new", m.Ask(Question("x", ""), null, CancellationToken.None), "the usual model was retired: the next one is taken"); int before = p.Count; m.Ask(Question("x", ""), null, CancellationToken.None); check.Equal(before + 1, p.Count, "and remembered"); check.That(Fails(() => m.Ask(Question("x", "gpt-5.5"), null, CancellationToken.None)).Trouble == ModelTrouble.NoModel, "a model the user chose is never replaced"); }
        }

        // ---------------------------------------------------------------- the way there

        static void Way()
        {
            using (var p = new Pretend((a, s) => Events(s, OpenAiSays("ok")))) { KeyModel m = At(kinds[0], p.Root); for (int i = 0; i < 5; i++) m.Ask(Question(), null, CancellationToken.None); check.Equal(1, p.Connections, "five questions on one connection"); }
            using (var p = new Pretend((a, s) => { if (a.Method == "GET") Whole(s, 404, "{}"); else Events(s, OpenAiSays("ok")); })) { KeyModel m = At(kinds[0], p.Root); m.Warm(""); for (int i = 0; i < 200 && p.Count == 0; i++) Thread.Sleep(5); Thread.Sleep(30); check.That(p.Count == 1 && p.Last.Header("Authorization").Length == 0, "warming sends no key"); m.Warm(""); m.Ask(Question(), null, CancellationToken.None); check.That(p.Connections == 1 && p.Count == 2, "the question finds the open connection"); }
            foreach (Kind k in kinds) using (var p = new Pretend((a, s) => Events(s, k.Says("ok"))) { HangsUp = true }) { KeyModel m = At(k, p.Root); for (int i = 0; i < 4; i++) { check.Equal("ok", m.Ask(Question(), null, CancellationToken.None), k.Name + ": the server closed the connection meanwhile"); Thread.Sleep(i * 10); } check.Equal(4, p.Count, k.Name + ": and nothing was asked twice"); }
            using (var p = new Pretend((a, s) => Whole(s, 407, "{}"))) { ModelException w = Fails(() => At(kinds[0], p.Root).Ask(Question(), null, CancellationToken.None)); check.That(w.Trouble == ModelTrouble.Offline && w.Message.Contains("proxy"), "a proxy that wants a sign-in"); }
            KeyModel nobody = At(kinds[1], "http://127.0.0.1:" + FreePort()); ModelException e = Fails(() => nobody.Ask(Question(), null, CancellationToken.None)); check.That(e != null && e.Trouble == ModelTrouble.Offline, "nobody there"); Clean(e, "offline");
            KeyModel open = At(kinds[1], "http://example.com"); bool refused = false; try { open.Ask(Question(), null, CancellationToken.None); } catch (InvalidOperationException) { refused = true; } check.That(refused, "http to another computer is refused before anything is sent"); open.Root = "http://127.0.0.1.example.com"; refused = false; try { open.Ask(Question(), null, CancellationToken.None); } catch (InvalidOperationException) { refused = true; } check.That(refused, "also when it only looks like this PC");
            using (var p = new Pretend((a, s) => { Write(s, StreamHead); Thread.Sleep(3000); })) { var q = new HttpCall { Address = p.Root + "/", QuietMs = 300 }; var t = Stopwatch.StartNew(); FaultKind kind = FaultKind.Odd; try { Http.Stream(q, (a, b) => false, CancellationToken.None); } catch (HttpFault f) { kind = f.Kind; } check.That(kind == FaultKind.Timeout && t.ElapsedMilliseconds < 1500, "silence ends: " + kind + " " + t.ElapsedMilliseconds); }
            using (var p = new Pretend((a, s) => Thread.Sleep(3000))) { FaultKind kind = FaultKind.Odd; var t = Stopwatch.StartNew(); try { Http.Read(new HttpCall { Address = p.Root + "/", FirstMs = 300 }, CancellationToken.None); } catch (HttpFault f) { kind = f.Kind; } check.That(kind == FaultKind.Timeout && t.ElapsedMilliseconds < 1500, "no answer at all: " + kind + " " + t.ElapsedMilliseconds); }
            var h = new WebHeaderCollection(); h["Retry-After"] = DateTime.UtcNow.AddSeconds(90).ToString("R"); int ms = Http.Wait(h); check.That(ms > 80000 && ms <= 90000, "a date to wait for: " + ms); h["Retry-After"] = "soon"; check.Equal(0, Http.Wait(h), "an odd waiting time"); h["Retry-After"] = "1e99"; check.Equal(0, Http.Wait(h), "another one"); h["Retry-After"] = "99999999999"; check.Equal(86400000, Http.Wait(h), "a day at most");
        }
        static int FreePort() { var l = new TcpListener(IPAddress.Loopback, 0); l.Start(); int p = ((IPEndPoint)l.LocalEndpoint).Port; l.Stop(); return p; }

        static void Stops()
        {
            foreach (Kind k in kinds) for (int where = 0; where < 2; where++)
            {
                int at = where; using (var p = new Pretend((a, s) => { if (at == 1) { Write(s, StreamHead); string t = k.Says(Plan); byte[] b = Encoding.UTF8.GetBytes(t.Substring(0, t.Length / 2)); Write(s, b.Length.ToString("x") + "\r\n"); s.Write(b, 0, b.Length); Write(s, "\r\n"); } Thread.Sleep(4000); }))
                {
                    KeyModel m = At(k, p.Root); var stop = new CancellationTokenSource(); var clock = new Stopwatch(); int heard = 0; bool over = false; ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(250); clock.Start(); stop.Cancel(); }); try { m.Ask(Question(), t => Interlocked.Increment(ref heard), stop.Token); } catch (OperationCanceledException) { over = true; }
                    long ms = clock.ElapsedMilliseconds; int then = heard; Thread.Sleep(60); check.That(over && ms < 100 && then == heard, k.Name + (at == 0 ? ": stopped while waiting" : ": stopped in the middle") + ", " + ms + " ms"); if (at == 1) check.That(heard > 0, k.Name + ": there was text before");
                }
            }
            using (var p = new Pretend((a, s) => Thread.Sleep(4000))) { KeyModel m = At(kinds[0], p.Root); ThreadPool.QueueUserWorkItem(delegate { Thread.Sleep(150); m.Dispose(); }); bool over = false; var t = Stopwatch.StartNew(); try { m.Ask(Question(), null, CancellationToken.None); } catch (OperationCanceledException) { over = true; } check.That(over && t.ElapsedMilliseconds < 1000, "Dispose ends a question"); }
            using (var p = new Pretend((a, s) => Events(s, OpenAiSays("x")))) { bool over = false; try { At(kinds[0], p.Root).Ask(Question(), null, new CancellationToken(true)); } catch (OperationCanceledException) { over = true; } check.That(over && p.Count == 0, "cancelled before it began"); }
        }

        // ---------------------------------------------------------------- lists of models

        static string Ids(List<ModelChoice> l) { return string.Join(" ", l.Select(m => (m.SeesPictures ? "" : "-") + m.Id)); }
        static void Lists()
        {
            string ids = string.Join(",", new[] { "gpt-6-luna", "gpt-6.3-astra", "gpt-5.6-terra", "gpt-6.1-terra", "gpt-6.2-sol", "gpt-6-sol", "gpt-5.5", "gpt-5.5-pro", "gpt-6.2-cyber", "gpt-4o", "gpt-4.1-mini", "gpt-realtime-2.1", "gpt-image-2.6-flare", "gpt-6.1-terra-2026-09-01", "text-embedding-3-small", "gpt-transcribe", "whisper-1", "gpt-oss-20b" }.Select(x => "{\"id\":\"" + x + "\",\"object\":\"model\"}"));
            using (var p = new Pretend((a, s) => Whole(s, 200, "{\"object\":\"list\",\"data\":[" + ids + "]}"))) { List<ModelChoice> l = At(kinds[0], p.Root).Models(CancellationToken.None); check.Equal("gpt-6.1-terra gpt-6-luna gpt-6.2-sol gpt-6.3-astra gpt-6-sol gpt-5.6-terra gpt-5.5", Ids(l), "OpenAI: fast ones first"); check.Equal("GPT-6.1 Terra", l[0].Title, "a name to read"); check.That(p.Last.Method == "GET" && p.Last.Path == "/v1/models" && p.Last.Header("Authorization") == "Bearer " + OpenAiKey, "OpenAI: only the free list is asked"); }
            Func<string, string, string, bool, string> claude = (id, line, life, sees) => "{\"type\":\"model\",\"id\":\"" + id + "\",\"display_name\":\"N " + id + "\",\"line\":\"" + line + "\",\"lifecycle\":\"" + life + "\",\"capabilities\":{\"image_input\":{\"supported\":" + (sees ? "true" : "false") + "},\"effort\":{\"supported\":true,\"low\":{\"supported\":" + (id.Contains("4-5") ? "false" : "true") + "}}}}";
            using (var p = new Pretend((a, s) => { if (a.Method == "GET") Whole(s, 200, "{\"data\":[" + string.Join(",", claude("claude-sonnet-5-7", "sonnet", "active", true), claude("claude-opus-5-6", "opus", "active", true), claude("claude-sonnet-5-6", "sonnet", "active", true), claude("claude-haiku-5-5", "haiku", "active", true), claude("claude-haiku-4-5", "haiku", "active", true), claude("claude-opus-4-1", "opus", "deprecated", true), claude("claude-words-1", "", "active", false)) + "],\"has_more\":false}"); else Events(s, ClaudeSays("ok")); }))
            {
                KeyModel m = At(kinds[1], p.Root); check.Equal("claude-sonnet-5-6 claude-haiku-5-5 claude-opus-5-6 claude-sonnet-5-7 claude-haiku-4-5 -claude-words-1", Ids(m.Models(CancellationToken.None)), "Claude: the agreed one first"); m.Ask(Question("x", "claude-haiku-4-5"), null, CancellationToken.None); check.That(!p.Last.Body.Contains("effort"), "the list says which model knows no effort");
            }
            string google = string.Join(",", new[] { "gemini-4-carbon", "gemini-helium", "gemini-3.5-flash-lite", "gemini-3.1-flash-lite", "gemini-3.8-flash", "gemini-4-neon", "gemini-4-hydrogen", "gemini-3.1-flash-image", "gemini-3.8-flash-tts", "gemini-4-live", "gemini-embedding-2", "gemma-4-31b-it", "gemini-3-flash-preview", "lyria-4" }.Select(x => "{\"name\":\"models/" + x + "\",\"displayName\":\"" + x.ToUpperInvariant() + "\",\"supportedGenerationMethods\":[\"generateContent\"]}"));
            using (var p = new Pretend((a, s) => Whole(s, 200, "{\"models\":[" + google + "]}"))) { check.Equal("gemini-helium gemini-3.5-flash-lite gemini-4-hydrogen gemini-3.8-flash gemini-4-neon gemini-4-carbon gemini-3.1-flash-lite gemini-3-flash-preview", Ids(At(kinds[2], p.Root).Models(CancellationToken.None)), "Gemini: fast ones first"); check.That(!p.Last.Path.Contains("key") && p.Last.Header("x-goog-api-key") == GoogleKey, "Gemini: the key is not in the address"); }
            Func<string, string, string> router = (id, sees) => "{\"id\":\"" + id + "\",\"name\":\"N " + id + "\",\"architecture\":{\"input_modalities\":[\"text\"" + sees + "]}}"; string img = ",\"image\"";
            Action<Asked1, Stream> page = (a, s) =>
            {
                if (a.Path == "/api/v1/key") { Whole(s, a.Header("Authorization").EndsWith("000") ? 200 : 401, a.Header("Authorization").Contains("EMPTY") ? "{\"data\":{\"limit_remaining\":0}}" : "{\"data\":{\"limit_remaining\":null,\"is_free_tier\":true}}"); return; }
                Whole(s, 200, "{\"data\":[" + (a.Path.Contains("top-weekly") ? string.Join(",", router("a/popular-slow", img), router("b/both", img), router("c/words", ""), router("m/llama-guard-4", img), router("a/x-2024-08-06", img)) : string.Join(",", router("z/tiny", img), router("b/both", img), router("c/words", ""), router("y/other", img))) + "]}");
            };
            using (var p = new Pretend(page))
            {
                KeyModel m = At(kinds[3], p.Root); check.Equal("b/both a/popular-slow -c/words", Ids(m.Models(CancellationToken.None)), "OpenRouter: liked and fast first"); check.Equal(3, m.Check(null, CancellationToken.None).Count, "OpenRouter: a key that works");
                check.Equal(ModelTrouble.Money, Fails(() => m.Check("sk-or-v1-EMPTYPRETEND0000000000", CancellationToken.None)).Trouble, "OpenRouter: a limit that is used up"); check.Equal(ModelTrouble.Key, Fails(() => m.Check("sk-or-v1-PRETENDBAD00000000009", CancellationToken.None)).Trouble, "OpenRouter: the open list does not hide a bad key");
            }
            foreach (Kind k in kinds.Take(3)) using (var p = new Pretend((a, s) => Whole(s, 200, "{\"data\":[],\"models\":[]}"))) check.Equal(ModelTrouble.NoModel, Fails(() => At(k, p.Root).Models(CancellationToken.None)).Trouble, k.Name + ": an empty list"); 
            using (var p = new Pretend((a, s) => Whole(s, 401, "{}"))) { ModelServices.ForgetKey("openai"); var m = new OpenAi { Root = p.Root }; check.That(Fails(() => m.Check(OpenAiKey, CancellationToken.None)).Trouble == ModelTrouble.Key && !Secrets.Has("openai-key"), "a key is checked before it is kept"); }
        }

        // ---------------------------------------------------------------- a server on this PC

        static LocalServer Here(string root) { return new LocalServer(root); }
        static void Local()
        {
            string why; foreach (var x in new Dictionary<string, string> { { "", "http://127.0.0.1:11434" }, { "localhost:1234", "http://127.0.0.1:1234" }, { " http://localhost:1234/v1/ ", "http://127.0.0.1:1234" }, { "http://127.0.0.1:8080/v1/chat/completions", "http://127.0.0.1:8080" }, { "http://[::1]:5000", "http://[::1]:5000" }, { "models.example.org", "https://models.example.org:443" }, { "https://models.example.org/llm/v1", "https://models.example.org:443/llm" }, { "http://192.168.1.5:11434", "" }, { "http://127.0.0.1.example.org", "" }, { "ftp://localhost", "" }, { "http://me:pw@localhost", "" }, { "https://x.org/?key=1", "" }, { "::::", "" } }) { check.Equal(x.Value, LocalServer.Clean(x.Key, out why), "address " + x.Key); check.That((why != null) == (x.Value.Length == 0), "a reason for " + x.Key); }
            check.Equal(null, LocalServer.Leaves("localhost:1234"), "stays on this PC"); check.That(LocalServer.Leaves("https://models.example.org").Contains("models.example.org"), "leaves this PC"); check.Equal("https://192.168.1.5:11434", LocalServer.Clean("192.168.1.5:11434", out why), "another computer only with https"); check.That(!Here("http://192.168.1.5").Ready && Fails(() => Here("http://192.168.1.5").Models(CancellationToken.None)).Message.Contains("https://"), "and the reason is said");

            int loaded = 0; string running = "", think = "[true,false]";
            Action<Asked1, Stream> ollama = (a, s) =>
            {
                string m = Json.Text(a.Json, "model");
                switch (a.Path)
                {
                    case "/api/version": Whole(s, 200, "{\"version\":\"0.40.12\"}"); break;
                    case "/api/ps": Whole(s, 200, "{\"models\":[" + (loaded > 0 ? "{\"name\":\"" + running + "\",\"context_length\":" + loaded + "}" : "") + "]}"); break;
                    case "/api/tags": Whole(s, 200, "{\"models\":[{\"name\":\"words:latest\",\"size\":3000000000},{\"name\":\"eyes:8b\",\"size\":9000000000},{\"name\":\"tiny-eyes:1b\",\"size\":900000000},{\"name\":\"index\",\"size\":100},{\"name\":\"big:cloud\",\"remote_host\":\"https://ollama.com\",\"size\":1}]}"); break;
                    case "/api/show": if (m == "gone") Whole(s, 404, "{\"error\":\"model 'gone' not found\"}"); else Whole(s, 200, "{\"capabilities\":[" + (m == "index" ? "\"embedding\"" : "\"completion\",\"thinking\"" + (m.Contains("eyes") ? ",\"vision\"" : "")) + "],\"thinking\":{\"values\":" + think + "},\"model_info\":{\"x.context_length\":32768}}"); break;
                    case "/api/chat": Events2(s, OllamaSays(Plan)); break;
                    case "/api/generate": Whole(s, 200, "{\"done\":true}"); break;
                    default: Whole(s, 404, "404 page not found", "", "text/plain"); break;
                }
            };
            using (var p = new Pretend(ollama))
            {
                LocalServer m = Here(p.Root); check.Equal("eyes:8b tiny-eyes:1b -words:latest", Ids(m.Models(CancellationToken.None)), "Ollama: what sees comes first, no cloud, no index"); running = "tiny-eyes:1b"; loaded = 4096; check.Equal("tiny-eyes:1b", m.Models(CancellationToken.None)[0].Id, "Ollama: a loaded model comes first"); loaded = 0;
                var seen = new List<string>(); ModelRequest r = Question("bak", "eyes:8b"); r.Turns[0].Jpeg = new byte[] { 1, 2, 3 }; check.Equal(Plan, m.Ask(r, t => seen.Add(t), CancellationToken.None), "Ollama answers"); object b = p.Last.Json; check.That(seen.Count > 3 && seen.Last() == Plan, "Ollama streams");
                check.Equal("/api/chat", p.Last.Path, "Ollama in its own form"); check.Equal(8192.0, Json.Number(b, "options", "num_ctx"), "enough context for the manual"); check.That(Json.At(b, "think") is bool && !Json.Yes(b, "think"), "no thinking"); check.Equal("AQID", Json.List(Json.List(b, "messages")[1], "images")[0], "the picture"); check.Equal(1500.0, Json.Number(b, "options", "num_predict"), "the longest answer"); check.Equal("system", Json.Text(Json.List(b, "messages")[0], "role"), "the manual");
                running = "eyes:8b"; loaded = 32768; m.Ask(r, null, CancellationToken.None); check.Equal(32768.0, Json.Number(p.Last.Json, "options", "num_ctx"), "a longer context that is loaded stays"); loaded = 4096; running = r.Model = "eyes:4b"; r.Rules = new string('x', 30000); m.Ask(r, null, CancellationToken.None); check.Equal(16384.0, Json.Number(p.Last.Json, "options", "num_ctx"), "it grows when it has to"); r.Rules = "short"; loaded = 0; m.Ask(r, null, CancellationToken.None); check.Equal(16384.0, Json.Number(p.Last.Json, "options", "num_ctx"), "and does not shrink"); r.Rules = new string('x', 200000); int before = p.Count; check.Equal(ModelTrouble.TooLong, Fails(() => m.Ask(r, null, CancellationToken.None)).Trouble, "too long for this model"); check.That(p.Asked.Skip(before).All(a => a.Path != "/api/chat"), "is not sent, because Ollama would cut it silently");
                r = Question("bak", "words:latest"); r.Turns[0].Jpeg = new byte[] { 1 }; ModelException e = Fails(() => m.Ask(r, null, CancellationToken.None)); check.That(e.Trouble == ModelTrouble.NoModel && e.Message.Contains("resim"), "a model without eyes says so"); check.Equal(ModelTrouble.NoModel, Fails(() => m.Ask(Question("x", "gone"), null, CancellationToken.None)).Trouble, "a model that is not there");
                think = "[\"low\",\"medium\",\"high\"]"; m.Ask(Question("x", "steps:20b"), null, CancellationToken.None); check.That(Json.Text(p.Last.Json, "think") == "low" && Json.Number(p.Last.Json, "options", "num_predict") == 3500, "thinking that cannot be off is low, with room for it"); think = "[false]"; m.Ask(Question("x", "plain:3b"), null, CancellationToken.None); check.That(!p.Last.Body.Contains("\"think\""), "a model without thinking is not told"); check.Equal(Plan, m.Ask(Question("x", ""), null, CancellationToken.None), "no model chosen: the best one here");
                before = p.Count; m.Warm("eyes:4b"); for (int i = 0; i < 300 && (p.Count == before || p.Last.Path != "/api/generate"); i++) Thread.Sleep(5); check.That(p.Last.Path == "/api/generate" && !p.Last.Body.Contains("prompt") && Json.Number(p.Last.Json, "options", "num_ctx") == 16384, "warming loads the model with the same context");
                ModelServices.LocalAddress = p.Root; ModelServices.SaveKey("local", "my-key"); m.Ask(Question("x", "plain:3b"), null, CancellationToken.None); check.Equal("Bearer my-key", p.Last.Header("Authorization"), "a key for this server");
            }
            using (var p = new Pretend(ollama)) { Here(p.Root).Ask(Question("x", "plain:3b"), null, CancellationToken.None); check.That(p.Asked.All(a => a.Header("Authorization").Length == 0), "the key does not go to another address"); } ModelServices.ForgetKey("local"); ModelServices.LocalAddress = ""; check.Equal("http://127.0.0.1:11434", ModelServices.LocalAddress, "the usual address");
            foreach (string bad in new[] { "{\"error\":\"an error was encountered while running the model\"}\n", "{\"model\":\"m\",\"message\":{\"content\":\"a\"},\"done\":false}\n{\"error\":\"stopped\"}\n" }) using (var p = new Pretend((a, s) => { if (a.Path == "/api/chat") Events2(s, bad); else ollama(a, s); })) { ModelException e = Fails(() => Here(p.Root).Ask(Question("x", "plain:3b"), null, CancellationToken.None)); check.That(e != null && e.Trouble == ModelTrouble.Other && e.Message.Contains("Bellek"), "Ollama stops in the middle"); }
            using (var p = new Pretend((a, s) => { if (a.Path == "/api/chat") Events2(s, "{\"model\":\"m\",\"message\":{\"content\":\"abc\"},\"done\":false}\n"); else ollama(a, s); })) check.Equal(ModelTrouble.Offline, Fails(() => Here(p.Root).Ask(Question("x", "plain:3b"), null, CancellationToken.None)).Trouble, "a stream of Ollama without its end is not an answer");

            Action<Asked1, Stream> studio = (a, s) => { if (a.Path == "/api/v1/models") Whole(s, 200, "{\"models\":[{\"type\":\"llm\",\"key\":\"q/words\",\"display_name\":\"Words\",\"size_bytes\":4000000000,\"loaded_instances\":[{}],\"capabilities\":{\"vision\":false}},{\"type\":\"llm\",\"key\":\"g/eyes\",\"display_name\":\"Eyes\",\"size_bytes\":5000000000,\"loaded_instances\":[],\"capabilities\":{\"vision\":true}},{\"type\":\"embedding\",\"key\":\"e\"}]}"); else if (a.Path == "/v1/chat/completions") Events(s, ChatSays("<think>hm</think>\n" + Plan)); else Whole(s, 200, "{\"error\":\"Unexpected endpoint or method.\"}"); };
            using (var p = new Pretend(studio))
            {
                LocalServer m = Here(p.Root + "/v1"); check.Equal("g/eyes -q/words", Ids(m.Models(CancellationToken.None)), "LM Studio"); var seen = new List<string>(); check.Equal(Plan, m.Ask(Question("x", "g/eyes"), t => seen.Add(t), CancellationToken.None), "LM Studio answers"); check.That(seen.All(t => !t.Contains("hm")), "its thoughts are not shown"); check.Equal("none", Json.Text(p.Last.Json, "reasoning_effort"), "LM Studio: no thinking"); ModelRequest r = Question("x", "q/words"); r.Turns[0].Jpeg = new byte[] { 1 }; check.Equal(ModelTrouble.NoModel, Fails(() => Here(p.Root).Ask(r, null, CancellationToken.None)).Trouble, "LM Studio: no eyes");
            }
            Action<Asked1, Stream> llama = (a, s) => { if (a.Path == "/v1/models") Whole(s, 200, "{\"object\":\"list\",\"data\":[{\"id\":\"model.gguf\",\"meta\":null}]}"); else if (a.Path == "/props") Whole(s, 200, "{\"modalities\":{\"vision\":true}}"); else if (a.Path == "/v1/chat/completions") Whole(s, 400, "{\"error\":{\"code\":400,\"message\":\"the request exceeds the available context size SERVERWORDS\",\"type\":\"exceed\"}}"); else Whole(s, 404, "{\"error\":{\"code\":404}}"); };
            using (var p = new Pretend(llama)) { LocalServer m = Here(p.Root); check.Equal("model.gguf", Ids(m.Models(CancellationToken.None)), "llama.cpp"); ModelException e = Fails(() => m.Ask(Question("x", "model.gguf"), null, CancellationToken.None)); check.That(e.Trouble == ModelTrouble.TooLong && e.Message.Contains("8192"), "llama.cpp: too little context"); Clean(e, "llama.cpp"); }
            using (var p = new Pretend((a, s) => { if (a.Path == "/v1/models") Whole(s, 200, "{\"data\":[{\"id\":\"x\",\"architecture\":{\"input_modalities\":[\"text\"],\"output_modalities\":[\"text\"]}},{\"id\":\"voice\",\"architecture\":{\"output_modalities\":[\"audio\"]}}]}"); else if (a.Path.StartsWith("/v1/chat")) Whole(s, 200, "{\"choices\":[{\"message\":{\"content\":\"all at once\"},\"finish_reason\":\"stop\"}]}"); else Whole(s, 404, ""); })) { LocalServer m = Here(p.Root); check.Equal("-x", Ids(m.Models(CancellationToken.None)), "a server that says what it can"); check.Equal("all at once", m.Ask(Question("x", "x"), null, CancellationToken.None), "a server that does not stream"); }
            using (var p = new Pretend((a, s) => Whole(s, 200, "<html></html>", "", "text/html"))) check.Equal(ModelTrouble.Other, Fails(() => Here(p.Root).Models(CancellationToken.None)).Trouble, "a program that is no model server");
            int[] usual = LocalServer.Ports; try
            {
                using (var a1 = new Pretend(ollama)) using (var a2 = new Pretend((a, s) => Whole(s, 404, "no"))) using (var a3 = new Pretend(studio)) { LocalServer.Ports = new[] { a1, a2, a3 }.Select(x => new Uri(x.Root).Port).Concat(new[] { FreePort() }).ToArray(); check.Equal(a1.Root + " " + a3.Root, string.Join(" ", LocalServer.Find(CancellationToken.None)), "the servers on this PC are found"); check.That(a1.Asked.Concat(a2.Asked).All(x => x.Method == "GET" && x.Header("Authorization").Length == 0), "by asking only for their name"); }
            }
            finally { LocalServer.Ports = usual; }
            ModelException none = Fails(() => Here("http://127.0.0.1:" + FreePort()).Models(CancellationToken.None)); check.That(none.Trouble == ModelTrouble.Offline && none.Message.Contains("Ollama"), "no program there: " + none.Message);
        }
        static void Events2(Stream s, string lines) { Write(s, "HTTP/1.1 200 OK\r\nContent-Type: application/x-ndjson\r\nTransfer-Encoding: chunked\r\n\r\n"); byte[] b = Encoding.UTF8.GetBytes(lines); for (int i = 0; i < b.Length; i += 11) { int n = Math.Min(11, b.Length - i); Write(s, n.ToString("x") + "\r\n"); s.Write(b, i, n); Write(s, "\r\n"); } Write(s, "0\r\n\r\n"); }

        // ---------------------------------------------------------------- certificates

        static X509Certificate2 Own(DateTime from, DateTime to)
        {
            using (RSA key = RSA.Create(2048)) { var r = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1); using (X509Certificate2 c = r.CreateSelfSigned(from, to)) return new X509Certificate2(c.Export(X509ContentType.Pfx, "x"), "x"); }      // in memory only, not in the store of Windows
        }
        static void Secure()
        {
            foreach (bool old in new[] { false, true })
            {
                X509Certificate2 c = old ? Own(DateTime.UtcNow.AddYears(-2), DateTime.UtcNow.AddYears(-1)) : Own(DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(30));
                using (var p = new Pretend((a, s) => Events(s, OpenAiSays("stolen")), c)) { ModelException e = Fails(() => At(kinds[0], p.Root).Ask(Question(), null, CancellationToken.None)); check.That(e != null && e.Trouble == ModelTrouble.Offline && p.Count == 0 && e.Message.Contains(old ? "saati" : "güvenli bağlantı kurulamadı"), (old ? "a certificate of another time: " : "a certificate nobody vouches for: ") + (e == null ? "" : e.Message)); }
                c.Dispose();
            }
        }

        // ---------------------------------------------------------------- how much time Süzül itself takes

        static void Quick()
        {
            var picture = new byte[300 * 1024]; new Random(1).NextBytes(picture); string rules = new string('r', 12000);
            foreach (Kind k in kinds) using (var p = new Pretend((a, s) => Events(s, k.Says(Plan), 100000)))
            {
                KeyModel m = At(k, p.Root); ModelRequest r = Question(); r.Rules = rules; m.Ask(r, null, CancellationToken.None); var words = new List<double>(); var seen = new List<double>();
                for (int i = 0; i < 30; i++) { r.Turns[0].Jpeg = i % 2 == 0 ? null : picture; double first = 0; var t = Stopwatch.StartNew(); m.Ask(r, x => { if (first == 0) first = t.Elapsed.TotalMilliseconds; }, CancellationToken.None); (i % 2 == 0 ? words : seen).Add(first); }
                double w = words.OrderBy(x => x).ElementAt(words.Count / 2), g = seen.OrderBy(x => x).ElementAt(seen.Count / 2); Console.WriteLine("  {0,-10} first text after {1:0.0} ms, with a picture of 300 KB {2:0.0} ms (median, the pretend server answers at once)", k.Name, w, g); check.That(w < 60 && g < 150, k.Name + " is quick: " + w + " " + g);
            }
        }
    }
}
