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
