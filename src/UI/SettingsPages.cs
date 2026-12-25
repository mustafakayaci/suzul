// The pages of the settings. They are built from a few pieces (a group, a row, a switch ...) that each system has in its own SettingsWindow.cs. Every switch says in one honest sentence what it does.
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
        // ---- pages -------------------------------------------------------------------------------------------------

        void General()
        {
            Settings s = Settings.Current; StackPanel g = Group(null);
            Row(g, L("Dil", "Language"), L("Süzül'ün yazdığı ve dinlediği dil.", "The language Süzül writes and listens in."), Segments(Tongue.All.Select(t => t.Code).ToArray(), Tongue.All.Select(t => t.Name).ToArray(), s.Language, delegate(string v) { Change(delegate(Settings c) { c.Language = v; }); FillNav(); Go(page); })); string reading = WindowsParts.NoReading; if (reading != null) Note(g, reading);
            bool start = s.StartWithWindows; string trouble = null; try { start = StartupEntry.Exists; } catch (SecurityException x) { trouble = x.Message; } catch (UnauthorizedAccessException x) { trouble = x.Message; } if (trouble != null) Problem(trouble);
            Row(g, L("Windows ile başlat", "Start with Windows"), L("Oturum açınca Süzül kendiliğinden gelir. Yalnızca senin hesabın için ayarlanır.", "Süzül opens when you sign in. Set for your account only."), Switch(start, delegate(bool on)
            {
                StartupEntry.Set(on); Change(delegate(Settings c) { c.StartWithWindows = on; });
            }));
            if (options.ResetBarPlace != null) Row(g, L("Çubuğun yeri", "Bar position"), L("Çubuğu sürükleyerek istediğin yere koyabilirsin.", "Drag the bar to wherever you like it."), Segments(new[] { "top", "bottom" }, new[] { L("Üstte", "Top"), L("Altta", "Bottom") }, options.BarMoved() ? "" : s.BarAt, delegate(string v) { Change(delegate(Settings c) { c.BarAt = v; }); options.ResetBarPlace(); }));
            StackPanel w = Group(L("Karakter", "Character")); Note(w, L("Süzül iş yaparken çizginin üstünde kim olsun?", "Who rides the line while Süzül works?"));
            picker = new CharacterPicker(s.Character, delegate(string v) { Try(delegate { Change(delegate(Settings c) { c.Character = v; }); }); }); picker.Root.Margin = new Thickness(16, 0, 16, 14); w.Children.Add(picker.Root);
            Row(w, L("Yılbaşı şapkası", "New Year hat"), L("Otomatikte 15 Aralık ile 6 Ocak arasında takar. Beklerken arada bir kar da yağar.", "On Automatic, it is worn from December 15 to January 6. Now and then a little snow falls while it waits."), Segments(new[] { "auto", "always", "off" }, new[] { L("Otomatik", "Automatic"), L("Her zaman", "Always"), L("Kapalı", "Off") }, s.Hat, delegate(string v) { Change(delegate(Settings c) { c.Hat = v; }); if (picker != null) picker.Repaint(); }));
            Row(w, L("Beklerken hareket etsin", "Move while waiting"), L("Boş kalınca çizgi hafifçe salınır, arada bir kıpırdar, bilgisayardan uzaklaşınca uyur. Windows animasyonları kapalıysa hiç kıpırdamaz.", "With nothing to do, the line sways a little, moves now and then, and sleeps when you are away. With Windows animations off, it never moves."), Switch(s.MoveWhileWaiting, delegate(bool on) { Change(delegate(Settings c) { c.MoveWhileWaiting = on; }); }));
            StackPanel a = Group(L("Cevaplar", "Answers"));
            Row(a, L("Cevapları kutuda göster", "Show answers on a card"), L("Süzül'ün söyledikleri ekranın önünde, işini en az kapatan yerde çıkar. Kapalıyken yalnızca çubukta görünür.", "What Süzül says appears on the screen, where it covers the least. When off, it appears only in the bar."), Switch(s.AnswerCard, delegate(bool on) { Change(delegate(Settings c) { c.AnswerCard = on; }); Go(page); }));
            if (s.AnswerCard)
            {
                Row(a, L("Ben kapatana kadar kalsın", "Keep it until I close it"), L("Kapalıyken okuma süresi dolunca kendiliğinden gider.", "When off, it closes after the time it takes to read."), Switch(s.AnswerStays, delegate(bool on) { Change(delegate(Settings c) { c.AnswerStays = on; }); }));
                if (options.ResetCardPlaces != null) Row(a, L("Kutunun yeri", "Card position"), L("Süzül yeri kendisi seçer. Kutuyu sürüklersen o programda yerini hatırlar.", "Süzül finds the place. Drag the card, and it remembers its place in that program."), Plain(L("Kendisi seçsin", "Let it choose"), delegate { Try(options.ResetCardPlaces); }));
            }
            StackPanel k = Group(L("Kısayollar", "Shortcuts"));
            Row(k, L("Çubuğu aç ve yaz", "Open the bar and type"), null, KeysOf(OpenKeys)); Row(k, L("Dinlemeyi aç, kapat", "Start or stop listening"), null, KeysOf(ListenKeys)); Row(k, L("Çalışan işi durdur", "Stop what is running"), null, KeysOf("Esc")); Row(k, L("Önceki komutlar", "Earlier commands"), null, KeysOf(L("Yukarı", "Up"), L("Aşağı", "Down")));
        }

        void Voice()
        {
            Settings s = Settings.Current; IVoice v = options.Voice == null ? null : options.Voice(); bool ok = v != null && v.Available;
            StackPanel g = Group(null);
            Row(g, L("Konuşma tanıma", "Speech recognition"), ok ? L("Sesin bu bilgisayarda yazıya çevrilir. Ses kaydı saklanmaz ve hiçbir yere gönderilmez.", "Your voice is turned into text on this PC. The recording is not kept and not sent anywhere.") : (v == null || string.IsNullOrEmpty(v.Problem) ? L("Ses henüz hazır değil.", "Voice is not ready yet.") : v.Problem), State(ok, ok ? L("Hazır", "Ready") : L("Hazır değil", "Not ready")));
            Row(g, L("Eller serbest", "Hands-free"), L("Mikrofon açık kalır ve komuttan sonra yeniden dinler. Kapalıyken yalnızca sen isteyince dinler.", "The microphone stays on and listens again after each command. When off, it listens only when you ask."), Switch(s.HandsFree, delegate(bool on) { Change(delegate(Settings c) { c.HandsFree = on; }); Go(page); }));
            if (s.HandsFree) Row(g, L("Yalnızca adımı duyunca dinle", "Listen only for my name"), L("Eller serbestken yalnızca “Süzül” ile başlayan ya da biten cümleler komut olur. Diğerleri bilgisayarından çıkmaz. Küçük ses modeli adımı bazen kaçırabilir.", "In hands-free listening only sentences that begin or end with “Süzül” are commands. The others never leave your PC. The small speech model may sometimes miss the name."), Switch(s.WakeName, delegate(bool on) { Change(delegate(Settings c) { c.WakeName = on; }); }));
            Row(g, L("Açılışta dinle", "Listen when Süzül starts"), L("Süzül açılır açılmaz mikrofonu açar.", "The microphone is on from the beginning."), Switch(s.ListenOnStart, delegate(bool on) { Change(delegate(Settings c) { c.ListenOnStart = on; }); }));
            Row(g, L("Cevapları sesli oku", "Read replies aloud"), L("Okurken seni dinlemez. Esc ya da dinleme kısayolu susturur.", "It does not listen while it speaks. Esc or the listening key silences it."), Switch(s.SpeakReplies, delegate(bool on) { Change(delegate(Settings c) { c.SpeakReplies = on; }); })); string silent = WindowsParts.NoVoice; if (silent != null) Note(g, silent);
            Row(g, L("Zamanlayıcı sesi", "Timer sound"), L("Bir zamanlayıcının, hatırlatmanın ya da saatli komutun vakti gelince ve izlediği iş bitince yumuşak bir ses çalar.", "Plays a soft sound when a timer, reminder or planned command is due, and when something it watches is done."), Switch(s.TimerSound, delegate(bool on) { Change(delegate(Settings c) { c.TimerSound = on; }); }));
            NameRows();
            StackPanel m = Group(L("Gelişmiş", "Advanced")); bool own = !string.IsNullOrEmpty(s.Model);
            var b = new StackPanel { Orientation = Orientation.Horizontal }; b.Children.Add(Plain(L("Dosya seç", "Choose file"), PickModel)); if (own) { Button d = Plain(L("Varsayılan", "Default"), delegate { Change(delegate(Settings c) { c.Model = ""; }); Go(page); }); d.Margin = new Thickness(8, 0, 0, 0); b.Children.Add(d); }
            Row(m, L("Ses modeli", "Voice model"), own ? s.Model : L("Süzül ile gelen model kullanılıyor. Başka bir Whisper modelin varsa seçebilirsin.", "The model that comes with Süzül is used. You can choose another Whisper model."), b);
        }

        void PickModel() { PickFile(L("Whisper modeli", "Whisper model"), ".bin", delegate(string file) { Change(delegate(Settings c) { c.Model = file; }); Go(page); }); }

        void Mouse()
        {
            Settings s = Settings.Current; StackPanel g = Group(L("Tıklama biçimi", "How it clicks"));
            Action<string> set = delegate(string v) { Change(delegate(Settings c) { c.Mouse = v; }); };
            Choice(g, "mouse", L("Gerçek fare", "Real pointer"), L("İşaretçi hedefe süzülür ve tıklar. Her programda çalışır. Sen fareyi oynatırsan durup bekler.", "The pointer glides to the target and clicks. Works in every program. It waits while you move the mouse."), s.Mouse == "real", delegate { set("real"); });
            Choice(g, "mouse", L("Sessiz", "Quiet"), L("Düğmelere Windows üzerinden basar, fareni yerinden oynatmaz. Bazı programlar bunu desteklemez.", "Presses buttons through Windows and leaves your pointer alone. Some programs do not support this."), s.Mouse != "real", delegate { set("quiet"); });
            StackPanel q = Group(L("Hız", "Speed"));
            var v2 = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Width = 60, TextAlignment = TextAlignment.Right }; Dress(v2, "Label");
            var sl = new Slider { Minimum = 0, Maximum = 300, TickFrequency = 10, IsSnapToTickEnabled = true, SmallChange = 10, LargeChange = 50, Value = s.GlideMs, Width = 168 }; DressSlider(sl); Action show = delegate { v2.Text = (int)sl.Value + " ms"; }; show();
            sl.ValueChanged += delegate { show(); Settings.Current.GlideMs = (int)sl.Value; saveSoon.Stop(); saveSoon.Start(); };
            var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(sl); p.Children.Add(v2);
            Row(q, L("Süzülme süresi", "Glide time"), L("İşaretçinin hedefe varma süresi. 0 anında demektir.", "How long the pointer takes to reach its target. 0 means at once."), p); AutomationProperties.SetName(sl, L("Süzülme süresi", "Glide time"));
            Row(q, L("Program komutları", "Program commands"), L("Premiere, After Effects, Photoshop ve benzerlerinde “buradan kes” gibi komutları programın kendi kısayollarıyla hemen yapar. Kısayolları değiştirdiysen kapat, o zaman " + BrainNames.Within + " yapar.", "In Premiere, After Effects, Photoshop and others, commands such as “cut here” are done at once with the usual shortcuts. Turn it off if you changed your shortcuts; " + BrainNames.Within + " then does them."), Switch(s.ProgramCommands, delegate(bool on) { Change(delegate(Settings c) { c.ProgramCommands = on; }); }));
            Row(q, L("Erken düşünmeye başla", "Start thinking early"), L("Sen cümleyi bitirirken " + BrainNames.Within + " düşünmeye başlar. Vazgeçtiğin taslaklar da " + BrainNames.To + " gitmiş olabilir.", BrainNames.Now + " starts thinking while you finish the sentence. Drafts you give up may have reached " + BrainNames.Within + " already."), Switch(s.PrepareEarly, delegate(bool on) { Change(delegate(Settings c) { c.PrepareEarly = on; }); }));
        }

        void Privacy()
        {
            Settings s = Settings.Current;
            StackPanel a = Group(L("Süzül'ün beynine gidenler", "What goes to Süzül's brain"));
            string talk = !BrainNames.IsDirect(s.Brain) ? null : L("Son komutların (en çok 12) ve onlar için yapılan adımlar, söz birbirine bağlansın diye. On dakika sessizlikten sonra unutulur", "Your last commands (12 at most) and the steps done for them, so that you can refer back to them. Forgotten after ten quiet minutes");
            Lines(a, true, L("Bir komut " + BrainNames.To + " sorulduğunda: yazdığın ya da söylediğin sözler", "When a command needs " + BrainNames.Within + ": the words you typed or said"), L("Çalıştığın pencerenin adı, düğme ve alan adları", "The title of the window you work in, its button and field names"), L(BrainNames.Now + " ekrana bakmak isterse o pencerenin resmi", "A picture of that window, if " + BrainNames.Within + " asks to look"), L("Seçtiğin ya da resimden okuttuğun yazı, onunla ilgili bir komut verince", "Text you selected or had read from a picture, with a command about it"), L("Bana gösterdiğin bir işte takılırsam: o işin kalan adımları ve içindeki yazılar", "If I get stuck in a job you showed me: the steps that are left and the text in them"), talk);
            Note(a, BrainServices.WhereTo(s.Brain));
            StackPanel b = Group(L("Bu bilgisayarda kalanlar", "What stays on this PC"));
            Lines(b, false, L("Ses kaydın", "Your voice recording"), L("Parola alanları ve engellediğin programlar", "Password fields and the programs you block"), L("Hafıza ve ayarlar", "Memory and settings"), L("Kopyaladıkların ve öğrettiğin kelimeler", "What you copy and the words you taught"), L("ChatGPT girişin ve API anahtarların, Windows'un şifrelemesiyle. Her biri yalnızca ait olduğu hizmete gösterilir", "Your ChatGPT sign-in and API keys, encrypted by Windows. Each is only shown to the service it belongs to"));
            StackPanel r = Group(L("Ekran", "Screen"));
            Row(r, L("Ekrandaki yazıyı oku", "Read text on screen"), L("Düğmelerini Windows'a bildirmeyen programlarda yazılar resimden okunur. Okuma bu bilgisayarda yapılır, bulunan yazılar komutla birlikte " + BrainNames.To + " gidebilir.", "For programs that do not tell Windows about their buttons, text is read from the picture. This happens on this PC; the text found may go to " + BrainNames.Within + " with a command."), Switch(s.ReadPixels, delegate(bool on) { Change(delegate(Settings c) { c.ReadPixels = on; }); }));
            CopyRows();
            StackPanel q = Group(L("Güvenlik", "Safety"));
            Row(q, L("Önce sorar", "Asks first"), L("Gönderme, silme, ödeme, satın alma, yayınlama, kaldırma ve birden çok pencereyi kapatma.", "Sending, deleting, paying, buying, publishing, uninstalling, and closing more than one window."), null);
            Row(q, L("Hiç dokunmaz", "Never touches"), L("Parola alanları, komut pencereleri, kayıt defteri, parola yöneticileri, Windows Güvenliği ve Claude'un kendisi.", "Password fields, terminals, the registry editor, password managers, Windows Security, and Claude itself."), null);
            StackPanel p = Group(L("Engellenen programlar", "Blocked programs")); Note(p, L("Süzül bu programlara dokunmaz ve içlerini " + BrainNames.To + " göstermez. Program dosyasının adını yaz, örneğin outlook.", "Süzül does not touch these programs or show them to " + BrainNames.Within + ". Type the name of the program file, for example outlook."));
            var chips = new WrapPanel { Margin = new Thickness(16, 12, 16, 0) };
            foreach (string n in s.BlockedPrograms) chips.Children.Add(Chip(n)); if (s.BlockedPrograms.Count > 0) p.Children.Add(chips);
            var add = new DockPanel { Margin = new Thickness(16, 12, 16, 16) }; var box = new TextBox { MaxLength = 80 }; Dress(box, "Field"); AutomationProperties.SetName(box, L("Program adı", "Program name"));
            Action go = delegate { string n = CleanProgram(Of(box)); if (n.Length == 0) return; Change(delegate(Settings c) { c.BlockedPrograms = With(c.BlockedPrograms, n); }); Go(page); programBox.Focus(); }; programBox = box;
            Button ok = Plain(L("Engelle", "Block"), go); ok.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(ok, Dock.Right); add.Children.Add(ok); add.Children.Add(box); box.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; go(); } }; p.Children.Add(add);
        }

        void Claude()
        {
            StackPanel g = Group(null); FrameworkElement st = State(false, ""); stateText = (TextBlock)((StackPanel)st).Children[1]; stateDot = (Ellipse)((StackPanel)st).Children[0];
            Row(g, L("Durum", "Status"), L("Kısa, bilinen komutlar Claude olmadan da çalışır. Geri kalanını Claude planlar.", "Short, known commands work without Claude. Claude plans everything else."), st); ShowBrain(connected ?? false, false); AskBrain(); if (options.BrainConnected != null) poll.Start();
            string text = options.ConnectText(); StackPanel h = Group(L("Bağlamak için", "To connect"));
            Step(h, 1, L("Düğmeye bas. Claude açılır, gereken metin kutuda hazır durur.", "Press the button. Claude opens with the text already in its box.")); Step(h, 2, L("Metni gönder. Bu son dokunuşu senin yerine kimse yapamaz. Claude klasör sorarsa istediğini seç, izin sorarsa onayla.", "Send the text. Only you can make this last press. If Claude asks for a folder, choose any; if it asks for permission, allow it.")); Step(h, 3, L("Burada “Bağlı” yazınca hazırsın. Komut vermediğinde Claude uyur ve üyeliğinden bir şey harcamaz. Claude açık kaldıkça bağlantı sürer.", "When this page says “Connected”, you are ready. While you say nothing, Claude sleeps and uses none of your plan. The connection lasts while Claude stays open."));
            var told = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 16, 12), }; Dress(told, "Note"); Seen(told, false); AutomationProperties.SetLiveSetting(told, AutomationLiveSetting.Polite); Action<string> tell = delegate(string s) { told.Text = s; Seen(told, true); ScreenReader.Say(told); };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 12, 16, 12) }; row.Children.Add(Main(L("Claude'u aç ve bağla", "Open Claude and connect"), delegate { tell(ConnectClaude.Press(text)); })); Button copy = Plain(L("Metni kopyala", "Copy the text"), delegate { ConnectClaude.Copy(text); tell(L("Kopyalandı. Claude'da yeni bir Code oturumuna yapıştırıp gönder.", "Copied. Paste it into a new Code session in Claude and send it.")); }); copy.Margin = new Thickness(8, 0, 0, 0); row.Children.Add(copy); h.Children.Add(row); h.Children.Add(told);
            var box = new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 0, 16, 16), FontSize = 13 }; Dress(box, "Field"); box.Padding = new Thickness(0, 8, 0, 8); AutomationProperties.SetName(box, L("Gönderilecek metin", "The text to send")); h.Children.Add(box);
            Loose(L("Süzül API anahtarı istemez ve parolanı görmez. Kendi Claude üyeliğinin kullanım sınırları geçerlidir.", "Süzül asks for no API key and never sees your password. The usage limits of your own Claude plan apply."));
        }

        void AskBrain()
        {
            if (options.BrainConnected == null) return; int f = fill;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool on = false; Exception bad = null; try { on = options.BrainConnected(); } catch (Exception x) { bad = x; }
                Later((delegate { if (bad != null) { poll.Stop(); Problem(bad.Message); } else { connected = on; if (f == fill) ShowBrain(on, true); } }));
            });
        }
        void ShowBrain(bool on, bool tell) { if (stateText == null) return; string t = on ? L("Bağlı", "Connected") : L("Bağlı değil", "Not connected"); if (stateText.Text == t) return; stateText.Text = t; Dot(stateDot, on); if (tell) ScreenReader.Say(stateText); }

        void MemoryPage()
        {
            if (options.Routines != null) RoutineRows();
            SavedRows();
            StackPanel g = Group(L("Öğrenilen yollar", "Learned ways"));
            Row(g, L("Öğrenilenleri hatırla", "Remember what was learned"), L("" + BrainNames.Now + " ile bulunan ve sorunsuz biten yollar saklanır. Aynı komut bir sonraki sefer " + BrainNames.To + " sorulmadan, hemen çalışır.", "Ways that " + BrainNames.Within + " found and that worked are kept. The same command then runs at once, without asking " + BrainNames.Within + "."), Switch(Settings.Current.Memory, delegate(bool on) { Change(delegate(Settings c) { c.Memory = on; }); }));
            if (options.MemoryCount == null) return;
            var right = new StackPanel { Orientation = Orientation.Horizontal }; countText = Row(g, L("Kayıtlı komutlar", "Saved commands"), L("Sayılıyor", "Counting"), right); FillClear(right);
            Loose(L("Hafıza yalnızca bu bilgisayarda durur. İçinde komutların ve onlara ait adımlar vardır; yazdırdığın metinler de bu adımlarda geçebilir.", "Memory stays on this PC only. It holds your commands and their steps; text you had typed for you can be part of those steps.")); Count();
        }

        void RoutineRows()
        {
            StackPanel r = Group(L("Kendi komutların", "Your own commands")); List<Routine> all = options.Routines();
#if MAC
            Note(r, L("Yeni bir komut öğretmek için söyle: “iş modu dediğimde Chrome ve Spotify'ı aç”.", "To teach a new one, say: “when I say work mode, open Chrome and Spotify”."), 15);
#else
            Note(r, L("Yeni bir komut öğretmek için söyle: “iş modu dediğimde Chrome ve Spotify'ı aç”. Ya da “beni izle, öğren” de ve işi bir kez yap.", "To teach a new one, say: “when I say work mode, open Chrome and Spotify”. Or say “watch me and learn” and do it once."), 15);
#endif
            foreach (Routine one in all)
            {
                string name = one.Name; Button b = Plain(L("Sil", "Delete"), delegate { Try(delegate { options.DeleteRoutine(name); }); Go(page); }); AutomationProperties.SetName(b, L("Sil: ", "Delete: ") + name); if (options.ShareRoutine == null) { Row(r, name, one.Does, b); continue; }
                Button s = Plain(L("Paylaş", "Share"), delegate { options.ShareRoutine(name); }); AutomationProperties.SetName(s, L("Paylaş: ", "Share: ") + name); b.Margin = new Thickness(8, 0, 0, 0); var both = new StackPanel { Orientation = Orientation.Horizontal }; both.Children.Add(s); both.Children.Add(b); Row(r, name, one.Does, both);
            }
            if (options.AddRoutine != null) Row(r, L("Birinden gelen komut", "A command from somebody else"), L("Paylaş dediğinde bir komut masaüstüne dosya olur. Sana gelen dosyayı buradan ekle: önce bütün adımlarını görürsün.", "Share turns a command into a file on your desktop. Add a file that was sent to you here; you see all of its steps first."), Plain(L("Dosyadan ekle", "Add from a file"), delegate { PickFile(L("Süzül komutu", "Süzül command"), JobSharing.Ending, options.AddRoutine); }));
        }

        void FillClear(StackPanel right)
        {
            right.Children.Clear();
            if (options.ClearMemory == null) return;
            if (!asking) { right.Children.Add(Plain(L("Hepsini sil", "Delete all"), delegate { asking = true; FillClear(right); ((Button)right.Children[1]).Focus(); })); return; }
            Button yes = Plain(L("Evet, sil", "Yes, delete"), delegate { asking = false; FillClear(right); Background(options.ClearMemory, Count); }), no = Main(L("Vazgeç", "Cancel"), delegate { asking = false; FillClear(right); }); Red(yes); no.Margin = new Thickness(8, 0, 0, 0); right.Children.Add(yes); right.Children.Add(no);
        }

        void Count() { int n = 0, f = fill; Background(delegate { n = options.MemoryCount(); }, delegate { if (f == fill && countText != null) countText.Text = n == 0 ? L("Henüz öğrenilmiş komut yok.", "Nothing learned yet.") : string.Format(n == 1 ? L("{0} komut öğrenildi.", "{0} command learned.") : L("{0} komut öğrenildi.", "{0} commands learned."), n); }); }

        void About()
        {
            StackPanel g = Group(null); var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 20, 20, 20) }; top.Children.Add(mark = new SuzulMark { Width = 72, Height = 72 });
            var t = new StackPanel { Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; TextBlock n = Text("Süzül", "Title"); n.FontSize = 24; n.LineHeight = 30; t.Children.Add(n); Version v = Assembly.GetExecutingAssembly().GetName().Version; t.Children.Add(Text(string.Format(L("Sürüm {0}", "Version {0}"), v.Major + "." + v.Minor + "." + v.Build), "Note")); top.Children.Add(t); g.Children.Add(top); Rule(g);
            Note(g, L("Süzülmek, kanat çırpmadan havada ilerlemektir. Süzül de bilgisayarda işini böyle yapsın diye yazıldı: sen söylersin, o sessizce götürür.", "In Turkish, süzül means glide: to move through the air without beating your wings. You say it, and it quietly carries it there."), 14);
            if (options.LookForUpdate != null && !string.IsNullOrEmpty(options.ProjectUrl))
            {
                StackPanel u = Group(L("Yeni sürümler", "New versions")); Row(u, L("Yeni sürümü haber ver", "Tell me about new versions"), L("Günde bir kez GitHub'daki sayfasına bakar, yenisi çıktıysa bir kez söyler. Senin ya da bilgisayarın hakkında bir şey göndermez. Kendiliğinden bir şey indirmez.", "Looks at its page on GitHub once a day and tells you once when there is a new one. It sends nothing about you or your PC, and downloads nothing by itself."), Switch(Settings.Current.TellUpdates, delegate(bool on) { Change(delegate(Settings c) { c.TellUpdates = on; }); }));
                TextBlock said = null; int f = fill; Button look = Plain(L("Şimdi bak", "Look now"), delegate { string s = null; said.Text = L("GitHub'a bakıyorum", "Looking at GitHub"); Background(delegate { s = options.LookForUpdate(); }, delegate { if (f == fill) { said.Text = s; ScreenReader.Say(said); } }); }); said = Row(u, L("Sende olan sürüm", "The version you have"), v.Major + "." + v.Minor + "." + v.Build, look); AutomationProperties.SetLiveSetting(said, AutomationLiveSetting.Polite);
            }
            StackPanel d = Group(null); Row(d, L("Verilerin", "Your data"), Settings.Home, Plain(L("Klasörü aç", "Open folder"), delegate { Process.Start(new ProcessStartInfo(Settings.Home) { UseShellExecute = true }); }));
            Row(d, L("Kaynak kodu", "Source code"), L("Süzül'ün bütün kodu herkese açıktır. Anthropic, OpenAI ya da Google ile bağlantılı değildir; Claude, ChatGPT ve Gemini onların markalarıdır.", "All of Süzül's code is public. It is not a product of Anthropic, OpenAI or Google; Claude, ChatGPT and Gemini are their trademarks."), string.IsNullOrEmpty(options.ProjectUrl) ? null : Plain(L("Sayfasını aç", "Open its page"), delegate { Process.Start(new ProcessStartInfo(options.ProjectUrl) { UseShellExecute = true }); }));
            Row(d, L("Lisans ve hata bildirimi", "License and bug reports"), L("Kişisel kullanıma ücretsiz, ticari kullanıma kapalı (PolyForm Noncommercial 1.0.0). Sorun bildirirken veri klasöründeki errors.log dosyası işe yarar; göndermeden önce içine bir göz at.", "Free for personal use, not for commercial use (PolyForm Noncommercial 1.0.0). The file errors.log in the data folder helps with bug reports; look through it before you send it."), null);
        }
    }
}
