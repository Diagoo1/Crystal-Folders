using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>What happened. It floats at one place over the page, so nothing has to make room for it, and leaves by itself.</summary>
    public partial class Notice : UserControl
    {
        private readonly DispatcherTimer _time = new();
        private bool _open;

        public Notice()
        {
            InitializeComponent();
            _time.Tick += (_, _) => Hide();
        }

        public void Show(InfoBarSeverity kind, string title, string message = "", params KeyValuePair<string, Action>[] buttons)
        {
            var good = kind == InfoBarSeverity.Success;
            Badge.Background = new SolidColorBrush(good ? Color.FromRgb(0x2E, 0x9E, 0x5B) : kind == InfoBarSeverity.Warning ? Color.FromRgb(0xD9, 0x82, 0x1B) : kind == InfoBarSeverity.Informational ? Color.FromRgb(0x2F, 0x86, 0xD6) : Color.FromRgb(0xD6, 0x3B, 0x3F));
            Sign.Icon = good ? FluentSystemIcons.Checkmark_20_Filled : kind == InfoBarSeverity.Informational ? FluentSystemIcons.Info_20_Filled : FluentSystemIcons.Warning_20_Filled;
            Title.Text = title;
            Message.Text = message;
            Message.Visibility = message == "" ? Visibility.Collapsed : Visibility.Visible;
            Buttons.Children.Clear();
            foreach (var button in buttons)
            {
                var b = new Button { Content = button.Key, Height = 30, Margin = new Thickness(0, 0, 6, 0) };
                b.Click += (_, _) => { Hide(); button.Value(); };
                Buttons.Children.Add(b);
            }
            _open = true;
            Visibility = Visibility.Visible;
            Motion.Enter(this, 24, 260);
            _time.Interval = TimeSpan.FromSeconds(good ? buttons.Length > 0 ? 8 : 4 : 12);
            _time.Stop();
            if (!IsMouseOver) _time.Start();
        }

        public void Hide()
        {
            _time.Stop();
            if (!_open) return;
            _open = false;
            Motion.To(this, OpacityProperty, 0, 160, () => { if (!_open) Visibility = Visibility.Collapsed; });
        }

        private void Close_Click(object sender, RoutedEventArgs e) => Hide();
        private void Stay(object sender, MouseEventArgs e) => _time.Stop();
        private void Go(object sender, MouseEventArgs e) { if (_open) _time.Start(); }
    }
}
