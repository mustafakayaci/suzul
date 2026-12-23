// Which brain the user chose. Kept in Settings; this is the one place that knows how.
using System.Collections.Generic;

namespace Suzul
{
    static class BrainChoice
    {
        public static string Service { get { return Settings.Current.Brain; } set { Settings.Current.Brain = value; } }
        public static string Model(string service) { string m; return Settings.Current.BrainModel.TryGetValue(service, out m) && m != null ? m : ""; }
        // New lists each time: the thread of the brain may be reading the old ones.
        public static void Model(string service, string id) { var d = new Dictionary<string, string>(Settings.Current.BrainModel); if (string.IsNullOrEmpty(id)) d.Remove(service); else d[service] = id; Settings.Current.BrainModel = d; }
        public static bool Agreed(string service) { return Settings.Current.BrainAgreed.Contains(service); }
        public static void Agree(string service) { Settings.Current.BrainAgreed = SettingsWindow.With(Settings.Current.BrainAgreed, service); }
        /// <summary>The user no longer wants this service. Choosing it again asks again.</summary>
        public static void Withdraw(string service) { Settings.Current.BrainAgreed = SettingsWindow.Without(Settings.Current.BrainAgreed, service); }
        /// <summary>How ChatGPT is asked: "codex", "direct", or "" for what fits.</summary>
        public static string Route { get { return Settings.Current.BrainRoute; } set { Settings.Current.BrainRoute = value; } }
        /// <summary>ChatGPT is asked through Codex. A plan that was allowed directly before goes on that way until the user says otherwise.</summary>
        public static bool ByCodex { get { return Route == "codex" || Route != "direct" && CodexProgram.First != null && !ChatGptSignIn.Shared.Accounts().Exists(a => a.PlanOn); } }
        /// <summary>What decides whether the brain has to be made anew: the service, and for some of them the way to it.</summary>
        public static string Place(string service) { return service == BrainNames.Local ? service + " " + Address : service == "chatgpt" && ByCodex ? service + " codex " + CodexProgram.First : service; }
        public static bool Fast { get { return Settings.Current.BrainFast; } set { Settings.Current.BrainFast = value; } }
        /// <summary>When the plan is used up, the credits of the ChatGPT account may be spent. Off until the user wants it.</summary>
        public static bool Credits { get { return Settings.Current.BrainCredits; } set { Settings.Current.BrainCredits = value; } }
        /// <summary>For tests: as if nothing had been agreed yet.</summary>
        internal static void Disagree() { Settings.Current.BrainAgreed = new List<string>(); }
        /// <summary>Of the model server; its usual one when the user gave none.</summary>
        public static string Address { get { return string.IsNullOrEmpty(Settings.Current.BrainAddress) ? LocalServer.UsualAddress : Settings.Current.BrainAddress; } set { Settings.Current.BrainAddress = value ?? ""; } }
        public static int DailyLimit { get { return Settings.Current.BrainDailyLimit; } set { Settings.Current.BrainDailyLimit = value; } }
    }
}
