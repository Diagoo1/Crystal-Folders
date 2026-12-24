using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>A field that leaves fewer things in sight while typing.</summary>
    public class SearchField : Grid
    {
        private readonly TextBox _box = new() { Padding = new Thickness(40, 0, 16, 0) };
        private readonly TextBlock _hint = new() { Margin = new Thickness(42, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis };
        public event Action? Changed;

        public SearchField()
        {
            _hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            var glass = new FontIcon { Icon = FluentSystemIcons.Search_20_Regular, FontSize = 17, Margin = new Thickness(15, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
            glass.SetResourceReference(IconElement.ForegroundProperty, "IconInk");
            _box.SetResourceReference(StyleProperty, "Field");
            _box.TextChanged += (_, _) => { _hint.Visibility = _box.Text == "" ? Visibility.Visible : Visibility.Collapsed; Changed?.Invoke(); };
            _box.PreviewKeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Escape && _box.Text != "") { _box.Text = ""; e.Handled = true; } };
            foreach (var part in new UIElement[] { _box, _hint, glass }) Children.Add(part);
        }

        public string Hint { get => _hint.Text; set { _hint.Text = value; AutomationProperties.SetName(_box, value); } }
        public string Text { get => _box.Text; set => _box.Text = value; }
        /// <summary>All of them must be found.</summary>
        public string[] Words => _box.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    }
}
