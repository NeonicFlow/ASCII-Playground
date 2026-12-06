using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace ASCIIStudio.Setup
{
    public partial class SetupWindow : Window
    {
        private readonly bool _uninstallMode;
        private bool _completed;
        private string? _installedExePath;

        public SetupWindow(bool uninstallMode, string? initialDir = null)
        {
            InitializeComponent();
            _uninstallMode = uninstallMode;

            BannerText.Text =
                "   _   ___  ___ ___ ___   ___ _      _ __   _____ ___  ___  _   _ _  _ ___\n" +
                "  /_\\ / __|/ __|_ _|_ _| | _ \\ |    /_\\ \\ / / __| _ \\/ _ \\| | | | \\| |   \\\n" +
                " / _ \\\\__ \\ (__ | | | |  |  _/ |__ / _ \\ V / (_ |   / (_) | |_| | .` | |) |\n" +
                "/_/ \\_\\___/\\___|___|___| |_| |____/_/ \\_\\_| \\___|_|_\\\\___/ \\___/|_|\\_|___/\n" +
                "  ASCII Playground v1.0.0 // Windows x64 Installer";

            PathBox.Text = string.IsNullOrWhiteSpace(initialDir)
                ? InstallOptions.DefaultInstallDirectory
                : initialDir;

            if (_uninstallMode)
            {
                HeaderTitle.Text = "╔══[ ASCII PLAYGROUND // УДАЛЕНИЕ ]══════════════════════════";
                InstallPanel.Visibility = Visibility.Collapsed;
                UninstallPanel.Visibility = Visibility.Visible;
                StatusText.Text = "Подтвердите удаление ASCII Playground.";
                StatusText.Foreground = System.Windows.Media.Brushes.White;
                PrimaryBtn.Content = "УДАЛИТЬ";
            }

            MouseLeftButtonDown += (_, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                    DragMove();
            };
        }

        private void OnBrowseClick(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "Выберите папку для установки ASCII Playground";
                dlg.SelectedPath = PathBox.Text;
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    PathBox.Text = dlg.SelectedPath;
            }
        }

        private async void OnPrimaryClick(object sender, RoutedEventArgs e)
        {
            if (_completed)
            {
                if (!_uninstallMode && !string.IsNullOrEmpty(_installedExePath))
                {
                    Process.Start(new ProcessStartInfo(_installedExePath) { UseShellExecute = true });
                }
                Close();
                return;
            }

            PrimaryBtn.IsEnabled = false;
            BrowseBtn.IsEnabled = false;
            CancelBtn.IsEnabled = false;

            try
            {
                if (_uninstallMode)
                {
                    await Task.Run(() => InstallerEngine.Uninstall(null, UpdateProgress));
                    _completed = true;
                    PrimaryBtn.Content = "ГОТОВО";
                    PrimaryBtn.IsEnabled = true;
                }
                else
                {
                    var options = new InstallOptions
                    {
                        InstallDirectory = PathBox.Text.Trim(),
                        CreateDesktopShortcut = DesktopShortcutBox.IsChecked == true,
                        CreateStartMenuShortcut = StartMenuShortcutBox.IsChecked == true
                    };

                    _installedExePath = await Task.Run(() => InstallerEngine.Install(options, UpdateProgress));
                    _completed = true;

                    if (LaunchAfterBox.IsChecked == true && !string.IsNullOrEmpty(_installedExePath))
                    {
                        Process.Start(new ProcessStartInfo(_installedExePath) { UseShellExecute = true });
                        Close();
                        return;
                    }

                    PrimaryBtn.Content = "ЗАПУСТИТЬ";
                    PrimaryBtn.IsEnabled = true;
                    CancelBtn.Content = "ЗАКРЫТЬ";
                    CancelBtn.IsEnabled = true;
                }
            }
            catch (Exception ex)
            {
                StatusText.Text = "ERROR: " + ex.Message;
                StatusText.Foreground = System.Windows.Media.Brushes.White;
                PrimaryBtn.IsEnabled = true;
                BrowseBtn.IsEnabled = true;
                CancelBtn.IsEnabled = true;
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e) => Close();

        private void UpdateProgress(int percent, string message)
        {
            Dispatcher.Invoke(() =>
            {
                int clamped = Math.Max(0, Math.Min(100, percent));
                const int barWidth = 40;
                int filled = (clamped * barWidth) / 100;
                string bar = new string('#', filled) + new string('-', barWidth - filled);
                AsciiProgressText.Text = $"[{bar}] {clamped,3}%";
                StatusText.Text = message;
            });
        }
    }
}
