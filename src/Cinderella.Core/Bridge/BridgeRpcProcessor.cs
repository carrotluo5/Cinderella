using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Cinderella.Core.Services;
using KitRpcProcessor = LauncherKit.Core.Bridge.BridgeRpcProcessor<Cinderella.Core.Bridge.BridgeExecutionContext>;
using KitRpcResponse = LauncherKit.Core.Bridge.RpcResponse;

namespace Cinderella.Core.Bridge
{
    public sealed class BridgeRpcProcessor
    {
        private readonly KitRpcProcessor _inner;

        public BridgeRpcProcessor(BridgeExecutionContext context, IEnumerable<IBridgeMethodHandler> handlers)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (handlers == null) throw new ArgumentNullException(nameof(handlers));
            _inner = new KitRpcProcessor(context, handlers, context.JsonOptions, LogHelper.LogError);
        }

        public async Task<RpcResponse> ProcessJsonAsync(string rawJson)
        {
            var (response, _) = await ProcessRequestAsync(rawJson).ConfigureAwait(false);
            return response;
        }

        public async Task<(RpcResponse Response, string Method)> ProcessRequestAsync(string rawJson)
        {
            var (response, method) = await _inner.ProcessRequestAsync(rawJson).ConfigureAwait(false);
            return (ToResponse(response), method);
        }

        public string SerializeResponse(RpcResponse response) =>
            _inner.SerializeResponse(response == null
                ? null
                : new KitRpcResponse
                {
                    Id = response.Id,
                    Ok = response.Ok,
                    Data = response.Data,
                    Error = response.Error,
                    ErrorCode = response.ErrorCode,
                    ErrorData = response.ErrorData
                });

        public string SerializeEvent(string eventName, object payload) =>
            _inner.SerializeEvent(eventName, payload);

        private static RpcResponse ToResponse(KitRpcResponse response) =>
            response == null
                ? null
                : new RpcResponse
                {
                    Id = response.Id,
                    Ok = response.Ok,
                    Data = response.Data,
                    Error = response.Error,
                    ErrorCode = response.ErrorCode,
                    ErrorData = response.ErrorData
                };
    }
}
