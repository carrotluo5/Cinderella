using System;
using System.Collections.Generic;

namespace Cinderella.Core.Models
{
    public sealed class AppConfig
    {
        public int SchemaVersion { get; set; } = 1;
        public List<ServerEntry> Servers { get; set; } = new();
        public List<QuickToolEntry> Tools { get; set; } = new();
        public UiPreferences Preferences { get; set; } = new();
    }

    public sealed class ServerEntry
    {
        public string ServerId { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string GameRootPath { get; set; } = "";
        public string LauncherRootPath { get; set; } = "";
        public string LaunchMode { get; set; } = "direct";
        public string CustomLaunchArgs { get; set; } = "";
        public string GraphicsApi { get; set; } = "auto";
        public string CustomMediaPath { get; set; } = "";
        public bool AccountSwitchEnabled { get; set; } = true;
        public string DefaultAccountId { get; set; } = "";
        public string DeviceUdidOverride { get; set; } = "";
        public List<AccountSlot> Accounts { get; set; } = new();
    }

    public sealed class AccountSlot
    {
        public string Id { get; set; } = "";
        public string Remark { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public bool HasSnapshot { get; set; }
        public string SdkUidHash { get; set; } = "";
        public string ChannelUid { get; set; } = "";
        public string Nickname { get; set; } = "";
        public string ChannelName { get; set; } = "";
        public string GameServerId { get; set; } = "";
        public string RoleId { get; set; } = "";
        public long UserLoginTime { get; set; }
        public long ExpireTime { get; set; }
        public string LastCapturedAt { get; set; } = "";
    }

    public sealed class UiPreferences
    {
        public string SelectedServerId { get; set; } = "cn";
        public string AccentMode { get; set; } = "server";
        public bool CloseToTray { get; set; }
        public bool ShowTrayIcon { get; set; } = true;
        public bool HideToTrayOnLaunch { get; set; }
        public bool CloseAfterLaunch { get; set; }
        public bool LowResourceMode { get; set; }
        public bool RequireAdminOnStartup { get; set; }
        public bool AutoRefreshAccountOnExit { get; set; } = true;
        public bool UseUpdateMirror { get; set; } = true;
        public string AdapterMacCache { get; set; } = "";
    }

    public sealed class QuickToolEntry
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Url { get; set; } = "";
        public bool BuiltIn { get; set; }
        public bool Visible { get; set; } = true;
        public string IconKey { get; set; } = "";
        public string CustomIconFile { get; set; } = "";
        public string ServerId { get; set; } = "";
    }

    public sealed class ServerSummaryDto
    {
        public string ServerId { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string ShortLabel { get; set; } = "";
        public string RegionCode { get; set; } = "";
        public string GameRootPath { get; set; } = "";
        public string LauncherRootPath { get; set; } = "";
        public string LauncherExePath { get; set; } = "";
        public string VersionedLauncherExePath { get; set; } = "";
        public string ShippingExePath { get; set; } = "";
        public string PackageVersion { get; set; } = "";
        public string HotfixVersion { get; set; } = "";
        public string GameRegion { get; set; } = "";
        public string GameEnvironment { get; set; } = "";
        public string InstallDate { get; set; } = "";
        public string LaunchMode { get; set; } = "direct";
        public string GraphicsApi { get; set; } = "auto";
        public string CustomLaunchArgs { get; set; } = "";
        public string CustomMediaPath { get; set; } = "";
        public string CustomMediaUrl { get; set; } = "";
        public string CustomMediaType { get; set; } = "";
        public bool AccountSwitchEnabled { get; set; } = true;
        public string DefaultAccountId { get; set; } = "";
        public string DeviceUdidOverride { get; set; } = "";
        public bool IsInstalled { get; set; }
        public bool HasOfficialLauncher { get; set; }
        public bool IsRunning { get; set; }
        public bool CanStop { get; set; }
        public int ProcessId { get; set; }
        public double TotalPlaytimeHours { get; set; }
        public double WeekPlaytimeHours { get; set; }
        public double TodayPlaytimeHours { get; set; }
    }

    public sealed class DetectedHeSdkAccountDto
    {
        public string Source { get; set; } = "";
        public string SdkUidHash { get; set; } = "";
        public string Nickname { get; set; } = "";
        public string ChannelName { get; set; } = "";
        public string GameServerId { get; set; } = "";
        public string RoleId { get; set; } = "";
        public long UserLoginTime { get; set; }
        public long ExpireTime { get; set; }
        public bool IsExpired { get; set; }
        public string MatchedSlotId { get; set; } = "";
        public string FileName { get; set; } = "";
    }

    public sealed class AccountInfoDto
    {
        public string Id { get; set; } = "";
        public string Remark { get; set; } = "";
        public bool Enabled { get; set; }
        public bool IsDefault { get; set; }
        public bool IsActiveNow { get; set; }
        public bool HasSnapshot { get; set; }
        public string SdkUidHash { get; set; } = "";
        public string Nickname { get; set; } = "";
        public string ChannelName { get; set; } = "";
        public string GameServerId { get; set; } = "";
        public string RoleId { get; set; } = "";
        public long UserLoginTime { get; set; }
        public long ExpireTime { get; set; }
        public bool IsExpired { get; set; }
        public string LastCapturedAt { get; set; } = "";
    }

    public sealed class AccountStateDto
    {
        public string ServerId { get; set; } = "";
        public bool Enabled { get; set; }
        public bool SdkDirExists { get; set; }
        public bool HasMasterKey { get; set; }
        public bool IsGameRunning { get; set; }
        public string DefaultAccountId { get; set; } = "";
        public string ActiveSlotId { get; set; } = "";
        public string InspectionError { get; set; } = "";
        public DetectedHeSdkAccountDto ActiveDetected { get; set; }
        public List<DetectedHeSdkAccountDto> CachedDetected { get; set; } = new();
        public List<AccountInfoDto> Accounts { get; set; } = new();
    }

    public sealed class TemplateCarouselItemDto
    {
        public string ImageUrl { get; set; } = "";
        public string Link { get; set; } = "";
        public int Sort { get; set; }
    }

    public sealed class TemplateNoticeItemDto
    {
        public string Title { get; set; } = "";
        public string Date { get; set; } = "";
        public string Link { get; set; } = "";
        public string Kind { get; set; } = "";
    }

    public sealed class TemplateSocialItemDto
    {
        public string Name { get; set; } = "";
        public string Url { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public string QrCodeUrl { get; set; } = "";
    }

    public sealed class ServerTemplateDto
    {
        public string ServerId { get; set; } = "";
        public string Language { get; set; } = "";
        public string HeroImageUrl { get; set; } = "";
        public string RechargeUrl { get; set; } = "";
        public List<TemplateCarouselItemDto> Carousel { get; set; } = new();
        public List<TemplateNoticeItemDto> Activities { get; set; } = new();
        public List<TemplateNoticeItemDto> Announcements { get; set; } = new();
        public List<TemplateSocialItemDto> SocialLinks { get; set; } = new();
    }

    public sealed class DailyPlaytimePointDto
    {
        public string Date { get; set; } = "";
        public double Seconds { get; set; }
    }

    public sealed class PlaytimeStatsDto
    {
        public string ServerId { get; set; } = "";
        public double TodaySeconds { get; set; }
        public double WeekSeconds { get; set; }
        public double MonthSeconds { get; set; }
        public double TotalSeconds { get; set; }
        public List<DailyPlaytimePointDto> Days { get; set; } = new();
    }

    public sealed class QuickToolDto
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Url { get; set; } = "";
        public bool BuiltIn { get; set; }
        public bool Visible { get; set; }
        public string IconKey { get; set; } = "";
        public string CustomIconUrl { get; set; } = "";
        public string ServerId { get; set; } = "";
    }

    public sealed class WebsiteIconProbeDto
    {
        public string NormalizedUrl { get; set; } = "";
        public string SuggestedName { get; set; } = "";
        public string IconUrl { get; set; } = "";
        public string IconPath { get; set; } = "";
        public string Source { get; set; } = "none";
    }

    public sealed class ImportedToolIconDto
    {
        public string IconPath { get; set; } = "";
        public string IconUrl { get; set; } = "";
    }
}
