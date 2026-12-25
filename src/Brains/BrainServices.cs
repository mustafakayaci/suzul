// What is special about each service: its class, its words for the user, its pages on the web.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;

namespace Suzul
{
    static class BrainServices
    {
        /// <summary>Who gets the words, the names on the screen and the pictures.</summary>
        public static string Company(string service)
        {
            switch (service)
            {
                case "chatgpt": case "openai": return Settings.L("OpenAI'ye", "OpenAI");
                case "anthropic": return Settings.L("Anthropic'e", "Anthropic");
                case "gemini": return Settings.L("Google'a", "Google");
                case "openrouter": return Settings.L("OpenRouter'a ve seçtiğin modeli çalıştıran şirkete", "OpenRouter and the company that runs the model you chose");
                default: return "";
            }
        }

        /// <summary>One sentence: what goes where.</summary>
        public static string WhereTo(string service)
        {
            if (service == BrainNames.Local) return LocalServer.Leaves(BrainChoice.Address) ?? Settings.L("Sözlerin, penceredeki adlar ve ekran resimleri bu bilgisayardaki model programına gider, Süzül onları başka yere göndermez.", "Your words, the names in the window and pictures of the screen go to the model program on this PC. Süzül sends them nowhere else.");
            if (!BrainNames.IsDirect(service)) return Settings.L("Bunlar senin Claude uygulaman üzerinden, kendi üyeliğinle gider. Süzül'ün kendi sunucusu yoktur.", "This goes through your own Claude app and plan. Süzül has no server of its own.");
            if (service == "chatgpt" && BrainChoice.ByCodex) return Settings.L("Sözlerin, çalıştığın penceredeki adlar ve yazılar, gerekirse de o pencerenin resmi OpenAI'ye gider. Bunu bilgisayarındaki Codex programı, kendi ChatGPT girişiyle yapar.", "Your words, the names and texts in the window you work in and, when needed, a picture of it go to OpenAI. The Codex program on your PC does this with its own ChatGPT sign-in.");
            return string.Format(Settings.L("Sözlerin, çalıştığın penceredeki adlar ve yazılar, gerekirse de o pencerenin resmi doğrudan {0} gider.", "Your words, the names and texts in the window you work in and, when needed, a picture of it go straight to {0}."), Company(service));
        }

        /// <summary>The question without what it means.</summary>
        public static string Name(string service) { return Tongue.Spaced(string.Format(Settings.L("{0} kullanılsın mı?", "Use {0}?"), service != BrainNames.Local ? BrainNames.Title(service) : LocalServer.Leaves(BrainChoice.Address) != null ? Settings.L("Bu model sunucusu", "this model server") : Settings.L("Bilgisayarındaki model", "the model on your PC"))); }

        /// <summary>Asked once, before the first request.</summary>
        public static string Question(string service)
        {
            return Name(service) + " " + WhereTo(service);
        }

        /// <summary>The line in the bar when a command comes and nothing is set up.</summary>
        public static string NotReady(string service)
        {
            if (service == "chatgpt" && BrainChoice.ByCodex) return CodexProgram.First == null ? Settings.L("ChatGPT için gereken Codex programı bulunamadı. Ayarlara bak", "The Codex program that ChatGPT needs was not found. See the settings") : Settings.L("Codex'te ChatGPT girişi yok. Ayarlardan giriş yap", "There is no ChatGPT sign-in in Codex. Sign in from the settings");
            if (service == "chatgpt") return Settings.L("ChatGPT'ye giriş yapılmamış. Ayarlardan giriş yap", "You are not signed in to ChatGPT. Sign in from the settings");
            if (service == BrainNames.Local) return Settings.L("Bilgisayarındaki modelin adresi kullanılamıyor. Ayarlardan “Ara”ya bas", "The address of the model on your PC cannot be used. Press “Search” in the settings");
            return string.Format(Settings.L("{0} anahtarı yok. Ayarlardan ekle", "There is no key for {0}. Add it in the settings"), BrainNames.Title(service));
        }

        /// <summary>The page where the user sees what a key has cost; from the services themselves (developers.openai.com/api/docs/changelog, platform.claude.com/docs usage-cost-analytics-api, aistudio.google.com/docs/billing, openrouter.ai/docs/faq).</summary>
        public static string SpendPage(string service)
        {
            switch (service) { case "openai": return "https://platform.openai.com/settings/organization/usage"; case "anthropic": return "https://platform.claude.com/spending/cost"; case "gemini": return "https://aistudio.google.com/spend"; case "openrouter": return "https://openrouter.ai/activity"; default: return ChatGptSignIn.UsageLink; }
        }

        /// <summary>What the yes of the user was about. A model server outside of this PC is somebody else than the one on it, so its address belongs to the yes.</summary>
        public static string Agreement(string service) { return service == BrainNames.Local && LocalServer.Leaves(BrainChoice.Address) != null ? "local " + BrainChoice.Address : service; }

        public static IModel Make(string service) { if (service == BrainNames.Local) ModelServices.LocalAddress = BrainChoice.Address; return ModelServices.Make(service); }

        /// <summary>The user begins to speak or write: the way to the service is opened now, and nobody waits for it later.</summary>
        public static void Warm(IModel m, string model) { var c = m as ChatGpt; if (c != null) { c.Warm(); return; } var x = m as CodexModel; if (x != null) { x.Warm(BrainRules.Text, model); return; } var k = m as IKeyModel; if (k != null) k.Warm(model); }
    }

    /// <summary>A model program that was found on this PC.</summary>
    sealed class BrainPlace { public string Address = "", Title = ""; }

    /// <summary>What the page of the settings does with the services. Tests and pictures put pretend ones here, so nobody is signed in anywhere for them.</summary>
    sealed class BrainDesk
    {
        public Func<List<ChatGptAccount>> Accounts = delegate { return ChatGptSignIn.Shared.Accounts(); };
        public Func<string> SignInProblem = delegate { return ChatGptSignIn.Shared.Problem; }, SignOut = delegate { return ChatGptSignIn.Shared.SignOut(); };
        public Action<Action<string>, CancellationToken, bool> SignIn = delegate(Action<string> tell, CancellationToken stop, bool another) { ChatGptSignIn.Shared.SignIn(tell, stop, another); };
        public Action<string> Use = delegate(string id) { ChatGptSignIn.Shared.Use(id); };
        public Func<bool> WelcomeDue = delegate { return ChatGptSignIn.Shared.WelcomeDue; }; public Action Welcomed = delegate { ChatGptSignIn.Shared.Welcomed(); };

        public Func<string, bool> HasKey = ModelServices.HasKey; public Action<string, string> SaveKey = ModelServices.SaveKey; public Action<string> DeleteKey = ModelServices.ForgetKey;
        /// <summary>key null: the saved one. Costs nothing. Throws ModelException when the key is not good.</summary>
        public Action<string, string, CancellationToken> CheckKey = delegate(string service, string key, CancellationToken stop) { using (IModel m = BrainServices.Make(service)) ((IKeyModel)m).Check(key, stop); };

        public Func<CancellationToken, List<BrainPlace>> Search = delegate(CancellationToken stop) { return LocalServer.Find(stop).Select(a => new BrainPlace { Address = a, Title = ProgramAt(a) }).ToList(); };
        static string ProgramAt(string address) { return address.EndsWith(":11434", StringComparison.Ordinal) ? "Ollama" : address.EndsWith(":1234", StringComparison.Ordinal) ? "LM Studio" : Settings.L("Model programı", "Model program"); }      // their usual places
        /// <summary>The Codex that is in use; null when there is none.</summary>
        public Func<CodexModel> Codex = delegate { return SettingsWindow.Direct == null ? null : SettingsWindow.Direct.Model as CodexModel; };
        /// <summary>The user shows where codex.exe is; null: they did not.</summary>
#if MAC
        public Func<string> PickCodex = delegate { return null; };
#else
        public Func<string> PickCodex = delegate { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Codex|codex*.exe", CheckFileExists = true, Title = Settings.L("codex.exe dosyasını göster", "Show where codex.exe is") }; return d.ShowDialog() == true ? d.FileName : null; };
#endif
        /// <summary>Only on a press of the user.</summary>
        public Action<string> OpenLink = delegate(string link) { using (Process.Start(new ProcessStartInfo(link) { UseShellExecute = true })) { } };
    }
}
