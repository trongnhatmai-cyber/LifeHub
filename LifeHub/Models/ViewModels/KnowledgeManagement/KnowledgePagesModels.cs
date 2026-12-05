using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace LifeHub.Models.ViewModels.KnowledgeManagement
{
    // =====================================================================
    // VIEW MODEL CHO 5 MÀN HÌNH CỦA PHÂN HỆ KIẾN THỨC
    //   Index       -> KnowledgeOverviewPageViewModel
    //   Notes       -> KnowledgeNotesPageViewModel
    //   Editor      -> KnowledgeEditorPageViewModel
    //   Categories  -> KnowledgeCategoriesPageViewModel
    //   Documents   -> KnowledgeDocumentsPageViewModel
    // Các màn hình nhận dữ liệu đã truy vấn và định dạng từ KnowledgeService.
    // =====================================================================

    public class KnowledgeNoteCard
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Excerpt { get; set; } = string.Empty;      // chữ thuần, cắt ngắn, để hiện trên thẻ
        public string ContentHtml { get; set; } = string.Empty;  // nội dung đầy đủ cho Editor
        public int? CategoryId { get; set; }
        public string CategoryName { get; set; } = "Chưa phân loại";
        public List<string> Tags { get; set; } = new();
        public bool IsPinned { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsShared { get; set; }
        public bool CanEdit { get; set; } = true;
        public bool CanDelete { get; set; } = true;
        public string? SharedByName { get; set; }
    }

    public class KnowledgeCategoryNode
    {
        public int Id { get; set; }
        public int? ParentId { get; set; }
        public string Name { get; set; } = string.Empty;
        public int OwnCount { get; set; }      // ghi chú nằm trực tiếp trong danh mục
        public int TotalCount { get; set; }    // gồm cả danh mục con
        public List<KnowledgeCategoryNode> Children { get; set; } = new();
    }

    // Một dòng trong ô chọn danh mục, VD "Học tập / Lập trình Web"
    public class KnowledgeOption
    {
        public int Id { get; set; }
        public string Label { get; set; } = string.Empty;
    }

    public class KnowledgeTagCount
    {
        public string Name { get; set; } = string.Empty;
        public int Count { get; set; }
    }

    public class KnowledgeDocCard
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string Kind { get; set; } = "other";          // pdf | word | excel | ppt | image | other
        public string KindLabel { get; set; } = "Khác";
        public string Badge { get; set; } = "FILE";          // chữ trong ô màu (PDF, DOCX...)
        public string SizeLabel { get; set; } = "—";
        public DateTime UploadedAt { get; set; }
        public string? LinkedTo { get; set; }                // VD "Môn học: Lập trình Web"
        public string ModuleKey { get; set; } = "general";   // study | project | task | general
        public string? DriveUrl { get; set; }                // Liên kết mở tệp trực tiếp trên Google Drive
        public bool IsShared { get; set; }
        public bool CanDelete { get; set; } = true;
        public string? SharedByName { get; set; }
    }

    public class KnowledgeActivity
    {
        public string Icon { get; set; } = "i-file";         // id trong _IconSprite
        public string Text { get; set; } = string.Empty;
        public DateTime When { get; set; }
    }

    // ---------------- Tổng quan ----------------
    public class KnowledgeOverviewPageViewModel
    {
        public int TotalNotes { get; set; }
        public int PinnedCount { get; set; }
        public int CategoryCount { get; set; }
        public int DocumentCount { get; set; }
        public List<KnowledgeNoteCard> PinnedNotes { get; set; } = new();
        public List<KnowledgeNoteCard> RecentNotes { get; set; } = new();
        public List<KnowledgeCategoryNode> TopCategories { get; set; } = new();
        public List<KnowledgeDocCard> RecentDocuments { get; set; } = new();
        public List<KnowledgeActivity> Activities { get; set; } = new();
        public bool GoogleDriveConnected { get; set; }
    }

    // ---------------- Danh sách ghi chú ----------------
    public class KnowledgeNotesPageViewModel
    {
        public string? Q { get; set; }
        public int? CategoryId { get; set; }
        public string? Tag { get; set; }
        public List<KnowledgeNoteCard> Notes { get; set; } = new();
        public List<KnowledgeNoteCard> SharedNotes { get; set; } = new();
        public int TotalCount { get; set; }
        public List<KnowledgeOption> CategoryOptions { get; set; } = new();
        public List<KnowledgeTagCount> Tags { get; set; } = new();
        public bool HasFilter => !string.IsNullOrWhiteSpace(Q) || CategoryId.HasValue || !string.IsNullOrWhiteSpace(Tag);
    }

    // ---------------- Editor ----------------
    public class KnowledgeEditorPageViewModel
    {
        public int Id { get; set; }
        public bool IsNew => Id == 0;
        public string Title { get; set; } = string.Empty;
        public string ContentHtml { get; set; } = string.Empty;
        public int? CategoryId { get; set; }
        public List<string> Tags { get; set; } = new();
        public bool IsPinned { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public List<KnowledgeOption> CategoryOptions { get; set; } = new();
        public bool IsShared { get; set; }
        public bool IsReadOnly { get; set; }
        public string? SharedByName { get; set; }
    }

    // ---------------- Danh mục ----------------
    public class KnowledgeCategoriesPageViewModel
    {
        public List<KnowledgeCategoryNode> Tree { get; set; } = new();
        public List<KnowledgeOption> Options { get; set; } = new();
        public int CategoryCount { get; set; }
        public int TotalNotes { get; set; }
    }

    // ---------------- Thư viện tài liệu ----------------
    public class KnowledgeDocumentsPageViewModel
    {
        public string? Q { get; set; }
        public string Kind { get; set; } = "all";
        public string Module { get; set; } = "all";
        public List<KnowledgeDocCard> Items { get; set; } = new();
        public List<KnowledgeDocCard> SharedItems { get; set; } = new();
        public int TotalCount { get; set; }
        public Dictionary<string, int> KindCounts { get; set; } = new();
        public Dictionary<string, int> ModuleCounts { get; set; } = new();
        public string StorageUsedText { get; set; } = "0 MB";
        public bool GoogleDriveConnected { get; set; }
        public bool HasFilter => !string.IsNullOrWhiteSpace(Q) || Kind != "all" || Module != "all";
    }

    // Dữ liệu cho partial _KnowledgeHeader (tiêu đề + menu con + thông báo + nút hành động)
    public class KnowledgeHeaderModel
    {
        public string Label { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        // overview | notes | categories | documents  (tab nào được tô sáng)
        public string Active { get; set; } = "overview";
        // Bộ nút bên phải: overview | notes | categories | documents | editor
        public string Actions { get; set; } = "overview";
    }

    public class SaveKnowledgeCategoryInput
    {
        public int Id { get; set; }
        [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Vui lòng nhập tên danh mục.")]
        [System.ComponentModel.DataAnnotations.StringLength(100, ErrorMessage = "Tên danh mục không được dài quá 100 ký tự.")]
        public string Name { get; set; } = string.Empty;
        public int? ParentId { get; set; }
    }

    // =====================================================================
    // TIỆN ÍCH HIỂN THỊ (không chứa dữ liệu)
    // =====================================================================
    public static class KnowledgeFormat
    {
        private static readonly CultureInfo Vi = new("vi-VN");

        // "Hôm nay", "Hôm qua", "3 ngày trước", hoặc dd/MM/yyyy
        public static string Ago(DateTime value)
        {
            var days = (DateTime.Today - value.Date).Days;
            if (days <= 0) return "Hôm nay";
            if (days == 1) return "Hôm qua";
            if (days < 7) return days + " ngày trước";
            return value.ToString("dd/MM/yyyy", Vi);
        }

        public static string Updated(DateTime value) => "Cập nhật " + Ago(value).ToLower(Vi);

        public static string HtmlToText(string? html)
        {
            if (string.IsNullOrWhiteSpace(html)) return string.Empty;
            var text = Regex.Replace(html, "<(br|/p|/h2|/h3|/li|/blockquote)[^>]*>", " ", RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "<[^>]+>", string.Empty);
            return Regex.Replace(WebUtility.HtmlDecode(text), @"\s+", " ").Trim();
        }
    }

}
