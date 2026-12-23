// The page "Süzül'ün beyni" of the settings: who thinks, and only what that one needs. A part of SettingsWindow, made of its pieces.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Shapes;

namespace Suzul
{
    public sealed partial class SettingsWindow
    {
        static DirectBrain direct;
        /// <summary>The brain inside Süzül. Set once at the start; without it the page only knows Claude.</summary>
        internal static DirectBrain Direct
        {
            get { return direct; }
            set { direct = value; if (value != null) value.Changed += delegate { SettingsWindow w = open; if (w != null) w.Root.Dispatcher.BeginInvoke(new Action(w.BrainChanged)); }; }
        }
        /// <summary>What the page does with the services. Tests put a pretend one here.</summary>
        internal static BrainDesk Desk = new BrainDesk();

        string asked, told, addressBefore, modelFilter = ""; bool modelsShown, dropping; List<BrainPlace> found; internal CancellationTokenSource brainWork;      // asked: a service the user pressed and has not said yes to yet
        TextBlock brainNote, brainState, brainCount, brainTold; Ellipse brainDot; string brainSeen, brainWas;      // brainWas: "Hazır" or not when it was last shown; a change is read aloud

        void BrainPage()
        {
            string now = BrainChoice.Service, shown = asked ?? now; brainNote = brainState = brainCount = brainTold = codexUse = null; brainSeen = Signature();
            StackPanel g = Group(null); bool key = BrainNames.CostsMoney(shown);
            Choice(g, "brain", L("Claude uygulaman", "Your Claude app"), L("Varsayılan. Kendi Claude üyeliğinle çalışır, başka bir şey gerekmez.", "The default. Works with your own Claude plan. Nothing else is needed."), !BrainNames.IsDirect(shown), delegate { Want(BrainNames.Claude); });
            if (direct == null) { Claude(); return; }
            Choice(g, "brain", L("ChatGPT ile giriş", "Sign in with ChatGPT"), L("Kendi ChatGPT planınla çalışır. Anahtar gerekmez, Süzül ayrıca para almaz.", "Works with your own ChatGPT plan. No key, and Süzül itself charges nothing."), shown == "chatgpt", delegate { Want("chatgpt"); });
            Choice(g, "brain", L("Kendi anahtarın", "Your own key"), L("OpenAI, Anthropic, Gemini ya da OpenRouter anahtarınla. Kullandıkça o hizmete ödersin.", "With your key for OpenAI, Anthropic, Gemini or OpenRouter. You pay that service for what you use."), key, delegate { if (!key) Want(BrainNames.Keys.FirstOrDefault(k => Desk.HasKey(k)) ?? BrainNames.Keys[0]); });
            Choice(g, "brain", L("Bilgisayarındaki model", "The model on your PC"), shown == BrainNames.Local && LocalServer.Leaves(BrainChoice.Address) != null ? L("Yazdığın adres bu bilgisayarın dışında, sözlerin oraya gider.", "The address you gave is outside this PC, so your words go there.") : L("Ollama ya da LM Studio gibi zaten çalışan bir programla. Hiçbir şey dışarı çıkmaz.", "With a program you already run, such as Ollama or LM Studio. Nothing leaves your PC."), shown == BrainNames.Local, delegate { Want(BrainNames.Local); });
            if (asked != null) { FirstQuestion(); return; }
            if (!BrainNames.IsDirect(now)) { Claude(); return; }

            StackPanel s = Group(null); var st = (StackPanel)State(false, ""); brainDot = (Ellipse)st.Children[0]; brainState = (TextBlock)st.Children[1]; brainNote = Row(s, L("Durum", "Status"), "-", st); ShowState();
            if (key) KeyRows(now); else if (now == BrainNames.Local) PlaceRows(); else if (BrainChoice.ByCodex) CodexRows(); else AccountRows();
            Loose(BrainServices.WhereTo(now));
        }

        // ---- choosing ----------------------------------------------------------------------------------------------

        void Want(string service)
        {
            StopWork(); GiveBackAddress(); told = null; modelsShown = dropping = false; modelFilter = ""; found = null; brainWas = null;
            if (service == BrainChoice.Service) asked = null; else if (service == BrainNames.Claude || BrainChoice.Agreed(BrainServices.Agreement(service))) { asked = null; Change(delegate { BrainChoice.Service = service; }); direct.Apply(); } else asked = service;
            Go(page);
        }

        /// <summary>The question for a service the user named by voice. It never chooses one by itself.</summary>
        internal static void Offer(string service) { SettingsWindow w = open; if (w != null && direct != null && service != null && service != BrainChoice.Service && !BrainChoice.Agreed(BrainServices.Agreement(service))) w.Want(service); }

        /// <summary>Before the first word goes to a service the user hears its name and what it gets.</summary>
        void FirstQuestion()
        {
            string service = asked; StackPanel g = Group(L("Önce bir soru", "One question first")); if (BrainNames.CostsMoney(service)) ServiceRow(g, service);
            if (g.Children.Count > 0) Rule(g); TextBlock h = Text(BrainServices.Name(service), "Label"), q = Text(BrainServices.WhereTo(service), "Body"); h.Margin = new Thickness(16, 14, 16, 2); q.Margin = new Thickness(16, 0, 16, 0); g.Children.Add(h); g.Children.Add(q);
            AutomationProperties.SetName(q, BrainServices.Question(service)); AutomationProperties.SetLiveSetting(q, AutomationLiveSetting.Polite); ScreenReader.Say(q);
            string cost = service == BrainNames.Local ? "" : ModelServices.Cost(service); if (cost.Length > 0) { TextBlock t = Text(cost, "Note"); t.Margin = new Thickness(16, 8, 16, 0); g.Children.Add(t); }
            var row = new WrapPanel { Margin = new Thickness(16, 14, 16, 8) }; row.Children.Add(Spaced(Main(L("Evet, kullan", "Yes, use it"), delegate { asked = addressBefore = null; Change(delegate { BrainChoice.Agree(BrainServices.Agreement(service)); BrainChoice.Service = service; }); direct.Apply(); direct.Refresh(); Go(page); })));
            row.Children.Add(Spaced(Plain(L("Vazgeç", "Cancel"), delegate { asked = null; GiveBackAddress(); Go(page); }))); g.Children.Add(row);
        }

        void ServiceRow(StackPanel g, string now) { Row(g, L("Hizmet", "Service"), null, Segments(BrainNames.Keys, BrainNames.Keys.Select(k => BrainNames.Title(k)).ToArray(), now, Want)); }

        // ---- ChatGPT -----------------------------------------------------------------------------------------------

        void AccountRows()
        {
            List<ChatGptAccount> all = Desk.Accounts().Where(a => a.SignedIn).ToList(); ChatGptAccount me = all.FirstOrDefault(a => a.Active); bool ready = me != null && me.PlanOn;
            if (ready && Desk.WelcomeDue())
            {
                StackPanel w = Group(null); TextBlock t = Text(ChatGptSignIn.WelcomeTitle, "Label"); t.Margin = new Thickness(16, 14, 16, 2); w.Children.Add(t); Note(w, ChatGptSignIn.WelcomeText, 0);
                var two = new WrapPanel { Margin = new Thickness(16, 0, 16, 8) }; two.Children.Add(Spaced(Main(ChatGptSignIn.WelcomeButton, delegate { Desk.Welcomed(); Go(page); }))); two.Children.Add(Spaced(Plain(ChatGptSignIn.ManageUsage, delegate { Desk.OpenLink(ChatGptSignIn.UsageLink); }))); w.Children.Add(two);
            }
            if (ready && direct.Trouble != null && (direct.Trouble.Trouble == ModelTrouble.Limit || direct.Trouble.Trouble == ModelTrouble.Money)) { StackPanel u = Group(null); Row(u, L("Kullanım sınırına gelindi", "Usage limit reached"), L("Sınırı ChatGPT ayarlarından görebilir ve değiştirebilirsin.", "You can see and change the limit in your ChatGPT settings."), Main(ChatGptSignIn.ManageUsage, delegate { Desk.OpenLink(ChatGptSignIn.UsageLink); })); }
            StackPanel g = Group("ChatGPT"); if (CodexProgram.First != null || BrainChoice.Route.Length > 0) RouteRow(g); string bad = Desk.SignInProblem(); if (bad != null && told == null) told = bad;
            foreach (ChatGptAccount one in all)
            {
                ChatGptAccount a = one; Button b = a.Active ? Plain(L("Çıkış yap", "Sign out"), delegate { Do(L("Çıkış yapılıyor", "Signing out"), delegate(CancellationToken c, Action<string> tell) { return Desk.SignOut(); }); }) : Plain(L("Buna geç", "Use this one"), delegate { Desk.Use(a.Id); direct.Refresh(); Go(page); });
                AutomationProperties.SetName(b, b.Content + ": " + a.Label); Row(g, a.Label, a.Active ? (a.PlanOn ? (direct.Trouble != null && direct.Trouble.Trouble == ModelTrouble.Refused ? L("Bu hesapla giriş yaptın.", "You are signed in with this account.") : ChatGptSignIn.UsingPlan) : L("Giriş yaptın ama Süzül'ün planını kullanmasına izin vermedin.", "You are signed in, but did not allow Süzül to use your plan.")) : L("Bu hesapla da giriş yapılmış.", "Also signed in."), b); b.IsEnabled = brainWork == null;
            }
            if (!ready) { Button b = Main(ChatGptSignIn.ButtonText, delegate { SignIn(false); }); b.IsEnabled = brainWork == null; Row(g, me == null ? L("Hesabına bağlan", "Connect your account") : L("İzin ver", "Allow it"), ChatGptSignIn.Offer, b); }
            // Signed out, the button above belongs to the account of before; without this row nobody could change to another one.
            Action more = delegate { Row(g, L("Başka hesap", "Another account"), L("İkinci bir hesap ya da çalışma alanı ekleyebilirsin.", "You can add a second account or workspace."), Plain(L("Ekle", "Add"), delegate { SignIn(true); })); }; if (!ready && Desk.Accounts().Count > 0) more();
            if (!ready && CodexProgram.First == null && BrainChoice.Route.Length == 0) { Rule(g); RouteRow(g); }
            Working(g);
            if (!ready) return;
            ModelRow(g, "chatgpt"); CountRow(g, "chatgpt", L("ChatGPT planından sayılır.", "They count towards your ChatGPT plan."), Plain(ChatGptSignIn.ManageUsage, delegate { Desk.OpenLink(ChatGptSignIn.UsageLink); }));
            more();
        }
        void SignIn(bool another)
        {
            Do(L("Tarayıcıda açılan sayfada giriş yap. Süzül burada bekliyor, parolanı görmez.", "Sign in on the page that opens in your browser. Süzül waits here and does not see your password."), delegate(CancellationToken c, Action<string> tell) { Desk.SignIn(tell, c, another); return null; });
        }

        // ---- keys --------------------------------------------------------------------------------------------------

        void KeyRows(string service)
        {
            string name = BrainNames.Title(service); StackPanel g = Group(L("API anahtarı", "API key")); ServiceRow(g, service); bool has = Desk.HasKey(service);
            if (has)
            {
                var b = new StackPanel { Orientation = Orientation.Horizontal };
                if (dropping)
                {
                    Button yes = Plain(L("Evet, sil", "Yes, delete"), delegate { dropping = false; Desk.DeleteKey(service); told = L("Anahtar bu bilgisayardan silindi. Hizmetin sayfasından da iptal edebilirsin.", "The key is deleted from this PC. You can also revoke it on the page of the service."); direct.Refresh(); Go(page); }); yes.SetResourceReference(Control.ForegroundProperty, "Danger");
                    b.Children.Add(yes); b.Children.Add(Left(Main(L("Vazgeç", "Cancel"), delegate { dropping = false; Go(page); })));
                }
                else
                {
                    b.Children.Add(Plain(L("Dene", "Test"), delegate { Do(L("Deneniyor", "Testing"), delegate(CancellationToken c, Action<string> tell) { Desk.CheckKey(service, null, c); return string.Format(L("Anahtar çalışıyor. {0} hazır.", "The key works. {0} is ready."), name); }); })); b.Children.Add(Left(Plain(L("Sil", "Delete"), delegate { dropping = true; told = null; Go(page); })));
                }
                b.IsEnabled = brainWork == null; Row(g, L("Anahtar kayıtlı", "The key is saved"), L("Windows onu yalnızca senin hesabın için açar. Bir daha gösterilmez.", "Windows opens it for your account only. It is not shown again."), b);
                if (!dropping && direct.Trouble != null && direct.Trouble.Trouble == ModelTrouble.Key) KeyBox(g, service, string.Format(L("Yeni {0} anahtarı", "New {0} key"), name));      // the saved one was refused: a new one takes its place
            }
            else
            {
                Rule(g); Note(g, string.Format(L("{0} anahtarını buraya yapıştır. Yalnızca bu bilgisayarda, Windows'un şifrelemesiyle saklanır ve yalnızca {0} hizmetine gönderilir.", "Paste your {0} key here. It is kept on this PC only, encrypted by Windows, and sent to {0} only."), name) + Settings.Gap + ModelServices.Cost(service), 14);
                KeyBox(g, service, string.Format(L("{0} anahtarı", "{0} key"), name)); Button get = Link(string.Format(L("{0} sayfasından anahtar al", "Get a key on the page of {0}"), name), ModelServices.KeyPage(service)); get.Margin = new Thickness(14, 0, 16, 12); g.Children.Add(get);
            }
            Working(g);
            StackPanel u = Group(L("Kullanım", "Usage")); if (has) ModelRow(u, service);
            CountRow(u, null, L("Anahtarla giden bütün istekler. Sen yazarken hazırlanan taslaklar da sayılır.", "Every request sent with a key. Drafts prepared while you type count too."), has ? Plain(L("Harcamanı gör", "See your spending"), delegate { Desk.OpenLink(BrainServices.SpendPage(service)); }) : null); LimitRow(u);
        }

        void KeyBox(StackPanel g, string service, string title)
        {
            var line = new DockPanel { Margin = new Thickness(16, 0, 16, 10) }; var box = new PasswordBox { MaxLength = 400, Style = Secret() }; AutomationProperties.SetName(box, title);
            Action save = delegate { string k = box.Password.Trim(); if (k.Length == 0) { box.Focus(); return; } SaveKey(service, k); }; Button ok = Main(L("Kaydet", "Save"), save); ok.VerticalAlignment = VerticalAlignment.Bottom; DockPanel.SetDock(ok, Dock.Right); line.Children.Add(Left(ok)); line.Children.Add(Named(box)); line.IsEnabled = brainWork == null; box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Try(save); } }; g.Children.Add(line);
        }

        void SaveKey(string service, string key)
        {
            Do(L("Anahtar deneniyor", "Testing the key"), delegate(CancellationToken c, Action<string> tell)
            {
                string after = string.Format(L("Anahtar çalışıyor ve kaydedildi. {0} hazır.", "The key works and is saved. {0} is ready."), BrainNames.Title(service));
                try { Desk.CheckKey(service, key, c); }
                catch (ModelException e) { if (e.Trouble == ModelTrouble.Offline || e.Trouble == ModelTrouble.Busy) after = L("Anahtar kaydedildi ama şu an denenemedi: ", "The key is saved, but could not be tested right now: ") + e.Message; else if (e.Trouble == ModelTrouble.Money || e.Trouble == ModelTrouble.Limit) after = L("Anahtar kaydedildi. ", "The key is saved. ") + e.Message; else throw; }      // a wrong key is not kept
                c.ThrowIfCancellationRequested(); Desk.SaveKey(service, key); return after;
            });
        }

        void LimitRow(StackPanel g)
        {
            var box = new TextBox { Text = BrainChoice.DailyLimit.ToString(CultureInfo.InvariantCulture), MaxLength = 6, Width = 88, HorizontalContentAlignment = HorizontalAlignment.Right }; box.SetResourceReference(FrameworkElement.StyleProperty, "Field");
            AutomationProperties.SetName(box, L("Günlük sınır, istek sayısı", "Daily limit, number of requests")); box.PreviewTextInput += delegate(object o, TextCompositionEventArgs e) { e.Handled = !e.Text.All(char.IsDigit); };
            Action take = delegate { int n; if (int.TryParse(box.Text, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n > 0) { if (n != BrainChoice.DailyLimit) { Change(delegate { BrainChoice.DailyLimit = n; }); direct.Refresh(); } } else box.Text = BrainChoice.DailyLimit.ToString(CultureInfo.InvariantCulture); };
            box.LostKeyboardFocus += delegate { Try(take); }; box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Try(take); } };
            Row(g, L("Günlük sınır", "Daily limit"), L("Bu kadar istekten sonra Süzül o gün başka istek göndermez ve sana söyler.", "After this many requests Süzül stops for the day and tells you."), box);
        }

        // ---- a server on this PC -------------------------------------------------------------------------------------

        void PlaceRows()
        {
            StackPanel g = Group(L("Model programı", "Model program")); string at = BrainChoice.Address; bool outside = LocalServer.Leaves(at) != null; Note(g, L("Süzül bir model indirmez. Ollama ya da LM Studio açıksa “Ara”ya bas, Süzül onu bulsun.", "Süzül does not download a model. If Ollama or LM Studio is open, press “Search” and Süzül finds it."), 14);
            var line = new DockPanel { Margin = new Thickness(16, 12, 16, 14) }; var box = new TextBox { Text = at, MaxLength = 200 }; box.SetResourceReference(FrameworkElement.StyleProperty, "Field"); AutomationProperties.SetName(box, L("Adres", "Address"));
            Action keep = delegate { string a = box.Text.Trim(); told = null; found = null; if (a.Length == 0) box.Focus(); else UseAddress(a); };
            Button look = Main(L("Ara", "Search"), delegate { found = null; Do(L("Bu bilgisayarda aranıyor", "Searching on this PC"), Look); }), use = Plain(L("Kullan", "Use"), keep);
            foreach (Button b in new[] { look, use }) { DockPanel.SetDock(b, Dock.Right); b.VerticalAlignment = VerticalAlignment.Bottom; line.Children.Add(Left(b)); } line.Children.Add(Named(box));
            box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; Try(keep); } }; line.IsEnabled = brainWork == null; g.Children.Add(line);
            if (found != null && found.Count > 1) foreach (BrainPlace p in found) { string a = p.Address; Choice(g, "place", p.Title, a, a == at, delegate { UseAddress(a); }); }
            // Most servers on a PC want no key, so the box only appears when this one asked for it.
            if (Desk.HasKey(BrainNames.Local)) Row(g, L("Anahtar kayıtlı", "The key is saved"), L("Yalnızca bu adrese gönderilir.", "It is sent to this address only."), Plain(L("Sil", "Delete"), delegate { Desk.DeleteKey(BrainNames.Local); told = null; direct.Refresh(); Go(page); }));
            else if (direct.Trouble != null && direct.Trouble.Trouble == ModelTrouble.Key) KeyBox(g, BrainNames.Local, L("Model programının anahtarı", "Key for the model program"));
            Working(g); StackPanel u = Group(L("Kullanım", "Usage")); ModelRow(u, BrainNames.Local); CountRow(u, outside ? BrainNames.Elsewhere : BrainNames.Local, outside ? L("Bu sunucuya giden istekler.", "The requests sent to this server.") : L("Para tutmaz. Hızı bilgisayarına bağlıdır.", "They cost nothing. The speed depends on your PC."), null); if (outside) LimitRow(u);
        }
        string Look(CancellationToken stop, Action<string> tell)
        {
            List<BrainPlace> l = Desk.Search(stop); if (l.Count == 0) return L("Çalışan bir model programı bulamadım. Programı açıp yeniden ara ya da adresini yaz.", "I found no model program running. Open one and search again, or type its address.");
            if (l.Count > 1) { found = l; return L("Birden çok program buldum. Birini seç.", "I found more than one program. Choose one."); }
            Root.Dispatcher.BeginInvoke(new Action(delegate { UseAddress(l[0].Address); })); return string.Format(L("Bulundu: {0}.", "Found: {0}."), l[0].Title);
        }

        /// <summary>An address outside of this PC gets a question of its own first; until the yes nothing is sent there.</summary>
        void UseAddress(string typed)
        {
            string why, a = LocalServer.Clean(typed, out why), before = BrainChoice.Address; if (a.Length == 0) { told = why; Go(page); return; }
            Change(delegate { BrainChoice.Address = a; }); if (!BrainChoice.Agreed(BrainServices.Agreement(BrainNames.Local))) { asked = BrainNames.Local; addressBefore = before; } direct.Apply(); if (asked == null) direct.Refresh(); Go(page);
        }
        void GiveBackAddress() { if (addressBefore == null) return; string a = addressBefore; addressBefore = null; Change(delegate { BrainChoice.Address = a; }); direct.Apply(); }

        // ---- what the services share ---------------------------------------------------------------------------------

        void CountRow(StackPanel g, string service, string note, FrameworkElement right) { TextBlock n = Row(g, "-", note, right); brainCount = (TextBlock)((StackPanel)n.Parent).Children[0]; brainCount.Tag = service; ShowCount(); }
        void ShowCount() { if (brainCount == null) return; var service = brainCount.Tag as string; int n = service == null ? direct.Count.Paid : direct.Count.Of(service); brainCount.Text = string.Format(L("Bugün {0} istek", n == 1 ? "{0} request today" : "{0} requests today"), n); }

        const int ModelsAtOnce = 7;
        void ModelRow(StackPanel g, string service)
        {
            List<ModelChoice> all = direct.Models; string id = BrainChoice.Model(service); ModelChoice mine = all == null ? null : all.FirstOrDefault(m => m.Id == id), best = all == null || all.Count == 0 ? null : all[0];
            string auto = best == null ? L("Süzül hızlı olanı seçer.", "Süzül picks a fast one.") : string.Format(L("Süzül seçti: {0}", "Süzül's choice: {0}"), best.Title); Action toggle = delegate { modelsShown = !modelsShown; modelFilter = ""; if (modelsShown && direct.Models == null) direct.Refresh(); Go(page); };
            Row(g, L("Model", "Model"), id.Length == 0 ? auto : mine == null ? id : mine.Title, Plain(modelsShown ? L("Kapat", "Close") : L("Değiştir", "Change"), toggle)); if (!modelsShown) return;
            if (all == null) { Note(g, L("Liste geliyor", "Getting the list"), 0); return; }
            var list = new StackPanel(); Action<string> pick = delegate(string m) { Change(delegate { BrainChoice.Model(service, m); }); modelsShown = false; direct.Refresh(); Go(page); };
            Action fill = delegate
            {
                list.Children.Clear(); if (modelFilter.Length == 0) Choice(list, "model", L("Süzül seçsin", "Let Süzül choose"), best == null ? L("Hızlı bir model alır.", "It picks a fast model.") : string.Format(L("Şimdi: {0}. Daha iyisi çıkınca ona geçer.", "Now: {0}. It switches when there is a better one."), best.Title), id.Length == 0, delegate { pick(""); });
                List<ModelChoice> fit = all.Where(m => modelFilter.Length == 0 || TextTools.Norm(m.Title + " " + m.Id).Contains(TextTools.Norm(modelFilter))).ToList();
                foreach (ModelChoice m in fit.Take(ModelsAtOnce)) { string at = m.Id; Choice(list, "model", m.Title.Length > 0 ? m.Title : at, at + (m.SeesPictures ? "" : L(" · ekran resimlerini göremez", " · cannot see pictures of the screen")), at == id, delegate { pick(at); }); }
                if (fit.Count > ModelsAtOnce || fit.Count == 0) { if (list.Children.Count > 0) Rule(list); Note(list, fit.Count == 0 ? L("Bu adla bir model yok.", "There is no model with that name.") : string.Format(L("{0} model daha var. Aramak için yukarıya yaz.", "There are {0} more. Type above to search."), fit.Count - ModelsAtOnce), 12); }
            };
            if (all.Count > ModelsAtOnce) { var box = new TextBox { Text = modelFilter, MaxLength = 60 }; box.SetResourceReference(FrameworkElement.StyleProperty, "Field"); AutomationProperties.SetName(box, L("Model ara", "Search models")); box.TextChanged += delegate { modelFilter = box.Text.Trim(); fill(); }; FrameworkElement named = Named(box); named.Margin = new Thickness(16, 0, 16, 14); g.Children.Add(named); }
            Rule(g); g.Children.Add(list); fill();
        }

        void ShowState()
        {
            if (brainState == null) return; string service = BrainChoice.Service; bool waiting; string codex = CodexState(out waiting); bool on = direct.Well && codex == null; ModelException bad = direct.Trouble; string t = on ? L("Hazır", "Ready") : waiting ? L("Hazırlanıyor", "Getting ready") : L("Hazır değil", "Not ready");
            brainNote.Text = on ? Tongue.Spaced(string.Format(L("Bilinen kısa komutları Süzül kendi yapar, geri kalanını {0} planlar.", "Süzül does short, known commands by itself; {0} plans the rest."), service == BrainNames.Local ? L("bu model", "this model") : BrainNames.Title(service))) : codex ?? (bad != null ? bad.Message.TrimEnd() + (bad.Message.Length > 0 && ".?!。？！".IndexOf(bad.Message.TrimEnd().Last()) < 0 ? Settings.Dot : "") : service == "chatgpt" ? L("Önce hesabına bağlan.", "Connect your account first.") : service == BrainNames.Local ? L("Model programına bakılıyor.", "Checking the model program.") : L("Önce anahtarını ekle.", "Add your key first."));
            if (brainState.Text == t) return; brainState.Text = t; Dot(brainDot, on); if (brainWas != null && brainWas != service + t) ScreenReader.Say(brainState); brainWas = service + t;
        }

        /// <summary>What decides which rows there are. While it stays the same only the texts are renewed, so nothing is taken from under the hands of the user.</summary>
        string Signature() { return direct == null ? "" : BrainChoice.Service + "|" + (direct.Models == null ? -1 : direct.Models.Count) + "|" + (direct.Model != null && direct.Trouble == null && direct.Well) + "|" + (direct.Trouble == null ? "" : direct.Trouble.Trouble.ToString()) + CodexSignature(); }
        internal void BrainChanged()
        {
            if (page != "claude" || !BrainNames.IsDirect(BrainChoice.Service) || asked != null) return;
            bool typing = Controls().Any(c => c.IsKeyboardFocusWithin && (c is TextBox || c is PasswordBox)); if (Signature() != brainSeen && !typing && brainWork == null) { Go(page); return; }
            ShowState(); ShowCount(); ShowUse();
        }

        // ---- work that takes a while -----------------------------------------------------------------------------------

        /// <summary>Sign in, test, search: away from the interface, with a word about it and a way to stop. work returns what is told afterwards.</summary>
        void Do(string telling, Func<CancellationToken, Action<string>, string> work)
        {
            if (brainWork != null) return; var stop = brainWork = new CancellationTokenSource(); told = telling; Go(page);
            ThreadPool.QueueUserWorkItem(delegate
            {
                string after; try { after = work(stop.Token, delegate(string s) { Root.Dispatcher.BeginInvoke(new Action(delegate { if (brainWork == stop) { told = s; ShowTold(); } })); }); }
                catch (OperationCanceledException) { after = null; } catch (ModelException e) { after = e.Message; }
                catch (Exception e) { ErrorLog.Write("brain settings", e); after = L("Olmadı, hata kaydedildi.", "That did not work. The error was logged."); }
                Root.Dispatcher.BeginInvoke(new Action(delegate { if (brainWork != stop) return; brainWork = null; told = after; direct.Refresh(); if (page == "claude") Go(page); }));
            });
        }
        void StopWork() { if (brainWork == null) return; brainWork.Cancel(); brainWork = null; told = null; }
        void ShowTold() { if (brainTold == null || brainTold.Text == told) return; brainTold.Text = told ?? ""; ScreenReader.Say(brainTold); }

        /// <summary>What is going on or has just happened, below the rows it belongs to.</summary>
        void Working(StackPanel g)
        {
            if (told == null) return; if (g.Children.Count > 0) Rule(g); var line = new DockPanel { Margin = new Thickness(16, 12, 16, 12) };
            if (brainWork != null) { Button b = Plain(L("Vazgeç", "Cancel"), delegate { StopWork(); Go(page); }); b.VerticalAlignment = VerticalAlignment.Center; DockPanel.SetDock(b, Dock.Right); line.Children.Add(Left(b)); }
            brainTold = Text(told, "Body"); brainTold.VerticalAlignment = VerticalAlignment.Center; AutomationProperties.SetLiveSetting(brainTold, AutomationLiveSetting.Polite); line.Children.Add(brainTold); g.Children.Add(line); ScreenReader.Say(brainTold);
        }

        /// <summary>A box with its name above it, for the eye as well.</summary>
        static FrameworkElement Named(Control box) { var p = new StackPanel(); TextBlock n = Text(AutomationProperties.GetName(box), "Note"); n.Margin = new Thickness(0, 0, 0, 4); p.Children.Add(n); p.Children.Add(box); return p; }
        static Button Spaced(Button b) { b.Margin = new Thickness(0, 0, 8, 8); return b; }
        static Button Left(Button b) { b.Margin = new Thickness(8, 0, 0, 0); return b; }
        Button Link(string text, string address) { var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left }; b.SetResourceReference(FrameworkElement.StyleProperty, "LinkButton"); b.Click += delegate { Try(delegate { Desk.OpenLink(address); }); }; return b; }

        static Style secret;
        /// <summary>The look of "Field" for a box that shows dots only.</summary>
        static Style Secret()
        {
            return secret ?? (secret = (Style)XamlReader.Parse(@"<Style xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation"" xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"" TargetType=""PasswordBox"">
<Setter Property=""FontFamily"" Value=""{DynamicResource TextFont}""/><Setter Property=""FontSize"" Value=""14""/><Setter Property=""Foreground"" Value=""{DynamicResource Ink}""/><Setter Property=""CaretBrush"" Value=""{DynamicResource Ink}""/><Setter Property=""SelectionBrush"" Value=""{DynamicResource Fill}""/><Setter Property=""MinHeight"" Value=""36""/>
<Setter Property=""Template""><Setter.Value><ControlTemplate TargetType=""PasswordBox""><Border x:Name=""Face"" CornerRadius=""9"" Background=""{DynamicResource Page}"" BorderBrush=""{DynamicResource Soft}"" BorderThickness=""1"" Padding=""10,0,10,1""><ScrollViewer x:Name=""PART_ContentHost"" VerticalAlignment=""Center"" Focusable=""False""/></Border>
<ControlTemplate.Triggers><Trigger Property=""IsKeyboardFocused"" Value=""True""><Setter TargetName=""Face"" Property=""BorderBrush"" Value=""{DynamicResource Focus}""/><Setter TargetName=""Face"" Property=""BorderThickness"" Value=""2""/><Setter TargetName=""Face"" Property=""Padding"" Value=""9,0,9,1""/></Trigger><Trigger Property=""IsEnabled"" Value=""False""><Setter TargetName=""Face"" Property=""Opacity"" Value=""0.45""/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>"));
        }
    }
}
