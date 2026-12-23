// suzul-cli.exe: how Claude talks to Süzül. "mcp" is an MCP server for Claude Code and Claude Desktop,
// the other commands do the same from a shell.
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

[assembly: AssemblyTitle("suzul-cli")]
[assembly: AssemblyDescription("Connects Claude to Süzül")]
[assembly: AssemblyProduct("Süzül")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace Suzul.Cli
{
    static class Program
    {
        const int DefaultWait = 170;      // Claude Code moves a subagent's shell command to the background after 3 minutes

        const string Help =
@"suzul-cli: connects Claude to Süzül. Everything stays on this computer.
Claude: run ""suzul-cli brain"" and work by what it prints. The rest of this list is not enough.

  suzul-cli brain                   how to be Süzül's brain, with every step of a plan; starts Süzül when needed
  suzul-cli wait [seconds]          wait for the user's next command (170 s if not given)
  suzul-cli rest [seconds]          wait without end and without cost, started in the background by Claude;
                                    ends when there is a command. Süzül may be closed for so long (600)
  suzul-cli wake [seconds]          the same as wait, for a Claude that was woken by the end of rest
  suzul-cli plan [--wait seconds]   run the plan from standard input, then wait for the next command
  suzul-cli plan ""step"" ""step""      the same, one step per argument
  suzul-cli look [file.jpg]         save a picture of the window being worked on; without a name it is
                                    kept only until the next wait or plan
  suzul-cli say-status              what Süzül is doing, as JSON
  suzul-cli submit words...         give Süzül a command, as if the user had typed it
  suzul-cli show                    bring up Süzül's window
  suzul-cli mcp                     MCP server on standard input and output

Exit codes: 0 done, 1 error, 2 wrong use, 3 Süzül is not running or was closed.";

        static int Main(string[] args)
        {
            try { return Run(args); }
            catch (NotRunningException e) { Out(e.Message); return 3; }
            catch (BridgeException e) { Error(e.Message); return 1; }
            catch (IOException e) { Error(e.Message); return 1; }
            catch (UnauthorizedAccessException e) { Error(e.Message); return 1; }
        }

        static int Run(string[] args)
        {
            string what = args.Length == 0 ? "help" : args[0].ToLowerInvariant();
            switch (what)
            {
                case "mcp": return new McpServer(Console.OpenStandardInput(), Console.OpenStandardOutput()).Run();
                case "brain": Link.Find(true); Out(BrainText.Text); return 0;
                case "rest":
                {
                    int s = Rest.DefaultAway; if (args.Length > 2 || (args.Length == 2 && !Seconds(args[1], out s))) return Usage();
                    ForgetPicture(); string t = Rest.Until(s); if (t == null) return 0;
                    Out(t); return t.StartsWith("CLOSED", StringComparison.Ordinal) ? 3 : 0;
                }
                case "wake": case "wait":                              // never starts Süzül: the loop calls this again and again, also after the user has quit it
                {
                    int s = DefaultWait; if (args.Length > 2 || (args.Length == 2 && !Seconds(args[1], out s))) return Usage();
                    ForgetPicture();
                    return Text(Link.Post(Link.Find(false), "/wait?ms=" + (s * 1000).ToString(CultureInfo.InvariantCulture) + (what == "wake" ? "&wake=1" : ""), "", s, null));
                }
                case "plan":
                {
                    int s = DefaultWait, from = 1; if (args.Length > 1 && args[1] == "--wait") { if (args.Length < 3 || !Seconds(args[2], out s)) return Usage(); from = 3; }
                    string plan = args.Length > from ? string.Join("\n", args.Skip(from).ToArray()) : ReadAll(Console.OpenStandardInput());
                    ForgetPicture();
                    return Text(Link.Post(Link.Find(false), "/plan?ms=" + (s * 1000).ToString(CultureInfo.InvariantCulture), plan, s, null));
                }
                case "look":
                {
                    if (args.Length > 2) return Usage();
                    Reply r = Link.Post(Link.Find(false), "/look", "", 30, null); if (r.Code == 409) { Out(r.Text.Trim()); return 1; } Check(r);
                    string file = args.Length == 2 ? Path.GetFullPath(args[1]) : Picture; File.WriteAllBytes(file, r.Body);
                    Out("PICTURE " + r.Header("X-Suzul-Width") + "x" + r.Header("X-Suzul-Height") + ": " + file); return 0;
                }
                case "say-status": { Reply r = Link.Post(Link.Find(false), "/status", "", 30, null); Check(r); Out(r.Text); return 0; }
                case "submit":
                {
                    if (args.Length < 2) return Usage();
                    Reply r = Link.Post(Link.Find(true), "/submit", string.Join(" ", args.Skip(1).ToArray()), 30, null); Check(r); Out(r.Text); return 0;
                }
                case "show": { Reply r = Link.Post(Link.Find(true), "/show", "", 30, null); Check(r); Out(r.Text); return 0; }
                case "help": case "--help": case "-h": case "/?": Out(Help); return 0;
                default: return Usage();
            }
        }

        /// <summary>A picture of the user's screen should not stay on the disk longer than Claude needs it.</summary>
        static string Picture { get { return Path.Combine(Link.Home, "look.jpg"); } }
        static void ForgetPicture()
        {
            try { File.Delete(Picture); }
            catch (DirectoryNotFoundException) { }                     // Süzül was never started here
            catch (IOException) { }                                    // still open in a reader; the next call removes it
        }

        static void Check(Reply r) { if (r.Code != 200) throw new BridgeException("Süzül answered " + r.Code + ": " + r.Text.Trim()); }

        static int Text(Reply r)
        {
            Check(r); string t = r.Text.TrimEnd();
            if (t.EndsWith(Link.NoCommand, StringComparison.Ordinal) || t.EndsWith(Link.StillRunning, StringComparison.Ordinal)) t += r.Header("X-Suzul-Rest") == "1" ? ", rest now" : ", run wait again";
            Out(t); return t.StartsWith("CLOSED", StringComparison.Ordinal) ? 3 : 0;
        }

        static bool Seconds(string s, out int value) { return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= 1 && value <= 600; }
        static int Usage() { Error(Help); return 2; }

        /// <summary>UTF-8 whatever the console is set to; text in the old Windows encoding is recognised.</summary>
        static string ReadAll(Stream s)
        {
            var m = new MemoryStream(); s.CopyTo(m); byte[] b = m.ToArray();
            if (b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            try { return new UTF8Encoding(false, true).GetString(b).TrimStart('\uFEFF'); }
            catch (DecoderFallbackException) { return Encoding.Default.GetString(b); }
        }

        static void Out(string s) { Write(Console.OpenStandardOutput(), s); }
        static void Error(string s) { Write(Console.OpenStandardError(), s); }
        static void Write(Stream to, string s) { byte[] b = new UTF8Encoding(false).GetBytes(s + "\n"); to.Write(b, 0, b.Length); to.Flush(); }
    }
}
