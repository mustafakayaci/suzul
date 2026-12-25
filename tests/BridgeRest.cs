using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Suzul
{
    /// <summary>A brain that rests: it is woken by a command, survives a restart of Süzül, and is never shown as connected when it is gone. A part of BridgeTests.</summary>
    public static partial class BridgeTests
    {
        static Task<string> Rest(Rig r, string name = "", CancellationToken stop = default(CancellationToken)) { return Task.Factory.StartNew(() => { try { return r.A.RestFor(name, stop).Text; } catch (OperationCanceledException) { return "gone"; } }, TaskCreationOptions.LongRunning); }
        static bool Resting(Rig r) { return Until(() => r.A.Resting); }
        static bool Told(Rig r, string words) { lock (r.Shell.All) return r.Shell.All.Any(x => x.Value.StartsWith(words)); }

        static void Resting(Check c)
        {
            using (var r = new Rig())
            {
                r.A.WakeSayMs = 80; var w = Rest(r); c.That(Resting(r) && r.A.BrainConnected, "a resting brain is connected"); Thread.Sleep(30); c.That(!w.IsCompleted, "and waits without end");
                r.A.Submit("raporu bul", InputSource.Typed); c.Equal(Assistant.Woke, Get(w), "a command wakes it"); c.That(r.A.BrainConnected && !r.A.Resting, "on its way it is still connected"); c.That(!Told(r, "Claude uyanıyor"), "a quick one is not worth a word");
                c.That(Until(() => Told(r, "Claude uyanıyor"), 1000), "a slow one is"); var k = Task.Factory.StartNew(() => r.A.WakeFor("", 5000, CancellationToken.None).Text); c.That(Get(k).StartsWith("COMMAND: raporu bul\nWINDOW"), "it fetches the command"); c.That(r.Shell.Last.Key == StatusKind.Thinking && r.Shell.Last.Value.StartsWith("Claude düşünüyor"), "then it thinks: " + r.Shell.Last.Value);
                Get(r.Plan("click: A", 10)); c.That(r.Finals(1) && r.Shell.Last.Key == StatusKind.Done, "and the command is done"); w = Rest(r); Resting(r); r.A.Submit("ikinci iş", InputSource.Typed); Get(w); r.A.Stop(""); c.Equal("NO COMMAND YET", r.A.WakeFor("", 20, CancellationToken.None).Text, "a command that was stopped while it woke is not done"); c.That(!r.A.BrainConnected || !Told(r, "Claude bağlı değil"), "without a false alarm");
                r.A.Submit("arada gelen", InputSource.Typed); c.Equal(Assistant.Woke, Get(Rest(r)), "a command between the last wait and the rest wakes at once"); r.A.Stop("");
            }
            using (var r = new Rig())
            {
                r.A.WakeMs = 60; r.A.NoBrainMs = 200; var w = Rest(r); Resting(r); r.A.Submit("uyanmayan", InputSource.Typed); Get(w); c.That(Until(() => !r.A.BrainConnected, 1000), "one that does not wake is not connected"); c.That(r.Finals(1) && r.Shell.Last.Key == StatusKind.Error && r.Shell.Last.Value.Contains("bağlı değil"), "and the user hears it: " + r.Shell.Last.Value);
                r.A.NoBrainMs = 60000; r.A.Submit("geç uyanan", InputSource.Typed); Thread.Sleep(20); c.That(r.A.WakeFor("", 3000, CancellationToken.None).Text.StartsWith("COMMAND: geç uyanan"), "late is better than never"); r.A.Stop("");
                r.A.NoBrainMs = 600; r.A.GraceMs = 1; Thread.Sleep(20); r.A.Submit("bağla dedi", InputSource.Typed); Thread.Sleep(40); r.A.ExpectBrain(); Thread.Sleep(800); c.That(r.A.Busy, "a command waits longer while the user connects Claude"); r.A.Stop("");
            }
            using (var r = new Rig())
            {
                var one = Rest(r, "one"); Resting(r); var two = Task.Factory.StartNew(() => r.A.WaitFor("two", 5000, CancellationToken.None).Text, TaskCreationOptions.LongRunning); c.Equal(Assistant.Replaced, Get(one), "another brain ends the rest");
                c.Equal(Assistant.Replaced, r.A.WakeFor("one", 5000, CancellationToken.None).Text, "the woken one hears that it is out"); c.That(!two.IsCompleted, "and does not push the new one away"); r.A.Submit("kime gider", InputSource.Typed); c.That(Get(two).StartsWith("COMMAND: kime gider"), "which gets the command"); r.A.Stop("");
                one = Rest(r, "one"); Resting(r); r.A.Submit("ikisine birden", InputSource.Typed); Get(one); two = Task.Factory.StartNew(() => r.A.WaitFor("two", 5000, CancellationToken.None).Text, TaskCreationOptions.LongRunning); c.That(Get(two).StartsWith("COMMAND: ikisine birden"), "a new brain comes while the old one wakes up, and takes the command"); c.Equal(Assistant.Replaced, r.A.WakeFor("one", 50, CancellationToken.None).Text, "the old one does not take it back"); r.A.RunFor("two", "click: A", 10, CancellationToken.None); c.That(Until(() => r.Shell.Last.Key == StatusKind.Done, 3000), "and the plan of the new one is run: " + r.Shell.Last.Value);
                one = Rest(r, "one"); Resting(r); two = Rest(r, "one"); c.Equal(Assistant.Replaced, Get(one), "a second rest of the same Claude ends the first"); r.A.Submit("hemen ardından", InputSource.Typed); c.Equal(Assistant.Woke, Get(two), "and is woken"); c.That(r.A.WakeFor("one", 3000, CancellationToken.None).Text.StartsWith("COMMAND: hemen ardından"), "and gets the command"); r.A.Stop("");
                one = Rest(r, "one"); Resting(r); two = Rest(r, "two"); c.Equal(Assistant.Replaced, Get(one), "two resting brains: the newer one stays"); r.A.Submit("yine", InputSource.Typed); c.Equal(Assistant.Woke, Get(two), "and is woken"); r.A.Stop("");
                var stop = new CancellationTokenSource(); r.A.LostGraceMs = 30; one = Rest(r, "one", stop.Token); Resting(r); stop.Cancel(); c.Equal("gone", Get(one), "its program ended"); c.That(Until(() => !r.A.BrainConnected, 1000), "so it is not connected");
                one = Rest(r, "one"); Resting(r); r.A.Submit("kapıda kalan", InputSource.Typed); Get(one); r.A.GiveBack(-1); c.That(Until(() => !r.A.BrainConnected, 1000), "nor when it was gone at the moment of waking"); c.That(r.A.Busy, "the command still waits for a brain"); r.A.Stop("");
                one = Rest(r, "one"); Resting(r); r.A.Dispose(); c.Equal(Assistant.Closed, Get(one), "closing ends the rest");
            }
            using (var r = new Rig())
            {
                r.A.DraftGapMs = 0; bool free = Settings.Current.HandsFree; Settings.Current.HandsFree = true; var w = Rest(r); Resting(r); r.A.Draft("odada konuşulan bir şey", InputSource.Voice); Thread.Sleep(80); c.That(!w.IsCompleted, "talk in the room wakes nobody"); Settings.Current.HandsFree = free;
                r.A.Draft("raporu maile ekle", InputSource.Typed); c.Equal(Assistant.Woke, Get(w), "words that the user types wake it early"); c.That(r.A.WakeFor("", 3000, CancellationToken.None).Text.StartsWith("COMMAND: raporu maile ekle"), "it prepares them"); r.A.Submit("raporu maile ekle", InputSource.Typed); Get(r.Plan("click: A", 10)); c.That(r.Finals(1), "and is ready");
            }
            RestingProcess(c);
        }

        /// <summary>With the real suzul-cli.exe, as Claude Code starts it.</summary>
        static void RestingProcess(Check c)
        {
            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, CliName), key = Path.Combine(Settings.Home, "bridge.json");
            using (var none = new Child(exe, "rest 1")) { c.That(none.Text().StartsWith("CLOSED: ") && none.P.ExitCode == 3, "a Süzül that does not come back ends the rest"); }
            var first = new Rig(); var bridge = new Bridge(first.A, null); bridge.Start(); Child rest = null; Rig second = null; Bridge other = null;
            try
            {
                first.A.RestDueMs = 0; using (var w = new Child(exe, "wait 1")) c.Equal("NO COMMAND YET, rest now", w.Text(), "after a quiet time Claude is told to rest"); first.A.RestDueMs = 300000; first.A.Submit("saat kaç", InputSource.Typed);
                using (var w = new Child(exe, "wait 1")) c.Equal("NO COMMAND YET, run wait again", w.Text(), "before that to wait on");
                int right = 0; var clock = Stopwatch.StartNew(); long worst = 0;
                string fault = ""; for (int i = 0; i < 20 && fault == ""; i++)
                {
                    using (var s = new Child(exe, "rest")) { if (!Resting(first)) { fault = "not resting: " + s.Text(100); break; } string words = "hızlı komut " + i; long at = clock.ElapsedMilliseconds; first.A.Submit(words, InputSource.Typed); string t = s.Text(); worst = Math.Max(worst, clock.ElapsedMilliseconds - at); if (t != Assistant.Woke || s.P.ExitCode != 0) { fault = "rest said " + t; break; } using (var w = new Child(exe, "wake 20")) { t = w.Text(); if (!t.StartsWith("COMMAND: " + words + "\n")) { fault = "wake said " + t; break; } } first.A.RunFor("test", "click: " + i, 1, CancellationToken.None); right++; }
                }
                c.Equal(20, right, "twenty quick rounds of rest and wake, none lost " + fault); c.That(worst < 3000, "the program ends at once: " + worst + " ms");

                using (var s = new Child(exe, "rest")) { Resting(first); Thread.Sleep(1200); s.P.Refresh(); double used = s.P.TotalProcessorTime.TotalMilliseconds; Thread.Sleep(2000); s.P.Refresh(); used = s.P.TotalProcessorTime.TotalMilliseconds - used; c.That(used < 20, "resting costs no time of the processor: " + used + " ms in 2 s"); clock.Restart(); s.P.Kill(); c.That(Until(() => !first.A.BrainConnected, 6000), "a killed program is noticed within seconds: " + clock.ElapsedMilliseconds + " ms"); }
                // The shell of Claude is ended, its child is not: on Windows it would live on.
#if MAC
                bool windows = OperatingSystem.IsWindows(); using (var s = new Child(windows ? Environment.GetEnvironmentVariable("ComSpec") : "/bin/sh", windows ? "/c \"\"" + exe + "\" rest\"" : "-c \"'" + exe + "' rest; true\""))
#else
                using (var s = new Child(Environment.GetEnvironmentVariable("ComSpec"), "/c \"\"" + exe + "\" rest\""))
#endif
                { c.That(Resting(first), "started through a shell"); s.P.Kill(); c.That(Until(() => !first.A.BrainConnected, 6000), "without the shell that started it, it ends by itself"); }

                rest = new Child(exe, "rest 30"); Resting(first); first.Dispose(); bridge.Dispose(); Thread.Sleep(1500); c.That(!rest.P.HasExited, "it outlives a Süzül that closes"); second = new Rig(); other = new Bridge(second.A, null); other.Start();
                c.That(Until(() => second.A.Resting && second.A.BrainConnected, 6000), "and finds the new one by itself"); second.A.Submit("güncellemeden sonra", InputSource.Typed); c.Equal(Assistant.Woke, rest.Text(), "whose command wakes Claude"); using (var w = new Child(exe, "wake 20")) c.That(w.Text().StartsWith("COMMAND: güncellemeden sonra\n"), "and is not lost"); second.A.Stop("");
                using (var s = new Child(exe, "rest")) { Resting(second); second.A.Submit("bekleyen", InputSource.Typed); s.Text(); second.A.WaitFor("new", 1000, CancellationToken.None); second.A.Stop(""); }
                using (var a = new Child(exe, "rest")) { Resting(second); var b = Task.Factory.StartNew(() => second.A.WaitFor("new", 4000, CancellationToken.None).Text, TaskCreationOptions.LongRunning); c.That(a.Text().StartsWith("REPLACED"), "two brains: the first program ends"); using (var w = new Child(exe, "wake 5")) c.That(w.Text().StartsWith("REPLACED"), "and its Claude stops"); second.A.Submit("yenisine", InputSource.Typed); c.That(Get(b).StartsWith("COMMAND: yenisine"), "the second goes on"); }
            }
            finally { if (rest != null) rest.Dispose(); first.Dispose(); bridge.Dispose(); if (other != null) { second.Dispose(); other.Dispose(); } }
        }
    }
}
