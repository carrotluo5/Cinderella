using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Web.WebView2.Core;
using Cinderella.Core.Bridge;
using Cinderella.Core.Bridge.Handlers;
using Cinderella.Core.Services;
using LauncherKit.Core.Bridge;
using Microsoft.Win32;

namespace Cinderella.Host.Bridge
{
    public sealed class BridgeDispatcher : IDisposable
    {
        private readonly MainWindow _window;
        private readonly BridgeExecutionContext _context;
        private readonly BridgeRpcProcessor<BridgeExecutionContext> _processor;
        private readonly AppUpdateService _appUpdates;
        private CoreWebView2 _core;
        private bool _disposed;

        public BridgeDispatcher(MainWindow window, bool isElevated)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
            var hostAsm = typeof(BridgeDispatcher).Assembly;
            var repo = hostAsm.GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "GitHubRepository")?.Value;
            if (string.IsNullOrWhiteSpace(repo)) repo = "carrotluo5/Cinderella";
            var ver = hostAsm.GetName().Version?.ToString(3) ?? "0.1.0";
            _appUpdates = new AppUpdateService(repo, ver);
            _context = new BridgeExecutionContext
            {
                IsElevated = isElevated,
                EmitEvent = Emit,
                OpenUrl = url =>
                {
                    if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                        MainWindow.OpenExternalUri(uri);
                },
                OpenFolder = folder =>
                {
                    try
                    {
                        if (Directory.Exists(folder))
                            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
                    }
                    catch (Exception ex) { LogHelper.LogError(ex, "OpenFolder"); }
                },
                PickFolderAsync = PickFolderOnUiThreadAsync,
                PickFileAsync = PickFileOnUiThreadAsync,
                ApplyTrayVisibility = _window.ApplyTrayVisibility,
                ApplyLowResourceMode = _window.ApplyLowResourceMode,
                ApplyHideToTrayOnLaunch = _window.HideToTrayForGameLaunch,
                ApplyCloseAfterLaunch = () => _window.Dispatcher.BeginInvoke(_window.ForceQuit)
            };

            _processor = new BridgeRpcProcessor<BridgeExecutionContext>(_context, new IBridgeMethodHandler<BridgeExecutionContext>[]
            {
                new Handlers.AppWindowBridgeHandler(_window, _appUpdates, repo, ver),
                new ServersBridgeHandler(),
                new AccountsBridgeHandler(),
                new MediaNoticesBridgeHandler(),
                new ToolsBridgeHandler(),
                new SettingsLogsBridgeHandler()
            }, _context.JsonOptions, LogHelper.LogError);

            GameProcessService.StatusChanged += OnGameStatusChanged;
            GameProcessService.AccountsChanged += OnAccountsChanged;
            GameProcessService.PlaytimeChanged += OnPlaytimeChanged;
        }

        public void AttachWebView(CoreWebView2 core)
        {
            _core = core ?? throw new ArgumentNullException(nameof(core));
            _core.WebMessageReceived += OnWebMessageReceived;
        }

        public void Emit(string eventName, object payload)
        {
            if (_disposed || _core == null) return;
            var json = _processor.SerializeEvent(eventName, payload);
            _window.Dispatcher.BeginInvoke(() =>
            {
                if (_disposed || _core == null) return;
                try { _core.PostWebMessageAsJson(json); } catch { }
            });
        }

        private void OnWebMessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (_disposed) return;
            string raw;
            try
            {
                raw = e.WebMessageAsJson;
            }
            catch
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(raw)) return;
            _ = HandleMessageAsync(raw);
        }

        private async Task HandleMessageAsync(string raw)
        {
            var (response, _) = await _processor.ProcessRequestAsync(raw).ConfigureAwait(false);
            if (response == null || _disposed || _core == null) return;

            var json = _processor.SerializeResponse(response);
            _ = _window.Dispatcher.BeginInvoke(() =>
            {
                if (_disposed || _core == null) return;
                try { _core.PostWebMessageAsJson(json); } catch { }
            });
        }

        private void OnGameStatusChanged(string serverId, bool isRunning)
        {
            Emit("server.statusChanged", new { serverId, isRunning });
            _window.NotifyGameActivityChanged();
            if (!isRunning) _window.NotifyGameExited();
        }

        private void OnAccountsChanged(string serverId) => Emit("accounts.changed", new { serverId });
        private void OnPlaytimeChanged(string serverId) => Emit("playtime.changed", new { serverId });

        private Task<string> PickFolderOnUiThreadAsync(string description)
        {
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            _window.Dispatcher.BeginInvoke(() =>
            {
                try
                {
                    var dlg = new OpenFolderDialog
                    {
                        Title = string.IsNullOrWhiteSpace(description) ? "选择目录" : description,
                        Multiselect = false
                    };
                    tcs.TrySetResult(dlg.ShowDialog(_window) == true ? dlg.FolderName : null);
                }
                catch (Exception ex) { tcs.TrySetException(ex); }
            });
            return tcs.Task;
        }

        private Task<string> PickFileOnUiThreadAsync(string title, string filter)
        {
            var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            _window.Dispatcher.BeginInvoke(() =>
            {
                try
                {
                    var dlg = new OpenFileDialog
                    {
                        Title = title,
                        Filter = filter,
                        CheckFileExists = true,
                        Multiselect = false
                    };
                    tcs.TrySetResult(dlg.ShowDialog(_window) == true ? dlg.FileName : null);
                }
                catch (Exception ex) { tcs.TrySetException(ex); }
            });
            return tcs.Task;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            GameProcessService.StatusChanged -= OnGameStatusChanged;
            GameProcessService.AccountsChanged -= OnAccountsChanged;
            GameProcessService.PlaytimeChanged -= OnPlaytimeChanged;
            if (_core != null)
            {
                try { _core.WebMessageReceived -= OnWebMessageReceived; } catch { }
                _core = null;
            }
        }
    }
}
