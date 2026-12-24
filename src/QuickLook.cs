using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using CrystalFolders.Engine;

namespace CrystalFolders
{
    /// <summary>A look from the right-click menu: put on the folders without any window. Only a problem is told.</summary>
    internal class QuickLook
    {
        public const string Reset = "reset";
        private readonly string _look;
        private readonly List<string> _folders = new();
        private readonly DispatcherTimer _wait = new() { Interval = TimeSpan.FromMilliseconds(450) };
        private bool _busy;

        public QuickLook(string look, IEnumerable<string> folders)
        {
            _look = look;
            _wait.Tick += (_, _) => Go();
            Add(folders);
        }

        // Windows starts the program once for every selected folder; they are done together, as one step of the history
        public void Add(IEnumerable<string> folders)
        {
            _folders.AddRange(folders.Where(Directory.Exists));
            _wait.Stop();
            _wait.Start();
        }

        private async void Go()
        {
            _wait.Stop();
            if (_busy) return;
            _busy = true;
            while (_folders.Count > 0)
            {
                var folders = _folders.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                _folders.Clear();
                try
                {
                    var engine = new Customizer(App.DataFolder);
                    var inside = App.Settings.IconInside;
                    var outcome = await Task.Run(() =>
                    {
                        if (_look == Reset) return engine.Reset(folders);
                        var icon = File.ReadAllBytes(new LookStore(App.DataFolder).IconOf(_look));
                        return engine.Apply(folders, icon, inside, "", MainWindow.OwnMark + Customizer.NameOf(icon));
                    });
                    if (outcome.Failures.Count > 0)
                        Tell(string.Format(App.Text("Done_Failed"), outcome.Failures.Count), string.Join("\n\n", outcome.Failures.Take(5).Select(f => f.Path + "\n" + App.Text("Problem_" + f.Problem))));
                }
                catch (Exception e) when (e is IOException || e is ArgumentException) { Tell(App.Text("Done_Error"), App.Text("Looks_Gone")); } // deleted, or the menu is of another place
                catch (UnauthorizedAccessException e) { Tell(App.Text("Done_Error"), e.Message); }
            }
            Application.Current.Shutdown();
        }

        private static void Tell(string title, string text) => MessageBox.Show(title + "\n\n" + text, "Crystal Folders", MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK,
            App.Language == "ar" ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : MessageBoxOptions.None);
    }
}
