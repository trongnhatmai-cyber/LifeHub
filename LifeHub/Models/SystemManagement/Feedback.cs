
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using LifeHub.Models;

namespace LifeHub.Models.SystemManagement;

public class Feedback
{
    public int Id { get; set; }

    // Người gửi góp ý
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    // Loại góp ý
    public FeedbackType Type { get; set; } = FeedbackType.Other;

    [Required]
    [StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(5000)]
    public string Content { get; set; } = string.Empty;

    // Trạng thái xử lý
    public FeedbackStatus Status { get; set; } = FeedbackStatus.Pending;

    // Phản hồi từ Admin
    [StringLength(5000)]
    public string? AdminReply { get; set; }

    // Admin phụ trách xử lý
    public int? HandledByUserId { get; set; }
    public User? HandledByUser { get; set; }

    // Phân hệ người dùng đang dùng khi gửi (không bắt buộc)
    [StringLength(100)]
    public string? SourcePage { get; set; }

    // Thời gian (toàn hệ thống dùng giờ local: DateTime.Now)
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? UpdatedAt { get; set; }
    public DateTime? ResolvedAt { get; set; }

    // Lịch sử xử lý + ghi chú nội bộ
    public ICollection<FeedbackActivity> Activities { get; set; } = new List<FeedbackActivity>();
}

public enum FeedbackType
{
    Suggestion = 0, // Góp ý tính năng
    BugReport = 1,  // Báo lỗi
    Experience = 2, // Chia sẻ trải nghiệm
    Other = 3       // Khác
}

public enum FeedbackStatus
{
    Pending = 0,    // Chờ xử lý
    InProgress = 1, // Đang xử lý
    Resolved = 2,   // Đã giải quyết
    Rejected = 3    // Đã đóng (không phù hợp / trùng lặp)
}


/// <summary>Một dòng trong lịch sử xử lý của phản hồi. Kind = Note là ghi chú nội bộ, người dùng không nhìn thấy.</summary>
public class FeedbackActivity
{
    public int Id { get; set; }

    public int FeedbackId { get; set; }
    public Feedback Feedback { get; set; } = null!;

    // Người thực hiện (null = chính người dùng gửi / hệ thống)
    public int? ActorUserId { get; set; }
    public User? ActorUser { get; set; }

    public FeedbackActivityKind Kind { get; set; }

    [StringLength(5000)]
    public string Message { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public enum FeedbackActivityKind
{
    Submitted = 0, // Người dùng gửi
    Assigned = 1,  // Tiếp nhận / đổi người phụ trách
    Status = 2,    // Đổi trạng thái
    Note = 3,      // Ghi chú nội bộ
    Reply = 4      // Phản hồi gửi người dùng
}

/// <summary>Nhãn tiếng Việt và class màu dùng chung cho trang Admin và trang Trợ giúp của người dùng.</summary>
public static class FeedbackLabels
{
    public static string Code(int id) => "FB-" + id.ToString("D4");

    public static string TypeLabel(FeedbackType t) => t switch
    {
        FeedbackType.Suggestion => "Góp ý tính năng",
        FeedbackType.BugReport => "Báo lỗi",
        FeedbackType.Experience => "Trải nghiệm",
        _ => "Khác"
    };

    public static string StatusLabel(FeedbackStatus s) => s switch
    {
        FeedbackStatus.Pending => "Chờ xử lý",
        FeedbackStatus.InProgress => "Đang xử lý",
        FeedbackStatus.Resolved => "Đã giải quyết",
        _ => "Đã đóng"
    };

    /// <summary>warn / info / ok / neutral – khớp ad-pill-* (admin) và st-* (cài đặt).</summary>
    public static string StatusTone(FeedbackStatus s) => s switch
    {
        FeedbackStatus.Pending => "warn",
        FeedbackStatus.InProgress => "info",
        FeedbackStatus.Resolved => "ok",
        _ => "neutral"
    };
}
