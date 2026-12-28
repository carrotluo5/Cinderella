using System;
using System.Threading.Tasks;
using KitResourcePolicy = LauncherKit.Core.WebView.WebViewResourcePolicy;

namespace Cinderella.Core.Services
{
    public sealed class WebViewResourcePolicy : IDisposable
    {
        private readonly KitResourcePolicy _inner = new();

        public bool ShouldSuspend => _inner.ShouldSuspend;

        public Task ApplyAsync(
            bool hiddenToTray, bool minimized, bool enabled, bool gameRunning,
            Func<Task<bool>> trySuspend, Action resume) =>
            _inner.ApplyAsync(hiddenToTray, minimized, enabled, gameRunning, trySuspend, resume);

        public void Dispose() => _inner.Dispose();
    }
}
