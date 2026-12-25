using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

namespace Suzul
{
    public sealed class Check
    {
        public int Passed; public volatile string Last = ""; public readonly List<string> Failures = new List<string>(); public string Suite = "";
        public void That(bool ok, string name) { Last = name; lock (Failures) { if (ok) Passed++; else Failures.Add(Suite + ": " + name); } }
        public void Equal(object want, object got, string name) { That(Equals(want, got), name + "  want [" + want + "] got [" + got + "]"); }
    }

    static class Runner
    {
        // Finds every "<Part>Tests" class with Run(Check). An argument limits the run to matching names.
        [STAThread]
        static int Main(string[] args)
        {
#if !MAC
            if (args.Length > 0 && args[0] == "app-server") return PretendCodex.Play(args);      // started by CodexTests in the place of Codex
#endif
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);
            string home = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "suzul-tests-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("SUZUL_HOME", home);
            Season.Today = delegate { return new DateTime(2026, 6, 1); };      // the pictures of the tests must not change with the calendar
            Settings.Region = delegate { return System.Globalization.CultureInfo.GetCultureInfo("tr-TR"); };      // times as "14:05", whatever Windows is set to
            CodexProgram.Places = delegate { return new List<string>(); };           // a Codex that is on this PC is never started
            Settings.Current.Language = "tr";            // the tests were written in Turkish; those for other languages set theirs
            var check = new Check(); var slow = new System.Threading.Timer(delegate { Console.WriteLine("  still in " + check.Suite + ", after: " + check.Last); }, null, 75000, 30000);      // where a suite hangs
            try
            {
                foreach (var t in Assembly.GetExecutingAssembly().GetTypes().Where(t => t.Name.EndsWith("Tests")).OrderBy(t => t.Name))
                {
                    var run = t.GetMethod("Run", new[] { typeof(Check) }); if (run == null || (args.Length > 0 && t.Name.IndexOf(args[0], StringComparison.OrdinalIgnoreCase) < 0)) continue;
                    int before = check.Passed, bad = check.Failures.Count; var clock = Stopwatch.StartNew(); check.Suite = t.Name;
                    try { run.Invoke(null, new object[] { check }); }
                    catch (TargetInvocationException e) { check.That(false, "crashed: " + e.InnerException); }
                    Console.WriteLine("{0,-16} {1,5} passed {2,3} failed  {3,6} ms", t.Name, check.Passed - before, check.Failures.Count - bad, clock.ElapsedMilliseconds);
                }
            }
            finally { try { if (System.IO.Directory.Exists(home)) System.IO.Directory.Delete(home, true); } catch (Exception e) { Console.WriteLine("Could not remove the test folder: " + e.Message); } }
            slow.Dispose(); foreach (var f in check.Failures.Take(60)) Console.WriteLine("FAILED  " + f);
            Console.WriteLine(check.Failures.Count == 0 ? "All " + check.Passed + " checks passed." : check.Failures.Count + " of " + (check.Passed + check.Failures.Count) + " checks failed.");
            return check.Failures.Count == 0 && check.Passed > 0 ? 0 : 1;
        }
    }
}
