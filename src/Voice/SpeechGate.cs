// Decides when somebody starts and stops speaking and when their words can be used.
// Ported from Opensky (MIT, github.com/saadkamal/opensky v0.9.9, app/speech.js and app/local-services.js).
// Everything here is pure: time is counted in 20 ms blocks and nothing touches a device, a clock or a thread.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Suzul
{
    /// <summary>Mono PCM16 at 16 kHz in blocks of 20 ms.</summary>
    public static class Pcm
    {
        public const int Rate = 16000;
        public const int BlockMs = 20;
        public const int BlockBytes = Rate / 50 * 2;
        const double LoudRms = 380;

        static double Power(byte[] block)
        {
            double power = 0;
            for (int i = 0; i + 1 < block.Length; i += 2) { double s = (short)(block[i] | block[i + 1] << 8); power += s * s; }
            return power;
        }
        public static bool IsLoud(byte[] block) { return Power(block) > block.Length / 2 * LoudRms * LoudRms; }

        /// <summary>Loudness without the constant offset that some cheap microphones add.</summary>
        public static double Rms(byte[] block)
        {
            int count = block.Length / 2; if (count == 0) return 0;
            double sum = 0; for (int i = 0; i + 1 < block.Length; i += 2) sum += (short)(block[i] | block[i + 1] << 8);
            return Math.Sqrt(Math.Max(0, Power(block) / count - sum / count * (sum / count)));
        }

        const double WantedPeak = 0.7 * short.MaxValue, MaxGain = 20;
        /// <summary>A quiet clip made by Wave, louder: its highest sample comes to 70 %. Never quieter, so nothing is cut off. The length stays.</summary>
        public static byte[] Normalize(byte[] wave)
        {
            int peak = 0;
            for (int i = 44; i + 1 < wave.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)(short)(wave[i] | wave[i + 1] << 8)));
            double gain = peak == 0 ? 1 : Math.Min(MaxGain, WantedPeak / peak);
            if (gain <= 1) return wave;
            var louder = (byte[])wave.Clone();
            for (int i = 44; i + 1 < wave.Length; i += 2) { int v = (int)((short)(wave[i] | wave[i + 1] << 8) * gain); louder[i] = (byte)v; louder[i + 1] = (byte)(v >> 8); }
            return louder;
        }

        /// <summary>0..1 for drawing. Speech sits between about -50 and -15 dB.</summary>
        public static double Level(byte[] block)
        {
            int count = block.Length / 2;
            double mean = count == 0 ? 0 : Power(block) / count;
            return Math.Max(0, Math.Min(1, (10 * Math.Log10(mean / (1 << 30) + 1e-9) + 52) / 36));
        }

        public static byte[] Wave(byte[] data)
        {
            var m = new MemoryStream(44 + data.Length);
            var w = new BinaryWriter(m, Encoding.ASCII);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(data.Length + 36); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data); w.Flush();
            return m.ToArray();
        }
        public static byte[] Wave(List<byte[]> blocks)
        {
            int length = 0; foreach (byte[] b in blocks) length += b.Length;
            var all = new byte[length]; int at = 0;
            foreach (byte[] b in blocks) { Buffer.BlockCopy(b, 0, all, at, b.Length); at += b.Length; }
            return Wave(all);
        }
    }

    /// <summary>
    /// Decides how loud speech must be in this room. Windows gives the microphone's sound without automatic gain, so one fixed
    /// limit misses quiet speakers and never ends a clip next to a loud fan. The floor is the fifth quietest block of the last
    /// 3 s: speech has short gaps and does not raise it, steady noise has none. It falls within 5 blocks and needs 3 s to rise.
    /// </summary>
    public sealed class Loudness
    {
        const int Window = 150, Rank = 5;
        const double Lowest = 110, Highest = 380, Unknown = Highest / 5;
        readonly object gate = new object();     // for a moment an old listening session can overlap the next one
        readonly double[] recent = new double[Window], sorted = new double[Window];
        int at;
        double before, voice;
        public double Limit { get; private set; }

        public Loudness() { Forget(); }

        /// <summary>For another microphone.</summary>
        public void Forget() { lock (gate) { for (int i = 0; i < Window; i++) recent[i] = Unknown; Limit = Highest; before = voice = 0; } }

        public bool Hear(byte[] block, bool speaking)
        {
            double rms = Pcm.Rms(block);
            lock (gate)
            {
                recent[at] = rms; at = (at + 1) % Window;
                Array.Copy(recent, sorted, Window); Array.Sort(sorted); double floor = sorted[Rank - 1];
                Limit = Math.Max(2 * floor, Math.Max(Lowest, Math.Min(Highest, 5 * floor)));
                // After loud words, their echo and the keyboard must not keep the clip open. A single loud click is not a voice.
                double steady = Math.Min(rms, before); before = rms;
                voice = speaking ? Math.Max(voice, steady) : steady;
                if (speaking) Limit = Math.Max(Limit, Math.Min(Highest, 0.12 * voice));
                return rms > Limit;
            }
        }
    }

    public enum SpeechRequestKind
    {
        Partial,                                 // live words while somebody is talking
        Early,                                   // started before the pause is over
        Final                                    // the last attempt for this clip
    }

    /// <summary>One clip on its way to the speech engine. Only the thread that runs the gate changes it.</summary>
    public sealed class SpeechRequest
    {
        readonly CancellationTokenSource source = new CancellationTokenSource();
        public readonly SpeechRequestKind Kind;
        public readonly byte[] Wave;
        public bool Stale;                       // a noise came after this clip was cut
        public bool Settled;
        public string Text;
        public Exception Error;
        public bool? Complete;                   // answer of the "whole command?" question, asked once
        public bool Meant = true;                // false: said in the room, and only a command when it holds Süzül's name
        public bool Dictated;                    // to be typed: the punctuation stays
        public SpeechRequest(SpeechRequestKind kind, byte[] wave) { Kind = kind; Wave = wave; }
        public CancellationToken Token { get { return source.Token; } }
        public void Cancel() { source.Cancel(); }
        public bool Last { get { return Kind == SpeechRequestKind.Final; } }
        public bool TimedOut { get { var v = Error as VoiceException; return v != null && v.TimedOut; } }
        /// <summary>A clip that ran out of time used its whole budget. Other failures, and an empty early result, get one more try.</summary>
        public bool NeedsAnotherTry { get { return !Last && !TimedOut && string.IsNullOrEmpty(Text); } }
        public void Settle(string text, Exception error) { Text = text; Error = error; Settled = true; }
    }

    /// <summary>A failure with a message for the user.</summary>
    public sealed class VoiceException : Exception
    {
        public readonly bool TimedOut;
        public VoiceException(string message, bool timedOut = false, Exception inner = null) : base(message, inner) { TimedOut = timedOut; }
    }

    /// <summary>
    /// Push 20 ms blocks in. It calls back when speech starts, when a clip should be transcribed and when the request is over.
    /// Whoever transcribes must bring the result back with Settle on the same thread. Not thread-safe on purpose.
    /// </summary>
    public sealed class SpeechGate
    {
        public const int ShortPause = 13;        // 260 ms ends a whole local command
        public const int LongPause = 60;         // 1.2 s to think in the middle of a sentence
        public const int Onset = 4;
        public const int PreRoll = 14;
        public const int EarlyLead = 7;          // transcription may start this long before the short pause is over
        public const int EarlyMaxBlocks = 150;   // 3 s
        public const int EarlyAttempts = 2;
        public const int PartialEvery = 15;
        public const int PartialMinBlocks = 12;
        public const int MaxBlocks = 1500;       // 30 s

        readonly Action start;
        readonly Action<SpeechRequest> recognize;
        readonly Func<string, bool> complete;
        readonly Action<string> partial;
        readonly Action<byte[], SpeechRequest> submit;
        readonly Loudness loudness;
        List<byte[]> parts = new List<byte[]>();
        SpeechRequest pending, partialRequest;
        int loudRun, quiet, partialBlocks, attempts;
        /// <summary>The pause that ends a clip which is no whole command.</summary>
        public int EndPause = LongPause;
        /// <summary>Long speech is cut into clips at short pauses, and nothing of it is lost. For dictation.</summary>
        public bool Continuous;
        const int CutFrom = 900, CutPause = 9;   // 18 s, 180 ms
        bool active, rest;                       // rest: the clip was full, and somebody may still be talking

        /// <param name="submit">The clip and the request that already transcribes it, or null when a new one is needed.</param>
        /// <param name="complete">Whether these words are a whole local command. Asked once per transcript.</param>
        /// <param name="loudness">Adapts to the room. null: the fixed limit.</param>
        public SpeechGate(Action start, Action<SpeechRequest> recognize, Func<string, bool> complete, Action<string> partial, Action<byte[], SpeechRequest> submit, Loudness loudness = null)
        {
            this.start = start; this.recognize = recognize; this.complete = complete; this.partial = partial; this.submit = submit; this.loudness = loudness;
        }

        public bool Active { get { return active; } }
        public int Quiet { get { return quiet; } }

        public void Push(byte[] block)
        {
            if (block.Length != Pcm.BlockBytes) return;
            bool loud = loudness == null ? Pcm.IsLoud(block) : loudness.Hear(block, active || rest);
            // The rest of a sentence that was too long is not a command of its own.
            if (rest) { quiet = loud ? 0 : quiet + 1; if (quiet >= LongPause) Reset(); return; }
            parts.Add(block);
            if (!active)
            {
                if (parts.Count > PreRoll) parts.RemoveAt(0);
                loudRun = loud ? loudRun + 1 : 0;
                if (loudRun >= Onset) { active = true; partialBlocks = 0; start(); }
                return;
            }
            loudRun = loud ? loudRun + 1 : 0;
            // Ignore brief noises in the middle of a pause. Near the end there is no time to tell a noise from the
            // start of the next word, so give the speaker the full pause again.
            bool talking = loud && (quiet < ShortPause || loudRun >= Onset || quiet >= EndPause - Onset);
            if (talking) Discard(ref pending);
            else if (loud && pending != null) pending.Stale = true;
            if (!loud) Discard(ref partialRequest);
            if (talking && partialRequest == null && ++partialBlocks >= PartialEvery) { partialBlocks = 0; StartPartial(); }
            quiet = talking ? 0 : quiet + 1;
            // Limit repeated work on the local engine during longer dictation.
            if (quiet == ShortPause - EarlyLead && parts.Count <= EarlyMaxBlocks && attempts < EarlyAttempts) { attempts++; Hear(SpeechRequestKind.Early); }
            if ((!loud && quiet >= EndPause) || parts.Count >= MaxBlocks || (Continuous && !loud && parts.Count >= CutFrom && quiet >= CutPause)) End();
            else Decide();
        }

        /// <summary>Brings a result back. False when the gate no longer waits for this request.</summary>
        public bool Settle(SpeechRequest request, string text, Exception error)
        {
            if (request == partialRequest)
            {
                partialRequest = null; request.Settle(text, error);
                if (!string.IsNullOrEmpty(text)) partial(text);
                return true;
            }
            if (request != pending) return false;
            request.Settle(text, error);
            if (!request.Stale && !string.IsNullOrEmpty(text)) partial(text);
            Decide();
            return true;
        }

        public void Reset()
        {
            Discard(ref pending); Discard(ref partialRequest);
            parts = new List<byte[]>(); partialBlocks = attempts = loudRun = quiet = 0; active = rest = false;
        }

        static void Discard(ref SpeechRequest request) { var r = request; request = null; if (r != null) r.Cancel(); }

        void StartPartial()
        {
            if (parts.Count < PartialMinBlocks || parts.Count > EarlyMaxBlocks) return;
            partialRequest = new SpeechRequest(SpeechRequestKind.Partial, Pcm.Wave(parts));
            recognize(partialRequest);
        }
        void Hear(SpeechRequestKind kind)
        {
            Discard(ref pending);
            pending = new SpeechRequest(kind, Pcm.Wave(parts));
            recognize(pending);
        }

        // The shortest pause is over. A whole command ends the request. Anything else gives the speaker time to go on.
        void Decide()
        {
            if (!active || quiet < ShortPause || loudRun > 0) return;
            if (pending == null) { Hear(SpeechRequestKind.Final); return; }
            if (!pending.Settled || pending.Stale) return;
            if (!string.IsNullOrEmpty(pending.Text))
            {
                if (pending.Complete == null) pending.Complete = complete(pending.Text);
                if (pending.Complete == true) End();
            }
            else if (pending.Last || pending.TimedOut) End();
            else Hear(SpeechRequestKind.Final);
        }

        void End()
        {
            if (pending != null && pending.Stale) Discard(ref pending);
            var owned = pending; pending = null; // whoever takes the clip now owns the running request
            byte[] wave = Pcm.Wave(parts);
            bool full = parts.Count >= MaxBlocks && !Continuous;
            Reset(); rest = full;
            submit(wave, owned);
        }
    }

    /// <summary>Cleans what Whisper returns and rejects what it makes up when nobody speaks.</summary>
    public static class Transcript
    {
        static readonly Regex NotSpeech = new Regex(@"^(?:\[.*\]|\(.*\)|\*.*\*|[♪♫🎵🎶].*)$", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        static readonly Regex Thanks = new Regex(@"^(?:(?:beni|bizi|videoyu|videomu|videomuzu) )?(?:izlediginiz|dinlediginiz|seyrettiginiz|izledigin) icin (?:cok )?tesekkur(?:ler| ederim| ederiz)$", RegexOptions.CultureInvariant);
        static readonly HashSet<string> Phantoms = new HashSet<string>(new[] {
            "altyazi m k", "altyazi mk", "altyazilar m k", "sesli betimleme", "tesekkurler", "tesekkur ederim", "tesekkur ederiz", "cok tesekkurler",
            "abone ol", "abone olun", "abone olmayi unutma", "abone olmayi unutmayin", "kanala abone ol", "kanala abone olun", "kanalima abone ol", "kanalima abone olun",
            "kanalima abone olmayi unutmayin", "kanalimiza abone olun", "kanalimiza abone olmayi unutmayin", "lutfen abone olun", "begenmeyi ve abone olmayi unutmayin",
            "videoyu begenmeyi ve abone olmayi unutmayin", "videoyu begenmeyi unutmayin", "gorusmek uzere", "bir sonraki videoda gorusmek uzere", "sonraki videoda gorusmek uzere",
            "bir sonraki videoda gorusuruz", "you", "thank you", "thanks for watching", "thank you for watching", "please subscribe", "subscribe", "please subscribe to my channel", "please subscribe to the channel", "dont forget to subscribe", "like and subscribe", "please like and subscribe", "see you next time", "see you in the next video", "ill see you in the next video", "see you in the next one", "ill see you in the next one", "thank you for listening", "thanks for listening",
            "subtitles by the amara org community", "transcription by castingwords", "so", "oh", "uh", "um", "hmm", "mm", "mm hmm", "the", "and", "a" });
        static readonly HashSet<string> Stops = new HashSet<string>(new[] { "dur", "durdur", "stop", "stop listening", "stop it", "stop that", "stop now", "stop please", "please stop", "okay stop", "ok stop", "just stop", "stop everything", "stop talking", "be quiet", "shut up", "dinlemeyi birak", "dinlemeyi durdur" });

        /// <summary>Lower case without accents or punctuation, Turkish letters folded, for comparing only.</summary>
        public static string Fold(string text)
        {
            var b = new StringBuilder(text.Length);
            foreach (char c in text.Replace('İ', 'i').Replace('I', 'i').Replace('ı', 'i').ToLowerInvariant().Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark || c == '\'' || c == '’') continue;
                if (char.IsLetterOrDigit(c)) b.Append(c); else if (b.Length > 0 && b[b.Length - 1] != ' ') b.Append(' ');
            }
            return b.ToString().TrimEnd();
        }

        static readonly Regex StopAgain = new Regex("^(?:(?:dur ?)+|(?:stop ?)+)$", RegexOptions.CultureInvariant); // Whisper writes "Durdur" as "Dur dur"

        /// <summary>These words alone stop everything. Never matches part of a longer request.</summary>
        public static bool IsStop(string text) { if (Foreign.Only("stop", text)) return true; string f = Fold(text); return Stops.Contains(f) || StopAgain.IsMatch(f); }

        /// <summary>The words without the final full stop, or "" when they are not speech.</summary>
        public static string Clean(string text, string hint)
        {
            string line = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            string words = line.TrimEnd('.', '!', '?', '。', '！', '？', '，', '…', ' ');
            if (Fold(words).Length == 0 || NotSpeech.IsMatch(words) || NotSpeech.IsMatch(line) || IsPhantom(line) || IsEcho(words, hint)) return "";
            return words;
        }

        static bool IsPhantom(string line)
        {
            if (Known(Fold(line)) || Foreign.Is("phantom", line)) return true;
            bool any = false;
            foreach (string part in line.Split('.', '!', '?', ',', '…', '。', '！', '？', '，', '、'))
            {
                string f = Fold(part); if (f.Length == 0) continue;
                if (!Known(f)) return false;
                any = true;
            }
            return any;
        }
        static bool Known(string folded) { return Phantoms.Contains(folded) || Thanks.IsMatch(folded) || Foreign.Is("phantom", folded) || Foreign.Is("phantom-thanks", folded); }

        // One name from the hint can be a real command ("Kaydet"). The whole hint, its introduction, or three entries in a row cannot.
        static bool IsEcho(string words, string hint)
        {
            if (string.IsNullOrEmpty(hint)) return false;
            string said = Fold(words);
            if (said == Fold(hint)) return true;
            int colon = hint.IndexOfAny(new[] { ':', '：' });
            if (colon > 0 && said == Fold(hint.Substring(0, colon))) return true;
            var entries = new List<string>();
            foreach (string e in hint.Split(',', '.', ';', ':', '|', '\n', '，', '。', '；', '：', '、', '？', '?')) { string f = Fold(e); if (f.Length > 0) entries.Add(f); }
            for (int i = 0; i + 2 < entries.Count; i++)
            {
                string run = entries[i] + " " + entries[i + 1];
                for (int j = i + 2; j < entries.Count && run.Length < said.Length; j++) { run += " " + entries[j]; if (run == said) return true; }
            }
            return false;
        }
    }
}
