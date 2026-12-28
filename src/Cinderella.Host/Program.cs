using System;
using System.Diagnostics;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Cinderella.Core.Services;

namespace Cinderella.Host
{
    public static class Program
    {
        private static Mutex _singleInstanceMutex;

        [STAThread]
        public static void Main(string[] args)
        {
            if (AppUpdateService.TryRunWorker(args, message =>
                    MessageBox.Show(message, "Cinderella 更新", MessageBoxButton.OK, MessageBoxImage.Error)) ||
                AppUpdateService.IsUpdating)
                return;

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                    LogHelper.LogError(ex, "UnhandledException");
            };

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                LogHelper.LogError(e.Exception, "UnobservedTaskException");
                e.SetObserved();
            };

            if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19045))
            {
                MessageBox.Show(
                    "Cinderella 需要 Windows 10 22H2（内部版本 19045）或更高版本。",
                    "系统版本不受支持",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            LauncherPaths.EnsureBaseDirectories();

            var forceElevate = args.Any(a => string.Equals(a, "--elevate", StringComparison.OrdinalIgnoreCase));
            var noElevate = Environment.GetEnvironmentVariable("CINDERELLA_NO_ELEVATE") == "1";
            var wantElevate = forceElevate ||
                              (!Debugger.IsAttached && !noElevate && ConfigStore.Load().Preferences.RequireAdminOnStartup);

            if (wantElevate && !IsRunningAsAdministrator())
            {
                try
                {
                    var passthrough = args
                        .Where(a => !string.Equals(a, "--elevate", StringComparison.OrdinalIgnoreCase))
                        .Select(QuoteArgument);
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = Environment.ProcessPath!,
                        Arguments = string.Join(" ", passthrough),
                        UseShellExecute = true,
                        Verb = "runas"
                    });
                    return;
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    // Continue non-elevated if UAC cancelled.
                }
            }

            _singleInstanceMutex = TryCreateSingleInstance(waitForPrevious: forceElevate);
            if (_singleInstanceMutex == null)
            {
                MessageBox.Show(
                    "Cinderella 已在运行，请勿重复打开。",
                    "Cinderella",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            try
            {
                SilverPalaceDiscoveryService.EnsureServersInitialized();
                LogHelper.Log("Cinderella starting...");

                var app = new App();
                var startHidden = args.Any(a => string.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
                var mainWindow = new MainWindow(IsRunningAsAdministrator(), startHidden);
                app.MainWindow = mainWindow;
                app.Run(mainWindow);
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, "FatalStartup");
                MessageBox.Show(
                    $"Cinderella 启动失败：{ex.Message}\n\n详细信息已写入日志：{LauncherPaths.LogFilePath}",
                    "Cinderella 启动失败",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                var mutex = Interlocked.Exchange(ref _singleInstanceMutex, null);
                if (mutex != null)
                {
                    try { mutex.Dispose(); } catch { }
                }
            }
        }

        public static bool IsRunningAsAdministrator()
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        internal static void RelaunchAsAdministrator()
        {
            if (IsRunningAsAdministrator()) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Environment.ProcessPath!,
                    Arguments = "--elevate",
                    UseShellExecute = true,
                    Verb = "runas"
                });
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return;
            }

            var mutex = Interlocked.Exchange(ref _singleInstanceMutex, null);
            if (mutex != null)
            {
                try { mutex.Dispose(); } catch { }
            }
            Application.Current?.Shutdown();
        }

        private static Mutex TryCreateSingleInstance(bool waitForPrevious)
        {
            var attempts = waitForPrevious ? 20 : 1;
            for (var i = 0; i < attempts; i++)
            {
                try
                {
                    var mutex = new Mutex(false, @"Local\Cinderella.SingleInstance", out var createdNew);
                    if (createdNew) return mutex;
                    mutex.Dispose();
                }
                catch (UnauthorizedAccessException)
                {
                    // An elevated instance can temporarily hold the mutex while handing off.
                }

                if (i + 1 < attempts)
                    Thread.Sleep(150);
            }

            return null;
        }

        private static string QuoteArgument(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            return arg.Contains(' ') || arg.Contains('"')
                ? $"\"{arg.Replace("\"", "\\\"")}\""
                : arg;
        }
    }
}
