using System.Globalization;
using LifeHub.DataAccessLayer;
using LifeHub.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer;

public sealed class DashboardService
{
    private static readonly CultureInfo Vi = new("vi-VN");
    private readonly ApplicationDbContext _context;

    public DashboardService(ApplicationDbContext context) => _context = context;

    public async Task<DashboardViewModel> GetOverviewAsync(int userId, string userName)
    {
        var now = DateTime.Now;
        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);
        var todayDate = DateOnly.FromDateTime(today);
        var weekStart = today.AddDays(-6);
        var weekStartDate = DateOnly.FromDateTime(weekStart);
        var todayFormatted = now.ToString("dddd, dd/MM/yyyy", Vi);

        // 1. Công việc (tạo bởi user hoặc được giao cho user)
        var userTasks = await _context.Tasks.AsNoTracking()
            .Where(t => t.UserId == userId || t.AssignedTo == userId)
            .ToListAsync();

        var taskCategoryIds = userTasks.Where(t => t.CategoryId.HasValue).Select(t => t.CategoryId!.Value).Distinct().ToArray();
        var taskCategories = taskCategoryIds.Length == 0
            ? new Dictionary<int, string>()
            : await _context.TaskCategories.AsNoTracking()
                .Where(c => taskCategoryIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name);

        // 2. Dự án (user tạo hoặc là thành viên)
        var memberProjectIds = await _context.ProjectMembers.AsNoTracking()
            .Where(pm => pm.UserId == userId)
            .Select(pm => pm.ProjectId)
            .ToListAsync();

        var userProjects = await _context.Projects.AsNoTracking()
            .Where(p => p.CreatedBy == userId || memberProjectIds.Contains(p.Id))
            .ToListAsync();
        var projectLookup = userProjects.ToDictionary(p => p.Id);
        var allProjectIds = userProjects.Select(p => p.Id).ToArray();

        var activeProjects = userProjects
            .Where(p => !IsOneOf(p.Status, "completed", "done", "cancelled", "archived"))
            .ToList();
        var activeProjectIds = activeProjects.Select(p => p.Id).ToArray();

        var projectTaskStats = activeProjectIds.Length == 0
            ? new Dictionary<int, (int Total, int Done)>()
            : (await _context.Tasks.AsNoTracking()
                .Where(t => t.ProjectId.HasValue && !t.ParentTaskId.HasValue && activeProjectIds.Contains(t.ProjectId.Value))
                .Select(t => new { ProjectId = t.ProjectId!.Value, t.Status })
                .ToListAsync())
            .GroupBy(t => t.ProjectId)
            .ToDictionary(g => g.Key, g => (Total: g.Count(), Done: g.Count(x => IsTaskDone(x.Status))));

        var projectMilestoneStats = activeProjectIds.Length == 0
            ? new Dictionary<int, (int Total, int Done)>()
            : (await _context.ProjectMilestones.AsNoTracking()
                .Where(m => activeProjectIds.Contains(m.ProjectId))
                .Select(m => new { m.ProjectId, m.IsCompleted })
                .ToListAsync())
            .GroupBy(m => m.ProjectId)
            .ToDictionary(g => g.Key, g => (Total: g.Count(), Done: g.Count(x => x.IsCompleted)));

        var projectProgressPercent = activeProjects.Count == 0
            ? 0
            : (int)Math.Round(activeProjects.Average(p =>
            {
                projectTaskStats.TryGetValue(p.Id, out var tStat);
                projectMilestoneStats.TryGetValue(p.Id, out var mStat);
                if (tStat.Total > 0 && mStat.Total > 0)
                    return ((tStat.Done * 100.0 / tStat.Total) + (mStat.Done * 100.0 / mStat.Total)) / 2.0;
                if (tStat.Total > 0)
                    return tStat.Done * 100.0 / tStat.Total;
                if (mStat.Total > 0)
                    return mStat.Done * 100.0 / mStat.Total;
                return Math.Clamp(p.ProgressPercent, 0, 100);
            }));

        // 3. Học tập (môn học & bài tập / kỳ thi)
        var courses = await _context.Courses.AsNoTracking()
            .Where(c => c.UserId == userId)
            .ToListAsync();
        var courseLookup = courses.ToDictionary(c => c.Id);
        var courseIds = courses.Select(c => c.Id).ToArray();
        var activeCoursesCount = courses.Count(c => !IsOneOf(c.Status, "completed", "dropped", "cancelled"));

        var assignments = courseIds.Length == 0
            ? new List<LifeHub.Models.StudyManagement.Assignment>()
            : await _context.Assignments.AsNoTracking()
                .Where(a => courseIds.Contains(a.CourseId))
                .ToListAsync();

        var nextExam = assignments
            .Where(a => !a.IsSubmitted && IsOneOf(a.AssignmentType, "midterm", "final", "exam") && a.DueDate >= today)
            .OrderBy(a => a.DueDate)
            .FirstOrDefault();

        var dueSoonAssignments = assignments.Count(a =>
            !a.IsSubmitted && a.Score == null && a.DueDate >= today && a.DueDate <= today.AddDays(7));

        var gradedCourses = courses
            .Where(c => c.FinalScore.HasValue && (c.Credits ?? 0) > 0)
            .ToList();
        var gradedCredits = gradedCourses.Sum(c => c.Credits ?? 0);
        decimal? currentGpa = gradedCredits > 0
            ? Math.Round(gradedCourses.Sum(c => c.FinalScore!.Value / 10m * 4m * (c.Credits ?? 0)) / gradedCredits, 2)
            : null;

        // Xử lý danh sách công việc hôm nay, quá hạn & sắp đến hạn
        var pendingTasksCount = userTasks.Count(t => !IsTaskDone(t.Status));
        var overdueTasksCount = userTasks.Count(t => !IsTaskDone(t.Status) && t.Deadline.HasValue && t.Deadline.Value < now);
        var dueSoonTasksCount = userTasks.Count(t =>
            !IsTaskDone(t.Status) && t.Deadline.HasValue && t.Deadline.Value >= now && t.Deadline.Value <= now.AddHours(48));

        var todayCandidateTasks = userTasks
            .Where(t =>
                (t.Deadline.HasValue && t.Deadline.Value.Date == today) ||
                (!IsTaskDone(t.Status) && t.Deadline.HasValue && t.Deadline.Value < today) ||
                (!IsTaskDone(t.Status) && !t.Deadline.HasValue))
            .OrderBy(t => IsTaskDone(t.Status))
            .ThenBy(t => t.Deadline.HasValue ? (t.Deadline.Value < now ? 0 : 1) : 2)
            .ThenBy(t => t.Deadline ?? DateTime.MaxValue)
            .ThenByDescending(t => t.CreatedAt)
            .ToList();

        var todayTaskItems = todayCandidateTasks.Select(t =>
        {
            var isDone = IsTaskDone(t.Status);
            var isOverdue = !isDone && t.Deadline.HasValue && t.Deadline.Value < now;
            var category = t.ProjectId.HasValue && projectLookup.TryGetValue(t.ProjectId.Value, out var proj)
                ? proj.Name
                : t.CourseId.HasValue && courseLookup.TryGetValue(t.CourseId.Value, out var course)
                    ? (!string.IsNullOrWhiteSpace(course.CourseCode) ? course.CourseCode : course.CourseName)
                    : t.CategoryId.HasValue && taskCategories.TryGetValue(t.CategoryId.Value, out var catName)
                        ? catName
                        : t.ProjectId.HasValue ? "Dự án" : "Cá nhân";

            var dueTime = !t.Deadline.HasValue
                ? string.Empty
                : t.Deadline.Value.Date == today
                    ? t.Deadline.Value.ToString("HH:mm")
                    : t.Deadline.Value.ToString("dd/MM HH:mm");

            return new DashboardTaskItem
            {
                Id = t.Id,
                Title = t.Title,
                Priority = (t.Priority ?? "medium").ToLowerInvariant(),
                Category = category,
                DueTime = dueTime,
                IsCompleted = isDone,
                Status = NormalizeTaskStatus(t.Status),
                IsOverdue = isOverdue,
                Description = (t.Description ?? string.Empty).Trim(),
                DeadlineLabel = t.Deadline.HasValue ? t.Deadline.Value.ToString("HH:mm · dd/MM/yyyy", Vi) : "Không đặt hạn",
                EstimatedLabel = t.EstimatedMinutes is > 0 ? $"{t.EstimatedMinutes} phút" : "Chưa đặt",
                DetailUrl = t.ProjectId.HasValue ? $"/Project/Details/{t.ProjectId.Value}" : "/Task/Task"
            };
        }).ToList();

        // 4. Sự kiện sắp tới
        var events = await _context.Events.AsNoTracking()
            .Where(e => e.UserId == userId && e.StartTime >= today)
            .OrderBy(e => e.StartTime)
            .Take(5)
            .ToListAsync();

        var upcomingEvents = events.Select(e => new DashboardEventItem
        {
            Id = e.Id,
            Title = e.Title,
            Time = e.IsAllDay ? "Cả ngày" : e.StartTime.ToString("HH:mm"),
            DayLabel = e.StartTime.Date == today
                ? "Hôm nay"
                : e.StartTime.Date == tomorrow
                    ? "Ngày mai"
                    : e.StartTime.ToString("dd/MM"),
            Location = e.Location ?? string.Empty,
            Tag = DisplayEventType(e.EventType)
        }).ToList();

        // 5. Mục tiêu đang thực hiện (lấy đủ tất cả mục tiêu mở để tính đúng số lượng & trung bình)
        var allGoals = await _context.Goals.AsNoTracking()
            .Where(g => g.UserId == userId)
            .OrderByDescending(g => g.ProgressPercent)
            .ThenBy(g => g.TargetDate == null)
            .ThenBy(g => g.TargetDate)
            .ToListAsync();

        var activeGoals = allGoals
            .Where(g => !g.IsCompleted && !IsOneOf(g.Status, "completed", "cancelled", "archived"))
            .ToList();

        // 6. Thói quen đang hoạt động (lấy đủ tất cả để tính đúng số còn lại & chuỗi tốt nhất)
        var habits = await _context.Habits.AsNoTracking()
            .Where(h => h.UserId == userId && h.Active)
            .OrderBy(h => h.Title)
            .ToListAsync();
        var habitIds = habits.Select(h => h.Id).ToArray();
        var habitLookup = habits.ToDictionary(h => h.Id, h => h.Title);
        var habitGoalLookup = habits.ToDictionary(h => h.Id, h => h.GoalId);

        var prevDayStart = weekStart.AddDays(-1);
        var prevDayStartDate = weekStartDate.AddDays(-1);

        var weekHabitLogsAll = habitIds.Length == 0
            ? new List<LifeHub.Models.HabitManagement.HabitLog>()
            : await _context.HabitLogs.AsNoTracking()
                .Where(h => habitIds.Contains(h.HabitId) && h.IsCompleted && h.CheckDate >= prevDayStartDate && h.CheckDate <= todayDate)
                .ToListAsync();
        var weekHabitLogs = weekHabitLogsAll.Where(h => h.CheckDate >= weekStartDate).ToList();

        var completedTodayHabitIds = weekHabitLogs
            .Where(h => h.CheckDate == todayDate)
            .Select(h => h.HabitId)
            .ToHashSet();

        // 7. Tài chính (tổng số dư ví + thu/chi/ngân sách tháng hiện tại)
        var totalBalance = await _context.Wallets.AsNoTracking()
            .Where(w => w.UserId == userId && w.IsActive)
            .SumAsync(w => (decimal?)w.InitialBalance) ?? 0m;

        var monthStart = new DateOnly(todayDate.Year, todayDate.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var monthTransactions = await _context.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.TransactionDate >= monthStart && t.TransactionDate <= monthEnd)
            .ToListAsync();

        var monthIncome = monthTransactions
            .Where(t => string.Equals(t.TransactionType, "Income", StringComparison.OrdinalIgnoreCase))
            .Sum(t => t.Amount);
        var monthExpense = monthTransactions
            .Where(t => string.Equals(t.TransactionType, "Expense", StringComparison.OrdinalIgnoreCase))
            .Sum(t => t.Amount);

        var monthlyBudget = await _context.Budgets.AsNoTracking()
            .Where(b => b.UserId == userId && b.Month == todayDate.Month && b.Year == todayDate.Year)
            .SumAsync(b => (decimal?)b.LimitAmount) ?? 0m;

        // 8. Tuần này của bạn (Pomodoro + Công việc hoàn thành 7 ngày + Biểu đồ năng suất 7 ngày)
        var taskTitleLookup = userTasks.ToDictionary(t => t.Id, t => t.Title);
        var weekCompletedTasksAll = userTasks
            .Where(t => IsTaskDone(t.Status) && (t.CompletedAt ?? t.UpdatedAt) >= prevDayStart && (t.CompletedAt ?? t.UpdatedAt) < tomorrow)
            .ToList();
        var weekCompletedTasksList = weekCompletedTasksAll
            .Where(t => (t.CompletedAt ?? t.UpdatedAt) >= weekStart)
            .ToList();
        var weeklyCompletedTasks = weekCompletedTasksList.Count;

        var weekPomodorosAll = await _context.PomodoroSessions.AsNoTracking()
            .Where(p => p.UserId == userId && p.IsCompleted && (p.CompletedAt ?? p.StartedAt) >= prevDayStart && (p.CompletedAt ?? p.StartedAt) < tomorrow)
            .ToListAsync();
        var weekPomodoros = weekPomodorosAll
            .Where(p => (p.CompletedAt ?? p.StartedAt) >= weekStart)
            .ToList();
        var weeklyFocusMinutes = weekPomodoros.Sum(p => p.DurationMinutes);
        var focusMinutesToday = weekPomodoros
            .Where(p => (p.CompletedAt ?? p.StartedAt).Date == today)
            .Sum(p => p.DurationMinutes);

        var storedScores = await _context.ProductivityScores.AsNoTracking()
            .Where(ps => ps.UserId == userId && ps.ScoreDate >= prevDayStartDate && ps.ScoreDate <= todayDate)
            .ToDictionaryAsync(ps => ps.ScoreDate, ps => Math.Clamp(ps.ScoreValue, 0, 100));

        var goalProgressLogs = await _context.SystemLogs.AsNoTracking()
            .Where(l => l.UserId == userId && l.Action == "goal_progress" && l.Details != null && l.CreatedAt < tomorrow)
            .OrderBy(l => l.CreatedAt)
            .ThenBy(l => l.Id)
            .Select(l => new { l.Details, l.CreatedAt })
            .ToListAsync();

        var goalHistoryByGoal = new Dictionary<int, List<(DateOnly Day, int Pct)>>();
        foreach (var gl in goalProgressLogs)
        {
            var m = System.Text.RegularExpressions.Regex.Match(gl.Details ?? "", @"\[goal:(\d+)\]\s*(\d+)%");
            if (!m.Success) continue;
            if (!int.TryParse(m.Groups[1].Value, out var gid) || !int.TryParse(m.Groups[2].Value, out var gpct)) continue;
            if (!goalHistoryByGoal.TryGetValue(gid, out var list))
            {
                list = new List<(DateOnly, int)>();
                goalHistoryByGoal[gid] = list;
            }
            list.Add((DateOnly.FromDateTime(gl.CreatedAt), Math.Clamp(gpct, 0, 100)));
        }

        var trackedGoals = allGoals
            .Where(g => !IsOneOf(g.Status, "cancelled", "archived")
                        && (!g.IsCompleted || !g.TargetDate.HasValue || g.TargetDate.Value >= weekStartDate))
            .ToList();

        var hasAnyWeeklyActivity = storedScores.Count > 0 ||
            weeklyCompletedTasks > 0 ||
            weeklyFocusMinutes > 0 ||
            weekHabitLogs.Count > 0 ||
            activeGoals.Count > 0 ||
            habits.Count > 0;

        var productivityWeek = new List<DashboardChartPoint>();
        var productivityScore = 0;
        var productivityChange = 0;
        var weeklyMomentumPercent = 0;

        (int Score, bool IsStored, int TasksCount, int TaskPts, int HabitsCount, int HabitPts, int FocusMin, int FocusPts) EvalDay(DateOnly d)
        {
            var tasksCount = weekCompletedTasksAll.Count(t => DateOnly.FromDateTime((t.CompletedAt ?? t.UpdatedAt)!.Value) == d);
            var focusMin = weekPomodorosAll.Where(p => DateOnly.FromDateTime(p.CompletedAt ?? p.StartedAt) == d).Sum(p => p.DurationMinutes);
            var habitsCount = weekHabitLogsAll.Where(l => l.CheckDate == d).Select(l => l.HabitId).Distinct().Count();
            var tPts = Math.Min(40, tasksCount * 15);
            var hPts = habits.Count > 0 ? Math.Min(35, (int)Math.Round(habitsCount * 35.0 / habits.Count)) : 0;
            var fPts = Math.Min(25, (int)Math.Round(focusMin * 25.0 / 60.0));
            if (storedScores.TryGetValue(d, out var savedScore))
                return (savedScore, true, tasksCount, tPts, habitsCount, hPts, focusMin, fPts);
            return (Math.Clamp(tPts + hPts + fPts, 0, 100), false, tasksCount, tPts, habitsCount, hPts, focusMin, fPts);
        }

        if (hasAnyWeeklyActivity)
        {
            int? prevScore = EvalDay(prevDayStartDate).Score;
            for (var offset = -6; offset <= 0; offset++)
            {
                var dayDate = todayDate.AddDays(offset);
                var eval = EvalDay(dayDate);

                var dayTasks = weekCompletedTasksAll
                    .Where(t => DateOnly.FromDateTime((t.CompletedAt ?? t.UpdatedAt)!.Value) == dayDate)
                    .Select(t => t.Title)
                    .ToList();
                var dayHabits = weekHabitLogsAll
                    .Where(l => l.CheckDate == dayDate)
                    .Select(l => l.HabitId)
                    .Distinct()
                    .Select(hid => habitLookup.GetValueOrDefault(hid, "Thói quen"))
                    .ToList();
                var dayPomos = weekPomodorosAll
                    .Where(p => DateOnly.FromDateTime(p.CompletedAt ?? p.StartedAt) == dayDate)
                    .OrderByDescending(p => p.CompletedAt ?? p.StartedAt)
                    .Select(p =>
                    {
                        var target = p.TaskId.HasValue && taskTitleLookup.TryGetValue(p.TaskId.Value, out var tn)
                            ? tn
                            : p.CourseId.HasValue && courseLookup.TryGetValue(p.CourseId.Value, out var cn)
                                ? cn.CourseName
                                : "Tập trung tự do";
                        var at = (p.CompletedAt ?? p.StartedAt).ToString("HH:mm");
                        return $"{target} · {p.DurationMinutes}p ({at})";
                    })
                    .ToList();

                var goalIdsTouchedByTasks = weekCompletedTasksAll
                    .Where(t => t.GoalId.HasValue && DateOnly.FromDateTime((t.CompletedAt ?? t.UpdatedAt)!.Value) == dayDate)
                    .Select(t => t.GoalId!.Value);
                var goalIdsTouchedByHabits = weekHabitLogsAll
                    .Where(l => l.CheckDate == dayDate && habitGoalLookup.TryGetValue(l.HabitId, out var gid) && gid.HasValue)
                    .Select(l => habitGoalLookup[l.HabitId]!.Value);
                var goalIdsTouchedByLogs = goalHistoryByGoal
                    .Where(kv => kv.Value.Any(x => x.Day == dayDate))
                    .Select(kv => kv.Key);
                var goalIdsCreatedOnDay = trackedGoals
                    .Where(g => DateOnly.FromDateTime(g.CreatedAt) == dayDate)
                    .Select(g => g.Id);

                var touchedGoalIds = goalIdsTouchedByTasks
                    .Concat(goalIdsTouchedByHabits)
                    .Concat(goalIdsTouchedByLogs)
                    .Concat(goalIdsCreatedOnDay)
                    .ToHashSet();

                var dayGoals = trackedGoals
                    .Where(g => touchedGoalIds.Contains(g.Id))
                    .Select(g =>
                    {
                        int pct = g.ProgressPercent;
                        if (goalHistoryByGoal.TryGetValue(g.Id, out var hist))
                        {
                            var atOrBefore = hist.Where(x => x.Day <= dayDate).Select(x => (int?)x.Pct).LastOrDefault();
                            if (atOrBefore.HasValue) pct = atOrBefore.Value;
                        }
                        var tCnt = weekCompletedTasksAll.Count(t => t.GoalId == g.Id && DateOnly.FromDateTime((t.CompletedAt ?? t.UpdatedAt)!.Value) == dayDate);
                        var hCnt = weekHabitLogsAll.Count(l => l.CheckDate == dayDate && habitGoalLookup.TryGetValue(l.HabitId, out var hg) && hg == g.Id);
                        var parts = new List<string>();
                        if (tCnt > 0) parts.Add($"{tCnt} việc");
                        if (hCnt > 0) parts.Add($"{hCnt} thói quen");
                        return new DashboardGoalItem
                        {
                            Id = g.Id,
                            Title = g.Title,
                            ProgressPercent = Math.Clamp(pct, 0, 100),
                            Category = parts.Count > 0 ? string.Join(", ", parts) : (g.Category ?? g.GoalType)
                        };
                    })
                    .OrderByDescending(g => g.ProgressPercent)
                    .ToList();

                var goalSum = dayGoals.Sum(g => g.ProgressPercent);
                var goalAvg = dayGoals.Count > 0 ? (int)Math.Round(dayGoals.Average(g => g.ProgressPercent)) : 0;

                productivityWeek.Add(new DashboardChartPoint
                {
                    Label = DayShortLabel(dayDate.DayOfWeek),
                    DateKey = dayDate.ToString("yyyy-MM-dd"),
                    DateLabel = dayDate.ToString("dd/MM"),
                    FullLabel = dayDate == todayDate
                        ? $"Hôm nay ({dayDate:dd/MM})"
                        : dayDate == todayDate.AddDays(-1)
                            ? $"Hôm qua ({dayDate:dd/MM})"
                            : $"{DayFullLabel(dayDate.DayOfWeek)} ({dayDate:dd/MM})",
                    Value = eval.Score,
                    PrevDelta = prevScore.HasValue ? eval.Score - prevScore.Value : null,
                    IsToday = dayDate == todayDate,
                    IsStoredScore = eval.IsStored,
                    TasksDoneCount = eval.TasksCount,
                    TaskPts = eval.TaskPts,
                    HabitsDoneCount = eval.HabitsCount,
                    HabitsTotalCount = habits.Count,
                    HabitPts = eval.HabitPts,
                    FocusMinutes = eval.FocusMin,
                    FocusPts = eval.FocusPts,
                    GoalSumPercent = goalSum,
                    GoalAvgPercent = goalAvg,
                    GoalsOnDay = dayGoals,
                    CompletedTasks = dayTasks,
                    CheckedHabits = dayHabits,
                    FocusSessions = dayPomos
                });
                prevScore = eval.Score;
            }

            productivityScore = productivityWeek[^1].Value;
            productivityChange = productivityWeek[^1].PrevDelta ?? 0;
            weeklyMomentumPercent = (int)Math.Round(productivityWeek.Average(p => p.Value));
        }

        // 9. Thông báo chưa đọc
        var unreadNotificationsCount = await _context.Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == userId && !n.IsRead);

        // 10. Hoạt động gần đây (tổng hợp từ Công việc, Thói quen, Tài chính, Mục tiêu, Dự án)
        var recentActivities = await BuildRecentActivitiesAsync(
            userId, now, todayDate, userTasks, allGoals, habitLookup, allProjectIds, projectLookup);

        return new DashboardViewModel
        {
            UserName = userName,
            TodayDateFormatted = todayFormatted,
            WeeklyMomentumPercent = weeklyMomentumPercent,
            PendingTasksCount = pendingTasksCount,
            ActiveProjectsCount = activeProjects.Count,
            CurrentGpa = currentGpa,
            TotalBalance = totalBalance,
            TodayTasks = todayTaskItems,
            UpcomingEvents = upcomingEvents,
            Goals = activeGoals.Select(g => new DashboardGoalItem
            {
                Id = g.Id,
                Title = g.Title,
                ProgressPercent = g.ProgressPercent,
                Category = g.Category ?? g.GoalType
            }).ToList(),
            Habits = habits.Select(h => new DashboardHabitItem
            {
                Id = h.Id,
                Title = h.Title,
                StreakDays = h.CurrentStreak,
                IsCompletedToday = completedTodayHabitIds.Contains(h.Id)
            }).ToList(),
            ProductivityScore = productivityScore,
            ProductivityChange = productivityChange,
            FocusMinutesToday = focusMinutesToday,
            ProductivityWeek = productivityWeek,
            MonthIncome = monthIncome,
            MonthExpense = monthExpense,
            MonthlyBudget = monthlyBudget,
            NextExamName = nextExam?.Title ?? string.Empty,
            NextExamDays = nextExam != null ? (nextExam.DueDate.Date - today).Days : 0,
            DueSoonAssignments = dueSoonAssignments,
            UnreadNotificationsCount = unreadNotificationsCount,
            OverdueTasksCount = overdueTasksCount,
            DueSoonTasksCount = dueSoonTasksCount,
            WeeklyCompletedTasks = weeklyCompletedTasks,
            WeeklyFocusMinutes = weeklyFocusMinutes,
            ActiveCoursesCount = activeCoursesCount,
            ProjectProgressPercent = projectProgressPercent,
            RecentActivities = recentActivities
        };
    }

    private async Task<List<DashboardActivityItem>> BuildRecentActivitiesAsync(
        int userId,
        DateTime now,
        DateOnly todayDate,
        List<LifeHub.Models.TaskManagement.Task> userTasks,
        List<LifeHub.Models.GoalManagement.Goal> allGoals,
        Dictionary<int, string> habitLookup,
        int[] projectIds,
        Dictionary<int, LifeHub.Models.ProjectManagement.Project> projectLookup)
    {
        var items = new List<(DateTime When, DashboardActivityItem Item)>();

        // Công việc gần đây (ưu tiên công việc vừa hoàn thành hoặc vừa tạo)
        foreach (var t in userTasks
            .Select(t => new { Task = t, When = (IsTaskDone(t.Status) ? t.CompletedAt : null) ?? t.UpdatedAt ?? t.CreatedAt })
            .OrderByDescending(x => x.When)
            .Take(6))
        {
            var verb = IsTaskDone(t.Task.Status) ? "Hoàn thành công việc" : "Cập nhật công việc";
            var deadlineStr = t.Task.Deadline.HasValue ? t.Task.Deadline.Value.ToString("HH:mm dd/MM/yyyy") : "Không đặt hạn";
            var targetLink = t.Task.ProjectId.HasValue ? $"/Project/Details/{t.Task.ProjectId.Value}" : "/Task/Task";
            items.Add((t.When, new DashboardActivityItem
            {
                Kind = "task",
                Title = t.Task.Title,
                Text = $"{verb}: {t.Task.Title}",
                TimeAgo = FormatTimeAgo(t.When, now),
                TimeExact = t.When.ToString("HH:mm · dd/MM/yyyy"),
                ModuleLabel = t.Task.ProjectId.HasValue ? "Công việc dự án" : "Công việc",
                DetailNote = $"{verb}. Hạn chót: {deadlineStr}.{(string.IsNullOrWhiteSpace(t.Task.Description) ? "" : " Mô tả: " + t.Task.Description.Trim())}",
                Link = targetLink,
                LinkLabel = t.Task.ProjectId.HasValue ? "Mở dự án" : "Mở trong Công việc"
            }));
        }

        // Thói quen check-in gần đây
        if (habitLookup.Count > 0)
        {
            var habitIds = habitLookup.Keys.ToArray();
            var recentLogs = await _context.HabitLogs.AsNoTracking()
                .Where(l => habitIds.Contains(l.HabitId) && l.IsCompleted)
                .OrderByDescending(l => l.CheckDate)
                .ThenByDescending(l => l.Id)
                .Take(5)
                .ToListAsync();

            foreach (var log in recentLogs)
            {
                var when = log.CheckedAt ?? (log.CheckDate == todayDate
                    ? now
                    : log.CheckDate.ToDateTime(new TimeOnly(23, 59)));
                var title = habitLookup.GetValueOrDefault(log.HabitId, "Thói quen");
                items.Add((when, new DashboardActivityItem
                {
                    Kind = "habit",
                    Title = title,
                    Text = $"Check-in thói quen: {title}",
                    TimeAgo = log.CheckDate == todayDate
                        ? "Hôm nay"
                        : log.CheckDate == todayDate.AddDays(-1)
                            ? "Hôm qua"
                            : log.CheckDate.ToString("dd/MM/yyyy"),
                    TimeExact = log.CheckedAt.HasValue ? log.CheckedAt.Value.ToString("HH:mm · dd/MM/yyyy") : log.CheckDate.ToString("dd/MM/yyyy"),
                    ModuleLabel = "Thói quen",
                    DetailNote = $"Đã check-in thói quen “{title}” ngày {log.CheckDate:dd/MM/yyyy}.{(string.IsNullOrWhiteSpace(log.Note) ? "" : " Ghi chú: " + log.Note.Trim())}",
                    Link = "/Habit/HabitTracking",
                    LinkLabel = "Mở trong Thói quen"
                }));
            }
        }

        // Giao dịch tài chính gần đây
        var recentTransactions = await _context.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .Take(5)
            .ToListAsync();

        foreach (var tx in recentTransactions)
        {
            var prefix = string.Equals(tx.TransactionType, "Income", StringComparison.OrdinalIgnoreCase)
                ? "Thu nhập"
                : string.Equals(tx.TransactionType, "Transfer", StringComparison.OrdinalIgnoreCase)
                    ? "Chuyển tiền"
                    : "Chi tiêu";
            var desc = !string.IsNullOrWhiteSpace(tx.Note) ? $" ({tx.Note})" : string.Empty;
            items.Add((tx.CreatedAt, new DashboardActivityItem
            {
                Kind = "finance",
                Title = $"{prefix} {tx.Amount:N0} ₫",
                Text = $"{prefix} {tx.Amount:N0} ₫{desc}",
                TimeAgo = FormatTimeAgo(tx.CreatedAt, now),
                TimeExact = tx.CreatedAt.ToString("HH:mm · dd/MM/yyyy"),
                ModuleLabel = "Tài chính",
                DetailNote = $"Giao dịch {prefix.ToLowerInvariant()} ngày {tx.TransactionDate:dd/MM/yyyy}, số tiền {tx.Amount:N0} ₫.{(string.IsNullOrWhiteSpace(tx.Note) ? "" : " Ghi chú: " + tx.Note.Trim())}",
                Link = "/Finance/Transaction",
                LinkLabel = "Mở trong Tài chính"
            }));
        }

        // Mục tiêu gần đây
        foreach (var g in allGoals.OrderByDescending(g => g.CreatedAt).Take(4))
        {
            var text = g.IsCompleted
                ? $"Hoàn thành mục tiêu: {g.Title}"
                : $"Mục tiêu: {g.Title} ({g.ProgressPercent}%)";
            items.Add((g.CreatedAt, new DashboardActivityItem
            {
                Kind = "goal",
                Title = g.Title,
                Text = text,
                TimeAgo = FormatTimeAgo(g.CreatedAt, now),
                TimeExact = g.CreatedAt.ToString("HH:mm · dd/MM/yyyy"),
                ModuleLabel = "Mục tiêu",
                DetailNote = $"Tiến độ hiện tại: {g.ProgressPercent}% · Hạn mục tiêu: {(g.TargetDate.HasValue ? g.TargetDate.Value.ToString("dd/MM/yyyy") : "Không đặt")}.",
                Link = "/Goal",
                LinkLabel = "Mở trong Mục tiêu"
            }));
        }

        // Hoạt động dự án gần đây
        if (projectIds.Length > 0)
        {
            var projectActivities = await _context.ProjectActivities.AsNoTracking()
                .Where(a => projectIds.Contains(a.ProjectId))
                .OrderByDescending(a => a.CreatedAt)
                .Take(5)
                .ToListAsync();

            foreach (var a in projectActivities)
            {
                var projName = projectLookup.TryGetValue(a.ProjectId, out var proj) ? proj.Name : "Dự án";
                var detail = !string.IsNullOrWhiteSpace(a.Detail) ? a.Detail : a.Action;
                items.Add((a.CreatedAt, new DashboardActivityItem
                {
                    Kind = "project",
                    Title = projName,
                    Text = $"{projName}: {detail}",
                    TimeAgo = FormatTimeAgo(a.CreatedAt, now),
                    TimeExact = a.CreatedAt.ToString("HH:mm · dd/MM/yyyy"),
                    ModuleLabel = "Dự án",
                    DetailNote = detail,
                    Link = $"/Project/Details/{a.ProjectId}",
                    LinkLabel = "Mở chi tiết dự án"
                }));
            }
        }

        return items
            .OrderByDescending(x => x.When)
            .Take(8)
            .Select(x => x.Item)
            .ToList();
    }

    private static bool IsTaskDone(string? status) =>
        string.Equals(status, "done", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(status, "completed", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeTaskStatus(string? status)
    {
        if (IsTaskDone(status)) return "completed";
        if (string.Equals(status, "in_progress", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "doing", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, "review", StringComparison.OrdinalIgnoreCase))
            return "in_progress";
        return "todo";
    }

    private static bool IsOneOf(string? value, params string[] candidates)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var trimmed = value.Trim();
        foreach (var candidate in candidates)
        {
            if (string.Equals(trimmed, candidate, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static string DayShortLabel(DayOfWeek dow) => dow switch
    {
        DayOfWeek.Monday => "T2",
        DayOfWeek.Tuesday => "T3",
        DayOfWeek.Wednesday => "T4",
        DayOfWeek.Thursday => "T5",
        DayOfWeek.Friday => "T6",
        DayOfWeek.Saturday => "T7",
        _ => "CN"
    };

    private static string DayFullLabel(DayOfWeek dow) => dow switch
    {
        DayOfWeek.Monday => "Thứ Hai",
        DayOfWeek.Tuesday => "Thứ Ba",
        DayOfWeek.Wednesday => "Thứ Tư",
        DayOfWeek.Thursday => "Thứ Năm",
        DayOfWeek.Friday => "Thứ Sáu",
        DayOfWeek.Saturday => "Thứ Bảy",
        _ => "Chủ Nhật"
    };

    private static string DisplayEventType(string? raw) => (raw ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "meeting" or "họp" => "Họp",
        "study" or "học tập" => "Học tập",
        "work" or "công việc" => "Công việc",
        "project" or "dự án" => "Dự án",
        "life" or "sinh hoạt" => "Sinh hoạt",
        "personal" or "cá nhân" => "Cá nhân",
        "other" or "khác" => "Khác",
        "" => string.Empty,
        _ => raw!.Trim()
    };

    private static string FormatTimeAgo(DateTime when, DateTime now)
    {
        var diff = now - when;
        if (diff.TotalMinutes < 1) return "Vừa xong";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes} phút trước";
        if (diff.TotalHours < 24 && when.Date == now.Date) return $"{(int)diff.TotalHours} giờ trước";
        if (when.Date == now.Date.AddDays(-1)) return "Hôm qua";
        if (diff.TotalDays < 7) return $"{Math.Max(1, (int)diff.TotalDays)} ngày trước";
        return when.ToString("dd/MM/yyyy");
    }
}
