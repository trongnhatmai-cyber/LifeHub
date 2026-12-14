using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace LifeHub.Models.ViewModels.TaskManagement;

/// <summary>Yêu cầu AI bóc tách đoạn tin nhắn Zalo thành danh sách công việc / sự kiện.</summary>
public class ZaloParseInput
{
    [Required(ErrorMessage = "Vui lòng dán nội dung tin nhắn cần phân tích.")]
    [StringLength(4000, ErrorMessage = "Nội dung tin nhắn không được vượt quá 4000 ký tự.")]
    public string RawText { get; set; } = string.Empty;

    public int? DefaultProjectId { get; set; }
}

/// <summary>Một mục công việc hoặc sự kiện do AI bóc tách từ tin nhắn Zalo.</summary>
public class ZaloParsedItem
{
    public string Kind { get; set; } = "task"; // task | event
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Deadline { get; set; } // yyyy-MM-ddTHH:mm
    public string Priority { get; set; } = "medium"; // urgent | high | medium | low
    public int? EstimatedMinutes { get; set; }
}

/// <summary>Dữ liệu xác nhận lưu hàng loạt từ bảng xem trước.</summary>
public class BulkCreateZaloInput
{
    public List<BulkZaloItemInput> Items { get; set; } = new();
}

public class BulkZaloItemInput
{
    public bool Selected { get; set; } = true;
    public string Kind { get; set; } = "task"; // task | event

    [StringLength(200, ErrorMessage = "Tiêu đề không được vượt quá 200 ký tự.")]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "Mô tả không được vượt quá 2000 ký tự.")]
    public string? Description { get; set; }

    public DateTime? Deadline { get; set; }
    public string Priority { get; set; } = "medium";
    public int? EstimatedMinutes { get; set; }
    public int? ProjectId { get; set; }
    public int? CategoryId { get; set; }
}
