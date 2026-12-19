using LifeHub.DataAccessLayer;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

/// <summary>
/// Dịch vụ chạy nền định kỳ (mỗi 1 phút) để:
/// 1) Tự động bắn thông báo cho các sự kiện có lịch nhắc (bảng Reminders) đúng giờ mà không cần người dùng mở web.
/// 2) Tự động gửi email tóm tắt ngày qua Gmail đối với các tài khoản đã chủ động bật "Thông báo qua email" (NotifyEmail = true).
/// </summary>
public sealed class ReminderBackgroundService : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan StartupDelay = TimeSpan.FromSeconds(15);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReminderBackgroundService> _logger;

    public ReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<ReminderBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(StartupDelay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(PollInterval);
        do
        {
            try
            {
                await RunCycleAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi trong vòng lặp ReminderBackgroundService.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunCycleAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var reminderService = scope.ServiceProvider.GetRequiredService<SmartReminderService>();

        var now = DateTime.Now;
        var todayStart = now.Date;
        var lookbackStart = todayStart.AddDays(-1);

        // 1. Tài khoản có nhắc nhở sự kiện đã đến giờ nhưng chưa gửi
        var eventUserIds = await db.Reminders.AsNoTracking()
            .Where(r => r.RefType == "event"
                        && !r.IsSent
                        && r.RemindAt <= now
                        && r.RemindAt >= lookbackStart)
            .Select(r => r.UserId)
            .Distinct()
            .ToListAsync(ct);

        // 2. Tài khoản đã bật nhận email tóm tắt ngày và hôm nay chưa gửi email_digest
        var emailedTodayIds = db.SystemLogs.AsNoTracking()
            .Where(l => l.UserId.HasValue && l.Action == "email_digest" && l.CreatedAt >= todayStart)
            .Select(l => l.UserId!.Value);

        var digestUserIds = await (
            from us in db.UserSettings.AsNoTracking()
            join u in db.Users.AsNoTracking() on us.UserId equals u.Id
            where u.Active && us.NotifyEmail && !emailedTodayIds.Contains(u.Id)
            select u.Id
        ).Distinct().ToListAsync(ct);

        var targetUserIds = eventUserIds.Concat(digestUserIds).Distinct().ToList();
        foreach (var userId in targetUserIds)
        {
            if (ct.IsCancellationRequested) break;
            try
            {
                await reminderService.SyncForUserAsync(userId);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không thể đồng bộ nhắc nhở nền cho UserId={UserId}.", userId);
            }
        }
    }
}
