// Writing without spaces: what is special about Chinese (and Japanese) letters, for everything that compares, splits or joins words.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Suzul
{
    internal static class Han
    {
        public static bool Is(char c) { return c >= 0x2E80 && c < 0xFF00 && !Sign(c) || c >= 0xF900 && c <= 0xFAFF; }
        /// <summary>。，！？ and the brackets and quotes of the same width.</summary>
        public static bool Sign(char c) { return c >= 0x3000 && c <= 0x303F || c >= '！' && c <= '／' || c >= '：' && c <= '＠' || c >= '［' && c <= '｀' || c >= '｛' && c <= '･'; }
        public static bool In(string s) { foreach (char c in s ?? "") if (Is(c)) return true; return false; }

#if MAC
        static int LCMapStringEx(string locale, int flags, string from, int length, char[] to, int room, IntPtr version, IntPtr reserved, IntPtr handle) { string t = Mac.Simplified(from); if (t == null || t.Length != length) return 0; t.CopyTo(0, to, 0, length); return length; }
#else
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern int LCMapStringEx(string locale, int flags, string from, int length, [Out] char[] to, int room, IntPtr version, IntPtr reserved, IntPtr handle);
#endif
        const int Simplified = 0x02000000;
        /// <summary>Traditional letters as simplified ones, one for one: the speech model writes now this and now that. Only for comparing.</summary>
        public static string Simple(string s)
        {
            if (!In(s)) return s; var to = s.ToCharArray(); char one; for (int i = 0; i < to.Length; i++) if (letters.TryGetValue(to[i], out one)) to[i] = one; s = new string(to); int n = LCMapStringEx("zh-CN", Simplified, s, s.Length, to, to.Length, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); return n == s.Length ? new string(to) : s;
        }
        // Windows looks at the letters around and leaves some as they are (後, 麼), a Mac makes 荧 of 螢; so those of the commands stand here in pairs.
        const string Pairs = "後后麼么麽么螢萤於于妳你祇只囉啰啓启昇升鐘钟鍾钟這这個个們们說说話话語语請请讓让給给過过還还沒没見见開开關关閉闭聲声調调點点幾几時时間间計计鬧闹發发髮发為为裡里裏里邊边寫写著着覽览瀏浏標标籤签頁页鎖锁電电腦脑紙纸貼贴複复復复製制儲储對对應应該该單单擊击雙双鍵键盤盘號号碼码週周禮礼準准備备嗎吗視视啟启檔档資资夾夹網网絡络軟软體体設设圖图樂乐讀读聽听講讲訴诉訊讯訂订記记誰谁認认識识譯译詞词試试變变換换轉转動动態态顯显項项順顺頂顶顏颜題题願愿風风飛飞馬马驚惊麥麦齊齐縮缩線线結结繼继續续級级紅红約约納纳純纯細细終终組组經经綠绿維维編编總总義义習习聯联聖圣與与舊旧藍蓝藝艺處处萬万補补裝装觀观覺觉觸触許许詳详謝谢議议護护貓猫贊赞讚赞趕赶車车軌轨輯辑輸输運运達达適适選选釋释錄录錯错鏈链鏡镜長长門门陽阳隊队階阶隱隐離离難难雲云靜静響响頻频騰腾麵面優优儀仪內内兩两冊册別别刪删則则剛刚創创劃划劇剧務务勞劳區区問问圍围執执場场塊块報报壞坏壓压夢梦媽妈學学寧宁實实寬宽導导將将專专屬属層层帶带師师幫帮廣广張张從从愛爱戲戏戶户擇择擴扩擺摆攝摄數数斷断於于暫暂會会東东條条來来極极樣样樹树機机檢检欄栏權权歡欢歷历曆历氣气況况測测滾滚滿满漢汉無无熱热燈灯爾尔狀状獨独現现畫画當当監监確确礙碍筆笔節节範范簡简簽签緊紧緩缓羅罗蘇苏註注誌志貝贝貴贵買买賣卖輔辅郵邮銷销鋪铺鋼钢錢钱錶表鐵铁閱阅頓顿預预頭头飽饱併并並并係系傳传傾倾攜携敘叙漸渐畢毕糾纠統统聰聪舉举蘭兰賬账帳帐載载遊游遲迟釘钉鈴铃闆板際际隻只祇只額额驟骤魯鲁囉啰嘍喽唄呗妳你牠它甦苏昇升迴回乾干幹干臺台颱台託托啓启夠够麽么锺钟";
        static readonly Dictionary<char, char> letters = new Dictionary<char, char>();
        // The same things have other names in Taiwan. Both words of a pair are equally long, so every letter keeps its place.
        const string Taiwan = "视窗窗口 萤幕屏幕 荧幕屏幕 档案文件 资料夹文件夹 滑鼠鼠标 网路网络 软体软件 程式程序 设定设置 影片视频 列印打印 剪下剪切 复原撤销 储存保存 搜寻搜索 蓝芽蓝牙 桌布壁纸 工作列任务栏 连结链接 预设默认 音讯音频 回收桶回收站 甚么什么";
        static readonly Dictionary<string, string> taiwan = new Dictionary<string, string>(); static readonly HashSet<char> begins = new HashSet<char>();
        static Han() { for (int i = 0; i + 1 < Pairs.Length; i += 2) letters[Pairs[i]] = Pairs[i + 1]; foreach (string p in Taiwan.Split(' ')) { taiwan[p.Substring(0, p.Length / 2)] = p.Substring(p.Length / 2); begins.Add(p[0]); } }
        /// <summary>Simple, and in the words of the mainland, in which lang/zh.commands.txt is written.</summary>
        public static string Common(string s)
        {
            s = Simple(s); bool any = false; foreach (char c in s) any |= begins.Contains(c); if (any) foreach (var p in taiwan) if (s.IndexOf(p.Key, StringComparison.Ordinal) >= 0) s = s.Replace(p.Key, p.Value); return s;
        }

        /// <summary>How long a text is to read and to say. A Chinese letter says as much as two or three Latin ones.</summary>
        public static int Length(string s) { int n = 0; foreach (char c in s ?? "") if (Is(c)) n++; return (s ?? "").Length + n * 3 / 2; }
        /// <summary>So many letters have this length.</summary>
        public static int Fit(string s, int length) { int n = 0; double sum = 0; while (n < s.Length && (sum += Is(s[n]) ? 2.5 : 1) <= length) n++; return n; }

        /// <summary>The words of a compared text; every Chinese letter stands for itself, because nothing shows where a word ends.</summary>
        public static string[] Words(string flat)
        {
            if (!In(flat)) return flat.Split(' '); var l = new List<string>(); var b = new StringBuilder();
            foreach (char c in flat) { bool one = Is(c); if ((one || c == ' ') && b.Length > 0) { l.Add(b.ToString()); b.Length = 0; } if (one) l.Add(c.ToString()); else if (c != ' ') b.Append(c); }
            if (b.Length > 0) l.Add(b.ToString()); return l.ToArray();
        }

        /// <summary>Without the spaces between Chinese letters that the recognition of pictures puts there; those around "Chrome" and numbers stay.</summary>
        public static string Join(string s)
        {
            if (!In(s)) return s; var b = new StringBuilder(s.Length);
            for (int i = 0; i < s.Length; i++) { if (s[i] == ' ' && b.Length > 0) { int j = i; while (j < s.Length && s[j] == ' ') j++; char a = b[b.Length - 1]; if (j < s.Length && (Is(a) || Sign(a)) && (Is(s[j]) || Sign(s[j]))) { i = j - 1; continue; } } b.Append(s[i]); }
            return b.ToString();
        }
    }
}
