using LifeHub.BusinessLogicLayer.KnowledgeManagement;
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
        // CÁC MÀN HÌNH (GET) - Lấy dữ liệu thực từ SQL qua KnowledgeService
        // =====================================================================

        // GET /Knowledge  - Tổng quan
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            Page("Không gian kiến thức", "KnowledgeOverview");
            var model = await _knowledgeService.GetOverviewPageAsync(User.GetUserId());
            return View("~/Views/Knowledge/Index.cshtml", model);
        }

        // GET /Knowledge/Notes?q=...&categoryId=2&tag=sql
        [HttpGet]
        public async Task<IActionResult> Notes(string? q, int? categoryId, string? tag)
        {
            Page("Ghi chú của tôi", "Note");
            var model = await _knowledgeService.GetNotesPageAsync(User.GetUserId(), q, categoryId, tag);
            return View("~/Views/Knowledge/Notes.cshtml", model);
        }

        // GET /Knowledge/Editor        -> ghi chú mới
        // GET /Knowledge/Editor/5      -> sửa ghi chú có Id = 5
        [HttpGet]
        public async Task<IActionResult> Editor(int? id)
        {
            var model = await _knowledgeService.GetEditorPageAsync(User.GetUserId(), id);
            if (model == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy ghi chú hoặc bạn không có quyền truy cập.";
                return RedirectToAction(nameof(Notes));
            }

            Page(model.IsNew ? "Ghi chú mới" : model.IsReadOnly ? "Xem ghi chú được chia sẻ" : "Chỉnh sửa ghi chú", "Note");
            return View("~/Views/Knowledge/Editor.cshtml", model);
        }

        // GET /Knowledge/Categories
        [HttpGet]
        public async Task<IActionResult> Categories()
        {
            Page("Danh mục ghi chú", "KnowledgeCategory");
            var model = await _knowledgeService.GetCategoriesPageAsync(User.GetUserId());
            return View("~/Views/Knowledge/Categories.cshtml", model);
        }

        // GET /Knowledge/Documents?q=...&kind=...&module=...
        [HttpGet]
        public async Task<IActionResult> Documents(string? q, string? kind, string? module)
        {
            Page("Thư viện tài liệu", "KnowledgeDocument");
            var model = await _knowledgeService.GetDocumentsPageAsync(User.GetUserId(), q, kind, module);
            return View("~/Views/Knowledge/Documents.cshtml", model);
        }

        // =====================================================================
        // CÁC HÀNH ĐỘNG CRUD THẬT (POST) CHO GHI CHÚ, DANH MỤC VÀ TÀI LIỆU
        // =====================================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateNote([Bind(Prefix = "NoteInput")] SaveKnowledgeNoteInput input, string? tags)
        {
            var userId = User.GetUserId();
            var effectiveTags = tags ?? input.Tags;
            if (!ModelState.IsValid)
                return await ReturnEditorWithErrorsAsync(userId, input, effectiveTags, null);

            var error = await _knowledgeService.CreateNoteAsync(userId, input, effectiveTags);
            if (error != null)
            {
                ModelState.AddModelError(string.Empty, error);
                return await ReturnEditorWithErrorsAsync(userId, input, effectiveTags, null);
            }

            TempData["SuccessMessage"] = "Đã lưu ghi chú mới.";
            return RedirectToAction(nameof(Notes));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveNote([Bind(Prefix = "NoteInput")] SaveKnowledgeNoteInput input, string? tags)
        {
            var userId = User.GetUserId();
            var effectiveTags = tags ?? input.Tags;
            if (!ModelState.IsValid)
                return await ReturnEditorWithErrorsAsync(userId, input, effectiveTags, input.Id);

            var error = await _knowledgeService.SaveNoteAsync(userId, input, effectiveTags);
            if (error != null)
            {
                ModelState.AddModelError(string.Empty, error);
                return await ReturnEditorWithErrorsAsync(userId, input, effectiveTags, input.Id);
            }

            TempData["SuccessMessage"] = "Đã cập nhật ghi chú.";
            return RedirectToAction(nameof(Notes));
        }

        private async Task<IActionResult> ReturnEditorWithErrorsAsync(int userId, SaveKnowledgeNoteInput input, string? effectiveTags, int? noteId)
        {
            var model = await _knowledgeService.GetEditorPageAsync(userId, noteId) ?? new KnowledgeEditorPageViewModel();
            model.Id = noteId ?? 0;
            model.Title = input.Title ?? string.Empty;
            model.ContentHtml = input.Content ?? string.Empty;
            model.CategoryId = input.CategoryId;
            model.Tags = (effectiveTags ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
            model.IsPinned = input.IsPinned;
            Page(model.IsNew ? "Ghi chú mới" : "Chỉnh sửa ghi chú", "Note");
            return View("~/Views/Knowledge/Editor.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteNote(int id)
        {
            var error = await _knowledgeService.DeleteNoteAsync(User.GetUserId(), id);
            if (error == null)
                TempData["SuccessMessage"] = "Đã xóa ghi chú.";
            else
                TempData["ErrorMessage"] = error;

            return RedirectToAction(nameof(Notes));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveCategory([FromForm] SaveKnowledgeCategoryInput input)
        {
            var userId = User.GetUserId();
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault()
                    ?? "Thông tin danh mục chưa hợp lệ.";
                return RedirectToAction(nameof(Categories));
            }

            var error = await _knowledgeService.SaveCategoryAsync(userId, input.Id > 0 ? input.Id : null, input.Name, input.ParentId);
            if (error == null)
                TempData["SuccessMessage"] = input.Id > 0 ? "Đã cập nhật danh mục." : "Đã tạo danh mục mới.";
            else
                TempData["ErrorMessage"] = error;

            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var error = await _knowledgeService.DeleteCategoryAsync(User.GetUserId(), id);
            if (error == null)
                TempData["SuccessMessage"] = "Đã xóa danh mục. Ghi chú trực tiếp đã chuyển về chưa phân loại; danh mục con được chuyển lên cấp cha.";
            else
                TempData["ErrorMessage"] = error;

            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDocument(int id)
        {
            var error = await _knowledgeService.DeleteDocumentAsync(User.GetUserId(), id);
            if (error == null)
                TempData["SuccessMessage"] = "Đã xóa tài liệu khỏi thư viện.";
            else
                TempData["ErrorMessage"] = error;

            return RedirectToAction(nameof(Documents));
        }

        private const string DriveReturnUrlSessionKey = "GoogleDriveReturnUrl";

        private string? GoogleDriveRedirectUri()
            => Url.Action(nameof(GoogleDriveCallback), "Knowledge", null, Request.Scheme);

        private IActionResult RedirectToReturnOrDocuments(string? returnUrl)
            => !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction(nameof(Documents));

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(105L * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 105L * 1024 * 1024)]
        public async Task<IActionResult> UploadDocument([Bind(Prefix = "UploadInput")] UploadKnowledgeDocumentInput input)
        {
            var userId = User.GetUserId();
            if (ModelState.IsValid)
            {
                try
                {
                    var error = await _knowledgeService.UploadDocumentAsync(userId, input.File, input.Description, input.CourseId, input.ProjectId);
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
        public async Task<IActionResult> ConnectGoogleDrive(string? returnUrl = null)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                HttpContext.Session.SetString(DriveReturnUrlSessionKey, returnUrl);
            else
                HttpContext.Session.Remove(DriveReturnUrlSessionKey);

            try
            {
                var state = await _googleDriveService.CreateStateAsync(User.GetUserId());
                return Redirect(_googleDriveService.BuildAuthorizationUrl(state, GoogleDriveRedirectUri()));
            }
            catch (InvalidOperationException)
            {
                HttpContext.Session.Remove(DriveReturnUrlSessionKey);
                TempData["ErrorMessage"] = "Google Drive chưa được cấu hình trong ứng dụng.";
                return RedirectToReturnOrDocuments(returnUrl);
            }
        }

        [HttpGet]
        public async Task<IActionResult> GoogleDriveCallback(string? code, string? state, string? error)
        {
            var returnUrl = HttpContext.Session.GetString(DriveReturnUrlSessionKey);
            HttpContext.Session.Remove(DriveReturnUrlSessionKey);

            var userId = User.GetUserId();
            if (!await _googleDriveService.ConsumeStateAsync(userId, state))
                TempData["ErrorMessage"] = "Phiên kết nối Google Drive không hợp lệ hoặc đã hết hạn. Hãy thử kết nối lại.   ";
            else if (!string.IsNullOrWhiteSpace(error) || string.IsNullOrWhiteSpace(code))
                TempData["ErrorMessage"] = "Bạn chưa cấp quyền kết nối Google Drive cho LifeHub.";
            else
            {
                try
                {
                    if (await _googleDriveService.CompleteConnectionAsync(userId, code, GoogleDriveRedirectUri()))
                        TempData["SuccessMessage"] = "Đã kết nối Google Drive. Tài liệu tải lên sẽ lưu trực tiếp trong Drive của bạn.";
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
            return RedirectToReturnOrDocuments(returnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DisconnectGoogleDrive(string? returnUrl = null)
        {
            await _googleDriveService.DisconnectAsync(User.GetUserId());
            TempData["SuccessMessage"] = "Đã ngắt kết nối Google Drive.";
            return RedirectToReturnOrDocuments(returnUrl);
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
