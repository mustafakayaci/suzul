// A window without an edge that floats over everything: the bar, the answer card and the drawing layer are made of it.
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Rect = System.Windows.Rect;

namespace Suzul
{
    sealed class Glass : Window
    {
        public const int BarLevel = 25, CardLevel = 26, DrawingLevel = 27;      // 25 is that of the menu bar's own icons
        readonly bool through; readonly int level; IntPtr own; Rect place = new Rect(0, 0, 10, 10), solid = Rect.Empty; bool shown;
        public Glass(string title, Control content, int level, bool through)
        {
            this.level = level; this.through = through; Title = title; Content = content; WindowDecorations = WindowDecorations.None; Background = Brushes.Transparent; TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent }; CanResize = false; ShowInTaskbar = false; ShowActivated = false; Topmost = true; WindowStartupLocation = WindowStartupLocation.Manual; Focusable = !through;
        }
        /// <summary>The number macOS knows it by; 0 before it was shown for the first time.</summary>
        public IntPtr Number { get; private set; }

        /// <summary>In points from the upper left of the main screen.</summary>
        public void Put(Rect r)
        {
            place = r; if (Math.Abs(Width - r.Width) > 0.01 || double.IsNaN(Width)) Width = r.Width; if (Math.Abs(Height - r.Height) > 0.01 || double.IsNaN(Height)) Height = r.Height; Position = new PixelPoint((int)Math.Round(r.X), (int)Math.Round(r.Y));
        }
        /// <summary>The part that takes the mouse, in the same points. through: nothing does for the moment.</summary>
        public void Solid(Rect r, bool nothing) { solid = r; pass = nothing; if (own != IntPtr.Zero && !through) Mac.Solid(own, r, nothing); }
        bool pass;

        public bool Shown { get { return shown; } }
        public void Appear()
        {
            if (!shown) { shown = true; Show(); Tell(true); } if (own != IntPtr.Zero) return; var h = TryGetPlatformHandle(); if (h == null) return; own = h.Handle;
            if (OperatingSystem.IsMacOS()) Number = new IntPtr(Mac.Ours(own, through, level)); if (!through) Solid(solid, pass); Put(place);
        }
        public void Vanish() { if (!shown) return; shown = false; Hide(); Tell(false); }
        // An element is not told when its window comes and goes.
        void Tell(bool on) { foreach (Visual v in Avalonia.VisualTree.VisualExtensions.GetSelfAndVisualDescendants(this)) { var e = v as System.Windows.FrameworkElement; if (e != null) e.ShownOrHidden(); } }
        public IntPtr Own { get { return own; } }
    }
}
