using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>Size, place and colour of the symbol, and the mark in the corner. Every change is seen at once.</summary>
    public class FinishPick : StackPanel
    {
        private static readonly string[] Inks = { "", "#FFFFFF", "#1F2933", "#FFC83D", "#E5484D", "#3FAE55", "#1787E0" };
        private readonly Slider _size = new() { Minimum = Finish.Smallest, Maximum = Finish.Largest, TickFrequency = 5, IsSnapToTickEnabled = true, SmallChange = 5, LargeChange = 10, Margin = new Thickness(0, 2, 0, 0) };
        private readonly TextBlock _percent = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        private readonly List<Button> _places = new(), _inks = new(), _stamps = new();
        private readonly Button _any;
        private readonly ColorPick _colors;
        private readonly Color _folder;
        private Finish _now;
        private bool _showing;

        public event Action<Finish>? Changed;

        /// <param name="stampOnly">A picture that covers the folder has no size and no place.</param>
        public FinishPick(Finish now, Color folder, bool stampOnly, bool inked)
        {
            (_now, _folder, Width) = (now, folder, 256);

            var size = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var top = new DockPanel { LastChildFill = false };
            DockPanel.SetDock(_percent, Dock.Right);
            top.Children.Add(_percent);
            top.Children.Add(Head("Finish_Size"));
            size.Children.Add(top);
            size.Children.Add(_size);
            AutomationProperties.SetName(_size, App.Text("Finish_Size"));
            _size.ValueChanged += (_, _) => { if (!_showing) Take(_now.With(size: (int)_size.Value)); };

            // A map of the folder, not a text: from the left in every language
            var map = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Width = 96, FlowDirection = FlowDirection.LeftToRight };
            for (var i = 0; i < 9; i++)
            {
                var place = i;
                var button = Tile(new Ellipse { Width = 6, Height = 6 }, 28, App.Text("Finish_Place") + " " + (i + 1), 8, 2);
                ((Shape)button.Content).SetResourceReference(Shape.FillProperty, "TextFillColorPrimaryBrush");
                button.Click += (_, _) => Take(_now.With(place: place));
                _places.Add(button);
                map.Children.Add(button);
            }
            var left = new StackPanel { Children = { Head("Finish_Place"), map } };

            var tiles = new WrapPanel();
            foreach (var ink in Inks)
            {
                var button = Tile(Dot(ink == "" ? now.InkOn(folder) : Skin.Read(ink, Colors.White), ink == ""), 30, ink == "" ? App.Text("Finish_Auto") : ink, 15, 2);
                button.Click += (_, _) => Take(_now.With(ink: ink));
                _inks.Add(button);
                tiles.Children.Add(button);
            }
            _any = Tile(new Ellipse { Width = 18, Height = 18, Fill = new LinearGradientBrush(new GradientStopCollection { new(Colors.Red, 0), new(Colors.Gold, 0.3), new(Colors.LimeGreen, 0.5), new(Colors.DodgerBlue, 0.75), new(Colors.Magenta, 1) }, 45) }, 30, App.Text("Look_AnyColor"), 15, 2);
            tiles.Children.Add(_any);
            var right = new StackPanel { Margin = new Thickness(16, 0, 0, 0), IsEnabled = inked, Opacity = inked ? 1 : 0.4, Children = { Head("Finish_Ink"), tiles } };

            var middle = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            middle.Children.Add(left);
            middle.Children.Add(right);

            _colors = new ColorPick(now.InkOn(folder), App.Text("Look_ColorField"), App.Text("Look_ColorTone"), App.Text("Look_ColorCode")) { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 0, 14) };
            _colors.Chosen += color => Take(_now.With(ink: ColorPick.Write(color)));
            _any.Click += (_, _) => { _colors.Set(_now.InkOn(_folder)); _colors.Visibility = _colors.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; };

            var marks = new WrapPanel { Margin = new Thickness(-2, 0, -2, 0) };
            foreach (var stamp in new Stamp?[] { null }.Concat(Looks.Stamps))
            {
                var sign = new Grid { Width = 26, Height = 26, FlowDirection = FlowDirection.LeftToRight };
                if (stamp == null) sign.Children.Add(new FontIcon { Icon = FluentSystemIcons.Prohibited_20_Regular, FontSize = 18 });
                else
                {
                    sign.Children.Add(new Ellipse { Fill = new SolidColorBrush(stamp.Color) });
                    sign.Children.Add(new TextBlock { Text = stamp.Glyph, FontFamily = stamp.Font, FontSize = 15, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                }
                var button = Tile(sign, 47, App.Text(stamp == null ? "Finish_None" : "Stamp_" + stamp.Key), 12, 2);
                button.Height = 38;
                button.Click += (_, _) => Take(_now.With(stamp));
                button.Tag = stamp;
                _stamps.Add(button);
                marks.Children.Add(button);
            }

            var reset = new Button { Content = App.Text("Finish_Reset"), HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 14, 0, 0) };
            reset.Click += (_, _) => { _colors.Visibility = Visibility.Collapsed; Take(Finish.Plain.With(_now.Form)); };

            size.IsEnabled = middle.IsEnabled = !stampOnly;
            size.Opacity = middle.Opacity = stampOnly ? 0.4 : 1;
            foreach (var part in new UIElement[] { size, middle, _colors, Head("Finish_Stamp"), marks, reset }) Children.Add(part);
            Show();
        }

        private void Take(Finish next)
        {
            _now = next;
            Show();
            Changed?.Invoke(next);
        }

        private void Show()
        {
            _showing = true;
            _size.Value = _now.Size;
            _percent.Text = "\u200E" + _now.Size + "%";
            for (var i = 0; i < 9; i++) Mark(_places[i], _now.Place == i);
            for (var i = 0; i < Inks.Length; i++) Mark(_inks[i], _now.Ink.Equals(Inks[i], StringComparison.OrdinalIgnoreCase));
            Mark(_any, !Inks.Contains(_now.Ink, StringComparer.OrdinalIgnoreCase));
            foreach (var button in _stamps) Mark(button, button.Tag == _now.Stamp);
            _showing = false;
        }

        private static void Mark(Button button, bool on)
        {
            if (on) button.SetResourceReference(Control.BackgroundProperty, "BrandMark"); else button.ClearValue(Control.BackgroundProperty);
            AutomationProperties.SetItemStatus(button, on ? "1" : "");
        }

        private static TextBlock Head(string key)
        {
            var head = new TextBlock { Text = App.Text(key), FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 5) };
            return head;
        }

        private static FrameworkElement Dot(Color color, bool auto)
        {
            var dot = new Ellipse { Width = 18, Height = 18, Fill = new SolidColorBrush(color), StrokeThickness = 1 };
            // White, and the darkest one on a dark ground, need an edge to be seen
            if (auto || color == Colors.White || color.R + color.G + color.B < 160) dot.SetResourceReference(Shape.StrokeProperty, "Edge");
            if (!auto) return dot;
            // Half and half: it follows the folder
            dot.Fill = new LinearGradientBrush(new GradientStopCollection { new(Colors.White, 0), new(Colors.White, 0.5), new(Color.FromRgb(0x4A, 0x55, 0x60), 0.5), new(Color.FromRgb(0x4A, 0x55, 0x60), 1) }, 45);
            return dot;
        }

        private static Button Tile(object content, double size, string name, double radius, double gap)
        {
            var tile = new Button { Content = content, ToolTip = name, Width = size, Height = size, MinHeight = 0, MinWidth = 0, Padding = new Thickness(0), Margin = new Thickness(gap) };
            Skin.SetRadius(tile, radius);
            tile.SetResourceReference(FocusVisualStyleProperty, "FocusTile");
            AutomationProperties.SetName(tile, name);
            return tile;
        }
    }
}
