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
    // Dữ liệu hiện lấy từ KnowledgeMock (cuối file). Khi có back-end, thay KnowledgeMock
    // bằng truy vấn thật trong KnowledgeService; View và ViewModel giữ nguyên.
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
        public List<KnowledgeDocCard> Items { get; set; } = new();
        public List<KnowledgeDocCard> SharedItems { get; set; } = new();
        public int TotalCount { get; set; }
        public Dictionary<string, int> KindCounts { get; set; } = new();
        public string StorageUsedText { get; set; } = "0 MB";
        public bool GoogleDriveConnected { get; set; }
        public bool HasFilter => !string.IsNullOrWhiteSpace(Q) || Kind != "all";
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

    // =====================================================================
    // DỮ LIỆU MẪU (Mock Data) - chỉ dùng cho giai đoạn front-end
    // =====================================================================
    public static class KnowledgeMock
    {
        public static List<NoteCategoryRow> CategoryRows() => new()
        {
            new(1, null, "Học tập"),
            new(2, 1, "Lập trình Web"),
            new(3, 1, "Cơ sở dữ liệu"),
            new(4, null, "Công việc"),
            new(5, 4, "Họp nhóm"),
            new(6, null, "Ý tưởng cá nhân"),
        };

        public record NoteCategoryRow(int Id, int? ParentId, string Name);

        public static List<KnowledgeNoteCard> Notes()
        {
            var today = DateTime.Today;
            KnowledgeNoteCard N(int id, string title, string html, int? cat, string tags, bool pin, int daysAgo, int hour = 9)
            {
                var name = cat.HasValue ? CategoryRows().First(c => c.Id == cat.Value).Name : "Chưa phân loại";
                var text = KnowledgeFormat.HtmlToText(html);
                return new KnowledgeNoteCard
                {
                    Id = id,
                    Title = title,
                    ContentHtml = html,
                    Excerpt = text.Length > 160 ? text[..160].TrimEnd() + "…" : text,
                    CategoryId = cat,
                    CategoryName = name,
                    Tags = tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList(),
                    IsPinned = pin,
                    UpdatedAt = today.AddDays(-daysAgo).AddHours(hour)
                };
            }

            return new List<KnowledgeNoteCard>
            {
                N(1, "Kiến trúc MVC trong ASP.NET Core",
                  "<h2>MVC là gì?</h2><p>Model giữ dữ liệu và luật nghiệp vụ, View hiển thị, Controller nhận request rồi điều phối giữa hai bên.</p><ul><li>Controller không chứa HTML.</li><li>View chỉ in dữ liệu đã được tính sẵn.</li><li>ViewModel là cầu nối giữa Model và View.</li></ul>",
                  2, "aspnet, mvc", true, 0, 8),
                N(2, "Entity Framework: Migration cơ bản",
                  "<p>Dùng <code>Add-Migration</code> để tạo bản di chuyển và <code>Update-Database</code> để áp dụng. Luôn kiểm tra file Up/Down trước khi chạy trên dữ liệu thật.</p>",
                  2, "ef-core, sql", false, 1, 20),
                N(3, "Chuẩn hóa dữ liệu 1NF đến 3NF",
                  "<h2>Ba dạng chuẩn đầu</h2><p>1NF: mỗi ô một giá trị. 2NF: không phụ thuộc một phần vào khóa. 3NF: không phụ thuộc bắc cầu.</p><blockquote>Chuẩn hóa để bớt dư thừa, không phải để có nhiều bảng nhất.</blockquote>",
                  3, "sql, thiết-kế", true, 2, 14),
                N(4, "Index và tối ưu truy vấn",
                  "<p>Index giúp đọc nhanh nhưng làm chậm ghi. Tạo index cho cột hay nằm trong WHERE và JOIN, xem kế hoạch thực thi trước khi quyết định.</p>",
                  3, "sql, hiệu-năng", false, 4, 10),
                N(5, "Razor Pages và MVC: khi nào dùng cái nào",
                  "<p>Razor Pages hợp với trang đơn giản, mỗi trang một việc. MVC hợp khi nhiều trang dùng chung logic và cần tách lớp rõ ràng.</p>",
                  2, "aspnet", false, 6, 16),
                N(6, "Checklist review code",
                  "<ul><li>Tên biến và hàm có nói đúng việc nó làm?</li><li>Có xử lý trường hợp null và rỗng?</li><li>Có kiểm tra quyền sở hữu dữ liệu theo UserId?</li><li>Có test cho nhánh lỗi?</li></ul>",
                  4, "quy-trình", true, 3, 11),
                N(7, "Ghi chú họp sprint tuần 48",
                  "<p>Chốt phạm vi sprint: hoàn thiện phân hệ Kiến thức, sửa lỗi hiển thị chế độ tối. Việc cần làm: viết lại service, rà soát màu sắc.</p>",
                  5, "họp, sprint", false, 1, 15),
                N(8, "Quy trình deploy lên staging",
                  "<ol><li>Gộp nhánh vào <code>develop</code>.</li><li>Chạy migration trên staging.</li><li>Kiểm tra nhanh đăng nhập và trang tổng quan.</li></ol>",
                  4, "devops", false, 9, 9),
                N(9, "Ý tưởng ứng dụng theo dõi thói quen đọc sách",
                  "<p>Mỗi ngày ghi số trang đã đọc, nhắc đọc vào giờ cố định, cuối tuần gửi bản tóm tắt tiến độ.</p>",
                  6, "ý-tưởng, sách", false, 5, 21),
                N(10, "Sách muốn đọc năm 2027",
                  "<ul><li>Clean Architecture</li><li>Designing Data-Intensive Applications</li><li>Atomic Habits (đọc lại)</li></ul>",
                  6, "sách", false, 12, 19),
                N(11, "Ôn tập Web API và REST",
                  "<p>Dùng đúng động từ HTTP: GET đọc, POST tạo, PUT thay thế, PATCH sửa một phần, DELETE xóa. Trả mã trạng thái phù hợp thay vì luôn trả 200.</p>",
                  2, "api, aspnet", false, 8, 13),
                N(12, "Ghi nhanh chưa phân loại",
                  "<p>Hỏi lại thầy về đề tài đồ án, hạn nộp đề cương và mẫu báo cáo.</p>",
                  null, "", false, 0, 7),
            };
        }

        public static List<KnowledgeCategoryNode> Tree()
        {
            var rows = CategoryRows();
            var notes = Notes();
            var map = rows.ToDictionary(r => r.Id, r => new KnowledgeCategoryNode
            {
                Id = r.Id,
                ParentId = r.ParentId,
                Name = r.Name,
                OwnCount = notes.Count(n => n.CategoryId == r.Id)
            });
            var roots = new List<KnowledgeCategoryNode>();
            foreach (var node in map.Values)
            {
                if (node.ParentId.HasValue && map.TryGetValue(node.ParentId.Value, out var parent)) parent.Children.Add(node);
                else roots.Add(node);
            }
            int Total(KnowledgeCategoryNode n) { n.TotalCount = n.OwnCount + n.Children.Sum(child => Total(child)); return n.TotalCount; }
            foreach (var root in roots) Total(root);
            return roots;
        }

        // Ô chọn danh mục dạng phẳng: "Học tập", "Học tập / Lập trình Web"...
        public static List<KnowledgeOption> Options()
        {
            var result = new List<KnowledgeOption>();
            void Walk(KnowledgeCategoryNode n, string prefix)
            {
                var label = prefix + n.Name;
                result.Add(new KnowledgeOption { Id = n.Id, Label = label });
                foreach (var child in n.Children) Walk(child, label + " / ");
            }
            foreach (var root in Tree()) Walk(root, string.Empty);
            return result;
        }

        // Id của danh mục và mọi danh mục con (để lọc ghi chú theo danh mục cha)
        public static HashSet<int> CategoryWithDescendants(int id)
        {
            var set = new HashSet<int> { id };
            var rows = CategoryRows();
            bool added;
            do
            {
                added = false;
                foreach (var row in rows)
                    if (row.ParentId.HasValue && set.Contains(row.ParentId.Value) && set.Add(row.Id)) added = true;
            } while (added);
            return set;
        }

        public static List<KnowledgeDocCard> Documents()
        {
            var today = DateTime.Today;
            KnowledgeDocCard D(int id, string name, string kind, string label, string badge, string size, int daysAgo, string? link) => new()
            {
                Id = id, FileName = name, Kind = kind, KindLabel = label, Badge = badge,
                SizeLabel = size, UploadedAt = today.AddDays(-daysAgo), LinkedTo = link
            };
            return new List<KnowledgeDocCard>
            {
                D(1, "ASP.NET Core.pdf", "pdf", "PDF", "PDF", "2,4 MB", 0, "Môn học: Lập trình Web"),
                D(2, "Bai_giang_CSDL_chuong_3.pptx", "ppt", "PowerPoint", "PPT", "5,1 MB", 2, "Môn học: Cơ sở dữ liệu"),
                D(3, "Bang_diem_hoc_ky.xlsx", "excel", "Excel", "XLS", "180 KB", 3, null),
                D(4, "Bao_cao_do_an_LifeHub.docx", "word", "Word", "DOC", "1,2 MB", 5, "Dự án: LifeHub"),
                D(5, "So_do_ERD.png", "image", "Hình ảnh", "IMG", "640 KB", 7, "Dự án: LifeHub"),
                D(6, "De_cuong_on_tap.pdf", "pdf", "PDF", "PDF", "860 KB", 10, "Môn học: Lập trình Web"),
                D(7, "Ghi_chu_hop.txt", "other", "Khác", "TXT", "4 KB", 14, null),
            };
        }

        public static List<KnowledgeActivity> Activities()
        {
            var today = DateTime.Today;
            return new List<KnowledgeActivity>
            {
                new() { Icon = "i-file",   Text = "Đã chỉnh sửa ghi chú “Kiến trúc MVC trong ASP.NET Core”", When = today.AddHours(8) },
                new() { Icon = "i-folder", Text = "Đã tải lên tài liệu “ASP.NET Core.pdf”",                 When = today.AddHours(7) },
                new() { Icon = "i-check",  Text = "Đã ghim ghi chú “Chuẩn hóa dữ liệu 1NF đến 3NF”",         When = today.AddDays(-2).AddHours(14) },
                new() { Icon = "i-file",   Text = "Đã tạo ghi chú “Ghi chú họp sprint tuần 48”",             When = today.AddDays(-1).AddHours(15) },
            };
        }
    }
}
