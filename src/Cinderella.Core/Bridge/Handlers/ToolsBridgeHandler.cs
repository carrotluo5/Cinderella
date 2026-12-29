using System;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Services;
using LauncherKit.Core.Bridge;

namespace Cinderella.Core.Bridge.Handlers
{
    public sealed class ToolsBridgeHandler : IBridgeMethodHandler<BridgeExecutionContext>
    {
        public bool CanHandle(string method) =>
            method.StartsWith("tools.", StringComparison.Ordinal);

        public async Task<object> HandleAsync(string method, JsonElement? args, BridgeExecutionContext ctx)
        {
            switch (method)
            {
                case "tools.list":
                    return ToolCatalogService.ListTools();

                case "tools.probeWebsite":
                    return await WebsiteIconService.ProbeWebsiteAsync(BridgeArgReader.RequireString(args, "url")).ConfigureAwait(false);

                case "tools.pickAndImportIcon":
                {
                    var filePath = await ctx.PickFileAsync(
                        "选择自定义工具图标",
                        "图标与图片 (*.png;*.ico;*.jpg;*.jpeg;*.webp;*.gif;*.svg)|*.png;*.ico;*.jpg;*.jpeg;*.webp;*.gif;*.svg").ConfigureAwait(false);
                    if (string.IsNullOrWhiteSpace(filePath))
                        return null;
                    return await Task.Run(() => WebsiteIconService.ImportLocalIcon(filePath)).ConfigureAwait(false);
                }

                case "tools.add":
                {
                    var name = BridgeArgReader.RequireString(args, "name").Trim();
                    var rawUrl = BridgeArgReader.RequireString(args, "url").Trim();
                    var normalizedUrl = WebsiteIconService.NormalizeHttpUrl(rawUrl);
                    var rawServerId = (BridgeArgReader.GetString(args, "serverId") ?? "").Trim().ToLowerInvariant();
                    var serverId = ServerCatalog.Find(rawServerId)?.ServerId ?? "";
                    var localIconPath = BridgeArgReader.GetString(args, "localIconPath");
                    var preFetchedIconPath = BridgeArgReader.GetString(args, "preFetchedIconPath");
                    var insertIndex = BridgeArgReader.GetInt(args, "insertIndex");

                    var resolvedIconPath = await ToolCatalogService.ResolveIconPathForAddAsync(
                        normalizedUrl, localIconPath, preFetchedIconPath).ConfigureAwait(false);

                    return await ctx.RunPreferenceAsync(() =>
                        ToolCatalogService.AddToolEntry(name, normalizedUrl, serverId, resolvedIconPath, insertIndex)).ConfigureAwait(false);
                }

                case "tools.delete":
                {
                    var id = BridgeArgReader.RequireString(args, "id");
                    return await ctx.RunPreferenceAsync(() => ToolCatalogService.DeleteTool(id)).ConfigureAwait(false);
                }

                case "tools.setVisible":
                {
                    var id = BridgeArgReader.RequireString(args, "id");
                    var visible = BridgeArgReader.GetBool(args, "visible") ?? true;
                    var insertIndex = BridgeArgReader.GetInt(args, "insertIndex");
                    var rawServerId = (BridgeArgReader.GetString(args, "serverId") ?? "").Trim().ToLowerInvariant();
                    var serverId = ServerCatalog.Find(rawServerId)?.ServerId ?? "";

                    return await ctx.RunPreferenceAsync(() =>
                        ToolCatalogService.SetVisible(id, visible, serverId, insertIndex)).ConfigureAwait(false);
                }

                case "tools.refreshIcon":
                {
                    var id = BridgeArgReader.RequireString(args, "id");
                    var url = ToolCatalogService.RequireCustomToolUrl(id);
                    var probed = await WebsiteIconService.ProbeWebsiteAsync(url).ConfigureAwait(false);
                    return await ctx.RunPreferenceAsync(() =>
                        ToolCatalogService.ApplyRefreshedIcon(id, probed.IconPath)).ConfigureAwait(false);
                }

                case "tools.reorder":
                {
                    var ids = BridgeArgReader.GetStringList(args, "orderedIds");
                    return await ctx.RunPreferenceAsync(() => ToolCatalogService.Reorder(ids)).ConfigureAwait(false);
                }

                case "tools.reset":
                {
                    var rawServerId = (BridgeArgReader.GetString(args, "serverId") ?? "").Trim().ToLowerInvariant();
                    var serverId = ServerCatalog.Find(rawServerId)?.ServerId;
                    return await ctx.RunPreferenceAsync(() => ToolCatalogService.Reset(serverId)).ConfigureAwait(false);
                }

                default:
                    throw new NotSupportedException($"Unknown tools RPC method: {method}");
            }
        }
    }
}
