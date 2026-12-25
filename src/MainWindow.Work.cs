using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern.Controls;
using MessageBox = System.Windows.MessageBox;

namespace CrystalFolders
{
    /// <summary>A step in the history, as the page shows it.</summary>
    public class HistoryRow
    {
        public HistoryRow(Operation operation, Choice? look, Choice? mark)
        {
            Operation = operation;
            Color = look?.Color ?? Color.FromRgb(0xFF, 0xC8, 0x3D);
            Second = look?.Second;
            Glyph = mark?.Glyph ?? "";
            Font = mark?.Font;
        }
        public Operation Operation { get; }
        /// <summary>The icon, if it was one of the user.</summary>
        public ImageSource? Picture { get; set; }
        public Color Color { get; }
        public Color? Second { get; }
        public string Glyph { get; }
        public FontFamily? Font { get; }
        public string Title => App.Text(Operation.Kind == OperationKind.Apply ? "History_Applied" : Operation.Kind == OperationKind.Note ? "History_Noted" : Operation.Kind == OperationKind.Name ? "History_Named" : Operation.Kind == OperationKind.Repair ? "History_Repaired" : Operation.Kind == OperationKind.Pin ? "History_Pinned" : "History_Reset");
        public string Details => string.Format(App.Text("History_Details"), Operation.When.ToString("yyyy/MM/dd  HH:mm"), Operation.Count);
        public string Folder => Operation.FirstFolder;
        public double Strength => Operation.Undone ? 0.55 : 1;
        public Visibility CanUndo => Operation.Undone ? Visibility.Collapsed : Visibility.Visible;
        public Visibility IsUndone => Operation.Undone ? Visibility.Visible : Visibility.Collapsed;
    }

    // Everything that changes folders: off the window's thread, with progress and a way to stop
    public partial class MainWindow
    {
        private readonly Customizer _engine = new Customizer(App.DataFolder);
        internal const string OwnMark = "icon:"; // in the history, before the name of the stored icon
        private CancellationTokenSource? _work;
        private bool _closeAfterWork;

        private async void Apply_Click(object sender, RoutedEventArgs e)
        {
            byte[] icon;
            try { icon = NewIcon(); }
            catch (Exception error) when (Pictures.Unreadable(error)) { Tell(InfoBarSeverity.Error, App.Text("Done_Error"), error.Message); return; }
            var inside = InsideToggle.IsOn;
            var drawn = Own == null && Badge == null && Finish.IsPlain;
            string color = drawn ? Look.Key : "", symbol = drawn ? Mark.Key : OwnMark + Customizer.NameOf(icon);
            await Change((folders, progress, stop) => _engine.Apply(folders, icon, inside, color, symbol, progress, stop), "Confirm_Apply", "Done_Applied");
        }

        private async void Reset_Click(object sender, RoutedEventArgs e) =>
            await Change((folders, progress, stop) => _engine.Reset(folders, progress, stop), "Confirm_Reset", "Done_Reset");

        private async Task Change(Func<List<string>, IProgress<int>, CancellationToken, Outcome> act, string question, string done)
        {
            if (_work != null) return;
            var rows = Targets();
            var roots = rows.Select(f => f.Path).ToList();
            var folders = roots;
            if (SubToggle.IsOn)
            {
                var found = await Work(0, (_, stop) => FolderScanner.Collect(roots, true, stop));
                if (found == null) return;
                folders = found;
                if (folders.Count > roots.Count && !await Ask(string.Format(App.Text(question), folders.Count))) return;
            }
            var outcome = await Work(folders.Count, (progress, stop) => act(folders, progress, stop));
            if (outcome == null) return;
            ShowOutcome(outcome, done);
            if (App.Settings.ClearAfter && outcome.Failures.Count == 0 && !outcome.Stopped) foreach (var row in rows) Folders.Remove(row);
        }

        private async Task Undo(Operation operation)
        {
            if (_work != null) return;
            var outcome = await Work(operation.Count, (progress, stop) => _engine.Undo(operation, progress, stop));
            if (outcome != null) ShowOutcome(outcome, "Done_Undone", canUndo: false);
        }

        private async Task<T?> Work<T>(int total, Func<IProgress<int>, CancellationToken, T> act) where T : class
        {
            _work = new CancellationTokenSource();
            var stop = _work.Token;
            Notice.Hide();
            void Step(int n)
            {
                WorkBar.IsIndeterminate = total == 0;
                WorkBar.Maximum = Math.Max(total, 1);
                WorkBar.Value = n;
                WorkText.Text = total == 0 ? App.Text("Work_Counting") : string.Format(App.Text("Work_Progress"), n, total);
            }
            Step(0);
            ShowWork(true);
            var progress = new Progress<int>(Step); // made here, so that it reports on the thread of the window
            try { return await Task.Run(() => act(progress, stop)); }
            catch (OperationCanceledException) { return null; }
            catch (Exception e)
            {
                Tell(InfoBarSeverity.Error, App.Text("Done_Error"), e.Message);
                return null;
            }
            finally
            {
                _work.Dispose();
                _work = null;
                ShowWork(false);
                foreach (var folder in Folders) folder.Refresh();
                ShowSuggest();
                LookForRepair();
                LoadHistory();
                if (_closeAfterWork) Close();
            }
        }

        private void ShowWork(bool on)
        {
            WorkPanel.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            ButtonsPanel.Visibility = on ? Visibility.Hidden : Visibility.Visible;
            FoldersSide.IsEnabled = LookScroll.IsEnabled = HistoryList.IsEnabled = !on;
        }

        private void Stop_Click(object sender, RoutedEventArgs e) => _work?.Cancel();

        // Closing in the middle finishes the folder at hand first
        protected override void OnClosing(CancelEventArgs e)
        {
            if (_work != null) { _closeAfterWork = true; _work.Cancel(); e.Cancel = true; }
            else
            {
                var size = RestoreBounds;
                if (!size.IsEmpty) { App.Settings.Width = Math.Round(size.Width); App.Settings.Height = Math.Round(size.Height); }
                App.Settings.Maximized = WindowState == WindowState.Maximized;
                App.Settings.Save();
            }
            base.OnClosing(e);
        }

        // ---- What happened ----

        private void ShowOutcome(Outcome outcome, string done, bool canUndo = true)
        {
            var text = new List<string>();
            if (outcome.AlreadyRight > 0) text.Add(string.Format(App.Text("Done_Same"), outcome.AlreadyRight));
            if (outcome.Failures.Count > 0) text.Add(string.Format(App.Text("Done_Failed"), outcome.Failures.Count));
            if (outcome.Stopped) text.Add(App.Text("Done_Stopped"));
            var buttons = new List<KeyValuePair<string, Action>>();
            if (canUndo && outcome.Operation is { } operation) buttons.Add(new(App.Text("Action_Undo"), async () => await Undo(operation)));
            if (outcome.Failures.Count > 0) buttons.Add(new(App.Text("Action_Why"), () => Why(outcome.Failures)));
            Notice.Show(outcome.Failures.Count > 0 || outcome.Stopped ? InfoBarSeverity.Warning : InfoBarSeverity.Success, string.Format(App.Text(done), outcome.Changed), string.Join(" ", text), buttons.ToArray());
        }

        /// <summary>For all pages.</summary>
        public void Tell(InfoBarSeverity severity, string title, string message = "") => Notice.Show(severity, title, message);

        private async void UndoRow_Click(object sender, RoutedEventArgs e) => await Undo(((HistoryRow)((FrameworkElement)sender).DataContext).Operation);

        private async void Why(List<Failure> failures)
        {
            var list = new StackPanel();
            foreach (var failure in failures.Take(200))
            {
                list.Children.Add(new TextBlock { Text = failure.Path, FlowDirection = FlowDirection.LeftToRight, HorizontalAlignment = HorizontalAlignment.Left, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold });
                list.Children.Add(new TextBlock { Text = App.Text("Problem_" + failure.Problem), ToolTip = failure.Details, TextWrapping = TextWrapping.Wrap, Opacity = 0.75, Margin = new Thickness(0, 0, 0, 10) });
            }
            await Dialog(App.Text("Why_Title"), new ScrollViewer { Content = list, MaxHeight = 320, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, null, App.Text("Dialog_Close"));
        }

        public async Task<bool> Ask(string question, string? yes = null) =>
            await Dialog(App.Text("Confirm_Title"), new TextBlock { Text = question, TextWrapping = TextWrapping.Wrap }, yes ?? App.Text("Dialog_Yes"), App.Text("Dialog_Cancel")) == ContentDialogResult.Primary;

        public async Task<ContentDialogResult> Dialog(string title, object content, string? yes, string close, bool wide = false, Action<Action>? opened = null, string second = "")
        {
            var dialog = new ContentDialog
            {
                Owner = this, Title = title, Content = content, PrimaryButtonText = yes ?? "", SecondaryButtonText = second, CloseButtonText = close, FlowDirection = FlowDirection, FontFamily = FontFamily,
                DefaultButton = yes == null ? ContentDialogButton.Close : ContentDialogButton.Primary,
            };
            if (yes != null) dialog.CloseButtonStyle = dialog.SecondaryButtonStyle = (Style)FindResource(typeof(Button)); // the same shape as the other
            if (wide) dialog.Resources["ContentDialogMaxWidth"] = 900.0;
            opened?.Invoke(dialog.Hide);
            _dialogs++;
            try { return await dialog.ShowAsync(); }
            finally { _dialogs--; }
        }

        // ---- History ----

        private ImageSource? StoredPicture(string symbol)
        {
            if (!symbol.StartsWith(OwnMark, StringComparison.Ordinal)) return null;
            try { return Pictures.FromIcon(File.ReadAllBytes(_engine.StoredIcon(Path.GetFileName(symbol.Substring(OwnMark.Length)))), 96); }
            catch (Exception e) when (Pictures.Unreadable(e)) { return null; }
        }

        private void LoadHistory()
        {
            var rows = _engine.Journal.List().Select(o => new HistoryRow(o, Looks.FindColor(o.Color), Looks.FindSymbol(o.Symbol)) { Picture = StoredPicture(o.Symbol) }).ToList();
            HistoryList.ItemsSource = rows;
            HistoryEmpty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
