using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Suzul
{
    /// <summary>Comparing words the way people say them. No state, safe from any thread.</summary>
    public static class TextTools
    {
        /// <summary>One comparable form: lower case, no accents, dotless ı = i, plain quotes and dashes, single spaces,
        /// no shortcut after a tab ("Kaydet\tCtrl+S"), no trailing dots ("Farklı kaydet...").</summary>
        public static string Norm(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            int tab = s.IndexOf('\t');
            if (tab > 0 && s.Substring(0, tab).Trim().Length > 0) s = s.Substring(0, tab);
            string d = Decompose(Han.Simple(s));         // 記事本 and 记事本 are one name
            var b = new StringBuilder(d.Length);
            bool space = false;
            foreach (char raw in d)
            {
                char c = raw;
                UnicodeCategory cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.Format) continue;   // accents, invisible direction marks
                if (char.IsWhiteSpace(c) || cat == UnicodeCategory.Control) { space = true; continue; }
                c = Plain(c);
                if (space && b.Length > 0) b.Append(' ');
                space = false;
                b.Append(c);
            }
            int end = b.Length;
            while (end > 0 && (b[end - 1] == '.' || b[end - 1] == '…' || b[end - 1] == ' ')) end--;
            return end == 0 ? b.ToString() : b.ToString(0, end);     // a name that is only dots stays what it is
        }

        /// <summary>Norm without spaces and punctuation. Signs such as + stay, so "C++" is not "C".</summary>
        public static string Compact(string s)
        {
            string n = Norm(s);
            var b = new StringBuilder(n.Length);
            foreach (char c in n) if (c != ' ' && !char.IsPunctuation(c)) b.Append(c);
            return b.ToString();
        }

        /// <summary>1 = same after Norm, 0 = nothing in common. A swap of two neighbouring letters counts as one mistake.</summary>
        public static double Similarity(string a, string b)
        {
            a = Norm(a); b = Norm(b);
            if (a == b) return 1;
            int n = a.Length, m = b.Length;
            if (n == 0 || m == 0) return 0;
            var before = new int[m + 1]; var last = new int[m + 1]; var row = new int[m + 1];
            for (int j = 0; j <= m; j++) last[j] = j;
            for (int i = 1; i <= n; i++)
            {
                row[0] = i;
                for (int j = 1; j <= m; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int v = Math.Min(Math.Min(row[j - 1] + 1, last[j] + 1), last[j - 1] + cost);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1]) v = Math.Min(v, before[j - 2] + 1);
                    row[j] = v;
                }
                var t = before; before = last; last = row; row = t;
            }
            return 1.0 - (double)last[m] / Math.Max(n, m);
        }

        // Case endings after an apostrophe or on their own ("Kaydet'e", "chrome u"), folded letters.
        static readonly HashSet<string> Endings = new HashSet<string>(new[] {
            "i", "u", "e", "a", "yi", "yu", "ye", "ya", "ni", "nu", "ne", "na",
            "de", "da", "te", "ta", "nde", "nda", "den", "dan", "ten", "tan", "nden", "ndan",
            "in", "un", "nin", "nun", "yle", "yla", "le", "la", "deki", "daki", "teki", "taki", "ndeki", "ndaki" });

        /// <summary>The word without one Turkish case ending; the word itself when there is none. Keeps the original letters.
        /// Endings are ambiguous ("Gönderi"), so callers try the full word first.</summary>
        public static string StripSuffix(string word)
        {
            if (string.IsNullOrEmpty(word)) return "";
            string w = word.Trim();
            int q = w.LastIndexOfAny(new[] { '\'', '’', '‘', '`', '´' });
            if (q > 0 && Endings.Contains(Fold(w.Substring(q + 1)))) return w.Substring(0, q).TrimEnd();
            int sp = w.LastIndexOf(' ');
            if (sp > 0 && Endings.Contains(Fold(w.Substring(sp + 1)))) return w.Substring(0, sp).TrimEnd();

            string f = Fold(w);
            if (f.Length != w.Length) return w;          // combining accents: letters would not line up
            string stem;
            // After a possessive the ending starts with n: makinesi-ni, makinesi-nden.
            foreach (string e in new[] { "nden", "ndan", "nde", "nda", "nin", "nun", "ni", "nu", "ne", "na" })
                if (Ends(f, e, out stem) && High(Last(stem)) && Harmony(stem, e)) return w.Substring(0, stem.Length);
            foreach (string e in new[] { "yi", "yu", "ye", "ya" })
                if (Ends(f, e, out stem) && Vowel(Last(stem)) && Harmony(stem, e)) return w.Substring(0, stem.Length);
            foreach (string e in new[] { "den", "dan", "ten", "tan", "de", "da", "te", "ta" })
                if (Ends(f, e, out stem) && Voiced(Last(stem)) == (e[0] == 'd') && Closed(stem) && Harmony(stem, e)) return w.Substring(0, stem.Length);
            if (f.EndsWith("eu", StringComparison.Ordinal) && f.Length > 5) return w.Substring(0, w.Length - 1);   // "chromeu"
            foreach (string e in new[] { "i", "u", "e", "a" })
            {
                if (!Ends(f, e, out stem) || Vowel(Last(stem)) || !Closed(stem) || !Harmony(stem, e)) continue;
                if (High(e[0]) && Last(stem) == 's' && stem.Length > 1 && Vowel(stem[stem.Length - 2])) continue;   // makine-si is a possessive
                string cut = w.Substring(0, stem.Length);
                char l = cut[cut.Length - 1];
                bool softened = l == 'ğ' || l == 'Ğ' || (l == 'g' && (stem.EndsWith("lig", StringComparison.Ordinal) || stem.EndsWith("lug", StringComparison.Ordinal)));
                return softened ? cut.Substring(0, cut.Length - 1) + "k" : cut;       // başlığı -> başlık
            }
            return w;
        }

        static string Decompose(string s)
        {
            s = s.Replace('ı', 'i').Replace('İ', 'i').ToLowerInvariant();
            try { return s.Normalize(NormalizationForm.FormD); }
            catch (ArgumentException) { return s; }       // half a surrogate pair in a window title
        }

        static char Plain(char c)
        {
            switch (c)
            {
                case '’': case '‘': case '‛': case '´': case '`': case '′': return '\'';
                case '“': case '”': case '„': case '«': case '»': return '"';
                case '–': case '—': case '‑': case '‐': case '−': return '-';
                case 'ø': return 'o'; case 'ł': return 'l'; case 'đ': return 'd';
                default: return c;
            }
        }

        // One letter in, one letter out, so positions in the folded word fit the original.
        static string Fold(string s)
        {
            var b = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                string d = Decompose(c.ToString());
                b.Append(d.Length > 0 ? Plain(d[0]) : c);
            }
            return b.ToString();
        }

        static bool Ends(string word, string ending, out string stem)
        {
            stem = null;
            if (word.Length - ending.Length < 3 || !word.EndsWith(ending, StringComparison.Ordinal)) return false;
            stem = word.Substring(0, word.Length - ending.Length);
            int start = stem.LastIndexOf(' ') + 1;
            return stem.Length - start >= 3 && char.IsLetter(Last(stem));
        }

        static char Last(string s) { return s.Length == 0 ? '\0' : s[s.Length - 1]; }
        static bool Vowel(char c) { return "aeiou".IndexOf(c) >= 0; }
        static bool High(char c) { return c == 'i' || c == 'u'; }
        static bool Voiced(char c) { return "fstkhp".IndexOf(c) < 0; }      // ç and ş are folded; their ending is t or d here

        // A stem people could say: ends in a vowel, vowel + consonant, or a usual pair such as rk, st.
        static bool Closed(string stem)
        {
            if (Vowel(Last(stem))) return true;
            if (stem.Length < 2 || Vowel(stem[stem.Length - 2])) return true;
            string pair = stem.Substring(stem.Length - 2);
            return Array.IndexOf(new[] { "rk", "lk", "rt", "lt", "st", "nt", "nk", "rs", "nc", "rc", "ft", "rd", "ld", "nd", "ct", "ll", "ss", "ck", "ng", "rm", "lm" }, pair) >= 0;
        }

        // Vowel harmony on folded letters, so it is a little looser than the real rule.
        static bool Harmony(string stem, string ending)
        {
            char v = '\0', e = '\0';
            for (int i = stem.Length - 1; i >= 0 && v == '\0'; i--) if (Vowel(stem[i])) v = stem[i];
            foreach (char c in ending) if (Vowel(c)) { e = c; break; }
            if (v == '\0' || e == '\0') return false;
            if (High(e)) return (v == 'o' || v == 'u') == (e == 'u');
            if (v == 'a') return e == 'a';
            if (v == 'e') return e == 'e';
            return true;
        }
    }
}
