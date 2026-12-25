// The menu bar of a window, and the scripts of Photoshop.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace Suzul
{
    /// <summary>The classic menu bar of Windows. Its commands can be read and given without opening anything on the screen, and grey ones are known beforehand.</summary>
    internal static class NativeMenu
    {
        [DllImport("user32.dll")] static extern IntPtr GetMenu(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr GetSubMenu(IntPtr menu, int position);
        [DllImport("user32.dll")] static extern int GetMenuItemCount(IntPtr menu);
        [DllImport("user32.dll")] static extern uint GetMenuItemID(IntPtr menu, int position);
        [DllImport("user32.dll")] static extern uint GetMenuState(IntPtr menu, uint item, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetMenuString(IntPtr menu, uint item, StringBuilder text, int most, uint flags);
        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr Ask(IntPtr h, uint message, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        [StructLayout(LayoutKind.Sequential)] struct MENUINFO { public int cbSize; public uint fMask, dwStyle, cyMax; public IntPtr hbrBack; public uint dwContextHelpID; public IntPtr dwMenuData; }
        [DllImport("user32.dll")] static extern bool GetMenuInfo(IntPtr menu, ref MENUINFO info);
        const uint ByPosition = 0x400;

        static string Text(IntPtr menu, int i) { var b = new StringBuilder(256); GetMenuString(menu, (uint)i, b, b.Capacity, ByPosition); string s = b.ToString(); int tab = s.IndexOf('\t'); if (tab >= 0) s = s.Substring(0, tab); return s.Replace("&", "").Trim(); }
        static bool Sends(IntPtr menu) { var i = new MENUINFO { fMask = 0x10 }; i.cbSize = Marshal.SizeOf(typeof(MENUINFO)); return GetMenuInfo(menu, ref i) && (i.dwStyle & 0x08000000) != 0; }      // MNS_NOTIFYBYPOS

        /// <summary>The names in the bar, normalised. Empty when the window has none.</summary>
        public static HashSet<string> Top(IntPtr h) { var r = new HashSet<string>(); IntPtr m = GetMenu(h); int n = m == IntPtr.Zero ? 0 : GetMenuItemCount(m); for (int i = 0; i < n; i++) r.Add(TextTools.Norm(Text(m, i))); return r; }

        /// <summary>null: this window has no such menu, or it does not tell its names.</summary>
        public static MenuEntry Find(IntPtr h, string[] path)
        {
            IntPtr top = GetMenu(h), m = top; if (m == IntPtr.Zero) return null; var names = new List<string>();
            for (int i = 0; i < path.Length; i++)
            {
                bool last = i == path.Length - 1; int at = Child(m, path[i], last);
                if (at < 0 && i > 0) { IntPtr inside; int where; Deep(h, m, path[i], last, 0, out inside, out where); if (where < 0) return null; m = inside; at = where; }        // moved into a group of its own in another version
                if (at < 0) return null; names.Add(Text(m, at)); IntPtr sub = GetSubMenu(m, at);
                if (last) { uint state = GetMenuState(m, (uint)at, ByPosition); return new MenuEntry { Path = string.Join(" > ", names.ToArray()), Leaf = names[names.Count - 1], Grey = (state & 3) != 0, Menu = m, Position = at, Id = GetMenuItemID(m, at), ByPosition = Sends(m) || Sends(top) }; }
                if (sub == IntPtr.Zero) return null; Fill(h, sub, at); m = sub;
            }
            return null;
        }
        /// <summary>Programs fill a menu and grey its entries when they are told that it opens.</summary>
        static void Fill(IntPtr h, IntPtr menu, int position) { IntPtr r; Ask(h, 0x117, menu, new IntPtr(position), 2, 1500, out r); Ask(h, 0x125, menu, IntPtr.Zero, 2, 500, out r); }          // WM_INITMENUPOPUP, WM_UNINITMENUPOPUP; not when it hangs

        static int Child(IntPtr menu, string name, bool leaf)
        {
            int n = GetMenuItemCount(menu), start = -1; string want = TextTools.Compact(name); bool many = false; Regex any = name.IndexOf('*') < 0 ? null : new Regex("^" + string.Join("(.+)", Array.ConvertAll(name.Split('*'), delegate(string s) { return Regex.Escape(TextTools.Compact(s)); })) + "$");
            for (int i = 0; i < n; i++)
            {
                string s = TextTools.Compact(Text(menu, i)); if (s == "" || leaf != (GetSubMenu(menu, i) == IntPtr.Zero)) continue; if (any != null ? any.IsMatch(s) : s == want) return i;
                if (any == null && want.Length > 3 && s.StartsWith(want, StringComparison.Ordinal)) { many = start >= 0; start = i; }
            }
            return many ? -1 : start;
        }
        static void Deep(IntPtr h, IntPtr menu, string name, bool leaf, int depth, out IntPtr inside, out int at)
        {
            inside = IntPtr.Zero; at = -1; int n = GetMenuItemCount(menu); string want = TextTools.Compact(name);
            for (int i = 0; i < n && at < 0; i++)
            {
                IntPtr sub = GetSubMenu(menu, i); if (sub == IntPtr.Zero) continue; if (depth == 0) Fill(h, sub, i); int c = GetMenuItemCount(sub);
                for (int j = 0; j < c; j++) if (leaf == (GetSubMenu(sub, j) == IntPtr.Zero) && TextTools.Compact(Text(sub, j)) == want) { inside = sub; at = j; return; }
                if (depth < 1) Deep(h, sub, name, leaf, depth + 1, out inside, out at);
            }
        }
        public static void Give(IntPtr h, MenuEntry e) { if (e.ByPosition) Native.Post(h, 0x126, new IntPtr(e.Position), e.Menu); else Native.Post(h, 0x111, new IntPtr(e.Id & 0xFFFF), IntPtr.Zero); }         // WM_MENUCOMMAND, WM_COMMAND
    }

    public partial class Desk
    {
        /// <summary>The entry with this path in the menu bar; null: there is none, or the program does not tell.</summary>
        public virtual MenuEntry FindMenu(IntPtr h, string[] path) { return NativeMenu.Find(h, path); }
        public virtual void GiveMenu(IntPtr h, MenuEntry e) { NativeMenu.Give(h, e); Touched(); }
    }

    /// <summary>Talks to the Photoshop that is running. It is never started from here, and only the scripts of the table above are sent.</summary>
    internal static class PhotoshopScript
    {
        public static string Run(string script, Func<bool> cancelled)
        {
            string r = null; try { if (!Patient.Run(delegate { r = Send(script); }, 30000, cancelled)) return "it did not answer in time"; } catch (InvalidOperationException e) { ErrorLog.Write("photoshop", e); return e.Message; } catch (TimeoutException e) { ErrorLog.Write("photoshop", e); return e.Message; } return r;
        }
        static string Send(string script)
        {
            object app = null; foreach (string id in names.Value) try { app = Marshal.GetActiveObject(id); break; } catch (COMException) { }              // this version is not running, or not registered
            if (app == null) return null;
            try { ((dynamic)app).DoJavaScript(script); return ""; }
            catch (COMException e) { if (e.ErrorCode == unchecked((int)0x800706BA) || e.ErrorCode == unchecked((int)0x80010108)) return null; ErrorLog.Write("photoshop", e); return e.Message == "" ? "error" : e.Message; }       // it has gone meanwhile
            finally { Marshal.ReleaseComObject(app); }
        }
        /// <summary>Newer versions register only a name with their number, such as Photoshop.Application.210.</summary>
        static readonly Lazy<List<string>> names = new Lazy<List<string>>(Names);
        static List<string> Names()
        {
            var r = new List<string> { "Photoshop.Application" }; var found = new List<string>(); foreach (string n in Microsoft.Win32.Registry.ClassesRoot.GetSubKeyNames()) if (Regex.IsMatch(n, @"^Photoshop\.Application\.\d+$")) found.Add(n); found.Sort(); found.Reverse(); r.AddRange(found); return r;
        }
    }

    internal static partial class ProgramPacks
    {
        /// <summary>A browser calls the page itself a document, like a text box.</summary>
        static bool IsPage(FocusInfo f)
        {
            if (f.Source == null) return f.ClassName == "Chrome_RenderWidgetHostHWND";
            try { return f.Source.Cached.ControlType == System.Windows.Automation.ControlType.Document; } catch (InvalidOperationException) { return false; }         // not read together with the rest: a box, to be safe
        }
    }
}
