// Connects what has to do with words: learned names, copied texts and the text in pictures. And their part of the settings.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Suzul
{
    static class TextParts
    {
        /// <summary>Call once, before the first command. The returned action ends them.</summary>
        public static Action Start(Helpers helpers, Intents intents, Assistant assistant, Hands hands, VoiceLoop voice, Eyes eyes, ScreenSampler sampler, Dispatcher ui, SettingsOptions options)
        {
            var names = new NameBook { Follow = helpers.Follow, Connected = delegate { return assistant.BrainConnected; } }; names.IsCommand = delegate(string s) { return NameBook.Means(s, intents, new IntentContext { Apps = hands.Apps, WindowNames = eyes.OpenWindowNames }); };
            helpers.Names = names; assistant.OwnWords = names.Hints; voice.Names = names; options.Names = names;
            var copies = new CopyHistory(); helpers.Copies = copies; hands.Copies = copies; copies.Apply(); Settings.Changed += copies.Apply;
            var saved = new SavedTexts(System.IO.Path.Combine(Settings.Home, "texts.json")) { Follow = helpers.Follow }; helpers.Saved = saved; hands.Saved = saved; options.Saved = saved;
            var picker = new RegionPicker(ui); var pictures = new PictureText(eyes) { Pick = picker.Pick };
            pictures.Map = delegate(IntPtr h) { Native.RECT r = Native.VisibleBounds(h); UiMonitor m = UiMonitor.At(UiNative.Monitors(), new Point((r.Left + r.Right) / 2.0, (r.Top + r.Bottom) / 2.0)); return m == null ? null : sampler.Get(m, h, 600); };
            helpers.Pictures = pictures; Func<IntPtr, SelectedText> peek = assistant.Peek; assistant.Peek = delegate(IntPtr h) { return pictures.OrLast(peek(h), h); };
            saved.Copied = copies.Now; saved.Selected = delegate { SelectedText t = peek(eyes.Target); return t != null && t.State == Picked.Text && !t.Cut ? t.Text : null; };
            return delegate { Settings.Changed -= copies.Apply; copies.Dispose(); names.Flush(); };
        }
    }

    public sealed partial class SettingsWindow
    {
        /// <summary>The words that speech recognition gets wrong: list, add, delete.</summary>
        void NameRows()
        {
            NameBook book = options.Names; if (book == null) return; StackPanel g = Group(L("Öğrettiğin kelimeler", "Words you taught")); List<NameEntry> all = book.All();
            Note(g, L("Ses tanıma bir adı yanlış yazıyorsa buraya doğrusunu ekle. Şöyle de öğretebilirsin: “bundan sonra 'prömiyer' deyince Premiere anla”. Hepsi bu bilgisayarda kalır.", "Add a name here that speech recognition gets wrong. You can also teach it by saying: “when I say 'premier', I mean Premiere”. All of it stays on this PC."), 15);
            foreach (NameEntry one in all)
            {
                string word = one.Word; Button b = Plain(L("Sil", "Delete"), delegate { Try(delegate { book.Delete(word); }); Go(page); }); AutomationProperties.SetName(b, L("Sil: ", "Delete: ") + word);
                Row(g, word, one.Heard.Count == 0 ? null : L("Bunları duyunca: ", "When it hears: ") + string.Join(Settings.Comma, one.Heard.ToArray()), b);
            }
            var line = new Grid { Margin = new Thickness(16, 12, 16, 16) }; line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBox right = NameBox(L("Doğrusu", "Correct spelling"), NameBook.LongestWord), heard = NameBox(L("Yanlış duyulan (istersen)", "Heard instead (optional)"), 120); FrameworkElement r1 = Labelled(right), r2 = Labelled(heard); r2.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(r2, 1); line.Children.Add(r1); line.Children.Add(r2);
            Action add = delegate { if (right.Text.Trim().Length == 0) { right.Focus(); return; } string problem = book.Add(right.Text, heard.Text); if (problem != null) { Problem(problem); return; } Problem(null); Go(page); if (nameBox != null) nameBox.Focus(); }; nameBox = right;
            Button ok = Plain(L("Ekle", "Add"), add); ok.VerticalAlignment = VerticalAlignment.Bottom; ok.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(ok, 2); line.Children.Add(ok); foreach (TextBox t in new[] { right, heard }) t.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; add(); } }; g.Children.Add(line);
        }
        TextBox nameBox;
        static TextBox NameBox(string name, int longest) { var t = new TextBox { MaxLength = longest }; t.SetResourceReference(FrameworkElement.StyleProperty, "Field"); AutomationProperties.SetName(t, name); return t; }
        static FrameworkElement Labelled(TextBox t) { var p = new StackPanel(); TextBlock n = Text(AutomationProperties.GetName(t), "Note"); n.Margin = new Thickness(0, 0, 0, 4); p.Children.Add(n); p.Children.Add(t); return p; }

        /// <summary>Texts under a name: list, add, delete.</summary>
        void SavedRows()
        {
            SavedTexts book = options.Saved; if (book == null) return; StackPanel g = Group(L("Hazır metinler", "Saved texts"));
            Note(g, L("İmzan, adresin, IBAN'ın gibi sık yazdıkların. “İmzamı yapıştır” deyince Süzül yazar. Bu bilgisayarda durur, " + BrainNames.To + " gitmez. Şifre yazma, dosya şifreli değildir.", "What you write often: your signature, address or account number. Say “paste my signature” and Süzül writes it. It stays on this PC and does not go to " + BrainNames.Within + ". Keep no passwords here, the file is not encrypted."), 15);
            foreach (SavedText one in book.All())
            {
                string name = one.Name; Button b = Plain(L("Sil", "Delete"), delegate { Try(delegate { book.Delete(name); }); Go(page); }); AutomationProperties.SetName(b, L("Sil: ", "Delete: ") + name); Row(g, name, SavedTexts.Line(one.Text), b);
            }
            var line = new Grid { Margin = new Thickness(16, 12, 16, 16) }; line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) }); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            TextBox called = NameBox(L("Adı", "Name"), SavedTexts.LongestName), text = NameBox(L("Yazı", "Text"), SavedTexts.LongestText); text.AcceptsReturn = true; text.TextWrapping = TextWrapping.Wrap; text.MaxHeight = 120; text.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            FrameworkElement r1 = Labelled(called), r2 = Labelled(text); r1.VerticalAlignment = r2.VerticalAlignment = VerticalAlignment.Top; r2.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(r2, 1); line.Children.Add(r1); line.Children.Add(r2);
            Action add = delegate { if (called.Text.Trim().Length == 0) { called.Focus(); return; } if (text.Text.Trim().Length == 0) { text.Focus(); return; } string why = book.Add(called.Text, text.Text.Trim()); if (why != null) { Problem(why); return; } Problem(null); Go(page); if (savedBox != null) savedBox.Focus(); }; savedBox = called;
            Button ok = Plain(L("Ekle", "Add"), add); ok.VerticalAlignment = VerticalAlignment.Bottom; ok.Margin = new Thickness(8, 0, 0, 0); Grid.SetColumn(ok, 2); line.Children.Add(ok); called.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { e.Handled = true; text.Focus(); } }; g.Children.Add(line);
        }
        TextBox savedBox;

        void CopyRows()
        {
            StackPanel g = Group(L("Kopyaladıkların", "What you copy"));
            Row(g, L("Kopyaladıklarımı hatırla", "Remember what I copy"), L("Süzül kopyaladığın son 50 yazıyı hatırlar, “ondan önceki kopyaladığımı yapıştır” diyebilirsin. Liste yalnızca bellekte durur: diske yazılmaz, hiçbir yere gönderilmez, Süzül kapanınca silinir. Parola yöneticileri, engellediğin programlar, gizli pencereler ve komut pencereleri hariçtir. Tarayıcıdaki bir parola eklentisinden kopyaladığını ise ayırt edemeyebilirim. Kapatınca hepsi hemen unutulur.", "Süzül keeps the last 50 texts you copied, so you can say “paste what I copied before”. They stay in memory only: never on disk, never sent anywhere, gone when Süzül closes. Password managers, blocked programs, private windows and terminals are left out. Text copied from a password extension in the browser may not be recognized as secret. Switching this off forgets everything at once."),
                Switch(Settings.Current.KeepCopies, delegate(bool on) { Change(delegate(Settings c) { c.KeepCopies = on; }); }));
        }
    }
}
