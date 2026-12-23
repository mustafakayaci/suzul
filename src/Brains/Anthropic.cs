// Claude with an API key from the Claude Console (not the Claude membership: that works only through the user's own Claude app).
// platform.claude.com/docs/en/api/messages/create, /build-with-claude/streaming (events, unknown ones are skipped), /build-with-claude/handling-stop-reasons,
// /api/errors and /api/rate-limits (error.details.error_code tells a spending limit from a rate limit), /api/models/list (free: capabilities, line and lifecycle of each model),
// /manage-claude/api-keys (x-api-key). Thinking cannot be switched off on Claude Sonnet 5.6, so output_config.effort "low" keeps it short; temperature and a begun answer would be refused.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace Suzul
{
    internal sealed class Anthropic : KeyModel
    {
        const string Usual = "claude-sonnet-5-6";
        public Anthropic() : base("anthropic", "Anthropic", "https://api.anthropic.com", Usual) { }

        HttpCall Call(string key, string path) { var c = new HttpCall { Address = Root + path }; c.Headers["x-api-key"] = key; c.Headers["anthropic-version"] = "2026-10-21"; return c; }

        protected override HttpCall Question(string key, ModelRequest request, string model, bool brief, CancellationToken cancel)
        {
            var messages = new List<object>();
            foreach (ModelTurn t in Turns(request))
            {
                if (!t.FromUser) { messages.Add(Json.Of("role", "assistant", "content", t.Text)); continue; }
                var parts = new List<object>(); if (HasPicture(t)) parts.Add(Json.Of("type", "image", "source", Json.Of("type", "base64", "media_type", "image/jpeg", "data", Convert.ToBase64String(t.Jpeg))));
                if (!string.IsNullOrWhiteSpace(t.Text)) parts.Add(Json.Of("type", "text", "text", t.Text)); messages.Add(Json.Of("role", "user", "content", parts));
            }
            Dictionary<string, object> body = Json.Of("model", model, "max_tokens", Math.Max(1, request.MostTokens) + ThinkRoom, "stream", true);
            if (request.Rules.Length > 0) body["system"] = new object[] { Json.Of("type", "text", "text", request.Rules, "cache_control", Json.Of("type", "ephemeral")) };      // kept ready for five minutes after each use
            body["messages"] = messages; if (brief) body["output_config"] = Json.Of("effort", "low");
            HttpCall c = Call(key, "/v1/messages"); c.Method = "POST"; c.Body = Json.Bytes(body); return c;
        }
        protected override ModelAnswer Answer(Action<string> soFar) { return new Reply(soFar); }

        sealed class Reply : ModelAnswer
        {
            string end = "";
            public Reply(Action<string> soFar) : base("Anthropic", soFar) { }
            protected override bool Event(string name, object o)
            {
                switch (Json.Text(o, "type"))
                {
                    case "content_block_delta": if (Json.Text(o, "delta", "type") == "text_delta") Add(Json.Text(o, "delta", "text")); return false;
                    case "message_delta": string s = Json.Text(o, "delta", "stop_reason"); if (s.Length > 0) end = s; return false;
                    case "message_stop":
                        if (end == "refusal") throw KeyModel.Declined(Title);
                        if (end == "max_tokens" || end == "model_context_window_exceeded" || end == "server_timeout") throw KeyModel.CutShort(); return true;
                    case "error": string type = Json.Text(o, "error", "type"); throw new HttpFault(FaultKind.Status, StatusOf(type), mayRetry: type != "invalid_request_error", code: type);
                }
                return false;
            }
            static int StatusOf(string type)
            {
                switch (type) { case "invalid_request_error": return 400; case "authentication_error": return 401; case "billing_error": return 402; case "permission_error": return 403; case "not_found_error": return 404; case "request_too_large": return 413; case "rate_limit_error": return 429; case "overloaded_error": return 529; default: return 500; }
            }
        }

        protected override ModelException Known(HttpFault f)
        {
            if (f.Code == "enforced_spend_limit_reached") return NoMoney(f);
            // A limit the user has set and a balance of zero come as a plain 400 without a code; the sentence is the only sign (/api/rate-limits, "Setting your own spend limit").
            string says = f.Status == 400 ? Json.Text(Json.Try(f.Body), "error", "message") : "";
            if (says.StartsWith("You have reached your specified", StringComparison.Ordinal) || says.IndexOf("credit balance", StringComparison.OrdinalIgnoreCase) >= 0) return NoMoney(f);
            return says.StartsWith("prompt is too long", StringComparison.Ordinal) ? TooMuch(f) : null;
        }

        static readonly string[] order = { "sonnet", "haiku", "opus", "fable" };
        protected override List<ModelChoice> List(string key, CancellationToken cancel)
        {
            HttpCall c = Call(key, "/v1/models?limit=100"); c.FirstMs = c.QuietMs = 15000; object all = Json.Try(Http.Read(c, cancel)); if (Json.At(all, "data") == null) throw new HttpFault(FaultKind.Odd, code: "no_list");
            List<object> fit = Json.List(all, "data").Where(x => Json.Text(x, "id").Length > 0 && Json.Text(x, "lifecycle") != "deprecated" && Json.Text(x, "lifecycle") != "retired").ToList();      // newest first
            foreach (object x in fit) if (Json.At(x, "capabilities", "effort") != null && !Json.Yes(x, "capabilities", "effort", "low", "supported")) Plain(Json.Text(x, "id"));
            return Ranked(fit.OrderBy(x => Json.Text(x, "id") == Usual ? 0 : 1), x => Array.IndexOf(order, Json.Text(x, "line")), order.Length)
                .Select(x => new ModelChoice { Id = Json.Text(x, "id"), Title = Json.Text(x, "display_name").Length > 0 ? Json.Text(x, "display_name") : Json.Text(x, "id"), SeesPictures = Json.Yes(x, "capabilities", "image_input", "supported") }).OrderBy(m => m.SeesPictures ? 0 : 1).ToList();
        }
    }
}
