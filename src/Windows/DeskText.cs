// The selection, the clipboard and text boxes, as the hands use them.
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
}
