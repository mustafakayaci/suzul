// "Rapor hazırla işini paylaş": a taught command as one small file for somebody else, and "paylaşılan işi ekle": such a file becomes a command here.
// A file from somebody else is not trusted. It may only hold steps that a person could see and undo, every step is shown before it is kept, and the
// hands ask before they send, delete or pay, whoever has made the job. What would only work on the PC it comes from is left out.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Suzul
{
    /// <summary>What the file holds. The names are those in the file, so they stay.</summary>
    public sealed class SharedJob { public int suzul { get; set; } public string name { get; set; } public string does { get; set; } public List<LessonStep> steps { get; set; } }

    public sealed class JobSharing
    {
        public const string Ending = ".suzul"; const int Version = 1, LongestFile = 256 * 1024, LongestShown = 300;
        readonly Routines routines; internal Func<string, List<string>> Folders = delegate(string w) { return new FileFinder().Folders(w); };
        public JobSharing(Routines routines) { this.routines = routines; }

        // ---- which steps may travel ----------------------------------------------------------------------------------
        static readonly HashSet<string> may = Phrases.Set("open target click double right hover on off drag type key menu scroll wait window arrange close system");
        static readonly Regex web = new Regex(@"^https://[^\s""<>\\^`{|}]+$", RegexOptions.CultureInvariant), page = new Regex(@"^ms-settings:[a-z\-]*$", RegexOptions.CultureInvariant);
        /// <summary>null when this step may stand in a shared job.</summary>
        internal static string Refused(LessonStep s)
        {
            if (s == null || !Lesson.IsSound(new List<LessonStep> { s })) return "broken"; if (!may.Contains(s.Op)) return s.Op; if (s.File != null) return "file"; string a = s.Arg;
            if (s.Op == "open" || s.Op == "target" || s.Op == "close") { if (web.IsMatch(a) || page.IsMatch(a)) return s.Op == "open" ? null : s.Op; if (a.IndexOfAny(new[] { '\\', '/', ':', '%', '|' }) >= 0 || Safety.RunsWhenOpened(a) || Safety.IsBlockedApp(a) || a.Length > 80) return s.Op; }
            if (s.Op == "system" && !a.StartsWith("brightness", StringComparison.Ordinal)) return s.Op; return null;
        }

        /// <summary>A step in full: nothing of it may be hidden behind an ellipsis when somebody decides about it.</summary>
        internal static string Full(LessonStep s)
        {
            if (s.Op == "open") return Settings.L("Aç: ", "Open: ") + s.Arg; if (s.Op != "type" || s.Ask) return Lesson.Words(s); string to = Lesson.FieldOf(s) ?? s.Label, text = Regex.Replace(Lesson.TextOf(s) ?? "", @"\s+", " ").Trim(); if (text.Length == 0) return Lesson.Words(s);
            string shown = text.Length <= LongestShown ? text : text.Substring(0, char.IsHighSurrogate(text[LongestShown - 1]) ? LongestShown - 1 : LongestShown) + Settings.L("… (toplam " + text.Length + " karakter)", "… (" + text.Length + " characters in all)"); return to == null ? Settings.L("Yaz: ", "Type: ") + shown : Settings.L("“" + to + "” kutusuna yaz: ", "Type into “" + to + "”: ") + shown;
        }
        static string Numbered(List<LessonStep> steps) { var b = new StringBuilder(); for (int i = 0; i < steps.Count; i++) b.Append('\n').Append(i + 1).Append(". ").Append(Full(steps[i])); return b.ToString(); }

        // ---- writing -------------------------------------------------------------------------------------------------
        /// <summary>The job as it leaves this PC: without titles of windows, mail addresses beside the clicks, and without what was typed into boxes that are asked about every time.</summary>
        internal static SharedJob Pack(Routine r, out List<string> left)
        {
            left = new List<string>(); var j = new SharedJob { suzul = Version, name = r.Name }; if (r.Steps == null) { j.does = r.Does; return j; } j.steps = new List<LessonStep>();
            for (int i = 0; i < r.Steps.Count; i++)
            {
                LessonStep s = r.Steps[i].Copy(); if (Refused(s) != null) { left.Add((i + 1) + ". " + Lesson.Words(s)); continue; } if (s.Ask) { string f = Lesson.FieldOf(s); s.Do = f == null ? "type: ?" : "type: [" + f + "] = ?"; }
                if (s.At != null) { LessonPlace p = s.At; s.At = new LessonPlace { Program = p.Program, Class = p.Class, Dialog = p.Dialog, Spot = p.Spot, Width = p.Width, Height = p.Height, X = p.X, Y = p.Y, ToX = p.ToX, ToY = p.ToY, Kind = p.Kind, Parent = NoMail(p.Parent), Near = NoMail(p.Near), NearX = p.NearX, NearY = p.NearY, Focus = p.Focus, Wait = p.Wait, Hand = p.Hand }; }
                j.steps.Add(s);
            }
            return j;
        }
        static string NoMail(string s) { return s != null && s.IndexOf('@') >= 0 ? null : s; }
        static string FileName(string name) { string s = new string(name.Where(delegate(char c) { return Array.IndexOf(Path.GetInvalidFileNameChars(), c) < 0; }).ToArray()).Trim(' ', '.'); return FileJobs.IsName(s) ? s : "suzul"; }

        internal string Share(string name, ActContext c)
        {
            Routine r = routines.Find(name); if (r == null) return Settings.L("Böyle bir komut yok.", "There is no such command."); List<string> left; SharedJob j = Pack(r, out left); if (j.steps != null && j.steps.Count == 0) return Settings.L("Bu işin adımları yalnızca bu bilgisayarda çalışır, paylaşılamaz.", "The steps of this job only work on this PC, so it cannot be shared.");
            string folder = Folders("desktop").FirstOrDefault(); if (folder == null) return Settings.L("Masaüstünü bulamadım.", "I could not find the desktop.");
            var b = new StringBuilder(Settings.L("“" + r.Name + "” komutunu masaüstüne dosya olarak koyayım mı? Dosyada bunlar olur, alan herkes görür:", "Put “" + r.Name + "” on the desktop as a file? It holds this, and whoever gets it can read it:")); b.Append(j.steps == null ? "\n" + j.does : Numbered(j.steps)); if (left.Count > 0) b.Append(Settings.L("\nYalnızca bu bilgisayarda çalışan şunlar dosyaya girmez:", "\nThis only works on this PC and stays out of the file:")).Append("\n").Append(string.Join("\n", left.ToArray()));
            if (!c.Ask(b.ToString())) return Settings.L("Tamam, dosya yapmadım.", "All right, I made no file.");
            string path = Path.Combine(folder, FileName(r.Name) + Ending); for (int i = 2; File.Exists(path); i++) path = Path.Combine(folder, FileName(r.Name) + " (" + i + ")" + Ending);
            try { using (var f = new FileStream(path, FileMode.CreateNew)) { byte[] t = new UTF8Encoding(false).GetBytes(new JavaScriptSerializer().Serialize(j)); f.Write(t, 0, t.Length); } } catch (IOException e) { return Settings.L("Dosya yazılamadı: ", "The file could not be written: ") + e.Message; } catch (UnauthorizedAccessException e) { return Settings.L("Dosya yazılamadı: ", "The file could not be written: ") + e.Message; }
            return Settings.L("Masaüstüne koydum: " + Path.GetFileName(path) + "\nBunu gönderdiğin kişi indirip Süzül'e “paylaşılan işi ekle” desin.", "It is on the desktop: " + Path.GetFileName(path) + "\nSend it. The other person downloads it and says “add the shared job” to Süzül.");
        }

        // ---- reading -------------------------------------------------------------------------------------------------
        /// <summary>The job in this text; problem: why there is none, for the user.</summary>
        internal static Routine Unpack(string text, out string problem)
        {
            problem = Settings.L("Bu dosya bir Süzül işi değil ya da bozuk.", "This file is no job of Süzül, or it is damaged."); SharedJob j; if (string.IsNullOrEmpty(text) || text.Length > LongestFile) return null;
            try { j = new JavaScriptSerializer { MaxJsonLength = LongestFile, RecursionLimit = 12 }.Deserialize<SharedJob>(text); } catch (Exception) { return null; }          // the reader throws a bare Exception when a text stands where a number belongs
            if (j == null || j.suzul < 1 || j.steps == null == (j.does == null)) return null; if (j.suzul > Version) { problem = Settings.L("Bu iş daha yeni bir Süzül ile yapılmış. Önce Süzül'ü güncelle.", "This job was made with a newer Süzül. Update Süzül first."); return null; }
            string name = Clean(j.name), bad = Routines.ProblemWith(name, null); if (bad != null) { problem = bad; return null; }
            if (j.steps == null) { string does = Clean(j.does); if (does.Length < 2 || does.Length > Routines.LongestText) return null; problem = null; return new Routine { Name = name, Does = does }; }
            if (j.steps.Count == 0 || j.steps.Count > Lesson.MostSteps) return null;
            foreach (LessonStep s in j.steps) { if (s != null) { s.Do = Plain(s.Do); s.Label = s.Label == null ? null : Clean(s.Label); if (s.At != null && s.At.Program != null && Safety.IsBlockedProcess(s.At.Program)) { problem = Unsafe(s.At.Program); return null; } } string why = Refused(s); if (why != null) { problem = Unsafe(why); return null; } }
            problem = null; return new Routine { Name = name, Steps = j.steps, Does = "" };
        }
        static string Unsafe(string what) { return Settings.L("Bu dosyada paylaşılan bir işte olmaması gereken bir adım var (" + what + "). Eklemedim.", "This file has a step that does not belong into a shared job (" + what + "). I did not add it."); }
        /// <summary>Without signs that hide something or turn the direction of writing.</summary>
        static string Plain(string s) { return new string((s ?? "").Where(delegate(char c) { return CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.Format; }).ToArray()); }
        static string Clean(string s) { return Regex.Replace(Plain(s), @"[\s\u0000-\u001F]+", " ").Trim(); }

        /// <summary>The newest shared job among the downloads and on the desktop; null: none.</summary>
        string Newest()
        {
            var l = new List<FileInfo>(); foreach (string w in new[] { "downloads", "desktop", "documents" }) foreach (string f in Folders(w)) try { l.AddRange(new DirectoryInfo(f).EnumerateFiles("*" + Ending).Where(delegate(FileInfo x) { return x.Extension.Equals(Ending, StringComparison.OrdinalIgnoreCase); })); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return l.Count == 0 ? null : l.OrderByDescending(delegate(FileInfo f) { return f.CreationTimeUtc > f.LastWriteTimeUtc ? f.CreationTimeUtc : f.LastWriteTimeUtc; }).First().FullName;
        }

        /// <summary>Shows the job and keeps it after a yes. path: null for the newest one. isCommand: does the name mean something already?</summary>
        public string Add(string path, Func<string, bool> isCommand, ActContext c)
        {
            path = path ?? Newest(); if (path == null) return Settings.L("İndirilenlerde ve masaüstünde paylaşılmış bir iş bulamadım. Dosyanın adı " + Ending + " ile bitmeli.", "I found no shared job in Downloads or on the desktop. The name of the file has to end with " + Ending + "."); string text, problem;
            try { if (new FileInfo(path).Length > LongestFile) return Settings.L("Bu dosya bir Süzül işi değil ya da bozuk.", "This file is no job of Süzül, or it is damaged."); text = File.ReadAllText(path, Encoding.UTF8); } catch (IOException e) { return Settings.L("Dosya okunamadı: ", "The file could not be read: ") + e.Message; } catch (UnauthorizedAccessException e) { return Settings.L("Dosya okunamadı: ", "The file could not be read: ") + e.Message; }
            Routine r = Unpack(text, out problem); if (r == null) return problem; problem = Routines.ProblemWith(r.Name, isCommand); if (problem != null) return problem; bool there = routines.Find(r.Name) != null;
            string ask = Settings.L("“" + r.Name + "” komutunu ekleyeyim mi? Yalnızca güvendiğin birinden geldiyse evet de. Söylediğinde bunları yapar:", "Add the command “" + r.Name + "”? Say yes only if it comes from somebody you trust. When you say it, this happens:") + (r.Steps == null ? "\n" + r.Does : Numbered(r.Steps)) + (there ? Settings.L("\nBu adda bir komutun zaten var, onun yerine geçer.", "\nYou already have a command with this name; it will be replaced.") : "");
            if (!c.Ask(ask)) return Settings.L("Tamam, eklemedim.", "All right, I did not add it."); return routines.Take(r) ? Settings.L("Ekledim. “" + r.Name + "” demen yeter. İlk seferinde yanında dur, pencereler sende farklı olabilir.", "Added. Just say “" + r.Name + "”. Watch it the first time, the windows may look different on your PC.") : Settings.L("Eklenemedi. En fazla " + Routines.Most + " komut tutabilirim, birkaçını sil.", "It could not be added. I can keep at most " + Routines.Most + " commands, delete some.");
        }

        // ---- sentences -----------------------------------------------------------------------------------------------
        static readonly Sentences adds = new Sentences().Add("add", "(paylaşılan/gelen/gönderilen/indirdiğim) (işi/komutu/rutini) (ekle/al/kur); (bana/) (gönderilen/paylaşılan) (işi/komutu) (ekle/al); (işi/komutu/bir iş/iş/komut) dosyadan (ekle/al/yükle); dosyadan (iş/işi/komut/komutu/bir iş) (ekle/al/yükle); (add/import/install) (the/a/) (shared job/shared command/shared routine/job i downloaded/command i downloaded); (add/import) a (job/command/routine) from a file");
        static readonly Regex says = new Regex(@"^(?:(?<n>.+?)(?: (?:isini|komutunu|rutinini|adli isi|adli komutu))? (?:paylas|(?:dosyaya|dosya olarak) (?:kaydet|aktar|yaz)|disa aktar|dosya yap)|(?:share|export) (?:the |my )?(?:job |command |routine )?(?<n>.+?)|save (?:the |my )?(?:job |command |routine )(?<n>.+?) (?:to|as|in) a file)$", RegexOptions.CultureInvariant);
        /// <summary>null: these words are about something else.</summary>
        internal IntentResult Resolve(List<Word> l, Intents intents, IntentContext context)
        {
            if (l.Count < 2 || l.Count > 10) return null; if (adds.Find(l) != null) return new IntentResult { Complete = true, Act = delegate(ActContext c) { return Helpers.Say(Add(null, delegate(string x) { return intents.IsCommand(x, context); }, c), true); } };
            string s = Polite.Join(l); foreach (string e in new[] { " paylasir misin", " paylassana", " paylasalim" }) if (s.EndsWith(e, StringComparison.Ordinal)) s = s.Substring(0, s.Length - e.Length) + " paylas"; Match m = says.Match(s); if (!m.Success) return null; string n = m.Groups["n"].Value; Routine r = routines.Named(n); if (r == null || n.IndexOf(' ') < 0 && TextTools.Compact(n) != r.Key && !Regex.IsMatch(s, "isini|komutunu|rutinini|job|command|routine")) return null;       // "bunu paylaş" is about something else
            string name = r.Name; return new IntentResult { Complete = true, Act = delegate(ActContext c) { return Helpers.Say(Share(name, c), true); } };
        }
    }
}
