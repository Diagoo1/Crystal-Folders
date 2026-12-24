using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CrystalFolders
{
    /// <summary>
    /// A colour to choose. The dot, its ring and its tick are one drawing with one centre, whatever the scale of the screen.
    /// Chosen: a ring of the same colour with clear air around the dot, and a tick. The ring means nothing else.
    /// </summary>
    public class ColorDot : FrameworkElement
    {
        private static DependencyProperty Make(string name, Type type, object? value, PropertyChangedCallback? changed = null) =>
            DependencyProperty.Register(name, type, typeof(ColorDot), new FrameworkPropertyMetadata(value, FrameworkPropertyMetadataOptions.AffectsRender, changed));
        private static PropertyChangedCallback Move(string part, int ms, double end = 1) => (d, e) =>
        {
            var dot = (ColorDot)d;
            var property = part == nameof(Chosen) ? ChosenProperty : part == nameof(Near) ? NearProperty : PressProperty;
            Motion.To(dot, property, (bool)e.NewValue ? end : 0, dot.IsVisible ? ms : 0);
        };

        public static readonly DependencyProperty FillProperty = Make(nameof(Fill), typeof(Brush), null);
        public static readonly DependencyProperty InkProperty = Make(nameof(Ink), typeof(Brush), Brushes.White);
        public static readonly DependencyProperty RadiusProperty = Make(nameof(Radius), typeof(double), 999.0);
        private static readonly DependencyProperty ChosenProperty = Make(nameof(Chosen), typeof(double), 0.0);
        private static readonly DependencyProperty NearProperty = Make(nameof(Near), typeof(double), 0.0);
        private static readonly DependencyProperty PressProperty = Make(nameof(Press), typeof(double), 0.0);
        public static readonly DependencyProperty IsChosenProperty = Make(nameof(IsChosen), typeof(bool), false, Move(nameof(Chosen), 180));
        public static readonly DependencyProperty IsNearProperty = Make(nameof(IsNear), typeof(bool), false, Move(nameof(Near), 140));
        public static readonly DependencyProperty IsPressedProperty = Make(nameof(IsPressed), typeof(bool), false, Move(nameof(Press), 90));

        public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        public Brush? Ink { get => (Brush?)GetValue(InkProperty); set => SetValue(InkProperty, value); }
        /// <summary>Of the corners; a circle if it is large.</summary>
        public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
        public bool IsChosen { get => (bool)GetValue(IsChosenProperty); set => SetValue(IsChosenProperty, value); }
        public bool IsNear { get => (bool)GetValue(IsNearProperty); set => SetValue(IsNearProperty, value); }
        public bool IsPressed { get => (bool)GetValue(IsPressedProperty); set => SetValue(IsPressedProperty, value); }
        private double Chosen => (double)GetValue(ChosenProperty);
        private double Near => (double)GetValue(NearProperty);
        private double Press => (double)GetValue(PressProperty);

        private static readonly Geometry Sign = Tick();
        private static Geometry Tick()
        {
            var sign = Geometry.Parse("M-5,0.2 L-1.6,3.6 L5,-3.2");
            sign.Freeze();
            return sign;
        }

        protected override void OnRender(DrawingContext to)
        {
            double w = ActualWidth, h = ActualHeight, size = Math.Min(w, h), k = Math.Min(1, size / 36), on = Chosen;
            if (size <= 0) return;
            to.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h)); // answers to the mouse as a whole

            void Shape(Brush? fill, Pen? pen, double inset, double beyond)
            {
                var room = new Rect(inset, inset, Math.Max(0, w - 2 * inset), Math.Max(0, h - 2 * inset));
                var r = Math.Min(Radius + beyond, Math.Min(room.Width, room.Height) / 2);
                to.DrawRoundedRectangle(fill, pen, room, r, r);
            }

            // The dot gives way for the ring; hover and press move it by less than a pixel or two
            var body = (4 + 2.5 * on - 1.2 * Near * (1 - on) + 1.2 * Press) * k;
            Shape(Fill, null, body, 0);
            if (on <= 0) return;
            to.PushOpacity(on);
            var line = 2 * k;
            Shape(null, new Pen(Fill, line), 0.5 + line / 2 + 1.5 * (1 - on), body - 0.5 - line / 2);
            to.PushTransform(new TranslateTransform(w / 2, h / 2));
            var tick = Math.Max(0.75, Math.Min(1.15, size / 36));
            to.PushTransform(new ScaleTransform(tick, tick));
            to.DrawGeometry(null, new Pen(Ink, 2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Sign);
            to.Pop();
            to.Pop();
            to.Pop();
        }
    }
}
