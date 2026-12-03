using LifeHub.DataAccessLayer;
using LifeHub.Models;
using LifeHub.Models.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

/// <summary>
/// Ghi nhật ký hoạt động quản trị vào system_logs (hiện ở Admin → Nhật ký hoạt động).
/// - Add: chỉ thêm vào DbContext, để controller lưu cùng thay đổi nghiệp vụ trong một SaveChanges (nguyên tử).
/// - LogAsync: thêm và lưu ngay; lỗi ghi nhật ký không bao giờ làm hỏng thao tác chính (VD: đăng nhập).
/// Không ghi mật khẩu, token hay nội dung riêng tư của người dùng vào Details.
/// </summary>
public class ActivityLogger
{
    private readonly ApplicationDbContext _db;
    public ActivityLogger(ApplicationDbContext db) => _db = db;

    public SystemLog Add(HttpContext http, int? userId, string action, string? target, string? details, bool success = true)
    {
        var log = new SystemLog
        {
            UserId = userId,
            Action = action,
            Target = Cut(target, 200),
            Details = Cut(details, 2000),
            Result = success ? ActivityResult.Success : ActivityResult.Failed,
            IpAddress = http.Connection.RemoteIpAddress?.ToString(),
            CreatedAt = DateTime.Now
        };
        _db.SystemLogs.Add(log);
        return log;
    }

    public async Task LogAsync(HttpContext http, int? userId, string action, string? target, string? details, bool success = true)
    {
        var log = Add(http, userId, action, target, details, success);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException) { _db.Entry(log).State = EntityState.Detached; }
    }

    /// <summary>
    /// Đăng nhập quản trị thất bại. Chỉ ghi khi email thuộc một tài khoản Admin có thật,
    /// để nhật ký không bị lấp đầy bởi email lạ hoặc người dùng thường gõ sai mật khẩu.
    /// </summary>
    public async Task LogAdminLoginFailedAsync(HttpContext http, string? email)
    {
        var e = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (e.Length == 0) return;
        var adminId = await _db.Users.AsNoTracking()
            .Where(u => u.Email == e && u.Role == UserRole.Admin)
            .Select(u => (int?)u.Id).FirstOrDefaultAsync();
        if (adminId == null) return;
        await LogAsync(http, adminId, ActivityActions.AdminLogin, null,
            "Đăng nhập không thành công: sai mật khẩu hoặc tài khoản đã bị khóa.", success: false);
    }

    private static string? Cut(string? s, int max)
        => s == null ? null : (s.Length <= max ? s : s[..max]);
}
