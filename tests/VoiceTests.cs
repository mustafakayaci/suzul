// Voice without a microphone, a server or a sound: the gate block by block, the cleaner, the wave writer, and the loop with fakes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Suzul
{
    public static class VoiceTests
    {
        public static void Run(Check c)
        {
            string language = Settings.Current.Language; bool handsFree = Settings.Current.HandsFree, early = Settings.Current.PrepareEarly;
            try { Settings.Current.Language = "tr"; Sound(c); Gate(c); Room(c); Cleaner(c); Files(c); Loop(c); RealRoom(c); }
            finally { Settings.Current.Language = language; Settings.Current.HandsFree = handsFree; Settings.Current.PrepareEarly = early; }
        }

        static byte[] Tone(short level)
        {
            var b = new byte[Pcm.BlockBytes];
            for (int i = 0; i < b.Length; i += 2) { b[i] = (byte)level; b[i + 1] = (byte)(level >> 8); }
            return b;
        }
        // A sound swings around zero; a constant level is only what a poor microphone adds to it.
        static byte[] Swing(short level) { byte[] b = Tone(level), other = Tone((short)-level); for (int i = 0; i < b.Length; i += 4) { b[i] = other[i]; b[i + 1] = other[i + 1]; } return b; }
        static readonly byte[] Loud = Swing(1000), Soft = Tone(0);

#if !MAC
        static void Sound(Check c)
        {
            c.Equal(640, Pcm.BlockBytes, "block is 20 ms");
            c.That(!Pcm.IsLoud(Tone(380)) && Pcm.IsLoud(Tone(381)) && Pcm.IsLoud(Tone(-381)) && Pcm.IsLoud(Tone(short.MinValue)), "loudness limit is 380 RMS");
            c.That(Pcm.Level(Soft) == 0 && Pcm.Level(Tone(short.MaxValue)) == 1 && Pcm.Level(Tone(1000)) > 0.5 && Pcm.Level(Tone(1000)) < 0.7, "level range");
            c.Equal("48 12 24 18", WinMm.HeaderSize + " " + WinMm.RecordedAt + " " + WinMm.FlagsAt + " " + System.Runtime.InteropServices.Marshal.SizeOf(typeof(WinMm.Format)), "winmm structures as Windows lays them out (64 bit)");
            byte[] w = Pcm.Wave(new List<byte[]> { Loud, Soft });
            c.Equal(44 + 1280, w.Length, "wave length");
            c.Equal("RIFF|1316|WAVEfmt |16|1|1|16000|32000|2|16|data|1280", string.Join("|", new object[] { Text(w, 0, 4), BitConverter.ToInt32(w, 4), Text(w, 8, 8), BitConverter.ToInt32(w, 16), BitConverter.ToInt16(w, 20),
                BitConverter.ToInt16(w, 22), BitConverter.ToInt32(w, 24), BitConverter.ToInt32(w, 28), BitConverter.ToInt16(w, 32), BitConverter.ToInt16(w, 34), Text(w, 36, 4), BitConverter.ToInt32(w, 40) }), "wave header");
            c.That(w[44] == Loud[0] && w[45] == Loud[1] && w[44 + 640] == 0, "wave samples in order");
            int rate, channels, start, length; Speaker.ReadWave(w, out rate, out channels, out start, out length);
            c.Equal("16000 1 44 1280", rate + " " + channels + " " + start + " " + length, "reads its own wave files");
            bool failed = false; try { Speaker.ReadWave(new byte[60], out rate, out channels, out start, out length); } catch (VoiceException) { failed = true; }
            c.That(failed, "a broken wave file is an error");

            c.That(Pcm.Rms(Swing(300)) == 300 && Pcm.Rms(Tone(300)) == 0 && Pcm.Rms(new byte[0]) == 0, "RMS leaves a constant offset out");
            byte[] quiet = Pcm.Wave(new List<byte[]> { Swing(1300), Soft }), louder = Pcm.Normalize(quiet);
            c.That(louder.Length == quiet.Length && Text(louder, 0, 4) == "RIFF" && BitConverter.ToInt32(louder, 40) == 1280 && !ReferenceEquals(louder, quiet) && BitConverter.ToInt16(quiet, 46) == 1300, "gain changes only the samples of a copy");
            c.Equal("-22936 22936 0", BitConverter.ToInt16(louder, 44) + " " + BitConverter.ToInt16(louder, 46) + " " + BitConverter.ToInt16(louder, 44 + 640), "the highest sample comes to 70 %");
            c.Equal((short)2000, BitConverter.ToInt16(Pcm.Normalize(Pcm.Wave(Swing(100))), 46), "at most 20 times louder");
            foreach (short full in new[] { (short)23000, short.MaxValue, short.MinValue }) { byte[] wave = Pcm.Wave(Tone(full)); c.That(ReferenceEquals(wave, Pcm.Normalize(wave)), "a loud clip stays as it is: " + full); }
            c.That(Pcm.Normalize(Pcm.Wave(Soft))[44] == 0, "silence stays silence");
        }
#else
        static void Sound(Check c) { }
#endif
        static string Text(byte[] b, int at, int n) { return System.Text.Encoding.ASCII.GetString(b, at, n); }

        // Runs a gate and writes down every event with the number of the block it happened in, counted from 1.
        sealed class Rig
        {
            public readonly List<string> Log = new List<string>();
            public readonly List<SpeechRequest> Requests = new List<SpeechRequest>();
            public readonly SpeechGate Gate;
            public Func<string, bool> Complete = delegate { return false; };
            public int Block, Asked;
            public Rig()
            {
                Gate = new SpeechGate(delegate { Log.Add(Block + " start"); },
                    delegate(SpeechRequest r) { Requests.Add(r); Log.Add(Block + " " + r.Kind + " " + (r.Wave.Length - 44) / 640); },
                    delegate(string t) { Asked++; return Complete(t); },
                    delegate(string t) { Log.Add(Block + " words " + t); },
                    delegate(byte[] w, SpeechRequest r) { Log.Add(Block + " submit " + (w.Length - 44) / 640 + " " + (r == null ? "null" : r.Settled ? "'" + r.Text + "'" : "running")); });
            }
            public Rig Push(byte[] b, int n) { for (int i = 0; i < n; i++) { Block++; Gate.Push(b); } return this; }
            public Rig Answer(string text) { Gate.Settle(Requests[Requests.Count - 1], text, null); return this; }
            public Rig Fail(bool timeout) { Gate.Settle(Requests[Requests.Count - 1], null, new VoiceException("x", timeout)); return this; }
            public string Seen { get { string s = string.Join(", ", Log.ToArray()); Log.Clear(); return s; } }
        }

        static void Gate(Check c)
        {
            var r = new Rig(); r.Push(Loud, 3).Push(Soft, 1).Push(Loud, 3).Push(Soft, 30);
            c.Equal("", r.Seen, "three loud blocks are not speech");
            r.Gate.Push(new byte[100]); c.That(!r.Gate.Active, "a block of another size is ignored");

            // 20 quiet, 10 loud: starts in block 24 with 14 blocks of pre-roll. Speech ends in block 30.
            r = new Rig(); r.Complete = delegate { return true; };
            r.Push(Soft, 20).Push(Loud, 10).Push(Soft, 5); c.Equal("24 start", r.Seen, "onset in the fourth loud block");
            r = new Rig(); r.Complete = delegate { return true; };
            r.Push(Soft, 20).Push(Loud, 10).Push(Soft, 6); c.Equal("24 start, 36 Early 26", r.Seen, "transcribes 7 blocks before the short pause is over");
            r.Push(Soft, 3).Answer("sesi kapat"); c.Equal("39 words sesi kapat", r.Seen, "an early answer waits for the pause");
            r.Push(Soft, 4); c.Equal("43 submit 33 'sesi kapat'", r.Seen, "a whole command ends after 13 blocks (260 ms)");
            r.Push(Soft, 100); c.Equal("", r.Seen, "nothing follows"); c.Equal(1, r.Asked, "asked once");

            r = new Rig(); r.Complete = delegate { return true; };
            r.Push(Loud, 4).Push(Soft, 20); r.Log.Clear(); r.Answer("aç"); c.Equal("24 words aç, 24 submit 24 'aç'", r.Seen, "a late answer ends it without another block");

            r = new Rig(); r.Push(Loud, 10).Push(Soft, 15).Answer("tıkla"); r.Log.Clear();
            r.Push(Soft, 44); c.Equal("", r.Seen, "half a sentence keeps waiting"); r.Push(Soft, 1);
            c.Equal("70 submit 70 'tıkla'", r.Seen, "anything else ends after 60 blocks (1.2 s)"); c.Equal(1, r.Asked, "the question is asked once per transcript");

            // Speaking on throws the early transcript away; at most two early attempts.
            r = new Rig(); r.Push(Loud, 10).Push(Soft, 8); c.Equal("4 start, 16 Early 16", r.Seen, "first attempt"); SpeechRequest first = r.Requests[0];
            r.Push(Loud, 1); c.That(first.Token.IsCancellationRequested, "going on cancels the attempt"); c.That(!r.Gate.Settle(first, "x", null), "its answer is refused");
            r.Push(Loud, 3).Push(Soft, 8); c.Equal("28 Early 28", r.Seen, "second attempt");
            r.Push(Loud, 4).Push(Soft, 12); c.Equal("", r.Seen, "no third early attempt"); r.Push(Soft, 1); c.Equal("47 Final 47", r.Seen, "the last one starts after the pause");
            r.Answer(""); c.Equal("47 submit 47 ''", r.Seen, "an empty last answer ends it");

            r = new Rig(); r.Push(Loud, 144).Push(Soft, 6); c.Equal(SpeechRequestKind.Early, r.Requests[r.Requests.Count - 1].Kind, "early at exactly 150 blocks");
            r = new Rig(); r.Push(Loud, 145); int before = r.Requests.Count; r.Log.Clear(); r.Push(Soft, 12); c.Equal(before, r.Requests.Count, "no early attempt over 150 blocks");
            r.Push(Soft, 1); c.Equal("158 Final 158", r.Seen, "a long clip starts after the pause");

            // Early attempts that bring nothing get one more try, except when they ran out of time.
            r = new Rig(); r.Push(Loud, 10).Push(Soft, 13).Answer(""); c.Equal("4 start, 16 Early 16, 23 Final 23", r.Seen, "an empty early answer is tried again");
            r = new Rig(); r.Push(Loud, 10).Push(Soft, 13).Fail(false); c.Equal("4 start, 16 Early 16, 23 Final 23", r.Seen, "a failed early attempt is tried again");
            r = new Rig(); r.Push(Loud, 10).Push(Soft, 13).Fail(true); c.Equal("4 start, 16 Early 16, 23 submit 23 ''", r.Seen, "a timeout is not");

            // Brief noises in the pause: the clip is stale, but the wait goes on. Four loud blocks are speech again.
            r = new Rig(); r.Complete = delegate { return true; };
            r.Push(Loud, 10).Push(Soft, 20).Push(Loud, 2); r.Log.Clear(); r.Answer("kapat"); r.Push(Soft, 37); c.Equal("", r.Seen, "a noise spoils the running transcript");
            r.Push(Soft, 1); c.Equal("70 submit 70 null", r.Seen, "but not the wait");
            r = new Rig(); r.Push(Loud, 10).Push(Soft, 20).Push(Loud, 3); c.Equal(23, r.Gate.Quiet, "three loud blocks count as pause"); r.Push(Loud, 1); c.Equal(0, r.Gate.Quiet, "the fourth is speech");
            r = new Rig(); r.Push(Loud, 10).Push(Soft, 12).Push(Loud, 1); c.Equal(0, r.Gate.Quiet, "one loud block in the short pause is speech");
            r = new Rig(); r.Push(Loud, 10).Push(Soft, 55).Push(Loud, 1); c.Equal(56, r.Gate.Quiet, "noise before the end"); r.Push(Loud, 1); c.Equal(0, r.Gate.Quiet, "near the end every sound counts");

            r = new Rig(); r.Push(Loud, 19); c.Equal("4 start, 19 Partial 19", r.Seen, "live words after 15 loud blocks");
            r.Push(Loud, 6).Answer("bir"); r.Push(Loud, 14); c.Equal("25 words bir", r.Seen, "counting waits for the answer"); r.Push(Loud, 1); c.Equal("40 Partial 40", r.Seen, "then the next ones");
            r.Push(Soft, 1); c.That(r.Requests[1].Token.IsCancellationRequested, "a pause cancels live words");

            r = new Rig(); r.Push(Loud, 1499); c.That(r.Log.TrueForAll(delegate(string s) { return s.IndexOf("submit", StringComparison.Ordinal) < 0; }), "30 s are allowed"); r.Log.Clear(); r.Push(Loud, 1);
            c.Equal("1500 submit 1500 null", r.Seen, "and no more"); c.That(!r.Gate.Active, "then it ends");
            r.Push(Loud, 100).Push(Soft, 59).Push(Loud, 1).Push(Soft, 59); c.Equal("", r.Seen, "the rest of that sentence is not another command");
            r.Push(Soft, 1).Push(Loud, 4); c.Equal("1724 start", r.Seen, "after a pause it starts again");
            c.That(r.Requests.TrueForAll(delegate(SpeechRequest q) { return q.Wave.Length <= 44 + 150 * 640; }), "live words only for the first 3 s");

            r = new Rig(); r.Push(Loud, 10).Push(Soft, 8); r.Gate.Reset(); c.That(r.Requests[0].Token.IsCancellationRequested && !r.Gate.Active, "reset cancels");
        }

        // One block of a room: noise, a 50 Hz hum and speech with a syllable every 200 ms, each with its RMS.
        static byte[] Air(Random r, int n, double noise, double hum, double speech)
        {
            var b = new byte[Pcm.BlockBytes]; double syllable = n % 10 < 7 ? 1 : 0.02;
            for (int i = 0; i < b.Length / 2; i++)
            {
                double t = (n * 320 + i) / 16000.0, g = Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble());
                int v = (int)Math.Max(short.MinValue, Math.Min(short.MaxValue, g * noise + Math.Sqrt(2) * (hum * Math.Sin(2 * Math.PI * 50 * t) + speech * syllable * Math.Sin(2 * Math.PI * 180 * t))));
                b[i * 2] = (byte)v; b[i * 2 + 1] = (byte)(v >> 8);
            }
            return b;
        }
        // 5 s of room, 67 blocks of speech, 3 s of room. Where clips begin and end, counted from the first spoken block.
        static string Hear(Loudness ear, double noise, double hum, double speech)
        {
            var r = new Random(1); var seen = new List<string>(); int n = 0, from = 0;
            var g = new SpeechGate(delegate { from = n - 250; }, delegate { }, delegate { return false; }, delegate { }, delegate { seen.Add(from + ".." + (n - 250)); }, ear);
            for (n = 1; n <= 470; n++) g.Push(Air(r, n, noise, hum, n > 250 && n <= 317 ? speech : 0));
            return string.Join(" ", seen.ToArray()) + (g.Active ? " open" : "");
        }

        static void Room(Check c)
        {
            foreach (double speech in new[] { 3000.0, 600, 200 }) c.Equal("4..126", Hear(new Loudness(), 7, 0, speech), "silent room, speech at " + speech);
            c.Equal("4..126", Hear(new Loudness(), 100, 0, 3000), "speech next to a fan"); c.Equal("4..126", Hear(new Loudness(), 0, 60, 900), "speech over a soft hum");
            foreach (double noise in new[] { 0.0, 7, 30, 60, 100 }) c.Equal("", Hear(new Loudness(), noise, 0, 0), "noise alone is not speech: " + noise);
            foreach (bool hum in new[] { false, true })
            {
                double n = hum ? 7 : 600, h = hum ? 600 : 0; var ear = new Loudness(); string first = Hear(ear, n, h, 0);
                c.That(first.Length > 0 && first.IndexOf(' ') < 0, "a room louder than 380 costs one short clip: " + first);
                c.Equal("4..126", Hear(ear, n, h, 3000), "then speech is heard in it, hum " + hum); c.Equal("", Hear(ear, n, h, 0), "and the room is not, hum " + hum);
            }
            var l = new Loudness(); var r = new Random(2); c.Equal(380.0, l.Limit, "an unknown room begins with the old limit");
            for (int i = 0; i < 5; i++) l.Hear(Air(r, i, 7, 0, 0), false); c.Equal(110.0, l.Limit, "it falls within 5 quiet blocks");
            double most = 0; for (int i = 1; i <= 1500; i++) { l.Hear(Air(r, i, 7, 0, 3000), true); most = Math.Max(most, l.Limit); } c.That(most <= 380, "30 s of speech do not raise it: " + most);
            for (int i = 0; i < 120; i++) l.Hear(Air(r, i, 600, 0, 0), false); c.That(l.Limit <= 380, "it rises slowly: " + l.Limit); for (int i = 0; i < 30; i++) l.Hear(Air(r, i, 600, 0, 0), false); c.That(l.Limit > 1000, "after 3 s of noise it has risen");
            for (int i = 0; i < 5; i++) l.Hear(Air(r, i, 7, 0, 0), false); c.Equal(110.0, l.Limit, "and it falls again at once");
            l.Forget(); c.Equal(380.0, l.Limit, "another microphone starts anew");
            l = new Loudness(); for (int i = 0; i < 200; i++) l.Hear(Tone(500), false); c.That(l.Limit == 110 && !l.Hear(Tone(500), false), "a constant offset is not a sound");
        }

        static void Cleaner(Check c)
        {
            const string hint = "Türkçe bilgisayar komutları: Kaydet, Yeni sekme, Sesi kapat, Geri, İleri.";
            foreach (string s in new[] { "", "  ", null, "...", "[Müzik]", "(gülüşmeler)", " [BLANK_AUDIO]\n", "*alkış*", "♪ la la la", "♪", "Altyazı M.K.", "altyazı m.k", "ALTYAZI M.K.", "İzlediğiniz için teşekkürler.", "İzlediğiniz için teşekkür ederim.",
                "Beni izlediğiniz için teşekkür ederim.", "Abone ol", "Abone olmayı unutmayın!", "İzlediğiniz için teşekkürler. Abone olun.", "Teşekkür ederim.", "Thank you.", "you", hint, "Türkçe bilgisayar komutları", "Kaydet, yeni sekme, sesi kapat.", "Yeni sekme, sesi kapat, geri" })
                c.Equal("", Transcript.Clean(s, hint), "not speech: " + s);
            var keep = new Dictionary<string, string> { { " Hesap makinesini aç.\n", "Hesap makinesini aç" }, { "Kaydet.", "Kaydet" }, { "Yeni sekme", "Yeni sekme" }, { "Abone ol düğmesine bas.", "Abone ol düğmesine bas" }, { "Altyazıyı aç", "Altyazıyı aç" },
                { "Not defterine\n merhaba yaz!", "Not defterine merhaba yaz" }, { "Saat kaç?", "Saat kaç" }, { "3,5 kere 2", "3,5 kere 2" }, { "Ayşe'ye teşekkür ederim yaz", "Ayşe'ye teşekkür ederim yaz" }, { "Geri, ileri", "Geri, ileri" } };
            foreach (var k in keep) c.Equal(k.Value, Transcript.Clean(k.Key, hint), "kept: " + k.Value);
            c.Equal("Kaydet", Transcript.Clean("Kaydet", null), "works without a hint");
            c.That(Transcript.IsStop("Dur.") && Transcript.IsStop("DURDUR!") && Transcript.IsStop("Stop") && Transcript.IsStop("dur"), "stop words");
            foreach (string s in new[] { "Dur dur", "Dur. Dur", "Dur, dur, dur!", "Stop. Stop." }) c.That(Transcript.IsStop(s), "stop words again: " + s);
            foreach (string s in new[] { "Durduruldu", "dur stop et", "durdur videoyu", "stopaj" }) c.That(!Transcript.IsStop(s), "not a stop word: " + s);
            c.Equal("Dur", Transcript.Clean("Dur.", hint + " Dur."), "the stop word in the hint is not an echo");
            c.That(!Transcript.IsStop("Durum") && !Transcript.IsStop("videoyu durdur") && !Transcript.IsStop("dur bir dakika") && !Transcript.IsStop(""), "only alone");
            c.Equal("isparta igdir seker", Transcript.Fold("  ISPARTA, Iğdır… şeker! "), "folding");
        }

        static void Files(Check c)
        {
            c.Equal("512 512 768 768 0 0", string.Join(" ", new object[] { WhisperServer.AudioContext(44 + 64000), WhisperServer.AudioContext(44 + 256000), WhisperServer.AudioContext(44 + 256640), WhisperServer.AudioContext(44 + 400000), WhisperServer.AudioContext(44 + 400640), WhisperServer.AudioContext(44 + 960000) }), "the engine's window always covers the clip");
            string dir = Path.Combine(Path.GetTempPath(), "suzul-voice-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            try
            {
                using (var w = new WhisperServer(dir, "")) { c.That(!w.Available && w.Problem.Length > 20, "missing files are explained"); bool threw = false; try { w.Start(CancellationToken.None); } catch (VoiceException) { threw = true; } c.That(threw, "and not started"); }
#if MAC
                File.WriteAllText(Path.Combine(dir, "whisper-server"), "");
#endif
                File.WriteAllText(Path.Combine(dir, "whisper-server.exe"), ""); File.WriteAllText(Path.Combine(dir, WhisperServer.BundledModel), "");
                using (var w = new WhisperServer(dir, "")) c.That(w.Available && w.ProcessId == 0, "found, not running yet");
                using (var w = new WhisperServer(dir, "yok.bin")) c.That(!w.Available && w.Problem.Contains("yok.bin"), "a missing chosen model is named");
            }
            finally { Directory.Delete(dir, true); }
        }

        // ---- the whole loop with fakes ----
        sealed class FakeSource : IBlockSource
        {
            public event Action<byte[]> Block; public event Action<string> Lost;
            public readonly ManualResetEvent Opened = new ManualResetEvent(false), Closed = new ManualResetEvent(false);
            public string Refuse;
            public void Open() { if (Refuse != null) throw new VoiceException(Refuse); Opened.Set(); }
            public void Close() { Closed.Set(); }
            public void Push(byte[] b, int n) { for (int i = 0; i < n; i++) Block(b); }
            public void Lose() { Lost("gone"); }
        }
        sealed class FakeApp : IAssistant, IShell
        {
            readonly List<string> log = new List<string>(); public Func<string, bool> Complete = delegate { return true; }; public bool Busy { get; set; }
            void Add(string s) { lock (log) { log.Add(s); Monitor.PulseAll(log); } }
            public void Submit(string words, InputSource source) { Add("submit " + words); }
            public void Draft(string words, InputSource source) { Add("draft " + words); }
            public void Stop(string reason) { Add("stop"); }
            public bool BrainConnected { get { return true; } }
            public IntentResult Preview(string words, InputSource source) { return new IntentResult { Complete = Complete(words) }; }
            public string SpeechHint() { return "hint"; }
            public void Status(StatusKind kind, string text) { Add("status " + kind); Add("text " + text); }
            public void Partial(string words) { Add("words " + words); }
            public void Level(double level) { }
            public void Activity(string step) { }
            public void Answer(string text, System.Windows.Rect? about) { }
            public void Brain(bool connected) { }
            public bool Confirm(string question, Func<bool> cancelled) { return false; }
            public bool Saw(string s, int times = 1)
            {
                DateTime end = DateTime.UtcNow.AddSeconds(5);
                lock (log) for (; ; ) { if (Count(s) >= times) return true; TimeSpan left = end - DateTime.UtcNow; if (left <= TimeSpan.Zero) return false; Monitor.Wait(log, left); }
            }
            public int Count(string s) { lock (log) { int n = 0; foreach (string x in log) if (x == s) n++; return n; } }
        }
        // Listening through a room of their own: everything after the first microphone comes from "next".
        static void RealRoom(Check c)
        {
            Settings.Current.PrepareEarly = false; string hint = null, answer = "akşam ne yesek";
            VoiceLoop.Recognizer engine = delegate(SpeechRequest q, string l, string h) { hint = h; return answer; };
            var app = new FakeApp(); FakeSource mic = new FakeSource(); FakeSource first = mic; var next = new Queue<FakeSource>();
            Func<IBlockSource> open = delegate { lock (next) { if (next.Count > 0) mic = next.Dequeue(); return mic; } };

            Settings.Current.HandsFree = false;
            using (var v = new VoiceLoop(app, app, open, engine))
            {
                v.Start(); mic.Opened.WaitOne(5000); mic.Push(Swing(2), 745); mic.Push(Loud, 10); mic.Push(Soft, 13);
                c.That(app.Saw("submit akşam ne yesek"), "one shot: waits 15 s for the first word");
                c.That(hint.EndsWith("hint. Dur."), "the hint ends with the stop word: " + hint);
                app = new FakeApp();
            }
            using (var v = new VoiceLoop(app, app, open, engine))
            {
                mic = new FakeSource(); v.Start(); mic.Opened.WaitOne(5000); mic.Push(Swing(2), 750);
                c.That(Until(delegate { return !v.Listening; }) && mic.Closed.WaitOne(5000) && app.Saw("status Idle"), "one shot: ends when nobody speaks for 15 s");
                mic.Push(Loud, 10); mic.Push(Soft, 70); Thread.Sleep(50); c.Equal(0, app.Count("submit akşam ne yesek"), "and what is said later is not a command");
                mic = new FakeSource(); v.Start(); mic.Opened.WaitOne(5000); mic.Push(Soft, 800);
                c.That(Until(delegate { return !v.Listening; }) && app.Saw("status Warning", 2), "a muted microphone is named, not \"I heard nothing\"");
            }

            Settings.Current.HandsFree = true; app = new FakeApp(); mic = new FakeSource(); bool asking = true;
            using (var v = new VoiceLoop(app, app, open, engine) { Asking = delegate { return asking; } })
            {
                v.Start(); mic.Opened.WaitOne(5000); mic.Push(Soft, 800); answer = "evet"; mic.Push(Loud, 10); mic.Push(Soft, 13);
                c.That(app.Saw("words evet") && app.Saw("words ") && v.Listening, "hands-free: goes on after a long silence, also during a question"); c.Equal(0, app.Count("submit evet"), "a voice does not answer a question");
                asking = false; answer = ""; int asked = app.Count("text Dinliyorum"); mic.Push(Loud, 5); mic.Push(Soft, 13); c.That(app.Saw("text Dinliyorum", asked + 1), "hands-free: a cough is passed over");
                c.Equal(0, app.Count("text Anlayamadım. Tekrar söyler misin?"), "without a question to the user");
                answer = "uzun"; mic.Push(Loud, 1500); c.That(app.Saw("submit uzun") && app.Count("status Warning") > 0, "a sentence over 30 s is run and the user is told");
                mic.Push(Loud, 500); mic.Push(Soft, 60); answer = "kısa"; mic.Push(Loud, 10); mic.Push(Soft, 13); c.That(app.Saw("submit kısa"), "the next command is heard"); c.Equal(1, app.Count("submit uzun"), "the rest of the long one did not run");
                asking = true; answer = "Dur dur"; mic.Push(Loud, 10); mic.Push(Soft, 13); c.That(app.Saw("stop") && Until(delegate { return !v.Listening; }), "stop works during a question");
            }

            app = new FakeApp(); mic = new FakeSource(); answer = "geri geldi"; var back = new FakeSource();
            using (var v = new VoiceLoop(app, app, open, engine) { SteadyMs = 0 })
            {
                v.Start(); mic.Opened.WaitOne(5000); first = mic; lock (next) { next.Enqueue(new FakeSource { Refuse = "not yet" }); next.Enqueue(back); }
                first.Lose(); c.That(first.Closed.WaitOne(5000) && app.Saw("status Warning") && back.Opened.WaitOne(5000), "a microphone that needs a moment is opened again");
                back.Push(Loud, 10); back.Push(Soft, 13); c.That(app.Saw("submit geri geldi") && v.Listening, "and heard");
                lock (next) for (int i = 0; i < 20; i++) next.Enqueue(new FakeSource { Refuse = "gone for good" });
                back.Lose(); c.That(app.Saw("status Warning", 2), "lost again"); var clock = System.Diagnostics.Stopwatch.StartNew(); v.Stop();
                c.That(!v.Listening && back.Closed.WaitOne(5000) && clock.ElapsedMilliseconds < 400, "stop does not wait for the microphone"); c.Equal(0, app.Count("status Error"), "and is not an error");

                lock (next) next.Clear(); v.RetryMs = 1; mic = first = new FakeSource(); v.Start(); first.Opened.WaitOne(5000); mic = new FakeSource { Refuse = "in use" };
                first.Lose(); c.That(app.Saw("status Error") && Until(() => !v.Listening && app.Count("text in use") == 1), "one that stays away ends it, with the last reason");
            }

            app = new FakeApp(); mic = new FakeSource();
            using (var v = new VoiceLoop(app, app, open, engine))
            {
                v.Start(); mic.Opened.WaitOne(5000); mic.Push(Soft, 20); var r = new Random(4); for (int i = 0; i < 300; i++) mic.Push(Air(r, i, 130, 0, 0), 1);
                answer = "aç"; mic.Push(Loud, 10); for (int i = 0; i < 13; i++) mic.Push(Air(r, i, 130, 0, 0), 1); c.That(app.Saw("submit aç"), "speech in a noisy room");
                c.Equal(1, app.Count("status Hearing"), "the zeros of a starting device do not make its noise loud");
            }
        }
        static bool Until(Func<bool> done) { for (int i = 0; i < 500 && !done(); i++) Thread.Sleep(10); return done(); }

        static void Loop(Check c)
        {
            var words = new Queue<string>(); VoiceLoop.Recognizer engine = delegate { lock (words) return words.Count > 0 ? words.Dequeue() : ""; };
            var app = new FakeApp(); FakeSource mic = null; Func<IBlockSource> open = delegate { return mic; };
            Settings.Current.PrepareEarly = true;

            Settings.Current.HandsFree = false; mic = new FakeSource(); words.Enqueue("Hesap makinesini aç");
            using (var v = new VoiceLoop(app, app, open, engine))
            {
                c.That(v.Available && !v.Listening, "loop is ready"); v.Start(); v.Start(); c.That(v.Listening && mic.Opened.WaitOne(5000), "starts"); FakeSource m = mic;
                m.Push(Loud, 10); m.Push(Soft, 13);
                c.That(app.Saw("submit Hesap makinesini aç"), "one shot: runs the command"); c.That(!v.Listening && m.Closed.WaitOne(5000), "one shot: stops listening");
                m.Push(Loud, 10); m.Push(Soft, 70); c.Equal(1, app.Count("submit Hesap makinesini aç"), "one shot: nothing after it");

                mic = new FakeSource(); words.Enqueue(""); words.Enqueue(""); v.Start(); mic.Opened.WaitOne(5000); mic.Push(Loud, 5); mic.Push(Soft, 13);
                c.That(app.Saw("status Listening", 3) && v.Listening, "a cough does not use the shot up");
                app.Complete = delegate { return false; }; lock (words) words.Enqueue("Bana bir şey"); mic.Push(Loud, 10); mic.Push(Soft, 14); c.That(app.Saw("draft Bana bir şey"), "Claude may prepare");
                c.Equal(0, app.Count("submit Bana bir şey"), "but nothing runs yet"); mic.Push(Soft, 60); c.That(app.Saw("submit Bana bir şey"), "after the long pause it does");
            }

            Settings.Current.HandsFree = true; app = new FakeApp(); mic = new FakeSource();
            using (var v = new VoiceLoop(app, app, open, engine))
            {
                v.Start(); mic.Opened.WaitOne(5000);
                foreach (string s in new[] { "bir", "iki" }) { lock (words) words.Enqueue(s); mic.Push(Loud, 10); mic.Push(Soft, 13); c.That(app.Saw("submit " + s) && v.Listening, "hands-free goes on: " + s); }
                lock (words) words.Enqueue("Dur."); app.Complete = delegate { return false; }; mic.Push(Loud, 10); mic.Push(Soft, 13);
                c.That(app.Saw("stop") && Until(delegate { return !v.Listening; }) && mic.Closed.WaitOne(5000), "stop ends everything"); c.Equal(0, app.Count("submit Dur."), "and is not a command");

                mic = new FakeSource { Refuse = "no microphone" }; v.Start(); c.That(app.Saw("status Error") && Until(delegate { return !v.Listening; }), "a missing microphone is reported");
                mic = new FakeSource(); v.Start(); mic.Opened.WaitOne(5000); mic.Lose(); c.That(app.Saw("status Error", 2) && Until(delegate { return !v.Listening; }), "a lost microphone is reported");
                mic = new FakeSource(); v.Start(); mic.Opened.WaitOne(5000); v.Stop(); c.That(!v.Listening && mic.Closed.WaitOne(5000), "stop closes the microphone");
            }

            app = new FakeApp(); mic = new FakeSource();
            using (var v = new VoiceLoop(app, app, open, delegate { throw new VoiceException("engine"); }))
            {
                v.Start(); mic.Opened.WaitOne(5000); mic.Push(Loud, 10); mic.Push(Soft, 13);
                c.That(app.Saw("status Warning") && v.Listening, "one failure is shown and listening goes on");
                mic.Push(Loud, 10); mic.Push(Soft, 13); c.That(app.Saw("status Error") && Until(delegate { return !v.Listening; }), "the second one ends it");
            }
        }
    }
}
