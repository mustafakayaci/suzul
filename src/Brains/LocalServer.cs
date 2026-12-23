// A model server that already runs on this PC. Süzül starts none and downloads nothing.
// Ollama: docs.ollama.com/api/chat, /api/tags, /api/ps, /api-reference/show-model-details, /capabilities/thinking, /context-length, /api/errors. Its own form is used and not the one of OpenAI,
// because only there the length of the context can be asked for: on most PCs Ollama takes 4096 tokens and silently cuts off what is longer, and the manual with a full window is longer.
// LM Studio: lmstudio.ai/docs/developer/rest/list and /openai-compat/chat-completions. llama.cpp: github.com/ggml-org/llama.cpp, tools/server/README.md. Both, and all others, in the form of Chat Completions.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;

namespace Suzul
{
    internal sealed class LocalServer : KeyModel
    {
        internal enum Program { Ollama, LmStudio, Other }
        sealed class Facts { public bool Known, Sees; public object Think; public int Most; }      // Think: how to ask for the least thinking, null: do not mention it

        public const string UsualAddress = "http://127.0.0.1:11434";
        internal static int[] Ports = { 11434, 1234, 8080, 9931 };      // Ollama, LM Studio, llama.cpp before and now
        const int LoadMs = 300000, SilentMs = 120000, LookMs = 8000, LeastContext = 8192; const string Stay = "30m";      // a model that went out of memory costs many seconds at the next command
        static readonly Dictionary<string, Program> programs = new Dictionary<string, Program>(); static readonly Dictionary<string, Facts> facts = new Dictionary<string, Facts>(); static readonly Dictionary<string, int> contexts = new Dictionary<string, int>();
        readonly string why; int warming;

        public LocalServer(string address) : base("local", Settings.L("Bilgisayarındaki model", "The model on your PC"), "", "") { string w; Root = Clean(address, out w); why = w; }
        public override bool Ready { get { return Root.Length > 0; } }

        /// <summary>The address without the parts that belong to a single request. "" and a sentence for the user when it cannot be used.</summary>
        public static string Clean(string typed, out string why)
        {
            why = null; string s = (typed ?? "").Trim(); if (s.Length == 0) s = UsualAddress; Uri u; string odd = Settings.L("Bu adresi anlayamadım. Şöyle olmalı: ", "I do not understand this address. It should look like this: ") + UsualAddress;
            if (s.IndexOf("://", StringComparison.Ordinal) < 0) { if (!Uri.TryCreate("http://" + s, UriKind.Absolute, out u)) { why = odd; return ""; } s = (Http.IsHere(u) ? "http://" : "https://") + s; }
            if (!Uri.TryCreate(s, UriKind.Absolute, out u) || u.Scheme != "http" && u.Scheme != "https" || u.Host.Length == 0 || u.UserInfo.Length > 0 || u.Query.Length > 0 || u.Fragment.Length > 0) { why = odd; return ""; }
            if (u.Scheme == "http" && !Http.IsHere(u)) { why = Settings.L("Şifresiz bağlantı (http) yalnızca bu bilgisayardaki bir programa olur. Başka bir bilgisayarın adresi https:// ile başlamalı.", "An open connection (http) is only possible to a program on this PC. The address of another computer must begin with https://."); return ""; }
            string path = u.AbsolutePath.TrimEnd('/'); foreach (string end in new[] { "/chat/completions", "/v1", "/api" }) if (path.EndsWith(end, StringComparison.OrdinalIgnoreCase)) path = path.Substring(0, path.Length - end.Length);
            return u.Scheme + "://" + (u.Host == "localhost" ? "127.0.0.1" : u.Host) + ":" + u.Port + path.TrimEnd('/');      // Windows tries ::1 first for localhost, and that costs seconds when nobody listens there
        }
        /// <summary>null for a server on this PC. Otherwise the user has to know this before the first question.</summary>
        public static string Leaves(string address)
        {
            string w, root = Clean(address, out w); if (root.Length == 0 || Http.IsHere(new Uri(root))) return null;
            return string.Format(Settings.L("Bu adres bilgisayarının dışında: {0}. Sözlerin, penceredeki adlar ve ekran resimleri oraya gider. Yalnızca kime ait olduğunu bildiğin bir adres kullan.", "This address is outside your PC: {0}. Your words, the names in the window and pictures of the screen go there. Only use an address whose owner you know."), new Uri(root).Host);
        }

        /// <summary>The servers that answer at their usual addresses on this PC. Only on a press of the user. Asks for nothing but the name and the list of models, without a key.</summary>
        public static List<string> Find(CancellationToken cancel)
        {
            int[] ports = Ports; var found = new string[ports.Length]; var threads = new List<Thread>();
            for (int i = 0; i < ports.Length; i++)
            {
                int at = i; var t = new Thread(delegate()
                {
                    string root = "http://127.0.0.1:" + ports[at];
                    try { using (var s = new LocalServer(root)) { lock (programs) programs.Remove(root); s.Which("", 2500, cancel); found[at] = root; } } catch (HttpFault) { } catch (OperationCanceledException) { }      // nobody there, or something else
                }) { IsBackground = true, Name = "Suzul find" }; t.Start(); threads.Add(t);
            }
            foreach (Thread t in threads) t.Join(); cancel.ThrowIfCancellationRequested(); return found.Where(f => f != null).ToList();
        }

        HttpCall Call(string key, string path, int ms, object body = null)
        {
            var c = new HttpCall { Address = Root + path, FirstMs = ms, QuietMs = ms }; if (key.Length > 0) c.Headers["Authorization"] = "Bearer " + key; if (body != null) { c.Method = "POST"; c.Body = Json.Bytes(body); } return c;
        }
        /// <summary>null when this server has no such page.</summary>
        object Look(HttpCall c, CancellationToken cancel) { try { return Json.Try(Http.Read(c, cancel)); } catch (HttpFault f) { if (f.Kind == FaultKind.Status && f.Status != 401) return null; throw; } }

        /// <summary>Which program answers there. Remembered, because it does not change while Süzül runs.</summary>
        Program Which(string key, int ms, CancellationToken cancel)
        {
            Program p; lock (programs) if (programs.TryGetValue(Root, out p)) return p;
            if (Json.Text(Look(Call(key, "/api/version", ms), cancel), "version").Length > 0) p = Program.Ollama;
            else if (Json.At(Look(Call(key, "/api/v1/models", ms), cancel), "models") is object[]) p = Program.LmStudio;
            else if (Json.At(Look(Call(key, "/v1/models", ms), cancel), "data") is object[]) p = Program.Other;
            else throw new HttpFault(FaultKind.Odd, code: "no_model_server");
            lock (programs) programs[Root] = p; return p;
        }

        // The key belongs to one server. With another address it is not sent.
        protected override string Key()
        {
            if (Root.Length == 0) throw new ModelException(ModelTrouble.Other, why); string k = Secrets.Get(ModelServices.SecretName("local")); int i = k == null ? -1 : k.IndexOf('\n'); return i > 0 && k.Substring(0, i) == Root ? k.Substring(i + 1) : "";
        }
        internal static string Bound(string root, string key) { return root + "\n" + key; }

        // ---------------------------------------------------------------- the question

        protected override HttpCall Question(string key, ModelRequest request, string model, bool brief, CancellationToken cancel)
        {
            Program p = Which(key, LookMs, cancel); List<ModelTurn> turns = Turns(request); Facts f = About(p, key, model, cancel); int longest = Math.Max(1, request.MostTokens) + ThinkRoom;
            if (f.Known && !f.Sees && turns.Any(HasPicture)) throw new ModelException(ModelTrouble.NoModel, Settings.L("Bilgisayarındaki bu model resim göremiyor. Ayarlardan resim gören bir model seç.", "This model on your PC cannot see pictures. Choose one that can in the settings."));
            if (p != Program.Ollama)
            {
                Dictionary<string, object> b = Json.Of("model", model, "messages", Chat.Messages(request, turns, false), "max_tokens", longest, "stream", true); if (brief) b["reasoning_effort"] = "none"; HttpCall o = Call(key, "/v1/chat/completions", LoadMs, b); o.QuietMs = SilentMs; return o;
            }
            var messages = new List<object>(); if (request.Rules.Length > 0) messages.Add(Json.Of("role", "system", "content", request.Rules)); int letters = request.Rules.Length, pictures = 0; bool thinks = f.Think is string || !brief; longest -= thinks ? 0 : ThinkRoom;
            foreach (ModelTurn t in turns)
            {
                Dictionary<string, object> m = Json.Of("role", t.FromUser ? "user" : "assistant", "content", t.Text ?? ""); letters += (t.Text ?? "").Length; if (HasPicture(t)) { m["images"] = new object[] { Convert.ToBase64String(t.Jpeg) }; pictures++; } messages.Add(m);
            }
            if (f.Most > 0 && letters / 4 + request.MostTokens > f.Most) throw TooMuch(null);
            Dictionary<string, object> body = Json.Of("model", model, "messages", messages, "stream", true, "keep_alive", Stay, "options", Json.Of("num_ctx", Context(key, model, f, letters * 2 / 5 + pictures * 1500 + longest, cancel), "num_predict", longest)); if (brief && f.Think != null) body["think"] = f.Think;
            HttpCall c = Call(key, "/api/chat", LoadMs, body); c.QuietMs = SilentMs; c.Lines = true; return c;
        }
        protected override ModelAnswer Answer(Action<string> soFar) { return new Chat.Reply(Title, soFar, true); }

        /// <summary>Another length would make Ollama load the model again, so the one of the loaded model stays as long as it is enough, and it only grows.</summary>
        int Context(string key, string model, Facts f, int need, CancellationToken cancel)
        {
            string id = Root + " " + model; int now = Json.List(Look(Call(key, "/api/ps", LookMs), cancel), "models").Where(m => Same(Json.Text(m, "name"), model)).Select(m => (int)Json.Number(m, "context_length")).FirstOrDefault(), want = LeastContext;
            if (now < need) { lock (contexts) if (contexts.TryGetValue(id, out now)) want = now; while (want < need) want *= 2; now = f.Most > 0 ? Math.Min(want, f.Most) : want; } lock (contexts) contexts[id] = now; return now;
        }
        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase) || string.Equals(a, b + ":latest", StringComparison.OrdinalIgnoreCase); }

        Facts About(Program p, string key, string model, CancellationToken cancel)
        {
            string id = Root + " " + model; Facts f; lock (facts) if (facts.TryGetValue(id, out f)) return f; f = new Facts();
            if (p == Program.LmStudio) { List(key, cancel); lock (facts) if (facts.TryGetValue(id, out f)) return f; return new Facts(); }
            if (p == Program.Ollama)
            {
                object o = Json.Try(Http.Read(Call(key, "/api/show", LookMs, Json.Of("model", model)), cancel));
                if (Json.Text(o, "remote_host").Length > 0) throw new ModelException(ModelTrouble.NoModel, Settings.L("Bu model bilgisayarında değil, internette çalışıyor. Ayarlardan bilgisayarındaki bir modeli seç.", "This model does not run on your PC but on the internet. Choose one on your PC in the settings."));
                f.Known = Json.At(o, "capabilities") != null; f.Sees = Json.Holds(o, "vision", "capabilities"); f.Think = Least(o, Json.Holds(o, "thinking", "capabilities"));
                var info = Json.At(o, "model_info") as Dictionary<string, object>; if (info != null) f.Most = info.Where(x => x.Key.EndsWith(".context_length", StringComparison.Ordinal)).Select(x => (int)Json.Number(info, x.Key)).FirstOrDefault();
            }
            lock (facts) facts[id] = f; return f;
        }
        static object Least(object show, bool thinks)
        {
            object[] can = Json.List(show, "thinking", "values"); if (can.Any(v => v is bool && !(bool)v)) return can.Length > 1 ? (object)false : null;
            foreach (string level in new[] { "none", "minimal", "low" }) if (can.Contains(level)) return level;
            return thinks && can.Length == 0 ? (object)false : null;
        }

        public override void Warm(string model)
        {
            if (!Ready || Closed.IsCancellationRequested || string.IsNullOrEmpty(model) || !Http.IsHere(new Uri(Root)) || Interlocked.Exchange(ref warming, 1) != 0) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string key = Key(); if (Which(key, LookMs, Closed) != Program.Ollama) return; Facts f = About(Program.Ollama, key, model, Closed);
                    Http.Read(Call(key, "/api/generate", LoadMs, Json.Of("model", model, "keep_alive", Stay, "options", Json.Of("num_ctx", Context(key, model, f, LeastContext, Closed)))), Closed);      // no prompt: it is only loaded
                }
                catch (OperationCanceledException) { } catch (HttpFault) { } catch (ModelException) { }      // the question itself will tell the user
                finally { Interlocked.Exchange(ref warming, 0); }
            });
        }

        // ---------------------------------------------------------------- models

        sealed class Found { public string Id, Title; public bool Sees, Loaded; public double Size; }

        protected override List<ModelChoice> List(string key, CancellationToken cancel)
        {
            var all = new List<Found>(); Program p = Which(key, LookMs, cancel);
            if (p == Program.Ollama)
            {
                object[] loaded = Json.List(Look(Call(key, "/api/ps", LookMs), cancel), "models");
                foreach (object m in Json.List(Json.Try(Http.Read(Call(key, "/api/tags", LookMs), cancel)), "models").Where(m => Json.Text(m, "remote_host").Length == 0 && Json.Text(m, "name").Length > 0).Take(40))      // models of Ollama's cloud leave the PC and may cost money
                {
                    string id = Json.Text(m, "name"); object show = Look(Call(key, "/api/show", LookMs, Json.Of("model", id)), cancel); if (Json.At(show, "capabilities") != null && !Json.Holds(show, "completion", "capabilities")) continue;      // only for searching
                    all.Add(new Found { Id = id, Title = id.EndsWith(":latest", StringComparison.Ordinal) ? id.Substring(0, id.Length - 7) : id, Sees = Json.Holds(show, "vision", "capabilities"), Loaded = loaded.Any(l => Json.Text(l, "name") == id), Size = Json.Number(m, "size") });
                }
            }
            else if (p == Program.LmStudio)
                foreach (object m in Json.List(Json.Try(Http.Read(Call(key, "/api/v1/models", LookMs), cancel)), "models").Where(m => Json.Text(m, "type") == "llm" && Json.Text(m, "key").Length > 0))
                {
                    var f = new Found { Id = Json.Text(m, "key"), Title = Json.Text(m, "display_name"), Sees = Json.Yes(m, "capabilities", "vision"), Loaded = Json.List(m, "loaded_instances").Length > 0, Size = Json.Number(m, "size_bytes") }; all.Add(f); lock (facts) facts[Root + " " + f.Id] = new Facts { Known = true, Sees = f.Sees };
                }
            else
            {
                bool sees = false, asked = false;
                foreach (object m in Json.List(Json.Try(Http.Read(Call(key, "/v1/models", LookMs), cancel)), "data").Where(m => Json.Text(m, "id").Length > 0))
                {
                    if (Json.At(m, "architecture", "output_modalities") != null && !Json.Holds(m, "text", "architecture", "output_modalities")) continue; bool says = Json.At(m, "architecture", "input_modalities") != null;
                    if (!says && !asked) { asked = true; sees = Json.Yes(Look(Call(key, "/props", LookMs), cancel), "modalities", "vision"); }      // an older llama.cpp
                    all.Add(new Found { Id = Json.Text(m, "id"), Sees = says ? Json.Holds(m, "image", "architecture", "input_modalities") : sees, Loaded = Json.Text(m, "status", "value") != "unloaded" });
                }
            }
            // Smaller is faster, but below about 2 GB they rarely follow the manual.
            return all.OrderBy(m => m.Sees ? 0 : 1).ThenBy(m => m.Loaded ? 0 : 1).ThenBy(m => m.Size > 0 && m.Size < 2e9 ? 1 : 0).ThenBy(m => m.Size).Select(m => new ModelChoice { Id = m.Id, Title = string.IsNullOrEmpty(m.Title) ? m.Id : m.Title, SeesPictures = m.Sees }).ToList();
        }
        protected override string NoModelAtAll() { return Settings.L("Model programı çalışıyor ama içinde bir model yok. Önce o programda bir model indir.", "The model program is running but has no model. Download one in that program first."); }

        // ---------------------------------------------------------------- what went wrong

        bool Here { get { return Root.Length == 0 || Http.IsHere(new Uri(Root)); } }
        protected override ModelException Unreachable(HttpFault f) { return Here ? Trouble(ModelTrouble.Offline, f, "Bilgisayarındaki model programına ulaşamadım. Ollama ya da LM Studio açık mı?", "I could not reach the model program on your PC. Is Ollama or LM Studio running?") : Trouble(ModelTrouble.Offline, f, "Model sunucusuna ulaşılamıyor. Adresi ve bağlantını kontrol eder misin?", "The model server cannot be reached. Please check the address and your connection."); }
        protected override ModelException BadKey(HttpFault f) { return Trouble(ModelTrouble.Key, f, "Model programı bir anahtar istiyor ya da yazılan anahtarı kabul etmedi.", "The model program needs a key, or did not accept the one you entered."); }
        protected override ModelException Gone(HttpFault f) { return Trouble(ModelTrouble.NoModel, f, "Seçili model bu programda yok. Ayarlardan başka bir model seç.", "The chosen model is not in this program. Choose another one in the settings."); }
        protected override ModelException TooMuch(HttpFault f) { return Trouble(ModelTrouble.TooLong, f, "Bu istek, bilgisayarındaki modelin aklında tutabileceğinden uzun. Model programında bağlam uzunluğunu (context length) en az 8192 yapar mısın?", "This request is longer than the model on your PC can keep in mind. Can you set the context length to at least 8192 in the model program?"); }
        protected override ModelException Known(HttpFault f)
        {
            if (f.Status == 400 && Json.Text(Json.Try(f.Body), "error", "message").IndexOf("context", StringComparison.OrdinalIgnoreCase) >= 0) return TooMuch(f);      // no code for it is documented
            return f.Status >= 500 && f.Status != 503 ? Trouble(ModelTrouble.Other, f, "Bilgisayarındaki model yanıt verirken durdu. Bellek yetmemiş olabilir, daha küçük bir model dener misin?", "The model on your PC stopped while answering. There may be too little memory, can you try a smaller model?") : null;
        }
    }
}
