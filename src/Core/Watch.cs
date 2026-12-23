// "Render bitince haber ver": watches something that takes long and says when it is over.
// Four parts: what is read from the PC, the kinds of things that are watched, the one who watches them, and the sentences.
//
// The rule for every kind: "finished" is only said when something proves it, such as the finished file, the log of Media Encoder or the end of a
// program that reports success. Everything else is told as what it is: it stopped, and nobody knows why.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;

namespace Suzul
{
    internal sealed class Proc { public int Id, Parent; public string Name; }        // Name: lower case, without ".exe"
    internal enum LogMark { None, Started, Paused, Stopped, Good, Faulty, Failed }

    /// <summary>What the watcher sees of the PC. It only looks. The tests put a pretend one in its place.</summary>
    internal class Sights : IDisposable
    {
        /// <summary>Processor time spent so far on threads other than the caller's, in milliseconds.</summary>
        public double Spent;
        public virtual void Pause(int ms) { Thread.Sleep(ms); }

        // ---- files ---------------------------------------------------------------------------------------------------
        static readonly HashSet<string> unfinished = Phrases.Set(".crdownload .part .partial .opdownload .download .aria2 .fdmdownload .!ut .!qb .bc! .td .dtapart"), media = Phrases.Set(".mp4 .mov .mxf .avi .mkv .m4v .webm .wmv .mpg .m2v .ts .gif .wav .mp3 .m4a .aac .aif .flac");
        static readonly string[] places = { "downloads", "desktop", "documents", "" };
        public static bool IsUnfinished(string file) { return unfinished.Contains(Path.GetExtension(file).ToLowerInvariant()); }
        static List<string> Folders() { var l = new List<string>(); foreach (string p in places) foreach (string f in new FileFinder().Folders(p)) if (!l.Exists(delegate(string x) { return x.Equals(f, StringComparison.OrdinalIgnoreCase); })) l.Add(f); return l; }
        static IEnumerable<FileInfo> List(string folder, int most) { FileInfo[] l; try { l = new DirectoryInfo(folder).GetFiles(); } catch (IOException) { yield break; } catch (UnauthorizedAccessException) { yield break; } for (int i = 0; i < l.Length && i < most; i++) yield return l[i]; }

        /// <summary>Downloads that are on their way, in the folders where browsers put them.</summary>
        public virtual List<string> Unfinished() { var l = new List<string>(); foreach (string f in Folders()) foreach (FileInfo i in List(f, 20000)) if (IsUnfinished(i.Name) && i.LastWriteTimeUtc > DateTime.UtcNow.AddDays(-3)) l.Add(i.FullName); return l; }
        public virtual Dictionary<string, long> FilesIn(string folder) { var d = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); foreach (FileInfo i in List(folder, 20000)) d[i.Name] = i.Length; return d; }
        /// <summary>-1: it is not there. Asked of the file itself: the folder tells the size of an open file too late.</summary>
        public virtual long SizeOf(string path) { try { var i = new FileInfo(path); return i.Exists ? i.Length : -1; } catch (IOException) { return -1; } catch (UnauthorizedAccessException) { return -1; } }
        /// <summary>Films and sounds that changed lately, in the usual folders and where Media Encoder wrote before.</summary>
        public virtual List<string> FreshMedia()
        {
            var l = new List<FileInfo>(); var all = Folders(); foreach (string f in LogFolders()) if (!all.Exists(delegate(string x) { return x.Equals(f, StringComparison.OrdinalIgnoreCase); })) all.Add(f); DateTime since = DateTime.UtcNow.AddMinutes(-20);
            foreach (string f in all) foreach (FileInfo i in List(f, 5000)) if (media.Contains(i.Extension.ToLowerInvariant()) && (i.LastWriteTimeUtc > since || i.CreationTimeUtc > since || i.CreationTimeUtc > DateTime.UtcNow.AddHours(-12) && i.Length == 0)) l.Add(i);
            l.Sort(delegate(FileInfo a, FileInfo b) { return b.CreationTimeUtc.CompareTo(a.CreationTimeUtc); }); if (l.Count > 30) l.RemoveRange(30, l.Count - 30); return l.ConvertAll(delegate(FileInfo i) { return i.FullName; });
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct USER { public int Pid; public long Start; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Program; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string Service; public int Type; public uint Status, Session; [MarshalAs(UnmanagedType.Bool)] public bool Restartable; }
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmStartSession(out uint session, int flags, StringBuilder key);
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] static extern int RmRegisterResources(uint session, uint files, string[] names, uint programs, IntPtr a, uint services, IntPtr b);
        [DllImport("rstrtmgr.dll")] static extern int RmGetList(uint session, out uint needed, ref uint count, [In, Out] USER[] users, ref uint reasons);
        [DllImport("rstrtmgr.dll")] static extern int RmEndSession(uint session);
        /// <summary>The processes that have this file open, from Windows' own Restart Manager. Opening the file to find out could disturb the program that writes it. null: not known.</summary>
        public virtual List<int> UsersOf(string path)
        {
            uint s; if (RmStartSession(out s, 0, new StringBuilder(64)) != 0) return null;
            try { if (RmRegisterResources(s, 1, new[] { path }, 0, IntPtr.Zero, 0, IntPtr.Zero) != 0) return null; uint needed, count = 16, why = 0; var u = new USER[16]; if (RmGetList(s, out needed, ref count, u, ref why) != 0) return null; var l = new List<int>(); for (int i = 0; i < count; i++) l.Add(u[i].Pid); return l; }
            finally { RmEndSession(s); }
        }

        // ---- the log of Media Encoder --------------------------------------------------------------------------------
        /// <summary>Newest log, null without one. Media Encoder writes a line for every file it has finished.</summary>
        protected virtual string LogFile()
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Adobe", "Adobe Media Encoder"), best = null; DateTime at = DateTime.MinValue; if (!Directory.Exists(root)) return null;
            foreach (string d in Directory.GetDirectories(root)) { var i = new FileInfo(Path.Combine(d, "AMEEncodingLog.txt")); if (i.Exists && i.LastWriteTimeUtc > at) { at = i.LastWriteTimeUtc; best = i.FullName; } } return best;
        }
        /// <summary>The text behind "from"; from is moved to the end. The last 6 KB when from is negative.</summary>
        string LogText(ref long from)
        {
            string f = LogFile(); if (f == null) return "";
            try
            {
                using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var mark = new byte[2]; bool wide = s.Read(mark, 0, 2) == 2 && mark[0] == 0xFF && mark[1] == 0xFE; if (from < 0) from = Math.Max(0, s.Length - 6144); if (s.Length < from) from = 0; if (wide) from = from / 2 * 2; long n = Math.Min(s.Length - from, 262144); if (wide) n = n / 2 * 2; if (n <= 0) return "";
                    var b = new byte[n]; s.Position = from; int got = 0, r; while (got < n && (r = s.Read(b, got, (int)n - got)) > 0) got += r; string t = (wide ? Encoding.Unicode : Encoding.UTF8).GetString(b, 0, got); int end = t.LastIndexOf('\n'); if (end < 0) return "";
                    from += wide ? (end + 1) * 2 : Encoding.UTF8.GetByteCount(t.Substring(0, end + 1)); return t.Substring(0, end + 1);         // half a line is read the next time
                }
            }
            catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; }
        }
        public virtual List<LogMark> Log(ref long from) { var l = new List<LogMark>(); foreach (string line in LogText(ref from).Split('\n')) { LogMark m = Mark(line); if (m != LogMark.None) l.Add(m); } return l; }
        List<string> LogFolders()
        {
            long from = -1; var l = new List<string>(); string f = LogFile(); if (f == null) return l; from = Math.Max(0, new FileInfo(f).Length - 65536); foreach (Match m in Regex.Matches(LogText(ref from), @"^ ?- ?[^:\r\n]{3,40}: ([A-Za-z]:\\[^\r\n]+)$", RegexOptions.Multiline | RegexOptions.RightToLeft))
            { string d = null; try { d = Path.GetDirectoryName(m.Groups[1].Value.Trim()); } catch (ArgumentException) { } if (d != null && l.Count < 10 && !l.Contains(d) && Directory.Exists(d)) l.Add(d); } return l;
        }
        static readonly Regex dated = new Regex(@"^\s*\d{1,4}[/.\-]\d{1,2}[/.\-]\d{1,4} .{4,14}? : (.+)$", RegexOptions.CultureInvariant);
        /// <summary>"12/19/2026 03:28:24 PM : Dosya Başarılı Bir Şekilde Kodlandı". Other languages give None, and then the other signs count.</summary>
        internal static LogMark Mark(string line)
        {
            Match m = dated.Match((line ?? "").Trim('\r', '\n', ' ', '\uFEFF')); if (!m.Success) return LogMark.None; string t = TextTools.Norm(m.Groups[1].Value); bool queue = t.StartsWith("kuyruk", StringComparison.Ordinal) || t.StartsWith("queue", StringComparison.Ordinal);
            if (queue) return t.Contains("baslat") || t.Contains("started") ? LogMark.Started : t.Contains("duraklat") || t.Contains("paused") ? LogMark.Paused : t.Contains("durdur") || t.Contains("tamamlan") || t.Contains("stopped") || t.Contains("complete") ? LogMark.Stopped : LogMark.None;
            if (t.Contains("ancak") && t.Contains("hata") || t.Contains("with error") || t.Contains("with warning") || t.Contains("but error")) return LogMark.Faulty; if (t.Contains("kodlanamadi") || t.Contains("fail") || t.Contains("could not")) return LogMark.Failed; return t.Contains("basarili") || t.Contains("successfully") ? LogMark.Good : LogMark.None;
        }

        // ---- programs ------------------------------------------------------------------------------------------------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ENTRY { public uint Size, Usage; public int Pid; public IntPtr Heap; public uint Module, Threads; public int Parent, Priority; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File; }
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] static extern bool Process32First(IntPtr s, ref ENTRY e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] static extern bool Process32Next(IntPtr s, ref ENTRY e);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool GetProcessTimes(IntPtr p, out long born, out long died, out long kernel, out long user);
        [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr p, out uint code);
        public virtual List<Proc> Programs()
        {
            var l = new List<Proc>(); IntPtr s = CreateToolhelp32Snapshot(2, 0); if (s == new IntPtr(-1)) return l;
            try { var e = new ENTRY(); e.Size = (uint)Marshal.SizeOf(typeof(ENTRY)); if (Process32First(s, ref e)) do { string n = e.File.ToLowerInvariant(); l.Add(new Proc { Id = e.Pid, Parent = e.Parent, Name = n.EndsWith(".exe", StringComparison.Ordinal) ? n.Substring(0, n.Length - 4) : n }); } while (Process32Next(s, ref e)); } finally { CloseHandle(s); } return l;
        }
        readonly Dictionary<int, IntPtr> held = new Dictionary<int, IntPtr>();       // an open handle keeps the exit code of a program that has ended
        IntPtr Handle(int pid) { IntPtr h; if (held.TryGetValue(pid, out h)) return h; h = OpenProcess(0x1000, false, pid); if (h != IntPtr.Zero) held[pid] = h; return h; }
        /// <summary>Processor seconds since it started; -1 when it has ended or does not tell.</summary>
        public virtual double Processor(int pid) { IntPtr h = Handle(pid); long a, died, k, u; return h == IntPtr.Zero || !GetProcessTimes(h, out a, out died, out k, out u) || died != 0 ? -1 : (k + u) / 10000000.0; }
        /// <summary>True: it has ended. code: null when Windows does not tell.</summary>
        public virtual bool Ended(int pid, out int? code) { code = null; IntPtr h = Handle(pid); uint c; if (h == IntPtr.Zero) return true; if (!GetExitCodeProcess(h, out c)) return false; if (c == 259) return false; code = unchecked((int)c); return true; }
        public virtual void Forget() { foreach (IntPtr h in held.Values) CloseHandle(h); held.Clear(); }
        public void Dispose() { Forget(); }

        // ---- windows -------------------------------------------------------------------------------------------------
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentThread();
        [DllImport("kernel32.dll")] static extern bool GetThreadTimes(IntPtr t, out long a, out long b, out long kernel, out long user);
        /// <summary>Processor time of this thread in milliseconds.</summary>
        internal static double ThreadMs() { long a, b, k, u; return GetThreadTimes(GetCurrentThread(), out a, out b, out k, out u) ? (k + u) / 10000.0 : 0; }

        /// <summary>The window the user is in. Set by the program.</summary>
        internal Func<IntPtr> Target = delegate { return IntPtr.Zero; };
        internal Func<string, List<IntPtr>> WindowsOf = delegate { return new List<IntPtr>(); };
        public virtual IntPtr Front() { return Target(); }
        public virtual IntPtr Named(string program) { foreach (IntPtr h in WindowsOf(program)) return h; return IntPtr.Zero; }
        public virtual bool Open(IntPtr h) { return Native.IsWindow(h) && Native.IsWindowVisible(h); }
        public virtual string Title(IntPtr h) { return Native.Title(h); }
        public virtual string ProgramOf(IntPtr h) { return Native.ProcessName(h); }
        public virtual int PidOf(IntPtr h) { return (int)Native.ProcessId(Native.ProgramWindow(h)); }
        public virtual bool Private(IntPtr h) { return Safety.IsBlockedWindow(h); }
        /// <summary>The windows of Explorer that show how far copying is.</summary>
        public virtual List<IntPtr> Copying() { return Native.TopWindows().FindAll(delegate(IntPtr h) { return Native.IsWindowVisible(h) && Native.ClassName(h) == "OperationStatusWindow"; }); }
        /// <summary>A dialog that blocks the main window of one of these programs: the progress window of an export, or a question. Zero: none.</summary>
        public virtual IntPtr Dialog(ICollection<int> pids)
        {
            foreach (IntPtr h in Native.TopWindows()) { if (!Native.IsWindowVisible(h) || Native.IsWindowEnabled(h) || !pids.Contains((int)Native.ProcessId(h))) continue; IntPtr p = Native.GetLastActivePopup(h); if (p != IntPtr.Zero && p != h && Native.IsWindowVisible(p)) return p; } return IntPtr.Zero;
        }

        AutomationElement bar; IntPtr barIn;
        /// <summary>0 to 100 from a progress bar in the window, -1 when it only moves, null when there is none.</summary>
        public virtual double? Progress(IntPtr h)
        {
            double? r = null; try
            {
                Patient.Run(delegate
                {
                    double t = ThreadMs(); try
                    {
                        AutomationElement e = barIn == h ? bar : null; for (int i = 0; i < 2; i++)
                        {
                            if (e == null) e = AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants, new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ProgressBar), new PropertyCondition(AutomationElement.IsOffscreenProperty, false))); if (e == null) break;
                            try { object p; if (e.Current.IsOffscreen) { e = null; continue; } if (e.TryGetCurrentPattern(RangeValuePattern.Pattern, out p)) { var v = ((RangeValuePattern)p).Current; double span = v.Maximum - v.Minimum; r = span > 0 ? (v.Value - v.Minimum) * 100 / span : -1; } else r = -1; break; } catch (ElementNotAvailableException) { e = null; }
                        }
                        bar = e; barIn = h;
                    }
                    finally { Spent += ThreadMs() - t; }
                }, 4000, null);
            }
            catch (InvalidOperationException) { bar = null; } catch (TimeoutException) { }          // a window that closes meanwhile
            return r;
        }

        long pixelsAt = -60000;
        /// <summary>Is this text in the window? null: it could not be told this time.</summary>
        public virtual bool? Shows(IntPtr h, string norm)
        {
            if (TextTools.Norm(Native.Title(h)).Contains(norm)) return true; bool? r = null; try
            {
                Patient.Run(delegate
                {
                    double t = ThreadMs(); try
                    {
                        var c = new CacheRequest { AutomationElementMode = AutomationElementMode.None, TreeFilter = Automation.ControlViewCondition }; c.Add(AutomationElement.NameProperty); c.Add(AutomationElement.IsPasswordProperty); int named = 0; bool found = false;
                        using (c.Activate()) foreach (AutomationElement e in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.IsOffscreenProperty, false))) { string n = e.Cached.Name; if (string.IsNullOrEmpty(n) || e.Cached.IsPassword) continue; named++; if (TextTools.Norm(n).Contains(norm)) { found = true; break; } }
                        if (found) r = true; else if (named >= 8) r = false;
                        else if (Settings.Current.ReadPixels && unchecked(Environment.TickCount - pixelsAt) > 14000) { pixelsAt = Environment.TickCount; r = InPixels(h, norm); }       // a window that shows nothing else
                    }
                    finally { Spent += ThreadMs() - t; }
                }, 6000, null);
            }
            catch (InvalidOperationException) { } catch (TimeoutException) { }
            return r;
        }
        static bool? InPixels(IntPtr h, string norm)
        {
            if (Native.IsIconic(h)) return null; Native.RECT b = Native.Bounds(h); if (b.Width < 20 || b.Height < 20) return null;
            using (var p = new Bitmap(b.Width, b.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb)) { using (Graphics g = Graphics.FromImage(p)) { IntPtr dc = g.GetHdc(); try { if (!Native.PrintWindow(h, dc, 2)) return null; } finally { g.ReleaseHdc(dc); } } List<OcrLine> l = PixelReader.Read(p, 0, 0, null); if (l == null) return null; foreach (OcrLine x in l) if (TextTools.Norm(x.Text).Contains(norm)) return true; return false; }
        }
    }

    // ==================================================================================================================

    /// <summary>Programs that render, their names for the user, and how people call them.</summary>
    internal sealed class Renderer
    {
        public string Name; public string[] Files, Said; public bool Alone;           // Alone: it does nothing else and ends when it is done
        static Renderer Of(string name, string files, string said, bool alone) { return new Renderer { Name = name, Files = files.Split('|'), Said = said.Split('|'), Alone = alone }; }
        public static readonly Renderer[] All = {
            Of("Media Encoder", "adobe media encoder", "media encoder|adobe media encoder|encoder|ame|medya kodlayici", false), Of("Premiere Pro", "adobe premiere pro|adobe premiere pro (beta)", "premiere|premiere pro|adobe premiere|adobe premiere pro|premier|premier pro", false), Of("After Effects", "afterfx|afterfx (beta)", "after effects|after effect|adobe after effects|after efekt|after", false),
            Of("aerender", "aerender", "aerender", true), Of("ffmpeg", "ffmpeg", "ffmpeg", true), Of("HandBrake", "handbrakecli|handbrake.worker", "handbrake cli", true), Of("HandBrake", "handbrake", "handbrake|hand brake", false), Of("Blender", "blender", "blender|blendır", false), Of("DaVinci Resolve", "resolve", "resolve|davinci|davinci resolve|da vinci", false),
            Of("CapCut", "capcut", "capcut|cap cut", false), Of("Filmora", "wondershare filmora|filmora", "filmora", false), Of("Vegas", "vegas180|vegas190|vegas200|vegas210|vegas220", "vegas|vegas pro", false), Of("Cinema 4D", "cinema 4d", "cinema 4d|cinema", false), Of("Shotcut", "shotcut|melt", "shotcut", false), Of("Kdenlive", "kdenlive|kdenlive_render", "kdenlive", false), Of("Topaz Video", "topaz video ai|topaz video", "topaz|topaz video", false) };
        public static Renderer Called(string norm) { foreach (Renderer r in All) foreach (string s in r.Said) if (norm == s || norm.Length > s.Length && Phrases.Names(norm, s)) return r; return null; }
        public static Renderer Running(string file) { foreach (Renderer r in All) if (Array.IndexOf(r.Files, file) >= 0) return r; return null; }
    }

    internal enum End { None, Done, Unsure, Failed, Notice }
    internal struct Verdict { public End End; public string Text; public Verdict(End e, string t) { End = e; Text = t; } }

    /// <summary>One thing that is watched. Look is called again and again; it decides from what it sees now and what it saw before.</summary>
    internal abstract class Job
    {
        public string Kind, Title; public Errand Then; public long Began; protected bool noticed;
        public abstract Verdict Look(Sights s, long now);
        /// <summary>The computer slept: nothing moved meanwhile, and that says nothing.</summary>
        public virtual void Woke(long now) { }
        /// <summary>How it stands, for "neyi izliyorsun".</summary>
        public virtual string State { get { return ""; } }
        /// <summary>Close to the end, so it is worth to look more often.</summary>
        public virtual bool Close { get { return false; } }
        protected static readonly Verdict Going = new Verdict(End.None, null);
        protected Verdict Notice(string tr, string en) { if (noticed) return Going; noticed = true; return new Verdict(End.Notice, Settings.L(tr, en)); }
        protected static Verdict Done(string tr, string en) { return new Verdict(End.Done, Settings.L(tr, en)); }
        protected static Verdict Unsure(string tr, string en) { return new Verdict(End.Unsure, Settings.L(tr, en)); }
        internal static string Short(string path) { return FileFinder.Shown(Path.GetFileName(path), 60); }
        static readonly Regex percent = new Regex(@"(?<![\d.,])(?:%\s?(\d{1,3})(?:[.,]\d+)?|(\d{1,3})(?:[.,]\d+)?\s?%)(?!\d)", RegexOptions.CultureInvariant);
        /// <summary>"%35 tamamlandı", "35% complete". null: no such number.</summary>
        internal static double? InTitle(string title) { Match m = percent.Match(title ?? ""); int n; return m.Success && int.TryParse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, out n) && n <= 100 ? n : (double?)null; }
    }

    /// <summary>Downloads of a browser: a file with an ending such as .crdownload that becomes the finished file.</summary>
    internal sealed class DownloadJob : Job
    {
        sealed class Part { public string Path, Final; public long Size, GrewAt; public int Missing; public bool Over, Lost; }
        readonly List<Part> parts = new List<Part>(); readonly Dictionary<string, Dictionary<string, long>> before = new Dictionary<string, Dictionary<string, long>>(StringComparer.OrdinalIgnoreCase);

        public DownloadJob(Sights s, List<string> files, long now)
        {
            Kind = "download"; foreach (string f in files) { string d = Path.GetDirectoryName(f); if (!before.ContainsKey(d)) before[d] = s.FilesIn(d); parts.Add(new Part { Path = f, Size = s.SizeOf(f), GrewAt = now }); }
            string name = parts.Count == 1 ? Clean(parts[0].Path) : null; Title = parts.Count > 1 ? Settings.L(parts.Count + " indirme", parts.Count + " downloads") : name == null ? Settings.L("indirme", "download") : Settings.L("indirme", "download") + Settings.Aside(name);
        }
        /// <summary>The name it will have; null while the browser has not decided ("Unconfirmed 1234.crdownload").</summary>
        static string Clean(string path) { string n = Path.GetFileNameWithoutExtension(path); return Path.GetExtension(n) == "" || Regex.IsMatch(n, @"^(Unconfirmed|Onaylanmadı|Doğrulanmamış) \d+", RegexOptions.IgnoreCase) ? null : Short(n); }
        public override string State { get { double b = 0; foreach (Part p in parts) b += Math.Max(0, p.Size); return Settings.L(Instant.SizeText(b) + " indi", Instant.SizeText(b) + " so far"); } }

        public override Verdict Look(Sights s, long now)
        {
            bool all = true, stuck = true; foreach (Part p in parts)
            {
                if (p.Over) continue; long n = s.SizeOf(p.Path);
                if (n >= 0) { p.Missing = 0; if (n != p.Size) { p.Size = n; p.GrewAt = now; noticed = false; } if (now - p.GrewAt < 90000) stuck = false; all = false; continue; }
                stuck = false; string final = Finished(s, p); if (final != null) { p.Final = final; p.Over = true; continue; }
                string moved = Renamed(s, p); if (moved != null) { p.Path = moved; p.Missing = 0; all = false; continue; } if (++p.Missing >= 3) { p.Over = p.Lost = true; continue; } all = false;       // some browsers need a moment between the two names
            }
            if (!all) return stuck ? Notice("İndirme bir süredir ilerlemiyor. İzlemeye devam ediyorum.", "The download has not moved for a while. I keep watching.") : Going;
            var good = parts.FindAll(delegate(Part p) { return !p.Lost; }); if (good.Count == 0) return Unsure("İndirme durdu ama bitmiş dosyayı bulamadım. İptal edilmiş olabilir.", "The download stopped, but I cannot find the finished file. It may have been cancelled.");
            string names = good.Count == 1 ? Short(good[0].Final) : null; if (good.Count < parts.Count) return Unsure(good.Count + " indirme bitti, " + (parts.Count - good.Count) + " tanesinin dosyasını bulamadım.", good.Count + " downloads are done. For " + (parts.Count - good.Count) + " of them I cannot find the file.");
            return names != null ? Done("İndirme bitti: " + names, "Download finished: " + names) : Done(good.Count + " indirmenin hepsi bitti.", "All " + good.Count + " downloads are finished.");
        }
        string Finished(Sights s, Part p)
        {
            string d = Path.GetDirectoryName(p.Path), own = Path.Combine(d, Path.GetFileNameWithoutExtension(p.Path)); long n = s.SizeOf(own); var old = before[d]; long had; if (n > 0 && n >= p.Size * 0.95 && !Sights.IsUnfinished(own) && !(old.TryGetValue(Path.GetFileName(own), out had) && had == n)) return own;      // an old file of that name may lie there until the new one is complete
            if (Path.GetExtension(p.Path).Equals(".crdownload", StringComparison.OrdinalIgnoreCase) && Clean(p.Path) != null) return null;                      // Chrome has settled the name: another new file is another download
            string best = null; long size = -1; foreach (var f in s.FilesIn(d)) { long was; if (Sights.IsUnfinished(f.Key) || f.Value <= 0 || f.Value < p.Size * 0.95 || old.TryGetValue(f.Key, out was) && was == f.Value || parts.Exists(delegate(Part x) { return x.Final != null && Path.GetFileName(x.Final).Equals(f.Key, StringComparison.OrdinalIgnoreCase); })) continue; if (best == null || f.Value < size) { best = f.Key; size = f.Value; } }
            return best == null ? null : Path.Combine(d, best);          // the smallest that fits: it was as big as the part when that was seen last
        }
        /// <summary>"Unconfirmed 1.crdownload" gets its real name while it still loads.</summary>
        string Renamed(Sights s, Part p)
        {
            foreach (string f in s.Unfinished()) if (Path.GetDirectoryName(f).Equals(Path.GetDirectoryName(p.Path), StringComparison.OrdinalIgnoreCase) && !parts.Exists(delegate(Part x) { return x.Path.Equals(f, StringComparison.OrdinalIgnoreCase); }) && !before[Path.GetDirectoryName(f)].ContainsKey(Path.GetFileName(f)) && s.SizeOf(f) >= p.Size) return f; return null;
        }
        public override void Woke(long now) { foreach (Part p in parts) p.GrewAt = now; }
        public override bool Close { get { return parts.Exists(delegate(Part p) { return p.Missing > 0; }); } }
    }

    /// <summary>How hard some processes work, and since when they rest.</summary>
    internal sealed class Load
    {
        readonly Dictionary<int, double> last = new Dictionary<int, double>(); long at = -1; public double Now, Top; public long QuietSince = -1;
        /// <summary>Processor cores in use since the last call; negative the first time.</summary>
        public double Measure(Sights s, ICollection<int> pids, long now)
        {
            double sum = 0; foreach (int p in pids) { double v = s.Processor(p), was; if (v < 0) { last.Remove(p); continue; } if (last.TryGetValue(p, out was)) sum += Math.Max(0, v - was); last[p] = v; }
            double span = (now - at) / 1000.0; bool first = at < 0; at = now; if (first || span <= 0) return -1; Now = sum / span; Top = Math.Max(Top, Now); return Now;
        }
        /// <summary>Much less than while it worked. A program that waits still needs a little.</summary>
        public bool Low { get { return Now < Math.Max(0.12, Math.Min(0.6, Top * 0.2)); } }
        public void Woke() { QuietSince = at = -1; }
        public void Rest(bool quiet, long now) { if (!quiet) QuietSince = -1; else if (QuietSince < 0) QuietSince = now; }
        public long Quiet(long now) { return QuietSince < 0 ? 0 : now - QuietSince; }
    }

    /// <summary>A render or an export. Proof of the end: the log of Media Encoder, a finished file that nobody holds, or a program of its own that ended without a fault.</summary>
    internal sealed class RenderJob : Job
    {
        readonly Renderer program; readonly List<int> roots = new List<int>(); readonly HashSet<int> pids = new HashSet<int>(); readonly Load load = new Load();
        long logAt = -1, pidsAt = long.MinValue / 2, filesAt = long.MinValue / 2, fileAt, waitingSince = -1; int good, faulty, failed; bool logRuns, stopped, paused, log; bool adobe;
        string file; long size = -1; Dictionary<string, long> fresh; IntPtr dialog; bool dialogOver, soft;

        public RenderJob(Renderer r) { program = r; Kind = "render"; adobe = r.Name == "Media Encoder" || r.Name == "Premiere Pro" || r.Name == "After Effects"; Title = Settings.L("render", "render") + Settings.Aside(r.Name); }
        public Renderer Program { get { return program; } }
        /// <summary>There is something that will prove the end.</summary>
        public bool Certain { get { return program.Alone || logRuns || file != null || dialog != IntPtr.Zero; } }
        public bool Busy { get { return load.Now >= 0.5; } }
        public double Work { get { return load.Now; } }
        public bool Waiting { get { return waitingSince >= 0; } }
        public string File { get { return file; } }
        public override string State { get { return Waiting ? Settings.L("başlamasını bekliyorum", "waiting for it to start") : file != null && size > 0 ? Short(file) + ", " + Instant.SizeText(size) : ""; } }
        public override bool Close { get { return load.QuietSince >= 0 || dialogOver; } }
        public override void Woke(long now) { load.Woke(); fileAt = now; }
        /// <summary>Nothing runs yet. From now on only something certain counts as the start: editing keeps a program busy, too.</summary>
        public void Await(long now) { waitingSince = now; }
        /// <summary>It works hard, but nothing shows that it is a render.</summary>
        public void Guess() { soft = true; }

        /// <summary>The first two looks, a second or so apart: does it work, and at what? The log speaks of Media Encoder, and of Premiere only when that one is not open.</summary>
        public void Begin(Sights s, long now) { logAt = -1; log = program.Name == "Media Encoder" || program.Name == "Premiere Pro" && !s.Programs().Exists(delegate(Proc p) { return p.Name == "adobe media encoder"; }); if (log) foreach (LogMark m in s.Log(ref logAt)) logRuns = m == LogMark.Started || logRuns && m != LogMark.Stopped && m != LogMark.Paused; Family(s, now); load.Measure(s, pids, now); Files(s, now); dialog = s.Dialog(roots); }
        public void Second(Sights s, long now) { load.Measure(s, pids, now); if (logRuns && !Busy) logRuns = load.Now >= 0.15; Files(s, now); if (load.Now < 0.25) dialog = IntPtr.Zero; }

        void Family(Sights s, long now)
        {
            if (now - pidsAt < 20000) return; pidsAt = now; var all = s.Programs(); if (roots.Count == 0) foreach (Proc p in all) if (Array.IndexOf(program.Files, p.Name) >= 0) roots.Add(p.Id); pids.Clear(); foreach (int r in roots) pids.Add(r);
            if (adobe) foreach (Proc p in all) if (p.Name == "dynamiclinkmanager" || p.Name == "pproheadless") pids.Add(p.Id); bool more = true; while (more) { more = false; foreach (Proc p in all) if (p.Parent != 0 && pids.Contains(p.Parent) && Renderer.Running(p.Name) == null && pids.Add(p.Id)) more = true; }
        }
        /// <summary>Looks for the file that it writes: a film that grows and is held by this program.</summary>
        void Files(Sights s, long now)
        {
            if (file != null) return; if (fresh != null && now - filesAt < 700) return; filesAt = now; var next = new Dictionary<string, long>();
            foreach (string f in s.FreshMedia()) { long n = s.SizeOf(f), was; next[f] = n; if (n <= 0 || fresh == null || !(fresh.TryGetValue(f, out was) && was < n) && fresh.ContainsKey(f)) continue; List<int> u = s.UsersOf(f); if (u != null && u.Exists(delegate(int p) { return pids.Contains(p); })) { file = f; size = n; fileAt = now; Title = Settings.L("render", "render") + Settings.Aside(program.Name + Settings.Comma + Short(f)); break; } }
            fresh = next;
        }

        public override Verdict Look(Sights s, long now)
        {
            Family(s, now); if (load.Measure(s, pids, now) < 0) return Going; bool moved = false;
            if (log) foreach (LogMark m in s.Log(ref logAt)) { moved = true; paused = m == LogMark.Paused; if (m == LogMark.Started) { logRuns = true; stopped = false; Awake(); } else if (m == LogMark.Good) good++; else if (m == LogMark.Faulty) faulty++; else if (m == LogMark.Failed) failed++; else if (m == LogMark.Stopped) { stopped = true; logRuns = false; } else if (m == LogMark.Paused) { logRuns = false; return Notice("Render duraklatıldı. Devam edince izlemeyi sürdürürüm.", "The render was paused. I'll go on watching when it continues."); } }
            if (stopped && !Waiting) return ByLog();
            int? code; int gone = 0; bool told = true; foreach (int r in roots) if (s.Ended(r, out code)) { gone++; told &= code.HasValue; if (program.Alone && code.HasValue && code.Value != 0) return new Verdict(End.Failed, Settings.L("Render bir hatayla durdu (" + program.Name + ").", "The render stopped with an error (" + program.Name + ").")); }
            if (gone == roots.Count) { if (Waiting) return Unsure(program.Name + " kapandı, render başlamadı.", program.Name + " was closed before a render started."); return program.Alone && told ? Finished() : good > 0 && failed + faulty == 0 ? Finished() : Unsure(program.Name + " kapandı. Render bitti mi emin değilim.", program.Name + " was closed. I am not sure whether the render finished."); }

            if (file == null && (Waiting || soft || now - Began < 120000 || load.Low) && now - filesAt >= (Waiting ? 8000 : 4000)) { Files(s, now); if (file != null) Awake(); }
            if (file != null)
            {
                long n = s.SizeOf(file); if (n < 0) { string other = Sibling(s); if (other != null) { file = other; n = s.SizeOf(other); } else if (good == 0 && now - fileAt > 6000) return Unsure("Render durdu, yazdığı dosya da ortada yok. Yarıda kalmış olabilir.", "The render stopped and its file is gone. It may have been cancelled."); } else fileAt = now;
                if (n >= 0 && n != size) { size = n; moved = true; }
            }
            IntPtr d = s.Dialog(roots); if (dialog == IntPtr.Zero) { if (d != IntPtr.Zero && !load.Low && !Waiting) dialog = d; } else if (d != dialog) { dialogOver = true; if (d != IntPtr.Zero && load.Low) return Unsure(program.Name + " bir pencere açtı. Render bitmiş ya da takılmış olabilir, bir bak.", program.Name + " opened a window. The render may be finished or stuck, have a look."); }

            if (Waiting) { if (logRuns || file != null) Awake(); else if (now - waitingSince > 900000) return Unsure("Render başlamadı, izlemeyi bıraktım.", "No render started, so I stopped watching."); else return Going; }
            load.Rest(load.Low && !moved, now); long quiet = load.Quiet(now); if (quiet == 0) { noticed = false; return Going; } if (paused) return Going;
            if (good > 0 && !logRuns || good > 0 && quiet > 60000) return ByLog();      // while the queue runs, the next file may take long to load
            if (logRuns) return quiet > 90000 ? Notice("Render bir süredir ilerlemiyor gibi. İzlemeye devam ediyorum.", "The render does not seem to move. I keep watching.") : Going;
            if (file != null && quiet >= 10000)
            {
                List<int> u = s.UsersOf(file); bool heldBy = u != null && u.Exists(delegate(int p) { return pids.Contains(p); }); if (u != null && !heldBy && size > 0) return Finished(); if (quiet > 600000) return Unsure("Render durdu ama bitti mi emin değilim.", "The render stopped, but I am not sure it finished.");
                return quiet > 60000 ? Notice("Render durmuş gibi, dosyası hâlâ açık. İzlemeye devam ediyorum.", "The render seems to have stopped with its file still open. I keep watching.") : Going;
            }
            // The window of an export goes away at its end and when the user cancels it.
            if (file == null && dialogOver && quiet >= 4000) return Unsure("Dışa aktarma penceresi kapandı. İptal etmediysen render bitti.", "The export window has closed. Unless you cancelled it, the render is finished.");
            return file == null && quiet >= 25000 ? Unsure(soft ? program.Name + " durdu. Render'sa bitmiş olabilir ama emin değilim." : "Render durdu ama bitti mi emin değilim. Bir bak istersen.", soft ? program.Name + " has calmed down. If it was a render, it may be finished, but I am not sure." : "The render stopped, but I am not sure it finished. Have a look.") : Going;
        }
        void Awake() { waitingSince = -1; soft = false; }
        string Sibling(Sights s)
        {
            string d = Path.GetDirectoryName(file), stem = Path.GetFileNameWithoutExtension(file); foreach (string e in new[] { ".mp4", ".mov", ".mxf", ".mkv", ".avi", ".wmv", ".webm" }) { string f = Path.Combine(d, stem + e); if (!f.Equals(file, StringComparison.OrdinalIgnoreCase) && s.SizeOf(f) > 0) return f; } return null;       // picture and sound are written apart and then joined
        }
        Verdict Finished() { return file == null ? Done("Render bitti.", "The render is finished.") : Done("Render bitti: " + Short(file), "The render is finished: " + Short(file)); }
        Verdict ByLog()
        {
            if (failed > 0) return new Verdict(End.Failed, good > 0 ? Settings.L("Render durdu: " + good + " dosya tamam, " + failed + " tanesi olmadı.", "The render stopped: " + good + " files are fine, " + failed + " failed.") : Settings.L("Render tamamlanamadı. Media Encoder hata verdi ya da durduruldu.", "The render was not completed. Media Encoder reported an error or was stopped."));
            if (faulty > 0) return new Verdict(End.Failed, Settings.L("Render bitti ama Media Encoder hata bildirdi. Dosyaya bir bak.", "The render ended, but Media Encoder reported errors. Check the file.")); if (good == 0) return Unsure("Render durduruldu, bitmemiş olabilir.", "The render was stopped and may not be finished.");
            return good > 1 ? Done("Render bitti, " + good + " dosya hazır.", "The render is finished, " + good + " files are ready.") : Finished();
        }
    }

    /// <summary>A window that shows how far it is: a percentage in its title or a progress bar. Copying in Explorer is one of them.</summary>
    internal sealed class PercentJob : Job
    {
        readonly List<IntPtr> windows; readonly bool copy; readonly int wanted; readonly Dictionary<IntPtr, bool> inTitle = new Dictionary<IntPtr, bool>(); double last = -1, rate; long lastAt = -1, movedAt; int missing; readonly double first;
        /// <summary>wanted: 0 for the end, else the percentage to wait for.</summary>
        public PercentJob(Sights s, List<IntPtr> w, bool copying, int wantedPercent, string title, long now) { windows = w; copy = copying; wanted = wantedPercent; Kind = copying ? "copy" : "window"; Title = title; movedAt = now; double? p = Read(s); if (p != null) { last = p.Value; lastAt = now; } first = last; }
        public bool Sees { get { return copy || last >= 0 || moving; } }
        public double Percent { get { return last; } }
        public override string State { get { return last >= 0 ? Settings.L("yüzde " + (int)last, (int)last + "%") : ""; } }
        public override bool Close { get { return last > 85 || missing > 0; } }
        bool moving;                                         // a bar that only moves and tells no number
        double? Read(Sights s) { double? least = null; foreach (IntPtr h in windows) { if (!s.Open(h)) continue; double? p = Job.InTitle(s.Title(h)); if (p == null && !copy) p = s.Progress(h); if (p == -1) { moving = true; p = null; if (least == null) continue; } if (p != null && (least == null || p < least)) least = p; } return least; }
        public override void Woke(long now) { movedAt = lastAt = now; rate = 0; }
        /// <summary>Where it would be by now at the speed it had: the last look may be some seconds old. A number that stood still for longer was stuck.</summary>
        double Expected(long now) { return last < 0 ? -1 : now - lastAt > 15000 ? last : last + rate * (now - lastAt); }

        public override Verdict Look(Sights s, long now)
        {
            windows.RemoveAll(delegate(IntPtr h) { return windows.Count > 1 && !s.Open(h); }); bool open = windows.Exists(s.Open); moving = false; double? p = open ? Read(s) : null;
            if (p != null) { missing = 0; if (p.Value != last) { if (p.Value > last && lastAt >= 0 && now > lastAt) rate = (p.Value - last) / (now - lastAt); last = p.Value; movedAt = now; noticed = false; lastAt = now; } }
            if (wanted > 0 && last >= wanted) return Done("Yüzde " + wanted + " oldu.", "It has reached " + wanted + "%."); if (p != null && p.Value >= 100 && wanted == 0) { if (++missing >= 2) return Finished(); return Going; }
            if (p != null || moving) return now - movedAt > 180000 && p != null ? Notice("Bir süredir yüzde " + (int)last + " görünüyor. İzlemeye devam ediyorum.", "It has been at " + (int)last + "% for a while. I keep watching.") : Going;
            if (open && ++missing < 2) return Going; if (Expected(now) >= 95 && last >= first) return Finished();
            return copy ? Unsure("Kopyalama penceresi kapandı ama bitti mi emin değilim" + (last >= 0 ? ", son gördüğümde yüzde " + (int)last + " idi." : "."), "The copy window closed, but I am not sure it finished" + (last >= 0 ? "; it was at " + (int)last + "% when I last looked." : "."))
                : open ? Unsure("İlerleme çubuğu kayboldu. Bitmiş olabilir ama emin değilim.", "The progress bar is gone. It may be finished, but I am not sure.") : Unsure("Pencere kapandı. İş bitti mi emin değilim.", "The window was closed. I am not sure the work finished.");
        }
        Verdict Finished() { return copy ? Done("Kopyalama bitti.", "Copying is finished.") : Done("Bitti: " + Title, "Finished: " + Title); }
    }

    /// <summary>A program that works hard without showing how far it is. Its rest is told, never as a certain end.</summary>
    internal sealed class BusyJob : Job
    {
        readonly int pid; readonly Load load = new Load(); readonly HashSet<int> pids = new HashSet<int>(); long pidsAt = long.MinValue / 2;
        public BusyJob(int process, string title) { pid = process; Kind = "window"; Title = title; }
        public double Measure(Sights s, long now) { if (now - pidsAt > 20000) { pidsAt = now; pids.Clear(); pids.Add(pid); var all = s.Programs(); bool more = true; while (more) { more = false; foreach (Proc p in all) if (p.Parent != 0 && pids.Contains(p.Parent) && pids.Add(p.Id)) more = true; } } return load.Measure(s, pids, now); }
        public override bool Close { get { return load.QuietSince >= 0; } }
        public override void Woke(long now) { load.Woke(); }
        public override Verdict Look(Sights s, long now)
        {
            int? code; if (s.Ended(pid, out code)) return code.HasValue && code.Value != 0 ? new Verdict(End.Failed, Settings.L(Title + " bir hatayla kapandı.", Title + " ended with an error.")) : Unsure(Title + " kapandı. İşi bitti mi emin değilim.", Title + " was closed. I am not sure its work finished.");
            if (Measure(s, now) < 0) return Going; load.Rest(load.Low, now); return load.Quiet(now) >= 25000 ? Unsure(Title + " artık çalışmıyor gibi. İşi bitmiş olabilir ama emin değilim.", Title + " seems to be at rest. Its work may be finished, but I am not sure.") : Going;
        }
    }

    /// <summary>Until a text appears in a window.</summary>
    internal sealed class TextJob : Job
    {
        readonly IntPtr window; readonly string norm, text; public TextJob(IntPtr h, string t) { window = h; text = t; norm = TextTools.Norm(t); Kind = "text"; Title = Settings.Quote(t); }
        public bool There(Sights s) { return s.Shows(window, norm) == true; }
        public override Verdict Look(Sights s, long now) { if (!s.Open(window)) return Unsure("Pencere kapandı, “" + text + "” yazısını görmedim.", "The window was closed, I did not see “" + text + "”."); return There(s) ? Done("“" + text + "” yazısı çıktı.", "“" + text + "” has appeared.") : Going; }
    }

    internal sealed class ClosedJob : Job
    {
        readonly IntPtr window; public ClosedJob(IntPtr h, string t) { window = h; Kind = "closed"; Title = t; }
        public override Verdict Look(Sights s, long now) { return s.Open(window) ? Going : Done(Title + " kapandı.", Title + " was closed."); }
    }

    // ==================================================================================================================

    /// <summary>What a sentence wants to have watched. Kind: download, render, copy, transfer, window, percent, text, closed.</summary>
    internal sealed class WatchWish { public string Kind = "", Program, Text; public int Percent; public Errand Then; public Renderer Renderer; }

    /// <summary>Watches several things at once on one quiet thread that exists only while there are any.</summary>
    public sealed class Watcher : IDisposable
    {
        internal const int Most = 8; const double Share = 0.0025;         // of one processor core, on average
        internal Sights Look = new Sights(); internal Func<long> Clock = delegate { return Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency; };
        internal Action<string> News = delegate { }; internal Action<string, string> Do = delegate { };
        internal Func<string, IntentContext, Errand> Errands; internal Func<long> OthersTalkedAt = delegate { return long.MinValue / 2; };
        internal bool ByHand;                                // the tests call Check themselves

        readonly object gate = new object(), looking = new object(); readonly List<Job> jobs = new List<Job>(); Thread thread; bool closed; long lastLook = -1, startedAt = long.MinValue / 2; Job started;

        /// <summary>Something is watched that needs the computer to go on.</summary>
        public bool Any { get { lock (gate) return jobs.Count > 0; } }

        void Add(Job j)
        {
            j.Began = Clock(); lock (gate) { if (closed) return; jobs.Add(j); started = j; startedAt = j.Began; if (thread == null && !ByHand) { thread = new Thread(Watch) { IsBackground = true, Name = "Suzul watch", Priority = ThreadPriority.BelowNormal }; thread.SetApartmentState(ApartmentState.MTA); thread.Start(); } else Monitor.PulseAll(gate); }
        }
        void Watch()
        {
            double cost = 0;
            while (true)
            {
                int wait = 2000; double before = Sights.ThreadMs() + Look.Spent; try { wait = Check(); } catch (Exception e) { ErrorLog.Write("watch", e); }
                // What a look costs decides how often there is one. The clock of Windows only counts in steps of 15 ms, so single looks say little.
                cost = cost * 0.8 + (Sights.ThreadMs() + Look.Spent - before) * 0.2; wait = Math.Max(wait, (int)Math.Min(15000, cost / Share));
                lock (gate) { if (closed || jobs.Count == 0) { thread = null; break; } Monitor.Wait(gate, wait); if (closed || jobs.Count == 0) { thread = null; break; } }
            }
            Release();
        }
        /// <summary>Lets go of the programs that were looked at. A handle that is kept would later speak for another program with the same number.</summary>
        void Release() { lock (looking) { lock (gate) if (jobs.Count > 0) return; Look.Forget(); } }

        /// <summary>One look at everything. Returns how long the next one can wait.</summary>
        internal int Check()
        {
            List<Job> now; lock (gate) now = new List<Job>(jobs); int wait = 10000; long t = Clock(); bool slept = lastLook >= 0 && t - lastLook > 60000 && now.Count > 0; lastLook = t;
            foreach (Job j in now)
            {
                Verdict v; lock (looking) try { if (slept) j.Woke(t); v = j.Look(Look, t); } catch (Exception e) { ErrorLog.Write("watch " + j.Kind, e); v = new Verdict(End.Unsure, Settings.L(Up(j.Title) + ": artık izleyemiyorum. ", Up(j.Title) + ": I cannot watch it any more. ") + e.Message); }
                long age = t - j.Began; wait = Math.Min(wait, j.Close || age < 20000 ? 2000 : age < 120000 ? 3000 : age < 900000 ? 5000 : 8000); if (v.End == End.None) continue; lock (gate) if (!jobs.Contains(j)) continue;       // told to stop meanwhile
                if (v.End != End.Notice) lock (gate) jobs.Remove(j); Tell(j, v);
            }
            return wait;
        }
        void Tell(Job j, Verdict v)
        {
            string t = v.Text; bool goes = v.End == End.Done; if (j.Then != null && v.End != End.Notice && !goes) t += "\n" + Errand.Quoted(j.Then.Words) + Settings.L(" yapılmadı.", " was not done."); News(t); if (goes && j.Then != null) Do(j.Then.Words, j.Then.Agreed);
        }
        static string Up(string s) { return s.Length == 0 ? s : s.Substring(0, 1).ToUpper(Settings.Culture) + s.Substring(1); }

        // ---- starting ------------------------------------------------------------------------------------------------
        /// <summary>Finds what is meant. The job, or a sentence that says why there is none. Takes a second or two, because work can only be seen over time.</summary>
        Job Find(WatchWish w, out string reply)
        {
            reply = null; lock (looking)
            {
                IntPtr front = Look.Front(); string kind = w.Kind; if (kind == "transfer") kind = Look.Copying().Count > 0 ? "copy" : "render";
                if (kind == "download") { var l = Look.Unfinished(); if (l.Count > 0) return new DownloadJob(Look, l, Clock()); reply = Settings.L("Şu an süren bir indirme göremiyorum. Bir programın içinde iniyorsa o pencere öndeyken “bu bitince haber ver” de.", "I see no download in progress. If it is inside a program, say “tell me when this is done” with that window in front."); return null; }
                if (kind == "copy") { var l = Look.Copying(); if (l.Count > 0) return new PercentJob(Look, l, true, 0, Settings.L("kopyalama", "copying"), Clock()); reply = Settings.L("Şu an süren bir kopyalama göremiyorum.", "I see nothing being copied."); return null; }
                if (kind == "render") return Render(w.Renderer, out reply);
                IntPtr h = w.Program != null ? Look.Named(w.Program) : front; if (h == IntPtr.Zero || !Look.Open(h)) { reply = w.Program != null ? Settings.L(w.Program + " açık değil.", w.Program + " is not open.") : Settings.L("İzleyecek bir pencere bulamadım.", "I found no window to watch."); return null; }
                if (Look.Private(h) && kind == "window") foreach (Proc p in Look.Programs()) { Renderer own = Renderer.Running(p.Name); if (own != null && own.Alone) return Render(own, out reply); }      // ffmpeg in a terminal: the program is asked, the terminal is not read
                if (Look.Private(h)) { reply = Settings.L("Bu özel bir pencere, ona bakmıyorum.", "This is a private window, I do not look at it."); return null; } string file = Look.ProgramOf(h), name = w.Program ?? Name(h, file);
                if (kind == "closed") return new ClosedJob(h, name);
                if (kind == "text") { var j = new TextJob(h, w.Text); if (!j.There(Look)) return j; reply = Settings.L("“" + w.Text + "” zaten yazıyor.", "“" + w.Text + "” is there already."); return null; }
                if (kind == "percent" && w.Percent < 100 || kind != "percent" && kind != "window") { var p = new PercentJob(Look, new List<IntPtr> { h }, false, w.Percent, name, Clock()); if (p.Percent >= w.Percent) { reply = Settings.L("Zaten yüzde " + (int)p.Percent + ".", "It is at " + (int)p.Percent + "% already."); return null; } if (p.Percent >= 0) return p; reply = Settings.L("Bu pencerede yüzde kaç olduğunu göremiyorum.", "I cannot see a percentage in this window."); return null; }
                // "Bu bitince": whatever this window is busy with
                Renderer r = Renderer.Running(file); if (r != null) return Render(r, out reply); if (Look.Copying().Contains(h)) return new PercentJob(Look, new List<IntPtr> { h }, true, 0, Settings.L("kopyalama", "copying"), Clock());
                var shown = new PercentJob(Look, new List<IntPtr> { h }, false, 0, name, Clock()); if (shown.Sees) return shown; bool browser = Safety.IsBrowser(file); if (browser || file == "explorer") { var l = Look.Unfinished(); if (l.Count > 0) return new DownloadJob(Look, l, Clock()); if (Look.Copying().Count > 0) return new PercentJob(Look, Look.Copying(), true, 0, Settings.L("kopyalama", "copying"), Clock()); }
                if (!browser) { var b = new BusyJob(Look.PidOf(h), name); b.Measure(Look, Clock()); Look.Pause(1300); if (b.Measure(Look, Clock()) >= 0.35) return b; }
                reply = Settings.L("Bu pencerede izleyecek bir ilerleme göremiyorum. “Render bitince” ya da “indirme bitince haber ver” diyebilirsin.", "I see nothing in this window that is making progress. You can say “when the render is done” or “when the download is done”."); return null;
            }
        }
        string Name(IntPtr h, string file) { string t = Look.Title(h); int i = t.LastIndexOf(" - ", StringComparison.Ordinal); if (i > 0) t = t.Substring(i + 3); return t.Trim().Length == 0 ? file : FileFinder.Shown(t.Trim(), 40); }

        Job Render(Renderer wanted, out string reply)
        {
            reply = null; var found = new List<RenderJob>(); foreach (Proc p in Look.Programs()) { Renderer r = Renderer.Running(p.Name); if (r != null && (wanted == null || r.Name == wanted.Name) && !found.Exists(delegate(RenderJob x) { return x.Program == r; })) found.Add(new RenderJob(r)); }
            if (found.Count == 0) { reply = wanted == null ? Settings.L("Şu an süren bir render göremiyorum.", "I see no render in progress.") : Settings.L(wanted.Name + " açık değil.", wanted.Name + " is not open."); return null; }
            foreach (RenderJob j in found) j.Begin(Look, Clock()); Look.Pause(1300); foreach (RenderJob j in found) j.Second(Look, Clock());
            RenderJob best = null; foreach (RenderJob j in found) if (j.Certain && (best == null || !best.Certain || j.Work > best.Work)) best = j; if (best != null) return best;
            foreach (RenderJob j in found) if (j.Busy && (best == null || j.Work > best.Work)) best = j; if (best != null) { best.Guess(); return best; }
            best = found[0]; best.Await(Clock()); return best;
        }

        /// <summary>Begins to watch and says so. ask: for a command afterwards that needs a yes; it is asked now, because later nobody may be there.</summary>
        internal string Start(WatchWish w, Func<string, bool> ask)
        {
            lock (gate) if (jobs.Count >= Most) return Settings.L("Aynı anda en fazla " + Most + " şey izleyebilirim. “İzlemeyi bırak” diyerek yer açabilirsin.", "I can watch at most " + Most + " things at once. Say “stop watching” to make room.");
            string reply; Job j = Find(w, out reply); if (j == null) { Release(); return reply; } lock (gate) { Job same = jobs.Find(delegate(Job x) { return x.Kind == j.Kind && x.Title == j.Title; }); if (same != null && w.Then == null && same.Then == null) { Release(); return Settings.L("Onu zaten izliyorum, bitince söylerim.", "I am watching that already and will tell you."); } }
            if (w.Then != null && w.Then.Agreed != null && !ask(Settings.L("Bitince: ", "When it is done: ") + Errand.Whole(w.Then.Words) + Settings.L("\nO zaman yeniden sormadan yapayım mı?", "\nShall I do it then without asking again?"))) { Release(); return Settings.L("Tamam, izlemiyorum.", "OK, I am not watching."); } j.Then = w.Then; Add(j);
            var r = j as RenderJob; string then = w.Then == null ? Settings.L("söylerim", "tell you") : null, after = w.Then == null ? "" : Settings.L(" Bitince: ", " Afterwards: ") + Errand.Quoted(w.Then.Words);
            if (r != null && r.Waiting) return Settings.L(r.Program.Name + " açık ama şu an render yapmıyor gibi. Başlarsa izlerim, bitince söylerim.", r.Program.Name + " is open, but it does not seem to render now. When it starts, I will watch it and tell you when it is done.") + after;
            if (r != null && !r.Certain) return Settings.L(r.Program.Name + " yoğun çalışıyor, onu izliyorum. Durunca söylerim.", r.Program.Name + " is working hard, I am watching it. I will tell you when it stops.") + after;
            if (j is BusyJob) return Settings.L(j.Title + " çalışıyor, onu izliyorum. Durunca söylerim.", j.Title + " is working, I am watching it. I will tell you when it stops.") + after;
            string what = j is DownloadJob ? Settings.L("İndirmeyi", "the download") : r != null ? Settings.L("Render'ı", "the render") : j.Kind == "copy" ? Settings.L("Kopyalamayı", "the copying") : null, detail = r != null ? r.Program.Name + (r.File == null ? "" : " · " + Job.Short(r.File)) : j.Kind == "copy" ? j.State : "";
            if (j is TextJob) return Settings.L(j.Title + " yazısını bekliyorum, çıkınca söylerim.", "I am waiting for " + j.Title + " and will tell you when it appears.") + after; if (j is ClosedJob) return Settings.L("İzliyorum: " + j.Title + ". Kapanınca söylerim.", "I am watching " + j.Title + " and will tell you when it closes.") + after;
            if (what == null) return w.Percent > 0 ? Settings.L("İzliyorum: " + j.Title + ", şu an " + j.State + ". Yüzde " + w.Percent + " olunca söylerim.", "I am watching " + j.Title + ", now at " + j.State + ". I will tell you at " + w.Percent + "%.") + after : Settings.L("İzliyorum: " + j.Title + (j.State == "" ? "" : ", şu an " + j.State) + ". Bitince söylerim.", "I am watching " + j.Title + (j.State == "" ? "" : ", now at " + j.State) + ". I will tell you when it is done.") + after;
            return Settings.L(what + " izliyorum" + (detail == "" ? "" : " (" + detail + ")") + (then == null ? "." : ", bitince söylerim."), "I am watching " + what + (detail == "" ? "" : " (" + detail + ")") + (then == null ? "." : " and will tell you when it is done.")) + after;
        }

        /// <summary>The step "watch: render" or "watch: render | command".</summary>
        internal PutOff Postpone(string step, Errand understood)
        {
            int bar = step.IndexOf('|'); string what = (bar < 0 ? step : step.Substring(0, bar)).Trim(), words = bar < 0 ? null : step.Substring(bar + 1).Trim(), n = TextTools.Norm(what); if (words == "") words = null; if (words != null && words.Length > 200) throw new PlanException("the command is too long");
            var w = new WatchWish(); int p; Match m = Regex.Match(what, @"^(?:%\s*(\d{1,3})|(\d{1,3})\s*%)$"); if (n == "download" || n == "render" || n == "copy" || n == "window" || n == "closed") w.Kind = n; else if (n.StartsWith("text:", StringComparison.Ordinal) && what.Length > 6) { w.Kind = "text"; w.Text = what.Substring(what.IndexOf(':') + 1).Trim(' ', '"'); }
            else if (m.Success && int.TryParse(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, out p) && p > 0 && p <= 100) { w.Kind = p == 100 ? "window" : "percent"; w.Percent = p == 100 ? 0 : p; } else if (n.Length > 1) { w.Renderer = Renderer.Called(n); w.Kind = w.Renderer != null ? "render" : "window"; if (w.Renderer == null) w.Program = what; } else throw new PlanException("watch needs download, render, copy, window, closed, 50%, text: words, or the name of an open program");
            if (words != null) w.Then = understood ?? new Errand { Words = words, Claude = true };
            return new PutOff { Words = words, MustAsk = w.Then != null && w.Then.Agreed != null, Question = words == null ? null : Settings.L("Bitince: ", "When it is done: ") + Errand.Whole(words) + Settings.L("\nO zaman yeniden sormadan yapayım mı?", "\nShall I do it then without asking again?"), Do = delegate { return Start(w, delegate { return true; }); } };
        }

        public void Dispose() { Thread t; lock (gate) { closed = true; jobs.Clear(); t = thread; Monitor.PulseAll(gate); } if (t != null && t != Thread.CurrentThread) t.Join(1500); }

        // ---- list and stop -------------------------------------------------------------------------------------------
        string List()
        {
            List<Job> l; lock (gate) l = new List<Job>(jobs); if (l.Count == 0) return Settings.L("Şu an bir şey izlemiyorum. “Render bitince haber ver” diyebilirsin.", "I am not watching anything. You can say “tell me when the render is done”."); long now = Clock(); var b = new StringBuilder(l.Count == 1 ? Settings.L("İzliyorum: ", "I am watching: ") : Settings.L("İzlediklerim:", "I am watching:"));
            foreach (Job j in l) { string s = j.Title + (j.State == "" ? "" : " · " + j.State) + " · " + Settings.L(Timers.Span(Math.Max(60, (now - j.Began) / 60000 * 60)) + "dır", "for " + Timers.Span(Math.Max(60, (now - j.Began) / 60000 * 60))).Replace("saatdır", "saattir").Replace("gündır", "gündür") + (j.Then == null ? "" : Settings.L(" · sonra: ", " · then: ") + Errand.Quoted(j.Then.Words)); b.Append(l.Count == 1 ? s : "\n• " + s); } return b.ToString();
        }
        string Stop(string kind, bool last)
        {
            List<Job> gone; lock (gate) { gone = last ? jobs.FindAll(delegate(Job j) { return j == started; }) : jobs.FindAll(delegate(Job j) { return kind == null || j.Kind == kind; }); foreach (Job j in gone) jobs.Remove(j); Monitor.PulseAll(gate); }
            return gone.Count == 0 ? Settings.L("Şu an öyle bir şey izlemiyorum.", "I am not watching anything like that.") : gone.Count == 1 ? Settings.L("Tamam, izlemeyi bıraktım: ", "OK, I stopped watching: ") + gone[0].Title : Settings.L("Tamam, " + gone.Count + " işi izlemeyi bıraktım.", "OK, I stopped watching " + gone.Count + " things.");
        }

        // ---- sentences -----------------------------------------------------------------------------------------------
        const string Downloads = "indirme/indirmeler/indirmem/indirmelerim/indirmeyi/indirmesi/indirilenler/indirdiğim/indirdiğim dosya/indirdiğim dosyalar/inen dosya/dosya indirme/dosya indirmesi/dosyanın indirmesi/oyun indirmesi/video indirmesi/download/downloads/downloading/file download", Copies = "kopyalama/kopya/kopyalamam/dosya kopyalama/dosyaları kopyalama/taşıma/dosya taşıma/dosya aktarma/dosya aktarımı/copy/copying/file copy/moving";
        const string Renders = "render/renderi/renderım/renderler/renderlar/renderlama/renderleme/rendır/render alma/video render/videonun renderı/dışa aktarma/dışa aktarım/dışa aktarmam/dışarı aktarma/export/exporting/eksport/export etme/export alma/video dışa aktarma/video aktarma/videonun çıktısı/video çıktısı/kodlama/encode/encoding/rendering/video export";
        const string Here = "bu/şu/o/bu iş/bu işlem/işlem/iş/bu pencere/bu program/bu uygulama/kurulum/kurma/yükleme/yüklemesi/yedekleme/tarama/güncelleme/dönüştürme/sıkıştırma/arşivleme/arşivden çıkarma/this/it/that/its/thats/the job/the process/this window/this program/installation/install/upload/uploading/update/backup/scan/conversion";
        static readonly Sentences subjects = new Sentences().Add("download", "(" + Downloads + ")").Add("copy", "(" + Copies + ")").Add("render", "(" + Renders + ")").Add("transfer", "aktarma; aktarım; transfer; file transfer").Add("window", "(" + Here + ")");
        static readonly Sentences tells = new Sentences().Add("tell", "(bana/beni/) (haber ver/haber et/haber versen/haberdar et/söyle/söle/bildir/seslen/uyar/uyandır/çağır/hatırlat/bilgi ver/bilgilendir/haber verir misin/bildirir misin/seslenir misin); haberim olsun; ses çal; ses ver; (tell/notify/alert/ping/inform/warn/remind/call/wake) me; let me know; give me a (shout/sign/heads up/heads-up/nudge/ring/ping/bell/call); say so; say something; (beep/shout); (make/play) a (sound/noise)");
        static readonly Sentences talk = new Sentences()
            .Add("list", "(neyi/neleri/ne) (izliyorsun/takip ediyorsun/bekliyorsun); şu an (neyi/ne) izliyorsun; (izlediklerin/takip ettiklerin) (/neler/ne); what are you (watching/waiting for/monitoring/keeping an eye on/tracking) (for/for me/right now/now/at the moment/); are you (still/) watching (anything/something/it/that)")
            .Add("stop", "(izlemeyi/takibi/takip etmeyi/beklemeyi) (bırak/durdur/kes/bitir/iptal et); (hepsini/bunu/onu) izlemeyi bırak; artık izleme; stop (watching/monitoring); stop watching (it/this/that/everything/them/for it/for that); stop (waiting/checking); (you can/) stop (keeping an eye on/waiting for) it; no need to (watch/watch it/wait/keep watching)")
            .Add("stop render", "(renderi/renderı/dışa aktarmayı) (izlemeyi/takip etmeyi) bırak; stop (watching/waiting for) (the/my) (render/export/rendering)").Add("stop download", "(indirmeyi/indirmeleri) (izlemeyi/takip etmeyi) bırak; stop (watching/waiting for) (the/my) (download/downloads)").Add("stop copy", "kopyalamayı (izlemeyi/takip etmeyi) bırak; stop (watching/waiting for) the (copy/copying)")
            .Add("state", "(render/indirme/kopyalama/dışa aktarma) (bitti mi/ne durumda/yüzde kaç/ne kadar oldu/bitmedi mi/devam ediyor mu); (is/has) (the/my) (render/download/export/copy) (done/finished/ready/complete) (yet/already/now/); (how is/how's) (the/my) (render/download/export/copy) (doing/going/coming along/coming/looking); how far (is/along is/has) (the/my) (render/download/export/copy) (/got); how (long/much longer) (until/till/before) (the/my) (render/download/export/copy) is (done/finished/ready); how (much longer/long) (will/does) (the/my) (render/download/export/copy) (take/need); is it (done/finished/ready) yet")
            .Add("cancel?", "vazgeç; vazgeçtim; iptal; iptal et; bunu iptal et; gerek yok; gerek kalmadı; boş ver; boşver; cancel; cancel (it/that); never mind; nevermind");
        static readonly HashSet<string> over = Phrases.Set("bitince bittiginde bitirince bitirdiginde bitirdikten bittikten bittigi bitirdigi tamamlaninca tamamlandiginda tamamlandiktan tamamlandigi sonlaninca sonlandiginda biterse biter bittimi"), landed = Phrases.Set("inince indiginde indikten indirilince indirildiginde"), shut = Phrases.Set("kapaninca kapandiginda kapandiktan kapanirsa"), reached = Phrases.Set("olunca oldugunda ulasinca ulastiginda gelince geldiginde varinca vardiginda"), written = Phrases.Set("yazinca yazdiginda cikinca ciktiginda gorununce gorundugunde belirince belirdiginde gelince");
        static readonly HashSet<string> loads = Phrases.Set("dosya dosyalar oyun film video program kurulum bu hepsi pdf dosyam oyunum guncelleme file files game movie it everything"), doneEn = Phrases.Set("done finished complete completed ready finishes completes ends over"), shutEn = Phrases.Set("closes closed shuts"), filler = Phrases.Set("su bu o benim the my this that suzul"), be = Phrases.Set("is are has have been gets was");
        static readonly string[] heardWords = { "bitince", "bittiginde", "tamamlaninca", "tamamlandiginda", "indirme", "indirmeler", "kopyalama", "render", "disa", "aktarma", "haber", "soyle", "kapaninca" };

        internal IntentResult Resolve(List<Word> l, string source, IntentContext context)
        {
            int n = l.Count; if (n == 0 || n > 24) return null; string what = talk.Find(l); bool any; long mine; lock (gate) { any = jobs.Count > 0; mine = started != null && jobs.Contains(started) ? startedAt : long.MinValue / 2; }
            if (what == "list") return Helpers.Do(delegate { return List(); }, true); if (what == "stop") return Helpers.Do(delegate { return Stop(null, false); }, true); if (what == "state") return any ? Helpers.Do(delegate { return List(); }, true) : null; if (what != null && what.StartsWith("stop ", StringComparison.Ordinal)) return Helpers.Do(delegate { return Stop(what.Substring(5), false); }, true);
            if (what == "cancel?") return Clock() - mine <= 120000 && mine >= OthersTalkedAt() ? Helpers.Do(delegate { return Stop(null, true); }, n > 1) : null;
            WatchWish w = Parse(l, source, context); if (w == null && context.Source == InputSource.Voice) { var fixed_ = Heard(l); if (fixed_ != null) w = Parse(fixed_, source, context); } if (w == null) return null;
            return new IntentResult { Complete = true, Act = delegate(ActContext c) { c.Tell(Settings.L("Bakıyorum", "Having a look")); return Helpers.Say(Start(w, c.Ask), true); } };
        }
        /// <summary>Speech slips in the words that carry the meaning ("bitinçe", "indirne"); null when there are none.</summary>
        static List<Word> Heard(List<Word> l)
        {
            List<Word> r = null; for (int i = 0; i < l.Count; i++) { string p = l[i].Plain; if (l[i].Quoted || p.Length < 4 || Array.IndexOf(heardWords, p) >= 0) continue; foreach (string k in heardWords) if (k.Length > 4 && Math.Abs(k.Length - p.Length) < 2 && TextTools.Similarity(p, k) >= 0.8) { if (r == null) r = new List<Word>(l); r[i] = Word.As(l[i], k); break; } } return r;
        }

        /// <summary>null: these words do not ask for that, or there is a word nobody can explain.</summary>
        internal WatchWish Parse(List<Word> l, string source, IntentContext context)
        {
            foreach (Word w in l) if (!w.Quoted && (w.Plain == "hatirlatma" || w.Plain == "verme" || w.Plain == "soyleme" || w.Plain == "don't" || w.Plain == "dont")) return null; return Turkish(l, source, context) ?? English(l, source, context);
        }
        static string P(List<Word> l, int i) { return i >= 0 && i < l.Count && !l[i].Quoted ? l[i].Plain : ""; }

        // "Dosyalar kopyalanınca", "program kurulunca", "when the file is downloaded": the verb says what is watched.
        static readonly Dictionary<string, string> verbs = Made("copy: kopyalaninca kopyalandiginda tasininca tasindiginda copied moved|render: renderlaninca renderlandiginda kodlaninca rendered exported encoded|transfer: aktarilinca aktarildiginda transferred|window: yuklenince yuklendiginde kurulunca kuruldugunda guncellenince guncellendiginde donusturulunce islenince installed uploaded updated converted|download: downloaded");
        static Dictionary<string, string> Made(string all) { var d = new Dictionary<string, string>(); foreach (string g in all.Split('|')) { int i = g.IndexOf(':'); foreach (string w in g.Substring(i + 2).Split(' ')) d[w] = g.Substring(0, i); } return d; }
        static string Made(List<Word> subject, string verb)
        {
            string kind; if (!verbs.TryGetValue(verb, out kind)) return null; for (int i = 0; i < subject.Count; i++) { string w = P(subject, i); if (kind == "transfer" && i == subject.Count - 1 && (w == "disa" || w == "disari")) kind = "render"; else if (!loads.Contains(w) && !filler.Contains(w)) return null; } return kind;
        }

        WatchWish Turkish(List<Word> l, string source, IntentContext context)
        {
            int n = l.Count; for (int i = 0; i < n; i++)
            {
                string p = P(l, i), x = P(l, i + 1); int next = i + 1; string how = over.Contains(p) ? "over" : landed.Contains(p) ? "landed" : shut.Contains(p) ? "shut" : null; int to = i;
                if (how == null && p == "sona" && (x == "erince" || x == "erdiginde")) { how = "over"; next = i + 2; } else if (how == null && (p == "hazir" || p == "tamam") && (x == "olunca" || x == "oldugunda")) { how = "over"; next = i + 2; } else if (how == null && reached.Contains(p)) how = "reached"; if (how == null && written.Contains(p)) how = "written"; if (how == null) { string made = Made(l.GetRange(0, i), p); if (made == null || i + 1 >= n) continue; return Then(new WatchWish { Kind = made }, l.GetRange(i + 1, n - i - 1), source, context); }
                if (p == "biter") { if (x != "bitmez") continue; next = i + 2; } if ((p.EndsWith("dikten", StringComparison.Ordinal) || p.EndsWith("diktan", StringComparison.Ordinal) || p.EndsWith("tikten", StringComparison.Ordinal)) && x == "sonra") next = i + 2; else if (p == "bittigi" || p == "bitirdigi" || p == "tamamlandigi") { if (x != "zaman" && x != "an" && x != "anda") continue; next = i + 2; }
                if (P(l, next) == "hemen") next++; var subject = l.GetRange(0, to); var rest = l.GetRange(next, n - next); if (rest.Count == 0) { for (int k = 1; k < subject.Count && k < 5; k++) if (tells.Find(subject.GetRange(0, k)) != null) { rest = subject.GetRange(0, k); subject = subject.GetRange(k, subject.Count - k); break; } if (rest.Count == 0) return null; }
                WatchWish w = subject.Count == 0 && how == "over" ? new WatchWish { Kind = "window" } : Subject(subject, how, source, context); if (w == null && how == "reached" && written.Contains(p)) w = Subject(subject, "written", source, context); if (w == null) return null; return Then(w, rest, source, context);
            }
            return null;
        }
        static readonly Dictionary<string, string> Doing = Made("copy: copying moving|render: rendering exporting encoding|download: downloading|window: uploading installing updating converting loading");
        WatchWish English(List<Word> l, string source, IntentContext context)
        {
            int n = l.Count, when = -1; for (int i = 0; i < n && when < 0; i++) if (P(l, i) == "when" || P(l, i) == "once" || P(l, i) == "whenever" || P(l, i) == "as" && P(l, i + 1) == "soon" && P(l, i + 2) == "as") when = i; if (when < 0) return null; int from = P(l, when) == "as" ? when + 3 : when + 1; var before = l.GetRange(0, when); if (before.Count > 0 && tells.Find(before) == null && Then(new WatchWish(), before, source, context) == null) return null;
            for (int i = from; i < n; i++)
            {
                string p = P(l, i), how = doneEn.Contains(p) ? "over" : shutEn.Contains(p) ? "shut" : p == "reaches" || p == "hits" || p == "at" ? "reached" : p == "says" || p == "shows" ? "says" : p == "appears" ? "written" : null; int to = i, next = i + 1; while (to > from && be.Contains(P(l, to - 1))) to--; var subject = l.GetRange(from, to - from);
                if (how == null) { string made = Made(subject, p); if (made == null || before.Count == 0 && next >= n || before.Count > 0 && next < n) continue; return Then(new WatchWish { Kind = made }, before.Count > 0 ? before : l.GetRange(next, n - next), source, context); }
                string doing; if (how == "over" && Doing.TryGetValue(P(l, next), out doing))          // "when the file finishes downloading", "once it is done rendering"
                {
                    next++; if (subject.TrueForAll(delegate(Word x) { return loads.Contains(x.Plain) || filler.Contains(x.Plain) || x.Plain == "its"; })) { var then = l.GetRange(next, n - next); if (then.Count > 0 && P(then, 0) == "then") then.RemoveAt(0); if (then.Count > 0 && before.Count > 0) return null; if (then.Count == 0) then = before; return then.Count == 0 ? null : Then(new WatchWish { Kind = doing }, then, source, context); }
                }
                if (how == "reached") { int k = i + 1; while (k < n && (l[k].Norm.Trim('%').Length > 0 && char.IsDigit(l[k].Norm.Trim('%')[0]) || P(l, k) == "percent")) k++; subject.AddRange(l.GetRange(i + 1, k - i - 1)); next = k; }
                if (how == "says") { int k = i + 1; if (k < n && l[k].Quoted) k++; else if (before.Count > 0) k = n; else return null; if (k == i + 1) return null; string who = Polite.Join(subject); if (who != "it" && who != "this" && who != "the screen" && who != "the window" && who != "the page") return null; subject = l.GetRange(i + 1, k - i - 1); next = k; }
                if ((how == "written" || how == "says") && P(l, next) == "on" && P(l, next + 1) == "the" && P(l, next + 2) == "screen") next += 3; if (P(l, next) == "then") next++; var rest = l.GetRange(next, n - next); if (rest.Count == 0) rest = before; else if (before.Count > 0) return null; if (rest.Count == 0) return null; WatchWish w = Subject(subject, how, source, context); return w == null ? null : Then(w, rest, source, context);
            }
            return null;
        }
        /// <summary>"Haber ver", or a command that is known here.</summary>
        WatchWish Then(WatchWish w, List<Word> rest, string source, IntentContext context)
        {
            if (rest.Count > 1) { rest = new List<Word>(rest); rest.RemoveAll(delegate(Word x) { return !x.Quoted && (x.Plain == "bi" || x.Plain == "mutlaka" || x.Plain == "lutfen" || x.Plain == "bana"); }); if (rest.Count == 0) return null; } if (tells.Find(rest) != null) return w; if (Errands == null || Polite.Quotes(rest)) return null; int from = rest[0].Start; Errand e = Errands(source.Substring(from, rest[rest.Count - 1].TextEnd - from), context); if (e == null) return null; w.Then = e; return w;
        }

        WatchWish Subject(List<Word> l, string how, string source, IntentContext context)
        {
            l = new List<Word>(l); if (how == "written" || how == "says")
            {
                bool screen = l.Count > 1 && (P(l, 0) == "ekranda" || P(l, 0) == "ekrana" || P(l, 0) == "pencerede" || P(l, 0) == "sayfada" || P(l, 0) == "burada"); if (screen) l.RemoveAt(0); bool marked = how == "says"; while (l.Count > 1 && (P(l, l.Count - 1) == "yazisi" || P(l, l.Count - 1) == "diye" || P(l, l.Count - 1) == "kelimesi")) { l.RemoveAt(l.Count - 1); marked = true; }
                if (l.Count == 0 || l.Count > 6 || Polite.Quotes(l) && l.Count > 1 || !Polite.Quotes(l) && !screen && !marked) return null; string t = source.Substring(l[0].Start, l[l.Count - 1].TextEnd - l[0].Start).Trim(); return t.Length < 2 || t.Length > 80 ? null : new WatchWish { Kind = "text", Text = t };
            }
            if (Polite.Quotes(l)) return null; if (how == "reached") return Number(l);
            while (l.Count > 1 && P(l, 0) != "" && filler.Contains(P(l, 0)) && subjects.Find(Polite.Join(l)) == null) l.RemoveAt(0); if (l.Count > 1 && (P(l, l.Count - 1) == "islemi" || P(l, l.Count - 1) == "isi" || P(l, l.Count - 1) == "isim" || P(l, l.Count - 1) == "tamamen")) l.RemoveAt(l.Count - 1); if (l.Count == 0 || l.Count > 6) return null; string s = Polite.Join(l), kind = subjects.Find(s);
            if (how == "landed") return kind == "download" || l.Count <= 2 && loads.Contains(P(l, l.Count - 1)) && (l.Count == 1 || loads.Contains(P(l, 0))) ? new WatchWish { Kind = "download" } : null;
            if (how == "shut") { if (s == "pencere" || s == "program" || s == "uygulama" || s == "window" || s.StartsWith("bu ", StringComparison.Ordinal) && kind == "window" || s == "bu" || s == "this" || s == "it" || s == "this window") return new WatchWish { Kind = "closed" }; string name = Program(l, context); return name == null ? null : new WatchWish { Kind = "closed", Program = name }; }
            if (kind != null) return new WatchWish { Kind = kind };
            // "Premiere", "Premiere'in render'ı", "Blender render'ı": a program, maybe with the word for its work behind it
            string last = P(l, l.Count - 1); bool work = false; if (l.Count > 2 && subjects.Find(Polite.Join(l, l.Count - 2, l.Count)) != null) { kind = subjects.Find(Polite.Join(l, l.Count - 2, l.Count)); work = true; l.RemoveRange(l.Count - 2, 2); } else if (l.Count > 1 && subjects.Find(last) != null) { kind = subjects.Find(last); work = true; l.RemoveAt(l.Count - 1); }
            string said = Said(l); Renderer r = Renderer.Called(said); if (r != null && (!work || kind == "render" || kind == "transfer" || kind == "window")) return new WatchWish { Kind = "render", Renderer = r }; string open = Program(l, context); if (open == null) return null; return work && kind != "window" ? new WatchWish { Kind = kind } : new WatchWish { Kind = "window", Program = open };
        }
        static string Said(List<Word> l) { Word w = l[l.Count - 1]; string end = w.Ending == "" ? w.Plain : w.Stem; return l.Count == 1 ? end : Polite.Join(l, 0, l.Count - 1) + " " + end; }
        static string Program(List<Word> l, IntentContext context)
        {
            string s = Said(l); if (s.Length < (Han.In(s) ? 2 : 3)) return null; string best = null; foreach (string w in context.WindowNames() ?? new List<string>()) { string n = TextTools.Norm(w); if (Phrases.Names(s, n)) return w; if (s.Length > 3 && !Phrases.Generic.Contains(s) && (" " + n + " ").IndexOf(" " + s + " ", StringComparison.Ordinal) >= 0) { if (best != null) return null; best = w; } } return best;
        }
        /// <summary>"yüzde 100", "%50", "100", "yüzde yüze": alone, or behind a word for what is watched. "Şarj yüzde 80 olunca" is about something else.</summary>
        static WatchWish Number(List<Word> l)
        {
            int n = 0; bool percent = false, found = false; var rest = new List<Word>(); foreach (Word w in l)
            {
                string s = w.Norm; if (s == "yuzde" || s == "percent") { percent = true; continue; } if (s.StartsWith("%", StringComparison.Ordinal) || s.EndsWith("%", StringComparison.Ordinal)) percent = true; s = s.Trim('%'); int a = s.IndexOf('\''); if (a > 0) s = s.Substring(0, a); if (s == "yuze") s = "yuz"; else if (s.Length > 3 && !char.IsDigit(s[0]) && (s.EndsWith("ye", StringComparison.Ordinal) || s.EndsWith("ya", StringComparison.Ordinal))) s = s.Substring(0, s.Length - 2); int v;
                if (!found && Run.Percent(s, out v)) { n = v; found = true; continue; } if (found && (s == "e" || s == "a" || s == "ye" || s == "ya")) continue; rest.Add(w);
            }
            if (!found || n < 1 || !percent && n != 100) return null; string of = rest.Count == 0 ? "window" : subjects.Find(Polite.Join(rest)); if (of == null && rest.Count == 1 && (rest[0].Plain == "ekranda" || rest[0].Plain == "ilerleme")) of = "window"; if (of == null) return null; if (n == 100) return new WatchWish { Kind = of };
            return of == "window" ? new WatchWish { Kind = "percent", Percent = n } : null;
        }
    }
}
