using System;
using System.Linq;


namespace LifeHub.Models.SystemManagement;

public class SystemLog
{
    public int Id { get; set; }

    public int? UserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string? Details { get; set; }

    public string? IpAddress { get; set; }

    /// <summary>"success" hoặc "failed" (xem ActivityResult).</summary>
    public string Result { get; set; } = ActivityResult.Success;

    /// <summary>Đối tượng bị tác động: mã phản hồi (FB-0012), email tài khoản, tên cấu hình... Có thể để trống.</summary>
    public string? Target { get; set; }

    public DateTime CreatedAt { get; set; }
}


public static class ActivityResult
{
    public const string Success = "success";
    public const string Failed = "failed";
}

/// <summary>
/// Danh mục hành động mà trang "Nhật ký hoạt động" của Admin theo dõi.
/// system_logs.action là khóa ASCII; nhãn tiếng Việt lấy từ đây.
/// Thao tác cá nhân của người dùng (create, update, share...) cố ý KHÔNG nằm trong danh mục này.
/// Phân hệ mới cần theo dõi: thêm một dòng vào Tracked rồi gọi ActivityLogger.Add / LogAsync.
/// </summary>
public static class ActivityActions
{
    public const string AdminLogin = "admin_login";
    public const string AdminLogout = "admin_logout";
    // Khóa do trang Người dùng (AdminUsersController) ghi
    public const string UserLock = "admin.user.lock";
    public const string UserUnlock = "admin.user.unlock";
    public const string UserRoleChange = "admin.user.role";
    public const string UserNotify = "admin.user.notify";
    // Khóa do trang Vai trò & phân quyền (AdminRolesController) ghi
    public const string RoleChange = "admin_role";
    public const string AdminFeedback = "admin_feedback";
    public const string SettingsChange = "settings_change";
    public const string LogsExport = "logs_export";

    public static readonly (string Key, string Label, string Group)[] Tracked =
    {
        (AdminLogin, "Đăng nhập quản trị", "Phiên làm việc"),
        (AdminLogout, "Đăng xuất quản trị", "Phiên làm việc"),
        (UserLock, "Khóa tài khoản", "Tài khoản"),
        (UserUnlock, "Mở khóa tài khoản", "Tài khoản"),
        (UserRoleChange, "Thay đổi vai trò", "Tài khoản"),
        (UserNotify, "Gửi thông báo tới người dùng", "Tài khoản"),
        (RoleChange, "Cấp / gỡ quyền Admin", "Tài khoản"),
        (AdminFeedback, "Xử lý góp ý & báo lỗi", "Góp ý & báo lỗi"),
        (SettingsChange, "Thay đổi cấu hình hệ thống", "Cấu hình"),
        (LogsExport, "Xuất nhật ký hệ thống", "Hệ thống")
    };

    public static readonly string[] TrackedKeys = Tracked.Select(t => t.Key).ToArray();

    public static string Label(string key)
        => Tracked.FirstOrDefault(t => t.Key == key).Label ?? key;
}
