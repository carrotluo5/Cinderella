using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;
using Cinderella.Core.Services;
using Cinderella.Host.Bridge;
using LauncherKit.Core.WebView;
using LauncherKit.Host.Wpf;
using WinForms = System.Windows.Forms;

namespace Cinderella.Host
{
    public partial class MainWindow : Window
    {
        private readonly bool _isElevated;
        private readonly bool _startHidden;
        private readonly BridgeDispatcher _bridge;
        private readonly WebViewGhostWindowGuard _ghostWindowGuard;
        private readonly WebViewResourcePolicy _webViewResources = new();
        private WinForms.NotifyIcon _trayIcon;
        private TrayMenuWindow _trayMenu;
        private bool _forceClosing;
        private bool _isHiddenToTray;
        private bool _restoreFromTrayOnGameExit;
        private bool _lowResourceMode;
        private bool? _overlayActive;

        public MainWindow(bool isElevated, bool startHidden = false)
        {
            _isElevated = isElevated;
            _startHidden = startHidden;
            InitializeComponent();
            WebView.DefaultBackgroundColor = Color.Transparent;
            DualIslandWindowHelper.ApplyIslandClip(WebView);

            _bridge = new BridgeDispatcher(this, isElevated);
            _ghostWindowGuard = new WebViewGhostWindowGuard(Dispatcher, LogHelper.Log);

            StateChanged += OnWindowStateChanged;
            LocationChanged += (_, _) => _ghostWindowGuard.EnforceAll();
            SizeChanged += (_, _) => _ghostWindowGuard.EnforceAll();
            IsVisibleChanged += (_, _) => { _ghostWindowGuard.EnforceAll(); _ghostWindowGuard.ScheduleDeferredEnforce(); };
            Deactivated += (_, _) => { _ghostWindowGuard.EnforceAll(); _ghostWindowGuard.ScheduleDeferredEnforce(); };
            Loaded += OnWindowLoaded;
            Closing += OnWindowClosing;

            var prefs = ConfigStore.Load().Preferences;
            _lowResourceMode = prefs.LowResourceMode;
            InitializeTrayIcon();
            ApplyTrayVisibility(prefs.ShowTrayIcon);
        }

        private async void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            if (_startHidden) HideToTray();
            await InitializeWebViewAsync();
        }

        private async Task InitializeWebViewAsync()
        {
            try
            {
                Directory.CreateDirectory(LauncherPaths.WebView2UserDataDir);
                Directory.CreateDirectory(LauncherPaths.CustomMediaDir);
                Directory.CreateDirectory(LauncherPaths.CustomToolIconsDir);

                var wwwrootDir = Path.Combine(AppContext.BaseDirectory, "wwwroot");
                Directory.CreateDirectory(wwwrootDir);

                DualIslandWindowHelper.ConfigureWebView2DefaultBackgroundEnvironment();

                var env = await CoreWebView2Environment.CreateAsync(
                    browserExecutableFolder: null,
                    userDataFolder: LauncherPaths.WebView2UserDataDir);

                if (_forceClosing) return;
                await WebView.EnsureCoreWebView2Async(env);
                if (_forceClosing) return;
                WebView.DefaultBackgroundColor = Color.Transparent;

                var core = WebView.CoreWebView2;
                _ghostWindowGuard.Attach(core.BrowserProcessId);
                core.Settings.AreDefaultContextMenusEnabled = Debugger.IsAttached;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreDevToolsEnabled = true;
                core.Settings.AreBrowserAcceleratorKeysEnabled = Debugger.IsAttached;
                core.Settings.IsZoomControlEnabled = false;

                core.SetVirtualHostNameToFolderMapping(
                    "app.cinderella.local", wwwrootDir, CoreWebView2HostResourceAccessKind.Allow);
                core.SetVirtualHostNameToFolderMapping(
                    "media.cinderella.local", LauncherPaths.CustomMediaDir, CoreWebView2HostResourceAccessKind.Allow);
                core.SetVirtualHostNameToFolderMapping(
                    "toolicons.cinderella.local", LauncherPaths.CustomToolIconsDir, CoreWebView2HostResourceAccessKind.Allow);

                foreach (var def in ServerCatalog.All)
                {
                    var tplRoot = SilverPalaceTemplateService.GetTemplateRoot(def);
                    if (!string.IsNullOrEmpty(tplRoot) && Directory.Exists(tplRoot))
                    {
                        core.SetVirtualHostNameToFolderMapping(
                            def.TemplateVirtualHost, tplRoot, CoreWebView2HostResourceAccessKind.Allow);
                    }
                }

                var devUrl = Environment.GetEnvironmentVariable("CINDERELLA_DEV_URL");
                Uri devUri = null;
                if (!string.IsNullOrWhiteSpace(devUrl))
                    Uri.TryCreate(devUrl, UriKind.Absolute, out devUri);

                core.NavigationStarting += (_, args) =>
                {
                    if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri)) return;
                    if (IsAllowedInternalUri(uri, devUri)) return;
                    args.Cancel = true;
                    OpenExternalUri(uri);
                };

                core.NewWindowRequested += (_, args) =>
                {
                    args.Handled = true;
                    if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri))
                        OpenExternalUri(uri);
                };

                core.NavigationCompleted += (_, _) => Dispatcher.BeginInvoke(() =>
                {
                    _ghostWindowGuard.EnforceAll();
                    _ghostWindowGuard.ScheduleDeferredEnforce();
                    UpdateWebViewActivity();
                });

                _bridge.AttachWebView(core);

                if (devUri != null)
                {
                    WebView.Source = devUri;
                }
                else
                {
                    var indexPath = Path.Combine(wwwrootDir, "index.html");
                    if (File.Exists(indexPath))
                        WebView.Source = new Uri("https://app.cinderella.local/index.html");
                    else
                        core.NavigateToString("<html><body style='background:#18191e;color:#eee;font-family:sans-serif;padding:40px'><h2>Cinderella UI 未构建</h2><p>请先运行 scripts/build.ps1。</p></body></html>");
                }
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, "InitializeWebViewAsync");
                MessageBox.Show($"WebView2 初始化失败：{ex.Message}", "Cinderella", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void SetOverlayMode(bool active)
        {
            Dispatcher.BeginInvoke(() =>
                DualIslandWindowHelper.AnimateOverlayDimmer(OuterGlassDimmer, active, ref _overlayActive));
        }

        public void BeginWindowDrag()
        {
            Dispatcher.BeginInvoke(() => DualIslandWindowHelper.BeginWindowDrag(this));
        }

        private void OuterGlassShell_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                BeginWindowDrag();
        }

        public void MinimizeWindow() => Dispatcher.BeginInvoke(() => WindowState = WindowState.Minimized);

        public void RequestCloseOrHide()
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (ConfigStore.Load().Preferences.CloseToTray && _trayIcon != null && _trayIcon.Visible)
                    HideToTray();
                else
                    ForceQuit();
            });
        }

        public void HideToTray()
        {
            _isHiddenToTray = true;
            WebView.Visibility = Visibility.Collapsed;
            Hide();
            UpdateWebViewActivity();
        }

        public void HideToTrayForGameLaunch()
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_trayIcon != null && !_trayIcon.Visible) _trayIcon.Visible = true;
                _restoreFromTrayOnGameExit = true;
                HideToTray();
            });
        }

        public void NotifyGameExited()
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_restoreFromTrayOnGameExit && _isHiddenToTray)
                {
                    _restoreFromTrayOnGameExit = false;
                    RestoreFromTray();
                }
            });
        }

        public void RestoreFromTray()
        {
            _restoreFromTrayOnGameExit = false;
            _isHiddenToTray = false;
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            WebView.Visibility = Visibility.Visible;
            Activate();
            Topmost = true;
            Topmost = false;
            Focus();
            _ghostWindowGuard.EnforceAll();
            _ghostWindowGuard.ScheduleDeferredEnforce();
            UpdateWebViewActivity();
        }

        public void ForceQuit()
        {
            _forceClosing = true;
            Close();
        }

        public void ApplyTrayVisibility(bool show)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_trayIcon != null) _trayIcon.Visible = show;
            });
        }

        public void ApplyLowResourceMode(bool enabled)
        {
            Dispatcher.BeginInvoke(() =>
            {
                _lowResourceMode = enabled;
                UpdateWebViewActivity();
            });
        }

        public void NotifyGameActivityChanged() => Dispatcher.BeginInvoke(UpdateWebViewActivity);

        private void OnWindowStateChanged(object sender, EventArgs e)
        {
            if (WindowState == WindowState.Minimized)
            {
                WebView.Visibility = Visibility.Collapsed;
            }
            else if (!_isHiddenToTray)
            {
                WebView.Visibility = Visibility.Visible;
                _ghostWindowGuard.EnforceAll();
                _ghostWindowGuard.ScheduleDeferredEnforce();
            }
            UpdateWebViewActivity();
        }

        private async void UpdateWebViewActivity()
        {
            if (_forceClosing) return;
            try
            {
                var minimized = WindowState == WindowState.Minimized;
                var anyRunning = ServerCatalog.All.Any(d => GameProcessService.IsRunning(d.ServerId));
                _bridge.Emit("window.activityChanged", new { hidden = _isHiddenToTray, minimized, gameRunning = anyRunning, lowResource = _lowResourceMode });

                var core = WebView?.CoreWebView2;
                if (core == null) return;
                await _webViewResources.ApplyAsync(
                    _isHiddenToTray, minimized, _lowResourceMode, anyRunning,
                    async () =>
                    {
                        await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                        if (_forceClosing || !_webViewResources.ShouldSuspend || WebView.IsVisible)
                            return false;
                        return core.IsSuspended || await core.TrySuspendAsync();
                    },
                    () =>
                    {
                        if (core.IsSuspended) core.Resume();
                    });
            }
            catch (Exception ex)
            {
                if (!_forceClosing)
                    LogHelper.LogError(ex, "MainWindow.UpdateWebViewActivity");
            }
        }

        private void InitializeTrayIcon()
        {
            try
            {
                var iconPath = Path.Combine(AppContext.BaseDirectory, "Resources", "cinderella.ico");
                DualIslandWindowHelper.TryApplyWindowIcon(this, iconPath, LogHelper.Log);
                Icon icon = File.Exists(iconPath) ? new Icon(iconPath) : SystemIcons.Application;
                _trayIcon = new WinForms.NotifyIcon
                {
                    Icon = icon,
                    Text = "Cinderella · 白银之城启动器",
                    Visible = true
                };
                var initialVersion = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
                _trayMenu = new TrayMenuWindow(
                    BuildTrayMenuItems(true),
                    HandleTrayMenuSelection,
                    headerTitle: "Cinderella",
                    headerVersion: initialVersion,
                    headerBadge: _isElevated ? "管理员" : null,
                    headerIconPath: iconPath);

                _trayIcon.MouseClick += (_, args) =>
                {
                    if (args.Button == WinForms.MouseButtons.Left)
                    {
                        Dispatcher.BeginInvoke(() =>
                        {
                            if (_isHiddenToTray || !IsVisible) RestoreFromTray();
                            else Activate();
                        });
                    }
                    else if (args.Button == WinForms.MouseButtons.Right)
                    {
                        Dispatcher.BeginInvoke(() =>
                        {
                            var ver = typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
                            _trayMenu.ShowNearCursor(
                                BuildTrayMenuItems(!_isHiddenToTray && IsVisible),
                                headerTitle: "Cinderella",
                                headerVersion: ver,
                                headerBadge: _isElevated ? "管理员" : null,
                                headerIconPath: iconPath);
                        });
                    }
                };
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, "InitializeTrayIcon");
            }
        }

        private static TrayMenuItemSpec[] BuildTrayMenuItems(bool isMainWindowVisible) =>
        [
            new TrayMenuItemSpec("toggle", isMainWindowVisible ? "隐藏到托盘" : "显示主窗口"),
            new TrayMenuItemSpec("settings", "设置"),
            new TrayMenuItemSpec("sep", "", IsSeparator: true),
            new TrayMenuItemSpec("exit", "退出", IsDanger: true)
        ];

        private void HandleTrayMenuSelection(string itemId)
        {
            switch (itemId)
            {
                case "toggle":
                    if (_isHiddenToTray || !IsVisible) RestoreFromTray();
                    else HideToTray();
                    break;
                case "settings":
                    RestoreFromTray();
                    _bridge.Emit("app.openModal", new { kind = "globalSettings" });
                    break;
                case "exit":
                    ForceQuit();
                    break;
            }
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (!_forceClosing && ConfigStore.Load().Preferences.CloseToTray && _trayIcon != null && _trayIcon.Visible)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }

            _webViewResources.Dispose();
            _ghostWindowGuard.Dispose();
            _bridge.Dispose();
            try { _trayMenu?.ForceClose(); } catch { }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            try { WebView.Dispose(); } catch { }
        }

        private static bool IsAllowedInternalUri(Uri uri, Uri devUri)
        {
            if (uri.Scheme is "about" or "data" or "blob") return true;
            if (devUri != null && string.Equals(uri.Authority, devUri.Authority, StringComparison.OrdinalIgnoreCase)) return true;
            return uri.Scheme == "https" && uri.Host.EndsWith(".cinderella.local", StringComparison.OrdinalIgnoreCase);
        }

        public static void OpenExternalUri(Uri uri)
        {
            if (uri == null) return;
            if (uri.Scheme is not ("http" or "https")) return;
            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, "OpenExternalUri");
            }
        }
    }
}
