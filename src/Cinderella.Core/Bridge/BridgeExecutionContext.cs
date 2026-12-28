using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Cinderella.Core.Bridge
{
    public sealed class BridgeExecutionContext
    {
        private readonly SemaphoreSlim _prefLock = new(1, 1);

        public JsonSerializerOptions JsonOptions { get; } = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true
        };

        public bool IsElevated { get; init; }
        public Action<string, object> EmitEvent { get; init; } = (_, _) => { };
        public Action<string> OpenUrl { get; init; } = _ => { };
        public Action<string> OpenFolder { get; init; } = _ => { };
        public Func<string, Task<string>> PickFolderAsync { get; init; } = _ => Task.FromResult<string>(null);
        public Func<string, string, Task<string>> PickFileAsync { get; init; } = (_, _) => Task.FromResult<string>(null);
        public Action<bool> ApplyTrayVisibility { get; init; } = _ => { };
        public Action<bool> ApplyLowResourceMode { get; init; } = _ => { };
        public Action ApplyHideToTrayOnLaunch { get; init; } = () => { };
        public Action ApplyCloseAfterLaunch { get; init; } = () => { };

        public async Task<T> RunPreferenceAsync<T>(Func<T> action)
        {
            await _prefLock.WaitAsync().ConfigureAwait(false);
            try { return await Task.Run(action).ConfigureAwait(false); }
            finally { _prefLock.Release(); }
        }
    }
}
