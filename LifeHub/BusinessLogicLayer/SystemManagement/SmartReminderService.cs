using System.Collections.Concurrent;
using LifeHub.BusinessLogicLayer.Services;
using LifeHub.DataAccessLayer;
using LifeHub.Models.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

/// <summary>
/// Tự động tạo nhắc nhở thông minh (tối đa 1 lần/ngày mỗi mục) khi người dùng bật NotifyPush
/// và gửi email tóm tắt ngày / nhắc sự kiện khi người dùng chủ động bật NotifyEmail:
/// - Công việc sắp đến hạn hôm nay hoặc quá hạn gần đây
/// - Mục tiêu sắp đến hạn hoặc quá hạn
/// - Bài tập sắp nộp trong 48 giờ tới
/// - Ngân sách tháng chạm ngưỡng cảnh báo hoặc vượt hạn mức
/// - Nhắc nhở sự kiện (/Time) đến giờ nhắc theo bảng Reminders
/// </summary>
public sealed class SmartReminderService
{
    private static readonly ConcurrentDictionary<int, SemaphoreSlim> UserLocks = new();
    private readonly ApplicationDbContext _context;
    private readonly IEmailService _emailService;

    public SmartReminderService(ApplicationDbContext context, IEmailService emailService)
    {
        _context = context;
        _emailService = emailService;
    }

    public async Task SyncForUserAsync(int userId)
    {
        if (userId <= 0) return;

        var gate = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync();
        try
        {
            await SyncForUserCoreAsync(userId);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task SyncForUserCoreAsync(int userId)
    {
        var user = await _context.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.Active)
            .Select(u => new { u.Id, u.Email, u.FullName })
            .FirstOrDefaultAsync();
        if (user == null) return;

        var prefs = await _context.UserSettings.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => new { s.NotifyPush, s.NotifyEmail })
            .FirstOrDefaultAsync();

        var notifyPush = prefs?.NotifyPush ?? true;
        // Email tóm tắt ngày / nhắc qua Gmail mặc định TẮT, chỉ gửi khi người dùng chủ động bật NotifyEmail.
        var notifyEmail = prefs?.NotifyEmail ?? false;
        if (!notifyPush && !notifyEmail) return;

        var now = DateTime.Now;
        var todayStart = now.Date;
        var tomorrowEnd = todayStart.AddDays(2);
        var weekAgo = todayStart.AddDays(-7);

        var alreadyEmailedToday = !notifyEmail || await _context.SystemLogs.AsNoTracking()
            .AnyAsync(l => l.UserId == userId && l.Action == "email_digest" && l.CreatedAt >= todayStart);

        // Lấy danh sách (NotificationType, RefType, RefId) đã gửi trong ngày hôm nay để chống trùng lặp
        var sentToday = await _context.Notifications.AsNoTracking()
            .Where(n => n.UserId == userId && n.CreatedAt >= todayStart && n.RefId.HasValue)
            .Select(n => new { n.NotificationType, n.RefType, RefId = n.RefId!.Value })
            .ToListAsync();

        bool AlreadySent(string type, string refType, int refId) =>
            sentToday.Any(x => x.NotificationType == type && x.RefType == refType && x.RefId == refId);

        var pendingItems = new List<(string Type, string RefType, int RefId, string Category, string Title, string Message, string LinkUrl)>();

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
            pendingItems.Add((
                "task_deadline", "task", t.Id, "Công việc",
                overdue ? "Công việc đã quá hạn" : isToday ? "Công việc đến hạn hôm nay" : "Công việc sắp đến hạn",
                overdue
                    ? $"“{t.Title}” đã quá hạn từ {t.Deadline:dd/MM HH:mm}."
                    : isToday
                        ? $"“{t.Title}” cần hoàn thành trước {t.Deadline:HH:mm} hôm nay."
                        : $"“{t.Title}” đến hạn vào {t.Deadline:dd/MM HH:mm}.",
                "/Task"));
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
            pendingItems.Add((
                "goal_deadline", "goal", g.Id, "Mục tiêu",
                overdue ? "Mục tiêu chưa xong đã quá hạn" : "Mục tiêu sắp đến hạn cuối",
                overdue
                    ? $"Mục tiêu “{g.Title}” ({g.ProgressPercent}%) đã qua hạn {g.TargetDate:dd/MM/yyyy} nhưng chưa hoàn thành."
                    : $"Mục tiêu “{g.Title}” ({g.ProgressPercent}%) sắp đến hạn {g.TargetDate:dd/MM/yyyy}.",
                "/Goal/GoalList"));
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
            pendingItems.Add((
                "study_assignment", "assignment", a.Id, "Học tập",
                overdue ? "Bài tập đã quá hạn nộp" : "Bài tập sắp đến hạn nộp",
                overdue
                    ? $"“{a.Title}” ({a.CourseCode}) đã qua hạn nộp {a.DueDate:dd/MM HH:mm}."
                    : $"“{a.Title}” ({a.CourseCode}) hạn nộp lúc {a.DueDate:dd/MM HH:mm}.",
                "/Study/Assignments"));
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
                pendingItems.Add((
                    "budget_alert", "budget", b.Id, "Tài chính",
                    exceeded ? "Vượt ngân sách tháng" : "Ngân sách sắp chạm hạn mức",
                    exceeded
                        ? $"Danh mục {b.CategoryName} đã chi {pct}% hạn mức tháng {now.Month}/{now.Year}."
                        : $"Danh mục {b.CategoryName} đã dùng {pct}% ngân sách tháng này.",
                    "/Finance"));
            }
        }

        // 1c. Nhắc nhở sự kiện (/Time) đã đến giờ nhắc (theo bảng Reminders)
        var dueEventReminders = await _context.Reminders
            .Where(r => r.UserId == userId
                        && r.RefType == "event"
                        && !r.IsSent
                        && r.RemindAt <= now
                        && r.RemindAt >= todayStart.AddDays(-1))
            .ToListAsync();

        if (dueEventReminders.Count > 0)
        {
            var evIds = dueEventReminders.Select(r => r.RefId).Distinct().ToList();
            var evMap = await _context.Events.AsNoTracking()
                .Where(e => e.UserId == userId && evIds.Contains(e.Id))
                .ToDictionaryAsync(e => e.Id);

            foreach (var r in dueEventReminders)
            {
                if (!evMap.TryGetValue(r.RefId, out var ev)) continue;
                if (!AlreadySent("event_reminder", "event", ev.Id))
                {
                    var offsetText = r.OffsetMinutes is > 0
                        ? $" (trước {r.OffsetMinutes.Value} phút)"
                        : "";
                    pendingItems.Add((
                        "event_reminder", "event", ev.Id, "Thời gian",
                        $"Sắp diễn ra: {ev.Title}",
                        $"Sự kiện “{ev.Title}” bắt đầu lúc {ev.StartTime:HH:mm dd/MM}{offsetText}.",
                        "/Time/Events"));
                }
                r.IsSent = true;
                r.SentAt = now;
            }
        }

        var hasReminderUpdates = dueEventReminders.Any(r => r.IsSent);
        if (pendingItems.Count == 0)
        {
            if (hasReminderUpdates) await _context.SaveChangesAsync();
            return;
        }

        var changed = hasReminderUpdates;
        if (notifyPush)
        {
            foreach (var item in pendingItems)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = userId,
                    Title = item.Title,
                    Message = item.Message,
                    LinkUrl = item.LinkUrl,
                    NotificationType = item.Type,
                    RefType = item.RefType,
                    RefId = item.RefId,
                    IsRead = false,
                    CreatedAt = now
                });
            }
            changed = true;
        }

        if (notifyEmail && !string.IsNullOrWhiteSpace(user.Email))
        {
            if (!alreadyEmailedToday)
            {
                var digest = pendingItems
                    .Select(i => new EmailNotificationDigestItem(i.Category, i.Title, i.Message, i.LinkUrl))
                    .ToList();
                var emailRes = await _emailService.SendReminderDigestEmailAsync(user.Email, user.FullName, digest);
                if (emailRes.Success)
                {
                    _context.SystemLogs.Add(new SystemLog
                    {
                        UserId = userId,
                        Action = "email_digest",
                        Details = $"Đã gửi tóm tắt {digest.Count} nhắc nhở qua email tới {user.Email}",
                        CreatedAt = now
                    });
                    changed = true;
                }
            }
            else
            {
                // Nếu hôm nay đã gửi email tóm tắt ngày rồi nhưng vừa có sự kiện đến giờ nhắc,
                // vẫn gửi email nhắc riêng cho sự kiện mới đến giờ đó.
                var newEventItems = pendingItems
                    .Where(i => i.Type == "event_reminder")
                    .Select(i => new EmailNotificationDigestItem(i.Category, i.Title, i.Message, i.LinkUrl))
                    .ToList();
                if (newEventItems.Count > 0)
                {
                    await _emailService.SendReminderDigestEmailAsync(user.Email, user.FullName, newEventItems);
                }
            }
        }

        if (changed) await _context.SaveChangesAsync();
    }
}
