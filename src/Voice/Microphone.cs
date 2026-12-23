// The microphone through winmm: 16 kHz mono PCM16, one event per 20 ms block.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Suzul
{
    /// <summary>Where the voice loop gets its blocks from. Events arrive on the source's own thread.</summary>
    public interface IBlockSource
    {
        event Action<byte[]> Block;
        event Action<string> Lost;               // message for the user; no more blocks follow
        void Open();                             // throws VoiceException
        void Close();
    }

    static class WinMm
    {
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct Format { public short Tag, Channels; public int Rate, BytesPerSecond; public short Align, Bits, Extra; }
        [StructLayout(LayoutKind.Sequential)]
        public struct Header { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }
        public static readonly int HeaderSize = Marshal.SizeOf(typeof(Header));
        public static readonly int RecordedAt = (int)Marshal.OffsetOf(typeof(Header), "Recorded");
        public static readonly int FlagsAt = (int)Marshal.OffsetOf(typeof(Header), "Flags");
        public const int Done = 1, Mapper = -1, CallbackEvent = 0x50000;
        public static Format Pcm16(int rate, int channels)
        {
            return new Format { Tag = 1, Channels = (short)channels, Rate = rate, BytesPerSecond = rate * channels * 2, Align = (short)(channels * 2), Bits = 16 };
        }
        [DllImport("winmm.dll")] public static extern int waveInGetNumDevs();
        [DllImport("winmm.dll")] public static extern int waveInOpen(out IntPtr handle, int device, ref Format format, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] public static extern int waveInPrepareHeader(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")] public static extern int waveInUnprepareHeader(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")] public static extern int waveInAddBuffer(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")] public static extern int waveInStart(IntPtr handle);
        [DllImport("winmm.dll")] public static extern int waveInReset(IntPtr handle);
        [DllImport("winmm.dll")] public static extern int waveInClose(IntPtr handle);
        [DllImport("winmm.dll")] public static extern int waveOutOpen(out IntPtr handle, int device, ref Format format, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] public static extern int waveOutPrepareHeader(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")] public static extern int waveOutUnprepareHeader(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")] public static extern int waveOutWrite(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")] public static extern int waveOutReset(IntPtr handle);
        [DllImport("winmm.dll")] public static extern int waveOutClose(IntPtr handle);
    }

    /// <summary>
    /// Records from the default device. Windows only ever writes into unmanaged memory that lives until the device has
    /// given every buffer back, so the garbage collector can't move or free a buffer that is still being filled.
    /// </summary>
    public sealed class Microphone : IBlockSource
    {
        const int Buffers = 16;                  // 320 ms of room when the PC is busy
        const int SilentMs = 5000;               // even silence produces blocks; none for this long means the device is gone

        public event Action<byte[]> Block;
        public event Action<string> Lost;
        readonly object gate = new object();
        Thread thread;
        AutoResetEvent signal;
        volatile bool closing;
        bool released;

        public void Open()
        {
            lock (gate)
            {
                if (thread != null || closing) throw new InvalidOperationException("A microphone object is opened once.");
                if (WinMm.waveInGetNumDevs() == 0) throw new VoiceException(Settings.L("Mikrofon bulunamadı. Bir mikrofon tak ve yeniden dene.", "No microphone was found. Connect one and try again."));
                signal = new AutoResetEvent(false);
                var format = WinMm.Pcm16(Pcm.Rate, 1); IntPtr handle;
                int error = WinMm.waveInOpen(out handle, WinMm.Mapper, ref format, signal.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, WinMm.CallbackEvent);
                if (error != 0) { signal.Dispose(); throw new VoiceException(Problem(error)); }
                IntPtr memory = Marshal.AllocHGlobal(Buffers * (WinMm.HeaderSize + Pcm.BlockBytes));
                int prepared = 0;
                for (; prepared < Buffers && error == 0; prepared++)
                {
                    IntPtr h = HeaderOf(memory, prepared);
                    Marshal.StructureToPtr(new WinMm.Header { Data = DataOf(memory, prepared), Length = Pcm.BlockBytes }, h, false);
                    error = WinMm.waveInPrepareHeader(handle, h, WinMm.HeaderSize);
                    if (error != 0) break;
                    error = WinMm.waveInAddBuffer(handle, h, WinMm.HeaderSize);
                }
                if (error == 0) error = WinMm.waveInStart(handle);
                if (error != 0) { Release(handle, memory, prepared); signal.Dispose(); throw new VoiceException(Problem(error)); }
                thread = new Thread(delegate() { Run(handle, memory); }) { IsBackground = true, Name = "Suzul microphone", Priority = ThreadPriority.AboveNormal };
                thread.Start();
            }
        }

        /// <summary>Lets go of the device. After it returns no more blocks arrive, unless it was called from a block.</summary>
        public void Close()
        {
            Thread t;
            lock (gate) { t = thread; if (closing) return; closing = true; if (t != null && !released) signal.Set(); }
            // A driver that hangs keeps only its own background thread, which still owns the buffers.
            if (t != null && t != Thread.CurrentThread) t.Join(3000);
        }

        void Run(IntPtr handle, IntPtr memory)
        {
            string lost = null; int next = 0, last = Environment.TickCount, filled = 0; var block = new byte[Pcm.BlockBytes];
            while (!closing && lost == null)
            {
                signal.WaitOne(500);
                // Buffers come back in the order they were handed over.
                for (int n = 0; n < Buffers && !closing; n++)
                {
                    IntPtr h = HeaderOf(memory, next);
                    int flags = Marshal.ReadInt32(h, WinMm.FlagsAt); Thread.MemoryBarrier();
                    if ((flags & WinMm.Done) == 0) break;
                    int got = Math.Min(Pcm.BlockBytes, Marshal.ReadInt32(h, WinMm.RecordedAt)), used = 0;
                    if (got > 0) last = Environment.TickCount;
                    while (used < got)
                    {
                        int take = Math.Min(got - used, Pcm.BlockBytes - filled);
                        Marshal.Copy(IntPtr.Add(DataOf(memory, next), used), block, filled, take); used += take; filled += take;
                        if (filled == Pcm.BlockBytes) { var full = block; block = new byte[Pcm.BlockBytes]; filled = 0; var b = Block; if (b != null) b(full); }
                    }
                    int error = WinMm.waveInAddBuffer(handle, h, WinMm.HeaderSize);
                    if (error != 0) { lost = LostText(); break; }
                    next = (next + 1) % Buffers;
                }
                if (lost == null && unchecked(Environment.TickCount - last) > SilentMs) lost = LostText();
            }
            Release(handle, memory, Buffers);
            lock (gate) { released = true; signal.Dispose(); }
            if (lost != null && !closing) { var l = Lost; if (l != null) l(lost); }
        }

        static IntPtr HeaderOf(IntPtr memory, int i) { return IntPtr.Add(memory, i * WinMm.HeaderSize); }
        static IntPtr DataOf(IntPtr memory, int i) { return IntPtr.Add(memory, Buffers * WinMm.HeaderSize + i * Pcm.BlockBytes); }

        // Reset hands every buffer back first; only then may the memory go.
        static void Release(IntPtr handle, IntPtr memory, int prepared)
        {
            WinMm.waveInReset(handle);
            bool returned = true;
            for (int i = 0; i < prepared; i++) if (WinMm.waveInUnprepareHeader(handle, HeaderOf(memory, i), WinMm.HeaderSize) == StillPlaying) returned = false;
            WinMm.waveInClose(handle);
            if (returned) Marshal.FreeHGlobal(memory); // otherwise a broken driver may still write there: 11 KB is cheaper than a crash
        }
        const int StillPlaying = 33;             // WAVERR_STILLPLAYING

        static string LostText() { return Settings.L("Mikrofonun bağlantısı kesildi. Mikrofonu kontrol et ve yeniden dene.", "The microphone stopped. Check it and try again."); }
        static string Problem(int error)
        {
            if (error == 2 || error == 6) return Settings.L("Mikrofon bulunamadı. Bir mikrofon tak ve yeniden dene.", "No microphone was found. Connect one and try again.");
            if (error == 4) return Settings.L("Mikrofonu başka bir program kullanıyor. Onu kapat ve yeniden dene.", "Another program is using the microphone. Close it and try again.");
            return Settings.L("Mikrofon açılamadı (kod " + error + "). Windows Ayarları > Gizlilik ve güvenlik > Mikrofon bölümünde masaüstü uygulamalarına izin ver.",
                "The microphone could not be opened (code " + error + "). Allow desktop apps under Windows Settings > Privacy & security > Microphone.");
        }
    }
}
