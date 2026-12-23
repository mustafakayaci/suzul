// In hands-free listening with "WakeName" only sentences that begin or end with "Süzül" are commands.
// Whisper writes the name in many ways, so it is compared by sound. Other sentences are dropped here and go nowhere.
using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    public static class WakeName
    {
        /// <summary>After the name alone, the next sentence may begin within this time.</summary>
        public const int OpenBlocks = 6000 / Pcm.BlockMs;

        static readonly HashSet<string> Calls = new HashSet<string>(new[] { "hey", "ey", "hei", "hay", "he", "e", "merhaba", "selam", "alo", "tamam", "peki", "ok", "okay", "hi", "hello", "yo", "alright", "right", "now", "lutfen", "please" });
        // Heard for the name, although by sound they are a little further away. None of them is a word people say first or last in a sentence.
        static readonly HashSet<string> Heard = new HashSet<string>(new[] { "suzgul", "susgul", "suzgun", "suzulu", "suzull", "suzuul", "suuzul", "suzuyl", "suezuel", "suezul", "suzuel", "zuzul", "suzl", "szul", "suzhul", "tsuzul", "suzuru", "suzur", "suzuk", "sizul", "sezul", "sozil", "suzil", "cuzul", "juzul", "dzuzul", "suzzle", "suzol", "suzool", "suzole", "suzule", "suzulle", "suzoul", "souzul", "souzoul", "suezool" });

        /// <summary>One letter per group of sounds that Whisper mixes up: s z ş c ç j are one, and so are the rounded vowels. Doubled ones count once.</summary>
        static string Sound(string folded)
        {
            var b = new StringBuilder(folded.Length); char last = '\0';
            foreach (char c in folded) { char s = c == 's' || c == 'z' ? 's' : c == 'u' || c == 'o' ? 'u' : c; if (s == last) continue; b.Append(s); last = s; }
            return b.ToString();
        }
        // "Susol taraftaki" is "su sol taraftaki": the second vowel has to be written as one of the name.
        static bool IsName(string word) { return word.Length >= 4 && word.Length <= 9 && (Heard.Contains(word) || (Sound(word) == "susul" && word[word.TrimEnd('l').Length - 1] == 'u')); }
        // Whisper writes "hey Süzül" as "Keysüzül" or "Key Süzül", and "Süzül müziği" as "Süzülmüziği".
        static readonly Regex WithHey = new Regex(@"^(?:[a-z]?[ea]y|hu|hey?)suzul$", RegexOptions.CultureInvariant), LikeHey = new Regex(@"^(?:[a-z]?[ea]y|husey.?)$", RegexOptions.CultureInvariant);
        static readonly Regex Joined = new Regex(@"^suzul(?!u?yor|erek|du|ur(?:$|ler|um|sun|uz|du|ken)|en|mek|me|mus|up|un|se|ec|ey|el|sun|su|ut|dug|uz$)[a-z]{4,}$", RegexOptions.CultureInvariant);
        /// <summary>The name written as two words: "sus ul", "su zul", "süz ül". Only with what is no word of its own in the second place.</summary>
        static bool IsName(string a, string b) { return a.Length >= 2 && a.Length <= 3 && (b == "ul" || b == "zul" || b == "sul" || b == "zuul" || b == "zool") && IsName(a + b); }

        static readonly char[] Signs = " ,;:-.!…，；：。！、".ToCharArray();
        static readonly Regex Latin = new Regex(@"[A-Za-z\u00C0-\u024F]{4,9}", RegexOptions.CultureInvariant);
        /// <summary>"你好Süzül，打开Chrome": the name gets spaces around it, so that it is a word like in other languages.</summary>
        static string Apart(string words)
        {
            return !Han.In(words) ? words : Latin.Replace(words, delegate(Match m) { return IsName(Transcript.Fold(m.Value)) ? " " + m.Value + " " : m.Value; }).Replace("，", "， ");
        }
        /// <summary>The ways to write the name that only this language has, at the beginning (also behind a greeting) or at the end.</summary>
        static bool Own(string words, out string rest)
        {
            rest = null; Foreign.Speech s = Foreign.Now; string t = words; for (int i = 0; i < 2; i++) { string r = s.Without("call", t, false); if (r == null || r.Length == 0) break; t = r; }
            foreach (string from in t == words ? new[] { words } : new[] { words, t }) { rest = s.Without("name", from, false); if (rest != null) break; } if (rest == null) rest = s.Without("name", words, true); if (rest == null) return false;
            for (string r = rest; r != null && r.Length > 0; ) { r = s.Without("name", r, true) ?? s.Without("name", r, false); if (r != null) rest = r; } rest = rest.Trim(Signs); return true;
        }

        /// <summary>True when the sentence calls Süzül. rest: what it says besides the name, "" for the name alone.</summary>
        public static bool Find(string words, out string rest)
        {
            rest = null; words = (words ?? "").Trim(); if (words.Length == 0) return false; if (Foreign.Now != null) { if (Own(words, out rest)) return true; words = Apart(words); }
            string[] w = words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); var f = new string[w.Length]; for (int i = 0; i < w.Length; i++) f[i] = Transcript.Fold(w[i]).Replace(" ", "");
            int from = 0, to = w.Length; bool called = false;
            if (WithHey.IsMatch(f[0])) { from = 1; called = true; }
            else if (w.Length > 1 && f[1] == "suzul" && LikeHey.IsMatch(f[0])) { from = 2; called = true; }
            else if (Joined.IsMatch(f[0]) && w[0].Length == f[0].Length) { w[0] = w[0].Substring(5); f[0] = f[0].Substring(5); called = true; }
            for (int skip = 0; skip <= 2 && !called; skip++)
            {
                if (skip > 0 && (skip > w.Length || !Calls.Contains(f[skip - 1]) && !Foreign.Is("call", f[skip - 1]))) break;
                if (skip < w.Length && IsName(f[skip])) { from = skip + 1; called = true; }
                else if (skip + 1 < w.Length && IsName(f[skip], f[skip + 1])) { from = skip + 2; called = true; }
            }
            // "Süzül, süzül!" and "kaydet, hey Süzül".
            while (from < to)
            {
                int n = IsName(f[to - 1]) ? 1 : to - from >= 2 && IsName(f[to - 2], f[to - 1]) ? 2 : 0; if (n == 0) break;
                to -= n; called = true; if (to > from && (f[to - 1] == "hey" || f[to - 1] == "ey")) to--;
            }
            if (!called) return false;
            rest = string.Join(" ", w, from, to - from).Trim(Signs); if (Transcript.Fold(rest).Length == 0) rest = "";
            return true;
        }
    }
}
