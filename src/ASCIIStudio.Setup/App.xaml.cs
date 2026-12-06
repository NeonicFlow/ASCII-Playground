using System;
using System.Linq;
using System.Windows;

namespace ASCIIStudio.Setup
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            bool uninstallMode = e.Args.Any(a =>
                a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase));
            bool silentMode = e.Args.Any(a =>
                a.Equals("--silent", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("/S", StringComparison.OrdinalIgnoreCase) ||
                a.Equals("/silent", StringComparison.OrdinalIgnoreCase));
            string? dirArg = e.Args
                .FirstOrDefault(a => a.StartsWith("--dir=", StringComparison.OrdinalIgnoreCase))
                ?.Substring("--dir=".Length)
                .Trim('"');

            if (silentMode)
            {
                try
                {
                    if (uninstallMode)
                    {
                        InstallerEngine.Uninstall(dirArg);
                    }
                    else
                    {
                        var opts = new InstallOptions();
                        if (dirArg != null && !string.IsNullOrWhiteSpace(dirArg))
                            opts.InstallDirectory = dirArg;
                        InstallerEngine.Install(opts);
                    }
                    Shutdown(0);
                }
                catch
                {
                    Shutdown(1);
                }
                return;
            }

            var win = new SetupWindow(uninstallMode, dirArg);
            MainWindow = win;
            win.Show();
        }
    }
}
