// The setup, in a folder and a registry key of its own that are gone afterwards. Nothing is ever installed for real, and no window is shown.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Suzul
{
    /// <summary>A PC of its own: folders below one scratch folder, a registry key with a name nobody else has.</summary>
    sealed class PretendPlace : ISetupPlace, IDisposable
    {
        public readonly string Root = Path.Combine(Path.GetTempPath(), "suzul-setup-" + Guid.NewGuid().ToString("N").Substring(0, 12)); readonly string key = @"Software\SuzulTest-" + Guid.NewGuid();
        public long Room = 10L << 30; public string FailAt; public readonly List<string> Steps = new List<string>(); public bool Stubborn; public HashSet<string> OpenIn = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public string Started; public int Asked; public Action<string> On;
        public PretendPlace() { foreach (string d in new[] { StartMenu, Desktop, Temp }) Directory.CreateDirectory(d); }
        public string Folder { get { return Path.Combine(Root, @"Programs\Suzul"); } }
        public string StartMenu { get { return Path.Combine(Root, "Start"); } }
        public string Desktop { get { return Path.Combine(Root, "Desktop"); } }
        public string At; public string Home { get { return At ?? Path.Combine(Root, ".suzul"); } }
        public string Temp { get { return Path.Combine(Root, "Temp"); } }
        public RegistryKey Open(string k, bool write) { return write ? Registry.CurrentUser.CreateSubKey(key + "\\" + k) : Registry.CurrentUser.OpenSubKey(key + "\\" + k); }
        public void DeleteKey(string k) { Registry.CurrentUser.DeleteSubKeyTree(key + "\\" + k, false); }
        public long Free(string folder) { return Room; }
        public bool Running(string folder) { return OpenIn.Contains(folder); }
        public bool Close(string folder, int ms) { Asked++; if (Stubborn) return false; OpenIn.Remove(folder); return true; }
        public void Shortcut(string file, string exe, string text) { WindowsPlace.WriteLink(file, exe, text); }
        public void Start(string exe) { Started = exe; }
        public void Before(string step) { Steps.Add(step); if (On != null) On(step); if (step == FailAt) throw new IOException("pretended fault at " + step); }

        /// <summary>Everything that is there: files with their content, folders, registry.</summary>
        public string State()
        {
            var b = new StringBuilder(); foreach (string d in Directory.GetDirectories(Root, "*", SearchOption.AllDirectories).Where(d => !d.StartsWith(Temp)).OrderBy(x => x, StringComparer.Ordinal)) b.AppendLine("dir " + d.Substring(Root.Length));
            foreach (string f in Directory.GetFiles(Root, "*", SearchOption.AllDirectories).Where(f => !f.StartsWith(Temp)).OrderBy(x => x, StringComparer.Ordinal)) b.AppendLine("file " + f.Substring(Root.Length) + " " + (f.EndsWith(".lnk") ? WindowsPlace.ReadLink(f) : Sum(f)));
            foreach (string k in new[] { SetupWork.UninstallKey, SetupWork.RunKey }) using (RegistryKey r = Open(k, false)) if (r != null) foreach (string n in r.GetValueNames().OrderBy(x => x, StringComparer.Ordinal)) b.AppendLine("value " + k + " " + n + "=" + r.GetValue(n)); return b.ToString();
        }
        static string Sum(string f) { using (var h = System.Security.Cryptography.MD5.Create()) return SetupPack.Hex(h.ComputeHash(File.ReadAllBytes(f))); }
        public object Value(string k, string name) { using (RegistryKey r = Open(k, false)) return r == null ? null : r.GetValue(name); }
        public void Dispose() { Registry.CurrentUser.DeleteSubKeyTree(key, false); for (int i = 0; ; i++) try { if (Directory.Exists(Root)) SetupWork.DeleteTree(Root); return; } catch (Exception) { if (i == 30) throw; Thread.Sleep(100); } }
    }

    static partial class SetupTests
    {
        static string build;      // where the pretended programs are made

        public static void Run(Check c)
        {
            string language = Settings.Current.Language; build = Path.Combine(Path.GetTempPath(), "suzul-setup-build-" + Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(build);
            try
            {
                Packs(c); Arguments(c); Folders(c); Fields(c); Installs(c); Updates(c); GoesBack(c); Stops(c); Refuses(c); Another(c); Removes(c); Running(c); Asks(c); Safety(c); Sentences(c);
                Exception bad = null; var t = new Thread(delegate() { try { Pages(c); Flows(c); Shapes(c); c.Equal(build.ToLowerInvariant(), Path.GetFullPath(FolderPicker.Ask(IntPtr.Zero, "x", Path.Combine(build, "not there"), false)).ToLowerInvariant(), "folder dialog: it begins where the program would go"); } catch (Exception x) { bad = x; } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); c.That(bad == null, "setup: the window" + (bad == null ? "" : ": " + bad));
            }
            finally { Settings.Current.Language = language; Theme.Force(null, null); for (int i = 0; ; i++) try { Directory.Delete(build, true); break; } catch (Exception) { if (i == 30) throw; Thread.Sleep(100); } }
        }

        // ---- things to install -------------------------------------------------------------------------------------------------

        /// <summary>A small real program with a version. It sleeps for half a minute without a window, so that a test can see what Windows does with a program that runs.</summary>
        static byte[] Program(string version, string salt, string listens = null)
        {
            string name = "p" + Guid.NewGuid().ToString("N").Substring(0, 8); var n = new AssemblyName("Suzul" + salt) { Version = new Version(version + ".0") }; AssemblyBuilder a = AppDomain.CurrentDomain.DefineDynamicAssembly(n, AssemblyBuilderAccess.Save, build); a.DefineVersionInfoResource("Suzul", version + ".0", "test", "", "");
            ModuleBuilder m = a.DefineDynamicModule(name, name + ".exe"); TypeBuilder t = m.DefineType("P"); MethodBuilder main = t.DefineMethod("Main", MethodAttributes.Static | MethodAttributes.Public, typeof(void), Type.EmptyTypes); ILGenerator il = main.GetILGenerator(); if (listens == null) { il.Emit(OpCodes.Ldc_I4, 30000); il.Emit(OpCodes.Call, typeof(Thread).GetMethod("Sleep", new[] { typeof(int) })); } else { il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Ldc_I4_0); il.Emit(OpCodes.Ldstr, listens); il.Emit(OpCodes.Newobj, typeof(EventWaitHandle).GetConstructor(new[] { typeof(bool), typeof(EventResetMode), typeof(string) })); il.Emit(OpCodes.Ldc_I4, 30000); il.Emit(OpCodes.Callvirt, typeof(WaitHandle).GetMethod("WaitOne", new[] { typeof(int) })); il.Emit(OpCodes.Pop); } il.Emit(OpCodes.Ret); t.CreateType(); a.SetEntryPoint(main, PEFileKinds.WindowApplication); a.Save(name + ".exe"); return File.ReadAllBytes(Path.Combine(build, name + ".exe"));
        }
        static readonly byte[] speech = Bytes(3000000, 5);
        static byte[] Bytes(int n, int seed) { var b = new byte[n]; new Random(seed).NextBytes(b); return b; }
        static readonly Dictionary<string, byte[]> made = new Dictionary<string, byte[]>();
        static MemoryStream Stream(string version, bool extra = false)
        {
            string id = version + extra; byte[] all; if (made.TryGetValue(id, out all)) return new MemoryStream(all);
            string d = Path.Combine(build, "from-" + id); Directory.CreateDirectory(Path.Combine(d, "voice")); File.WriteAllBytes(Path.Combine(d, "Suzul.exe"), Program(version, "")); File.WriteAllBytes(Path.Combine(d, "suzul-cli.exe"), Program(version, "Cli")); File.WriteAllBytes(Path.Combine(d, "uninstall.exe"), Program(version, "Gone")); File.WriteAllText(Path.Combine(d, "LICENSE"), "MIT"); File.WriteAllBytes(Path.Combine(d, @"voice\speech.bin"), speech); File.WriteAllText(Path.Combine(d, @"voice\words.txt"), version); if (extra) File.WriteAllText(Path.Combine(d, "early.txt"), "only in this version");
            var files = Directory.GetFiles(d, "*", SearchOption.AllDirectories); var s = new MemoryStream(); SetupPack.Write(s, version, files.Select(f => f.Substring(d.Length + 1)).ToList(), files); made[id] = s.ToArray(); return new MemoryStream(made[id]);
        }
        static SetupPack Pack(string version, bool extra = false) { return SetupPack.Read(Stream(version, extra)); }
        static SetupChoice Choose(PretendPlace p, string language = "de", bool desktop = false, bool start = false) { return new SetupChoice { Folder = p.Folder, Language = language, DesktopIcon = desktop, StartWithWindows = start }; }
        static readonly Action<SetupStep, double> quiet = delegate { }; static readonly Func<bool> go = delegate { return false; };
        static SetupException Trouble(Action a) { try { a(); return null; } catch (SetupException e) { return e; } }
        static void Settle(PretendPlace p, string json) { Directory.CreateDirectory(p.Home); File.WriteAllText(Path.Combine(p.Home, "settings.json"), json, new UTF8Encoding(false)); }

        // ---- the parts ---------------------------------------------------------------------------------------------------------

        static void Packs(Check c)
        {
            SetupPack p = Pack("1.2.0"); c.Equal("1.2.0", p.Version, "pack: version"); c.Equal(6, p.Files.Count, "pack: files"); PackedFile f = p.Files.First(x => x.Name == @"voice\speech.bin"); var m = new MemoryStream(); long told = 0; p.Unpack(f, m, delegate(int n) { told += n; }, go); c.That(SetupPack.Same(m.ToArray(), speech) && told == speech.Length, "pack: what goes in comes out, and every byte is told");
            Func<Action<byte[]>, bool> damaged = delegate(Action<byte[]> hurt) { byte[] b = Stream("1.2.0").ToArray(); hurt(b); try { SetupPack q = SetupPack.Read(new MemoryStream(b)); foreach (PackedFile x in q.Files) q.Unpack(x, new MemoryStream(), delegate { }, go); return false; } catch (DamagedException) { return true; } };
            c.That(damaged(b => b[60] ^= 1), "pack: a wrong bit in the index is seen"); c.That(damaged(b => b[b.Length - 5000] ^= 4), "pack: a wrong bit in a file is seen"); c.That(damaged(b => b[b.Length / 2] ^= 128), "pack: a wrong bit in the big file is seen"); c.That(!damaged(b => { }), "pack: the whole one is fine");
            foreach (int cut in new[] { 0, 3, 40, 200, 100000 }) { bool seen = false; try { SetupPack.Read(new MemoryStream(Stream("1.2.0").ToArray().Take(cut).ToArray())); } catch (DamagedException) { seen = true; } c.That(seen, "pack: cut off after " + cut + " bytes is seen"); }
            foreach (string bad in new[] { @"..\x.exe", @"a\..\..\x", @"C:\x", "/x", @"\x", @"a\\b", "", "a:b" }) { bool no = false; try { SetupPack.Write(new MemoryStream(), "1", new[] { bad }, new[] { typeof(SetupTests).Assembly.Location }); } catch (ArgumentException) { no = true; } c.That(no, "pack: refuses the name " + bad); }
        }

        static void Arguments(Check c)
        {
            Func<string, SetupArguments> r = s => SetupArguments.Read(s.Split('|')); c.That(r("/S").Silent && r("-s").Silent && r("--silent").Silent && !r("/uninstall").Silent && r("/uninstall|/S").Remove, "arguments: silent and uninstall"); c.Equal(@"D:\My Programs\Suzul", r(@"/S|/D=D:\My|Programs\Suzul").Folder, "arguments: a folder with a space and without quotes"); c.Equal(@"D:\My Programs", r(@"/D=D:\My Programs|/S").Folder, "arguments: with quotes");
            c.That(r(@"/D=D:\a|/S").Silent, "arguments: something after the folder"); c.Equal("zh", r("/LANG=zh").Language, "arguments: language"); c.That(r("/LANG=xx").Bad != null && r("/what").Bad == "/what" && r("/D=").Bad != null && r("/S").Bad == null, "arguments: what it does not know is said"); c.That(r("/desktop|/startup|/downgrade").Desktop && r("/startup").Startup && r("/downgrade").Downgrade, "arguments: switches");
        }

        static void Folders(Check c)
        {
            c.Equal(@"D:\Tools\Suzul", SetupWork.Proper(@"D:\Tools"), "folder: one of its own"); c.Equal(@"D:\Suzul", SetupWork.Proper(@"D:\"), "folder: a whole disk"); c.Equal(@"D:\suzul", SetupWork.Proper(@" D:\suzul\ "), "folder: it has its name already"); c.Equal(new Version(1, 2, 0), SetupWork.Three("1.2.0.0"), "version: three numbers"); c.Equal(new Version(1, 2, 0), SetupWork.Three("1.2"), "version: two numbers"); c.Equal(null, SetupWork.Three("x"), "version: none");
            foreach (string bad in new[] { "relative", @"C:\", "" }) using (var p = new PretendPlace()) { var e = Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(new SetupChoice { Folder = bad }, quiet, go)); c.That(e != null && e.Kind == SetupTrouble.Folder, "folder: cannot be used: " + bad); }
        }

        static void Fields(Check c)
        {
            Action<string, string, string> put = (old, want, name) => c.Equal(want, SettingsFile.With(old, "zh"), "settings.json: " + name);
            put("{}", "{\"Language\":\"zh\"}", "empty"); put("{\"A\":1}", "{\"Language\":\"zh\",\"A\":1}", "added"); put("{\"Language\":\"tr\",\"A\":[1,{\"Language\":\"x\"}]}", "{\"Language\":\"zh\",\"A\":[1,{\"Language\":\"x\"}]}", "changed, and only the outer one"); put(" {\r\n  \"A\" : \"\\\"Language\\\":\\\"tr\\\",}\" ,\r\n  \"Language\" : \"tr\" ,\r\n \"B\": 1.50 }", " {\r\n  \"A\" : \"\\\"Language\\\":\\\"tr\\\",}\" ,\r\n  \"Language\" : \"zh\" ,\r\n \"B\": 1.50 }", "spaces and lines stay, words in a text do not count");
            put("{\"Language\":null}", "{\"Language\":\"zh\"}", "null"); put("{\"A\":{\"B\":[]},\"Language\":\"en\"}", "{\"A\":{\"B\":[]},\"Language\":\"zh\"}", "last"); foreach (string bad in new[] { "", "[]", "{", "{\"Language\":", "Language", "{\"A\":1", "null" }) c.Equal(null, SettingsFile.With(bad, "zh"), "settings.json: damaged stays alone: " + bad);
            using (var p = new PretendPlace()) { string f = Path.Combine(p.Home, "settings.json"); c.That(SettingsFile.Put(f, "de") && File.ReadAllText(f) == "{\"Language\":\"de\"}" && SettingsFile.Language(f) == "de", "settings.json: made when it is missing"); File.WriteAllText(f, "{oh"); c.That(!SettingsFile.Put(f, "de") && File.ReadAllText(f) == "{oh" && SettingsFile.Language(f) == null, "settings.json: a damaged one is not touched"); File.WriteAllText(f, "{\"Language\":\"fr\"}"); c.Equal(null, SettingsFile.Language(f), "settings.json: a language that is not known"); }
            // The real settings of Süzül can read what the setup wrote.
            var s = new Settings { Language = "tr", GlideMs = 120 }; s.BlockedPrograms.Add("Tür \"x\""); string json = new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(s), now = SettingsFile.With(json, "de"); c.Equal(json.Replace("\"Language\":\"tr\"", "\"Language\":\"de\""), now, "settings.json: a whole file, only one field differs");
        }

        // ---- the work ----------------------------------------------------------------------------------------------------------

        static void Installs(Check c)
        {
            using (var p = new PretendPlace())
            {
                var w = new SetupWork(p, Pack("1.2.0")); SetupFound f = w.Look(); c.That(!f.Installed && f.Folder == p.Folder && f.Language == null && !f.Open, "install: nothing is there"); double last = 0; bool back = false; var steps = new List<SetupStep>(); w.Install(Choose(p, "de"), delegate(SetupStep s, double v) { if (v < last) back = true; last = v; if (!steps.Contains(s)) steps.Add(s); }, go);
                c.That(!back && last == 1, "install: the progress only goes forward and ends at the end"); c.That(steps.Contains(SetupStep.Program) && steps.Contains(SetupStep.Voice) && steps.Contains(SetupStep.Finish) && !steps.Contains(SetupStep.Close), "install: its steps");
                c.That(SetupPack.Same(File.ReadAllBytes(Path.Combine(p.Folder, @"voice\speech.bin")), speech), "install: the files are right"); c.Equal(new Version(1, 2, 0), SetupWork.At(p.Folder), "install: the version"); c.Equal(7, Directory.GetFiles(p.Folder, "*", SearchOption.AllDirectories).Length, "install: the files, the list, and nothing else"); c.Equal(1, Directory.GetDirectories(p.Folder).Length, "install: no folder is left over");
                string link = Path.Combine(p.StartMenu, "Süzül.lnk"); c.That(File.Exists(link) && WindowsPlace.ReadLink(link).Equals(Path.Combine(p.Folder, "Suzul.exe"), StringComparison.OrdinalIgnoreCase), "install: the Start menu"); c.That(!File.Exists(Path.Combine(p.Desktop, "Süzül.lnk")) && p.Value(SetupWork.RunKey, "Suzul") == null, "install: no desktop icon and no start with Windows unless wanted");
                c.Equal("{\"Language\":\"de\"}", File.ReadAllText(Path.Combine(p.Home, "settings.json")), "install: the language"); c.Equal("Süzül", p.Value(SetupWork.UninstallKey, "DisplayName"), "installed apps: name"); c.Equal("1.2.0", p.Value(SetupWork.UninstallKey, "DisplayVersion"), "installed apps: version"); c.Equal("Süzül contributors", p.Value(SetupWork.UninstallKey, "Publisher"), "installed apps: publisher"); c.Equal((int)(w.Size >> 10), p.Value(SetupWork.UninstallKey, "EstimatedSize"), "installed apps: size");
                c.Equal("\"" + Path.Combine(p.Folder, "uninstall.exe") + "\"", p.Value(SetupWork.UninstallKey, "UninstallString"), "installed apps: command"); c.Equal("\"" + Path.Combine(p.Folder, "uninstall.exe") + "\" /S", p.Value(SetupWork.UninstallKey, "QuietUninstallString"), "installed apps: quiet command"); c.That(File.Exists(((string)p.Value(SetupWork.UninstallKey, "DisplayIcon")).Split(',')[0]), "installed apps: icon");
                w = new SetupWork(p, Pack("1.2.0")); f = w.Look(); c.That(f.Installed && f.Version == w.Version && f.Language == "de" && !f.DesktopIcon && !f.StartWithWindows, "install: it is found again");
                // Repair: one file is damaged, one is missing, the others are left alone.
                string big = Path.Combine(p.Folder, @"voice\speech.bin"); DateTime old = new DateTime(2020, 1, 1); File.SetLastWriteTime(big, old); File.WriteAllText(Path.Combine(p.Folder, "LICENSE"), "MIX"); File.Delete(Path.Combine(p.Folder, @"voice\words.txt")); w.Install(Choose(p, null, true, true), quiet, go);
                c.That(File.ReadAllText(Path.Combine(p.Folder, "LICENSE")) == "MIT" && File.Exists(Path.Combine(p.Folder, @"voice\words.txt")), "repair: what was wrong is right again"); c.Equal(old, File.GetLastWriteTime(big), "repair: what was right is not written again"); c.That(File.Exists(Path.Combine(p.Desktop, "Süzül.lnk")), "repair: the desktop icon when wanted"); c.Equal("\"" + Path.Combine(p.Folder, "Suzul.exe") + "\" --background", p.Value(SetupWork.RunKey, "Suzul"), "repair: start with Windows as the settings of Süzül write it"); c.Equal(StartupEntry.Command(Path.Combine(p.Folder, "Suzul.exe")), p.Value(SetupWork.RunKey, "Suzul"), "start with Windows: the same command as in the settings");
                w.Install(Choose(p, null), quiet, go); c.That(!File.Exists(Path.Combine(p.Desktop, "Süzül.lnk")) && p.Value(SetupWork.RunKey, "Suzul") == null, "repair: both go when they are switched off");
            }
        }

        static void Updates(Check c)
        {
            using (var p = new PretendPlace())
            {
                new SetupWork(p, Pack("1.1.0", true)).Install(Choose(p, "tr"), quiet, go); const string mine = "{\"Language\":\"tr\",\"Mouse\":\"quiet\", \"GlideMs\":77,\"Other\":[1,2]}"; Settle(p, mine); File.WriteAllText(Path.Combine(p.Folder, "my notes.txt"), "mine"); string big = Path.Combine(p.Folder, @"voice\speech.bin"); DateTime old = new DateTime(2020, 1, 1); File.SetLastWriteTime(big, old); File.WriteAllText(Path.Combine(p.Folder, "Suzul.exe.20260101120000.old"), "from an earlier update");
                p.OpenIn.Add(p.Folder); var w = new SetupWork(p, Pack("1.2.0")); c.That(w.Look().Open, "update: the open Süzül is seen"); var steps = new List<SetupStep>(); w.Install(Choose(p, "de"), delegate(SetupStep s, double v) { steps.Add(s); }, go);
                c.Equal(new Version(1, 2, 0), SetupWork.At(p.Folder), "update: the new version"); c.That(p.Asked == 1 && steps.Contains(SetupStep.Close), "update: the open Süzül is asked to close"); c.Equal(mine.Replace("\"tr\"", "\"de\""), File.ReadAllText(Path.Combine(p.Home, "settings.json")), "update: the settings stay to the letter, only the language changes"); c.Equal(old, File.GetLastWriteTime(big), "update: the same speech files are not written again");
                c.That(!File.Exists(Path.Combine(p.Folder, "early.txt")), "update: a file that is no longer part of it goes"); c.That(File.Exists(Path.Combine(p.Folder, "my notes.txt")), "update: a file of the user stays"); c.Equal(0, Directory.GetFiles(p.Folder, "*.old", SearchOption.AllDirectories).Length, "update: nothing old is left"); c.Equal("1.2.0", p.Value(SetupWork.UninstallKey, "DisplayVersion"), "update: the version in Installed apps");
                p.Stubborn = true; p.OpenIn.Add(p.Folder); new SetupWork(p, Pack("1.3.0")).Install(Choose(p, null), quiet, go); c.Equal(new Version(1, 3, 0), SetupWork.At(p.Folder), "update: also when the open Süzül does not close");
            }
        }

        /// <summary>For every step that changes something: a fault there leaves the PC exactly as it was.</summary>
        static void GoesBack(Check c)
        {
            List<string> all; using (var p = new PretendPlace()) { new SetupWork(p, Pack("1.1.0", true)).Install(Choose(p, "tr", true, false), quiet, go); p.Steps.Clear(); new SetupWork(p, Pack("1.2.0")).Install(Choose(p, "de", false, true), quiet, go); all = p.Steps.Distinct().ToList(); } c.That(all.Count >= 14, "undo: steps that can fail: " + all.Count);
            foreach (string step in all) using (var p = new PretendPlace())
                {
                    new SetupWork(p, Pack("1.1.0", true)).Install(Choose(p, "tr", true, false), quiet, go); Settle(p, "{\"Language\":\"tr\",\"A\":1}"); string before = p.State(); p.FailAt = step; var w = new SetupWork(p, Pack("1.2.0")); var e = Trouble(() => w.Install(Choose(p, "de", false, true), quiet, go));
                    c.That(e != null && e.Message.Contains("pretended"), "undo: the fault is told: " + step); c.Equal(before, p.State(), "undo: an update that fails at: " + step); string log = w.SaveLog(e); c.That(log != null && File.ReadAllText(log).Contains("everything was put back"), "undo: the log says so: " + step);
                }
            using (var p = new PretendPlace()) { new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go); all = p.Steps.Distinct().ToList(); }
            foreach (string step in all) using (var p = new PretendPlace()) { string before = p.State(); p.FailAt = step; c.That(Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(Choose(p, "de", true, true), quiet, go)) != null, "undo: fault: " + step); c.Equal(before, p.State(), "undo: a first install that fails at: " + step); }
            using (var p = new PretendPlace()) { new SetupWork(p, Pack("1.2.0")).Install(Choose(p, "tr", true, true), quiet, go); p.Steps.Clear(); new SetupWork(p, null).Remove(p.Folder, false, quiet); all = p.Steps.Distinct().ToList(); }
            foreach (string step in all) using (var p = new PretendPlace()) { new SetupWork(p, Pack("1.2.0")).Install(Choose(p, "tr", true, true), quiet, go); string before = p.State(); p.FailAt = step; c.That(Trouble(() => new SetupWork(p, null).Remove(p.Folder, true, quiet)) != null, "undo: fault: " + step); c.Equal(before, p.State(), "undo: a removing that fails at: " + step); }
        }

        static void Stops(Check c)
        {
            using (var p = new PretendPlace())
            {
                new SetupWork(p, Pack("1.1.0")).Install(Choose(p, "tr"), quiet, go); File.WriteAllText(Path.Combine(p.Folder, @"voice\speech.bin"), "x"); string before = p.State(); double at = 0; bool stopped = false; try { new SetupWork(p, Pack("1.2.0")).Install(Choose(p), delegate(SetupStep s, double v) { at = v; }, delegate { return at > 0.4; }); } catch (OperationCanceledException) { stopped = true; }
                c.That(stopped && at < 0.9, "cancel: it stops in the middle of a file"); c.Equal(before, p.State(), "cancel: everything is as before");
            }
        }

        static void Refuses(Check c)
        {
            using (var p = new PretendPlace())
            {
                p.Room = 1 << 20; string before = p.State(); var e = Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go)); c.That(e != null && e.Kind == SetupTrouble.Room && e.Message.Contains("MB"), "room: too little is said before anything is written"); c.Equal(before, p.State(), "room: nothing was changed"); p.Room = 10L << 30;
                new SetupWork(p, Pack("1.3.0")).Install(Choose(p), quiet, go); before = p.State(); e = Trouble(() => new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go)); c.That(e != null && e.Kind == SetupTrouble.Newer && e.Message.Contains("1.3.0"), "newer: it is not replaced unasked"); c.Equal(before, p.State(), "newer: nothing was changed"); SetupChoice o = Choose(p); o.EvenIfNewer = true; new SetupWork(p, Pack("1.2.0")).Install(o, quiet, go); c.Equal(new Version(1, 2, 0), SetupWork.At(p.Folder), "newer: replaced when the user says so");
                byte[] b = Stream("1.4.0").ToArray(); b[b.Length - 3000] ^= 1; File.Delete(Path.Combine(p.Folder, @"voice\speech.bin")); before = p.State(); e = Trouble(() => new SetupWork(p, SetupPack.Read(new MemoryStream(b))).Install(Choose(p), quiet, go)); c.That(e != null && e.Kind == SetupTrouble.Damaged, "damaged: said in plain words"); c.Equal(before, p.State(), "damaged: nothing was changed");
                using (new FileStream(Path.Combine(p.Folder, "LICENSE"), FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { File.WriteAllText(Path.Combine(p.Folder, @"voice\words.txt"), "x"); e = Trouble(() => new SetupWork(p, Pack("1.4.0")).Install(Choose(p), quiet, go)); } c.That(e != null && SetupWork.At(p.Folder).ToString() == "1.2.0", "in use: a file that nobody lets go of stops it, and the old version stays");
            }
        }

        static void Another(Check c)
        {
            using (var p = new PretendPlace())
            {
                new SetupWork(p, Pack("1.1.0")).Install(Choose(p, "tr", true, true), quiet, go); string there = Path.Combine(p.Root, @"Other disk\Suzul"); File.WriteAllText(Path.Combine(p.Folder, "mine.txt"), "x"); SetupChoice o = Choose(p, null, true, true); o.Folder = there; new SetupWork(p, Pack("1.2.0")).Install(o, quiet, go);
                c.Equal("mine.txt", string.Join("|", Directory.GetFiles(p.Folder, "*", SearchOption.AllDirectories).Select(y => Path.GetFileName(y))), "another folder: the old files go, a file of the user stays"); SetupFound f = new SetupWork(p, null).Look(); c.That(f.Folder == there && f.Version.ToString() == "1.2.0", "another folder: it is found there"); c.Equal(Path.Combine(there, "Suzul.exe"), WindowsPlace.ReadLink(Path.Combine(p.Desktop, "Süzül.lnk")), "another folder: the icon points to it"); c.That(((string)p.Value(SetupWork.RunKey, "Suzul")).Contains("Other disk"), "another folder: the start entry too");
            }
        }

        static void Removes(Check c)
        {
            using (var p = new PretendPlace())
            {
                new SetupWork(p, Pack("1.2.0")).Install(Choose(p, "tr", true, true), quiet, go); Settle(p, "{\"Language\":\"tr\"}"); double last = 0; bool back = false; var w = new SetupWork(p, null); w.Remove(p.Folder, false, delegate(SetupStep s, double v) { if (v < last) back = true; last = v; }); c.That(!back && last == 1, "remove: the progress"); c.That(!Directory.Exists(p.Folder) && w.Left == 0, "remove: the folder is gone");
                c.That(!File.Exists(Path.Combine(p.StartMenu, "Süzül.lnk")) && !File.Exists(Path.Combine(p.Desktop, "Süzül.lnk")) && p.Value(SetupWork.RunKey, "Suzul") == null, "remove: icons and start entry"); using (RegistryKey k = p.Open(SetupWork.UninstallKey, false)) c.That(k == null, "remove: Installed apps"); c.That(File.Exists(Path.Combine(p.Home, "settings.json")), "remove: the settings stay unless the user says otherwise");
                w.Remove(p.Folder, false, quiet); c.That(true, "remove: twice is no fault");
            }
            using (var p = new PretendPlace())
            {
                // Settings deleted on request; a link inside them is removed as a link. Files of the user in the program folder stay.
                new SetupWork(p, Pack("1.2.0")).Install(Choose(p, "tr"), quiet, go); File.WriteAllText(Path.Combine(p.Folder, "mine.txt"), "x"); Settle(p, "{}"); string other = Path.Combine(p.Root, "precious"); Directory.CreateDirectory(other); File.WriteAllText(Path.Combine(other, "photo.txt"), "x"); Directory.CreateDirectory(Path.Combine(p.Home, "secrets")); File.WriteAllText(Path.Combine(p.Home, @"secrets\key.bin"), "x"); File.SetAttributes(Path.Combine(p.Home, @"secrets\key.bin"), FileAttributes.ReadOnly);
                using (Process j = Process.Start(new ProcessStartInfo("cmd.exe", "/d /c mklink /J \"" + Path.Combine(p.Home, "link") + "\" \"" + other + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true })) { j.StandardOutput.ReadToEnd(); j.WaitForExit(); } c.That(File.Exists(Path.Combine(p.Home, @"link\photo.txt")), "remove: the test has a link");
                using (RegistryKey k = p.Open(SetupWork.RunKey, true)) k.SetValue("Suzul", "\"D:\\another copy\\Suzul.exe\" --background"); var w = new SetupWork(p, null); w.Remove(p.Folder, true, quiet); c.That(!Directory.Exists(p.Home), "remove: the settings go when the user wants it"); c.That(File.Exists(Path.Combine(other, "photo.txt")), "remove: what a link points to stays"); c.That(w.Left == 1 && File.Exists(Path.Combine(p.Folder, "mine.txt")), "remove: a file of the user stays, and is counted"); c.That(p.Value(SetupWork.RunKey, "Suzul") != null, "remove: the start entry of another copy stays");
            }
            using (var p = new PretendPlace())
            {
                // One that scripts\install.ps1 put there, without a list.
                Directory.CreateDirectory(Path.Combine(p.Folder, "voice")); foreach (string f in new[] { "Suzul.exe", "suzul-cli.exe", "LICENSE", @"voice\whisper-server.exe", @"voice\ggml-base-q5_1.bin", "suzul-cli.exe.20260101.old" }) File.WriteAllText(Path.Combine(p.Folder, f), "x"); new SetupWork(p, null).Remove(p.Folder, false, quiet); c.That(!Directory.Exists(p.Folder), "remove: also a copy that has no list");
                // A list that points outside does not make anything outside go.
                Directory.CreateDirectory(p.Folder); string outside = Path.Combine(p.Root, "outside.txt"); File.WriteAllText(outside, "x"); File.WriteAllText(Path.Combine(p.Folder, "Suzul.exe"), "x"); File.WriteAllLines(Path.Combine(p.Folder, "installed.txt"), new[] { new string('0', 64) + @"  ..\..\outside.txt", new string('0', 64) + "  Suzul.exe", new string('0', 64) + "  " + outside }); new SetupWork(p, null).Remove(p.Folder, false, quiet); c.That(File.Exists(outside) && !File.Exists(Path.Combine(p.Folder, "Suzul.exe")), "remove: only below its own folder");
            }
            using (var p = new PretendPlace()) { new SetupWork(p, Pack("1.2.0")).Install(Choose(p), quiet, go); p.OpenIn.Add(p.Folder); p.Stubborn = true; string before = p.State(); var e = Trouble(() => new SetupWork(p, null).Remove(p.Folder, false, quiet)); c.That(e != null && e.Kind == SetupTrouble.Open, "remove: an open Süzül that does not close is never forced"); c.Equal(before, p.State(), "remove: and nothing was changed"); }
        }

        /// <summary>With programs that really run: what Windows allows and what not.</summary>
        static void Running(Check c)
        {
            using (var p = new PretendPlace())
            {
                new SetupWork(p, Pack("1.1.0")).Install(Choose(p), quiet, go); Process a = null, b = null, d = null;
                try
                {
                    a = Process.Start(new ProcessStartInfo(Path.Combine(p.Folder, "Suzul.exe")) { UseShellExecute = false, CreateNoWindow = true }); b = Process.Start(new ProcessStartInfo(Path.Combine(p.Folder, "suzul-cli.exe")) { UseShellExecute = false, CreateNoWindow = true }); Thread.Sleep(400); c.That(!a.HasExited && !b.HasExited, "running: the pretended programs run");
                    var real = new WindowsPlace(); c.That(real.Running(p.Folder) && !real.Running(p.Root), "running: seen by its folder"); new SetupWork(p, Pack("1.2.0")).Install(Choose(p, null), quiet, go); c.Equal(new Version(1, 2, 0), SetupWork.At(p.Folder), "running: replaced while it runs"); c.Equal(2, Directory.GetFiles(p.Folder, "*.old").Length, "running: what runs keeps its old file"); c.That(!a.HasExited, "running: nobody was stopped");
                    d = Process.Start(new ProcessStartInfo(Path.Combine(p.Folder, "uninstall.exe")) { UseShellExecute = false, CreateNoWindow = true }); Thread.Sleep(300); var w = new SetupWork(p, null); w.Remove(p.Folder, false, quiet); c.That(!Directory.Exists(p.Folder), "running: the folder goes although three of its programs run, the remover among them"); c.That(!d.HasExited, "running: the remover goes on"); c.That(Directory.GetFiles(p.Temp, "*.old").Length >= 1, "running: it waits among the temporary files"); d.Kill(); d.WaitForExit(5000); a.Kill(); a.WaitForExit(5000); b.Kill(); b.WaitForExit(5000); new SetupWork(p, Pack("1.2.0")).Install(Choose(p, null), quiet, go); c.Equal(0, Directory.GetFiles(p.Temp, "*.old").Length, "running: the next setup clears them away");
                }
                finally { foreach (Process x in new[] { a, b, d }) if (x != null) { if (!x.HasExited) x.Kill(); x.WaitForExit(5000); x.Dispose(); } }
            }
        }

        static void Asks(Check c)
        {
            using (var p = new PretendPlace())
            {
                string name = @"Local\SuzulTest." + Guid.NewGuid().ToString("N"); Directory.CreateDirectory(p.Folder); File.WriteAllBytes(Path.Combine(p.Folder, "Suzul.exe"), Program("1.2.0", "", name)); var place = new WindowsPlace { Quit = name }; c.That(place.Close(p.Folder, 100), "close: nobody is there");
                using (Process a = Process.Start(new ProcessStartInfo(Path.Combine(p.Folder, "Suzul.exe")) { UseShellExecute = false, CreateNoWindow = true })) { EventWaitHandle there = null; for (int i = 0; i < 100 && !EventWaitHandle.TryOpenExisting(name, out there); i++) Thread.Sleep(50); if (there != null) there.Dispose(); c.That(place.Running(p.Folder), "close: it is open"); c.That(place.Close(p.Folder, 8000) && !place.Running(p.Folder), "close: it is asked, and goes by itself"); if (!a.WaitForExit(3000)) a.Kill(); }
            }
        }

        /// <summary>What the last page offers must work at once, without any connection, in every language.</summary>
        static void Sentences(Check c)
        {
            foreach (TongueInfo t in Tongue.All)
            {
                Settings.Current.Language = t.Code; Foreign.Forget(); var i = new Intents(new Helpers(Path.Combine(build, "home-" + t.Code))); var x = new IntentContext(); x.Apps.Add(new AppEntry { Name = t.Code == "tr" ? "Hesap Makinesi" : t.Code == "de" ? "Rechner" : t.Code == "zh" ? "计算器" : "Calculator", Id = "" });
                foreach (string s in SetupView.Tries()) { var r = i.Resolve(s, x); c.That(r.IsLocal, t.Name + ": Süzül does this by itself: " + s); }
            }
        }

        // ---- the window --------------------------------------------------------------------------------------------------------

        static SetupView View(Action<SetupModel> set) { var v = new SetupView(); SetupModel m = v.Model; m.Version = new Version(1, 2, 0); m.Size = 73L << 20; m.UsualFolder = m.Folder = @"C:\Users\Sam\AppData\Local\Programs\Suzul"; m.SettingsFolder = @"C:\Users\Sam\.suzul"; if (set != null) set(m); return v; }
        static void Lay(SetupView v) { v.Finish(); v.Root.Measure(new Size(760, 500)); v.Root.Arrange(new Rect(0, 0, 760, 500)); v.Root.UpdateLayout(); }
        static void Walk(DependencyObject o, List<FrameworkElement> l) { var e = o as FrameworkElement; if (e != null && (e.Visibility != Visibility.Visible || e.Opacity == 0)) return; if (e is TextBlock || e is Button || e is CheckBox) { l.Add(e); if (!(e is TextBlock)) return; } for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Walk(VisualTreeHelper.GetChild(o, i), l); }

        static void Pages(Check c)
        {
            var longest = new SetupException(SetupTrouble.InUse, ""); Theme.Force(ThemeKind.Light, false);
            var pages = new Dictionary<string, Func<SetupView>> {
                { "welcome", () => { var v = View(null); v.Show(SetupPage.Welcome); return v; } }, { "options", () => { var v = View(m => m.Options = true); v.Show(SetupPage.Welcome); return v; } }, { "update", () => { var v = View(m => m.Found = new SetupFound { Version = new Version(1, 1, 0), Open = true }); v.Show(SetupPage.Welcome); return v; } }, { "newer", () => { var v = View(m => m.Found = new SetupFound { Version = new Version(1, 10, 12) }); v.Show(SetupPage.Welcome); return v; } }, { "repair", () => { var v = View(m => m.Found = new SetupFound { Version = new Version(1, 2, 0), Open = true }); v.Show(SetupPage.Welcome); return v; } },
                { "working", () => { var v = View(m => m.Step = SetupStep.Voice); v.Show(SetupPage.Working); return v; } }, { "ready", () => { var v = View(null); v.Show(SetupPage.Ready); return v; } }, { "ready, the older one open", () => { var v = View(m => m.StillOpen = true); v.Show(SetupPage.Ready); return v; } }, { "trouble", () => { var v = View(m => { m.Fault = new SetupException(SetupTrouble.Room, Settings.L("whisper-server-compat.exe başka bir program tarafından kullanılıyor. O programı kapatıp yeniden dene.", "whisper-server-compat.exe is in use by another program. Close that program and try again.")); m.Log = "x"; }); v.Show(SetupPage.Trouble); return v; } },
                { "leave", () => { var v = View(m => m.Removing = true); v.Show(SetupPage.Leave); return v; } }, { "gone", () => { var v = View(m => { m.Removing = true; m.Left = 2; }); v.Show(SetupPage.Gone); return v; } } };
            foreach (TongueInfo t in Tongue.All)
            {
                Settings.Current.Language = t.Code;
                foreach (var p in pages)
                {
                    SetupView v = p.Value(); Lay(v); var all = new List<FrameworkElement>(); Walk(v.Root, all); string at = "page " + p.Key + " in " + t.Name; var boxes = all.Select(e => new { E = e, B = e.TransformToAncestor(v.Root).TransformBounds(new Rect(e.RenderSize)) }).ToList();
                    foreach (var b in boxes) if (b.B.Left < 0 || b.B.Top < 0 || b.B.Right > 760 - (b.E is TextBlock ? 40 : 0) && b.B.Top > 60 || b.B.Bottom > 490) c.That(false, at + ": outside: " + Word(b.E) + " " + b.B); for (int i = 0; i < boxes.Count; i++) for (int j = i + 1; j < boxes.Count; j++) { Rect r = Rect.Intersect(boxes[i].B, boxes[j].B); if (!r.IsEmpty && r.Width > 1 && r.Height > 3) c.That(false, at + ": one over the other: " + Word(boxes[i].E) + " / " + Word(boxes[j].E)); }
                    foreach (var b in boxes) { var x = b.E as TextBlock; if (x == null || x.TextWrapping == TextWrapping.Wrap || x.TextTrimming != TextTrimming.None) continue; var free = new TextBlock { Text = x.Text, FontFamily = x.FontFamily, FontSize = x.FontSize, FontWeight = x.FontWeight }; free.Measure(new Size(5000, 5000)); if (free.DesiredSize.Width > b.B.Width / 0.6 + 2 || x.RenderTransform is TranslateTransform && free.DesiredSize.Width > x.RenderSize.Width + 2) c.That(false, at + ": cut: " + x.Text); }
                    foreach (Control k in v.Controls()) { string name = AutomationProperties.GetName(k); if (name.Length == 0) name = ((k as ContentControl) == null ? "" : ((ContentControl)k).Content as string) ?? ""; c.That(name.Length > 0, at + ": a control has a name for the screen reader"); } c.That(p.Key == "working" || v.MainButton != null && v.MainButton.IsDefault, at + ": Enter presses the main button"); c.That(!string.IsNullOrEmpty(v.Spoken), at + ": the page is told");
                }
            }
            Settings.Current.Language = "en"; foreach (ThemeKind k in new[] { ThemeKind.Light, ThemeKind.Dark, ThemeKind.HighContrast }) { Theme.Force(k, false); Theme t = Theme.Current; c.That(Theme.Contrast(t.Ink, t.Card) >= 4.5 && Theme.Contrast(t.Soft, t.Card) >= 4.5 && Theme.Contrast(t.Soft, t.Page) >= 4.5 && Theme.Contrast(t.OnPrimary, t.Primary) >= 4.5, "setup: texts can be read, " + k); }
        }
        static string Word(FrameworkElement e) { var t = e as TextBlock; return t != null ? t.Text : e is ContentControl ? ((ContentControl)e).Content as string ?? e.GetType().Name : e.GetType().Name; }

        static void Pump(Func<bool> until) { var clock = Stopwatch.StartNew(); while (!until() && clock.ElapsedMilliseconds < 20000) { var f = new DispatcherFrame(); Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate { f.Continue = false; })); Dispatcher.PushFrame(f); Thread.Sleep(5); } }

        static void Flows(Check c)
        {
            Theme.Force(ThemeKind.Dark, false);
            using (var p = new PretendPlace())
            {
                bool left = false; var v = new SetupView(); var f = new SetupFlow(v, new SetupWork(p, Pack("1.2.0")), false) { Leave = delegate { left = true; } }; Settings.Current.Language = "tr"; f.Begin(new SetupArguments(), null); c.That(v.Page == SetupPage.Welcome && Settings.Current.Language == "en", "flow: English is chosen first"); v.Language("de"); c.That(v.Page == SetupPage.Welcome && Settings.Current.Language == "de", "flow: the window changes its language at once");
                v.Model.DesktopIcon = true; v.Main(); c.That(v.Page == SetupPage.Working && !f.MayClose, "flow: it works, and the window stays"); Pump(() => v.Page != SetupPage.Working); c.Equal(SetupPage.Ready, v.Page, "flow: ready" + (v.Model.Fault == null ? "" : ": " + v.Model.Fault.Message)); c.That(f.Result == Setup.Done && f.MayClose, "flow: done"); c.That(File.Exists(Path.Combine(p.Desktop, "Süzül.lnk")) && SettingsFile.Language(Path.Combine(p.Home, "settings.json")) == "de", "flow: what was chosen is done"); v.Main(); c.That(left && p.Started == Path.Combine(p.Folder, "Suzul.exe"), "flow: \"Start Süzül\" starts it and closes the setup");
                v = new SetupView(); f = new SetupFlow(v, new SetupWork(p, Pack("1.3.0")), false); f.Begin(new SetupArguments(), null); c.That(Settings.Current.Language == "de" && v.Model.DesktopIcon && v.Model.Found.Installed, "flow: an update begins with what the user has"); p.FailAt = "registry"; v.Main(); Pump(() => v.Page != SetupPage.Working); c.That(v.Page == SetupPage.Trouble && v.Model.Log != null && f.Result == Setup.Failed && f.MayClose, "flow: a fault has a page and a log"); p.FailAt = null; v.Main(); Pump(() => v.Page != SetupPage.Working); c.That(v.Page == SetupPage.Ready && f.Result == Setup.Done, "flow: trying again works");
                v = new SetupView(); f = new SetupFlow(v, new SetupWork(p, Pack("1.2.0")), false) { Leave = delegate { left = true; } }; left = false; f.Begin(new SetupArguments(), null); c.That(v.Model.Newer, "flow: newer is seen"); v.Main(); c.That(left && f.Result == Setup.NewerThere && SetupWork.At(p.Folder).ToString() == "1.3.0", "flow: the newer one stays"); v.Second(); Pump(() => v.Page != SetupPage.Working); c.That(v.Page == SetupPage.Ready && SetupWork.At(p.Folder).ToString() == "1.2.0", "flow: the older one only when it was chosen");
                // Another folder: the page tells what the user has, wherever it is now.
                v = new SetupView(); f = new SetupFlow(v, new SetupWork(p, Pack("1.4.0")), false); f.Begin(new SetupArguments(), null); f.Take(Path.Combine(p.Root, "New place")); c.That(v.Model.Folder == Path.Combine(p.Root, @"New place\Suzul") && v.Model.Found.Installed && v.Model.Found.Version.ToString() == "1.2.0" && !v.Model.Newer, "flow: another folder is still an update"); v = new SetupView(); f = new SetupFlow(v, new SetupWork(p, Pack("1.1.0")), false); f.Begin(new SetupArguments { Folder = Path.Combine(p.Root, "New place") }, null); c.That(v.Model.Newer, "flow: a newer one is also seen from another folder"); v = new SetupView(); f = new SetupFlow(v, new SetupWork(p, Pack("1.2.0")), false); f.Begin(new SetupArguments { Folder = Path.Combine(p.Root, "New place") }, null); c.That(!v.Model.Found.Installed, "flow: the same version in another folder is an install and no repair");
                p.OpenIn.Add(p.Folder); p.Stubborn = true; v = new SetupView(); f = new SetupFlow(v, new SetupWork(p, Pack("1.2.0")), false); f.Begin(new SetupArguments(), null); v.Main(); Pump(() => v.Page != SetupPage.Working); c.That(v.Page == SetupPage.Ready && v.Model.StillOpen, "flow: an older Süzül that did not close is told on the last page"); p.Stubborn = false; p.OpenIn.Clear();
                // Cancel: the work waits in the middle until the button was pressed.
                string before = p.State(); v = new SetupView(); f = new SetupFlow(v, new SetupWork(p, Pack("1.4.0")), false); f.Begin(new SetupArguments(), null); Action job = null; f.Beside = delegate(Action a) { job = a; }; v.Main(); f.Back(); c.That(v.Model.Stopping && v.Page == SetupPage.Working, "flow: cancel is seen"); var th = new Thread(delegate() { job(); }); th.Start(); Pump(() => v.Page != SetupPage.Working); th.Join(); c.That(v.Page == SetupPage.Welcome && f.MayClose && !v.Model.Stopping, "flow: after cancel it is at the beginning again"); c.Equal(before, p.State(), "flow: cancel left everything as it was");
                v = new SetupView(); f = new SetupFlow(v, new SetupWork(p, null), true); f.Begin(new SetupArguments { Folder = p.Folder }, null); c.That(v.Page == SetupPage.Leave && !v.Model.DropSettings, "flow: removing asks first, and the settings stay unless chosen"); v.Main(); Pump(() => v.Page != SetupPage.Working); c.That(v.Page == SetupPage.Gone && !Directory.Exists(p.Folder) && File.Exists(Path.Combine(p.Home, "settings.json")), "flow: removed");
            }
        }

        /// <summary>The line never shows more than what is done, and it needs a moment so that somebody can see it.</summary>
        static void Shapes(Check c)
        {
            Theme.Force(ThemeKind.Light, true); var s = new SetupScene(); s.Measure(new Size(760, 500)); s.Arrange(new Rect(0, 0, 760, 500)); s.Begin(300, false); s.Progress = 0.3; s.Pose(0.5); double early = s.Shown; s.Pose(4); c.That(early > 0.05 && early < 0.3 && Math.Abs(s.Shown - 0.3) < 1e-6 && !s.Arrived, "line: it waits at what is done"); s.Progress = 1; s.Pose(1); c.That(s.Shown < 1, "line: not faster than one can see"); s.Pose(3); c.That(s.Arrived, "line: it arrives");
            s.Return(); s.Pose(1); c.That(s.Arrived && s.Shown == 0, "line: and goes back"); Settings.Current.Language = "en"; c.Equal("64%", SetupScene.Percent(0.649), "line: percent"); Settings.Current.Language = "de"; c.Equal("64\u00A0%", SetupScene.Percent(0.64), "line: percent in German"); Settings.Current.Language = "tr"; c.Equal("%64", SetupScene.Percent(0.64), "line: percent in Turkish"); Settings.Current.Language = "en"; Theme.Force(ThemeKind.Light, false); s = new SetupScene(); s.Begin(300, false); s.Progress = 0.5; c.Equal(0.5, s.Shown, "line: without animations it is there at once");
        }
    }
}
