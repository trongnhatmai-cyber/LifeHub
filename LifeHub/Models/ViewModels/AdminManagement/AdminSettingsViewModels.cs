using System.Collections.Generic;
using LifeHub.Models.SystemManagement;

namespace LifeHub.Models.ViewModels.AdminManagement
{
    public class AdminSettingsViewModel
    {
        public SystemSetting S { get; set; } = new();
        public string AppVersion { get; set; } = "";
        public string? UpdatedByName { get; set; }
    }

    /// <summary>Một thay đổi: nhãn, giá trị cũ, giá trị mới (đã định dạng để đọc). Dùng cho trang xác nhận và nhật ký quản trị.</summary>
    public record SettingChange(string Label, string Old, string New);

    /// <summary>Trang xác nhận trước khi lưu thay đổi quan trọng. Fields được ghi lại thành input ẩn và gửi lại cùng confirmed=true.</summary>
    public class AdminSettingsConfirmViewModel
    {
        public string GroupLabel { get; set; } = "";
        /// <summary>Tên action nhận lại form (Info, Registration, Notifications, Maintenance).</summary>
        public string Action { get; set; } = "";
        public string Anchor { get; set; } = "";
        public Dictionary<string, string> Fields { get; set; } = new();
        public List<SettingChange> Changes { get; set; } = new();
        public List<string> Warnings { get; set; } = new();
    }

    public class InfoInput
    {
        public string? AppName { get; set; }
        public string? Description { get; set; }
    }

    public class RegistrationInput
    {
        public bool RegistrationOpen { get; set; }
        public int MinPasswordLength { get; set; }
    }

    public class NotificationsInput
    {
        public bool SystemNotificationsEnabled { get; set; }
        public string? AnnouncementText { get; set; }
        public bool MaintenanceNoticeEnabled { get; set; }
    }

    public class MaintenanceInput
    {
        public bool MaintenanceMode { get; set; }
        public string? MaintenanceMessage { get; set; }
        public System.DateTime? MaintenanceStartAt { get; set; }
        public System.DateTime? MaintenanceEndAt { get; set; }
    }
}
