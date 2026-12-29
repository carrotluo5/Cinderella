using System;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Services;
using LauncherKit.Core.Bridge;

namespace Cinderella.Core.Bridge.Handlers
{
    public sealed class MediaNoticesBridgeHandler : IBridgeMethodHandler<BridgeExecutionContext>
    {
        public bool CanHandle(string method) =>
            method.StartsWith("media.", StringComparison.Ordinal) ||
            method.StartsWith("notices.", StringComparison.Ordinal);

        public async Task<object> HandleAsync(string method, JsonElement? args, BridgeExecutionContext ctx)
        {
            switch (method)
            {
                case "notices.getTemplate":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    return await Task.Run(() => SilverPalaceTemplateService.Load(serverId)).ConfigureAwait(false);
                }

                case "media.pickCustomBackground":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    var picked = await ctx.PickFileAsync(
                        "选择背景图片或视频",
                        "媒体文件|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif;*.mp4;*.webm;*.mkv|所有文件|*.*").ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(picked)) return null;
                    await Task.Run(() => MediaService.ImportCustomMedia(serverId, picked)).ConfigureAwait(false);
                    return GameProcessService.BuildServerSummary(serverId);
                }

                case "media.clearCustomBackground":
                {
                    var serverId = BridgeArgReader.RequireString(args, "serverId");
                    await Task.Run(() => MediaService.ClearCustomMedia(serverId)).ConfigureAwait(false);
                    return GameProcessService.BuildServerSummary(serverId);
                }

                default:
                    throw new NotSupportedException($"Unknown media/notices RPC method: {method}");
            }
        }
    }
}
