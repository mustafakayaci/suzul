// Google Gemini with a key from AI Studio: the Interactions API, which Google recommends (aistudio.google.com/llms.txt), in its stable version v1.
// aistudio.google.com/api-reference/interactions-api/create-interaction?api-version=v1: input steps, system_instruction, generation_config, store.
// /docs/streaming (events), /docs/api-errors (codes), /docs/interactions-overview (store false: Google keeps no copy of the talk, the history is sent each time),
// /docs/thinking ("low" is there for every model and fits fast chat and planning), /docs/choosing-a-model (what is fast; all general models see pictures), /api-reference/models/list-models.
// The key goes into the header x-goog-api-key; the pages that show it in the address are not followed.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Suzul
{
    internal sealed class Gemini : KeyModel
    {
        public Gemini() : base("gemini", "Gemini", "https://generativelanguage.googleapis.com", "gemini-helium") { }      // "Fast", and in the free tier as well

        HttpCall Call(string key, string path) { var c = new HttpCall { Address = Root + path }; c.Headers["x-goog-api-key"] = key; return c; }

        protected override HttpCall Question(string key, ModelRequest request, string model, bool brief, CancellationToken cancel)
        {
            var input = new List<object>();
            foreach (ModelTurn t in Turns(request))
            {
                var parts = new List<object>(); if (HasPicture(t)) parts.Add(Json.Of("type", "image", "data", Convert.ToBase64String(t.Jpeg), "mime_type", "image/jpeg"));
                if (!string.IsNullOrWhiteSpace(t.Text)) parts.Add(Json.Of("type", "text", "text", t.Text)); input.Add(Json.Of("type", t.FromUser ? "user_input" : "model_output", "content", parts));
            }
            Dictionary<string, object> settings = Json.Of("max_output_tokens", Math.Max(1, request.MostTokens) + ThinkRoom), body = Json.Of("model", model); if (brief) settings["thinking_level"] = "low";
            if (request.Rules.Length > 0) body["system_instruction"] = request.Rules; body["input"] = input; body["generation_config"] = settings; body["stream"] = true; body["store"] = false;
            HttpCall c = Call(key, "/v1/interactions"); c.Method = "POST"; c.Body = Json.Bytes(body); return c;
        }
        protected override ModelAnswer Answer(Action<string> soFar) { return new Reply(soFar); }

        sealed class Reply : ModelAnswer
        {
            public Reply(Action<string> soFar) : base("Gemini", soFar) { }
            protected override bool Event(string name, object o)
            {
                switch (Json.Text(o, "event_type"))
                {
                    case "step.delta": if (Json.Text(o, "delta", "type") == "text") Add(Json.Text(o, "delta", "text")); return false;      // thoughts are other types
                    case "interaction.completed":
                        string end = Json.Text(o, "interaction", "status"); if (end == "incomplete" || end == "requires_continuation") throw KeyModel.CutShort();
                        if (end == "failed" || end == "cancelled") throw new HttpFault(FaultKind.Status, 500, mayRetry: true, code: end); return true;
                    case "error": string code = Json.Text(o, "error", "code"); throw new HttpFault(FaultKind.Status, StatusOf(code), mayRetry: StatusOf(code) >= 429, code: code);
                }
                return false;
            }
        }

        static readonly string[] blocked = { "safety", "recitation", "language", "prohibited_content", "spii", "blocklist", "content_blocked" };
        static int StatusOf(string code)
        {
            switch (code)
            {
                case "invalid_request": case "failed_precondition": case "parameter_unknown": case "out_of_range": return 400; case "authentication": return 401; case "payment_required": return 402; case "permission_denied": return 403;
                case "not_found": case "model_not_found": return 404; case "rate_limit_exceeded": case "quota_exceeded": case "too_many_requests": return 429; case "service_unavailable": return 503; default: return blocked.Contains(code) ? 400 : 500;
            }
        }

        protected override ModelException Known(HttpFault f)
        {
            if (blocked.Contains(f.Code)) return Declined(Title);
            if (f.Code == "quota_exceeded") return Trouble(ModelTrouble.Limit, f, "{0} için bugünkü kullanım hakkın doldu. Yarın yeniden dene ya da ayarlardan daha hızlı bir model seç.", "You have used up {0} for today. Try again tomorrow or choose a faster model in the settings.");
            if (f.Code == "failed_precondition" || f.Code == "FAILED_PRECONDITION") return Trouble(ModelTrouble.Refused, f, "Google bu isteği hesabın ya da ülken için açmadı. AI Studio'da hesabına ve faturalandırmaya bakabilirsin.", "Google did not allow this for your account or country. You can look at your account and billing in AI Studio.");
            return f.Status == 400 && Json.List(Json.Try(f.Body), "error", "details").Any(d => Json.Text(d, "reason") == "API_KEY_INVALID") ? BadKey(f) : null;      // the older form of the list of models
        }

        // ---------------------------------------------------------------- models

        // The list has no word about pictures or speed, so only the families of /docs/choosing-a-model are taken. All of them see pictures.
        static readonly Regex Name = new Regex(@"^gemini-(?:(\d+(?:\.\d+)?)-)?(helium|flash-lite|hydrogen|flash|neon|carbon|pro)(?:-preview)?$", RegexOptions.CultureInvariant);
        static readonly string[] order = { "helium", "flash-lite", "hydrogen", "flash", "neon", "carbon" };
        static double Version(Match m) { return m.Groups[1].Success ? double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 99; }      // without a number it is the current one

        protected override List<ModelChoice> List(string key, CancellationToken cancel)
        {
            HttpCall c = Call(key, "/v1/models?pageSize=1000"); c.FirstMs = c.QuietMs = 15000; object all = Json.Try(Http.Read(c, cancel)); if (Json.At(all, "models") == null) throw new HttpFault(FaultKind.Odd, code: "no_list");
            var fit = new List<KeyValuePair<Match, string>>();
            foreach (object x in Json.List(all, "models"))
            {
                string id = Json.Text(x, "name"); if (id.StartsWith("models/", StringComparison.Ordinal)) id = id.Substring(7); Match m = Name.Match(id);
                if (m.Success && (Json.At(x, "supportedGenerationMethods") == null || Json.Holds(x, "generateContent", "supportedGenerationMethods"))) fit.Add(new KeyValuePair<Match, string>(m, Json.Text(x, "displayName")));
            }
            return Ranked(fit.OrderByDescending(x => Version(x.Key)).ThenBy(x => x.Key.Value, StringComparer.Ordinal), x => Array.IndexOf(order, x.Key.Groups[2].Value), order.Length).Select(x => new ModelChoice { Id = x.Key.Value, Title = x.Value.Length > 0 ? x.Value : x.Key.Value }).ToList();
        }
    }
}
