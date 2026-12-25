// The rules of a Mac: what is never touched, and what the shortcuts of Windows become.
using System.Collections.Generic;
using System.Linq;

namespace Suzul
{
    static class MacSafetyTests
    {
        public static void Run(Check c)
        {
            foreach (string p in "terminal|iterm2|ghostty|kitty|warp|keychain access|passwords|1password|securityagent|loginwindow|script editor|automator|disk utility|claude".Split('|')) c.That(Safety.IsBlockedProcess(p), "never touched: " + p);
            foreach (string p in "finder|textedit|safari|mail|messages|systemsettings|calculatorapp|notes|preview".Split('|')) c.That(!Safety.IsBlockedProcess(p), "may be used: " + p);
            foreach (string a in "Terminal|iTerm|Keychain Access|Anahtar Zinciri Erişimi|Schlüsselbundverwaltung|Passwords|Parolalar|Script Editor|Betik Düzenleyici|Disk Utility|Claude".Split('|')) c.That(Safety.IsBlockedApp(a), "is not opened: " + a); foreach (string a in "TextEdit|Safari|Finder|Notes|Hesap Makinesi|System Settings|Xcode|Music".Split('|')) c.That(!Safety.IsBlockedApp(a), "is opened: " + a);
            c.That(Safety.IsBrowser("safari") && Safety.EnterCanSend("messages") && Safety.EnterCanSend("mail") && !Safety.EnterCanSend("textedit"), "Enter can send in chats, mail and browsers"); c.That(Safety.DangerousKeys(new ushort[] { 0x11, 8 }, "finder", false) != null && Safety.DangerousKeys(new ushort[] { 0x2E }, "finder", false) != null, "keys that put a file into the Trash ask first");

            // keys, program, code of the key on the Mac, modifiers (1 shift, 2 control, 4 option, 8 command)
            foreach (string line in ("ctrl+s,textedit,-,8|ctrl+home,textedit,126,8|ctrl+end,textedit,125,8|home,textedit,123,8|end,textedit,124,8|shift+end,textedit,124,9|ctrl+left,textedit,123,4|ctrl+shift+right,textedit,124,5|alt+f4,textedit,-,8|alt+left,safari,-,8|f5,safari,-,8|f11,safari,-,10|ctrl+tab,safari,48,2|ctrl+shift+tab,safari,48,3|alt+tab,safari,48,8|" +
                "ctrl+y,textedit,-,9|enter,textedit,36,0|esc,textedit,53,0|tab,textedit,48,0|delete,textedit,117,0|delete,finder,51,8|ctrl+backspace,textedit,51,4|backspace,textedit,51,0|f2,finder,36,0|pageup,textedit,116,0|shift+tab,textedit,48,1|ctrl+esc,textedit,53,12").Split('|'))
            {
                string[] p = line.Split(','); KeyStroke k = PlanParser.ParseKey(p[0]); int code, m; MacKeys.Translate(k.Keys, p[1], out code, out m); if (p[2] != "-") c.Equal(int.Parse(p[2]), code, p[0] + " in " + p[1] + ": the key"); c.Equal(int.Parse(p[3]), m, p[0] + " in " + p[1] + ": the modifiers");
            }
            c.That(PlanParser.ParseKey("cmd+s").Keys.SequenceEqual(new List<ushort> { 0x11, 0x53 }) && PlanParser.ParseKey("option+left").Keys.SequenceEqual(new List<ushort> { 0x12, 0x25 }), "cmd and option are known too");
            Settings.Current.Language = "en"; c.Equal("Press ⌃⌥Space to answer, Esc for no.", Settings.L("x", "Press Ctrl+Alt+Space to answer, Esc for no."), "words: shortcuts"); c.Equal("Start with the Mac", Settings.L("x", "Start with Windows"), "words: Windows"); c.Equal("What stays on this Mac", Settings.L("x", "What stays on this PC"), "words: PC"); Settings.Current.Language = "tr"; c.Equal("Pilin ne kadar dolu olduğunu macOS söylemiyor.", Settings.L("Pilin ne kadar dolu olduğunu Windows söylemiyor.", "x"), "words: Turkish"); c.Equal("Copy (⌘C)", MacWords.Of("Copy (Ctrl+C)"), "words: a menu");
        }
    }
}
