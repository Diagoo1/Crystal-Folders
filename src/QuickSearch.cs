using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>A search field. What it finds floats under it, and goes as soon as the user turns to something else.</summary>
    public class QuickSearch : Grid
    {
        public class Entry
        {
            public Entry(string name, string place, FontIconData icon, object key) { Name = name; Place = place; Icon = icon; Key = key; }
            public string Name { get; }
            public string Place { get; }
            public FontIconData Icon { get; }
            public object Key { get; }
        }

        private readonly TextBox _box = new() { Padding = new Thickness(40, 0, 16, 0) };
        private readonly TextBlock _hint = new() { Margin = new Thickness(42, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly FontIcon _glass = new() { Icon = FluentSystemIcons.Search_20_Regular, FontSize = 17, Margin = new Thickness(15, 0, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
        private readonly ListBox _list = new() { Focusable = false, MaxHeight = 330, Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0) };
        private readonly TextBlock _nothing = new() { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 10) };
        private readonly Pop _pop = new(stays: true);
        private readonly DispatcherTimer _away = new() { Interval = TimeSpan.FromMilliseconds(600) };
        private Window? _window;
        private bool _quiet;

        /// <summary>Gives the entries for the typed words.</summary>
        public Func<string[], List<Entry>>? Find { get; set; }
        public event Action<object>? Chosen;

        public static readonly DependencyProperty HintProperty = DependencyProperty.Register(nameof(Hint), typeof(string), typeof(QuickSearch), new PropertyMetadata("", (d, e) =>
        {
            ((QuickSearch)d)._hint.Text = (string)e.NewValue;
            AutomationProperties.SetName(((QuickSearch)d)._box, (string)e.NewValue);
        }));
        public string Hint { get => (string)GetValue(HintProperty); set => SetValue(HintProperty, value); }
        public bool IsOpen => _pop.IsOpen;

        public QuickSearch()
        {
            Height = 38;
            _box.SetResourceReference(StyleProperty, "Field");
            _hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            _nothing.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            _glass.SetResourceReference(IconElement.ForegroundProperty, "IconInk");
            _list.SetResourceReference(ItemsControl.ItemContainerStyleProperty, "ListRow");
            _list.SetResourceReference(StyleProperty, "SlimList");
            Children.Add(_box);
            Children.Add(_hint);
            Children.Add(_glass);
            _pop.Card.Padding = new Thickness(6);
            _pop.Content = new Grid { Children = { _list, _nothing } };

            // Not by the keyboard alone: Windows gives it back by itself when the program is chosen again
            _box.LostKeyboardFocus += (_, _) => _pop.Hide();
            _box.PreviewMouseLeftButtonUp += (_, _) => Show();
            _box.TextChanged += (_, _) => { _hint.Visibility = _box.Text == "" ? Visibility.Visible : Visibility.Collapsed; if (!_quiet) Show(); };
            _box.PreviewKeyDown += OnKey;
            _list.PreviewMouseLeftButtonUp += (_, e) => { if (ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) is ListBoxItem { DataContext: Entry entry }) Choose(entry); };

            // The mouse has left the field and the list: they are no longer wanted
            _away.Tick += (_, _) => { _away.Stop(); if (!IsMouseOver && !_pop.Card.IsMouseOver) Leave(); };
            foreach (var part in new UIElement[] { this, _pop.Card })
            {
                part.MouseLeave += (_, _) => { _away.Stop(); if (_pop.IsOpen) _away.Start(); };
                part.MouseEnter += (_, _) => _away.Stop();
            }
            Loaded += (_, _) =>
            {
                if (_window != null || (_window = Window.GetWindow(this)) == null) return;
                _window.PreviewMouseDown += (_, _) => { if (!IsMouseOver && !_pop.Card.IsMouseOver) Drop(); };
                // The title bar belongs to Windows and tells of a press in its own way
                (PresentationSource.FromVisual(_window) as HwndSource)?.AddHook((IntPtr _, int message, IntPtr _, IntPtr _, ref bool _) => { if (message is 0xA1 or 0xA4 or 0xA7) Drop(); return IntPtr.Zero; });
                _window.Deactivated += (_, _) => _pop.Hide();
                _window.LocationChanged += (_, _) => _pop.Hide();
                _window.SizeChanged += (_, _) => _pop.Hide();
            };
            IsVisibleChanged += (_, _) => { if (!IsVisible) _pop.Hide(); };
        }

        /// <summary>Closes the list and gives up the keyboard, so that the next click opens it again.</summary>
        private void Leave()
        {
            _pop.Hide();
            if (!_box.IsKeyboardFocusWithin) return;
            FocusManager.SetFocusedElement(FocusManager.GetFocusScope(_box), null);
            Keyboard.ClearFocus();
        }

        /// <summary>A press anywhere else: the search is over and its field empty again.</summary>
        private void Drop()
        {
            if (!_pop.IsOpen && !_box.IsKeyboardFocusWithin && _box.Text == "") return;
            Clear();
            Leave();
        }

        private void Clear()
        {
            _quiet = true;
            _box.Text = "";
            _quiet = false;
        }

        private void Show()
        {
            if (Find == null || !IsVisible || !_box.IsKeyboardFocusWithin) return;
            _away.Stop();
            var found = Find(_box.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            _list.ItemsSource = found;
            _list.SelectedIndex = _box.Text.Trim() != "" && found.Count > 0 ? 0 : -1; // Enter opens the best one
            _nothing.Text = App.Text("Settings_NoResult");
            _nothing.Visibility = found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _list.Visibility = found.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            _pop.ShowAt(this, wide: true);
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
            _away.Stop();
            var count = _list.Items.Count;
            if (e.Key == Key.Escape && _pop.IsOpen) _pop.Hide();
            else if (e.Key is Key.Down or Key.Up)
            {
                if (!_pop.IsOpen) Show();
                else if (count > 0) _list.SelectedIndex = e.Key == Key.Down ? Math.Min(count - 1, _list.SelectedIndex + 1) : Math.Max(0, _list.SelectedIndex - 1);
                if (_list.SelectedItem != null) _list.ScrollIntoView(_list.SelectedItem);
            }
            else if (e.Key == Key.Enter && _pop.IsOpen && _list.SelectedItem is Entry entry) Choose(entry);
            else return;
            e.Handled = true;
        }

        private void Choose(Entry entry)
        {
            Clear();
            Leave();
            Chosen?.Invoke(entry.Key);
        }
    }
}
