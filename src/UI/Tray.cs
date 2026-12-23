// The icon beside the clock with a small menu in the colours of Süzül.
using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace Suzul
{
    public sealed class Tray : IDisposable
    {
        /// <summary>Flat menu that follows the theme; high contrast keeps the look of Windows.</summary>
        sealed class Look : ToolStripProfessionalRenderer
        {
            static Color C(System.Windows.Media.Color c) { return Color.FromArgb(c.R, c.G, c.B); }
            public Look() { RoundedEdges = false; }
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { using (var b = new SolidBrush(C(Theme.Current.Card))) e.Graphics.FillRectangle(b, e.AffectedBounds); }
            protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { using (var p = new Pen(C(Theme.Current.Stroke))) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1); }
            protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { int m = e.Item.Height * 2, y = e.Item.Height / 2; using (var p = new Pen(C(Theme.Current.Stroke))) e.Graphics.DrawLine(p, m, y, e.Item.Width - m, y); }
            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (!e.Item.Selected) return; int m = Math.Max(4, e.Item.Height / 8), r = Math.Max(6, e.Item.Height / 5), w = e.Item.Width - 2 * m - 1, h = e.Item.Height - 1;
                e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                using (var g = new System.Drawing.Drawing2D.GraphicsPath()) using (var b = new SolidBrush(C(Theme.Current.Hover)))
                {
                    g.AddArc(m, 0, r, r, 180, 90); g.AddArc(m + w - r, 0, r, r, 270, 90); g.AddArc(m + w - r, h - r, r, r, 0, 90); g.AddArc(m, h - r, r, r, 90, 90); g.CloseFigure(); e.Graphics.FillPath(b, g);
                }
            }
            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = C(e.Text == e.Item.Text ? Theme.Current.Ink : Theme.Current.Soft); base.OnRenderItemText(e); }
        }

        readonly NotifyIcon icon; readonly ContextMenuStrip menu; readonly ToolStripMenuItem open, listen, hide, settings, quit; readonly System.Windows.Threading.Dispatcher ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        readonly Func<bool> listening; readonly Icon picture; readonly Font font; Font han;
        bool brain, disposed;

        /// <summary>Hides the bar; without it the menu does not offer that.</summary>
        public Action HideBar;

        /// <summary>Create on the UI thread. "listening" is asked when the menu opens.</summary>
        public Tray(Action show, Action toggleListening, Func<bool> listening, Action openSettings, Action exit)
        {
            if (show == null || toggleListening == null || openSettings == null || exit == null) throw new ArgumentNullException("show");
            this.listening = listening ?? delegate { return false; };
            using (Stream s = UiFiles.Open("suzul.ico")) picture = new Icon(s, SystemInformation.SmallIconSize);
            font = Named("Segoe UI Variable Text", FontStyle.Regular) ?? new Font("Segoe UI", 9.75f);
            open = Item(delegate { show(); }); open.ShortcutKeyDisplayString = "Ctrl+Alt+Space"; listen = Item(delegate { toggleListening(); }); hide = Item(delegate { HideBar(); }); settings = Item(delegate { openSettings(); }); quit = Item(delegate { exit(); });
            menu = new ContextMenuStrip { Font = font, ShowImageMargin = false, Padding = new Padding(1, 6, 1, 6) }; menu.Items.AddRange(new ToolStripItem[] { open, listen, hide, settings, new ToolStripSeparator(), quit });
            menu.HandleCreated += delegate { UiNative.RoundCorners(menu.Handle); }; menu.Opening += delegate { Prepare(); }; Prepare();
            icon = new NotifyIcon { Icon = picture, ContextMenuStrip = menu }; icon.MouseClick += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) show(); }; Tip(); Settings.Changed += OnSettings;
        }

        static ToolStripMenuItem Item(EventHandler click) { var i = new ToolStripMenuItem { Padding = new Padding(4, 5, 4, 5) }; i.Click += click; return i; }
        static Font Named(string family, FontStyle style) { var f = new Font(family, 9.75f, style); if (string.Equals(f.FontFamily.Name, family, StringComparison.OrdinalIgnoreCase)) return f; f.Dispose(); return null; }

        internal ContextMenuStrip Menu { get { return menu; } }
        internal void Prepare()
        {
            // Outside China, Windows takes the signs that Segoe UI lacks from two or three different fonts.
            menu.Font = Settings.Current.Language == "zh" ? han ?? (han = Named("Microsoft YaHei UI", FontStyle.Regular) ?? font) : font;
            menu.RenderMode = ToolStripRenderMode.ManagerRenderMode; if (Theme.Current.Kind != ThemeKind.HighContrast) menu.Renderer = new Look();
            open.Text = Settings.L("Süzül'ü aç", "Open Süzül"); open.ShortcutKeyDisplayString = Settings.L("Ctrl+Alt+Boşluk", "Ctrl+Alt+Space"); hide.Text = Settings.L("Çubuğu gizle", "Hide the bar"); hide.Available = HideBar != null; listen.ShortcutKeyDisplayString = ListenKey.Text; listen.Text = listening() ? Settings.L("Dinlemeyi durdur", "Stop listening") : Settings.L("Dinle", "Listen"); settings.Text = Settings.L("Ayarlar", "Settings"); quit.Text = Settings.L("Çık", "Quit");
        }

        void OnSettings() { ui.BeginInvoke((Action)delegate { if (!disposed) Tip(); }); }       // the language may be another one now

        /// <summary>Shown when the mouse rests on the icon. UI thread.</summary>
        public void Brain(bool connected) { if (brain == connected) return; brain = connected; Tip(); }
        void Tip() { icon.Text = "Süzül: " + (brain ? Settings.L(BrainNames.Now + " bağlı", BrainNames.Now + " is connected") : BrainNames.Away); }

        public void Show() { icon.Visible = true; }

        internal string TipText { get { return icon.Text; } }

        public void Dispose() { if (disposed) return; disposed = true; Settings.Changed -= OnSettings; icon.Visible = false; icon.Dispose(); menu.Dispose(); picture.Dispose(); if (han != null) han.Dispose(); font.Dispose(); }
    }
}
