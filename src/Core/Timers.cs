// Timers, reminders and alarms. Three parts: reading times out of a sentence, what the user says about them, and the clock that keeps them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Suzul
{
    /// <summary>A length ("10 dakika sonra") or a time of day ("yarın 9'da"), taken out of a sentence. The words that are left are its text.</summary>
    internal sealed class TimeWords
    {
        public TimeSpan? In; public DateTime? At;            // At: local wall-clock time
        public string Repeat = "";                           // day, workday, weekend, week; every: again and again after the time in In
        public bool Later;                                   // the length was marked: "sonra", "dakikaya", "in"
        public bool Loose;                                   // the hour stands alone with "to": "7'ye"
        public bool Wrong;                                   // two times, or one that is over
        public bool Over;                                    // that hour of today is over; Wrong is set too
        public bool Unclear;                                 // a day without an hour that says when: "bugün"
        public bool NoHour;                                  // only the day was said; a reminder comes at nine then, a command has to ask
        public List<Word> Left = new List<Word>();
        public bool Any { get { return In != null || At != null; } }

        const int Most = 366;
        static readonly Dictionary<string, int> ones = Map("bir 1 iki 2 uc 3 dort 4 dord 4 bes 5 alti 6 yedi 7 sekiz 8 dokuz 9 one 1 two 2 three 3 four 4 five 5 six 6 seven 7 eight 8 nine 9"),
            tens = Map("on 10 yirmi 20 otuz 30 kirk 40 elli 50 altmis 60 yetmis 70 seksen 80 doksan 90 twenty 20 thirty 30 forty 40 fifty 50"), whole = Map("sifir 0 zero 0 ten 10 eleven 11 twelve 12 thirteen 13 fourteen 14 fifteen 15 sixteen 16 seventeen 17 eighteen 18 nineteen 19 yuz 100 hundred 100"),
            days = Map("pazartesi 1 sali 2 carsamba 3 persembe 4 cuma 5 cumartesi 6 pazar 0 monday 1 tuesday 2 wednesday 3 thursday 4 friday 5 saturday 6 sunday 0"), months = Map("ocak 1 subat 2 mart 3 nisan 4 mayis 5 haziran 6 temmuz 7 agustos 8 eylul 9 ekim 10 kasim 11 aralik 12 january 1 february 2 march 3 april 4 may 5 june 6 july 7 august 8 september 9 october 10 november 11 december 12");
        static readonly HashSet<string> endings = Phrases.Set("de da te ta e a ye ya i u yi yu"), at = Phrases.Set("de da te ta"), to = Phrases.Set("e a ye ya");
        static Dictionary<string, int> Map(string s) { var r = new Dictionary<string, int>(); var p = s.Split(' '); for (int i = 0; i < p.Length; i += 2) r[p[i]] = int.Parse(p[i + 1], CultureInfo.InvariantCulture); return r; }

        readonly List<Word> l; readonly bool[] used; readonly DateTime now; readonly bool wake;
        int lengthFrom, lengthTo;
        int part;                                            // 1 morning, 2 noon, 3 afternoon, 4 evening, 5 night
        DateTime? day; bool named;                           // named: the day was said

        TimeWords(List<Word> words, DateTime now, bool wake) { l = words.ConvertAll(delegate(Word w) { return !w.Quoted && (w.Norm.EndsWith("a.m", StringComparison.Ordinal) || w.Norm.EndsWith("p.m", StringComparison.Ordinal)) ? Word.As(w, w.Norm.Replace(".m", "m")) : w; }); used = new bool[words.Count]; this.now = now; this.wake = wake; }
        /// <summary>wake: it is about waking up, so "7'de" is the morning.</summary>
        public static TimeWords Read(List<Word> words, DateTime now, bool wake)
        {
            var t = new TimeWords(words, now, wake); t.Intervals(); t.SpokenHours(); t.Lengths(); t.Days(); t.Clocks(); t.Finish();
            for (int i = 0; i < words.Count; i++) if (!t.used[i]) t.Left.Add(words[i]);
            return t;
        }

        string W(int i) { return i >= 0 && i < l.Count && !l[i].Quoted && !used[i] ? l[i].Plain : ""; }
        void Use(int from, int to) { for (int i = from; i < to; i++) used[i] = true; }

        // ---- numbers -------------------------------------------------------------------------------------------------
        /// <summary>One number at i, in digits or words, with the ending that hangs on it. next: the word behind it.</summary>
        bool Number(int i, out double value, out string ending, out int next)
        {
            value = 0; ending = ""; next = i; string w = W(i); if (w == "") return false;
            if (char.IsDigit(w[0]))
            {
                string s = l[i].Norm; int k = 0; while (k < s.Length && (char.IsDigit(s[k]) || (s[k] == ',' || s[k] == '.') && k + 1 < s.Length && char.IsDigit(s[k + 1]))) k++;
                string rest = s.Substring(k).TrimStart('\''); if (rest != "" && !endings.Contains(rest) || k > 6) return false;
                if (!double.TryParse(s.Substring(0, k).Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value) || double.IsInfinity(value)) return false;
                next = i + 1; ending = rest; return true;
            }
            int v; string e; if (ones.TryGetValue(w, out v)) { value = v; next = i + 1; return true; }          // "one" would also be "to ten" in Turkish
            if (Part(w, tens, out v, out e)) { value = v; ending = e; next = i + 1; int o; string e2; if (e == "" && Part(W(i + 1), ones, out o, out e2)) { value += o; ending = e2; next++; } return true; }
            if (Part(w, whole, out v, out e) || Part(w, ones, out v, out e)) { value = v; ending = e; next = i + 1; return true; }
            return false;
        }
        static bool Part(string w, Dictionary<string, int> names, out int v, out string ending)
        {
            v = 0; ending = ""; if (w == "" || w == "dord") return false; if (names.TryGetValue(w, out v)) return true;
            foreach (var n in names) if (w.Length > n.Key.Length && w.StartsWith(n.Key, StringComparison.Ordinal) && endings.Contains(w.Substring(n.Key.Length))) { v = n.Value; ending = w.Substring(n.Key.Length); return true; }
            return false;
        }

        // ---- lengths -------------------------------------------------------------------------------------------------
        static readonly string[] units = { "saniye sn second seconds sec secs", "dakika dk dakka minute minutes min mins", "saat sa hour hours hr hrs", "gun day days", "hafta week weeks" };
        static readonly double[] seconds = { 1, 60, 3600, 86400, 604800 };
        /// <summary>form: "" plain, "to" ("dakikaya"), "long" ("dakikalık").</summary>
        static int Unit(string w, out string form)
        {
            form = ""; if (w == "") return -1;
            for (int u = 0; u < units.Length; u++) foreach (var n in units[u].Split(' '))
            {
                if (w == n) return u; if (!w.StartsWith(n, StringComparison.Ordinal) || n == "sa") continue; string r = w.Substring(n.Length);
                if (to.Contains(r)) { form = "to"; return u; } if (r == "lik" || r == "luk" || r == "ligina" || r == "ligine" || r == "lugune") { form = "long"; return u; }
            }
            return -1;
        }
        bool Length(int i, out double sum, out string form, out int next)
        {
            sum = 0; form = ""; next = i; int last = 5; bool any = false; if (l[i].Quoted) return false;
            while (next < l.Count)
            {
                int k = next, u; double n; string e; bool half = false; if (any && (W(k) == "ve" || W(k) == "and")) k++;
                if (any && last == 2 && W(k) == "bucuk") { sum += 1800; next = k + 1; break; } if (any && last > 0 && W(k) == "a" && (W(k + 1) == "half" || last == 2 && W(k + 1) == "quarter")) { sum += W(k + 1) == "half" ? seconds[last] / 2 : 900; next = k + 2; break; }      // "an hour and a half"
                string w = W(k);
                if (w == "half") { n = 0.5; k++; if (W(k) == "a" || W(k) == "an") k++; } else if (w == "yarim") { n = 0.5; k++; } else if (w == "quarter" && W(k + 1) == "of" && W(k + 2) == "an") { n = 0.25; k += 3; } else if (w == "ceyrek" && Unit(W(k + 1), out e) == 2) { n = 0.25; k++; }
                else if ((w == "a" || w == "an") && !any) { n = 1; k++; if (W(k) == "half") { n = 0.5; k++; } else if (W(k) == "quarter" && W(k + 1) == "of" && W(k + 2) == "an") { n = 0.25; k += 3; } else if (W(k) == "couple" && W(k + 1) == "of") { n = 2; k += 2; } }
                else if (Number(k, out n, out e, out k)) { if (e != "") break; if (W(k) == "bucuk") { half = true; k++; } else if (W(k) == "and" && W(k + 1) == "a" && W(k + 2) == "half") { half = true; k += 3; } else if (n == 3 && W(k) == "quarters" && W(k + 1) == "of" && W(k + 2) == "an") { n = 0.75; k += 3; } } else break;
                string f; u = Unit(W(k), out f); if (u < 0 || u >= last || n <= 0 || n != Math.Floor(n) && u < 1) break; if (half) n += 0.5;
                sum += n * seconds[u]; form = f; last = u; any = true; next = k + 1; if (f != "") break;
            }
            return any;
        }
        /// <summary>"İki saatte bir", "her 45 dakikada bir", "her saat", "every 2 hours". "Her gün" is a day, not a length.</summary>
        void Intervals()
        {
            for (int i = 0; i < l.Count; i++)
            {
                bool each = W(i) == "her" || W(i) == "every"; int k = each ? i + 1 : i, next = k, u = -1; double n = 1; string e, form; bool counted = true, of = false;
                if (W(k) == "yarim") { n = 0.5; next = k + 1; } else if (Number(k, out n, out e, out next)) { if (e != "") continue; if (W(next) == "bucuk") { n += 0.5; next++; } } else { n = 1; next = k; counted = false; }
                string w = W(next); if (w.Length > 4 && at.Contains(w.Substring(w.Length - 2)) && (u = Unit(w.Substring(0, w.Length - 2), out form)) >= 0 && form == "") of = true; else if ((u = Unit(w, out form)) < 0 || form != "") continue;
                next++; if (of) { if (W(next) != "bir" && W(next) != "bi") continue; next++; } else if (!each || !counted && u > 2) continue; else if (W(next) == "basi" || W(next) == "basinda") next++;
                double s = n * seconds[u]; if (Repeat != "" || s < 60 || s > Most * 86400.0) { Wrong = true; return; }
                In = TimeSpan.FromSeconds(s); Later = true; Repeat = "every"; Use(i, next);
            }
        }
        void Lengths()
        {
            for (int i = 0; i < l.Count; i++)
            {
                double s; string form; int next; if (W(i) == "" || !Length(i, out s, out form, out next)) continue;
                if (W(i - 1) == "her" || W(i - 1) == "every") { Wrong = true; return; }                      // "her 10 dakikada bir"
                if (In != null) { Wrong = true; return; } if (s < 1 || s > Most * 86400.0) { Wrong = true; return; }
                int from = i; Later = form == "to"; string b = W(i - 1); if (b == "in" || b == "within" || b == "for" || b == "after") { from--; Later |= b != "for"; }
                string a = W(next); if (a == "sonra" || a == "sonraya" || a == "sonrasina" || a == "sonrasi" || a == "later" || a == "icinde" || a == "kadar" && form == "to") { Later = true; next++; } else if (a == "from" && (W(next + 1) == "now" || next + 1 == l.Count)) { Later = true; next = Math.Min(l.Count, next + 2); } else if (a == "time" && b == "in") next++; else if (a == "icin" && form == "") next++;
                In = TimeSpan.FromSeconds(s); Use(from, next); lengthFrom = from; lengthTo = next; i = next - 1;
            }
        }

        // ---- days ----------------------------------------------------------------------------------------------------
        int PartAt(int i, out int next)
        {
            next = i + 1; switch (W(i))
            {
                case "sabah": case "sabahleyin": case "sabaha": case "sabahi": case "morning": return 1; case "ogle": case "oglen": case "ogleyin": case "oglene": case "noon": if (W(i + 1) == "sonra") { next++; return 3; } return 2;
                case "ogleden": if (W(i + 1) == "sonra" || W(i + 1) == "sonraya") { next++; return 3; } return 0; case "afternoon": return 3; case "aksam": case "aksamleyin": case "aksamustu": case "aksama": case "aksami": case "evening": return 4; case "gece": case "geceleyin": case "geceye": case "gecesi": case "night": return 5;
            }
            return 0;
        }
        void SetDay(DateTime d, int from, int next) { if (named) { Wrong = true; return; } day = d; named = true; Use(from, next); PartBehind(next); }
        void PartBehind(int i) { int next, p; if (W(i) == "in" && W(i + 1) == "the") { p = PartAt(i + 2, out next); if (p > 0) { part = p; Use(i, next); } return; } p = PartAt(i, out next); if (p > 0) { part = p; if (!OfThing(W(next))) Use(i, next); } }
        static bool OfThing(string w) { foreach (string t in new[] { "yemeg", "yemek", "namaz", "arasi", "molasi", "ezan", "vardiya", "nobet", "kurs", "ders", "uyku" }) if (w.StartsWith(t, StringComparison.Ordinal)) return true; return false; }
        static bool Named(string w, string name) { if (w == name) return true; return w.StartsWith(name, StringComparison.Ordinal) && (to.Contains(w.Substring(name.Length)) || w.Substring(name.Length) == "s"); }
        bool Weekday(int i, out int d, out int next)
        {
            d = 0; next = i + 1; string w = W(i); if (w == "") return false; foreach (var n in days) if (Named(w, n.Key))
            {
                d = n.Value; if (W(next) == "gunu" || W(next) == "gunleri" || W(next) == "gunune") { next++; return true; } if (n.Key == "pazar" && w != n.Key) return false;       // "pazara git"
                int x; string b = W(i - 1), a = W(next); return i == 0 || next >= l.Count || used[next] || w != n.Key || b == "on" || b == "next" || b == "this" || b == "every" || b == "each" || b == "her" || b == "haftaya" || a == "saat" || a == "at" || l[i].Break || l[i].Colon || char.IsDigit(a == "" ? 'x' : a[0]) || PartAt(next, out x) > 0;      // "cuma namazi" is no day
            }
            return false;
        }
        void Days()
        {
            DateTime today = now.Date;
            for (int i = 0; i < l.Count && !Wrong; i++)
            {
                string w = W(i), x = W(i + 1); int d, next, p; double n; string e; if (w == "") continue;
                if (w == "her" || w == "every" || w == "each")
                {
                    if (Weekday(i + 1, out d, out next)) { Repeat = "week"; SetDay(Coming(d), i, next); continue; }
                    if (x == "gun" || x == "day") { Repeat = "day"; SetDay(today, i, i + 2); named = false; day = null; continue; } if (x == "weekday" || x == "weekend") { Repeat = x == "weekday" ? "workday" : "weekend"; Use(i, i + 2); PartBehind(i + 2); continue; }
                    p = PartAt(i + 1, out next); if (p > 0) { Repeat = "day"; part = p; Use(i, next); continue; } Wrong = true; return;
                }
                if (w == "hafta" && (x == "ici" || x == "sonu") || w == "on" && (x == "weekdays" || x == "weekends"))
                {
                    Repeat = x == "ici" || x == "weekdays" ? "workday" : "weekend"; next = i + 2; if (w == "hafta" && W(next) != "her" && x == "sonu") { Repeat = ""; int until = ((6 - (int)today.DayOfWeek) + 7) % 7; SetDay(today.AddDays(until), i, next); continue; }
                    if (W(next) == "her") { next++; if (W(next) == "gun") next++; } Use(i, next); PartBehind(next); continue;
                }
                if ((w == "on" || w == "at" || w == "this" || w == "over") && (x == "weekend" || x == "the" && W(i + 2) == "weekend")) { next = x == "the" ? i + 3 : i + 2; SetDay(today.AddDays(((6 - (int)today.DayOfWeek) + 7) % 7), i, next); continue; }
                if (w == "at" && x == "weekends") { Repeat = "weekend"; Use(i, i + 2); PartBehind(i + 2); continue; }
                if (w == "daily" && (i == 0 || i == l.Count - 1 || x == "at" || used[i - 1])) { Repeat = "day"; Use(i, i + 1); continue; }
                if (w == "next" && x == "week")                 // "next week friday" is not the friday that comes next
                {
                    int of = -1; foreach (var n7 in days) if (Named(W(i + 2), n7.Key)) of = n7.Value; if (of >= 0) { SetDay(today.AddDays(7 - ((int)today.DayOfWeek + 6) % 7 + (of + 6) % 7), i, i + 3); continue; }
                }
                int from = i; if ((w == "on" || w == "next" || w == "this") && Weekday(i + 1, out d, out next)) { if (w == "on" && x.EndsWith("days", StringComparison.Ordinal)) Repeat = "week"; SetDay(Coming(d), i, next); continue; }
                if (w == "bugun" || w == "bugune" || w == "today") { SetDay(today, i, i + 1); continue; } if (w == "yarin" || w == "yarina" || w == "tomorrow") { SetDay(today.AddDays(1), i, i + 1); continue; }
                if ((w == "obur" || w == "oteki") && (x == "gun" || x == "gune")) { SetDay(today.AddDays(2), i, i + 2); continue; } if (w == "day" && x == "after" && W(i + 2) == "tomorrow") { if (W(i - 1) == "the") from--; SetDay(today.AddDays(2), from, i + 3); continue; }
                if (w == "tonight") { part = 4; SetDay(today, i, i + 1); part = 4; continue; } if ((w == "bu" || w == "this") && (p = PartAt(i + 1, out next)) > 0) { SetDay(today, i, next); part = p; continue; }
                if (w == "haftaya") { if (Weekday(i + 1, out d, out next)) { int monday = ((int)today.DayOfWeek + 6) % 7; SetDay(today.AddDays(7 - monday + (d + 6) % 7), i, next); } else if (x == "bugun") SetDay(today.AddDays(7), i, i + 2); else SetDay(today.AddDays(7), i, i + 1); continue; }
                if (w == "dun" || w == "yesterday" || w == "gecen") { Wrong = true; return; }
                if (Weekday(i, out d, out next)) { SetDay(Coming(d), i, next); continue; }
                if ((w == "ayin" || w == "buayin") && x != "" && char.IsDigit(x[0])) { string s = l[i + 1].Stem; int k = 0; while (k < s.Length && char.IsDigit(s[k])) k++; string tail = l[i + 1].Plain.Substring(k); if (k <= 2 && Array.IndexOf(new[] { "inde", "unda", "unde", "sinde", "sinda", "ine", "una", "sine", "sina" }, tail) >= 0) { int want = int.Parse(s.Substring(0, k), CultureInfo.InvariantCulture); for (int a = 0; a < 3; a++) { DateTime first = new DateTime(now.Year, now.Month, 1).AddMonths(a); if (want >= 1 && want <= DateTime.DaysInMonth(first.Year, first.Month) && first.AddDays(want - 1) >= today) { SetDay(first.AddDays(want - 1), i, i + 2); break; } } continue; } }
                int m; if (EnglishDate(i)) continue; if (w == "on" && x == "the" && (d = DayOf(W(i + 2))) > 0 && !char.IsDigit(W(i + 2)[W(i + 2).Length - 1])) { DateTime first = new DateTime(now.Year, now.Month, 1); for (int a = 0; a < 3; a++) { DateTime month = first.AddMonths(a); if (d <= DateTime.DaysInMonth(month.Year, month.Month) && month.AddDays(d - 1) >= today) { SetDay(month.AddDays(d - 1), i, i + 3); break; } } continue; }
                if (Number(i, out n, out e, out next) && e == "" && n >= 1 && n <= 31 && !(w == "on" && english.Contains(W(next))) && Month(W(next), out m)) { Date(m, (int)n, i, next + 1); continue; }
            }
        }
        static bool Month(string w, out int m) { m = 0; if (w == "") return false; foreach (var n in months) { if (w == n.Key || w.StartsWith(n.Key, StringComparison.Ordinal) && endings.Contains(w.Substring(n.Key.Length))) { m = n.Value; return true; } if (n.Key == "aralik" && w == "araliga") { m = 12; return true; } } return false; }
        static readonly HashSet<string> english = Phrases.Set("january february march april may june july august september october november december");
        static readonly string[] nth = "first second third fourth fifth sixth seventh eighth ninth tenth".Split(' ');
        static int DayOf(string w) { int k = 0, d = Array.IndexOf(nth, w) + 1; if (d > 0) return d; while (k < w.Length && char.IsDigit(w[k])) k++; string end = w.Substring(k); return k > 0 && k < 3 && (end == "" || end == "st" || end == "nd" || end == "rd" || end == "th") && (d = int.Parse(w.Substring(0, k), CultureInfo.InvariantCulture)) < 32 ? d : 0; }
        /// <summary>"on january 5", "january 5th 2027", "on the 5th of january". It comes before the numbers in words, because "on" is ten in Turkish.</summary>
        bool EnglishDate(int i)
        {
            string w = W(i), b = W(i - 1); bool on = w == "on"; int at = on ? i + 1 : i, d, next, m; string month = W(at); if (month == "the") month = W(++at);
            if (english.Contains(month)) { d = DayOf(W(at + 1)); next = at + 2; if ((month == "may" || month == "march") && !on && b != "for" && b != "me" && b != "until") return false; }        // "may 5 people come"
            else { d = DayOf(month); next = at + 1; if (d > 0 && W(next) == "of") next++; month = W(next++); if (!english.Contains(month)) return false; }
            if (d == 0 || !Month(month, out m)) return false; int year; string y = W(next);
            if (y.Length == 4 && int.TryParse(y, NumberStyles.None, CultureInfo.InvariantCulture, out year) && year >= now.Year && year < now.Year + 5) { if (d > DateTime.DaysInMonth(year, m) || new DateTime(year, m, d) < now.Date) Wrong = true; else SetDay(new DateTime(year, m, d), i, next + 1); }
            else Date(m, d, i, next); return true;
        }
        void Date(int month, int d, int from, int next)
        {
            for (int y = now.Year; y < now.Year + 5; y++) if (d <= DateTime.DaysInMonth(y, month) && new DateTime(y, month, d) >= now.Date) { SetDay(new DateTime(y, month, d), from, next); return; } Wrong = true;
        }
        /// <summary>The next such day, today included.</summary>
        DateTime Coming(int d) { return now.Date.AddDays((d - (int)now.DayOfWeek + 7) % 7); }

        // ---- hours ---------------------------------------------------------------------------------------------------
        int hour = -1, minute; bool sure;                    // sure: written in 24 hours
        void SetClock(int h, int m, int from, int next) { if (hour >= 0) { Wrong = true; return; } hour = h; minute = m; Use(from, next); if (W(next) == "icin" || W(next) == "gibi" || W(next) == "civari" || W(next) == "civarinda" || W(next) == "sularinda" || W(next) == "olunca" || W(next) == "oldugunda" || W(next) == "gelince" || W(next) == "geldiginde") Use(next, next + 1); if (part == 0) PartBehind(next); }

        /// <summary>"half past three", "a quarter to five", "at ten past four", "at half seven", which is 7:30 in Britain. Before the lengths, because "at ten minutes to six" is none. "For 10 to 12 people" is no hour.</summary>
        void SpokenHours()
        {
            for (int i = 0; i < l.Count && !Wrong; i++)
            {
                string w = W(i); bool sure = w == "at" || w == "by" || w == "around", at = sure || w == "for" || w == "until" || w == "till"; int k = at ? i + 1 : i, next; if (at && (W(k) == "around" || W(k) == "about")) k++; if (W(k) == "a") k++; double n, h; string e; bool half = W(k) == "half", quarter = W(k) == "quarter";
                if (half || quarter) { n = half ? 30 : 15; next = k + 1; } else { if (!Number(k, out n, out e, out next) || e != "" || n < 1 || n > 29 || n != Math.Floor(n) || !sure && i > 0) continue; if (W(next) == "minutes" || W(next) == "minute") next++; }
                string b = W(next); bool past = b == "past" || b == "after", before = !half && (b == "to" || b == "before" || b == "till"); if (past || before) next++; else if (!half || !at) continue;
                if (!Number(next, out h, out e, out next) || e != "" || h < 1 || h > 12 || h != Math.Floor(h) || !half && !quarter && !sure && next < l.Count) continue; if (before) { n = 60 - n; h = h == 1 ? 12 : h - 1; }
                string half12 = W(next); if (half12 == "am" || half12 == "pm") { part = half12 == "am" ? 6 : 7; next++; } SetClock((int)h, (int)n, i, next); i = next - 1;
            }
        }

        void Clocks()
        {
            for (int i = 0; i < l.Count && !Wrong; i++)
            {
                string w = W(i); if (w == "") continue; int from = i, k = i, p, next; bool said = false; int newPart = 0;
                if (w == "gece" && (W(i + 1) == "yarisi" || W(i + 1) == "yarisinda")) { part = 5; SetClock(12, 0, i, i + 2); continue; }
                p = PartAt(k, out next); if (p > 0) { if (part != 0 && part != p) continue; newPart = p; k = next; }
                if (W(k) == "saat" || W(k) == "at" || W(k) == "by" || W(k) == "saati" || W(k) == "for" && (W(k + 1) == "noon" || W(k + 1) == "midnight")) { said = true; k++; }
                if (said && PartAt(k, out next) == 2 && W(k) == "noon") { part = 2; SetClock(12, 0, from, next); continue; } if (said && W(k) == "midnight") { part = 5; SetClock(12, 0, from, k + 1); continue; }
                if (k >= l.Count) continue; bool placed = said || newPart > 0 || (i > 0 && used[i - 1] && named);
                int h, m; string e; if (!Clock(k, placed, out h, out m, out e, out next)) { if (newPart > 0) i = from; continue; }
                bool ampm = false; if (W(next) == "am" || W(next) == "pm") { if (h < 1 || h > 12) continue; newPart = W(next) == "am" ? 6 : 7; ampm = true; next++; } else if (W(next) == "o'clock" || W(next) == "oclock") { ampm = true; next++; }
                if (!placed && !ampm && W(i - 1) == "for" && e == "" && (next < l.Count && used[next] && (named || part > 0) || wake && (next == l.Count || used[next] || W(next) == "to" || W(next) == "and" || W(next) == "called"))) { from = i - 1; said = placed = true; }          // "an alarm for 7 tomorrow morning"
                if (!placed && !ampm && !at.Contains(e) && !to.Contains(e)) continue; if (!placed && to.Contains(e)) { if (W(next) == "kadar" || W(next) == "dogru") continue; Loose = true; }
                if (!said && !ampm && e == "" && m == 0 && next < l.Count && !used[next]) { if (newPart > 0) i = from; continue; }          // "yarın 3 ekmek al": a number, not an hour
                if (newPart > 0) { part = newPart; if (W(from - 1) == "the" && W(from - 2) == "in") from -= 2; } SetClock(h, m, from, next); i = next - 1;
            }
            // "in the morning", apart from the hour or without one
            if (part == 0) for (int i = 0; i + 2 < l.Count; i++) { int next = 0, p = W(i) == "in" && W(i + 1) == "the" ? PartAt(i + 2, out next) : 0; if (p == 0) continue; part = p; Use(i, i + 3); Unclear = false; if (hour < 0 && !named && Repeat == "") { day = now.Date.AddDays(p == 1 && now.Hour >= 9 || p == 3 && now.Hour >= 15 || p == 4 && now.Hour >= 19 ? 1 : 0); named = true; } break; }
            // "yarın ... akşam ..." with other words between: only the bare forms that cannot be part of the text
            if (hour < 0 && part == 0) for (int i = 0; i < l.Count; i++) { string w = W(i); int next = i + 1, p = w == "aksama" || w == "sabaha" || w == "oglene" || w == "geceye" || w == "aksamleyin" || w == "sabahleyin" || w == "ogleden" ? PartAt(i, out next) : 0; if (p > 0) { part = p; Use(i, next); Unclear = false; if (!named) { day = now.Date.AddDays(p == 1 && now.Hour >= 9 || p == 3 && now.Hour >= 15 ? 1 : 0); named = true; } break; } }
        }
        bool Clock(int i, bool placed, out int h, out int m, out string ending, out int next)
        {
            h = m = 0; ending = ""; next = i; string w = W(i); if (w == "") return false;
            if (char.IsDigit(w[0]))
            {
                string s = l[i].Norm; int k = 0; while (k < s.Length && char.IsDigit(s[k])) k++; if (k > 2) return false; h = int.Parse(s.Substring(0, k), CultureInfo.InvariantCulture); sure = k == 2 && s[0] == '0';
                if (k + 2 < s.Length && (s[k] == ':' || s[k] == '.') && char.IsDigit(s[k + 1]) && char.IsDigit(s[k + 2])) { m = int.Parse(s.Substring(k + 1, 2), CultureInfo.InvariantCulture); k += 3; next = i + 1; ending = s.Substring(k).TrimStart('\''); if (ending == "" && m < 60) placedDigits = true; }
                else { next = i + 1; ending = s.Substring(k).TrimStart('\''); }
                if (ending == "am" || ending == "pm") { ending = ""; if (h < 1 || h > 12) return false; part = s.EndsWith("am", StringComparison.Ordinal) ? 6 : 7; ending = "de"; return m < 60; }
                if (ending != "" && !endings.Contains(ending)) return false; if (ending == "" && endings.Contains(W(next)) && W(next) != "a") { ending = W(next); next++; }          // "15 te"
                if (h > 23 || m > 59) return false; if (placedDigits) { placedDigits = false; if (ending == "") ending = "de"; return true; }
                if (m > 0) return true;
            }
            else
            {
                double v; if (!Number(i, out v, out ending, out next) || v > 23 || v != Math.Floor(v)) return false; h = (int)v; if (!placed && (w == "onda" || w == "birde" || w == "ona" || w == "bire" || w == "one" || w == "birer")) return false;
                double mm; string e2; int n2; if (placed && ending == "" && Number(next, out mm, out e2, out n2) && mm >= 5 && mm < 60 && mm == Math.Floor(mm) && Unit(W(n2), out w) < 0) { m = (int)mm; ending = e2; next = n2; return true; }     // "dokuz otuzda"
            }
            string b = W(next); double q; string e3; int n3;
            if (ending == "" && (b == "bucuk" || b == "bucukta" || b == "bucuga" || b == "bucugu")) { m = 30; ending = b == "bucukta" ? "ta" : b == "bucuk" ? "" : "a"; next++; return true; }
            if (ending != "" && !at.Contains(ending))
            {
                bool quarter = b == "ceyrek"; if (quarter) { q = 15; n3 = next + 1; } else if (!Number(next, out q, out e3, out n3) || e3 != "" || q < 1 || q > 59) return true; string g = W(n3);
                bool past = !to.Contains(ending) && (g == "gece" || g == "gecede" || g == "geciyor"), before = to.Contains(ending) && (g == "kala" || g == "kalada" || g == "var"); if (!past && !before) return true;
                if (past) m = (int)q; else { h = (h + 23) % 24; m = 60 - (int)q; if (h == 0 && w.StartsWith("bir", StringComparison.Ordinal)) h = 12; } next = n3 + 1; ending = "de"; return true;
            }
            return true;
        }
        bool placedDigits;

        void Finish()
        {
            if (Wrong) return; if (Repeat == "every") { Wrong = hour >= 0 || named || part > 0; return; }
            if (In != null)
            {
                if (hour < 0 && !named && Repeat == "") return; if (Later) { Wrong = true; return; }
                In = null; for (int i = lengthFrom; i < lengthTo; i++) used[i] = false;                    // "5'te 10 dakika yürümemi hatırlat": the length is part of the text
            }
            if (hour < 0) for (int i = 0; i < l.Count; i++) if (W(i) != "" && char.IsDigit(W(i)[0]) && (at.Contains(l[i].Ending) || Loose && to.Contains(l[i].Ending))) { Wrong = true; return; }        // "25'te" is no hour of a day
            if (hour < 0) { if (!named && part == 0 && Repeat == "") return; if (part == 0 && (day == null ? Repeat == "" : day == now.Date && Repeat == "")) { Unclear = true; return; } hour = part == 2 ? 12 : part == 3 ? 15 : part == 4 ? 19 : part == 5 ? 22 : 9; sure = true; NoHour = part == 0; }
            int h = hour; bool fixedHour = sure || h > 12 || h == 0 || part > 0;
            if (part == 7 && h < 12 || (part == 3 || part == 4) && h < 12 || part == 2 && h < 6 || part == 5 && h >= 6 && h < 12) h += 12; else if (part == 6 && h == 12) h = 0; if ((part == 5 || part == 4) && h == 12) h = 24;                                    // midnight is the end of that day
            if (!fixedHour && (named && (day != now.Date || weekday) || Repeat != "")) { if (h < 7 && !wake) h += 12; fixedHour = true; }
            if (!fixedHour && wake && h >= 4 && h <= 11) fixedHour = true;
            DateTime d = day ?? now.Date, t;
            if (fixedHour)
            {
                t = d.AddHours(h).AddMinutes(minute); if (part == 5 && h < 6 && named && day == now.Date && t <= now) t = t.AddDays(1);
                if (Repeat != "") { while (t <= now || !Fits(t, Repeat)) t = t.AddDays(Repeat == "week" ? 7 : 1); At = t; return; }
                if (t <= now) { if (named && day == now.Date) { if (weekday) t = t.AddDays(7); else { Wrong = Over = true; return; } } else t = t.AddDays(1); } At = t; return;
            }
            // An hour without "sabah" or "akşam": the next time it is that hour while people are awake.
            foreach (int x in new[] { h, h + 12 }) { t = d.AddHours(x).AddMinutes(minute); if (t > now && t.Hour >= 7 && x < 24) { At = t; return; } }
            if (named) { t = d.AddHours(h + 12).AddMinutes(minute); if (t > now && h + 12 <= 24) At = t; else Wrong = Over = true; return; }
            At = d.AddDays(1).AddHours(h < 7 ? h + 12 : h).AddMinutes(minute);
        }
        bool weekday { get { foreach (var w in l) foreach (var n in days) if (Named(w.Plain, n.Key)) return true; return false; } }
        internal static bool Fits(DateTime t, string repeat) { bool free = t.DayOfWeek == DayOfWeek.Saturday || t.DayOfWeek == DayOfWeek.Sunday; return repeat == "workday" ? !free : repeat != "weekend" || free; }
    }

    // ==================================================================================================================

    public sealed class TimerItem
    {
        public int Id { get; set; }
        public string Kind { get; set; }                     // timer, reminder, alarm, command (Text is what to do then, see Errands.cs)
        public string Text { get; set; }
        public string Agreed { get; set; }                   // command: a plan the user said yes to in advance
        public string DueUtc { get; set; }                   // moment it is due, "yyyy-MM-ddTHH:mm:ssZ"
        public string Wall { get; set; }                     // local clock time it was set for; null for a length. It stays 09:00 when the clocks change
        public string Repeat { get; set; }
        public long Seconds { get; set; }                    // the length, when it was set as one
        public bool Rang { get; set; }                       // it rang while nobody was there and still has to be told; it does not ring again
        [ScriptIgnore] public DateTime Due { get { return DateTime.Parse(DueUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal); } set { DueUtc = value.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture); } }
        internal TimerItem Copy() { return (TimerItem)MemberwiseClone(); }
    }

    /// <summary>Keeps timers and tells when they are due. Everything is compared with the clock on the wall, so sleep, a restart and changed clocks do no harm.</summary>
    public sealed partial class Timers : IDisposable
    {
        const string WallFormat = "yyyy-MM-ddTHH:mm:ss"; const int Most = 100, LateSeconds = 90, HeardSeconds = 20, ListMs = 60000, TalkMs = 120000;
        readonly object gate = new object(); readonly ListFile<TimerItem> file; readonly List<TimerItem> items = new List<TimerItem>();
        readonly Func<DateTime> utcNow; readonly TimeZoneInfo zone; long zoneAt; Thread thread; bool closed; int lastId;
        readonly List<TimerItem> unseen = new List<TimerItem>();       // rang while nobody was at the computer
        List<int> listed = new List<int>(); long listedAt = long.MinValue / 2, talkedAt = long.MinValue / 2; TimerItem rang; long rangAt = long.MinValue / 2;

        /// <summary>The text for the user, and whether it is about something that is over already. Raised on the timer's own thread.</summary>
        public event Action<string, bool> Due;
        public string Problem { get { return file.Problem; } }
        /// <summary>Milliseconds since the user touched the computer. When nobody is there, the message is repeated later. Tests put their own here.</summary>
        internal Func<long> Idle = delegate { return 0; };
        internal Func<long> Clock = delegate { return System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency; };
        /// <summary>Set by the helpers, so that a cancelled timer can be taken back with "geri al".</summary>
        internal FollowUps Follow;

        public Timers(string file) : this(file, delegate { return DateTime.UtcNow; }, null) { }
        public Timers(string file, Func<DateTime> utcNow, TimeZoneInfo zone)
        {
            this.file = new ListFile<TimerItem>(file); this.utcNow = utcNow; this.zone = zone;
            foreach (var i in this.file.Load()) try { if (i == null || items.Count >= Most) continue; i.Due.ToString(); if (i.Wall != null) ReadWall(i.Wall); i.Text = i.Text ?? ""; i.Repeat = i.Repeat ?? ""; if (i.Kind == null) i.Kind = "reminder"; if (i.Rang) { unseen.Add(i); continue; } if (i.Repeat != "" && i.Wall == null && (i.Repeat != "every" || i.Seconds < 60)) i.Repeat = ""; i.Id = ++lastId; items.Add(i); } catch (Exception e) { if (!(e is FormatException || e is ArgumentException)) throw; }
        }

        /// <summary>Also those that nobody has seen yet: the computer may restart before somebody is back. Lock held.</summary>
        bool Keep() { if (unseen.Count == 0) return file.Save(items); var all = new List<TimerItem>(items); all.AddRange(unseen); return file.Save(all); }

        // ---- the clock -----------------------------------------------------------------------------------------------
        TimeZoneInfo Zone { get { if (zone != null) return zone; return TimeZoneInfo.Local; } }
        internal DateTime Local(DateTime utc) { return TimeZoneInfo.ConvertTimeFromUtc(utc, Zone); }
        /// <summary>Local clock time to a moment. A time that the change of clocks skips is an hour later, one that comes twice is the first of the two.</summary>
        internal DateTime Utc(DateTime wall)
        {
            wall = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified); if (Zone.IsInvalidTime(wall)) wall = wall.AddHours(1);
            if (Zone.IsAmbiguousTime(wall)) { var o = Zone.GetAmbiguousTimeOffsets(wall); TimeSpan big = o[0]; foreach (var x in o) if (x > big) big = x; return DateTime.SpecifyKind(wall - big, DateTimeKind.Utc); }
            return TimeZoneInfo.ConvertTimeToUtc(wall, Zone);
        }
        static DateTime ReadWall(string s) { return DateTime.ParseExact(s, WallFormat, CultureInfo.InvariantCulture); }
        DateTime When(TimerItem i) { return i.Wall == null ? i.Due : Utc(ReadWall(i.Wall)); }

        /// <summary>Begins to watch the clock. What became due while Süzül was closed is told at once.</summary>
        public void Start() { lock (gate) { if (thread != null || closed) return; thread = new Thread(Watch) { IsBackground = true, Name = "Suzul timers" }; thread.Start(); } }
        void Watch()
        {
            while (true)
            {
                try { Check(); } catch (Exception e) { ErrorLog.Write("timers", e); }
                if (zone == null && Clock() - zoneAt > 60000) { zoneAt = Clock(); TimeZoneInfo.ClearCachedData(); }         // the user may travel
                lock (gate)
                {
                    if (closed) return; long wait = -1; if (unseen.Count > 0) wait = 3000;
                    foreach (var i in items) { double left = (When(i) - utcNow()).TotalMilliseconds - (i.Kind == "command" ? LeadSeconds * 1000 : 0); long w = left < 1 ? 1 : left > 5000 ? 5000 : (long)left + 1; if (wait < 0 || w < wait) wait = w; }       // never long: after sleep or a new clock time it has to look again
                    if (wait < 0) Monitor.Wait(gate); else Monitor.Wait(gate, (int)wait); if (closed) return;
                }
            }
        }

        /// <summary>Tells what is due now. Called by the thread; the tests call it themselves.</summary>
        internal void Check()
        {
            var due = new List<TimerItem>(); var late = new List<TimerItem>(); var run = new List<TimerItem>(); bool away = Idle() > 120000; List<TimerItem> seen = null;
            lock (gate)
            {
                DateTime now = utcNow(); bool changed = false;
                foreach (var i in items.ToArray())
                {
                    bool does = i.Kind == "command" && Time != null; DateTime from = does ? now.AddSeconds(LeadSeconds) : now;           // a command is announced before it is done
                    DateTime t = When(i); if (t > from) continue; changed = true; var told = i.Copy(); told.Due = t; if (i.Repeat == "every") { if (!does) due.Add(told); else if ((now - t).TotalSeconds <= LateSeconds) run.Add(told); i.Due = t.AddSeconds(i.Seconds * (Math.Floor((from - t).TotalSeconds / i.Seconds) + 1)); continue; }      // never "missed": the next one comes anyway
                    bool over = (now - t).TotalSeconds > LateSeconds; if (does && !over) run.Add(told); else if (away) { told.Rang = true; unseen.Add(told); while (unseen.Count > Most) unseen.RemoveAt(0); } if (does && !over) { } else if (!over) due.Add(told); else if (!away) late.Add(told);      // a computer that wakes up by itself has nobody to tell it to
                    if (i.Repeat == "") items.Remove(i); else { DateTime w = ReadWall(i.Wall); int step = i.Repeat == "week" ? 7 : 1; do w = w.AddDays(step); while (Utc(w) <= from || !TimeWords.Fits(w, i.Repeat)); i.Wall = w.ToString(WallFormat, CultureInfo.InvariantCulture); i.Due = Utc(w); }
                }
                if (due.Count + late.Count > 0) { rang = due.Count > 0 ? due[due.Count - 1] : late[late.Count - 1]; rangAt = Clock(); }
                if (!away && unseen.Count > 0 && due.Count == 0 && Idle() < 5000) { seen = new List<TimerItem>(unseen); unseen.Clear(); seen.RemoveAll(delegate(TimerItem i) { return (now - i.Due).TotalSeconds < HeardSeconds; }); changed = true; if (seen.Count == 0) seen = null; else { rang = seen[seen.Count - 1]; rangAt = Clock(); } }      // who comes at once was there and heard it
                if (changed) Keep();
            }
            if (run.Count > 0) Begin(run); var tell = Due; if (tell == null) return; Comparison<TimerItem> first = delegate(TimerItem a, TimerItem b) { return a.Due.CompareTo(b.Due); }; late.Sort(first); due.Sort(first); if (seen != null) seen.Sort(first);
            // What comes at the same moment is one message: a second one would take the card away from the first before anybody has read it.
            var all = new List<string>(); if (due.Count == 1) all.Add(Ring(due[0])); else if (due.Count > 1) { var b = new StringBuilder(Settings.L("Vakti geldi:", "It is time:")); foreach (var i in due) b.Append("\n• ").Append(Ring(i)); all.Add(b.ToString()); }
            if (late.Count > 0) all.Add(Missed(late, Settings.L("Kaçırdığın hatırlatmalar:", "You missed:")));
            if (seen != null) all.Add(Missed(seen, Settings.L("Sen yokken:", "While you were away:")));
            if (all.Count > 0) Tell(tell, string.Join("\n\n", all.ToArray()), due.Count == 0);
        }
        /// <summary>A fault in showing one message must not cost the others.</summary>
        static void Tell(Action<string, bool> tell, string text, bool late) { try { tell(text, late); } catch (Exception e) { ErrorLog.Write("timers", e); } }
        string Missed(List<TimerItem> l, string title)
        {
            if (l.Count == 1) return title.TrimEnd(':', '：').Replace(Settings.L("Kaçırdığın hatırlatmalar", "You missed"), Settings.L("Kaçırdığın hatırlatma", "You missed")) + Settings.Colon + Name(l[0]) + " · " + Moment(Local(l[0].Due));
            var b = new StringBuilder(title); foreach (var i in l) b.Append("\n• ").Append(Moment(Local(i.Due))).Append(" · ").Append(Name(i)); return b.ToString();
        }
        string Ring(TimerItem i)
        {
            if (i.Kind == "command") return Settings.L("Vakti geldi: ", "It is time: ") + Name(i); if (i.Kind == "timer") return Settings.L("Süre doldu: ", "Time is up: ") + Name(i); if (i.Kind == "reminder" && i.Text == "") return i.Seconds > 0 ? Settings.L("Haber ver demiştin, süre doldu: ", "You asked me to tell you when time is up: ") + Span(i.Seconds) : Settings.L("Haber ver demiştin: saat ", "You asked me to tell you: it is ") + Settings.Clock(Local(i.Due)); if (i.Kind == "alarm") return Settings.L("Alarm: saat ", "Alarm: it is ") + Settings.Clock(Local(i.Due)) + (i.Text == "" ? "" : " · " + i.Text);
            return Settings.L("Hatırlatma: ", "Reminder: ") + Name(i);
        }

        // ---- words for people ----------------------------------------------------------------------------------------
        internal static string Name(TimerItem i) { return i.Kind == "command" ? Errand.Quoted(i.Text) : i.Text != "" ? i.Text : i.Kind == "alarm" ? Settings.L("alarm", "alarm") : i.Seconds > 0 && i.Repeat == "" ? Span(i.Seconds) : Settings.L("hatırlatma", "reminder"); }
        internal static string Span(double seconds)
        {
            long s = (long)Math.Round(seconds); if (s >= 86400 && s % 86400 < 60) { long d = s / 86400; return d + Settings.L(" gün", d == 1 ? " day" : " days"); } if (s >= 86400) s = s / 60 * 60;
            long day = s / 86400, h = s / 3600 % 24, m = s / 60 % 60, r = s % 60; var l = new List<string>(); if (day > 0) l.Add(day + Settings.L(" gün", day == 1 ? " day" : " days")); if (h > 0) l.Add(h + Settings.L(" saat", h == 1 ? " hour" : " hours")); if (m > 0) l.Add(m + Settings.L(" dakika", m == 1 ? " minute" : " minutes"));
            if (r > 0 && (h == 0 && day == 0 && m < 10)) l.Add(r + Settings.L(" saniye", r == 1 ? " second" : " seconds")); return l.Count == 0 ? Settings.L("0 saniye", "0 seconds") : string.Join(" ", l.ToArray());
        }
        /// <summary>"bugün 14:35", "yarın 09:00", "cuma 09:00", "3 Mart 09:00".</summary>
        internal string Moment(DateTime wall)
        {
            DateTime today = Local(utcNow()).Date; int d = (int)(wall.Date - today).TotalDays; var c = Settings.Culture; string t = Settings.Clock(wall);
            string day = d == 0 ? Settings.L("bugün", "today") : d == 1 ? Settings.L("yarın", "tomorrow") : d == -1 ? Settings.L("dün", "yesterday") : d > 1 && d < 7 ? wall.ToString("dddd", c) : wall.ToString(Settings.DayMonth, c); string code = Settings.Current.Language; return (code == "tr" && d > 1 && d < 7 ? day.ToLower(c) : day) + (code == "en" ? " at " : code == "de" ? " um " : " ") + t;
        }
        static string Often(TimerItem i)
        {
            if (i.Repeat == "every") { string s = Span(i.Seconds); if (s.StartsWith("1 ", StringComparison.Ordinal) && s.IndexOf(' ', 2) < 0) return Settings.L("her " + s.Substring(2), "every " + s.Substring(2)); return Settings.L("her " + s + (s.EndsWith("saat", StringComparison.Ordinal) ? "te" : s.EndsWith("gün", StringComparison.Ordinal) ? "de" : "da") + " bir", "every " + s); }
            string repeat = i.Repeat; DateTime wall = ReadWall(i.Wall);
            var c = Settings.Culture; string t = Settings.Clock(wall), d = wall.ToString("dddd", c);
            return repeat == "day" ? Settings.L("her gün " + t, "every day at " + t) : repeat == "workday" ? Settings.L("hafta içi her gün " + t, "every weekday at " + t) : repeat == "weekend" ? Settings.L("hafta sonu " + t, "on Saturdays and Sundays at " + t) : Settings.L("her " + d.ToLower(c) + " " + t, "every " + d + " at " + t);
        }
        string Line(TimerItem i)
        {
            if (i.Repeat != "") return Name(i) + " · " + Often(i); double left = (When(i) - utcNow()).TotalSeconds;
            return i.Kind == "timer" ? Name(i) + " · " + Span(Math.Max(1, left)) + Settings.L(" kaldı", " left") : Name(i) + " · " + Moment(Local(When(i)));
        }

        // ---- list ----------------------------------------------------------------------------------------------------
        public List<TimerItem> All() { lock (gate) { var l = new List<TimerItem>(); foreach (var i in Sorted()) l.Add(i.Copy()); return l; } }
        List<TimerItem> Sorted() { var l = new List<TimerItem>(items); l.Sort(delegate(TimerItem a, TimerItem b) { int c = When(a).CompareTo(When(b)); return c != 0 ? c : a.Id.CompareTo(b.Id); }); return l; }

        /// <summary>wall: a local clock time; null: after this many seconds. The answer is for the user.</summary>
        public string Add(string kind, string text, long seconds, DateTime? wall, string repeat, string agreed = null)
        {
            lock (gate)
            {
                if (closed) return null; if (items.Count >= Most) return Settings.L("En fazla " + Most + " hatırlatma tutabilirim. Önce birkaçını sil.", "I can keep at most " + Most + " reminders. Delete some first.");
                var i = new TimerItem { Id = ++lastId, Kind = kind, Text = text ?? "", Repeat = repeat ?? "", Seconds = seconds, Agreed = agreed, Wall = wall == null ? null : wall.Value.ToString(WallFormat, CultureInfo.InvariantCulture) }; i.Due = wall == null ? utcNow().AddSeconds(seconds) : Utc(wall.Value);
                items.Add(i); added = i.Id; question = null; talkedAt = Clock(); bool kept = Keep(); Monitor.PulseAll(gate);
                string s, at = Moment(Local(When(i)));
                if (i.Repeat != "") s = Settings.L("Tamam, ", "OK, ") + (i.Text == "" ? Tongue.Spaced(Often(i) + Settings.L(" haber vereceğim", " I will tell you")) : Often(i) + Settings.Colon + Name(i)); else if (kind == "timer") s = Settings.L("Zamanlayıcı başladı: ", "Timer started: ") + (i.Text == "" ? "" : i.Text + " · ") + Span(seconds) + Settings.L(" · bitiş ", " · ends ") + at;
                else if (kind == "command") s = Settings.L("Yapacağım: ", "I will do it: ") + Name(i) + " · " + at; else if (kind == "reminder" && i.Text == "") s = Settings.L("Haber vereceğim: ", "I will tell you: ") + at; else if (kind == "alarm" && i.Text == "") s = Settings.L("Alarm kuruldu: ", "Alarm set: ") + at; else s = Settings.L("Hatırlatacağım: ", "I will remind you: ") + Name(i) + " · " + at;
                return kept ? s : s + Settings.L("\nDosyaya yazılamadı, Süzül kapanırsa unutulur.", "\nIt could not be saved, so it is lost when Süzül closes.");
            }
        }
        /// <summary>Removes one; null when it is not there.</summary>
        public TimerItem Cancel(int id) { lock (gate) { var i = items.Find(delegate(TimerItem x) { return x.Id == id; }); if (i == null) return null; items.Remove(i); Keep(); Monitor.PulseAll(gate); return i.Copy(); } }
        void PutBack(IEnumerable<TimerItem> l) { lock (gate) { items.AddRange(l); Keep(); Monitor.PulseAll(gate); } }

        public void Dispose() { Thread t; lock (gate) { closed = true; t = thread; Monitor.PulseAll(gate); } if (t != null && t != Thread.CurrentThread) t.Join(2000); }

        // ---- sentences -----------------------------------------------------------------------------------------------
        const string Mine = "zamanlayıcı/zamanlayıcım/zamanlayıcıda/zamanlayıcının/zamanlayıcıya/zamanlayıcının bitmesine/sayaç/sayaçta/sayacın/alarm/alarma/alarmın/alarmın çalmasına/hatırlatmaya/hatırlatıcıya/süre/sürenin bitmesine";
        const string Many = "zamanlayıcılarım/hatırlatmalarım/hatırlatıcılarım/alarmlarım/saatli komutlarım/zamanlı komutlarım/zamanlanmış komutlarım/planlı komutlarım/planlı işlerim", These = "saatli komutları/zamanlı komutları/zamanlanmış komutları/planlı komutları/planlı işleri/saatli komutlarımı/zamanlı komutlarımı/zamanlanmış komutlarımı/planlı komutlarımı/planlı işlerimi/zamanlayıcıları/hatırlatmaları/hatırlatıcıları/alarmları/zamanlayıcılarımı/hatırlatmalarımı/hatırlatıcılarımı/alarmlarımı", One = "saatli komutu/zamanlı komutu/zamanlanmış komutu/planlı komutu/zamanlayıcıyı/zamanlayıcımı/sayacı/alarmı/alarmımı/hatırlatmayı/hatırlatıcıyı/hatırlatmamı";
        const string Off = "iptal et/sil/durdur/kapat/kaldır";
        static readonly Sentences talk = new Sentences()
            .Add("left", "(" + Mine + ") (ne kadar/kaç dakika/ne kadar süre/kaç saniye/kaç saat) (kaldı/var); (" + Mine + ") ne zaman (bitiyor/bitecek/çalacak); (" + Many + ") (/neler/ne/hangileri); (" + These + ") (göster/listele/söyle/say); neleri yapacaksın; neler planlı; (show/list/show me/what are) (my/the) scheduled commands; (what's/what is/what have you got/what do you have) (planned/scheduled) (for me/); (my/) scheduled commands; (hangi/kaç) (zamanlayıcı/hatırlatma/hatırlatıcı/alarm) var; hangi (zamanlayıcılar/hatırlatmalar/alarmlar) (var/kurulu); (kurulu/) (zamanlayıcı/alarm/hatırlatma/hatırlatıcı) var mı; neyi hatırlatacaksın; neleri hatırlatacaksın; " +
                "how (much time/long) (is/) left on (the/my) (timer/alarm); how much time does the timer have; (show/list/show me/tell me) (my/the/all my/all) (timers/reminders/alarms); what (timers/reminders/alarms) (do i have/have i got/have i set/are set/are there/are on/are running); (do i have/have i got/are there) any (timers/reminders/alarms) (set/running/); (what did i ask you/what do you have/what have you got) to remind me (of/about/); what (are you/will you) (going to/) remind me (of/about); (check/see) (my/the) (timers/reminders/alarms); what are my (timers/reminders/alarms); my (timers/reminders/alarms); when does the (timer/alarm) (end/ring/go off)")
            .Add("left?", "ne kadar (süre/zaman/) kaldı; kaç dakika kaldı; kaç dakikam kaldı; how much time (is/do i have/have i got/) left; how long (is/do i have/have i got/) left; how (much longer/many minutes left/many minutes are left/long to go); time left")
            .Add("cancel", "(" + One + ") (" + Off + "); (cancel/stop/delete/remove/turn off/clear) (the/my/) (timer/reminder/alarm/scheduled command); (cancel/stop/delete/remove) that (timer/reminder/alarm); turn (the/my/that) (timer/reminder/alarm) off")
            .Add("cancel all", "(bütün/tüm/) (" + These + ") (" + Off + "); bütün zamanlayıcı ve hatırlatmaları (" + Off + "); (cancel/stop/delete/remove/clear) (all/all the/all my/my/the) (timers/reminders/alarms/scheduled commands)")
            .Add("cancel?", "iptal et; iptal; bunu iptal et; vazgeç; vazgeçtim; cancel; cancel (it/that); never mind; nevermind").Add("cancel all?", "(hepsini/tümünü) (iptal et/sil); (cancel/delete) (all/all of them/them all)")
            .Add("snooze", "ertele; (bunu/alarmı/hatırlatmayı) ertele; biraz ertele; biraz sonra tekrar hatırlat; (sonra/tekrar) hatırlat; snooze; snooze (it/this/that/the alarm/the reminder); (remind/tell) me (again/later/again later/a bit later/again in a bit)");
        static readonly HashSet<string> nouns = Phrases.Set("zamanlayici zamanlayicisi zamanlayiciyi sayac sayaci timer alarm alarmi countdown pomodoro"), reminderNouns = Phrases.Set("hatirlatma hatirlatmasi hatirlatici hatirlaticisi"), makes = Phrases.Set("kur baslat ayarla ac koy olustur ekle"), asks = Phrases.Set("ne kim kime nerede nasil kac hangi neden niye mi mu midir musun misin what who where why how which");

        internal IntentResult Resolve(List<Word> l, string source, IntentContext context)
        {
            if (l.Count > 40) return null; l = Turned(l, context.Now); var answer = Answered(l, source, context); if (answer != null) return answer; string what = talk.Find(l); long clock = Clock();
            bool any, shown, talked, ringing; lock (gate) { any = items.Count > 0; shown = clock - listedAt <= ListMs && listed.Count > 0; talked = clock - talkedAt <= TalkMs; ringing = rang != null && clock - rangAt <= 5 * 60000; }
            switch (what)
            {
                case "left": return Helpers.Do(delegate { return List(null); }, true); case "left?": return any ? Helpers.Do(delegate { return List(null); }, true) : null;
                case "cancel": { string kind = null; foreach (var w in l) if (!w.Quoted) kind = w.Plain.StartsWith("alarm", StringComparison.Ordinal) ? "alarm" : w.Plain.StartsWith("hatirlat", StringComparison.Ordinal) || w.Plain == "reminder" ? "reminder" : w.Plain.StartsWith("zamanlayici", StringComparison.Ordinal) || w.Plain == "sayaci" || w.Plain == "timer" ? "timer" : w.Plain.StartsWith("komut", StringComparison.Ordinal) || w.Plain == "command" ? "command" : kind; return Helpers.Do(delegate { return CancelOne(Only(kind)); }, true); } case "cancel all": bool commands = l.Exists(delegate(Word w) { return w.Plain.StartsWith("komut", StringComparison.Ordinal) || w.Plain == "commands" || w.Plain.StartsWith("isleri", StringComparison.Ordinal); }); return Helpers.Do(delegate { return CancelAll(commands); }, true); case "cancel all?": return shown ? Helpers.Do(delegate { return CancelAll(); }, true) : null;
                case "cancel?": return any && talked || shown ? Helpers.Do(delegate { int last; lock (gate) last = !shown && items.Exists(delegate(TimerItem i) { return i.Id == added; }) ? added : 0; return last > 0 ? Gone(last) : CancelOne(null); }, l.Count > 1) : null; case "snooze": return ringing ? Helpers.Do(delegate { return Snooze(300); }, true) : null;
            }
            var p = Verbs.Plain(l); string v = p[p.Count - 1].Quoted ? "" : p[p.Count - 1].Plain, first = p[0].Quoted ? "" : p[0].Plain; bool off = v == "sil" || v == "durdur" || v == "kaldir" || v == "kapat" || v == "et" && p.Count > 1 && p[p.Count - 2].Plain == "iptal", offEn = first == "cancel" || first == "delete" || first == "stop" || first == "remove";
            if (off || offEn) return CancelWords(p, off, v == "et" ? 2 : 1, shown, any, context.Now) ?? Planned(Later(l, source, context));
            if (ringing && v == "daha" && p.Count > 2) { var t = TimeWords.Read(p.GetRange(0, p.Count - 1), context.Now, false); if (t.In != null && !t.Wrong && t.Left.Count == 0) return Helpers.Do(delegate { return Snooze((long)t.In.Value.TotalSeconds); }, true); }       // "5 dakika daha"
            if (ringing && first != "" && (first == "snooze" || p.Exists(delegate(Word w) { return !w.Quoted && w.Plain == "more"; })))          // "snooze for 10 minutes", "give me 5 more minutes"
            {
                var time = p.FindAll(delegate(Word w) { return w.Quoted || !Is(w.Plain, "snooze it this that the alarm reminder more another give me for"); }); var t = time.Count == 0 || p.Count > 8 ? null : TimeWords.Read(time, context.Now, false); if (t != null && t.In != null && !t.Wrong && t.Left.Count == 0) return Helpers.Do(delegate { return Snooze((long)t.In.Value.TotalSeconds); }, true); if (first == "snooze") return null;
            }
            if (ringing && v == "ertele") { var t = TimeWords.Read(p.GetRange(0, p.Count - 1), context.Now, false); return t.In == null || t.Wrong || t.Left.Count > 0 ? null : Helpers.Do(delegate { return Snooze((long)t.In.Value.TotalSeconds); }, true); }
            var s = English(p, source, context) ?? Turkish(p, v, source, context) ?? Later(l, source, context); if (s == null) return null; if (s.Errand != null) return Planned(s);
            if (s.Asks) return new IntentResult { Complete = s.Complete, Act = delegate { lock (gate) { question = source; questionAt = Clock(); } return Helpers.Say(s.Reply, true); } }; if (s.Reply != null) return Helpers.Say(s.Reply, s.Complete);
            return Helpers.Do(delegate { return Add(s.Kind, s.Text, s.Seconds, s.At, s.Repeat); }, s.Complete);
        }

        // ---- setting -------------------------------------------------------------------------------------------------
        int added;                                                    // what was set last: "vazgeçtim" takes that back
        string question; long questionAt = long.MinValue / 2;          // the sentence that lacked its time; the user was asked for it
        /// <summary>"Akşam 8'de", "10 dakika", "8": the answer to "Ne zaman hatırlatayım?", for a minute. null: these words are something else.</summary>
        IntentResult Answered(List<Word> l, string source, IntentContext context)
        {
            string asked; lock (gate) asked = question != null && Clock() - questionAt <= ListMs ? question : null; if (asked == null || l.Count == 0 || l.Count > 8 || Polite.Quotes(l)) return null;
            string first = l[0].Plain, time = source.Substring(l[0].Start, l[l.Count - 1].TextEnd - l[0].Start); bool english = English(Word.Read(asked), asked, context) != null || IsEnglish(Word.Read(asked));
            // "How long?" - "10": minutes, not ten o'clock.
            int only; if (l.Count == 1 && Run.Amount(l[0], out only) && only > 0 && only < 1000 && Word.Read(asked).Exists(delegate(Word w) { return w.Plain == "timer" || w.Plain.StartsWith("zamanlayici", StringComparison.Ordinal); })) time = only.ToString(CultureInfo.InvariantCulture) + (english ? " minutes" : " dakika");
            foreach (var form in english ? new[] { time, "in " + time, "at " + time } : new[] { time, time + " sonra", "saat " + time, time + "'da" })
            {
                var t = TimeWords.Read(Word.Read(form), context.Now, false); if (t.Wrong || !t.Any || t.Left.Count > 0) continue;
                string all = english ? asked + " " + form : form + " " + asked; var p = Verbs.Plain(Turned(Polite.Strip(Word.Read(all)), context.Now)); string v = p[p.Count - 1].Quoted ? "" : p[p.Count - 1].Plain;
                var s = English(p, all, context) ?? Turkish(p, v, all, context) ?? Later(p, all, context); if (s != null && s.Errand != null) return Planned(s); if (s != null && s.Reply == null && s.Text.IndexOf(source.Substring(l[l.Count - 1].Start, l[l.Count - 1].TextEnd - l[l.Count - 1].Start), StringComparison.Ordinal) != 0 && (t.At == null || s.At != null && s.At.Value.TimeOfDay == t.At.Value.TimeOfDay || s.Kind == "alarm")) return Helpers.Do(delegate { return Add(s.Kind, s.Text, s.Seconds, s.At, s.Repeat); }, true);
            }
            return null;
        }

        /// <summary>Other ways to say "hatırlat" and "uyandır": "çöpü atmayı unutturma", "... hatırlat bana", "sabah 6'da kaldır beni", "11'de yatmamı söyle".</summary>
        static List<Word> Turned(List<Word> l, DateTime now)
        {
            int n = l.Count; if (n < 2 || l[n - 1].Quoted) return l; string last = l[n - 1].Plain, v; bool me = last == "bana" || last == "beni"; var o = me ? l.GetRange(0, n - 1) : l; Word w = o[o.Count - 1]; if (w.Quoted) return l;
            if (Is(w.Plain, "unutturma unutturmayin unutturmasana")) { if (o.Count < 2) return l; o = o.GetRange(0, o.Count - 1); o.Add(Word.As(w, "hatirlat")); return o; }
            if (Verbs.End(o, out v) == 0) return l; var p = Verbs.Plain(o); if (me && Is(v, "hatirlat uyar uyandir") && p.Count > 1) return p;
            bool wake = v == "kaldir" && l.Exists(delegate(Word x) { return !x.Quoted && x.Plain == "beni"; }), tell = v == "soyle" && p.Count > 2 && !p[p.Count - 2].Quoted && (p[p.Count - 2].Plain.EndsWith("mami", StringComparison.Ordinal) || p[p.Count - 2].Plain.EndsWith("memi", StringComparison.Ordinal)); if (!wake && !tell) return l;
            w = p[p.Count - 1]; p.RemoveAt(p.Count - 1); if (!TimeWords.Read(p, now, wake).Any) return l; p.Add(Word.As(w, wake ? "uyandir" : "hatirlat")); return p;
        }

        /// <summary>What a sentence wants to set. Reply: a time is missing or over; nothing is set then. Asks: Reply is a question for the time.</summary>
        sealed class Setting { public Errand Errand; public string Kind, Text, Repeat, Reply; public long Seconds; public DateTime? At; public bool Complete, Asks; }
        static Setting Ask(string text) { return new Setting { Reply = text, Asks = true }; }
        static Setting Hint(string text, bool complete) { return new Setting { Reply = text, Complete = complete }; }

        /// <summary>The same as a step of a plan, for "Chrome'u aç ve 25 dakikalık zamanlayıcı kur"; null when it sets nothing.</summary>
        internal string Step(List<Word> l, string source, IntentContext context)
        {
            var p = Verbs.Plain(Turned(Polite.Strip(l), context.Now)); string v = p.Count == 0 || p[p.Count - 1].Quoted ? "" : p[p.Count - 1].Plain; var s = p.Count == 0 || p.Count > 40 ? null : English(p, source, context) ?? Turkish(p, v, source, context); if (s == null || s.Reply != null || (s.Text ?? "").IndexOfAny(new[] { '\n', '\r', '|' }) >= 0) return null;
            return "remind: " + (s.At == null ? (s.Repeat == "every" ? "every " : "") + s.Seconds + " seconds" : s.At.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + (s.Repeat == "" ? "" : " " + s.Repeat)) + (string.IsNullOrEmpty(s.Text) ? "" : " | " + s.Text);
        }
        static readonly System.Text.RegularExpressions.Regex stamp = new System.Text.RegularExpressions.Regex(@"^(\d{4}-\d\d-\d\d) (\d\d:\d\d)(?: (day|workday|weekend|week))?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        /// <summary>Carries out the step "remind: 10 minutes | text" or "remind: 2026-03-04 09:00 | text". Returns the message for the user.</summary>
        public string Remind(string step)
        {
            int bar = step.IndexOf('|'); string time = (bar < 0 ? step : step.Substring(0, bar)).Trim(), text = bar < 0 ? "" : step.Substring(bar + 1).Trim(); if (text.Length > 200) throw new PlanException("the text of a reminder has at most 200 letters");
            var m = stamp.Match(time); DateTime d, now = Local(utcNow());
            if (m.Success && DateTime.TryParseExact(m.Groups[1].Value + " " + m.Groups[2].Value, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) { if (d <= now) throw new PlanException("that time is over; it is " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)); return Add(text == "" ? "alarm" : "reminder", text, 0, d, m.Groups[3].Value); }
            var words = Word.Read(time); var t = words == null || words.Count == 0 ? null : TimeWords.Read(words, now, false); if (t == null || t.Wrong || !t.Any || t.Left.Count > 0) throw new PlanException("remind needs a length such as '10 minutes' or a time such as '" + now.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + " 09:00', then '| text'");
            return Add(t.In != null && text == "" ? "timer" : text == "" ? "alarm" : "reminder", text, t.In == null ? 0 : (long)t.In.Value.TotalSeconds, t.At, t.Repeat);
        }

        Setting Turkish(List<Word> p, string v, string source, IntentContext context)
        {
            int n = p.Count; if (n > 0 && !p[0].Quoted && p[0].Plain == "hatirlat" && v != "hatirlat" && n > 2 && (p[0].Colon || p[1].Plain == "bana" || p[1].Plain == "beni")) { var turned = p.GetRange(1, n - 1); turned.Add(p[0]); p = turned; v = "hatirlat"; }       // "hatırlat: yarın 9'da toplantı"
            // "makarna için 10 dakikalık zamanlayıcı kur", "zamanlayıcı kur 10 dakika", "yarın 7'ye alarm kur", "10 dakikalık zamanlayıcı"
            int noun = -1; for (int i = 0; i < n; i++) if (!p[i].Quoted && (nouns.Contains(p[i].Plain) || reminderNouns.Contains(p[i].Plain) || p[i].Plain == "geri" && i + 1 < n && p[i + 1].Plain == "sayim")) noun = i;
            if (noun >= 0)
            {
                bool alarm = p[noun].Plain.StartsWith("alarm", StringComparison.Ordinal), reminder = reminderNouns.Contains(p[noun].Plain); var rest = new List<Word>(p); int len = p[noun].Plain == "geri" ? 2 : 1; bool made = false; rest.RemoveRange(noun, len);
                if (noun < rest.Count && !rest[noun].Quoted) { string w = rest[noun].Plain; if (makes.Contains(w)) { rest.RemoveAt(noun); made = true; } }
                if (!made && rest.Count > 0 && !rest[rest.Count - 1].Quoted && (rest[rest.Count - 1].Plain == "kur" || rest[rest.Count - 1].Plain == "ayarla")) { rest.RemoveAt(rest.Count - 1); made = true; }          // "alarmı 7'ye kur"
                if (!made && noun != n - len) return null; var t = TimeWords.Read(rest, context.Now, alarm); if (t.Wrong) return alarm || reminder || made ? Bad(t, rest) : null; if (!t.Any && !t.Unclear) { if (!made || t.Left.Count > 0) return null; return Ask(alarm ? Settings.L("Saat kaça kurayım? “Yarın 7'ye” gibi söyleyebilirsin.", "For what time? For example: “set an alarm for 7”.") : reminder ? Settings.L("Ne zaman hatırlatayım? “Yarım saat sonra” ya da “akşam 8'de” diyebilirsin.", "When shall I remind you? Say “in half an hour” or “at 8 pm”.") : Settings.L("Ne kadar süre? “10 dakika” gibi söyleyebilirsin.", "How long? For example: “set a timer for 10 minutes”.")); }
                if (t.Unclear) return Bad(t, rest); string text = Label(t.Left, source); if (text == null || !made && t.Left.Count > 0) return null; string kind = t.In != null && !reminder ? "timer" : alarm ? "alarm" : "reminder"; return Set(kind, text, t);
            }
            if ((v == "kur" || v == "tut" || v == "say") && n > 1) { var t = TimeWords.Read(p.GetRange(0, n - 1), context.Now, false); if (t.In != null && !t.Wrong && (t.Left.Count == 0 || t.Left[t.Left.Count - 1].Plain == "icin")) { string label = Label(t.Left, source); return label == null ? null : Set("timer", label, t); } return null; }
            bool wake = v == "uyandir"; int verb = v == "hatirlat" || v == "uyar" || wake ? 1 : v == "ver" && n > 1 && p[n - 2].Plain == "haber" ? 2 : 0; if (verb == 0) return null;
            var body = p.GetRange(0, n - verb); body.RemoveAll(delegate(Word w) { return !w.Quoted && (w.Plain == "bana" || w.Plain == "beni" || w.Plain == "lutfen"); }); foreach (var w in body) if (!w.Quoted && asks.Contains(w.Plain)) return null;
            for (int i = 0; i + 1 < body.Count; i++) if (!body[i].Quoted && Phrases.Imperative.ContainsKey(body[i].Plain) && (body[i].Break || Phrases.Joiners.Contains(body[i + 1].Plain))) return null;        // "sesi kapat ve ...": two commands
            var r = TimeWords.Read(body, context.Now, wake); if (r.Wrong) return Bad(r, body);
            if (!r.Any) { if (v == "uyar" || v == "ver" || !r.Unclear && body.Count == 0 && !wake) return null; return r.Unclear ? Bad(r, body) : Ask(wake ? Settings.L("Kaçta uyandırayım? “Yarın 7'de” gibi söyleyebilirsin.", "At what time? For example: “at 7”.") : Settings.L("Ne zaman hatırlatayım? “Yarım saat sonra” ya da “akşam 8'de” diyebilirsin.", "When shall I remind you? Say “in half an hour” or “at 8 pm”.")); }
            if (r.In != null && !r.Later || r.Loose && !wake) return null; if (wake && r.Left.Count > 0) return null;
            if (r.Left.Count == 1 && !r.Left[0].Quoted && Is(r.Left[0].Plain, "tekrar yeniden yine")) { TimerItem last; lock (gate) last = rang != null && Clock() - rangAt < 600000 ? rang : null; return last == null ? null : Set("reminder", Name(last), r); }          // "10 dakika sonra tekrar hatırlat"
            if (r.Left.Count == 1 && !r.Left[0].Quoted && Is(r.Left[0].Plain, "bunu sunu onu bu bunlari")) return Hint(Settings.L("Neyi hatırlatayım? Örneğin: “yarın 9'da faturayı ödememi hatırlat”.", "Remind you of what? For example: “remind me tomorrow at 9 to pay the bill”."), false);
            return Set(wake ? "alarm" : "reminder", wake ? "" : Task(r.Left, source), r);
        }
        static Setting Set(string kind, string text, TimeWords t)
        {
            if (text != null && text.Length > 200) return null; if (Settings.Current.Language == "de") text = German.Title(text); if (t.Repeat == "every") kind = "reminder"; long s = t.In == null ? 0 : (long)Math.Round(t.In.Value.TotalSeconds); return new Setting { Kind = kind, Text = text, Seconds = s, At = t.At, Repeat = t.Repeat, Complete = true };
        }
        static Setting Bad(TimeWords t, List<Word> words)
        {
            foreach (var w in words) if (!w.Quoted && (w.Plain == "dun" || w.Plain == "gecen" || w.Plain == "yesterday")) return null;
            if (t.Unclear) return Ask(Settings.L("Saat kaçta? “15'te” gibi söyleyebilirsin.", "At what time? For example: “at 3 pm”."));
            if (t.Over) return Hint(Settings.L("Bugün o saat geçti. Yarın için söyleyebilirsin.", "That time is over today. You can say it for tomorrow."), false); return null;
        }

        Setting English(List<Word> p, string source, IntentContext context)
        {
            string all = " " + Polite.Join(p) + " "; int n = p.Count, start; bool wake = all.Contains(" wake me up ") || all.Contains(" wake me ");
            int noun = -1; for (int i = 0; i < n; i++) if (!p[i].Quoted && (p[i].Plain == "timer" || p[i].Plain == "alarm" || p[i].Plain == "countdown" || p[i].Plain == "reminder")) noun = i;
            string first = p[0].Quoted ? "" : p[0].Plain; bool make = first == "set" || first == "start" || first == "create" || first == "make" || first == "add" || first == "put";
            if (noun >= 0 && (make || first == "timer" || first == "alarm" || first == "a" || noun == n - 1 && noun > 0 || noun == 1 && char.IsLetter(p[0].Plain[0]) && !makes.Contains(p[n - 1].Plain)))
            {
                if (first == "add" && noun > 1 && (Is(p[noun - 1].Plain, "to") || noun > 2 && Is(p[noun - 2].Plain, "to") && Is(p[noun - 1].Plain, "the my this that"))) return null;          // "add 5 minutes to the timer" is no new one
                bool alarm = p[noun].Plain == "alarm", reminder = p[noun].Plain == "reminder"; var rest = p.GetRange(make ? 1 : 0, n - (make ? 1 : 0)); var t = TimeWords.Read(rest, context.Now, alarm); if (make && !t.Wrong && !t.Any && rest.TrueForAll(delegate(Word w) { return !w.Quoted && Is(w.Plain, "a an the new another me timer alarm reminder"); })) return Ask(alarm ? Settings.L("Saat kaça kurayım? “Yarın 7'ye” gibi söyleyebilirsin.", "For what time? For example: “at 7”.") : reminder ? Settings.L("Ne zaman, neyi hatırlatayım?", "What shall I remind you of, and when?") : Settings.L("Ne kadar süre? “10 dakika” gibi söyleyebilirsin.", "How long? For example: “10 minutes”.")); if (t.Wrong || !t.Any) return null;
                var left = new List<Word>(); foreach (var w in t.Left) if (w.Quoted || !Is(w.Plain, "a an the new another give me my for at of to on in called named up timer alarm countdown reminder on off")) left.Add(w); foreach (var w in left) if (!w.Quoted && !reminder && (Verb(w.Plain) || asks.Contains(w.Plain))) return null; if (left.Count > (reminder ? 12 : 3) || !make && left.Count > 1) return null;
                return Set(t.In != null && !reminder ? "timer" : alarm ? "alarm" : "reminder", Words(left, source), t);
            }
            start = -1; for (int i = 0; i + 1 < n; i++) if (!p[i].Quoted && (p[i].Plain == "remind" || p[i].Plain == "wake") && p[i + 1].Plain == "me") { start = i; break; } if (start < 0 || start > 8) return null; for (int i = 0; i < start; i++) if (!p[i].Quoted && Phrases.Joiners.Contains(p[i].Plain)) return null;       // "open Chrome and remind me ...": two commands
            var body = p.GetRange(0, start); int skip = start + 2; if (wake && skip < n && p[skip].Plain == "up") skip++; body.AddRange(p.GetRange(skip, n - skip)); if (body.Count == 0) return Hint(Settings.L("Ne zaman, neyi hatırlatayım?", "What shall I remind you of, and when?"), false);
            var r = TimeWords.Read(body, context.Now, wake); if (r.Wrong) return Bad(r, body); var l = r.Left; if (l.Count > 0 && start > 0 && !r.Any) return null; bool vague = l.Count > 0 && l.Count < 3 && l.TrueForAll(delegate(Word w) { return !w.Quoted && Is(w.Plain, "about of this that it these those"); }) && l.Exists(delegate(Word w) { return !Is(w.Plain, "about of"); });
            while (l.Count > 0 && !l[0].Quoted && Is(l[0].Plain, "to about that of for please at uh um er erm")) l.RemoveAt(0); while (l.Count > 0 && !l[l.Count - 1].Quoted && Is(l[l.Count - 1].Plain, "at in please on")) l.RemoveAt(l.Count - 1);
            if (vague) return Hint(Settings.L("Neyi hatırlatayım? Örneğin: “yarın 9'da faturayı ödememi hatırlat”.", "Remind you of what? For example: “remind me tomorrow at 9 to pay the bill”."), false); if (!r.Any) return r.Unclear ? Bad(r, body) : wake || l.Count > 0 && asks.Contains(l[0].Plain) ? null : Ask(Settings.L("Ne zaman hatırlatayım? “Yarım saat sonra” ya da “akşam 8'de” diyebilirsin.", "When shall I remind you? Say “in half an hour” or “at 8 pm”."));
            if (wake && l.Count > 0 || r.In != null && !r.Later) return null; if (l.Count == 1 && !l[0].Quoted && l[0].Plain == "again") { TimerItem last; lock (gate) last = rang != null && Clock() - rangAt < 600000 ? rang : null; return last == null ? null : Set("reminder", Name(last), r); } var s = Set(wake ? "alarm" : "reminder", wake ? "" : Words(l, source), r); if (s != null) s.Complete = false; return s;
        }
        static bool Is(string w, string list) { return (" " + list + " ").IndexOf(" " + w + " ", StringComparison.Ordinal) >= 0; }
        static bool Verb(string w) { return Phrases.CommandWords.Contains(w) || Phrases.TurkishVerbs.Contains(w); }

        /// <summary>The words as they were said, joined where a time was taken out.</summary>
        static string Words(List<Word> l, string source)
        {
            var b = new StringBuilder(); for (int i = 0; i < l.Count; i++) { if (b.Length > 0) b.Append(' '); bool more = i + 1 < l.Count && l[i + 1].Start - l[i].End <= 2; b.Append(source.Substring(l[i].Start, (more ? l[i].End : l[i].TextEnd) - l[i].Start)); }
            return b.ToString().Trim(' ', ',', ';', ':', '-');
        }
        /// <summary>"makarna için" -> makarna. null: words that no label has.</summary>
        static string Label(List<Word> left, string source)
        {
            var l = new List<Word>(); foreach (var w in left) if (w.Quoted || !Is(w.Plain, "icin bir yeni bana diye adli isimli")) l.Add(w); if (l.Count > 5) return null; foreach (var w in l) if (!w.Quoted && (Verb(w.Plain) || asks.Contains(w.Plain) || w.Plain == "ve")) return null; return Words(l, source);
        }
        static readonly HashSet<string> things = Phrases.Set("elmayi dolmayi sarmayi kiymayi dondurmayi sinemayi kremayi firmayi temayi malzemeyi mahkemeyi kelimeyi cesmeyi odemeyi yakamayi");
        /// <summary>"çayı kapatmamı" -> "çayı kapat", "annemi aramayı" -> "annemi ara". Other words stay as they were said.</summary>
        internal static string Task(List<Word> l, string source)
        {
            while (l.Count > 0 && !l[l.Count - 1].Quoted && (l[l.Count - 1].Plain == "diye" || l[l.Count - 1].Plain == "icin")) l.RemoveAt(l.Count - 1); while (l.Count > 0 && !l[0].Quoted && l[0].Plain == "ki") l.RemoveAt(0); string t = Words(l, source); if (l.Count == 0 || l[l.Count - 1].Quoted) return t;
            string n = l[l.Count - 1].Plain; bool must = (n == "gerektigini" || n == "lazim" || n == "gerek") && l.Count > 1; if (must) { t = t.Substring(0, t.LastIndexOf(' ')).TrimEnd(); n = l[l.Count - 2].Plain; }
            foreach (var e in must ? new[] { "mam", "mem" } : new[] { "mami", "memi", "mayi", "meyi", "mamizi", "memizi" }) if (n.EndsWith(e, StringComparison.Ordinal) && n.Length > e.Length + 1 && t.Length > e.Length && !things.Contains(n)) { return t.Substring(0, t.Length - e.Length); }
            if (must) return t + " " + source.Substring(l[l.Count - 1].Start, l[l.Count - 1].TextEnd - l[l.Count - 1].Start); if (n == "oldugunu" && l.Count > 1) return t.Substring(0, t.LastIndexOf(' ') + 1) + "var"; return Thing(t, l[l.Count - 1]);
        }
        static readonly HashSet<string> withY = Phrases.Set("olay saray cay koy alay boy ray uzay pay deney yuzey birey huy oy yay bey tuy sey halay kovboy tramvay konvoy personel");
        static readonly HashSet<string> whole_ = Phrases.Set("toplanti kahvalti parti taksi yazi gezi dizi kutu kapi tatli kredi sarki turku kuzu");        // end like that by themselves
        static readonly HashSet<string> endsInN = Phrases.Set("firini altini kadini benzini vitrini yayini gelini sabunu koyunu kanunu vitamini aspirini insulini penisilini antibiyotini magazini yangini tahini burunu butunu boyunu bobini limuzini margarini zeytini patlicani");
        /// <summary>"toplantıyı" -> "toplantı", "raporu" -> "rapor", "randevusunu" -> "randevusu", so that the message reads like a title. Doubtful words stay.</summary>
        static string Thing(string t, Word w)
        {
            string p = w.Plain; int n = p.Length; if (w.Ending != "" && Phrases.IsCase(w.Ending)) { int a = t.LastIndexOfAny(new[] { '\'', '’' }); return a > 0 ? t.Substring(0, a) : t; } if (n < 4 || w.Ending != "" || t.Length < n || p[n - 1] != 'i' && p[n - 1] != 'u' || p == "bunu" || p == "sunu" || char.IsUpper(t[t.Length - n])) return t; char b = p[n - 2], c = p[n - 3];
            if (b == 'y' && "aeiou".IndexOf(c) >= 0) return withY.Contains(p.Substring(0, n - 1)) ? t.Substring(0, t.Length - 1) : n > 4 ? t.Substring(0, t.Length - 2) : t; if (whole_.Contains(p)) return t; if (endsInN.Contains(p)) return t.Substring(0, t.Length - 1); if (b == 'n' && (c == 'i' || c == 'u') && n > 5) return t.Substring(0, t.Length - 2); return "aeiougbcdn".IndexOf(b) >= 0 && t[t.Length - 2] != 'ç' ? t : t.Substring(0, t.Length - 1);
        }

        // ---- asking and cancelling -----------------------------------------------------------------------------------
        string List(string title)
        {
            lock (gate)
            {
                var l = Sorted(); talkedAt = Clock(); listed = l.ConvertAll(delegate(TimerItem i) { return i.Id; }); listedAt = l.Count > 1 ? Clock() : long.MinValue / 2; if (l.Count == 0) return Settings.L("Kurulu zamanlayıcı veya hatırlatma yok.", "No timers or reminders are set."); if (l.Count == 1) return (title == null ? "" : title + "\n") + Upper(Line(l[0]));
                var b = new StringBuilder(title ?? Settings.L("Kurulu olanlar:", "These are set:")); for (int i = 0; i < l.Count && i < 9; i++) b.Append('\n').Append(i + 1).Append(". ").Append(Line(l[i])); if (l.Count > 9) b.Append(Settings.L("\nve " + (l.Count - 9) + " tane daha", "\nand " + (l.Count - 9) + " more")); return b.ToString();
            }
        }
        static string Upper(string s) { return s.Length == 0 ? s : s.Substring(0, 1).ToUpper(Settings.Culture) + s.Substring(1); }
        /// <summary>"Alarmı iptal et": the only alarm, also when there are other things. null: the kind does not decide it.</summary>
        Predicate<TimerItem> Only(string kind) { lock (gate) return items.FindAll(delegate(TimerItem i) { return i.Kind == kind; }).Count == 1 ? delegate(TimerItem i) { return i.Kind == kind; } : (Predicate<TimerItem>)null; }
        /// <summary>commands: null all of them, else only the commands for later, or only what reminds. "Bütün hatırlatmaları sil" must not take "her sabah 9'da Chrome'u aç" along.</summary>
        string CancelAll(bool? commands = null) { List<TimerItem> gone; lock (gate) { gone = items.FindAll(delegate(TimerItem i) { return commands == null || (i.Kind == "command") == commands; }); items.RemoveAll(delegate(TimerItem i) { return gone.Contains(i); }); listed.Clear(); if (gone.Count > 0) Keep(); Monitor.PulseAll(gate); } if (gone.Count == 0) return Settings.L("Zaten kurulu bir şey yok.", "There is nothing set."); Undoable(gone); return Settings.L(gone.Count + " tanesi iptal edildi.", gone.Count + " cancelled."); }
        /// <summary>fits: which of them; null: the only one, else the user has to say which.</summary>
        string CancelOne(Predicate<TimerItem> fits)
        {
            List<TimerItem> l; TimerItem last = null; lock (gate) { l = Sorted(); if (fits != null) l = l.FindAll(fits); if (rang != null && Clock() - rangAt < 300000) last = rang; }
            if (l.Count == 0) return last != null ? Settings.L("O zaten çaldı, kurulu başka bir şey yok.", "That one has already rung, nothing else is set.") : Settings.L("Kurulu zamanlayıcı veya hatırlatma yok.", "No timers or reminders are set.");
            if (l.Count > 1) return List(Settings.L("Hangisi? “İkincisini iptal et” veya “hepsini iptal et” diyebilirsin.", "Which one? You can say “cancel the second one” or “cancel all of them”.")); return Gone(l[0].Id);
        }
        string Gone(int id) { var i = Cancel(id); if (i == null) return Settings.L("O artık kurulu değil.", "That one is not set any more."); Undoable(new List<TimerItem> { i }); return Settings.L("İptal edildi: ", "Cancelled: ") + Name(i); }
        void Undoable(List<TimerItem> gone) { if (Follow != null) Follow.CanUndo(delegate { PutBack(gone); return gone.Count == 1 ? Settings.L("Geri alındı: ", "It is back: ") + Line(gone[0]) : Settings.L("Geri alındı, " + gone.Count + " tanesi yeniden kurulu.", gone.Count + " are set again."); }); }
        string Snooze(long seconds) { TimerItem i; lock (gate) { i = rang; rang = null; } if (i == null) return Settings.L("Ertelenecek bir şey yok.", "There is nothing to snooze."); return Add("reminder", Name(i), seconds, null, ""); }

        IntentResult CancelWords(List<Word> p, bool turkish, int verb, bool shown, bool any, DateTime now)
        {
            var o = turkish ? p.GetRange(0, p.Count - verb) : p.GetRange(1, p.Count - 1); if (o.Count == 0 || o.Count > 8 || Polite.Quotes(o)) return null;
            if (shown) { int k = Ordinal.Of(o); if (k != 0) { int id = 0; lock (gate) if (k <= listed.Count) id = listed[k < 0 ? listed.Count - 1 : k - 1]; return Helpers.Do(delegate { return id == 0 ? List(Settings.L("O kadar yok.", "There are not that many.")) : Gone(id); }, true); } }
            if (!turkish) { int at = o.Count > 0 && Is(o[0].Plain, "the my that") ? 1 : 0; if (o.Count > at + 2 && Is(o[at].Plain, "timer reminder alarm") && Is(o[at + 1].Plain, "to about for at of called on")) { var named = o.GetRange(at + 2, o.Count - at - 2); if (named.Count > 1 && Is(named[0].Plain, "the my")) named.RemoveAt(0); else if (Is(o[at + 1].Plain, "for at on")) named.Insert(0, o[at + 1]); named.Add(o[at]); o = named; } }          // "cancel the reminder to call mom"
            string noun = o[o.Count - 1].Plain, one = " zamanlayiciyi zamanlayicisini sayaci sayacini alarmi alarmini hatirlatmayi hatirlatmasini hatirlaticiyi hatirlaticisini komutunu timer reminder alarm command "; if (one.IndexOf(" " + noun + " ", StringComparison.Ordinal) < 0) return null; o.RemoveAt(o.Count - 1); if (o.Count > 0 && (o[0].Plain == "the" || o[0].Plain == "my")) o.RemoveAt(0); if (o.Count == 0) return null;
            if (!any) return Helpers.Say(Settings.L("Kurulu zamanlayıcı veya hatırlatma yok.", "No timers or reminders are set."), true);
            var t = TimeWords.Read(o, now, noun.StartsWith("alarm", StringComparison.Ordinal)); if (t.Wrong) return null; if (t.In != null && t.Left.Count == 0) { long s = (long)t.In.Value.TotalSeconds; return Known(delegate(TimerItem i) { return i.Seconds == s; }); } if (t.At != null && t.Left.Count == 0) { TimeSpan of = t.At.Value.TimeOfDay, other = of.Hours < 12 ? of.Add(TimeSpan.FromHours(12)) : of.Subtract(TimeSpan.FromHours(12)); return Known(delegate(TimerItem i) { TimeSpan w = i.Wall == null ? TimeSpan.Zero : ReadWall(i.Wall).TimeOfDay; return i.Wall != null && (w == of || w == other); }); }          // "the alarm for 7"
            string said = TextTools.Compact(Polite.Join(o)); if (said.Length < 2) return null; return Known(delegate(TimerItem i) { string c = TextTools.Compact(i.Text); return c.Length > 0 && (c.IndexOf(said, StringComparison.Ordinal) >= 0 || said.IndexOf(c, StringComparison.Ordinal) >= 0); });
        }
        IntentResult Known(Predicate<TimerItem> fits) { return Helpers.Do(delegate { lock (gate) if (!items.Exists(fits)) return List(Settings.L("Öyle bir tane yok.", "There isn't one like that.")); return CancelOne(fits); }, true); }
    }
}
