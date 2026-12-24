using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace CrystalFolders
{
    /// <summary>
    /// How a list opens from its field: the chosen row lies on the field, and the list unrolls from it upwards and downwards while the arrow turns.
    /// A new choice is seen before the list goes: the mark slides to it.
    /// </summary>
    public class Drop
    {
        private const double Row = 40, Room = 24; // the height of a row; what is around the rows: 18 for the shadow and 6 inside the card

        public static readonly DependencyProperty OnProperty = DependencyProperty.RegisterAttached("On", typeof(bool), typeof(Drop), new PropertyMetadata(false, (d, e) => { if (d is ComboBox box && (bool)e.NewValue) new Drop(box); }));
        public static bool GetOn(DependencyObject d) => (bool)d.GetValue(OnProperty);
        public static void SetOn(DependencyObject d, bool value) => d.SetValue(OnProperty, value);

        private readonly ComboBox _box;
        private Popup? _popup;
        private Unroll _ground = null!;
        private FrameworkElement _rows = null!, _mark = null!, _turning = null!;
        private RotateTransform _arrow = null!, _turn = null!;
        private ScrollViewer _scroll = null!;
        private int _time;
        private Point? _pressed;

        private Drop(ComboBox box)
        {
            _box = box;
            box.DropDownOpened += (_, _) => Open();
            box.DropDownClosed += (_, _) => Close();
            box.Unloaded += (_, _) => { _time++; if (_popup != null) _popup.IsOpen = false; };
        }

        private T Part<T>(string name) where T : class => (T)_box.Template.FindName(name, _box);

        private void Open()
        {
            _time++;
            if (_popup == null)
            {
                _popup = Part<Popup>("List");
                (_ground, _rows, _mark, _turning, _scroll) = (Part<Unroll>("Ground"), Part<FrameworkElement>("Rows"), Part<FrameworkElement>("Mark"), Part<FrameworkElement>("Turning"), Part<ScrollViewer>("Scroll"));
                (_arrow, _turn) = (Turned(Part<Path>("Arrow")), Turned(Part<Path>("Arrow2")));
                _popup.CustomPopupPlacementCallback = Place;
                // The release of the press that has opened the list happens over the chosen row; it is not a choice
                _popup.Child.PreviewMouseLeftButtonUp += (_, e) =>
                {
                    if (_pressed is not { } at) return;
                    _pressed = null;
                    var way = _box.PointToScreen(e.GetPosition(_box)) - at;
                    if (Math.Abs(way.X) < 8 && Math.Abs(way.Y) < 8) e.Handled = true;
                };
                _scroll.ScrollChanged += (_, _) => PutArrow();
            }
            _pressed = Mouse.LeftButton == MouseButtonState.Pressed ? _box.PointToScreen(Mouse.GetPosition(_box)) : null;
            var n = Math.Max(0, _box.SelectedIndex);
            _ground.Width = _rows.Width = _box.ActualWidth + 12;
            _ground.Clipped = _rows;
            _popup.Child.BeginAnimation(UIElement.OpacityProperty, null);
            _popup.Child.Opacity = 1;
            _popup.Child.IsHitTestVisible = true;
            _mark.Opacity = _box.SelectedIndex < 0 ? 0 : 1;
            Motion.To(_mark, Canvas.TopProperty, n * Row, 0);
            _ground.Share = Motion.On ? 0 : 1;
            _popup.IsOpen = true;
            // When the list knows its height
            _box.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                _scroll.ScrollToVerticalOffset(n * Row + Row / 2 - _scroll.ViewportHeight / 2);
                _scroll.UpdateLayout();
                PutArrow();
                _ground.Middle = 6 + n * Row - _scroll.VerticalOffset + Row / 2;
                Grow(1, 220);
                Turn(180, 220);
            }));
        }

        private async void Close()
        {
            if (_popup is not { IsOpen: true }) return;
            var mine = ++_time;
            _popup.Child.IsHitTestVisible = false;
            Turn(0, 200);
            var top = Math.Max(0, _box.SelectedIndex) * Row;
            if (Motion.On && _box.SelectedIndex >= 0 && Canvas.GetTop(_mark) != top)
            {
                _mark.Opacity = 1;
                Motion.To(_mark, Canvas.TopProperty, top, 170);
                await System.Threading.Tasks.Task.Delay(190);
                if (mine != _time) return;
            }
            if (Motion.On)
            {
                _popup.Child.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(110)));
                await System.Threading.Tasks.Task.Delay(120);
                if (mine != _time) return;
            }
            _popup.IsOpen = false;
        }

        // The arrow of the field is under the list; one just like it stands on the row that covers the field
        private void PutArrow()
        {
            var at = Math.Max(0, _box.SelectedIndex) * Row - _scroll.VerticalOffset;
            _turning.Margin = new Thickness(0, at, 0, 0);
            _turning.Visibility = at < -1 || at > _scroll.ViewportHeight - Row + 1 || _scroll.ScrollableHeight > 0 ? Visibility.Hidden : Visibility.Visible;
        }

        private void Grow(double share, int ms)
        {
            if (Motion.On) _ground.BeginAnimation(Unroll.ShareProperty, new DoubleAnimation(0, share, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            else { _ground.BeginAnimation(Unroll.ShareProperty, null); _ground.Share = share; }
        }

        private void Turn(double angle, int ms)
        {
            foreach (var turn in new[] { _arrow, _turn })
                turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(angle, TimeSpan.FromMilliseconds(Motion.On ? ms : 0)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
        }

        // The one in the template is shared and cannot move
        private static RotateTransform Turned(Path arrow)
        {
            var turn = new RotateTransform();
            arrow.RenderTransformOrigin = new Point(0.5, 0.5);
            arrow.RenderTransform = turn;
            return turn;
        }

        private CustomPopupPlacement[] Place(Size popup, Size target, Point offset)
        {
            var scale = _box.ActualHeight > 0 ? target.Height / _box.ActualHeight : 1;
            var x = (target.Width - popup.Width) / 2;
            if (_box.FlowDirection == FlowDirection.RightToLeft) x = -x - popup.Width; // counted from the right edge, where a line begins
            // As far as the list can be scrolled the chosen row is in its middle
            var rows = popup.Height / scale - 2 * Room;
            var row = Math.Max(0, _box.SelectedIndex) * Row;
            var scrolled = Math.Max(0, Math.Min(_box.Items.Count * Row - rows, row + Row / 2 - rows / 2));
            var y = target.Height / 2 - (Room + row - scrolled + Row / 2) * scale;
            return new[] { new CustomPopupPlacement(new Point(x, y), PopupPrimaryAxis.Vertical) };
        }
    }

    /// <summary>The ground of a list that opens: a card that grows from one row, and shows as much of the rows.</summary>
    public class Unroll : FrameworkElement
    {
        public static readonly DependencyProperty ShareProperty = DependencyProperty.Register(nameof(Share), typeof(double), typeof(Unroll), new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(Unroll), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public double Share { get => (double)GetValue(ShareProperty); set => SetValue(ShareProperty, value); }
        public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        /// <summary>Where it grows from.</summary>
        public double Middle { get; set; }
        public UIElement? Clipped { get; set; }

        protected override void OnRender(DrawingContext to)
        {
            const double first = 20; // half a row
            double top = Math.Max(0, Middle - first) * (1 - Share), bottom = Math.Min(ActualHeight, Middle + first);
            bottom += (ActualHeight - bottom) * Share;
            var part = new Rect(0, top, ActualWidth, Math.Max(0, bottom - top));
            var round = 10 + 4 * Share;
            to.DrawRoundedRectangle(Fill, null, part, round, round);
            if (Clipped != null) Clipped.Clip = Share >= 1 ? null : new RectangleGeometry(part, round, round);
        }
    }
}
