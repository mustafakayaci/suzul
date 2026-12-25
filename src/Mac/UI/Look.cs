// The look of the Mac interface: the colours of Theme.cs as resources, and the few kinds of buttons, texts and boxes. The same measures as src/UI/Styles.xaml.
using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;

namespace Suzul
{
    static class Look
    {
        // ---- colours: every brush is known by its name, and changes everywhere when the Mac goes dark
        public static void Apply(Application app)
        {
            Theme t = Theme.Current; foreach (string n in Names) app.Resources[n] = t[n].Own; app.Resources["TextFont"] = Theme.TextFont.Own; app.RequestedThemeVariant = t.Kind == ThemeKind.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        }
        static readonly string[] Names = { "Page", "Card", "Panel", "Stroke", "Ink", "Soft", "Air", "Sun", "Fill", "Primary", "OnPrimary", "Danger", "Hover", "Press", "Focus", "OnFill", "Knob", "Edge" };
        public static T Paint<T>(this T c, AvaloniaProperty p, string brush) where T : AvaloniaObject { c.Bind(p, new DynamicResourceExtension(brush)); return c; }
        static Setter Set(AvaloniaProperty p, object v) { return new Setter(p, v); }
        static Setter Set(AvaloniaProperty p, string brush, bool resource) { return new Setter(p, new DynamicResourceExtension(brush)); }

        public static readonly Geometry Mic = Geometry.Parse("M 10,2.6 C 8.2,2.6 7,3.9 7,5.6 L 7,9.6 C 7,11.3 8.2,12.6 10,12.6 C 11.8,12.6 13,11.3 13,9.6 L 13,5.6 C 13,3.9 11.8,2.6 10,2.6 Z M 4.2,9.4 C 4.4,12.9 6.8,15.1 10,15.1 C 13.2,15.1 15.6,12.9 15.8,9.4 M 10,15.1 L 10,17.6"),
            Stop = Geometry.Parse("M 6.6,5 L 13.4,5 C 14.4,5 15,5.6 15,6.6 L 15,13.4 C 15,14.4 14.4,15 13.4,15 L 6.6,15 C 5.6,15 5,14.4 5,13.4 L 5,6.6 C 5,5.6 5.6,5 6.6,5 Z"), Gear = Geometry.Parse("M 2.8,6.4 L 9.6,6.4 M 14.4,6.4 L 17.2,6.4 M 12,4 A 2.4,2.4 0 1 1 11.99,4 M 2.8,13.6 L 5.6,13.6 M 10.4,13.6 L 17.2,13.6 M 8,11.2 A 2.4,2.4 0 1 1 7.99,11.2"),
            Close = Geometry.Parse("M 5.4,5.4 L 14.6,14.6 M 14.6,5.4 L 5.4,14.6"), Check = Geometry.Parse("M 4.6,10.6 L 8.4,14.2 L 15.4,6.4"), Pin = Geometry.Parse("M 7.4,3.4 L 12.6,3.4 M 8.2,3.4 L 7.8,8.6 C 6.4,9.4 5.6,10.4 5.4,12 L 14.6,12 C 14.4,10.4 13.6,9.4 12.2,8.6 L 11.8,3.4 M 10,12 L 10,17"),
            Copy = Geometry.Parse("M 7.6,7.2 L 14.6,7.2 C 15.4,7.2 16,7.8 16,8.6 L 16,15.6 C 16,16.4 15.4,17 14.6,17 L 7.6,17 C 6.8,17 6.2,16.4 6.2,15.6 L 6.2,8.6 C 6.2,7.8 6.8,7.2 7.6,7.2 Z M 4.6,12.6 C 4.2,12.4 4,12 4,11.6 L 4,5.4 C 4,4.6 4.6,4 5.4,4 L 11.6,4 C 12,4 12.4,4.2 12.6,4.6");

        // ---- buttons
        static IControlTemplate Face(double round, Action<Border, Button> more)
        {
            return new FuncControlTemplate<Button>(delegate(Button b, INameScope scope)
            {
                var face = new Border { Name = "Face", CornerRadius = new CornerRadius(round), BorderThickness = new Thickness(1) }; face.Bind(Border.BackgroundProperty, b.GetObservable(TemplatedControl.BackgroundProperty)); face.Bind(Border.BorderBrushProperty, b.GetObservable(TemplatedControl.BorderBrushProperty)); more(face, b); scope.Register("Face", face); return face;
            });
        }
        static void Words(Border face, Button b)
        {
            var p = new ContentPresenter { Name = "PART_ContentPresenter", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; p.Bind(ContentPresenter.ContentProperty, b.GetObservable(ContentControl.ContentProperty)); p.Bind(ContentPresenter.MarginProperty, b.GetObservable(TemplatedControl.PaddingProperty)); p.Bind(TextElement.ForegroundProperty, b.GetObservable(TemplatedControl.ForegroundProperty)); face.Child = p;
        }
        static void Wide(Border face, Button b) { Words(face, b); ((ContentPresenter)face.Child).HorizontalAlignment = HorizontalAlignment.Stretch; }
        static void Icon(Border face, Button b)
        {
            var p = new Path { Name = "Icon", Width = 20, Height = 20, StrokeThickness = 1.6, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Stretch = Stretch.None, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; p.Bind(Path.DataProperty, new Binding("Content") { Source = b }); p.Bind(Shape.StrokeProperty, b.GetObservable(TemplatedControl.ForegroundProperty)); face.Child = p;
        }
        static Style Of(Func<Selector, Selector> s, params Setter[] all) { var x = new Style(s); foreach (Setter a in all) x.Setters.Add(a); return x; }
        static Selector Button(Selector x, string kind) { return x.OfType<Button>().Class(kind); }

        public static IEnumerable<IStyle> Styles()
        {
            foreach (string k in new[] { "icon", "plain", "main", "link" }) yield return Of(x => Button(x, k), Set(TemplatedControl.FontFamilyProperty, "TextFont", true), Set(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)), Set(Control.FocusAdornerProperty, null));
            yield return Of(x => Button(x, "icon"), Set(Layoutable.WidthProperty, 36.0), Set(Layoutable.HeightProperty, 36.0), Set(TemplatedControl.ForegroundProperty, "Soft", true), Set(TemplatedControl.BackgroundProperty, Brushes.Transparent), Set(TemplatedControl.BorderBrushProperty, Brushes.Transparent), Set(TemplatedControl.TemplateProperty, Face(10, Icon)));
            yield return Of(x => Button(x, "icon").Class(":pointerover"), Set(TemplatedControl.BackgroundProperty, "Hover", true)); yield return Of(x => Button(x, "icon").Class(":pressed"), Set(TemplatedControl.BackgroundProperty, "Press", true));
            yield return Of(x => Button(x, "icon").Class("on"), Set(TemplatedControl.BackgroundProperty, "Fill", true), Set(TemplatedControl.ForegroundProperty, "OnFill", true)); yield return Of(x => Button(x, "icon").Class(":focus-visible"), Set(TemplatedControl.BorderBrushProperty, "Focus", true));
            yield return Of(x => Button(x, "plain"), Set(TemplatedControl.FontSizeProperty, 14.0), Set(Layoutable.MinHeightProperty, 36.0), Set(Layoutable.MinWidthProperty, 88.0), Set(TemplatedControl.PaddingProperty, new Thickness(16, 0, 16, 1)), Set(TemplatedControl.ForegroundProperty, "Ink", true), Set(TemplatedControl.BackgroundProperty, "Card", true), Set(TemplatedControl.BorderBrushProperty, "Soft", true), Set(TemplatedControl.TemplateProperty, Face(9, Words)));
            yield return Of(x => Button(x, "plain").Class(":pointerover"), Set(TemplatedControl.BackgroundProperty, "Hover", true)); yield return Of(x => Button(x, "plain").Class(":pressed"), Set(TemplatedControl.BackgroundProperty, "Press", true));
            yield return Of(x => Button(x, "main"), Set(TemplatedControl.FontSizeProperty, 14.0), Set(TemplatedControl.FontWeightProperty, FontWeight.SemiBold), Set(Layoutable.MinHeightProperty, 36.0), Set(Layoutable.MinWidthProperty, 88.0), Set(TemplatedControl.PaddingProperty, new Thickness(16, 0, 16, 1)), Set(TemplatedControl.ForegroundProperty, "OnPrimary", true), Set(TemplatedControl.BackgroundProperty, "Primary", true), Set(TemplatedControl.BorderBrushProperty, "Primary", true), Set(TemplatedControl.TemplateProperty, Face(9, Words)));
            yield return Of(x => Button(x, "main").Class(":pointerover"), Set(Visual.OpacityProperty, 0.92)); yield return Of(x => Button(x, "main").Class(":pressed"), Set(Visual.OpacityProperty, 0.84));
            foreach (string k in new[] { "plain", "main" }) { yield return Of(x => Button(x, k).Class(":focus-visible"), Set(TemplatedControl.BorderBrushProperty, "Focus", true)); yield return Of(x => Button(x, k).Class(":disabled"), Set(Visual.OpacityProperty, 0.45)); }
            yield return Of(x => Button(x, "link"), Set(TemplatedControl.FontSizeProperty, 13.0), Set(TemplatedControl.FontWeightProperty, FontWeight.SemiBold), Set(TemplatedControl.ForegroundProperty, "Ink", true), Set(TemplatedControl.BorderBrushProperty, "Sun", true), Set(TemplatedControl.TemplateProperty, new FuncControlTemplate<Button>(delegate(Button b, INameScope s)
            {
                var under = new Border { BorderThickness = new Thickness(0, 0, 0, 1.5) }; under.Bind(Border.BorderBrushProperty, b.GetObservable(TemplatedControl.BorderBrushProperty)); Words(under, b); return new Border { Background = Brushes.Transparent, Padding = new Thickness(2, 4), Child = under };
            })));
            yield return Of(x => Button(x, "link").Class(":pointerover"), Set(TemplatedControl.BorderBrushProperty, "Ink", true)); yield return Of(x => Button(x, "link").Class(":focus-visible"), Set(TemplatedControl.BorderBrushProperty, "Focus", true));

            // The settings: names of the pages, one choice of a few, a choice with an explanation, a tile with a character.
            foreach (string k in new[] { "nav", "segment", "choice", "tile" }) yield return Of(x => Button(x, k), Set(TemplatedControl.FontFamilyProperty, "TextFont", true), Set(TemplatedControl.FontSizeProperty, 14.0), Set(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)), Set(Control.FocusAdornerProperty, null), Set(TemplatedControl.BackgroundProperty, Brushes.Transparent), Set(TemplatedControl.BorderBrushProperty, Brushes.Transparent), Set(TemplatedControl.ForegroundProperty, k == "nav" ? "Soft" : "Ink", true),
                Set(TemplatedControl.PaddingProperty, k == "nav" ? new Thickness(11, 0, 7, 1) : k == "segment" ? new Thickness(13, 6, 13, 7) : k == "choice" ? new Thickness(11) : new Thickness(6, 8)), Set(TemplatedControl.TemplateProperty, Face(k == "segment" ? 8 : 10, k == "segment" ? (Action<Border, Button>)Words : Wide)));
            foreach (string k in new[] { "nav", "segment", "choice", "tile" }) { yield return Of(x => Button(x, k).Class(":pointerover"), Set(TemplatedControl.BackgroundProperty, "Hover", true)); yield return Of(x => Button(x, k).Class(":focus-visible"), Set(TemplatedControl.BorderBrushProperty, "Focus", true)); }
            yield return Of(x => Button(x, "nav").Class("on"), Set(TemplatedControl.ForegroundProperty, "Ink", true), Set(TemplatedControl.FontWeightProperty, FontWeight.SemiBold)); yield return Of(x => Button(x, "segment").Class("on"), Set(TemplatedControl.BackgroundProperty, "Primary", true), Set(TemplatedControl.ForegroundProperty, "OnPrimary", true), Set(TemplatedControl.FontWeightProperty, FontWeight.SemiBold));
            yield return Of(x => Button(x, "tile"), Set(TemplatedControl.BorderBrushProperty, "Stroke", true)); yield return Of(x => Button(x, "tile").Class("on"), Set(TemplatedControl.BorderBrushProperty, "Fill", true), Set(TemplatedControl.BackgroundProperty, "Hover", true));

            // A box for a line of text: "bare" is the one in the bar, "box" those of the settings.
            foreach (string k in new[] { "bare", "box" }) yield return Of(x => x.OfType<TextBox>().Class(k), Set(TemplatedControl.FontFamilyProperty, "TextFont", true), Set(TemplatedControl.ForegroundProperty, "Ink", true), Set(TextBox.CaretBrushProperty, "Ink", true), Set(TextBox.SelectionBrushProperty, "Fill", true), Set(TextBox.SelectionForegroundBrushProperty, "OnFill", true), Set(Control.FocusAdornerProperty, null));
            yield return Of(x => x.OfType<TextBox>().Class("bare"), Set(TemplatedControl.FontSizeProperty, 16.0), Set(TemplatedControl.TemplateProperty, Box(false)));
            yield return Of(x => x.OfType<TextBox>().Class("box"), Set(TemplatedControl.FontSizeProperty, 14.0), Set(Layoutable.MinHeightProperty, 34.0), Set(TemplatedControl.BackgroundProperty, "Page", true), Set(TemplatedControl.BorderBrushProperty, "Stroke", true), Set(TemplatedControl.TemplateProperty, Box(true))); yield return Of(x => x.OfType<TextBox>().Class("box").Class(":focus"), Set(TemplatedControl.BorderBrushProperty, "Focus", true));
            yield return Of(x => x.OfType<ToolTip>(), Set(TemplatedControl.BackgroundProperty, "Card", true), Set(TemplatedControl.ForegroundProperty, "Ink", true), Set(TemplatedControl.BorderBrushProperty, "Stroke", true), Set(TemplatedControl.FontFamilyProperty, "TextFont", true), Set(TemplatedControl.FontSizeProperty, 13.0), Set(Layoutable.MaxWidthProperty, 420.0));

            // Scroll bars as macOS has them: only a thin thumb, no arrows.
            foreach (string way in new[] { ":vertical", ":horizontal" }) yield return Of(x => x.OfType<ScrollBar>().Class(way), Set(TemplatedControl.BackgroundProperty, Brushes.Transparent), Set(TemplatedControl.TemplateProperty, new FuncControlTemplate<ScrollBar>(delegate(ScrollBar b, INameScope s)
            {
                bool tall = b.Orientation == Orientation.Vertical; var thumb = new Thumb { Template = new FuncControlTemplate<Thumb>((t, n) => new Border { Background = Brushes.Transparent, Child = new Border { CornerRadius = new CornerRadius(3), Margin = tall ? new Thickness(3, 2) : new Thickness(2, 3), Opacity = 0.45 }.Paint(Border.BackgroundProperty, "Soft") }) }; if (tall) thumb.MinHeight = 32; else thumb.MinWidth = 32;
                Func<string, RepeatButton> air = delegate(string name) { var r = new RepeatButton { Name = name, Focusable = false, Template = new FuncControlTemplate<RepeatButton>((q, n) => new Border { Background = Brushes.Transparent }) }; s.Register(name, r); return r; }; var track = new Track { Name = "PART_Track", Orientation = b.Orientation, IsDirectionReversed = tall, Thumb = thumb, DecreaseButton = air("PART_PageUpButton"), IncreaseButton = air("PART_PageDownButton") }; s.Register("PART_Track", track);
                foreach (AvaloniaProperty p in new AvaloniaProperty[] { Track.MinimumProperty, Track.MaximumProperty, Track.ViewportSizeProperty, Track.ValueProperty }) track.Bind(p, new Binding(p.Name) { Source = b, Mode = p == Track.ValueProperty ? BindingMode.TwoWay : BindingMode.OneWay }); return new Border { Width = tall ? 12 : double.NaN, Height = tall ? double.NaN : 12, Background = Brushes.Transparent, Child = track };
            })));
            // The slider: a line with the glider on it.
            yield return Of(x => x.OfType<Slider>().Class("glide"), Set(Layoutable.HeightProperty, 28.0), Set(TemplatedControl.TemplateProperty, new FuncControlTemplate<Slider>(delegate(Slider b, INameScope s)
            {
                Func<string, string, RepeatButton> part = delegate(string name, string brush) { var r = new RepeatButton { Name = name, Focusable = false, Template = new FuncControlTemplate<RepeatButton>((q, n) => new Border { Background = Brushes.Transparent, Child = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Center }.Paint(Border.BackgroundProperty, brush) }) }; s.Register(name, r); return r; };
                var thumb = new Thumb { Name = "thumb", Width = 16, Height = 16, Cursor = new Cursor(StandardCursorType.Hand), Template = new FuncControlTemplate<Thumb>((t, n) => new Ellipse().Paint(Shape.FillProperty, "Sun")) }; var track = new Track { Name = "PART_Track", Orientation = Orientation.Horizontal, Thumb = thumb, DecreaseButton = part("PART_DecreaseButton", "Air"), IncreaseButton = part("PART_IncreaseButton", "Stroke") }; s.Register("PART_Track", track);
                foreach (AvaloniaProperty p in new AvaloniaProperty[] { Track.MinimumProperty, Track.MaximumProperty, Track.ValueProperty }) track.Bind(p, new Binding(p.Name) { Source = b, Mode = p == Track.ValueProperty ? BindingMode.TwoWay : BindingMode.OneWay }); return new Border { Background = Brushes.Transparent, Child = track };
            })));

            // A switch: a track with a knob that is a small sun when it is on.
            yield return Of(x => x.OfType<ToggleButton>().Class("switch"), Set(InputElement.CursorProperty, new Cursor(StandardCursorType.Hand)), Set(Control.FocusAdornerProperty, null), Set(TemplatedControl.TemplateProperty, new FuncControlTemplate<ToggleButton>(delegate(ToggleButton b, INameScope s)
            {
                var knob = new Ellipse { Width = 14, Height = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0) }; var track = new Border { Width = 44, Height = 24, CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1.4), Child = knob };
                Action show = delegate { bool on = b.IsChecked == true; track.Paint(Border.BackgroundProperty, on ? "Fill" : "Card"); track.Paint(Border.BorderBrushProperty, b.IsFocused && b.Classes.Contains(":focus-visible") ? "Focus" : on ? "Fill" : "Soft"); knob.Paint(Shape.FillProperty, on ? "Knob" : "Soft"); knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left; };
                b.IsCheckedChanged += delegate { show(); }; b.GotFocus += delegate { show(); }; b.LostFocus += delegate { show(); }; show(); return track;
            })));
        }
        static IControlTemplate Box(bool frame)
        {
            return new FuncControlTemplate<TextBox>(delegate(TextBox b, INameScope scope)
            {
                var words = new TextPresenter { Name = "PART_TextPresenter", VerticalAlignment = VerticalAlignment.Center }; scope.Register("PART_TextPresenter", words); Action<AvaloniaProperty, AvaloniaProperty> tie = delegate(AvaloniaProperty to, AvaloniaProperty from) { words.Bind(to, new Binding { Source = b, Path = from.Name }); };
                tie(TextPresenter.CaretIndexProperty, TextBox.CaretIndexProperty); tie(TextPresenter.SelectionStartProperty, TextBox.SelectionStartProperty); tie(TextPresenter.SelectionEndProperty, TextBox.SelectionEndProperty); tie(TextPresenter.TextAlignmentProperty, TextBox.TextAlignmentProperty); tie(TextPresenter.TextWrappingProperty, TextBox.TextWrappingProperty); tie(TextPresenter.PasswordCharProperty, TextBox.PasswordCharProperty); tie(TextPresenter.RevealPasswordProperty, TextBox.RevealPasswordProperty);
                words.Bind(TextPresenter.TextProperty, new Binding("Text") { Source = b, Mode = BindingMode.TwoWay }); words.Bind(TextPresenter.SelectionBrushProperty, b.GetObservable(TextBox.SelectionBrushProperty)); words.Bind(TextPresenter.SelectionForegroundBrushProperty, b.GetObservable(TextBox.SelectionForegroundBrushProperty)); words.Bind(TextPresenter.CaretBrushProperty, b.GetObservable(TextBox.CaretBrushProperty));
                var scroll = new ScrollViewer { Name = "PART_ScrollViewer", Content = words, HorizontalScrollBarVisibility = b.TextWrapping == TextWrapping.Wrap ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = b.AcceptsReturn ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden, Focusable = false }; scope.Register("PART_ScrollViewer", scroll);
                if (!frame) return new Border { Background = Brushes.Transparent, Child = scroll }; var hint = new TextBlock { FontSize = 14, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis }; hint.Paint(TextBlock.ForegroundProperty, "Soft"); hint.Bind(TextBlock.TextProperty, new Binding("PlaceholderText") { Source = b }); Action empty = delegate { hint.IsVisible = string.IsNullOrEmpty(b.Text); }; b.TextChanged += delegate { empty(); }; empty();
                var edge = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(10, 6), Child = new Panel { Children = { hint, scroll } } }; edge.Bind(Border.BackgroundProperty, b.GetObservable(TemplatedControl.BackgroundProperty)); edge.Bind(Border.BorderBrushProperty, b.GetObservable(TemplatedControl.BorderBrushProperty)); return edge;
            });
        }

        // ---- texts and buttons in one word
        public static TextBlock Text(string s, double size, double line, string brush, bool bold = false, bool wrap = true)
        {
            var t = new TextBlock { Text = s, FontSize = size, LineHeight = line, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal }; t.Paint(TextBlock.ForegroundProperty, brush); t.Paint(TextBlock.FontFamilyProperty, "TextFont"); return t;
        }
        public static TextBlock Body(string s) { return Text(s, 14, 20, "Ink"); }
        public static TextBlock Note(string s) { return Text(s, 13, 19, "Soft"); }
        public static Button Make(string kind, object content, Action press) { var b = new Button { Content = content }; b.Classes.Add(kind); if (press != null) b.Click += delegate { press(); }; return b; }
        public static void Name(Control c, string s) { AutomationProperties.SetName(c, s); ToolTip.SetTip(c, s); }
        public static void Tag(Control c, string word, bool on) { if (on != c.Classes.Contains(word)) if (on) c.Classes.Add(word); else c.Classes.Remove(word); }
    }
}
