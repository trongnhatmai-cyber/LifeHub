using LifeHub.DataAccessLayer;
using LifeHub.Models.LifestyleManagement;
using LifeHub.Models.TimeManagement;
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
        var plans = await _context.LifestylePlans.AsNoTracking().Include(p => p.Activities)
            .Where(p => p.UserId == userId && p.IsActive && p.StartDate <= day && (!p.EndDate.HasValue || p.EndDate >= day))
            .ToListAsync();
        var scheduled = plans.Select(p => MapPlanForDay(p, day, today, logs)).Where(p => p.Activities.Count > 0).ToList();
        var planActivities = plans.SelectMany(p => p.Activities).ToList();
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
            PlanDone = scheduled.Sum(p => p.Activities.Count(a => a.State == "done")),
            PlanScheduled = scheduled.Sum(p => p.Activities.Count),
            TodayPlans = scheduled,
            Sleep = sleep,
            Activity = activity,
            Recent = logs.Where(l => (l.PhysicalActivityMinutes ?? 0) > 0)
                .OrderByDescending(l => l.LogDate).Take(5).Select(ActivityItem).ToList(),
            PlanOptions = planActivities.Select(a => new LifePlanOption { Id = a.Id, Text = a.Name }).ToList()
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
            PlanOptions = await _context.LifestylePlans.AsNoTracking().Where(p => p.UserId == userId && p.IsActive)
                .SelectMany(p => p.Activities.Select(a => new LifePlanOption { Id = a.Id, Text = p.Name + " · " + a.Name })).ToListAsync()
        };
    }

    public async Task<LifePlanPageViewModel> GetPlanPageAsync(int userId, int? selectedId, DateOnly today)
    {
        var rows = await _context.LifestylePlans.AsNoTracking().Include(p => p.Activities)
            .Where(p => p.UserId == userId).OrderByDescending(p => p.IsActive).ThenBy(p => p.Name).ToListAsync();
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var logs = await _context.LifestyleLogs.AsNoTracking().Where(l => l.UserId == userId &&
                l.LogDate >= weekStart.AddDays(-6) && l.LogDate <= today && l.PlanActivityId.HasValue)
            .ToListAsync();
        var plans = rows.Select(p => MapPlan(p, logs, today, weekStart)).ToList();
        return new LifePlanPageViewModel
        {
            TotalCount = plans.Count,
            ActiveCount = plans.Count(p => p.IsActive),
            PausedCount = plans.Count(p => !p.IsActive),
            ActivityCount = plans.Sum(p => p.Activities.Count),
            Plans = plans,
            Selected = plans.FirstOrDefault(p => p.Id == selectedId) ?? plans.FirstOrDefault()
        };
    }

    public async Task<string?> SaveSleepAsync(int userId, SaveSleepInput input)
    {
        if (input.SleepDate == default || input.SleepDate > DateOnly.FromDateTime(DateTime.Today)) return "Ngày ngủ phải là hôm nay hoặc một ngày trong quá khứ.";
        if (input.BedTime == input.WakeTime) return "Giờ đi ngủ và giờ thức dậy không được giống nhau.";
        var log = input.Id > 0
            ? await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == input.Id && l.UserId == userId)
            : await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.UserId == userId && l.LogDate == input.SleepDate);
        if (input.Id > 0 && log == null) return "Không tìm thấy bản ghi giấc ngủ hoặc bạn không có quyền sửa.";
        if (log != null && log.LogDate != input.SleepDate && await _context.LifestyleLogs.AnyAsync(l => l.UserId == userId && l.LogDate == input.SleepDate && l.Id != log.Id && (l.SleepHours != null || l.BedTime != null)))
            return "Ngày này đã có bản ghi giấc ngủ. Hãy sửa bản ghi hiện có.";
        if (log != null && (log.SleepHours.HasValue || log.BedTime.HasValue) && input.Id == 0)
            return "Ngày này đã có bản ghi giấc ngủ. Hãy dùng nút Sửa để cập nhật.";
        log ??= new LifestyleLog { UserId = userId };
        log.LogDate = input.SleepDate;
        log.BedTime = input.BedTime;
        log.WakeTime = input.WakeTime;
        var minutes = (input.WakeTime.ToTimeSpan() - input.BedTime.ToTimeSpan()).TotalMinutes;
        if (minutes <= 0) minutes += 1440;
        log.SleepHours = Math.Round((decimal)(minutes / 60d), 1);
        log.SleepQuality = input.SleepQuality;
        log.SleepNotes = input.Notes?.Trim();
        if (string.IsNullOrWhiteSpace(log.Notes)) log.Notes = log.SleepNotes;
        if (log.Id == 0) _context.LifestyleLogs.Add(log);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SaveActivityAsync(int userId, SaveActivityInput input)
    {
        if (input.ActivityDate == default || input.ActivityDate > DateOnly.FromDateTime(DateTime.Today)) return "Ngày hoạt động phải là hôm nay hoặc một ngày trong quá khứ.";
        if (!LifeCategory.All.Any(c => c.Key == input.Category)) return "Vui lòng chọn danh mục hoạt động hợp lệ.";
        LifestylePlanActivity? linkedActivity = null;
        if (input.PlanActivityId.HasValue)
        {
            linkedActivity = await _context.LifestylePlanActivities.Include(a => a.Plan)
                .FirstOrDefaultAsync(a => a.Id == input.PlanActivityId && a.Plan.UserId == userId && a.Plan.IsActive);
            if (linkedActivity == null) return "Hoạt động kế hoạch không tồn tại hoặc không còn áp dụng.";
            if (!PlanRunsOn(linkedActivity, linkedActivity.Plan, input.ActivityDate)) return "Hoạt động này không được lên lịch vào ngày đã chọn.";
        }
        var log = input.Id > 0
            ? await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == input.Id && l.UserId == userId)
            : await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.UserId == userId && l.LogDate == input.ActivityDate);
        if (input.Id > 0 && log == null) return "Không tìm thấy bản ghi hoạt động hoặc bạn không có quyền sửa.";
        if (log != null && log.LogDate != input.ActivityDate && await _context.LifestyleLogs.AnyAsync(l => l.UserId == userId && l.LogDate == input.ActivityDate && l.Id != log.Id && l.PhysicalActivityMinutes.HasValue))
            return "Ngày này đã có hoạt động. Hãy sửa bản ghi hiện có.";
        if (log != null && log.PhysicalActivityMinutes.HasValue && input.Id == 0)
            return "Ngày này đã có hoạt động. Hiện mỗi ngày chỉ lưu một bản ghi vận động; hãy dùng nút Sửa để cập nhật.";
        log ??= new LifestyleLog { UserId = userId };
        log.LogDate = input.ActivityDate;
        log.ActivityType = input.Name.Trim();
        log.ActivityCategory = input.Category;
        log.PhysicalActivityMinutes = input.DurationMin;
        log.ActivityStartTime = input.StartTime;
        log.ActivityLocation = input.Location?.Trim();
        log.ActivityNotes = input.Notes?.Trim();
        log.PlanActivityId = linkedActivity?.Id;
        if (string.IsNullOrWhiteSpace(log.Notes)) log.Notes = log.ActivityNotes;
        if (log.Id == 0) _context.LifestyleLogs.Add(log);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteSleepAsync(int userId, int id)
    {
        var log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == id && l.UserId == userId);
        if (log == null || (!log.SleepHours.HasValue && !log.BedTime.HasValue)) return "Không tìm thấy bản ghi giấc ngủ.";
        log.SleepHours = null; log.BedTime = null; log.WakeTime = null; log.SleepQuality = null; log.SleepNotes = null;
        if (log.PhysicalActivityMinutes == null && log.WaterMl == null && log.WeightKg == null && log.MoodRate == null) _context.LifestyleLogs.Remove(log);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteActivityAsync(int userId, int id)
    {
        var log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == id && l.UserId == userId);
        if (log == null || !log.PhysicalActivityMinutes.HasValue) return "Không tìm thấy bản ghi hoạt động.";
        log.PhysicalActivityMinutes = null; log.ActivityType = null; log.ActivityCategory = null;
        log.ActivityStartTime = null; log.ActivityLocation = null; log.ActivityNotes = null; log.PlanActivityId = null;
        if (log.SleepHours == null && log.BedTime == null && log.WaterMl == null && log.WeightKg == null && log.MoodRate == null) _context.LifestyleLogs.Remove(log);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SavePlanAsync(int userId, SavePlanInput input)
    {
        if (!new[] { "daily", "weekly", "custom" }.Contains(input.Frequency)) return "Vui lòng chọn tần suất hợp lệ.";
        if (input.StartDate == default || input.EndDate.HasValue && input.EndDate < input.StartDate) return "Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.";
        if (input.Activities.Count is < 1 or > 20) return "Kế hoạch cần có từ 1 đến 20 hoạt động.";
        if (input.Activities.Any(a => a.Days.Count == 0 || a.Days.Any(d => d is < 0 or > 6))) return "Mỗi hoạt động cần chọn ít nhất một ngày hợp lệ trong tuần.";
        var plan = input.Id > 0
            ? await _context.LifestylePlans.Include(p => p.Activities).FirstOrDefaultAsync(p => p.Id == input.Id && p.UserId == userId)
            : null;
        if (input.Id > 0 && plan == null) return "Không tìm thấy kế hoạch hoặc bạn không có quyền sửa.";
        plan ??= new LifestylePlan { UserId = userId, CreatedAt = DateTime.UtcNow };
        plan.Name = input.Name.Trim(); plan.Description = input.Description?.Trim();
        plan.StartDate = input.StartDate; plan.EndDate = input.EndDate; plan.Frequency = input.Frequency;
        if (plan.Id == 0) _context.LifestylePlans.Add(plan);
        else _context.LifestylePlanActivities.RemoveRange(plan.Activities);
        await _context.SaveChangesAsync();
        foreach (var activity in input.Activities)
        {
            _context.LifestylePlanActivities.Add(new LifestylePlanActivity
            {
                PlanId = plan.Id, Name = activity.Name.Trim(), Time = activity.Time,
                DurationMin = activity.DurationMin, ReminderMin = activity.ReminderMin,
                DaysOfWeek = string.Join(',', activity.Days.Distinct().OrderBy(d => d))
            });
        }
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SetPlanActiveAsync(int userId, int id)
    {
        var plan = await _context.LifestylePlans.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId);
        if (plan == null) return "Không tìm thấy kế hoạch.";
        plan.IsActive = !plan.IsActive;
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeletePlanAsync(int userId, int id)
    {
        var plan = await _context.LifestylePlans.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId);
        if (plan == null) return "Không tìm thấy kế hoạch.";
        _context.LifestylePlans.Remove(plan);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<(string? Error, int Created)> ApplyPlanAsync(int userId, ApplyPlanInput input)
    {
        var plan = await _context.LifestylePlans.Include(p => p.Activities)
            .FirstOrDefaultAsync(p => p.Id == input.PlanId && p.UserId == userId && p.IsActive);
        if (plan == null) return ("Kế hoạch không tồn tại hoặc đang tạm dừng.", 0);
        if (input.FromDate == default || input.ToDate < input.FromDate || input.ToDate.DayNumber - input.FromDate.DayNumber > 90)
            return ("Khoảng ngày không hợp lệ (tối đa 91 ngày).", 0);
        var from = input.FromDate > plan.StartDate ? input.FromDate : plan.StartDate;
        var to = plan.EndDate.HasValue && input.ToDate > plan.EndDate.Value ? plan.EndDate.Value : input.ToDate;
        if (to < from) return ("Khoảng ngày không giao với thời gian áp dụng của kế hoạch.", 0);
        var existing = await _context.Events.Where(e => e.UserId == userId && e.SourceType == "lifestyle-plan" && e.StartTime.Date >= from.ToDateTime(TimeOnly.MinValue) && e.StartTime.Date <= to.ToDateTime(TimeOnly.MaxValue)).ToListAsync();
        var created = 0;
        for (var day = from; day <= to; day = day.AddDays(1))
        foreach (var activity in plan.Activities.Where(a => ParseDays(a).Contains(day.DayOfWeek)))
        {
            if (existing.Any(e => e.SourceId == activity.Id && DateOnly.FromDateTime(e.StartTime) == day)) continue;
            var start = day.ToDateTime(activity.Time);
            _context.Events.Add(new Event
            {
                UserId = userId, Title = activity.Name, Description = $"Kế hoạch sinh hoạt: {plan.Name}",
                EventType = "personal", StartTime = start, EndTime = day, IsAllDay = false,
                SourceType = "lifestyle-plan", SourceId = activity.Id, CreatedAt = DateTime.UtcNow
            });
            created++;
        }
        await _context.SaveChangesAsync();
        return (null, created);
    }

    private static LifePlan MapPlan(LifestylePlan plan, List<LifestyleLog> logs, DateOnly today, DateOnly weekStart)
    {
        var activities = plan.Activities.OrderBy(a => a.Time)
            .Select(a => MapPlanActivity(a, plan, logs, today, today, weekStart)).ToList();
        var history = Enumerable.Range(0, 7).Select(i => weekStart.AddDays(i)).Select(day =>
        {
            var scheduled = plan.Activities.Where(a => PlanRunsOn(a, plan, day)).ToList();
            var done = scheduled.Count(a => logs.Any(l => l.PlanActivityId == a.Id && l.LogDate == day));
            return new LifePlanHistoryDay
            {
                Label = LifeFmt.DayShort(day.DayOfWeek), Done = done, Total = scheduled.Count, IsToday = day == today
            };
        }).ToList();
        return new LifePlan
        {
            Id = plan.Id, Name = plan.Name, Description = plan.Description ?? string.Empty,
            StartDate = plan.StartDate, EndDate = plan.EndDate,
            Frequency = plan.Frequency,
            FrequencyLabel = plan.Frequency switch { "weekly" => "Hằng tuần", "custom" => "Tùy chỉnh", _ => "Hằng ngày" },
            IsActive = plan.IsActive, Activities = activities, History = history
        };
    }

    private static LifePlan MapPlanForDay(LifestylePlan plan, DateOnly day, DateOnly today, List<LifestyleLog> logs)
    {
        var weekStart = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        var mapped = MapPlan(plan, logs, day, weekStart);
        mapped.Activities = plan.Activities.OrderBy(a => a.Time)
            .Where(a => PlanRunsOn(a, plan, day))
            .Select(a => MapPlanActivity(a, plan, logs, day, today, weekStart)).ToList();
        return mapped;
    }

    private static LifePlanActivity MapPlanActivity(
        Models.LifestyleManagement.LifestylePlanActivity activity, LifestylePlan plan,
        List<LifestyleLog> logs, DateOnly selectedDay, DateOnly today, DateOnly weekStart)
    {
        var days = ParseDays(activity);
        var weekEnd = weekStart.AddDays(6);
        var first = plan.StartDate > weekStart ? plan.StartDate : weekStart;
        var last = plan.EndDate.HasValue && plan.EndDate.Value < weekEnd ? plan.EndDate.Value : weekEnd;
        var expected = first > last ? 0 : Enumerable.Range(0, last.DayNumber - first.DayNumber + 1)
            .Count(offset => days.Contains(first.AddDays(offset).DayOfWeek));
        var weekDone = logs.Count(l => l.PlanActivityId == activity.Id && l.LogDate >= weekStart && l.LogDate <= weekEnd);
        var selectedDayDone = logs.Any(l => l.PlanActivityId == activity.Id && l.LogDate == selectedDay);
        var isSelectedDayScheduled = PlanRunsOn(activity, plan, selectedDay);
        var state = selectedDayDone ? "done" : selectedDay < today && isSelectedDayScheduled ? "missed" : "pending";
        return new LifePlanActivity
        {
            Id = activity.Id, PlanId = plan.Id, PlanName = plan.Name, Name = activity.Name,
            Time = activity.Time, DurationMin = activity.DurationMin, Days = days,
            ReminderMin = activity.ReminderMin, WeekDone = weekDone, WeekExpected = expected,
            State = state
        };
    }

    private static List<DayOfWeek> ParseDays(Models.LifestyleManagement.LifestylePlanActivity activity) =>
        activity.DaysOfWeek.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => int.TryParse(x, out var value) && value is >= 0 and <= 6 ? (DayOfWeek?)value : null)
            .Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();

    private static bool PlanRunsOn(Models.LifestyleManagement.LifestylePlanActivity activity, LifestylePlan plan, DateOnly day) =>
        day >= plan.StartDate && (!plan.EndDate.HasValue || day <= plan.EndDate.Value) && ParseDays(activity).Contains(day.DayOfWeek);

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
        Minutes = SleepMinutes(log), Quality = log.SleepQuality, Notes = log.SleepNotes ?? log.Notes ?? ""
    };

    private static LifeActivityItem ActivityItem(LifestyleLog log) => new()
    {
        Id = log.Id,
        Date = log.LogDate,
        Name = string.IsNullOrWhiteSpace(log.ActivityType) ? "Hoạt động thể chất" : log.ActivityType!.Trim(),
        CategoryKey = !string.IsNullOrWhiteSpace(log.ActivityCategory) ? log.ActivityCategory! : LifeCategory.FromText(log.ActivityType),
        Minutes = log.PhysicalActivityMinutes ?? 0,
        StartTime = log.ActivityStartTime,
        Location = log.ActivityLocation ?? string.Empty,
        PlanActivityId = log.PlanActivityId,
        Notes = log.ActivityNotes ?? log.Notes ?? ""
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
}
