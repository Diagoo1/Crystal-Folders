using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace CrystalFolders
{
    /// <summary>Any colour: a field for strength and light, a bar for the tone, and a box for the code.</summary>
    public class ColorPick : StackPanel
    {
        private const double Wide = 252, High = 150, Bar = 18;
        private readonly GradientStop _tone = new(Colors.Red, 1);
        private readonly Ellipse _dot = Dot(18), _mark = Dot(18);
        private readonly TextBox _code = new() { Width = 116, Height = 34, MaxLength = 7, HorizontalAlignment = HorizontalAlignment.Left };
        private readonly Border _shown = new() { Width = 34, Height = 34, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 10, 0) };
        private double _h, _s, _v;
        private bool _showing;

        public event Action<Color>? Chosen;

        public ColorPick(Color color, string fieldName, string toneName, string codeName)
        {
            Width = Wide;
            FlowDirection = FlowDirection.LeftToRight; // a map, not a text
            var field = new Canvas { Width = Wide, Height = High, ClipToBounds = false, Focusable = true, Cursor = Cursors.Cross, Background = Brushes.Transparent };
            field.Children.Add(Layer(High, new LinearGradientBrush(new GradientStopCollection { new(Colors.White, 0), _tone }, 0)));
            field.Children.Add(Layer(High, new LinearGradientBrush(Colors.Transparent, Colors.Black, 90)));
            field.Children.Add(_dot);
            var tones = new GradientStopCollection();
            for (var i = 0; i <= 6; i++) tones.Add(new GradientStop(FromHsv(i * 60, 1, 1), i / 6.0));
            var bar = new Canvas { Width = Wide, Height = Bar, Margin = new Thickness(0, 14, 0, 14), Focusable = true, Cursor = Cursors.Hand, Background = Brushes.Transparent };
            bar.Children.Add(Layer(Bar, new LinearGradientBrush(tones, 0)));
            bar.Children.Add(_mark);
            AutomationProperties.SetName(field, fieldName);
            AutomationProperties.SetName(bar, toneName);
            AutomationProperties.SetName(_code, codeName);
            _code.ToolTip = codeName;
            _code.SetResourceReference(StyleProperty, "Field");
            Skin.SetRadius(_code, 10);

            Follow(field, p => { _s = p.X / Wide; _v = 1 - p.Y / High; }, (x, y) => { _s = Inside(_s + x * 0.02); _v = Inside(_v - y * 0.02); });
            Follow(bar, p => _h = Math.Min(359.9, p.X / Wide * 360), (x, y) => _h = (_h + (x - y) * 3 + 360) % 360);
            _code.TextChanged += (_, _) =>
            {
                if (_showing || !TryRead(_code.Text, out var typed)) return;
                Take(typed);
                Show(false);
                Chosen?.Invoke(typed);
            };
            Children.Add(field);
            Children.Add(bar);
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(_shown);
            row.Children.Add(_code);
            Children.Add(row);
            Set(color);
        }

        /// <summary>"#1787E0", with or without the sign.</summary>
        public static bool TryRead(string text, out Color color) => Skin.TryRead(text, out color);

        public void Set(Color color) { Take(color); Show(true); }

        public static string Write(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        public static Color FromHsv(double h, double s, double v)
        {
            byte Part(double n) { var k = (n + h / 60) % 6; return (byte)Math.Round(255 * (v - v * s * Math.Max(0, Math.Min(Math.Min(k, 4 - k), 1)))); }
            return Color.FromRgb(Part(5), Part(3), Part(1));
        }

        /// <summary>The same strength and light in another tone.</summary>
        public static Color Turned(Color color, double degrees)
        {
            var (h, s, v) = ToHsv(color, 210);
            return s < 0.12 ? FolderArt.Mix(color, v > 0.5 ? Colors.Black : Colors.White, 0.4) : FromHsv((h + degrees) % 360, s, v);
        }

        private void Take(Color c) => (_h, _s, _v) = ToHsv(c, _h);

        /// <param name="grey">The tone of a colour that has none.</param>
        private static (double, double, double) ToHsv(Color c, double grey)
        {
            double r = c.R / 255.0, g = c.G / 255.0, b = c.B / 255.0, max = Math.Max(r, Math.Max(g, b)), d = max - Math.Min(r, Math.Min(g, b));
            var h = grey; // a grey keeps the tone of before
            if (d > 0) h = (max == r ? (g - b) / d + 6 : max == g ? (b - r) / d + 2 : (r - g) / d + 4) % 6 * 60;
            return (h, max == 0 ? 0 : d / max, max);
        }

        private void Follow(Canvas area, Action<Point> at, Action<int, int> step)
        {
            void Move(MouseEventArgs e) { var p = e.GetPosition(area); at(new Point(Math.Max(0, Math.Min(area.Width, p.X)), Math.Max(0, Math.Min(area.Height, p.Y)))); Tell(); }
            area.MouseLeftButtonDown += (_, e) => { area.Focus(); area.CaptureMouse(); Move(e); e.Handled = true; };
            area.MouseMove += (_, e) => { if (area.IsMouseCaptured) Move(e); };
            area.MouseLeftButtonUp += (_, _) => area.ReleaseMouseCapture();
            area.KeyDown += (_, e) =>
            {
                int x = e.Key == Key.Right ? 1 : e.Key == Key.Left ? -1 : 0, y = e.Key == Key.Down ? 1 : e.Key == Key.Up ? -1 : 0;
                if (x == 0 && y == 0) return;
                step(x, y);
                Tell();
                e.Handled = true;
            };
        }

        private void Tell() { Show(true); Chosen?.Invoke(FromHsv(_h, _s, _v)); }

        private void Show(bool code)
        {
            var color = FromHsv(_h, _s, _v);
            _tone.Color = FromHsv(_h, 1, 1);
            _shown.Background = new SolidColorBrush(color);
            Place(_dot, _s * Wide, (1 - _v) * High);
            Place(_mark, _h / 360 * Wide, Bar / 2);
            if (!code) return;
            _showing = true;
            _code.Text = Write(color);
            _showing = false;
        }

        private static double Inside(double n) => Math.Max(0, Math.Min(1, n));
        private static void Place(Ellipse dot, double x, double y) { Canvas.SetLeft(dot, x - dot.Width / 2); Canvas.SetTop(dot, y - dot.Height / 2); }
        private static Rectangle Layer(double height, Brush fill) => new() { Width = Wide, Height = height, RadiusX = 9, RadiusY = 9, Fill = fill };
        private static Ellipse Dot(double size) => new() { Width = size, Height = size, Stroke = Brushes.White, StrokeThickness = 3, IsHitTestVisible = false, Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 4, ShadowDepth = 0, Opacity = 0.7 } };
    }
}
