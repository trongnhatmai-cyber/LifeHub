using LifeHub.DataAccessLayer;
using LifeHub.Models.LifestyleManagement;
using LifeHub.Models.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

/// <summary>
/// Quản lý danh mục huy hiệu thực tế và tự động trao thưởng vào UserAchievements
/// kèm thông báo chúc mừng khi người dùng đạt cột mốc công việc, thói quen, mục tiêu, tiết kiệm và Pomodoro.
/// </summary>
public sealed class AchievementService
{
    private readonly ApplicationDbContext _context;

    private sealed record BadgeDef(string Code, string Title, string Description, string Icon, string ConditionType, int ConditionValue, int Points);

    private static readonly BadgeDef[] Catalog =
    {
        new("first_task", "Bước đầu tiên", "Hoàn thành công việc đầu tiên.", "🏁", "tasks_completed", 1, 10),
        new("task_10", "Người hành động", "Hoàn thành 10 công việc.", "⚡", "tasks_completed", 10, 30),
        new("task_30", "Chuyên gia thực thi", "Hoàn thành 30 công việc.", "🚀", "tasks_completed", 30, 60),
        new("habit_streak_7", "Chuỗi 7 ngày", "Duy trì một thói quen 7 ngày liên tiếp.", "🔥", "habit_streak", 7, 30),
        new("habit_streak_21", "Thói quen vững chắc", "Duy trì một thói quen 21 ngày liên tiếp.", "💎", "habit_streak", 21, 75),
        new("goal_completed", "Về đích", "Hoàn thành một mục tiêu cá nhân.", "🎯", "goals_completed", 1, 40),
        new("goal_3", "Chinh phục mục tiêu", "Hoàn thành 3 mục tiêu cá nhân.", "🏆", "goals_completed", 3, 80),
        new("savings_achieved", "Người tiết kiệm", "Đạt một mục tiêu tiết kiệm.", "💰", "savings_goal", 1, 40),
        new("finance_tx_20", "Quản lý chi tiêu", "Ghi nhận 20 giao dịch tài chính.", "📊", "finance_tx", 20, 35),
        new("pomodoro_10", "Tập trung cao độ", "Hoàn thành 10 phiên Pomodoro.", "⏱️", "pomodoro_count", 10, 35),
        new("pomodoro_50", "Bậc thầy tập trung", "Hoàn thành 50 phiên Pomodoro.", "🧠", "pomodoro_count", 50, 90),
        new("study_submit_5", "Học tập chăm chỉ", "Hoàn thành 5 bài tập môn học.", "📚", "assignments_submitted", 5, 30),
        new("lifestyle_7", "Sống cân bằng", "Ghi nhận sinh hoạt cá nhân 7 ngày.", "🌿", "lifestyle_days", 7, 35),
        new("notes_5", "Người tích lũy tri thức", "Tạo ít nhất 5 ghi chú kiến thức.", "📝", "notes_count", 5, 25),
        new("checkin_first", "Có mặt đúng hẹn", "Thực hiện điểm danh hằng ngày lần đầu tiên.", "📅", "checkin_count", 1, 10),
        new("checkin_streak_7", "Chuyên cần 7 ngày", "Điểm danh liên tiếp 7 ngày.", "🌟", "checkin_streak", 7, 50)
    };

    public AchievementService(ApplicationDbContext context) => _context = context;

    public static async Task EnsureCatalogAsync(IServiceProvider services, ILogger logger)
    {
        try
        {
            using var scope = services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var existingCodes = await db.Achievements.AsNoTracking()
                .Select(a => a.BadgeCode)
                .ToListAsync();
            var set = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);

            var added = false;
            foreach (var b in Catalog)
            {
                if (set.Contains(b.Code)) continue;
                db.Achievements.Add(new Achievement
                {
                    BadgeCode = b.Code,
                    Title = b.Title,
                    Description = b.Description,
                    BadgeIcon = b.Icon,
                    ConditionType = b.ConditionType,
                    ConditionValue = b.ConditionValue,
                    PointsReward = b.Points
                });
                added = true;
            }

            if (added) await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Không thể đồng bộ danh mục huy hiệu thành tựu.");
        }
    }

    public async Task EvaluateAsync(int userId)
    {
        if (userId <= 0) return;

        var achievements = await _context.Achievements.AsNoTracking().ToListAsync();
        if (achievements.Count == 0) return;

        var earnedIds = await _context.UserAchievements.AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => u.AchievementId)
            .ToHashSetAsync();

        if (earnedIds.Count >= achievements.Count) return;

        var tasksDone = await _context.Tasks.AsNoTracking()
            .CountAsync(t => (t.UserId == userId || t.AssignedTo == userId) && t.Status == "done");

        var habitStreaks = await _context.Habits.AsNoTracking()
            .Where(h => h.UserId == userId)
            .Select(h => new { h.CurrentStreak, h.LongestStreak })
            .ToListAsync();
        var maxStreak = habitStreaks.Count == 0
            ? 0
            : habitStreaks.Max(h => Math.Max(h.CurrentStreak, h.LongestStreak));

        var goalsDone = await _context.Goals.AsNoTracking()
            .CountAsync(g => g.UserId == userId && g.IsCompleted);

        var savingsDone = await _context.SavingsGoals.AsNoTracking()
            .CountAsync(s => s.UserId == userId && s.IsAchieved);

        var financeTx = await _context.Transactions.AsNoTracking()
            .CountAsync(tr => tr.UserId == userId);

        var pomodoroDone = await _context.PomodoroSessions.AsNoTracking()
            .CountAsync(p => p.UserId == userId && p.IsCompleted);

        var assignmentsDone = await (from a in _context.Assignments.AsNoTracking()
                                     join c in _context.Courses.AsNoTracking() on a.CourseId equals c.Id
                                     where c.UserId == userId && a.IsSubmitted
                                     select a.Id).CountAsync();

        var lifestyleDays = await _context.LifestyleLogs.AsNoTracking()
            .Where(l => l.UserId == userId)
            .Select(l => l.LogDate)
            .Distinct()
            .CountAsync();

        var notesCount = await _context.Notes.AsNoTracking()
            .CountAsync(n => n.UserId == userId);

        var checkinDates = await _context.DailyCheckins.AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => c.CheckDate)
            .ToListAsync();
        var checkinCount = checkinDates.Count;
        var checkinStreak = ComputeCheckinStreak(checkinDates, DateOnly.FromDateTime(DateTime.Today));

        var notifyPush = await _context.UserSettings.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => (bool?)s.NotifyPush)
            .FirstOrDefaultAsync() ?? true;

        var now = DateTime.Now;
        var newlyUnlocked = new List<Achievement>();

        foreach (var ach in achievements)
        {
            if (earnedIds.Contains(ach.Id)) continue;
            var threshold = ach.ConditionValue ?? 1;
            var current = MetricFor(ach.ConditionType, tasksDone, maxStreak, goalsDone, savingsDone, financeTx, pomodoroDone, assignmentsDone, lifestyleDays, notesCount, checkinCount, checkinStreak);
            if (current < threshold) continue;

            _context.UserAchievements.Add(new UserAchievement
            {
                UserId = userId,
                AchievementId = ach.Id,
                EarnedAt = now
            });
            newlyUnlocked.Add(ach);
        }

        if (newlyUnlocked.Count == 0) return;

        if (notifyPush)
        {
            foreach (var ach in newlyUnlocked)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = userId,
                    Title = "Mở khóa thành tựu mới",
                    Message = $"Chúc mừng! Bạn vừa nhận được huy hiệu “{ach.Title}” (+{ach.PointsReward} điểm).",
                    LinkUrl = "/Settings/Achievements",
                    NotificationType = "achievement",
                    RefType = "achievement",
                    RefId = ach.Id,
                    IsRead = false,
                    CreatedAt = now
                });
            }
        }

        await _context.SaveChangesAsync();
    }

    public async Task<(bool Ok, int PointsEarned, int Streak, string Message)> DailyCheckinAsync(int userId)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        if (await _context.DailyCheckins.AnyAsync(c => c.UserId == userId && c.CheckDate == today))
            return (false, 0, 0, "Hôm nay bạn đã điểm danh rồi. Hãy quay lại vào ngày mai!");

        var dates = await _context.DailyCheckins.AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => c.CheckDate)
            .ToListAsync();
        dates.Add(today);
        var streak = ComputeCheckinStreak(dates, today);
        var points = streak > 0 && streak % 7 == 0 ? 15 : 10;

        _context.DailyCheckins.Add(new DailyCheckin
        {
            UserId = userId,
            CheckDate = today,
            PointsEarned = points,
            CreatedAt = DateTime.Now
        });
        _context.SystemLogs.Add(new SystemLog
        {
            UserId = userId,
            Action = "checkin",
            Details = $"Điểm danh hằng ngày (+{points} điểm, chuỗi {streak} ngày)",
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        await EvaluateAsync(userId);

        var bonusText = points > 10 ? " (thưởng chuỗi 7 ngày!)" : "";
        return (true, points, streak, $"Điểm danh thành công! Bạn nhận được +{points} điểm{bonusText}. Chuỗi hiện tại: {streak} ngày.");
    }

    public async Task<LifeHub.Models.ViewModels.SystemManagement.AchievementPageViewModel> BuildPageViewModelAsync(int userId)
    {
        await EvaluateAsync(userId);

        var earned = await _context.UserAchievements.AsNoTracking()
            .Where(u => u.UserId == userId)
            .ToDictionaryAsync(u => u.AchievementId, u => u.EarnedAt);

        var checkins = await _context.DailyCheckins.AsNoTracking()
            .Where(c => c.UserId == userId)
            .ToListAsync();
        var today = DateOnly.FromDateTime(DateTime.Today);
        var checkinDates = checkins.Select(c => c.CheckDate).ToList();
        var checkedInToday = checkinDates.Contains(today);
        var checkinStreak = ComputeCheckinStreak(checkinDates, today);
        var checkinPoints = checkins.Sum(c => c.PointsEarned);

        var tasksDone = await _context.Tasks.AsNoTracking().CountAsync(t => (t.UserId == userId || t.AssignedTo == userId) && t.Status == "done");
        var habitStreaks = await _context.Habits.AsNoTracking().Where(h => h.UserId == userId).Select(h => new { h.CurrentStreak, h.LongestStreak }).ToListAsync();
        var maxStreak = habitStreaks.Count == 0 ? 0 : habitStreaks.Max(h => Math.Max(h.CurrentStreak, h.LongestStreak));
        var goalsDone = await _context.Goals.AsNoTracking().CountAsync(g => g.UserId == userId && g.IsCompleted);
        var savingsDone = await _context.SavingsGoals.AsNoTracking().CountAsync(s => s.UserId == userId && s.IsAchieved);
        var financeTx = await _context.Transactions.AsNoTracking().CountAsync(tr => tr.UserId == userId);
        var pomodoroDone = await _context.PomodoroSessions.AsNoTracking().CountAsync(p => p.UserId == userId && p.IsCompleted);
        var assignmentsDone = await (from a in _context.Assignments.AsNoTracking() join c in _context.Courses.AsNoTracking() on a.CourseId equals c.Id where c.UserId == userId && a.IsSubmitted select a.Id).CountAsync();
        var lifestyleDays = await _context.LifestyleLogs.AsNoTracking().Where(l => l.UserId == userId).Select(l => l.LogDate).Distinct().CountAsync();
        var notesCount = await _context.Notes.AsNoTracking().CountAsync(n => n.UserId == userId);

        var achievements = await _context.Achievements.AsNoTracking()
            .OrderBy(a => a.PointsReward)
            .ThenBy(a => a.Id)
            .ToListAsync();

        var items = achievements.Select(a =>
        {
            var isEarned = earned.TryGetValue(a.Id, out var at);
            var target = Math.Max(1, a.ConditionValue ?? 1);
            var cur = MetricFor(a.ConditionType, tasksDone, maxStreak, goalsDone, savingsDone, financeTx, pomodoroDone, assignmentsDone, lifestyleDays, notesCount, checkinDates.Count, checkinStreak);
            var clamped = Math.Min(cur, target);
            var pct = isEarned ? 100 : (int)Math.Clamp(Math.Round(clamped * 100.0 / target), 0, 100);
            var unit = UnitFor(a.ConditionType);

            return new LifeHub.Models.ViewModels.SystemManagement.AchievementItem
            {
                Id = a.Id,
                BadgeCode = a.BadgeCode,
                Title = a.Title,
                Description = a.Description ?? string.Empty,
                Icon = string.IsNullOrWhiteSpace(a.BadgeIcon) ? "★" : a.BadgeIcon!,
                PointsReward = a.PointsReward,
                EarnedAt = isEarned ? at : null,
                ProgressPercent = pct,
                ProgressLabel = $"{clamped} / {target} {unit}".Trim()
            };
        }).OrderByDescending(i => i.IsEarned).ThenBy(i => i.PointsReward).ToList();

        var totalPoints = items.Where(i => i.IsEarned).Sum(i => i.PointsReward) + checkinPoints;
        var (level, rankTitle, benefit, nextTitle, prevCap, nextCap) = ResolveRank(totalPoints);
        var rankPct = nextCap.HasValue && nextCap.Value > prevCap
            ? (int)Math.Clamp(Math.Round((totalPoints - prevCap) * 100.0 / (nextCap.Value - prevCap)), 0, 100)
            : 100;

        return new LifeHub.Models.ViewModels.SystemManagement.AchievementPageViewModel
        {
            Items = items,
            CheckinPoints = checkinPoints,
            CheckedInToday = checkedInToday,
            CheckinStreak = checkinStreak,
            TotalCheckinDays = checkinDates.Count,
            RankLevel = level,
            RankTitle = rankTitle,
            RankBenefit = benefit,
            NextRankTitle = nextTitle,
            NextRankPoints = nextCap,
            RankProgressPercent = rankPct
        };
    }

    private static int MetricFor(string? type, int tasksDone, int maxStreak, int goalsDone, int savingsDone, int financeTx, int pomodoroDone, int assignmentsDone, int lifestyleDays, int notesCount, int checkinCount, int checkinStreak) =>
        type switch
        {
            "tasks_completed" => tasksDone,
            "habit_streak" => maxStreak,
            "goals_completed" => goalsDone,
            "savings_goal" => savingsDone,
            "finance_tx" => financeTx,
            "pomodoro_count" => pomodoroDone,
            "assignments_submitted" => assignmentsDone,
            "lifestyle_days" => lifestyleDays,
            "notes_count" => notesCount,
            "checkin_count" => checkinCount,
            "checkin_streak" => checkinStreak,
            _ => 0
        };

    private static string UnitFor(string? type) => type switch
    {
        "tasks_completed" => "công việc",
        "habit_streak" => "ngày streak",
        "goals_completed" => "mục tiêu",
        "savings_goal" => "mục tiêu tiết kiệm",
        "finance_tx" => "giao dịch",
        "pomodoro_count" => "phiên",
        "assignments_submitted" => "bài tập",
        "lifestyle_days" => "ngày",
        "notes_count" => "ghi chú",
        "checkin_count" => "lần điểm danh",
        "checkin_streak" => "ngày liên tiếp",
        _ => "mốc"
    };

    private static int ComputeCheckinStreak(IEnumerable<DateOnly> dates, DateOnly today)
    {
        var set = dates.ToHashSet();
        var cursor = set.Contains(today) ? today : today.AddDays(-1);
        var streak = 0;
        while (set.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }
        return streak;
    }

    private static (int Level, string Title, string Benefit, string? NextTitle, int PrevCap, int? NextCap) ResolveRank(int pts) =>
        pts >= 500 ? (5, "Huyền thoại LifeHub", "Danh hiệu cao nhất: Tinh hoa LifeHub — mở khóa toàn bộ mốc danh hiệu hồ sơ.", null, 500, null)
        : pts >= 300 ? (4, "Bậc thầy hiệu suất", "Danh hiệu: Hiệu suất cao — thể hiện kỷ luật ổn định trên toàn hệ thống.", "Huyền thoại LifeHub", 300, 500)
        : pts >= 150 ? (3, "Chuyên gia kỷ luật", "Danh hiệu: Kỷ luật thép — khẳng định thói quen & mục tiêu vững vàng.", "Bậc thầy hiệu suất", 150, 300)
        : pts >= 50 ? (2, "Người kiên trì", "Danh hiệu: Bền bỉ — bạn đã bắt đầu hình thành nhịp làm việc tích cực.", "Chuyên gia kỷ luật", 50, 150)
        : (1, "Tân binh LifeHub", "Tích lũy điểm qua điểm danh hằng ngày & mở khóa huy hiệu để thăng cấp danh hiệu.", "Người kiên trì", 0, 50);
}
