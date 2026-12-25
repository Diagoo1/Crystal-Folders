using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows;
using System.Windows.Media.Imaging;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    // Looks with a name, the fine points of a look, and looks suggested by the names of folders
    public partial class MainWindow
    {
        private readonly LookStore _looks = new(App.DataFolder);
        public Finish Finish { get; private set; } = Finish.Plain;

        // ---- Size, place, colour and mark ----

        private void Adjust_Click(object sender, RoutedEventArgs e)
        {
            var pick = new FinishPick(Finish, Look.Middle, stampOnly: Badge != null && Cover, inked: Badge == null || _sign is { Plain: true });
            pick.Changed += finish => SetFinish(finish);
            _choices.Content = pick;
            _choices.ShowAt(AdjustButton);
        }

        private void SetFinish(Finish finish)
        {
            Finish = finish;
            var s = App.Settings;
            (s.MarkSize, s.MarkPlace, s.MarkInk, s.Stamp, s.Form) = (finish.Size, finish.Place, finish.Ink, finish.Stamp?.Key ?? "", finish.Form.ToString());
            if (_sign is { Plain: true }) Badge = _sign.On(finish.InkOn(Look.Middle));
            ShowChoice();
            ShowNewLook(animate: false);
        }

        // ---- The shape of the folder ----

        private void Form_Click(object sender, RoutedEventArgs e)
        {
            var pick = new FormPick(Finish.Form, form => new FolderArt
            {
                Color = Look.Color, Second = Look.Second, Glyph = Mark.Glyph, GlyphFont = Mark.Font, Cover = Cover, Finish = Finish.With(form),
                Badge = _sign is { Plain: true } ? _sign.On(Finish.With(form).InkOn(Look.Middle)) : Badge,
            });
            pick.Chosen += form => { _choices.Hide(); SetFinish(Finish.With(form)); ShowNewLook(); };
            _choices.Content = pick;
            _choices.ShowAt(FormButton);
        }

        // ---- What can be done with one folder of the list ----

        private readonly Pop _row = new();

        private void Row_Menu(object sender, RoutedEventArgs e)
        {
            var button = (FrameworkElement)sender;
            ShowRowMenu((FolderRow)button.DataContext, () => _row.ShowAt(button));
        }

        private void ShowRowMenu(FolderRow folder, Action show)
        {
            var has = Customizer.HasIcon(folder.Path);
            var list = new System.Windows.Controls.StackPanel { MinWidth = 210 };
            void Entry(string key, iNKORE.UI.WPF.Modern.Common.IconKeys.FontIconData icon, bool can, Action act, int count = 0)
            {
                var text = string.Format(App.Text(key), count);
                var sign = new FontIcon { Icon = icon, FontSize = 17, Margin = new Thickness(0, 0, 12, 0) };
                var line = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Children = { sign, new System.Windows.Controls.TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } } };
                var entry = new System.Windows.Controls.Button { Content = line, Height = 36, Padding = new Thickness(12, 0, 16, 0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left, IsEnabled = can };
                entry.SetResourceReference(StyleProperty, "PlainButton");
                Skin.SetRadius(entry, 10);
                System.Windows.Automation.AutomationProperties.SetName(entry, text);
                entry.Click += (_, _) => { _row.Hide(); act(); };
                list.Children.Add(entry);
            }
            var drive = Drives.Is(folder.Path);
            Entry(drive ? "Drives_Open" : "Folders_Open", iNKORE.UI.WPF.Modern.Common.IconKeys.FluentSystemIcons.FolderOpen_20_Regular, true, () => OpenFolder(folder.Path));
            Entry("Folders_TakeLook", iNKORE.UI.WPF.Modern.Common.IconKeys.FluentSystemIcons.Eyedropper_20_Regular, has, () => TakeLook(folder));
            Entry(drive ? "Drives_Name" : "Folders_Note", iNKORE.UI.WPF.Modern.Common.IconKeys.FluentSystemIcons.Note_20_Regular, true, () => WriteNote(folder));
            if (_engine.StateOf(folder.Path) == LookState.Repairable) Entry("Folders_RepairLook", iNKORE.UI.WPF.Modern.Common.IconKeys.FluentSystemIcons.Wrench_20_Regular, true, async () =>
            {
                if (_work != null) return;
                var one = new[] { folder.Path };
                if (await Work(1, (progress, stop) => _engine.Repair(one, progress, stop)) is { } outcome) ShowOutcome(outcome, "Done_Repaired");
            });
            // For all that are marked, if this one is among them; each keeps its own
            var marked = Marked;
            var pins = (marked.Contains(folder) ? marked.Select(f => f.Path) : new[] { folder.Path }).Where(_engine.CanPin).ToList();
            if (pins.Count > 0) Entry(marked.Contains(folder) && marked.Count > 1 ? "Folders_PinMarked" : "Folders_Pin", iNKORE.UI.WPF.Modern.Common.IconKeys.FluentSystemIcons.Pin_20_Regular, true, async () =>
            {
                if (_work != null) return;
                var symbol = "Document";
                try { if (FolderIcon.Read(pins[0]) is { } icon) symbol = OwnMark + Customizer.NameOf(icon); }
                catch (Exception error) when (Pictures.Unreadable(error)) { } // the outcome tells it
                if (await Work(pins.Count, (progress, stop) => _engine.Pin(pins, symbol, progress, stop)) is { } outcome) ShowOutcome(outcome, "Done_Pinned");
            }, pins.Count);
            Entry("Look_Reset", iNKORE.UI.WPF.Modern.Common.IconKeys.FluentSystemIcons.ArrowReset_20_Regular, has, async () =>
            {
                if (_work != null) return;
                var one = new[] { folder.Path };
                if (await Work(1, (progress, stop) => _engine.Reset(one, progress, stop)) is { } outcome) ShowOutcome(outcome, "Done_Reset");
            });
            Entry("Folders_Remove", iNKORE.UI.WPF.Modern.Common.IconKeys.FluentSystemIcons.Dismiss_20_Regular, true, () => Folders.Remove(folder));
            _row.Card.Padding = new Thickness(6);
            _row.Content = list;
            show();
        }

        private void Row_RightClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (_work != null || e.OriginalSource is not DependencyObject at || System.Windows.Controls.ItemsControl.ContainerFromElement(FolderList, at) is not System.Windows.Controls.ListBoxItem { DataContext: FolderRow folder } row) return;
            e.Handled = true;
            ShowRowMenu(folder, () => _row.ShowAtMouse(row, e.GetPosition(row)));
        }

        private async void WriteNote(FolderRow folder)
        {
            var old = Customizer.NoteOf(folder.Path);
            var drive = Drives.Is(folder.Path);
            var box = new System.Windows.Controls.TextBox { Text = old, MaxLength = drive ? Customizer.LongestName : Customizer.LongestNote, TextWrapping = TextWrapping.Wrap, MinHeight = drive ? 38 : 76, MaxHeight = 140, VerticalContentAlignment = VerticalAlignment.Top, Padding = new Thickness(12, 9, 12, 9) };
            System.Windows.Automation.AutomationProperties.SetName(box, App.Text(drive ? "Drives_Name" : "Folders_Note"));
            var hint = new System.Windows.Controls.TextBlock { Text = App.Text(drive ? "Drives_NameHint" : "Folders_NoteHint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 2, 10) };
            hint.SetResourceReference(StyleProperty, "Quiet");
            box.Loaded += (_, _) => { box.Focus(); box.CaretIndex = box.Text.Length; };
            var view = new System.Windows.Controls.StackPanel { Width = 400, Children = { hint, box } };
            if (await Dialog(folder.Name, view, App.Text("Folders_NoteSave"), App.Text("Dialog_Cancel")) != iNKORE.UI.WPF.Modern.Controls.ContentDialogResult.Primary || box.Text.Trim() == old || _work != null) return;
            var text = box.Text; // the work runs on another thread
            if (await Work(1, (_, _) => _engine.Note(folder.Path, text)) is { } outcome) ShowOutcome(outcome, outcome.Changed > 0 && box.Text.Trim() == "" ? (drive ? "Done_NameGone" : "Done_NoteGone") : drive ? "Done_Name" : "Done_Note");
        }

        private void OpenFolder(string path)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
            catch (Exception error) when (error is System.ComponentModel.Win32Exception || error is IOException) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
        }

        /// <summary>The icon of this folder for the others.</summary>
        private void TakeLook(FolderRow folder)
        {
            try
            {
                if (FolderIcon.Read(folder.Path) is { } icon) UseIcon(new OwnIcon(folder.Name, Pictures.FromIcon(icon, 256), () => icon));
                else Tell(InfoBarSeverity.Warning, App.Text("Folders_NoLook"));
            }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Folders_NoLook"), error.Message); }
        }

        /// <summary>After a backup was taken back: the look and all lists as they are now.</summary>
        public void TakeBackup()
        {
            var s = App.Settings;
            var symbol = s.Symbol;
            Finish = Looks.ReadFinish(s.MarkSize, s.MarkPlace, s.MarkInk, s.Stamp, s.Form);
            Cover = false;
            SetLook(Looks.FindColor(s.Color) ?? Look, Looks.FindSymbol(symbol) ?? Mark);
            RestoreSign(symbol);
            LibraryPage.FillTexts();
            App.KeepMenuRight(true);
            ShowSuggest();
        }

        // ---- Keys ----

        private int _dialogs;

        private void Keys(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (_dialogs > 0 || _work != null || System.Windows.Input.Keyboard.Modifiers != System.Windows.Input.ModifierKeys.Control || System.Windows.Input.Keyboard.FocusedElement is System.Windows.Controls.Primitives.TextBoxBase) return;
            if (e.Key == System.Windows.Input.Key.V)
            {
                try { if (Clipboard.ContainsFileDropList()) Open(Clipboard.GetFileDropList().Cast<string>().ToList()); }
                catch (System.Runtime.InteropServices.ExternalException) { } // another program holds the clipboard
            }
            else if (e.Key == System.Windows.Input.Key.Z && (FoldersPage.IsVisible || HistoryPage.IsVisible) && _engine.Journal.List().FirstOrDefault(o => !o.Undone) is { } last) _ = Undo(last);
            else if (e.Key == System.Windows.Input.Key.Enter && FoldersPage.IsVisible && ApplyButton.IsEnabled) Apply_Click(this, e);
            else return;
            e.Handled = true;
        }

        // ---- Looks with a name ----

        private void Looks_Click(object sender, RoutedEventArgs e) => ShowLooks();

        private void ShowLooks()
        {
            var view = new LooksView(_looks, MenuIsOn());
            view.Chosen += look => { _choices.Hide(); UseLook(look); };
            view.Saved += name => { _choices.Hide(); SaveLook(name); };
            view.Deleted += DeleteLook;
            view.RulesAsked += () => { _choices.Hide(); ShowRules(); };
            view.MenuAsked += () => { _choices.Hide(); TurnMenuOn(); };
            _choices.Content = view;
            _choices.ShowAt(LooksButton);
        }

        private void SaveLook(string name, string words = "")
        {
            try
            {
                var picture = Own == null && _sign == null ? Badge as BitmapSource : null;
                byte[]? png = null;
                if (picture != null)
                {
                    var encoder = new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } };
                    using var stream = new MemoryStream();
                    encoder.Save(stream);
                    png = stream.ToArray();
                }
                _looks.Save(new SavedLook
                {
                    Name = name, Words = words, Color = Look.Key, Symbol = App.Settings.Symbol, Size = Finish.Size, Place = Finish.Place, Ink = Finish.Ink, Stamp = Finish.Stamp?.Key ?? "", Form = Finish.Form.ToString(), Cover = Cover, Ready = Own != null,
                }, NewIcon(), png);
                App.KeepMenuRight(true);
                ShowSuggest();
                Tell(InfoBarSeverity.Success, string.Format(App.Text("Looks_Saved"), name));
            }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
        }

        private void UseLook(SavedLook look)
        {
            try
            {
                var color = Looks.FindColor(look.Color) ?? Look;
                var sign = look.Symbol.StartsWith(SignMark, StringComparison.Ordinal) ? _signs.Find(look.Symbol.Substring(SignMark.Length)) : null;
                var symbol = Looks.FindSymbol(look.Symbol);
                if (look.Ready || (!look.Picture && sign == null && symbol == null)) // a symbol of the user that is gone: the finished icon is still there
                {
                    var file = _looks.IconOf(look.Id);
                    var icon = File.ReadAllBytes(file);
                    UseIcon(new OwnIcon(look.Name, Pictures.FromIcon(icon, 256), () => icon));
                    return;
                }
                SetFinish(Looks.ReadFinish(look.Size, look.Place, look.Ink, look.Stamp, look.Form));
                if (look.Picture) { Cover = look.Cover; SetLook(color, Mark, Pictures.Load(_looks.PictureOf(look.Id))); }
                else if (sign != null) { SetLook(color, Mark); UseSign(new Sign(sign)); }
                else SetLook(color, symbol!);
            }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
        }

        private void DeleteLook(SavedLook look)
        {
            try
            {
                var icon = File.ReadAllBytes(_looks.IconOf(look.Id));
                var picture = look.Picture ? File.ReadAllBytes(_looks.PictureOf(look.Id)) : null;
                _looks.Delete(look.Id);
                App.KeepMenuRight(true);
                ShowSuggest();
                Notice.Show(InfoBarSeverity.Success, string.Format(App.Text("Looks_Deleted"), look.Name), "", new KeyValuePair<string, Action>(App.Text("Action_Undo"), () =>
                {
                    try { _looks.Save(look, icon, picture); App.KeepMenuRight(true); ShowSuggest(); }
                    catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
                }));
            }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
        }

        private static bool MenuIsOn()
        {
            try { return new ExplorerMenu().IsOn; } catch (Exception e) when (e is SecurityException || e is IOException || e is UnauthorizedAccessException) { return false; }
        }

        private void TurnMenuOn()
        {
            try
            {
                App.WriteMenu(new ExplorerMenu());
                Remember(s => s.RightClick = true);
                Tell(InfoBarSeverity.Success, App.Text("Looks_MenuOn"), Environment.OSVersion.Version.Build >= 22000 ? App.Text("Settings_MenuPlace") : "");
            }
            catch (Exception error) when (error is SecurityException || error is IOException || error is UnauthorizedAccessException) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
        }

        // ---- By the names of the folders ----

        private void ShowSuggest()
        {
            var looks = _looks.List();
            var any = App.Settings.SuggestLooks && Folders.Count > 0 && (SubToggle.IsOn || Targets().Any(f => Suggestion.For(f.Path, looks) != null && !Customizer.HasIcon(f.Path)));
            SuggestBar.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        }

        private async void Suggest_Click(object sender, RoutedEventArgs e)
        {
            if (_work != null) return;
            var folders = Targets().Select(f => f.Path).ToList();
            if (SubToggle.IsOn)
            {
                var roots = folders;
                var found = await Work(0, (_, stop) => FolderScanner.Collect(roots, true, stop));
                if (found == null) return;
                folders = found;
            }
            var looks = _looks.List();
            var all = folders.Select(f => Suggestion.For(f, looks)).OfType<Suggestion>().ToList();
            if (all.Count == 0) { Tell(InfoBarSeverity.Success, App.Text("Suggest_None")); return; }
            var shown = all.Take(SuggestView.Most).ToList();
            foreach (var suggestion in shown) suggestion.HasIcon = Customizer.HasIcon(suggestion.Folder);
            var finish = Finish.Plain.With(Finish.Form); // in the shape that is chosen
            var view = new SuggestView(shown, _looks, all.Count - shown.Count, finish);
            if (await Dialog(App.Text("Suggest_Title"), view, App.Text("Suggest_Apply"), App.Text("Dialog_Cancel"), wide: true) != ContentDialogResult.Primary) return;
            var marked = view.Marked;
            if (marked.Count == 0) return;

            // Each icon is made once
            var icons = new Dictionary<string, byte[]>();
            try { foreach (var s in marked) if (!icons.ContainsKey(s.Key)) icons[s.Key] = s.Look != null ? File.ReadAllBytes(_looks.IconOf(s.Look.Id)) : IconArt.Create(s.Color!.Color, s.Symbol!.Glyph, s.Symbol.Font, finish: finish); }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); return; }
            var each = marked.ToDictionary(s => s.Folder, s => icons[s.Key], StringComparer.OrdinalIgnoreCase);
            var first = marked[0];
            string color = first.Look != null || !finish.IsPlain ? "" : first.Color!.Key, symbol = first.Look != null || !finish.IsPlain ? OwnMark + Customizer.NameOf(icons[first.Key]) : first.Symbol!.Key;
            var inside = InsideToggle.IsOn;
            var outcome = await Work(each.Count, (progress, stop) => _engine.ApplyEach(each, inside, color, symbol, progress, stop));
            if (outcome != null) ShowOutcome(outcome, "Done_Applied");
        }
    }
}
