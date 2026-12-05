using System.Reflection;
using LifeHub.DataAccessLayer;
using LifeHub.Models.SystemManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace LifeHub.BusinessLogicLayer.SystemManagement;

/// <summary>Bản chụp bất biến của cấu hình, dùng ở mọi nơi chỉ cần đọc (middleware, layout, đăng ký).</summary>
public sealed record SystemSettingsSnapshot(
    string AppName, string Description,
    bool RegistrationOpen, int MinPasswordLength,
    bool SystemNotificationsEnabled, string? AnnouncementText, bool MaintenanceNoticeEnabled,
    bool MaintenanceMode, string? MaintenanceMessage, DateTime? MaintenanceStartAt, DateTime? MaintenanceEndAt)
{
    public static SystemSettingsSnapshot Default { get; } = From(new SystemSetting());

    public static SystemSettingsSnapshot From(SystemSetting s) => new(
        s.AppName, s.Description, s.RegistrationOpen, s.MinPasswordLength,
        s.SystemNotificationsEnabled, s.AnnouncementText, s.MaintenanceNoticeEnabled,
        s.MaintenanceMode, s.MaintenanceMessage, s.MaintenanceStartAt, s.MaintenanceEndAt);

    public bool IsMaintenanceActive(DateTime now)
    {
        if (MaintenanceMode)
        {
            if (MaintenanceEndAt.HasValue && now >= MaintenanceEndAt.Value)
                return false;
            return true;
        }
        return MaintenanceStartAt.HasValue
            && now >= MaintenanceStartAt.Value
            && (!MaintenanceEndAt.HasValue || now < MaintenanceEndAt.Value);
    }
}

/// <summary>
/// Đọc cấu hình hệ thống.
/// - GetAsync: bản chụp có cache 30 giây, KHÔNG ghi DB; chưa có bảng hoặc dòng cấu hình thì dùng giá trị mặc định
///   (ứng dụng vẫn chạy bình thường khi chưa chạy migration).
/// - GetEntityAsync: dành cho trang Admin, tạo dòng mặc định nếu chưa có.
/// - Invalidate: gọi sau khi lưu để thay đổi có hiệu lực ngay.
/// </summary>
public class SystemSettingsService
{
    private const string CacheKey = "lifehub:system-settings";
    private readonly ApplicationDbContext _db;
    private readonly IMemoryCache _cache;

    public SystemSettingsService(ApplicationDbContext db, IMemoryCache cache) { _db = db; _cache = cache; }

    /// <summary>Phiên bản ứng dụng lấy từ assembly (bỏ phần mã commit sau dấu +).</summary>
    public static string AppVersion { get; } =
        (Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
         ?? Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "1.0.0").Split('+')[0];

    public async Task<SystemSettingsSnapshot> GetAsync()
    {
        if (_cache.TryGetValue(CacheKey, out SystemSettingsSnapshot? cached) && cached != null) return cached;
        try
        {
            var e = await _db.SystemSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == SystemSetting.SingleId);
            var snap = e == null ? SystemSettingsSnapshot.Default : SystemSettingsSnapshot.From(e);
            _cache.Set(CacheKey, snap, TimeSpan.FromSeconds(30));
            return snap;
        }
        catch (Exception)
        {
            // Chưa migrate hoặc DB tạm lỗi: dùng mặc định, thử lại sớm.
            _cache.Set(CacheKey, SystemSettingsSnapshot.Default, TimeSpan.FromSeconds(5));
            return SystemSettingsSnapshot.Default;
        }
    }

    public async Task<SystemSetting> GetEntityAsync()
    {
        var e = await _db.SystemSettings.FirstOrDefaultAsync(x => x.Id == SystemSetting.SingleId);
        if (e != null) return e;

        e = new SystemSetting();
        _db.SystemSettings.Add(e);
        try { await _db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            // Hai Admin mở trang cùng lúc: dòng đã được tạo bởi người kia.
            _db.Entry(e).State = EntityState.Detached;
            e = await _db.SystemSettings.FirstAsync(x => x.Id == SystemSetting.SingleId);
        }
        return e;
    }

    public void Invalidate() => _cache.Remove(CacheKey);
}

/// <summary>
/// Chế độ bảo trì: khi bật, mọi người không phải Admin bị chuyển tới /Home/Maintenance (trả mã 503).
/// Admin vẫn dùng bình thường. Luôn cho qua: tệp tĩnh, trang đăng nhập/đăng xuất (để Admin vào được) và chính trang bảo trì.
/// </summary>
public class MaintenanceMiddleware
{
    private static readonly string[] Open = { "/Home/Maintenance", "/Auth/Login", "/Auth/Logout", "/Auth/AccessDenied" };
    private readonly RequestDelegate _next;
    public MaintenanceMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext ctx, SystemSettingsService settings)
    {
        var path = ctx.Request.Path;
        if (Path.HasExtension(path.Value) || Open.Any(p => path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase)))
        {
            await _next(ctx);
            return;
        }

        var s = await settings.GetAsync();
        var active = s.IsMaintenanceActive(DateTime.Now);
        if (active && ctx.User.Identity?.IsAuthenticated == true && ctx.User.IsInRole("Admin"))
        {
            await _next(ctx);
            return;
        }
        if (active)
        {
            ctx.Response.Redirect("/Home/Maintenance");
            return;
        }
        await _next(ctx);
    }
}
