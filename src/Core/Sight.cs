// What everything that looks at the screen has in common: names, words in a picture, and patience with programs that do not answer.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Rect = System.Windows.Rect;

namespace Suzul
{
    /// <summary>Lets the hands tell the eyes when a plan starts, so windows that appear because of it are followed.</summary>
    public interface IWindowWatch
    {
        void BeginPlan(bool newCommand);
        void EndPlan();
        bool AdoptNewWindow();          // true when Target changed
        void Acted(bool keepList);      // something was just clicked or typed: the screen may be about to change. keepList: the controls known so far may still be used for a moment
    }

    /// <summary>What lies at one point of the target.</summary>
    public interface IPointReader
    {
        UiElement TextAt(System.Windows.Point p);     // words in the picture; null: none
        bool NamelessAt(System.Windows.Point p);      // a button that does not say what it is
    }

    /// <summary>Switches, check boxes and radio buttons of the target with their state.</summary>
    public interface ISwitchReader { List<UiElement> Switches(Func<bool> cancelled); }

    public sealed class OcrWord { public string Text = ""; public string Norm = ""; public Rect Bounds; }

    public sealed class OcrLine { public string Text = ""; public Rect Bounds; public List<OcrWord> Words = new List<OcrWord>(); }

    /// <summary>Runs calls into other programs on their own thread: a program that hangs must not hang Süzül.</summary>
    public static class Patient
    {
        static int stuck;
        /// <summary>False when the call did not finish in time or was cancelled; it then ends on its own in the background. Errors are rethrown.</summary>
        public static bool Run(Action work, int ms, Func<bool> cancelled)
        {
            if (Volatile.Read(ref stuck) >= 8) throw new TimeoutException("The program does not answer");
            Exception error = null; int state = 0;                    // 0 running, 1 finished, 2 given up
            var done = new ManualResetEventSlim(false);
            var t = new Thread(delegate()
            {
                try { work(); } catch (Exception e) { error = e; }
                if (Interlocked.CompareExchange(ref state, 1, 0) == 2) Interlocked.Decrement(ref stuck);
                done.Set();
            });
            t.IsBackground = true; t.Name = "Suzul call"; t.TrySetApartmentState(ApartmentState.MTA); t.Start();
            var sw = Stopwatch.StartNew();
            while (!done.Wait(20))
            {
                if (sw.ElapsedMilliseconds < ms && (cancelled == null || !cancelled())) continue;
                if (Interlocked.CompareExchange(ref state, 2, 0) == 0) { Interlocked.Increment(ref stuck); return false; }
                done.Wait(); break;                                   // it finished at the last moment
            }
            if (error != null) throw new InvalidOperationException(error.Message, error);
            return true;
        }
    }

    /// <summary>How well a name on screen answers what was asked for. Smaller is better.</summary>
    public static class NameMatch
    {
        public const int Exact = 0, Same = 1, Starts = 2, Has = 3, WeakStarts = 4, WeakHas = 5, None = 9;

        public static string Query(string name) { string n = TextTools.Norm(name).TrimEnd(':', '*', ' '); return n.Length > 0 ? n : TextTools.Norm(name); }

        public static int Rank(string shown, string wanted)          // both normalised
        {
            if (shown.Length == 0 || wanted.Length == 0) return None;
            if (shown == wanted || shown.TrimEnd(':', '*', ' ') == wanted) return Exact;
            string cs = TextTools.Compact(shown), cw = TextTools.Compact(wanted);
            if (cs.Length > 0 && cs == cw) return Same;
            int at = shown.IndexOf(wanted, StringComparison.Ordinal);
            if (at < 0) return None;
            bool edge = Boundary(shown, at + wanted.Length);
            if (at == 0) return edge || wanted.Length >= 20 ? Starts : WeakStarts;       // Describe cuts long names, so a long beginning is as good as a word
            for (int i = at; i >= 0; i = i + 1 < shown.Length ? shown.IndexOf(wanted, i + 1, StringComparison.Ordinal) : -1)
                if (Boundary(shown, i) && Boundary(shown, i + wanted.Length)) return Has;
            return wanted.Length > (Han.In(wanted) ? 1 : 2) ? WeakHas : None;                 // 发送 in 立即发送
        }
        static bool Boundary(string s, int i) { return i <= 0 || i >= s.Length || !char.IsLetterOrDigit(s[i]) || !char.IsLetterOrDigit(s[i - 1]); }

        /// <summary>Rank that also knows names whose mail address Claude only saw as "(e-mail)".</summary>
        public static int RankOf(string name, string norm, string wanted)
        {
            int r = Rank(norm, wanted); if (wanted.IndexOf("(e-mail", StringComparison.Ordinal) < 0 || name.IndexOf('@') < 0) return r;
            return Math.Min(r, Math.Min(Rank(TextTools.Norm(Eyes.HideAddresses(name, false)), wanted), Rank(TextTools.Norm(Eyes.HideAddresses(name, true)), wanted)));
        }

        /// <summary>The part of a recognised line that says the wanted words, as an element that can be clicked. Null when it is not there.</summary>
        public static UiElement InText(IEnumerable<OcrLine> lines, string wanted) { bool whole; return InText(lines, wanted, out whole); }
        /// <summary>whole: the line says nothing else, as on a button.</summary>
        public static UiElement InText(IEnumerable<OcrLine> lines, string wanted, out bool whole)
        {
            whole = false; string w = TextTools.Compact(wanted); if (w.Length == 0) return null;
            UiElement best = null; double score = 0;
            foreach (OcrLine line in lines)
            {
                for (int i = 0; i < line.Words.Count; i++)
                {
                    string text = ""; Rect area = Rect.Empty;
                    for (int j = i; j < line.Words.Count && text.Length < w.Length + 4; j++)
                    {
                        text += TextTools.Compact(line.Words[j].Norm); area.Union(line.Words[j].Bounds);
                        double s = 0;
                        if (text == w) s = i == 0 && j == line.Words.Count - 1 ? 3 : 2;                       // a line of its own is probably the button
                        else if (w.Length > 3 && text.StartsWith(w, StringComparison.Ordinal) && j == i) s = 1.2;  // "Kaydet..." read as one word
                        else if (w.Length > 4 && Math.Abs(text.Length - w.Length) <= 1) { double q = TextTools.Similarity(Confusable(text), Confusable(w)); if (q >= 0.84) s = q; }
                        if (s <= score) continue;
                        string shown = Han.Join(string.Join(" ", line.Words.Skip(i).Take(j - i + 1).Select(delegate(OcrWord x) { return x.Text; }).ToArray()));
                        score = s; whole = s >= 3; best = new UiElement { Name = shown, Norm = TextTools.Norm(shown), Kind = "text", Bounds = area };
                    }
                }
            }
            return best;
        }
        // Shapes the recogniser mixes up.
        static string Confusable(string s) { return s.Replace('l', 'i').Replace('1', 'i').Replace('|', 'i').Replace('0', 'o').Replace("rn", "m"); }
    }

    /// <summary>Windows programs that people call by their English and Turkish names.</summary>
    public static class AppNames
    {
        static readonly string[,] Pairs = {
            { "not defteri", "notepad" }, { "hesap makinesi", "calculator" }, { "dosya gezgini", "file explorer" }, { "ayarlar", "settings" }, { "ekran alintisi araci", "snipping tool" },
            { "fotograflar", "photos" }, { "kamera", "camera" }, { "saat", "clock" }, { "takvim", "calendar" }, { "posta", "mail" }, { "gorev yoneticisi", "task manager" },
            { "denetim masasi", "control panel" }, { "ses kaydedici", "sound recorder" }, { "hava durumu", "weather" }, { "yapiskan notlar", "sticky notes" }, { "medya oynatici", "media player" }, { "haritalar", "maps" } };
        /// <summary>The name in the other language, normalised; null when there is none.</summary>
        public static string Other(string norm)
        {
            for (int i = 0; i < Pairs.GetLength(0); i++) { if (Pairs[i, 0] == norm) return Pairs[i, 1]; if (Pairs[i, 1] == norm) return Pairs[i, 0]; }
            return null;
        }
    }

    public enum PlayerState { Playing, Paused, Idle, Unclear }
    /// <summary>Unknown: Windows does not say what plays. Unsure: asked for, not seen. Nothing: no player that could do it. Refused: the player does not take it.</summary>
    public enum PlayerResult { Unknown, Done, Unsure, Nothing, Refused }
}
