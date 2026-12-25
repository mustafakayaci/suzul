using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Suzul
{
    /// <summary>What the user was promised about the brains inside Süzül: who gets the words, what may cost money, and what is reported. A part of DirectBrainTests, whose pretend pieces it uses.</summary>
    public static partial class DirectBrainTests
    {
        static void Promises(Check c) { OldTalk(c); ShutAtOnce(c); OldYes(c); SecondTries(c); Days(c); Reported(c); LongNonsense(c); OtherAccount(c); Held(c); }

        /// <summary>The user changes the service in the very moment an answer arrives.</summary>
        static void OldTalk(Check c)
        {
            using (var r = new Rig().Go())
            {
                Until(() => r.B.Models != null); var gemini = new Pretend { Name = "gemini" }; BrainChoice.Agree("gemini"); r.M.Add("click: Eski"); gemini.Add("click: G", "click: H"); bool once = false;
                r.B.Timed = delegate { if (once) return; once = true; r.B.Make = delegate { return gemini; }; BrainChoice.Service = "gemini"; r.B.Apply(); };
                r.Say("eski sır"); r.Say("yeni iş"); c.That(gemini.Asked == 2 && !gemini.Last.Turns.Any(t => t.Text.Contains("click: Eski")), "the plan of the old service is not told to the new one: " + All(gemini.Last));
            }
        }

        /// <summary>A Claude session that waits while the user chooses another brain gets no word from then on, not even before the new one is ready.</summary>
        static void ShutAtOnce(Check c)
        {
            using (var r = new Rig("claude"))
            {
                Task<string> w = Task.Factory.StartNew(() => r.A.WaitFor("claude-1", 3000, CancellationToken.None).Text, TaskCreationOptions.LongRunning); Until(() => r.A.BrainConnected); r.A.Reserve("suzul-local-1", "ChatGPT"); r.A.Submit("gizli bir iş", InputSource.Typed);
                c.That(w.Wait(4000) && w.Result.StartsWith("REPLACED") && !w.Result.Contains("COMMAND: gizli"), "a waiting Claude is sent away with the choice: " + w.Result.Split('\n')[0]); r.A.Stop("");
            }
        }

        /// <summary>A yes belongs to the address it was given for, also when the address in the settings has changed since.</summary>
        static void OldYes(Check c)
        {
            using (var r = new Rig("local"))
                try { BrainChoice.Address = "https://baskasi.example"; r.B.Apply(); Until(() => r.A.Resting); c.Equal(0, r.M.Lists, "nobody is asked at an address without a yes"); BrainChoice.Address = ""; r.B.Refresh(); Thread.Sleep(80); c.Equal(0, r.M.Lists, "the yes for this PC does not count for it"); }
                finally { BrainChoice.Address = ""; }
        }

        static void SecondTries(Check c)
        {
            string f = Path.Combine(Settings.Home, "brain-count.txt"); if (File.Exists(f)) File.Delete(f); Secrets.Set("openai-key", "sk-proj-pretend-0123456789abcdef");
            try
            {
                using (var r = new Rig("chatgpt"))
                {
                    r.M.IsReady = false; r.B.Apply(); c.That(Until(() => r.A.Resting) && !r.A.BrainConnected && !r.B.Well, "chosen but not signed in is not connected, for nobody who asks"); r.M.IsReady = true; r.B.Refresh(); c.That(Until(() => r.A.BrainConnected), "signed in: connected");
                }
                using (var s = new Server()) using (var r = new Rig("openai"))
                {
                    r.B.Make = delegate { return new OpenAi { Root = s.Root }; }; r.B.Apply(); Until(() => r.B.Models != null); Func<int> sent = delegate { lock (s.Next) return s.Bodies.Count(b => b.Contains("COMMAND")); };
                    s.Add("503", "click: A"); c.That(r.Say("bir").StartsWith("Done") && sent() == 2, "a busy service is asked once more"); c.Equal(2, r.B.Count.Paid, "and both requests count");
                    BrainChoice.DailyLimit = 3; s.Add("503", "click: B"); string end = r.Say("iki"); c.That(sent() == 3 && r.B.Count.Paid == 3 && end.StartsWith("Error"), "the limit holds for the second try as well: " + sent() + " sent, " + end);
                }
                var n = new BrainCount(); int got = 0; Parallel.For(0, 40, i => { if (n.Take("openai", 10)) Interlocked.Increment(ref got); }); c.Equal(7, got, "many at once never pass the limit"); c.That(n.Take("local", 1) && n.Take("chatgpt", 1), "what costs nothing has none");
                got = 0; for (int i = 0; i < 5; i++) if (n.Take(BrainNames.Elsewhere, 12)) got++; c.Equal(2, got, "a server outside the PC shares the limit of the paid services"); c.That(n.Take(BrainNames.Local, 12), "a model on this PC still has none");
            }
            finally { Secrets.Delete("openai-key"); BrainChoice.DailyLimit = 200; if (File.Exists(f)) File.Delete(f); }
        }

        static void Days(Check c)
        {
            string f = Path.Combine(Settings.Home, "brain-count.txt"); DateTime now = new DateTime(2026, 5, 2, 0, 5, 0); var n = new BrainCount { Clock = () => now }; n.Add("openai"); n.Add("openai");
            now = now.AddMinutes(-10); c.Equal(2, n.Paid, "a clock that is set back gives nothing for free"); c.Equal(2, new BrainCount { Clock = () => now }.Paid, "nor does a new start then"); n.Add("openai"); now = now.AddMinutes(20); c.Equal(0, n.Paid, "the next day begins at zero"); File.Delete(f);
        }

        static void Reported(Check c)
        {
            Secrets.Set("openai-key", "sk-proj-pretend-0123456789abcdef"); string log = Path.Combine(Settings.Home, "errors.log");
            try
            {
                using (var s = new Server()) using (var r = new Rig("openai"))
                {
                    r.B.Make = delegate { return new OpenAi { Root = s.Root }; }; r.B.Apply(); Until(() => r.B.Models != null); s.Add("418"); string end = r.Say("çay"); string l = File.Exists(log) ? File.ReadAllText(log) : "";
                    c.That(end.Contains("hata kaydında") && l.Contains("Status 418") && l.Contains("odd_code"), "the details that are promised are in the error log: " + end); c.That(!l.Contains("pretend") && !l.Contains("SECRET WORDS"), "without the key and without the words of the server");
                }
            }
            finally { Secrets.Delete("openai-key"); }
        }

        /// <summary>A virus scanner looks into the file just when it is written again.</summary>
        static void Held(Check c)
        {
            Secrets.Set("held-key", "eski"); string file = Path.Combine(Settings.Home, "secrets", "held-key.bin"), f = Path.Combine(Settings.Home, "brain-count.txt"); if (File.Exists(f)) File.Delete(f); var n = new BrainCount(); n.Add("openai");
            foreach (string path in new[] { file, f })
            {
                var open = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None); var t = new Timer(delegate { open.Dispose(); }, null, 100, Timeout.Infinite); if (path == file) Secrets.Set("held-key", "yeni"); else n.Add("openai"); t.Dispose(); open.Dispose();
            }
            c.Equal("yeni", Secrets.Get("held-key"), "a key is kept although another program held the file for a moment"); c.Equal(2, new BrainCount().Of("openai"), "and so is the count"); Secrets.Delete("held-key"); File.Delete(f);
        }

#if !MAC
        /// <summary>Whoever signed out can come back with another account; the button alone would insist on the old one.</summary>
        static void OtherAccount(Check c)
        {
            Exception bad = null; var t = new Thread(delegate()
            {
                BrainDesk real = SettingsWindow.Desk; DirectBrain before = SettingsWindow.Direct;
                try
                {
                    using (var r = new Rig())
                    {
                        FindUi(); r.M.IsReady = false; r.B.Apply(); Until(() => r.A.Resting); var d = new Desk(); var asked = new List<bool>(); BrainDesk desk = d.Make(); desk.SignIn = delegate(Action<string> tell, CancellationToken stop, bool another) { lock (asked) asked.Add(another); }; SettingsWindow.Desk = desk; SettingsWindow.Direct = r.B;
                        var w = new SettingsWindow(new SettingsOptions()); w.Go("claude"); c.That(!w.Controls().Any(x => NameOf(x) == "Ekle"), "nothing to add before the first sign-in"); d.People.Add(new ChatGptAccount { Id = "a", Label = "deniz@example.com", Active = true }); w.Go("claude"); Press(w, "Ekle"); Pump(() => w.brainWork == null); c.That(asked.SequenceEqual(new[] { true }), "signed out: another account can be used");
                    }
                }
                catch (Exception x) { bad = x; }
                finally { SettingsWindow.Desk = real; SettingsWindow.Direct = before; System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); c.That(bad == null, "another account: " + bad);
        }
#else
        static void OtherAccount(Check c) { }
#endif

        /// <summary>A service that never comes to an end, or that means harm, must not keep the brain busy with reading.</summary>
        static void LongNonsense(Check c)
        {
            foreach (string s in new[] { "answer: a\nx\n" + string.Concat(Enumerable.Repeat("say:a\n", 30000)) + "son", "answer: a\n" + string.Concat(Enumerable.Repeat("b\n", 90000)), "answer: a\nx\n" + string.Concat(Enumerable.Repeat("say:a\n", 2500)) + "son", string.Concat(Enumerable.Repeat("```\nclick: a\n", 9000)) })
            {
                var w = Stopwatch.StartNew(); var t = Task.Factory.StartNew(() => BrainRules.Read(s, "ne"), TaskCreationOptions.LongRunning); bool ended = t.Wait(4000); c.That(ended && w.ElapsedMilliseconds < 1000, "a long answer is read at once: " + s.Length + " letters, " + w.ElapsedMilliseconds + " ms");
            }
        }
    }
}
