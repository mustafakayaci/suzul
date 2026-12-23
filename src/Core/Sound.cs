// The loudness of the computer and the player that is running, set to a state instead of turned over: "sound off" is right however it was before.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Windows.Foundation;
using Windows.Media.Control;

namespace Suzul
{
    /// <summary>Volume and mute of the default loudspeaker, through Windows' own Core Audio. Throws where there is no such device.</summary>
    public static class Sound
    {
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }

        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDeviceEnumerator
        {
            void EnumAudioEndpoints(int flow, int states, out IntPtr devices);
            void GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
        }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMMDevice { void Activate(ref Guid id, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object o); }

        // The order of the methods is the order in Windows; the unused ones keep the places.
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IAudioEndpointVolume
        {
            void RegisterControlChangeNotify(IntPtr n);
            void UnregisterControlChangeNotify(IntPtr n);
            void GetChannelCount(out uint count);
            void SetMasterVolumeLevel(float decibel, ref Guid context);
            void SetMasterVolumeLevelScalar(float level, ref Guid context);
            void GetMasterVolumeLevel(out float decibel);
            void GetMasterVolumeLevelScalar(out float level);
            void SetChannelVolumeLevel(uint channel, float decibel, ref Guid context);
            void SetChannelVolumeLevelScalar(uint channel, float level, ref Guid context);
            void GetChannelVolumeLevel(uint channel, out float decibel);
            void GetChannelVolumeLevelScalar(uint channel, out float level);
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        static T Use<T>(Func<IAudioEndpointVolume, T> work)
        {
            object all = null, volume = null; IMMDevice device = null;
            try
            {
                all = new DeviceEnumerator(); ((IMMDeviceEnumerator)all).GetDefaultAudioEndpoint(0, 1, out device);           // what plays sound, for music and films
                Guid id = typeof(IAudioEndpointVolume).GUID; device.Activate(ref id, 23, IntPtr.Zero, out volume);
                return work((IAudioEndpointVolume)volume);
            }
            finally { foreach (object o in new[] { volume, device, all }) if (o != null) Marshal.ReleaseComObject(o); }
        }

        /// <summary>Only looks: 0 to 100, and whether the sound is off.</summary>
        public static int Level(out bool muted)
        {
            bool off = false; float level = Use(delegate(IAudioEndpointVolume v) { float f; v.GetMasterVolumeLevelScalar(out f); v.GetMute(out off); return f; });
            muted = off; return (int)Math.Round(level * 100);
        }
        /// <summary>True when Windows says afterwards that it is so.</summary>
        public static bool Mute(bool off)
        {
            return Use(delegate(IAudioEndpointVolume v) { Guid none = Guid.Empty; bool now; v.SetMute(off, ref none); v.GetMute(out now); return now == off; });
        }
        /// <summary>Sound that was off comes back with the new level, as with the keys. 0 is silent by itself.</summary>
        public static bool Set(int percent)
        {
            return Use(delegate(IAudioEndpointVolume v)
            {
                Guid none = Guid.Empty; float want = Math.Max(0, Math.Min(100, percent)) / 100f, now; bool off = false; v.SetMasterVolumeLevelScalar(want, ref none);
                if (percent > 0) { v.SetMute(false, ref none); v.GetMute(out off); }
                v.GetMasterVolumeLevelScalar(out now); return !off && Math.Abs(now - want) < 0.06;       // some headphones have only ten or sixteen steps
            });
        }
    }

    public enum PlayerState { Playing, Paused, Idle, Unclear }
    /// <summary>Unknown: Windows does not say what plays. Unsure: asked for, not seen. Nothing: no player that could do it. Refused: the player does not take it.</summary>
    public enum PlayerResult { Unknown, Done, Unsure, Nothing, Refused }

    /// <summary>Music and films in any program that tells Windows about them: browsers, Spotify, the media player.</summary>
    public static class Players
    {
        /// <summary>Which players have to do something; "Unknown" with an empty list: only the key is left.</summary>
        public static PlayerResult Choose(bool play, IList<PlayerState> all, int current, List<int> act)
        {
            if (all.Count == 0) return PlayerResult.Nothing;
            if (!play)
            {
                for (int i = 0; i < all.Count; i++) if (all[i] == PlayerState.Playing) act.Add(i);
                return act.Count > 0 ? PlayerResult.Done : all.Contains(PlayerState.Unclear) ? PlayerResult.Unknown : PlayerResult.Nothing;
            }
            if (current < 0) current = Math.Max(0, all.IndexOf(PlayerState.Paused));
            if (all[current] == PlayerState.Unclear) return PlayerResult.Unknown;
            if (all[current] != PlayerState.Playing) act.Add(current);
            return PlayerResult.Done;
        }

        /// <summary>sending: called right before a player is told something; from then on the key would turn over what was just done.</summary>
        public static PlayerResult Set(bool play, Func<bool> cancelled, Action sending)
        {
            var sw = Stopwatch.StartNew(); int current; List<GlobalSystemMediaTransportControlsSession> all; if (!Read(out all, out current, cancelled)) return PlayerResult.Unknown;
            var act = new List<int>(); PlayerResult r;
            while (true)
            {
                act.Clear(); r = Choose(play, all.ConvertAll(State), current, act);
                if (r != PlayerResult.Unknown || sw.ElapsedMilliseconds > 1800 || (cancelled != null && cancelled())) break;
                Thread.Sleep(30);                                     // between two songs the state is unclear for a moment
            }
            if (act.Count == 0) return r;
            return Carry(play, act, delegate(int i) { return State(all[i]); }, delegate(int i) { return Wait(play ? all[i].TryPlayAsync() : all[i].TryPauseAsync(), 900, cancelled); }, delegate(int i) { return Wait(all[i].TryTogglePlayPauseAsync(), 900, cancelled); }, cancelled, sending);
        }

        /// <summary>Tells the players one after the other. ask and turn answer false when the player refuses, null when it does not answer.</summary>
        internal static PlayerResult Carry(bool play, List<int> act, Func<int, PlayerState> state, Func<int, bool?> ask, Func<int, bool?> turn, Func<bool> cancelled, Action sending)
        {
            PlayerResult r = PlayerResult.Done; sending();
            foreach (int i in act)
            {
                if (cancelled != null && cancelled()) return PlayerResult.Unsure;
                if (ask(i) == false)
                {
                    // Some know only one button for both. It is pressed only when the state is certainly the wrong one: a player that has stopped must not start again.
                    PlayerState now = state(i); if ((play ? now == PlayerState.Paused || now == PlayerState.Idle : now == PlayerState.Playing) && turn(i) == false) { r = PlayerResult.Refused; continue; }      // the others still have to be told
                }
                var seen = Stopwatch.StartNew(); while ((state(i) == PlayerState.Playing) != play) { if (seen.ElapsedMilliseconds > 700 || (cancelled != null && cancelled())) { if (r == PlayerResult.Done) r = PlayerResult.Unsure; break; } Thread.Sleep(15); }
            }
            return r;
        }

        /// <summary>Only looks: the state of every player that Windows knows.</summary>
        public static List<PlayerState> States() { List<GlobalSystemMediaTransportControlsSession> all; int current; return Read(out all, out current, null) ? all.ConvertAll(State) : null; }

        static bool Read(out List<GlobalSystemMediaTransportControlsSession> all, out int current, Func<bool> cancelled)
        {
            all = new List<GlobalSystemMediaTransportControlsSession>(); current = -1;
            IAsyncOperation<GlobalSystemMediaTransportControlsSessionManager> o = GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); if (!Finished(o, 1500, cancelled)) return false;
            GlobalSystemMediaTransportControlsSessionManager m = o.GetResults(); if (m == null) return false;
            GlobalSystemMediaTransportControlsSession now = m.GetCurrentSession(); foreach (GlobalSystemMediaTransportControlsSession s in m.GetSessions()) all.Add(s);
            if (now == null) return true;
            current = all.FindIndex(delegate(GlobalSystemMediaTransportControlsSession s) { return ReferenceEquals(s, now); });
            if (current < 0) current = all.FindIndex(delegate(GlobalSystemMediaTransportControlsSession s) { return s.SourceAppUserModelId == now.SourceAppUserModelId && State(s) == State(now); });
            return true;
        }
        static PlayerState State(GlobalSystemMediaTransportControlsSession s)
        {
            GlobalSystemMediaTransportControlsSessionPlaybackInfo i = s.GetPlaybackInfo(); if (i == null) return PlayerState.Unclear;
            switch (i.PlaybackStatus)
            {
                case GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing: return PlayerState.Playing;
                case GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused: return PlayerState.Paused;
                case GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped: case GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed: return PlayerState.Idle;
                default: return PlayerState.Unclear;
            }
        }
        static bool Finished<T>(IAsyncOperation<T> o, int ms, Func<bool> cancelled)
        {
            var sw = Stopwatch.StartNew();
            while (o.Status == AsyncStatus.Started) { if (sw.ElapsedMilliseconds > ms || (cancelled != null && cancelled())) return false; Thread.Sleep(2); }
            return o.Status == AsyncStatus.Completed;
        }
        /// <summary>null: no answer in time, so it may still happen.</summary>
        static bool? Wait(IAsyncOperation<bool> o, int ms, Func<bool> cancelled) { return Finished(o, ms, cancelled) ? o.GetResults() : o.Status == AsyncStatus.Started ? (bool?)null : false; }
    }
}
