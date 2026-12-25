using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Cinderella.Core.Models;

namespace Cinderella.Core.Services
{
    public sealed class PlaytimeData
    {
        public Dictionary<string, Dictionary<string, double>> DailySeconds { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public static class PlaytimeService
    {
        private static readonly object Sync = new();
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true
        };

        public static void AddSeconds(string serverId, double seconds, DateTime? localNow = null)
        {
            if (string.IsNullOrWhiteSpace(serverId) || seconds <= 0) return;
            var dateKey = (localNow ?? DateTime.Now).ToString("yyyy-MM-dd");
            lock (Sync)
            {
                var data = LoadUnlocked();
                if (!data.DailySeconds.TryGetValue(serverId, out var perDay))
                {
                    perDay = new Dictionary<string, double>(StringComparer.Ordinal);
                    data.DailySeconds[serverId] = perDay;
                }
                perDay[dateKey] = perDay.TryGetValue(dateKey, out var existing) ? existing + seconds : seconds;
                SaveUnlocked(data);
            }
        }

        public static PlaytimeStatsDto GetStats(string serverId, int rangeDays = 7, DateTime? localNow = null)
        {
            var clampedDays = rangeDays <= 7 ? 7 : 30;
            var today = (localNow ?? DateTime.Now).Date;
            var diffFromMonday = ((int)today.DayOfWeek + 6) % 7;
            var weekStart = today.AddDays(-diffFromMonday);
            var monthStart = new DateTime(today.Year, today.Month, 1);

            Dictionary<string, double> perDay;
            lock (Sync)
            {
                var data = LoadUnlocked();
                perDay = data.DailySeconds.TryGetValue(serverId ?? "", out var found)
                    ? new Dictionary<string, double>(found, StringComparer.Ordinal)
                    : new Dictionary<string, double>(StringComparer.Ordinal);
            }

            double todaySec = 0, weekSec = 0, monthSec = 0, totalSec = 0;
            foreach (var (dateKey, sec) in perDay)
            {
                if (sec <= 0) continue;
                totalSec += sec;
                if (DateTime.TryParseExact(dateKey, "yyyy-MM-dd", null, System.Globalization.DateTimeStyles.None, out var day))
                {
                    if (day == today) todaySec += sec;
                    if (day >= weekStart && day <= today) weekSec += sec;
                    if (day >= monthStart && day <= today) monthSec += sec;
                }
            }

            var days = new List<DailyPlaytimePointDto>(clampedDays);
            for (var i = clampedDays - 1; i >= 0; i--)
            {
                var d = today.AddDays(-i);
                var key = d.ToString("yyyy-MM-dd");
                days.Add(new DailyPlaytimePointDto
                {
                    Date = key,
                    Seconds = perDay.TryGetValue(key, out var val) ? Math.Round(val, 1) : 0
                });
            }

            return new PlaytimeStatsDto
            {
                ServerId = serverId ?? "",
                TodaySeconds = Math.Round(todaySec, 1),
                WeekSeconds = Math.Round(weekSec, 1),
                MonthSeconds = Math.Round(monthSec, 1),
                TotalSeconds = Math.Round(totalSec, 1),
                Days = days
            };
        }

        private static PlaytimeData LoadUnlocked()
        {
            var path = LauncherPaths.PlaytimeFilePath;
            if (!File.Exists(path)) return new PlaytimeData();
            try
            {
                return JsonSerializer.Deserialize<PlaytimeData>(File.ReadAllText(path, Encoding.UTF8), JsonOptions) ?? new PlaytimeData();
            }
            catch (Exception ex)
            {
                LogHelper.LogError(ex, "PlaytimeService.Load");
                var bak = path + ".bak";
                if (File.Exists(bak))
                {
                    try
                    {
                        return JsonSerializer.Deserialize<PlaytimeData>(File.ReadAllText(bak, Encoding.UTF8), JsonOptions) ?? new PlaytimeData();
                    }
                    catch { }
                }
                return new PlaytimeData();
            }
        }

        private static void SaveUnlocked(PlaytimeData data)
        {
            ConfigStore.WriteAtomicWithBackup(LauncherPaths.PlaytimeFilePath, JsonSerializer.Serialize(data, JsonOptions));
        }
    }
}
