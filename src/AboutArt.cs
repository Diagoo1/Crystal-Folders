using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace CrystalFolders
{
    /// <summary>A bundle of fine curves across a banner.</summary>
    public class FineWaves : FrameworkElement
    {
        public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(nameof(Stroke), typeof(Brush), typeof(FineWaves), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }

        protected override void OnRender(DrawingContext to)
        {
            double x = ActualWidth / 600, y = ActualHeight / 120;
            Point P(double px, double py) => new(px * x, py * y);
            for (var k = 0; k < 10; k++)
            {
                var figure = new PathFigure { StartPoint = P(0, 60 + k * 5), IsFilled = false };
                figure.Segments.Add(new BezierSegment(P(120, 10 + k * 9), P(220, 120 - k * 7), P(330, 56 + k * 4), true) { IsSmoothJoin = true });
                figure.Segments.Add(new BezierSegment(P(440, -8 + k * 15), P(520, 8 + k * 11), P(600, 62 + k * 3), true));
                to.PushOpacity(0.85 - k * 0.075);
                to.DrawGeometry(null, new Pen(Stroke, 1.3), new PathGeometry(new[] { figure }));
                to.Pop();
            }
        }
    }

    /// <summary>A round frame with a light that runs along it. The circle stands still and only its colours turn, so its edge stays smooth.</summary>
    public class TurningRing : FrameworkElement
    {
        private readonly RotateTransform _turn = new(0, 0.5, 0.5);

        public TurningRing()
        {
            IsHitTestVisible = false;
            IsVisibleChanged += (_, _) =>
            {
                if (!IsVisible || !Motion.On) { _turn.BeginAnimation(RotateTransform.AngleProperty, null); return; }
                var round = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(5)) { RepeatBehavior = RepeatBehavior.Forever };
                Timeline.SetDesiredFrameRate(round, 40);
                _turn.BeginAnimation(RotateTransform.AngleProperty, round);
            };
        }

        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(TurningRing), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty GlintProperty = DependencyProperty.Register(nameof(Glint), typeof(Brush), typeof(TurningRing), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        public Brush? Glint { get => (Brush?)GetValue(GlintProperty); set => SetValue(GlintProperty, value); }

        protected override void OnRender(DrawingContext to)
        {
            const double thick = 5;
            if (Fill is not LinearGradientBrush { GradientStops: { Count: > 1 } stops } || Glint is not SolidColorBrush glint) return;
            var colors = new LinearGradientBrush(new GradientStopCollection { new(stops[1].Color, 0), new(stops[0].Color, 0.6), new(stops[0].Color, 0.86), new(glint.Color, 1) }, new Point(0, 0.5), new Point(1, 0.5)) { RelativeTransform = _turn };
            var r = (Math.Min(ActualWidth, ActualHeight) - thick) / 2;
            to.DrawEllipse(null, new Pen(colors, thick), new Point(ActualWidth / 2, ActualHeight / 2), r, r);
        }
    }
}
