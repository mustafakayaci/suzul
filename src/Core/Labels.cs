// What buttons, boxes and windows are called in a Windows of another language: lang/xx.windows.txt. Safety asks for these names before something is sent, deleted or paid.
// The lists of all languages count at the same time, whatever language is spoken with Süzül: a German Windows stays German. Turkish and English stand in Safety.cs itself.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Suzul
{
    internal static class Labels
    {
        static readonly object gate = new object(); static volatile Foreign.Speech[] all;
        internal static void Forget() { all = null; }
        static Foreign.Speech[] All
        {
            get
            {
                Foreign.Speech[] a = all; if (a != null) return a;
                lock (gate)
                {
                    if (all != null) return all; var l = new List<Foreign.Speech>(); foreach (TongueInfo t in Tongue.All) if (t.Code != "en" && t.Code != "tr") l.Add(Open(t.Code)); return all = l.ToArray();
                }
            }
        }
        internal static Foreign.Speech Open(string code)
        {
            try { using (Stream f = UiFiles.Open("lang." + code + ".windows.txt")) using (var r = new StreamReader(f, Encoding.UTF8)) return new Foreign.Speech(r.ReadToEnd()); }
            catch (IOException e) { ErrorLog.Write("names of windows " + code, e); return new Foreign.Speech(""); }
        }

        /// <summary>The letter that Chinese windows put behind a name: 是(Y), 安装(I).</summary>
        static readonly System.Text.RegularExpressions.Regex Letter = new System.Text.RegularExpressions.Regex(@"\s*[(（][A-Za-z0-9][)）]\s*(\.\.\.|…)?$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
        /// <summary>The whole name.</summary>
        public static bool Is(string list, string name) { name = Letter.Replace(name ?? "", ""); foreach (Foreign.Speech s in All) if (s.Is(list, name)) return true; return false; }
        /// <summary>A word of the list stands in the name.</summary>
        public static bool Has(string list, string name) { foreach (Foreign.Speech s in All) if (s.Part(list, name, false, false)) return true; return false; }
        /// <summary>... and it is the last one.</summary>
        public static bool Ends(string list, string name) { foreach (Foreign.Speech s in All) if (s.Is(list, name) || s.Part(list, name, false, true)) return true; return false; }
        public static bool Starts(string list, string name) { foreach (Foreign.Speech s in All) if (s.Is(list, name) || s.Part(list, name, true, false)) return true; return false; }
        /// <summary>The name without the words of a list: "已发送" holds "发送" and sends nothing.</summary>
        public static string Without(string list, string name) { foreach (Foreign.Speech s in All) name = s.Cleared(list, name); return name; }
    }
}
