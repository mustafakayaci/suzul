// The drawing words of WPF for the Mac, so that the character, the line, the pointer and the numbers are drawn by the same code on both systems.
// Everything goes on to Avalonia. Only what that code uses is here.
using System;
using System.Collections.Generic;
using System.Globalization;
using A = Avalonia;
using M = Avalonia.Media;

namespace System.Windows
{
    public struct Int32Rect { public int X, Y, Width, Height; public Int32Rect(int x, int y, int width, int height) { X = x; Y = y; Width = width; Height = height; } }
    public enum FlowDirection { LeftToRight, RightToLeft }
    public enum TextTrimming { None, CharacterEllipsis, WordEllipsis }
    public struct FontStyle { }
    public struct FontStretch { }
    public struct FontWeight { internal int Value; }
    public static class FontStyles { public static readonly FontStyle Normal = new FontStyle(); }
    public static class FontStretches { public static readonly FontStretch Normal = new FontStretch(); }
    public static class FontWeights { public static readonly FontWeight Normal = new FontWeight { Value = 400 }, SemiBold = new FontWeight { Value = 600 }, Bold = new FontWeight { Value = 700 }; }
    public sealed class SizeChangedInfo { public bool HeightChanged, WidthChanged; }

    /// <summary>An element that draws itself.</summary>
    public class FrameworkElement : A.Controls.Control
    {
        double wasHigh, wasWide;
        public double ActualWidth { get { return Bounds.Width; } }
        public double ActualHeight { get { return Bounds.Height; } }
        public bool SnapsToDevicePixels;
        /// <summary>As in WPF: it and everything around it is shown.</summary>
        public new bool IsVisible { get { return IsEffectivelyVisible; } set { base.IsVisible = value; } }
        /// <summary>The Mac window tells this when it is shown or hidden, see Glass.cs.</summary>
        public event EventHandler IsVisibleChanged;
        public void ShownOrHidden() { var f = IsVisibleChanged; if (f != null) f(this, EventArgs.Empty); }
        protected override void OnPropertyChanged(A.AvaloniaPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e); if (e.Property == IsVisibleProperty) ShownOrHidden();
            if (e.Property != BoundsProperty) return; var i = new SizeChangedInfo { HeightChanged = Math.Abs(Bounds.Height - wasHigh) > 0.01, WidthChanged = Math.Abs(Bounds.Width - wasWide) > 0.01 }; wasHigh = Bounds.Height; wasWide = Bounds.Width; if (i.HeightChanged || i.WidthChanged) OnRenderSizeChanged(i);
        }
        /// <summary>Avalonia has a property of this name; here it means the colours of Süzül.</summary>
        public new Suzul.Theme Theme { get { return null; } }
        protected virtual void OnRenderSizeChanged(SizeChangedInfo i) { InvalidateVisual(); }
        protected virtual void OnRender(Media.DrawingContext dc) { }
        public sealed override void Render(M.DrawingContext context) { base.Render(context); using (var dc = new Media.DrawingContext(context)) OnRender(dc); }
    }

    public sealed class PresentationSource
    {
        public Media.CompositionTarget CompositionTarget;
        public static PresentationSource FromVisual(A.Visual v) { var top = A.Controls.TopLevel.GetTopLevel(v); return top == null ? null : new PresentationSource { CompositionTarget = new Media.CompositionTarget { Scaling = top.RenderScaling } }; }
    }
}

namespace System.Windows.Threading
{
    public enum DispatcherPriority { Background, Render, Normal }
    public class DispatcherTimer : A.Threading.DispatcherTimer
    {
        public DispatcherTimer() { }
        public DispatcherTimer(DispatcherPriority p) : base(p == DispatcherPriority.Render ? A.Threading.DispatcherPriority.Render : p == DispatcherPriority.Background ? A.Threading.DispatcherPriority.Background : A.Threading.DispatcherPriority.Normal) { }
    }
}

namespace System.Windows.Media
{
    public struct Color
    {
        public byte A, R, G, B;
        public static Color FromRgb(byte r, byte g, byte b) { return new Color { A = 255, R = r, G = g, B = b }; }
        public static Color FromArgb(byte a, byte r, byte g, byte b) { return new Color { A = a, R = r, G = g, B = b }; }
        public static bool operator ==(Color a, Color b) { return a.A == b.A && a.R == b.R && a.G == b.G && a.B == b.B; }
        public static bool operator !=(Color a, Color b) { return !(a == b); }
        public override bool Equals(object o) { return o is Color && (Color)o == this; }
        public override int GetHashCode() { return A << 24 | R << 16 | G << 8 | B; }
        public override string ToString() { return "#" + GetHashCode().ToString("X8", CultureInfo.InvariantCulture); }
        public M.Color Own { get { return M.Color.FromArgb(A, R, G, B); } }
    }
    public static class Colors { public static readonly Color White = Color.FromRgb(255, 255, 255), Black = Color.FromRgb(0, 0, 0), Transparent = Color.FromArgb(0, 255, 255, 255); }
    public static class ColorConverter { public static object ConvertFromString(string s) { M.Color c = M.Color.Parse(s); return Color.FromArgb(c.A, c.R, c.G, c.B); } }

    public abstract class Freezable { public void Freeze() { } public bool IsFrozen { get { return true; } } }
    public abstract class Brush : Freezable { public abstract M.IBrush Own { get; } }
    public sealed class SolidColorBrush : Brush
    {
        M.IBrush own; public Color Color; public double Opacity = 1; public SolidColorBrush(Color c) { Color = c; }
        public override M.IBrush Own { get { return own ?? (own = new M.Immutable.ImmutableSolidColorBrush(Color.Own, Opacity)); } }
    }
    public static class Brushes { public static readonly Brush Transparent = new SolidColorBrush(Colors.Transparent), White = new SolidColorBrush(Colors.White), Black = new SolidColorBrush(Colors.Black); }
    public enum BrushMappingMode { Absolute, RelativeToBoundingBox }
    public sealed class LinearGradientBrush : Brush
    {
        readonly Color a, b; readonly Point from, to; public BrushMappingMode MappingMode = BrushMappingMode.RelativeToBoundingBox; public LinearGradientBrush(Color a, Color b, Point from, Point to) { this.a = a; this.b = b; this.from = from; this.to = to; }
        public override M.IBrush Own { get { A.RelativeUnit u = MappingMode == BrushMappingMode.Absolute ? A.RelativeUnit.Absolute : A.RelativeUnit.Relative; return new M.LinearGradientBrush { StartPoint = new A.RelativePoint(from.X, from.Y, u), EndPoint = new A.RelativePoint(to.X, to.Y, u), GradientStops = { new M.GradientStop(a.Own, 0), new M.GradientStop(b.Own, 1) } }; } }
    }
    public enum PenLineCap { Flat, Square, Round }
    public enum PenLineJoin { Miter, Bevel, Round }
    public sealed class Pen : Freezable
    {
        M.IPen own; public Brush Brush; public double Thickness; public PenLineCap StartLineCap, EndLineCap; public PenLineJoin LineJoin; public Pen(Brush b, double w) { Brush = b; Thickness = w; }
        public M.IPen Own { get { return own ?? (own = new M.Pen(Brush.Own, Thickness, null, StartLineCap == PenLineCap.Round || EndLineCap == PenLineCap.Round ? M.PenLineCap.Round : StartLineCap == PenLineCap.Square ? M.PenLineCap.Square : M.PenLineCap.Flat, LineJoin == PenLineJoin.Round ? M.PenLineJoin.Round : LineJoin == PenLineJoin.Bevel ? M.PenLineJoin.Bevel : M.PenLineJoin.Miter)); } }
    }

    // ---- places
    public struct Matrix
    {
        public double M11, M12, M21, M22, OffsetX, OffsetY;
        public Matrix(double a, double b, double c, double d, double x, double y) { M11 = a; M12 = b; M21 = c; M22 = d; OffsetX = x; OffsetY = y; }
        public static Matrix Identity { get { return new Matrix(1, 0, 0, 1, 0, 0); } }
        public static Matrix operator *(Matrix a, Matrix b) { return new Matrix(a.M11 * b.M11 + a.M12 * b.M21, a.M11 * b.M12 + a.M12 * b.M22, a.M21 * b.M11 + a.M22 * b.M21, a.M21 * b.M12 + a.M22 * b.M22, a.OffsetX * b.M11 + a.OffsetY * b.M21 + b.OffsetX, a.OffsetX * b.M12 + a.OffsetY * b.M22 + b.OffsetY); }
        public void Append(Matrix m) { this = this * m; }
        public void Scale(double x, double y) { this = this * new Matrix(x, 0, 0, y, 0, 0); }
        public void Translate(double x, double y) { this = this * new Matrix(1, 0, 0, 1, x, y); }
        public void Rotate(double degrees) { double r = degrees % 360 * Math.PI / 180, s = Math.Sin(r), c = Math.Cos(r); this = this * new Matrix(c, s, -s, c, 0, 0); }
        public Point Transform(Point p) { return new Point(p.X * M11 + p.Y * M21 + OffsetX, p.X * M12 + p.Y * M22 + OffsetY); }
        public A.Matrix Own { get { return new A.Matrix(M11, M12, M21, M22, OffsetX, OffsetY); } }
    }
    public abstract class GeneralTransform : Freezable { public abstract Matrix Value { get; } public Point Transform(Point p) { return Value.Transform(p); } }
    public abstract class Transform : GeneralTransform { }
    public sealed class MatrixTransform : Transform { readonly Matrix m; public MatrixTransform(Matrix m) { this.m = m; } public MatrixTransform(double a, double b, double c, double d, double x, double y) { m = new Matrix(a, b, c, d, x, y); } public override Matrix Value { get { return m; } } }
    public sealed class TranslateTransform : Transform { readonly double x, y; public TranslateTransform(double x, double y) { this.x = x; this.y = y; } public override Matrix Value { get { return new Matrix(1, 0, 0, 1, x, y); } } }
    public sealed class ScaleTransform : Transform
    {
        readonly double x, y, cx, cy; public ScaleTransform(double x, double y) { this.x = x; this.y = y; } public ScaleTransform(double x, double y, double cx, double cy) : this(x, y) { this.cx = cx; this.cy = cy; }
        public override Matrix Value { get { return new Matrix(x, 0, 0, y, cx - x * cx, cy - y * cy); } }
    }
    public sealed class RotateTransform : Transform
    {
        readonly double a, cx, cy; public RotateTransform(double a) { this.a = a; } public RotateTransform(double a, double cx, double cy) : this(a) { this.cx = cx; this.cy = cy; }
        public override Matrix Value { get { var m = Matrix.Identity; m.Translate(-cx, -cy); m.Rotate(a); m.Translate(cx, cy); return m; } }
    }

    // ---- shapes
    public enum FillRule { EvenOdd, Nonzero }
    public enum SweepDirection { Counterclockwise, Clockwise }
    public enum GeometryCombineMode { Union, Intersect, Xor, Exclude }
    public abstract class Geometry : Freezable
    {
        M.Geometry own; internal M.Geometry Own { get { return own ?? (own = Make()); } } protected abstract M.Geometry Make();
        public static Geometry Parse(string s) { return new Ready(M.StreamGeometry.Parse(s)); }
        public static Geometry Combine(Geometry a, Geometry b, GeometryCombineMode mode, Transform t) { return new Ready(new M.CombinedGeometry((M.GeometryCombineMode)(int)mode, a.Own, b.Own)); }
        public Rect Bounds { get { A.Rect r = Own.Bounds; return new Rect(r.X, r.Y, r.Width, r.Height); } }
        sealed class Ready : Geometry { readonly M.Geometry g; public Ready(M.Geometry g) { this.g = g; } protected override M.Geometry Make() { return g; } }
    }
    public sealed class EllipseGeometry : Geometry { readonly Point c; readonly double x, y; public EllipseGeometry(Point c, double x, double y) { this.c = c; this.x = x; this.y = y; } protected override M.Geometry Make() { return new M.EllipseGeometry(new A.Rect(c.X - x, c.Y - y, 2 * x, 2 * y)); } }
    public sealed class RectangleGeometry : Geometry
    {
        readonly Rect r; readonly double x, y; public RectangleGeometry(Rect r) { this.r = r; } public RectangleGeometry(Rect r, double x, double y) : this(r) { this.x = x; this.y = y; }
        protected override M.Geometry Make() { return new M.RectangleGeometry(DrawingContext.R(r)) { RadiusX = x, RadiusY = y }; }
    }
    public sealed class GeometryGroup : Geometry { public FillRule FillRule; public readonly List<Geometry> Children = new List<Geometry>(); protected override M.Geometry Make() { var g = new M.GeometryGroup { FillRule = FillRule == FillRule.Nonzero ? M.FillRule.NonZero : M.FillRule.EvenOdd }; foreach (Geometry c in Children) g.Children.Add(c.Own); return g; }
        /// <summary>One line around all of them.</summary>
        public Geometry GetOutlinedPathGeometry() { Geometry all = Children[0]; for (int i = 1; i < Children.Count; i++) all = Combine(all, Children[i], GeometryCombineMode.Union, null); return all; }
    }
    public sealed class CombinedGeometry : Geometry { readonly Geometry a, b; readonly GeometryCombineMode mode; public CombinedGeometry(GeometryCombineMode mode, Geometry a, Geometry b) { this.mode = mode; this.a = a; this.b = b; } protected override M.Geometry Make() { return new M.CombinedGeometry((M.GeometryCombineMode)(int)mode, a.Own, b.Own); } }
    /// <summary>Keeps the steps and draws them when the shape is needed, because the fill rule may be set at any time before.</summary>
    public sealed class StreamGeometry : Geometry
    {
        public FillRule FillRule; internal readonly List<Action<M.StreamGeometryContext>> Steps = new List<Action<M.StreamGeometryContext>>(); public StreamGeometryContext Open() { Steps.Clear(); return new StreamGeometryContext(this); }
        protected override M.Geometry Make() { var g = new M.StreamGeometry(); using (M.StreamGeometryContext c = g.Open()) { c.SetFillRule(FillRule == FillRule.Nonzero ? M.FillRule.NonZero : M.FillRule.EvenOdd); foreach (var s in Steps) s(c); } return g; }
    }
    public sealed class StreamGeometryContext : IDisposable
    {
        readonly StreamGeometry g; bool open, closes; internal StreamGeometryContext(StreamGeometry g) { this.g = g; } static A.Point P(Point p) { return new A.Point(p.X, p.Y); }
        void End() { if (!open) return; bool c = closes; g.Steps.Add(x => x.EndFigure(c)); open = false; }
        public void BeginFigure(Point p, bool filled, bool closed) { End(); g.Steps.Add(x => x.BeginFigure(P(p), filled)); open = true; closes = closed; }
        public void LineTo(Point p, bool stroked, bool smooth) { g.Steps.Add(x => x.LineTo(P(p))); }
        public void PolyLineTo(IList<Point> l, bool stroked, bool smooth) { var all = new Point[l.Count]; l.CopyTo(all, 0); g.Steps.Add(x => { foreach (Point p in all) x.LineTo(P(p)); }); }
        public void ArcTo(Point p, Size size, double angle, bool large, SweepDirection sweep, bool stroked, bool smooth) { g.Steps.Add(x => x.ArcTo(P(p), new A.Size(size.Width, size.Height), angle * Math.PI / 180, large, sweep == SweepDirection.Clockwise ? M.SweepDirection.Clockwise : M.SweepDirection.CounterClockwise)); }
        public void BezierTo(Point a, Point b, Point p, bool stroked, bool smooth) { g.Steps.Add(x => x.CubicBezierTo(P(a), P(b), P(p))); }
        public void QuadraticBezierTo(Point a, Point p, bool stroked, bool smooth) { g.Steps.Add(x => x.QuadraticBezierTo(P(a), P(p))); }
        public void Close() { End(); }
        public void Dispose() { End(); }
    }

    // ---- words
    public sealed class FontFamily { public readonly M.FontFamily Own; public FontFamily(string names) { Own = new M.FontFamily(names); } }
    public sealed class Typeface { internal readonly M.Typeface Own; public Typeface(FontFamily f, FontStyle s, FontWeight w, FontStretch t) { Own = new M.Typeface(f.Own, M.FontStyle.Normal, (M.FontWeight)w.Value); } }
    public sealed class FormattedText
    {
        public FormattedText(string s, CultureInfo c, FlowDirection d, Typeface t, double size, Brush b) : this(s, c, d, t, size, b, 1) { }
        internal readonly M.FormattedText Own; public readonly string Text; public FormattedText(string s, CultureInfo c, FlowDirection d, Typeface t, double size, Brush b, double pixels) { Text = s; Own = new M.FormattedText(s, c, M.FlowDirection.LeftToRight, t.Own, size, b.Own); }
        public double MaxTextWidth { set { Own.MaxTextWidth = value; } }
        public double MaxTextHeight { set { Own.MaxTextHeight = value; } }
        public double LineHeight { set { Own.LineHeight = value; } }
        public int MaxLineCount { set { Own.MaxLineCount = value; } }
        public TextTrimming Trimming { set { Own.Trimming = value == TextTrimming.WordEllipsis ? M.TextTrimming.WordEllipsis : value == TextTrimming.CharacterEllipsis ? M.TextTrimming.CharacterEllipsis : M.TextTrimming.None; } }
        public double Width { get { return Own.Width; } }
        public double WidthIncludingTrailingWhitespace { get { return Own.WidthIncludingTrailingWhitespace; } }
        public double Height { get { return Own.Height; } }
        public void SetForegroundBrush(Brush b) { Own.SetForegroundBrush(b.Own); }
        public void SetForegroundBrush(Brush b, int from, int length) { Own.SetForegroundBrush(b.Own, from, length); }
    }

    // ---- the picture
    public sealed class DrawingContext : IDisposable
    {
        readonly M.DrawingContext c; readonly Stack<IDisposable> pushed = new Stack<IDisposable>(); public DrawingContext(M.DrawingContext own) { c = own; }
        internal static A.Rect R(Rect r) { return r.IsEmpty ? new A.Rect() : new A.Rect(r.X, r.Y, r.Width, r.Height); }
        static M.IBrush B(Brush b) { return b == null ? null : b.Own; }
        static M.IPen P(Pen p) { return p == null || p.Brush == null || p.Thickness <= 0 ? null : p.Own; }
        static A.Point At(Point p) { return new A.Point(p.X, p.Y); }
        public void DrawGeometry(Brush b, Pen p, Geometry g) { if (g != null) c.DrawGeometry(B(b), P(p), g.Own); }
        public void DrawEllipse(Brush b, Pen p, Point m, double x, double y) { c.DrawEllipse(B(b), P(p), At(m), Math.Abs(x), Math.Abs(y)); }
        public void DrawRectangle(Brush b, Pen p, Rect r) { c.DrawRectangle(B(b), P(p), R(r)); }
        public void DrawRoundedRectangle(Brush b, Pen p, Rect r, double x, double y) { if (!r.IsEmpty) c.DrawRectangle(B(b), P(p), R(r), Math.Max(0, Math.Min(x, r.Width / 2)), Math.Max(0, Math.Min(y, r.Height / 2))); }
        public void DrawLine(Pen p, Point a, Point b) { c.DrawLine(P(p), At(a), At(b)); }
        public void DrawText(FormattedText t, Point p) { c.DrawText(t.Own, At(p)); }
        public void PushTransform(Transform t) { pushed.Push(c.PushTransform(t.Value.Own)); }
        public void PushOpacity(double o) { pushed.Push(c.PushOpacity(Math.Max(0, Math.Min(1, o)))); }
        public void PushClip(Geometry g) { pushed.Push(c.PushGeometryClip(g.Own)); }
        public void Pop() { pushed.Pop().Dispose(); }
        public void Dispose() { while (pushed.Count > 0) Pop(); }
    }

    /// <summary>Once for every picture on the screen, as long as somebody listens.</summary>
    public sealed class CompositionTarget
    {
        internal double Scaling = 1; public Matrix TransformToDevice { get { return new Matrix(Scaling, 0, 0, Scaling, 0, 0); } }
        static EventHandler all; static A.Threading.DispatcherTimer timer;
        public static event EventHandler Rendering
        {
            add { all += value; if (timer == null) { timer = new A.Threading.DispatcherTimer(A.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000 / 60.0) }; timer.Tick += delegate { EventHandler f = all; if (f != null) f(null, EventArgs.Empty); }; } timer.Start(); }
            remove { all -= value; if (all == null && timer != null) timer.Stop(); }
        }
    }
}
