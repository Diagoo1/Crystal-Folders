using CrystalFolders.Engine;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using iNKORE.UI.WPF.Modern;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;
using Path = System.IO.Path;

namespace CrystalFolders
{
    public class FolderRow : INotifyPropertyChanged
    {
        public FolderRow(string path)
        {
            Path = path;
            Name = NameOf(path);
            Icon = Read(path);
        }
        // Large, so that it is sharp also when Windows shows everything at 200 %
        private static ImageSource? Read(string path) => Shell.LargeIcon(path, 96) ?? Shell.CurrentIcon(path);
        private static string NameOf(string path) => Drives.Is(path) ? Shell.DisplayName(path) : new DirectoryInfo(path).Name;
        public string Path { get; }
        public string Name { get; private set; }
        public ImageSource? Icon { get; private set; }
        public event PropertyChangedEventHandler? PropertyChanged;

        public void Refresh()
        {
            Icon = Read(Path);
            Name = NameOf(Path);
            foreach (var name in new[] { nameof(Icon), nameof(Name) }) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }
    }

    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        public ObservableCollection<FolderRow> Folders { get; } = new();
        public Choice Look { get; private set; }
        public Choice Mark { get; private set; }
        /// <summary>An icon of the user, in place of a colour and a symbol.</summary>
        public OwnIcon? Own { get; private set; }
        /// <summary>A picture on the front of the folder, in place of a symbol.</summary>
        public ImageSource? Badge { get; private set; }
        public bool Cover { get; private set; }
        private bool _choosing;
        // Paths read from the left in every language; in Arabic they stand at the right
        public event PropertyChangedEventHandler? PropertyChanged;

        public MainWindow()
        {
            Look = Looks.FindColor(App.Settings.Color) ?? Looks.Colors[0];
            Mark = Looks.FindSymbol(App.Settings.Symbol) ?? Looks.FindSymbol("Star")!;
            InitializeComponent();
            Finish = Looks.ReadFinish(App.Settings.MarkSize, App.Settings.MarkPlace, App.Settings.MarkInk, App.Settings.Stamp, App.Settings.Form);
            Swatches.ItemsSource = Looks.Colors;
            AnyColorDot.Fill = new LinearGradientBrush(new GradientStopCollection { new(Colors.Red, 0), new(Colors.Gold, 0.3), new(Colors.LimeGreen, 0.5), new(Colors.DodgerBlue, 0.75), new(Colors.Magenta, 1) }, 45);
            _choices.Closed += ShowChoice;
            ShowChoice();
            InsideToggle.IsOn = App.Settings.IconInside;
            SubToggle.IsOn = App.Settings.Subfolders;
            RestoreSign(App.Settings.Symbol);
            RestoreSize();
            OpenSide(App.Settings.MenuOpen, move: false);
            Window_StateChanged(null, null);
            Nav.SelectedItem = FoldersItem;
            Folders.CollectionChanged += (_, _) => { ShowCount(); LookForRepair(); };
            DropCard.SizeChanged += (_, _) => FitHead();
            Stage.SizeChanged += (_, _) => DrawWaves();
            LookChoices.SizeChanged += LookScroll_SizeChanged;
            ThemeManager.Current.ActualApplicationThemeChanged += (_, _) => ShowTheme();
            ShowLanguage();
            ShowTheme();
            PreviewMouseLeftButtonDown += Grip_Down;
            PreviewKeyDown += Keys;
            SourceInitialized += (_, _) => (PresentationSource.FromVisual(this) as System.Windows.Interop.HwndSource)?.AddHook(App.OnWindowsTheme);
            PreviewMouseMove += Grip_Move;
        }

        /// <summary>Folders go to the list, pictures to the converter, icons to the library.</summary>
        public async void Open(IReadOnlyCollection<string> paths)
        {
            var icons = paths.Where(p => LibraryPage.Handles(p) && File.Exists(p)).ToList();
            var pictures = paths.Where(p => Pictures.Types.Contains(Path.GetExtension(p).ToLowerInvariant()) && File.Exists(p)).ToList();
            var folders = paths.Where(Directory.Exists).ToList();
            if (folders.Count > 0) { AddFolders(folders); Nav.SelectedItem = FoldersItem; }
            if (icons.Count > 0) { Nav.SelectedItem = LibraryItem; await LibraryPage.Add(icons); }
            if (pictures.Count > 0) { Nav.SelectedItem = ConverterItem; await ConverterPage.Add(pictures); }
        }

        public void OpenFromOutside(string[] paths)
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            if (_work == null) Open(paths); // the list must not change in the middle of the work
        }

        // The size of the last time, if it fits on the screen
        private void RestoreSize()
        {
            // Never larger than a small or strongly scaled screen
            var area = SystemParameters.WorkArea;
            (MinWidth, MinHeight) = (Math.Min(MinWidth, area.Width), Math.Min(MinHeight, area.Height));
            (Width, Height) = (Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            var s = App.Settings;
            if (!s.KeepSize) return;
            if (s.Width >= MinWidth && s.Width <= SystemParameters.WorkArea.Width && s.Height >= MinHeight && s.Height <= SystemParameters.WorkArea.Height) { Width = s.Width; Height = s.Height; }
            if (s.Maximized) WindowState = WindowState.Maximized;
        }

        // ---- Folders ----

        public void AddFolders(IEnumerable<string> paths)
        {
            foreach (var path in paths.Select(Path.GetFullPath))
                if (Directory.Exists(path) && !Folders.Any(f => string.Equals(f.Path, path, StringComparison.OrdinalIgnoreCase)))
                    Folders.Add(new FolderRow(path));
        }

        private void Add_Click(object sender, RoutedEventArgs e) => AddFolders(Shell.PickFolders(this, App.Text("Folders_Pick")));
        private void Clear_Click(object sender, RoutedEventArgs e) { foreach (var row in Targets()) Folders.Remove(row); }
        private void Remove_Click(object sender, RoutedEventArgs e) => Folders.Remove((FolderRow)((FrameworkElement)sender).DataContext);

        private void Folders_Drag(object sender, DragEventArgs e)
        {
            var ok = e.Data.GetDataPresent(DataFormats.FileDrop);
            e.Effects = ok ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            if (ok) DropCard.SetResourceReference(Border.BackgroundProperty, "BrandSoft");
        }

        private void Folders_DragLeave(object sender, DragEventArgs e) => DropCard.ClearValue(Border.BackgroundProperty);

        private void Folders_Drop(object sender, DragEventArgs e)
        {
            DropCard.ClearValue(Border.BackgroundProperty);
            if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) AddFolders(paths);
        }

        // Without room for all of it the icon of "Add" says enough, and then the count without the title
        private void FitHead()
        {
            if (DropCard.ActualWidth <= 0) return;
            foreach (var step in new[] { 0, 1, 2 })
            {
                AddText.Visibility = step == 0 ? Visibility.Visible : Visibility.Collapsed;
                AddButton.Padding = new Thickness(step == 0 ? 16 : 9, 0, step == 0 ? 16 : 9, 0);
                ListTitle.Visibility = step < 2 ? Visibility.Visible : Visibility.Collapsed;
                for (DependencyObject at = AddText; at is UIElement part; at = VisualTreeHelper.GetParent(at)) { part.InvalidateMeasure(); if (at == ListHead) break; } // or the size of before is told again
                ListHead.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (ListHead.DesiredSize.Width <= DropCard.ActualWidth - 20) break;
            }
            ListHead.InvalidateMeasure();
        }

        private void ShowCount()
        {
            var any = Folders.Count > 0;
            EmptyState.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
            ListHead.Visibility = FolderList.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
            ApplyButton.IsEnabled = ResetButton.IsEnabled = any;
            var marked = FolderList.SelectedItems.Count;
            EveryCheck.IsChecked = marked == 0 ? false : marked == Folders.Count ? true : null;
            CountText.Text = marked > 0 ? "\u200E" + marked + " / " + Folders.Count + "\u200E" : Folders.Count.ToString();
            ApplyButton.Content = marked > 0 ? string.Format(App.Text("Look_ApplyMarked"), marked) : any ? string.Format(App.Text("Look_ApplyCount"), Folders.Count) : App.Text("Look_Apply");
            ClearButton.ToolTip = App.Text(marked > 0 ? "Folders_RemoveMarked" : "Folders_Clear");
            System.Windows.Automation.AutomationProperties.SetName(ClearButton, (string)ClearButton.ToolTip);
            FitHead();
            ShowSuggest();
        }

        // ---- The look ----

        private void Look_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_choosing || ((ListBox)sender).SelectedItem is not Choice choice) return;
            if (sender == Symbols) SetLook(Look, choice); else SetLook(choice, Mark, Badge);
        }

        /// <param name="badge">A picture of the user, in place of the symbol.</param>
        private void SetLook(Choice color, Choice symbol, ImageSource? badge = null, bool animate = true)
        {
            // Another colour of the folder may need another ink
            if (badge == null || badge != Badge) _sign = null;
            else if (_sign is { Plain: true }) badge = _sign.On(Finish.InkOn(color.Middle));
            Look = color;
            Mark = symbol;
            Badge = badge;
            Own = null;
            App.Settings.Color = color.Key;
            App.Settings.Symbol = _sign != null ? SignMark + _signs.NameOf(_sign.Path) : symbol.Key;
            ShowChoice();
            ShowNewLook(animate);
        }

        // What is chosen in the lists, and beside them for what is not in the lists
        private void ShowChoice()
        {
            _choosing = true;
            // The symbol taken from "More" stands among the others, in the last place
            if (Own == null && Badge == null && !Looks.Symbols.Contains(Mark)) _extra = Mark;
            Fill(Symbols, _extra == null ? Looks.Symbols : Looks.Symbols.Take(Looks.Symbols.Length - 1).Concat(new[] { _extra }).ToArray());
            if (_choices.Content is not ColorCard || !_choices.IsOpen) ShowRecent();
            Swatches.SelectedItem = Own == null ? Looks.Colors.FirstOrDefault(c => c == Look) : null;
            Symbols.SelectedItem = Own == null && Badge == null ? Symbols.Items.Cast<Choice>().FirstOrDefault(s => s.Key == Mark.Key) : null;
            _choosing = false;
            BadgeRow.Visibility = Badge != null && _sign == null && Own == null ? Visibility.Visible : Visibility.Collapsed;
            (Cover ? BadgeCover : BadgeSmall).IsChecked = true;
            AdjustButton.IsEnabled = FormButton.IsEnabled = Own == null;
            foreach (var name in new[] { nameof(Own), nameof(Badge), nameof(Cover), nameof(Look), nameof(Mark), nameof(Finish) }) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        }

        private Choice? _extra;

        // Only if they are others: new tiles would lose the movement of the mark
        private static void Fill(ListBox list, IReadOnlyList<Choice> choices)
        {
            if (!list.Items.Cast<Choice>().Select(c => c.Key).SequenceEqual(choices.Select(c => c.Key))) list.ItemsSource = choices;
        }

        /// <summary>The last colours that are not in the list. The one in use is always among them, so what is chosen can be seen.</summary>
        private void ShowRecent()
        {
            var all = App.Settings.Recent.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(c => Looks.FindColor(c) != null).ToList();
            if (Own == null && !Looks.Colors.Contains(Look) && !all.Contains(Look.Key))
            {
                all.Insert(0, Look.Key);
                App.Settings.Recent = string.Join(";", all.Take(MostRecent));
            }
            var shown = all.Take(MostRecent).Select(c => Looks.FindColor(c)!).ToList();
            Fill(Recents, shown);
            Recents.SelectedItem = Own == null ? Recents.Items.Cast<Choice>().FirstOrDefault(c => c.Key == Look.Key) : null;
            RecentRow.Visibility = shown.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        private const int MostRecent = 5;

        private readonly Pop _choices = new();

        private void AnyColor_Click(object sender, RoutedEventArgs e)
        {
            var pick = new ColorCard(Look);
            pick.Chosen += color => SetLook(color, Mark, Badge, animate: false);
            _choices.Content = pick;
            _choices.ShowAt(AnyColorButton);
        }

        // A symbol of the user stands on the folder as a picture does
        private const string SignMark = "own:"; // in the settings, before its group and name
        private readonly SymbolStore _signs = new(App.DataFolder);
        private Sign? _sign;

        private void UseSign(Sign sign)
        {
            _sign = null;
            Cover = false;
            SetLook(Look, Mark, sign.On(Finish.InkOn(Look.Middle)));
            _sign = sign;
            App.Settings.Symbol = SignMark + _signs.NameOf(sign.Path);
            ShowChoice();
        }

        private void RestoreSign(string symbol)
        {
            if (!symbol.StartsWith(SignMark, StringComparison.Ordinal) || _signs.Find(symbol.Substring(SignMark.Length)) is not { } file) return;
            try { UseSign(new Sign(file)); }
            catch (Exception error) when (Pictures.Unreadable(error)) { }
        }

        private async void More_Click(object sender, RoutedEventArgs e)
        {
            var view = new SymbolsView(_signs, Own != null ? "" : _sign?.Path ?? (Badge == null ? Mark.Key : ""));
            view.Removed += path => { if (_sign != null && (_sign.Path == path || Path.GetDirectoryName(_sign.Path) == path)) SetLook(Look, Mark); };
            await Dialog(App.Text("Symbols_Title"), view, null, App.Text("Dialog_Close"), wide: true, opened: close =>
            {
                view.Chosen += symbol => { SetLook(Look, symbol); close(); };
                view.SignChosen += sign => { UseSign(sign); close(); };
            });
        }

        private void Badge_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = App.Text("Look_Picture"), Filter = App.Text("Converter_Files") + "|" + string.Join(";", Pictures.Types.Concat(new[] { ".ico" }).Select(t => "*" + t)) };
            if (dialog.ShowDialog(this) == true) PutOnFolder(dialog.FileName);
        }

        /// <summary>A picture with clear parts, such as a logo, stands on the folder; a photo covers it.</summary>
        public void PutOnFolder(string file)
        {
            try
            {
                var picture = Path.GetExtension(file).Equals(".ico", StringComparison.OrdinalIgnoreCase) ? Pictures.FromIcon(File.ReadAllBytes(file), 256) : Pictures.Load(file);
                Cover = !Pictures.HasClearParts(picture);
                SetLook(Look, Mark, picture);
            }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Converter_Bad"), Path.GetFileName(file)); }
        }

        private void Cover_Changed(object sender, RoutedEventArgs e)
        {
            if (Badge == null || Cover == (sender == BadgeCover)) return;
            Cover = sender == BadgeCover;
            ShowChoice();
            ShowNewLook();
        }

        /// <summary>The icon as it goes into the folders.</summary>
        private byte[] NewIcon() => Own != null ? Own.Read() : IconArt.Create(Look.Color, Mark.Glyph, Mark.Font, Badge, Cover, Finish, Look.Second);

        private async void Compare_Click(object sender, RoutedEventArgs e)
        {
            try { await Dialog(App.Text("Compare_Title"), new CompareView(Targets(), NewIcon(), VisualTreeHelper.GetDpi(this).DpiScaleX), null, App.Text("Dialog_Close"), wide: true); }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
        }

        private void OwnIcon_Click(object sender, RoutedEventArgs e) => Nav.SelectedItem = LibraryItem;

        public void UseIcon(OwnIcon icon)
        {
            Own = icon;
            ShowChoice();
            Nav.SelectedItem = FoldersItem;
            ShowNewLook();
        }

        public void IconRemoved(string path) { if (Own?.Path == path) SetLook(Look, Mark); }

        public void AddToLibrary(List<KeyValuePair<string, byte[]>> icons)
        {
            LibraryPage.Add(icons);
            Nav.SelectedItem = LibraryItem;
        }

        private void ShowNewLook(bool animate = true)
        {
            ShowStage();
            if (!animate || !SystemParameters.ClientAreaAnimation) return;
            var scale = new ScaleTransform(1, 1);
            BigFolder.RenderTransformOrigin = new Point(0.5, 0.5);
            BigFolder.RenderTransform = scale;
            var pop = new DoubleAnimation(0.94, 1, TimeSpan.FromMilliseconds(260)) { EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 } };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, pop);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, pop);
        }

        private static bool Dark => ThemeManager.Current.ActualApplicationTheme == ApplicationTheme.Dark;

        // The ground behind the big folder takes the chosen colour
        private void ShowStage()
        {
            var ground = Dark ? Color.FromRgb(0x20, 0x24, 0x2B) : Colors.White;
            Stage.Background = new LinearGradientBrush(FolderArt.Mix(ground, Look.Color, Dark ? 0.34 : 0.30), FolderArt.Mix(ground, Look.Second ?? Look.Color, Look.Second != null ? Dark ? 0.30 : 0.26 : Dark ? 0.10 : 0.08), 45);
            DrawWaves();
        }

        private void DrawWaves()
        {
            double w = Stage.ActualWidth, h = Stage.ActualHeight;
            Waves.Children.Clear();
            if (w <= 0 || h <= 0) return;
            for (var i = 0; i < 7; i++)
            {
                var figure = new PathFigure { StartPoint = new Point(0, h * (0.62 + i * 0.07)) };
                figure.Segments.Add(new BezierSegment(new Point(w * 0.35, h * (0.95 + i * 0.05)), new Point(w * 0.6, h * (-0.05 + i * 0.12)), new Point(w, h * (0.30 + i * 0.09)), true));
                Waves.Children.Add(new System.Windows.Shapes.Path { Data = new PathGeometry(new[] { figure }), Stroke = new SolidColorBrush(Look.Color), StrokeThickness = 1, Opacity = 0.42 - i * 0.05 });
            }
        }

        private void LookScroll_SizeChanged(object sender, SizeChangedEventArgs e) =>
            Stage.Height = Math.Max(100, LookScroll.ActualHeight - LookChoices.ActualHeight - LookChoices.Margin.Top - LookChoices.Margin.Bottom);

        // ---- Window ----

        private void ShowTheme()
        {
            ThemeIcon.Icon = Dark ? FluentSystemIcons.WeatherSunny_20_Regular : FluentSystemIcons.WeatherMoon_20_Regular;
            ShowStage();
        }

        private void Theme_Click(object sender, RoutedEventArgs e)
        {
            var theme = Dark ? "light" : "dark";
            App.SetTheme(theme);
            Remember(s => s.Theme = theme);
        }

        private void Update_Click(object sender, RoutedEventArgs e) => Nav.SelectedItem = AboutItem;

        /// <summary>A new version is told in the title bar; the rest is on the page "About".</summary>
        public void ShowUpdate()
        {
            var state = App.Updater.State;
            UpdateButton.Visibility = state is Engine.UpdateState.Available or Engine.UpdateState.Downloading or Engine.UpdateState.Ready or Engine.UpdateState.OnlyOnPage ? Visibility.Visible : Visibility.Collapsed;
            UpdateButton.Content = string.Format(App.Text("Update_New"), "\u200E" + App.Updater.NewVersion + "\u200E");
        }

        private void Inside_Toggled(object sender, RoutedEventArgs e) { if (IsLoaded) Remember(s => s.IconInside = InsideToggle.IsOn); }
        private void Sub_Toggled(object sender, RoutedEventArgs e) { if (IsLoaded) Remember(s => s.Subfolders = SubToggle.IsOn); if (IsLoaded) { ShowSuggest(); LookForRepair(); } }

        /// <summary>A setting that was changed on another page than that of the settings.</summary>
        public void Remember(Action<Engine.Settings> set)
        {
            set(App.Settings);
            App.Settings.Save();
            SettingsPage.Fill();
        }

        /// <summary>Shows what "Apply" on the page of the settings has changed.</summary>
        public void TakeSettings(Engine.Settings old)
        {
            var now = App.Settings;
            if (now.Accent != old.Accent || now.Accent2 != old.Accent2) Skin.Apply(now.Accent, now.Accent2);
            if (now.Theme != old.Theme) App.SetTheme(now.Theme);
            if (InsideToggle.IsOn != now.IconInside) InsideToggle.IsOn = now.IconInside;
            if (SubToggle.IsOn != now.Subfolders) SubToggle.IsOn = now.Subfolders;
            ConverterPage.TakeSettings();
            ShowSuggest();
            if (now.Language != old.Language) { App.SetLanguage(now.Language); ShowLanguage(); }
        }

        private void ShowLanguage()
        {
            SettingsPage.Fill();
            AboutPage.Fill();
            LibraryPage.FillTexts();
            foreach (var choice in Looks.All) choice.Refresh();
            ShowUpdate();
            ShowCount();
            ShowRepair();
            ShowPage();
        }

        private void Nav_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (e.OriginalSource != Nav || Nav.SelectedItem == null) return;
            ShowPage(move: IsLoaded);
        }

        private void ShowPage(bool move = false)
        {
            var name = (Nav.SelectedItem as NavItem)?.Tag as string ?? "Folders";
            var pages = new Dictionary<string, FrameworkElement> { ["Folders"] = FoldersPage, ["History"] = HistoryPage, ["Library"] = LibraryPage, ["Converter"] = ConverterPage, ["Settings"] = SettingsPage, ["About"] = AboutPage };
            foreach (var page in pages) page.Value.Visibility = page.Key == name ? Visibility.Visible : Visibility.Collapsed;
            if (move) Motion.Enter(pages[name], 14, 240);
            if (name == "History" && _work == null) LoadHistory();
        }

        // ---- The bar at the side ----

        private const double Closed = 68, Opened = 232;
        private bool _sideOpen;

        private void Menu_Click(object sender, RoutedEventArgs e)
        {
            OpenSide(!_sideOpen);
            App.Settings.MenuOpen = _sideOpen;
            App.Settings.Save();
        }

        private void OpenSide(bool open, bool move = true)
        {
            _sideOpen = open;
            var ms = move ? 260 : 0;
            // The page lies in the next column and so moves with the edge of the menu
            Motion.To(Side, WidthProperty, open ? Opened : Closed, ms);
            foreach (var item in Nav.Items.OfType<NavItem>()) ToolTipService.SetIsEnabled(item, !open);
            foreach (var head in Nav.Items.OfType<NavHead>()) head.IsOpen = open;
            MenuText.BeginAnimation(OpacityProperty, new DoubleAnimation(open ? 1 : 0, TimeSpan.FromMilliseconds(open ? ms : ms / 2)));
            // Three lines while it is closed, two and a half while it is open
            MenuLine.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(open ? 0.55 : 1, TimeSpan.FromMilliseconds(ms)));
        }

        // ---- The window is taken and moved by every free place, not only by its title bar ----

        private Point? _grip;

        /// <summary>Whatever answers to the mouse keeps the press. The rows of folders and of the history only show something.</summary>
        private bool IsFree(DependencyObject? at)
        {
            if (at is Visual start && PresentationSource.FromVisual(start) != PresentationSource.FromVisual(this)) return false; // in a card that floats
            for (; at != null && at != this; at = at is Visual ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
                if (at is ListBoxItem row ? row.DataContext is not (FolderRow or HistoryRow) : at is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.Primitives.TextBoxBase or System.Windows.Controls.Primitives.ScrollBar
                    or System.Windows.Controls.Primitives.Thumb or ComboBox or ToggleSwitch or QuickSearch) return false;
            return true;
        }

        private void Grip_Down(object sender, System.Windows.Input.MouseButtonEventArgs e) => _grip = IsFree(e.OriginalSource as DependencyObject) ? e.GetPosition(this) : null;

        private void Grip_Move(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_grip is not { } from) return;
            if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed) { _grip = null; return; }
            var way = e.GetPosition(this) - from;
            if (Math.Abs(way.X) < 5 && Math.Abs(way.Y) < 5) return; // a hand trembles during a click
            _grip = null;
            System.Windows.Input.Mouse.Capture(null);
            Shell.MoveWindow(new System.Windows.Interop.WindowInteropHelper(this).Handle);
        }

        // ---- The bar at the top ----

        private void Min_Click(object sender, RoutedEventArgs e) => SystemCommands.MinimizeWindow(this);
        private void Max_Click(object sender, RoutedEventArgs e) { if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this); else SystemCommands.MaximizeWindow(this); }
        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_StateChanged(object? sender, EventArgs? e)
        {
            var full = WindowState == WindowState.Maximized;
            // Windows lets a maximized window hang over the edges of the screen by the width of its frame
            Edge.Padding = new Thickness(full ? 8 : 0);
            // Windows 11 draws a line around every window, the others do not
            Edge.BorderThickness = new Thickness(full || Environment.OSVersion.Version.Build >= 22000 ? 0 : 1);
            MaxSign.Data = Geometry.Parse(full ? "M2.7,2.7 L2.7,2.2 A1.5,1.5 0 0 1 4.2,0.7 L7.8,0.7 A1.5,1.5 0 0 1 9.3,2.2 L9.3,5.8 A1.5,1.5 0 0 1 7.8,7.3 L7.3,7.3 M0.7,4.2 A1.5,1.5 0 0 1 2.2,2.7 L5.8,2.7 A1.5,1.5 0 0 1 7.3,4.2 L7.3,7.8 A1.5,1.5 0 0 1 5.8,9.3 L2.2,9.3 A1.5,1.5 0 0 1 0.7,7.8 Z"
                : "M0.7,2.5 A1.8,1.8 0 0 1 2.5,0.7 L7.5,0.7 A1.8,1.8 0 0 1 9.3,2.5 L9.3,7.5 A1.8,1.8 0 0 1 7.5,9.3 L2.5,9.3 A1.8,1.8 0 0 1 0.7,7.5 Z");
        }
    }
}
