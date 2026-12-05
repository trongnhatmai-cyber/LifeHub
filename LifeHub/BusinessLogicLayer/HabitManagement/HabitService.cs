using System.Text.RegularExpressions;
using LifeHub.BusinessLogicLayer.SystemManagement;
using LifeHub.DataAccessLayer;
using LifeHub.Models.HabitManagement;
using LifeHub.Models.ViewModels.HabitManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.HabitManagement;

public sealed class HabitService
{
    private static readonly string[] DayNames =
        { "Chủ nhật", "Thứ hai", "Thứ ba", "Thứ tư", "Thứ năm", "Thứ sáu", "Thứ bảy" };
    private readonly ApplicationDbContext _context;
    private readonly AchievementService _achievements;

    public HabitService(ApplicationDbContext context, AchievementService achievements)
    {
        _context = context;
        _achievements = achievements;
    }

    public async Task<HabitOverviewViewModel> GetOverviewAsync(int userId, DateOnly today)
    {
        var prevMonth = today.AddMonths(-1);
        var fromDate = new DateOnly(prevMonth.Year, prevMonth.Month, 1);
        var data = await LoadRangeAsync(userId, fromDate, today, includePaused: false);
        var cards = data.Habits.Select(h => Card(h, data, today)).ToList();
        return new HabitOverviewViewModel
        {
            DateLabel = today.ToString("dd/MM/yyyy"),
            ActiveCount = cards.Count,
            DoneToday = cards.Count(c => c.State == "done"),
            RateToday = cards.Count == 0 ? 0 : (int)Math.Round(cards.Count(c => c.State == "done") * 100d / cards.Count),
            BestStreak = cards.Count == 0 ? 0 : cards.Max(c => c.CurrentStreak),
            Today = cards.OrderBy(c => c.State == "done")
                .ThenBy(c => c.ReminderTime == "" ? "99:99" : c.ReminderTime).ToList(),
            TopStreaks = cards.Where(c => c.CurrentStreak > 0).OrderByDescending(c => c.CurrentStreak).Take(4).ToList(),
            Attention = cards.Where(c => c.State != "done" && c.CurrentStreak > 0)
                .OrderByDescending(c => c.CurrentStreak).Take(4).ToList(),
            Heatmap = Heatmap(data, today, 30),
            CurrentMonthHeatmap = BuildMonthCalendar(data, today, today.Year, today.Month),
            PrevMonthHeatmap = BuildMonthCalendar(data, today, prevMonth.Year, prevMonth.Month),
            Goals = data.GoalOptions
        };
    }

    public async Task<HabitListViewModel> GetListAsync(
        int userId, DateOnly today, string? status, string? frequency, string? sort, string? search)
    {
        var data = await LoadAsync(userId, today, 30, includePaused: true);
        var all = data.Habits.Select(h => Card(h, data, today)).ToList();
        var normalizedStatus = (status ?? "all").ToLowerInvariant();
        IEnumerable<HabitCardItem> query = all;
        if (normalizedStatus == "active") query = query.Where(c => c.Active);
        else if (normalizedStatus == "paused") query = query.Where(c => !c.Active);
        else normalizedStatus = "all";

        var normalizedFrequency = (frequency ?? "all").ToLowerInvariant();
        if (normalizedFrequency is "daily" or "weekly" or "monthly")
            query = query.Where(c => c.Frequency == normalizedFrequency);
        else normalizedFrequency = "all";
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c => c.Title.Contains(search.Trim(), StringComparison.OrdinalIgnoreCase));

        var normalizedSort = (sort ?? "name").ToLowerInvariant();
        query = normalizedSort switch
        {
            "streak" => query.OrderByDescending(c => c.CurrentStreak).ThenBy(c => c.Title),
            "newest" => query.OrderByDescending(c => c.Id),
            _ => query.OrderBy(c => c.Title)
        };
        if (normalizedSort is not ("streak" or "newest" or "name")) normalizedSort = "name";

        return new HabitListViewModel
        {
            Status = normalizedStatus,
            Frequency = normalizedFrequency,
            Sort = normalizedSort,
            Q = search,
            TotalCount = all.Count,
            ActiveCount = all.Count(c => c.Active),
            PausedCount = all.Count(c => !c.Active),
            Items = query.ToList(),
            Goals = data.GoalOptions
        };
    }

    public async Task<HabitTrackingViewModel> GetTrackingAsync(int userId, DateOnly today, string? date)
    {
        var day = DateOnly.TryParse(date, out var parsed) && parsed <= today ? parsed : today;
        var data = await LoadAsync(userId, today, today.DayNumber - day.DayNumber + 30, includePaused: false);
        var cards = data.Habits.Where(h => h.CreatedAt.Date <= day.ToDateTime(TimeOnly.MinValue))
            .Select(h => Card(h, data, day)).ToList();
        return new HabitTrackingViewModel
        {
            Date = day,
            IsToday = day == today,
            PrevKey = day.AddDays(-1).ToString("yyyy-MM-dd"),
            NextKey = day < today ? day.AddDays(1).ToString("yyyy-MM-dd") : null,
            DoneCount = cards.Count(c => c.State == "done"),
            Total = cards.Count,
            Items = cards.OrderBy(c => c.State == "done").ThenBy(c => c.Title).ToList(),
            Goals = data.GoalOptions
        };
    }

    public async Task<HabitStreakViewModel> GetStreakAsync(int userId, DateOnly today)
    {
        var data = await LoadAsync(userId, today, 30, includePaused: false);
        var items = data.Habits.Select(h => new HabitStreakItem
        {
            Habit = Card(h, data, today),
            Days = Enumerable.Range(0, 30).Select(i =>
            {
                var date = today.AddDays(-29 + i);
                var done = data.Logs.Any(l => l.HabitId == h.Id && l.CheckDate == date && l.IsCompleted);
                return new HabitDayCell { Date = date, Done = done ? 1 : 0, Total = 1, Level = done ? 4 : 0, IsToday = date == today };
            }).ToList()
        }).OrderByDescending(x => x.Habit.CurrentStreak).ThenBy(x => x.Habit.Title).ToList();
        return new HabitStreakViewModel
        {
            BestCurrent = items.Count == 0 ? 0 : items.Max(x => x.Habit.CurrentStreak),
            BestEver = items.Count == 0 ? 0 : items.Max(x => x.Habit.LongestStreak),
            Streaking = items.Count(x => x.Habit.CurrentStreak > 0),
            Broken = items.Count(x => x.Habit.CurrentStreak == 0),
            Items = items
        };
    }

    public async Task<HabitStatisticsViewModel> GetStatisticsAsync(int userId, DateOnly today, int? range, int? month = null, int? year = null)
    {
        var days = range is 7 or 90 ? range.Value : 30;
        var from = today.AddDays(-(days - 1));
        var missedFrom = today.AddDays(-29); // Luôn thống kê ngày bỏ lỡ 30 ngày gần nhất

        var selectedYear = year is >= 2020 and <= 2100 ? year.Value : today.Year;
        var selectedMonth = month is >= 1 and <= 12 ? month.Value : today.Month;
        var calStart = new DateOnly(selectedYear, selectedMonth, 1);
        var calEnd = new DateOnly(selectedYear, selectedMonth, DateTime.DaysInMonth(selectedYear, selectedMonth));

        var loadFrom = new[] { from, missedFrom, calStart }.Min();
        var loadTo = today > calEnd ? today : calEnd;
        var data = await LoadRangeAsync(userId, loadFrom, loadTo, includePaused: false);

        int Span(Habit habit, DateOnly start, DateOnly end)
        {
            var created = DateOnly.FromDateTime(habit.CreatedAt);
            var effectiveStart = start > created ? start : created;
            return end < effectiveStart ? 0 : end.DayNumber - effectiveStart.DayNumber + 1;
        }
        double Done(int habitId, DateOnly start, DateOnly end) =>
            data.Logs.Where(l => l.HabitId == habitId && l.IsCompleted && l.CheckDate >= start && l.CheckDate <= end)
                .Sum(l => Math.Max(1, l.CountValue));

        var rows = data.Habits.Select(h =>
        {
            var key = HabitFrequency.Normalize(h.Frequency);
            var expected = HabitFrequency.Expected(key, h.TargetPerPeriod, Span(h, from, today));
            var done = Done(h.Id, from, today);
            return new HabitStatRow
            {
                HabitId = h.Id,
                CurrentStreak = h.CurrentStreak,
                LongestStreak = Math.Max(h.LongestStreak, h.CurrentStreak),
                Title = h.Title,
                Color = SafeColor(h.ColorCode),
                FrequencyLabel = HabitFrequency.Label(key),
                Done = (int)done,
                Expected = Math.Round(expected, 1),
                Rate = HabitFrequency.Rate(done, expected)
            };
        }).Where(r => r.Expected > 0).ToList();

        var size = days == 7 ? 1 : days == 30 ? 3 : 9;
        var trend = Enumerable.Range(0, days / size).Select(bucket =>
        {
            var start = from.AddDays(bucket * size);
            var end = start.AddDays(size - 1);
            double done = 0, expected = 0;
            foreach (var habit in data.Habits)
            {
                expected += HabitFrequency.Expected(HabitFrequency.Normalize(habit.Frequency),
                    habit.TargetPerPeriod, Span(habit, start, end));
                done += Done(habit.Id, start, end);
            }
            return new HabitTrendPoint
            {
                Label = size == 1 ? start.ToString("dd/MM") : $"{start:dd/MM}",
                Rate = HabitFrequency.Rate(done, expected)
            };
        }).ToList();

        var missed = new List<HabitMissedItem>();
        foreach (var habit in data.Habits.Where(h => HabitFrequency.Normalize(h.Frequency) == HabitFrequency.Daily))
        {
            var created = DateOnly.FromDateTime(habit.CreatedAt);
            for (var date = missedFrom; date < today; date = date.AddDays(1))
            {
                if (date < created) continue;
                if (!data.Logs.Any(l => l.HabitId == habit.Id && l.CheckDate == date && l.IsCompleted))
                    missed.Add(new HabitMissedItem { HabitTitle = habit.Title, Color = SafeColor(habit.ColorCode), Date = date });
            }
        }

        var minYear = data.Habits.Count > 0 ? Math.Min(today.Year, data.Habits.Min(h => h.CreatedAt.Year)) : today.Year;
        minYear = Math.Min(minYear, selectedYear);
        var availableYears = Enumerable.Range(minYear, Math.Max(1, today.Year - minYear + 1)).Reverse().ToList();

        var totalExpected = rows.Sum(r => r.Expected);
        var ordered = rows.OrderByDescending(r => r.Rate).ThenBy(r => r.Title).ToList();
        return new HabitStatisticsViewModel
        {
            Range = days,
            SelectedMonth = selectedMonth,
            SelectedYear = selectedYear,
            AvailableYears = availableYears,
            ActivityCalendar = BuildMonthCalendar(data, today, selectedYear, selectedMonth),
            HabitCount = data.Habits.Count,
            OverallRate = HabitFrequency.Rate(rows.Sum(r => r.Done), totalExpected),
            TotalCompletions = data.Logs.Where(l => l.IsCompleted && l.CheckDate >= from && l.CheckDate <= today).Sum(l => Math.Max(1, l.CountValue)),
            MissedDays = missed.Count,
            BestCurrent = data.Habits.Count == 0 ? 0 : data.Habits.Max(h => h.CurrentStreak),
            BestEver = data.Habits.Count == 0 ? 0 : data.Habits.Max(h => Math.Max(h.LongestStreak, h.CurrentStreak)),
            Trend = trend,
            Rows = ordered,
            Missed = missed.OrderByDescending(m => m.Date).ThenBy(m => m.HabitTitle).ToList(),
            Heatmap = Heatmap(data, today, days),
            Insights = Insights(ordered, data.Logs.Where(l => l.CheckDate >= from && l.CheckDate <= today).ToList(), days)
        };
    }

    private sealed class HabitData
    {
        public List<Habit> Habits { get; init; } = new();
        public List<HabitLog> Logs { get; init; } = new();
        public Dictionary<int, string> GoalTitles { get; init; } = new();
        public List<HabitGoalOption> GoalOptions { get; init; } = new();
    }

    public async Task<string?> SaveAsync(int userId, SaveHabitInput input)
    {
        input.Title = input.Title?.Trim() ?? string.Empty;
        if (input.Frequency is not (HabitFrequency.Daily or HabitFrequency.Weekly or HabitFrequency.Monthly))
            return "Vui lòng chọn tần suất hằng ngày, hằng tuần hoặc hằng tháng.";
        var frequency = HabitFrequency.Normalize(input.Frequency);
        if (input.Title.Length is < 1 or > 150) return "Vui lòng nhập tên thói quen (tối đa 150 ký tự).";
        if (input.TargetPerPeriod is < 1 or > 31) return "Mục tiêu mỗi kỳ phải từ 1 đến 31 lần.";
        if (input.ColorCode is not { Length: 7 } || input.ColorCode[0] != '#' || !input.ColorCode.Skip(1).All(Uri.IsHexDigit))
            return "Màu hiển thị không hợp lệ.";
        if (input.GoalId.HasValue && !await _context.Goals.AnyAsync(g => g.Id == input.GoalId && g.UserId == userId))
            return "Mục tiêu đã chọn không tồn tại hoặc không thuộc tài khoản của bạn.";

        Habit? habit;
        if (input.Id > 0)
        {
            habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == input.Id && h.UserId == userId);
            if (habit == null) return "Không tìm thấy thói quen cần cập nhật.";
        }
        else
        {
            habit = new Habit { UserId = userId, CreatedAt = DateTime.Now };
            _context.Habits.Add(habit);
        }

        habit.Title = input.Title;
        habit.Frequency = frequency;
        habit.TargetPerPeriod = input.TargetPerPeriod;
        habit.ReminderTime = input.ReminderTime;
        habit.ColorCode = input.ColorCode;
        habit.GoalId = input.GoalId;
        habit.Active = input.Active;
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SetActiveAsync(int userId, int id, bool active)
    {
        var habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);
        if (habit == null) return "Không tìm thấy thói quen.";
        habit.Active = active;
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteAsync(int userId, int id)
    {
        var habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);
        if (habit == null) return "Không tìm thấy thói quen.";
        var logs = await _context.HabitLogs.Where(l => l.HabitId == id).ToListAsync();
        _context.HabitLogs.RemoveRange(logs);
        _context.Habits.Remove(habit);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> ToggleCheckInAsync(int userId, HabitCheckInInput input, DateOnly today)
    {
        if (input.CheckDate == default || input.CheckDate > today) return "Không thể check-in cho ngày trong tương lai.";
        var habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == input.HabitId && h.UserId == userId && h.Active);
        if (habit == null) return "Thói quen không tồn tại, đã tạm dừng hoặc không thuộc tài khoản của bạn.";
        if (input.CheckDate < DateOnly.FromDateTime(habit.CreatedAt)) return "Ngày check-in phải sau ngày tạo thói quen.";

        var log = await _context.HabitLogs.FirstOrDefaultAsync(l => l.HabitId == habit.Id && l.CheckDate == input.CheckDate);
        if (!input.IsCompleted)
        {
            if (log != null) _context.HabitLogs.Remove(log);
        }
        else if (log == null)
        {
            _context.HabitLogs.Add(new HabitLog { HabitId = habit.Id, CheckDate = input.CheckDate, IsCompleted = true, CountValue = 1, CheckedAt = DateTime.Now });
        }
        else if (log.CountValue < habit.TargetPerPeriod)
        {
            log.IsCompleted = true;
            log.CountValue++;
            log.CheckedAt = DateTime.Now;
        }
        else
        {
            _context.HabitLogs.Remove(log);
        }

        await RecalculateStreakAsync(habit);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> SaveCheckInAsync(int userId, HabitCheckInInput input, DateOnly today)
    {
        if (!ModelStateLikeValid(input)) return "Giá trị check-in phải từ 1 đến 1000 và ghi chú tối đa 200 ký tự.";
        if (input.CheckDate == default || input.CheckDate > today) return "Không thể check-in cho ngày trong tương lai.";
        var habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == input.HabitId && h.UserId == userId && h.Active);
        if (habit == null) return "Thói quen không tồn tại, đã tạm dừng hoặc không thuộc tài khoản của bạn.";
        if (input.CheckDate < DateOnly.FromDateTime(habit.CreatedAt)) return "Ngày check-in phải sau ngày tạo thói quen.";

        var log = await _context.HabitLogs.FirstOrDefaultAsync(l => l.HabitId == habit.Id && l.CheckDate == input.CheckDate);
        if (log == null)
        {
            log = new HabitLog { HabitId = habit.Id, CheckDate = input.CheckDate };
            _context.HabitLogs.Add(log);
        }
        log.IsCompleted = true;
        log.CountValue = input.CountValue;
        log.Note = input.Note?.Trim();
        log.CheckedAt = DateTime.Now;
        await RecalculateStreakAsync(habit);
        await _context.SaveChangesAsync();
        return null;
    }

    private async Task RecalculateStreakAsync(Habit habit)
    {
        var completed = await _context.HabitLogs.AsNoTracking()
            .Where(l => l.HabitId == habit.Id && l.IsCompleted)
            .OrderByDescending(l => l.CheckDate)
            .ToListAsync();
        var frequency = HabitFrequency.Normalize(habit.Frequency);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var countByPeriod = completed.GroupBy(l => PeriodKey(l.CheckDate, frequency))
            .ToDictionary(g => g.Key, g => g.Sum(l => Math.Max(1, l.CountValue)));
        var period = PeriodKey(today, frequency);
        var previous = PreviousPeriod(period, frequency);
        if (!countByPeriod.TryGetValue(period, out var currentDone) || currentDone < habit.TargetPerPeriod)
            period = previous;

        var streak = 0;
        while (countByPeriod.TryGetValue(period, out var done) && done >= habit.TargetPerPeriod)
        {
            streak++;
            period = PreviousPeriod(period, frequency);
        }
        habit.CurrentStreak = streak;
        habit.LongestStreak = Math.Max(habit.LongestStreak, streak);
    }

    private static int PeriodKey(DateOnly date, string frequency) => frequency switch
    {
        HabitFrequency.Weekly => date.AddDays(-(((int)date.DayOfWeek + 6) % 7)).DayNumber,
        HabitFrequency.Monthly => date.Year * 100 + date.Month,
        _ => date.DayNumber
    };

    private static int PreviousPeriod(int period, string frequency) => frequency switch
    {
        HabitFrequency.Weekly => period - 7,
        HabitFrequency.Monthly => period % 100 == 1 ? (period / 100 - 1) * 100 + 12 : period - 1,
        _ => period - 1
    };

    private static bool ModelStateLikeValid(HabitCheckInInput input) =>
        input.CountValue is >= 1 and <= 1000 && (input.Note?.Length ?? 0) <= 200;

    private Task<HabitData> LoadAsync(int userId, DateOnly today, int days, bool includePaused) =>
        LoadRangeAsync(userId, today.AddDays(-(days - 1)), today, includePaused);

    private async Task<HabitData> LoadRangeAsync(int userId, DateOnly from, DateOnly to, bool includePaused)
    {
        var query = _context.Habits.AsNoTracking().Where(h => h.UserId == userId);
        if (!includePaused) query = query.Where(h => h.Active);
        var habits = await query.OrderBy(h => h.Title).ToListAsync();
        var ids = habits.Select(h => h.Id).ToArray();
        var logs = await _context.HabitLogs.AsNoTracking()
            .Where(l => ids.Contains(l.HabitId) && l.CheckDate >= from && l.CheckDate <= to).ToListAsync();
        var goals = await _context.Goals.AsNoTracking().Where(g => g.UserId == userId).OrderBy(g => g.Title)
            .Select(g => new { g.Id, g.Title }).ToListAsync();
        return new HabitData
        {
            Habits = habits,
            Logs = logs,
            GoalTitles = goals.ToDictionary(g => g.Id, g => g.Title),
            GoalOptions = goals.Select(g => new HabitGoalOption { Id = g.Id, Title = g.Title }).ToList()
        };
    }

    private static HabitCardItem Card(Habit habit, HabitData data, DateOnly day)
    {
        var key = HabitFrequency.Normalize(habit.Frequency);
        var log = data.Logs.FirstOrDefault(l => l.HabitId == habit.Id && l.CheckDate == day && l.IsCompleted);
        var today = DateOnly.FromDateTime(DateTime.Today);
        var from7 = today.AddDays(-6);
        var done7 = data.Logs.Where(l => l.HabitId == habit.Id && l.IsCompleted && l.CheckDate >= from7)
            .Sum(l => Math.Max(1, l.CountValue));
        var span7 = Math.Min(7, Math.Max(1, today.DayNumber - DateOnly.FromDateTime(habit.CreatedAt).DayNumber + 1));
        var window = key == HabitFrequency.Weekly ? 7 : key == HabitFrequency.Monthly ? 30 : 1;
        var windowFrom = day.AddDays(-(window - 1));
        var period = data.Logs.Where(l => l.HabitId == habit.Id && l.IsCompleted &&
                                         l.CheckDate >= windowFrom && l.CheckDate <= day)
            .Sum(l => Math.Max(1, l.CountValue));
        var target = Math.Max(1, habit.TargetPerPeriod);
        var state = period >= target ? "done" : period > 0 ? "partial" : "todo";
        return new HabitCardItem
        {
            PeriodDone = period,
            State = state,
            Id = habit.Id,
            Title = habit.Title,
            Color = SafeColor(habit.ColorCode),
            Frequency = key,
            TargetPerPeriod = target,
            ReminderTime = habit.ReminderTime?.ToString("HH:mm") ?? "",
            CurrentStreak = habit.CurrentStreak,
            LongestStreak = Math.Max(habit.LongestStreak, habit.CurrentStreak),
            Active = habit.Active,
            GoalId = habit.GoalId,
            GoalTitle = habit.GoalId.HasValue && data.GoalTitles.TryGetValue(habit.GoalId.Value, out var title) ? title : "",
            DateKey = day.ToString("yyyy-MM-dd"),
            DoneOnDate = log != null,
            CountOnDate = log?.CountValue ?? 0,
            NoteOnDate = log?.Note ?? "",
            CheckedTimeOnDate = log?.CheckedAt?.ToString("HH:mm") ?? "",
            Rate7 = HabitFrequency.Rate(done7, HabitFrequency.Expected(key, habit.TargetPerPeriod, span7))
        };
    }

    private static HabitMonthCalendarViewModel BuildMonthCalendar(HabitData data, DateOnly today, int year, int month)
    {
        var first = new DateOnly(year, month, 1);
        var daysInMonth = DateTime.DaysInMonth(year, month);
        var leadingEmpty = ((int)first.DayOfWeek + 6) % 7; // Thứ 2 = 0 ... Chủ nhật = 6
        var habitLookup = data.Habits.ToDictionary(h => h.Id);

        var cells = Enumerable.Range(1, daysInMonth).Select(dayNum =>
        {
            var date = new DateOnly(year, month, dayNum);
            var isFuture = date > today;
            var live = data.Habits.Where(h => DateOnly.FromDateTime(h.CreatedAt) <= date).Select(h => h.Id).ToHashSet();
            var dayLogs = isFuture
                ? new List<HabitLog>()
                : data.Logs.Where(l => l.CheckDate == date && l.IsCompleted && live.Contains(l.HabitId)).ToList();
            var doneIds = dayLogs.Select(l => l.HabitId).Distinct().ToHashSet();
            var done = doneIds.Count;
            var rate = live.Count == 0 ? 0d : (double)done / live.Count;

            var entries = dayLogs
                .GroupBy(l => l.HabitId)
                .Select(g =>
                {
                    var h = habitLookup[g.Key];
                    var lastLog = g.OrderByDescending(x => x.CheckedAt ?? DateTime.MinValue).First();
                    return new HabitDayDetailEntry
                    {
                        Title = h.Title,
                        Color = SafeColor(h.ColorCode),
                        Count = g.Sum(x => Math.Max(1, x.CountValue)),
                        TimeText = lastLog.CheckedAt?.ToString("HH:mm") ?? ""
                    };
                })
                .OrderByDescending(e => e.Count)
                .ThenBy(e => e.Title)
                .ToList();

            return new HabitDayCell
            {
                Date = date,
                Done = done,
                Total = live.Count,
                IsToday = date == today,
                IsFuture = isFuture,
                Level = isFuture || done == 0 ? 0 : rate <= .25 ? 1 : rate <= .5 ? 2 : rate <= .75 ? 3 : 4,
                Entries = entries
            };
        }).ToList();

        return new HabitMonthCalendarViewModel
        {
            Month = month,
            Year = year,
            MonthLabel = $"Tháng {month}/{year}",
            LeadingEmptyDays = leadingEmpty,
            Cells = cells
        };
    }

    private static List<HabitDayCell> Heatmap(HabitData data, DateOnly today, int days) =>
        Enumerable.Range(0, days).Select(i =>
        {
            var date = today.AddDays(-(days - 1) + i);
            var live = data.Habits.Where(h => DateOnly.FromDateTime(h.CreatedAt) <= date).Select(h => h.Id).ToHashSet();
            var done = data.Logs.Where(l => l.CheckDate == date && l.IsCompleted && live.Contains(l.HabitId))
                .Select(l => l.HabitId).Distinct().Count();
            var rate = live.Count == 0 ? 0d : (double)done / live.Count;
            return new HabitDayCell
            {
                Date = date, Done = done, Total = live.Count, IsToday = date == today,
                Level = done == 0 ? 0 : rate <= .25 ? 1 : rate <= .5 ? 2 : rate <= .75 ? 3 : 4
            };
        }).ToList();

    private static List<string> Insights(List<HabitStatRow> rows, List<HabitLog> logs, int days)
    {
        var result = new List<string>();
        if (rows.Count == 0) return result;
        var best = rows.First();
        if (best.Done > 0)
            result.Add($"{best.Title} là thói quen bạn duy trì đều nhất trong {days} ngày qua ({best.Rate}%).");
        var low = rows.Last();
        if (rows.Count > 1 && low.Rate < 50 && low.HabitId != best.HabitId)
            result.Add($"{low.Title} đang cần được quan tâm: tỷ lệ hiện là {low.Rate}%. Bạn có thể thử giảm mục tiêu mỗi kỳ hoặc đổi giờ nhắc.");
        var completed = logs.Where(l => l.IsCompleted).ToList();
        if (completed.Count >= 5)
        {
            var top = completed.GroupBy(l => (int)l.CheckDate.DayOfWeek).OrderByDescending(g => g.Count()).First();
            result.Add($"Bạn check-in nhiều nhất vào {DayNames[top.Key].ToLowerInvariant()} ({top.Count()} lần).");
        }
        return result;
    }

    // =====================================================================
    // THAO TÁC CRUD VÀ CHECK-IN THÓI QUEN (SQL)
    // =====================================================================
    public async Task<string?> SaveHabitAsync(
        int userId,
        int? id,
        string? title,
        string? frequency,
        int targetPerPeriod,
        TimeOnly? reminderTime,
        string? colorCode,
        int? goalId,
        bool active)
    {
        var trimmed = title?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmed))
            return "Vui lòng nhập tên thói quen.";
        if (trimmed.Length > 150)
            return "Tên thói quen không được vượt quá 150 ký tự.";

        var freq = HabitFrequency.Normalize(frequency);
        if (targetPerPeriod is < 1 or > 31)
            return "Mục tiêu mỗi kỳ phải nằm trong khoảng 1 đến 31.";

        if (goalId.HasValue && !await _context.Goals.AnyAsync(g => g.Id == goalId.Value && g.UserId == userId))
            return "Mục tiêu liên kết không hợp lệ.";

        var safeColor = SafeColor(colorCode);

        if (!id.HasValue || id.Value <= 0)
        {
            _context.Habits.Add(new Habit
            {
                UserId = userId,
                Title = trimmed,
                Frequency = freq,
                TargetPerPeriod = targetPerPeriod,
                ReminderTime = reminderTime,
                ColorCode = safeColor,
                GoalId = goalId,
                Active = active,
                CurrentStreak = 0,
                LongestStreak = 0,
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();
            return null;
        }

        var habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == id.Value && h.UserId == userId);
        if (habit == null) return "Không tìm thấy thói quen cần chỉnh sửa.";

        habit.Title = trimmed;
        habit.Frequency = freq;
        habit.TargetPerPeriod = targetPerPeriod;
        habit.ReminderTime = reminderTime;
        habit.ColorCode = safeColor;
        habit.GoalId = goalId;
        habit.Active = active;
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<string?> DeleteHabitAsync(int userId, int habitId)
    {
        var habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == habitId && h.UserId == userId);
        if (habit == null) return "Không tìm thấy thói quen cần xóa.";

        var logs = await _context.HabitLogs.Where(l => l.HabitId == habitId).ToListAsync();
        if (logs.Count > 0) _context.HabitLogs.RemoveRange(logs);

        _context.Habits.Remove(habit);
        await _context.SaveChangesAsync();
        return null;
    }

    public async Task<(bool Ok, bool Active, string? Error)> ToggleActiveAsync(int userId, int habitId)
    {
        var habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == habitId && h.UserId == userId);
        if (habit == null) return (false, false, "Không tìm thấy thói quen.");

        habit.Active = !habit.Active;
        await _context.SaveChangesAsync();
        return (true, habit.Active, null);
    }

    public async Task<string?> CheckInAsync(int userId, int habitId, DateOnly checkDate, bool isCompleted)
    {
        var habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == habitId && h.UserId == userId);
        if (habit == null) return "Không tìm thấy thói quen để check-in.";

        var log = await _context.HabitLogs.FirstOrDefaultAsync(l => l.HabitId == habitId && l.CheckDate == checkDate);
        if (isCompleted)
        {
            if (log == null)
            {
                _context.HabitLogs.Add(new HabitLog
                {
                    HabitId = habitId,
                    CheckDate = checkDate,
                    IsCompleted = true,
                    CountValue = 1,
                    CheckedAt = DateTime.Now
                });
            }
            else
            {
                log.IsCompleted = true;
                log.CountValue = Math.Max(1, log.CountValue);
                log.CheckedAt = DateTime.Now;
            }
        }
        else if (log != null)
        {
            log.IsCompleted = false;
        }

        await _context.SaveChangesAsync();
        await RecalculateStreakAsync(habit);
        await _context.SaveChangesAsync();
        if (isCompleted) await _achievements.EvaluateAsync(userId);
        return null;
    }

    public async Task<string?> SaveCheckinNoteAsync(int userId, int habitId, DateOnly checkDate, int countValue, string? note)
    {
        var habit = await _context.Habits.FirstOrDefaultAsync(h => h.Id == habitId && h.UserId == userId);
        if (habit == null) return "Không tìm thấy thói quen.";

        var count = Math.Clamp(countValue, 1, 1000);
        var cleanNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (cleanNote != null && cleanNote.Length > 200) cleanNote = cleanNote[..200];

        var log = await _context.HabitLogs.FirstOrDefaultAsync(l => l.HabitId == habitId && l.CheckDate == checkDate);
        if (log == null)
        {
            _context.HabitLogs.Add(new HabitLog
            {
                HabitId = habitId,
                CheckDate = checkDate,
                IsCompleted = true,
                CountValue = count,
                Note = cleanNote,
                CheckedAt = DateTime.Now
            });
        }
        else
        {
            log.IsCompleted = true;
            log.CountValue = count;
            log.Note = cleanNote;
            log.CheckedAt = DateTime.Now;
        }

        await _context.SaveChangesAsync();
        await RecalculateStreakAsync(habit);
        await _context.SaveChangesAsync();
        await _achievements.EvaluateAsync(userId);
        return null;
    }

    private static string SafeColor(string? color) =>
        color != null && Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$") ? color : "#4f46e5";
}
