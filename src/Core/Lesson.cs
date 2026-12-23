// "Beni izle, öğren": what a job that was shown once looks like afterwards. Every step is one line of the plan language, together with
// where it happened. The hands use that to choose between controls of the same name, and to notice that they are in the wrong window.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    /// <summary>Where a step happened. Pixels are counted from the corner of its window, or of its dialog. Goes to the file, so the names stay.</summary>
    public sealed class LessonPlace
    {
        public string Program;                   // process that has to be in front
        public string Class, Title;
        public bool Dialog, Spot;                // Dialog: the numbers belong to a dialog of the window. Spot: X and Y are known
        public int Width, Height, X, Y;
        public int ToX, ToY;                     // the end of a drag between two names
        public string Kind, Parent;              // button, link, ...; name of what it lies in, such as the row of a list
        public string Near; public int NearX, NearY;     // the nearest control with a name, for a place that has none
        public string Focus;                     // kind of the control with the cursor, for keys and text
        public int Wait;                         // the user waited so long before it, in ms: the program may need that time again
        public string Hand;                      // what the user did here unseen: "password" or "private". He is asked to do it again
    }

    public sealed class LessonStep
    {
        public string Do;                        // one line of the plan language. "@x,y" counts from the corner of the window
        public LessonPlace At;                   // null: it happens in no certain window, such as "open:"
        public bool Ask;                         // the text is asked for every time
        public string Label;                     // name of the text box
        public string File;                      // "open:" for a file on the desktop: its path. It never leaves this PC
        internal string Op { get { int i = Do.IndexOf(':'); return i < 0 ? Do : Do.Substring(0, i); } }
        internal string Arg { get { int i = Do.IndexOf(':'); return i < 0 ? "" : Do.Substring(i + 1).Trim(); } }
        public LessonStep Copy() { return new LessonStep { Do = Do, At = At, Ask = Ask, Label = Label, File = File }; }
    }

    /// <summary>A learned job that is about to run. The hands ask it about the line they are at.</summary>
    public sealed class LessonRun
    {
        public readonly string Name, Plan; public readonly List<LessonStep> Steps;
        public LessonRun(string name, List<LessonStep> steps) { Name = name; Steps = steps; Plan = string.Join("\n", steps.Select(delegate(LessonStep s) { return s.Do; }).ToArray()); }
        /// <summary>line: counted from 1, as the parser does.</summary>
        public LessonPlace PlaceOf(int line) { return line >= 1 && line <= Steps.Count ? Steps[line - 1].At : null; }

        public string FileOf(int line) { return line >= 1 && line <= Steps.Count ? Steps[line - 1].File : null; }

        /// <summary>For Claude, when the job stopped behind "done" steps: what is left of it.</summary>
        public string Rest(int done)
        {
            var b = new StringBuilder("The user taught this job by showing it once. WHAT IS LEFT OF IT, the first line is the one that failed:\n");
            for (int i = Math.Max(0, done); i < Steps.Count; i++)
            {
                LessonStep s = Steps[i]; string line = s.File == null ? Selection.Hide(s.Do) : "open: (a file on the user's desktop, only Süzül knows which)"; bool place = s.Arg.StartsWith("@", StringComparison.Ordinal);
                if (place) line = s.Op + ": (a place without a name" + (s.At != null && s.At.Width > 0 && s.At.Spot ? ", " + 100 * s.At.X / s.At.Width + "% from the left and " + 100 * s.At.Y / Math.Max(1, s.At.Height) + "% from the top of the window" : "") + (s.At != null && s.At.Near != null ? ", near '" + s.At.Near + "'" : "") + "; look first)";
                b.Append("  ").Append(line).Append(s.At != null && s.At.Program != null ? "   # in " + s.At.Program : "").Append('\n');
            }
            return b.ToString();
        }

        /// <summary>Why it stopped, for the user.</summary>
        public string Why(PlanResult r)
        {
            int at = Math.Min(r.Done.Count, Steps.Count - 1); string e = r.Error ?? "", why;
            if (Has(e, "belongs to")) why = Settings.L("Başka bir pencere öndeydi.", "Another window was in front.");
            else if (Has(e, "was not found") || Has(e, "is not open") || Has(e, "disappeared") || Has(e, "is gone")) why = Settings.L("Aradığım şeyi bulamadım.", "I could not find it.");
            else if (Has(e, "looks different") || Has(e, "there are several") || Has(e, "something else")) why = Settings.L("Pencere öğrendiğim gibi değil, rastgele basmadım.", "The window is not as I learned it, so I did not click blindly.");
            else if (Has(e, "covered")) why = Settings.L("Üstünü başka bir şey kapatıyor.", "Something covers it.");
            else if (Has(e, "using the mouse")) why = Settings.L("Fareyi kullanıyordun.", "You were using the mouse.");
            else if (Has(e, "password")) why = Settings.L("Orası şifre kutusu, sen doldurmalısın.", "That is a password box, you have to fill it in.");
            else why = Settings.L("Bu adım olmadı.", "This step did not work.");
            return Settings.L((at + 1) + ". adımda durdum: ", "I stopped at step " + (at + 1) + ": ") + Lesson.Words(Steps[at]) + (Settings.Dot == "." ? ". " : Settings.Dot) + why;
        }
        static bool Has(string s, string part) { return s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0; }
    }

    /// <summary>Making, checking and telling the steps. No state.</summary>
    public static class Lesson
    {
        public const int MostSteps = 100, LongestText = 2000;

        // ---- writing steps -------------------------------------------------------------------------------------------

        /// <summary>A name that means the same control again: without a counter at its end, not longer than needed. null: it cannot stand in a plan.</summary>
        public static string NameFor(string name)
        {
            string s = Regex.Replace(name ?? "", @"\s+", " ").Trim(); if (s.Length == 0) return null; string bare = Regex.Replace(s, @"\s*\(\d+\)$", ""); if (bare.Length > 1) s = bare;       // "Gelen Kutusu (12)"
            if (s.Length > 70) { int cut = s.LastIndexOf(' ', 60); s = s.Substring(0, cut > 25 ? cut : char.IsHighSurrogate(s[59]) ? 59 : 60); }
            int n; double x, y; return PlanParser.TryNumber(s, out n) || PlanParser.TrySpot(s, out x, out y) || s[0] == '@' && s.Length > 1 && char.IsDigit(s[1]) || TextTools.Compact(s).Length == 0 && s.Length > 3 ? null : s;
        }
        public static string At(double x, double y) { return "@" + ((int)x).ToString(CultureInfo.InvariantCulture) + "," + ((int)y).ToString(CultureInfo.InvariantCulture); }

        /// <summary>Lines that type exactly this text; the parser itself is the judge. field: null at the cursor.</summary>
        public static List<string> Typing(string field, string text)
        {
            var r = new List<string>(); if (text.Length == 0 && field == null) return r;
            string head = field == null ? "type: " : "type: [" + field + "] = ", line = head + text.Replace("\\n", "\\\\n").Replace("\r", "").Replace("\n", "\\n");
            if (Says(line, field, text)) { r.Add(line); return r; }
            if (field != null) { r.Add("click: " + field); r.Add("key: ctrl+a"); }
            // Rare: "[a] = b" as plain text, or a line break right behind a path.
            string[] parts = text.Split('\n');
            for (int i = 0; i < parts.Length; i++)
            {
                if (i > 0) r.Add("key: enter"); if (parts[i].Length == 0) continue; string one = "type: " + parts[i].Replace("\\n", "\\\\n");
                if (Says(one, null, parts[i])) r.Add(one); else { r.Add("type: " + parts[i].Substring(0, 1)); if (parts[i].Length > 1) r.Add("type: " + parts[i].Substring(1).Replace("\\n", "\\\\n")); }
            }
            return r;
        }
        static bool Says(string line, string field, string text) { try { List<PlanStep> l = PlanParser.Parse(line); return l.Count == 1 && l[0].Name == field && l[0].Second == text; } catch (PlanException) { return false; } }

        static readonly Regex Value = new Regex(@"^\s*(\d{1,4}[./\-]\d{1,2}([./\-]\d{1,4})?|\d{1,2}:\d{2}|[₺$€£%]?\s?\d[\d.,\s]*\s?([₺$€£%]|tl|lira|usd|eur|adet|kg)?|[^\s@]+@[^\s@]+\.[^\s@]+|\+?[\d\s()\-]{7,})\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Label = new Regex(@"(?<![\p{L}])(ad|adi|adiniz|isim|soyad\w*|tarih\w*|tutar\w*|miktar\w*|fiyat\w*|numara\w*|telefon\w*|e-?posta\w*|mail|konu|baslik|name|surname|date|amount|price|number|phone|e-?mail|subject|title|month|ay|gun|hafta)(?![\p{L}])", RegexOptions.CultureInvariant);
        /// <summary>A date, number, address or name: probably another one next time.</summary>
        public static bool LooksLikeValue(string text, string label)
        {
            string t = (text ?? "").Trim(); if (t.Length == 0 || t.Length > 80) return false; if (Value.IsMatch(t)) return true; if (label != null && !Safety.IsSearchBox(label) && Label.IsMatch(TextTools.Norm(label))) return true;
            string[] w = t.Split(' '); return w.Length >= 2 && w.Length <= 3 && w.All(delegate(string x) { return x.Length > 1 && char.IsUpper(x[0]) && x.Skip(1).All(char.IsLower); });
        }
        /// <summary>The text of a "type" step; null for the others.</summary>
        public static string TextOf(LessonStep s) { if (s.Op != "type") return null; try { return PlanParser.Parse(s.Do)[0].Second; } catch (PlanException) { return ""; } }

        /// <summary>The steps with the answers for those that ask. answers: one for each asking step, in order.</summary>
        public static List<LessonStep> Fill(List<LessonStep> steps, List<string> answers)
        {
            var r = new List<LessonStep>(); int k = 0;
            foreach (LessonStep s in steps)
            {
                if (!s.Ask) { r.Add(s); continue; } string text = k < answers.Count ? answers[k++] : ""; string field = FieldOf(s);
                if (text.Length == 0 && field == null) continue;
                foreach (string line in Typing(field, text)) r.Add(new LessonStep { Do = line, At = s.At, Label = s.Label });
            }
            return r;
        }
        public static string FieldOf(LessonStep s) { try { return s.Op == "type" ? PlanParser.Parse(s.Do)[0].Name : null; } catch (PlanException) { return null; } }

        /// <summary>Everything in the list can run. The file may have been changed by hand.</summary>
        public static bool IsSound(List<LessonStep> steps)
        {
            if (steps == null || steps.Count == 0 || steps.Count > MostSteps * 2) return false;
            foreach (LessonStep s in steps)
            {
                if (s == null || string.IsNullOrEmpty(s.Do) || s.Do.IndexOf('\n') >= 0 || s.Do.Length > LongestText + 200) return false;
                try { if (PlanParser.Parse(s.Do).Count != 1) return false; } catch (PlanException) { return false; }
            }
            return true;
        }

        // ---- telling steps -------------------------------------------------------------------------------------------

        static string Q(string s) { s = Regex.Replace(s ?? "", @"\s+", " ").Trim(); return Settings.Quote(s.Length > 44 ? s.Substring(0, char.IsHighSurrogate(s[42]) ? 42 : 43) + "…" : s); }
        static string Beside(LessonStep s) { return s.At == null || s.At.Near == null ? Settings.L("Adı olmayan bir yere", "a place without a name") : Settings.L(Q(s.At.Near) + " yanındaki yere", "the place next to " + Q(s.At.Near)); }

        /// <summary>One step for the user: "“Raporlar” düğmesine bas".</summary>
        public static string Words(LessonStep s)
        {
            string a = s.Arg, kind = s.At == null ? "" : s.At.Kind ?? "", w; bool spot = a.StartsWith("@", StringComparison.Ordinal); w = Told(s, a, kind, spot);
            if (s.At == null || s.At.Hand == null) return w; return (s.At.Hand == "password" ? Settings.L("Şifreni sen yazarsın, sonra ", "You enter your password, then ") : Settings.L("Özel penceredeki işi sen yaparsın, sonra ", "You do your part in the private window, then ")) + w;
        }
        static string Told(LessonStep s, string a, string kind, bool spot)
        {
            switch (s.Op)
            {
                case "open": if (s.File != null) { string file = FileFinder.Shown(System.IO.Path.GetFileName(s.File), 40); return Settings.L(Q(file) + " dosyasını aç", "Open the file " + Q(file)); } return Settings.L(Q(a) + " programını aç", "Open " + Q(a));
                case "close": return Settings.L(Q(a) + " programını kapat", "Close " + Q(a));
                case "click":
                    if (spot) return Settings.L(Beside(s) + " tıkla", "Click " + Beside(s));
                    switch (kind)
                    {
                        case "button": return Settings.L(Q(a) + " düğmesine bas", "Press " + Q(a)); case "link": return Settings.L(Q(a) + " bağlantısına tıkla", "Click the link " + Q(a)); case "tab": return Settings.L(Q(a) + " sekmesine geç", "Go to the tab " + Q(a));
                        case "menu": return Settings.L("Menüden " + Q(a) + " seç", "Choose " + Q(a) + " in the menu"); case "combo": return Settings.L(Q(a) + " listesini aç", "Open the list " + Q(a)); case "edit": return Settings.L(Q(a) + " kutusuna tıkla", "Click the box " + Q(a));
                        case "item": return Settings.L(Q(a) + " öğesini seç", "Choose " + Q(a)); default: return Settings.L(Q(a) + " üzerine tıkla", "Click " + Q(a));
                    }
                case "double": return spot ? Settings.L(Beside(s) + " çift tıkla", "Double-click " + Beside(s)) : Settings.L(Q(a) + " üzerine çift tıkla", "Double-click " + Q(a));
                case "right": return spot ? Settings.L(Beside(s) + " sağ tıkla", "Right-click " + Beside(s)) : Settings.L(Q(a) + " üzerine sağ tıkla", "Right-click " + Q(a));
                case "hover": return Settings.L(Q(a) + " üzerinde bekle", "Point at " + Q(a));
                case "on": return Settings.L(Q(a) + " seçeneğini işaretle", "Switch on " + Q(a)); case "off": return Settings.L(Q(a) + " seçeneğinin işaretini kaldır", "Switch off " + Q(a));
                case "type":
                    string to = FieldOf(s) ?? s.Label, text = TextOf(s) ?? "";
                    if (s.Ask) return to == null ? Settings.L("Ne yazacağımı sana sorup yaz", "Ask you what to type") : Settings.L(Q(to) + " kutusuna ne yazacağımı sana sor", "Ask you what to put into " + Q(to));
                    if (text.Length == 0) return Settings.L(Q(to) + " kutusunu boşalt", "Empty the box " + Q(to));
                    return to == null ? Settings.L(Q(text) + " yaz", "Type " + Q(text)) : Settings.L(Q(to) + " kutusuna " + Q(text) + " yaz", "Type " + Q(text) + " into " + Q(to));
                case "key":
                    Match m = Regex.Match(a, @"^(.+?)\s+x(\d+)$"); string k = m.Success ? m.Groups[1].Value : a, many = m.Success ? Settings.L(m.Groups[2].Value + " kez ", " " + m.Groups[2].Value + " times") : "";
                    if (k == "ctrl++") return Settings.L("Yakınlaştır", "Zoom in"); if (k == "ctrl+-") return Settings.L("Uzaklaştır", "Zoom out"); if (k == "ctrl+c") return Settings.L("Kopyala (Ctrl+C)", "Copy (Ctrl+C)"); if (k == "ctrl+v") return Settings.L("Yapıştır (Ctrl+V)", "Paste (Ctrl+V)");
                    k = string.Join("+", k.Split('+').Select(delegate(string p) { return KeyWord(p); }).ToArray()); return Settings.L(k + " tuşuna " + many + "bas", "Press " + k + many);
                case "scroll": string way = a.Split(' ')[0]; return way == "down" ? Settings.L("Aşağı kaydır", "Scroll down") : way == "up" ? Settings.L("Yukarı kaydır", "Scroll up") : way == "left" ? Settings.L("Sola kaydır", "Scroll left") : Settings.L("Sağa kaydır", "Scroll right");
                case "drag": if (spot) return a.Split('>').Length > 2 ? Settings.L("Fareyi basılı tutarak çiz", "Draw with the button held") : Settings.L("Fareyi basılı tutarak sürükle", "Drag with the button held"); string[] two = a.Split(new[] { " > " }, StringSplitOptions.None); return Settings.L(Q(two[0]) + " öğesini " + Q(two[two.Length - 1]) + " üzerine sürükle", "Drag " + Q(two[0]) + " onto " + Q(two[two.Length - 1]));
                default: return string.Join(Settings.Comma, Routines.Steps(s.Do).ToArray());
            }
        }
        static string KeyWord(string p)
        {
            switch (p) { case "enter": return "Enter"; case "esc": return "Esc"; case "tab": return "Tab"; case "backspace": return Settings.L("Geri silme", "Backspace"); case "delete": return Settings.L("Delete", "Del"); case "ctrl": return Settings.L("Ctrl", "Ctrl"); case "shift": return Settings.L("Shift", "Shift"); case "space": return Settings.L("Boşluk", "Space"); case "up": return Settings.L("Yukarı ok", "Up"); case "down": return Settings.L("Aşağı ok", "Down"); case "left": return Settings.L("Sol ok", "Left"); case "right": return Settings.L("Sağ ok", "Right"); }
            return p.Length == 0 ? p : char.ToUpperInvariant(p[0]) + p.Substring(1);
        }

        /// <summary>"1. ... \n2. ...", at most so many characters.</summary>
        public static string List(List<LessonStep> steps, int most)
        {
            var b = new StringBuilder(); for (int i = 0; i < steps.Count; i++) { string line = (i + 1) + ". " + Words(steps[i]); if (b.Length + line.Length > most) { b.Append(Settings.L("\n… ve " + (steps.Count - i) + " adım daha", "\n… and " + (steps.Count - i) + " more steps")); break; } if (i > 0) b.Append('\n'); b.Append(line); } return b.ToString();
        }
        /// <summary>One line for the list in the settings.</summary>
        public static string Summary(List<LessonStep> steps)
        {
            string s = Settings.L("Gösterdiğin iş: ", "A job you showed me: ") + List(steps, Routines.LongestText - 80).Replace("\n", "  "); return s.Length <= Routines.LongestText ? s : s.Substring(0, Routines.LongestText - 1) + "…";
        }
    }

    // ---------------------------------------------------------------- the hands at a learned step

    public partial class Desk
    {
        public virtual string ClassOf(IntPtr h) { return Native.ClassName(h); }
        /// <summary>Names of what this control lies in, nearest first.</summary>
        public virtual List<string> Around(UiElement e, Func<bool> cancelled)
        {
            var l = new List<string>(); if (e.Source == null) return l;
            Try(delegate
            {
                var c = new CacheRequest(); c.Add(AutomationElement.NameProperty); AutomationElement up = e.Source;
                using (c.Activate()) for (int i = 0; i < 6; i++) { up = TreeWalker.ControlViewWalker.GetParent(up, c); if (up == null) return; string n = up.Cached.Name; if (!string.IsNullOrEmpty(n)) l.Add(n); }
            }, 700, cancelled);
            return l;
        }
    }

    public sealed partial class Hands
    {
        const int Off = 8;                       // pixels that a place may differ and still count as the same
        LessonPlace place; PlanStep taught;      // of the step that runs, when it was learned by watching
        bool sameLayout; long layoutAt; PlanStep layoutOf;

        /// <summary>Before every step of a learned job: the right program is in front, and what the user did unseen is done.</summary>
        void Prepare(PlanStep s)
        {
            taught = s; place = context.Lesson == null ? null : context.Lesson.PlaceOf(s.Line); layoutOf = null; if (context.Lesson == null) return; string file = context.Lesson.FileOf(s.Line); if (file != null) s.Name = FileFinder.NewTicket(file); if (place == null) return;
            if (place.Hand != null)
                if (place.Hand == "password") Ask("Burada gizli bir bilgi var (şifre gibi). Onu sen yaz, bitince “Evet” de.", "Something secret belongs here, such as a password. Enter it yourself, then say “Yes”.", "going on after the password");
                else Ask("Burada özel bir pencerede bir şey yapmıştın, orayı izlemedim. Sen yap, bitince “Evet” de.", "You did something in a private window here, which I did not watch. Do it yourself, then say “Yes”.", "going on after the private part");
            if (!string.IsNullOrEmpty(place.Program)) InProgram(place.Program);
            if ((s.Op == "type" && s.Name == null) || s.Op == "key") ForCursor(s.Op == "type");
            if (s.Op == "scroll" && place.Spot && !background && Settings.Current.Mouse != "quiet") OverPlace();
        }

        int Longer(int ms) { return desk.Patience(Math.Min(10000, Math.Max(ms, place.Wait + 2500))); }

        /// <summary>What was learned in one program never happens in another one. A window that is still opening gets time.</summary>
        void InProgram(string program)
        {
            Rest(); var sw = Stopwatch.StartNew();
            while (true)
            {
                Check(); if (watch != null) watch.AdoptNewWindow(); IntPtr h = eyes.Target; if (h != IntPtr.Zero && desk.Exists(h) && desk.Process(h) == program) return;
                IntPtr f = desk.Foreground(); if (f != IntPtr.Zero && eyes.IsUsable(f) && desk.Process(f) == program && !desk.Blocked(f)) { eyes.Target = f; background = false; lastField = null; openClick = false; return; }
                if (sw.ElapsedMilliseconds >= Longer(5000)) break; Thread.Sleep(25);
            }
            throw new PlanException("this step belongs to '" + program + "', but '" + Short(desk.Process(eyes.Target), 40) + "' is in front");
        }

        void ForCursor(bool text)
        {
            if (place.Focus != "edit" && place.Focus != "combo") return; Rest(); BringToFront(Window()); GiveCursor(); var sw = Stopwatch.StartNew();
            while (true)
            {
                FocusInfo f = desk.Focus(Cancelled) ?? desk.ClassicFocus(eyes.Target); Check(); if (f != null && (f.Kind == "edit" || f.Kind == "combo")) return;
                if (sw.ElapsedMilliseconds >= Longer(2000)) break; Pause(desk.Patience(80));
            }
            if (text) throw new PlanException("the text box that had the cursor when this was learned was not found");
        }

        /// <summary>The wheel turns what lies under the pointer, a list at the side or the page.</summary>
        void OverPlace()
        {
            IntPtr h = Window(); Rect b = desk.Bounds(h); if (place.Dialog || Math.Abs(b.Width - place.Width) > 2 || Math.Abs(b.Height - place.Height) > 2) return; var p = new Point(b.X + place.X, b.Y + place.Y);
            if (desk.Minimized(h) || !b.Contains(p)) return; WaitForUser(); if (Reach(p, h)) Glide(p, -1);
        }

        /// <summary>A place by its name, and where it was when there are several or none. null: an ordinary step.</summary>
        Spot Learned(string name, int ms)
        {
            double x, y; if (place == null || PlanParser.TrySpot(name, out x, out y)) return null;
            bool end = taught.Op == "drag" && ReferenceEquals(name, taught.Second); UiElement e = Meant(name, false, ms, end); if (e != null) return Found(e, name);
            if (!place.Spot || taught.Op == "drag" || string.IsNullOrEmpty(place.Near)) { Window(); throw new PlanException("'" + Short(name, 60) + "' was not found" + Nearest(name, false)); }
            if (!SameLayout()) { Window(); throw new PlanException("'" + Short(name, 60) + "' was not found, and the window looks different from when this was learned" + Nearest(name, false)); }
            Spot s = Resolve(Lesson.At(place.X, place.Y), 0);
            if (s.Element != null && !Vague(s.Element) && s.Element.Norm != TextTools.Norm(name)) throw new PlanException("'" + Short(name, 60) + "' was not found; something else is in its place: '" + Short(Eyes.HideAddresses(s.Element.Name), 40) + "'");
            s.Taught = name; return s;          // it has lost its name, not its meaning: "Sil" is asked about as before
        }

        /// <summary>The text box of a learned step; null: an ordinary step.</summary>
        UiElement LearnedBox(string name) { if (place == null) return null; UiElement e = Meant(name, true, 3000, false); if (e == null) { Window(); throw new PlanException("the text box '" + Short(name, 60) + "' was not found" + Nearest(name, true)); } return e; }

        /// <summary>The control that carries this name, not just a part of it. Of several the one that was meant when it was learned.</summary>
        UiElement Meant(string name, bool box, int ms, bool end)
        {
            UiElement e; var sw = Stopwatch.StartNew(); string wanted = NameMatch.Query(name); int all = Longer(ms);
            while (true)
            {
                Window(); int left = (int)Math.Max(0, all - sw.ElapsedMilliseconds); e = eyes.Find(name, box, Math.Min(left, 1000), Cancelled); Check();
                if (e != null && NameMatch.RankOf(e.Name, e.Norm, wanted) <= NameMatch.Starts) break; e = null;            // "Kaydet" is not "Farklı kaydet"
                if (left <= 0) return null; Pause(desk.Patience(60));
            }
            if (e.Source == null) return e;
            Rect? focus; var real = eyes as Eyes; List<UiElement> list = (real == null ? null : real.Known(eyes.Target, out focus)) ?? eyes.List(false); Check();
            List<UiElement> same = list.Where(delegate(UiElement o) { return o.Norm == e.Norm && (!box || o.Kind == "edit" || o.Kind == "combo"); }).ToList(); if (same.Count < 2) return e;
            if (!end && !string.IsNullOrEmpty(place.Kind)) { List<UiElement> kind = same.Where(delegate(UiElement o) { return o.Kind == place.Kind; }).ToList(); if (kind.Count > 0) same = kind; } if (same.Count == 1) return same[0];
            // A row and the button that fills it are one thing for the eye.
            if (same.All(delegate(UiElement o) { return same[0].Bounds.Contains(Middle(o.Bounds)) || o.Bounds.Contains(Middle(same[0].Bounds)); })) return same[0];
            if (!end && !string.IsNullOrEmpty(place.Parent)) { string parent = TextTools.Norm(place.Parent); List<UiElement> there = same.Where(delegate(UiElement o) { return desk.Around(o, Cancelled).Any(delegate(string n) { return TextTools.Norm(n) == parent; }); }).ToList(); Check(); if (there.Count == 1) return there[0]; if (there.Count > 1) same = there; }
            if ((place.Spot || end) && SameLayout())
            {
                Rect b = desk.Bounds(LayoutWindow()); var p = new Point(b.X + (end ? place.ToX : place.X), b.Y + (end ? place.ToY : place.Y)); UiElement hit = same.FirstOrDefault(delegate(UiElement o) { return o.Bounds.Contains(p); }); if (hit != null) return hit;
            }
            throw new PlanException("there are several '" + Short(name, 60) + "' here, and none is where it was when this was learned");
        }

        IntPtr LayoutWindow() { IntPtr h = Window(); return place.Dialog ? desk.FrontWindow(h) : h; }

        /// <summary>The same window in the same size, with the control beside the place where it was. Only then a position means anything.</summary>
        bool SameLayout()
        {
            if (ReferenceEquals(layoutOf, taught) && clock.ElapsedMilliseconds - layoutAt < 1500) return sameLayout;
            bool same = Same(); Check(); sameLayout = same; layoutAt = clock.ElapsedMilliseconds; layoutOf = taught; return same;
        }
        bool Same()
        {
            IntPtr h = Window(), at = LayoutWindow(); if (place.Dialog && at == h) return false; Rect b = desk.Bounds(at);
            if (Math.Abs(b.Width - place.Width) > 2 || Math.Abs(b.Height - place.Height) > 2 || (!string.IsNullOrEmpty(place.Class) && desk.ClassOf(at) != place.Class)) return false;
            if (string.IsNullOrEmpty(place.Near)) return TextTools.Norm(desk.Title(at)) == TextTools.Norm(place.Title);
            string near = TextTools.Norm(place.Near); double x = b.X + place.NearX, y = b.Y + place.NearY;
            return eyes.List(false).Any(delegate(UiElement e) { Point m = Middle(e.Bounds); return e.Norm == near && Math.Abs(m.X - x) <= Off && Math.Abs(m.Y - y) <= Off; });
        }

        /// <summary>A place without a name was learned, and now something with a name lies there: that is another button. What the place lies in, such as a row, may have one.</summary>
        void SameNameless(UiElement e)
        {
            if (place == null || taught == null || taught.Op == "drag" || taught.Name == null || taught.Name[0] != '@' || Vague(e) || e.Kind != "button" && e.Kind != "link" && e.Kind != "check" && e.Kind != "tab" && e.Kind != "menu") return;
            if (e.Norm != TextTools.Norm(place.Parent)) throw new PlanException("this place had no name when it was learned; something else is there now: '" + Short(Eyes.HideAddresses(e.Name), 40) + "'");
        }

        /// <summary>"@x,y" of a learned step counts from the corner of its window, not from a picture. False: an ordinary position.</summary>
        bool LearnedPoint(double x, double y, out Point p)
        {
            p = new Point(); if (place == null) return false;
            if (!SameLayout()) throw new PlanException("this place has no name, and the window looks different from when this was learned");
            Rect b = desk.Bounds(LayoutWindow()); p = new Point(b.X + x, b.Y + y); return true;
        }
    }
}
