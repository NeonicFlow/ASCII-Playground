using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

namespace ASCIIStudio.Setup
{
    internal sealed class InstallOptions
    {
        public string InstallDirectory { get; set; } = DefaultInstallDirectory;
        public bool CreateDesktopShortcut { get; set; } = true;
        public bool CreateStartMenuShortcut { get; set; } = true;

        public static string DefaultInstallDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "ASCII Playground");
    }

    internal static class InstallerEngine
    {
        private const string AppName = "ASCII Playground";
        private const string AppVersion = "1.1.0";
        private const string Publisher = "neonicflow";
        private const string MainExeName = "ASCIIPlayground.exe";
        private const string UninstallExeName = "Uninstall.exe";
        private const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ASCIIPlayground";

        public static string Install(InstallOptions options, Action<int, string>? progress = null)
        {
            if (string.IsNullOrWhiteSpace(options.InstallDirectory))
                throw new ArgumentException("Install directory cannot be empty.");

            string targetDir = Path.GetFullPath(options.InstallDirectory);
            Directory.CreateDirectory(targetDir);

            string targetExe = Path.Combine(targetDir, MainExeName);
            string uninstallerPath = Path.Combine(targetDir, UninstallExeName);

            progress?.Invoke(15, "Extracting ASCIIPlayground.exe...");
            ExtractPayload(targetExe, progress);

            progress?.Invoke(80, "Installing uninstaller...");
            string selfExe = Assembly.GetExecutingAssembly().Location;
            if (!string.Equals(Path.GetFullPath(selfExe), Path.GetFullPath(uninstallerPath), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfExe, uninstallerPath, overwrite: true);
            }

            progress?.Invoke(88, "Creating shortcuts...");
            if (options.CreateDesktopShortcut)
            {
                string desktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                    "ASCII Playground.lnk");
                ShortcutHelper.CreateShortcut(desktopLnk, targetExe, targetDir, AppName);
            }

            if (options.CreateStartMenuShortcut)
            {
                string startMenuDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                    "ASCII Playground");
                Directory.CreateDirectory(startMenuDir);

                ShortcutHelper.CreateShortcut(
                    Path.Combine(startMenuDir, "ASCII Playground.lnk"),
                    targetExe,
                    targetDir,
                    AppName);

                ShortcutHelper.CreateShortcut(
                    Path.Combine(startMenuDir, "Uninstall ASCII Playground.lnk"),
                    uninstallerPath,
                    targetDir,
                    "Uninstall " + AppName);
            }

            progress?.Invoke(95, "Registering in Windows Installed Apps...");
            long sizeKb = new FileInfo(targetExe).Length / 1024;
            using (var key = Registry.LocalMachine.CreateSubKey(UninstallRegKey))
            {
                if (key != null)
                {
                    key.SetValue("DisplayName", AppName);
                    key.SetValue("DisplayVersion", AppVersion);
                    key.SetValue("Publisher", Publisher);
                    key.SetValue("InstallLocation", targetDir);
                    key.SetValue("DisplayIcon", targetExe);
                    key.SetValue("UninstallString", $"\"{uninstallerPath}\" --uninstall");
                    key.SetValue("QuietUninstallString", $"\"{uninstallerPath}\" --uninstall --silent");
                    key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, sizeKb), RegistryValueKind.DWord);
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }

            progress?.Invoke(100, "Done / Готово!");
            return targetExe;
        }

        public static void Uninstall(string? installDirOverride = null, Action<int, string>? progress = null)
        {
            progress?.Invoke(20, "Removing shortcuts...");
            TryDeleteFile(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                "ASCII Playground.lnk"));
            TryDeleteFile(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "ASCII Playground.lnk"));

            TryDeleteDirectory(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                "ASCII Playground"));
            TryDeleteDirectory(Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                "ASCII Playground"));

            progress?.Invoke(50, "Cleaning Windows registry...");
            string? installDir = installDirOverride;
            using (var key = Registry.LocalMachine.OpenSubKey(UninstallRegKey, writable: false)
                ?? Registry.CurrentUser.OpenSubKey(UninstallRegKey, writable: false))
            {
                if (string.IsNullOrWhiteSpace(installDir))
                    installDir = key?.GetValue("InstallLocation") as string;
            }
            Registry.LocalMachine.DeleteSubKeyTree(UninstallRegKey, throwOnMissingSubKey: false);
            Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, throwOnMissingSubKey: false);

            if (string.IsNullOrWhiteSpace(installDir))
                installDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

            progress?.Invoke(80, "Removing application files...");
            if (installDir != null && !string.IsNullOrWhiteSpace(installDir) && Directory.Exists(installDir))
            {
                string mainExe = Path.Combine(installDir, MainExeName);
                TryDeleteFile(mainExe);

                string uninstaller = Path.Combine(installDir, UninstallExeName);
                ScheduleSelfDelete(uninstaller, installDir);
            }

            progress?.Invoke(100, "Uninstall complete.");
        }

        private static void ExtractPayload(string targetExePath, Action<int, string>? progress)
        {
            var asm = Assembly.GetExecutingAssembly();
            using (var stream = asm.GetManifestResourceStream(MainExeName))
            {
                if (stream == null)
                    throw new InvalidOperationException("Embedded ASCIIPlayground.exe payload was not found inside Setup.");

                long total = stream.Length;
                byte[] buffer = new byte[1024 * 128];
                long written = 0;

                using (var fs = new FileStream(targetExePath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    int read;
                    while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        fs.Write(buffer, 0, read);
                        written += read;
                        if (total > 0)
                        {
                            int pct = 15 + (int)((written * 62) / total);
                            progress?.Invoke(pct, $"Extracting ASCIIPlayground.exe... {(written / (1024 * 1024)):0} MB");
                        }
                    }
                }
            }
        }

        private static void ScheduleSelfDelete(string uninstallerPath, string installDir)
        {
            try
            {
                string args = $"/c ping 127.0.0.1 -n 3 > nul & del /f /q \"{uninstallerPath}\" & rmdir \"{installDir}\"";
                Process.Start(new ProcessStartInfo("cmd.exe", args)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                });
            }
            catch
            {
            }
        }

        private static void TryDeleteFile(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); } catch { }
        }

        private static void TryDeleteDirectory(string path)
        {
            try { if (Directory.Exists(path)) Directory.Delete(path, true); } catch { }
        }
    }
}
