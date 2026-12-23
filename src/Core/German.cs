// How a German reminder reads as a title: "den Müll rauszubringen" -> "Müll rausbringen", "dass ich Mama anrufe" -> "Mama anrufen". Turkish has the same in Timers.Task.
using System;
using System.Text.RegularExpressions;

namespace Suzul
{
    internal static class German
    {
        // "rauszubringen": the "zu" stands inside the verb. Only behind these beginnings, because "benutzen" and "kreuzen" have one of their own.
        static readonly Regex Inside = new Regex(@"(?<=^|\s)(ab|an|auf|aus|bei|bereit|da|durch|ein|fern|fertig|fest|fort|frei|heim|her|herab|heran|herauf|heraus|herein|herunter|hervor|hin|hinauf|hinaus|hinein|hinunter|hoch|kennen|klar|los|mit|nach|nieder|rauf|raus|rein|rüber|rum|runter|sauber|statt|teil|über|um|unter|vor|voran|voraus|vorbei|vorbeizu|vorher|weg|weiter|wieder|zurecht|zurück|zusammen|zu)zu(\p{Ll}{2,}n)$", RegexOptions.CultureInvariant);
        static readonly Regex Before = new Regex(@"\szu (\p{Ll}{2,}n)$", RegexOptions.CultureInvariant), That = new Regex(@"^dass? (ich|wir) ", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
        static readonly Regex Must = new Regex(@"(?<=\p{L}n) (soll|muss|will|sollte|müsste|wollte|möchte|darf|kann|sollen|müssen|wollen|möchten)$", RegexOptions.CultureInvariant), Article = new Regex(@"^(den|die|das|dem|der) (?=\S+ \S)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

        /// <summary>Only what is certain is changed; everything else stays as it was said.</summary>
        internal static string Title(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('\n') >= 0) return text; string s = text.Trim(), t = That.Replace(s, "");
            if (t != s) { string m = Must.Replace(t, ""); s = m != t ? m : Regex.IsMatch(t, @"\s\p{Ll}{2,}e$") ? t + "n" : t; if (s == t && (!s.EndsWith("n", StringComparison.Ordinal) || s.EndsWith("bin", StringComparison.Ordinal))) s = text.Trim(); }      // "dass ich krank bin" is no title
            else { t = Inside.Replace(s, "$1$2"); s = t != s ? t : Before.Replace(s, " $1"); }
            t = s != text.Trim() ? Article.Replace(s, "") : s; return t.Length < 2 ? text : char.ToUpper(t[0], Settings.Culture) + t.Substring(1);
        }
    }
}
