using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>A finished icon: a file of the user, one that comes with the program, or one of Windows.</summary>
    public class OwnIcon
    {
        public OwnIcon(string name, ImageSource picture, Func<byte[]> read, string path = "", string group = "") { Name = name; Picture = picture; Read = read; Path = path; Group = group; }
        /// <summary>Only for a file in the library.</summary>
        public string Path { get; }
        public string Name { get; }
        public string Group { get; }
        /// <summary>Its English name, which the search finds in every language.</summary>
        public string Key { get; set; } = "";
        public ImageSource Picture { get; }
        /// <summary>The .ico with all sizes.</summary>
        public Func<byte[]> Read { get; }
    }

    public partial class LibraryPage : UserControl
    {
        private const int Mine = 0, Ready = 1, OfWindows = 2;
        private readonly IconLibrary _library = new IconLibrary(App.DataFolder);
        private List<OwnIcon>? _ready, _windows;
        private MainWindow Main => (MainWindow)Window.GetWindow(this);
        private List<OwnIcon> Chosen => Icons.SelectedItems.Cast<OwnIcon>().ToList();

        public LibraryPage()
        {
            InitializeComponent();
            Search.Changed += () => { (Icons.ItemsSource as ListCollectionView)?.Refresh(); ShowMatch(); };
            FillTexts();
        }

        /// <summary>What can be put in the library: icons, and files with icons inside.</summary>
        public static bool Handles(string path) => Path.GetExtension(path).Equals(".ico", StringComparison.OrdinalIgnoreCase) || IconExtractor.Handles(path)
            || (Path.GetExtension(path).Equals(".lnk", StringComparison.OrdinalIgnoreCase) && Shell.Target(path) is var target && target != path && Handles(target));

        /// <summary>In the language of now.</summary>
        public void FillTexts()
        {
            var tab = Math.Max(0, Tabs.SelectedIndex);
            _ready = _windows = null;
            Search.Hint = App.Text("Library_Search");
            Tabs.ItemsSource = new[]
            {
                new PageTab(App.Text("Library_Mine"), FluentSystemIcons.Person_20_Regular), new PageTab(App.Text("Library_Ready"), FluentSystemIcons.Collections_20_Regular),
                new PageTab(App.Text("Library_Windows"), FluentSystemIcons.WindowApps_20_Regular),
            };
            Tabs.SelectedIndex = tab;
        }

        private void Tabs_Changed(object sender, SelectionChangedEventArgs e) { if (Tabs.SelectedIndex >= 0) { Fill(null); } }

        private int _fill;

        // A few icons at a time: the window goes on moving meanwhile
        private async void Fill(string? selected)
        {
            var mine = ++_fill;
            if (selected != null) Search.Text = ""; // the new one has to be seen
            var tab = Tabs.SelectedIndex;
            var shown = new ObservableCollection<OwnIcon>();
            var view = new ListCollectionView(shown) { Filter = Fits };
            if (tab == Ready) view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(OwnIcon.Group)));
            Icons.ItemsSource = null; // otherwise the list keeps the panel of the groups
            Icons.GroupStyle.Clear();
            if (tab == Ready) Icons.GroupStyle.Add((GroupStyle)Resources["Groups"]);
            Icons.ItemsSource = view;
            Empty.Visibility = NoMatch.Visibility = Visibility.Collapsed;
            Search.Visibility = tab == OfWindows ? Visibility.Collapsed : Visibility.Visible; // those of Windows have only numbers
            ShowButtons();
            if (IsVisible && Motion.On && selected == null) await Task.Delay(180); // the mark of the tabs first
            if (tab == OfWindows && _windows == null)
            {
                Busy.IsActive = true;
                var found = await Task.Run(ReadWindows);
                Busy.IsActive = false;
                _windows = found;
            }
            if (mine != _fill) return;
            var made = new List<OwnIcon>();
            foreach (var icon in tab == Ready ? _ready ?? MakeReady() : tab == OfWindows ? _windows! : ReadMine())
            {
                shown.Add(icon);
                made.Add(icon);
                if (made.Count % 7 != 0) continue;
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                if (mine != _fill) return;
            }
            if (tab == Ready) _ready = made;
            Icons.SelectedItem ??= made.FirstOrDefault(i => i.Path != "" && i.Path == selected);
            if (selected != null && Icons.SelectedItem != null) Icons.ScrollIntoView(Icons.SelectedItem);
            Empty.Visibility = tab == Mine && made.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            ShowButtons();
            ShowMatch();
        }

        private bool Fits(object item) => Tabs.SelectedIndex == OfWindows || (item is OwnIcon icon && Search.Words.All(w => new[] { icon.Name, icon.Group, icon.Key }.Any(n => n.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)));
        private void ShowMatch() => NoMatch.Visibility = Search.Words.Length > 0 && Icons.Items.Count == 0 && Empty.Visibility != Visibility.Visible && Search.Visibility == Visibility.Visible ? Visibility.Visible : Visibility.Collapsed;

        private List<OwnIcon> ReadMine()
        {
            var icons = new List<OwnIcon>();
            foreach (var path in _library.List())
                try { icons.Add(new OwnIcon(Path.GetFileNameWithoutExtension(path), Pictures.FromIcon(File.ReadAllBytes(path), 96), () => File.ReadAllBytes(path), path)); }
                catch (Exception e) when (Pictures.Unreadable(e)) { } // put there by someone else
            return icons;
        }

        private static IEnumerable<OwnIcon> MakeReady() => ((ReadyStyle[])Enum.GetValues(typeof(ReadyStyle)))
            .SelectMany(style => ReadyIcons.Topics.Select(topic => new OwnIcon(topic.Symbol.Name, ReadyIcons.Picture(style, topic, 96), () => ReadyIcons.Create(style, topic), group: App.Text("Ready_" + style)) { Key = topic.Symbol.Key }));

        // Read from this computer; the program does not bring them along
        private static List<OwnIcon> ReadWindows()
        {
            var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
            var icons = new List<OwnIcon>();
            foreach (var file in new[] { "imageres.dll", "shell32.dll" })
                try { icons.AddRange(FromFile(Path.Combine(system, file), "Windows " + (file[0] == 'i' ? "A" : "B"))); }
                catch (Exception e) when (Pictures.Unreadable(e)) { }
            return icons;
        }

        /// <summary>The icons inside a program or a library.</summary>
        private static List<OwnIcon> FromFile(string file, string name)
        {
            var found = IconExtractor.Read(file);
            var icons = new List<OwnIcon>();
            foreach (var icon in found)
                try
                {
                    var picture = Pictures.FromIcon(icon, 96);
                    if (!Pictures.IsBlank(picture)) icons.Add(new OwnIcon(found.Count == 1 ? name : name + " " + (icons.Count + 1), picture, () => icon));
                }
                catch (Exception e) when (Pictures.Unreadable(e)) { }
            return icons;
        }

        public async Task Add(IEnumerable<string> files)
        {
            var bad = new List<string>();
            var take = new List<KeyValuePair<string, byte[]>>();
            foreach (var file in files.Select(Shell.Target).ToList())
                try
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (Pictures.Types.Contains(Path.GetExtension(file).ToLowerInvariant()))
                    {
                        take.Add(new KeyValuePair<string, byte[]>(name, Pictures.ToIcon(await Task.Run(() => Pictures.Load(file)), false, IconShape.Square)));
                        continue;
                    }
                    if (!IconExtractor.Handles(file))
                    {
                        var icon = File.ReadAllBytes(file);
                        Pictures.FromIcon(icon, 256);
                        take.Add(new KeyValuePair<string, byte[]>(name, icon));
                        continue;
                    }
                    var inside = await Task.Run(() => FromFile(file, name));
                    if (inside.Count == 0) bad.Add(Path.GetFileName(file));
                    else if (inside.Count == 1) take.Add(new KeyValuePair<string, byte[]>(name, inside[0].Read()));
                    else take.AddRange((await Pick(inside, Path.GetFileName(file))).Select(i => new KeyValuePair<string, byte[]>(i.Name, i.Read())));
                }
                catch (Exception e) when (Pictures.Unreadable(e)) { bad.Add(Path.GetFileName(file)); }
            if (take.Count > 0) Add(take);
            if (bad.Count > 0) Tell(InfoBarSeverity.Warning, App.Text("Library_Bad"), string.Join("  ·  ", bad.Take(5)) + (bad.Count > 5 ? "  …" : ""));
        }

        /// <summary>A file with several icons: the user takes some of them.</summary>
        private async Task<List<OwnIcon>> Pick(List<OwnIcon> icons, string file)
        {
            var list = new System.Windows.Controls.ListBox
            {
                ItemsSource = icons, SelectionMode = System.Windows.Controls.SelectionMode.Multiple, ItemContainerStyle = (Style)Resources["IconItem"], ItemsPanel = Icons.ItemsPanel, Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Width = 640, Height = 380, SelectedIndex = 0,
            };
            ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
            var answer = await Main.Dialog(string.Format(App.Text("Library_Inside"), "\u200E" + file + "\u200E", icons.Count), list, App.Text("Library_Take"), App.Text("Dialog_Cancel"), wide: true);
            return answer == ContentDialogResult.Primary ? list.SelectedItems.Cast<OwnIcon>().ToList() : new List<OwnIcon>();
        }

        /// <summary>Puts finished icons into the library and shows it.</summary>
        public void Add(IEnumerable<KeyValuePair<string, byte[]>> icons)
        {
            string? last = null;
            var count = 0;
            try { foreach (var icon in icons) { last = _library.Add(icon.Key, icon.Value); count++; } }
            catch (Exception e) when (Pictures.Unreadable(e)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), e.Message); return; }
            if (Tabs.SelectedIndex != Mine) Tabs.SelectedIndex = Mine;
            Fill(last);
            Tell(InfoBarSeverity.Success, string.Format(App.Text("Library_Added"), count), "");
        }

        private void Tell(InfoBarSeverity severity, string title, string message) => Main.Tell(severity, title, message);

        private void ShowButtons()
        {
            var mine = Tabs.SelectedIndex == Mine;
            RemoveButton.Visibility = mine && Icons.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            KeepButton.Visibility = mine ? Visibility.Collapsed : Visibility.Visible;
            AddButton.Visibility = mine ? Visibility.Visible : Visibility.Collapsed;
            UseButton.IsEnabled = RemoveButton.IsEnabled = KeepButton.IsEnabled = Icons.SelectedItem != null;
        }

        private void Icons_SelectionChanged(object sender, SelectionChangedEventArgs e) => ShowButtons();

        private async void Add_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = App.Text("Library_Add"), Filter = App.Text("Library_Files") + "|*.ico;" + string.Join(";", Pictures.Types.Concat(IconExtractor.Types).Select(t => "*" + t)) };
            if (dialog.ShowDialog(Main) == true) await Add(dialog.FileNames);
        }

        private void Keep_Click(object sender, RoutedEventArgs e) => Add(Chosen.Select(i => new KeyValuePair<string, byte[]>(i.Name, i.Read())).ToList());
        private void Use_Click(object sender, RoutedEventArgs e) => Use();
        private void Icons_MouseDoubleClick(object sender, MouseButtonEventArgs e) { if ((e.OriginalSource as FrameworkElement)?.DataContext is OwnIcon) Use(); }

        private void Icons_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) Use();
            else if (e.Key == Key.Delete && Tabs.SelectedIndex == Mine) Remove_Click(sender, e);
            else return;
            e.Handled = true;
        }

        private void Use()
        {
            if (Icons.SelectedItem is not OwnIcon icon) return;
            try
            {
                var bytes = icon.Read();
                Main.UseIcon(new OwnIcon(icon.Name, Pictures.FromIcon(bytes, 256), () => bytes, icon.Path));
            }
            catch (Exception e) when (Pictures.Unreadable(e)) { Tell(InfoBarSeverity.Error, App.Text("Library_Bad"), e.Message); }
        }

        private async void Remove_Click(object sender, RoutedEventArgs e)
        {
            if (Icons.SelectedItem is not OwnIcon icon || !await Main.Ask(string.Format(App.Text("Library_RemoveAsk"), icon.Name), App.Text("Library_Remove"))) return;
            try
            {
                _library.Remove(icon.Path);
                Main.IconRemoved(icon.Path);
                Fill(null);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
        }

        // ---- Drag and drop ----

        private void Files_Drag(object sender, DragEventArgs e)
        {
            var ok = e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            if (ok) DropCard.SetResourceReference(Border.BackgroundProperty, "BrandSoft");
        }

        private void Files_DragLeave(object sender, DragEventArgs e) => DropCard.ClearValue(Border.BackgroundProperty);

        private async void Files_Drop(object sender, DragEventArgs e)
        {
            DropCard.ClearValue(Border.BackgroundProperty);
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files) await Add(files);
        }
    }
}
