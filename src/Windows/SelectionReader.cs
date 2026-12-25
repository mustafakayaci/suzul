// What is selected in a window, as the program itself tells it.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace Suzul
{
    public static partial class Selection
    {
        // ---------------------------------------------------------------- UI Automation

        /// <summary>The selection in this window, without touching anything. Works also while Süzül's own bar has the keyboard. Never throws.</summary>
        public static SelectedText Read(IntPtr window, int ms, Func<bool> cancelled)
        {
            if (window == IntPtr.Zero || !Native.IsWindow(window)) return new SelectedText(Picked.Unknown);
            if (Safety.IsBlockedWindow(window)) return new SelectedText(Picked.Private);
            SelectedText r = null; Exception problem = null;
            try
            {
                Patient.Run(delegate
                {
                    IntPtr front = Native.GetForegroundWindow(); AutomationElement e = null;
                    if (front != IntPtr.Zero && Native.BelongsTo(front, window)) { if (Safety.IsBlockedWindow(front)) { r = new SelectedText(Picked.Private); return; } e = Focused(window); }
                    r = e != null ? FromFocus(e) : FromWindow(AutomationElement.FromHandle(window));
                }, ms, cancelled);
            }
            catch (InvalidOperationException e) { problem = e; }          // Patient hands on what went wrong in the other program
            catch (TimeoutException e) { problem = e; }
            return r ?? new SelectedText(Picked.Unknown) { Problem = problem == null ? null : problem.Message };
        }

        /// <summary>Right after Süzül's bar gave the keyboard back, Windows may still name the box in the bar.</summary>
        static AutomationElement Focused(IntPtr window)
        {
            int mine = System.Diagnostics.Process.GetCurrentProcess().Id; bool own = Native.ProcessId(window) == mine; AutomationElement e = AutomationElement.FocusedElement;
            for (int i = 0; i < 8 && !own && e != null && e.Current.ProcessId == mine; i++) { Thread.Sleep(15); e = AutomationElement.FocusedElement; } return !own && e != null && e.Current.ProcessId == mine ? null : e;
        }

        static SelectedText FromFocus(AutomationElement e)
        {
            for (int i = 0; i < 6 && e != null; i++)
            {
                if (e.Current.IsPassword) return new SelectedText(Picked.Private);
                SelectedText r = Of(e); if (r != null) return r;
                if (e.Current.ControlType == ControlType.Window) break;
                e = TreeWalker.ControlViewWalker.GetParent(e);
            }
            return new SelectedText(Picked.Unknown);
        }

        static readonly Condition Documents = new AndCondition(new PropertyCondition(AutomationElement.IsTextPatternAvailableProperty, true), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document), new PropertyCondition(AutomationElement.IsOffscreenProperty, false));
        static readonly Condition Boxes = new AndCondition(new PropertyCondition(AutomationElement.IsTextPatternAvailableProperty, true), new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit), new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document)), new PropertyCondition(AutomationElement.IsPasswordProperty, false), new PropertyCondition(AutomationElement.IsOffscreenProperty, false));
        /// <summary>The keyboard is in Süzül's bar, so the window does not say where its cursor was. Its documents and boxes still know their selection.</summary>
        static SelectedText FromWindow(AutomationElement w)
        {
            bool asked = false; AutomationElement d = w.FindFirst(TreeScope.Subtree, Documents);
            if (d != null) { SelectedText r = Of(d); if (r != null) { if (r.State == Picked.Text) return r; asked = true; } }
            int n = 0; foreach (AutomationElement e in w.FindAll(TreeScope.Subtree, Boxes)) { if (++n > 10) break; SelectedText r = Of(e); if (r != null) { if (r.State == Picked.Text) return r; asked = true; } }
            return new SelectedText(asked ? Picked.None : Picked.Unknown);
        }

        /// <summary>null: this element knows nothing of a selection.</summary>
        static SelectedText Of(AutomationElement e)
        {
            object p; if (!e.TryGetCurrentPattern(TextPattern.Pattern, out p)) return null;
            var t = (TextPattern)p; if (t.SupportedTextSelection == SupportedTextSelection.None) return null;
            TextPatternRange[] ranges = t.GetSelection(); if (ranges == null || ranges.Length == 0) return new SelectedText(Picked.None);
            var b = new StringBuilder(); foreach (TextPatternRange x in ranges) { string s = x.GetText(Limit + 1 - Math.Min(Limit, b.Length)); if (s.Length == 0) continue; if (b.Length > 0) b.Append('\n'); b.Append(s); if (b.Length > Limit) break; }
            SelectedText r = SelectedText.Of(b.ToString());
            if (r.State == Picked.Text) { object locked = ranges[0].GetAttributeValue(TextPattern.IsReadOnlyAttribute); r.Fixed = locked is bool && (bool)locked; }
            return r;
        }
    }
}
