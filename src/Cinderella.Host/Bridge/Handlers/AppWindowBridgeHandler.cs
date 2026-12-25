using System;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Bridge;
using Cinderella.Core.Services;

namespace Cinderella.Host.Bridge.Handlers
{
    internal sealed class AppWindowBridgeHandler : IBridgeMethodHandler
    {
        private readonly MainWindow _window;

        public AppWindowBridgeHandler(MainWindow window)
        {
            _window = window ?? throw new ArgumentNullException(nameof(window));
        }

        public bool CanHandle(string method) =>
            method.StartsWith("app.", StringComparison.Ordinal) ||
            method.StartsWith("window.", StringComparison.Ordinal);

        public Task<object> HandleAsync(string method, JsonElement? args, BridgeExecutionContext ctx)
        {
            switch (method)
            {
                case "app.getInfo":
                {
                    var ver = typeof(AppWindowBridgeHandler).Assembly.GetName().Version?.ToString(3) ?? "0.1.0";
                    return Task.FromResult<object>(new
                    {
                        name = "Cinderella",
                        displayName = "Cinderella",
                        version = ver,
                        isElevated = ctx.IsElevated,
                        configDir = LauncherPaths.ConfigDir,
                        repositoryUrl = "https://github.com/carrotluo5/Cinderella"
                    });
                }

                case "app.openExternal":
                {
                    var url = BridgeArgReader.RequireString(args, "url");
                    ctx.OpenUrl(url);
                    return Task.FromResult<object>(new { ok = true });
                }

                case "app.openDataFolder":
                    ctx.OpenFolder(LauncherPaths.ConfigDir);
                    return Task.FromResult<object>(new { ok = true });

                case "window.drag":
                    _window.BeginWindowDrag();
                    return Task.FromResult<object>(new { ok = true });

                case "window.minimize":
                    _window.MinimizeWindow();
                    return Task.FromResult<object>(new { ok = true });

                case "window.close":
                    _window.RequestCloseOrHide();
                    return Task.FromResult<object>(new { ok = true });

                case "window.setOverlayMode":
                    _window.SetOverlayMode(BridgeArgReader.GetBool(args, "active") ?? false);
                    return Task.FromResult<object>(new { ok = true });

                default:
                    throw new NotSupportedException($"Unknown app/window RPC method: {method}");
            }
        }
    }
}
