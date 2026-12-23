// OpenRouter with a key of the user: many models of many companies behind one address, in the form of Chat Completions.
// openrouter.ai/docs/api/reference/overview (request, picture, finish_reason), /api/reference/streaming (": OPENROUTER PROCESSING" is a comment), /api/reference/errors-and-debugging
// (errors in the middle of a stream with status 200, error_type, 402), /guides/best-practices/reasoning-tokens (reasoning.effort, exclude; thinking counts towards max_tokens),
// /guides/best-practices/prompt-caching (Claude needs a mark, the others do it by themselves; session_id keeps one provider and so its cache),
// /api-reference/api-keys/get-current-key (free: does the key work, what is left), /api/api-reference/models/get-models (free: sort, input_modalities).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Suzul
{
    internal sealed class OpenRouter : KeyModel
    {
        static readonly string session = "suzul-" + Guid.NewGuid().ToString("N");      // new with every start; says nothing about the user
        public OpenRouter() : base("openrouter", "OpenRouter", "https://openrouter.ai", "") { }

        protected override string Quiet { get { return "/api/v1/"; } }      // the front page is large
        HttpCall Call(string key, string path) { var c = new HttpCall { Address = Root + path }; c.Headers["Authorization"] = "Bearer " + key; return c; }

        protected override HttpCall Question(string key, ModelRequest request, string model, bool brief, CancellationToken cancel)
        {
            Dictionary<string, object> body = Json.Of("model", model, "messages", Chat.Messages(request, Turns(request), model.StartsWith("anthropic/", StringComparison.Ordinal) || model.StartsWith("~anthropic/", StringComparison.Ordinal)), "max_tokens", Math.Max(1, request.MostTokens) + ThinkRoom, "stream", true, "session_id", session);
            if (brief) body["reasoning"] = Json.Of("effort", "low", "exclude", true);
            HttpCall c = Call(key, "/api/v1/chat/completions"); c.Method = "POST"; c.Body = Json.Bytes(body); return c;
        }
        protected override ModelAnswer Answer(Action<string> soFar) { return new Chat.Reply("OpenRouter", soFar, false); }

        protected override ModelException Known(HttpFault f)
        {
            switch (f.Code)
            {
                case "payment_required": return NoMoney(f);
                case "context_length_exceeded": case "string_too_long": case "payload_too_large": return TooMuch(f);
                case "max_tokens_exceeded": return CutShort();
            }
            if (f.Status == 403 && Json.At(Json.Try(f.Body), "error", "metadata", "limit_source") != null) return NoMoney(f);      // a budget the user has set
            return f.Status == 403 && Json.At(Json.Try(f.Body), "error", "metadata", "reasons") != null || f.Code == "refusal" || f.Code == "content_policy_violation" ? Declined(Title) : null;
        }

        /// <summary>The list of models is open to everybody, so the key itself is asked about first.</summary>
        public override List<ModelChoice> Check(string key, CancellationToken cancel)
        {
            string wrong = key == null ? null : ModelServices.Wrong(Service, key); if (wrong != null) throw new ModelException(ModelTrouble.Key, wrong);
            HttpCall c = Call(key == null ? Key() : key.Trim(), "/api/v1/key"); c.FirstMs = c.QuietMs = 15000; object about = Json.At(Json.Try(Read(c, cancel)), "data");
            if (about == null) throw new ModelException(ModelTrouble.Other, Tell("{0} beklenmedik bir yanıt gönderdi. Bir daha dener misin?", "{0} sent an unexpected answer. Please try again."));
            if (Json.At(about, "limit_remaining") != null && Json.Number(about, "limit_remaining") <= 0) throw new ModelException(ModelTrouble.Money, Tell("Bu {0} anahtarının harcama sınırı dolmuş.", "The spending limit of this {0} key is used up."));
            return base.Check(key, cancel);
        }

        /// <summary>Two orders of OpenRouter in one: what people used most in the last week, and what answers fastest. Both weigh the same, so neither a tiny model nor a slow one comes first.</summary>
        protected override List<ModelChoice> List(string key, CancellationToken cancel)
        {
            List<object> liked = Page(key, "top-weekly", cancel), fast = Page(key, "latency-low-to-high", cancel); var speed = new Dictionary<string, int>();
            for (int i = 0; i < fast.Count; i++) speed[Json.Text(fast[i], "id")] = i;
            return liked.Select((x, i) => new { x, Rank = i + (speed.ContainsKey(Json.Text(x, "id")) ? speed[Json.Text(x, "id")] : fast.Count) }).OrderBy(p => p.Rank)
                .Select(p => new ModelChoice { Id = Json.Text(p.x, "id"), Title = Json.Text(p.x, "name").Length > 0 ? Json.Text(p.x, "name") : Json.Text(p.x, "id"), SeesPictures = Json.Holds(p.x, "image", "architecture", "input_modalities") }).Where(m => m.Id.Length > 0 && !Useless.IsMatch(m.Id)).OrderBy(m => m.SeesPictures ? 0 : 1).ToList();
        }
        static readonly Regex Useless = new Regex(@"-guard|-\d{4}-\d\d-\d\d$", RegexOptions.CultureInvariant);      // filters that only say safe or unsafe, and dated copies
        List<object> Page(string key, string order, CancellationToken cancel)
        {
            HttpCall c = Call(key, "/api/v1/models?limit=80&input_modalities=text,image&sort=" + order); c.FirstMs = c.QuietMs = 15000; object all = Json.Try(Http.Read(c, cancel));
            if (Json.At(all, "data") == null) throw new HttpFault(FaultKind.Odd, code: "no_list"); return Json.List(all, "data").ToList();
        }
    }

    /// <summary>The form of Chat Completions, which OpenRouter and the servers on this PC share, and the lines of Ollama, which differ little.</summary>
    internal static class Chat
    {
        public static List<object> Messages(ModelRequest request, List<ModelTurn> turns, bool mark)
        {
            var all = new List<object>();
            if (request.Rules.Length > 0) all.Add(Json.Of("role", "system", "content", mark ? (object)new object[] { Json.Of("type", "text", "text", request.Rules, "cache_control", Json.Of("type", "ephemeral")) } : request.Rules));
            foreach (ModelTurn t in turns)
            {
                if (!t.FromUser || t.Jpeg == null || t.Jpeg.Length == 0) { all.Add(Json.Of("role", t.FromUser ? "user" : "assistant", "content", t.Text)); continue; }
                var parts = new List<object>(); if (!string.IsNullOrWhiteSpace(t.Text)) parts.Add(Json.Of("type", "text", "text", t.Text));      // OpenRouter wants the words before the picture
                parts.Add(Json.Of("type", "image_url", "image_url", Json.Of("url", "data:image/jpeg;base64," + Convert.ToBase64String(t.Jpeg)))); all.Add(Json.Of("role", "user", "content", parts));
            }
            return all;
        }

        public sealed class Reply : ModelAnswer
        {
            readonly bool thoughts; string end = "";
            /// <summary>thoughts: some small models write their thinking between think tags in front of the answer.</summary>
            public Reply(string title, Action<string> soFar, bool thoughts) : base(title, soFar) { this.thoughts = thoughts; }
            public override string Text { get { return thoughts ? WithoutThoughts(base.Text) : base.Text; } }

            protected override bool Event(string name, object o)
            {
                object error = Json.At(o, "error"); if (error is string) throw new HttpFault(FaultKind.Status, 500, mayRetry: true, code: "error");      // Ollama
                if (error != null) { int status = (int)Json.Number(error, "code"); string code = Http.CodeIn(Whole(error)); throw new HttpFault(FaultKind.Status, status >= 400 ? status : 500, mayRetry: status == 0 || status == 408 || status == 429 || status >= 500, code: code); }
                if (Json.At(o, "done") != null) { Add(Json.Text(o, "message", "content")); if (Json.Yes(o, "done")) end = Json.Text(o, "done_reason") == "length" ? "length" : "stop"; return end.Length > 0 && Ended(); }      // a line of Ollama's own form
                foreach (object choice in Json.List(o, "choices").Take(1))
                {
                    string piece = Json.Text(choice, "delta", "content"); Add(piece.Length > 0 ? piece : Json.Text(choice, "message", "content"));      // message: a server that does not stream
                    string why = Json.Text(choice, "finish_reason"); if (why.Length > 0) end = why;
                }
                return end.Length > 0 && Ended();
            }
            static string Whole(object error) { return new System.Text.UTF8Encoding(false).GetString(Json.Bytes(Json.Of("error", error))); }
            bool Ended() { if (end == "length") throw KeyModel.CutShort(); if (end == "content_filter") throw KeyModel.Declined(Title); if (end == "error") throw new HttpFault(FaultKind.Status, 502, mayRetry: true, code: "error"); return true; }
            protected override bool Over() { return base.Text.Length > 0 || base.Over(); }
        }

        internal static string WithoutThoughts(string s)
        {
            string t = s.TrimStart(); const string open = "<think>", close = "</think>"; if (t.Length < open.Length && open.StartsWith(t, StringComparison.Ordinal)) return "";
            if (!t.StartsWith(open, StringComparison.Ordinal)) return s; int i = t.IndexOf(close, StringComparison.Ordinal); return i < 0 ? "" : t.Substring(i + close.Length).TrimStart();
        }
    }
}
