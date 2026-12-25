// The sign of Süzül in the menu bar, with a small menu.
using System;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Suzul
{
    public sealed class Tray : IDisposable
    {
        readonly TrayIcon icon; readonly NativeMenuItem open = new NativeMenuItem(), listen = new NativeMenuItem(), hide = new NativeMenuItem(), settings = new NativeMenuItem(), quit = new NativeMenuItem(); readonly Func<bool> listening; bool brain, disposed;
        public Tray(Action show, Action toggleListening, Func<bool> listening, Action hideBar, Action openSettings, Action exit)
        {
            this.listening = listening; open.Click += delegate { show(); }; listen.Click += delegate { toggleListening(); }; hide.Click += delegate { hideBar(); }; settings.Click += delegate { openSettings(); }; quit.Click += delegate { exit(); };
            var menu = new Avalonia.Controls.NativeMenu { open, listen, hide, settings, new NativeMenuItemSeparator(), quit }; menu.Opening += delegate { Words(); }; icon = new TrayIcon { Icon = new WindowIcon(Sign()), Menu = menu, ToolTipText = "Süzül" }; MacOSProperties.SetIsTemplateIcon(icon, true); Words(); Settings.Changed += OnSettings;
        }
        void Words()
        {
            open.Header = Settings.L("Süzül'ü aç", "Open Süzül") + "   " + OpenKey.Text; listen.Header = (listening() ? Settings.L("Dinlemeyi durdur", "Stop listening") : Settings.L("Dinle", "Listen")) + "   " + ListenKey.Text; hide.Header = Settings.L("Çubuğu gizle", "Hide the bar"); settings.Header = Settings.L("Ayarlar", "Settings"); quit.Header = Settings.L("Çık", "Quit");
            icon.ToolTipText = "Süzül: " + (brain ? Settings.L(BrainNames.Now + " bağlı", BrainNames.Now + " is connected") : BrainNames.Away);
        }
        void OnSettings() { Dispatcher.UIThread.Post(delegate { if (!disposed) Words(); }); }
        public void Brain(bool connected) { brain = connected; Words(); }
        public void Show() { icon.IsVisible = true; TrayIcon.SetIcons(Application.Current, new TrayIcons { icon }); }
        public void Dispose() { if (disposed) return; disposed = true; Settings.Changed -= OnSettings; icon.IsVisible = false; icon.Dispose(); }

        /// <summary>Line and glider in one colour; macOS paints it to go with the menu bar.</summary>
        static Stream Sign()
        {
            var b = new RenderTargetBitmap(new PixelSize(44, 44), new Vector(96, 96)); using (DrawingContext dc = b.CreateDrawingContext()) using (dc.PushTransform(Matrix.CreateTranslation(-126, -140) * Matrix.CreateScale(0.185, 0.185) * Matrix.CreateTranslation(22, 22))) { dc.DrawGeometry(Brushes.Black, new Pen(Brushes.Black, 7), Geometry.Parse(SuzulMark.Line)); dc.DrawEllipse(Brushes.Black, null, new Point(108, 98), 27, 27); }
            var s = new MemoryStream(); b.Save(s); s.Position = 0; return s;
        }
    }
}
