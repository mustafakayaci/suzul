// The texts of Süzül were written for Windows. On a Mac the few that name it, a PC or a Windows shortcut say what is there instead, in all four languages.
using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Suzul
{
    static class MacWords
    {
        static readonly ConcurrentDictionary<string, string> known = new ConcurrentDictionary<string, string>(); static readonly Regex any = new Regex(@"Windows|\bPCs?\b|PC-|Ctrl|Strg|⌘\+|\bAlt\+|\bShift\+|\.exe|电脑", RegexOptions.CultureInvariant | RegexOptions.Compiled);
        static readonly string[,] words = {
            { "Windows ile başlat", "Mac açılınca başlat" }, { "Start with Windows", "Start with the Mac" }, { "Mit Windows starten", "Mit dem Mac starten" }, { "随 Windows 启动", "随 Mac 启动" }, { "Windows ayarlarını aç", "Sistem Ayarları'nı aç" }, { "Open Windows settings", "Open System Settings" }, { "Windows-Einstellungen", "Systemeinstellungen" }, { "Windows 设置", "系统设置" },
            { "kayıt defteri, ", "" }, { "the registry editor, ", "" }, { "der Registrierungs-Editor, ", "" }, { "注册表编辑器、", "" }, { "Windows Güvenliği", "Anahtar Zinciri Erişimi" }, { "Windows Security", "Keychain Access" }, { "Windows-Sicherheit", "Schlüsselbundverwaltung" }, { "Windows 安全中心", "钥匙串访问" },
            { "codex.exe", "codex" }, { "Ctrl + Alt + ", "⌃⌥" }, { "Ctrl+Alt+", "⌃⌥" }, { "Strg + Alt + ", "⌃⌥" }, { "Strg+Alt+", "⌃⌥" }, { "Ctrl+", "⌘" }, { "Strg+", "⌘" }, { "Ctrl", "⌘" }, { "Strg", "⌘" }, { "⌘+", "⌘" }, { "Alt+", "⌥" }, { "Shift+", "⇧" }, { "你的电脑", "你的 Mac" }, { "这台电脑", "这台 Mac" }, { "电脑", "Mac" } };
        public static string Of(string s)
        {
            if (string.IsNullOrEmpty(s) || !any.IsMatch(s)) return s; string r; if (known.TryGetValue(s, out r)) return r; r = s; for (int i = 0; i < words.GetLength(0); i++) r = r.Replace(words[i, 0], words[i, 1]);
            r = Regex.Replace(Regex.Replace(r, @"\bWindows\b", "macOS"), @"\bPC(s?)\b", "Mac$1"); r = Regex.Replace(r, @"(?<=Mac|macOS)(?=[\u4E00-\u9FFF])", " "); if (known.Count < 5000) known[s] = r; return r;
        }
    }
}
