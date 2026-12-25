using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using Media = System.Windows.Media;
using MediaAnim = System.Windows.Media.Animation;
using Microsoft.Web.WebView2.Core;
using Cinderella.Core.Services;
using Cinderella.Host.Bridge;
using WinForms = System.Windows.Forms;

namespace Cinderella.Host
{
    public partial class MainWindow : Window
    {
        private const int WmNclButtonDown = 0x00A1;
        private const int HtCaption = 0x0002;

        [DllImport("user32.dll")] private static extern bool ReleaseCapture();
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        private readonly bool _isElevated;
        private readonly bool _startHidden;
        private readonly BridgeDispatcher _bridge;
        private readonly WebViewGhostWindowGuard _ghostWindowGuard;
        private readonly WebViewResourcePolicy _webViewResources = new();
        private WinForms.NotifyIcon _trayIcon;
        private TrayMenuWindow _trayMenu;
        private bool _forceClosing;
        private bool _isHiddenToTray;
        private bool _lowResourceMode;
        private bool _overlayActive;

        public MainWindow(bool isElevated, bool startHidden = false)
        {
            _isElevated = isElevated;
            _startHidden = startHidden;
            InitializeComponent();
            WebView.DefaultBackgroundColor = Color.Transparent;
            ApplyIslandClip();

            _bridge = new BridgeDispatcher(this, isElevated);
            _ghostWindowGuard = new WebViewGhostWindowGuard(Dispatcher);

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

                Environment.SetEnvironmentVariable("WEBVIEW2_DEFAULT_BACKGROUND_COLOR", "00FFFFFF");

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

        private void ApplyIslandClip()
        {
            // Keep locked with frontend layout: 12px shell padding, 94px left island, 10px gap, 1152px main stage island.
            var leftIsland = new Media.RectangleGeometry(new Rect(12, 12, 94, 716), 16, 16);
            var mainIsland = new Media.RectangleGeometry(new Rect(116, 12, 1152, 716), 16, 16);
            var group = new Media.GeometryGroup { FillRule = Media.FillRule.Nonzero };
            group.Children.Add(leftIsland);
            group.Children.Add(mainIsland);
            group.Freeze();
            WebView.Clip = group;
        }

        public void SetOverlayMode(bool active)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_overlayActive == active) return;
                _overlayActive = active;
                var ease = new MediaAnim.CubicEase { EasingMode = MediaAnim.EasingMode.EaseOut };
                var anim = new MediaAnim.DoubleAnimation(active ? 1.0 : 0.0, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = ease
                };
                OuterGlassDimmer.BeginAnimation(OpacityProperty, anim);
            });
        }

        public void BeginWindowDrag()
        {
            Dispatcher.BeginInvoke(() =>
            {
                try
                {
                    var hwnd = new WindowInteropHelper(this).Handle;
                    if (hwnd == IntPtr.Zero) return;
                    ReleaseCapture();
                    SendMessage(hwnd, WmNclButtonDown, new IntPtr(HtCaption), IntPtr.Zero);
                }
                catch { }
            });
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

        public void RestoreFromTray()
        {
            _isHiddenToTray = false;
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            WebView.Visibility = Visibility.Visible;
            Activate();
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

        private void UpdateWebViewActivity()
        {
            var minimized = WindowState == WindowState.Minimized;
            var anyRunning = ServerCatalog.All.Count > 0 &&
                             (GameProcessService.IsRunning(ServerCatalog.CnId) || GameProcessService.IsRunning(ServerCatalog.GlobalId));
            _bridge.Emit("window.activityChanged", new { hidden = _isHiddenToTray, minimized, gameRunning = anyRunning, lowResource = _lowResourceMode });

            var core = WebView.CoreWebView2;
            if (core == null) return;
            _ = _webViewResources.ApplyAsync(
                _isHiddenToTray, minimized, _lowResourceMode, anyRunning,
                async () =>
                {
                    try { return await core.TrySuspendAsync(); }
                    catch { return false; }
                },
                () =>
                {
                    try { core.Resume(); } catch { }
                });
        }

        private void InitializeTrayIcon()
        {
            try
            {
                var iconPath = Path.Combine(AppContext.BaseDirectory, "Resources", "cinderella.ico");
                if (File.Exists(iconPath))
                {
                    try
                    {
                        Icon = Media.Imaging.BitmapFrame.Create(
                            new Uri(iconPath, UriKind.Absolute),
                            Media.Imaging.BitmapCreateOptions.None,
                            Media.Imaging.BitmapCacheOption.OnLoad);
                    }
                    catch { }
                }
                Icon icon = File.Exists(iconPath) ? new Icon(iconPath) : SystemIcons.Application;
                _trayIcon = new WinForms.NotifyIcon
                {
                    Icon = icon,
                    Text = "Cinderella · 白银之城启动器",
                    Visible = true
                };
                _trayMenu = new TrayMenuWindow();
                _trayMenu.ToggleWindowRequested += () =>
                {
                    if (_isHiddenToTray || !IsVisible) RestoreFromTray();
                    else HideToTray();
                };
                _trayMenu.OpenSettingsRequested += () =>
                {
                    RestoreFromTray();
                    _bridge.Emit("app.openModal", new { kind = "globalSettings" });
                };
                _trayMenu.ExitRequested += ForceQuit;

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
                            _trayMenu.ShowNearCursor(!_isHiddenToTray && IsVisible, ver, _isElevated);
                        });
                    }
                };
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, "InitializeTrayIcon");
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
