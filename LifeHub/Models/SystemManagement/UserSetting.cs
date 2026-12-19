using System;


namespace LifeHub.Models.SystemManagement;

public class UserSettings
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public string ThemeMode { get; set; } = "light";

    public string Language { get; set; } = "vi";

    public string? Timezone { get; set; } = "Asia/Ho_Chi_Minh";

    public string? DashboardLayout { get; set; }

    public string? VisibleModules { get; set; }

    public int PomodoroWorkMin { get; set; } = 25;

    public int PomodoroBreakMin { get; set; } = 5;

    public int PomodoroLongBreakMin { get; set; } = 15;

    public bool NotifyEmail { get; set; } = false;

    public bool NotifyPush { get; set; } = true;

    /// <summary>
    /// Chuỗi CSV lưu tiến độ các phần hướng dẫn (Onboarding Tour) của User (VD: "_prompted,overview,study").
    /// Có token "_prompted" nghĩa là đã hiện hộp thoại chào lần đầu.
    /// </summary>
    public string? TourCompletedParts { get; set; }

    /// <summary>
    /// Chuỗi CSV lưu tiến độ các phần hướng dẫn (Onboarding Tour) của Admin (VD: "_prompted,admin_overview,admin_users").
    /// </summary>
    public string? AdminTourCompletedParts { get; set; }

    /// <summary>
    /// Cấu hình hiển thị Hồ sơ cộng tác cho đồng đội (CSV: enabled,bio,level,achievements,email hoặc "locked").
    /// NULL mặc định tương đương "enabled,bio,level,achievements" (Email mặc định ẩn).
    /// </summary>
    public string? PublicProfileOptions { get; set; }
}
