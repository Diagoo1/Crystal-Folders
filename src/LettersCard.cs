using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace CrystalFolders
{
    /// <summary>A field for a few letters or numbers, and emoji to choose.</summary>
    public class LettersCard : StackPanel
    {
        private const string Emoji = "😀 😎 🥳 😴 🤖 👻 👑 💡 🐱 🐶 🦁 🦋 🌸 🌳 🌙 ☀ ⚡ 🔥 💧 🌈 ❄ 🍎 🍕 ☕ 🎂 🍿 ⚽ 🏀 🏆 🎯 🎮 🎲 🎧 🎸 🎬 📷 🎨 📚 🎓 💼 💰 💳 🛒 🎁 📌 📎 🔒 🔑 🔔 🔧 🚀 ✈ 🚗 🏠 🏥 🌍 ❤ 💎 ✅ ⛔ ⚠ ♻ ⭐ 🎉";

        /// <summary>The choice, and whether that was all.</summary>
        public event Action<Choice, bool>? Chosen;

        public LettersCard(string text)
        {
            Width = 324;
            var head = new TextBlock { Text = App.Text("Look_Letters"), Margin = new Thickness(4, 0, 0, 8) };
            head.SetResourceReference(StyleProperty, "Head");
            var box = new TextBox { Text = Lettering.IsEmoji(text) ? "" : text, MaxLength = 24 };
            box.SetResourceReference(StyleProperty, "Field");
            AutomationProperties.SetName(box, App.Text("Look_LettersHint"));
            var hint = new TextBlock { Text = App.Text("Look_LettersHint"), Margin = new Thickness(16, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            void Hint() => hint.Visibility = box.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            Hint();
            box.TextChanged += (_, _) => { Hint(); if (Lettering.Clean(box.Text) is { Length: > 0 } now) Chosen?.Invoke(Choice.OfText(now), false); };
            box.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter && Lettering.Clean(box.Text) is { Length: > 0 } now) { Chosen?.Invoke(Choice.OfText(now), true); e.Handled = true; } };
            box.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };

            var grid = new UniformGrid { Columns = 8 };
            foreach (var emoji in Emoji.Split(' ').Where(Lettering.IsEmoji)) // only those this Windows has in colour
            {
                var tile = new Button { Content = new SignArt { Text = emoji, Width = 23, Height = 23 }, Width = 38, Height = 38, MinHeight = 0, Padding = new Thickness(0), ToolTip = null };
                tile.SetResourceReference(StyleProperty, "PlainButton");
                Skin.SetRadius(tile, 10);
                AutomationProperties.SetName(tile, emoji);
                tile.Click += (_, _) => Chosen?.Invoke(Choice.OfText(emoji), true);
                grid.Children.Add(tile);
            }
            foreach (var part in new UIElement[] { head, new Grid { Margin = new Thickness(0, 0, 0, 10), Children = { box, hint } }, grid }) Children.Add(part);
        }
    }
}
