using LifeHub.DataAccessLayer;
using LifeHub.Models.LifestyleManagement;
using LifeHub.Models.ViewModels.LifestyleManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.LifestyleManagement;

public sealed class LifestyleService
{
    private readonly ApplicationDbContext _context;

    public LifestyleService(ApplicationDbContext context) => _context = context;

    public async Task<LifeOverviewViewModel> GetOverviewAsync(int userId, DateOnly day, DateOnly today)
    {
        day = day <= today.AddDays(14) ? day : today;
        var logs = await LoadLogsAsync(userId, day.AddDays(-35), day);
        var sleep = SleepStats(logs, day, await LastSleepFallbackAsync(userId, logs, day));
        var activity = ActivityStats(logs, day);
        var scheduled = new List<LifePlan>();
        return new LifeOverviewViewModel
        {
            Date = day,
            IsToday = day == today,
            PrevKey = day.AddDays(-1).ToString("yyyy-MM-dd"),
            NextKey = day < today.AddDays(14) ? day.AddDays(1).ToString("yyyy-MM-dd") : null,
            LastSleepMinutes = sleep.LastMinutes,
            LastSleepNote = sleep.LastNote,
            ActivityMinutes = activity.TodayMinutes,
            ActivityNote = activity.TodayMinutes > 0 ? "Đã ghi nhận" : "Chưa ghi nhận",
            PlanDone = 0,
            PlanScheduled = 0,
            TodayPlans = scheduled,
            Sleep = sleep,
            Activity = activity,
            Recent = logs.Where(l => (l.PhysicalActivityMinutes ?? 0) > 0)
                .OrderByDescending(l => l.LogDate).Take(5).Select(ActivityItem).ToList(),
            PlanOptions = new List<LifePlanOption>()
        };
    }

    public async Task<LifeSleepPageViewModel> GetSleepPageAsync(int userId, DateOnly today, string? range)
    {
        var normalizedRange = range is "7" or "90" ? range : "30";
        var days = int.Parse(normalizedRange);
        var logs = await LoadLogsAsync(userId, today.AddDays(-Math.Max(35, days)), today);
        var from = today.AddDays(-(days - 1));
        var items = logs.Where(l => l.LogDate >= from && SleepMinutes(l).HasValue)
            .OrderByDescending(l => l.LogDate).Select(SleepItem).ToList();
        return new LifeSleepPageViewModel
        {
            Range = normalizedRange,
            Stats = SleepStats(logs, today, await LastSleepFallbackAsync(userId, logs, today)),
            TotalInRange = items.Count,
            Items = items
        };
    }

    public async Task<LifeActivityPageViewModel> GetActivityPageAsync(
        int userId, DateOnly today, string? range, string? category)
    {
        var normalizedRange = range is "7" or "90" ? range : "30";
        var days = int.Parse(normalizedRange);
        var normalizedCategory = LifeCategory.All.Any(c => c.Key == category) ? category! : "all";
        var logs = await LoadLogsAsync(userId, today.AddDays(-Math.Max(35, days)), today);
        var from = today.AddDays(-(days - 1));
        var items = logs.Where(l => l.LogDate >= from && (l.PhysicalActivityMinutes ?? 0) > 0)
            .OrderByDescending(l => l.LogDate).Select(ActivityItem)
            .Where(a => normalizedCategory == "all" || a.CategoryKey == normalizedCategory).ToList();
        return new LifeActivityPageViewModel
        {
            Range = normalizedRange,
            Category = normalizedCategory,
            Stats = ActivityStats(logs, today),
            TotalInRange = items.Count,
            Items = items,
            PlanOptions = new List<LifePlanOption>()
        };
    }

    /// <summary>
    /// Kế hoạch chưa có bảng/entitiy trong schema hiện tại. Trả trang rỗng để không hiển thị dữ liệu mẫu.
    /// </summary>
    public Task<LifePlanPageViewModel> GetPlanPageAsync(int? selectedId) =>
        Task.FromResult(new LifePlanPageViewModel
        {
            TotalCount = 0,
            ActiveCount = 0,
            PausedCount = 0,
            ActivityCount = 0,
            Plans = new List<LifePlan>(),
            Selected = null
        });

    private Task<List<LifestyleLog>> LoadLogsAsync(int userId, DateOnly from, DateOnly to) =>
        _context.LifestyleLogs.AsNoTracking()
            .Where(l => l.UserId == userId && l.LogDate >= from && l.LogDate <= to)
            .OrderBy(l => l.LogDate).ToListAsync();

    private async Task<LifestyleLog?> LastSleepFallbackAsync(int userId, List<LifestyleLog> logs, DateOnly day)
    {
        if (logs.Any(l => l.LogDate <= day && SleepMinutes(l).HasValue)) return null;
        return await _context.LifestyleLogs.AsNoTracking()
            .Where(l => l.UserId == userId && l.LogDate <= day &&
                        (l.SleepHours != null || (l.BedTime != null && l.WakeTime != null)))
            .OrderByDescending(l => l.LogDate).FirstOrDefaultAsync();
    }

    private static int? SleepMinutes(LifestyleLog log)
    {
        if (log.SleepHours.HasValue) return (int)Math.Round(log.SleepHours.Value * 60);
        if (!log.BedTime.HasValue || !log.WakeTime.HasValue) return null;
        var minutes = (log.WakeTime.Value.ToTimeSpan() - log.BedTime.Value.ToTimeSpan()).TotalMinutes;
        if (minutes <= 0) minutes += 1440;
        return (int)minutes;
    }

    private static LifeSleepItem SleepItem(LifestyleLog log) => new()
    {
        Id = log.Id, Date = log.LogDate, Bed = log.BedTime, Wake = log.WakeTime,
        Minutes = SleepMinutes(log), Quality = log.SleepQuality, Notes = log.Notes ?? ""
    };

    private static LifeActivityItem ActivityItem(LifestyleLog log) => new()
    {
        Id = log.Id,
        Date = log.LogDate,
        Name = string.IsNullOrWhiteSpace(log.ActivityType) ? "Hoạt động thể chất" : log.ActivityType!.Trim(),
        CategoryKey = LifeCategory.FromText(log.ActivityType),
        Minutes = log.PhysicalActivityMinutes ?? 0,
        Notes = log.Notes ?? ""
    };

    private static string AvgClock(IEnumerable<TimeOnly> times, int wrapBefore)
    {
        var minutes = times.Select(t =>
        {
            var value = t.Hour * 60 + t.Minute;
            return value < wrapBefore ? value + 1440 : value;
        }).ToList();
        return minutes.Count == 0 ? "—" : LifeFmt.Clock((int)Math.Round(minutes.Average()));
    }

    private static LifeSleepStats SleepStats(List<LifestyleLog> logs, DateOnly day, LifestyleLog? fallbackLast)
    {
        var withSleep = logs.Where(l => l.LogDate <= day && SleepMinutes(l).HasValue)
            .OrderByDescending(l => l.LogDate).ToList();
        var last = withSleep.FirstOrDefault() ?? fallbackLast;
        var window = Enumerable.Range(0, 7).Select(i => day.AddDays(i - 6)).ToList();
        var byDay = withSleep.ToDictionary(l => l.LogDate);
        var stats = new LifeSleepStats();
        if (last != null)
        {
            stats.LastMinutes = SleepMinutes(last);
            stats.LastNote = last.LogDate == day.AddDays(-1) ? "Đêm qua" : $"Đêm {last.LogDate:dd/MM}";
        }

        foreach (var date in window)
        {
            byDay.TryGetValue(date, out var log);
            var minutes = log == null ? null : SleepMinutes(log);
            stats.Bars.Add(new LifeSleepBar
            {
                Label = date.ToString("dd/MM"), Minutes = minutes, IsToday = date == day,
                Percent = minutes.HasValue ? Math.Min(100, (int)Math.Round(minutes.Value * 100d / 600)) : 0
            });

            var span = new LifeSleepSpan { Label = date.ToString("dd/MM") };
            if (log?.BedTime is { } bed && minutes.HasValue)
            {
                var bedMinutes = bed.Hour * 60 + bed.Minute;
                var left = ((bedMinutes - 1200) % 1440 + 1440) % 1440;
                var width = Math.Min(minutes.Value, 960 - Math.Min(left, 960));
                span.HasData = true;
                span.LeftPercent = Math.Round(Math.Min(left, 960) * 100d / 960, 1);
                span.WidthPercent = Math.Round(Math.Max(width, 10) * 100d / 960, 1);
                span.BedLabel = LifeFmt.Clock(log.BedTime);
                span.WakeLabel = log.WakeTime.HasValue ? LifeFmt.Clock(log.WakeTime) : LifeFmt.Clock(bedMinutes + minutes.Value);
            }
            stats.Spans.Add(span);
        }

        var recorded = window.Where(byDay.ContainsKey).Select(date => byDay[date]).ToList();
        stats.RecordedDays = recorded.Count;
        stats.AverageMinutes = recorded.Count == 0 ? null : (int)Math.Round(recorded.Average(l => SleepMinutes(l)!.Value));
        stats.AverageBed = AvgClock(recorded.Where(l => l.BedTime.HasValue).Select(l => l.BedTime!.Value), 720);
        stats.AverageWake = AvgClock(recorded.Where(l => l.WakeTime.HasValue).Select(l => l.WakeTime!.Value), 0);
        return stats;
    }

    private static LifeActivityStats ActivityStats(List<LifestyleLog> logs, DateOnly day)
    {
        int Minutes(LifestyleLog log) => log.PhysicalActivityMinutes ?? 0;
        var weekStart = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        var elapsed = day.DayNumber - weekStart.DayNumber;
        var lastWeekStart = weekStart.AddDays(-7);
        var week = logs.Where(l => l.LogDate >= weekStart && l.LogDate <= day && Minutes(l) > 0).ToList();
        var lastWeek = logs.Where(l => l.LogDate >= lastWeekStart && l.LogDate <= lastWeekStart.AddDays(elapsed)).Sum(Minutes);
        var thisWeek = week.Sum(Minutes);
        var stats = new LifeActivityStats
        {
            TodayMinutes = logs.Where(l => l.LogDate == day).Sum(Minutes),
            WeekMinutes = thisWeek,
            WeekSessions = week.Count
        };
        var latest = logs.Where(l => l.LogDate <= day && Minutes(l) > 0).OrderByDescending(l => l.LogDate).FirstOrDefault();
        if (latest != null)
        {
            var item = ActivityItem(latest);
            stats.LatestName = item.Name;
            stats.LatestNote = $"{item.DurationLabel} · {(latest.LogDate == day ? "hôm nay" : latest.LogDate.ToString("dd/MM"))}";
        }

        var days = Enumerable.Range(0, 7).Select(i => day.AddDays(i - 6)).ToList();
        var values = days.Select(d => logs.Where(l => l.LogDate == d).Sum(Minutes)).ToList();
        var scale = Math.Max(60, values.Max());
        for (var i = 0; i < days.Count; i++)
            stats.Bars.Add(new LifeDayBar
            {
                Label = days[i].ToString("dd/MM"), Minutes = values[i], IsToday = days[i] == day,
                Percent = (int)Math.Round(values[i] * 100d / scale)
            });

        var recent = logs.Where(l => l.LogDate > day.AddDays(-30) && l.LogDate <= day && Minutes(l) > 0)
            .Select(ActivityItem).ToList();
        var bands = LifeCategory.All.Select(category => new LifeBand
        {
            Key = category.Key,
            Label = category.Label,
            Minutes = recent.Where(a => a.CategoryKey == category.Key).Sum(a => a.Minutes),
            Sessions = recent.Count(a => a.CategoryKey == category.Key)
        }).Where(b => b.Minutes > 0).OrderByDescending(b => b.Minutes).ToList();
        var top = bands.Count == 0 ? 1 : bands.Max(b => b.Minutes);
        foreach (var band in bands) band.Percent = (int)Math.Round(band.Minutes * 100d / top);
        stats.Bands = bands;

        var peak = Math.Max(1, Math.Max(thisWeek, lastWeek));
        var difference = thisWeek - lastWeek;
        stats.Compare = new LifeWeekCompare
        {
            ThisWeekMinutes = thisWeek,
            LastWeekMinutes = lastWeek,
            ThisPercent = (int)Math.Round(thisWeek * 100d / peak),
            LastPercent = (int)Math.Round(lastWeek * 100d / peak),
            DeltaTone = difference > 0 ? "up" : difference < 0 ? "down" : "flat",
            DeltaLabel = thisWeek == 0 && lastWeek == 0 ? "Chưa có dữ liệu để so sánh"
                : lastWeek == 0 ? "Tuần trước chưa có ghi nhận"
                : difference > 0 ? $"Tăng {LifeFmt.Duration(difference)} so với cùng kỳ tuần trước"
                : difference < 0 ? $"Giảm {LifeFmt.Duration(-difference)} so với cùng kỳ tuần trước"
                : "Bằng cùng kỳ tuần trước"
        };
        return stats;
    }

    // =====================================================================
    // THAO TÁC CRUD GIẤC NGỦ VÀ HOẠT ĐỘNG THỂ CHẤT (bảng lifestyle_logs)
    // =====================================================================
    public async Task<string?> SaveSleepAsync(
        int userId,
        int? id,
        DateOnly sleepDate,
        TimeOnly bedTime,
        TimeOnly wakeTime,
        int? sleepQuality,
        string? notes)
    {
        var mins = (wakeTime.ToTimeSpan() - bedTime.ToTimeSpan()).TotalMinutes;
        if (mins <= 0) mins += 1440;
        if (mins is < 15 or > 1440)
            return "Thời lượng giấc ngủ không hợp lệ (kiểm tra giờ đi ngủ và giờ thức dậy).";

        if (sleepQuality.HasValue && sleepQuality.Value is < 1 or > 5)
            return "Chất lượng giấc ngủ phải từ 1 đến 5.";

        var cleanNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (cleanNotes != null && cleanNotes.Length > 255) cleanNotes = cleanNotes[..255];

        LifestyleLog? log = null;
        if (id.HasValue && id.Value > 0)
        {
            log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == id.Value && l.UserId == userId);
            if (log == null) return "Không tìm thấy bản ghi giấc ngủ cần sửa.";
        }
        else
        {
            log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.UserId == userId && l.LogDate == sleepDate);
        }

        if (log == null)
        {
            log = new LifestyleLog { UserId = userId, LogDate = sleepDate };
            _context.LifestyleLogs.Add(log);
        }

        log.LogDate = sleepDate;
        log.BedTime = bedTime;
        log.WakeTime = wakeTime;
        log.SleepHours = Math.Round((decimal)mins / 60m, 2);
        log.SleepQuality = sleepQuality;
        if (cleanNotes != null || id.HasValue) log.Notes = cleanNotes;

        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteSleepAsync(int userId, int id)
    {
        var log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == id && l.UserId == userId);
        if (log == null) return "Không tìm thấy bản ghi giấc ngủ cần xóa.";

        log.SleepHours = null;
        log.BedTime = null;
        log.WakeTime = null;
        log.SleepQuality = null;

        bool hasOtherData = log.PhysicalActivityMinutes.HasValue || log.WaterMl.HasValue || log.WeightKg.HasValue || log.MoodRate.HasValue || !string.IsNullOrWhiteSpace(log.ActivityType);
        if (!hasOtherData) _context.LifestyleLogs.Remove(log);

        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SaveActivityAsync(
        int userId,
        int? id,
        string? name,
        string? category,
        DateOnly activityDate,
        int durationMin,
        string? notes)
    {
        var trimmed = name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            return "Vui lòng nhập tên hoạt động.";
        if (trimmed.Length > 100)
            return "Tên hoạt động không được vượt quá 100 ký tự.";
        if (durationMin is < 1 or > 1440)
            return "Thời lượng hoạt động phải từ 1 đến 1440 phút.";

        var cleanNotes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (cleanNotes != null && cleanNotes.Length > 255) cleanNotes = cleanNotes[..255];

        LifestyleLog? log = null;
        if (id.HasValue && id.Value > 0)
        {
            log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == id.Value && l.UserId == userId);
            if (log == null) return "Không tìm thấy bản ghi hoạt động cần sửa.";
        }
        else
        {
            log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.UserId == userId && l.LogDate == activityDate && !l.PhysicalActivityMinutes.HasValue);
        }

        if (log == null)
        {
            log = new LifestyleLog { UserId = userId, LogDate = activityDate };
            _context.LifestyleLogs.Add(log);
        }

        log.LogDate = activityDate;
        log.ActivityType = trimmed;
        log.PhysicalActivityMinutes = durationMin;
        log.Notes = cleanNotes;

        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteActivityAsync(int userId, int id)
    {
        var log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == id && l.UserId == userId);
        if (log == null) return "Không tìm thấy hoạt động cần xóa.";

        log.PhysicalActivityMinutes = null;
        log.ActivityType = null;

        bool hasOtherData = log.SleepHours.HasValue || log.BedTime.HasValue || log.WakeTime.HasValue || log.WaterMl.HasValue || log.WeightKg.HasValue || log.MoodRate.HasValue;
        if (!hasOtherData) _context.LifestyleLogs.Remove(log);

        await _context.SaveChangesAsync();
        return null;
    }
}
