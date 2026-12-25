// What the setup does, without a window: install, update, repair and remove. Every change leaves a note how it is undone; when something fails in the middle,
// everything is put back and the older version still works. Files are unpacked beside the old ones first, checked, and only then change places by renaming.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace Suzul
{
    public enum SetupStep { Look, Close, Program, Voice, Place, Finish, Remove }
    public enum SetupTrouble { Other, Room, Folder, InUse, Damaged, Newer, Open }

    /// <summary>A fault in words for the user. Everything was put back before it is thrown.</summary>
    public sealed class SetupException : Exception
    {
        public readonly SetupTrouble Kind; public SetupException(SetupTrouble kind, string message, Exception why = null) : base(message, why) { Kind = kind; }
    }

    public sealed class SetupChoice { public string Folder, Language; public bool DesktopIcon, StartWithWindows, EvenIfNewer; }

    /// <summary>What is on this PC before anything is changed.</summary>
    public sealed class SetupFound
    {
        public string Folder = ""; public Version Version; public string Language; public bool DesktopIcon, StartWithWindows, Open;
        public bool Installed { get { return Version != null; } }
    }

    public sealed class SetupWork
    {
        public const string Program = "Suzul.exe", Uninstaller = "uninstall.exe", Listed = "installed.txt", LinkName = "Süzül.lnk", Publisher = "Süzül contributors";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Suzul", RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "Suzul";
        const long Spare = 20L << 20; const int CloseMs = 12000;
        // What a version from before the setup had in its folder, for removing one that left no list.
        static readonly string[] Early = { Program, "suzul-cli.exe", Uninstaller, "LICENSE", "THIRD-PARTY.md", @"voice\ggml-base-q5_1.bin", @"voice\whisper-LICENSE.txt", @"voice\whisper-server.exe", @"voice\whisper-server-compat.exe" };

        // What Süzül writes into its settings folder. Used only when that folder is not one of its own: SUZUL_HOME can name any folder. SetupTests compares this with the source.
        internal static readonly string[] Kept = { "settings.json", "memory.json", "timers.json", "routines.json", "names.json", "texts.json", "updates.json", "places.json", "bar.json", "bridge.json", "brain-count.txt", "errors.log", "trace.log", "look.jpg" };

        readonly ISetupPlace place; readonly SetupPack pack; readonly StringBuilder log = new StringBuilder(); readonly string id = Guid.NewGuid().ToString("N").Substring(0, 8);
        public SetupWork(ISetupPlace place, SetupPack pack) { this.place = place; this.pack = pack; }
        public ISetupPlace Place { get { return place; } }
        public Version Version { get { return pack == null ? null : Three(pack.Version); } }
        public long Size { get { return pack == null ? 0 : pack.Total; } }
        /// <summary>Files that are not of Süzül and therefore stayed when it was removed.</summary>
        public int Left { get; private set; }
        /// <summary>The Süzül that was open did not close, so it is still the older one that the user sees.</summary>
        public bool StillOpen { get; private set; }

        void Note(string text) { lock (log) log.Append(DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append("  ").AppendLine(text); }
        /// <summary>Writes what happened to a file, only after a fault. null when even that fails.</summary>
        public string SaveLog(Exception e)
        {
            string f = Path.Combine(place.Temp, "Suzul-Setup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".log");
            try { lock (log) File.WriteAllText(f, NoName("Süzül setup " + (pack == null ? "" : pack.Version) + ", Windows " + Environment.OSVersion.Version + "\r\n\r\n" + log + "\r\n" + e + "\r\n"), new UTF8Encoding(true)); return f; }
            catch (IOException x) { Trace.WriteLine(x); return null; } catch (UnauthorizedAccessException x) { Trace.WriteLine(x); return null; }
        }

        /// <summary>People send this file along when they ask for help, so it does not name them.</summary>
        static string NoName(string s)
        {
            string user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); if (user.Length > 3) s = Regex.Replace(s, Regex.Escape(user), "%USERPROFILE%", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); return Regex.Replace(s, @"(?i)(\b[a-z]:\\Users\\)[^\\\r\n""<>|]+(?=\\)", "$1...");
        }

        internal static Version Three(string s) { Version v; if (!Version.TryParse((s ?? "").Trim(), out v)) return null; return new Version(v.Major, v.Minor, Math.Max(0, v.Build)); }

        // ---- looking -------------------------------------------------------------------------------------------------------

        public SetupFound Look()
        {
            var f = new SetupFound { Folder = place.Folder };
            using (RegistryKey k = place.Open(UninstallKey, false)) { string at = k == null ? null : k.GetValue("InstallLocation") as string; if (!string.IsNullOrEmpty(at) && File.Exists(Path.Combine(at, Program))) f.Folder = at.TrimEnd('\\'); }
            f.Version = At(f.Folder); f.Open = f.Installed && place.Running(f.Folder); f.DesktopIcon = File.Exists(Path.Combine(place.Desktop, LinkName)); f.Language = SettingsFile.Language(SettingsOf(f.Folder));
            using (RegistryKey k = place.Open(RunKey, false)) f.StartWithWindows = k != null && k.GetValue(RunName) != null; return f;
        }
        /// <summary>The version in a folder, null when there is none.</summary>
        internal static Version At(string folder) { string exe = Path.Combine(folder, Program); return File.Exists(exe) ? Three(FileVersionInfo.GetVersionInfo(exe).FileVersion) ?? new Version(0, 0, 0) : null; }
        /// <summary>With portable.txt beside the program the settings are there too, as in Settings.Home.</summary>
        string HomeOf(string folder) { return File.Exists(Path.Combine(folder, "portable.txt")) ? Path.Combine(folder, "data") : place.Home; }
        string SettingsOf(string folder) { return Path.Combine(HomeOf(folder), "settings.json"); }

        /// <summary>The folder the user chose, with one of its own for Süzül, so that its files never lie among others.</summary>
        public static string Proper(string chosen)
        {
            string f = Path.GetFullPath(chosen.Trim().Trim('"')).TrimEnd('\\'); if (f.EndsWith(":")) f += "\\"; return Lives(f) || Path.GetFileName(f).Equals("Suzul", StringComparison.OrdinalIgnoreCase) && Empty(f) ? f : Path.Combine(f, "Suzul");      // a folder with that name can also be the source code of Süzül
        }
        static bool Empty(string f) { try { return !Directory.Exists(f) || !Directory.EnumerateFileSystemEntries(f).Any(); } catch (UnauthorizedAccessException) { return true; } }
        /// <summary>Is this folder one of Süzül, whole or damaged? Only then files with the names of ours are ours.</summary>
        static bool Lives(string folder) { return File.Exists(Path.Combine(folder, Program)) || File.Exists(Path.Combine(folder, "suzul-cli.exe")) || List(folder).Count > 0; }
        /// <summary>The folder where Süzül is now, when that is not the given one; null when there is none.</summary>
        string Elsewhere(string to)
        {
            string at; using (RegistryKey k = place.Open(UninstallKey, false)) at = k == null ? null : k.GetValue("InstallLocation") as string; if (string.IsNullOrEmpty(at)) at = place.Folder; at = at.TrimEnd('\\');      // without an entry it was scripts\install.ps1, and that knows only one folder
            return at.Equals(to.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) || At(at) == null ? null : at;
        }
        /// <summary>What the user has when Süzül goes to this folder: the one that is there, or the one that would move.</summary>
        public SetupFound Seen(string folder)
        {
            SetupFound f = Look(); f.Folder = folder; f.Version = At(folder); f.Open = f.Installed && place.Running(folder); if (f.Installed) return f;
            string other = Elsewhere(folder); Version v = other == null ? null : At(other); if (v != null && !v.Equals(Version)) { f.Version = v; f.Open = place.Running(other); } return f;
        }
        static void CheckFolder(string f)
        {
            bool ok; try { ok = Path.IsPathRooted(f) && Path.GetFullPath(f).TrimEnd('\\').Length > 3 && f.Length < 170; } catch (ArgumentException) { ok = false; } catch (NotSupportedException) { ok = false; } catch (PathTooLongException) { ok = false; }
            if (!ok) throw new SetupException(SetupTrouble.Folder, Settings.L("Bu klasör kullanılamaz: " + f, "This folder cannot be used: " + f));
        }

        // ---- undoing -------------------------------------------------------------------------------------------------------

        sealed class Undo
        {
            readonly Stack<KeyValuePair<string, Action>> back = new Stack<KeyValuePair<string, Action>>();
            public void Add(string what, Action a) { back.Push(new KeyValuePair<string, Action>(what, a)); }
            /// <summary>The last change first. One that cannot be undone does not stop the others.</summary>
            public int All(Action<string> note)
            {
                int bad = 0; while (back.Count > 0) { var b = back.Pop(); try { b.Value(); } catch (Exception e) { bad++; note("not undone: " + b.Key + ": " + e.Message); } } return bad;
            }
        }

        /// <summary>Runs the work; on a fault everything goes back, and the user gets one plain sentence.</summary>
        void Safely(Action<Undo> work)
        {
            var undo = new Undo();
            try { work(undo); }
            catch (Exception e)
            {
                Note("failed: " + e.GetType().Name + ": " + e.Message); int bad = undo.All(Note); Note(bad == 0 ? "everything was put back" : bad + " changes could not be put back"); if (e is OperationCanceledException && bad == 0) throw;
                var s = e as SetupException; SetupTrouble kind = s != null ? s.Kind : e is DamagedException ? SetupTrouble.Damaged : e is UnauthorizedAccessException || e is SecurityException ? SetupTrouble.Folder : SetupTrouble.Other;
                string text = s != null ? s.Message : kind == SetupTrouble.Damaged ? Settings.L("Bu kurulum dosyası eksik ya da bozuk inmiş. Yeniden indir.", "This setup file is incomplete or damaged. Please download it again.") : kind == SetupTrouble.Folder ? Settings.L("Windows yazmama izin vermedi: ", "Windows did not let me write: ") + e.Message : Full(e) ? Settings.L("Diskte yer kalmadı.", "The disk is full.") : e.Message;
                if (Full(e)) kind = SetupTrouble.Room; if (bad > 0) text += " " + Settings.L("Her şeyi geri koyamadım. Kurulumu yeniden çalıştırmak düzeltir.", "I could not put everything back. Running the setup again repairs it."); throw new SetupException(kind, text, e);
            }
        }
        static bool Full(Exception e) { int c = e is IOException ? e.HResult & 0xFFFF : 0; return c == 112 || c == 39; }

        /// <summary>A program that runs cannot be overwritten, but it can be renamed. Others let go of a file after a moment.</summary>
        void Rename(string from, string to)
        {
            for (int tries = 0; ; tries++)
                try { if (File.Exists(to)) File.Delete(to); File.Move(from, to); return; }
                catch (Exception e) { if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw; if (tries < 25 && File.Exists(from)) { Thread.Sleep(100); continue; } if (Full(e)) throw; Note("locked: " + from + ": " + e.Message); throw new SetupException(SetupTrouble.InUse, Settings.L(Path.GetFileName(from) + " başka bir program tarafından kullanılıyor. O programı kapatıp yeniden dene.", Path.GetFileName(from) + " is in use by another program. Close that program and try again."), e); }
        }
        /// <summary>A remover that ran from the temporary files could not delete itself then; it goes now.</summary>
        void ClearTemp() { if (!Directory.Exists(place.Temp)) return; foreach (string f in Directory.GetFiles(place.Temp, "Suzul-????????-*.old").Concat(Directory.GetFiles(place.Temp, "Suzul-uninstall-????????.exe"))) Gone(f); }
        /// <summary>The Explorer or a virus scanner may look into a folder just when it shall go. It is ours and only a remain, so nothing fails because of it; the next setup clears it away.</summary>
        void Away(string folder)
        {
            for (int tries = 0; ; tries++) try { DeleteTree(folder); return; } catch (Exception e) { if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw; if (tries < 8) { Thread.Sleep(60); continue; } Note("left: " + folder + ": " + e.Message); return; }
        }
        static bool Gone(string file) { try { File.SetAttributes(file, FileAttributes.Normal); File.Delete(file); return true; } catch (IOException) { return !File.Exists(file); } catch (UnauthorizedAccessException) { return false; } }

        // ---- installing ----------------------------------------------------------------------------------------------------

        /// <summary>tell: which step, and how much is done, 0 to 1, by bytes. stop: the user wants to go back; honoured until the files change places.</summary>
        public void Install(SetupChoice c, Action<SetupStep, double> tell, Func<bool> stop)
        {
            if (pack == null) throw new InvalidOperationException("This program has nothing to install."); string to = c.Folder; CheckFolder(to); Note("install " + pack.Version + " to " + to); ClearTemp();
            Safely(delegate(Undo undo)
            {
                tell(SetupStep.Look, 0); StillOpen = false; string other = Elsewhere(to); Version old = At(to), there = other == null ? null : At(other); if (old == null || there != null && there > old) old = there; bool ours = Lives(to); Note(old == null ? "nothing there yet" : "there is " + old + (other == null ? "" : ", in " + other));
                if (old != null && old > Version && !c.EvenIfNewer) throw new SetupException(SetupTrouble.Newer, Settings.L("Sende daha yeni bir Süzül var: " + old + ".", "You already have a newer Süzül: " + old + "."));
                place.Before("folder"); string made = to; while (!Directory.Exists(made)) { string up = Path.GetDirectoryName(made); if (string.IsNullOrEmpty(up)) throw new SetupException(SetupTrouble.Folder, Settings.L("Bu sürücü yok: " + made, "There is no such drive: " + made)); if (Directory.Exists(up)) break; made = up; }
                if (!Directory.Exists(to)) { Directory.CreateDirectory(to); string first = made; undo.Add("folder", delegate { Tidy(to, first); }); } Sweep(to);
                if (!ours) foreach (PackedFile f in pack.Files.Concat(new[] { new PackedFile { Name = Listed } })) { string file = Path.Combine(to, f.Name); if (File.Exists(file) && (f.Sha == null || !SetupPack.Matches(file, f, stop))) throw new SetupException(SetupTrouble.Folder, Settings.L("Bu klasörde başka bir programın " + f.Name + " dosyası var. Başka bir klasör seç.", "In this folder there is already a file of another program: " + f.Name + ". Choose another folder.")); }

                // What is there already and right needs no writing: an update mostly brings a new program and the same speech files.
                long all = Math.Max(1, pack.Total), done = 0; Action<SetupStep> say = delegate(SetupStep s) { tell(s, 0.98 * done / all); }; var todo = new List<PackedFile>();
                foreach (PackedFile f in pack.Files) { if (stop()) throw new OperationCanceledException(); if (SetupPack.Matches(Path.Combine(to, f.Name), f, stop)) { done += f.Size; say(StepOf(f)); } else todo.Add(f); }
                long need = todo.Sum(f => f.Size) + Spare, free = place.Free(to); Note(todo.Count + " files to write, " + Mb(need) + " needed, " + (free < 0 ? "?" : Mb(free)) + " free");
                string disk = Path.GetPathRoot(to).TrimEnd('\\'); if (free >= 0 && free < need) throw new SetupException(SetupTrouble.Room, Settings.L("Süzül'e " + Mb(need) + " gerek, " + disk + " diskinde " + Mb(free) + " boş.", "Süzül needs " + Mb(need) + ", and " + disk + " has " + Mb(free) + " free."));

                string stage = Path.Combine(to, ".new-" + id); Directory.CreateDirectory(stage); new DirectoryInfo(stage).Attributes |= FileAttributes.Hidden; undo.Add("unpacked files", delegate { Away(stage); });
                foreach (PackedFile f in todo)
                {
                    string file = Path.Combine(stage, f.Name); Directory.CreateDirectory(Path.GetDirectoryName(file)); SetupStep s = StepOf(f); say(s); place.Before("unpack " + f.Name);
                    using (var o = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16)) { pack.Unpack(f, o, delegate(int n) { done += n; say(s); }, stop); }
                    Note("unpacked and checked " + f.Name);
                }
                if (stop()) throw new OperationCanceledException();

                // Everything is here and right. Only now the open Süzül has to go, so it is away as short as possible.
                foreach (string at in new[] { other, to }) if (at != null && place.Running(at)) { tell(SetupStep.Close, 0.98); place.Before("close"); bool closed = place.Close(at, CloseMs); if (!closed) StillOpen = true; Note(closed ? "Süzül closed" : "the Süzül in " + at + " is still open; its files are renamed and go the next time"); }
                tell(SetupStep.Place, 0.985); var before = new HashSet<string>(List(to), StringComparer.OrdinalIgnoreCase); var aside = new List<string>();
                Action<string> away = delegate(string name) { string file = Path.Combine(to, name), kept = file + "." + id + ".old"; Rename(file, kept); aside.Add(kept); undo.Add(name, delegate { Rename(kept, file); }); };
                foreach (PackedFile f in todo)
                {
                    string file = Path.Combine(to, f.Name); place.Before("place " + f.Name); string folder = Path.GetDirectoryName(file); if (!Directory.Exists(folder)) { Directory.CreateDirectory(folder); undo.Add(folder, delegate { Tidy(folder, folder); }); } if (File.Exists(file)) away(f.Name);
                    Rename(Path.Combine(stage, f.Name), file); undo.Add("new " + f.Name, delegate { if (File.Exists(file)) File.Delete(file); });
                }
                foreach (string name in before) if (!pack.Files.Any(f => f.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) && File.Exists(Path.Combine(to, name))) away(name);       // files that this version does not have any more

                tell(SetupStep.Finish, 0.99); place.Before("list"); Keep(Path.Combine(to, Listed), undo);
                File.WriteAllLines(Path.Combine(to, Listed), new[] { "# Süzül " + pack.Version + ". Setup wrote these files, and uninstall.exe removes only these." }.Concat(pack.Files.Select(f => SetupPack.Hex(f.Sha) + "  " + f.Name)), new UTF8Encoding(false));
                string exe = Path.Combine(to, Program); place.Before("start menu"); Link(Path.Combine(place.StartMenu, LinkName), true, exe, undo); place.Before("desktop"); Link(Path.Combine(place.Desktop, LinkName), c.DesktopIcon, exe, undo);
                place.Before("start with windows"); StartEntry(c.StartWithWindows ? "\"" + exe + "\" --background" : null, undo); place.Before("registry"); Register(to, undo);
                if (c.Language != null) { place.Before("language"); string file = SettingsOf(to); Keep(file, undo); if (!SettingsFile.Put(file, c.Language)) Note("settings.json could not be read and was left alone"); }
                place.Before("end"); Away(stage); foreach (string f in aside) if (!Gone(f)) Note("still in use, goes the next time: " + f); if (other != null) Moved(other); Note("done"); tell(SetupStep.Finish, 1);
            });
        }
        /// <summary>The user chose another folder this time: the files in the old one go. A fault here harms nothing, so it is only written down.</summary>
        void Moved(string from)
        {
            List<string> mine = Mine(from); foreach (string name in mine.Concat(Old(from).Select(f => Below(from, f)))) { string f = Path.Combine(from, name); if (File.Exists(f) && !Gone(f)) Note("left in the old folder: " + f); }
            Tidy(Path.Combine(from, "voice"), from); Note("the old folder was cleared: " + from);
        }
        static SetupStep StepOf(PackedFile f) { return f.Name.StartsWith("voice\\", StringComparison.OrdinalIgnoreCase) ? SetupStep.Voice : SetupStep.Program; }
        public static string Mb(long bytes) { return (bytes >> 20) + " MB"; }

        /// <summary>Before a file is written over, its old bytes are kept in memory. For small files only.</summary>
        static void Keep(string file, Undo undo) { bool was = File.Exists(file); byte[] old = was ? File.ReadAllBytes(file) : null; FileAttributes marks = was ? File.GetAttributes(file) : FileAttributes.Normal; if ((marks & (FileAttributes.ReadOnly | FileAttributes.Hidden)) != 0) File.SetAttributes(file, FileAttributes.Normal); string folder = Path.GetDirectoryName(file); bool had = Directory.Exists(folder); undo.Add(file, delegate { if (was) { File.WriteAllBytes(file, old); File.SetAttributes(file, marks); } else { if (File.Exists(file)) File.Delete(file); if (!had && Directory.Exists(folder)) RemoveEmpty(folder, folder); } }); }
        void Link(string file, bool wanted, string exe, Undo undo)
        {
            if (!wanted && !File.Exists(file)) return; Keep(file, undo); if (!wanted) { File.Delete(file); return; } Directory.CreateDirectory(Path.GetDirectoryName(file)); place.Shortcut(file, exe, Settings.L("Söyle, gerisi süzülsün.", "Say it, and it glides."));
        }
        void StartEntry(string command, Undo undo)
        {
            using (RegistryKey k = place.Open(RunKey, true)) { string old = k.GetValue(RunName) as string; if (old == command) return; undo.Add("start with Windows", delegate { using (RegistryKey b = place.Open(RunKey, true)) if (old == null) b.DeleteValue(RunName, false); else b.SetValue(RunName, old); }); if (command == null) k.DeleteValue(RunName, false); else k.SetValue(RunName, command); }
        }
        void KeepKey(string key, Undo undo)
        {
            var old = new List<KeyValuePair<string, KeyValuePair<object, RegistryValueKind>>>(); bool was = false; using (RegistryKey k = place.Open(key, false)) if (k != null) { was = true; foreach (string n in k.GetValueNames()) old.Add(new KeyValuePair<string, KeyValuePair<object, RegistryValueKind>>(n, new KeyValuePair<object, RegistryValueKind>(k.GetValue(n), k.GetValueKind(n)))); }
            undo.Add("registry", delegate { place.DeleteKey(key); if (was) using (RegistryKey k = place.Open(key, true)) foreach (var v in old) k.SetValue(v.Key, v.Value.Key, v.Value.Value); });
        }
        void Register(string to, Undo undo)
        {
            KeepKey(UninstallKey, undo); string un = "\"" + Path.Combine(to, Uninstaller) + "\"";
            using (RegistryKey k = place.Open(UninstallKey, true))
            {
                k.SetValue("DisplayName", "Süzül"); k.SetValue("DisplayVersion", pack.Version); k.SetValue("Publisher", Publisher); k.SetValue("DisplayIcon", Path.Combine(to, Program) + ",0"); k.SetValue("InstallLocation", to); k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
                k.SetValue("UninstallString", un); k.SetValue("QuietUninstallString", un + " /S"); k.SetValue("EstimatedSize", (int)(pack.Total >> 10), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        // ---- files of our own ----------------------------------------------------------------------------------------------

        /// <summary>The files that a setup wrote into this folder. Only names below the folder count, whatever the list says.</summary>
        internal static List<string> List(string folder)
        {
            string file = Path.Combine(folder, Listed); if (!File.Exists(file)) return new List<string>(); string root = Path.GetFullPath(folder).TrimEnd('\\') + "\\"; var l = new List<string>();
            foreach (string line in File.ReadAllLines(file, Encoding.UTF8)) { if (line.Length < 67 || line[0] == '#') continue; string name = line.Substring(66).Trim(); try { if (Path.GetFullPath(Path.Combine(folder, name)).StartsWith(root, StringComparison.OrdinalIgnoreCase)) l.Add(name); } catch (ArgumentException) { } catch (NotSupportedException) { } } return l;
        }
        /// <summary>What may be taken out of a folder: the files on the list. A copy without a list is known by its program; anywhere else nothing is ours.</summary>
        static List<string> Mine(string folder)
        {
            List<string> l = List(folder); if (l.Count > 0) l.Add(Listed); else if (Lives(folder)) l.AddRange(Early); return l;
        }
        static string Below(string folder, string file) { return file.Substring(folder.TrimEnd('\\').Length + 1); }
        /// <summary>Remains of an earlier time: programs that were still running then, and an unpacking that was cut off.</summary>
        void Sweep(string folder)
        {
            foreach (string f in Old(folder)) Gone(f);
            foreach (string d in Directory.GetDirectories(folder, ".*")) if (Regex.IsMatch(Path.GetFileName(d), @"^\.(new|gone)-[0-9a-f]{8}$")) Away(d);
        }
        /// <summary>The files that were renamed because their program was running.</summary>
        List<string> Old(string folder)
        {
            var own = new HashSet<string>(Early.Concat(List(folder)).Concat(pack == null ? new string[0] : pack.Files.Select(f => f.Name)).Select(n => Path.GetFileName(n)), StringComparer.OrdinalIgnoreCase); var l = new List<string>();
            foreach (string d in new[] { folder, Path.Combine(folder, "voice") }) if (Directory.Exists(d)) foreach (string f in Directory.GetFiles(d, "*.old")) { Match m = Regex.Match(Path.GetFileName(f), @"^(.+)\.[0-9a-f]{1,14}\.old$"); if (m.Success && own.Contains(m.Groups[1].Value)) l.Add(f); } return l;      // the names that this setup, install.ps1 and build.ps1 give
        }
        /// <summary>Removes folders from here up to and including the last one, as long as they are empty.</summary>
        static void RemoveEmpty(string from, string upTo) { for (string d = from; d != null && d.Length >= upTo.Length; d = Path.GetDirectoryName(d)) { if (!Directory.Exists(d)) continue; if (Directory.EnumerateFileSystemEntries(d).Any()) return; Directory.Delete(d); } }
        /// <summary>A link to another folder is removed as a link; what it points to is not ours.</summary>
        internal static void DeleteTree(string folder)
        {
            var i = new DirectoryInfo(folder); if (!i.Exists) return; if ((i.Attributes & FileAttributes.ReparsePoint) != 0) { i.Delete(); return; }
            foreach (DirectoryInfo d in i.GetDirectories()) DeleteTree(d.FullName); foreach (FileInfo f in i.GetFiles()) { if ((f.Attributes & FileAttributes.ReadOnly) != 0) f.Attributes = FileAttributes.Normal; f.Delete(); } i.Attributes = FileAttributes.Directory; i.Delete();
        }

        // ---- removing ------------------------------------------------------------------------------------------------------

        /// <summary>Removes the program and its entries. The files go into one folder first, which can be taken back; settings go last and only when the user wants it.</summary>
        public void Remove(string from, bool settingsToo, Action<SetupStep, double> tell)
        {
            CheckFolder(from); Left = 0; string home = HomeOf(from); Note("remove " + from + (settingsToo ? " and the settings" : ", the settings stay")); ClearTemp(); string gone = Path.Combine(from, ".gone-" + id); bool there = Directory.Exists(from);
            Safely(delegate(Undo undo)
            {
                tell(SetupStep.Look, 0); if (place.Running(from)) { tell(SetupStep.Close, 0.1); place.Before("close"); if (!place.Close(from, CloseMs)) throw new SetupException(SetupTrouble.Open, Settings.L("Süzül hâlâ açık. Saatin yanındaki simgesinden kapat, sonra yeniden dene.", "Süzül is still open. Close it from its icon beside the clock, then try again.")); }
                tell(SetupStep.Remove, 0.25); List<string> mine = Mine(from);
                if (there)
                {
                    Sweep(from); mine.AddRange(Old(from).Select(f => Below(from, f))); Directory.CreateDirectory(gone); new DirectoryInfo(gone).Attributes |= FileAttributes.Hidden; undo.Add("folder", delegate { DropEmpty(gone); }); int n = 0;
                    foreach (string name in mine.Distinct(StringComparer.OrdinalIgnoreCase)) { string file = Path.Combine(from, name), to = Path.Combine(gone, name); n++; if (!File.Exists(file)) continue; place.Before("take " + name); Directory.CreateDirectory(Path.GetDirectoryName(to)); Rename(file, to); undo.Add(name, delegate { Rename(to, file); }); tell(SetupStep.Remove, 0.25 + 0.5 * n / mine.Count); }
                }
                string exe = Path.Combine(from, Program); place.Before("links"); foreach (string l in new[] { Path.Combine(place.StartMenu, LinkName), Path.Combine(place.Desktop, LinkName) }) if (!OfAnother(l, exe)) Link(l, false, exe, undo);
                place.Before("registry"); string entry; using (RegistryKey k = place.Open(UninstallKey, false)) entry = k == null ? null : k.GetValue("InstallLocation") as string; using (RegistryKey k = place.Open(RunKey, false)) { string run = k == null ? null : k.GetValue(RunName) as string; if (run != null && run.IndexOf(exe, StringComparison.OrdinalIgnoreCase) >= 0) StartEntry(null, undo); } if (string.IsNullOrEmpty(entry) || !File.Exists(Path.Combine(entry, Program))) { KeepKey(UninstallKey, undo); place.DeleteKey(UninstallKey); } place.Before("end");
            });
            // From here on there is no way back, and none is needed: the program is gone, only its remains are cleared away.
            tell(SetupStep.Remove, 0.85); if (there)
                try { Clear(gone); Tidy(Path.Combine(from, "voice"), from); if (Directory.Exists(from)) Left = Count(from); }
                catch (IOException e) { Note("left: " + from + ": " + e.Message); } catch (UnauthorizedAccessException e) { Note("left: " + from + ": " + e.Message); }
            if (settingsToo && Directory.Exists(home))
                try { DropSettings(home, Path.GetFileName(home).Equals(".suzul", StringComparison.OrdinalIgnoreCase) || home == Path.Combine(from, "data")); RemoveEmpty(from, from); Note("settings deleted"); }
                catch (Exception e) { if (!(e is IOException) && !(e is UnauthorizedAccessException)) throw; Note("settings: " + e.Message); throw new SetupException(SetupTrouble.Other, Settings.L("Süzül kaldırıldı ama ayar klasörünün hepsini silemedim: " + home, "Süzül was removed, but I could not delete all of the settings folder: " + home), e); }
            Note("removed"); tell(SetupStep.Remove, 1);
        }
        /// <summary>Does this link lead to another Süzül that is still there?</summary>
        static bool OfAnother(string link, string exe)
        {
            if (!File.Exists(link)) return false; string to; try { to = WindowsPlace.ReadLink(link); } catch (System.Runtime.InteropServices.COMException) { return false; } catch (IOException) { return false; } catch (UnauthorizedAccessException) { return false; }
            return to.Length > 0 && !to.Equals(exe, StringComparison.OrdinalIgnoreCase) && File.Exists(to);
        }
        /// <summary>Files and links below a folder. A link counts as one thing; nobody follows it.</summary>
        static int Count(string folder) { int n = 0; foreach (FileSystemInfo i in new DirectoryInfo(folder).GetFileSystemInfos()) if ((i.Attributes & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory) n++; else try { n += Count(i.FullName); } catch (UnauthorizedAccessException) { n++; } return n; }
        /// <summary>Empty folders are no loss when somebody looks into them just now.</summary>
        void Tidy(string from, string upTo) { try { RemoveEmpty(from, upTo); } catch (IOException e) { Note("left: " + from + ": " + e.Message); } catch (UnauthorizedAccessException e) { Note("left: " + from + ": " + e.Message); } }
        void DropEmpty(string folder) { if (!Directory.Exists(folder)) return; foreach (string d in Directory.GetDirectories(folder)) DropEmpty(d); Tidy(folder, folder); }

        /// <summary>The settings, because the user wants it. own: the folder belongs to Süzül alone. Else only what Süzül wrote goes, and files of the user in it stay.</summary>
        static void DropSettings(string home, bool own)
        {
            var i = new DirectoryInfo(home);      // also through a link: whoever moved the folder to another disk means the settings and not the link
            if (own) { foreach (DirectoryInfo d in i.GetDirectories()) DeleteTree(d.FullName); foreach (FileInfo f in i.GetFiles()) { f.Attributes = FileAttributes.Normal; f.Delete(); } i.Delete(); return; }
            foreach (FileInfo f in i.GetFiles()) if (Kept.Any(k => f.Name.Equals(k, StringComparison.OrdinalIgnoreCase) || f.Name.StartsWith(k + ".", StringComparison.OrdinalIgnoreCase) && Regex.IsMatch(f.Name, @"\.(tmp|bad|old|setup)$"))) { f.Attributes = FileAttributes.Normal; f.Delete(); }
            string keys = Path.Combine(home, "secrets"), codex = Path.Combine(home, "codex"); if (Directory.Exists(keys)) { foreach (FileInfo f in new DirectoryInfo(keys).GetFiles()) if (Regex.IsMatch(f.Name, @"\.bin(\.[0-9a-f]{32}\.tmp)?$")) { f.Attributes = FileAttributes.Normal; f.Delete(); } RemoveEmpty(keys, keys); }
            if (Directory.Exists(codex)) { foreach (string d in Directory.GetDirectories(codex)) if (Regex.IsMatch(Path.GetFileName(d), "^[0-9a-f]{32}$")) DeleteTree(d); RemoveEmpty(codex, codex); } RemoveEmpty(home, home);
        }

        /// <summary>What still runs (this program itself, or the connector while Claude holds it) cannot be deleted, but on the same disk it can move to the folder for temporary files.</summary>
        void Clear(string gone)
        {
            foreach (string f in Directory.GetFiles(gone, "*", SearchOption.AllDirectories)) if (!Gone(f)) { string to = Path.Combine(place.Temp, "Suzul-" + id + "-" + Path.GetFileName(f) + ".old"); try { File.Move(f, to); Note("still running, moved: " + to); } catch (IOException e) { Note("left: " + f + ": " + e.Message); } catch (UnauthorizedAccessException e) { Note("left: " + f + ": " + e.Message); } }
            Away(gone);
        }
    }

    /// <summary>The setup knows one field of settings.json, the language. Everything else in the file stays as it is, to the letter.</summary>
    static class SettingsFile
    {
        static Dictionary<string, object> Parse(string json) { try { return new JavaScriptSerializer().DeserializeObject(json) as Dictionary<string, object>; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; } }

        /// <summary>null: no file, no such field, or a language this version does not know.</summary>
        public static string Language(string file)
        {
            try { if (!File.Exists(file)) return null; var d = Parse(File.ReadAllText(file, Encoding.UTF8)); object v; return d != null && d.TryGetValue("Language", out v) && v is string && Tongue.Knows((string)v) ? (string)v : null; }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; }
        }

        /// <summary>False: the file is damaged; it stays as it is, and Süzül deals with it at its start.</summary>
        public static bool Put(string file, string code)
        {
            if (!Tongue.Knows(code)) throw new ArgumentException("unknown language: " + code); string old = File.Exists(file) ? File.ReadAllText(file, Encoding.UTF8) : null, now = old == null ? "{\"Language\":\"" + code + "\"}" : With(old, code); if (now == null) return false; if (now == old) return true;
            Directory.CreateDirectory(Path.GetDirectoryName(file)); string part = file + ".setup"; byte[] b = new UTF8Encoding(false).GetBytes(now); using (FileStream f = File.Create(part)) { f.Write(b, 0, b.Length); f.Flush(true); }
            for (int tries = 0; ; tries++) try { if (File.Exists(file)) File.Replace(part, file, null); else File.Move(part, file); return true; } catch (Exception e) { if (tries == 20 || !(e is IOException)) { File.Delete(part); throw; } Thread.Sleep(50); }
        }

        /// <summary>The text with the language changed or added; null when it is no JSON object.</summary>
        internal static string With(string json, string code)
        {
            if (Parse(json) == null) return null; int i = 0; Action skip = delegate { while (i < json.Length && (char.IsWhiteSpace(json[i]) || json[i] == '\uFEFF')) i++; };
            Func<string> text = delegate { int a = ++i; while (json[i] != '"') i += json[i] == '\\' ? 2 : 1; return json.Substring(a, i++ - a); };
            Action value = delegate { int depth = 0; do { char ch = json[i]; if (ch == '"') { text(); continue; } if (ch == '{' || ch == '[') depth++; else if (ch == '}' || ch == ']') { if (depth == 0) return; depth--; } else if (ch == ',' && depth == 0) return; i++; } while (i < json.Length); };
            try
            {
                string own = "\"" + code + "\""; skip(); int open = ++i; bool any = false;
                while (true) { skip(); if (json[i] == '}') break; if (json[i] == ',') { i++; continue; } any = true; string key = text(); skip(); i++; skip(); int from = i; value(); if (key != "Language") continue; string done = json.Substring(0, from) + own + json.Substring(from + json.Substring(from, i - from).TrimEnd().Length); return Right(done, code); }
                return Right(json.Substring(0, open) + "\"Language\":" + own + (any ? "," : "") + json.Substring(open), code);
            }
            catch (IndexOutOfRangeException) { return null; }
        }
        static string Right(string json, string code) { var d = Parse(json); object v; return d != null && d.TryGetValue("Language", out v) && Equals(v, code) ? json : null; }
    }
}
