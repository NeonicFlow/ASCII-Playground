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
                dlg.Description = "Select GLYPHFORGE installation folder";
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
                string bar = new string('▓', filled) + new string('░', barWidth - filled);
                AsciiProgressText.Text = $"[{bar}] {clamped,3}%";
                StatusText.Text = message;
            });
        }
    }
}
