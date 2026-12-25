// Starts Süzül on a Mac: the parts, how they are connected, and how they end. The order is that of src/UI/Program.cs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Simple;
using Avalonia.Threading;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    static class Program
    {
        const string Address = "https://github.com/mustafakayaci/suzul"; internal static bool Background;

        [STAThread]
        static int Main(string[] args)
        {
            Background = args.Any(a => a.Equals("--background", StringComparison.OrdinalIgnoreCase)); AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { var x = e.ExceptionObject as Exception; if (x != null) ErrorLog.Write("unhandled", x); };
            Directory.CreateDirectory(Settings.Home); FileStream single = null;
            // Only one Süzül. "open" starts no second one by itself, but the program inside can be started directly.
            try { single = new FileStream(Path.Combine(Settings.Home, "running.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); } catch (IOException) { if (!Background) Wake(); return 0; }
            using (single) return AppBuilder.Configure<App>().UsePlatformDetect().With(new MacOSPlatformOptions { ShowInDock = false, DisableDefaultApplicationMenuItems = true }).StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
        }
        /// <summary>The running Süzül comes forward.</summary>
        static void Wake() { try { string cli = Path.Combine(AppContext.BaseDirectory, "suzul-cli"); if (File.Exists(cli)) Shell.Run(5000, cli, "show"); } catch (Exception e) { ErrorLog.Write("wake", e); } }

        internal sealed class App : Application
        {
            Action close;
            public override void Initialize() { Styles.Add(new SimpleTheme()); foreach (var s in Look.Styles()) Styles.Add(s); Look.Apply(this); Theme.Changed += delegate { Dispatcher.UIThread.Post(delegate { Look.Apply(this); }); }; }
            public override void OnFrameworkInitializationCompleted()
            {
                var life = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime; Dispatcher.UIThread.UnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { ErrorLog.Write("interface", e.Exception); e.Handled = true; };
                if (life != null) { close = Start(delegate { life.Shutdown(); }); life.Exit += delegate { close(); }; } base.OnFrameworkInitializationCompleted();
            }
        }

        /// <summary>Makes everything and shows the bar. The result ends it again.</summary>
        static Action Start(Action quit)
        {
            Assistant assistant = null; VoiceLoop voice = null; Tray tray = null; Mac.sz_no_dock(); var overlay = new Overlay(); var bar = new Bar(delegate { return assistant; }, delegate { return voice; }); var eyes = new Eyes(overlay.IsOwnWindow);
            var card = new AnswerCard { Bar = delegate { return bar.ScreenRect; }, Working = delegate { return eyes.Target; } }; var sampler = new ScreenSampler(); card.Places = new ChosenPlaces(); card.Map = sampler.Get; card.Known = delegate(IntPtr h) { Rect? focus; List<UiElement> known = eyes.Known(h, out focus); return new PlaceInput { Known = known, Focus = focus }; };
            var rider = new GlideLine { Margin = new Thickness(9, 4, 9, 0) }; card.Companion = delegate { rider.MayMove = false; rider.Choose(Settings.Current.Character); return rider; }; card.Talking = delegate(bool on) { if (!on) return; rider.Show(LineMood.Rest, GlideAct.Rest); rider.Show(LineMood.Done, GlideAct.Done); }; overlay.KeepFree = delegate { return AnswerPlace.Free(bar.ScreenRect, card.ScreenRect); };
            Mac.WhenChanged(delegate(int what) { if (what == 1) Theme.SystemChanged(); else { bar.ScreensChanged(); overlay.ScreensChanged(); card.ScreensChanged(); } });

            var hands = new Hands(eyes, overlay, bar.Confirm) { MakeWay = card.MakeWay }; var memory = new PlanMemory(); var speaker = new Speaker(); speaker.Failed += delegate(string text) { bar.Status(StatusKind.Warning, text); };
            var shell = new BarShell(bar, card, overlay, delegate(bool on) { if (tray != null) tray.Brain(on); }); var helpers = new Helpers(); hands.Remind = helpers.Timers.Remind; helpers.Timers.Idle = Native.IdleMs; var intents = new Intents(helpers); assistant = new Assistant(eyes, hands, intents, memory, shell, speaker);
            var direct = new DirectBrain(assistant) { Ask = delegate(string q, Func<bool> over) { return bar.Confirm(q, over, false); } }; SettingsWindow.Direct = direct; bar.View.Edited += direct.Warm; shell.Heard = direct.Warm; ChatGptSignIn.Shared.Changed += direct.Refresh; direct.Changed += delegate { ModelException t = direct.Trouble; bar.BrainTrouble(t == null ? (ModelTrouble?)null : t.Trouble); };
            assistant.Began = delegate(IntPtr h) { direct.Warm(); if (Settings.Current.AnswerCard) sampler.Begin(null, h); }; shell.Over = delegate { if (!assistant.Busy) sampler.End(); };
            Action chime = delegate { if (Settings.Current.TimerSound) Mac.sz_chime(); }; Errands.Connect(helpers, assistant, hands, eyes, intents, bar.Confirm, chime); helpers.Timers.Due += delegate(string text, bool late) { chime(); assistant.Announce(text); };
            voice = new VoiceLoop(assistant, shell) { Asking = delegate { return bar.IsAsking; } }; assistant.Elsewhere = voice.TakeTyped; hands.Dictate = delegate(bool on) { voice.DictateFromPlan(on, eyes.Target); }; var bridge = new Bridge(assistant, delegate { Dispatcher.UIThread.Post(bar.Open); });
            var updates = new UpdateNews(Path.Combine(Settings.Home, "updates.json"), Address) { Tell = assistant.Announce }; helpers.Updates = updates;
            var options = new SettingsOptions { MemoryCount = delegate { return memory.Count; }, ClearMemory = memory.Clear, BrainConnected = delegate { return assistant.BrainConnected; }, Voice = delegate { return voice; }, ResetBarPlace = bar.ResetPlace, BarMoved = delegate { return bar.Moved; }, ResetCardPlaces = card.Places.Forget, Routines = helpers.Routines.All, DeleteRoutine = delegate(string name) { helpers.Routines.Delete(name); }, ProjectUrl = Address, LookForUpdate = updates.Answer };
            Action<Func<ActContext, string>> aside = delegate(Func<ActContext, string> work) { ThreadPool.QueueUserWorkItem(delegate { string s; try { s = work(new ActContext { Ask = delegate(string q) { return bar.Confirm(q, null, false); } }); } catch (Exception e) { ErrorLog.Write("sharing", e); s = Settings.L("Beklenmedik bir hata oldu, kaydedildi.", "Something unexpected went wrong. It was logged."); } if (!string.IsNullOrEmpty(s)) assistant.Announce(s); }); };
            options.ShareRoutine = delegate(string name) { aside(delegate(ActContext c) { return helpers.Sharing.Share(name, c); }); }; options.AddRoutine = delegate(string path) { aside(delegate(ActContext c) { return helpers.Sharing.Add(path, delegate(string x) { return intents.IsCommand(x, new IntentContext { Apps = hands.Apps, WindowNames = eyes.OpenWindowNames }); }, c); }); };

            // Words: learned names, copied texts, saved texts and the text in pictures.
            var names = new NameBook { Follow = helpers.Follow, Connected = delegate { return assistant.BrainConnected; } }; names.IsCommand = delegate(string s) { return NameBook.Means(s, intents, new IntentContext { Apps = hands.Apps, WindowNames = eyes.OpenWindowNames }); }; helpers.Names = names; assistant.OwnWords = names.Hints; voice.Names = names; options.Names = names; var copies = new CopyHistory(); helpers.Copies = copies; hands.Copies = copies; copies.Apply(); Settings.Changed += copies.Apply;
            var saved = new SavedTexts(Path.Combine(Settings.Home, "texts.json")) { Follow = helpers.Follow }; helpers.Saved = saved; hands.Saved = saved; options.Saved = saved; var pictures = new PictureText(eyes) { Pick = new RegionPicker().Pick }; pictures.Map = delegate(IntPtr h) { Rect r = Native.Area(h); UiMonitor m = UiMonitor.At(UiNative.Monitors(), new Point(r.X + r.Width / 2, r.Y + r.Height / 2)); return m == null ? null : sampler.Get(m, h, 600); };
            helpers.Pictures = pictures; Func<IntPtr, SelectedText> peek = assistant.Peek; assistant.Peek = delegate(IntPtr h) { return pictures.OrLast(peek(h), h); }; saved.Copied = copies.Now; saved.Selected = delegate { SelectedText t = peek(eyes.Target); return t != null && t.State == Picked.Text && !t.Cut ? t.Text : null; };

            Action<string> settings = delegate(string page) { SettingsWindow.Show(options, page); }; BrainWords.OpenPage = delegate(string service) { Dispatcher.UIThread.Post(delegate { settings("claude"); SettingsWindow.Offer(service); }); }; bar.OpenSettings = settings; bar.Connecting = assistant.ExpectBrain;
            tray = new Tray(bar.Open, bar.ToggleListening, delegate { return voice.Listening; }, bar.PutAway, delegate { settings("general"); }, quit); bar.Show(); tray.Show(); var problems = new List<string>();
            try { bridge.Start(); } catch (Exception e) { ErrorLog.Write("bridge", e); problems.Add(Settings.L("Claude bağlantısı açılamadı: ", "The connection for Claude could not be opened: ") + e.Message); }
            direct.Start(); hands.Apps.Count.ToString(); intents.Warm(); if (voice.Available) { voice.Prepare(); if (Settings.Current.ListenOnStart) voice.Start(); } foreach (string p in new[] { Settings.Problem, memory.Problem, helpers.Problem }) if (p != null) problems.Add(p); helpers.Timers.Start(); updates.Start();
            if (problems.Count > 0) bar.Status(StatusKind.Warning, string.Join(" ", problems)); if (!Welcome.ShowWhenNeeded() && !Background) bar.Open();
            return delegate
            {
                Settings.Changed -= copies.Apply; End("copies", copies.Dispose); End("names", names.Flush); End("timers", helpers.Dispose); End("voice", voice.Dispose); ChatGptSignIn.Shared.Changed -= direct.Refresh; End("brain", direct.Dispose); End("sign-in", delegate { ChatGptSignIn.Shared.Settle(3000); }); End("assistant", assistant.Dispose); End("bridge", bridge.Dispose); End("speaker", speaker.Dispose);
                End("tray", tray.Dispose); End("card", card.Dispose); End("map", sampler.Dispose); End("bar", bar.Dispose); End("overlay", overlay.Dispose);
            };
        }
        static void End(string part, Action dispose) { try { dispose(); } catch (Exception e) { ErrorLog.Write("close " + part, e); } }

        /// <summary>The bar, plus what has to follow its state: the drawn pointer leaves when work ends, the menu bar shows the connection.</summary>
        sealed class BarShell : IShell, IAnnouncer, IAsker
        {
            readonly Bar bar; readonly AnswerCard card; readonly IOverlay overlay; readonly Action<bool> brain; public Action Over = delegate { }, Heard = delegate { }; public BarShell(Bar bar, AnswerCard card, IOverlay overlay, Action<bool> brain) { this.bar = bar; this.card = card; this.overlay = overlay; this.brain = brain; }
            public void Status(StatusKind kind, string text) { if (kind == StatusKind.Hearing) Heard(); bar.Status(kind, text); card.Status(kind); if (kind == StatusKind.Done || kind == StatusKind.Warning || kind == StatusKind.Error || kind == StatusKind.Idle) { overlay.HidePointer(); Over(); } }
            public void Partial(string words) { bar.Partial(words); } public void Level(double level) { bar.Level(level); } public void Activity(string step) { bar.Activity(step); } public void Answer(string text, Rect? about) { if (Settings.Current.AnswerCard) card.Answer(text, about); } public void Announce(string text) { if (Settings.Current.AnswerCard) card.Announce(text); }
            public void Brain(bool connected) { bar.Brain(connected); Dispatcher.UIThread.Post(delegate { brain(connected); }); } public bool Confirm(string question, Func<bool> cancelled) { return bar.Confirm(question, cancelled); } public bool Ask(string question, Func<bool> cancelled) { return bar.Confirm(question, cancelled, false); }
        }
    }
}
