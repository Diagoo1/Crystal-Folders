using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace CrystalFolders
{
    /// <summary>What a button opens: a card of the program's own that floats under it.</summary>
    public class Pop
    {
        private const double Room = 18; // for the shadow, on every side

        /// <summary>In the middle under the thing, or above it if there is no room.</summary>
        public static CustomPopupPlacementCallback Below { get; } = (popup, target, _) =>
        {
            var x = (target.Width - popup.Width) / 2;
            if (App.Language == "ar") x = -x - popup.Width; // counted from the right edge, where a line begins
            return new[] { new CustomPopupPlacement(new Point(x, target.Height - 11), PopupPrimaryAxis.Horizontal), new CustomPopupPlacement(new Point(x, 11 - popup.Height), PopupPrimaryAxis.Horizontal) };
        };

        private readonly bool _stays;
        private Popup _popup;
        private readonly Border _card = new() { CornerRadius = new CornerRadius(16), Padding = new Thickness(18), Margin = new Thickness(Room) };
        private DateTime _closed;

        public Pop(bool stays = false)
        {
            _stays = stays;
            _card.SetResourceReference(Border.BackgroundProperty, "PopGround");
            _card.SetResourceReference(TextElement.ForegroundProperty, "TextFillColorPrimaryBrush");
            _card.SetResourceReference(TextElement.FontFamilyProperty, "AppFont");
            TextElement.SetFontSize(_card, 14);
            _card.UseLayoutRounding = true;
            _card.Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Direction = 270, Opacity = 0.32 };
            _popup = Window();
        }

        private Popup Window()
        {
            // The card stands in a grid: Windows takes the size without the outer margin otherwise
            var popup = new Popup { AllowsTransparency = true, StaysOpen = _stays, Placement = PlacementMode.Custom, CustomPopupPlacementCallback = Below, Child = new Grid { Children = { _card }, Background = Brushes.Transparent } };
            popup.Child.MouseDown += (sender, e) => { if (e.OriginalSource == sender) Hide(); }; // on the shadow
            popup.Closed += (_, _) => { _closed = DateTime.UtcNow; Closed?.Invoke(); };
            return popup;
        }

        public event Action? Closed;
        public Border Card => _card;
        public bool IsOpen => _popup.IsOpen;
        public UIElement? Content { get => _card.Child; set => _card.Child = value; }
        public void Hide() => _popup.IsOpen = false;

        /// <summary>At the mouse, as every right-click menu: its first corner lies there, and it turns to the other side at the edge of the screen.</summary>
        /// <param name="at">On the thing, as the mouse tells it.</param>
        public void ShowAtMouse(FrameworkElement thing, Point at)
        {
            _popup.IsOpen = false; // a second right click takes it along
            Open(thing, false, (popup, target, _) =>
            {
                var scale = thing.ActualHeight > 0 ? target.Height / thing.ActualHeight : 1;
                double room = Room * scale, x = at.X * scale, y = at.Y * scale;
                var rtl = thing.FlowDirection == FlowDirection.RightToLeft; // counted from the right edge, in both
                double after = rtl ? -x + room - popup.Width : x - room, before = rtl ? -x - room : x + room - popup.Width;
                double under = y - room, above = y + room - popup.Height;
                return new[] { new Point(after, under), new Point(before, under), new Point(after, above), new Point(before, above) }.Select(p => new CustomPopupPlacement(p, PopupPrimaryAxis.None)).ToArray();
            });
        }

        /// <param name="wide">As wide as the thing it belongs to.</param>
        public void ShowAt(FrameworkElement thing, bool wide = false)
        {
            // The press that closed it was on its own button
            if (_popup.IsOpen || (!_stays && _popup.PlacementTarget == thing && (DateTime.UtcNow - _closed).TotalMilliseconds < 250)) return;
            Open(thing, wide, Below);
        }

        private void Open(FrameworkElement thing, bool wide, CustomPopupPlacementCallback place)
        {
            _card.FlowDirection = thing.FlowDirection;
            _card.Width = wide ? thing.ActualWidth : double.NaN;
            // A new window every time: a used one keeps the size of what it showed before, from right to left
            ((Grid)_popup.Child).Children.Clear();
            _popup = Window();
            _popup.CustomPopupPlacementCallback = place;
            _popup.PlacementTarget = thing;
            // Unseen until its place and size are settled
            _card.BeginAnimation(UIElement.OpacityProperty, null);
            _card.RenderTransform = Transform.Identity;
            _card.Opacity = Motion.On ? 0 : 1;
            _popup.IsOpen = true;
            // A list as wide as its field only fades in; it seems to be a part of it
            _card.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => { if (wide) Motion.Fade(_card, 140); else Motion.Enter(_card, -8, 160); }));
        }
    }
}
