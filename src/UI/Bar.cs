// The window of the bar: place, focus, hot keys, threads. What it shows is decided in BarLogic.cs and drawn in BarView.cs.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Suzul
{
    public sealed class Bar : IShell, IDisposable
    {
        readonly EscWatch escWatch;
        const int HotOpen = 1, HotListen = 2;
        readonly Func<IAssistant> assistant;
        readonly Func<IVoice> voice;
        readonly Dispatcher ui;
        readonly Window window;
        readonly BarView view = new BarView();
        readonly DispatcherTimer beat;
        readonly BlockingCollection<Action> jobs = new BlockingCollection<Action>();
        readonly Queue<Question> waiting = new Queue<Question>();
        static readonly Stopwatch clock = Stopwatch.StartNew();
        readonly object gate = new object();

        List<UiMonitor> monitors = new List<UiMonitor>();
        UiMonitor monitor;
        Point anchor;
        Rect windowRect, cardRect;
        bool growsDown, disposed, escOn, escAllowed = true, escCheckRunning, pressed, dragging, placedByUser, screensPosted, screensLate, openedByHover, putAway;
        int notBusy, fullLooks;
        IntPtr full;                                        // the window that fills this screen, zero when there is none
        readonly DispatcherTimer hoverSoon, fullCheck;
        static readonly int taskbarCreated = UiNative.RegisterWindowMessage("TaskbarCreated");
        long nextBusyCheck;
        UiNative.POINT grab;
        Point grabAnchor;
        IntPtr handle, before;
        double level; bool levelPosted, concealed;
        string partial; bool partialPosted;

        /// <summary>Opens the settings window at a page: general, voice, mouse, privacy, claude, memory, about.</summary>
        public Action<string> OpenSettings = delegate { };
        /// <summary>The user pressed "connect"; Claude will come in a moment.</summary>
        public Action Connecting = delegate { };

        /// <summary>Create on the UI thread. Nothing is visible before Show.</summary>
        public Bar(Func<IAssistant> assistant, Func<IVoice> voice)
        {
            if (assistant == null) throw new ArgumentNullException("assistant");
            if (voice == null) throw new ArgumentNullException("voice");
            this.assistant = assistant; this.voice = voice; ui = Dispatcher.CurrentDispatcher;
            window = new Window
            {
                Title = "Süzül", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize,
                ShowInTaskbar = false, ShowActivated = false, Topmost = true, WindowStartupLocation = WindowStartupLocation.Manual, Width = view.Root.Width, Height = view.Root.Height, Content = view.Root
            };
            view.Submitted += delegate(string s) { Later(delegate { Assistant().Submit(s, InputSource.Typed); }); };
            view.DraftReady += delegate(string s) { if (Settings.Current.PrepareEarly) Later(delegate { IAssistant a = this.assistant(); if (a != null) a.Draft(s, InputSource.Typed); }); };
            view.MicPressed += ToggleListening;
            view.StopPressed += StopAll; view.WatchedPressed += delegate { ThreadPool.QueueUserWorkItem(delegate { Guard(Watched); }); };
            view.EscPressed += Esc; escWatch = new EscWatch(delegate { Post(Esc); });
            view.Edited += delegate { Touch(); Refresh(); };
            view.Answered += Answer;
            view.SettingsPressed += delegate(string page) { OpenSettings(page); }; view.ConnectPressed += delegate { if (BrainNames.IsDirect(BrainChoice.Service)) { OpenSettings("claude"); return; } Connecting(); string told = ConnectClaude.Press(ConnectClaude.Text()); if (!view.Model.Running) Status(StatusKind.Idle, told); }; view.UsagePressed += delegate { SettingsWindow.Desk.OpenLink(ChatGptSignIn.UsageLink); };
            hoverSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; hoverSoon.Tick += delegate { hoverSoon.Stop(); if (view.Holder.IsMouseOver && !pressed) { openedByHover = view.Model.Form(Now) == BarForm.Rest; Hover(true); } };
            view.Holder.MouseEnter += delegate { if (view.Model.Form(Now) == BarForm.Rest) hoverSoon.Start(); else Hover(true); };       // a pointer on its way to the taskbar opens nothing
            view.Holder.MouseLeave += delegate { hoverSoon.Stop(); if (view.Model.Hover) Hover(false); };
            fullCheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) }; fullCheck.Tick += delegate { LookForFull(); };
            view.InputHost.PreviewMouseLeftButtonDown += delegate { if (!view.Model.Focused) Open(); };
            view.Card.MouseLeftButtonDown += Press; view.Card.MouseMove += Drag; view.Card.MouseLeftButtonUp += Release; view.Card.LostMouseCapture += delegate { EndDrag(); };
            window.Activated += delegate { SetFocused(UiNative.GetForegroundWindow() == handle); };
            window.Deactivated += delegate { UiNative.ChangeExStyle(handle, UiNative.WS_EX_NOACTIVATE, 0); SetFocused(false); };
            window.Closed += delegate { Dispose(); };
            window.DpiChanged += delegate { ScreensChanged(); };
            beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) }; beat.Tick += delegate { Beat(); };
            Theme.Changed += OnTheme; Settings.Changed += OnSettings;
            var worker = new Thread(Work) { IsBackground = true, Name = "Suzul bar" }; worker.Start();
        }

        /// <summary>Tests must not take keys from the user.</summary>
        internal static bool TakeKeys = true;
        internal Func<IntPtr> Front = UiNative.GetForegroundWindow;
        internal BarView View { get { return view; } }

        static long Now { get { return clock.ElapsedMilliseconds; } }

        /// <summary>Window handle, zero before Show.</summary>
        public IntPtr Handle { get { return handle; } }
        /// <summary>The visible card in physical pixels, for things that must not cover it. Any thread.</summary>
        public Rect ScreenRect { get { lock (gate) return concealed ? Rect.Empty : cardRect; } }

        // ---- showing and focus -------------------------------------------------------------------------------------

        /// <summary>Shows the bar without taking the focus and registers the hot keys.</summary>
        public void Show()
        {
            if (handle == IntPtr.Zero)
            {
                handle = new WindowInteropHelper(window).EnsureHandle();
                UiNative.ChangeExStyle(handle, UiNative.WS_EX_TOOLWINDOW | UiNative.WS_EX_NOACTIVATE, UiNative.WS_EX_APPWINDOW);
                HwndSource.FromHwnd(handle).AddHook(Hook);
                ReadMonitors(); view.Model.Touched = Now + 3500;               // the first look stays a little longer
                Refresh(false); window.Show(); Place();
                Later(delegate { IAssistant a = this.assistant(); if (a != null) Brain(a.BrainConnected); });
                if (!TakeKeys) return;
                var taken = new List<string>();
                if (!UiNative.RegisterHotKey(handle, HotOpen, UiNative.MOD_CONTROL | UiNative.MOD_ALT | UiNative.MOD_NOREPEAT, 0x20)) taken.Add(Settings.L("Ctrl+Alt+Boşluk", "Ctrl+Alt+Space"));
                if (!ListenKey.Choose(UiNative.WritesWithAltGr, delegate(char c) { return UiNative.RegisterHotKey(handle, HotListen, UiNative.MOD_CONTROL | UiNative.MOD_ALT | UiNative.MOD_NOREPEAT, c); })) taken.Add(ListenKey.Text);
                UiNative.WatchFullScreen(handle, true); Refresh();
                if (taken.Count > 0) Status(StatusKind.Warning, string.Format(Settings.L("{0} başka bir programda kullanılıyor. Süzül'ü simgesinden aç.", "{0} is used by another program. Open Süzül from its icon."), string.Join(", ", taken.ToArray())));
                return;
            }
            putAway = false; Touch(); Refresh(); Place();
        }

        /// <summary>Hides the bar until the hot key, the tray icon, a question or something to report brings it back.</summary>
        public void PutAway() { if (!ui.CheckAccess()) { Post(PutAway); return; } if (view.Model.Focused) GiveBack(); putAway = true; view.Model.Hover = false; view.Model.Touched = Now - BarModel.RestAfterMs; Refresh(false); }

        /// <summary>Opens the bar and puts the keyboard in it. A second call gives the keyboard back.</summary>
        public void Open()
        {
            if (!ui.CheckAccess()) { Post(Open); return; }
            if (handle == IntPtr.Zero) Show();
            if (view.Model.Focused) { GiveBack(); return; }
            IntPtr f = UiNative.GetForegroundWindow(); if (f != handle) before = f;
            putAway = false; if (concealed) Reveal();
            ToTop(); UiNative.ChangeExStyle(handle, 0, UiNative.WS_EX_NOACTIVATE); UiNative.SetForegroundWindow(handle);
            if (UiNative.GetForegroundWindow() != handle) { UiNative.ChangeExStyle(handle, UiNative.WS_EX_NOACTIVATE, 0); Touch(); Refresh(); return; }     // Windows refused; the bar is at least visible
            SetFocused(true);
        }

        void GiveBack() { if (before != IntPtr.Zero && UiNative.IsWindow(before)) UiNative.SetForegroundWindow(before); before = IntPtr.Zero; }

        void SetFocused(bool on)
        {
            view.Keyboard(on);
            if (view.Model.Focused != on) { view.Model.Focused = on; Touch(); Refresh(); }
            if (on) ui.BeginInvoke(DispatcherPriority.Input, new Action(delegate { if (view.Model.Focused && !(System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.Button)) view.FocusBest(); }));
        }

        IntPtr Hook(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            if (message == UiNative.WM_HOTKEY)
            {
                handled = true; int id = w.ToInt32();
                if (id == HotOpen) Open(); else if (id == HotListen) ToggleListening();
            }
            else if (message == UiNative.WM_MOUSEACTIVATE && !view.Model.Focused) { handled = true; return new IntPtr(UiNative.MA_NOACTIVATE); }
            else if (message == UiNative.WM_DISPLAYCHANGE || message == UiNative.WM_SETTINGCHANGE && w.ToInt64() == UiNative.SPI_SETWORKAREA) ScreensChanged();
            else if (message == UiNative.WM_APPBAR && w.ToInt64() == UiNative.ABN_FULLSCREENAPP) { fullLooks = 0; Post(LookForFull); }
            else if (message == taskbarCreated && TakeKeys) UiNative.WatchFullScreen(handle, true);                  // the taskbar was restarted and knows nothing any more
            return IntPtr.Zero;
        }

        // ---- place -------------------------------------------------------------------------------------------------

        /// <summary>Resolution, scale or taskbar changed. Windows says so several times; one look afterwards is enough.</summary>
        void ScreensChanged()
        {
            if (screensPosted || disposed) return; screensPosted = true;
            ui.BeginInvoke(DispatcherPriority.Background, new Action(delegate { screensPosted = false; if (disposed) return; if (pressed) { screensLate = true; return; } screensLate = false; ReadMonitors(); Refresh(false); Place(); }));
        }

        void ReadMonitors()
        {
            monitors = UiNative.Monitors(); if (monitors.Count == 0) return;            // screens can be absent for a moment while they change
            Point? saved = BarPlace.Load(monitors);
            placedByUser = saved.HasValue; if (placedByUser) { anchor = saved.Value; monitor = UiMonitor.At(monitors, anchor); return; }
            monitor = monitors.Find(delegate(UiMonitor m) { return m.Primary; }) ?? monitors[0]; anchor = BarPlace.Default(monitor, Settings.Current.BarAt != "bottom");
        }

        /// <summary>Back to the place of the settings, at the top or bottom centre of the main screen.</summary>
        public void ResetPlace() { if (!ui.CheckAccess()) { Post(ResetPlace); return; } BarPlace.Forget(); ReadMonitors(); Refresh(false); Place(); }

        /// <summary>The user dragged it somewhere else.</summary>
        public bool Moved { get { return placedByUser; } }

        void Place()
        {
            if (monitor == null || handle == IntPtr.Zero || disposed) return;
            var size = new Size(view.Root.Width, view.Root.Height); bool down = BarPlace.GrowsDown(anchor, monitor, size.Height);
            if (down != growsDown) { growsDown = down; view.Holder.VerticalAlignment = down ? VerticalAlignment.Top : VerticalAlignment.Bottom; }
            windowRect = BarPlace.Window(anchor, monitor, size, down);
            UiNative.SetWindowPos(handle, UiNative.TopMost, (int)windowRect.X, (int)windowRect.Y, (int)windowRect.Width, (int)windowRect.Height, UiNative.SWP_NOACTIVATE | UiNative.SWP_NOOWNERZORDER);
            KeepCardRect();
        }

        void ToTop() { UiNative.SetWindowPos(handle, UiNative.TopMost, 0, 0, 0, 0, UiNative.SWP_NOMOVE | UiNative.SWP_NOSIZE | UiNative.SWP_NOACTIVATE | UiNative.SWP_NOOWNERZORDER); }

        void KeepCardRect()
        {
            if (monitor == null) return;
            double k = monitor.Scale, w = view.Target.Width * k, h = view.Target.Height * k, x = windowRect.X + windowRect.Width / 2 + ShiftFor(view.Target.Width) * k - w / 2;
            double y = growsDown ? windowRect.Y + BarPlace.Pad * k : windowRect.Bottom - BarPlace.Pad * k - h;
            lock (gate) cardRect = new Rect(x, y, w, h);
        }
        double ShiftFor(double w)
        {
            if (monitor == null) return 0;
            return BarPlace.Shift(anchor, monitor, BarPlace.Window(anchor, monitor, new Size(view.Root.Width, view.Root.Height), growsDown), w);
        }

        void Press(object sender, MouseButtonEventArgs e)
        {
            if (!UiNative.GetCursorPos(out grab)) return;
            if (e.ClickCount == 2 && placedByUser) { ResetPlace(); e.Handled = true; return; }
            grabAnchor = anchor; pressed = true; dragging = false; view.Card.CaptureMouse(); e.Handled = true;
        }

        void Drag(object sender, MouseEventArgs e)
        {
            UiNative.POINT p; if (!pressed || !UiNative.GetCursorPos(out p)) return;
            int dx = p.X - grab.X, dy = p.Y - grab.Y; if (!dragging && dx * dx + dy * dy < 25) return;
            dragging = true; var to = new Point(grabAnchor.X + dx, grabAnchor.Y + dy);
            UiMonitor m = UiMonitor.At(monitors, new Point(p.X, p.Y)); if (m == null) return;
            monitor = m; anchor = BarPlace.Clamp(to, m); Place(); Refresh(false);
        }

        void Release(object sender, MouseButtonEventArgs e)
        {
            bool click = pressed && !dragging; view.Card.ReleaseMouseCapture(); EndDrag();
            if (click && view.Model.Asked == null && !view.Model.Focused) Open();
        }

        void EndDrag()
        {
            bool moved = pressed && dragging; pressed = dragging = false; if (screensLate) ScreensChanged(); if (!moved || monitor == null) return;
            placedByUser = true;
            try { BarPlace.Save(anchor, monitor); } catch (Exception x) { if (!(x is System.IO.IOException || x is UnauthorizedAccessException)) throw; Status(StatusKind.Warning, Settings.L("Yerim kaydedilemedi: ", "My place could not be saved: ") + x.Message); }
        }

        // ---- the model ---------------------------------------------------------------------------------------------

        void Hover(bool on)
        {
            BarModel m = view.Model; m.Hover = on;
            // Only looked at in passing: it closes soon. After anything else it stays for the usual time.
            if (!on && openedByHover && (m.Kind == StatusKind.Idle || m.Kind == StatusKind.Listening)) m.Touched = Math.Max(m.Touched, Now - BarModel.RestAfterMs + 700); else Touch();
            if (!on) openedByHover = false; Refresh();
        }

        void Touch() { view.Model.Touched = Math.Max(view.Model.Touched, Now); }
        void Refresh() { Refresh(true); }
        void Refresh(bool animate)
        {
            if (disposed) return;
            view.Refresh(Now, ShiftFor, animate); KeepCardRect(); UpdateEsc(); Conceal();
            if (!beat.IsEnabled && NeedsBeat()) beat.Start();
        }

        // Over a film, a game or slides the resting bar would only be in the way.
        void Conceal()
        {
            if (handle == IntPtr.Zero) return;
            bool hide = (putAway || full != IntPtr.Zero) && view.Model.MayHide(Now, Settings.Current.HandsFree); if (hide == concealed) return;
            if (hide) { lock (gate) concealed = true; window.Hide(); } else Reveal();
        }
        void Reveal() { lock (gate) concealed = false; window.Show(); Place(); ToTop(); }

        /// <summary>The taskbar says that a full-screen program came or went; then this looks once a second until there is none.</summary>
        void LookForFull()
        {
            if (disposed || monitor == null) return; IntPtr f = Front(), was = full;
            if (f != handle)
            {
                if (UiNative.Covers(f, monitor)) full = f;
                // Working on another screen while the film goes on leaves the bar hidden.
                else if (full != IntPtr.Zero && (!UiNative.Covers(full, monitor) || On(f, monitor))) full = IntPtr.Zero;
            }
            fullCheck.IsEnabled = full != IntPtr.Zero || ++fullLooks < 3; if (full != was) Refresh(false);
        }
        bool On(IntPtr h, UiMonitor m) { UiNative.RECT r; if (h == IntPtr.Zero || !UiNative.GetWindowRect(h, out r)) return false; Rect b = UiNative.ToRect(r); return UiMonitor.At(monitors, new Point(b.X + b.Width / 2, b.Y + b.Height / 2)) == m; }

        bool NeedsBeat() { return view.Model.Asked != null || escOn || BarModel.IsResult(view.Model.Kind) || view.Model.Text.Length > 0 && view.Model.Kind == StatusKind.Idle || view.Model.Form(Now) != BarForm.Rest && !view.Model.Focused; }

        // Four times a second, only while something will change by itself.
        void Beat()
        {
            long now = Now; Question q = view.Model.Asked;
            if (q != null) { if (q.Left(now) <= 0) q.Drop(); if (q.Answered) NextQuestion(); else view.ShowTime(now); }
            BarForm f = view.Model.Form(now);
            if (view.Model.LookedEnough(now) || view.Model.Expire(now) || f == BarForm.Rest && view.Target.Width != BarPlace.RestWidth || f == BarForm.Watch && view.Target.Width != RecorderMark.BarWidth) Refresh();
            CheckBusy(now); UpdateEsc();
            if (!NeedsBeat()) beat.Stop();
        }

        /// <summary>A job is being shown to Süzül: the bar says so until it is over.</summary>
        public void Watch(WatchState s) { Post(delegate { bool on = s != null && s.On; if (on != (view.Model.Watch != null)) { putAway = false; view.Model.Touched = Now - BarModel.RestAfterMs + 1500; } view.Model.Watch = on ? s : null; Refresh(); if (on) ToTop(); }); }
        /// <summary>The button beside it.</summary>
        public Action Watched = delegate { };

        void Post(Action a) { if (!disposed && !ui.HasShutdownStarted) ui.BeginInvoke(DispatcherPriority.Normal, a); }

        public void Status(StatusKind kind, string text)
        {
            Post(delegate
            {
                BarModel m = view.Model; bool was = m.Form(Now) == BarForm.Rest;
                m.Set(kind, text); escAllowed = true; notBusy = 0;
                if (kind != StatusKind.Idle || m.Text.Length > 0) m.Touched = Now; else if (!concealed) m.Touched = Math.Max(m.Touched, Now - BarModel.RestAfterMs + 1500);
                if (was && handle != IntPtr.Zero) ToTop();
                Refresh(); ReadMic();
            });
        }

        public void Partial(string words)
        {
            lock (gate) { partial = words ?? ""; if (partialPosted) return; partialPosted = true; }
            Post(delegate
            {
                string p; lock (gate) { p = partial; partialPosted = false; }
                view.Model.Hear(p); Touch(); Refresh();
            });
        }

        public void Level(double value)
        {
            lock (gate) { level = value; if (levelPosted) return; levelPosted = true; }
            Post(delegate { double v; lock (gate) { v = level; levelPosted = false; } view.Line.Level = v; });
        }

        public void Activity(string step) { Post(delegate { GlideAct was = view.Model.Act; view.Model.Begin(step, Now); if (view.Model.Act != was) view.ShowAct(); }); }

        public void Brain(bool connected) { Post(delegate { if (view.Model.Brain == connected) return; view.Model.Brain = connected; Refresh(); }); }
        /// <summary>What keeps a brain inside Süzül from answering; null: nothing.</summary>
        public void BrainTrouble(ModelTrouble? why) { Post(delegate { if (view.Model.Trouble == why) return; view.Model.Trouble = why; Refresh(); }); }
        /// <summary>Answers have their own card (AnswerCard.cs); the bar only echoes them through Status.</summary>
        public void Answer(string text, Rect? about) { }

        void OnTheme() { Post(delegate { view.ThemeChanged(); Refresh(false); }); }
        void OnSettings() { Post(delegate { Refresh(); }); }

        // ---- questions ---------------------------------------------------------------------------------------------

        public bool Confirm(string question, Func<bool> cancelled) { return Confirm(question, cancelled, true); }
        /// <summary>acts: a yes does something that may not be undone, and the bar says so.</summary>
        public bool Confirm(string question, Func<bool> cancelled, bool acts)
        {
            var q = new Question(question) { Acts = acts };
            Post(delegate { waiting.Enqueue(q); if (view.Model.Asked == null) NextQuestion(); });
            if (ui.CheckAccess())
            {
                // Asked from the UI thread itself: keep it alive while waiting.
                var frame = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
                t.Tick += delegate { if (Over(q, cancelled)) frame.Continue = false; }; t.Start();
                try { Dispatcher.PushFrame(frame); } finally { t.Stop(); q.Drop(); }
                return q.Yes;
            }
            try { while (!q.Wait(50) && !Over(q, cancelled)) { } }
            finally { q.Drop(); Post(delegate { if (view.Model.Asked == q) NextQuestion(); }); }
            return q.Yes;
        }

        bool Over(Question q, Func<bool> cancelled)
        {
            if (q.Answered) return true;
            if (disposed || ui.HasShutdownStarted || q.Left(Now) <= 0 || cancelled != null && cancelled()) q.Drop();
            return q.Answered;
        }

        volatile bool asking;
        /// <summary>A question is on the bar; what the microphone hears meanwhile is not a command.</summary>
        public bool IsAsking { get { return asking; } }

        void NextQuestion()
        {
            Question n = null; while (waiting.Count > 0 && n == null) { n = waiting.Dequeue(); if (n.Answered) n = null; }
            view.Model.Asked = n; asking = n != null; Touch(); Refresh();
            if (n != null) { ToTop(); n.Show(Now); view.ShowTime(Now); }
            if (view.Model.Focused) view.FocusBest();                         // the keyboard goes to "No", never to "Yes"
        }

        void Answer(bool yes) { Question q = view.Model.Asked; if (q != null && q.Press(yes, Now)) NextQuestion(); }

        // ---- stop and listen ---------------------------------------------------------------------------------------

        void Esc()
        {
            Question q = view.Model.Asked; if (q != null) { q.Drop(); NextQuestion(); return; }
            if (Speaker.Speaking && !view.Model.Running) { Speaker.Silence(); return; }
            if (view.Model.Running || HearsOneCommand) { StopAll(); return; }
            if (view.Input.Text.Length > 0) { view.Input.Clear(); return; }
            GiveBack();
        }

        void StopAll()
        {
            Question q = view.Model.Asked; if (q != null) { q.Drop(); NextQuestion(); }
            bool running = view.Model.Running;
            // Not through the queue: stop must not wait behind the thing it stops.
            ThreadPool.QueueUserWorkItem(delegate
            {
                Guard(delegate
                {
                    // No command yet: then the words are still with the voice, being spoken or turned into text, and must not become one.
                    IAssistant a = this.assistant(); IVoice v = this.voice(); bool words = v != null && v.Listening && (a == null || !a.Busy), again = words && Settings.Current.HandsFree;
                    if (words) v.Stop(); if (a != null) a.Stop(null);
                    if (again) v.Start(); else if (words && running) Status(StatusKind.Idle, Settings.L("Durduruldu", "Stopped"));
                });
                ReadMic();
            });
        }

        public void ToggleListening()
        {
            Later(delegate
            {
                IVoice v = this.voice();
                if (v == null || !v.Available)
                {
                    string why = v == null ? null : v.Problem;
                    Status(StatusKind.Warning, string.IsNullOrEmpty(why) ? Settings.L("Ses hazır değil.", "Voice is not ready.") : why); return;
                }
                if (v.Listening && Speaker.Speaking) { Speaker.Silence(); return; }      // first quiet the voice, then it listens again
                if (v.Listening) v.Stop(); else v.Start();
                ReadMicNow();
            });
        }

        void ReadMic() { Later(ReadMicNow); }
        void ReadMicNow()
        {
            IVoice v = voice(); bool on = v != null && v.Listening;
            Post(delegate
            {
                if (view.Model.MicOn == on) return;
                view.Model.SetMic(on, Now); if (!on) view.Line.Level = 0;
                Refresh();
            });
        }

        /// <summary>Listening for one command: Esc ends it. With hands-free on it never ends, so Esc is left to the other programs.</summary>
        bool HearsOneCommand { get { return !Settings.Current.HandsFree && (view.Model.Kind == StatusKind.Listening || view.Model.Kind == StatusKind.Hearing); } }

        // Esc belongs to every other program, so Süzül takes it only while there is something to stop.
        void UpdateEsc()
        {
            BarModel m = view.Model; bool want = handle != IntPtr.Zero && !disposed && (m.Asked != null || m.MicOn && HearsOneCommand || m.Running && escAllowed || Speaker.Speaking);
            if (want == escOn) return;
            if (want) { escOn = true; escWatch.On = true; nextBusyCheck = Now + 2000; notBusy = 0; } else { escWatch.On = false; escOn = false; }
        }

        // If a last status got lost, Esc must not stay taken for ever.
        void CheckBusy(long now)
        {
            if (!escOn || escCheckRunning || view.Model.Asked != null || !view.Model.Running || now < nextBusyCheck) return;
            escCheckRunning = true; nextBusyCheck = now + 2000; bool spoken = view.Model.Kind == StatusKind.Thinking;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool busy = true; Guard(delegate { IAssistant a = this.assistant(); IVoice v = this.voice(); busy = a != null && a.Busy || (spoken || Dictation.On) && v != null && v.Listening; });      // the voice thinks too, while it writes down the words
                Post(delegate { escCheckRunning = false; notBusy = busy ? 0 : notBusy + 1; if (notBusy >= 2) { escAllowed = false; UpdateEsc(); } });
            });
        }

        // ---- work off the UI thread --------------------------------------------------------------------------------

        IAssistant Assistant() { IAssistant a = assistant(); if (a == null) throw new InvalidOperationException(Settings.L("Süzül henüz hazır değil, birazdan yeniden dene.", "Süzül is not ready yet, try again in a moment.")); return a; }

        void Later(Action a) { try { if (!disposed) jobs.Add(a); } catch (InvalidOperationException) { /* closing: the queue takes no more work */ } }

        void Work() { foreach (Action a in jobs.GetConsumingEnumerable()) Guard(a); }

        void Guard(Action a) { try { a(); } catch (Exception x) { Trace.WriteLine(x); Status(StatusKind.Error, x.Message); } }

        public void Dispose()
        {
            if (!ui.CheckAccess()) { if (!ui.HasShutdownStarted) ui.Invoke(new Action(Dispose)); return; }
            if (disposed) return;
            if (view.Model.Asked != null) view.Model.Asked.Drop(); foreach (Question q in waiting) q.Drop(); waiting.Clear();
            disposed = true; beat.Stop(); hoverSoon.Stop(); fullCheck.Stop(); Theme.Changed -= OnTheme; Settings.Changed -= OnSettings;
            if (handle != IntPtr.Zero) { UiNative.UnregisterHotKey(handle, HotOpen); UiNative.UnregisterHotKey(handle, HotListen); if (TakeKeys) UiNative.WatchFullScreen(handle, false); escOn = false; }
            jobs.CompleteAdding(); window.Close(); escWatch.Dispose();
        }
    }
}
