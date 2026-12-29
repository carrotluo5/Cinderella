using System;
using System.Linq;
using System.Threading;
using System.Windows;
using Cinderella.Core.Services;
using LauncherKit.Host.Wpf;

namespace Cinderella.Host
{
    public static class Program
    {
        private static Mutex _singleInstanceMutex;

        private static readonly HostStartupOptions StartupOptions = new()
        {
            AppName = "Cinderella",
            SingleInstanceMutexName = @"Local\Cinderella.SingleInstance",
            NoElevateEnvVar = "CINDERELLA_NO_ELEVATE",
            ShouldRequireAdmin = () => ConfigStore.Load().Preferences.RequireAdminOnStartup,
            LogError = LogHelper.LogError,
            LogFilePathProvider = () => LauncherPaths.LogFilePath
        };

        [STAThread]
        public static void Main(string[] args)
        {
            if (AppUpdateService.TryRunWorker(args, message =>
                    MessageBox.Show(message, "Cinderella 更新", MessageBoxButton.OK, MessageBoxImage.Error)) ||
                AppUpdateService.IsUpdating)
                return;

            HostStartupGuard.AttachGlobalExceptionHandlers(StartupOptions.LogError);

            if (!HostStartupGuard.EnsureSupportedWindowsOrNotify(StartupOptions))
                return;

            LauncherPaths.EnsureBaseDirectories();

            var forceElevate = args.Any(a => string.Equals(a, "--elevate", StringComparison.OrdinalIgnoreCase));
            if (HostStartupGuard.TryElevateIfNeeded(args, StartupOptions))
                return;

            _singleInstanceMutex = HostStartupGuard.AcquireSingleInstance(
                StartupOptions.SingleInstanceMutexName,
                waitForPrevious: forceElevate);
            if (_singleInstanceMutex == null)
            {
                HostStartupGuard.NotifyAlreadyRunning(StartupOptions.AppName);
                return;
            }

            try
            {
                SilverPalaceDiscoveryService.EnsureServersInitialized();
                LogHelper.Log("Cinderella starting...");

                var app = new App();
                var startHidden = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
                var mainWindow = new MainWindow(HostStartupGuard.IsRunningAsAdministrator(), startHidden);
                app.MainWindow = mainWindow;
                app.Run(mainWindow);
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, "FatalStartup");
                HostStartupGuard.NotifyFatalStartup(
                    StartupOptions.AppName,
                    ex,
                    StartupOptions.LogFilePathProvider());
            }
            finally
            {
                HostStartupGuard.ReleaseMutex(ref _singleInstanceMutex);
            }
        }

        public static bool IsRunningAsAdministrator() => HostStartupGuard.IsRunningAsAdministrator();

        internal static void RelaunchAsAdministrator() =>
            HostStartupGuard.RelaunchAsAdministrator(ref _singleInstanceMutex);
    }
}
