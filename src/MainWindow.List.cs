using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern.Controls;

namespace CrystalFolders
{
    // Some of the folders in the list, whole drives, and pictures from inside the folders
    public partial class MainWindow
    {
        // ---- Some of the list ----

        private List<FolderRow> Marked => FolderList.SelectedItems.Cast<FolderRow>().ToList();
        /// <summary>The folders that are marked, in the order of the list; all of them if none is.</summary>
        private List<FolderRow> Targets() => FolderList.SelectedItems.Count == 0 ? Folders.ToList() : Folders.Where(FolderList.SelectedItems.Contains).ToList();

        private int _from = -1; // the row clicked last, where a range begins

        // The list would mark at the press. The window is moved by the rows too, so a row is marked when the button goes up in its place
        private void Row_Press(object sender, MouseButtonEventArgs e) { if (RowAt(e) != null) e.Handled = true; }

        private void Row_Click(object sender, MouseButtonEventArgs e)
        {
            if (_grip == null || RowAt(e) is not { } row) return;
            var at = FolderList.ItemContainerGenerator.IndexFromContainer(row);
            row.Focus();
            if (Keyboard.Modifiers == ModifierKeys.Shift && _from >= 0 && _from < Folders.Count)
                for (var i = Math.Min(at, _from); i <= Math.Max(at, _from); i++) { if (!FolderList.SelectedItems.Contains(Folders[i])) FolderList.SelectedItems.Add(Folders[i]); }
            else row.IsSelected = !row.IsSelected;
            _from = at;
            e.Handled = true;
        }

        private void Row_RightPress(object sender, MouseButtonEventArgs e) => e.Handled = true; // it opens the menu and marks nothing

        private ListBoxItem? RowAt(MouseButtonEventArgs e)
        {
            for (var at = e.OriginalSource as DependencyObject; at != null && at != FolderList; at = at is Visual ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
            {
                if (at is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.Primitives.ScrollBar) return null;
                if (at is ListBoxItem row) return row;
            }
            return null;
        }

        private void List_Marked(object sender, SelectionChangedEventArgs e) => ShowCount();
        private void Every_Click(object sender, RoutedEventArgs e) { if (FolderList.SelectedItems.Count < Folders.Count) FolderList.SelectAll(); else FolderList.UnselectAll(); ShowCount(); }

        // ---- Looks that are there but do not show ----

        private System.Threading.CancellationTokenSource? _looking;
        private List<string> _broken = new(), _lost = new();

        // Off the window's thread; a newer list or a closed bar ends it
        private async void LookForRepair()
        {
            _looking?.Cancel();
            var mine = _looking = new System.Threading.CancellationTokenSource();
            var roots = Folders.Select(f => f.Path).ToList();
            var deep = SubToggle.IsOn;
            List<string> broken = new(), lost = new(), right = new();
            var ignored = App.Settings.IgnoredFolders();
            if (roots.Count > 0)
                try
                {
                    await Task.Delay(150, mine.Token); // folders are added one by one
                    await Task.Run(() =>
                    {
                        foreach (var folder in FolderScanner.Collect(roots, deep, mine.Token))
                        {
                            mine.Token.ThrowIfCancellationRequested();
                            var state = _engine.StateOf(folder);
                            if (ignored.Contains(folder)) { if (state == LookState.Fine) right.Add(folder); }
                            else if (state == LookState.Repairable) broken.Add(folder); else if (state == LookState.Lost) lost.Add(folder);
                        }
                    });
                }
                catch (OperationCanceledException) { return; }
            if (mine != _looking) return;
            (_broken, _lost) = (broken, lost);
            if (right.Count > 0) Remember(s => s.Ignore(right, false)); // it has a look that shows: another fault later is news
            ShowRepair();
        }

        private void ShowRepair()
        {
            RepairBar.Visibility = _broken.Count + _lost.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            RepairText.Text = _broken.Count > 0 ? string.Format(App.Text("Folders_Broken"), _broken.Count) : string.Format(App.Text("Folders_Lost"), _lost.Count);
            RepairButton.Content = App.Text(_broken.Count > 0 ? "Action_Repair" : "Suggest_Show");
        }

        private async void Repair_Click(object sender, RoutedEventArgs e)
        {
            if (_work != null) return;
            if (_broken.Count == 0) { await ShowLost(); return; }
            var folders = _broken;
            // Those inside the folders of the list are not seen there
            if (folders.Any(b => !Folders.Any(f => f.Path.Equals(b, StringComparison.OrdinalIgnoreCase))) && !await Ask(string.Format(App.Text("Confirm_Repair"), folders.Count), App.Text("Action_Repair"))) return;
            var outcome = await Work(folders.Count, (progress, stop) => _engine.Repair(folders, progress, stop));
            if (outcome != null) ShowOutcome(outcome, "Done_Repaired");
        }

        // Only the folders that are told of now; those without their icon file come after the others
        private void Ignore_Click(object sender, RoutedEventArgs e)
        {
            if (_work != null) return;
            var broken = _broken.Count > 0;
            var folders = broken ? _broken : _lost;
            Remember(s => s.Ignore(folders));
            if (broken) _broken = new(); else _lost = new();
            ShowRepair();
            Notice.Show(InfoBarSeverity.Informational, App.Text("Folders_Ignored"), broken ? App.Text("Folders_IgnoredHint") : "", new KeyValuePair<string, Action>(App.Text("Action_Undo"), () => { Remember(s => s.Ignore(folders, false)); LookForRepair(); }));
        }

        private async Task ShowLost()
        {
            var folders = _lost;
            var list = new StackPanel();
            foreach (var folder in folders.Take(200)) list.Children.Add(new TextBlock { Text = folder, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            var view = new StackPanel();
            view.Children.Add(new TextBlock { Text = App.Text("Folders_LostHint"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
            view.Children.Add(new ScrollViewer { Content = list, MaxHeight = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var answer = await Dialog(string.Format(App.Text("Folders_Lost"), folders.Count), view, App.Text("Folders_LostNew"), App.Text("Dialog_Close"), second: App.Text("Look_Reset"));
            if (answer == ContentDialogResult.Primary)
            {
                // Marked in the list, so that "Apply" is for them
                AddFolders(folders);
                FolderList.UnselectAll();
                foreach (var row in Folders.Where(f => folders.Contains(f.Path, StringComparer.OrdinalIgnoreCase)).ToList()) FolderList.SelectedItems.Add(row);
            }
            else if (answer == ContentDialogResult.Secondary)
            {
                var outcome = await Work(folders.Count, (progress, stop) => _engine.Reset(folders, progress, stop));
                if (outcome != null) ShowOutcome(outcome, "Done_Reset");
            }
        }

        // ---- Drives ----

        private async void Drives_Click(object sender, RoutedEventArgs e)
        {
            var button = (FrameworkElement)sender;
            var drives = await Task.Run(() => Drives.All().Select(d => new FolderRow(d)).ToList());
            var list = new StackPanel { MinWidth = 230 };
            var head = new TextBlock { Text = App.Text("Drives_Title"), Margin = new Thickness(10, 6, 10, 6) };
            head.SetResourceReference(StyleProperty, "Head");
            list.Children.Add(head);
            foreach (var drive in drives)
            {
                var image = new Image { Source = drive.Icon, Width = 28, Height = 28, Margin = new Thickness(0, 0, 12, 0), FlowDirection = FlowDirection.LeftToRight };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                var entry = new Button { Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { image, new TextBlock { Text = drive.Name, VerticalAlignment = VerticalAlignment.Center } } }, Height = 42, Padding = new Thickness(10, 0, 16, 0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
                entry.SetResourceReference(StyleProperty, "PlainButton");
                Skin.SetRadius(entry, 10);
                AutomationProperties.SetName(entry, drive.Name);
                entry.Click += (_, _) => { _row.Hide(); AddFolders(new[] { drive.Path }); };
                list.Children.Add(entry);
            }
            _row.Card.Padding = new Thickness(6);
            _row.Content = list;
            _row.ShowAt(button);
        }

        // ---- Letters ----

        private void Letters_Click(object sender, RoutedEventArgs e)
        {
            var card = new LettersCard(Own == null && Badge == null ? Mark.Words : "");
            card.Chosen += (text, ready) => { SetLook(Look, text, animate: ready); if (ready) _choices.Hide(); };
            _choices.Content = card;
            _choices.ShowAt(LettersButton);
        }

        // ---- A picture from inside each folder ----

        private async void Covers_Click(object sender, RoutedEventArgs e)
        {
            if (_work != null) return;
            if (Folders.Count == 0) { Tell(InfoBarSeverity.Informational, App.Text("Covers_First")); return; }
            var roots = Targets().Select(f => f.Path).ToList();
            var deep = SubToggle.IsOn;
            var folders = await Work(0, (_, stop) => FolderScanner.Collect(roots, deep, stop));
            if (folders == null) return;
            var more = 0;
            var found = await Work(folders.Count, (progress, stop) =>
            {
                var all = new List<Suggestion>();
                var done = 0;
                foreach (var folder in folders)
                {
                    stop.ThrowIfCancellationRequested();
                    if (all.Count == SuggestView.Most) { more = folders.Count - done; break; }
                    if (Covers.Find(folder) is { } cover) all.Add(new Suggestion(folder, System.IO.Path.GetFileName(cover.Key), cover.Value) { HasIcon = Customizer.HasIcon(folder) });
                    progress.Report(++done);
                }
                return all;
            });
            if (found == null) return;
            if (found.Count == 0) { Tell(InfoBarSeverity.Informational, App.Text("Covers_None")); return; }
            var look = Look;
            var finish = Finish;
            var view = new SuggestView(found, _looks, more, finish, look);
            if (await Dialog(App.Text("Covers_Title"), view, App.Text("Suggest_Apply"), App.Text("Dialog_Cancel"), wide: true) != ContentDialogResult.Primary || view.Marked is not { Count: > 0 } marked) return;
            var icons = await Work(marked.Count, (progress, stop) =>
            {
                var all = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
                foreach (var one in marked)
                {
                    stop.ThrowIfCancellationRequested();
                    all[one.Folder] = IconArt.Create(look.Color, "", null, one.Cover, !Pictures.HasClearParts(one.Cover!), finish, look.Second);
                    progress.Report(all.Count);
                }
                return all;
            });
            if (icons == null) return;
            var inside = InsideToggle.IsOn;
            var outcome = await Work(icons.Count, (progress, stop) => _engine.ApplyEach(icons, inside, "", OwnMark + Customizer.NameOf(icons[marked[0].Folder]), progress, stop));
            if (outcome != null) ShowOutcome(outcome, "Done_Applied");
        }

        // ---- Words of the user for the suggestions ----

        public async void ShowRules()
        {
            byte[] icon;
            try { icon = NewIcon(); }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); return; }
            var view = new RulesView(_looks, Pictures.FromIcon(icon, 96));
            view.Added += words => SaveLook(FreeName(NameRules.Phrases(words).FirstOrDefault() ?? words), words);
            await Dialog(App.Text("Rules_Title"), view, null, App.Text("Dialog_Close"), wide: true);
            try { view.Commit(); }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); }
            ShowSuggest();
        }

        // Another look of this name must not be replaced
        private string FreeName(string name)
        {
            var taken = _looks.List().Select(l => l.Name).ToList();
            var free = name.Length > 36 ? name.Substring(0, 36) : name;
            for (var n = 2; taken.Contains(free, StringComparer.CurrentCultureIgnoreCase); n++) free = (name.Length > 36 ? name.Substring(0, 36) : name) + " " + n;
            return free;
        }
    }
}
