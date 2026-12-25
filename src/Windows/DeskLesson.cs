// What a learned job asks about controls and windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Automation;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;

namespace Suzul
{
    public partial class Desk
    {
        public virtual string ClassOf(IntPtr h) { return Native.ClassName(h); }
        /// <summary>Names of what this control lies in, nearest first.</summary>
        public virtual List<string> Around(UiElement e, Func<bool> cancelled)
        {
            var l = new List<string>(); if (e.Source == null) return l;
            Try(delegate
            {
                var c = new CacheRequest(); c.Add(AutomationElement.NameProperty); AutomationElement up = e.Source;
                using (c.Activate()) for (int i = 0; i < 6; i++) { up = TreeWalker.ControlViewWalker.GetParent(up, c); if (up == null) return; string n = up.Cached.Name; if (!string.IsNullOrEmpty(n)) l.Add(n); }
            }, 700, cancelled);
            return l;
        }
    }
}
