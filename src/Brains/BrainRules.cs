// What a brain inside Süzül is told, and how its answer becomes a plan. A model that is asked directly answers with text and nothing else: no shell, no tools.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Suzul
{
    /// <summary>An answer of a model, read. Exactly one of the two is set.</summary>
    public sealed class ReadAnswer { public string Plan; public string Fault; }     // Fault: for the model, why this cannot be run

    public static class BrainRules
    {
        /// <summary>The same text in every request, to the last letter: services keep a long beginning ready that they have seen before, which is faster and cheaper. So nothing that changes (time, language, model) belongs in it.</summary>
        public const string Text =
@"# You are the brain of Süzül

Süzül is an assistant the user runs on their own " + BrainManual.Computer + @". It sends you the user's command and what is in their window; you answer with one plan and Süzül carries it out at once. Speed is everything, the user is waiting in front of the screen: do not think longer than needed.

You get " + BrainManual.Given + @"

Answer with the WHOLE plan and with nothing else: one step per line, no greeting, no explanation, no code fence, no numbers in front. The step words stay English, whatever language the user speaks. To the command ""press seven in the calculator"" you answer:

open: Calculator
click: Seven

To the question ""what is the highest mountain"" you answer:

answer: Mount Everest, 8,849 metres.\nIt stands on the border of Nepal and China, in the Himalayas.

The answer is in the language of the question. To ""dünyanın en yüksek dağı hangisi"" it is:

answer: Everest, 8.849 metre.\nNepal ile Çin sınırında, Himalayalar'dadır.

Text for the user is only ever seen when it stands behind `say:` or `answer:`. The next message tells how the plan ended and brings the next command.

| The message begins with | What to do |
|---|---|
| `COMMAND:` | " + BrainManual.OnCommand + @" |
| `DONE` | The plan before this one worked. Answer the `COMMAND:` below it. |
| `ERROR:`, `LOOK` or `READ` | " + BrainManual.OnError + @" |
| `STOPPED:` | " + BrainManual.OnStopped + @" |
| `NOT A PLAN:` | Your last answer could not be read and nothing was done. Send the plan again, in the form described here. |

## Steps, one per line

```
" + BrainManual.Steps + @"
```

## Rules

" + BrainManual.First + @"
- When names are not enough, send only `look`: the next message brings a picture of the window and its size as `PICTURE`. " + BrainManual.Spot + @"
" + BrainManual.Rest;

        // ---------------------------------------------------------------- reading the answer

        /// <summary>The steps of PlanParser that take something behind the colon. A test compares the two lists.</summary>
        internal static readonly HashSet<string> Named = new HashSet<string> { "open", "target", "click", "double", "right", "hover", "on", "off", "drag", "type", "key", "menu", "scroll", "wait", "window", "arrange", "close", "remind", "later", "watch", "system", "dictation", "point", "box", "circle", "note", "say", "answer", "numbers", "read", "replace", "paste" }, Bare = new HashSet<string> { "clear", "look", "done" };
        /// <summary>Step words that some models translate. Only those with one meaning: "kapat" may be off or close, and "Not:" begins a remark.</summary>
        static readonly Dictionary<string, string> Turkish = new Dictionary<string, string> { { "tikla", "click" }, { "yaz", "type" }, { "tus", "key" }, { "bekle", "wait" }, { "soyle", "say" }, { "cevap", "answer" }, { "yanit", "answer" }, { "bak", "look" }, { "bitti", "done" }, { "pencere", "window" }, { "oku", "read" }, { "kaydir", "scroll" }, { "degistir", "replace" } };
        static readonly Regex Thought = new Regex(@"^\s*<(think|thinking|thought|reasoning)>.*?</\1>", RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            OpenThought = new Regex(@"^\s*<(think|thinking|thought|reasoning)>", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            Fence = new Regex(@"^[ \t]*```[^\n`]*\n(.*?)(?:^[ \t]*```[ \t]*$|\z)", RegexOptions.Singleline | RegexOptions.Multiline | RegexOptions.CultureInvariant),
            Marker = new Regex(@"^(?:plan\s*:?|begin plan|end plan|(?:&\s*)?(?:""[^""]*""|\S*suzul-cli\S*|cli)\s+plan\b.*|<<\s*'?plan'?)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            Lead = new Regex(@"^(?:\(?\d{1,3}[.)]\s+|[-*•–]\s+|(?:ad[ıi]m|step)\s*\d{1,2}\s*[:.)-]\s*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            Inline = new Regex(@"^[ \t]*```[ \t]*([^`\n]+?)[ \t]*```[ \t]*$", RegexOptions.Multiline | RegexOptions.CultureInvariant),
            Word = new Regex(@"^(?:[\p{L}_-]{2,12}(?=\s*:|[\s.]*$)|(?<mark>\*\*|__|[*_`])[\p{L}_-]{2,12}(?=\s*:|\k<mark>))", RegexOptions.CultureInvariant);

        sealed class Line { public string Op, Text; }        // Op: null for anything that is no step

        /// <summary>words: what the user said, to tell a question from a job. Only what is clear is put right here. The hands check every step again before the first one runs.</summary>
        public static ReadAnswer Read(string answer, string words)
        {
            string all = (answer ?? "").Replace("\r\n", "\n").Replace('\r', '\n').TrimStart('\uFEFF', ' ', '\n', '\t'); all = Inline.Replace(Thought.Replace(all, ""), "$1").Trim('\n'); if (all.Trim().Length == 0) all = "";
            if (all.Length == 0 || OpenThought.IsMatch(all)) return Bad("the answer was empty");      // it never came to an end with thinking
            if (all.Length > Most) return Bad("it was far too long");
            all = Regex.Replace(all, @"^[ \t]*~~~", "```", RegexOptions.Multiline); all = Unpacked(all) ?? all;
            MatchCollection fences = Fence.Matches(all); string found = null;
            foreach (Match f in fences)
            {
                string inside = f.Groups[1].Value; if (!inside.Split('\n').Any(l => StepOf(l) != null)) continue;
                if (found != null) return Bad("there were several plans; send one"); found = inside;      // which one was meant is not for Süzül to guess
            }
            bool outside = found == null; if (outside) found = Regex.Replace(all, @"^[ \t]*```.*$", "", RegexOptions.Multiline);
            else if (Fence.Replace(all, "\n").Split('\n').Any(l => { Line s = StepOf(l); return s != null && s.Op != "done"; })) return Bad("there were steps inside and outside of the code fence; send one plan without a fence");
            return FromLines(found.Split('\n'), all, words);
        }

        const int Most = 40000;      // letters; the longest plan of drawings is half of that, and a model that repeats itself never ends
        /// <summary>A plan that came as JSON, as lines: ["open: Paint"], {"steps": [...]}, [{"open": "Paint"}]. null: it is no JSON, or says anything that is no step.</summary>
        static string Unpacked(string all)
        {
            Match f = Fence.Match(all); string t = (f.Success ? f.Groups[1].Value : all).Trim(); if (t.Length < 2 || t[0] != '[' && t[0] != '{') return null;
            object o; try { o = new JavaScriptSerializer().DeserializeObject(t); } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; }
            var d = o as Dictionary<string, object>; if (d != null) { if (d.Count != 1) return null; KeyValuePair<string, object> one = d.First(); if (!Named.Contains(one.Key)) { if (one.Value is string) return ((string)one.Value).Split('\n').All(l => l.Trim().Length == 0 || StepOf(l) != null) ? (string)one.Value : null; o = one.Value; } else o = new object[] { d }; }
            var list = o as object[]; if (list == null || list.Length == 0) return null; var lines = new List<string>();
            foreach (object x in list)
            {
                var s = x as string; var part = x as Dictionary<string, object>; if (part != null && part.Count == 1 && part.First().Value is string) s = part.First().Key + ": " + part.First().Value;
                if (s == null) return null; s = s.Replace("\r\n", "\n").Replace("\n", "\\n"); if (StepOf(s) == null) return null; lines.Add(s);
            }
            return string.Join("\n", lines.ToArray());
        }

        static ReadAnswer FromLines(string[] lines, string all, string words)
        {
            // From each line to the end: nothing but steps, and no step at all. Known beforehand, because looking ahead at every line takes minutes with a long answer.
            Line[] read = lines.Select(StepOf).ToArray(); var onlySteps = new bool[lines.Length + 1]; var noSteps = new bool[lines.Length + 1]; onlySteps[lines.Length] = noSteps[lines.Length] = true;
            for (int i = lines.Length - 1; i >= 0; i--) { onlySteps[i] = onlySteps[i + 1] && (read[i] != null || lines[i].Trim().Length == 0); noSteps[i] = noSteps[i + 1] && read[i] == null; }
            var steps = new List<string>(); string last = null; bool text = false, gap = false, listed = false;      // listed: the plan itself is a numbered list. text: the last step is an answer that goes on over several lines
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].Trim(); if (Marker.IsMatch(t)) continue;
                if (t.Length == 0) { gap = steps.Count > 0; continue; }
                Line s = read[i]; bool item = Lead.IsMatch(t); if (steps.Count == 0) listed = item; else if (item && !listed && last == "answer") s = null;      // "- open: Paint" in an answer tells the user how it is done
                if (s != null && (!text || onlySteps[i]))
                {
                    steps.Add(s.Text); last = s.Op; text = false; gap = false; if (s.Op == "look" || s.Op == "done" || s.Op == "read") break; continue;      // nothing after them runs
                }
                if (steps.Count == 0) { if (Unknown(t)) steps.Add(t); continue; }                       // a sentence before the plan; a step nobody knows is told to the model by the hands
                if (last == "answer" || last == "say" || last == "note")
                {
                    if (last == "say") { steps[steps.Count - 1] = "answer" + steps[steps.Count - 1].Substring(3); last = "answer"; }      // too long for one short sentence
                    steps[steps.Count - 1] += (gap ? "\\n\\n" : "\\n") + t; text = true; gap = false; continue;
                }
                // Typed or put into the user's text, a remark of the model would do harm. Whether this is one cannot be known.
                if (last == "type" || last == "replace") return Bad("a step is one line; write line breaks in a text as \\n and nothing below the plan");
                if (Unknown(t)) { steps.Add(t); continue; }
                if (gap && noSteps[i]) break;      // a remark below the plan
                return Bad("there was a line between the steps that is no step: " + Cut(t, 60));
            }
            if (steps.Any(x => StepOf(x) != null)) return new ReadAnswer { Plan = string.Join("\n", steps.ToArray()) };
            if (IsQuestion(words) && all.Length <= 6000) return new ReadAnswer { Plan = "answer: " + string.Join("\\n", all.Split('\n').Select(l => l.Trim()).Where(l => !l.StartsWith("```", StringComparison.Ordinal)).ToArray()).Trim() };
            return Bad("there was no step in it");
        }

        /// <summary>The step on this line, tidied: without a number, a bullet or marks for bold in front. Null: it is none.</summary>
        static Line StepOf(string raw)
        {
            string t = raw.Trim(), bare = Lead.Replace(t, ""); if (bare.Length > 1 && bare[0] == '`' && bare[bare.Length - 1] == '`' && bare.IndexOf('`', 1) == bare.Length - 1) bare = bare.Substring(1, bare.Length - 2).Trim();
            Match m = Word.Match(bare); if (!m.Success) return null; string mark = m.Groups["mark"].Value, op = m.Value.Substring(mark.Length).ToLowerInvariant(), rest = bare.Substring(m.Length), other; if (Turkish.TryGetValue(TextTools.Norm(op), out other)) op = other;
            if (mark.Length > 0) { int end = rest.IndexOf(mark, StringComparison.Ordinal); if (end < 0) return null; rest = rest.Remove(end, mark.Length); }      // **open:** Paint and **open: Paint**
            if (Bare.Contains(op) && rest.Trim(' ', '.', ':').Length == 0) return new Line { Op = op, Text = op };
            rest = rest.TrimStart(); if (rest.Length == 0 || rest[0] != ':' || !Named.Contains(op)) return null; rest = rest.Substring(1);
            if ((op == "type" || op == "replace") && bare == t && mark.Length == 0) rest = raw.Substring(raw.IndexOf(':') + 1);      // spaces at the end of a text count
            return rest.Trim().Length == 0 ? null : new Line { Op = op, Text = op + ":" + (rest[0] == ' ' ? "" : " ") + rest };
        }

        /// <summary>"press: Enter" looks like a step but is none. Left out in silence, the rest of the plan would do something else than what was meant.</summary>
        static bool Unknown(string t) { return Regex.IsMatch(t, @"^[a-z_-]{2,12}:\s*\S", RegexOptions.CultureInvariant) && !t.StartsWith("http", StringComparison.Ordinal); }

        static readonly Regex Asks = new Regex(@"\?|(?<![a-z])(ne|nedir|neden|nicin|niye|nasil|nasildir|kim|kimdir|kimin|hangi|hangisi|nerede|neresi|nereye|kac|kaci|kacta|mi|mu|midir|mudur|cevir|oner|listele|yorumla|karsilastir|what|why|how|who|whose|which|where|when|translate|compare|suggest)(?![a-z])|^(is|are|am|does|did|was|were|has|have)(?![a-z])", RegexOptions.CultureInvariant),
            Requests = new Regex(@"(?<![a-z])(\w+[aeiu]r|\w+bilir)\s+m[iu]s[iu]n|(?<![a-z])(can|could|would|will) you(?![a-z])", RegexOptions.CultureInvariant);
        /// <summary>Only such words may get the bare text of the model as their answer. To "Chrome'u aç" a "tabii, açıyorum" would be a lie: nothing was opened.</summary>
        internal static bool IsQuestion(string words)
        {
            string n = TextTools.Norm(words); if (Regex.IsMatch(n, @"(?<![a-z])(anlat|acikla|ozetle|soyle|tell|explain|summari[sz]e)", RegexOptions.CultureInvariant)) return true;
            return Asks.IsMatch(n) && !Requests.IsMatch(n);
        }

        static ReadAnswer Bad(string why) { return new ReadAnswer { Fault = "NOT A PLAN: " + why + ". Nothing was done. Answer the same command again with the plan alone, one step per line." }; }
        static string Cut(string s, int n) { return s.Length <= n ? s : s.Substring(0, char.IsHighSurrogate(s[n - 1]) ? n - 1 : n); }
    }
}
