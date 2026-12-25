// The ChatGPT plan as the brain, against a pretend OpenAI on 127.0.0.1 that behaves like the documentation: streams cut in odd places, slow and broken
// answers, limits, tokens that end. No browser opens and nothing leaves the PC.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Suzul
{
    public static class ChatGptTests
    {
        // ---------------------------------------------------------------- the pretend server

        sealed class Request
        {
            public string Method, Path, Body; public readonly Dictionary<string, string> Head = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); public NetworkStream Wire; public int Connection; public bool Close;
            public string Bearer { get { string v; return Head.TryGetValue("Authorization", out v) && v.StartsWith("Bearer ") ? v.Substring(7) : ""; } }
            public Dictionary<string, string> Form { get { return Body.Split('&').Select(x => x.Split('=')).ToDictionary(x => x[0], x => Uri.UnescapeDataString(x[1])); } }
            public Dictionary<string, object> Json { get { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(Body); } }
            public void Send(int status, string body, string more = "", string type = "application/json")
            {
                byte[] b = Encoding.UTF8.GetBytes(body); Raw("HTTP/1.1 " + status + " X\r\nDate: " + DateTime.UtcNow.ToString("r") + "\r\nContent-Type: " + type + "\r\nx-request-id: req_test\r\nContent-Length: " + b.Length + "\r\n" + more + "\r\n"); Wire.Write(b, 0, b.Length);
            }
            public void Raw(string s) { byte[] b = Encoding.ASCII.GetBytes(s); Wire.Write(b, 0, b.Length); }
            public void Stream() { Raw("HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nx-request-id: req_test\r\nTransfer-Encoding: chunked\r\n\r\n"); }
            public void Chunk(byte[] b, int at, int n) { byte[] h = Encoding.ASCII.GetBytes(n.ToString("x") + "\r\n"), all = h.Concat(b.Skip(at).Take(n)).Concat(new byte[] { 13, 10 }).ToArray(); Wire.Write(all, 0, all.Length); }
            public void Event(string json) { byte[] b = Encoding.UTF8.GetBytes("event: x\ndata: " + json + "\n\n"); Chunk(b, 0, b.Length); }
            public void End() { Raw("0\r\n\r\n"); }
        }
        sealed class Server : IDisposable
        {
            readonly TcpListener door = new TcpListener(IPAddress.Loopback, 0); readonly List<TcpClient> open = new List<TcpClient>(); public readonly List<Request> Seen = new List<Request>(); public Action<Request> On = delegate { }; public int Connections; volatile bool closing;
            public readonly string Root;
            public Server() { door.Start(); Root = "http://127.0.0.1:" + ((IPEndPoint)door.LocalEndpoint).Port; new Thread(Accept) { IsBackground = true }.Start(); }
            void Accept() { while (true) { TcpClient c; try { c = door.AcceptTcpClient(); } catch (Exception) { if (closing) return; throw; } c.NoDelay = true; lock (open) open.Add(c); int n = Interlocked.Increment(ref Connections); new Thread((ThreadStart)delegate { Serve(c, n); }) { IsBackground = true }.Start(); } }
            void Serve(TcpClient c, int number)
            {
                try
                {
                    NetworkStream s; try { s = c.GetStream(); } catch (InvalidOperationException) { return; }      // closed again before it was served
                    var buffer = new List<byte>(); var part = new byte[65536];
                    while (true)
                    {
                        int end; while ((end = Find(buffer)) < 0) { int n = s.Read(part, 0, part.Length); if (n <= 0) return; buffer.AddRange(part.Take(n)); }
                        string[] lines = Encoding.ASCII.GetString(buffer.Take(end).ToArray()).Split(new[] { "\r\n" }, StringSplitOptions.None); var q = new Request { Method = lines[0].Split(' ')[0], Path = lines[0].Split(' ')[1], Wire = s, Connection = number }; foreach (var l in lines.Skip(1)) q.Head[l.Split(':')[0]] = l.Substring(l.IndexOf(':') + 1).Trim();
                        buffer.RemoveRange(0, end + 4); string len; int body = q.Head.TryGetValue("Content-Length", out len) ? int.Parse(len) : 0; while (buffer.Count < body) { int n = s.Read(part, 0, part.Length); if (n <= 0) return; buffer.AddRange(part.Take(n)); }
                        q.Body = Encoding.UTF8.GetString(buffer.Take(body).ToArray()); buffer.RemoveRange(0, body); lock (Seen) Seen.Add(q); On(q); if (q.Close) return;
                    }
                }
                catch (IOException) { } catch (ObjectDisposedException) { } finally { c.Close(); }
            }
            static int Find(List<byte> b) { for (int i = 0; i + 3 < b.Count; i++) if (b[i] == 13 && b[i + 1] == 10 && b[i + 2] == 13 && b[i + 3] == 10) return i; return -1; }
            public void CloseIdle() { lock (open) { foreach (var c in open) c.Close(); open.Clear(); } }
            public List<Request> To(string path) { lock (Seen) return Seen.Where(x => x.Path == path).ToList(); }
            public void Dispose() { closing = true; door.Stop(); CloseIdle(); }
        }

        const string Models = "{\"models\":[{\"slug\":\"gpt-6.3-astra\",\"display_name\":\"GPT-6.3 Astra\",\"visibility\":\"list\"},{\"slug\":\"gpt-6.2-sol\",\"display_name\":\"GPT-6.2 Sol\",\"visibility\":\"list\"},{\"slug\":\"gpt-6.1-terra\",\"display_name\":\"GPT-6.1 Terra\",\"visibility\":\"list\"},{\"slug\":\"secret-terra\",\"display_name\":\"X\",\"visibility\":\"hide\"}]}";

        /// <summary>OpenAI and the browser of the user, each part of it can be spoiled by a test.</summary>
        sealed class World : IDisposable
        {
            public readonly Server Net = new Server(); public readonly ChatGptSignIn Who; public readonly RSA Key = ChatGptSignIn.NewRsa(2048); public string Kid = "k1", Sub = "user-1", Email = "deneme@example.com", Issued = "oaiapp_first", Scope = "openid profile email offline_access resource.invoke chatgpt.tokens.use.direct";
            public string Link, Page, Answer; public Dictionary<string, string> Asked; public Func<Dictionary<string, object>, Dictionary<string, object>> Claims = x => x; public Func<string, string> Token = x => x; public Action<string> Before = delegate { }; public bool Silent;
            public int Number, Life = 3600; public string LiveAccess = "", LiveRefresh = ""; public Action<Request> Tokens, Respond, List, Revoke; public long Shift; public int KeyReads;
            public World(bool fresh = true)
            {
                if (fresh) { Secrets.Delete("chatgpt"); Secrets.Delete("chatgpt-host"); } Key.ExportParameters(false);      // made now, not by two threads at once
                Tokens = GiveTokens; List = delegate(Request q) { if (q.Bearer != LiveAccess) q.Send(401, "{\"detail\":\"no\"}"); else q.Send(200, Models); }; Revoke = delegate(Request q) { q.Send(200, ""); }; Respond = delegate(Request q) { Say(q, "Tamam."); };
                Net.On = delegate(Request q)
                {
                    if (q.Path == "/token") Tokens(q); else if (q.Path == "/revoke") Revoke(q); else if (q.Path == "/v1/models") List(q); else if (q.Path == "/about") q.Send(200, "{\"revocation_endpoint\":\"" + Net.Root + "/revoke\"}");
                    else if (q.Path == "/keys") { KeyReads++; q.Send(200, KeySet()); } else if (q.Path == "/v1/responses") { if (q.Bearer != LiveAccess) q.Send(401, "{\"detail\":\"no\"}"); else Respond(q); } else q.Send(404, "");
                };
                Who = Again();
            }
            public ChatGptSignIn Again() { return new ChatGptSignIn { Places = new ChatGptPlaces { Issuer = Net.Root, Authorize = Net.Root + "/authorize", Token = Net.Root + "/token", Revoke = Net.Root + "/revoke", Keys = Net.Root + "/keys", About = Net.Root + "/about", Resource = "https://api.openai.com/v1", Api = Net.Root + "/v1" }, OpenBrowser = Browser, Clock = delegate { return ChatGptSignIn.Unix(DateTime.UtcNow) + Shift; }, RevokeWaits = new[] { 0, 5, 5 } }; }
            string KeySet() { var p = Key.ExportParameters(false); return "{\"keys\":[{\"kty\":\"EC\",\"kid\":\"k1\"},{\"kty\":\"RSA\",\"kid\":\"" + Kid + "\",\"use\":\"sig\",\"alg\":\"RS256\",\"n\":\"" + ChatGptSignIn.Url(p.Modulus) + "\",\"e\":\"" + ChatGptSignIn.Url(p.Exponent) + "\"}]}"; }
            public void GiveTokens(Request q)
            {
                var f = q.Form; string id = ""; long now = ChatGptSignIn.Unix(DateTime.UtcNow);
                if (f["grant_type"] == "refresh_token" && f["refresh_token"] != LiveRefresh) { q.Send(400, "{\"error\":{\"code\":\"refresh_token_reused\",\"message\":\"private words\"}}"); return; }
                if (f["grant_type"] == "authorization_code")
                {
                    if (f["code"] != "code-1" || ChatGptSignIn.Challenge(f["code_verifier"]) != Asked["code_challenge"]) { q.Send(400, "{\"error\":\"invalid_grant\"}"); return; }
                    var body = Claims(new Dictionary<string, object> { { "iss", Net.Root }, { "aud", new[] { f["client_id"] } }, { "sub", Sub }, { "email", Email }, { "nonce", Asked["nonce"] }, { "iat", now }, { "exp", now + 3600 } });
                    id = Sign("{\"alg\":\"RS256\",\"kid\":\"" + Kid + "\"}", new JavaScriptSerializer().Serialize(body));
                }
                int n = Interlocked.Increment(ref Number); LiveAccess = "access-SECRET-" + n; LiveRefresh = "refresh-SECRET-" + n;
                q.Send(200, new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "access_token", LiveAccess }, { "refresh_token", LiveRefresh }, { "id_token", Token(id) }, { "token_type", "Bearer" }, { "expires_in", Life }, { "scope", Scope } }));
            }
            public string Sign(string head, string body) { string t = ChatGptSignIn.Url(Encoding.UTF8.GetBytes(head)) + "." + ChatGptSignIn.Url(Encoding.UTF8.GetBytes(body)); return t + "." + ChatGptSignIn.Url(Key.SignData(Encoding.ASCII.GetBytes(t), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)); }
            void Browser(string link)
            {
                Link = link; Asked = link.Substring(link.IndexOf('?') + 1).Split('&').Select(x => x.Split('=')).ToDictionary(x => x[0], x => Uri.UnescapeDataString(x[1])); if (Silent) return;
                Task.Run(delegate { string back = Asked["redirect_uri"]; Before(back); string a = Answer ?? "?code=code-1&scope=x&state=" + Asked["state"] + (Asked["client_id"] == "dynamic_agent_client" ? "&client_id=" + Issued : ""); int status; Page = Get(back + a.Replace("STATE", Asked["state"]), out status); });
            }
            public ChatGptAccount SignIn(bool another = false) { return Who.SignIn(null, CancellationToken.None, another); }
            public string Trouble(bool another = false) { try { SignIn(another); return "in"; } catch (ModelException e) { return e.Trouble.ToString(); } }
            public void Dispose() { Net.Dispose(); Key.Dispose(); }
        }
        static string Get(string url, out int status)
        {
            var r = (HttpWebRequest)WebRequest.Create(url); r.Proxy = null; r.Timeout = 10000; r.KeepAlive = false; HttpWebResponse a; try { a = (HttpWebResponse)r.GetResponse(); } catch (WebException e) { a = e.Response as HttpWebResponse; if (a == null) { status = 0; return ""; } }
            using (a) using (var s = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) { status = (int)a.StatusCode; return s.ReadToEnd(); }
        }
        static string Q(string s) { return new JavaScriptSerializer().Serialize(s); }
        static string Delta(string t, int index = 0) { return "{\"type\":\"response.output_text.delta\",\"output_index\":" + index + ",\"delta\":" + Q(t) + "}"; }
        const string Completed = "{\"type\":\"response.completed\",\"response\":{\"status\":\"completed\",\"output\":[]}}";
        static void Say(Request q, params string[] parts) { q.Stream(); q.Event("{\"type\":\"response.created\"}"); foreach (string p in parts) q.Event(Delta(p)); q.Event(Completed); q.End(); }
        static ModelRequest Ask(string text = "saat kaç") { var r = new ModelRequest { Rules = "KURALLAR" }; r.Turns.Add(new ModelTurn { FromUser = true, Text = text }); return r; }
        static string Tried(Func<string> work) { try { return work(); } catch (ModelException e) { return "!" + e.Trouble; } catch (OperationCanceledException) { return "!cancelled"; } }
        static bool Until(Func<bool> done, int ms = 5000) { var s = Stopwatch.StartNew(); while (!done()) { if (s.ElapsedMilliseconds > ms) return false; Thread.Sleep(2); } return true; }

        public static void Run(Check c)
        {
            string language = Settings.Current.Language; Settings.Current.Language = "tr";
            try { foreach (var part in new Action<Check>[] { SignsIn, Refuses, Accounts, Renews, SignsOut, Body, Streams, Errors, Stops, Ranks, Connection, Speed, NothingLeaks }) part(c); }
            finally { Settings.Current.Language = language; Secrets.Delete("chatgpt"); Secrets.Delete("chatgpt-host"); }
        }

        // ---------------------------------------------------------------- signing in

        static void SignsIn(Check c)
        {
            using (var w = new World())
            {
                c.That(!w.Who.Ready && w.Who.Current == null && !w.Who.WelcomeDue, "nobody is signed in at first"); var said = new List<string>(); int changed = 0, status = 0; w.Who.Changed += delegate { changed++; };
                // Others knock first: a guess, a state given twice, the icon. None of them ends the sign-in.
                var codes = new List<int>(); w.Before = delegate(string back) { foreach (string x in new[] { "?code=evil&state=wrong", "?code=evil", "?code=evil&state=" + w.Asked["state"] + "&state=" + w.Asked["state"], "/x?state=" + w.Asked["state"] }) { Get(back + x, out status); codes.Add(status); } Get(back.Replace("/auth/callback", "/favicon.ico"), out status); codes.Add(status); };
                ChatGptAccount a = w.Who.SignIn(said.Add, CancellationToken.None);
                c.Equal("404,404,404,404,404", string.Join(",", codes), "strangers at the door"); c.Equal(2, said.Count, "progress is told"); c.That(changed > 0, "the change is told");
                c.Equal("deneme@example.com True True True", a.Label + " " + a.Active + " " + a.SignedIn + " " + a.PlanOn, "the account"); c.That(w.Who.Ready && w.Who.WelcomeDue, "ready, and the first message is due");
                c.That(Until(() => w.Page != null) && WebUtility.HtmlDecode(w.Page).Contains("Tamam, Süzül'e dönebilirsin."), "the page in the browser: " + w.Page);
                c.That(w.Link.StartsWith(w.Net.Root + "/authorize?"), "the browser opens OpenAI"); var q = w.Asked;
                c.Equal("dynamic_agent_client|Süzül|code|S256|openid profile email offline_access resource.invoke chatgpt.tokens.use.direct|https://api.openai.com/v1", string.Join("|", new[] { "client_id", "agent_name_hint", "response_type", "code_challenge_method", "scope", "resource" }.Select(x => q[x])), "what is asked for");
                Guid host; c.That(q["ext_agent_host_id"].StartsWith("urn:uuid:") && Guid.TryParseExact(q["ext_agent_host_id"].Substring(9), "D", out host) && q["ext_agent_host_id"][23] == '4', "host id is a UUIDv4: " + q["ext_agent_host_id"]);
                c.That(q["redirect_uri"].StartsWith("http://127.0.0.1:") && q["redirect_uri"].EndsWith("/auth/callback"), "the way back"); c.That(q["state"].Length >= 43 && q["nonce"].Length >= 43 && q["state"] != q["nonce"], "state and nonce are long and different"); c.That(!q.ContainsKey("prompt") && !q.ContainsKey("id_token_hint") && !q.ContainsKey("login_hint"), "nothing personal in the link");
                var f = w.Net.To("/token")[0]; c.Equal("application/x-www-form-urlencoded", f.Head["Content-Type"], "form"); c.Equal("authorization_code|oaiapp_first|code-1|https://api.openai.com/v1|" + q["redirect_uri"], string.Join("|", new[] { "grant_type", "client_id", "code", "resource", "redirect_uri" }.Select(x => f.Form[x])), "the exchange"); c.That(!f.Form.ContainsKey("client_secret"), "no secret");
                Get(q["redirect_uri"] + "?code=code-1&state=" + q["state"], out status); c.Equal(0, status, "the door is closed afterwards");
                w.Who.Welcomed(); c.That(!w.Who.WelcomeDue, "the first message comes once");

                // After a restart, and the second sign-in with the issued client id and the same host.
                ChatGptSignIn later = w.Again(); c.That(later.Ready && !later.WelcomeDue && later.Current.Label == "deneme@example.com", "kept over a restart"); string first = q["ext_agent_host_id"]; w.Before = delegate { }; var clock = Stopwatch.StartNew(); w.SignIn(); Console.WriteLine("  ChatGPT sign-in without the user's part: " + clock.ElapsedMilliseconds + " ms");
                c.Equal("oaiapp_first " + first, w.Asked["client_id"] + " " + w.Asked["ext_agent_host_id"], "the next sign-in uses the same registration and host"); c.That(!w.Asked.ContainsKey("agent_name_hint"), "no name on the next sign-in"); c.Equal(1, w.Who.Accounts().Count, "still one account");
            }
        }

        static void Refuses(Check c)
        {
            var bad = new Dictionary<string, Action<World>>
            {
                { "no client id", w => w.Answer = "?code=code-1&state=STATE" }, { "client id is the entry point", w => w.Issued = "dynamic_agent_client" }, { "another issuer in the callback", w => w.Answer = "?code=code-1&state=STATE&client_id=oaiapp_first&iss=https%3A%2F%2Fevil.example" }, { "no code", w => w.Answer = "?state=STATE&client_id=oaiapp_first" }, { "server error in the callback", w => w.Answer = "?error=server_error&state=STATE" },
                { "wrong audience", w => w.Claims = x => { x["aud"] = "oaiapp_other"; return x; } }, { "wrong issuer", w => w.Claims = x => { x["iss"] = "https://evil.example"; return x; } }, { "expired", w => w.Claims = x => { x["exp"] = 1000; return x; } }, { "from the future", w => w.Claims = x => { x["iat"] = 4000000000L; return x; } }, { "wrong nonce", w => w.Claims = x => { x["nonce"] = "other"; return x; } }, { "no nonce", w => w.Claims = x => { x.Remove("nonce"); return x; } }, { "nobody", w => w.Claims = x => { x["sub"] = " "; return x; } }, { "another authorized party", w => w.Claims = x => { x["azp"] = "oaiapp_other"; return x; } },
                { "changed after signing", w => w.Token = t => { var p = t.Split('.'); return p[0] + "." + ChatGptSignIn.Url(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(Convert.FromBase64String(p[1].Replace('-', '+').Replace('_', '/').PadRight((p[1].Length + 3) / 4 * 4, '='))).Replace("user-1", "user-2"))) + "." + p[2]; } }, { "alg none", w => w.Token = t => ChatGptSignIn.Url(Encoding.UTF8.GetBytes("{\"alg\":\"none\",\"kid\":\"k1\"}")) + "." + t.Split('.')[1] + "." }, { "unknown key", w => w.Token = t => ChatGptSignIn.Url(Encoding.UTF8.GetBytes("{\"alg\":\"RS256\",\"kid\":\"zz\"}")) + "." + t.Split('.')[1] + "." + t.Split('.')[2] }, { "no token at all", w => w.Token = t => "" }, { "rubbish", w => w.Token = t => "a.b!.c" },
            };
            foreach (var b in bad) using (var w = new World()) { b.Value(w); c.Equal("Other", w.Trouble(), "refused: " + b.Key); c.That(!w.Who.Ready && w.Who.Current == null, "nobody is signed in after: " + b.Key); c.That(Until(() => w.Page != null) && w.Page.Contains("Giriş olmadı."), "the browser tells the truth: " + b.Key); }

            using (var w = new World())
            {
                w.Answer = "?error=access_denied&error_code=3p_delegated_access_policy_denied&state=STATE"; c.Equal("Refused", w.Trouble(), "the organization says no"); c.Equal(0, w.Net.To("/token").Count, "no code is exchanged after that either");
                w.Answer = "?error=access_denied&state=STATE"; c.Equal("Refused", w.Trouble(), "the user says no"); c.Equal(0, w.Net.To("/token").Count, "no code is exchanged then"); w.Answer = null;
                w.Tokens = delegate(Request q) { q.Send(400, "{\"error\":\"invalid_grant\"}"); }; c.Equal("SignIn", w.Trouble(), "a worn-out code"); c.That(!w.Who.Ready && w.Who.Accounts().Count == 0, "and no half account to see"); w.Tokens = w.GiveTokens; w.SignIn(); c.Equal("oaiapp_first", w.Asked["client_id"], "the registration of that attempt is used again");
                w.Answer = "?error=access_denied&state=STATE"; w.Trouble(); c.That(w.Who.Ready, "a no later on leaves the working sign-in"); w.Answer = null; w.Scope = "openid profile email offline_access"; c.Equal("Refused", w.Trouble(), "signed in without the plan"); c.Equal("consent", w.Asked["prompt"], "asked again after a no");
                c.That(!w.Who.Ready && w.Who.Current != null && !w.Who.Current.PlanOn, "the sign-in stays, the plan is off"); using (var g = new ChatGpt(w.Who)) c.Equal("!Refused", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "no question without the permission"); c.Equal(0, w.Net.To("/v1/responses").Count, "nothing was sent");
                w.Scope = "openid chatgpt.tokens.use.direct"; w.SignIn(); c.That(w.Who.Ready, "allowed after all"); w.SignIn(); c.That(!w.Asked.ContainsKey("prompt"), "no forced question on ordinary sign-ins");
                w.Sub = "user-2"; c.Equal("SignIn", w.Trouble(), "another person in the browser"); c.Equal("deneme@example.com", w.Who.Current.Label, "the first one stays"); w.Sub = "user-1"; w.Answer = "?code=code-1&state=STATE&client_id=oaiapp_other"; c.Equal("Other", w.Trouble(), "another client id on the way back");
            }
            using (var w = new World()) { w.Silent = true; w.Who.SignInMs = 150; c.Equal("SignIn", w.Trouble(), "nobody comes back"); w.Who.SignInMs = 600000; var stop = new CancellationTokenSource(); var t = Task.Run(delegate { return Tried(() => w.Who.SignIn(null, stop.Token).Label); }); Until(() => w.Link != null && w.Asked != null); Thread.Sleep(50); c.Equal("Busy", w.Trouble(), "only one sign-in at a time"); var s = Stopwatch.StartNew(); stop.Cancel(); c.Equal("!cancelled", t.Result, "the user gives up"); c.That(s.ElapsedMilliseconds < 300, "at once: " + s.ElapsedMilliseconds); }
            using (var w = new World()) { w.Kid = "k2"; w.Before = delegate { }; w.Who.OpenBrowser = delegate { throw new System.ComponentModel.Win32Exception(5); }; c.Equal("Other", w.Trouble(), "no browser"); }
            // The keys change while the user signs in; the clock of the PC is wrong by a day.
            using (var w = new World()) { w.Before = delegate { Until(() => w.KeyReads > 0); Thread.Sleep(100); w.Kid = "k9"; }; w.Shift = 86400; w.SignIn(); c.Equal(2, w.KeyReads, "new keys are read once more"); c.That(w.Who.Ready, "a wrong clock does not lock the user out"); }
        }

        static void Accounts(Check c)
        {
            using (var w = new World())
            {
                w.SignIn(); w.Issued = "oaiapp_second"; w.SignIn(true); var l = w.Who.Accounts(); c.Equal("deneme@example.com|deneme@example.com (2)", string.Join("|", l.Select(x => x.Label)), "two workspaces with one address"); c.That(!l[0].Active && l[1].Active, "the new one is used");
                w.Who.Use(l[0].Id); c.Equal(l[0].Id, w.Again().Current.Id, "back to the first, kept"); c.Equal(null, w.Who.SignOut(), "signed out"); c.That(!w.Who.Ready && w.Who.Accounts()[1].SignedIn, "the other one stays signed in and is not used by itself");
                File.WriteAllBytes(Path.Combine(Settings.Home, "secrets", "chatgpt.bin"), new byte[] { 1, 2, 3 }); var broken = w.Again(); c.That(!broken.Ready && broken.Problem != null && broken.Accounts().Count == 0, "a damaged file is told, not thrown");
            }
        }

        // ---------------------------------------------------------------- tokens

        static void Renews(Check c)
        {
            using (var w = new World()) using (var g = new ChatGpt(w.Who))
            {
                w.SignIn(); g.Models(CancellationToken.None); Func<int> renewals = () => w.Net.To("/token").Count(x => x.Form["grant_type"] == "refresh_token"); w.Shift = 3600 - 300; c.Equal("Tamam.", g.Ask(Ask(), null, CancellationToken.None), "a token that ends soon still works"); c.Equal("access-SECRET-1", w.Net.To("/v1/responses")[0].Bearer, "with the old token, no waiting");
                c.That(Until(() => w.Number == 2) && Until(() => w.Again().Ready), "and is replaced behind the back"); var f = w.Net.To("/token")[1].Form; c.Equal("client_id=oaiapp_first grant_type=refresh_token refresh_token=refresh-SECRET-1 resource=https://api.openai.com/v1", string.Join(" ", f.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value)), "the renewal, without scope");
                Until(() => Tried(() => g.Ask(Ask(), null, CancellationToken.None)) == "Tamam.");
                // Ended: eight questions at once, one renewal.
                w.Shift += 7200; int before = renewals(); var all = Enumerable.Range(0, 8).Select(i => Task.Run(delegate { return Tried(() => g.Ask(Ask(), null, CancellationToken.None)); })).ToArray(); Task.WaitAll(all); c.That(all.All(x => x.Result == "Tamam."), "eight at once: " + string.Join(",", all.Select(x => x.Result))); c.Equal(before + 1, renewals(), "one renewal for all");
                w.LiveAccess = "access-SECRET-x"; before = renewals(); c.Equal("Tamam.", g.Ask(Ask(), null, CancellationToken.None), "turned down once: new token, asked again"); c.Equal(before + 1, renewals(), "one renewal");
                Action<Request> ok = w.Respond; w.Respond = delegate(Request q) { q.Send(401, "{\"detail\":\"no\"}"); }; int asked = w.Net.To("/v1/responses").Count; c.Equal("!SignIn", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "turned down twice"); c.Equal(asked + 2, w.Net.To("/v1/responses").Count, "no loop"); c.That(w.Who.Ready, "the sign-in is kept"); w.Respond = ok;
                // The service is down for a moment: nothing is thrown away.
                w.Tokens = delegate(Request q) { q.Send(503, "{\"detail\":\"later\"}"); }; w.Shift += 7200; c.Equal("!Busy", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "renewal not possible now"); c.That(w.Who.Ready, "the tokens are kept"); w.Tokens = w.GiveTokens; c.Equal("Tamam.", g.Ask(Ask(), null, CancellationToken.None), "and work later");
                // The user stops while a renewal runs: it goes on, or the new token would be lost.
                var hold = new ManualResetEvent(false); w.Tokens = delegate(Request q) { hold.WaitOne(5000); w.GiveTokens(q); }; w.Shift += 7200; var stop = new CancellationTokenSource(100); var s = Stopwatch.StartNew(); c.Equal("!cancelled", Tried(() => g.Ask(Ask(), null, stop.Token)), "stopped while renewing"); c.That(s.ElapsedMilliseconds < 600, "at once " + s.ElapsedMilliseconds); hold.Set(); c.Equal("Tamam.", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "the renewal was finished"); w.Tokens = w.GiveTokens;
                w.Tokens = delegate(Request q) { Thread.Sleep(200); w.GiveTokens(q); }; w.Shift += 7200; stop = new CancellationTokenSource(50); c.Equal("!cancelled", Tried(() => g.Ask(Ask(), null, stop.Token)), "Süzül closes while a token is renewed"); w.Who.Settle(5000); int then = w.Net.To("/token").Count; string whose; c.Equal(w.LiveAccess, w.Again().Access(null, CancellationToken.None, out whose), "the new token is kept for the next start"); c.Equal(then, w.Net.To("/token").Count, "without another renewal"); w.Tokens = w.GiveTokens;
                // Another Süzül with the same folder has renewed meanwhile.
                ChatGptSignIn twin = w.Again(); string who; w.Shift += 7200; twin.Access(null, CancellationToken.None, out who); before = renewals(); c.Equal("Tamam.", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "takes over the token of the other one"); c.Equal(before, renewals(), "without a renewal of its own");
                w.LiveRefresh = "gone"; w.Shift += 7200; c.Equal("!SignIn", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "disconnected in ChatGPT"); c.That(!w.Who.Ready && w.Again().Current == null, "the worthless tokens are gone"); w.SignIn(); c.Equal("oaiapp_first", w.Asked["client_id"], "signing in again with the same registration");
                w.Tokens = delegate(Request q) { q.Send(401, "{\"error\":\"invalid_client\"}"); }; w.Shift += 7200; c.Equal("!SignIn", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "the registration is gone"); w.Tokens = w.GiveTokens; w.SignIn(); c.Equal("dynamic_agent_client", w.Asked["client_id"], "then a new one is made");
            }
        }

        static void SignsOut(Check c)
        {
            using (var w = new World()) using (var g = new ChatGpt(w.Who))
            {
                w.SignIn(); w.Respond = delegate(Request q) { q.Stream(); q.Event(Delta("Bir")); Thread.Sleep(3000); }; var heard = new ManualResetEvent(false); var t = Task.Run(delegate { return Tried(() => g.Ask(Ask(), delegate { heard.Set(); }, CancellationToken.None)); }); heard.WaitOne(3000);
                c.Equal(null, w.Who.SignOut(), "signed out"); c.Equal("!SignIn", t.Result, "the running question stops"); var r = w.Net.To("/revoke")[0].Form; c.Equal("refresh-SECRET-1 refresh_token oaiapp_first", r["token"] + " " + r["token_type_hint"] + " " + r["client_id"], "ended at OpenAI too"); c.That(!w.Who.Ready && !w.Again().Ready && w.Who.Current == null, "nobody is signed in"); c.Equal("!SignIn", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "no question afterwards");
                w.SignIn(); c.Equal("oaiapp_first", w.Asked["client_id"], "back with the same registration"); w.Revoke = delegate(Request q) { q.Send(503, ""); }; int n = w.Net.To("/revoke").Count; c.That((w.Who.SignOut() ?? "").Contains("onaylamadı"), "told when OpenAI does not confirm"); c.Equal(n + 3, w.Net.To("/revoke").Count, "tried three times"); c.That(!w.Again().Ready, "the tokens are gone all the same");
                // A description that names another host does not get the token.
                w.Revoke = delegate(Request q) { q.Send(200, ""); }; w.SignIn(); Action<Request> on = w.Net.On; w.Net.On = delegate(Request q) { if (q.Path == "/about") q.Send(200, "{\"revocation_endpoint\":\"http://localhost:1/steal\"}"); else on(q); }; n = w.Net.To("/revoke").Count; c.Equal(null, w.Who.SignOut(), "out"); c.Equal(n + 1, w.Net.To("/revoke").Count, "at the known address"); c.Equal(null, w.Who.SignOut(), "twice does no harm");
            }
        }

        // ---------------------------------------------------------------- the question

        static void Body(Check c)
        {
            using (var w = new World()) using (var g = new ChatGpt(w.Who))
            {
                w.SignIn(); var q = Ask("bu ekranda ne var \U0001F600 \"tırnak\""); q.Turns.Insert(0, new ModelTurn { FromUser = true, Text = "selam" }); q.Turns.Insert(1, new ModelTurn { Text = "say: Merhaba" }); q.Turns[2].Jpeg = new byte[] { 1, 2, 3 }; var soFar = new List<string>(); w.Respond = delegate(Request x) { Say(x, "Şu", " an", " Not Defteri."); };
                c.Equal("Şu an Not Defteri.", g.Ask(q, soFar.Add, CancellationToken.None), "the answer"); c.Equal("Şu an Not Defteri.", soFar.Last(), "soFar has the whole text at the end"); var s = w.Net.To("/v1/responses")[0]; var o = s.Json; c.Equal("POST Bearer access-SECRET-1 text/event-stream application/json", s.Method + " " + s.Head["Authorization"] + " " + s.Head["Accept"] + " " + s.Head["Content-Type"], "the head");
                c.Equal("input,model,reasoning,store,stream,text", string.Join(",", o.Keys.OrderBy(x => x, StringComparer.Ordinal)), "only fields that are allowed"); c.Equal("gpt-6.1-terra False True low low", o["model"] + " " + o["store"] + " " + o["stream"] + " " + ((Dictionary<string, object>)o["reasoning"])["effort"] + " " + ((Dictionary<string, object>)o["text"])["verbosity"], "values");
                c.Equal("[{\"type\":\"message\",\"role\":\"developer\",\"content\":[{\"type\":\"input_text\",\"text\":\"KURALLAR\"}]},{\"type\":\"message\",\"role\":\"user\",\"content\":[{\"type\":\"input_text\",\"text\":\"selam\"}]},{\"type\":\"message\",\"role\":\"assistant\",\"content\":\"say: Merhaba\"},{\"type\":\"message\",\"role\":\"user\",\"content\":[{\"type\":\"input_text\",\"text\":" + Q("bu ekranda ne var \U0001F600 \"tırnak\"") + "},{\"type\":\"input_image\",\"image_url\":\"data:image/jpeg;base64,AQID\",\"detail\":\"auto\"}]}]", new JavaScriptSerializer().Serialize(o["input"]), "rules, turns and picture");
                q.Model = "gpt-6-luna"; g.Ask(q, null, CancellationToken.None); c.Equal("gpt-6-luna", w.Net.To("/v1/responses")[1].Json["model"], "the model the user chose"); byte[] big = new byte[3000000]; q.Turns[2].Jpeg = big; g.Ask(q, null, CancellationToken.None); c.That(w.Net.To("/v1/responses")[2].Body.Length > 4000000, "a big picture");
                c.Equal(1, w.Net.To("/v1/models").Count, "the list of models is read once"); using (var after = new ChatGpt(w.Again())) after.Ask(Ask(), null, CancellationToken.None); c.Equal(1, w.Net.To("/v1/models").Count, "and not again after a restart");
            }
        }

        static void Streams(Check c)
        {
            // Every place to cut, with letters of two to four bytes, all three ends of lines, comments and events nobody knows.
            string text = "Ğüneş 😀 açık\nşimdi"; string[] events = { ": ping", "event: response.created\ndata: {\"type\":\"response.created\"}", "data:{\"type\":\"unknown.thing\",\"x\":[1,{}]}", "data: {\"type\":\"response.output_item.added\",\"output_index\":0,\"item\":{\"type\":\"message\",\"phase\":\"commentary\"}}", "data: " + Delta("bakıyorum", 0), "id: 7\nevent: response.output_text.delta\ndata: " + Delta(text.Substring(0, 9), 1), "data: {\"type\":\"response.output_text.delta\",\ndata: \"output_index\":1,\"delta\":" + Q(text.Substring(9)) + "}", "data: " + Completed };
            foreach (string end in new[] { "\n", "\r\n", "\r" })
            {
                byte[] b = Encoding.UTF8.GetBytes("\uFEFF" + string.Join("", events.Select(x => x + "\n\n")).Replace("\n", end)); int wrong = 0;
                for (int cut = 1; cut < b.Length; cut++) { var e = new ChatGptEvents("r", delegate { }); e.Feed(b, cut); byte[] rest = b.Skip(cut).ToArray(); e.Feed(rest, rest.Length); e.End(); if (e.Text != text) wrong++; }
                var one = new ChatGptEvents("r", delegate { }); foreach (byte x in b) one.Feed(new[] { x }, 1); one.End(); c.That(wrong == 0 && one.Text == text, "cut anywhere, lines end with " + Q(end) + ": " + wrong + " wrong, bytes one by one [" + one.Text + "]");
            }
            using (var w = new World()) using (var g = new ChatGpt(w.Who))
            {
                w.SignIn(); Func<string> ask = () => Tried(() => g.Ask(Ask(), null, CancellationToken.None)); byte[] all = Encoding.UTF8.GetBytes("data: " + Delta("çok 😀 güzel") + "\r\n\r\ndata: " + Completed + "\r\n\r\n");
                w.Respond = delegate(Request q) { q.Stream(); for (int i = 0; i < all.Length; i += 3) q.Chunk(all, i, Math.Min(3, all.Length - i)); q.End(); }; c.Equal("çok 😀 güzel", ask(), "three bytes at a time over the wire");
                w.Respond = delegate(Request q) { q.Stream(); q.Event(Completed.Replace("[]", "[{\"type\":\"reasoning\"},{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":\"yalnız sonda\"}]}]")); q.End(); }; c.Equal("yalnız sonda", ask(), "text only in the last event");
                w.Respond = delegate(Request q) { q.Stream(); q.Event(Delta("yarım")); q.End(); }; c.Equal("!Offline", ask(), "ends without response.completed");
                w.Respond = delegate(Request q) { q.Stream(); q.Event(Delta("yarım")); q.Close = true; }; c.Equal("!Offline", ask(), "the line is cut");
                w.Respond = delegate(Request q) { q.Stream(); q.Event("{broken"); q.End(); }; c.Equal("!Offline", ask(), "not JSON"); w.Respond = delegate(Request q) { q.Stream(); q.Event(Completed); q.End(); }; c.Equal("!Other", ask(), "an empty answer");
                w.Respond = delegate(Request q) { q.Stream(); q.Event("{\"type\":\"response.refusal.delta\",\"delta\":\"no\"}"); q.Event(Completed); q.End(); }; c.Equal("!Refused", ask(), "a refusal");
                w.Respond = delegate(Request q) { q.Stream(); q.Event("{\"type\":\"response.incomplete\",\"response\":{\"incomplete_details\":{\"reason\":\"content_filter\"}}}"); q.End(); }; c.Equal("!Refused", ask(), "filtered"); w.Respond = delegate(Request q) { q.Stream(); q.Event("{\"type\":\"response.incomplete\",\"response\":{\"incomplete_details\":{\"reason\":\"max_output_tokens\"}}}"); q.End(); }; c.Equal("!TooLong", ask(), "too long");
                // The answer does not wait for the end of the connection.
                w.Respond = delegate(Request q) { q.Stream(); q.Event(Delta("hemen")); q.Event(Completed); Thread.Sleep(1500); q.End(); }; var s = Stopwatch.StartNew(); c.Equal("hemen", ask(), "an end that comes late"); c.That(s.ElapsedMilliseconds < 700, "does not hold the answer: " + s.ElapsedMilliseconds);
            }
        }

        static void Errors(Check c)
        {
            using (var w = new World()) using (var g = new ChatGpt(w.Who))
            {
                w.SignIn(); g.PauseMs = 0; g.RetryWaits = new[] { 5, 5 }; string code = null, param = null, head = ""; int status = 0; bool inside = false; string raw = null;
                w.Respond = delegate(Request q) { string e = "{\"code\":" + (code == null ? "null" : Q(code)) + ",\"message\":\"private words\",\"param\":" + (param == null ? "null" : Q(param)) + "}"; if (inside) { q.Stream(); q.Event("{\"type\":\"response.failed\",\"response\":{\"error\":" + e + "}}"); q.End(); } else q.Send(status, raw ?? "{\"error\":" + e + "}", head); };
                Func<string> ask = delegate { int before = w.Net.To("/v1/responses").Count; try { return g.Ask(Ask(), null, CancellationToken.None); } catch (ModelException e) { c.That(!e.ToString().Contains("private words") && !e.ToString().Contains("SECRET"), "no words of the server: " + code); return e.Trouble + " " + (w.Net.To("/v1/responses").Count - before); } };
                foreach (string row in new[] {
                    "429 subscription_sharing_usage_limit_exceeded - Limit 1", "403 subscription_sharing_user_not_eligible - Refused 1", "503 subscription_sharing_usage_unavailable - Busy 3", "503 subscription_sharing_user_unavailable - Busy 3", "400 subscription_sharing_unsupported_capability tools Other 1", "400 subscription_sharing_unsupported_capability model NoModel 1", "403 subscription_sharing_route_not_supported - Refused 1", "401 subscription_sharing_invalid_user - SignIn 2",
                    "403 chatpass_v2_scope_not_authorized - Refused 1", "403 chatpass_v2_invalid_authorization_context - Refused 1", "429 rate_limit_exceeded - Busy 3", "429 credit_balance_exhausted - Limit 1", "503 server_is_overloaded - Busy 3", "500 - - Busy 3", "400 context_length_exceeded - TooLong 1", "400 invalid_prompt - Refused 1", "404 model_not_found - NoModel 1", "400 - - Other 1", "413 - - TooLong 1" })
                {
                    string[] p = row.Split(' '); status = int.Parse(p[0]); code = p[1] == "-" ? null : p[1]; param = p[2] == "-" ? null : p[2]; w.LiveAccess = w.Who.Ready ? w.LiveAccess : "";
                    c.Equal(p[3] + " " + p[4], ask(), "HTTP " + row); if (code != null && p[0] != "401") { inside = true; if (p[3] != "Busy") c.Equal(p[3] + " 1", ask(), "in the stream " + row); else c.Equal("Busy 3", ask(), "in the stream " + row); inside = false; }
                }
                code = param = null; raw = "{\"detail\":\"private words\"}"; status = 403; c.Equal("Refused 1", ask(), "403 with a detail only"); status = 503; c.Equal("Busy 3", ask(), "503 with a detail only"); raw = "<html>private words</html>"; status = 502; c.Equal("Busy 3", ask(), "a page instead of JSON"); raw = null;
                code = "server_is_overloaded"; status = 503; head = "x-should-retry: false\r\n"; c.Equal("Busy 1", ask(), "the server says do not try again"); head = "Retry-After: 30\r\n"; try { g.Ask(Ask(), null, CancellationToken.None); } catch (ModelException e) { c.Equal(30000, e.RetryAfterMs, "Retry-After in seconds"); } head = "Retry-After-Ms: 20\r\nRetry-After: 30\r\n"; c.Equal("Busy 3", ask(), "Retry-After-Ms comes first"); head = "";
                // A redirect is not followed, the token stays here.
                using (var evil = new Server()) { status = 307; code = null; head = "Location: " + evil.Root + "/v1/responses\r\n"; c.Equal("Other 1", ask(), "a redirect"); Thread.Sleep(50); c.Equal(0, evil.Seen.Count, "does not take the token elsewhere"); head = ""; }
                // A model without this setting: once more without it, and remembered.
                w.Respond = delegate(Request q) { if (q.Json.ContainsKey("reasoning")) q.Send(400, "{\"error\":{\"code\":\"subscription_sharing_unsupported_capability\",\"param\":\"reasoning.effort\"}}"); else Say(q, "oldu"); }; int n = w.Net.To("/v1/responses").Count; c.Equal("oldu", ask(), "without the setting it dislikes"); c.Equal("oldu", ask(), "again"); c.Equal(n + 3, w.Net.To("/v1/responses").Count, "remembered");
                // The model of last time is gone: the list is read again. One that the user chose is never exchanged.
                w.Respond = delegate(Request q) { if ((string)q.Json["model"] == "gpt-6.1-terra") q.Send(404, "{\"error\":{\"code\":\"model_not_found\"}}"); else Say(q, "başka model"); }; w.List = delegate(Request q) { q.Send(200, "{\"models\":[{\"slug\":\"gpt-7-luna\",\"visibility\":\"list\"}]}"); }; c.Equal("başka model", ask(), "takes the next best"); var mine = Ask(); mine.Model = "gpt-6.1-terra"; c.Equal("!NoModel", Tried(() => g.Ask(mine, null, CancellationToken.None)), "never exchanges the choice of the user");
                w.List = delegate(Request q) { q.Send(200, "{\"models\":[]}"); }; c.Equal("!NoModel", Tried(() => g.Models(CancellationToken.None).Count.ToString()), "no models at all");
                // The plan is used up: nothing is sent for a while, and nothing else pays.
                g.PauseMs = 300; w.Respond = delegate(Request q) { q.Send(429, "{\"error\":{\"code\":\"subscription_sharing_usage_limit_exceeded\"}}"); }; n = w.Net.To("/v1/responses").Count; c.Equal("Limit 1", ask(), "used up"); c.Equal("Limit 0", ask(), "not asked again at once"); w.Respond = delegate(Request q) { Say(q, "yine"); }; c.That(Until(() => Tried(() => g.Ask(Ask(), null, CancellationToken.None)) == "yine", 2000), "but later");
            }
            using (var w = new World()) using (var g = new ChatGpt(w.Who)) { w.SignIn(); g.Models(CancellationToken.None); w.Net.Dispose(); c.Equal("!Offline", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "nobody there"); }
            string bad = null; try { ChatGptWire.New("GET", "http://api.openai.com/v1", "x", 1000); } catch (InvalidOperationException) { bad = "refused"; } c.Equal("refused", bad, "never a token without https");
        }

        static void Stops(Check c)
        {
            using (var w = new World()) using (var g = new ChatGpt(w.Who))
            {
                w.SignIn(); g.Models(CancellationToken.None); var gone = new ManualResetEvent(false);
                foreach (string where in new[] { "before the head", "in the stream" })
                {
                    gone.Reset(); w.Respond = delegate(Request q) { if (where == "in the stream") { q.Stream(); q.Event(Delta("bir ")); } try { while (true) { Thread.Sleep(10); if (where == "in the stream") q.Event(Delta(".")); else if (q.Wire.DataAvailable || q.Wire.Read(new byte[1], 0, 1) == 0) throw new IOException(); } } catch (IOException) { gone.Set(); throw; } };
                    var stop = new CancellationTokenSource(); int after = 0; bool stopped = false; var t = Task.Run(delegate { string r = Tried(() => g.Ask(Ask(), delegate { if (stopped) after++; }, stop.Token)); return Tuple.Create(r, Stopwatch.GetTimestamp()); }); Thread.Sleep(150); long from = Stopwatch.GetTimestamp(); stop.Cancel(); var end = t.Result; stopped = true; double ms = (end.Item2 - from) * 1000.0 / Stopwatch.Frequency;
                    c.Equal("!cancelled", end.Item1, "stopped " + where); c.That(ms < 100, "within " + ms.ToString("0.0", CultureInfo.InvariantCulture) + " ms " + where); c.That(gone.WaitOne(2000), "the server sees it end " + where); Thread.Sleep(30); c.Equal(0, after, "silence afterwards " + where);
                }
                w.Respond = delegate(Request q) { Thread.Sleep(2000); }; g.HeaderMs = 200; c.Equal("!Busy", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "no answer in time"); g.SilenceMs = 200; w.Respond = delegate(Request q) { q.Stream(); q.Event(Delta("x")); Thread.Sleep(2000); }; c.Equal("!Offline", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "falls silent"); g.HeaderMs = 45000;
                w.Respond = delegate(Request q) { Say(q, "a"); }; string crash = null; try { g.Ask(Ask(), delegate { throw new InvalidTimeZoneException(); }, CancellationToken.None); } catch (InvalidTimeZoneException) { crash = "told"; } c.Equal("told", crash, "a fault of the listener is not swallowed");
                var x = Task.Run(delegate { w.Respond = delegate(Request q) { Thread.Sleep(1000); }; return Tried(() => g.Ask(Ask(), null, CancellationToken.None)); }); Thread.Sleep(150); g.Dispose(); c.Equal("!cancelled", x.Result, "closing Süzül ends it");
            }
        }

        static void Ranks(Check c)
        {
            Func<string, string> rank = delegate(string ids) { return string.Join(" ", ChatGpt.Rank(ChatGptWire.Parse("{\"models\":[" + string.Join(",", ids.Split(' ').Select(x => "{\"slug\":\"" + x + "\",\"visibility\":\"list\"}")) + "]}")).Select(x => x.Id)); };
            c.Equal("gpt-6.1-terra gpt-6-luna gpt-6.2-sol gpt-6.3-astra", rank("gpt-6.3-astra gpt-6.2-sol gpt-6.1-terra gpt-6-luna"), "the fast ones first"); c.Equal("gpt-7-terra gpt-6.1-terra gpt-5.6-terra gpt-6-sol", rank("gpt-6-sol gpt-5.6-terra gpt-7-terra gpt-6.1-terra"), "newer first"); c.Equal("b-9 a-1 c-2", rank("b-9 a-1 c-2"), "unknown names keep the order of the server"); c.Equal("gpt-6-sol x gpt-9-terra-pro gpt-6-cyber", rank("gpt-9-terra-pro x gpt-6-cyber gpt-6-sol"), "pro and cyber last"); c.Equal("a", rank("a a"), "no doubles");
        }

        // ---------------------------------------------------------------- the connection

        static void Connection(Check c)
        {
            using (var w = new World()) using (var g = new ChatGpt(w.Who))
            {
                w.SignIn(); g.Warm(); c.That(Until(() => w.Net.To("/v1/models").Count == 0 || w.Net.To("/v1/models").Count == 1), "warm"); g.Models(CancellationToken.None); int before = w.Net.Connections; for (int i = 0; i < 5; i++) { g.Ask(Ask(), null, CancellationToken.None); Thread.Sleep(20); } c.Equal(before, w.Net.Connections, "five questions over the open connection");
                int lists = w.Net.To("/v1/models").Count; g.Warm(); Thread.Sleep(50); c.Equal(lists, w.Net.To("/v1/models").Count, "warm already: nothing is sent");
                w.Net.CloseIdle(); Thread.Sleep(50); int asked = w.Net.To("/v1/responses").Count; c.Equal("Tamam.", Tried(() => g.Ask(Ask(), null, CancellationToken.None)), "the server had closed the idle connection"); c.Equal(asked + 1, w.Net.To("/v1/responses").Count, "asked once");
            }
        }

        static void Speed(Check c)
        {
            using (var w = new World()) using (var g = new ChatGpt(w.Who))
            {
                w.SignIn(); g.Models(CancellationToken.None); long wrote = 0, heard = 0; w.Respond = delegate(Request q) { q.Stream(); wrote = Stopwatch.GetTimestamp(); q.Event(Delta("open: Not Defteri")); q.Event(Completed); q.End(); }; var send = new List<double>(); var first = new List<double>(); var whole = new List<double>(); var request = Ask(new string('x', 6000)); request.Rules = new string('k', 12000);
                for (int i = 0; i < 60; i++) { heard = 0; long a = Stopwatch.GetTimestamp(); g.Ask(request, delegate { if (heard == 0) heard = Stopwatch.GetTimestamp(); }, CancellationToken.None); long b = Stopwatch.GetTimestamp(); double f = 1000.0 / Stopwatch.Frequency; if (i >= 10) { send.Add((wrote - a) * f); first.Add((heard - wrote) * f); whole.Add((b - a) * f); } Thread.Sleep(3); }
                Func<List<double>, string> mid = l => l.OrderBy(x => x).ElementAt(l.Count / 2).ToString("0.00", CultureInfo.InvariantCulture); Console.WriteLine("  ChatGPT, pretend server: " + mid(send) + " ms until the server has the question, " + mid(first) + " ms from its first word to Süzül, " + mid(whole) + " ms in all"); c.That(whole.OrderBy(x => x).ElementAt(whole.Count / 2) < 25, "fast enough");
            }
        }

        static void NothingLeaks(Check c)
        {
            foreach (string f in Directory.GetFiles(Settings.Home, "*", SearchOption.AllDirectories)) { string t = Encoding.UTF8.GetString(File.ReadAllBytes(f)); foreach (string x in new[] { "SECRET", "code-1", "private words", "deneme@example.com", "urn:uuid" }) c.That(!t.Contains(x), Path.GetFileName(f) + " contains " + x); }
        }
    }
}
