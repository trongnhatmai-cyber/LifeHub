using System;
using System.Collections.Generic;

namespace LifeHub.Models.ViewModels.AdminManagement
{
    /// <summary>
    /// Dữ liệu cho trang Tổng quan quản trị.
    /// Nguyên tắc: chỉ chứa số liệu đọc từ database. Phần chưa có nguồn dữ liệu (góp ý, báo lỗi)
    /// dùng kiểu nullable / cờ Available = false để View hiển thị trạng thái "chưa có dữ liệu",
    /// tuyệt đối không điền số giả.
    /// </summary>
    public class AdminDashboardViewModel
    {
        public string AdminName { get; set; } = "";
        public DateTime GeneratedAt { get; set; }

        // ----- Thẻ thống kê tài khoản -----
        public int TotalAccounts { get; set; }
        /// <summary>Đang hoạt động = không bị khóa và đã xác minh email.</summary>
        public int ActiveAccounts { get; set; }
        public int LockedAccounts { get; set; }
        /// <summary>Không bị khóa nhưng chưa xác minh email.</summary>
        public int UnverifiedAccounts { get; set; }

        public int NewAccounts7 { get; set; }
        public int PrevAccounts7 { get; set; }
        public int NewAccounts30 { get; set; }
        public int PrevAccounts30 { get; set; }

        // ----- Góp ý & báo lỗi (null = chưa có nguồn dữ liệu) -----
        public bool FeedbackAvailable { get; set; }
        public bool BugReportsAvailable { get; set; }
        public int? PendingFeedback { get; set; }
        public int? PendingBugReports { get; set; }

        // ----- Biểu đồ -----
        public List<AdminChartPoint> RegistrationsByDay { get; set; } = new();     // 30 ngày gần nhất
        public List<AdminChartPoint> RegistrationsByMonth { get; set; } = new();   // 12 tháng gần nhất
        public List<AdminChartPoint> FeedbackByTime { get; set; } = new();
        public List<AdminChartPoint> BugReportsByTime { get; set; } = new();
        public List<AdminCountItem> TopBugTypes { get; set; } = new();

        // ----- Danh sách cần chú ý -----
        public List<AdminUserRow> NewestUsers { get; set; } = new();
        public List<AdminFeedbackRow> NewFeedback { get; set; } = new();
        public List<AdminBugRow> PendingBugs { get; set; } = new();
        public List<AdminActivityRow> RecentAdminActivity { get; set; } = new();
    }

    public class AdminChartPoint
    {
        public string Label { get; set; } = "";
        public string Tooltip { get; set; } = "";
        public int Value { get; set; }
    }

    public class AdminCountItem
    {
        public string Name { get; set; } = "";
        public int Count { get; set; }
    }

    public class AdminUserRow
    {
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public bool Active { get; set; }
        public bool EmailVerified { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AdminFeedbackRow
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string From { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    public class AdminBugRow
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Type { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }

    public class AdminActivityRow
    {
        public string AdminName { get; set; } = "";
        public string Action { get; set; } = "";
        public string? Details { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    /// <summary>Tham số cho partial _BarChart.</summary>
    public class AdminBarChartModel
    {
        public string Id { get; set; } = "";
        public string AriaLabel { get; set; } = "";
        public List<AdminChartPoint> Points { get; set; } = new();
        /// <summary>Cứ N cột thì hiện một nhãn trục X.</summary>
        public int LabelEvery { get; set; } = 1;
    }

    /// <summary>Đổi mã hành động trong SystemLog thành chữ dễ đọc, và bỏ mã kỹ thuật [user:ID] khỏi chi tiết.</summary>
    public static class AdminActionText
    {
        public static string Label(string action) => action switch
        {
            "admin.user.lock" => "Khóa tài khoản",
            "admin.user.unlock" => "Mở khóa tài khoản",
            "admin.user.role" => "Thay đổi vai trò",
            "admin.user.notify" => "Gửi thông báo hệ thống",
            "update" => "Cập nhật",
            "security" => "Bảo mật",
            "share" => "Chia sẻ",
            _ => action
        };

        public static string CleanDetails(string? details) =>
            System.Text.RegularExpressions.Regex.Replace(details ?? "", @"\[user:\d+\]\s*", "").Trim();
    }

    public static class AdminFormat
    {
        /// <summary>"Vừa xong", "5 phút trước", "3 giờ trước", "2 ngày trước", hoặc dd/MM/yyyy.</summary>
        public static string Ago(DateTime time)
        {
            var span = DateTime.Now - time;
            if (span.TotalSeconds < 60) return "Vừa xong";
            if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} phút trước";
            if (span.TotalHours < 24) return $"{(int)span.TotalHours} giờ trước";
            if (span.TotalDays < 7) return $"{(int)span.TotalDays} ngày trước";
            return time.ToString("dd/MM/yyyy");
        }
    }
}
