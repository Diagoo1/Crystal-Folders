using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;
using CrystalFolders.Engine;

namespace CrystalFolders
{
    /// <summary>A symbol of the user. One of a single colour is painted like those of the program, so that it can be seen on every folder.</summary>
    public class Sign
    {
        public Sign(string path)
        {
            Path = path;
            Picture = Pictures.Load(path);
            Plain = Pictures.IsPlain(Picture);
        }
        public string Path { get; }
        public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
        public BitmapSource Picture { get; }
        public bool Plain { get; }
        public BitmapSource On(Color ink) => Plain ? Pictures.Paint(Picture, ink) : Picture;
    }

    /// <summary>All symbols in groups, those of the user first, with a search.</summary>
    public class SymbolsView : Grid
    {
        private readonly SymbolStore _store;
        private readonly string _chosen;
        private readonly SearchField _box = new() { Hint = App.Text("Symbols_Search") };
        private readonly TextBox _name = new() { MaxLength = 40 };
        private readonly StackPanel _groups = new() { Margin = new Thickness(0, 0, 6, 0) };
        private readonly DockPanel _naming = new() { Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
        private readonly TextBlock _note = new() { TextWrapping = TextWrapping.Wrap, FontSize = 12, Margin = new Thickness(2, 10, 0, 0) };
        private readonly ScrollViewer _scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 12, 0, 0) };
        private readonly Dictionary<string, Sign?> _signs = new();

        public event Action<Choice>? Chosen;
        public event Action<Sign>? SignChosen;
        /// <summary>A symbol or a group was deleted.</summary>
        public event Action<string>? Removed;

        /// <param name="chosen">The key of a symbol of the program, or the path of one of the user.</param>
        public SymbolsView(SymbolStore store, string chosen)
        {
            (_store, _chosen, Width, Height, AllowDrop, Background) = (store, chosen, 560, 440, true, Brushes.Transparent);
            foreach (var height in new[] { GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) RowDefinitions.Add(new RowDefinition { Height = height });

            var top = new DockPanel();
            var make = Labelled(FluentSystemIcons.Add_20_Regular, "Symbols_NewGroup");
            make.Margin = new Thickness(10, 0, 0, 0);
            make.Height = 38;
            make.Click += (_, _) => { _naming.Visibility = Visibility.Visible; _name.Focus(); };
            DockPanel.SetDock(make, Dock.Right);
            _box.Changed += Fill;
            top.Children.Add(make);
            top.Children.Add(_box);
            Children.Add(top);

            // The name of a new group
            var ready = new Button { Content = App.Text("Symbols_Create"), Height = 38, Margin = new Thickness(10, 0, 0, 0) };
            ready.SetResourceReference(StyleProperty, "AccentButtonStyle");
            ready.Click += (_, _) => Create();
            DockPanel.SetDock(ready, Dock.Right);
            _name.SetResourceReference(StyleProperty, "Field");
            AutomationProperties.SetName(_name, App.Text("Symbols_GroupName"));
            _name.ToolTip = App.Text("Symbols_GroupName");
            _name.PreviewKeyDown += (_, e) => { if (e.Key == Key.Enter) { Create(); e.Handled = true; } else if (e.Key == Key.Escape) { _naming.Visibility = Visibility.Collapsed; e.Handled = true; } };
            _naming.Children.Add(ready);
            _naming.Children.Add(_name);
            SetRow(_naming, 1);
            Children.Add(_naming);

            _scroll.Content = _groups;
            _scroll.SetResourceReference(Control.TemplateProperty, "SlimScroll");
            SetRow(_scroll, 2);
            Children.Add(_scroll);

            _note.SetResourceReference(TextBlock.ForegroundProperty, "TextFillColorSecondaryBrush");
            Say("Symbols_Hint");
            SetRow(_note, 3);
            Children.Add(_note);

            DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
            Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] files) { e.Handled = true; Take(files, GroupAt(e.OriginalSource as DependencyObject)); } };
            Fill();
        }

        private void Say(string key) => _note.Text = App.Text(key);

        private static Button Labelled(FontIconData icon, string text)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new FontIcon { Icon = icon, FontSize = 17 });
            row.Children.Add(new TextBlock { Text = App.Text(text), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            var button = new Button { Content = row };
            AutomationProperties.SetName(button, App.Text(text));
            return button;
        }

        // ---- What is shown ----

        private void Fill()
        {
            var words = _box.Words;
            bool Fits(params string[] names) => words.All(w => names.Any(n => n.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0));
            _groups.Children.Clear();
            foreach (var group in _store.Groups())
            {
                var title = Path.GetFileName(group);
                var tiles = _store.Symbols(group).Where(f => Fits(Path.GetFileNameWithoutExtension(f), title)).Select(Read).OfType<Sign>().Select(Tile).ToList();
                if (words.Length > 0 && tiles.Count == 0) continue;
                if (words.Length == 0) tiles.Add(Plus(group));
                Group(title, tiles, group);
            }
            foreach (var group in Looks.Groups)
            {
                var tiles = group.Symbols.Where(s => Fits(s.Name, group.Name, s.Key)).Select(Tile).ToList();
                if (tiles.Count > 0) Group(group.Name, tiles, null);
            }
            if (_groups.Children.Count == 0) _groups.Children.Add(new TextBlock { Text = App.Text("Settings_NoResult"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 60, 0, 0) });
        }

        private void Group(string title, List<FrameworkElement> tiles, string? own)
        {
            var head = new DockPanel { Margin = new Thickness(3, _groups.Children.Count == 0 ? 0 : 14, 0, 6), MinHeight = 28 };
            if (own != null)
            {
                var delete = new Button { Content = new FontIcon { Icon = FluentSystemIcons.Delete_20_Regular, FontSize = 16 }, Width = 32, Height = 28, Padding = new Thickness(0), ToolTip = App.Text("Symbols_DeleteGroup") };
                delete.SetResourceReference(StyleProperty, "PlainButton");
                AutomationProperties.SetName(delete, App.Text("Symbols_DeleteGroup") + ": " + title);
                delete.Click += (_, _) => Delete(own);
                DockPanel.SetDock(delete, Dock.Right);
                head.Children.Add(delete);
            }
            var name = new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center };
            name.SetResourceReference(StyleProperty, "Head");
            head.Children.Add(name);
            var all = new WrapPanel();
            foreach (var tile in tiles) all.Children.Add(tile);
            _groups.Children.Add(new StackPanel { Children = { head, all }, Tag = own, Background = Brushes.Transparent });
        }

        private static Button Square(object content, string name, bool chosen)
        {
            var tile = new Button { Content = content, ToolTip = name, Width = 40, Height = 40, Padding = new Thickness(0), Margin = new Thickness(3) };
            Skin.SetRadius(tile, 10);
            tile.SetResourceReference(FocusVisualStyleProperty, "FocusTile");
            if (chosen) tile.SetResourceReference(Control.BackgroundProperty, "BrandMark");
            AutomationProperties.SetName(tile, name);
            return tile;
        }

        private FrameworkElement Tile(Choice symbol)
        {
            var tile = Square(new TextBlock { Text = symbol.Tile, FontFamily = symbol.Font, FontSize = 21, FlowDirection = FlowDirection.LeftToRight }, symbol.Name, symbol.Key == _chosen);
            tile.Click += (_, _) => Chosen?.Invoke(symbol);
            return tile;
        }

        private FrameworkElement Tile(Sign sign)
        {
            FrameworkElement picture;
            if (sign.Plain)
            {
                var shape = new System.Windows.Shapes.Rectangle { OpacityMask = new ImageBrush(sign.Picture) { Stretch = Stretch.Uniform } };
                shape.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "TextFillColorPrimaryBrush");
                picture = shape;
            }
            else picture = new Image { Source = sign.Picture };
            (picture.Width, picture.Height, picture.FlowDirection) = (24, 24, FlowDirection.LeftToRight);
            RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
            var tile = Square(picture, sign.Name, sign.Path == _chosen);
            tile.Click += (_, _) => SignChosen?.Invoke(sign);
            tile.KeyDown += (_, e) => { if (e.Key == Key.Delete) Delete(sign.Path); };

            // Seen while the mouse is on the symbol
            var delete = new Button { Content = new FontIcon { Icon = FluentSystemIcons.Dismiss_16_Filled, FontSize = 9 }, Width = 18, Height = 18, MinHeight = 0, Padding = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Hidden, Focusable = false, ToolTip = App.Text("Symbols_Delete") };
            delete.SetResourceReference(Control.BackgroundProperty, "PopGround");
            AutomationProperties.SetName(delete, App.Text("Symbols_Delete") + ": " + sign.Name);
            delete.Click += (_, _) => Delete(sign.Path);
            var both = new Grid { Children = { tile, delete }, Background = Brushes.Transparent };
            both.MouseEnter += (_, _) => delete.Visibility = Visibility.Visible;
            both.MouseLeave += (_, _) => delete.Visibility = Visibility.Hidden;
            return both;
        }

        private FrameworkElement Plus(string group)
        {
            var tile = Square(new FontIcon { Icon = FluentSystemIcons.Add_20_Regular, FontSize = 18 }, App.Text("Symbols_Add"), false);
            tile.Click += (_, _) =>
            {
                var dialog = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = App.Text("Symbols_Add"), Filter = App.Text("Converter_Files") + "|" + string.Join(";", Types.Select(t => "*" + t)) };
                if (dialog.ShowDialog(Window.GetWindow(this)) == true) Take(dialog.FileNames, group);
            };
            return tile;
        }

        private Sign? Read(string file)
        {
            if (_signs.TryGetValue(file, out var known)) return known;
            try { return _signs[file] = new Sign(file); }
            catch (Exception e) when (Pictures.Unreadable(e)) { return _signs[file] = null; }
        }

        // ---- What the user adds and takes away ----

        private static IEnumerable<string> Types => Pictures.Types.Concat(new[] { ".ico" });
        private static bool IsPicture(string file) => Types.Contains(Path.GetExtension(file).ToLowerInvariant());

        private void Create()
        {
            if (_name.Text.Trim() == "") { _name.Focus(); return; }
            try { _store.AddGroup(_name.Text); }
            catch (Exception e) when (Pictures.Unreadable(e)) { _note.Text = e.Message; return; }
            _name.Text = "";
            _naming.Visibility = Visibility.Collapsed;
            Refill();
            Say("Symbols_Hint");
        }

        private string? GroupAt(DependencyObject? at)
        {
            for (; at != null && at != this; at = at is Visual ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
                if (at is StackPanel { Tag: string group }) return group;
            return null;
        }

        /// <summary>Pictures go into the group; a whole folder becomes a group with its name.</summary>
        public void Take(IEnumerable<string> paths, string? group = null)
        {
            int added = 0, bad = 0;
            void Add(string file, string to)
            {
                try
                {
                    var picture = Path.GetExtension(file).Equals(".ico", StringComparison.OrdinalIgnoreCase) ? Pictures.FromIcon(File.ReadAllBytes(file), 256) : Pictures.Load(file);
                    _store.Add(to, Path.GetFileNameWithoutExtension(file), Pictures.ToSymbol(picture));
                    added++;
                }
                catch (Exception e) when (Pictures.Unreadable(e)) { bad++; }
            }
            try
            {
                foreach (var path in paths)
                    if (Directory.Exists(path))
                    {
                        var files = Directory.GetFiles(path).Where(IsPicture).ToList();
                        if (files.Count == 0) { bad++; continue; }
                        var to = _store.AddGroup(Path.GetFileName(path.TrimEnd('\\')));
                        foreach (var file in files) Add(file, to);
                    }
                    else if (IsPicture(path)) Add(path, group ??= _store.AddGroup(App.Text("Symbols_Mine")));
                    else bad++;
            }
            catch (Exception e) when (Pictures.Unreadable(e)) { bad++; }
            Refill();
            _note.Text = string.Format(App.Text("Symbols_Added"), added) + (bad > 0 ? "  ·  " + string.Format(App.Text("Symbols_Bad"), bad) : "");
        }

        private void Delete(string path)
        {
            try
            {
                _store.Mine(path);
                Shell.ToRecycleBin(path);
                _signs.Remove(path);
                Removed?.Invoke(path);
                Say("Symbols_Deleted");
            }
            catch (Exception e) when (Pictures.Unreadable(e)) { _note.Text = e.Message; }
            Refill();
        }

        // The user sees what was done: those of the user are at the top
        private void Refill()
        {
            if (_box.Text != "") _box.Text = ""; else Fill();
            _scroll.ScrollToTop();
        }
    }
}
