using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>A button with the colour of the program on it; it opens colours, gradients and a free choice.</summary>
    public class AccentPick : Button
    {
        private static readonly string[] Plain = { "#5CC8FF", "#3B82F6", "#6366F1", "#8B5CF6", "#D946EF", "#EC4899", "#F43F5E", "#FB923C", "#D4AF37", "#22C55E", "#14B8A6", "#94A3B8" };
        private static readonly string[][] Gradients =
        {
            new[] { Skin.First, Skin.Second }, new[] { "#22D3EE", "#4ADE80" }, new[] { "#5CC8FF", "#8B5CF6" }, new[] { "#8B5CF6", "#EC4899" }, new[] { "#F43F5E", "#FB923C" }, new[] { "#3B82F6", "#14B8A6" },
            new[] { "#D4AF37", "#EF4444" }, new[] { "#6366F1", "#22D3EE" }, new[] { "#94A3B8", "#475569" }, new[] { "#EC4899", "#FBBF24" }, new[] { "#5EEAD4", "#6366F1" }, new[] { "#FFC83D", "#F9812A" },
        };

        private readonly Settings _draft;
        private readonly Action _edited;
        private readonly Capsule _sample = new() { Width = 64, Height = 20, Radius = 6 };
        private readonly Pop _pop = new();
        private readonly List<ToggleButton> _tiles = new();
        private readonly ToggleSwitch _two = new() { OnContent = "", OffContent = "", MinWidth = 0 };
        private readonly SlideList _ends = new() { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0) };
        private readonly StackPanel _own = new();
        private readonly ColorPick _pick;
        private bool _showing;

        /// <param name="draft">Where the choice is written; it waits there for "Apply".</param>
        public AccentPick(Settings draft, Action edited)
        {
            (_draft, _edited) = (draft, edited);
            SetResourceReference(StyleProperty, typeof(Button));
            Skin.SetRadius(this, 10);
            Padding = new Thickness(10, 0, 10, 0);
            Content = _sample;

            var panel = new StackPanel { Width = 304 };
            panel.Children.Add(Head("Accent_Suggested"));
            panel.Children.Add(Tiles(6, 46, 999, Plain.Select(c => new[] { c, "" }), "Accent_Color"));
            panel.Children.Add(Head("Accent_Gradients"));
            panel.Children.Add(Tiles(4, 46, 12, Gradients, "Accent_Gradient"));

            _pick = new ColorPick(Colors.White, App.Text("Look_ColorField"), App.Text("Look_ColorTone"), App.Text("Look_ColorCode")) { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 0) };
            var row = new DockPanel { Margin = new Thickness(4, 14, 4, 0) };
            DockPanel.SetDock(_two, Dock.Right);
            AutomationProperties.SetName(_two, App.Text("Accent_TwoColors"));
            row.Children.Add(_two);
            row.Children.Add(new TextBlock { Text = App.Text("Accent_TwoColors"), VerticalAlignment = VerticalAlignment.Center });
            _ends.SetResourceReference(StyleProperty, "Tabs");
            _ends.ItemsSource = new[] { new PageTab(App.Text("Accent_First"), null), new PageTab(App.Text("Accent_Second"), null) };
            _own.Children.Add(row);
            _own.Children.Add(_ends);
            _own.Children.Add(_pick);
            var open = new Button { Content = App.Text("Accent_Own"), HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(4, 12, 4, 0) };
            open.Click += (_, _) => { _own.Visibility = _own.IsVisible ? Visibility.Collapsed : Visibility.Visible; UpdateLayout(); (_pop.Content as ScrollViewer)?.ScrollToEnd(); };
            panel.Children.Add(open);
            panel.Children.Add(_own);
            // On a low screen the free choice needs more height than there is
            var room = new ScrollViewer { Content = panel, MaxHeight = Math.Max(300, SystemParameters.WorkArea.Height - 120), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _pop.Content = room;
            _pop.Card.Padding = new Thickness(14);

            _two.Toggled += (_, _) => { if (!_showing) Choose(_draft.Accent, _two.IsOn ? Gradients.FirstOrDefault(g => g[0] == _draft.Accent)?[1] ?? Skin.Second : ""); };
            _ends.SelectionChanged += (_, _) => { if (!_showing) Show(); };
            _pick.Chosen += color =>
            {
                var code = ColorPick.Write(color);
                if (_two.IsOn && _ends.SelectedIndex == 1) _draft.Accent2 = code; else _draft.Accent = code;
                Mark();
                _edited();
            };
            Click += (_, _) => { _own.Visibility = Visibility.Collapsed; Show(); _pop.ShowAt(this); };
            Show();
        }

        private static TextBlock Head(string key)
        {
            var head = new TextBlock { Text = App.Text(key), Margin = new Thickness(6, 4, 6, 6) };
            head.SetResourceReference(StyleProperty, "Head");
            return head;
        }

        private UniformGrid Tiles(int columns, double height, double radius, IEnumerable<string[]> choices, string name)
        {
            var grid = new UniformGrid { Columns = columns, Margin = new Thickness(0, 0, 0, 8) };
            var n = 0;
            foreach (var choice in choices)
            {
                var tile = new ToggleButton { Height = height, Background = Skin.Sample(choice[0], choice[1]), Tag = choice };
                if (radius > height) tile.Width = height; // a circle
                tile.SetResourceReference(StyleProperty, "ColorTile");
                Skin.SetRadius(tile, radius);
                AutomationProperties.SetName(tile, App.Text(name) + " " + ++n);
                tile.Click += (_, _) => Choose(choice[0], choice[1]);
                grid.Children.Add(tile);
                _tiles.Add(tile);
            }
            return grid;
        }

        private void Choose(string first, string second)
        {
            (_draft.Accent, _draft.Accent2) = (first, second);
            Show();
            _edited();
        }

        /// <summary>What the draft says.</summary>
        public void Show()
        {
            _showing = true;
            _two.IsOn = _draft.Accent2 != "";
            _ends.Visibility = _two.IsOn ? Visibility.Visible : Visibility.Collapsed;
            if (_ends.SelectedIndex < 0 || !_two.IsOn) _ends.SelectedIndex = 0;
            _pick.Set(Skin.Read(_ends.SelectedIndex == 1 ? _draft.Accent2 : _draft.Accent, Colors.White));
            _showing = false;
            Mark();
        }

        private void Mark()
        {
            _sample.Fill = Skin.Sample(_draft.Accent, _draft.Accent2);
            foreach (var tile in _tiles) tile.IsChecked = ((string[])tile.Tag)[0] == _draft.Accent && ((string[])tile.Tag)[1] == _draft.Accent2;
        }
    }
}
