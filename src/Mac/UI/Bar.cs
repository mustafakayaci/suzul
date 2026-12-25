// The window of the bar on a Mac: place, keyboard, shortcuts, threads. What it shows is decided in src/UI/BarLogic.cs and drawn in BarView.cs.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;
using Size = System.Windows.Size;

namespace Suzul
{
    /// <summary>Esc belongs to every other program; it is taken only while one of these is on, and goes to the one that was switched on last. Main thread.</summary>
    sealed class EscWatch : IDisposable
    {
        static readonly List<EscWatch> all = new List<EscWatch>(); readonly Action pressed; public EscWatch(Action pressed) { this.pressed = pressed; }
        public bool On { get { return all.Contains(this); } set { if (value == On) return; if (value) all.Add(this); else all.Remove(this); Mac.Esc(all.Count > 0, delegate { if (all.Count > 0) all[all.Count - 1].pressed(); }); } }
        public void Dispose() { On = false; }
    }

    public sealed class Bar : IShell, IDisposable
    {
        const int HotOpen = 1, HotListen = 2; readonly EscWatch escWatch; readonly Func<IAssistant> assistant; readonly Func<IVoice> voice; readonly BarView view = new BarView(); readonly Glass window; readonly DispatcherTimer beat, hoverSoon, fullCheck; readonly BlockingCollection<Action> jobs = new BlockingCollection<Action>(); readonly Queue<Question> waiting = new Queue<Question>(); static readonly Stopwatch clock = Stopwatch.StartNew(); readonly object gate = new object();
        List<UiMonitor> monitors = new List<UiMonitor>(); UiMonitor monitor; Point anchor, grab, grabAnchor; Rect windowRect, cardRect; bool made, growsDown, disposed, escOn, escAllowed = true, escCheckRunning, pressed, dragging, placedByUser, openedByHover, putAway, full, concealed, levelPosted, partialPosted, wants; int notBusy; long nextBusyCheck; double level; string partial;
        public Action<string> OpenSettings = delegate { }; public Action Connecting = delegate { };

        public Bar(Func<IAssistant> assistant, Func<IVoice> voice)
        {
            this.assistant = assistant; this.voice = voice; window = new Glass("Süzül", view.Root, Glass.BarLevel, false);
            view.Submitted += delegate(string s) { Later(delegate { Assistant().Submit(s, InputSource.Typed); }); }; view.DraftReady += delegate(string s) { if (Settings.Current.PrepareEarly) Later(delegate { IAssistant a = this.assistant(); if (a != null) a.Draft(s, InputSource.Typed); }); };
            view.MicPressed += ToggleListening; view.StopPressed += StopAll; view.EscPressed += Esc; escWatch = new EscWatch(Esc); view.Edited += delegate { Touch(); Refresh(); }; view.Answered += Answer; view.SettingsPressed += delegate(string page) { OpenSettings(page); };
            view.ConnectPressed += delegate { if (BrainNames.IsDirect(BrainChoice.Service)) { OpenSettings("claude"); return; } Connecting(); string told = ConnectClaude.Press(ConnectClaude.Text()); if (!view.Model.Running) Status(StatusKind.Idle, told); }; view.UsagePressed += delegate { SettingsWindow.Desk.OpenLink(ChatGptSignIn.UsageLink); };
            hoverSoon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) }; hoverSoon.Tick += delegate { hoverSoon.Stop(); if (view.Holder.IsPointerOver && !pressed) { openedByHover = view.Model.Form(Now) == BarForm.Rest; Hover(true); } };
            view.Holder.PointerEntered += delegate { if (view.Model.Form(Now) == BarForm.Rest) hoverSoon.Start(); else Hover(true); }; view.Holder.PointerExited += delegate { hoverSoon.Stop(); if (view.Model.Hover) Hover(false); };
            fullCheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1.5) }; fullCheck.Tick += delegate { LookForFull(); };
            view.InputHost.AddHandler(InputElement.PointerPressedEvent, delegate(object o, PointerPressedEventArgs e) { if (!view.Model.Focused) Open(); }, RoutingStrategies.Tunnel); view.Card.PointerPressed += Press; view.Card.PointerMoved += Drag; view.Card.PointerReleased += Release; view.Card.PointerCaptureLost += delegate { EndDrag(); };
            // A click on a button brings a Mac program to the front, whether it wants to or not. When the user only pressed Stop or Yes, the keyboard goes back to where it was.
            view.Root.AddHandler(Button.ClickEvent, delegate(object o, RoutedEventArgs e) { if (!wants && !(e.Source is Button b && (b == view.Gear || b == view.Brain || b == view.StripButton || b == view.WordsButton))) GiveBack(); }, RoutingStrategies.Bubble, true);
            window.Activated += delegate { if (wants) SetFocused(true); }; window.Deactivated += delegate { wants = false; SetFocused(false); }; beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) }; beat.Tick += delegate { Beat(); };
            Theme.Changed += OnTheme; Settings.Changed += OnSettings; var worker = new Thread(Work) { IsBackground = true, Name = "Suzul bar" }; worker.Start();
        }
        internal static bool TakeKeys = true; internal BarView View { get { return view; } }
        static long Now { get { return clock.ElapsedMilliseconds; } }
        /// <summary>The visible card in points, for things that must not cover it. Any thread.</summary>
        public Rect ScreenRect { get { lock (gate) return concealed ? Rect.Empty : cardRect; } }

        // ---- showing and focus
        public void Show()
        {
            if (made) { putAway = false; Touch(); Refresh(); Place(); return; } made = true; ReadMonitors(); view.Model.Touched = Now + 3500; Refresh(false); Place(); window.Appear(); Place(); Later(delegate { IAssistant a = this.assistant(); if (a != null) Brain(a.BrainConnected); }); fullCheck.Start(); if (!TakeKeys) return;
            const int keys = MacKeys.Control | MacKeys.Option; Mac.WhenHot(delegate(int id) { if (id == HotOpen) Open(); else ToggleListening(); }); Mac.sz_other(); var taken = new List<string>();
            Func<int, char, bool> take = delegate(int id, char c) { int code = c == ' ' ? 49 : Mac.sz_key_for(c); return code >= 0 && !Mac.Taken(code & 0xFF, keys) && Mac.Hot(id, code & 0xFF, keys, true); };
            if (!take(HotOpen, ' ')) { string found = "oay".FirstOrDefault(c => take(HotOpen, c)).ToString().ToUpperInvariant(); if (found == "\0") taken.Add(OpenKey.Text); else OpenKey.Letter = found; }
            if (!ListenKey.Choose(delegate { return false; }, delegate(char c) { return take(HotListen, char.ToLowerInvariant(c)); })) taken.Add(ListenKey.Text); Refresh();
            if (taken.Count > 0) Status(StatusKind.Warning, string.Format(Settings.L("{0} başka bir programda kullanılıyor. Süzül'ü simgesinden aç.", "{0} is used by another program. Open Süzül from its icon."), string.Join(", ", taken)));
        }
        public void PutAway() { if (!Here) { Post(PutAway); return; } if (view.Model.Focused) GiveBack(); putAway = true; view.Model.Hover = false; view.Model.Touched = Now - BarModel.RestAfterMs; Refresh(false); }
        /// <summary>Opens the bar and puts the keyboard in it. A second call gives the keyboard back.</summary>
        public void Open()
        {
            if (!Here) { Post(Open); return; } if (!made) Show(); if (view.Model.Focused) { GiveBack(); return; } Mac.sz_other(); putAway = false; if (concealed) Reveal(); wants = true; Mac.sz_come_forward(); window.Activate(); SetFocused(true);
        }
        void GiveBack() { wants = false; SetFocused(false); Mac.sz_give_back(); }
        void SetFocused(bool on)
        {
            view.Keyboard(on); if (view.Model.Focused != on) { view.Model.Focused = on; Touch(); Refresh(); } if (on) Dispatcher.UIThread.Post(delegate { if (view.Model.Focused && !(TopLevel.GetTopLevel(view.Root)?.FocusManager?.GetFocusedElement() is Button)) view.FocusBest(); }, DispatcherPriority.Input);
        }
        static bool Here { get { return Dispatcher.UIThread.CheckAccess(); } }

        // ---- place
        public void ScreensChanged() { Post(delegate { if (disposed || pressed) return; ReadMonitors(); Refresh(false); Place(); }); }
        void ReadMonitors()
        {
            monitors = UiNative.Monitors(); if (monitors.Count == 0) return; Point? saved = BarPlace.Load(monitors); placedByUser = saved.HasValue; if (placedByUser) { anchor = saved.Value; monitor = UiMonitor.At(monitors, anchor); return; } monitor = monitors.Find(m => m.Primary) ?? monitors[0]; anchor = BarPlace.Default(monitor, Settings.Current.BarAt != "bottom");
        }
        public void ResetPlace() { if (!Here) { Post(ResetPlace); return; } BarPlace.Forget(); ReadMonitors(); Refresh(false); Place(); }
        public bool Moved { get { return placedByUser; } }
        static readonly Size size = new Size(BarView.Width, BarView.Height);
        void Place()
        {
            if (monitor == null || !made || disposed) return; bool down = BarPlace.GrowsDown(anchor, monitor, size.Height); if (down != growsDown) { growsDown = down; view.Holder.VerticalAlignment = down ? VerticalAlignment.Top : VerticalAlignment.Bottom; } windowRect = BarPlace.Window(anchor, monitor, size, down); window.Put(windowRect); KeepCardRect();
        }
        void KeepCardRect()
        {
            if (monitor == null) return; double w = view.Target.Width, h = view.Target.Height, x = windowRect.X + windowRect.Width / 2 + ShiftFor(w) - w / 2, y = growsDown ? windowRect.Y + BarPlace.Pad : windowRect.Bottom - BarPlace.Pad - h; var r = new Rect(x, y, w, h); lock (gate) cardRect = r; window.Solid(r, false);
        }
        double ShiftFor(double w) { return monitor == null ? 0 : BarPlace.Shift(anchor, monitor, BarPlace.Window(anchor, monitor, size, growsDown), w); }

        void Press(object sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(view.Card).Properties.IsLeftButtonPressed || e.Source is TextBox) return; grab = Mac.Cursor(); if (e.ClickCount == 2 && placedByUser) { ResetPlace(); e.Handled = true; return; } grabAnchor = anchor; pressed = true; dragging = false; e.Pointer.Capture(view.Card); e.Handled = true;
        }
        void Drag(object sender, PointerEventArgs e)
        {
            if (!pressed) return; Point p = Mac.Cursor(); double dx = p.X - grab.X, dy = p.Y - grab.Y; if (!dragging && dx * dx + dy * dy < 25) return; dragging = true; UiMonitor m = UiMonitor.At(monitors, p); if (m == null) return; monitor = m; anchor = BarPlace.Clamp(new Point(grabAnchor.X + dx, grabAnchor.Y + dy), m); Place(); Refresh(false);
        }
        void Release(object sender, PointerReleasedEventArgs e) { bool click = pressed && !dragging, moved = pressed && dragging; e.Pointer.Capture(null); EndDrag(); if (click && view.Model.Asked == null && !view.Model.Focused) Open(); else if (moved && !wants) GiveBack(); }
        void EndDrag()
        {
            bool moved = pressed && dragging; pressed = dragging = false; if (!moved || monitor == null) return; placedByUser = true; try { BarPlace.Save(anchor, monitor); } catch (Exception x) { if (!(x is System.IO.IOException || x is UnauthorizedAccessException)) throw; Status(StatusKind.Warning, Settings.L("Yerim kaydedilemedi: ", "My place could not be saved: ") + x.Message); }
        }

        // ---- the model
        void Hover(bool on)
        {
            BarModel m = view.Model; m.Hover = on; if (!on && openedByHover && (m.Kind == StatusKind.Idle || m.Kind == StatusKind.Listening)) m.Touched = Math.Max(m.Touched, Now - BarModel.RestAfterMs + 700); else Touch(); if (!on) openedByHover = false; Refresh();
        }
        void Touch() { view.Model.Touched = Math.Max(view.Model.Touched, Now); }
        void Refresh() { Refresh(true); }
        void Refresh(bool animate) { if (disposed) return; view.Refresh(Now, ShiftFor, animate); KeepCardRect(); UpdateEsc(); Conceal(); if (!beat.IsEnabled && NeedsBeat()) beat.Start(); }
        void Conceal()
        {
            if (!made) return; bool hide = (putAway || full) && view.Model.MayHide(Now, Settings.Current.HandsFree); if (hide == concealed) return; if (hide) { lock (gate) concealed = true; window.Vanish(); } else Reveal();
        }
        void Reveal() { lock (gate) concealed = false; window.Appear(); Place(); }
        /// <summary>Over a film, a game or slides the resting bar would only be in the way. A program that is merely in full screen is no film: browsers and editors live there on a Mac.</summary>
        void LookForFull()
        {
            if (disposed || monitor == null) return; IntPtr f = Native.GetForegroundWindow(); bool was = full; string p = f == IntPtr.Zero ? "" : Native.ProcessName(f); full = f != IntPtr.Zero && films.Contains(p) && Native.Has(f, Native.FullScreen); if (full != was) Refresh(false);
        }
        static readonly HashSet<string> films = new HashSet<string> { "quicktime player", "tv", "vlc", "iina", "infuse", "keynote", "powerpnt", "steam_osx", "photos", "music", "spotify" };
        bool NeedsBeat() { return view.Model.Asked != null || escOn || BarModel.IsResult(view.Model.Kind) || view.Model.Text.Length > 0 && view.Model.Kind == StatusKind.Idle || view.Model.Form(Now) != BarForm.Rest && !view.Model.Focused; }
        void Beat()
        {
            long now = Now; Question q = view.Model.Asked; if (q != null) { if (q.Left(now) <= 0) q.Drop(); if (q.Answered) NextQuestion(); else view.ShowTime(now); } BarForm f = view.Model.Form(now);
            if (view.Model.LookedEnough(now) || view.Model.Expire(now) || f == BarForm.Rest && view.Target.Width != BarPlace.RestWidth) Refresh(); CheckBusy(now); UpdateEsc(); if (!NeedsBeat()) beat.Stop();
        }
        void Post(Action a) { if (!disposed) Dispatcher.UIThread.Post(delegate { if (!disposed) a(); }); }

        public void Status(StatusKind kind, string text) { Post(delegate { BarModel m = view.Model; m.Set(kind, text); escAllowed = true; notBusy = 0; if (kind != StatusKind.Idle || m.Text.Length > 0) m.Touched = Now; else if (!concealed) m.Touched = Math.Max(m.Touched, Now - BarModel.RestAfterMs + 1500); Refresh(); ReadMic(); }); }
        public void Partial(string words) { lock (gate) { partial = words ?? ""; if (partialPosted) return; partialPosted = true; } Post(delegate { string p; lock (gate) { p = partial; partialPosted = false; } view.Model.Hear(p); Touch(); Refresh(); }); }
        public void Level(double value) { lock (gate) { level = value; if (levelPosted) return; levelPosted = true; } Post(delegate { double v; lock (gate) { v = level; levelPosted = false; } view.Line.Level = v; }); }
        public void Activity(string step) { Post(delegate { GlideAct was = view.Model.Act; view.Model.Begin(step, Now); if (view.Model.Act != was) view.ShowAct(); }); }
        public void Brain(bool connected) { Post(delegate { if (view.Model.Brain == connected) return; view.Model.Brain = connected; Refresh(); }); }
        public void BrainTrouble(ModelTrouble? why) { Post(delegate { if (view.Model.Trouble == why) return; view.Model.Trouble = why; Refresh(); }); }
        public void Answer(string text, Rect? about) { }
        void OnTheme() { Post(delegate { view.ThemeChanged(); Refresh(false); }); }
        void OnSettings() { Post(delegate { Refresh(); }); }

        // ---- questions
        public bool Confirm(string question, Func<bool> cancelled) { return Confirm(question, cancelled, true); }
        public bool Confirm(string question, Func<bool> cancelled, bool acts)
        {
            var q = new Question(question) { Acts = acts }; Post(delegate { waiting.Enqueue(q); if (view.Model.Asked == null) NextQuestion(); });
            if (Here) { var frame = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) }; t.Tick += delegate { if (Over(q, cancelled)) frame.Continue = false; }; t.Start(); try { Dispatcher.UIThread.PushFrame(frame); } finally { t.Stop(); q.Drop(); } return q.Yes; }
            try { while (!q.Wait(50) && !Over(q, cancelled)) { } } finally { q.Drop(); Post(delegate { if (view.Model.Asked == q) NextQuestion(); }); } return q.Yes;
        }
        bool Over(Question q, Func<bool> cancelled) { if (q.Answered) return true; if (disposed || q.Left(Now) <= 0 || cancelled != null && cancelled()) q.Drop(); return q.Answered; }
        volatile bool asking; public bool IsAsking { get { return asking; } }
        void NextQuestion()
        {
            Question n = null; while (waiting.Count > 0 && n == null) { n = waiting.Dequeue(); if (n.Answered) n = null; } view.Model.Asked = n; asking = n != null; Touch(); Refresh(); if (n != null) { n.Show(Now); view.ShowTime(Now); } if (view.Model.Focused) view.FocusBest();      // the keyboard goes to "No", never to "Yes"
        }
        void Answer(bool yes) { Question q = view.Model.Asked; if (q != null && q.Press(yes, Now)) NextQuestion(); }

        // ---- stop and listen
        void Esc()
        {
            Question q = view.Model.Asked; if (q != null) { q.Drop(); NextQuestion(); return; } if (Speaker.Speaking && !view.Model.Running) { Speaker.Silence(); return; } if (view.Model.Running || HearsOneCommand) { StopAll(); return; } if (view.Written.Length > 0) { view.Input.Text = ""; return; } GiveBack();
        }
        void StopAll()
        {
            Question q = view.Model.Asked; if (q != null) { q.Drop(); NextQuestion(); } bool running = view.Model.Running;
            ThreadPool.QueueUserWorkItem(delegate { Guard(delegate { IAssistant a = this.assistant(); IVoice v = this.voice(); bool words = v != null && v.Listening && (a == null || !a.Busy), again = words && Settings.Current.HandsFree; if (words) v.Stop(); if (a != null) a.Stop(null); if (again) v.Start(); else if (words && running) Status(StatusKind.Idle, Settings.L("Durduruldu", "Stopped")); }); ReadMic(); });
        }
        public void ToggleListening()
        {
            Later(delegate
            {
                IVoice v = this.voice(); if (v == null || !v.Available) { string why = v == null ? null : v.Problem; Status(StatusKind.Warning, string.IsNullOrEmpty(why) ? Settings.L("Ses hazır değil.", "Voice is not ready.") : why); return; } if (v.Listening && Speaker.Speaking) { Speaker.Silence(); return; } if (v.Listening) v.Stop(); else v.Start(); ReadMicNow();
            });
        }
        void ReadMic() { Later(ReadMicNow); }
        void ReadMicNow() { IVoice v = voice(); bool on = v != null && v.Listening; Post(delegate { if (view.Model.MicOn == on) return; view.Model.SetMic(on, Now); if (!on) view.Line.Level = 0; Refresh(); }); }
        bool HearsOneCommand { get { return !Settings.Current.HandsFree && (view.Model.Kind == StatusKind.Listening || view.Model.Kind == StatusKind.Hearing); } }
        void UpdateEsc()
        {
            BarModel m = view.Model; bool want = made && !disposed && !m.Focused && (m.Asked != null || m.MicOn && HearsOneCommand || m.Running && escAllowed || Speaker.Speaking); if (want == escOn) return; escOn = want; escWatch.On = want; if (want) { nextBusyCheck = Now + 2000; notBusy = 0; }      // with the keyboard in the bar Esc comes to it anyway
        }
        void CheckBusy(long now)
        {
            if (!escOn || escCheckRunning || view.Model.Asked != null || !view.Model.Running || now < nextBusyCheck) return; escCheckRunning = true; nextBusyCheck = now + 2000; bool spoken = view.Model.Kind == StatusKind.Thinking;
            ThreadPool.QueueUserWorkItem(delegate { bool busy = true; Guard(delegate { IAssistant a = this.assistant(); IVoice v = this.voice(); busy = a != null && a.Busy || (spoken || Dictation.On) && v != null && v.Listening; }); Post(delegate { escCheckRunning = false; notBusy = busy ? 0 : notBusy + 1; if (notBusy >= 2) { escAllowed = false; UpdateEsc(); } }); });
        }

        // ---- work off the main thread
        IAssistant Assistant() { IAssistant a = assistant(); if (a == null) throw new InvalidOperationException(Settings.L("Süzül henüz hazır değil, birazdan yeniden dene.", "Süzül is not ready yet, try again in a moment.")); return a; }
        void Later(Action a) { try { if (!disposed) jobs.Add(a); } catch (InvalidOperationException) { } }
        void Work() { foreach (Action a in jobs.GetConsumingEnumerable()) Guard(a); }
        void Guard(Action a) { try { a(); } catch (Exception x) { ErrorLog.Write("bar", x); Status(StatusKind.Error, x.Message); } }
        public void Dispose()
        {
            if (disposed) return; if (view.Model.Asked != null) view.Model.Asked.Drop(); foreach (Question q in waiting) q.Drop(); waiting.Clear(); disposed = true; beat.Stop(); hoverSoon.Stop(); fullCheck.Stop(); Theme.Changed -= OnTheme; Settings.Changed -= OnSettings; if (made && TakeKeys) { Mac.Hot(HotOpen, 0, 0, false); Mac.Hot(HotListen, 0, 0, false); } escWatch.Dispose(); jobs.CompleteAdding(); window.Close();
        }
    }
}
