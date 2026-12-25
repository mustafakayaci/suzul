// The parts of the settings that need no window.
using System;
using System.Collections.Generic;

namespace Suzul
{
    /// <summary>What the settings window needs from the rest of the program. Everything is optional.</summary>
    public sealed class SettingsOptions
    {
        public Func<int> MemoryCount;
        public Action ClearMemory;
        public Func<bool> BrainConnected;
        public Func<IVoice> Voice;
        public Action ResetBarPlace, ResetCardPlaces;
        /// <summary>The bar stands where the user dragged it, not at one of the two places of the settings.</summary>
        public Func<bool> BarMoved = delegate { return false; };
        /// <summary>The commands the user taught.</summary>
        public Func<List<Routine>> Routines;
        public Action<string> DeleteRoutine;
        /// <summary>A taught command as a file for somebody else, and such a file as a command. They ask in the bar and answer on the card.</summary>
        public Action<string> ShareRoutine, AddRoutine;
        /// <summary>Words that speech recognition gets wrong.</summary>
        public NameBook Names;
        /// <summary>Texts the user keeps under a name.</summary>
        public SavedTexts Saved;
        /// <summary>Address of the source, help and bug reports. Without it the About page has no button for it.</summary>
        public string ProjectUrl;
        /// <summary>Asks GitHub for a newer version and answers in words. Takes a moment.</summary>
        public Func<string> LookForUpdate;
        /// <summary>The text the user pastes into Claude.</summary>
        public Func<string> ConnectText = ConnectClaude.Text;
    }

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

        /// <summary>"C:\x\Outlook.EXE " and "outlook" are the same program.</summary>
        public static string CleanProgram(string s)
        {
            s = (s ?? "").Trim().Trim('"').Trim(); int i = s.LastIndexOfAny(new[] { '\\', '/' }); if (i >= 0) s = s.Substring(i + 1);
            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4); return s.Trim().ToLowerInvariant();
        }
        // A new list each time: other threads may be reading the old one.
        public static List<string> With(List<string> l, string n) { var r = new List<string>(l); if (!r.Exists(delegate(string x) { return string.Equals(x, n, StringComparison.OrdinalIgnoreCase); })) r.Add(n); return r; }
        public static List<string> Without(List<string> l, string n) { var r = new List<string>(l); r.RemoveAll(delegate(string x) { return string.Equals(x, n, StringComparison.OrdinalIgnoreCase); }); return r; }
    }
}
