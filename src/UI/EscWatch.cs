using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace Suzul
{
    /// <summary>
    /// Esc means "stop" while Süzül works, but only when the user presses it. A normal hot key cannot tell that apart from the Esc
    /// Süzül itself sends to a program, so this uses a keyboard hook, on its own thread, installed only while it is needed. It looks at no other key.
    /// </summary>
    sealed class EscWatch : IDisposable
    {
        /// <summary>Longer than any pause between repeats of a held key: after it the key is up, even if nobody saw that (lock screen).</summary>
        internal const int SilentMs = 1500;
        readonly Action pressed; readonly UiNative.HookProc proc; readonly Dispatcher thread; DispatcherTimer late;
        IntPtr hook; bool wanted, ours; int last;             // ours: this press was taken, so its repeats and its key-up are taken too

        internal Func<int, bool> IsDown = Native.IsDown;
        internal Func<int> Ticks = delegate { return Environment.TickCount; };

        public EscWatch(Action pressed)
        {
            this.pressed = pressed; proc = Key; Dispatcher d = null;
            using (var ready = new ManualResetEvent(false))
            {
                var t = new Thread(delegate()
                {
                    d = Dispatcher.CurrentDispatcher; late = new DispatcherTimer(DispatcherPriority.Send) { Interval = TimeSpan.FromMilliseconds(500) }; late.Tick += delegate { if (Silent) { ours = false; Settle(); } };
                    ready.Set(); Dispatcher.Run();
                }) { IsBackground = true, Name = "Esc", Priority = ThreadPriority.Highest };
                t.SetApartmentState(ApartmentState.STA); t.Start(); ready.WaitOne();
            }
            thread = d;
        }

        public bool On { set { thread.BeginInvoke(DispatcherPriority.Send, (Action)delegate { wanted = value; Settle(); }); } }

        bool Silent { get { return unchecked(Ticks() - last) >= SilentMs; } }

        // The hook stays until a taken press is over. Otherwise its repeats and its key-up would reach the program behind.
        void Settle()
        {
            late.IsEnabled = !wanted && ours;
            if (wanted && hook == IntPtr.Zero && Bar.TakeKeys)
            {
                hook = UiNative.SetWindowsHookEx(13, proc, UiNative.GetModuleHandle(null), 0);
                if (hook == IntPtr.Zero) ErrorLog.Write("esc", new Win32Exception(Marshal.GetLastWin32Error()));
            }
            else if (!wanted && !ours) Unhook();
        }
        void Unhook() { if (hook != IntPtr.Zero) UiNative.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }

        IntPtr Key(int code, IntPtr w, IntPtr l)
        {
            // KBDLLHOOKSTRUCT: vkCode, scanCode, flags, time, dwExtraInfo
            if (code == 0 && Marshal.ReadInt32(l) == 0x1B && Marshal.ReadIntPtr(l, 16) != Native.InputMark && Take(((int)w & 1) == 1, (Marshal.ReadInt32(l, 8) & 0x20) != 0)) return new IntPtr(1);
            return UiNative.CallNextHookEx(hook, code, w, l);
        }

        /// <summary>One Esc event of the user. True: no other program gets it.</summary>
        internal bool Take(bool up, bool alt)
        {
            if (up)
            {
                if (!ours) return false;
                ours = false; if (!wanted) thread.BeginInvoke(DispatcherPriority.Send, (Action)Settle);           // a hook must not be removed inside its own call
                return true;
            }
            if (ours && !Silent) { last = Ticks(); return true; }                                                 // held down
            ours = false;
            if (!wanted || alt || IsDown(0x10) || IsDown(0x11) || IsDown(0x5B) || IsDown(0x5C)) return false;       // Ctrl+Shift+Esc and the like belong to Windows
            ours = true; last = Ticks(); pressed(); return true;
        }

        /// <summary>The hook is gone when this returns.</summary>
        public void Dispose()
        {
            if (thread.HasShutdownStarted) return;
            thread.Invoke((Action)delegate { wanted = ours = false; late.Stop(); Unhook(); }, DispatcherPriority.Send, CancellationToken.None, TimeSpan.FromSeconds(1));
            thread.BeginInvokeShutdown(DispatcherPriority.Send);
        }

        /// <summary>For tests: runs something in order with the switching of On.</summary>
        internal void Sync(Action a) { thread.Invoke(a, DispatcherPriority.Send); }
        internal bool Holding { get { return wanted || ours; } }
    }
}
