// Sound on a Mac: how loud it is, players, reading aloud and the microphone.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace Suzul
{
    public static class Sound
    {
        /// <summary>0 to 100.</summary>
        public static int Level(out bool off) { float v = Mac.Volume(out off); if (v < 0) throw new InvalidCastException("This output does not tell how loud it is."); return (int)Math.Round(v * 100); }
        public static bool Mute(bool on) { if (!Mac.Mute(on)) return false; bool off; Mac.Volume(out off); return off == on; }
        public static bool Set(int percent) { if (!Mac.SetVolume(percent / 100f)) return false; if (percent > 0) Mac.Mute(false); bool off; float now = Mac.Volume(out off); return now >= 0 && Math.Abs(now - percent / 100f) < 0.06; }
    }

    /// <summary>macOS tells no program what another one plays. Music and Spotify can be asked by name; for the rest only the key is left.</summary>
    public static class Players
    {
        static readonly string[] scripted = { "Spotify", "Music" };
        static bool Runs(string name) { return Process.GetProcessesByName(name).Length > 0; }
        static string Tell(string player, string what)
        {
            using (var p = Process.Start(new ProcessStartInfo("/usr/bin/osascript") { ArgumentList = { "-e", "tell application \"" + player + "\" to " + what }, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })) { string s = p.StandardOutput.ReadToEnd(); if (!p.WaitForExit(3000)) { p.Kill(); return null; } return p.ExitCode == 0 ? s.Trim() : null; }
        }
        public static PlayerResult Set(bool play)
        {
            foreach (string name in scripted.Where(Runs)) { string now = Tell(name, "player state as string"); if (now == null) continue; if (!play && now != "playing") continue; if (now == "playing" == play) return PlayerResult.Done; Tell(name, play ? "play" : "pause"); Thread.Sleep(250); return Tell(name, "player state as string") == "playing" == play ? PlayerResult.Done : PlayerResult.Unsure; } return PlayerResult.Unknown;
        }
    }

    public sealed class Speaker : ISpeaker, IDisposable
    {
        const int EchoMs = 300; static long quietSince = -EchoMs; static volatile bool expected;
        public static bool Speaking { get { if (Mac.Speaking()) { expected = false; Volatile.Write(ref quietSince, Environment.TickCount64); return true; } return expected || Environment.TickCount64 - Volatile.Read(ref quietSince) < EchoMs; } }
        public static void Silence() { expected = false; Mac.sz_quiet(); }
        public event Action<string> Failed; string mute = ""; bool closed;
        public void Say(string text)
        {
            if (closed) return; if (string.IsNullOrWhiteSpace(text)) { Silence(); return; } string region = Settings.Culture.Name; if (region == mute) return; string no = WindowsParts.NoVoice; if (no != null) { mute = region; var f = Failed; if (f != null) f(no); return; } mute = "";
            expected = true; ThreadPool.QueueUserWorkItem(delegate { try { Mac.Say(text, region); Thread.Sleep(400); } catch (Exception e) { ErrorLog.Write("speaker", e); } finally { expected = false; } });
        }
        public void Stop() { Silence(); }
        public void Dispose() { closed = true; Silence(); }
    }

    public sealed class Microphone : IBlockSource
    {
        public event Action<byte[]> Block; public event Action<string> Lost; int state;       // 1 open, 2 closed
        static string Refused { get { return Settings.L("Mikrofona izin verilmemiş. Sistem Ayarları > Gizlilik ve Güvenlik > Mikrofon sayfasında Süzül'ü aç.", "The microphone is not allowed. Switch Süzül on in System Settings > Privacy & Security > Microphone."); } }
        public void Open()
        {
            if (Interlocked.CompareExchange(ref state, 1, 0) != 0) throw new InvalidOperationException("A microphone object is opened once."); int may = Mac.sz_may_hear(); if (may == 0 || may < 0 && !Mac.AskHear()) throw new VoiceException(Refused);
            string why = Mac.Listen(delegate(byte[] b) { if (Volatile.Read(ref state) != 1) return; if (b == null) { ThreadPool.QueueUserWorkItem(delegate { Gone(); }); return; } var f = Block; if (f != null) f(b); });
            if (why != null) { state = 2; throw new VoiceException(why == "no microphone" ? Settings.L("Mikrofon bulunamadı. Bir mikrofon tak ve yeniden dene.", "No microphone was found. Connect one and try again.") : Settings.L("Mikrofon açılamadı: ", "The microphone could not be opened: ") + why); }
        }
        void Gone() { if (Interlocked.Exchange(ref state, 2) != 1) return; Mac.sz_deaf(); var l = Lost; if (l != null) l(Settings.L("Mikrofonun bağlantısı kesildi. Mikrofonu kontrol et ve yeniden dene.", "The microphone stopped. Check it and try again.")); }
        public void Close() { if (Interlocked.Exchange(ref state, 2) == 1) Mac.sz_deaf(); }
    }
}
