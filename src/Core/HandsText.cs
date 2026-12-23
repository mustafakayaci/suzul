// The steps "read:" and "replace:" of the hands, and what they need from the desktop. The rules of the other steps hold here as well.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace Suzul
{
    public partial class Desk
    {
        /// <summary>The selection as the program itself tells it; nothing on the desktop changes.</summary>
        public virtual SelectedText Selected(IntPtr h, Func<bool> cancelled) { return Selection.Read(h, 500, cancelled); }
        /// <summary>A classic text box says by itself that nothing is selected in it. Only then "nothing" is certain: editors that draw their text themselves show an empty box to the outside.</summary>
        public virtual bool NothingSelected(IntPtr h)
        {
            if (ClassicFocus(h) == null) return false; IntPtr front = Native.GetForegroundWindow(), f = Native.FocusWindow(front != IntPtr.Zero && Native.BelongsTo(front, h) ? front : h), r;
            if (f == IntPtr.Zero || SendMessageTimeout(f, 0xB0, IntPtr.Zero, IntPtr.Zero, 2, 300, out r) == IntPtr.Zero) return false;      // EM_GETSEL
            long v = r.ToInt64() & 0xFFFFFFFF; return v != 0xFFFFFFFF && (v & 0xFFFF) == (v >> 16);
        }
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr SendMessageTimeout(IntPtr h, uint m, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        /// <summary>The selection through the program's own copy command. The clipboard is the same afterwards.</summary>
        public virtual SelectedText CopySelected() { return ClipboardWork.Copy(delegate { Keys(new ushort[] { 0x11, 0x43 }); }, Patience(450), Native.ProcessId(Native.GetForegroundWindow())); }
        public virtual string ClipboardText(out string problem) { return ClipboardWork.Peek(out problem); }

        /// <summary>Pastes a text in one go. arrived: true when it can be seen, null when that cannot be told. False: this way was not possible and nothing was done. taken: the program fetched the text.</summary>
        public virtual bool PasteText(string text, Func<bool?> arrived, Func<bool> cancelled, out bool taken)
        {
            taken = false;
            using (var p = new ClipboardWork.Paste(text))
            {
                if (!p.Ready) return false;
                Keys(new ushort[] { 0x11, 0x56 }); var sw = Stopwatch.StartNew();
                while (!p.Taken && sw.ElapsedMilliseconds < 1500 && !(sw.ElapsedMilliseconds > 300 && cancelled())) Thread.Sleep(3);
                if (!p.Taken) return true;
                // Some programs fetch it twice. The old content only comes back once the text is there, or after a time that is enough for that.
                taken = true; sw.Restart(); bool blind = false; Thread.Sleep(40);
                while (sw.ElapsedMilliseconds < (blind ? 300 : 900)) { bool? seen = arrived(); if (seen == true && sw.ElapsedMilliseconds >= 60) break; blind = seen == null; Thread.Sleep(20); }
            }
            return true;
        }

        /// <summary>A one-line field of a web page: Shift+Enter sends the form there, too. Boxes for messages are taller or editors of their own.</summary>
        public virtual bool IsFormField(FocusInfo f, Func<bool> cancelled)
        {
            bool one = false; if (f == null || f.Source == null || f.Kind != "edit" && f.Kind != "combo") return false;
            Try(delegate { AutomationElement e = f.Source; object p; if (e.Current.ControlType == ControlType.Document || !e.TryGetCurrentPattern(ValuePattern.Pattern, out p)) return; one = e.Current.BoundingRectangle.Height <= 60 && !RichEditor.IsMatch(e.Current.ClassName ?? ""); }, 500, cancelled); return one;
        }

        /// <summary>The program says that nothing can be written there: a web page as a whole, a locked box.</summary>
        public virtual bool IsLocked(FocusInfo f, Func<bool> cancelled)
        {
            bool locked = false; if (f == null || f.Source == null) return false;
            Try(delegate { object p; if (f.Source.TryGetCurrentPattern(ValuePattern.Pattern, out p)) locked = ((ValuePattern)p).Current.IsReadOnly; }, 500, cancelled); return locked;
        }
    }

    public sealed partial class Hands
    {
        static readonly Regex OfClipboard = new Regex(@"(?<![\p{L}\p{N}_])(pano\w*|kopyaladi\w*|kopyalanan\w*|yapistir\w*|clipboard|copied|paste)(?![\p{L}\p{N}_])", RegexOptions.CultureInvariant);

        string shown;                            // the selection as the brain knows it; only that one may be replaced

        bool gave;                               // Claude was given text of the user in this command
        static readonly Regex Address = new Regex(@"^\s*(?:https?://)?((?:[\w\-]+\.)+[a-z]{2,})(?:[/?#:]\S*)?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant), Usual = new Regex(@"^((www|translate|maps|scholar|images)\.)?google\.(com|com\.tr|de|co\.uk)$|^(www\.)?(bing|duckduckgo|deepl|youtube)\.com$|^([a-z\-]+\.)?wikipedia\.org$|^(www\.)?yandex\.com(\.tr)?$|^sozluk\.gov\.tr$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        /// <summary>A text that was read may hold words for Claude, and an address can carry what was read out of this PC. So any place the user did not name is asked about.</summary>
        void AskToLeave(string host)
        {
            if (!gave || Usual.IsMatch(host)) return; string said = TextTools.Compact(context.Words); string[] parts = host.Split('.'); foreach (string p in parts) if (p.Length > 3 && said.Contains(TextTools.Compact(p))) return;
            Ask("Okunan metinden sonra şu adres açılsın mı: " + Short(host, 60), "Open this address after your text was read: " + Short(host, 60), "opening " + Short(host, 60)); gave = false;
        }

        void ReadOut(PlanStep s)
        {
            gave = true;
            if (s.Name == "selection")
            {
                Tell("Seçili metni okuyorum", "Reading the selected text"); IntPtr h; SelectedText t = SelectedNow(out h); shown = t.Text; result.Read = Selection.Describe("SELECTION", t); return;
            }
            if (s.Name == "clipboard")
            {
                Tell("Panoyu okuyorum", "Reading the clipboard");
                // It may hold anything, so it is only shown when the user spoke of it.
                if (!OfClipboard.IsMatch(TextTools.Norm(context.Words)) && !Foreign.Contains("clipboard", context.Words)) Ask("Panodaki metni " + BrainNames.To + " göstereyim mi?", "Show the text on the clipboard to " + BrainNames.Within + "?", "showing the clipboard");
                string why, text = desk.ClipboardText(out why); if (text == null) throw new PlanException(why);
                SelectedText c = SelectedText.Of(text); if (c.State != Picked.Text) throw new PlanException("there is no text on the clipboard"); result.Read = Selection.Describe("CLIPBOARD", c); return;
            }
            Tell("Okuyorum: " + Short(s.Second, 50), "Reading " + Short(s.Second, 50)); Rest(); Window(); UiElement e = eyes.Find(s.Second, true, 3000, Cancelled); Check();
            if (e == null) { Window(); throw new PlanException("the text box '" + Short(s.Second, 60) + "' was not found" + Nearest(s.Second, true)); }
            if (e.IsPassword) throw new PlanException("this is a password box; nobody reads it");
            string content = desk.Read(e.Source, Cancelled); Check(); if (content == null) throw new PlanException("the program does not let this box be read");
            SelectedText b = SelectedText.Of(content); result.Read = b.State == Picked.None ? "TEXT OF '" + Short(Eyes.HideAddresses(e.Name), 40) + "': (empty)" : Selection.Describe("TEXT OF '" + Short(Eyes.HideAddresses(e.Name), 40) + "'", b);
        }

        /// <summary>The selected text of the target. Where the program does not tell it, its copy command does.</summary>
        SelectedText SelectedNow(out IntPtr h)
        {
            Rest(); h = Window(); SelectedText t = desk.Selected(h, Cancelled); Check();
            if (t.State == Picked.Private) throw new PlanException("this is a password box or a private window; nobody reads it");
            if (t.State == Picked.Text) return t;
            if (t.State == Picked.None && desk.NothingSelected(h)) throw new PlanException(Nothing);
            BringToFront(h); GiveCursor(); WaitForModifiers(); IntPtr front = desk.Foreground(); CheckFocus(Focus(h, true), false);
            Stay(h, front); t = desk.CopySelected(); lastAction = clock.ElapsedMilliseconds; Check();
            if (t.State == Picked.Text) return t;
            throw new PlanException(t.Problem == null ? Nothing : "the selection could not be read: " + t.Problem);
        }
        const string Nothing = "no text is selected";

        /// <summary>Puts the text where the selection is. True: into a search box.</summary>
        bool Replace(string text)
        {
            // The box with the cursor is the one that takes the paste, and only a window in front tells which one that is.
            Rest(); IntPtr h = Window(); BringToFront(h); GiveCursor(); SelectedText old = SelectedNow(out h);
            if (old.Fixed) throw new PlanException("the selected text cannot be edited here; show the new text with answer:");
            if (old.Cut) throw new PlanException("more than " + Selection.Limit + " characters are selected, that is more than you have read; ask the user to select less");
            // Claude thinks for seconds, and the user may have selected something else meanwhile.
            if (shown != null && !Selection.IsSame(shown, old.Text)) throw new PlanException("the user has selected another text since you read it, so nothing was replaced; ask the user with say: to select the text again");
            BringToFront(h); GiveCursor(); string value = Selection.Fit(old.Text, Selection.Restore(text)); FocusInfo f = TypingPlace(h, value.TrimEnd('\n')); string process = desk.Process(h); bool sends = Sends(h), search = IsSearch(f);
            if (desk.IsLocked(f, Cancelled)) { Check(); throw new PlanException("the selected text cannot be edited here; show the new text with answer:"); }
            if (f.OneLine) value = value.Replace('\n', ' ');
            CheckAddress(h, process, f.Name, f.Source, value); if (value == old.Text) return search;            // it was right already
            WaitForModifiers(); AutomationElement box = f.Source; string before = desk.Read(box, Cancelled), put = value.TrimEnd('\n', ' ', '\t'); IntPtr front = desk.Foreground(); Stay(h, front);
            if (sends || !desk.Insert(h, value))
            {
                // One paste keeps indents and quotes as they are and is one step to undo; typing would let the program "help".
                Func<bool?> arrived = delegate { string now = desk.Read(box, Cancelled); if (now == null || before == null) return null; return now != before && Judge(put, before, now, null) == Seen.Yes; };
                bool taken; Stay(h, front);
                if (desk.PasteText(value, arrived, Cancelled, out taken)) { Acted(true); Check(); if (!taken) throw new PlanException("the program did not take the text; it may not be editable there, show the new text with answer:"); }
                else { Acted(true); AtCursor(h, value.TrimEnd('\n'), sends, null); return search; }
            }
            Acted(true); if (!search) typedText = true;
            if (put.Trim().Length == 0) result.Verified = false; else Confirm(Verify(box, before, put), box);
            shown = null; return search;
        }
    }
}
