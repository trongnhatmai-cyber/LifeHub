using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeHub.Models.SystemManagement;

public record AdminPermissionOption(string Key, string Label, string Description);

/// <summary>
/// Danh mục các quyền chi tiết trong khu vực Quản trị dành cho Admin cấp dưới.
/// Quản trị viên cấp cao (IsSuperAdmin) mặc định có toàn bộ quyền, bao gồm quản lý vai trò & bật/tắt quyền.
/// </summary>
public static class AdminPermissions
{
    public const string Users = "users";
    public const string Feedback = "feedback";
    public const string Activity = "activity";
    public const string Logs = "logs";
    public const string Settings = "settings";
    public const string Roles = "roles";

    public const string DefaultSubAdminCsv = "users,feedback";

    public static readonly IReadOnlyList<AdminPermissionOption> ToggleableOptions = new List<AdminPermissionOption>
    {
        new(Users, "Quản lý người dùng", "Xem danh sách tài khoản, khóa/mở khóa người dùng và gửi thông báo"),
        new(Feedback, "Góp ý & báo lỗi", "Xem, tiếp nhận, phản hồi và đóng góp ý/báo lỗi"),
        new(Activity, "Hoạt động hệ thống", "Theo dõi nhật ký thao tác quản trị"),
        new(Logs, "Nhật ký hệ thống", "Xem log lỗi kỹ thuật và xuất báo cáo CSV"),
        new(Settings, "Cài đặt hệ thống", "Thay đổi chính sách đăng ký, mật khẩu và chế độ bảo trì")
    };

    private static readonly HashSet<string> ToggleableSet = new(
        ToggleableOptions.Select(o => o.Key),
        StringComparer.OrdinalIgnoreCase);

    public static HashSet<string> Parse(string? csv)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(csv)) return result;

        foreach (var raw in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (ToggleableSet.Contains(raw))
            {
                result.Add(raw.ToLowerInvariant());
            }
        }

        return result;
    }

    public static string Normalize(IEnumerable<string>? keys)
    {
        if (keys == null) return string.Empty;
        var parsed = new HashSet<string>(
            keys.Where(k => !string.IsNullOrWhiteSpace(k))
                .Select(k => k.Trim().ToLowerInvariant())
                .Where(ToggleableSet.Contains),
            StringComparer.OrdinalIgnoreCase);

        var ordered = ToggleableOptions
            .Where(o => parsed.Contains(o.Key))
            .Select(o => o.Key);

        return string.Join(",", ordered);
    }

    public static bool HasPermission(bool isSuperAdmin, string? csv, string permissionKey)
    {
        if (isSuperAdmin) return true;
        if (string.Equals(permissionKey, Roles, StringComparison.OrdinalIgnoreCase)) return false;
        return Parse(csv).Contains(permissionKey);
    }
}
