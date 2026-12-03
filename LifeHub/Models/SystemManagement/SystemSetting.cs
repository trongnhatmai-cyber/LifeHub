namespace LifeHub.Models.SystemManagement;

/// <summary>
/// Cấu hình chung của hệ thống. Bảng chỉ có đúng một dòng (Id = 1), tạo khi Admin mở trang cài đặt lần đầu.
/// Phiên bản ứng dụng không lưu ở đây: lấy từ assembly (SystemSettingsService.AppVersion).
/// </summary>
public class SystemSetting
{
    public const int SingleId = 1;

    public int Id { get; set; } = SingleId;

    // ----- Thông tin hệ thống -----
    public string AppName { get; set; } = SystemSettingsDefaults.AppName;
    public string Description { get; set; } = SystemSettingsDefaults.Description;

    // ----- Đăng ký và tài khoản -----
    public bool RegistrationOpen { get; set; } = true;
    /// <summary>Độ dài mật khẩu tối thiểu khi đăng ký và đổi mật khẩu (8 đến 64).</summary>
    public int MinPasswordLength { get; set; } = SystemSettingsDefaults.MinPasswordLength;

    // ----- Thông báo -----
    /// <summary>Công tắc chung: tắt thì không hiện biểu ngữ thông báo nào cho người dùng.</summary>
    public bool SystemNotificationsEnabled { get; set; } = true;
    public string? AnnouncementText { get; set; }
    /// <summary>Báo trước lịch bảo trì cho người dùng (cần có thời gian bắt đầu).</summary>
    public bool MaintenanceNoticeEnabled { get; set; }

    // ----- Bảo trì -----
    public bool MaintenanceMode { get; set; }
    public string? MaintenanceMessage { get; set; }
    /// <summary>Thời gian dự kiến chỉ để thông báo; chế độ bảo trì bật/tắt thủ công, không tự chạy theo giờ.</summary>
    public DateTime? MaintenanceStartAt { get; set; }
    public DateTime? MaintenanceEndAt { get; set; }

    public DateTime? UpdatedAt { get; set; }
    public int? UpdatedByUserId { get; set; }
}

public static class SystemSettingsDefaults
{
    public const string AppName = "LifeHub";
    public const string Description = "Quản lý học tập, công việc, tài chính và thói quen cá nhân trong một nơi.";
    public const int MinPasswordLength = 8;
    public const int MinPasswordFloor = 8;
    public const int MinPasswordCeiling = 64;
}
