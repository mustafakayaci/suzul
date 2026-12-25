// Part of SetupTests: what must never happen to files that are not of Süzül, and what an unlucky PC does to a setup. Everything in a folder and a registry key of its own.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace Suzul
{
    static partial class SetupTests
    {
        static void Safety(Check c) { Theirs(c); Handles(c); OtherCopies(c); OwnSettings(c); Links(c); NoRights(c); AnyMoment(c); StrangePath(c); Full(c); KeptNames(c); Commands(c); Deaf(c); }

        static void Put(string file, string text) { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, text); }
        static void Junction(string link, string to) { using (Process j = Process.Start(new ProcessStartInfo("cmd.exe", "/d /c mklink /J \"" + link + "\" \"" + to + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { j.StandardOutput.ReadToEnd(); j.WaitForExit(); } }
        static string At(PretendPlace p, string name) { return Path.Combine(p.Folder, name); }

        /// <summary>Files with the names of ours that somebody else put there.</summary>
        static void Theirs(Check c)
        {
            using (var p = new PretendPlace())
            {
                string other = Path.Combine(p.Root, "Another program"); foreach (string n in new[] { "LICENSE", "THIRD-PARTY.md", "uninstall.exe", "app.exe" }) Put(Path.Combine(other, n), "theirs " + n); string before = p.State();
                try { new SetupWork(p, null).Remove(other, false, quiet); } catch (SetupException) { } c.Equal(before, p.State(), "foreign: removing from a folder without Süzül takes nothing");
                SetupChoice o = Choose(p, null); o.Folder = other; var e = Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(o, quiet, go)); c.That(e != null && e.Kind == SetupTrouble.Folder && e.Message.Contains("LICENSE"), "foreign: a first install does not write over a file of another program" + (e == null ? "" : ": " + e.Message)); c.Equal(before, p.State(), "foreign: and changes nothing");
            }
            using (var p = new PretendPlace())
            {
                Put(At(p, @".new-ideas\novel.txt"), "x"); Put(At(p, @".gone-fishing\list.txt"), "x"); Put(At(p, "LICENSE.old"), "x"); Put(At(p, "Suzul.exe.mine.old"), "x"); Put(At(p, @"voice\my song.wav"), "x"); Put(At(p, @"backup\Suzul.exe"), "x"); var w = new SetupWork(p, Pack("1.2.0")); w.Install(Choose(p), quiet, go); new SetupWork(p, Pack("1.3.0")).Install(Choose(p), quiet, go); new SetupWork(p, null).Remove(p.Folder, true, quiet);
                foreach (string n in new[] { @".new-ideas\novel.txt", @".gone-fishing\list.txt", "LICENSE.old", "Suzul.exe.mine.old", @"voice\my song.wav", @"backup\Suzul.exe" }) c.That(File.Exists(At(p, n)), "foreign: stays through install, update and removing: " + n);
            }
            // The folder of the source code is called like the program. A setup must not settle between those files.
            using (var p = new PretendPlace()) { string code = Path.Combine(p.Root, "suzul"); c.Equal(code, SetupWork.Proper(code), "folder: with its name, not there yet"); Put(Path.Combine(code, "README.md"), "x"); c.Equal(Path.Combine(code, "Suzul"), SetupWork.Proper(code), "folder: with its name, but full of other files"); Put(Path.Combine(code, "Suzul.exe"), "x"); c.Equal(code, SetupWork.Proper(code), "folder: Süzül is in it"); }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern Microsoft.Win32.SafeHandles.SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr s, uint how, uint flags, IntPtr t);

        /// <summary>The Explorer, an indexer or a virus scanner looks into a folder just when it shall go.</summary>
        static void Handles(Check c)
        {
            using (var p = new PretendPlace())
            {
                new SetupWork(p, Pack("1.1.0")).Install(Choose(p), quiet, go); Microsoft.Win32.SafeHandles.SafeFileHandle h = null; p.On = delegate(string s) { if (s == "end") h = CreateFileW(Directory.GetDirectories(p.Folder, ".new-*")[0], 1, 3, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero); };
                SetupException e; try { e = Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go)); c.That(h != null && !h.IsInvalid, "handle: the test holds the folder"); } finally { if (h != null) h.Dispose(); } p.On = null;
                c.That(e == null && SetupWork.At(p.Folder).ToString() == "1.2.0", "handle: an empty folder that cannot go does not undo a finished update" + (e == null ? "" : ": " + e.Message)); new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go); c.Equal(0, Directory.GetDirectories(p.Folder, ".new-*").Length, "handle: the next time it goes");
                // The same at the end of removing: the files are gone, so it is done.
                h = CreateFileW(At(p, "voice"), 1, 3, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero); Exception bad = null; try { new SetupWork(p, null).Remove(p.Folder, false, quiet); } catch (Exception x) { bad = x; } finally { h.Dispose(); } c.That(bad == null && !File.Exists(At(p, "Suzul.exe")), "handle: a folder that is looked at does not make removing fail" + (bad == null ? "" : ": " + bad.Message));
            }
        }

        static void OtherCopies(Check c)
        {
            using (var p = new PretendPlace())
            {
                // A newer one in another folder counts too: it would go when the user moves to a new folder.
                new SetupWork(p, Pack("1.3.0")).Install(Choose(p), quiet, go); string before = p.State(); SetupChoice o = Choose(p); o.Folder = Path.Combine(p.Root, @"Other\Suzul"); var e = Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(o, quiet, go)); c.That(e != null && e.Kind == SetupTrouble.Newer, "another copy: a newer one in another folder is not replaced unasked"); c.Equal(before, p.State(), "another copy: nothing was changed");
                // Removing one copy leaves the entries of the other one alone.
                string copy = Path.Combine(p.Root, @"Copy\Suzul"); Put(Path.Combine(copy, "Suzul.exe"), "x"); new SetupWork(p, null).Remove(copy, false, quiet); c.That(!Directory.Exists(copy), "another copy: it goes"); c.That(File.Exists(Path.Combine(p.StartMenu, "Süzül.lnk")) && p.Value(SetupWork.UninstallKey, "InstallLocation") as string == p.Folder, "another copy: the Start menu and Installed apps still lead to the one that stays");
            }
            using (var p = new PretendPlace())
            {
                // scripts\install.ps1 left no list and no entry. Whoever then chooses another folder does not want two of them.
                foreach (string n in new[] { "Suzul.exe", "suzul-cli.exe", "LICENSE", @"voice\whisper-server.exe", "Suzul.exe.20260101120000.old" }) Put(At(p, n), "x"); Put(At(p, "mine.txt"), "x"); SetupChoice o = Choose(p); o.Folder = Path.Combine(p.Root, @"Other\Suzul"); new SetupWork(p, Pack("1.2.0")).Install(o, quiet, go); c.Equal("mine.txt", string.Join("|", Directory.GetFiles(p.Folder, "*", SearchOption.AllDirectories).Select(f => Path.GetFileName(f))), "another folder: also a copy of install.ps1 moves");
            }
        }

        /// <summary>SUZUL_HOME can name any folder. Only what Süzül wrote goes from there.</summary>
        static void OwnSettings(Check c)
        {
            using (var p = new PretendPlace())
            {
                p.At = Path.Combine(p.Root, "Documents"); new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go); foreach (string n in new[] { "memory.json", "timers.json", "errors.log", "look.jpg", @"secrets\openai.bin", @"codex\0123456789abcdef0123456789abcdef\b.txt", "settings.json.bad" }) Put(Path.Combine(p.Home, n), "x"); Put(Path.Combine(p.Home, "thesis.docx"), "years"); Put(Path.Combine(p.Home, @"secrets\diary.txt"), "x"); Put(Path.Combine(p.Home, @"photos\1.jpg"), "x");
                new SetupWork(p, null).Remove(p.Folder, true, quiet); c.That(File.Exists(Path.Combine(p.Home, "thesis.docx")) && File.Exists(Path.Combine(p.Home, @"photos\1.jpg")), "settings: in a folder with other files only those of Süzül go"); c.That(!File.Exists(Path.Combine(p.Home, "settings.json")) && string.Join("|", Directory.GetFiles(p.Home, "*", SearchOption.AllDirectories).Select(f => Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal)) == "1.jpg|diary.txt|thesis.docx", "settings: and those do go");
            }
        }

        static void Links(Check c)
        {
            using (var p = new PretendPlace())
            {
                // A link that leads back to the folder itself: counting what is left must not run in circles.
                new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go); string far = Path.Combine(p.Root, "far"); Put(Path.Combine(far, "a.txt"), "x"); Put(Path.Combine(far, "b.txt"), "x"); Junction(At(p, "round"), p.Folder); Junction(At(p, "away"), far); Put(At(p, "mine.txt"), "x"); var w = new SetupWork(p, null); Exception bad = null; try { w.Remove(p.Folder, false, quiet); } catch (Exception e) { bad = e; }
                c.That(bad == null, "links: a circle is no trouble" + (bad == null ? "" : ": " + bad.GetType().Name + " " + bad.Message)); c.Equal(3, w.Left, "links: a link counts as one thing"); c.That(File.Exists(Path.Combine(far, "a.txt")), "links: what they lead to stays"); Directory.Delete(At(p, "round"));
            }
            using (var p = new PretendPlace())
            {
                // The settings folder was moved to another disk and a link left in its place. "Delete them too" means the settings, not the link.
                string disk = Path.Combine(p.Root, @"D\my suzul"); Put(Path.Combine(disk, "settings.json"), "{}"); Put(Path.Combine(disk, @"secrets\key.bin"), "x"); Junction(p.Home, disk); new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go); new SetupWork(p, null).Remove(p.Folder, true, quiet); c.That(!File.Exists(Path.Combine(disk, "settings.json")) && !File.Exists(Path.Combine(disk, @"secrets\key.bin")) && !Directory.Exists(p.Home), "links: settings behind a link are really deleted");
            }
        }

        static void NoRights(Check c)
        {
            using (var p = new PretendPlace())
            {
                string to = Path.Combine(p.Root, "locked"); Directory.CreateDirectory(to); string before = p.State(); var d = new DirectoryInfo(to); DirectorySecurity s = d.GetAccessControl(); var rule = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.Write, InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Deny); s.AddAccessRule(rule); d.SetAccessControl(s); SetupException e;
                try { SetupChoice o = Choose(p); o.Folder = Path.Combine(to, "Suzul"); e = Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(o, quiet, go)); } finally { s.RemoveAccessRule(rule); d.SetAccessControl(s); }
                c.That(e != null && e.Kind == SetupTrouble.Folder, "no rights: the folder is the trouble, and another one is offered" + (e == null ? "" : ": " + e.Message)); c.Equal(before, p.State(), "no rights: nothing was changed");
            }
            using (var p = new PretendPlace())
            {
                // Copied from a stick or an archive, files often come with the read-only mark.
                new SetupWork(p, Pack("1.1.0")).Install(Choose(p), quiet, go); foreach (string f in Directory.GetFiles(p.Folder, "*", SearchOption.AllDirectories).Concat(new[] { Path.Combine(p.StartMenu, "Süzül.lnk") })) File.SetAttributes(f, FileAttributes.ReadOnly);
                var e = Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go)); c.That(e == null && SetupWork.At(p.Folder).ToString() == "1.2.0", "read-only marks: no obstacle for an update" + (e == null ? "" : ": " + e.Message)); foreach (string f in Directory.GetFiles(p.Folder, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.ReadOnly); e = Trouble(() => new SetupWork(p, null).Remove(p.Folder, false, quiet)); c.That(e == null && !Directory.Exists(p.Folder), "read-only marks: nor for removing" + (e == null ? "" : ": " + e.Message));
            }
        }

        /// <summary>Cancel at every question the work asks: either all of it is done or nothing.</summary>
        static void AnyMoment(Check c)
        {
            using (var p = new PretendPlace())
            {
                new SetupWork(p, Pack("1.1.0", true)).Install(Choose(p, "tr", true), quiet, go); Settle(p, "{\"Language\":\"tr\"}"); File.WriteAllText(At(p, @"voice\speech.bin"), "damaged"); string before = p.State(); int stopped = 0;
                for (int at = 1; ; at += at < 12 ? 1 : 5) { int asked = 0; bool cancelled = false; try { new SetupWork(p, Pack("1.2.0")).Install(Choose(p, "de", false, true), quiet, delegate { return ++asked >= at; }); } catch (OperationCanceledException) { cancelled = true; stopped++; } if (!cancelled) { c.That(SetupWork.At(p.Folder).ToString() == "1.2.0", "cancel: too late means done"); break; } string now = p.State(); if (now != before) { c.Equal(before, now, "cancel: at question " + at); break; } }
                c.That(stopped > 12, "cancel: at " + stopped + " moments, and every time everything was as before");
            }
        }

        static void StrangePath(Check c)
        {
            using (var p = new PretendPlace())
            {
                string to = Path.Combine(p.Root, "Köşe's Prog%ram & (文件) #1, пример\\Suzul"); SetupChoice o = Choose(p, "zh", true, true); o.Folder = to; new SetupWork(p, Pack("1.1.0")).Install(o, quiet, go); var w = new SetupWork(p, Pack("1.2.0")); c.Equal(to, w.Look().Folder, "strange path: found again"); c.Equal(Path.Combine(to, "Suzul.exe"), WindowsPlace.ReadLink(Path.Combine(p.StartMenu, "Süzül.lnk")), "strange path: the Start menu leads there");
                using (Process a = Process.Start(new ProcessStartInfo(Path.Combine(to, "Suzul.exe")) { UseShellExecute = false, CreateNoWindow = true }))
                    try { Thread.Sleep(300); c.That(new WindowsPlace().Running(to), "strange path: an open Süzül is seen there"); w.Install(o, quiet, go); c.Equal(new Version(1, 2, 0), SetupWork.At(to), "strange path: updated while it runs"); } finally { a.Kill(); a.WaitForExit(5000); }
                new SetupWork(p, null).Remove(to, false, quiet); c.That(!Directory.Exists(to), "strange path: removed");
            }
        }

        /// <summary>Every file that Süzül writes into its settings folder is on the list of the setup.</summary>
        static void KeptNames(Check c)
        {
            string src = Path.Combine(Directory.GetCurrentDirectory(), "src"); if (!Directory.Exists(src)) return; var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string f in Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories)) if (!f.Contains(@"\Setup\") && !f.Contains(@"\src\Mac\")) foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "Combine\\((?:Settings\\.Home|Link\\.Home|Home|folder), \"([\\w-]+\\.\\w+)\"")) names.Add(m.Groups[1].Value);
            c.That(names.Count >= 10, "settings: the source was read"); foreach (string n in names) c.That(SetupWork.Kept.Contains(n), "settings: the setup knows " + n);
        }

        /// <summary>The program as package managers and Windows call it: codes, two at once, a fault. The folder is always named: without one the remover takes the folder it lies in, and that is where the tests were built.</summary>
        static void Commands(Check c)
        {
            string one = Setup.One; Func<ISetupPlace> where = Setup.Where; string language = Settings.Current.Language, here = Environment.CurrentDirectory; Setup.One = @"Local\SuzulTest." + Guid.NewGuid().ToString("N");
            try
            {
                using (var p = new PretendPlace())
                {
                    string at = "/D=" + p.Folder; Setup.Where = delegate { return p; }; new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go); c.Equal(Setup.Cancelled, Setup.Run(new[] { "/S", "/what" }), "command: a switch it does not know");
                    using (new Mutex(true, Setup.One)) c.Equal(Setup.Cancelled, Setup.Run(new[] { "/S", "/uninstall", at }), "command: another setup is open"); c.That(SetupWork.At(p.Folder) != null, "command: and nothing happened");
                    p.OpenIn.Add(p.Folder); p.Stubborn = true; c.Equal(Setup.Failed, Setup.Run(new[] { "/S", "/uninstall", at }), "command: a fault has its code"); c.Equal(1, Directory.GetFiles(p.Temp, "Suzul-Setup-*.log").Length, "command: and a log"); p.OpenIn.Clear(); c.Equal(Setup.Done, Setup.Run(new[] { "/uninstall", at, "/S" }), "command: removed without a window"); c.That(!Directory.Exists(p.Folder) && File.Exists(Path.Combine(p.Home, "settings.json")), "command: the settings stay");
                }
            }
            finally { Setup.One = one; Setup.Where = where; Settings.Current.Language = language; Environment.CurrentDirectory = here; }
        }

        /// <summary>A Süzül that was started as administrator does not let the setup knock. The update waits a moment and goes on, instead of blaming the folder.</summary>
        static void Deaf(Check c)
        {
            using (var p = new PretendPlace())
            {
                string name = @"Local\SuzulTest." + Guid.NewGuid().ToString("N"); Put(At(p, "x"), ""); File.WriteAllBytes(At(p, "Suzul.exe"), Program("1.2.0", "")); var s = new EventWaitHandleSecurity(); s.AddAccessRule(new EventWaitHandleAccessRule(WindowsIdentity.GetCurrent().User, EventWaitHandleRights.Modify, AccessControlType.Deny)); bool made;
                using (new EventWaitHandle(false, EventResetMode.AutoReset, name, out made, s)) using (Process a = Process.Start(new ProcessStartInfo(At(p, "Suzul.exe")) { UseShellExecute = false, CreateNoWindow = true }))
                    try { bool closed = true; Exception bad = null; try { closed = new WindowsPlace { Quit = name }.Close(p.Folder, 300); } catch (Exception e) { bad = e; } c.That(bad == null && !closed && !a.HasExited, "deaf: no answer is no fault" + (bad == null ? "" : ": " + bad.Message)); } finally { if (!a.HasExited) a.Kill(); a.WaitForExit(5000); }
            }
            // The setup itself lies among downloads. It must not load a library that somebody left beside it.
            string alone = Path.Combine(Directory.GetCurrentDirectory(), @"src\Setup\Alone.cs"); if (File.Exists(alone)) c.That(File.ReadAllText(alone).Contains("Main(string[] args) { OnlyWindows(); return Setup.Run(args); }"), "libraries: only those of Windows, from the first line on");
        }

        sealed class NoRoom : IOException { public NoRoom() : base("There is not enough space on the disk.") { HResult = unchecked((int)0x80070070); } }
        static void Full(Check c)
        {
            using (var p = new PretendPlace()) { string before = p.State(); p.On = delegate(string s) { if (s == @"unpack voice\speech.bin") throw new NoRoom(); }; var e = Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go)); c.That(e != null && e.Kind == SetupTrouble.Room, "full: a disk that fills up in the middle is called by its name"); c.Equal(before, p.State(), "full: and everything goes back"); }
            // What people send along with a report must not name them.
            using (var p = new PretendPlace()) { p.FailAt = "registry"; var w = new SetupWork(p, Pack("1.2.0")); var e = Trouble(() => w.Install(Choose(p), quiet, go)); string log = File.ReadAllText(w.SaveLog(e)), user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); c.That(log.IndexOf(user, StringComparison.OrdinalIgnoreCase) < 0 && log.Contains("%USERPROFILE%"), "log: without the name of the user"); }
        }
    }
}
