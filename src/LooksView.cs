using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>The looks the user has saved, and a field to save the one of now.</summary>
    public class LooksView : StackPanel
    {
        private readonly LookStore _store;
        private readonly WrapPanel _all = new() { Margin = new Thickness(-3, 0, -3, 0) };
        private readonly TextBlock _empty = new() { TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 0, 0, 12) };
        private readonly TextBox _name = new() { MaxLength = 40 };
        private readonly Button _save = new() { Height = 38, Margin = new Thickness(8, 0, 0, 0) };

        public event Action<SavedLook>? Chosen, Deleted;
        public event Action<string>? Saved;
        public event Action? MenuAsked, RulesAsked;

        public LooksView(LookStore store, bool inMenu)
        {
            _store = store;
            Width = 306;
            var head = new TextBlock { Text = App.Text("Looks_Title"), Margin = new Thickness(0, 0, 0, 10) };
            head.SetResourceReference(StyleProperty, "Head");
            _empty.Text = App.Text("Looks_Empty");
            _empty.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            var scroll = new ScrollViewer { Content = _all, MaxHeight = 236, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 0, 0, 10) };
            scroll.SetResourceReference(Control.TemplateProperty, "SlimScroll");

            _save.Content = App.Text("Looks_Save");
            _save.SetResourceReference(StyleProperty, "AccentButtonStyle");
            _save.Click += (_, _) => Save();
            _name.SetResourceReference(StyleProperty, "Field");
            AutomationProperties.SetName(_name, App.Text("Looks_Name"));
            _name.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { Save(); e.Handled = true; } };
            var hint = new TextBlock { Text = App.Text("Looks_Name"), Margin = new Thickness(16, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            _name.TextChanged += (_, _) => { hint.Visibility = _name.Text == "" ? Visibility.Visible : Visibility.Collapsed; _save.IsEnabled = _name.Text.Trim() != ""; };
            _save.IsEnabled = false;
            var row = new DockPanel();
            DockPanel.SetDock(_save, Dock.Right);
            row.Children.Add(_save);
            row.Children.Add(new Grid { Children = { _name, hint } });

            foreach (var part in new UIElement[] { head, _empty, scroll, row }) Children.Add(part);
            if (inMenu)
            {
                var there = new TextBlock { Text = App.Text("Looks_InMenu"), FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 10, 0, 0) };
                there.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
                Children.Add(there);
            }
            else
            {
                var ask = new Button { Content = App.Text("Looks_Menu"), HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 8, 0, 0) };
                ask.SetResourceReference(StyleProperty, "PlainButton");
                ask.Click += (_, _) => MenuAsked?.Invoke();
                Children.Add(ask);
            }
            var rules = new Button { Content = App.Text("Rules_Title"), HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 8, 0, 0) };
            rules.SetResourceReference(StyleProperty, "PlainButton");
            rules.Click += (_, _) => RulesAsked?.Invoke();
            Children.Add(rules);
            Fill();
        }

        private void Save() { if (_name.Text.Trim() != "") Saved?.Invoke(_name.Text.Trim()); }

        private void Fill()
        {
            _all.Children.Clear();
            foreach (var look in _store.List())
            {
                ImageSource picture;
                try { picture = Pictures.FromIcon(File.ReadAllBytes(_store.IconOf(look.Id)), 128); }
                catch (Exception e) when (Pictures.Unreadable(e)) { continue; }
                var image = new Image { Source = picture, Width = 58, Height = 58, FlowDirection = FlowDirection.LeftToRight };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                var text = new TextBlock { Text = look.Name, FontSize = 12, MaxWidth = 82, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center };
                var tile = new Button { Content = new StackPanel { Children = { image, text } }, Width = 92, Height = 92, Padding = new Thickness(0), Margin = new Thickness(3), ToolTip = look.Name };
                Skin.SetRadius(tile, 12);
                tile.SetResourceReference(FocusVisualStyleProperty, "FocusTile");
                AutomationProperties.SetName(tile, look.Name);
                tile.Click += (_, _) => Chosen?.Invoke(look);
                tile.KeyDown += (_, e) => { if (e.Key == Key.Delete) Remove(look); };

                var delete = new Button { Content = new FontIcon { Icon = FluentSystemIcons.Dismiss_16_Filled, FontSize = 10 }, Width = 22, Height = 22, MinHeight = 0, Padding = new Thickness(0), Margin = new Thickness(0, 5, 5, 0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Hidden, Focusable = false, ToolTip = App.Text("Symbols_Delete") };
                delete.SetResourceReference(Control.BackgroundProperty, "PopGround");
                AutomationProperties.SetName(delete, App.Text("Symbols_Delete") + ": " + look.Name);
                delete.Click += (_, _) => Remove(look);
                var both = new Grid { Children = { tile, delete }, Background = Brushes.Transparent };
                both.MouseEnter += (_, _) => delete.Visibility = Visibility.Visible;
                both.MouseLeave += (_, _) => delete.Visibility = Visibility.Hidden;
                _all.Children.Add(both);
            }
            _empty.Visibility = _all.Children.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void Remove(SavedLook look) { Deleted?.Invoke(look); Fill(); }
    }
}
