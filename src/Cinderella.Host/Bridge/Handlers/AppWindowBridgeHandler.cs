using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Cinderella.Core.Bridge;
using Cinderella.Core.Services;

namespace Cinderella.Host.Bridge.Handlers
{
    internal sealed class AppWindowBridgeHandler : IBridgeMethodHandler
    {
        private readonly MainWindow _window;
        private readonly AppUpdateService _appUpdates;
        private readonly string _repository;
        private readonly string _version;
        private int _startupMaintenanceStarted;

        public AppWindowBridgeHandler(
            MainWindow window,
            AppUpdateService appUpdates,
            string repository,
            string version)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
            _appUpdates = appUpdates ?? throw new ArgumentNullException(nameof(appUpdates));
            _repository = string.IsNullOrWhiteSpace(repository) ? "carrotluo5/Cinderella" : repository;
            _version = string.IsNullOrWhiteSpace(version) ? "0.1.0" : version;
        }

        public bool CanHandle(string method) =>
            method.StartsWith("app.", StringComparison.Ordinal) ||
            method.StartsWith("window.", StringComparison.Ordinal);

        public async Task<object> HandleAsync(string method, JsonElement? args, BridgeExecutionContext ctx)
        {
            switch (method)
            {
                case "app.getInfo":
                {
                    if (Interlocked.Exchange(ref _startupMaintenanceStarted, 1) == 0)
                        _ = Task.Run(_appUpdates.CompleteSuccessfulStartup);

                    return new
                    {
                        name = "Cinderella",
                        displayName = "Cinderella",
                        version = _version,
                        isElevated = ctx.IsElevated,
                        configDir = LauncherPaths.ConfigDir,
                        logsDir = LauncherPaths.LogsDir,
                        repository = _repository,
                        repositoryUrl = $"https://github.com/{_repository}"
                    };
                }

                case "app.getUpdateMirrors":
                    return AppUpdateService.BuiltInMirrors;

                case "app.checkUpdate":
                {
                    var useMirror = BridgeArgReader.GetBool(args, "useMirror") ??
                                    ConfigStore.Load().Preferences.UseUpdateMirror;
                    return await _appUpdates.CheckAsync(useMirror).ConfigureAwait(false);
                }

                case "app.prepareUpdate":
                {
                    var useMirror = BridgeArgReader.GetBool(args, "useMirror") ??
                                    ConfigStore.Load().Preferences.UseUpdateMirror;
                    return await _appUpdates.PrepareAsync(useMirror).ConfigureAwait(false);
                }

                case "app.installUpdate":
                {
                    _appUpdates.StartPreparedUpdate();
                    _ = _window.Dispatcher.BeginInvoke(_window.ForceQuit);
                    return new { ok = true };
                }

                case "app.openExternal":
                {
                    var url = BridgeArgReader.RequireString(args, "url");
                    ctx.OpenUrl(url);
                    return new { ok = true };
                }

                case "app.openDataFolder":
                    ctx.OpenFolder(LauncherPaths.ConfigDir);
                    return new { ok = true };

                case "window.drag":
                    _window.BeginWindowDrag();
                    return new { ok = true };

                case "window.minimize":
                    _window.MinimizeWindow();
                    return new { ok = true };

                case "window.close":
                    _window.RequestCloseOrHide();
                    return new { ok = true };

                case "window.setOverlayMode":
                    _window.SetOverlayMode(BridgeArgReader.GetBool(args, "active") ?? false);
                    return new { ok = true };

                case "window.relaunchAsAdmin":
                    await _window.Dispatcher.InvokeAsync(Program.RelaunchAsAdministrator);
                    return new { ok = true };

                default:
                    throw new NotSupportedException($"Unknown app/window RPC method: {method}");
            }
        }
    }
}
