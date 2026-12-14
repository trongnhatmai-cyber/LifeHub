using LifeHub.DataAccessLayer;
using LifeHub.Models.LifestyleManagement;
using LifeHub.Models.TimeManagement;
using LifeHub.Models.ViewModels.LifestyleManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.LifestyleManagement;

public sealed partial class LifestyleService
{
    private readonly ApplicationDbContext _context;

    public LifestyleService(ApplicationDbContext context) => _context = context;

    public async Task<LifeOverviewViewModel> GetOverviewAsync(int userId, DateOnly day, DateOnly today)
    {
        day = day <= today.AddDays(14) ? day : today;
        var logs = await LoadLogsAsync(userId, day.AddDays(-35), day);
        var sleep = SleepStats(logs, day, await LastSleepFallbackAsync(userId, logs, day));
        var activity = ActivityStats(logs, day);
        var metrics = await BuildHealthMetricsAsync(userId, logs, day);
        var (todayPlans, planOptions) = await LoadDayPlansAsync(userId, day, today);
        var planScheduled = todayPlans.Sum(p => p.Activities.Count);
        var planDone = todayPlans.Sum(p => p.Activities.Count(a => a.State == "done"));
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
            PlanDone = planDone,
            PlanScheduled = planScheduled,
            TodayPlans = todayPlans,
            Sleep = sleep,
            Activity = activity,
            Metrics = metrics,
            Recent = logs.Where(l => (l.PhysicalActivityMinutes ?? 0) > 0)
                .OrderByDescending(l => l.LogDate).Take(5).Select(ActivityItem).ToList(),
            PlanOptions = planOptions,
            HealthSuggestion = await GetHealthSuggestionContextAsync(userId, today, metrics, sleep, activity)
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
            PlanOptions = await LoadPlanOptionsAsync(userId)
        };
    }

    public async Task<LifePlanPageViewModel> GetPlanPageAsync(int userId, int? selectedId, DateOnly today)
    {
        var plans = await _context.LifestylePlans.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Include(p => p.Activities)
            .OrderByDescending(p => p.IsActive)
            .ThenByDescending(p => p.UpdatedAt ?? p.CreatedAt)
            .ToListAsync();

        var activityIds = plans.SelectMany(p => p.Activities).Select(a => a.Id).ToArray();
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var historyStart = today.AddDays(-6);
        var minDate = weekStart < historyStart ? weekStart : historyStart;

        var completedKeys = activityIds.Length == 0
            ? new HashSet<(int ActivityId, DateOnly Date)>()
            : (await _context.LifestylePlanLogs.AsNoTracking()
                .Where(l => l.UserId == userId && l.IsCompleted && activityIds.Contains(l.PlanActivityId) &&
                            l.CheckDate >= minDate && l.CheckDate <= today)
                .Select(l => new { l.PlanActivityId, l.CheckDate })
                .ToListAsync())
            .Select(l => (l.PlanActivityId, l.CheckDate))
            .ToHashSet();

        var nowTime = TimeOnly.FromDateTime(DateTime.Now);
        var viewPlans = plans.Select(plan =>
        {
            var orderedActivities = plan.Activities
                .OrderBy(a => a.ScheduledTime)
                .ThenBy(a => a.SortOrder)
                .ToList();

            var activityVms = orderedActivities.Select(act =>
            {
                var days = ParseDays(act.DaysOfWeek);
                int weekExpected = 0, weekDone = 0;
                for (var d = weekStart; d <= today; d = d.AddDays(1))
                {
                    if (!IsPlanDateInRange(plan, d) || !days.Contains(d.DayOfWeek)) continue;
                    weekExpected++;
                    if (completedKeys.Contains((act.Id, d))) weekDone++;
                }

                var isDoneToday = completedKeys.Contains((act.Id, today));
                var state = isDoneToday ? "done"
                    : act.ScheduledTime < nowTime ? "missed" : "pending";

                return new LifePlanActivity
                {
                    Id = act.Id,
                    PlanId = plan.Id,
                    PlanName = plan.Name,
                    Name = act.Name,
                    Time = act.ScheduledTime,
                    DurationMin = act.DurationMinutes,
                    Days = days,
                    ReminderMin = act.ReminderMinutes,
                    WeekDone = weekDone,
                    WeekExpected = weekExpected,
                    State = state
                };
            }).ToList();

            var history = new List<LifePlanHistoryDay>(7);
            for (var i = 0; i < 7; i++)
            {
                var d = historyStart.AddDays(i);
                var scheduledOnDay = IsPlanDateInRange(plan, d)
                    ? activityVms.Where(a => a.Days.Contains(d.DayOfWeek)).ToList()
                    : new List<LifePlanActivity>();
                var doneOnDay = scheduledOnDay.Count(a => completedKeys.Contains((a.Id, d)));
                history.Add(new LifePlanHistoryDay
                {
                    Label = d.ToString("dd/MM"),
                    Done = doneOnDay,
                    Total = scheduledOnDay.Count,
                    IsToday = d == today
                });
            }

            return new LifePlan
            {
                Id = plan.Id,
                Name = plan.Name,
                Description = plan.Description ?? string.Empty,
                StartDate = plan.StartDate,
                EndDate = plan.EndDate,
                Frequency = NormalizeFrequency(plan.Frequency),
                FrequencyLabel = FrequencyLabel(plan.Frequency),
                IsActive = plan.IsActive,
                Activities = activityVms,
                History = history
            };
        }).ToList();

        var selected = (selectedId.HasValue ? viewPlans.FirstOrDefault(p => p.Id == selectedId.Value) : null)
            ?? viewPlans.FirstOrDefault();

        return new LifePlanPageViewModel
        {
            TotalCount = viewPlans.Count,
            ActiveCount = viewPlans.Count(p => p.IsActive),
            PausedCount = viewPlans.Count(p => !p.IsActive),
            ActivityCount = viewPlans.Sum(p => p.Activities.Count),
            Plans = viewPlans,
            Selected = selected
        };
    }

    public async Task<(int? PlanId, string? Error)> SavePlanAsync(int userId, SavePlanInput input)
    {
        var name = input.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(name))
            return (null, "Vui lòng nhập tên kế hoạch sinh hoạt.");
        if (name.Length > 120)
            return (null, "Tên kế hoạch không được vượt quá 120 ký tự.");

        var description = string.IsNullOrWhiteSpace(input.Description) ? null : input.Description.Trim();
        if (description != null && description.Length > 255)
            description = description[..255];

        if (input.StartDate == default)
            return (null, "Vui lòng chọn ngày bắt đầu hợp lệ.");
        if (input.EndDate.HasValue && input.EndDate.Value < input.StartDate)
            return (null, "Ngày kết thúc không được trước ngày bắt đầu.");

        var frequency = NormalizeFrequency(input.Frequency);
        var rawActivities = input.Activities ?? new List<SavePlanActivityInput>();
        var validActivities = new List<(int Id, string Name, TimeOnly Time, int Duration, string Days, int Reminder)>();

        foreach (var act in rawActivities)
        {
            var actName = act.Name?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(actName)) continue;
            if (actName.Length > 100)
                return (null, $"Tên hoạt động \"{actName[..30]}...\" không được vượt quá 100 ký tự.");
            if (act.DurationMin is < 0 or > 600)
                return (null, $"Thời lượng hoạt động \"{actName}\" phải từ 0 đến 600 phút.");
            var reminder = act.ReminderMin is 0 or 5 or 10 or 15 or 30 or 60 ? act.ReminderMin : 0;
            var days = (act.Days ?? new List<int>())
                .Where(d => d is >= 0 and <= 6)
                .Distinct()
                .ToList();
            if (days.Count == 0)
                days = new List<int> { 1, 2, 3, 4, 5, 6, 0 };
            validActivities.Add((act.Id, actName, act.Time, act.DurationMin, string.Join(',', days), reminder));
        }

        if (validActivities.Count == 0)
            return (null, "Vui lòng thêm ít nhất một hoạt động cho kế hoạch.");

        LifestylePlan? plan;
        if (input.Id > 0)
        {
            plan = await _context.LifestylePlans
                .Include(p => p.Activities)
                .FirstOrDefaultAsync(p => p.Id == input.Id && p.UserId == userId);
            if (plan == null)
                return (null, "Không tìm thấy kế hoạch cần chỉnh sửa.");

            plan.Name = name;
            plan.Description = description;
            plan.StartDate = input.StartDate;
            plan.EndDate = input.EndDate;
            plan.Frequency = frequency;
            plan.UpdatedAt = DateTime.Now;

            var existingById = plan.Activities.ToDictionary(a => a.Id);
            var keptIds = new HashSet<int>();
            var sortIndex = 0;
            foreach (var act in validActivities)
            {
                if (act.Id > 0 && existingById.TryGetValue(act.Id, out var existing))
                {
                    existing.Name = act.Name;
                    existing.ScheduledTime = act.Time;
                    existing.DurationMinutes = act.Duration;
                    existing.DaysOfWeek = act.Days;
                    existing.ReminderMinutes = act.Reminder;
                    existing.SortOrder = sortIndex++;
                    keptIds.Add(act.Id);
                }
                else
                {
                    plan.Activities.Add(new LifestylePlanActivity
                    {
                        Name = act.Name,
                        ScheduledTime = act.Time,
                        DurationMinutes = act.Duration,
                        DaysOfWeek = act.Days,
                        ReminderMinutes = act.Reminder,
                        SortOrder = sortIndex++
                    });
                }
            }

            var removed = plan.Activities.Where(a => a.Id > 0 && !keptIds.Contains(a.Id)).ToList();
            if (removed.Count > 0)
                _context.LifestylePlanActivities.RemoveRange(removed);
        }
        else
        {
            plan = new LifestylePlan
            {
                UserId = userId,
                Name = name,
                Description = description,
                StartDate = input.StartDate,
                EndDate = input.EndDate,
                Frequency = frequency,
                IsActive = true,
                CreatedAt = DateTime.Now
            };
            _context.LifestylePlans.Add(plan);

            var sort = 0;
            foreach (var act in validActivities)
            {
                plan.Activities.Add(new LifestylePlanActivity
                {
                    Name = act.Name,
                    ScheduledTime = act.Time,
                    DurationMinutes = act.Duration,
                    DaysOfWeek = act.Days,
                    ReminderMinutes = act.Reminder,
                    SortOrder = sort++
                });
            }
        }

        await _context.SaveChangesAsync();
        return (plan.Id, null);
    }

    public async Task<(bool IsActive, string? Error)> TogglePlanAsync(int userId, int id)
    {
        var plan = await _context.LifestylePlans.FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId);
        if (plan == null)
            return (false, "Không tìm thấy kế hoạch sinh hoạt.");

        plan.IsActive = !plan.IsActive;
        plan.UpdatedAt = DateTime.Now;
        await _context.SaveChangesAsync();
        return (plan.IsActive, null);
    }

    public async Task<string?> DeletePlanAsync(int userId, int id)
    {
        var plan = await _context.LifestylePlans
            .Include(p => p.Activities)
            .FirstOrDefaultAsync(p => p.Id == id && p.UserId == userId);
        if (plan == null)
            return "Không tìm thấy kế hoạch sinh hoạt cần xóa.";

        var activityIds = plan.Activities.Select(a => a.Id).ToArray();
        if (activityIds.Length > 0)
        {
            var linkedEvents = await _context.Events
                .Where(e => e.UserId == userId && e.SourceType == "lifestyle_plan" &&
                            e.SourceId.HasValue && activityIds.Contains(e.SourceId.Value))
                .ToListAsync();
            if (linkedEvents.Count > 0)
                _context.Events.RemoveRange(linkedEvents);
        }

        _context.LifestylePlans.Remove(plan);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<(int Created, int Skipped, string? Error)> ApplyPlanAsync(int userId, ApplyPlanInput input)
    {
        if (input.FromDate == default || input.ToDate == default)
            return (0, 0, "Vui lòng chọn khoảng ngày áp dụng hợp lệ.");
        if (input.ToDate < input.FromDate)
            return (0, 0, "Ngày kết thúc không được trước ngày bắt đầu.");
        if (input.ToDate.DayNumber - input.FromDate.DayNumber > 90)
            return (0, 0, "Mỗi lần áp dụng tối đa 90 ngày.");

        var plan = await _context.LifestylePlans.AsNoTracking()
            .Include(p => p.Activities)
            .FirstOrDefaultAsync(p => p.Id == input.PlanId && p.UserId == userId);
        if (plan == null)
            return (0, 0, "Không tìm thấy kế hoạch sinh hoạt.");
        if (!plan.IsActive)
            return (0, 0, "Kế hoạch đang tạm dừng. Hãy tiếp tục kế hoạch trước khi áp dụng vào lịch.");
        if (plan.Activities.Count == 0)
            return (0, 0, "Kế hoạch chưa có hoạt động nào để áp dụng vào lịch.");

        var activityIds = plan.Activities.Select(a => a.Id).ToArray();
        var rangeStartDt = input.FromDate.ToDateTime(TimeOnly.MinValue);
        var rangeEndDt = input.ToDate.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var existingKeys = (await _context.Events.AsNoTracking()
            .Where(e => e.UserId == userId && e.SourceType == "lifestyle_plan" &&
                        e.SourceId.HasValue && activityIds.Contains(e.SourceId.Value) &&
                        e.StartTime >= rangeStartDt && e.StartTime < rangeEndDt)
            .Select(e => new { SourceId = e.SourceId!.Value, e.StartTime })
            .ToListAsync())
            .Select(e => (e.SourceId, e.StartTime))
            .ToHashSet();

        int created = 0, skipped = 0;
        var now = DateTime.Now;

        for (var d = input.FromDate; d <= input.ToDate; d = d.AddDays(1))
        {
            if (!IsPlanDateInRange(plan, d)) continue;
            foreach (var act in plan.Activities)
            {
                var days = ParseDays(act.DaysOfWeek);
                if (!days.Contains(d.DayOfWeek)) continue;

                var startTime = d.ToDateTime(act.ScheduledTime);
                if (existingKeys.Contains((act.Id, startTime)))
                {
                    skipped++;
                    continue;
                }

                _context.Events.Add(new Event
                {
                    UserId = userId,
                    Title = act.Name,
                    Description = $"Kế hoạch sinh hoạt: {plan.Name}" + (act.DurationMinutes > 0 ? $" ({LifeFmt.Duration(act.DurationMinutes)})" : ""),
                    EventType = "life",
                    StartTime = startTime,
                    EndTime = d,
                    IsAllDay = false,
                    Color = "#059669",
                    SourceType = "lifestyle_plan",
                    SourceId = act.Id,
                    CreatedAt = now
                });
                existingKeys.Add((act.Id, startTime));
                created++;
            }
        }

        if (created > 0)
            await _context.SaveChangesAsync();

        return (created, skipped, null);
    }

    public async Task<(bool Completed, string? Error)> TogglePlanActivityAsync(int userId, int planActivityId, DateOnly date)
    {
        var exists = await _context.LifestylePlanActivities.AsNoTracking()
            .AnyAsync(a => a.Id == planActivityId && a.Plan != null && a.Plan.UserId == userId);
        if (!exists)
            return (false, "Không tìm thấy hoạt động trong kế hoạch.");

        var existing = await _context.LifestylePlanLogs
            .FirstOrDefaultAsync(l => l.PlanActivityId == planActivityId && l.UserId == userId && l.CheckDate == date);

        bool completed;
        if (existing != null)
        {
            _context.LifestylePlanLogs.Remove(existing);
            completed = false;
        }
        else
        {
            _context.LifestylePlanLogs.Add(new LifestylePlanLog
            {
                PlanActivityId = planActivityId,
                UserId = userId,
                CheckDate = date,
                IsCompleted = true,
                CompletedAt = DateTime.Now
            });
            completed = true;
        }

        await _context.SaveChangesAsync();
        return (completed, null);
    }

    private async Task<(List<LifePlan> TodayPlans, List<LifePlanOption> Options)> LoadDayPlansAsync(
        int userId, DateOnly day, DateOnly today)
    {
        var activePlans = await _context.LifestylePlans.AsNoTracking()
            .Where(p => p.UserId == userId && p.IsActive)
            .Include(p => p.Activities)
            .OrderBy(p => p.Name)
            .ToListAsync();

        var options = activePlans
            .SelectMany(p => p.Activities.OrderBy(a => a.ScheduledTime).Select(a => new LifePlanOption
            {
                Id = a.Id,
                Text = $"{p.Name} · {a.ScheduledTime:HH:mm} {a.Name}"
            }))
            .ToList();

        var activityIds = activePlans.SelectMany(p => p.Activities).Select(a => a.Id).ToArray();
        var doneSet = activityIds.Length == 0
            ? new HashSet<int>()
            : (await _context.LifestylePlanLogs.AsNoTracking()
                .Where(l => l.UserId == userId && l.IsCompleted && l.CheckDate == day && activityIds.Contains(l.PlanActivityId))
                .Select(l => l.PlanActivityId)
                .ToListAsync())
            .ToHashSet();

        var nowTime = TimeOnly.FromDateTime(DateTime.Now);
        var todayPlans = new List<LifePlan>();

        foreach (var plan in activePlans)
        {
            if (!IsPlanDateInRange(plan, day)) continue;
            var dayActivities = plan.Activities
                .Where(a => ParseDays(a.DaysOfWeek).Contains(day.DayOfWeek))
                .OrderBy(a => a.ScheduledTime)
                .ThenBy(a => a.SortOrder)
                .Select(a =>
                {
                    var isDone = doneSet.Contains(a.Id);
                    var state = isDone ? "done"
                        : day < today || (day == today && a.ScheduledTime < nowTime) ? "missed" : "pending";
                    return new LifePlanActivity
                    {
                        Id = a.Id,
                        PlanId = plan.Id,
                        PlanName = plan.Name,
                        Name = a.Name,
                        Time = a.ScheduledTime,
                        DurationMin = a.DurationMinutes,
                        Days = ParseDays(a.DaysOfWeek),
                        ReminderMin = a.ReminderMinutes,
                        State = state
                    };
                })
                .ToList();

            if (dayActivities.Count == 0) continue;

            todayPlans.Add(new LifePlan
            {
                Id = plan.Id,
                Name = plan.Name,
                Description = plan.Description ?? string.Empty,
                StartDate = plan.StartDate,
                EndDate = plan.EndDate,
                Frequency = NormalizeFrequency(plan.Frequency),
                FrequencyLabel = FrequencyLabel(plan.Frequency),
                IsActive = plan.IsActive,
                Activities = dayActivities
            });
        }

        return (todayPlans, options);
    }

    private async Task<List<LifePlanOption>> LoadPlanOptionsAsync(int userId)
    {
        var activePlans = await _context.LifestylePlans.AsNoTracking()
            .Where(p => p.UserId == userId && p.IsActive)
            .Include(p => p.Activities)
            .OrderBy(p => p.Name)
            .ToListAsync();

        return activePlans
            .SelectMany(p => p.Activities.OrderBy(a => a.ScheduledTime).Select(a => new LifePlanOption
            {
                Id = a.Id,
                Text = $"{p.Name} · {a.ScheduledTime:HH:mm} {a.Name}"
            }))
            .ToList();
    }

    private static bool IsPlanDateInRange(LifestylePlan plan, DateOnly date) =>
        date >= plan.StartDate && (!plan.EndDate.HasValue || date <= plan.EndDate.Value);

    private static string NormalizeFrequency(string? frequency) =>
        (frequency ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "weekly" => "weekly",
            "custom" => "custom",
            _ => "daily"
        };

    private static string FrequencyLabel(string? frequency) => NormalizeFrequency(frequency) switch
    {
        "weekly" => "Hằng tuần",
        "custom" => "Tùy chỉnh",
        _ => "Hằng ngày"
    };

    private static List<DayOfWeek> ParseDays(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
            return Enum.GetValues<DayOfWeek>().ToList();
        var list = csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => int.TryParse(s, out var v) && v is >= 0 and <= 6 ? (DayOfWeek?)v : null)
            .Where(d => d.HasValue)
            .Select(d => d!.Value)
            .Distinct()
            .ToList();
        return list.Count > 0 ? list : Enum.GetValues<DayOfWeek>().ToList();
    }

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
        if (cleanNotes != null || id.HasValue)
        {
            log.SleepNotes = cleanNotes;
            log.Notes = cleanNotes;
        }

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
        log.SleepNotes = null;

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
        string? notes,
        int? planActivityId = null,
        TimeOnly? startTime = null,
        string? location = null)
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
        var cleanLocation = string.IsNullOrWhiteSpace(location) ? null : location.Trim();
        if (cleanLocation != null && cleanLocation.Length > 150) cleanLocation = cleanLocation[..150];
        var cleanCategory = !string.IsNullOrWhiteSpace(category) && LifeCategory.All.Any(c => c.Key == category)
            ? category
            : LifeCategory.FromText(trimmed);

        LifestyleLog? log = null;
        if (id.HasValue && id.Value > 0)
        {
            log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == id.Value && l.UserId == userId);
            if (log == null) return "Không tìm thấy bản ghi hoạt động cần sửa.";
        }
        else
        {
            log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.UserId == userId && l.LogDate == activityDate);
        }

        if (log == null)
        {
            log = new LifestyleLog { UserId = userId, LogDate = activityDate };
            _context.LifestyleLogs.Add(log);
        }

        log.LogDate = activityDate;
        log.ActivityType = trimmed;
        log.ActivityCategory = cleanCategory;
        log.PhysicalActivityMinutes = durationMin;
        log.ActivityStartTime = startTime;
        log.ActivityLocation = cleanLocation;
        log.ActivityNotes = cleanNotes;
        log.Notes = cleanNotes;
        log.PlanActivityId = planActivityId is > 0 ? planActivityId : null;

        if (planActivityId.HasValue && planActivityId.Value > 0)
        {
            var ownsPlanActivity = await _context.LifestylePlanActivities.AsNoTracking()
                .AnyAsync(a => a.Id == planActivityId.Value && a.Plan != null && a.Plan.UserId == userId);
            if (ownsPlanActivity)
            {
                var alreadyLogged = await _context.LifestylePlanLogs
                    .AnyAsync(l => l.PlanActivityId == planActivityId.Value && l.UserId == userId && l.CheckDate == activityDate);
                if (!alreadyLogged)
                {
                    _context.LifestylePlanLogs.Add(new LifestylePlanLog
                    {
                        PlanActivityId = planActivityId.Value,
                        UserId = userId,
                        CheckDate = activityDate,
                        IsCompleted = true,
                        CompletedAt = DateTime.Now
                    });
                }
            }
            else
            {
                log.PlanActivityId = null;
            }
        }

        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteActivityAsync(int userId, int id)
    {
        var log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.Id == id && l.UserId == userId);
        if (log == null) return "Không tìm thấy hoạt động cần xóa.";

        log.PhysicalActivityMinutes = null;
        log.ActivityType = null;
        log.ActivityCategory = null;
        log.ActivityStartTime = null;
        log.ActivityLocation = null;
        log.ActivityNotes = null;
        log.PlanActivityId = null;

        bool hasOtherData = log.SleepHours.HasValue || log.BedTime.HasValue || log.WakeTime.HasValue || log.WaterMl.HasValue || log.WeightKg.HasValue || log.MoodRate.HasValue;
        if (!hasOtherData) _context.LifestyleLogs.Remove(log);

        await _context.SaveChangesAsync();
        return null;
    }

    private async Task<LifeHealthMetrics> BuildHealthMetricsAsync(int userId, List<LifestyleLog> logs, DateOnly day)
    {
        var dayLog = logs.FirstOrDefault(l => l.LogDate == day);
        var weekLogs = logs.Where(l => l.LogDate > day.AddDays(-7) && l.LogDate <= day).ToList();
        var waterDays = weekLogs.Where(l => l.WaterMl.HasValue && l.WaterMl.Value > 0).ToList();
        var moodDays = weekLogs.Where(l => l.MoodRate.HasValue).ToList();

        var latestWeightLog = logs.Where(l => l.LogDate <= day && l.WeightKg.HasValue)
            .OrderByDescending(l => l.LogDate)
            .FirstOrDefault()
            ?? await _context.LifestyleLogs.AsNoTracking()
                .Where(l => l.UserId == userId && l.LogDate <= day && l.WeightKg != null)
                .OrderByDescending(l => l.LogDate)
                .FirstOrDefaultAsync();

        return new LifeHealthMetrics
        {
            WaterMl = dayLog?.WaterMl,
            WeightKg = dayLog?.WeightKg,
            MoodRate = dayLog?.MoodRate,
            LatestWeightKg = latestWeightLog?.WeightKg,
            LatestWeightDate = latestWeightLog?.LogDate,
            AverageWater7d = waterDays.Count > 0 ? (int)Math.Round(waterDays.Average(l => l.WaterMl!.Value)) : 0,
            AverageMood7d = moodDays.Count > 0 ? Math.Round(moodDays.Average(l => l.MoodRate!.Value), 1) : null
        };
    }

    public async Task<string?> SaveMetricsAsync(int userId, SaveMetricsInput input)
    {
        if (input.LogDate == default)
            return "Ngày ghi nhận không hợp lệ.";
        if (input.WaterMl is < 0 or > 10000)
            return "Lượng nước uống phải từ 0 đến 10.000 ml.";
        if (input.WeightKg is < 20m or > 300m)
            return "Cân nặng phải từ 20 đến 300 kg.";
        if (input.MoodRate is < 1 or > 5)
            return "Chỉ số tâm trạng phải từ 1 đến 5.";

        var log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.UserId == userId && l.LogDate == input.LogDate);
        if (log == null)
        {
            if (!input.WaterMl.HasValue && !input.WeightKg.HasValue && !input.MoodRate.HasValue)
                return null;
            log = new LifestyleLog { UserId = userId, LogDate = input.LogDate };
            _context.LifestyleLogs.Add(log);
        }

        log.WaterMl = input.WaterMl;
        log.WeightKg = input.WeightKg.HasValue ? Math.Round(input.WeightKg.Value, 2) : null;
        log.MoodRate = input.MoodRate;

        bool hasOtherData = log.SleepHours.HasValue || log.BedTime.HasValue || log.WakeTime.HasValue
            || log.PhysicalActivityMinutes.HasValue || !string.IsNullOrWhiteSpace(log.ActivityType)
            || log.WaterMl.HasValue || log.WeightKg.HasValue || log.MoodRate.HasValue;
        if (!hasOtherData)
            _context.LifestyleLogs.Remove(log);

        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> AddWaterAsync(int userId, DateOnly day, int deltaMl)
    {
        if (deltaMl is <= 0 or > 2000)
            return "Lượng nước thêm phải từ 1 đến 2000 ml.";

        var log = await _context.LifestyleLogs.FirstOrDefaultAsync(l => l.UserId == userId && l.LogDate == day);
        if (log == null)
        {
            log = new LifestyleLog { UserId = userId, LogDate = day, WaterMl = deltaMl };
            _context.LifestyleLogs.Add(log);
        }
        else
        {
            log.WaterMl = Math.Min(10000, (log.WaterMl ?? 0) + deltaMl);
        }

        await _context.SaveChangesAsync();
        return null;
    }
}
