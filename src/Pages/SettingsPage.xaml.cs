using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern.Common.IconKeys;
using iNKORE.UI.WPF.Modern.Controls;
using Path = System.Windows.Shapes.Path;

namespace CrystalFolders
{
    /// <summary>Changes on all tabs are collected in a draft. "Apply" carries them out together; until then each can be taken back.</summary>
    public partial class SettingsPage : UserControl
    {
        public class Tab : PageTab
        {
            public Tab(string name, FontIconData icon) : base(name, icon) { }
            public StackPanel Panel { get; } = new StackPanel();
        }

        /// <summary>A card, and how the setting on it is compared, shown and taken back. The search shows it as text.</summary>
        private class Item
        {
            public Item(string name, FontIconData icon, Tab tab, Border card, FrameworkElement content) { Name = name; Icon = icon; Tab = tab; Card = card; Content = content; }
            public string Name { get; }
            public FontIconData Icon { get; }
            public Tab Tab { get; }
            public Border Card { get; }
            public FrameworkElement Content { get; }
            public Func<bool> Changed = () => false;
            public Func<string> Was = () => "", Becomes = () => "";
            public Action Undo = () => { };
            /// <summary>A colour is shown and not written.</summary>
            public Func<Settings, Brush>? Sample;
        }

        private static readonly string[] Themes = { "", "light", "dark" };
        private readonly ExplorerMenu _menu = new ExplorerMenu();
        private readonly Settings _draft = new(), _before = new();
        private readonly List<Tab> _tabs = new();
        private readonly List<Item> _items = new();
        private readonly Pop _changes = new();
        private Action? _sync;
        private string _language = "";
        private StackPanel _group = null!;
        private bool _syncing;
        private int _applied;
        private MainWindow Main => (MainWindow)Window.GetWindow(this);
        private static string T(string key) => App.Text(key);

        public SettingsPage()
        {
            InitializeComponent();
            // Every setting at first, fewer while typing
            Search.Find = words => _items.Where(i => words.All(w => i.Name.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).Select(i => new QuickSearch.Entry(i.Name, i.Tab.Name, i.Icon, i)).ToList();
            Search.Chosen += item => Reveal((Item)item);
        }

        /// <summary>Shows what is set now, in the language of now. What waits for "Apply" stays.</summary>
        public void Fill()
        {
            var readable = true;
            try { App.Settings.RightClick = _menu.IsOn; } catch (SecurityException) { readable = false; }
            Settings.Rebase(_draft, _before, App.Settings);
            if (_language != App.Language) Build(readable);
            Sync();
        }

        private void Build(bool menuReadable)
        {
            _language = App.Language;
            var selected = Math.Max(0, Tabs.SelectedIndex);
            _sync = null;
            _items.Clear();
            _tabs.Clear();
            Panels.Children.Clear();

            AddTab("Settings_TabGeneral", FluentSystemIcons.Settings_20_Regular);
            Section("Settings_Appearance");
            Choose("Settings_Language", FluentSystemIcons.LocalLanguage_20_Regular, new[] { T("Settings_LikeWindows") }.Concat(App.Languages.Select(l => l.Name)).ToArray(),
                s => App.Languages.FindIndex(l => l.Code == s.Language) + 1, (s, v) => s.Language = v == 0 ? "" : App.Languages[v - 1].Code);
            Choose("Settings_Theme", FluentSystemIcons.DarkTheme_20_Regular, new[] { T("Settings_LikeWindows"), T("Settings_Light"), T("Settings_Dark") },
                s => Math.Max(0, Array.IndexOf(Themes, s.Theme)), (s, v) => s.Theme = Themes[v]);
            AccentCard();
            Section("Settings_Program");
            Toggle("Settings_KeepSize", FluentSystemIcons.Maximize_20_Regular, s => s.KeepSize, (s, v) => s.KeepSize = v, "Settings_KeepSizeHint");
            var open = new Button { Content = T("Settings_Open"), MinWidth = 110 };
            open.Click += Files_Click;
            Card("Settings_Files", FluentSystemIcons.FolderOpen_20_Regular, open, "Settings_FilesHint");
            var save = new Button { Content = T("Backup_Save"), Margin = new Thickness(0, 0, 8, 0) };
            save.Click += Backup_Click;
            var back = new Button { Content = T("Backup_Restore") };
            back.Click += TakeBack_Click;
            Card("Backup_Title", FluentSystemIcons.Archive_20_Regular, new StackPanel { Orientation = Orientation.Horizontal, Children = { save, back } }, "Backup_Hint");
            Toggle("Update_Auto", FluentSystemIcons.ArrowSync_20_Regular, s => s.AutoUpdate, (s, v) => s.AutoUpdate = v, "Update_AutoHint");
            var restore = new Button { Content = T("Settings_RestoreButton"), MinWidth = 110 };
            restore.Click += Restore_Click;
            Card("Settings_Restore", FluentSystemIcons.ArrowReset_20_Regular, restore, "Settings_RestoreHint");

            AddTab("Nav_Folders", FluentSystemIcons.Folder_20_Regular);
            Section("Settings_Icons");
            Toggle("Option_Inside", FluentSystemIcons.Image_20_Regular, s => s.IconInside, (s, v) => s.IconInside = v, "Option_InsideHint");
            Section("Settings_Work");
            Toggle("Option_Sub", FluentSystemIcons.FolderOpen_20_Regular, s => s.Subfolders, (s, v) => s.Subfolders = v, "Settings_SubHint");
            Toggle("Settings_Suggest", FluentSystemIcons.Lightbulb_20_Regular, s => s.SuggestLooks, (s, v) => s.SuggestLooks = v, "Settings_SuggestHint");
            var rules = new Button { Content = T("Settings_Open"), MinWidth = 110 };
            rules.Click += (_, _) => Main.ShowRules();
            Card("Rules_Title", FluentSystemIcons.TextBulletListSquareEdit_20_Regular, rules, "Rules_Short");
            Toggle("Settings_ClearAfter", FluentSystemIcons.Delete_20_Regular, s => s.ClearAfter, (s, v) => s.ClearAfter = v, "Settings_ClearAfterHint");

            AddTab("Settings_TabPictures", FluentSystemIcons.ImageEdit_20_Regular);
            Section("Nav_Converter");
            Choose("Converter_Fit", FluentSystemIcons.Crop_20_Regular, new[] { T("Converter_Whole"), T("Converter_Fill") }, s => s.FillSquare ? 1 : 0, (s, v) => s.FillSquare = v == 1);
            var shapes = Enum.GetNames(typeof(IconShape));
            Choose("Converter_Shape", FluentSystemIcons.Shapes_20_Regular, shapes.Select(s => T("Converter_" + s)).ToArray(), s => Math.Max(0, Array.IndexOf(shapes, s.Shape)), (s, v) => s.Shape = shapes[v]);

            AddTab("Settings_TabWindows", FluentSystemIcons.Window_20_Regular);
            Section("Settings_Explorer");
            // Windows 11 shows the entries of programs one step further
            var more = Environment.OSVersion.Version.Build >= 22000 ? "\n" + T("Settings_MenuPlace") : "";
            Toggle("Settings_Menu", FluentSystemIcons.CursorClick_20_Regular, s => s.RightClick, (s, v) => s.RightClick = v, "Settings_MenuHint", more).IsEnabled = menuReadable;

            Tabs.ItemsSource = _tabs.ToList();
            Tabs.SelectedIndex = selected;
        }

        // ---- The kinds of settings ----

        private void AddTab(string key, FontIconData icon)
        {
            var tab = new Tab(T(key), icon);
            _tabs.Add(tab);
            Panels.Children.Add(tab.Panel);
        }

        private void Section(string key)
        {
            _group = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
            var head = new TextBlock { Text = T(key), Margin = new Thickness(2, 0, 0, 8) };
            head.SetResourceReference(StyleProperty, "Head");
            _group.Children.Add(head);
            _tabs[_tabs.Count - 1].Panel.Children.Add(_group);
        }

        private Item Card(string key, FontIconData icon, FrameworkElement content, string? hint = null, string more = "")
        {
            var sign = new FontIcon { Icon = icon, FontSize = 20, Margin = new Thickness(0, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
            sign.SetResourceReference(ForegroundProperty, "IconInk");
            var texts = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 16, 0) };
            texts.Children.Add(new TextBlock { Text = T(key), TextWrapping = TextWrapping.Wrap });
            if (hint != null) texts.Children.Add(Small(T(hint) + more, true));
            var row = new DockPanel { MinHeight = 34 };
            DockPanel.SetDock(content, Dock.Right);
            content.VerticalAlignment = VerticalAlignment.Center;
            AutomationProperties.SetName(content, content is Button button ? T(key) + ": " + button.Content : T(key));
            row.Children.Add(content);
            row.Children.Add(sign);
            row.Children.Add(texts);
            var card = new Border { Child = row, Padding = new Thickness(18, 11, 18, 11), Margin = new Thickness(0, 0, 0, 8) };
            card.SetResourceReference(StyleProperty, "Card");
            _group.Children.Add(card);
            var item = new Item(T(key), icon, _tabs[_tabs.Count - 1], card, content);
            _items.Add(item);
            return item;
        }

        private void Track<V>(Item item, Func<Settings, V> get, Action<Settings, V> set, Func<V, string> show)
        {
            item.Changed = () => !Equals(get(_draft), get(_before));
            item.Was = () => show(get(_before));
            item.Becomes = () => show(get(_draft));
            item.Undo = () => set(_draft, get(_before));
        }

        private ToggleSwitch Toggle(string key, FontIconData icon, Func<Settings, bool> get, Action<Settings, bool> set, string hint, string more = "")
        {
            var toggle = new ToggleSwitch { OnContent = "", OffContent = "", MinWidth = 0 };
            toggle.Toggled += (_, _) => { if (_syncing) return; set(_draft, toggle.IsOn); ShowCount(); };
            _sync += () => toggle.IsOn = get(_draft);
            Track(Card(key, icon, toggle, hint, more), get, set, v => T(v ? "Settings_On" : "Settings_Off"));
            return toggle;
        }

        private void Choose(string key, FontIconData icon, string[] names, Func<Settings, int> get, Action<Settings, int> set)
        {
            var box = new ComboBox { Width = 260, ItemsSource = names };
            box.SelectionChanged += (_, _) => { if (_syncing || box.SelectedIndex < 0) return; set(_draft, box.SelectedIndex); ShowCount(); };
            _sync += () => box.SelectedIndex = get(_draft);
            Track(Card(key, icon, box), get, set, v => names[v]);
        }

        private void AccentCard()
        {
            var pick = new AccentPick(_draft, ShowCount);
            _sync += pick.Show;
            var item = Card("Settings_Accent", FluentSystemIcons.Color_20_Regular, pick, "Settings_AccentHint");
            AutomationProperties.SetName(pick, T("Settings_Accent"));
            Track(item, s => s.Accent + s.Accent2, (_, _) => { }, v => v);
            item.Undo = () => (_draft.Accent, _draft.Accent2) = (_before.Accent, _before.Accent2);
            item.Sample = s => Skin.Sample(s.Accent, s.Accent2);
        }

        private static TextBlock Small(string text, bool wrap = false)
        {
            var block = new TextBlock { Text = text, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
            block.SetResourceReference(StyleProperty, "Quiet");
            block.FontSize = 12;
            return block;
        }

        // ---- What waits ----

        /// <summary>Every control shows what the draft says.</summary>
        private void Sync()
        {
            _syncing = true;
            _sync?.Invoke();
            _syncing = false;
            ShowCount();
        }

        private void ShowCount()
        {
            var count = _items.Count(i => i.Changed());
            ApplyButton.IsEnabled = count > 0;
            ApplyText.Text = T("Settings_Apply");
            ApplyIcon.Visibility = Visibility.Collapsed;
            CountBubble.Visibility = ChangesButton.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
            CountText.Text = count.ToString();
            var spoken = string.Format(T("Settings_Changes"), count);
            AutomationProperties.SetName(ApplyButton, count > 0 ? T("Settings_Apply") + ", " + spoken : T("Settings_Apply"));
            AutomationProperties.SetName(ChangesButton, spoken);
            ChangesButton.ToolTip = spoken;
        }

        private void Changes_Click(object sender, RoutedEventArgs e)
        {
            ShowChanges();
            _changes.ShowAt(ChangesButton);
        }

        private void ShowChanges()
        {
            var list = new StackPanel();
            foreach (var item in _items.Where(i => i.Changed()))
            {
                var undo = new Button { Width = 32, Height = 32, Padding = new Thickness(0), Content = new FontIcon { Icon = FluentSystemIcons.ArrowUndo_20_Regular, FontSize = 16 }, ToolTip = T("Action_Undo"), VerticalAlignment = VerticalAlignment.Center };
                AutomationProperties.SetName(undo, T("Action_Undo") + ": " + item.Name);
                undo.Click += (_, _) => { item.Undo(); Sync(); if (_items.Any(i => i.Changed())) ShowChanges(); else _changes.Hide(); };
                var values = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
                values.Children.Add(item.Sample is { } was ? new Capsule { Width = 40, Height = 14, Radius = 5, Fill = was(_before) } : Small(item.Was()));
                // A shape and not a letter, so that it turns around in Arabic
                var arrow = new Path { Data = Geometry.Parse("M0,0 L4,4 L0,8"), StrokeThickness = 1.3, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                arrow.SetResourceReference(Shape.StrokeProperty, "TextFillColorSecondaryBrush");
                values.Children.Add(arrow);
                values.Children.Add(item.Sample is { } now ? new Capsule { Width = 40, Height = 14, Radius = 5, Fill = now(_draft) } : new TextBlock { Text = item.Becomes(), FontSize = 12, FontWeight = FontWeights.Bold });
                var texts = new StackPanel { Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
                texts.Children.Add(new TextBlock { Text = item.Name, TextTrimming = TextTrimming.CharacterEllipsis });
                texts.Children.Add(values);
                var row = new DockPanel { Margin = new Thickness(0, 6, 0, 6) };
                DockPanel.SetDock(undo, Dock.Right);
                row.Children.Add(undo);
                row.Children.Add(new FontIcon { Icon = item.Icon, FontSize = 18 });
                row.Children.Add(texts);
                list.Children.Add(row);
            }
            var all = new Button { Content = T("Settings_UndoAll"), HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 10, 0, 0) };
            all.Click += (_, _) => { _changes.Hide(); _before.CopyTo(_draft); Sync(); };
            var content = new StackPanel { Width = 310 };
            content.Children.Add(new ScrollViewer { Content = list, MaxHeight = 340, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            content.Children.Add(all);
            _changes.Content = content;
        }

        private void Apply_Click(object sender, RoutedEventArgs e) => Apply();

        private async void Apply()
        {
            _changes.Hide();
            var old = new Settings();
            App.Settings.CopyTo(old);
            Settings.Commit(_draft, _before, App.Settings);
            bool menu = App.Settings.RightClick, language = App.Settings.Language != old.Language;
            Main.TakeSettings(old);
            string? problem = null;
            // The entries in the menu speak the language of the program
            try { if (menu && (language || !old.RightClick)) App.WriteMenu(_menu); else if (!menu && old.RightClick) _menu.TurnOff(); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is SecurityException) { problem = error.Message; }
            if (!App.Settings.Save()) problem ??= T("Settings_NotSaved");
            App.Settings.CopyTo(_draft);
            App.Settings.CopyTo(_before);
            Fill();
            if (problem != null) { Main.Tell(InfoBarSeverity.Error, T("Done_Error"), problem); return; }

            var mine = ++_applied;
            ApplyText.Text = T("Settings_Applied");
            ApplyIcon.Visibility = Visibility.Visible;
            await Task.Delay(1800);
            if (mine == _applied) ShowCount();
        }

        private async void Restore_Click(object sender, RoutedEventArgs e)
        {
            if (!await Main.Ask(T("Settings_RestoreHint"), T("Settings_RestoreButton"))) return;
            App.Settings.CopyTo(_draft);
            App.Settings.CopyTo(_before);
            _draft.Restore();
            Apply();
        }

        // ---- Backup ----

        private async void Backup_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Title = T("Backup_Title"), Filter = T("Backup_Files") + "|*" + Backup.Type, DefaultExt = Backup.Type, FileName = "Crystal Folders " + DateTime.Now.ToString("yyyy-MM-dd") };
            if (dialog.ShowDialog(Main) == true) await SaveBackup(dialog.FileName);
        }

        public async Task SaveBackup(string file)
        {
            App.Settings.Save();
            try
            {
                var made = await Task.Run(() => Backup.Save(App.DataFolder, file));
                Main.Tell(InfoBarSeverity.Success, T("Backup_Saved"), string.Format(T("Backup_Inside"), made.Looks, made.Symbols, made.Icons));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidDataException) { Main.Tell(InfoBarSeverity.Error, T("Done_Error"), error.Message); }
        }

        private async void TakeBack_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = T("Backup_Restore"), Filter = T("Backup_Files") + "|*" + Backup.Type };
            if (dialog.ShowDialog(Main) == true) await TakeBack(dialog.FileName);
        }

        public async Task TakeBack(string file)
        {
            var main = Main;
            try
            {
                var inside = await Task.Run(() => Backup.Look(file));
                var question = string.Format(T("Backup_From"), inside.When.ToString("yyyy/MM/dd  HH:mm")) + "\n" + string.Format(T("Backup_Inside"), inside.Looks, inside.Symbols, inside.Icons) + "\n\n" + T("Backup_Ask");
                if (!await main.Ask(question, T("Backup_Restore"))) return;
                var settings = await Task.Run(() => Backup.Restore(App.DataFolder, file));
                if (settings != null)
                {
                    var old = new Settings();
                    App.Settings.CopyTo(old);
                    App.Settings.TakeBackup(settings);
                    App.Settings.Save();
                    main.TakeSettings(old);
                }
                main.TakeBackup();
                // Nothing waits any more: all of it is as in the backup
                App.Settings.CopyTo(_draft);
                App.Settings.CopyTo(_before);
                Fill();
                main.Tell(InfoBarSeverity.Success, T("Backup_Restored"));
            }
            catch (InvalidDataException) { main.Tell(InfoBarSeverity.Error, T("Backup_Bad")); }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { main.Tell(InfoBarSeverity.Error, T("Done_Error"), error.Message); }
        }

        private void Files_Click(object sender, RoutedEventArgs e)
        {
            Directory.CreateDirectory(App.DataFolder);
            Process.Start(new ProcessStartInfo(App.DataFolder) { UseShellExecute = true });
        }

        // ---- Tabs and search ----

        private void Tabs_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (Tabs.SelectedIndex < 0) return;
            foreach (var tab in _tabs) tab.Panel.Visibility = tab == Tabs.SelectedItem ? Visibility.Visible : Visibility.Collapsed;
            Scroller.ScrollToTop();
        }

        private void Reveal(Item item)
        {
            Tabs.SelectedItem = item.Tab;
            // After the tab has been shown and gone to its top
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(async () =>
            {
                item.Card.BringIntoView();
                item.Content.Focus();
                for (var i = 0; i < 3; i++)
                {
                    item.Card.SetResourceReference(Border.BackgroundProperty, "BrandSoft");
                    await Task.Delay(350);
                    item.Card.ClearValue(Border.BackgroundProperty);
                    await Task.Delay(180);
                }
            }));
        }
    }
}
