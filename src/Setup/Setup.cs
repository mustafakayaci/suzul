// The setup program. It has two lives: with the program files inside it installs, updates and repairs; the same program without them lies beside Süzül as
// uninstall.exe. Everything that Süzül has goes to one folder of this user; no administrator rights, no service, no scheduled task.
//   /S                 without a window         /D=C:\folder     another folder (last, as with other setups)
//   /uninstall         remove                   /LANG=en|tr|de|zh   /DESKTOP   /STARTUP   /DOWNGRADE
// Exit codes: 0 done, 1 failed, 2 wrong option or cancelled, 3 a newer version is there.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Suzul
{
    /// <summary>What was asked for on the command line.</summary>
    public sealed class SetupArguments
    {
        public bool Silent, Remove, Desktop, Startup, Downgrade; public string Folder, Language, Bad;
        public static SetupArguments Read(string[] args)
        {
            var a = new SetupArguments();
            for (int i = 0; i < args.Length; i++)
            {
                string s = args[i]; if (s.StartsWith("--")) s = "/" + s.Substring(2); else if (s.StartsWith("-")) s = "/" + s.Substring(1); string low = s.ToLowerInvariant();
                if (low == "/s" || low == "/silent") a.Silent = true; else if (low == "/uninstall") a.Remove = true; else if (low == "/desktop") a.Desktop = true; else if (low == "/startup") a.Startup = true; else if (low == "/downgrade") a.Downgrade = true;
                else if (low.StartsWith("/lang=")) { a.Language = low.Substring(6); if (!Tongue.Knows(a.Language)) a.Bad = args[i]; }
                else if (low.StartsWith("/d=")) { a.Folder = s.Substring(3); while (i + 1 < args.Length && !args[i + 1].StartsWith("/")) a.Folder += " " + args[++i]; if (a.Folder.Trim().Length == 0) a.Bad = args[i]; }      // package managers give it without quotes, also with spaces
                else a.Bad = args[i];
            }
            return a;
        }
    }

    static class Setup
    {
        const string PackName = "suzul.pack"; internal static Func<ISetupPlace> Where = delegate { return new WindowsPlace(); }; internal static string One = @"Local\Suzul.Setup";      // the tests take a name of their own
        public const int Done = 0, Failed = 1, Cancelled = 2, NewerThere = 3;

        public static int Run(string[] args)
        {
            SetupArguments a = SetupArguments.Read(args); if (a.Bad != null) { if (!a.Silent) MessageBox.Show(Settings.L("Bunu anlamadım: " + a.Bad, "I do not know this: " + a.Bad), "Süzül", MessageBoxButton.OK, MessageBoxImage.Information); return Cancelled; }
            string away = null; int result = Done; bool first; using (var one = new Mutex(true, One, out first)) using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, One + ".Show"))
            {
                if (!first) { if (!a.Silent) show.Set(); return Cancelled; }      // the one that is open comes forward
                try
                {
                    // Windows keeps the running program mapped; reading from it copies nothing.
                    Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(PackName); SetupPack pack = null; bool remove = a.Remove || s == null; SetupException broken = null;
                    if (!remove) try { pack = SetupPack.Read(s); } catch (DamagedException e) { broken = new SetupException(SetupTrouble.Damaged, Settings.L("Bu kurulum dosyası eksik ya da bozuk inmiş. Yeniden indir.", "This setup file is incomplete or damaged. Please download it again."), e); }
                    var work = new SetupWork(Where(), pack); if (remove && a.Folder == null && s == null) { string here = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); if (File.Exists(Path.Combine(here, SetupWork.Listed)) || File.Exists(Path.Combine(here, SetupWork.Program))) a.Folder = here; }
                    if (remove) away = Copy(a); if (away == null) result = !a.Silent ? Windowed(work, a, remove, broken, show) : Silently(work, a, remove, broken);
                }
                finally { one.ReleaseMutex(); }
            }
            // Only now, when this one no longer counts as the setup that is open; else the copy would go away at once.
            if (away != null) using (Process.Start(new ProcessStartInfo(away, "/uninstall" + (a.Silent ? " /S" : "") + (a.Language == null ? "" : " /LANG=" + a.Language) + " \"/D=" + a.Folder.TrimEnd('\\') + "\"") { UseShellExecute = false })) { } return result;
        }

        /// <summary>A running program can move within its disk but not to another one. When Süzül lives on another disk than the temporary files, a copy from there does the removing. null: not needed.</summary>
        static string Copy(SetupArguments a)
        {
            string me = Assembly.GetExecutingAssembly().Location, temp = Path.GetTempPath(); if (a.Folder == null || !me.StartsWith(a.Folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return null; Environment.CurrentDirectory = temp; if (string.Equals(Path.GetPathRoot(me), Path.GetPathRoot(temp), StringComparison.OrdinalIgnoreCase)) return null;
            string copy = Path.Combine(temp, "Suzul-uninstall-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe"); try { File.Copy(me, copy); return copy; } catch (IOException e) { Trace.WriteLine(e); return null; } catch (UnauthorizedAccessException e) { Trace.WriteLine(e); return null; }      // without the copy it removes all but itself
        }

        static int Silently(SetupWork work, SetupArguments a, bool remove, SetupException broken)
        {
            try
            {
                if (broken != null) throw broken; SetupFound f = work.Look(); if (a.Language != null) Settings.Current.Language = a.Language; else if (f.Language != null) Settings.Current.Language = f.Language;
                if (remove) { work.Remove(a.Folder == null ? f.Folder : Path.GetFullPath(a.Folder), false, delegate { }); return Done; }
                work.Install(new SetupChoice { Folder = a.Folder == null ? f.Folder : Path.GetFullPath(a.Folder), Language = a.Language, DesktopIcon = a.Desktop || f.DesktopIcon, StartWithWindows = a.Startup || f.StartWithWindows, EvenIfNewer = a.Downgrade }, delegate { }, delegate { return false; }); return Done;
            }
            catch (SetupException e) { work.SaveLog(e); return e.Kind == SetupTrouble.Newer ? NewerThere : Failed; }
            catch (Exception e) { work.SaveLog(e); return Failed; }
        }

        static int Windowed(SetupWork work, SetupArguments a, bool remove, SetupException broken, EventWaitHandle show)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { e.Handled = true; work.SaveLog(e.Exception); MessageBox.Show(e.Exception.Message, "Süzül", MessageBoxButton.OK, MessageBoxImage.Warning); };
            Theme.Watch(); var view = new SetupView(); var flow = new SetupFlow(view, work, remove); Window w = null; flow.Begin(a, broken); w = SetupFrame.Around(view); flow.Leave = delegate { w.Close(); }; view.Browse = delegate { flow.Take(FolderPicker.Ask(new System.Windows.Interop.WindowInteropHelper(w).Handle, Settings.L("Süzül nereye kurulsun?", "Where shall Süzül go?"), view.Model.Folder)); };
            w.PreviewKeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) { e.Handled = true; flow.Back(); } }; w.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { if (!flow.MayClose) { e.Cancel = true; flow.Back(); } }; flow.Renamed = delegate { w.Title = view.Title; };
            var again = ThreadPool.RegisterWaitForSingleObject(show, delegate { w.Dispatcher.BeginInvoke(new Action(delegate { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; w.Activate(); })); }, null, Timeout.Infinite, false);
            try { app.Run(w); } finally { again.Unregister(null); Theme.Unwatch(); } return flow.Result;
        }
    }

    /// <summary>What happens when a button is pressed. It knows the window and the work, and neither knows it.</summary>
    sealed class SetupFlow
    {
        readonly SetupView view; readonly SetupWork work; readonly bool remove; volatile bool stop, late; bool busy, even, atOnce; string own;
        public int Result = Setup.Cancelled; public Action Leave = delegate { }, Renamed = delegate { };
        /// <summary>How work is run beside the window; the tests run it at once.</summary>
        internal Action<Action> Beside = delegate(Action a) { new Thread(delegate() { a(); }) { IsBackground = false, Name = "setup" }.Start(); };

        public SetupFlow(SetupView view, SetupWork work, bool remove)
        {
            this.view = view; this.work = work; this.remove = remove; view.Close = Back; view.Main = Press; view.Second = Other; view.Language = Speak; view.OpenLog = delegate { using (Process.Start(new ProcessStartInfo(view.Model.Log) { UseShellExecute = true })) { } }; view.Scene.Moved += Arrive;
        }

        public void Begin(SetupArguments a, SetupException broken)
        {
            SetupModel m = view.Model; SetupFound f = m.Found = work.Look(); if (a.Folder != null && !remove) f = m.Found = work.Seen(SetupWork.Proper(a.Folder));
            // English is chosen first; whoever has Süzül already keeps the language it speaks.
            Settings.Current.Language = a.Language ?? f.Language ?? Tongue.Usual; own = a.Language ?? f.Language; m.Version = work.Version ?? f.Version ?? new Version(0, 0, 0); m.Size = work.Size; m.Folder = remove && a.Folder != null ? Path.GetFullPath(a.Folder) : f.Folder; m.UsualFolder = work.Place.Folder; m.SettingsFolder = work.Place.Home; m.DesktopIcon = a.Desktop || f.DesktopIcon; m.StartWithWindows = a.Startup || f.StartWithWindows; m.Removing = remove;
            if (broken != null) { m.Fault = broken; m.Log = work.SaveLog(broken); view.Show(SetupPage.Trouble); } else view.Show(remove ? SetupPage.Leave : SetupPage.Welcome);
        }
        public bool MayClose { get { return !busy; } }

        void Speak(string code) { if (Settings.Current.Language == code) return; Settings.Current.Language = own = code; view.Again(); view.Scene.Nudge(); Renamed(); }
        /// <summary>The folder from the dialog; null leaves everything as it is.</summary>
        internal void Take(string folder) { if (folder == null) return; SetupModel m = view.Model; m.Folder = SetupWork.Proper(folder); m.Found = work.Seen(m.Folder); if (view.Page == SetupPage.Trouble) { m.Options = true; view.Show(SetupPage.Welcome); } else view.Again(); }

        void Press()
        {
            SetupModel m = view.Model;
            switch (view.Page)
            {
                case SetupPage.Welcome: if (m.Newer) { Result = Setup.NewerThere; Leave(); return; } Work(); break;
                case SetupPage.Leave: Work(); break;
                case SetupPage.Ready: work.Place.Start(Path.Combine(m.Folder, SetupWork.Program)); Leave(); break;
                case SetupPage.Trouble: if (m.Fault != null && (m.Fault.Kind == SetupTrouble.Room || m.Fault.Kind == SetupTrouble.Folder) && !remove) { view.Browse(); return; } Work(); break;
                case SetupPage.Gone: Leave(); break;
            }
        }
        void Other() { if (view.Page == SetupPage.Working) Back(); else if (view.Page == SetupPage.Welcome) { even = true; Work(); } else Leave(); }
        /// <summary>Esc, the cross and "Cancel": while it works, everything is put back first.</summary>
        public void Back()
        {
            if (!busy) { Leave(); return; } if (late || remove || stop) return; stop = true; view.Model.Stopping = true; view.Again(); view.Scene.Return();
        }

        Action end;      // what comes after the line has filled
        readonly Queue<KeyValuePair<double, SetupStep>> steps = new Queue<KeyValuePair<double, SetupStep>>(); readonly Stopwatch since = new Stopwatch(); const int ReadMs = 850;
        void Work()
        {
            if (busy) return; SetupModel m = view.Model; busy = true; stop = late = atOnce = false; end = null; steps.Clear(); since.Restart(); m.Fault = null; m.Log = null; m.Stopping = false; m.Step = SetupStep.Look; view.Show(SetupPage.Working); Dispatcher ui = view.Root.Dispatcher; bool drop = m.DropSettings;
            var c = new SetupChoice { Folder = m.Folder, Language = own ?? Settings.Current.Language, DesktopIcon = m.DesktopIcon, StartWithWindows = m.StartWithWindows, EvenIfNewer = even }; double said = -1; SetupStep last = SetupStep.Look;
            Action<SetupStep, double> tell = delegate(SetupStep s, double p) { if (s >= SetupStep.Place || s == SetupStep.Close) late = true; if (s == last && p - said < 0.004 && p < 1) return; last = s; said = p; ui.BeginInvoke(new Action(delegate { if (stop) return; if (s == SetupStep.Close || !view.Scene.Animates) { steps.Clear(); view.Step(s); since.Restart(); } else steps.Enqueue(new KeyValuePair<double, SetupStep>(p, s)); if (late) view.NoWayBack(); view.Scene.Progress = p; })); };
            Beside(delegate
            {
                Action after;
                try { if (remove) { work.Remove(m.Folder, drop, tell); after = delegate { Result = Setup.Done; m.Left = work.Left; view.Show(SetupPage.Gone); }; } else { work.Install(c, tell, delegate { return stop; }); after = delegate { Result = Setup.Done; m.StillOpen = work.StillOpen; view.Show(SetupPage.Ready); }; } }
                catch (OperationCanceledException) { after = delegate { m.Stopping = false; m.Found = work.Seen(m.Folder); view.Show(SetupPage.Welcome); }; }
                catch (Exception e) { SetupException x = e as SetupException ?? new SetupException(SetupTrouble.Other, e.Message, e); string file = work.SaveLog(e); after = delegate { Result = x.Kind == SetupTrouble.Newer ? Setup.NewerThere : Setup.Failed; m.Fault = x; m.Log = file; m.Stopping = false; view.Show(SetupPage.Trouble); }; atOnce = true; }
                ui.BeginInvoke(new Action(delegate { end = after; Arrive(); }));
            });
        }

        // The page changes when the line has arrived where the work is; a fault does not wait.
        void Arrive()
        {
            // What is written about the work belongs to the place where the line is, and stays long enough to be read.
            if (end != null && view.Scene.Shown > 0.9) steps.Clear(); if (!stop && steps.Count > 0 && since.ElapsedMilliseconds > ReadMs) { bool any = false; SetupStep s = SetupStep.Look; while (steps.Count > 0 && steps.Peek().Key <= view.Scene.Shown + 1e-6) { s = steps.Dequeue().Value; any = true; } if (any && s != view.Model.Step) { view.Step(s); since.Restart(); } }
            if (end == null || !(atOnce || view.Scene.Arrived || !view.Scene.Animates)) return; Action a = end; end = null; busy = false; a();
        }
    }
}
