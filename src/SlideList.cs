using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using iNKORE.UI.WPF.Modern.Common.IconKeys;

namespace CrystalFolders
{
    /// <summary>A list whose mark slides from the old choice to the new one: the tabs of a page, and the pages at the side.</summary>
    public class SlideList : ListBox
    {
        private FrameworkElement? _thumb;
        private object? _marked;
        private Rect _at;

        public static readonly DependencyProperty ThumbProperty = DependencyProperty.Register(nameof(Thumb), typeof(Brush), typeof(SlideList));
        public Brush Thumb { get => (Brush)GetValue(ThumbProperty); set => SetValue(ThumbProperty, value); }

        /// <summary>A small bar at the start of the mark.</summary>
        public static readonly DependencyProperty EdgeProperty = DependencyProperty.Register(nameof(Edge), typeof(Visibility), typeof(SlideList), new PropertyMetadata(Visibility.Collapsed));
        public Visibility Edge { get => (Visibility)GetValue(EdgeProperty); set => SetValue(EdgeProperty, value); }

        public SlideList() => LayoutUpdated += (_, _) => Place();

        public override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _thumb = GetTemplateChild("Mark") as FrameworkElement;
            _marked = null;
        }

        // Before the work that the new choice may bring, so that the mark sets off at once
        protected override void OnSelectionChanged(SelectionChangedEventArgs e)
        {
            Place();
            base.OnSelectionChanged(e);
        }

        private void Place()
        {
            if (_thumb == null || !IsVisible) return;
            if (SelectedItem == null || (SelectedItem as FrameworkElement ?? ItemContainerGenerator.ContainerFromItem(SelectedItem)) is not FrameworkElement { ActualWidth: > 0 } item || !IsAncestorOf(item))
            {
                _thumb.Opacity = 0;
                _marked = null;
                return;
            }
            var at = item.TransformToVisual((Visual)_thumb.Parent).TransformBounds(new Rect(item.RenderSize));
            if (ReferenceEquals(_marked, SelectedItem) && at == _at) return;
            // Only a new choice slides; when the window changes its size the mark goes along at once
            var slide = _marked != null && !ReferenceEquals(_marked, SelectedItem) && Motion.On;
            _marked = SelectedItem;
            _at = at;
            _thumb.Opacity = 1;
            Motion.To(_thumb, Canvas.LeftProperty, at.X, slide ? 260 : 0);
            Motion.To(_thumb, Canvas.TopProperty, at.Y, slide ? 260 : 0);
            Motion.To(_thumb, WidthProperty, at.Width, slide ? 260 : 0);
            Motion.To(_thumb, HeightProperty, at.Height, slide ? 260 : 0);
        }
    }

    /// <summary>A page in the bar at the side.</summary>
    public class NavItem : ListBoxItem
    {
        public static readonly DependencyProperty IconProperty = DependencyProperty.Register(nameof(Icon), typeof(FontIconData?), typeof(NavItem));
        public FontIconData? Icon { get => (FontIconData?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    }

    /// <summary>A title in the bar at the side; while the bar is closed a fine line takes its place.</summary>
    public class NavHead : ListBoxItem
    {
        public NavHead() => IsEnabled = false;
        public static readonly DependencyProperty IsOpenProperty = DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(NavHead));
        public bool IsOpen { get => (bool)GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }
    }

    /// <summary>Every movement of the program has the same curve, and none moves if Windows is told to keep still.</summary>
    public static class Motion
    {
        private static readonly IEasingFunction Curve = new CubicEase { EasingMode = EasingMode.EaseOut };
        public static bool On => SystemParameters.ClientAreaAnimation;

        public static void To(FrameworkElement thing, DependencyProperty property, double end, int ms, Action? then = null)
        {
            if (ms == 0 || !On || double.IsNaN((double)thing.GetValue(property)))
            {
                thing.BeginAnimation(property, null);
                thing.SetValue(property, end);
                then?.Invoke();
                return;
            }
            var move = new DoubleAnimation(end, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Curve };
            if (then != null) move.Completed += (_, _) => then();
            thing.BeginAnimation(property, move);
        }

        public static void Fade(FrameworkElement thing, int ms)
        {
            if (On) thing.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Curve });
        }

        /// <summary>Comes in from below, or from above if the distance is negative.</summary>
        public static void Enter(FrameworkElement thing, double distance, int ms)
        {
            if (!On) return;
            var shift = new TranslateTransform();
            thing.RenderTransform = shift;
            thing.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Curve });
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(distance, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = Curve });
        }
    }
}
