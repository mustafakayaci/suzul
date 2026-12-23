// Reads replies aloud with the voices that come with Windows.
using System;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Foundation;
using Windows.Media.SpeechSynthesis;
using Windows.Storage.Streams;

namespace Suzul
{
    /// <summary>A new text replaces the one being read. Say and Stop return at once.</summary>
    public sealed class Speaker : ISpeaker, IDisposable
    {
        const int EchoMs = 300;                  // the room and the sound card need a moment to go quiet
        static int playing, quietSince = Environment.TickCount - EchoMs;
        static readonly object listGate = new object();
        static event Action silence;

        /// <summary>Süzül is audible right now, or was a moment ago. The voice loop does not listen then.</summary>
        public static bool Speaking { get { return Thread.VolatileRead(ref playing) > 0 || unchecked(Environment.TickCount - Thread.VolatileRead(ref quietSince)) < EchoMs; } }
        /// <summary>Stops every speaker, because the user wants to talk.</summary>
        public static void Silence() { Action s; lock (listGate) s = silence; if (s != null) s(); }

        readonly object gate = new object();
        readonly AutoResetEvent signal = new AutoResetEvent(false);
        Thread worker;
        string next;
        bool closed;
        volatile int version; string mute = "";                 // mute: the language without a voice that the user knows about already

        /// <summary>Raised on a worker thread with a message for the user when a reply could not be read aloud.</summary>
        public event Action<string> Failed;

        public Speaker() { lock (listGate) silence += Stop; }

        public void Say(string text)
        {
            lock (gate)
            {
                if (closed) return;
                next = string.IsNullOrWhiteSpace(text) ? null : text; version++;
                if (worker == null && next != null) { worker = new Thread(Run) { IsBackground = true, Name = "Suzul speaker" }; worker.Start(); }
                signal.Set();
            }
        }
        public void Stop() { Say(null); }

        public void Dispose()
        {
            Thread t;
            lock (listGate) silence -= Stop;
            lock (gate) { if (closed) return; closed = true; next = null; version++; t = worker; signal.Set(); }
            if (t == null) signal.Dispose();
            else if (t != Thread.CurrentThread) t.Join(2000);
        }

        void Run()
        {
            for (; ; )
            {
                string text; int mine;
                lock (gate) { if (closed) break; text = next; next = null; mine = version; }
                if (text == null) { signal.WaitOne(); continue; }
                try
                {
                    string region = Settings.Culture.Name; if (region == mute) continue; string no = WindowsParts.NoVoice; if (no != null) { mute = region; throw new VoiceException(no); } mute = "";
                    byte[] wave = Synthesize(text, region);
                    if (mine == version) Play(wave, delegate { return mine != version; }, signal);
                }
                catch (Exception e)
                {
                    if (mute.Length > 0) { var hint = Failed; if (hint != null) hint(e.Message); continue; } var f = Failed; if (f != null) f(Settings.L("Yanıt sesli okunamadı: ", "The reply could not be read aloud: ") + e.Message);
                }
            }
            lock (gate) signal.Dispose();
        }

        /// <summary>The voice for "de-DE", else one for German elsewhere. null: there is none, and a voice of another language would only make noise of it.</summary>
        public static VoiceInformation VoiceFor(string region)
        {
            VoiceInformation near = null; string language = region.Split('-')[0] + "-";
            foreach (VoiceInformation v in SpeechSynthesizer.AllVoices)
            {
                if (v.Language.Equals(region, StringComparison.OrdinalIgnoreCase)) return v;
                if (near == null && v.Language.StartsWith(language, StringComparison.OrdinalIgnoreCase)) near = v;
            }
            return near;
        }

        /// <summary>A complete WAV file, made on this computer.</summary>
        public static byte[] Synthesize(string text, string region)
        {
            VoiceInformation voice = VoiceFor(region);
            if (voice == null) throw new VoiceException(Settings.L("Windows'ta yüklü bir okuma sesi yok.", "Windows has no voice installed."));
            using (var synth = new SpeechSynthesizer())
            {
                synth.Voice = voice;
                using (SpeechSynthesisStream s = Wait(synth.SynthesizeTextToStreamAsync(text)))
                using (var reader = new DataReader(s.GetInputStreamAt(0)))
                {
                    var file = new byte[Wait(reader.LoadAsync(checked((uint)s.Size)))];
                    reader.ReadBytes(file); return file;
                }
            }
        }
        // The compiler that ships with Windows can't use the AsTask helpers without the Windows SDK.
        static T Wait<T>(IAsyncOperation<T> operation)
        {
            using (var done = new ManualResetEvent(false))
            {
                operation.Completed = delegate { done.Set(); };
                done.WaitOne();
                return operation.GetResults();   // throws when it failed
            }
        }

        /// <summary>Finds the format and the samples of a PCM16 WAV file.</summary>
        public static void ReadWave(byte[] file, out int rate, out int channels, out int start, out int length)
        {
            rate = channels = start = length = 0;
            for (int at = 12; at + 8 <= file.Length; )
            {
                int size = BitConverter.ToInt32(file, at + 4), body = at + 8;
                if (size < 0 || size > file.Length - body) size = file.Length - body; // a streamed file may not know its length
                if (Is(file, at, "fmt ") && size >= 16)
                {
                    if (BitConverter.ToInt16(file, body + 14) != 16) break;
                    channels = BitConverter.ToInt16(file, body + 2); rate = BitConverter.ToInt32(file, body + 4);
                }
                else if (Is(file, at, "data")) { start = body; length = size; }
                at = body + size + (size & 1);
            }
            if (rate <= 0 || channels <= 0 || start == 0) throw new VoiceException(Settings.L("Ses verisi okunamadı.", "The sound could not be read."));
            length -= length % (2 * channels);
        }
        static bool Is(byte[] file, int at, string name) { for (int i = 0; i < 4; i++) if (file[at + i] != name[i]) return false; return true; }

        /// <summary>Plays a WAV file and returns when it is over or cancelled. "signal" wakes it up to ask "cancelled" again.</summary>
        public static void Play(byte[] file, Func<bool> cancelled, AutoResetEvent signal)
        {
            int rate, channels, start, length; ReadWave(file, out rate, out channels, out start, out length);
            if (length == 0) return;
            var format = WinMm.Pcm16(rate, channels); IntPtr handle;
            Interlocked.Increment(ref playing);
            try
            {
                Must(WinMm.waveOutOpen(out handle, WinMm.Mapper, ref format, signal.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, WinMm.CallbackEvent));
                IntPtr memory = Marshal.AllocHGlobal(WinMm.HeaderSize + length), data = IntPtr.Add(memory, WinMm.HeaderSize);
                bool returned = true;
                try
                {
                    Marshal.Copy(file, start, data, length);
                    Marshal.StructureToPtr(new WinMm.Header { Data = data, Length = length }, memory, false);
                    Must(WinMm.waveOutPrepareHeader(handle, memory, WinMm.HeaderSize));
                    Must(WinMm.waveOutWrite(handle, memory, WinMm.HeaderSize));
                    int began = Environment.TickCount, limit = (int)(length * 1000L / (rate * channels * 2)) + 5000;
                    while (!cancelled() && (Marshal.ReadInt32(memory, WinMm.FlagsAt) & WinMm.Done) == 0)
                    {
                        signal.WaitOne(500);
                        if (unchecked(Environment.TickCount - began) > limit) throw new VoiceException(Settings.L("Ses aygıtı yanıt vermiyor.", "The sound device does not respond."));
                    }
                }
                finally
                {
                    WinMm.waveOutReset(handle);  // hands the buffer back before its memory goes
                    returned = WinMm.waveOutUnprepareHeader(handle, memory, WinMm.HeaderSize) != 33;
                    WinMm.waveOutClose(handle);
                    if (returned) Marshal.FreeHGlobal(memory);
                }
            }
            finally { Thread.VolatileWrite(ref quietSince, Environment.TickCount); Interlocked.Decrement(ref playing); }
        }
        static void Must(int error) { if (error != 0) throw new VoiceException(Settings.L("Ses aygıtı açılamadı (kod " + error + ").", "The sound device could not be opened (code " + error + ").")); }
    }
}
