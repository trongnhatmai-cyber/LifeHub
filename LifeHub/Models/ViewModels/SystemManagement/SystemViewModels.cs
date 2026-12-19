using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeHub.Models.ViewModels.SystemManagement
{
    public class ReminderItem
    {
        public int Id { get; set; }
        public string RefType { get; set; } = "task";                  // task / assignment / event / habit
        public string Title { get; set; } = string.Empty;
        public DateTime RemindAt { get; set; }
        public int? OffsetMinutes { get; set; }
        public bool IsSent { get; set; }

        public string RefTypeLabel => RefType switch
        {
            "assignment" => "Bài tập", "event" => "Sự kiện", "habit" => "Thói quen", _ => "Công việc"
        };

        public string OffsetLabel => !OffsetMinutes.HasValue ? "Đúng giờ"
            : OffsetMinutes >= 1440 ? $"Trước {OffsetMinutes / 1440} ngày"
            : OffsetMinutes >= 60 ? $"Trước {OffsetMinutes / 60} giờ"
            : $"Trước {OffsetMinutes} phút";
    }

    // ======================= TÌM KIẾM TOÀN HỆ THỐNG =======================
    public class SearchPageViewModel
    {
        public string Query { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;               // rỗng = tất cả loại
        public int TotalCount { get; set; }
        public List<SearchTypeOption> Types { get; set; } = new();
        public List<SearchGroup> Groups { get; set; } = new();
        public List<string> Suggestions { get; set; } = new();
    }

    public class SearchTypeOption
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class SearchGroup
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public List<SearchResultItem> Items { get; set; } = new();
    }

    public class SearchResultItem
    {
        public int Id { get; set; }
        public string Type { get; set; } = string.Empty;               // task / project / course / note / document / event
        public string Title { get; set; } = string.Empty;
        public string Snippet { get; set; } = string.Empty;
        public string Meta { get; set; } = string.Empty;
        public string Controller { get; set; } = "Dashboard";          // nơi mở kết quả
        public string Action { get; set; } = "Index";
    }

    // ======================= CHIA SẺ & PHÂN QUYỀN (shared_items) =======================
    public class SharingPageViewModel
    {
        public List<SharedItemRow> SharedByMe { get; set; } = new();
        public List<SharedItemRow> SharedWithMe { get; set; } = new();
        public List<ShareableItem> Shareable { get; set; } = new();    // ghi chú, tài liệu của tôi có thể chia sẻ
    }

    public class SharedItemRow
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemType { get; set; } = "note";                 // note / document
        public string ItemTitle { get; set; } = string.Empty;
        public string PersonName { get; set; } = string.Empty;         // người nhận (hoặc chủ sở hữu nếu là mục "được chia sẻ với tôi")
        public string PersonEmail { get; set; } = string.Empty;
        public string Permission { get; set; } = "view";               // view / edit
        public DateTime CreatedAt { get; set; }

        public string ItemTypeLabel => ItemType == "document" ? "Tài liệu" : "Ghi chú";
        public string PermissionLabel => Permission == "edit" ? "Được sửa" : "Chỉ xem";
    }

    public class ShareableItem
    {
        public int Id { get; set; }
        public string ItemType { get; set; } = "note";
        public string Title { get; set; } = string.Empty;
        public string Key => $"{ItemType}:{Id}";
    }

    // ======================= HỒ SƠ (users, user_tokens) =======================
    public class ProfileViewModel
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string? AvatarUrl { get; set; }
        public string? Bio { get; set; }
        public bool EnablePublicProfile { get; set; } = true;
        public bool ShowBio { get; set; } = true;
        public bool ShowLevel { get; set; } = true;
        public bool ShowAchievements { get; set; } = true;
        public bool ShowEmail { get; set; }
        public bool EmailVerified { get; set; }
        public bool GoogleLinked { get; set; }
        public string RoleLabel { get; set; } = "Người dùng";
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public string Initial => string.IsNullOrWhiteSpace(FullName) ? "?" : FullName.Trim()[0].ToString().ToUpperInvariant();

        public int CompletedTasks { get; set; }
        public int ActiveProjects { get; set; }
        public int BestStreakDays { get; set; }
        public int TotalPoints { get; set; }

        public bool EmailSmtpConfigured { get; set; }
        public bool HasPendingEmailVerify { get; set; }
        public int VerifyCooldownSecondsRemaining { get; set; }

        public List<SecurityTokenItem> SecurityTokens { get; set; } = new();
    }

    /// <summary>
    /// Trang Hồ sơ cộng tác giới hạn quyền xem dành cho thành viên chung Dự án / Chia sẻ (khác với /Settings/Profile cá nhân).
    /// </summary>
    public class CollaboratorProfileViewModel
    {
        public int TargetUserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? AvatarUrl { get; set; }
        public string Initial => string.IsNullOrWhiteSpace(FullName) ? "?" : FullName.Trim()[0].ToString().ToUpperInvariant();
        public DateTime MemberSince { get; set; }

        public bool IsSelfPreview { get; set; }
        public bool CanAccessProfile { get; set; }
        public bool IsProfileLocked { get; set; }
        public List<string> SharedProjectNames { get; set; } = new();
        public int SharedItemCount { get; set; }

        public bool ShowBio { get; set; }
        public string? Bio { get; set; }

        public bool ShowLevel { get; set; }
        public int RankLevel { get; set; } = 1;
        public string RankTitle { get; set; } = string.Empty;
        public string RankIcon { get; set; } = "🌱";
        public int TotalPoints { get; set; }
        public int CheckinStreak { get; set; }

        public bool ShowAchievements { get; set; }
        public List<AchievementItem> EarnedBadges { get; set; } = new();

        public bool ShowEmail { get; set; }
        public string? Email { get; set; }
    }

    public class SecurityTokenItem
    {
        public string TokenType { get; set; } = "verify_email";        // verify_email / reset_password
        public DateTime CreatedAt { get; set; }
        public DateTime ExpiresAt { get; set; }
        public DateTime? UsedAt { get; set; }

        public string TypeLabel => TokenType is "reset_password" or "ResetOtp" or "ResetVerified" ? "Đặt lại mật khẩu" : "Xác thực email";
        public string StatusKey(DateTime now) => UsedAt.HasValue ? "used" : ExpiresAt < now ? "expired" : "active";
        public string StatusLabel(DateTime now) => StatusKey(now) switch { "used" => "Đã sử dụng", "expired" => "Hết hạn", _ => "Còn hiệu lực" };
    }

    // ======================= CÀI ĐẶT (user_settings) =======================
    public class SettingsViewModel
    {
        public string ThemeMode { get; set; } = "light";               // light / dark / system
        public string Language { get; set; } = "vi";
        public string Timezone { get; set; } = "Asia/Ho_Chi_Minh";
        public bool NotifyEmail { get; set; } = false;
        public bool NotifyPush { get; set; } = true;
        public string UserEmail { get; set; } = string.Empty;
        public bool EmailSmtpConfigured { get; set; }
        public int PomodoroWorkMin { get; set; } = 25;
        public int PomodoroBreakMin { get; set; } = 5;
        public int PomodoroLongBreakMin { get; set; } = 15;
        public List<SettingToggle> Modules { get; set; } = new();           // user_settings.VisibleModules
        public List<SettingToggle> DashboardWidgets { get; set; } = new();  // user_settings.DashboardLayout
    }

    public class SettingToggle
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public bool Enabled { get; set; } = true;
    }

    // ======================= THÀNH TỰU & HUY HIỆU (achievements, user_achievements, user_checkins) =======================
    public class AchievementPageViewModel
    {
        public int AchievementPoints => Items.Where(a => a.IsEarned).Sum(a => a.PointsReward);
        public int CheckinPoints { get; set; }
        public int TotalPoints => AchievementPoints + CheckinPoints;
        public int EarnedCount => Items.Count(a => a.IsEarned);
        public int TotalCount => Items.Count;
        public bool CheckedInToday { get; set; }
        public int CheckinStreak { get; set; }
        public int TotalCheckinDays { get; set; }
        public int RankLevel { get; set; } = 1;
        public string RankTitle { get; set; } = "Tân binh LifeHub";
        public string RankIcon { get; set; } = "🌱";
        public string RankBenefit { get; set; } = "";
        public string? NextRankTitle { get; set; }
        public int? NextRankPoints { get; set; }
        public int RankProgressPercent { get; set; }
        public List<RankTierItem> RankTiers { get; set; } = new();
        public AchievementItem? Latest => Items.Where(a => a.IsEarned).OrderByDescending(a => a.EarnedAt).FirstOrDefault();
        public List<AchievementItem> Items { get; set; } = new();
    }

    public class RankTierItem
    {
        public int Level { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Icon { get; set; } = "🌱";
        public int MinPoints { get; set; }
        public int? MaxPoints { get; set; }
        public string Benefit { get; set; } = string.Empty;
        public bool IsCurrent { get; set; }
        public bool IsUnlocked { get; set; }
        public string RangeLabel => MaxPoints.HasValue ? $"{MinPoints} – {MaxPoints} điểm" : $"Từ {MinPoints}+ điểm";
    }

    public class AchievementItem
    {
        public int Id { get; set; }
        public string BadgeCode { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Icon { get; set; } = "★";
        public string Accent { get; set; } = "goal";                   // tên màu pastel trong layout.css: study, task, project, time, finance, goal, habit...
        public int PointsReward { get; set; }
        public DateTime? EarnedAt { get; set; }
        public int ProgressPercent { get; set; }                       // dùng khi chưa đạt
        public string ProgressLabel { get; set; } = string.Empty;      // "34 / 50 công việc"

        public bool IsEarned => EarnedAt.HasValue;
    }

    // ======================= NHẬT KÝ HỆ THỐNG (system_logs) =======================
    public class SystemLogPageViewModel
    {
        public bool IsAdminView { get; set; }
        public List<SystemLogItem> Logs { get; set; } = new();
    }

    public class SystemLogItem
    {
        public int Id { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;            // login / logout / create / update / delete / share / security / export
        public string Details { get; set; } = string.Empty;
        public string IpAddress { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }

        public string ActionLabel => Action switch
        {
            "login" => "Đăng nhập", "logout" => "Đăng xuất", "create" => "Tạo mới", "update" => "Cập nhật",
            "delete" => "Xóa", "share" => "Chia sẻ", "security" => "Bảo mật", "export" => "Xuất dữ liệu", "feedback" => "Góp ý & báo lỗi", "admin_feedback" => "Xử lý góp ý & báo lỗi", _ => LifeHub.Models.SystemManagement.ActivityActions.Label(Action)
        };

        /// <summary>Nhóm dùng cho bộ lọc: session / data / share / security</summary>
        public string Group => Action switch
        {
            "login" or "logout" => "session",
            "create" or "update" or "delete" or "export" or "feedback" or "admin_feedback" => "data",
            "share" => "share",
            _ => "security"
        };
    }

    // ======================= TRỢ GIÚP: PHẢN HỒI ĐÃ GỬI =======================
    public class HelpPageViewModel
    {
        public List<MyFeedbackItem> Feedbacks { get; set; } = new();
    }

    public class MyFeedbackItem
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public LifeHub.Models.SystemManagement.FeedbackType Type { get; set; }
        public LifeHub.Models.SystemManagement.FeedbackStatus Status { get; set; }
        public string? SourcePage { get; set; }
        public string? AdminReply { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? RepliedAt { get; set; }
    }
}
