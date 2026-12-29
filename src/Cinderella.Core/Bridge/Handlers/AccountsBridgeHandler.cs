using System;
using System.Text.Json;
using System.Threading.Tasks;
using Cinderella.Core.Services;
using LauncherKit.Core.Bridge;

namespace Cinderella.Core.Bridge.Handlers
{
    public sealed class AccountsBridgeHandler : IBridgeMethodHandler<BridgeExecutionContext>
    {
        public bool CanHandle(string method) => method.StartsWith("accounts.", StringComparison.Ordinal);

        public async Task<object> HandleAsync(string method, JsonElement? args, BridgeExecutionContext ctx)
        {
            var serverId = BridgeArgReader.RequireString(args, "serverId");
            switch (method)
            {
                case "accounts.getState":
                    return await Task.Run(() => HeSdkAccountService.GetState(serverId)).ConfigureAwait(false);

                case "accounts.add":
                    return await ctx.RunPreferenceAsync(() =>
                        HeSdkAccountService.AddSlot(serverId, BridgeArgReader.RequireString(args, "remark"))).ConfigureAwait(false);

                case "accounts.importActive":
                    return await HeSdkAccountService.ImportActiveAccountAsync(
                        serverId, BridgeArgReader.GetString(args, "remark")).ConfigureAwait(false);

                case "accounts.backup":
                    return await HeSdkAccountService.BackupCurrentToSlotAsync(
                        serverId, BridgeArgReader.RequireString(args, "accountId")).ConfigureAwait(false);

                case "accounts.apply":
                    return await HeSdkAccountService.ApplySnapshotAsync(
                        serverId,
                        BridgeArgReader.RequireString(args, "accountId"),
                        BridgeArgReader.GetBool(args, "setAsDefault") ?? true).ConfigureAwait(false);

                case "accounts.prepareNewLogin":
                    return await HeSdkAccountService.PrepareNewAccountLoginAsync(serverId).ConfigureAwait(false);

                case "accounts.rename":
                    return await ctx.RunPreferenceAsync(() =>
                        HeSdkAccountService.RenameSlot(
                            serverId,
                            BridgeArgReader.RequireString(args, "accountId"),
                            BridgeArgReader.RequireString(args, "remark"))).ConfigureAwait(false);

                case "accounts.setEnabled":
                    return await ctx.RunPreferenceAsync(() =>
                        HeSdkAccountService.SetEnabled(
                            serverId,
                            BridgeArgReader.RequireString(args, "accountId"),
                            BridgeArgReader.GetBool(args, "enabled") ?? true)).ConfigureAwait(false);

                case "accounts.setDefault":
                    return await ctx.RunPreferenceAsync(() =>
                        HeSdkAccountService.SetDefault(
                            serverId,
                            BridgeArgReader.RequireString(args, "accountId"))).ConfigureAwait(false);

                case "accounts.delete":
                    return await ctx.RunPreferenceAsync(() =>
                        HeSdkAccountService.DeleteSlot(
                            serverId,
                            BridgeArgReader.RequireString(args, "accountId"))).ConfigureAwait(false);

                case "accounts.reorder":
                    return await ctx.RunPreferenceAsync(() =>
                        HeSdkAccountService.Reorder(serverId, BridgeArgReader.GetStringList(args, "orderedIds"))).ConfigureAwait(false);

                default:
                    throw new NotSupportedException($"Unknown account RPC method: {method}");
            }
        }
    }
}
