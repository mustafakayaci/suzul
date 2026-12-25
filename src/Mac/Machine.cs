// Brightness, lock, sleep, trash, battery, disks and network of a Mac; what the watcher sees of it; its folders and its search.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Suzul
{
    /// <summary>Small programs that every Mac has.</summary>
    static class Shell
    {
        /// <summary>What the program wrote; null when it failed or took too long. Nothing here goes through a shell, so a file name can be no command.</summary>
        public static string Run(int ms, string program, params string[] arguments)
        {
            var i = new ProcessStartInfo(program) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true }; foreach (string a in arguments) i.ArgumentList.Add(a);
            using (var p = Process.Start(i)) { var text = p.StandardOutput.ReadToEndAsync(); p.ErrorDataReceived += delegate { }; p.BeginErrorReadLine(); if (!p.WaitForExit(ms)) { try { p.Kill(); } catch (InvalidOperationException) { } return null; } return p.ExitCode == 0 ? text.Result : null; }
        }
    }

    public class Machine
    {
        public virtual int? Loudness() { bool off; float v = Mac.Volume(out off); return v < 0 ? (int?)null : off ? 0 : (int)Math.Round(v * 100); }
        public virtual List<int> Brightness(Func<int, int> to, out int failed)
        {
            failed = 0; var r = new List<int>(); float now = Mac.sz_brightness(); if (now < 0) { failed = 1; return r; } int want = Math.Max(0, Math.Min(100, to((int)Math.Round(now * 100)))); if (Mac.SetBrightness(want / 100f)) r.Add(want); else failed = 1; return r;
        }
        public virtual void Lock() { if (!Mac.LockScreen()) Mac.sz_key(Math.Max(0, Mac.sz_key_for('q')) & 0xFF, MacKeys.Control | MacKeys.Command); }
        public virtual bool SleepsWithScreen { get { return false; } }
        public virtual void Sleep() { if (Shell.Run(5000, "/usr/bin/pmset", "sleepnow") == null) throw new PlanException("macOS does not let this computer sleep"); }
        public virtual void ScreenOff() { Thread.Sleep(600); if (Shell.Run(5000, "/usr/bin/pmset", "displaysleepnow") == null) throw new PlanException("macOS did not turn the screen off"); }
        static string Finder(string what) { return Shell.Run(30000, "/usr/bin/osascript", "-e", "tell application \"Finder\" to " + what); }
        public virtual long InBin(out double bytes) { bytes = 0; string n = Finder("count items of trash"); long v; if (n == null || !long.TryParse(n.Trim(), out v)) return -1; return v; }
        public virtual bool EmptyBin() { return Finder("empty trash") != null; }
        public virtual string Picture()
        {
            string folder = new FileFinder().Folders("screenshots").FirstOrDefault() ?? new FileFinder().Folders("desktop").First(), name = Settings.L("Ekran görüntüsü ", "Screenshot ") + DateTime.Now.ToString("yyyy-MM-dd HHmmss", CultureInfo.InvariantCulture), path = Path.Combine(folder, name + ".png"); for (int i = 2; File.Exists(path); i++) path = Path.Combine(folder, name + " (" + i + ").png");
            if (!Mac.SavePicture(path)) throw new PlanException("the screen could not be seen; the user has to allow it in System Settings > Privacy & Security > Screen Recording"); return path;
        }
        public virtual bool Battery(out int percent, out bool plugged, out int left) { int minutes; bool ok = Mac.Battery(out percent, out plugged, out minutes); left = plugged ? 0 : minutes * 60; if (!ok) percent = -1; return ok; }
        public virtual List<DiskSpace> Disks()
        {
            var l = new List<DiskSpace>(); foreach (DriveInfo d in DriveInfo.GetDrives()) try { if (d.IsReady && (d.Name == "/" || d.Name.StartsWith("/Volumes/", StringComparison.Ordinal)) && d.TotalSize > 0) l.Add(new DiskSpace { Name = d.Name == "/" ? "Macintosh HD" : Path.GetFileName(d.Name.TrimEnd('/')), Free = d.AvailableFreeSpace, Total = d.TotalSize }); } catch (IOException) { } catch (UnauthorizedAccessException) { } return l;
        }
        public virtual bool? Internet(out bool network) { network = NetworkInterface.GetIsNetworkAvailable(); return network && Addresses().Count > 0 ? (bool?)null : false; }
        public virtual List<string> Addresses()
        {
            var l = new List<string>(); foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; IPInterfaceProperties p = n.GetIPProperties(); if (!p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && g.Address.ToString() != "0.0.0.0")) continue; foreach (var a in p.UnicastAddresses) if (a.Address.AddressFamily == AddressFamily.InterNetwork && !l.Contains(a.Address.ToString())) l.Add(a.Address.ToString()); } return l;
        }
        public virtual double UpSeconds() { return Environment.TickCount64 / 1000.0; }
    }

    static class Spelling
    {
        public static bool? Knows(string words) { int r = Mac.IsWord(words, Settings.Culture.TwoLetterISOLanguageName); return r < 0 ? (bool?)null : r == 1; }
    }

    static class WindowsParts          // the name comes from the shared code: what the system has for a language
    {
        internal static Func<string, bool> HasVoice = delegate(string region) { return Mac.HasVoice(region); };
        internal static Func<string, bool> HasReading = delegate { return true; };
        public static string NoVoice { get { return HasVoice(Settings.Culture.Name) ? null : Settings.L("Mac'inde bu dil için bir okuma sesi yok, o yüzden cevaplar sessiz kalır. Sistem Ayarları > Erişilebilirlik > Seslendirilen İçerik sayfasından ekleyebilirsin.", "Your Mac has no voice for this language, so answers stay silent. You can add one in System Settings > Accessibility > Spoken Content."); } }
        public static string NoReading { get { return null; } }
        internal static bool OwnLetters { get { return false; } }
    }

    internal partial class Sights
    {
        public virtual List<int> UsersOf(string path) { string s = Shell.Run(4000, "/usr/sbin/lsof", "-t", "--", path); return s == null ? new List<int>() : s.Split('\n').Select(x => { int n; return int.TryParse(x.Trim(), out n) ? n : 0; }).Where(n => n > 0).ToList(); }
        public virtual List<Proc> Programs()
        {
            var l = new List<Proc>(); string s = Shell.Run(4000, "/bin/ps", "-axo", "pid=,ppid=,comm="); foreach (string line in (s ?? "").Split('\n')) { string[] p = line.Trim().Split(new[] { ' ' }, 3, StringSplitOptions.RemoveEmptyEntries); int a, b; if (p.Length < 3 || !int.TryParse(p[0], out a) || !int.TryParse(p[1], out b)) continue; string n = Path.GetFileName(p[2].Trim()).ToLowerInvariant(); string own = Native.NameOf(a); l.Add(new Proc { Id = a, Parent = b, Name = own.Length > 0 ? own : n }); } return l;
        }
        readonly Dictionary<int, Process> held = new Dictionary<int, Process>();
        Process Held(int pid) { Process p; if (held.TryGetValue(pid, out p)) return p; try { p = Process.GetProcessById(pid); } catch (ArgumentException) { return null; } return held[pid] = p; }
        public virtual double Processor(int pid) { Process p = Held(pid); try { if (p == null || p.HasExited) return -1; p.Refresh(); return p.TotalProcessorTime.TotalSeconds; } catch (Exception e) { if (!(e is InvalidOperationException || e is System.ComponentModel.Win32Exception || e is NotSupportedException)) throw; return -1; } }
        /// <summary>A Mac tells the result of a program only to the one that has started it.</summary>
        public virtual bool Ended(int pid, out int? code) { code = null; Process p = Held(pid); try { return p == null || p.HasExited; } catch (Exception e) { if (!(e is InvalidOperationException || e is System.ComponentModel.Win32Exception)) throw; return true; } }
        public virtual void Forget() { foreach (Process p in held.Values) p.Dispose(); held.Clear(); }
        public void Dispose() { Forget(); }

        internal static double ThreadMs() { return 0; }
        internal Func<IntPtr> Target = delegate { return IntPtr.Zero; }; internal Func<string, List<IntPtr>> WindowsOf = delegate { return new List<IntPtr>(); };
        public virtual IntPtr Front() { return Target(); }
        public virtual IntPtr Named(string program) { foreach (IntPtr h in WindowsOf(program)) return h; return IntPtr.Zero; }
        public virtual bool Open(IntPtr h) { return Native.IsWindow(h); }
        public virtual string Title(IntPtr h) { return Native.Title(h); }
        public virtual string ProgramOf(IntPtr h) { return Native.ProcessName(h); }
        public virtual int PidOf(IntPtr h) { return (int)Native.ProcessId(h); }
        public virtual bool Private(IntPtr h) { return Safety.IsBlockedWindow(h); }
        /// <summary>The windows of Finder that show how far copying is have a bar and no button to make them larger.</summary>
        public virtual List<IntPtr> Copying() { return Native.TopWindows().FindAll(h => Native.ProcessName(h) == "finder" && !Native.Has(h, Native.Sizable) && Mac.Progress(h.ToInt64()) > -2); }
        public virtual IntPtr Dialog(ICollection<int> pids) { foreach (IntPtr h in Native.TopWindows()) if (pids.Contains((int)Native.ProcessId(h)) && (Native.Has(h, Native.Modal) || Native.ClassName(h) == "AXDialog")) return h; return IntPtr.Zero; }
        public virtual double? Progress(IntPtr h) { double? r = null; try { Patient.Run(delegate { double v = Mac.Progress(h.ToInt64()); r = v < -1.5 ? (double?)null : v; }, 4000, null); } catch (InvalidOperationException) { } catch (TimeoutException) { } return r; }
        long wordsAt = -60000;
        public virtual bool? Shows(IntPtr h, string norm)
        {
            if (TextTools.Norm(Native.Title(h)).Contains(norm)) return true; bool? r = null; try { Patient.Run(delegate { var all = Mac.Controls(h.ToInt64(), 2, false, 3500); bool there = all.Any(d => TextTools.Norm(Mac.Text(d, "n")).Contains(norm)); foreach (var d in all) Mac.Free((long)Mac.Number(d, "id")); if (there) r = true; else if (all.Count >= 8) r = false; else if (Settings.Current.ReadPixels && Environment.TickCount64 - wordsAt > 14000) { wordsAt = Environment.TickCount64; var l = Mac.Read(h.ToInt64(), null, Settings.Culture.Name); if (l != null) r = l.Any(x => TextTools.Norm(x.Text).Contains(norm)); } }, 7000, null); } catch (InvalidOperationException) { } catch (TimeoutException) { } return r;
        }
    }

    public sealed partial class FileFinder
    {
        static List<string> KnownFolders(string where)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), desktop = Path.Combine(home, "Desktop"), documents = Path.Combine(home, "Documents"), downloads = Path.Combine(home, "Downloads"), pictures = Path.Combine(home, "Pictures"), shots = null;
            if (where == "screenshots") { string own = Shell.Run(1500, "/usr/bin/defaults", "read", "com.apple.screencapture", "location"); shots = own == null ? null : own.Trim().Replace("~", home); }
            string[] l = where == "downloads" ? new[] { downloads } : where == "screenshots" ? new[] { shots, desktop } : where == "desktop" ? new[] { desktop } : where == "documents" ? new[] { documents } : new[] { downloads, desktop, documents, pictures, Path.Combine(home, "Movies") }; return l.Where(f => !string.IsNullOrEmpty(f) && Directory.Exists(f)).Distinct().ToList();
        }
        /// <summary>Spotlight. It compares without accents and capitals by itself.</summary>
        static List<FoundFile> AskIndex(FileWish wish, Func<bool> end)
        {
            var q = new StringBuilder("kMDItemContentType != 'public.folder'"); foreach (string part in wish.Name.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) { string p = new string(part.Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray()); if (p.Length > 0) q.Append(" && kMDItemFSName == '*").Append(p).Append("*'cd"); }
            if (wish.Types != null) q.Append(" && (").Append(string.Join(" || ", wish.Types.Select(t => "kMDItemFSName == '*." + t + "'c"))).Append(')'); string s = Shell.Run(IndexMs, "/usr/bin/mdfind", "-onlyin", Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), q.ToString());
            return (s ?? "").Split('\n').Where(p => p.Length > 0 && !Private(p) && File.Exists(p)).Take(200).Select(p => new FoundFile { Path = p, Time = File.GetLastWriteTime(p) }).ToList();
        }
    }

    internal static partial class ProgramPacks { static bool IsPage(FocusInfo f) { return f.IsPage; } }
    internal static class NativeMenu { public static HashSet<string> Top(IntPtr h) { return new HashSet<string>(Mac.MenuNames((int)Native.ProcessId(h)).Select(TextTools.Norm)); } }
    /// <summary>Photoshop takes scripts through AppleScript on a Mac; that way is not built yet, so its commands go to the brain.</summary>
    internal static class PhotoshopScript { public static string Run(string script, Func<bool> cancelled) { return null; } }
}
