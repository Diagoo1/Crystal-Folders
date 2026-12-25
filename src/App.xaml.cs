using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using CrystalFolders.Engine;
using iNKORE.UI.WPF.Modern;

namespace CrystalFolders
{
    public partial class App : Application
    {
        /// <summary>Icons, history and settings. --data gives another place, for tests.</summary>
        public static string DataFolder { get; private set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Crystal Folders");
        private static readonly string _usual = DataFolder;
        public static Settings Settings { get; private set; } = new Settings();

        // Only a test build has another address; a setting would let other programs feed us their files
        private static readonly string TestFeed = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "UpdateFeed")?.Value ?? "";
        public const string Project = "https://github.com/Diagoo1/Crystal-Folders";
        public static Updater Updater { get; } = new Updater(TestFeed != "" ? TestFeed : "https://api.github.com/repos/Diagoo1/Crystal-Folders/releases/latest", TestFeed != "" ? "http://localhost" : "https://github.com/Diagoo1/",
            Assembly.GetExecutingAssembly().Location, Assembly.GetExecutingAssembly().GetName().Version);
        private OneWindow? _one;
        private KeyValuePair<string, string>? _next;

        public class LanguageName
        {
            public LanguageName(string code, string name) { Code = code; Name = name; }
            public string Code { get; }
            public string Name { get; }
        }
        public static readonly List<LanguageName> Languages = new() { new("en", "English"), new("ar", "العربية"), new("es", "Español"), new("fr", "Français"), new("ru", "Русский") };

        /// <summary>The language on the screen, also when it follows Windows.</summary>
        public static string Language { get; private set; } = "en";
        public static string Text(string key) => Current.TryFindResource(key) as string ?? key;
        public static string Version => (Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "").Split('+')[0];

        // Folders, pictures and icons given on the command line are opened. --lang and --theme choose the look.
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            string Option(string name) => e.Args.SkipWhile(a => a != name).Skip(1).FirstOrDefault() ?? "";

            var data = Option("--data");
            if (data != "") DataFolder = Path.GetFullPath(data);
            var options = new[] { "--data", "--lang", "--theme", "--look" };
            var look = Option("--look"); // from the right-click menu: without a window
            var paths = e.Args.Where((a, i) => !options.Contains(a) && (i == 0 || !options.Contains(e.Args[i - 1]))).Select(WholeDrive).Where(a => Directory.Exists(a) || File.Exists(a)).Select(Path.GetFullPath).ToArray();

            var one = _one = new OneWindow(look == "" ? DataFolder : DataFolder + "|" + look);
            if (one.GiveToOther(paths)) { Shutdown(); return; }
            // From now on, as the others do not wait for long. What they send waits until the window is there.
            MainWindow? window = null;
            QuickLook? quick = null;
            var early = new List<string>();
            one.Listen(more => Dispatcher.BeginInvoke(new Action(() => { if (quick != null) quick.Add(more); else if (window is { IsLoaded: true }) window.OpenFromOutside(more); else early.AddRange(more); })));

            // An unexpected error is told and written down; the program stays open
            var telling = false;
            DispatcherUnhandledException += (_, error) =>
            {
                error.Handled = true;
                try
                {
                    Directory.CreateDirectory(DataFolder);
                    File.AppendAllText(Path.Combine(DataFolder, "errors.log"), $"{DateTime.Now:s}  {error.Exception}\r\n\r\n");
                }
                catch (Exception e2) when (e2 is IOException || e2 is UnauthorizedAccessException) { }
                if (telling) return; // one message at a time
                telling = true;
                MessageBox.Show(error.Exception.Message, Text("Done_Error"), MessageBoxButton.OK, MessageBoxImage.Error);
                telling = false;
                if (MainWindow is not { IsLoaded: true }) Shutdown(1);
            };

            Settings = Settings.Load(DataFolder);
            Lettering.Font = (System.Windows.Media.FontFamily)Resources["AppFont"];
            SetTheme(Option("--theme") is { Length: > 0 } theme ? theme : Settings.Theme);
            SetLanguage(Option("--lang") is { Length: > 0 } language ? language : Settings.Language);
            if (look != "")
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown;
                quick = new QuickLook(look, paths.Concat(early));
                return;
            }
            Skin.Apply(Settings.Accent, Settings.Accent2);
            ThemeManager.Current.ActualApplicationThemeChanged += (_, _) => Skin.Show();
            KeepMenuRight();

            window = new MainWindow();
            window.Show();
            window.Open(paths.Concat(early).ToList());
            Updater.Changed += window.ShowUpdate;
            LookForUpdate();
        }

        // Windows gives "D:\" with a sign behind it that ends a text in quotes as well: D:" arrives
        private static string WholeDrive(string path) => path.Length == 3 && path[1] == ':' && path[2] == '"' ? path.Substring(0, 2) + "\\" : path;

        // Once every half day is enough if there was nothing
        private static async void LookForUpdate()
        {
            await Updater.DeleteOld();
            if (!Settings.AutoUpdate || (DateTime.TryParse(Settings.LastCheck, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var last) && Math.Abs((DateTime.UtcNow - last).TotalHours) < 12)) return;
            await Task.Delay(3000);
            await Updater.Check();
            if (Updater.State != UpdateState.UpToDate) return;
            Settings.LastCheck = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            Settings.Save();
        }

        /// <summary>Closes the program and starts the new one.</summary>
        /// <param name="to">Another place for it; only if it is not installed.</param>
        public bool Update(string? to = null)
        {
            _next = Updater.Install(to);
            if (_next != null) MainWindow?.Close();
            return _next != null;
        }

        protected override void OnExit(ExitEventArgs e)
        {
            base.OnExit(e);
            if (_next is not { } next) return;
            _one?.Release();
            var args = Environment.GetCommandLineArgs();
            var data = Array.IndexOf(args, "--data");
            try { Process.Start(new ProcessStartInfo(next.Key, next.Value + (data > 0 && !Updater.IsInstalled ? $" --data \"{DataFolder}\"" : "")) { UseShellExecute = true }); }
            catch (System.ComponentModel.Win32Exception) { } // the user said no; it is offered again next time
        }

        private static bool _likeWindows;
        private const string ThemeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        /// <param name="theme">"dark", "light", or empty: as Windows is, also when it changes later.</param>
        public static void SetTheme(string theme)
        {
            _likeWindows = theme != "dark" && theme != "light";
            var dark = _likeWindows ? WindowsIsDark() : theme == "dark";
            ThemeManager.Current.ApplicationTheme = dark ? ApplicationTheme.Dark : ApplicationTheme.Light;
        }

        // Before Windows 10 there is no such choice, and everything is light
        private static bool WindowsIsDark()
        {
            try { using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ThemeKey); return key?.GetValue("AppsUseLightTheme") is 0; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SecurityException) { return false; }
        }

        /// <summary>Windows tells every window when its colours change.</summary>
        public static IntPtr OnWindowsTheme(IntPtr window, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            if (message == 0x1A && _likeWindows && l != IntPtr.Zero && System.Runtime.InteropServices.Marshal.PtrToStringUni(l) == "ImmersiveColorSet") SetTheme("");
            return IntPtr.Zero;
        }

        /// <param name="code">Empty: the language of Windows, or English if there is no translation.</param>
        public static void SetLanguage(string code)
        {
            if (code == "") code = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            Language = Languages.Any(l => l.Code == code) ? code : "en";
            var all = Current.Resources.MergedDictionaries;
            all[all.Count - 1] = new ResourceDictionary { Source = new Uri($"Lang/{Language}.xaml", UriKind.Relative) };
        }

        public static void WriteMenu(ExplorerMenu menu) => 
            menu.TurnOn(Assembly.GetExecutingAssembly().Location, Text("Menu_Folder"), Text("Menu_Picture"), new LookStore(DataFolder) is var store ? store.List().Select(l => new ExplorerMenu.Look(l.Id, l.Name, store.IconOf(l.Id))).ToList() : null,
                Text("Menu_Looks"), Text("Look_Reset"), DataFolder == _usual ? "" : $"--data \"{DataFolder}\"");

        // The entries in the right-click menu point to this file: it may have been moved since
        public static void KeepMenuRight(bool newTexts = false)
        {
            try
            {
                var menu = new ExplorerMenu();
                if (menu.IsOn && (newTexts || !menu.IsFor(Assembly.GetExecutingAssembly().Location))) WriteMenu(menu);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is SecurityException) { }
        }
    }
}
