// One press to connect Claude. Only documented links are used: "claude://code/new?q=" of the Claude app (support.claude.com, article 14729294) and
// "claude-cli://open?q=" of Claude Code (code.claude.com/docs, deep links). Both open Claude with the text filled in, and neither sends it: that last press is the user's.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;

namespace Suzul
{
    static class ConnectClaude
    {
        /// <summary>For tests: is there a program for this kind of link, open it, put a text on the clipboard.</summary>
        internal static Func<string, bool> Handled = IsHandled;
        internal static Action<string> Open = delegate(string link) { using (Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })) { } };
#if MAC
        internal static Action<string> Copy = delegate(string text) { ClipboardWork.Set(text); };
        const string Cli = "suzul-cli";
#else
        internal static Action<string> Copy = delegate(string text) { Clipboard.SetDataObject(text, true); };
        const string Cli = "suzul-cli.exe";
#endif

        public static string AppLink(string text) { return "claude://code/new?q=" + Uri.EscapeDataString(text); }
        public static string TerminalLink(string text) { return "claude-cli://open?q=" + Uri.EscapeDataString(text); }

        /// <summary>What the user sends to Claude. It names the program that runs now, so it is right for every copy of Süzül.</summary>
        public static string Text()
        {
            string cli = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Cli);
            return string.Format(Settings.L(
                "Süzül'e bağlan. “suzul” becerin varsa onu kullan. Yoksa arka planda bir alt ajan başlat (model sonnet, efor low) ve ona şunu ver:\n“Süzül'ün beyni ol. \"{0}\" brain komutunu çalıştır ve yazdıklarına tam olarak uy. Orada geçen CLI = \"{0}\"”\nSon sözü RESTING ise bağlantı sürüyordur, bir şey yapma. Alt ajan başlatamıyorsan aynı işi kendin yap.",
                "Connect to Süzül. If you have the skill “suzul”, use it. If not, start a subagent in the background (model sonnet, effort low) with this:\n“Be the brain of Süzül. Run \"{0}\" brain and work exactly by what it prints. CLI in that text = \"{0}\"”\nIf its last word is RESTING it is still connected, do nothing. If you cannot start subagents, do the same yourself."), cli);
        }

        /// <summary>Opens Claude with the text, or copies it when Claude is not found. Returns what the user still has to do. UI thread, only on a press of the user.</summary>
        public static string Press(string text)
        {
            if (TryOpen("claude", AppLink(text))) return Settings.L("Claude açılıyor. Metin hazır, sen yalnızca gönder.", "Claude is opening. The text is ready, just send it.");
            if (TryOpen("claude-cli", TerminalLink(text))) return Settings.L("Claude Code açılıyor. Metin hazır, Enter'a bas.", "Claude Code is opening. The text is ready, press Enter.");
            Copy(text); return Settings.L("Claude uygulamasını bulamadım. Metni kopyaladım: Claude'da yeni bir Code oturumuna yapıştırıp gönder.", "I did not find the Claude app. The text is copied: paste it into a new Code session in Claude and send it.");
        }

        static bool TryOpen(string scheme, string link)
        {
            if (!Handled(scheme)) return false;
            try { Open(link); return true; } catch (Win32Exception e) { ErrorLog.Write("open Claude", e); return false; }      // removed a moment ago, or not allowed: there is another way
        }

#if MAC
        internal static bool IsHandled(string scheme) { return Mac.Opens(scheme + "://x"); }
#else
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int AssocQueryStringW(int flags, int what, string scheme, string extra, StringBuilder text, ref int length);
        const int IsProtocol = 0x1000, AppName = 4;
        /// <summary>Asked first, because Windows shows a window of its own for a link that nobody opens. Knows Store apps too.</summary>
        internal static bool IsHandled(string scheme) { int n = 512; var b = new StringBuilder(n); return AssocQueryStringW(IsProtocol, AppName, scheme, null, b, ref n) == 0 && b.Length > 0; }
#endif
    }
}
