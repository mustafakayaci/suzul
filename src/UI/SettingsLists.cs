// The parts of the settings that need no window.
using System;
using System.Collections.Generic;

namespace Suzul
{
    public sealed partial class SettingsWindow
    {
        static DirectBrain direct;
        /// <summary>The brain inside Süzül. Set once at the start; without it the page only knows Claude.</summary>
        internal static DirectBrain Direct
        {
            get { return direct; }
            set { direct = value; if (value != null) value.Changed += TellPage; }
        }
        /// <summary>What the page does with the services. Tests put a pretend one here.</summary>
        internal static BrainDesk Desk = new BrainDesk();

        public static List<string> With(List<string> l, string n) { var r = new List<string>(l); if (!r.Exists(delegate(string x) { return string.Equals(x, n, StringComparison.OrdinalIgnoreCase); })) r.Add(n); return r; }
        public static List<string> Without(List<string> l, string n) { var r = new List<string>(l); r.RemoveAll(delegate(string x) { return string.Equals(x, n, StringComparison.OrdinalIgnoreCase); }); return r; }
    }
}
