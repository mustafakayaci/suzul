// The services that answer with a key of the user, and the model on this PC: which there are, their keys, and what the settings say about them.
using System;
using System.Linq;

namespace Suzul
{
    public static class ModelServices
    {
        /// <summary>The address of the model server on this PC. The settings put the address of the user here.</summary>
        public static string LocalAddress { get { return localAddress; } set { localAddress = string.IsNullOrWhiteSpace(value) ? LocalServer.UsualAddress : value.Trim(); } }
        static volatile string localAddress = LocalServer.UsualAddress;

        /// <summary>A new one with every call; Dispose it when another service is chosen. ChatGPT and all below are IModel, all but ChatGPT are IKeyModel as well.</summary>
        public static IModel Make(string service)
        {
            switch (service)
            {
                case "chatgpt": return BrainChoice.ByCodex ? (IModel)new CodexModel() : new ChatGpt();
                case "openai": return new OpenAi();
                case "anthropic": return new Anthropic();
                case "gemini": return new Gemini();
                case "openrouter": return new OpenRouter();
                case "local": return new LocalServer(LocalAddress);
                default: throw new ArgumentException("There is no such service: " + service, "service");
            }
        }

        // ---------------------------------------------------------------- keys

        internal static string SecretName(string service) { return service + "-key"; }
        /// <summary>Keeps the key for this Windows user. Check it first. Throws ModelException when it belongs elsewhere, IOException, UnauthorizedAccessException or Win32Exception when it cannot be written.</summary>
        public static void SaveKey(string service, string key)
        {
            string wrong = Wrong(service, key); if (wrong != null) throw new ModelException(ModelTrouble.Key, wrong); string k = key.Trim(), why;
            Secrets.Set(SecretName(service), service == "local" ? LocalServer.Bound(LocalServer.Clean(LocalAddress, out why), k) : k);
        }
        public static void ForgetKey(string service) { Secrets.Delete(SecretName(service)); }
        public static bool HasKey(string service) { return Secrets.Has(SecretName(service)); }

        /// <summary>null: this may be a key of this service. Otherwise one sentence for the user, and the key must not be sent. Never contains the key.</summary>
        public static string Wrong(string service, string key)
        {
            string k = (key ?? "").Trim(); if (k.Length == 0) return Settings.L("Önce anahtarını buraya yapıştır.", "Paste your key here first.");
            if (k.Any(c => c <= ' ' || c > '~')) return Settings.L("Anahtarın içinde boşluk ya da fazladan bir işaret var. Yalnızca anahtarı kopyalayıp yeniden yapıştır.", "There is a space or a stray character in the key. Copy only the key and paste it again.");
            if (Begins(k, "sk-ant-oat", "sk-ant-ort", "sk-ant-sid")) return Settings.L("Bu bir API anahtarı değil, Claude üyeliğinin giriş bilgisi. Üyeliğin Süzül'de yalnızca kendi Claude uygulaman üzerinden çalışır, bunu buraya yazma.", "This is not an API key but the sign-in of your Claude plan. Your plan works in Süzül only through your own Claude app, so do not enter it here.");
            if (Begins(k, "sk-ant-admin", "sk-admin-")) return Settings.L("Bu bir yönetici anahtarı, modeller onunla çalışmaz. Süzül için normal bir API anahtarı oluştur.", "This is an admin key, models do not work with it. Create a normal API key for Süzül.");
            if (k.StartsWith("eyJ", StringComparison.Ordinal)) return Settings.L("Bu bir oturum bilgisine benziyor, API anahtarına değil. Bunu hiçbir yere yapıştırma.", "This looks like a sign-in token, not an API key. Do not paste it anywhere.");
            string owner = Owner(k); bool here = service == "local";
            if (here ? Array.IndexOf(new[] { "OpenAI", "Anthropic", "Gemini", "OpenRouter" }, owner) >= 0 && !(owner == "OpenAI" && !Begins(k, "sk-proj-", "sk-svcacct-")) : owner.Length > 0 && owner != NameOf(service))
                return string.Format(Settings.L("Bu anahtar {0} anahtarına benziyor, o yüzden göndermedim. {0} için olan yere yapıştır.", "This looks like a {0} key, so I did not send it. Paste it under {0} instead."), owner);
            return !here && k.Length < 20 ? Settings.L("Anahtar eksik görünüyor. Tamamını kopyalayıp yeniden yapıştır.", "The key looks incomplete. Copy all of it and paste it again.") : null;
        }
        /// <summary>Whose key this is by how it begins. Documented: sk-or-v1- (openrouter.ai/docs/api/reference/authentication), sk-ant- (Claude). The others are what their pages hand out today. "" when it says nothing.</summary>
        static string Owner(string k)
        {
            if (Begins(k, "sk-ant-")) return "Anthropic"; if (Begins(k, "sk-or-")) return "OpenRouter"; if (Begins(k, "AIza", "AQ.")) return "Gemini"; if (Begins(k, "gsk_")) return "Groq"; if (Begins(k, "xai-")) return "xAI";
            if (Begins(k, "hf_")) return "Hugging Face"; if (Begins(k, "pplx-")) return "Perplexity"; if (Begins(k, "ghp_", "github_pat_")) return "GitHub"; if (Begins(k, "sk-lm-")) return "LM Studio"; return Begins(k, "sk-") ? "OpenAI" : "";
        }
        /// <summary>A text that is nothing but a key of a known service. Such a text on the clipboard is treated like a password.</summary>
        internal static bool IsKey(string text) { string k = (text ?? "").Trim(); return k.Length >= 20 && k.Length <= 400 && k.All(c => c > ' ' && c <= '~') && k.Any(char.IsDigit) && Owner(k).Length > 0; }
        static bool Begins(string k, params string[] starts) { return starts.Any(s => k.StartsWith(s, StringComparison.Ordinal)); }
        static string NameOf(string service) { switch (service) { case "openai": return "OpenAI"; case "anthropic": return "Anthropic"; case "gemini": return "Gemini"; case "openrouter": return "OpenRouter"; default: return ""; } }

        // ---------------------------------------------------------------- words for the settings

        /// <summary>The page of the service where the user creates a key; null: none is needed. Open it only on a press of the user.</summary>
        public static string KeyPage(string service)
        {
            switch (service)
            {
                case "openai": return "https://platform.openai.com/settings/organization/api-keys";
                case "anthropic": return "https://platform.claude.com/keys/api-keys";
                case "gemini": return "https://aistudio.google.com/apikey";
                case "openrouter": return "https://openrouter.ai/keys";
                default: return null;
            }
        }
        /// <summary>What it costs and what happens with the words, one or two short sentences.</summary>
        public static string Cost(string service)
        {
            switch (service)
            {
                case "chatgpt": if (BrainChoice.ByCodex) return Settings.L("Planından sayılır, Süzül ayrıca para almaz. Planındaki hak bitince ChatGPT kredine yalnızca sen açarsan dokunur. Şirket planında buna izin verip vermemek yöneticinin kararıdır.", "It counts towards your plan; Süzül itself charges nothing. When the plan is used up, it touches your ChatGPT credits only if you allow it. With a company plan, its administrator decides whether this is allowed."); return Settings.L("Planından ya da ChatGPT kredinden sayılır, Süzül ayrıca para almaz. OpenAI bu yolu henüz ön izleme olarak sunuyor: her hesapta ve ülkede açık olmayabilir.", "It counts towards your plan or your ChatGPT credits; Süzül itself charges nothing. OpenAI still calls this way a preview: it may not be open for every account and country.");
                case "openai": return Settings.L("Kullandıkça ödersin, ChatGPT üyeliğinden ayrıdır. OpenAI hesabında bakiye olmalı.", "You pay for what you use, separately from a ChatGPT plan. Your OpenAI account needs credit.");
                case "anthropic": return Settings.L("Kullandıkça ödersin, Claude üyeliğinden ayrıdır. Üyeliğin varsa Claude uygulamasıyla bağlanmak yeterli, anahtar gerekmez.", "You pay for what you use, separately from a Claude plan. If you have a plan, connecting the Claude app is enough and no key is needed.");
                case "gemini": return Settings.L("Google'ın ücretsiz bir katmanı var. Ücretsiz katmanda Google yazdıklarını ürünlerini geliştirmek için kullanabilir.", "Google has a free tier. In the free tier Google may use what you write to improve its products.");
                case "openrouter": return Settings.L("Kullandıkça ödersin, fiyatı seçtiğin model belirler.", "You pay for what you use. The model you choose sets the price.");
                case "local": return Settings.L("Ücretsiz. Bilgisayarında zaten çalışan Ollama, LM Studio ya da benzeri bir program gerekir. Hızı bilgisayarına bağlıdır.", "Free. It needs Ollama, LM Studio or a similar program that already runs on your PC. The speed depends on your PC.");
                default: return "";
            }
        }
    }
}
