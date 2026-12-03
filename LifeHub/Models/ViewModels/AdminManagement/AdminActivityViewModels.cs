using System;
using System.Collections.Generic;

namespace LifeHub.Models.ViewModels.AdminManagement
{
    /// <summary>Trang Nhật ký hoạt động (System Activity). Giá trị lọc được giữ lại để View dựng lại chip, ô lọc và liên kết phân trang.</summary>
    public class AdminActivityListViewModel
    {
        // ----- Bộ lọc đang áp dụng -----
        /// <summary>null = tất cả người thực hiện.</summary>
        public int? ActorId { get; set; }
        /// <summary>all hoặc một khóa trong ActivityActions.Tracked.</summary>
        public string ActionKey { get; set; } = "all";
        /// <summary>all | success | failed</summary>
        public string Result { get; set; } = "all";
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }

        // ----- Thẻ thống kê -----
        public int Count24h { get; set; }
        public int Failed24h { get; set; }
        public int ActiveActors7 { get; set; }

        // ----- Số lượng theo kết quả (toàn bộ phạm vi theo dõi, không phụ thuộc bộ lọc khác) -----
        public int CountAll { get; set; }
        public int CountSuccess { get; set; }
        public int CountFailed { get; set; }

        /// <summary>Những tài khoản đã có hoạt động được ghi nhận (để chọn lọc).</summary>
        public List<AdminActorOption> Actors { get; set; } = new();

        // ----- Phân trang -----
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public int TotalItems { get; set; }
        public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
        public int FirstItem => TotalItems == 0 ? 0 : (Page - 1) * PageSize + 1;
        public int LastItem => Math.Min(TotalItems, Page * PageSize);

        public List<AdminActivityLogRow> Rows { get; set; } = new();

        public bool HasFilter =>
            ActorId.HasValue || ActionKey != "all" || Result != "all" || From.HasValue || To.HasValue;
    }

    public class AdminActorOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class AdminActivityLogRow
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? ActorName { get; set; }
        public string? ActorEmail { get; set; }
        public string ActionKey { get; set; } = "";
        public string ActionLabel { get; set; } = "";
        public string? Target { get; set; }
        /// <summary>Liên kết tới đối tượng (VD: chi tiết phản hồi) nếu xác định được.</summary>
        public string? TargetUrl { get; set; }
        public bool Success { get; set; }
        public string? Details { get; set; }
        public string? IpAddress { get; set; }
    }
}
