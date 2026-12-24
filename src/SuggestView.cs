using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>What suits a folder by its name: a look of the user, or a colour and a symbol.</summary>
    public class Suggestion
    {
        public Suggestion(string folder, SavedLook look) { Folder = folder; Look = look; Name = look.Name; }
        public Suggestion(string folder, Choice color, Choice symbol) { Folder = folder; Color = color; Symbol = symbol; Name = symbol.Name; }
        /// <summary>A picture that was found inside the folder.</summary>
        public Suggestion(string folder, string name, System.Windows.Media.Imaging.BitmapSource cover) { Folder = folder; Name = name; Cover = cover; }
        public string Folder { get; }
        public System.Windows.Media.Imaging.BitmapSource? Cover { get; }
        public SavedLook? Look { get; }
        public Choice? Color { get; }
        public Choice? Symbol { get; }
        public string Name { get; }
        /// <summary>The same icon has the same key.</summary>
        public string Key => Look?.Id ?? Color!.Key + "/" + Symbol!.Key;
        /// <summary>Such folders are offered, but not marked.</summary>
        public bool HasIcon { get; set; }

        public static Suggestion? For(string folder, IReadOnlyList<SavedLook> looks)
        {
            var name = Path.GetFileName(folder.TrimEnd('\\'));
            // The words of the user go before the names of the looks, and both before those of the program
            if ((looks.FirstOrDefault(l => NameRules.HasAny(name, l.Words)) ?? looks.FirstOrDefault(l => NameRules.Has(name, l.Name))) is { } own) return new Suggestion(folder, own);
            return NameRules.Find(name) is { } rule ? new Suggestion(folder, Looks.FindColor(rule.Color)!, Looks.FindSymbol(rule.Symbol)!) : null;
        }
    }

    /// <summary>The suggestions, to be marked or not.</summary>
    public class SuggestView : DockPanel
    {
        public const int Most = 200;
        private readonly List<KeyValuePair<Suggestion, CheckBox>> _rows = new();
        private readonly CheckBox _every;
        private bool _setting;

        public SuggestView(IReadOnlyList<Suggestion> suggestions, LookStore store, int more, Finish finish, Choice? look = null)
        {
            Width = 520;
            _every = new CheckBox { Content = App.Text("Suggest_All"), Margin = new Thickness(10, 0, 0, 8), MinWidth = 0 };
            _every.Click += (_, _) => { var on = _every.IsChecked == true; _setting = true; foreach (var row in _rows) row.Value.IsChecked = on; _setting = false; Count(); };
            SetDock(_every, Dock.Top);
            Children.Add(_every);
            if (more > 0)
            {
                var rest = new TextBlock { Text = string.Format(App.Text("Suggest_More"), more), FontSize = 12, Margin = new Thickness(10, 8, 0, 0) };
                rest.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
                SetDock(rest, Dock.Bottom);
                Children.Add(rest);
            }
            var list = new StackPanel { Margin = new Thickness(0, 0, 6, 0) };
            foreach (var suggestion in suggestions) list.Children.Add(Row(suggestion, store, finish, look));
            var scroll = new ScrollViewer { Content = list, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
            scroll.SetResourceReference(Control.TemplateProperty, "SlimScroll");
            Children.Add(scroll);
            Count();
        }

        public List<Suggestion> Marked => _rows.Where(r => r.Value.IsChecked == true).Select(r => r.Key).ToList();

        private void Count()
        {
            if (_setting) return;
            var on = Marked.Count;
            _every.IsChecked = on == 0 ? false : on == _rows.Count ? true : null;
        }

        private FrameworkElement Row(Suggestion s, LookStore store, Finish finish, Choice? look)
        {
            var name = new DirectoryInfo(s.Folder).Name;
            var check = new CheckBox { IsChecked = !s.HasIcon, MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(check, name + ": " + s.Name);
            check.Checked += (_, _) => Count();
            check.Unchecked += (_, _) => Count();
            _rows.Add(new(s, check));

            var art = new FolderArt { Width = 40, Height = 40, Margin = new Thickness(4, 0, 12, 0) };
            if (s.Cover != null) (art.Color, art.Second, art.Badge, art.Cover, art.Finish) = (look!.Color, look.Second, s.Cover, !Pictures.HasClearParts(s.Cover), finish);
            else if (s.Look != null) { try { art.Picture = Pictures.FromIcon(File.ReadAllBytes(store.IconOf(s.Look.Id)), 96); } catch (Exception e) when (Pictures.Unreadable(e)) { } }
            else (art.Color, art.Glyph, art.GlyphFont, art.Finish) = (s.Color!.Color, s.Symbol!.Glyph, s.Symbol.Font, finish);

            var title = new TextBlock { Text = name, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            var path = new TextBlock { Text = s.Folder, ToolTip = s.Folder, FontSize = 12, TextTrimming = TextTrimming.CharacterEllipsis, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left };
            var kind = new TextBlock { Text = s.HasIcon ? App.Text("Suggest_Has") : s.Name, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), MaxWidth = 170, TextTrimming = TextTrimming.CharacterEllipsis };
            foreach (var quiet in new[] { path, kind }) quiet.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            var row = new DockPanel { Background = Brushes.Transparent };
            SetDock(kind, Dock.Right);
            foreach (var part in new UIElement[] { check, art, kind, new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title, path } } }) row.Children.Add(part);
            row.MouseLeftButtonUp += (_, e) => { if (!check.IsMouseOver) check.IsChecked = check.IsChecked != true; }; // the whole row answers
            var card = new Border { Child = row, Padding = new Thickness(10, 7, 14, 7), Margin = new Thickness(0, 0, 0, 6), CornerRadius = new CornerRadius(12) };
            card.SetResourceReference(Border.BackgroundProperty, "Line");
            return card;
        }
    }
}
