using System;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;
using iNKORE.UI.WPF.Modern;

namespace CrystalFolders
{
    /// <summary>The colours of the program. One or two of the user's own make all of them, for the light and for the dark theme.</summary>
    public static class Skin
    {
        public const string First = "#5CCBEA", Second = "#3B9EE5"; // the blue of the logo

        // ---- What a style asks of a control ----

        /// <summary>What comes up over a button under the mouse.</summary>
        public static readonly DependencyProperty OverProperty = DependencyProperty.RegisterAttached("Over", typeof(Brush), typeof(Skin));
        public static Brush GetOver(DependencyObject d) => (Brush)d.GetValue(OverProperty);
        public static void SetOver(DependencyObject d, Brush value) => d.SetValue(OverProperty, value);

        /// <summary>The roundness of the corners; never more than half the height, which makes a capsule.</summary>
        public static readonly DependencyProperty RadiusProperty = DependencyProperty.RegisterAttached("Radius", typeof(double), typeof(Skin), new PropertyMetadata(999.0));
        public static double GetRadius(DependencyObject d) => (double)d.GetValue(RadiusProperty);
        public static void SetRadius(DependencyObject d, double value) => d.SetValue(RadiusProperty, value);

        // ---- Colours ----

        private static Color _first, _second;

        public static void Apply(string first, string second)
        {
            _first = Read(first, Read(First, Colors.White));
            _second = Read(second, _first);
            Show();
        }

        /// <summary>Also when the theme has changed.</summary>
        public static void Show()
        {
            var light = ThemeManager.Current.ActualApplicationTheme == ApplicationTheme.Light;
            var a = Fit(_first, light);
            if (ThemeManager.Current.AccentColor != a) ThemeManager.Current.AccentColor = a;
            var all = Application.Current.Resources.MergedDictionaries;
            all[all.Count - 2] = Make(a, Fit(_second, light), light); // the last one is the language
        }

        private static ResourceDictionary Make(Color a, Color b, bool light)
        {
            var all = new ResourceDictionary();
            Color ground = light ? Rgb(0xF3F3F3) : Rgb(0x202020), ink = light ? Colors.Black : Colors.White;
            var on = Math.Min(Contrast(Colors.White, a), Contrast(Colors.White, b)) >= 3.6 ? Colors.White : Mix(a, Colors.Black, 0.86);
            Brush Solid(Color c) { var brush = new SolidColorBrush(c); brush.Freeze(); return brush; }
            Brush Both(Color c, Color d) { var brush = new LinearGradientBrush(c, d, new Point(0, 0), new Point(1, 1)); brush.Freeze(); return brush; }
            Brush none = Brushes.Transparent, fill = Both(a, b), over = Both(Mix(a, ink, 0.1), Mix(b, ink, 0.1)), inset = Solid(Alpha(ink, 0.05));
            var pop = Solid(Mix(ground, Colors.White, light ? 0.6 : 0.05));

            // What is chosen is a clear, soft tint; the full colour is only for what is switched on or is the main thing to press
            all["BrandFill"] = fill;
            all["BrandSoft"] = Both(Alpha(a, 0.24), Alpha(b, 0.24));
            all["BrandMark"] = Both(Alpha(a, 0.42), Alpha(b, 0.42));
            all["Brand"] = Solid(a);
            all["OnBrand"] = Solid(on);
            all["IconInk"] = Solid(light ? Mix(a, Rgb(0x3A4250), 0.55) : Mix(a, Colors.White, 0.62));
            all["Banner"] = Both(Mix(a, light ? Colors.White : Rgb(0x0B0D12), light ? 0.62 : 0.68), Mix(b, light ? Colors.White : Rgb(0x0B0D12), light ? 0.78 : 0.82));
            all["WindowGround"] = Solid(ground);
            all["PageGround"] = Solid(Alpha(ink, light ? 0.027 : 0.032));
            all["PopGround"] = pop;
            all["Inset"] = inset;
            all["Hover"] = Solid(Alpha(a, 0.13));
            all["Edge"] = Solid(Alpha(ink, 0.22));
            all["SectionGround"] = Solid(Alpha(ink, light ? 0.018 : 0.025)); // a part of a card
            all["SectionLine"] = Solid(Alpha(ink, light ? 0.09 : 0.10));
            all["Line"] = Solid(Alpha(ink, 0.08));
            all["Glint"] = Solid(light ? Mix(a, Colors.White, 0.7) : Colors.White);

            // The library has the same colours, and no frames
            all["CardBackgroundFillColorDefaultBrush"] = Solid(light ? Colors.White : Alpha(Colors.White, 0.05));
            foreach (var key in new[] { "CardStrokeColorDefaultBrush", "CardStrokeColorDefaultSolidBrush", "SurfaceStrokeColorFlyoutBrush", "SurfaceStrokeColorDefaultBrush", "FlyoutBorderThemeBrush",
                "ContentDialogBorderBrush", "ContentDialogSeparatorBorderBrush", "ContentDialogTopOverlay", "ToolTipBorderBrush", "ToggleSwitchStrokeOff", "ToggleSwitchStrokeOffPointerOver", "ToggleSwitchStrokeOffPressed", "ProgressBarBorderBrush" }) all[key] = none;
            foreach (var key in new[] { "FlyoutPresenterBackground", "ContentDialogBackground", "ToolTipBackgroundBrush" }) all[key] = pop;
            foreach (var key in new[] { "SystemControlForegroundAccentBrush", "AccentTextFillColorPrimaryBrush", "AccentTextFillColorSecondaryBrush", "AccentTextFillColorTertiaryBrush" }) all[key] = all["Brand"];
            all["ProgressBarForeground"] = fill;
            all["ProgressBarBackground"] = all["Line"];
            foreach (var state in new[] { "", "PointerOver", "Pressed" })
            {
                foreach (var part in new[] { "ToggleSwitchFillOn" }) all[part + state] = state == "" ? fill : over;
                foreach (var part in new[] { "ToggleSwitchStrokeOn" }) all[part + state] = none;
                foreach (var knob in new[] { "ToggleSwitchKnobFillOn" }) all[knob + state] = all["OnBrand"];
                all["ToggleSwitchFillOff" + state] = Solid(Alpha(ink, state == "" ? 0.18 : 0.24));
                all["ToggleSwitchKnobFillOff" + state] = Brushes.White;
            }
            return all;
        }

        /// <summary>A sample of a choice.</summary>
        public static Brush Sample(string first, string second)
        {
            var a = Read(first, Read(First, Colors.White));
            return new LinearGradientBrush(a, Read(second, a), new Point(0, 0), new Point(1, 1));
        }

        /// <summary>"#1787E0", with or without the sign.</summary>
        public static bool TryRead(string text, out Color color)
        {
            color = default;
            var match = Regex.Match(text.Trim(), "^#?([0-9a-fA-F]{6})$");
            if (match.Success) color = Rgb(Convert.ToInt32(match.Groups[1].Value, 16));
            return match.Success;
        }

        public static Color Read(string text, Color other) => TryRead(text, out var color) ? color : other;

        // ---- Arithmetic ----

        private static Color Rgb(int v) => Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        private static Color Alpha(Color c, double alpha) => Color.FromArgb((byte)(255 * alpha), c.R, c.G, c.B);
        private static Color Mix(Color a, Color b, double share) => FolderArt.Mix(a, b, share);

        private static double Luminance(Color c)
        {
            double Part(byte v) { var x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
            return 0.2126 * Part(c.R) + 0.7152 * Part(c.G) + 0.0722 * Part(c.B);
        }

        public static double Contrast(Color a, Color b)
        {
            double x = Luminance(a), y = Luminance(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        /// <summary>The same colour, made darker on white or lighter on black until it can be read.</summary>
        public static Color Fit(Color c, bool light)
        {
            var back = light ? Colors.White : Rgb(0x2B2B2B);
            var (h, s, l) = ToHsl(c);
            for (var i = 0; i < 100 && Contrast(c, back) < (light ? 4.5 : 5); i++) c = FromHsl(h, s, l = Math.Max(0, Math.Min(1, l + (light ? -0.01 : 0.01))));
            return c;
        }

        private static (double H, double S, double L) ToHsl(Color c)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min, l = (max + min) / 2;
            if (d == 0) return (0, 0, l);
            var h = max == r ? (g - b) / d + (g < b ? 6 : 0) : max == g ? (b - r) / d + 2 : (r - g) / d + 4;
            return (h * 60, d / (1 - Math.Abs(2 * l - 1)), l);
        }

        private static Color FromHsl(double h, double s, double l)
        {
            double v = l + s * Math.Min(l, 1 - l);
            return ColorPick.FromHsv(h, v == 0 ? 0 : Math.Min(1, 2 * (1 - l / v)), v);
        }
    }

    /// <summary>A plain rounded ground without a frame. Its corners stay true circles at any height.</summary>
    public class Capsule : FrameworkElement
    {
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Capsule), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(Capsule), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(nameof(Radius), typeof(double), typeof(Capsule), new FrameworkPropertyMetadata(999.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
        public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }

        protected override void OnRender(DrawingContext to)
        {
            const double line = 2;
            var room = new Rect(RenderSize);
            if (Stroke != null && room.Width > line && room.Height > line) room.Inflate(-line / 2, -line / 2);
            var r = Math.Min(Radius, Math.Min(room.Width, room.Height) / 2);
            to.DrawRoundedRectangle(Fill, Stroke == null ? null : new Pen(Stroke, line), room, r, r);
        }
    }
}
