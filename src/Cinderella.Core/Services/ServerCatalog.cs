using System;
using System.Collections.Generic;
using System.Linq;

namespace Cinderella.Core.Services
{
    public sealed class ServerDefinition
    {
        public string ServerId { get; init; } = "";
        public string DisplayName { get; init; } = "";
        public string ShortLabel { get; init; } = "";
        public string RegionCode { get; init; } = "";
        public string LauncherFolderName { get; init; } = "";
        public string LauncherExeName { get; init; } = "";
        public string UpdaterPrefix { get; init; } = "";
        public string SavedHeSdkRelativePath { get; init; } = "";
        public string ExpectedRegion { get; init; } = "";
        public string SubPlatform { get; init; } = "";
        public string TemplateVirtualHost { get; init; } = "";
        public string RegistryKeyName { get; init; } = "";
    }

    public static class ServerCatalog
    {
        public const string CnId = "cn";
        public const string GlobalId = "global";
        public const string GameShellExeName = "SilverPalaceClient.exe";
        public const string ShippingExeName = "SilverPalaceClient-Win64-Shipping.exe";
        public const string LauncherBootstrapExeName = "Launcher.exe";

        public static readonly ServerDefinition Cn = new()
        {
            ServerId = CnId,
            DisplayName = "白银之城 · 国服",
            ShortLabel = "国服",
            RegionCode = "CN",
            LauncherFolderName = "SilverPalaceLauncherCN",
            LauncherExeName = "SilverPalaceLauncherCN.exe",
            UpdaterPrefix = "SilverPalaceLauncherCN_",
            SavedHeSdkRelativePath = @"SilverPalace\Saved\HeSDK",
            ExpectedRegion = "cn_release",
            SubPlatform = "windows_release",
            TemplateVirtualHost = "tpl-cn.cinderella.local",
            RegistryKeyName = "SilverPalaceLauncherCN"
        };

        public static readonly ServerDefinition Global = new()
        {
            ServerId = GlobalId,
            DisplayName = "Silver Palace · 国际服",
            ShortLabel = "国际服",
            RegionCode = "GL",
            LauncherFolderName = "SilverPalaceLauncherGlobal",
            LauncherExeName = "SilverPalaceLauncherGlobal.exe",
            UpdaterPrefix = "SilverPalaceLauncherGlobal_",
            SavedHeSdkRelativePath = @"SilverPalace\Saved\HeSDKGlobal",
            ExpectedRegion = "glb_release",
            SubPlatform = "",
            TemplateVirtualHost = "tpl-global.cinderella.local",
            RegistryKeyName = "SilverPalaceLauncherGlobal"
        };

        public static readonly IReadOnlyList<ServerDefinition> All = new[] { Cn, Global };

        public static ServerDefinition GetRequired(string serverId)
        {
            var match = All.FirstOrDefault(s => string.Equals(s.ServerId, serverId, StringComparison.OrdinalIgnoreCase));
            if (match == null)
                throw new ArgumentException($"未知的区服标识：{serverId}", nameof(serverId));
            return match;
        }

        public static ServerDefinition Find(string serverId) =>
            All.FirstOrDefault(s => string.Equals(s.ServerId, serverId, StringComparison.OrdinalIgnoreCase));
    }
}
