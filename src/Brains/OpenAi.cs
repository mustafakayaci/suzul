// OpenAI with a key of the user: the Responses API.
// developers.openai.com/api/reference/resources/responses/methods/create: input items, max_output_tokens (thinking included, at least 16), store, reasoning.effort, prompt_cache_options, stream_options.
// .../responses/streaming-events: response.output_text.delta, response.refusal.delta, response.completed, response.incomplete, response.failed, error.
// .../api/docs/guides/reasoning: "low" fits planning with only a little more waiting; some models refuse "none", so "low" is asked for everywhere.
// .../api/docs/guides/prompt-caching: from GPT-5.6 on the end of the manual is marked, because otherwise the whole prompt with the picture would be written to the cache, for 1.25 times the price.
// .../api/docs/guides/error-codes, .../reference/resources/models/methods/list (free, no properties besides the id), .../api/docs/models (what each family is for).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace Suzul
{
    internal sealed class OpenAi : KeyModel
    {
        public OpenAi() : base("openai", "OpenAI", "https://api.openai.com", "gpt-6.1-terra") { }      // "Fast responses", made for "application screens"

        HttpCall Call(string key, string path) { var c = new HttpCall { Address = Root + path }; c.Headers["Authorization"] = "Bearer " + key; return c; }

        protected override HttpCall Question(string key, ModelRequest request, string model, bool brief, CancellationToken cancel)
        {
            Match m = Name.Match(model); bool marks = m.Success && Version(m) >= 5.6; var input = new List<object>();
            if (request.Rules.Length > 0)
            {
                Dictionary<string, object> rules = Json.Of("type", "input_text", "text", request.Rules); if (marks) rules["prompt_cache_breakpoint"] = Json.Of("mode", "explicit");
                input.Add(Json.Of("role", "developer", "content", new object[] { rules }));
            }
            foreach (ModelTurn t in Turns(request))
            {
                if (!t.FromUser) { input.Add(Json.Of("role", "assistant", "content", t.Text)); continue; }
                var parts = new List<object>(); if (HasPicture(t)) parts.Add(Json.Of("type", "input_image", "image_url", "data:image/jpeg;base64," + Convert.ToBase64String(t.Jpeg), "detail", "auto"));
                if (!string.IsNullOrWhiteSpace(t.Text)) parts.Add(Json.Of("type", "input_text", "text", t.Text)); input.Add(Json.Of("role", "user", "content", parts));
            }
            Dictionary<string, object> body = Json.Of("model", model, "input", input, "max_output_tokens", Math.Max(16, request.MostTokens) + ThinkRoom, "stream", true, "stream_options", Json.Of("include_obfuscation", false), "store", false, "prompt_cache_key", "suzul");
            if (marks) body["prompt_cache_options"] = Json.Of("mode", "explicit"); if (brief) body["reasoning"] = Json.Of("effort", "low");
            HttpCall c = Call(key, "/v1/responses"); c.Method = "POST"; c.Body = Json.Bytes(body); return c;
        }
        protected override bool DislikesBrief(HttpFault f) { return f.Status == 400 && Json.Text(Json.Try(f.Body), "error", "param").StartsWith("reasoning", StringComparison.Ordinal); }
        protected override ModelAnswer Answer(Action<string> soFar) { return new Reply(soFar); }

        sealed class Reply : ModelAnswer
        {
            readonly HashSet<int> aside = new HashSet<int>(); bool declined;
            public Reply(Action<string> soFar) : base("OpenAI", soFar) { }
            protected override bool Event(string name, object o)
            {
                switch (Json.Text(o, "type"))
                {
                    case "response.output_item.added": if (Json.Text(o, "item", "phase") == "commentary") aside.Add((int)Json.Number(o, "output_index")); return false;      // remarks on the way are not the answer
                    case "response.output_text.delta": if (!aside.Contains((int)Json.Number(o, "output_index"))) Add(Json.Text(o, "delta")); return false;
                    case "response.refusal.delta": case "response.refusal.done": declined = true; return false;
                    case "response.completed": if (declined) throw KeyModel.Declined(Title); return true;
                    case "response.incomplete": if (Json.Text(o, "response", "incomplete_details", "reason") == "content_filter") throw KeyModel.Declined(Title); throw KeyModel.CutShort();
                    case "response.failed": throw Failed(Json.Text(o, "response", "error", "code"));
                    case "error": string code = Json.Text(o, "code"); throw Failed(code.Length > 0 ? code : Json.Text(o, "error", "code"));
                }
                return false;      // new kinds of events may come at any time
            }
            static HttpFault Failed(string code)
            {
                bool slow = code == "rate_limit_exceeded" || code == "slow_down", ours = code.StartsWith("invalid_", StringComparison.Ordinal) || code.EndsWith("_policy", StringComparison.Ordinal) || code.EndsWith("_violation", StringComparison.Ordinal) || code == "context_length_exceeded";
                return new HttpFault(FaultKind.Status, slow ? 429 : ours ? 400 : 500, mayRetry: !ours, code: code);
            }
        }

        protected override ModelException Known(HttpFault f)
        {
            switch (f.Code)
            {
                case "credit_balance_exhausted": case "insufficient_quota": case "organization_spend_limit_exceeded": case "project_spend_limit_exceeded": case "api_key_spend_limit_exceeded": case "organization_usage_limit_exceeded": return NoMoney(f);
                case "model_not_found": return Gone(f);
                case "context_length_exceeded": return TooMuch(f);
                case "invalid_prompt": case "bio_policy": case "image_content_policy_violation": case "misalignment_policy_violation": return Declined(Title);
            }
            return f.Status == 429 && Json.Text(Json.Try(f.Body), "error", "type") == "insufficient_quota" ? NoMoney(f) : null;
        }

        // ---------------------------------------------------------------- models

        static readonly Regex Name = new Regex(@"^gpt-(\d+(?:\.\d+)?)(?:-([a-z]+))?$", RegexOptions.CultureInvariant);      // no dated copies
        static readonly string[] order = { "terra", "luna", "sol", "astra" }, special = { "pro", "cyber", "codex", "audio", "realtime", "image", "live", "transcribe", "tts", "search", "chat", "oss", "instruct" };
        static double Version(Match m) { return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture); }

        protected override List<ModelChoice> List(string key, CancellationToken cancel)
        {
            HttpCall c = Call(key, "/v1/models"); c.FirstMs = c.QuietMs = 15000; object all = Json.Try(Http.Read(c, cancel)); if (Json.At(all, "data") == null) throw new HttpFault(FaultKind.Odd, code: "no_list");
            var fit = Json.List(all, "data").Select(x => Name.Match(Json.Text(x, "id"))).Where(m => m.Success && Version(m) >= 5 && !special.Contains(m.Groups[2].Value)).OrderByDescending(m => Version(m)).ThenBy(m => m.Value, StringComparer.Ordinal);
            return Ranked(fit, m => Array.IndexOf(order, m.Groups[2].Value), order.Length).Select(m => new ModelChoice { Id = m.Value, Title = "GPT-" + m.Groups[1].Value + (m.Groups[2].Length > 0 ? " " + char.ToUpperInvariant(m.Groups[2].Value[0]) + m.Groups[2].Value.Substring(1) : "") }).ToList();
        }
    }
}
