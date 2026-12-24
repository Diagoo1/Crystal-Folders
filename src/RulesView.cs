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

namespace CrystalFolders
{
    /// <summary>Which words in the name of a folder ask for which look of the user.</summary>
    public class RulesView : StackPanel
    {
        private readonly LookStore _store;
        private readonly StackPanel _rows = new() { Margin = new Thickness(0, 0, 6, 0) };
        private readonly TextBlock _head = new() { Text = App.Text("Rules_Saved"), Margin = new Thickness(4, 16, 0, 8) };
        private readonly Dictionary<string, TextBox> _words = new();

        /// <summary>The look shown now, for these words.</summary>
        public event Action<string>? Added;

        public RulesView(LookStore store, ImageSource now)
        {
            _store = store;
            Width = 560;
            var hint = new TextBlock { Text = App.Text("Rules_Hint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 0, 4, 14) };
            hint.SetResourceReference(StyleProperty, "Quiet");
            Children.Add(hint);

            var box = Field(App.Text("Rules_Words"), "", out var field);
            var add = new Button { Content = App.Text("Rules_Add"), Height = 38, Margin = new Thickness(10, 0, 0, 0), IsEnabled = false };
            add.SetResourceReference(StyleProperty, "AccentButtonStyle");
            void Add()
            {
                if (box.Text.Trim() == "") return;
                Commit();
                Added?.Invoke(box.Text.Trim());
                box.Text = "";
                Fill();
            }
            add.Click += (_, _) => Add();
            box.TextChanged += (_, _) => add.IsEnabled = box.Text.Trim() != "";
            box.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { Add(); e.Handled = true; } };
            box.Loaded += (_, _) => box.Focus();
            var both = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(add, Dock.Right);
            both.Children.Add(add);
            both.Children.Add(field);
            var first = Card(now, App.Text("Rules_Now"), both);
            first.Margin = new Thickness(0, 0, 6, 0); // as wide as the rows below
            Children.Add(first);

            _head.SetResourceReference(StyleProperty, "Head");
            Children.Add(_head);
            var scroll = new ScrollViewer { Content = _rows, MaxHeight = 290, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            scroll.SetResourceReference(Control.TemplateProperty, "SlimScroll");
            Children.Add(scroll);
            Fill();
        }

        /// <summary>Writes down the words that were changed.</summary>
        public void Commit()
        {
            foreach (var look in _store.List().Where(l => _words.ContainsKey(l.Id) && _words[l.Id].Text.Trim() != l.Words)) _store.SetWords(look.Id, _words[look.Id].Text.Trim());
        }

        private void Fill()
        {
            _rows.Children.Clear();
            _words.Clear();
            foreach (var look in _store.List().OrderBy(l => l.Words == "")) // those with words first
            {
                ImageSource picture;
                try { picture = Pictures.FromIcon(File.ReadAllBytes(_store.IconOf(look.Id)), 96); }
                catch (Exception e) when (Pictures.Unreadable(e)) { continue; }
                _words[look.Id] = Field(string.Format(App.Text("Rules_ByName"), look.Name), look.Words, out var field);
                _rows.Children.Add(Card(picture, look.Name, field));
            }
            _head.Visibility = _rows.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static TextBox Field(string hint, string text, out Grid field)
        {
            var box = new TextBox { Text = text, MaxLength = 300 };
            box.SetResourceReference(StyleProperty, "Field");
            AutomationProperties.SetName(box, hint);
            var quiet = new TextBlock { Text = hint, Margin = new Thickness(16, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis, Visibility = text == "" ? Visibility.Visible : Visibility.Collapsed };
            quiet.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            box.TextChanged += (_, _) => quiet.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            field = new Grid { Children = { box, quiet }, VerticalAlignment = VerticalAlignment.Center };
            return box;
        }

        private static Border Card(ImageSource picture, string name, FrameworkElement content)
        {
            var image = new Image { Source = picture, Width = 42, Height = 42, FlowDirection = FlowDirection.LeftToRight };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            var title = new TextBlock { Text = name, ToolTip = name, Width = 118, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            var card = new Border { Child = new DockPanel { Children = { image, title, content } }, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 6), CornerRadius = new CornerRadius(12) };
            card.SetResourceReference(Border.BackgroundProperty, "Line");
            return card;
        }
    }
}
