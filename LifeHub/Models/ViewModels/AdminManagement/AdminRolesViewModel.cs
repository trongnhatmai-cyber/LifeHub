using System;
using System.Collections.Generic;
using LifeHub.Models.SystemManagement;

namespace LifeHub.Models.ViewModels.AdminManagement
{
    /// <summary>
    /// Trang Vai trò &amp; phân quyền (toàn hệ thống) - chỉ Quản trị viên cấp cao (Super Admin) truy cập.
    /// Lưu ý: đây KHÔNG phải ProjectRole. ProjectRole là quyền của thành viên trong từng dự án.
    /// </summary>
    public class AdminRolesViewModel
    {
        public int UserCount { get; set; }
        public int AdminCount { get; set; }
        public int ActiveAdminCount { get; set; }

        public List<AdminAccountRow> Admins { get; set; } = new();

        /// <summary>Từ khóa tìm tài khoản để cấp quyền Admin.</summary>
        public string? Q { get; set; }
        public List<AdminAccountRow> Candidates { get; set; } = new();

        public IReadOnlyList<AdminPermissionOption> ToggleableOptions => AdminPermissions.ToggleableOptions;
        public IReadOnlyList<AdminPermissionGroup> Permissions => AdminPermissionCatalog.Groups;
    }

    public class AdminAccountRow
    {
        public int Id { get; set; }
        public string FullName { get; set; } = "";
        public string Email { get; set; } = "";
        public bool Active { get; set; }
        public bool EmailVerified { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public bool IsSelf { get; set; }
        public bool IsSuperAdmin { get; set; }
        public string? PermissionsCsv { get; set; }
        public HashSet<string> Permissions => IsSuperAdmin
            ? new HashSet<string>(AdminPermissions.ToggleableOptions.Select(o => o.Key), StringComparer.OrdinalIgnoreCase)
            : AdminPermissions.Parse(PermissionsCsv);
    }

    public class AdminPermissionGroup
    {
        public string Name { get; set; } = "";
        public List<AdminPermissionItem> Items { get; set; } = new();
    }

    public class AdminPermissionItem
    {
        public string Name { get; set; } = "";
        /// <summary>Quyền này có ở vai trò User không (hiện tại luôn false vì User không vào khu quản trị).</summary>
        public bool User { get; set; }
        public bool Admin { get; set; } = true;
        /// <summary>true = trang tương ứng chưa được xây dựng.</summary>
        public bool Soon { get; set; }
    }

    /// <summary>
    /// Danh mục quyền quản trị. Giai đoạn đầu chỉ có 2 vai trò nên bảng này chỉ để hiển thị:
    /// việc chặn truy cập thực tế do policy "AdminOnly" đảm nhiệm. Khi thêm Super Admin / Support Admin,
    /// đây là nơi chuyển thành dữ liệu cấu hình để từng vai trò có tập quyền riêng.
    /// </summary>
    public static class AdminPermissionCatalog
    {
        public static readonly IReadOnlyList<AdminPermissionGroup> Groups = new List<AdminPermissionGroup>
        {
            new() { Name = "Dashboard", Items = { new() { Name = "Xem tổng quan quản trị" } } },
            new() { Name = "Users", Items = {
                new() { Name = "Xem danh sách tài khoản" },
                new() { Name = "Khóa / mở khóa tài khoản" } } },
            new() { Name = "Feedback", Items = {
                new() { Name = "Xem danh sách và chi tiết góp ý, báo lỗi" },
                new() { Name = "Tiếp nhận, phản hồi, đóng góp ý" } } },
            new() { Name = "Roles", Items = {
                new() { Name = "Xem vai trò và quyền" },
                new() { Name = "Cấp / gỡ quyền Admin" } } },
            new() { Name = "Logs", Items = { new() { Name = "Xem nhật ký hệ thống" } } },
            new() { Name = "Settings", Items = { new() { Name = "Thay đổi cấu hình hệ thống" } } }
        };
    }
}
