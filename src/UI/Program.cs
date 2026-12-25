using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

[assembly: AssemblyTitle("Süzül")]
[assembly: AssemblyProduct("Süzül")]
[assembly: AssemblyDescription("Voice and text assistant for the Windows desktop, thinking with your own Claude")]
[assembly: AssemblyCopyright("(c) 2026 mustafakayaci, PolyForm Noncommercial License 1.0.0")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]
[assembly: AssemblyInformationalVersion("1.3.0")]

namespace Suzul
{
    /// <summary>Starts the parts, connects them and closes them in the right order.</summary>
    static class Program
    {
        /// <summary>scripts/set-repo.ps1 puts the real one in. No name on GitHub has a _, so until then the page About has no button for it.</summary>
        const string Address = "https://github.com/mustafakayaci/suzul";
        const string ShowEvent = @"Local\Suzul.Show", ClosingEvent = @"Local\Suzul.Closing", QuitEvent = @"Local\Suzul.Quit";      // Quit: the setup asks for it before an update, see WindowsPlace

        [STAThread]
        static int Main(string[] args)
        {
            bool background = args.Any(a => a.Equals("--background", StringComparison.OrdinalIgnoreCase));
            bool first; using (var single = new Mutex(true, @"Local\Suzul.Single", out first))
            using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEvent))
            using (var closing = new EventWaitHandle(false, EventResetMode.ManualReset, ClosingEvent))
            {
                if (!first)
                {
                    if (!background) show.Set();
                    if (!closing.WaitOne(0)) return 0;
                    // Quit and opened again at once: take over when the old one is gone.
                    try { if (!single.WaitOne(10000)) return 0; } catch (AbandonedMutexException) { }
                }
                closing.Reset();
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { var x = e.ExceptionObject as Exception; if (x != null) ErrorLog.Write("unhandled", x); };
                try { return Run(background, show, closing); }
                catch (Exception e)
                {
                    ErrorLog.Write("start", e);
                    MessageBox.Show(Settings.L("Süzül başlatılamadı: ", "Süzül could not start: ") + e.Message, "Süzül", MessageBoxButton.OK, MessageBoxImage.Error);
                    return 1;
                }
                finally { single.ReleaseMutex(); }
            }
        }

        static int Run(bool background, EventWaitHandle show, EventWaitHandle closing)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Assistant assistant = null; VoiceLoop voice = null; Bar bar = null; Tray tray = null; AnswerCard card = null;
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                ErrorLog.Write("interface", e.Exception); e.Handled = true;
                if (bar != null) bar.Status(StatusKind.Error, Settings.L("Beklenmedik bir hata oldu, kaydedildi.", "Something unexpected went wrong. It was logged."));
            };
            Theme.Watch();
            var overlay = new Overlay();
            overlay.Failed += delegate(Exception e) { ErrorLog.Write("overlay", e); };
            bar = new Bar(delegate { return assistant; }, delegate { return voice; });
            var eyes = new Eyes(overlay.IsOwnWindow);
            card = new AnswerCard { Bar = delegate { return bar.ScreenRect; }, Working = delegate { return eyes.Target; } };
            var sampler = new ScreenSampler(); card.Places = new ChosenPlaces(); card.Map = sampler.Get;
            card.Known = delegate(IntPtr h) { Rect? focus; List<UiElement> known = eyes.Known(h, out focus); return new PlaceInput { Known = known, Focus = focus }; };
            var rider = new GlideLine { Margin = new Thickness(9, 4, 9, 0) };                      // the character of the settings sits on the card and talks
            card.Companion = delegate { rider.MayMove = false; rider.Choose(Settings.Current.Character); return rider; };
            card.Talking = delegate(bool on) { if (!on) return; rider.Show(LineMood.Rest, GlideAct.Rest); rider.Show(LineMood.Done, GlideAct.Done); };      // it is glad, and goes back to the plain ball by itself
            overlay.KeepFree = delegate { return AnswerPlace.Free(bar.ScreenRect, card.ScreenRect); };
            var hands = new Hands(eyes, overlay, bar.Confirm) { MakeWay = card.MakeWay };
            var memory = new PlanMemory();
            var speaker = new Speaker();
            speaker.Failed += delegate(string text) { bar.Status(StatusKind.Warning, text); };
            var shell = new Shell(bar, card, overlay, app.Dispatcher, delegate(bool on) { if (tray != null) tray.Brain(on); });
            var helpers = new Helpers(); hands.Remind = helpers.Timers.Remind; helpers.Timers.Idle = Native.IdleMs;
            var intents = new Intents(helpers); assistant = new Assistant(eyes, hands, intents, memory, shell, speaker);
            var direct = new DirectBrain(assistant) { Ask = delegate(string q, Func<bool> over) { return bar.Confirm(q, over, false); } }; SettingsWindow.Direct = direct;      // sleeps while Claude is the brain
            bar.View.Edited += direct.Warm; shell.Heard = direct.Warm; ChatGptSignIn.Shared.Changed += direct.Refresh; direct.Changed += delegate { ModelException t = direct.Trouble; bar.BrainTrouble(t == null ? (ModelTrouble?)null : t.Trouble); };
            assistant.Began = delegate(IntPtr h) { direct.Warm(); if (Settings.Current.AnswerCard) sampler.Begin(null, h); }; shell.Over = delegate { if (!assistant.Busy) sampler.End(); };
            var learner = helpers.Learner = new Learner(helpers.Routines) { Begin = delegate { return new LiveRecording(new ScreenSight(eyes, overlay.IsOwnWindow, delegate { return hands.Apps; })); }, Shown = bar.Watch, Tell = assistant.Announce }; bar.Watched = learner.Stop; assistant.Halted = learner.Halt;      // "beni izle, öğren"
            card.Through = delegate { return learner.Watching; };
            Errands.Connect(helpers, assistant, hands, eyes, intents, bar.Confirm, delegate { if (Settings.Current.TimerSound) System.Media.SystemSounds.Asterisk.Play(); });
            helpers.Timers.Due += delegate(string text, bool late) { if (Settings.Current.TimerSound) System.Media.SystemSounds.Asterisk.Play(); assistant.Announce(text); };
            voice = new VoiceLoop(assistant, shell) { Asking = delegate { return bar.IsAsking; } }; assistant.Elsewhere = voice.TakeTyped;      // "dikte başlat"
            hands.Dictate = delegate(bool on) { voice.DictateFromPlan(on, eyes.Target); };
            var bridge = new Bridge(assistant, delegate { app.Dispatcher.BeginInvoke((Action)bar.Open); });

            var updates = new UpdateNews(System.IO.Path.Combine(Settings.Home, "updates.json"), Address.Contains("_") ? null : Address) { Tell = assistant.Announce }; helpers.Updates = updates;
            var options = new SettingsOptions
            {
                MemoryCount = delegate { return memory.Count; }, ClearMemory = memory.Clear,
                BrainConnected = delegate { return assistant.BrainConnected; }, Voice = delegate { return voice; }, ResetBarPlace = bar.ResetPlace, BarMoved = delegate { return bar.Moved; }, ResetCardPlaces = card.Places.Forget,
                Routines = helpers.Routines.All, DeleteRoutine = delegate(string name) { helpers.Routines.Delete(name); },
                ProjectUrl = Address.Contains("_") ? null : Address, LookForUpdate = updates.Answer
            };
            Action<Func<ActContext, string>> aside = delegate(Func<ActContext, string> work) { ThreadPool.QueueUserWorkItem(delegate { string s; try { s = work(new ActContext { Ask = delegate(string q) { return bar.Confirm(q, null, false); } }); } catch (Exception e) { ErrorLog.Write("sharing", e); s = Settings.L("Beklenmedik bir hata oldu, kaydedildi.", "Something unexpected went wrong. It was logged."); } assistant.Announce(s); }); };
            options.ShareRoutine = delegate(string name) { aside(delegate(ActContext c) { return helpers.Sharing.Share(name, c); }); };
            options.AddRoutine = delegate(string path) { aside(delegate(ActContext c) { return helpers.Sharing.Add(path, delegate(string x) { return intents.IsCommand(x, new IntentContext { Apps = hands.Apps, WindowNames = eyes.OpenWindowNames }); }, c); }); };
            Action texts = TextParts.Start(helpers, intents, assistant, hands, voice, eyes, sampler, app.Dispatcher, options);
            Action<string> settings = delegate(string page) { SettingsWindow.Show(options, page); };
            BrainWords.OpenPage = delegate(string service) { app.Dispatcher.BeginInvoke((Action)delegate { settings("claude"); SettingsWindow.Offer(service); }); };
            bar.OpenSettings = settings; bar.Connecting = assistant.ExpectBrain;
            tray = new Tray(bar.Open, bar.ToggleListening, delegate { return voice.Listening; }, delegate { settings("general"); }, app.Shutdown) { HideBar = bar.PutAway };

            var quit = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEvent); var asked = ThreadPool.RegisterWaitForSingleObject(quit, delegate { app.Dispatcher.BeginInvoke((Action)app.Shutdown); }, null, Timeout.Infinite, true);
            var again = ThreadPool.RegisterWaitForSingleObject(show, delegate { app.Dispatcher.BeginInvoke((Action)bar.Open); }, null, Timeout.Infinite, false);
            app.Startup += delegate
            {
                bar.Show(); tray.Show(); var problems = new List<string>();
                try { bridge.Start(); }
                catch (Exception e) { ErrorLog.Write("bridge", e); problems.Add(Settings.L("Claude bağlantısı açılamadı: ", "The connection for Claude could not be opened: ") + e.Message); }
                try { StartupEntry.Repair(); } catch (Exception e) { ErrorLog.Write("start with Windows", e); }
                ThreadPool.QueueUserWorkItem(delegate { Close("codex notes", delegate { CodexServer.Tidy(); }); }); direct.Start(); hands.Apps.Count.ToString(); intents.Warm();       // starts reading the Start menu in the background
                if (voice.Available) { voice.Prepare(); if (Settings.Current.ListenOnStart) voice.Start(); }
                if (Settings.Problem != null) problems.Add(Settings.Problem);
                if (memory.Problem != null) problems.Add(memory.Problem);
                if (helpers.Problem != null) problems.Add(helpers.Problem); helpers.Timers.Start(); updates.Start();
                if (problems.Count > 0) bar.Status(StatusKind.Warning, string.Join(" ", problems));
                if (!background) bar.Open();
                app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, (Action)card.Prepare);
            };
            try { return app.Run(); }
            finally
            {
                closing.Set(); again.Unregister(null); asked.Unregister(null); quit.Dispose();
                // Waiting callers are told that Süzül closed before the connection goes away.
                Close("texts", texts); Close("timers", helpers.Dispose); Close("learner", learner.Dispose); Close("voice", voice.Dispose); ChatGptSignIn.Shared.Changed -= direct.Refresh; Close("brain", direct.Dispose); Close("sign-in", delegate { ChatGptSignIn.Shared.Settle(3000); }); Close("codex", delegate { CodexServer.Settle(2500); }); Close("assistant", assistant.Dispose); Close("bridge", bridge.Dispose); Close("speaker", speaker.Dispose);
                Close("tray", tray.Dispose); Close("card", card.Dispose); Close("map", sampler.Dispose); Close("bar", bar.Dispose); Close("overlay", overlay.Dispose); Theme.Unwatch();
            }
        }

        static void Close(string part, Action dispose) { try { dispose(); } catch (Exception e) { ErrorLog.Write("close " + part, e); } }

        /// <summary>The bar, plus what has to follow its state: the drawn pointer leaves when work ends, the tray shows the connection.</summary>
        sealed class Shell : IShell, IAnnouncer, IAsker
        {
            readonly Bar bar; readonly AnswerCard card; readonly IOverlay overlay; readonly Dispatcher ui; readonly Action<bool> brain;
            public Shell(Bar bar, AnswerCard card, IOverlay overlay, Dispatcher ui, Action<bool> brain) { this.bar = bar; this.card = card; this.overlay = overlay; this.ui = ui; this.brain = brain; }
            public void Status(StatusKind kind, string text)
            {
                if (kind == StatusKind.Hearing) Heard(); bar.Status(kind, text); card.Status(kind);
                if (kind == StatusKind.Done || kind == StatusKind.Warning || kind == StatusKind.Error || kind == StatusKind.Idle) { overlay.HidePointer(); Over(); }
            }
            public Action Over = delegate { }, Heard = delegate { };      // Heard: the user begins to speak
            public void Partial(string words) { bar.Partial(words); }
            public void Level(double level) { bar.Level(level); }
            public void Activity(string step) { bar.Activity(step); }
            public void Answer(string text, Rect? about) { if (Settings.Current.AnswerCard) card.Answer(text, about); }
            public void Announce(string text) { if (Settings.Current.AnswerCard) card.Announce(text); }
            public void Brain(bool connected) { bar.Brain(connected); ui.BeginInvoke((Action)delegate { brain(connected); }); }
            public bool Confirm(string question, Func<bool> cancelled) { return bar.Confirm(question, cancelled); }
            public bool Ask(string question, Func<bool> cancelled) { return bar.Confirm(question, cancelled, false); }
        }
    }
}
