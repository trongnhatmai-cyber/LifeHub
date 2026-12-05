using LifeHub.DataAccessLayer;
using LifeHub.Models.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

/// <summary>
/// Tự động tạo nhắc nhở thông minh (tối đa 1 lần/ngày mỗi mục) khi người dùng bật NotifyPush:
/// - Công việc sắp đến hạn hôm nay hoặc quá hạn gần đây
/// - Bài tập sắp nộp trong 48 giờ tới
/// - Ngân sách tháng chạm ngưỡng cảnh báo hoặc vượt hạn mức
/// </summary>
public sealed class SmartReminderService
{
    private readonly ApplicationDbContext _context;

    public SmartReminderService(ApplicationDbContext context) => _context = context;

    public async Task SyncForUserAsync(int userId)
    {
        if (userId <= 0) return;

        var notifyPush = await _context.UserSettings.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => (bool?)s.NotifyPush)
            .FirstOrDefaultAsync() ?? true;

        if (!notifyPush) return;

        var now = DateTime.Now;
        var todayStart = now.Date;
        var tomorrowEnd = todayStart.AddDays(2);
        var weekAgo = todayStart.AddDays(-7);

        // Lấy danh sách (NotificationType, RefType, RefId) đã gửi trong ngày hôm nay để chống trùng lặp
        var sentToday = await _context.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && n.CreatedAt >= todayStart && n.RefId.HasValue)
            .Select(n => new { n.NotificationType, n.RefType, RefId = n.RefId!.Value })
            .ToListAsync();

        bool AlreadySent(string type, string refType, int refId) =>
            sentToday.Any(x => x.NotificationType == type && x.RefType == refType && x.RefId == refId);

        var added = false;

        // 1. Công việc đến hạn hôm nay, sắp đến hạn trong 48h hoặc quá hạn (trong 7 ngày)
        var dueTasks = await _context.Tasks.AsNoTracking()
            .Where(t => (t.UserId == userId || t.AssignedTo == userId)
                        && t.Status != "done" && t.Status != "cancelled"
                        && t.Deadline.HasValue && t.Deadline.Value >= weekAgo && t.Deadline.Value <= tomorrowEnd)
            .OrderBy(t => t.Deadline)
            .Take(8)
            .Select(t => new { t.Id, t.Title, Deadline = t.Deadline!.Value })
            .ToListAsync();

        foreach (var t in dueTasks)
        {
            if (AlreadySent("task_deadline", "task", t.Id)) continue;
            var overdue = t.Deadline < now;
            var isToday = t.Deadline.Date == todayStart;
            _context.Notifications.Add(new Notification
            {
                UserId = userId,
                Title = overdue ? "Công việc đã quá hạn" : isToday ? "Công việc đến hạn hôm nay" : "Công việc sắp đến hạn",
                Message = overdue
                    ? $"“{t.Title}” đã quá hạn từ {t.Deadline:dd/MM HH:mm}."
                    : isToday
                        ? $"“{t.Title}” cần hoàn thành trước {t.Deadline:HH:mm} hôm nay."
                        : $"“{t.Title}” đến hạn vào {t.Deadline:dd/MM HH:mm}.",
                LinkUrl = "/Task",
                NotificationType = "task_deadline",
                RefType = "task",
                RefId = t.Id,
                IsRead = false,
                CreatedAt = now
            });
            added = true;
        }

        // 1b. Mục tiêu sắp đến hạn cuối (trong 3 ngày tới) hoặc đã qua hạn mà chưa hoàn thành
        var todayDate = DateOnly.FromDateTime(todayStart);
        var goalThresholdDate = todayDate.AddDays(3);
        var dueGoals = await _context.Goals.AsNoTracking()
            .Where(g => g.UserId == userId
                        && !g.IsCompleted
                        && g.Status != "completed" && g.Status != "cancelled" && g.Status != "archived"
                        && g.TargetDate.HasValue && g.TargetDate.Value <= goalThresholdDate)
            .OrderBy(g => g.TargetDate)
            .Take(5)
            .Select(g => new { g.Id, g.Title, TargetDate = g.TargetDate!.Value, g.ProgressPercent })
            .ToListAsync();

        foreach (var g in dueGoals)
        {
            if (AlreadySent("goal_deadline", "goal", g.Id)) continue;
            var overdue = g.TargetDate < todayDate;
            _context.Notifications.Add(new Notification
            {
                UserId = userId,
                Title = overdue ? "Mục tiêu chưa xong đã quá hạn" : "Mục tiêu sắp đến hạn cuối",
                Message = overdue
                    ? $"Mục tiêu “{g.Title}” ({g.ProgressPercent}%) đã qua hạn {g.TargetDate:dd/MM/yyyy} nhưng chưa hoàn thành."
                    : $"Mục tiêu “{g.Title}” ({g.ProgressPercent}%) sắp đến hạn {g.TargetDate:dd/MM/yyyy}.",
                LinkUrl = "/Goal/GoalList",
                NotificationType = "goal_deadline",
                RefType = "goal",
                RefId = g.Id,
                IsRead = false,
                CreatedAt = now
            });
            added = true;
        }

        // 2. Bài tập sắp đến hạn trong 48 giờ tới
        var dueAssignments = await (
            from a in _context.Assignments.AsNoTracking()
            join c in _context.Courses.AsNoTracking() on a.CourseId equals c.Id
            where c.UserId == userId && !a.IsSubmitted && a.DueDate >= weekAgo && a.DueDate <= tomorrowEnd
            orderby a.DueDate
            select new { a.Id, a.Title, c.CourseCode, a.DueDate })
            .Take(5)
            .ToListAsync();

        foreach (var a in dueAssignments)
        {
            if (AlreadySent("study_assignment", "assignment", a.Id)) continue;
            var overdue = a.DueDate < now;
            _context.Notifications.Add(new Notification
            {
                UserId = userId,
                Title = overdue ? "Bài tập đã quá hạn nộp" : "Bài tập sắp đến hạn nộp",
                Message = overdue
                    ? $"“{a.Title}” ({a.CourseCode}) đã qua hạn nộp {a.DueDate:dd/MM HH:mm}."
                    : $"“{a.Title}” ({a.CourseCode}) hạn nộp lúc {a.DueDate:dd/MM HH:mm}.",
                LinkUrl = "/Study/Assignments",
                NotificationType = "study_assignment",
                RefType = "assignment",
                RefId = a.Id,
                IsRead = false,
                CreatedAt = now
            });
            added = true;
        }

        // 3. Ngân sách tháng hiện tại chạm ngưỡng cảnh báo hoặc vượt hạn mức
        var budgets = await (
            from b in _context.Budgets.AsNoTracking()
            join c in _context.Categories.AsNoTracking() on b.CategoryId equals c.Id
            where b.UserId == userId && b.Month == now.Month && b.Year == now.Year && b.LimitAmount > 0
            select new { b.Id, b.CategoryId, CategoryName = c.Name, b.LimitAmount, Threshold = b.AlertThresholdPercent ?? 80 })
            .ToListAsync();

        if (budgets.Count > 0)
        {
            var monthStart = new DateOnly(now.Year, now.Month, 1);
            var nextMonth = monthStart.AddMonths(1);
            var expensesByCat = await _context.Transactions.AsNoTracking()
                .Where(tr => tr.UserId == userId && tr.TransactionType == "Expense"
                             && tr.CategoryId.HasValue
                             && tr.TransactionDate >= monthStart && tr.TransactionDate < nextMonth)
                .GroupBy(tr => tr.CategoryId!.Value)
                .Select(g => new { CategoryId = g.Key, Total = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Total);

            foreach (var b in budgets)
            {
                var spent = expensesByCat.GetValueOrDefault(b.CategoryId);
                var pct = (int)Math.Round((double)(spent * 100m / b.LimitAmount));
                if (pct < b.Threshold || AlreadySent("budget_alert", "budget", b.Id)) continue;

                var exceeded = pct >= 100;
                _context.Notifications.Add(new Notification
                {
                    UserId = userId,
                    Title = exceeded ? "Vượt ngân sách tháng" : "Ngân sách sắp chạm hạn mức",
                    Message = exceeded
                        ? $"Danh mục {b.CategoryName} đã chi {pct}% hạn mức tháng {now.Month}/{now.Year}."
                        : $"Danh mục {b.CategoryName} đã dùng {pct}% ngân sách tháng này.",
                    LinkUrl = "/Finance",
                    NotificationType = "budget_alert",
                    RefType = "budget",
                    RefId = b.Id,
                    IsRead = false,
                    CreatedAt = now
                });
                added = true;
            }
        }

        if (added) await _context.SaveChangesAsync();
    }
}
