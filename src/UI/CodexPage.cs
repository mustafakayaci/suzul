// The part of the page "Süzül'ün beyni" for ChatGPT through Codex: which way is used, whose account it is, and how much of the plan is gone.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Threading;
#if MAC
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using FrameworkElement = Avalonia.Controls.Control;
#else
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
#endif

namespace Suzul
{
    public sealed partial class SettingsWindow
    {
        TextBlock codexUse;

        /// <summary>The choice between the two ways to the same plan. Only shown when there is one.</summary>
        void RouteRow(StackPanel g)
        {
            bool codex = BrainChoice.ByCodex; if (!codex && CodexProgram.First == null && BrainChoice.Route.Length == 0) { g.Children.Add(WayIn()); return; }
            Row(g, L("Yol", "Way"), codex ? L("Sorular bilgisayarındaki Codex'ten geçer. Codex, OpenAI'nin kendi programıdır; girişini de o tutar.", "Questions go through Codex on your PC. Codex is OpenAI's own program, and it keeps your sign-in.") : L("Süzül OpenAI'ye kendisi bağlanır. OpenAI bunu her planda ve şirket hesabında açmıyor.", "Süzül connects to OpenAI itself. OpenAI does not allow that for every plan and company account."),
                Segments(new[] { "codex", "direct" }, new[] { L("Codex ile", "With Codex"), L("Doğrudan", "Directly") }, codex ? "codex" : "direct", Way));
        }
        /// <summary>Without a Codex on the PC the direct way is shown, and one line leads to the other.</summary>
        Button WayIn() { Button b = Plain(L("Giriş olmuyor mu? Codex ile dene", "Sign-in does not work? Try it with Codex"), delegate { Way("codex"); }); Dress(b, "LinkButton"); b.HorizontalAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(14, 10, 16, 10); return b; }
        void Way(string route) { StopWork(); told = null; modelsShown = false; brainWas = null; CodexProgram.LookAgain(); Change(delegate { BrainChoice.Route = route; }); direct.Apply(); Go(page); }

        void CodexRows()
        {
            CodexModel x = Desk.Codex(); string kind = x == null ? null : x.Kind; bool there = CodexProgram.First != null, ready = there && kind == CodexModel.Plan && (x.Running || direct.Trouble == null); codexUse = null;
            if (ready && direct.Trouble != null && (direct.Trouble.Trouble == ModelTrouble.Limit || direct.Trouble.Trouble == ModelTrouble.Money)) { StackPanel u = Group(null); Row(u, L("Kullanım sınırına gelindi", "Usage limit reached"), L("Sınırı ChatGPT ayarlarından görebilirsin.", "You can see the limit in your ChatGPT settings."), Main(ChatGptSignIn.ManageUsage, delegate { Desk.OpenLink(ChatGptSignIn.UsageLink); })); }
            StackPanel g = Group("ChatGPT"); RouteRow(g);
            if (!there)
            {
                Row(g, L("Codex bulunamadı", "Codex was not found"), L("OpenAI'nin kendi programıdır. Süzül onu indirmez; OpenAI'nin sayfasından kur, sonra yeniden bak.", "It is OpenAI's own program. Süzül does not download it; install it from OpenAI's page, then look again."), Main(L("Yeniden bak", "Look again"), delegate { Way("codex"); }));
                var two = new WrapPanel { Margin = new Thickness(14, 0, 16, 12) }; two.Children.Add(Link(L("OpenAI'nin kurulum sayfası", "OpenAI's page to install it"), CodexProgram.InstallPage)); Button show = Plain(L("Dosyayı göster", "Show the file"), PickCodex); Dress(show, "LinkButton"); show.Margin = new Thickness(18, 0, 0, 0); two.Children.Add(show); g.Children.Add(two); Working(g); return;
            }
            if (ready)
            {
                string plan = CodexModel.PlanName(x.PlanType); Row(g, x.Mail.Length > 0 ? x.Mail : L("ChatGPT hesabı", "ChatGPT account"), (plan.Length > 0 ? L(plan + " planın kullanılıyor.", "Your " + plan + " plan is being used.") : ChatGptSignIn.UsingPlan + ".") + L(" Burada bırakırsan Codex girişin durur.", " If you stop here, you stay signed in to Codex."), Plain(L("Kullanmayı bırak", "Stop using it"), delegate { StopWork(); told = null; modelsShown = false; Change(delegate { BrainChoice.Withdraw(BrainServices.Agreement("chatgpt")); BrainChoice.Service = BrainNames.Claude; }); direct.Apply(); Go(page); }));
                if (CodexModel.OfCompany(x.PlanType)) Note(g, L("Bu bir şirket ya da okul hesabı. Süzül'de kullanılıp kullanılamayacağına hesabın yöneticisi karar verir.", "This account belongs to a company or school. Its administrator decides whether it may be used with Süzül."), 0);
                Working(g); StackPanel u = Group(L("Kullanım", "Usage")); ModelRow(u, "chatgpt");
                if (x.HasFast(BrainChoice.Model("chatgpt"))) Row(u, L("Daha hızlı", "Faster"), L("Planından daha çok harcar.", "It uses more of your plan."), Switch(BrainChoice.Fast, delegate(bool on) { Change(delegate { BrainChoice.Fast = on; }); }));
                if (x.HasCredits) Row(u, L("Kredimi de kullan", "Use my credits too"), L("Planındaki hak bitince ChatGPT kredinden düşer.", "When your plan is used up, your ChatGPT credits are spent."), Switch(BrainChoice.Credits, delegate(bool on) { Change(delegate { BrainChoice.Credits = on; }); direct.Refresh(); }));
                CountRow(u, "chatgpt", L("ChatGPT planından sayılır.", "They count towards your ChatGPT plan."), Plain(ChatGptSignIn.ManageUsage, delegate { Desk.OpenLink(ChatGptSignIn.UsageLink); }));
                codexUse = Text("", "Note"); codexUse.Margin = new Thickness(16, 0, 16, 14); u.Children.Add(codexUse); ShowUse(); return;
            }
            if (kind == null || kind == CodexModel.Plan) { if (direct.Trouble == null) Row(g, L("Hesap", "Account"), L("Codex'e soruluyor.", "Asking Codex."), null); else Row(g, L("Olmadı", "That did not work"), L("Nedeni yukarıda yazıyor.", "The reason is written above."), Plain(L("Yeniden dene", "Try again"), delegate { CodexProgram.LookAgain(); direct.Refresh(); Go(page); })); }
            else
            {
                Button b = Main(ChatGptSignIn.ButtonText, delegate { Do(L("Tarayıcıda OpenAI'nin giriş sayfası açılıyor.", "The sign-in page of OpenAI opens in your browser."), delegate(CancellationToken c, Action<string> tell) { x.SignIn(Desk.OpenLink, tell, c); return null; }); }); b.IsEnabled = brainWork == null;
                Row(g, kind == CodexModel.Key ? L("Codex bir API anahtarı kullanıyor", "Codex uses an API key") : L("Hesabına bağlan", "Connect your account"), kind == CodexModel.SignedOut ? L("Girişi Codex tutar. Süzül parolanı da anahtarını da görmez.", "Codex keeps the sign-in. Süzül sees neither your password nor your key.") : L("Süzül onu kullanmaz, çünkü her soru ayrıca para tutardı. ChatGPT ile girersen Codex'in girişi de değişir.", "Süzül does not use it, because every question would cost extra. If you sign in with ChatGPT, Codex's own sign-in changes too."), b);
            }
            Working(g);
        }

        void PickCodex()
        {
            string f = Desk.PickCodex(); if (f == null) return; if (!CodexProgram.IsName(f)) { told = L("Bu codex.exe değil.", "This is not codex.exe."); Go(page); return; }
            told = null; CodexProgram.LookAgain(); Change(delegate { BrainChoice.Route = "codex"; Settings.Current.BrainCodex = f; }); direct.Apply(); Go(page);
        }
        void ShowUse() { if (codexUse == null) return; CodexModel x = Desk.Codex(); codexUse.Text = x == null ? "" : CodexModel.Words(x.Windows); Seen(codexUse, codexUse.Text.Length > 0); }
        string CodexSignature() { if (BrainChoice.Service != "chatgpt" || !BrainChoice.ByCodex) return ""; CodexModel x = Desk.Codex(); return "|" + CodexProgram.First + "|" + (x == null ? "-" : x.Running + (x.Kind ?? "?") + x.Mail + x.PlanType + x.HasFast(BrainChoice.Model("chatgpt")) + x.HasCredits); }
        /// <summary>What the page says while there is no account yet; null: nothing special.</summary>
        string CodexState(out bool waiting)
        {
            waiting = false; if (BrainChoice.Service != "chatgpt" || !BrainChoice.ByCodex) return null; if (CodexProgram.First == null) return L("Bu yol için OpenAI'nin Codex programı gerekir.", "This way needs OpenAI's Codex program.");
            CodexModel x = Desk.Codex(); string kind = x == null ? null : x.Kind; if (kind == CodexModel.SignedOut) return L("Önce hesabına bağlan.", "Connect your account first."); if (kind == CodexModel.Key) return L("Codex'te ChatGPT girişi yok, bir API anahtarı var.", "Codex has an API key, but no sign-in with ChatGPT.");
            if (direct.Trouble != null || kind != null) return null; waiting = true; return L("Codex başlatılıyor.", "Starting Codex.");
        }
    }
}
