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
        new("habit_streak_7", "Chuỗi 7 ngày", "Duy trì một thói quen 7 ngày liên tiếp.", "🔥", "habit_streak", 7, 30),
        new("goal_completed", "Về đích", "Hoàn thành một mục tiêu cá nhân.", "🎯", "goals_completed", 1, 40),
        new("savings_achieved", "Người tiết kiệm", "Đạt một mục tiêu tiết kiệm.", "💰", "savings_goal", 1, 40),
        new("pomodoro_10", "Tập trung cao độ", "Hoàn thành 10 phiên Pomodoro.", "⏱️", "pomodoro_count", 10, 35)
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

        var pomodoroDone = await _context.PomodoroSessions.AsNoTracking()
            .CountAsync(p => p.UserId == userId && p.IsCompleted);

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
            var met = ach.ConditionType switch
            {
                "tasks_completed" => tasksDone >= threshold,
                "habit_streak" => maxStreak >= threshold,
                "goals_completed" => goalsDone >= threshold,
                "savings_goal" => savingsDone >= threshold,
                "pomodoro_count" => pomodoroDone >= threshold,
                _ => false
            };

            if (!met) continue;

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
}
