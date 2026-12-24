using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CrystalFolders
{
    /// <summary>The folders side by side, as they are and as they will be, in the sizes Windows shows them.</summary>
    public class CompareView : DockPanel
    {
        private const int Most = 60;
        private static readonly int[] Sizes = { 96, 48, 16 };
        private readonly List<FolderRow> _folders;
        private readonly byte[] _icon;
        private readonly WrapPanel _before = new(), _after = new();
        private readonly double _dpi;

        public CompareView(IEnumerable<FolderRow> folders, byte[] icon, double dpi)
        {
            _folders = folders.Take(Most).ToList();
            _icon = icon;
            _dpi = dpi;
            var sizes = new SlideList { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 12) };
            sizes.SetResourceReference(StyleProperty, "Tabs");
            sizes.ItemsSource = new[] { "Compare_Large", "Compare_Medium", "Compare_Small" }.Select(k => new PageTab(App.Text(k), null)).ToList();
            sizes.SelectionChanged += (_, _) => { if (sizes.SelectedIndex >= 0) Fill(Sizes[sizes.SelectedIndex]); };
            SetDock(sizes, Dock.Top);
            Children.Add(sizes);

            var both = new Grid { Height = 330, Width = 700 };
            both.ColumnDefinitions.Add(new ColumnDefinition());
            both.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            both.ColumnDefinitions.Add(new ColumnDefinition());
            both.Children.Add(Side("Compare_Before", _before, 0));
            both.Children.Add(Side("Compare_After", _after, 2));
            Children.Add(both);
            sizes.SelectedIndex = 0;
        }

        private static Border Side(string title, WrapPanel panel, int column)
        {
            var head = new TextBlock { Text = App.Text(title), Margin = new Thickness(8, 4, 8, 8) };
            head.SetResourceReference(StyleProperty, "Head");
            var content = new DockPanel();
            SetDock(head, Dock.Top);
            content.Children.Add(head);
            content.Children.Add(new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var card = new Border { Child = content, Padding = new Thickness(8) };
            card.SetResourceReference(StyleProperty, "Card");
            Grid.SetColumn(card, column);
            return card;
        }

        private void Fill(int size)
        {
            var pixels = (int)Math.Round(size * _dpi);
            var after = Pictures.FromIcon(_icon, pixels);
            _before.Children.Clear();
            _after.Children.Clear();
            foreach (var folder in _folders)
            {
                _before.Children.Add(Item(folder.Name, Shell.LargeIcon(folder.Path, pixels) ?? folder.Icon, size));
                _after.Children.Add(Item(folder.Name, after, size));
            }
        }

        private static FrameworkElement Item(string name, ImageSource? picture, int size)
        {
            var image = new Image { Source = picture, Width = size, Height = size, FlowDirection = FlowDirection.LeftToRight };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            var text = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = 12 };
            var item = new StackPanel { ToolTip = name };
            if (size == 16) { item.Orientation = Orientation.Horizontal; item.Width = 292; item.Margin = new Thickness(8, 4, 8, 4); text.Margin = new Thickness(8, 0, 0, 0); text.MaxWidth = 260; }
            else { item.Width = size + 24; item.Margin = new Thickness(2, 4, 2, 8); text.HorizontalAlignment = HorizontalAlignment.Center; text.Margin = new Thickness(0, 4, 0, 0); }
            item.Children.Add(image);
            item.Children.Add(text);
            return item;
        }
    }
}
