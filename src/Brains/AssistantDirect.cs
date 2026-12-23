// What a brain inside Süzül needs from the assistant beyond the calls that every brain uses. A Claude session has none of this: it ends its turn and nobody can stop it from thinking.
using System;
using System.Threading;

namespace Suzul
{
    public sealed partial class Assistant
    {
        volatile string only = "", onlyTitle = ""; bool unwell;

        /// <summary>name: only this brain is served from now on, because the user chose it. "": every Claude that connects, as ever.</summary>
        internal void Reserve(string name, string title)
        {
            // A Claude that waits right now leaves with the choice and not only when the new brain is ready: until then it would still get the words.
            lock (gate) { onlyTitle = title ?? ""; only = name ?? ""; if (only.Length == 0 || active == null || owner == only) return; active.Replaced = true; active = null; Lost(); Changed(); } Flush();
        }

        /// <summary>What a brain hears that the user did not choose; null: come in. It begins with the word that ends every Claude session quietly.</summary>
        internal string Shut(string brain)
        {
            string o = only; if (o.Length == 0 || brain == o) return null;
            return "REPLACED: in Süzül's settings the user chose " + onlyTitle + " as the brain, so Süzül does not use Claude now. Nothing is broken. Stop. If the user just asked you to connect, tell them in one sentence: Süzül now thinks with " + onlyTitle + "; to use Claude again, choose it in Süzül's settings on the page \"" + Settings.L("Süzül'ün beyni", "Süzül's brain") + "\".";
        }

        /// <summary>The brain is there but cannot answer (signed out, no key, offline): it is still asked, so that the user hears why, but it is not shown as connected.</summary>
        internal void Unwell(bool on) { lock (gate) { if (unwell == on) return; unwell = on; Changed(); } Flush(); }
        internal bool IsWell { get { lock (gate) return !unwell; } }
        /// <summary>What the green dot shows. Lock held.</summary>
        bool ShownAsConnected() { return !unwell && Connected(); }

        /// <summary>The command of this hand-over while the brain has it, null when it is over. The same command is the same object in every round. isDraft: the user has not given it yet.</summary>
        internal object HeldBy(int delivery, out string words, out bool isDraft)
        {
            lock (gate)
            {
                words = ""; isDraft = false; if (!Holds(delivery)) return null;
                words = holder.Added == null ? holder.Words : holder.Words + " " + holder.Added; isDraft = holder.IsDraft; return holder;
            }
        }
        bool Holds(int delivery) { return !closing && holder != null && holder.Delivery == delivery && holder.Stage == Stage.WithBrain; }

        /// <summary>Calls back once, at once, when the command is over before it was answered: the user stopped, said something new, or changed the draft. Dispose when the answer is there.</summary>
        internal IDisposable WhenOver(int delivery, Action then) { return new OverWatch(this, delivery, then); }

        sealed class OverWatch : IDisposable
        {
            readonly Assistant a; bool done;
            public OverWatch(Assistant a, int delivery, Action then)
            {
                this.a = a;
                new Thread(delegate()
                {
                    lock (a.gate) { while (!done && a.Holds(delivery)) Monitor.Wait(a.gate); if (done) return; }
                    then();
                }) { IsBackground = true, Name = "Suzul over" }.Start();
            }
            public void Dispose() { lock (a.gate) { done = true; Monitor.PulseAll(a.gate); } }
        }

        /// <summary>No answer will come: the command ends with this sentence. A draft ends without a word, the user never gave it. why is empty when only a draft was meant to end: if the user has given it meanwhile, it is asked for again.</summary>
        internal void GiveUp(string brain, int delivery, string why)
        {
            lock (gate) { if (owner != brain || !Holds(delivery)) return; if (why.Length == 0 && !holder.IsDraft) { holder.Rounds--; SetStage(holder, Stage.NeedsBrain); } else Finish(holder, StatusKind.Error, why, "STOPPED: no answer came.", why); Changed(); }
            Flush();
        }

        /// <summary>A question of the brain to the user takes its time; the command does not run out meanwhile.</summary>
        internal void StillThere(int delivery) { lock (gate) if (Holds(delivery)) holder.Since = Now; }
    }
}
