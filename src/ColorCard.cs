using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>Any colour for the folder, or two that run into each other.</summary>
    public class ColorCard : StackPanel
    {
        private static readonly string[][] Blends =
        {
            new[] { "#FFC83D", "#F9612A" }, new[] { "#FF7A59", "#E5569B" }, new[] { "#E5569B", "#8B5CF6" }, new[] { "#5B6CE0", "#22B8D6" }, new[] { "#1787E0", "#12A594" }, new[] { "#22D3EE", "#4ADE80" },
            new[] { "#9BC53D", "#12A594" }, new[] { "#8B5CF6", "#1787E0" }, new[] { "#F43F5E", "#FB923C" }, new[] { "#D4AF37", "#A47551" }, new[] { "#94A3B8", "#475569" }, new[] { "#3B4350", "#8B5CF6" },
        };
        private readonly List<KeyValuePair<ToggleButton, Choice>> _tiles = new();
        private readonly ToggleSwitch _two = new() { OnContent = "", OffContent = "", MinWidth = 0 };
        private readonly SlideList _ends = new() { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
        private readonly ColorPick _pick;
        private Choice _color;
        private bool _showing;

        public event Action<Choice>? Chosen;

        public ColorCard(Choice color)
        {
            _color = color;
            Width = 264;
            var head = new TextBlock { Text = App.Text("Accent_Gradients"), Margin = new Thickness(4, 0, 0, 6) };
            head.SetResourceReference(StyleProperty, "Head");
            Children.Add(head);
            var grid = new UniformGrid { Columns = 6, Margin = new Thickness(0, 0, 0, 10) };
            foreach (var blend in Blends)
            {
                var choice = Looks.FindColor(blend[0] + Choice.Between + blend[1])!;
                var tile = new ToggleButton { Height = 40, Width = 40, Background = choice.Fill };
                tile.SetResourceReference(StyleProperty, "ColorTile");
                Skin.SetRadius(tile, 999);
                AutomationProperties.SetName(tile, App.Text("Accent_Gradient") + " " + (_tiles.Count + 1));
                tile.Click += (_, _) => Take(choice);
                grid.Children.Add(tile);
                _tiles.Add(new(tile, choice));
            }
            Children.Add(grid);

            var row = new DockPanel { Margin = new Thickness(4, 0, 4, 10) };
            DockPanel.SetDock(_two, Dock.Right);
            AutomationProperties.SetName(_two, App.Text("Accent_TwoColors"));
            row.Children.Add(_two);
            row.Children.Add(new TextBlock { Text = App.Text("Accent_TwoColors"), VerticalAlignment = VerticalAlignment.Center });
            Children.Add(row);
            _ends.SetResourceReference(StyleProperty, "Tabs");
            _ends.ItemsSource = new[] { new PageTab(App.Text("Accent_First"), null), new PageTab(App.Text("Accent_Second"), null) };
            Children.Add(_ends);
            _pick = new ColorPick(color.Color, App.Text("Look_ColorField"), App.Text("Look_ColorTone"), App.Text("Look_ColorCode")) { HorizontalAlignment = HorizontalAlignment.Center };
            Children.Add(_pick);

            // The second one starts as a neighbour of the first
            _two.Toggled += (_, _) => { if (!_showing) Take(_two.IsOn ? new Choice(_color.Color, ColorPick.Turned(_color.Color, 40)) : new Choice(_color.Color)); };
            _ends.SelectionChanged += (_, _) => { if (!_showing) Show(); };
            _pick.Chosen += c =>
            {
                _color = _color.Second is not { } second ? new Choice(c) : _ends.SelectedIndex == 1 ? new Choice(_color.Color, c) : new Choice(c, second);
                Mark();
                Chosen?.Invoke(_color);
            };
            Show();
        }

        private void Take(Choice color)
        {
            _color = color;
            Show();
            Chosen?.Invoke(color);
        }

        private void Show()
        {
            _showing = true;
            _two.IsOn = _color.Second != null;
            _ends.Visibility = _two.IsOn ? Visibility.Visible : Visibility.Collapsed;
            if (_ends.SelectedIndex < 0 || !_two.IsOn) _ends.SelectedIndex = 0;
            _pick.Set(_ends.SelectedIndex == 1 ? _color.Second!.Value : _color.Color);
            _showing = false;
            Mark();
        }

        private void Mark() { foreach (var tile in _tiles) tile.Key.IsChecked = tile.Value.Key == _color.Key; }
    }
}
