// Sign in with ChatGPT: the user's own plan answers, without a key and without API credits. OpenAI documents this way for free open-source apps that run on
// the user's PC (developers.openai.com/siwc/token-sharing-open-source and its pages sign-in, profiles-and-sessions, token-reference, errors-and-recovery).
// The user signs in at auth.openai.com in their own browser; no password ever passes through Süzül. No client secret and no partner key are needed.
using System;
using System.Collections.Generic;
using System.ComponentModel;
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
    /// <summary>One sign-in as the settings may show it.</summary>
    public sealed class ChatGptAccount
    {
        public string Id = "", Label = "";      // Label: the e-mail address, with a number behind it when two sign-ins have the same one (two workspaces)
        public bool Active, SignedIn;
        public bool PlanOn;                     // false: signed in, but the use of the plan was not allowed
    }

    /// <summary>The addresses of OpenAI, from the pages above and auth.openai.com/.well-known/openid-configuration. Tests put a pretend server here.</summary>
    sealed class ChatGptPlaces
    {
        public string Issuer = "https://auth.openai.com", Authorize = "https://auth.openai.com/api/accounts/authorize", Token = "https://auth.openai.com/api/accounts/oauth/token",
            Revoke = "https://auth.openai.com/api/accounts/oauth/revoke", Keys = "https://auth.openai.com/.well-known/jwks.json", About = "https://auth.openai.com/.well-known/openid-configuration",
            Resource = "https://api.openai.com/v1", Api = "https://api.openai.com/v1";
    }

    public sealed class ChatGptSignIn
    {
        /// <summary>One of the two labels OpenAI recommends (developers.openai.com/siwc/website); the same in every language.</summary>
        public const string ButtonText = "Continue with ChatGPT";
        /// <summary>Where the user sees and limits the use of the plan (ui-ux-guidelines).</summary>
        public const string UsageLink = "https://chatgpt.com/settings/usage";
        public static string UsingPlan { get { return Settings.L("ChatGPT planın kullanılıyor", "Using ChatGPT plan"); } }
        public static string ManageUsage { get { return Settings.L("Kullanımı yönet", "Manage usage"); } }
        public static string Offer { get { return Settings.L("Süzül kendi ChatGPT planınla düşünsün. Kullanım planına ya da ChatGPT kredine sayılır, Süzül ayrıca para almaz.", "Let Süzül think with your own ChatGPT plan. It counts towards your plan or your ChatGPT credits; Süzül itself charges nothing."); } }
        public static string WelcomeTitle { get { return Settings.L("ChatGPT planın kullanılıyor", "You're using your ChatGPT plan"); } }
        public static string WelcomeText { get { return Settings.L("Süzül'ün ChatGPT'ye sorduğu her şey planından sayılır. Ne kadar kullanacağını ChatGPT ayarlarından belirleyebilirsin.", "What Süzül asks ChatGPT counts towards your plan. You can manage the usage in your ChatGPT settings."); } }
        public static string WelcomeButton { get { return Settings.L("Tamam", "Got it"); } }

        const string FirstClient = "dynamic_agent_client", PlanScope = "chatgpt.tokens.use.direct", AllScopes = "openid profile email offline_access resource.invoke " + PlanScope;
        const string Kept = "chatgpt", KeptHost = "chatgpt-host", CallbackPath = "/auth/callback";

        static readonly object once = new object(); static ChatGptSignIn shared;
        /// <summary>The one that the settings and the brain use together.</summary>
        public static ChatGptSignIn Shared { get { lock (once) return shared ?? (shared = new ChatGptSignIn()); } }

        internal ChatGptPlaces Places = new ChatGptPlaces();
        internal Action<string> OpenBrowser = delegate(string link) { using (Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })) { } };
        internal Func<long> Clock = delegate { return Unix(DateTime.UtcNow); };
        internal int SignInMs = 600000;         // "at least 10 minutes" (siwc/website): some people have to look for their password
        internal int[] RevokeWaits = { 0, 500, 1500 };
        internal int AnswerMs = 15000;
        /// <summary>Somebody signed in or out, or the sign-in ended. Any thread.</summary>
        public event Action Changed;
        /// <summary>Requests with the tokens of this account must stop now.</summary>
        internal event Action<string> Ending;

        // Everything below is encrypted by Windows for this user (Secrets), in one file, so that a token and the token that replaces it are never mixed.
        sealed class Account
        {
            public string Id = "", ClientId = "", Subject = "", Email = "", Access = "", Refresh = "", Model = "";
            public long ExpiresAt, RenewFrom, SavedAt;
            public bool Plan, AskConsent;       // AskConsent: the user said no before, so the next sign-in has to show the question again
        }
        sealed class Store { public string Active = ""; public bool Welcomed; public List<Account> Accounts = new List<Account>(); }

        readonly object gate = new object(); Store store; string problem; int signing;
        readonly Dictionary<string, Task> renewing = new Dictionary<string, Task>();

        // ---------------------------------------------------------------- what the settings show

        public List<ChatGptAccount> Accounts()
        {
            lock (gate)
            {
                var list = new List<ChatGptAccount>(); if (!Load()) return list;
                foreach (Account a in store.Accounts)
                {
                    if (a.Subject.Length == 0) continue;
                    string name = a.Email.Length > 0 ? a.Email : Settings.L("ChatGPT hesabı", "ChatGPT account"); int same = list.Count(x => x.Label == name || x.Label.StartsWith(name + " (", StringComparison.Ordinal));
                    list.Add(new ChatGptAccount { Id = a.Id, Label = same == 0 ? name : name + " (" + (same + 1).ToString(CultureInfo.InvariantCulture) + ")", Active = a.Id == store.Active, SignedIn = a.Refresh.Length > 0 || a.Access.Length > 0, PlanOn = a.Plan });
                }
                return list;
            }
        }
        /// <summary>The account in use, null when nobody is signed in.</summary>
        public ChatGptAccount Current { get { return Accounts().FirstOrDefault(a => a.Active && a.SignedIn); } }
        /// <summary>Signed in and allowed to use the plan. Asks nobody.</summary>
        public bool Ready { get { lock (gate) { if (!Load()) return false; Account a = Active(); return a != null && a.Plan && (a.Refresh.Length > 0 || a.ExpiresAt > Clock()); } } }
        /// <summary>For the user, when the kept sign-in could not be read or written; else null.</summary>
        public string Problem { get { lock (gate) { Load(); return problem; } } }

        /// <summary>The message after the very first sign-in is due; OpenAI wants it shown once, never again.</summary>
        public bool WelcomeDue { get { lock (gate) return Load() && !store.Welcomed && Ready; } }
        public void Welcomed() { lock (gate) { Need(); store.Welcomed = true; Keep(); } }

        /// <summary>Works with another account that is signed in already.</summary>
        public void Use(string id) { lock (gate) { Need(); if (!store.Accounts.Any(a => a.Id == id)) throw new ArgumentException("There is no such account.", "id"); store.Active = id; Keep(); } Tell(); }

        void Tell() { var c = Changed; if (c != null) c(); }
        Account Active() { return store.Accounts.FirstOrDefault(a => a.Id == store.Active); }

        /// <summary>Lock held. false: the file is there but cannot be read at this moment; it must not be written over then.</summary>
        bool Load()
        {
            if (store != null) return true;
            try { store = Read() ?? new Store(); problem = null; return true; }
            catch (ModelException e)
            {
                if (problem != e.Message) ErrorLog.Write("chatgpt", e); problem = e.Message;
                if (e.Trouble != ModelTrouble.Key) return false; store = new Store(); return true;
            }
        }
        /// <summary>Lock held.</summary>
        void Need() { if (!Load()) throw new ModelException(ModelTrouble.Other, problem); }
        static Store Read()
        {
            string text = Secrets.Get(Kept); if (text == null) return null;
            Store s; try { s = new JavaScriptSerializer().Deserialize<Store>(text); } catch (ArgumentException) { s = null; } catch (InvalidOperationException) { s = null; }      // the text itself must not get into the log
            if (s == null || s.Accounts == null) throw new ModelException(ModelTrouble.Key, Settings.L("Kayıtlı ChatGPT girişin okunamadı. Ayarlardan yeniden giriş yap.", "Your saved ChatGPT sign-in could not be read. Sign in again in the settings."));
            s.Accounts.RemoveAll(a => a == null || string.IsNullOrEmpty(a.Id) || string.IsNullOrEmpty(a.ClientId)); return s;
        }
        /// <summary>Lock held. false: only kept until Süzül closes; the user finds it in Problem.</summary>
        bool Keep()
        {
            try { Secrets.Set(Kept, new JavaScriptSerializer().Serialize(store)); problem = null; return true; }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is Win32Exception)) throw;
                ErrorLog.Write("chatgpt", e); problem = Settings.L("ChatGPT girişin kaydedilemedi. Süzül kapanınca yeniden giriş yapman gerekecek.", "Your ChatGPT sign-in could not be saved. You will have to sign in again after Süzül closes."); return false;
            }
        }

        /// <summary>A random name for this installation, which OpenAI asks for ("urn:uuid:" and a UUIDv4). It says nothing about the user. On another PC the file does not open, which is right: that is another host.</summary>
        static string Host()
        {
            string h = null; try { h = Secrets.Get(KeptHost); } catch (ModelException e) { if (e.Trouble != ModelTrouble.Key) throw; ErrorLog.Write("chatgpt host", e); }
            if (string.IsNullOrEmpty(h)) { h = "urn:uuid:" + Guid.NewGuid().ToString("D"); Secrets.Set(KeptHost, h); }
            return h;
        }

        // ---------------------------------------------------------------- signing in

        sealed class Attempt { public string State, Nonce, Verifier, Redirect, Client; public bool First; }

        /// <summary>Opens the browser and waits until the user is back. progress gets short sentences for the user, on this thread. another: a further account or workspace.
        /// Throws ModelException, or OperationCanceledException when cancelled. The account in use stays as it is until the new one is checked.</summary>
        public ChatGptAccount SignIn(Action<string> progress, CancellationToken cancel, bool another = false)
        {
            if (Interlocked.Exchange(ref signing, 1) != 0) throw new ModelException(ModelTrouble.Busy, Settings.L("Tarayıcıda zaten açık bir giriş var. Onu tamamla ya da vazgeç.", "A sign-in is already open in the browser. Finish it or cancel it."));
            try { return SignInOnce(progress ?? delegate { }, cancel, another); }
            catch (ModelException e) { if (e.InnerException != null) ErrorLog.Write("chatgpt sign-in", e); throw; }
            finally { Interlocked.Exchange(ref signing, 0); }
        }

        ChatGptAccount SignInOnce(Action<string> progress, CancellationToken cancel, bool another)
        {
            Account known = null; bool consent = false; string host;
            lock (gate) { Need(); known = another ? store.Accounts.LastOrDefault(a => a.Subject.Length == 0) : Active() ?? store.Accounts.LastOrDefault(); if (known != null) consent = known.AskConsent; }
            try { host = Host(); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException || e is Win32Exception)) throw; throw new ModelException(ModelTrouble.Other, Settings.L("Süzül'ün klasörüne yazılamıyor, bu yüzden giriş başlatılamadı.", "Süzül cannot write to its folder, so the sign-in could not start."), 0, e); }
            var t = new Attempt { State = Random(32), Nonce = Random(32), Verifier = Random(64), First = known == null, Client = known == null ? FirstClient : known.ClientId };
            HttpListener door = OpenDoor(t); HttpListenerContext back = null;
            try
            {
                var q = new List<string> { "client_id=" + Esc(t.Client) }; if (t.First) q.Add("agent_name_hint=" + Esc("Süzül"));
                q.Add("ext_agent_host_id=" + Esc(host)); q.Add("response_type=code"); q.Add("redirect_uri=" + Esc(t.Redirect)); q.Add("scope=" + Esc(AllScopes)); q.Add("resource=" + Esc(Places.Resource));
                q.Add("state=" + t.State); q.Add("nonce=" + t.Nonce); q.Add("code_challenge_method=S256"); q.Add("code_challenge=" + Challenge(t.Verifier));
                // id_token_hint and login_hint are optional and stay out: a link ends up in the browser's history and command line. The user picks the account instead.
                if (consent) q.Add("prompt=consent");
                Task<List<Dictionary<string, object>>> keys = Task.Factory.StartNew(delegate { return Keys(cancel); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);      // read while the user signs in
                keys.ContinueWith(delegate(Task x) { x.Exception.ToString(); }, TaskContinuationOptions.OnlyOnFaulted);       // looked at below, unless the user gives up before
                cancel.ThrowIfCancellationRequested();
                try { OpenBrowser(Places.Authorize + "?" + string.Join("&", q)); }
                catch (Exception e) { if (!(e is Win32Exception || e is FileNotFoundException)) throw; throw new ModelException(ModelTrouble.Other, Settings.L("Tarayıcın açılamadı. Windows'ta varsayılan bir tarayıcı seçip yeniden dene.", "Your browser could not be opened. Choose a default browser in Windows and try again."), 0, e); }
                progress(Settings.L("Tarayıcın açıldı. Orada ChatGPT ile giriş yapıp izin ver, seni bekliyorum. “Kuruluşun kısıtlıyor” yazarsa vazgeçip kişisel hesabınla dene.", "Your browser is open. Sign in with ChatGPT there and allow it. I'll wait here. If it says that your organization restricts this, cancel and try your personal account."));
                back = WaitForUser(door, t, cancel);
                progress(Settings.L("Geldin, girişi kontrol ediyorum.", "You're back. Checking the sign-in."));
                ChatGptAccount done = Finish(back, t, known, keys, cancel);
                Page(back, true, null); back = null; Tell(); return done;
            }
            catch (ModelException e) { if (back != null) { Page(back, false, e.Message); back = null; } throw; }
            finally { if (back != null) Page(back, false, null); ((IDisposable)door).Dispose(); }
        }

        /// <summary>Only on 127.0.0.1, so no administrator rights and no firewall question. The port is new every time, which the page allows ("only the port may vary").</summary>
        static HttpListener OpenDoor(Attempt t)
        {
            for (int tries = 0; ; tries++)
            {
                var free = new TcpListener(IPAddress.Loopback, 0); free.Start(); int port; try { port = ((IPEndPoint)free.LocalEndpoint).Port; } finally { free.Stop(); }
                string root = "http://127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture); var l = new HttpListener(); l.IgnoreWriteExceptions = false;
#if MAC
                Door.At(l, root + "/");
#else
                l.Prefixes.Add(root + "/");
#endif
                try { l.Start(); }
                catch (HttpListenerException e) { l.Close(); if (tries < 20) continue; throw new ModelException(ModelTrouble.Other, Settings.L("Giriş için bu bilgisayarda bir kapı açılamadı.", "The sign-in could not open a port on this PC."), 0, e); }      // someone took the port in between
                t.Redirect = root + CallbackPath; return l;
            }
        }

        /// <summary>Takes the one answer that belongs to this attempt. Others (a page that guesses, the icon of the browser) are sent away and do not end it.</summary>
        HttpListenerContext WaitForUser(HttpListener door, Attempt t, CancellationToken cancel)
        {
            var clock = Stopwatch.StartNew();
            while (true)
            {
                IAsyncResult next = door.BeginGetContext(null, null); int left = (int)Math.Max(0, SignInMs - clock.ElapsedMilliseconds);
                int who = WaitHandle.WaitAny(new[] { cancel.WaitHandle, next.AsyncWaitHandle }, left); cancel.ThrowIfCancellationRequested();
                if (who == WaitHandle.WaitTimeout) throw new ModelException(ModelTrouble.SignIn, Settings.L("Giriş çok uzun sürdü, bekleme bitti. Hazır olunca yeniden dene.", "The sign-in took too long, so I stopped waiting. Try again when you are ready."));
                HttpListenerContext c; try { c = door.EndGetContext(next); } catch (HttpListenerException) { continue; }        // one broken connection
                HttpListenerRequest r = c.Request;
                if (r.HttpMethod == "GET" && r.IsLocal && r.Url.AbsolutePath == CallbackPath && t.Redirect.StartsWith("http://" + r.UserHostName + "/", StringComparison.Ordinal) && Same(One(r, "state"), t.State)) return c;
                try { c.Response.StatusCode = 404; c.Response.Close(); } catch (HttpListenerException) { c.Response.Abort(); }
            }
        }
        static string Closed() { return Settings.L("Bu ChatGPT hesabını yöneten kuruluş, Süzül gibi uygulamalara izin vermiyor. Yönetici izin verebilir ya da kişisel hesabınla girebilirsin.", "The organization that manages this ChatGPT account does not allow apps such as Süzül. Its administrator can allow it, or you can sign in with your personal account."); }
        /// <summary>null when it is missing or given twice.</summary>
        static string One(HttpListenerRequest r, string name) { string[] v = r.QueryString.GetValues(name); return v != null && v.Length == 1 ? v[0] : null; }

        ChatGptAccount Finish(HttpListenerContext back, Attempt t, Account known, Task<List<Dictionary<string, object>>> keys, CancellationToken cancel)
        {
            HttpListenerRequest r = back.Request; string error = One(r, "error"), code = One(r, "code"), client = One(r, "client_id"), issuer = One(r, "iss");
            // RFC 9207; the documentation shows an answer without it, so only a wrong one is refused.
            if (r.QueryString["iss"] != null && issuer != Places.Issuer) throw Odd("another issuer in the callback");
            // An account of a company or school: its administrator decides about open-source apps (seen: 3p_delegated_access_policy_denied). The user refused nothing.
            if (error != null && ((One(r, "error_description") ?? "") + (One(r, "error_code") ?? "") + error).IndexOf("policy", StringComparison.OrdinalIgnoreCase) >= 0) throw new ModelException(ModelTrouble.Refused, Closed());
            if (error == "access_denied")
            {
                if (known != null) lock (gate) { known.AskConsent = true; Keep(); }
                throw new ModelException(ModelTrouble.Refused, Settings.L("ChatGPT planını kullanma izni vermedin, sorun değil. İstersen sonra yeniden deneyebilirsin.", "You did not allow Süzül to use your ChatGPT plan. That's fine, you can try again later if you like."));
            }
            if (r.QueryString["error"] != null) throw Odd("the callback says " + ChatGptWire.Safe(error));
            if (string.IsNullOrEmpty(code)) throw Odd("no code in the callback");
            if (t.First) { if (!GoodClient(client)) throw Odd("no issued client id in the callback"); }
            else if (r.QueryString["client_id"] != null && client != t.Client) throw Odd("another client id in the callback");
            else client = t.Client;

            // From here the registration exists. When something fails it is used again next time, as the page wants, instead of making one more.
            Account a = known; if (a == null) lock (gate) { a = new Account { Id = Guid.NewGuid().ToString("N").Substring(0, 12), ClientId = client }; store.Accounts.Add(a); Keep(); }
            ChatGptReply reply = ChatGptWire.Form(Places.Token, AnswerMs, cancel, "grant_type", "authorization_code", "client_id", client, "code", code, "code_verifier", t.Verifier, "redirect_uri", t.Redirect, "resource", Places.Resource);
            if (reply.Status != 200) { DropBroken(a, reply); throw ChatGptWire.Trouble(reply, true); }
            Dictionary<string, object> o = reply.Json(); string id = ChatGptWire.Text(o, "id_token"), access = ChatGptWire.Text(o, "access_token"), refresh = ChatGptWire.Text(o, "refresh_token");
            if (id.Length == 0 || access.Length == 0) throw Odd("the token answer is not complete");
            Dictionary<string, object> who = Check(id, client, t.Nonce, keys, reply.Date ?? Clock(), cancel);
            string subject = ChatGptWire.Text(who, "sub"), email = ChatGptWire.Text(who, "email"); if (email.Length > 200) email = email.Substring(0, 200);
            cancel.ThrowIfCancellationRequested(); bool plan;
            lock (gate)
            {
                if (a.Subject.Length > 0 && a.Subject != subject) throw new ModelException(ModelTrouble.SignIn, Settings.L("Tarayıcıda başka bir ChatGPT hesabı seçtin. Aynı hesabı seç ya da onu yeni hesap olarak ekle.", "You chose another ChatGPT account in the browser. Choose the same one, or add it as a new account."));
                a.Subject = subject; a.Email = email; plan = Take(a, o, access, refresh, ""); a.AskConsent = !plan; store.Active = a.Id; Keep();
            }
            if (!plan) { Tell(); throw NoPlan(); }
            return Accounts().First(x => x.Id == a.Id);
        }

        static bool GoodClient(string id) { return !string.IsNullOrEmpty(id) && id.Length <= 200 && id != FirstClient && id.All(c => c < 128 && (char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.')); }
        static ModelException Odd(string what) { return new ModelException(ModelTrouble.Other, Settings.L("Giriş tamamlanamadı, ChatGPT'den beklenmedik bir cevap geldi. Yeniden dener misin?", "The sign-in could not be finished, ChatGPT gave an unexpected answer. Please try again."), 0, new ChatGptFault(what)); }
        static ModelException NoPlan() { return new ModelException(ModelTrouble.Refused, Settings.L("Giriş yapıldı ama ChatGPT planını kullanma izni verilmedi. Ayarlardan yeniden giriş yapıp izin verebilirsin.", "You are signed in, but the use of your ChatGPT plan was not allowed. Sign in again in the settings to allow it.")); }
        static ModelException SignInAgain(Exception cause = null) { return new ModelException(ModelTrouble.SignIn, Settings.L("ChatGPT girişin sona ermiş. Ayarlardan yeniden giriş yap.", "Your ChatGPT sign-in has ended. Sign in again in the settings."), 0, cause); }

        /// <summary>Lock held. All parts together, never one alone. True: the plan may be used.</summary>
        bool Take(Account a, Dictionary<string, object> o, string access, string refresh, string before)
        {
            long now = Clock(), life; if (!ChatGptWire.Number(o, "expires_in", out life) || life <= 0) life = 3600;         // "Access tokens are valid for one hour"
            string scope = ChatGptWire.Text(o, "scope");
            a.Access = access; if (refresh.Length > 0) a.Refresh = refresh; else if (before.Length == 0) a.Refresh = "";
            a.SavedAt = now; a.ExpiresAt = now + life; a.RenewFrom = Moment(o); if (scope.Length > 0 || before.Length == 0) a.Plan = scope.Split(' ').Contains(PlanScope);
            return a.Plan;
        }
        /// <summary>earliest_refresh_at is named in the documentation but not described: seconds or a date is understood, anything else means at once.</summary>
        static long Moment(Dictionary<string, object> o)
        {
            long n; if (ChatGptWire.Number(o, "earliest_refresh_at", out n)) return n; DateTime d;
            return DateTime.TryParse(ChatGptWire.Text(o, "earliest_refresh_at"), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d) ? Unix(d) : 0;
        }

        void Page(HttpListenerContext c, bool ok, string why)
        {
            string head = ok ? Settings.L("Tamam, Süzül'e dönebilirsin.", "All set, you can go back to Süzül.") : Settings.L("Giriş olmadı.", "The sign-in did not work."), text = ok ? Settings.L("ChatGPT planın bağlandı. Bu sekmeyi kapatabilirsin.", "Your ChatGPT plan is connected. You can close this tab.") : (why ?? Settings.L("Süzül'e dönüp yeniden deneyebilirsin.", "Go back to Süzül and try again."));
            string html = "<!doctype html><html lang=\"" + Settings.Current.Language + "\"><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width\"><title>Süzül</title><style>body{margin:0;min-height:100vh;display:grid;place-items:center;font:17px/1.6 'Segoe UI',sans-serif;background:#eef4fa;color:#1d2b3a}main{padding:40px;max-width:26em;text-align:center}h1{font-size:26px;font-weight:600;margin:0 0 8px}p{margin:0;opacity:.75}@media(prefers-color-scheme:dark){body{background:#141c26;color:#e8eef5}}</style><main><h1>" + WebUtility.HtmlEncode(head) + "</h1><p>" + WebUtility.HtmlEncode(text) + "</p></main></html>";
            byte[] b = new UTF8Encoding(false).GetBytes(html); HttpListenerResponse r = c.Response;
            try
            {
                r.StatusCode = 200; r.ContentType = "text/html; charset=utf-8"; r.KeepAlive = false; r.AddHeader("Cache-Control", "no-store"); r.AddHeader("Referrer-Policy", "no-referrer"); r.AddHeader("X-Content-Type-Options", "nosniff");
                r.AddHeader("Content-Security-Policy", "default-src 'none'; style-src 'unsafe-inline'; frame-ancestors 'none'"); r.ContentLength64 = b.Length; r.OutputStream.Write(b, 0, b.Length); r.Close();
            }
            catch (Exception e) { if (!(e is HttpListenerException || e is IOException || e is ObjectDisposedException || e is InvalidOperationException)) throw; r.Abort(); }     // the user has closed the tab; the sign-in itself is not touched
        }

        // ---------------------------------------------------------------- the ID token (siwc/website, "Verify the ID token")

        List<Dictionary<string, object>> Keys(CancellationToken cancel)
        {
            ChatGptReply r = ChatGptWire.Read(Places.Keys, null, AnswerMs, cancel); if (r.Status != 200) throw ChatGptWire.Trouble(r, true);
            object list; r.Json().TryGetValue("keys", out list); return ChatGptWire.Items(list).ToList();
        }

        Dictionary<string, object> Check(string token, string client, string nonce, Task<List<Dictionary<string, object>>> keys, long now, CancellationToken cancel)
        {
            const int skew = 60; string[] p = token.Split('.'); if (p.Length != 3) throw Odd("the ID token has no three parts");
            byte[] sign; Dictionary<string, object> head, body;
            try { sign = Bytes(p[2]); head = ChatGptWire.Parse(Encoding.UTF8.GetString(Bytes(p[0]))); body = ChatGptWire.Parse(Encoding.UTF8.GetString(Bytes(p[1]))); } catch (FormatException) { throw Odd("the ID token is not base64url"); }
            if (ChatGptWire.Text(head, "alg") != "RS256") throw Odd("the ID token is not signed with RS256");
            string kid = ChatGptWire.Text(head, "kid"); List<Dictionary<string, object>> list = null;
            try { keys.Wait(cancel); list = keys.Result; } catch (AggregateException) { }                       // it did not come while the user signed in: once more below
            Dictionary<string, object> key = list == null ? null : Fits(list, kid); if (key == null) key = Fits(Keys(cancel), kid);      // the key may have changed meanwhile
            if (key == null) throw Odd("no key for the ID token");
            bool good; try { using (RSA rsa = NewRsa(2048)) { byte[] n = Bytes(ChatGptWire.Text(key, "n")); if (n.Length < 256) throw Odd("the key is too short"); rsa.ImportParameters(new RSAParameters { Modulus = n, Exponent = Bytes(ChatGptWire.Text(key, "e")) }); good = rsa.VerifyData(Encoding.ASCII.GetBytes(p[0] + "." + p[1]), sign, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1); } }
            catch (CryptographicException e) { throw new ModelException(ModelTrouble.Other, Odd("").Message, 0, e); } catch (FormatException) { throw Odd("the key is not base64url"); }
            if (!good) throw Odd("the signature of the ID token is wrong");
            if (ChatGptWire.Text(body, "iss") != Places.Issuer) throw Odd("the ID token has another issuer");
            object aud; body.TryGetValue("aud", out aud); var forWhom = aud is string ? new List<string> { (string)aud } : aud is System.Collections.IEnumerable ? ((System.Collections.IEnumerable)aud).OfType<string>().ToList() : new List<string>();
            if (!forWhom.Contains(client) || (forWhom.Count > 1 || body.ContainsKey("azp")) && ChatGptWire.Text(body, "azp") != client) throw Odd("the ID token is for somebody else");
            long exp, iat; if (!ChatGptWire.Number(body, "exp", out exp) || exp <= now - skew) throw Odd("the ID token has expired");
            if (!ChatGptWire.Number(body, "iat", out iat) || iat > now + skew) throw Odd("the ID token is from the future");
            if (!Same(ChatGptWire.Text(body, "nonce"), nonce)) throw Odd("the ID token belongs to another attempt");
            if (ChatGptWire.Text(body, "sub").Trim().Length == 0) throw Odd("the ID token names nobody");
            return body;
        }
        static Dictionary<string, object> Fits(List<Dictionary<string, object>> keys, string kid)
        {
            return keys.FirstOrDefault(k => ChatGptWire.Text(k, "kid") == kid && kid.Length > 0 && ChatGptWire.Text(k, "kty") == "RSA" && (ChatGptWire.Text(k, "use") == "sig" || !k.ContainsKey("use")) && (ChatGptWire.Text(k, "alg") == "RS256" || !k.ContainsKey("alg")));
        }

        // ---------------------------------------------------------------- the access token

        /// <summary>A token that works now, and whose it is. refused: the one the server has just turned down. A token that ends soon is replaced behind the back of the user, so that no command waits for it.</summary>
        internal string Access(string refused, CancellationToken cancel, out string account)
        {
            Task wait; string id;
            lock (gate)
            {
                Need(); Account a = Active(); if (a == null || a.Access.Length == 0 && a.Refresh.Length == 0) throw new ModelException(ModelTrouble.SignIn, Settings.L("ChatGPT'ye giriş yapılmamış. Ayarlardan giriş yapabilirsin.", "You are not signed in to ChatGPT. You can sign in in the settings."));
                if (!a.Plan) throw NoPlan();
                account = id = a.Id; long now = Clock(), left = a.ExpiresAt - now;
                if (a.Access.Length > 0 && left > 60 && a.Access != refused)
                {
                    if (left < 600 && now >= a.RenewFrom && a.Refresh.Length > 0) Renew(a);
                    return a.Access;
                }
                if (a.Refresh.Length == 0) { Clear(a); Keep(); throw SignInAgain(); }
                wait = Renew(a);
            }
            try { wait.Wait(cancel); } catch (AggregateException e) { var m = e.InnerException as ModelException; if (m == null) throw; throw new ModelException(m.Trouble, m.Message, m.RetryAfterMs, m); }
            lock (gate) { Account a = store.Accounts.FirstOrDefault(x => x.Id == id); if (a == null || a.Access.Length == 0 || !a.Plan) throw a != null && a.Access.Length > 0 ? NoPlan() : SignInAgain(); return a.Access; }
        }

        /// <summary>Lock held. One renewal at a time for each account, because every one makes the token before it worthless. It is never broken off: the new token would be lost.</summary>
        Task Renew(Account a)
        {
            Task t; if (renewing.TryGetValue(a.Id, out t) && !t.IsCompleted) return t;
            string id = a.Id; t = Task.Factory.StartNew(delegate { RenewNow(id); }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            t.ContinueWith(delegate(Task x) { ErrorLog.Write("chatgpt renewal", x.Exception.InnerException); }, TaskContinuationOptions.OnlyOnFaulted);
            renewing[id] = t; return t;
        }

        static readonly HashSet<string> over = new HashSet<string> { "invalid_grant", "invalid_refresh_token", "token_expired", "refresh_token_expired", "refresh_token_invalidated", "refresh_token_reused" };       // errors-and-recovery, "Refresh errors"
        void RenewNow(string id)
        {
            using (var others = new Mutex(false, @"Local\Suzul.ChatGpt." + Challenge(Settings.Home.ToLowerInvariant()).Substring(0, 20)))         // a second Süzül with the same folder
            {
                bool mine; try { mine = others.WaitOne(AnswerMs * 3); } catch (AbandonedMutexException) { mine = true; }
                if (!mine) throw new ModelException(ModelTrouble.Busy, Settings.L("ChatGPT girişi şu an yenileniyor. Birazdan yeniden dene.", "The ChatGPT sign-in is being renewed right now. Try again in a moment."), 2000);
                try
                {
                    string used, client;
                    lock (gate)
                    {
                        Account a = store.Accounts.FirstOrDefault(x => x.Id == id); if (a == null) throw SignInAgain();
                        Store disk = null; try { disk = Read(); } catch (ModelException e) { ErrorLog.Write("chatgpt", e); }
                        Account newer = disk == null ? null : disk.Accounts.FirstOrDefault(x => x.Id == id && x.SavedAt > a.SavedAt);
                        if (newer != null) { a.Access = newer.Access; a.Refresh = newer.Refresh; a.ExpiresAt = newer.ExpiresAt; a.RenewFrom = newer.RenewFrom; a.SavedAt = newer.SavedAt; a.Plan = newer.Plan; if (a.ExpiresAt - Clock() > 60) return; }
                        used = a.Refresh; client = a.ClientId; if (used.Length == 0) throw SignInAgain();
                    }
                    ChatGptReply r = null;
                    for (int i = 0; ; i++)
                    {
                        try { r = ChatGptWire.Form(Places.Token, AnswerMs, CancellationToken.None, "grant_type", "refresh_token", "client_id", client, "refresh_token", used, "resource", Places.Resource); if (r.Status < 500 || i > 0) break; }
                        catch (ModelException) { if (i > 0) throw; }
                        Thread.Sleep(400);
                    }
                    if (r.Status != 200)
                    {
                        string code = r.Code; bool ended = over.Contains(code) || code == "invalid_client";
                        if (ended) { lock (gate) { Account a = store.Accounts.FirstOrDefault(x => x.Id == id); if (a != null && a.Refresh == used) { Clear(a); DropBroken(a, r); Keep(); } } Tell(); throw SignInAgain(r.Fault()); }
                        throw ChatGptWire.Trouble(r, true);
                    }
                    Dictionary<string, object> o = r.Json(); string access = ChatGptWire.Text(o, "access_token"); if (access.Length == 0) throw new ModelException(ModelTrouble.Busy, ChatGptWire.Trouble(new ChatGptReply { Status = 500 }, true).Message, 2000, new ChatGptFault("a renewal without an access token"));
                    lock (gate) { Account a = store.Accounts.FirstOrDefault(x => x.Id == id); if (a == null || a.Refresh != used) return; Take(a, o, access, ChatGptWire.Text(o, "refresh_token"), used); Keep(); }      // signed out or in again meanwhile: the newer one counts
                }
                finally { others.ReleaseMutex(); }
            }
        }
        static void Clear(Account a) { a.Access = a.Refresh = ""; a.ExpiresAt = a.RenewFrom = 0; }
        /// <summary>When Süzül closes: a renewal that is on its way may still end, because the old token is worth nothing by then and the user would have to sign in again. Waits for nothing else.</summary>
        internal void Settle(int ms)
        {
            Task[] open; lock (gate) open = renewing.Values.Where(t => !t.IsCompleted).ToArray(); try { Task.WaitAll(open, ms); } catch (AggregateException) { }      // logged where it runs
        }
        /// <summary>A registration that OpenAI does not know any more is forgotten, so that the next sign-in makes a new one.</summary>
        void DropBroken(Account a, ChatGptReply r) { if (r.Code != "invalid_client") return; lock (gate) { store.Accounts.Remove(a); if (store.Active == a.Id) store.Active = ""; Keep(); } }

        // ---------------------------------------------------------------- the model used last and signing out

/// <summary>So that the first command after a start needs no list of models. It may be old by then; the question itself shows that.</summary>
        internal string BestModel { get { lock (gate) { Account a = Load() ? Active() : null; return a == null ? "" : a.Model ?? ""; } } }
        /// <summary>false: another account is in use by now.</summary>
        internal bool Remember(string account, string model) { lock (gate) { Account a = Load() ? Active() : null; if (a == null || a.Id != account) return false; if (a.Model != model) { a.Model = model; Keep(); } return true; } }

        /// <summary>Ends the sign-in at OpenAI too and forgets the tokens. Returns null, or a sentence for the user when OpenAI did not confirm it. Takes some seconds at most. The registration stays for the next sign-in, as the page asks.</summary>
        public string SignOut()
        {
            Task running = null; string id, client, refresh;
            lock (gate) { Need(); Account a = Active(); if (a == null) return null; id = a.Id; renewing.TryGetValue(id, out running); }
            var stop = Ending; if (stop != null) stop(id);
            if (running != null) try { running.Wait(AnswerMs * 3); } catch (AggregateException) { }              // logged there; its new token is the one to end
            lock (gate) { Account a = store.Accounts.FirstOrDefault(x => x.Id == id); if (a == null) return null; client = a.ClientId; refresh = a.Refresh; Clear(a); }
            if (stop != null) stop(id);             // what began meanwhile
            bool ended = refresh.Length == 0; string where = ended ? null : RevokePlace(); Exception why = null;
            for (int i = 0; !ended && i < RevokeWaits.Length; i++)
            {
                Thread.Sleep(RevokeWaits[i]);
                try { ChatGptReply r = ChatGptWire.Form(where, AnswerMs / 3, CancellationToken.None, "token", refresh, "token_type_hint", "refresh_token", "client_id", client); if (r.Status == 200) ended = true; else { why = r.Fault(); if (r.Status < 500) break; } }
                catch (ModelException e) { why = e; }
            }
            bool kept; lock (gate) { kept = Keep(); if (!kept) try { Secrets.Delete(Kept); kept = true; } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            Tell(); if (why != null && !ended) ErrorLog.Write("chatgpt sign-out", why);
            if (!kept) return Settings.L("Çıkış yapıldı ama kayıtlı giriş bilgin silinemedi. ChatGPT ayarlarından Süzül'ün bağlantısını kes.", "You are signed out, but the saved sign-in could not be deleted. Disconnect Süzül in your ChatGPT settings.");
            return ended ? null : Settings.L("Bu bilgisayarda çıkış yapıldı ama ChatGPT bunu onaylamadı. İstersen ChatGPT ayarlarından Süzül'ün bağlantısını kes.", "You are signed out on this PC, but ChatGPT did not confirm it. You can disconnect Süzül in your ChatGPT settings.");
        }

        /// <summary>The address stands in OpenAI's own description ("revocation_endpoint"); without an answer the one from there of December 2026 is used. Only the same host may get the token.</summary>
        string RevokePlace()
        {
            try
            {
                ChatGptReply r = ChatGptWire.Read(Places.About, null, AnswerMs / 3, CancellationToken.None); Uri u;
                if (r.Status == 200 && Uri.TryCreate(ChatGptWire.Text(r.Json(), "revocation_endpoint"), UriKind.Absolute, out u) && u.GetLeftPart(UriPartial.Authority) == new Uri(Places.Issuer).GetLeftPart(UriPartial.Authority)) return u.AbsoluteUri;
            }
            catch (ModelException e) { ErrorLog.Write("chatgpt sign-out", e); }
            return Places.Revoke;
        }

        // ---------------------------------------------------------------- small things

        internal static long Unix(DateTime utc) { return (long)(utc - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds; }
        static string Esc(string s) { return Uri.EscapeDataString(s); }
        static string Random(int bytes) { var b = new byte[bytes]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return Url(b); }
        internal static string Url(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
#if MAC
        internal static RSA NewRsa(int bits) { return RSA.Create(bits); }
#else
        internal static RSA NewRsa(int bits) { return new RSACng(bits); }
#endif
        static byte[] Bytes(string s) { s = s.Replace('-', '+').Replace('_', '/'); return Convert.FromBase64String(s.PadRight((s.Length + 3) / 4 * 4, '=')); }
        internal static string Challenge(string verifier) { using (var h = SHA256.Create()) return Url(h.ComputeHash(Encoding.UTF8.GetBytes(verifier))); }
        /// <summary>Takes the same time however much of it is right.</summary>
        static bool Same(string given, string right) { byte[] a = Encoding.UTF8.GetBytes(given ?? ""), b = Encoding.UTF8.GetBytes(right); int d = a.Length ^ b.Length; for (int i = 0; i < b.Length; i++) d |= b[i] ^ (a.Length == 0 ? 0 : a[i % a.Length]); return d == 0; }
    }
}
