using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using CrystalFolders.Engine;

namespace CrystalFolders
{
    public partial class AboutPage : UserControl
    {
        public class Part
        {
            public Part(string name, string details, string link) { Name = name; Details = details; Link = link; }
            public string Name { get; }
            public string Details { get; }
            public string Link { get; }
        }

        private static readonly Part[] Parts =
        {
            new Part("iNKORE.UI.WPF.Modern", "iNKORE Studios and all iNKORE.UI.WPF.Modern contributors", "https://github.com/iNKORE-NET/UI.WPF.Modern"),
            new Part("iNKORE.UI.WPF", "Yoojun Zhou  ·  LGPL 2.1", "https://github.com/iNKORE-NET/UI.WPF"),
            new Part("Fluent UI System Icons", "Microsoft  ·  MIT", "https://github.com/microsoft/fluentui-system-icons"),
            new Part("Costura.Fody", "Geert van Horrik, Simon Cropp  ·  MIT", "https://github.com/Fody/Costura"),
            new Part("Sidra Pro", "Sidra  ·  SIL Open Font License 1.1", "https://openfontlicense.org"),
        };

        public AboutPage()
        {
            InitializeComponent();
            App.Updater.Changed += ShowUpdate;
            // The heart beats only while it is seen
            IsVisibleChanged += (_, _) => { var beat = (Storyboard)Resources["Beat"]; if (IsVisible && Motion.On) beat.Begin(this, true); else beat.Stop(this); };
        }

        /// <summary>In the language of now.</summary>
        public void Fill()
        {
            // The outer side of the card
            foreach (FrameworkElement part in CodeMark.Children) part.HorizontalAlignment = App.Language == "ar" ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            Version.Text = string.Format(App.Text("About_Version"), "\u200E" + App.Version + "\u200E");
            ShowUpdate();
        }

        private void ShowUpdate()
        {
            var state = App.Updater.State;
            string New(string key) => string.Format(App.Text(key), "\u200E" + App.Updater.NewVersion + "\u200E");
            (var news, UpdateText.Text) = state switch
            {
                UpdateState.Checking => (App.Text("Update_Checking"), App.Text("Update_Check")),
                UpdateState.UpToDate => (App.Text("Update_UpToDate"), App.Text("Update_Check")),
                UpdateState.Available => (New("Update_Page"), App.Text("Update_Install")),
                UpdateState.OnlyOnPage => (New("Update_Page"), App.Text("Update_OpenPage")),
                UpdateState.Downloading or UpdateState.Ready => (New("Update_Downloading"), App.Text("Update_Install")),
                UpdateState.Failed => (App.Text("Update_FailedTitle") + ". " + App.Text("Update_FailedHint"), App.Text("Update_Check")),
                _ => ("", App.Text("Update_Check")),
            };
            UpdateTitle.Text = news == "" ? "" : "  ·  " + news;
            UpdateButton.ToolTip = App.Text(state == UpdateState.Available ? "Update_InstallHint" : "Update_Hint");
            System.Windows.Automation.AutomationProperties.SetName(UpdateButton, UpdateText.Text);
            UpdateButton.IsEnabled = state is not (UpdateState.Checking or UpdateState.Downloading or UpdateState.Ready);
            UpdateBar.Visibility = state is UpdateState.Checking or UpdateState.Downloading ? Visibility.Visible : Visibility.Collapsed;
            UpdateBar.IsIndeterminate = state == UpdateState.Checking;
            UpdateBar.Value = App.Updater.Progress;
        }

        private async void Update_Click(object sender, RoutedEventArgs e)
        {
            switch (App.Updater.State)
            {
                case UpdateState.OnlyOnPage: Open(App.Project + "/releases/latest"); break;
                case UpdateState.Available:
                    await App.Updater.Download();
                    if (App.Updater.State == UpdateState.Ready) ((App)Application.Current).Update();
                    break;
                default: await App.Updater.Check(); break;
            }
        }

        private void Files_Click(object sender, RoutedEventArgs e)
        {
            System.IO.Directory.CreateDirectory(App.DataFolder);
            Open(App.DataFolder);
        }

        private async void Parts_Click(object sender, RoutedEventArgs e) =>
            await ((MainWindow)Window.GetWindow(this)).Dialog(App.Text("About_Parts"), new ItemsControl { ItemsSource = Parts, ItemTemplate = (DataTemplate)Resources["PartRow"], Focusable = false }, null, App.Text("Dialog_Close"));

        private void Link_Click(object sender, RoutedEventArgs e) => Open((string)((FrameworkElement)sender).Tag);

        private static void Open(string address)
        {
            try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true }); }
            catch (Win32Exception) { } // no browser
        }
    }
}
