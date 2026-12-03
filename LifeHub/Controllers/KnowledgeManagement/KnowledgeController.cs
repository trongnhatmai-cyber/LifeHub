using LifeHub.BusinessLogicLayer.KnowledgeManagement;
using LifeHub.Models.ViewModels.KnowledgeManagement;
using LifeHub.Extensions;
using LifeHub.Models.ViewModels.KnowledgeManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers
{
    [Authorize]
    public class KnowledgeController : Controller
    {
        private readonly KnowledgeService _knowledgeService;
        private readonly GoogleDriveService _googleDriveService;

        public KnowledgeController(KnowledgeService knowledgeService, GoogleDriveService googleDriveService)
        {
            _knowledgeService = knowledgeService;
            _googleDriveService = googleDriveService;
        }

        private void Page(string title, string activePage)
        {
            ViewData["Title"] = title;
            // Giá trị phải trùng khóa mục con trong _Layout.cshtml để mục đó được tô sáng.
            ViewData["ActivePage"] = activePage;
        }

        // =====================================================================
        // CÁC MÀN HÌNH (GET). Dữ liệu đang lấy từ KnowledgeMock (giai đoạn front-end).
        // Khi có back-end: thay KnowledgeMock.* bằng truy vấn trong KnowledgeService.
        // =====================================================================

        // GET /Knowledge  - Tổng quan
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            Page("Không gian kiến thức", "KnowledgeOverview");

            var notes = KnowledgeMock.Notes();
            var docs = KnowledgeMock.Documents();
            var model = new KnowledgeOverviewPageViewModel
            {
                TotalNotes = notes.Count,
                PinnedCount = notes.Count(n => n.IsPinned),
                CategoryCount = KnowledgeMock.CategoryRows().Count,
                DocumentCount = docs.Count,
                PinnedNotes = notes.Where(n => n.IsPinned).OrderByDescending(n => n.UpdatedAt).Take(4).ToList(),
                RecentNotes = notes.OrderByDescending(n => n.UpdatedAt).Take(5).ToList(),
                TopCategories = KnowledgeMock.Tree(),
                RecentDocuments = docs.OrderByDescending(d => d.UploadedAt).Take(4).ToList(),
                Activities = KnowledgeMock.Activities().OrderByDescending(a => a.When).ToList(),
                GoogleDriveConnected = await _googleDriveService.IsConnectedAsync(User.GetUserId())
            };
            return View("~/Views/Knowledge/Index.cshtml", model);
        }

        // GET /Knowledge/Notes?q=...&categoryId=2&tag=sql
        [HttpGet]
        public IActionResult Notes(string? q, int? categoryId, string? tag)
        {
            Page("Ghi chú của tôi", "Note");

            var all = KnowledgeMock.Notes();
            IEnumerable<KnowledgeNoteCard> filtered = all;

            if (categoryId.HasValue)
            {
                var ids = KnowledgeMock.CategoryWithDescendants(categoryId.Value);
                filtered = filtered.Where(n => n.CategoryId.HasValue && ids.Contains(n.CategoryId.Value));
            }
            if (!string.IsNullOrWhiteSpace(tag))
                filtered = filtered.Where(n => n.Tags.Any(t => t.Equals(tag.Trim(), StringComparison.OrdinalIgnoreCase)));
            if (!string.IsNullOrWhiteSpace(q))
            {
                var key = q.Trim();
                filtered = filtered.Where(n =>
                    n.Title.Contains(key, StringComparison.OrdinalIgnoreCase) ||
                    KnowledgeFormat.HtmlToText(n.ContentHtml).Contains(key, StringComparison.OrdinalIgnoreCase));
            }

            var model = new KnowledgeNotesPageViewModel
            {
                Q = q,
                CategoryId = categoryId,
                Tag = tag,
                TotalCount = all.Count,
                Notes = filtered.OrderByDescending(n => n.IsPinned).ThenByDescending(n => n.UpdatedAt).ToList(),
                CategoryOptions = KnowledgeMock.Options(),
                Tags = all.SelectMany(n => n.Tags)
                    .GroupBy(t => t, StringComparer.OrdinalIgnoreCase)
                    .Select(g => new KnowledgeTagCount { Name = g.Key, Count = g.Count() })
                    .OrderByDescending(t => t.Count).ThenBy(t => t.Name).ToList()
            };
            return View("~/Views/Knowledge/Notes.cshtml", model);
        }

        // GET /Knowledge/Editor        -> ghi chú mới
        // GET /Knowledge/Editor/5      -> sửa ghi chú có Id = 5
        [HttpGet]
        public IActionResult Editor(int? id)
        {
            var model = new KnowledgeEditorPageViewModel { CategoryOptions = KnowledgeMock.Options() };

            if (id.HasValue)
            {
                var note = KnowledgeMock.Notes().FirstOrDefault(n => n.Id == id.Value);
                if (note == null)
                {
                    TempData["ErrorMessage"] = "Không tìm thấy ghi chú.";
                    return RedirectToAction(nameof(Notes));
                }
                model.Id = note.Id;
                model.Title = note.Title;
                model.ContentHtml = note.ContentHtml;
                model.CategoryId = note.CategoryId;
                model.Tags = note.Tags;
                model.IsPinned = note.IsPinned;
                model.UpdatedAt = note.UpdatedAt;
            }

            Page(model.IsNew ? "Ghi chú mới" : "Chỉnh sửa ghi chú", "Note");
            return View("~/Views/Knowledge/Editor.cshtml", model);
        }

        // GET /Knowledge/Categories
        [HttpGet]
        public IActionResult Categories()
        {
            Page("Danh mục ghi chú", "KnowledgeCategory");
            var tree = KnowledgeMock.Tree();
            return View("~/Views/Knowledge/Categories.cshtml", new KnowledgeCategoriesPageViewModel
            {
                Tree = tree,
                Options = KnowledgeMock.Options(),
                CategoryCount = KnowledgeMock.CategoryRows().Count,
                TotalNotes = tree.Sum(n => n.TotalCount)
            });
        }

        // GET /Knowledge/Documents?q=...&kind=pdf|word|excel|ppt|image|other
        [HttpGet]
        public async Task<IActionResult> Documents(string? q, string? kind)
        {
            Page("Thư viện tài liệu", "KnowledgeDocument");

            var all = KnowledgeMock.Documents();
            var key = string.IsNullOrWhiteSpace(kind) ? "all" : kind.Trim().ToLowerInvariant();
            if (key is not ("all" or "pdf" or "word" or "excel" or "ppt" or "image" or "other")) key = "all";

            IEnumerable<KnowledgeDocCard> filtered = all;
            if (key != "all") filtered = filtered.Where(d => d.Kind == key);
            if (!string.IsNullOrWhiteSpace(q))
                filtered = filtered.Where(d => d.FileName.Contains(q.Trim(), StringComparison.OrdinalIgnoreCase));

            var model = new KnowledgeDocumentsPageViewModel
            {
                Q = q,
                Kind = key,
                TotalCount = all.Count,
                Items = filtered.OrderByDescending(d => d.UploadedAt).ToList(),
                KindCounts = all.GroupBy(d => d.Kind).ToDictionary(g => g.Key, g => g.Count()),
                StorageUsedText = "14,4 MB",
                GoogleDriveConnected = await _googleDriveService.IsConnectedAsync(User.GetUserId())
            };
            return View("~/Views/Knowledge/Documents.cshtml", model);
        }

        // =====================================================================
        // BACK-END ĐÃ CÓ SẴN (giữ nguyên): tạo ghi chú, tải lên, Google Drive, tải xuống.
        // =====================================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateNote([Bind(Prefix = "NoteInput")] SaveKnowledgeNoteInput input)
        {
            var userId = User.GetUserId();
            if (ModelState.IsValid)
            {
                // LƯU Ý: Content là HTML từ trình soạn. Phải làm sạch HTML (whitelist thẻ) trong service trước khi lưu.
                var error = await _knowledgeService.CreateNoteAsync(userId, input);
                if (error == null)
                {
                    TempData["SuccessMessage"] = "Đã lưu ghi chú.";
                    return RedirectToAction(nameof(Notes));
                }
                TempData["ErrorMessage"] = error;
            }
            else
            {
                TempData["ErrorMessage"] = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault()
                    ?? "Ghi chú chưa hợp lệ.";
            }
            return RedirectToAction(nameof(Editor));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(21 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 21 * 1024 * 1024)]
        public async Task<IActionResult> UploadDocument([Bind(Prefix = "UploadInput")] UploadKnowledgeDocumentInput input)
        {
            var userId = User.GetUserId();
            if (ModelState.IsValid)
            {
                try
                {
                    var error = await _knowledgeService.UploadDocumentAsync(userId, input.File, input.Description);
                    if (error == null)
                    {
                        TempData["SuccessMessage"] = "Đã tải tệp lên Google Drive và lưu vào thư viện.";
                        return RedirectToAction(nameof(Documents));
                    }
                    TempData["ErrorMessage"] = error;
                }
                catch (HttpRequestException)
                {
                    TempData["ErrorMessage"] = "Không kết nối được Google Drive. Vui lòng thử lại.";
                }
                catch (InvalidOperationException)
                {
                    TempData["ErrorMessage"] = "Google Drive chưa được cấu hình đầy đủ trong ứng dụng.";
                }
            }
            else
            {
                TempData["ErrorMessage"] = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault()
                    ?? "Vui lòng chọn tệp cần tải lên.";
            }
            return RedirectToAction(nameof(Documents));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConnectGoogleDrive()
        {
            try
            {
                var state = await _googleDriveService.CreateStateAsync(User.GetUserId());
                return Redirect(_googleDriveService.BuildAuthorizationUrl(state));
            }
            catch (InvalidOperationException)
            {
                TempData["ErrorMessage"] = "Google Drive chưa được cấu hình trong ứng dụng.";
                return RedirectToAction(nameof(Documents));
            }
        }

        [HttpGet]
        public async Task<IActionResult> GoogleDriveCallback(string? code, string? state, string? error)
        {
            var userId = User.GetUserId();
            if (!await _googleDriveService.ConsumeStateAsync(userId, state))
                TempData["ErrorMessage"] = "Phiên kết nối Google Drive không hợp lệ hoặc đã hết hạn. Hãy thử kết nối lại.";
            else if (!string.IsNullOrWhiteSpace(error) || string.IsNullOrWhiteSpace(code))
                TempData["ErrorMessage"] = "Bạn chưa cấp quyền kết nối Google Drive cho LifeHub.";
            else
            {
                try
                {
                    if (await _googleDriveService.CompleteConnectionAsync(userId, code))
                        TempData["SuccessMessage"] = "Đã kết nối Google Drive.";
                    else
                        TempData["ErrorMessage"] = "Google không trả về quyền truy cập Drive. Hãy thử kết nối lại.";
                }
                catch (HttpRequestException)
                {
                    TempData["ErrorMessage"] = "Không kết nối được máy chủ Google. Hãy thử kết nối lại.";
                }
                catch (InvalidOperationException)
                {
                    TempData["ErrorMessage"] = "Google Drive chưa được cấu hình đầy đủ trong ứng dụng.";
                }
            }
            return RedirectToAction(nameof(Documents));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DisconnectGoogleDrive()
        {
            await _googleDriveService.DisconnectAsync(User.GetUserId());
            TempData["SuccessMessage"] = "Đã ngắt kết nối Google Drive.";
            return RedirectToAction(nameof(Documents));
        }

        [HttpGet]
        public async Task<IActionResult> Download(int id)
        {
            (byte[]? Content, string? FileName, string? FileType) result;
            try
            {
                result = await _knowledgeService.DownloadDocumentAsync(User.GetUserId(), id);
            }
            catch (HttpRequestException)
            {
                TempData["ErrorMessage"] = "Không kết nối được Google Drive. Vui lòng thử lại.";
                return RedirectToAction(nameof(Index));
            }
            if (result.Content is not { } content || result.FileName is not { } fileName)
            {
                TempData["ErrorMessage"] = "Không tìm thấy tệp hoặc không thể tải tệp từ Google Drive.";
                return RedirectToAction(nameof(Documents));
            }
            var contentType = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider()
                .TryGetContentType(fileName, out var type) ? type : "application/octet-stream";
            return File(content, contentType, fileName);
        }
    }
}
