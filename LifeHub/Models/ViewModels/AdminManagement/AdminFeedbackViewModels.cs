using System;
using System.Collections.Generic;
using LifeHub.Models.SystemManagement;

namespace LifeHub.Models.ViewModels.AdminManagement
{
    /// <summary>Danh sách phản hồi + bộ lọc. Giá trị lọc được giữ lại để View dựng lại chip / ô lọc / liên kết phân trang.</summary>
    public class AdminFeedbackListViewModel
    {
        // ----- Bộ lọc đang áp dụng -----
        public string? Q { get; set; }
        /// <summary>all | pending | inprogress | resolved | closed</summary>
        public string Status { get; set; } = "all";
        /// <summary>all | suggestion | bug | experience | other</summary>
        public string Type { get; set; } = "all";
        /// <summary>all | me | none</summary>
        public string Assignee { get; set; } = "all";
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        /// <summary>new | old</summary>
        public string Sort { get; set; } = "new";

        // ----- Số lượng theo trạng thái (toàn bộ, không phụ thuộc bộ lọc khác) -----
        public int CountAll { get; set; }
        public int CountPending { get; set; }
        public int CountInProgress { get; set; }
        public int CountResolved { get; set; }
        public int CountClosed { get; set; }

        // ----- Phân trang -----
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 15;
        public int TotalItems { get; set; }
        public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalItems / (double)PageSize));
        public int FirstItem => TotalItems == 0 ? 0 : (Page - 1) * PageSize + 1;
        public int LastItem => Math.Min(TotalItems, Page * PageSize);

        public List<AdminFeedbackListRow> Rows { get; set; } = new();

        public bool HasFilter =>
            !string.IsNullOrWhiteSpace(Q) || Status != "all" || Type != "all" || Assignee != "all" || From.HasValue || To.HasValue;
    }

    public class AdminFeedbackListRow
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string SenderName { get; set; } = "";
        public string SenderEmail { get; set; } = "";
        public FeedbackType Type { get; set; }
        public FeedbackStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? HandlerName { get; set; }
    }

    /// <summary>Chi tiết một phản hồi.</summary>
    public class AdminFeedbackDetailViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string Content { get; set; } = "";
        public FeedbackType Type { get; set; }
        public FeedbackStatus Status { get; set; }
        public string? SourcePage { get; set; }

        public string SenderName { get; set; } = "";
        public string SenderEmail { get; set; } = "";
        public bool SenderActive { get; set; }
        /// <summary>Tổng số phản hồi người này đã gửi (gồm cả phản hồi đang xem).</summary>
        public int SenderTotal { get; set; }

        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public DateTime? ResolvedAt { get; set; }

        public int? HandlerId { get; set; }
        public string? HandlerName { get; set; }
        /// <summary>Admin đang xem chính là người phụ trách.</summary>
        public bool IsMine { get; set; }

        public string? AdminReply { get; set; }

        public bool IsClosed => Status == FeedbackStatus.Resolved || Status == FeedbackStatus.Rejected;

        public List<AdminFeedbackHistoryRow> History { get; set; } = new();
    }

    public class AdminFeedbackHistoryRow
    {
        public FeedbackActivityKind Kind { get; set; }
        public string Actor { get; set; } = "";
        public string Message { get; set; } = "";
        public DateTime CreatedAt { get; set; }
    }
}
