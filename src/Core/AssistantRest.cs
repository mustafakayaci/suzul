// A resting brain. It costs nothing: one small program on this PC waits, Claude itself has ended its turn. A command ends that program,
// which wakes Claude, and Claude then fetches the command. The command is not handed to the program, so nothing is lost when Claude does not wake.
using System.Collections.Generic;
using System.Threading;

namespace Suzul
{
    public sealed partial class Assistant
    {
        internal int WakeMs = 45000;                 // a brain that was woken is expected within this time
        internal int WakeSayMs = 2000;               // after this the user is told why it takes longer
        internal int RestDueMs = 300000;             // so long without a command: waiting on would only cost the user's membership
        public const string Woke = "WAKE: the user gave a command. Fetch it at once with: CLI wake";

        long waking = -1, lastUse;                   // waking: when the resting brain was called, -1 when nobody is on the way
        bool wakeSaid;
        readonly Dictionary<string, long> outdone = new Dictionary<string, long>(); const int OutdoneMs = 60000;      // brains whose rest ended because another one connected, and when. They come to ask within seconds

        /// <summary>The connected brain sleeps until the next command.</summary>
        internal bool Resting { get { lock (gate) return active != null && active.Rests; } }
        /// <summary>Nothing was asked for some time; the brain is told to rest instead of asking again and again.</summary>
        internal bool RestDue { get { lock (gate) return current == null && draft == null && Now - lastUse >= RestDueMs; } }

        /// <summary>Blocks without end until there is something for the brain. Throws OperationCanceledException when the caller is gone.</summary>
        internal BrainAnswer RestFor(string brain, CancellationToken cancel)
        {
            string shut; var call = new Call { Rests = true };
            lock (gate)
            {
                cancel.ThrowIfCancellationRequested(); if ((shut = Shut(brain)) != null) return new BrainAnswer { Text = shut };
                Register(call); if (brain.Length > 0) owner = brain; outdone.Remove(brain);
                foreach (Command c in new[] { current, draft }) if (c != null && c.Stage == Stage.WithBrain) SetStage(c, Stage.NeedsBrain);      // as in WaitFor: it rests, so it has lost that one
                Changed();
            }
            Flush(); BrainAnswer answer = null; bool gone = false;
            using (cancel.Register(delegate { lock (gate) Monitor.PulseAll(gate); }))
                lock (gate)
                    while (answer == null && !gone)
                    {
                        Command c = current ?? draft;
                        if (closing) answer = new BrainAnswer { Text = Closed };
                        else if (call.Replaced) { if (brain.Length == 0 || owner != brain) outdone[brain] = Now;      // a second rest of the same Claude is no other brain, and its wake has to be heard
                            answer = new BrainAnswer { Text = Replaced }; }
                        else if (cancel.IsCancellationRequested) { Leave(call, LostGraceMs); gone = true; }
                        else if (c != null && c.Stage == Stage.NeedsBrain)
                        {
                            active = null; waking = lastUse = Now; wakeSaid = false; brainUntil = Now + WakeMs; Changed();
                            answer = new BrainAnswer { Text = Woke, Delivery = -1 };
                        }
                        else Monitor.Wait(gate);
                    }
            Flush();
            if (gone) throw new System.OperationCanceledException(cancel);
            return DevLog.Sent(answer);
        }

        /// <summary>The first call of a woken brain. When another one took its place meanwhile it has to stop, and must not push the new one out.</summary>
        internal BrainAnswer WakeFor(string brain, int maxMs, CancellationToken cancel)
        {
            string shut = Shut(brain); if (shut != null) return new BrainAnswer { Text = shut };
            lock (gate) { if (closing) return new BrainAnswer { Text = Closed }; if (brain.Length > 0 && owner.Length > 0 && owner != brain) return new BrainAnswer { Text = Replaced }; long when; if (outdone.TryGetValue(brain, out when)) { outdone.Remove(brain); if (Now - when < OutdoneMs) return new BrainAnswer { Text = Replaced }; } lastUse = Now; }
            return WaitFor(brain, maxMs, cancel);
        }

        /// <summary>The user is connecting Claude right now, which takes a while: an open command waits for it longer than usual.</summary>
        public void ExpectBrain() { lock (gate) if (current != null && current.Stage == Stage.NeedsBrain) { current.Since = Now + NoBrainMs; Monitor.PulseAll(gate); } }

        /// <summary>The program that should wake Claude was gone already. Lock held.</summary>
        void WakeFailed() { if (active != null) return; waking = -1; wakeSaid = false; brainUntil = Now + LostGraceMs; Changed(); }

        /// <summary>Tells the user when waking takes long, and forgets a brain that did not wake. Lock held.</summary>
        void CheckWaking()
        {
            if (waking < 0) return;
            if (active == null && Now >= brainUntil) { waking = -1; wakeSaid = false; }
            else if (WakeNews() <= Now) { wakeSaid = true; ShowThinking(); }
        }
        /// <summary>When the user has to be told; far away when not at all. Lock held.</summary>
        long WakeNews() { return waking < 0 || wakeSaid || current == null || current.Stage != Stage.NeedsBrain ? long.MaxValue : current.Since + WakeSayMs; }

        /// <summary>Claude has the command now. Lock held.</summary>
        void Awake() { lastUse = Now; waking = -1; if (!wakeSaid) return; wakeSaid = false; if (current != null) ShowThinking(); }
    }
}
