
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace LifeHub.Models.ViewModels.KnowledgeManagement
{
    // =====================================================
    // MAIN VIEW MODEL
    // =====================================================
    public class KnowledgeViewModel
    {
        public int TotalNotesCount { get; set; }
        public int TotalDocumentsCount { get; set; }
        public int PinnedNotesCount { get; set; }

        public string StorageUsedText { get; set; } = "0.0 MB";

        public List<KnowledgeCategoryItem> Folders { get; set; } = new();
        public List<KnowledgeNoteItem> Notes { get; set; } = new();
        public List<KnowledgeDocumentItem> Documents { get; set; } = new();

        public SaveKnowledgeNoteInput NoteInput { get; set; } = new();
        public UploadKnowledgeDocumentInput UploadInput { get; set; } = new();

        public bool GoogleDriveConnected { get; set; }
    }

    // =====================================================
    // INPUT MODEL - SAVE KNOWLEDGE NOTE
    // =====================================================
    public class SaveKnowledgeNoteInput
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề ghi chú.")]
        [StringLength(200, ErrorMessage = "Tiêu đề không được dài quá 200 ký tự.")]
        public string Title { get; set; } = string.Empty;

        [StringLength(20000, ErrorMessage = "Nội dung không được dài quá 20.000 ký tự.")]
        public string? Content { get; set; }

        public int? CategoryId { get; set; }
        [StringLength(500, ErrorMessage = "Tổng độ dài thẻ không được vượt quá 500 ký tự.")]
        public string? Tags { get; set; }

        public bool IsPinned { get; set; }
    }

    // =====================================================
    // INPUT MODEL - UPLOAD KNOWLEDGE DOCUMENT
    // =====================================================
    public class UploadKnowledgeDocumentInput
    {
        [Required(ErrorMessage = "Vui lòng chọn tệp cần tải lên.")]
        public IFormFile? File { get; set; }

        [StringLength(255, ErrorMessage = "Mô tả không được dài quá 255 ký tự.")]
        public string? Description { get; set; }

        public int? CourseId { get; set; }
        public int? ProjectId { get; set; }
    }

    // =====================================================
    // CATEGORY ITEM
    // =====================================================
    public class KnowledgeCategoryItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int NoteCount { get; set; }
    }

    // =====================================================
    // NOTE ITEM
    // =====================================================
    public class KnowledgeNoteItem
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string CategoryName { get; set; } = "Chưa phân loại";
        public bool IsPinned { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string Tag { get; set; } = string.Empty;
    }

    // =====================================================
    // DOCUMENT ITEM
    // =====================================================
    public class KnowledgeDocumentItem
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string FileType { get; set; } = string.Empty;
        public string FileSize { get; set; } = "—";
        public string ContextName { get; set; } = "Tài liệu cá nhân";
        public DateTime UploadedAt { get; set; }
    }

    // =====================================================
    // FILE RESULT
    // =====================================================
    public sealed class KnowledgeFileResult
    {
        public bool Succeeded { get; init; }
        public string? Error { get; init; }
        public string? DriveFileId { get; init; }
        public string? MimeType { get; init; }
        public long SizeBytes { get; init; }
    }
}
