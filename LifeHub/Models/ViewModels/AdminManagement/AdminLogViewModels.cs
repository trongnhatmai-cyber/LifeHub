using System;
using System.Collections.Generic;
using LifeHub.Models.SystemManagement;

namespace LifeHub.Models.ViewModels.AdminManagement
{
    /// <summary>Trang Nhật ký hệ thống (System Logs). Giá trị lọc được giữ lại để dựng lại chip, ô lọc, liên kết phân trang và xuất file.</summary>
    public class AdminLogListViewModel
    {
        public string? Q { get; set; }
        /// <summary>all | information | warning | error | critical</summary>
        public string Level { get; set; } = "all";
        /// <summary>all hoặc tên module.</summary>
        public string Module { get; set; } = "all";
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }

        // Thẻ thống kê (24 giờ qua)
        public int Critical24h { get; set; }
        public int Error24h { get; set; }
        public int Warning24h { get; set; }

        // Số lượng theo mức độ (toàn bộ, không phụ thuộc bộ lọc khác)
        public int CountAll { get; set; }
        public int CountInformation { get; set; }
        public int CountWarning { get; set; }
        public int CountError { get; set; }
        public int CountCritical { get; set; }

        public List<string> Modules { get; set; } = new();
        public int RetentionDays { get; set; } = 30;

        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 25;
        public int TotalItems { get; set; }
        public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
        public int FirstItem => TotalItems == 0 ? 0 : (Page - 1) * PageSize + 1;
        public int LastItem => Math.Min(TotalItems, Page * PageSize);

        public List<AdminLogRow> Rows { get; set; } = new();

        public bool HasFilter =>
            !string.IsNullOrWhiteSpace(Q) || Level != "all" || Module != "all" || From.HasValue || To.HasValue;
    }

    public class AdminLogRow
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public AppLogLevel Level { get; set; }
        public string Module { get; set; } = "";
        public string Source { get; set; } = "";
        public string Message { get; set; } = "";
        public string? CorrelationId { get; set; }
        public string? RequestPath { get; set; }
    }

    public class AdminLogDetailViewModel
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; }
        public AppLogLevel Level { get; set; }
        public string Module { get; set; } = "";
        public string Source { get; set; } = "";
        public string Message { get; set; } = "";
        public string? CorrelationId { get; set; }
        public string? RequestPath { get; set; }
        public string? Details { get; set; }
        /// <summary>Các log khác cùng một request (cùng mã tương quan).</summary>
        public List<AdminLogRow> Related { get; set; } = new();
    }
}
