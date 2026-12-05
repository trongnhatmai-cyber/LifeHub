using System;
using System.Collections.Generic;

namespace LifeHub.Models.ViewModels.AdminManagement
{
    /// <summary>Tham số lọc / tìm kiếm / sắp xếp của danh sách người dùng (nhận từ query string).</summary>
    public class AdminUserFilter
    {
        public string? Q { get; set; }
        /// <summary>"user" | "admin" | rỗng (tất cả).</summary>
        public string? Role { get; set; }
        /// <summary>"active" | "unverified" | "locked" | rỗng (tất cả).</summary>
        public string? Status { get; set; }
        /// <summary>Số ngày gần đây: "7" | "30" | "90" | "365" | rỗng. Bị bỏ qua nếu có From/To.</summary>
        public string? Range { get; set; }
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        /// <summary>created_desc (mặc định) | created_asc | login_desc | login_asc | name_asc</summary>
        public string? Sort { get; set; }
        public int Page { get; set; } = 1;

        public bool HasFilter =>
            !string.IsNullOrWhiteSpace(Q) || !string.IsNullOrEmpty(Role) || !string.IsNullOrEmpty(Status)
            || !string.IsNullOrEmpty(Range) || From.HasValue || To.HasValue;
    }

    public class AdminUserListViewModel
    {
        public AdminUserFilter Filter { get; set; } = new();
        public List<AdminUserListRow> Rows { get; set; } = new();
        public int Total { get; set; }          // số kết quả sau khi lọc
        public int TotalAll { get; set; }       // tổng số tài khoản trong hệ thống
        public bool ViewerIsSuperAdmin { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)Math.Max(PageSize, 1)));
        public int FirstItem => Total == 0 ? 0 : (Page - 1) * PageSize + 1;
        public int LastItem => Math.Min(Total, Page * PageSize);
    }

    public class AdminUserListRow
    {
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string? AvatarUrl { get; set; }
        public UserRole Role { get; set; }
        public bool IsSuperAdmin { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool Active { get; set; }
        public bool EmailVerified { get; set; }
        public DateTime? LastLoginAt { get; set; }
        /// <summary>Chính tài khoản Admin đang đăng nhập (không được tự khóa / tự đổi vai trò).</summary>
        public bool IsSelf { get; set; }
    }

    public class AdminUserDetailViewModel
    {
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public string? AvatarUrl { get; set; }
        public UserRole Role { get; set; }
        public bool IsSuperAdmin { get; set; }
        public bool ViewerIsSuperAdmin { get; set; }
        public bool Active { get; set; }
        public bool EmailVerified { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public bool IsSelf { get; set; }
        public List<AdminUserHistoryRow> History { get; set; } = new();
    }

    public class AdminUserHistoryRow
    {
        public string AdminName { get; set; } = "";
        public string ActionLabel { get; set; } = "";
        public string? Details { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public static class AdminUserText
    {
        public static string RoleName(UserRole r, bool isSuperAdmin = false) =>
            r == UserRole.Admin
                ? (isSuperAdmin ? "Quản trị viên cấp cao" : "Admin cấp dưới")
                : "Người dùng";

        /// <summary>(nhãn, lớp màu) của trạng thái tài khoản.</summary>
        public static (string Label, string Css) Status(bool active, bool verified) =>
            !active ? ("Bị khóa", "bad") : !verified ? ("Chưa xác minh", "warn") : ("Hoạt động", "ok");

        public static string LoginText(DateTime? at) => at.HasValue ? AdminFormat.Ago(at.Value) : "Chưa đăng nhập";
    }
}
