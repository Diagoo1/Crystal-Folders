using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    /// <summary>A picture that becomes an icon.</summary>
    public class SourcePicture : INotifyPropertyChanged
    {
        public SourcePicture(string path, BitmapSource picture) { Path = path; Picture = picture; }
        public string Path { get; }
        public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);
        public BitmapSource Picture { get; }
        public ImageSource? Preview { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;

        public void Show(bool fill, IconShape shape)
        {
            Preview = Pictures.Preview(Picture, 88, fill, shape);
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Preview)));
        }
    }

    public partial class ConverterPage : UserControl
    {
        private readonly ObservableCollection<SourcePicture> _pictures = new();
        private MainWindow Main => (MainWindow)Window.GetWindow(this);
        private IconShape Shape => Circle.IsChecked == true ? IconShape.Circle : Rounded.IsChecked == true ? IconShape.Rounded : IconShape.Square;
        private bool FillSquare => Fill.IsChecked == true;

        public ConverterPage()
        {
            InitializeComponent();
            List.ItemsSource = _pictures;
            _pictures.CollectionChanged += (_, _) => ShowState();
            TakeSettings();
            ShowState();
        }

        public void TakeSettings()
        {
            (App.Settings.FillSquare ? Fill : Whole).IsChecked = true;
            (App.Settings.Shape == nameof(IconShape.Circle) ? Circle : App.Settings.Shape == nameof(IconShape.Rounded) ? Rounded : Square).IsChecked = true;
        }

        public async Task Add(IEnumerable<string> files)
        {
            var bad = new List<string>();
            foreach (var file in files.ToList())
            {
                if (_pictures.Any(p => string.Equals(p.Path, file, StringComparison.OrdinalIgnoreCase))) continue;
                try
                {
                    var item = new SourcePicture(file, await Task.Run(() => Pictures.Load(file)));
                    item.Show(FillSquare, Shape);
                    _pictures.Add(item);
                    List.SelectedItem = item;
                }
                catch (Exception e) when (Pictures.Unreadable(e)) { bad.Add(Path.GetFileName(file)); }
            }
            if (bad.Count > 0) Tell(InfoBarSeverity.Warning, App.Text("Converter_Bad"), string.Join("  ·  ", bad.Take(3)) + (bad.Count > 3 ? "  …" : ""));
        }

        private void ShowState()
        {
            var any = _pictures.Count > 0;
            Empty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
            ListHead.Visibility = List.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            LibraryButton.IsEnabled = SaveButton.IsEnabled = any;
            if (any && List.SelectedItem == null) List.SelectedIndex = 0;
            ShowSamples();
        }

        private void ShowSamples()
        {
            Samples.Children.Clear();
            var picture = (List.SelectedItem as SourcePicture)?.Picture;
            NoPicture.Visibility = picture == null ? Visibility.Visible : Visibility.Collapsed;
            if (picture == null) return;
            var dpi = VisualTreeHelper.GetDpi(this).DpiScaleX;
            foreach (var size in new[] { 96, 48, 32, 16 })
                Samples.Children.Add(new Image { Source = Pictures.Preview(picture, (int)Math.Round(size * dpi), FillSquare, Shape), Width = size, Height = size, Margin = new Thickness(7, 0, 7, 0), VerticalAlignment = VerticalAlignment.Bottom, SnapsToDevicePixels = true });
        }

        private void Options_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsInitialized) return;
            Whole.IsEnabled = Fill.IsEnabled = Shape != IconShape.Circle; // a circle is always full
            foreach (var picture in _pictures) picture.Show(FillSquare, Shape);
            ShowSamples();
            if (IsLoaded && (App.Settings.FillSquare != FillSquare || App.Settings.Shape != Shape.ToString())) Main.Remember(s => { s.FillSquare = FillSquare; s.Shape = Shape.ToString(); });
        }

        private void List_SelectionChanged(object sender, SelectionChangedEventArgs e) => ShowSamples();
        private void Clear_Click(object sender, RoutedEventArgs e) { _pictures.Clear(); }
        private void Remove_Click(object sender, RoutedEventArgs e) => _pictures.Remove((SourcePicture)((FrameworkElement)sender).DataContext);

        private async void Add_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = App.Text("Converter_Add"), Filter = App.Text("Converter_Files") + "|" + string.Join(";", Pictures.Types.Select(t => "*" + t)) };
            if (dialog.ShowDialog(Main) == true) await Add(dialog.FileNames);
        }

        private byte[] Convert(SourcePicture picture) => Pictures.ToIcon(picture.Picture, FillSquare, Shape);

        private void Library_Click(object sender, RoutedEventArgs e)
        {
            try { Main.AddToLibrary(_pictures.Select(p => new KeyValuePair<string, byte[]>(p.Name, Convert(p))).ToList()); }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
        }

        // One picture: the user names the file. Several: a folder, and no file there is replaced.
        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_pictures.Count == 1)
                {
                    var dialog = new Microsoft.Win32.SaveFileDialog { FileName = _pictures[0].Name + ".ico", DefaultExt = ".ico", AddExtension = true, Filter = App.Text("Library_Files") + "|*.ico", Title = App.Text("Converter_Save") };
                    if (dialog.ShowDialog(Main) != true) return;
                    File.WriteAllBytes(dialog.FileName, Convert(_pictures[0]));
                }
                else
                {
                    var folder = Shell.PickFolders(Main, App.Text("Converter_Save"), several: false).FirstOrDefault();
                    if (folder == null) return;
                    foreach (var picture in _pictures) File.WriteAllBytes(IconLibrary.FreeName(folder, picture.Name), Convert(picture));
                }
                Tell(InfoBarSeverity.Success, string.Format(App.Text("Converter_Saved"), _pictures.Count), "");
            }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
        }

        private void Tell(InfoBarSeverity severity, string title, string message) => Main.Tell(severity, title, message);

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
