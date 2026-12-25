// The few types of WPF that the shared code speaks in, for the Mac: points and rectangles with the same rules, and a control of another program.
using System;
using System.Globalization;
using System.Linq;

namespace System.Windows
{
    public struct Point : IEquatable<Point>
    {
        public double X { get; set; }
        public double Y { get; set; }
        public Point(double x, double y) { X = x; Y = y; }
        public static Vector operator -(Point a, Point b) { return new Vector(a.X - b.X, a.Y - b.Y); }
        public static Point operator +(Point a, Vector b) { return new Point(a.X + b.X, a.Y + b.Y); }
        public static Point operator -(Point a, Vector b) { return new Point(a.X - b.X, a.Y - b.Y); }
        public static bool operator ==(Point a, Point b) { return a.X == b.X && a.Y == b.Y; }
        public static bool operator !=(Point a, Point b) { return !(a == b); }
        public bool Equals(Point o) { return this == o; }
        public override bool Equals(object o) { return o is Point p && this == p; }
        public override int GetHashCode() { return HashCode.Combine(X, Y); }
        public override string ToString() { return X.ToString(CultureInfo.InvariantCulture) + "," + Y.ToString(CultureInfo.InvariantCulture); }
        public void Offset(double x, double y) { X += x; Y += y; }
    }

    public struct Vector
    {
        public double X { get; set; }
        public double Y { get; set; }
        public Vector(double x, double y) { X = x; Y = y; }
        public double Length { get { return Math.Sqrt(X * X + Y * Y); } }
        public double LengthSquared { get { return X * X + Y * Y; } }
        public static Vector operator *(Vector v, double k) { return new Vector(v.X * k, v.Y * k); }
        public static Vector operator *(double k, Vector v) { return v * k; }
        public static double operator *(Vector a, Vector b) { return a.X * b.X + a.Y * b.Y; }
        public static Vector operator /(Vector v, double k) { return new Vector(v.X / k, v.Y / k); }
        public static Vector operator +(Vector a, Vector b) { return new Vector(a.X + b.X, a.Y + b.Y); }
        public static Vector operator -(Vector a, Vector b) { return new Vector(a.X - b.X, a.Y - b.Y); }
        public static Vector operator -(Vector a) { return new Vector(-a.X, -a.Y); }
        public void Normalize() { double l = Length; if (l > 0) { X /= l; Y /= l; } }
    }

    public struct Size : IEquatable<Size>
    {
        public double Width { get; set; }
        public double Height { get; set; }
        public Size(double w, double h) { Width = w; Height = h; }
        public static Size Empty { get { return new Size(double.NegativeInfinity, double.NegativeInfinity); } }
        public bool IsEmpty { get { return Width < 0; } }
        public static bool operator ==(Size a, Size b) { return a.Width == b.Width && a.Height == b.Height; }
        public static bool operator !=(Size a, Size b) { return !(a == b); }
        public bool Equals(Size o) { return this == o; }
        public override bool Equals(object o) { return o is Size s && this == s; }
        public override int GetHashCode() { return HashCode.Combine(Width, Height); }
        public override string ToString() { return Width.ToString(CultureInfo.InvariantCulture) + "," + Height.ToString(CultureInfo.InvariantCulture); }
    }

    /// <summary>Empty is a rectangle of its own that contains nothing; touching edges count as inside. Both are rules of WPF that the shared code relies on.</summary>
    public struct Rect : IEquatable<Rect>
    {
        double x, y, w, h;
        public Rect(double x, double y, double width, double height) { if (width < 0 || height < 0) throw new ArgumentException("A rectangle cannot have a negative size."); this.x = x; this.y = y; w = width; h = height; }
        public Rect(Point at, Size size) : this(at.X, at.Y, size.Width, size.Height) { }
        public Rect(Size size) : this(0, 0, size.Width, size.Height) { }
        public Rect(Point a, Point b) : this(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)) { }
        public static Rect Empty { get { return new Rect { x = double.PositiveInfinity, y = double.PositiveInfinity, w = double.NegativeInfinity, h = double.NegativeInfinity }; } }
        public bool IsEmpty { get { return w < 0; } }
        public double X { get { return x; } set { Change(); x = value; } }
        public double Y { get { return y; } set { Change(); y = value; } }
        public double Width { get { return w; } set { Change(); w = value; } }
        public double Height { get { return h; } set { Change(); h = value; } }
        void Change() { if (IsEmpty) throw new InvalidOperationException("The empty rectangle cannot be changed."); }
        public double Left { get { return x; } }
        public double Top { get { return y; } }
        public double Right { get { return IsEmpty ? double.NegativeInfinity : x + w; } }
        public double Bottom { get { return IsEmpty ? double.NegativeInfinity : y + h; } }
        public Point TopLeft { get { return new Point(Left, Top); } }
        public Point TopRight { get { return new Point(Right, Top); } }
        public Point BottomLeft { get { return new Point(Left, Bottom); } }
        public Point BottomRight { get { return new Point(Right, Bottom); } }
        public Point Location { get { return new Point(x, y); } set { Change(); x = value.X; y = value.Y; } }
        public Size Size { get { return IsEmpty ? Size.Empty : new Size(w, h); } set { w = value.Width; h = value.Height; } }
        public bool Contains(Point p) { return Contains(p.X, p.Y); }
        public bool Contains(double px, double py) { return !IsEmpty && px >= x && px - w <= x && py >= y && py - h <= y; }
        public bool Contains(Rect r) { return !IsEmpty && !r.IsEmpty && x <= r.x && y <= r.y && x + w >= r.x + r.w && y + h >= r.y + r.h; }
        public bool IntersectsWith(Rect r) { return !IsEmpty && !r.IsEmpty && r.Left <= Right && r.Right >= Left && r.Top <= Bottom && r.Bottom >= Top; }
        public void Intersect(Rect r)
        {
            if (!IntersectsWith(r)) { this = Empty; return; } double l = Math.Max(Left, r.Left), t = Math.Max(Top, r.Top); w = Math.Max(Math.Min(Right, r.Right) - l, 0); h = Math.Max(Math.Min(Bottom, r.Bottom) - t, 0); x = l; y = t;
        }
        public static Rect Intersect(Rect a, Rect b) { a.Intersect(b); return a; }
        public void Union(Rect r)
        {
            if (IsEmpty) { this = r; return; } if (r.IsEmpty) return; double l = Math.Min(Left, r.Left), t = Math.Min(Top, r.Top), right = Math.Max(Right, r.Right), bottom = Math.Max(Bottom, r.Bottom); x = l; y = t; w = right - l; h = bottom - t;
        }
        public void Union(Point p) { Union(new Rect(p, p)); }
        public static Rect Union(Rect a, Rect b) { a.Union(b); return a; }
        public void Inflate(double dx, double dy) { Change(); x -= dx; y -= dy; w += 2 * dx; h += 2 * dy; if (w < 0 || h < 0) this = Empty; }
        public static Rect Inflate(Rect r, double dx, double dy) { r.Inflate(dx, dy); return r; }
        public void Offset(double dx, double dy) { Change(); x += dx; y += dy; }
        public void Offset(Vector v) { Offset(v.X, v.Y); }
        public static Rect Offset(Rect r, double dx, double dy) { r.Offset(dx, dy); return r; }
        public static bool operator ==(Rect a, Rect b) { return a.x == b.x && a.y == b.y && a.w == b.w && a.h == b.h; }
        public static bool operator !=(Rect a, Rect b) { return !(a == b); }
        public bool Equals(Rect o) { return this == o; }
        public override bool Equals(object o) { return o is Rect r && this == r; }
        public override int GetHashCode() { return HashCode.Combine(x, y, w, h); }
        public override string ToString() { return IsEmpty ? "Empty" : string.Join(",", new[] { x, y, w, h }.Select(v => v.ToString(CultureInfo.InvariantCulture))); }
    }
}

namespace System.Windows.Automation
{
    /// <summary>A control of another program. The number belongs to the table in the native part, which lets go of the control when nobody holds this any more.</summary>
    public sealed class AutomationElement
    {
        public readonly long Id;
        public AutomationElement(long id) { Id = id; }
        ~AutomationElement() { Suzul.Mac.Free(Id); }
        /// <summary>For tests that need some control and never ask it anything.</summary>
        public static readonly AutomationElement RootElement = new AutomationElement(0);
    }
}
