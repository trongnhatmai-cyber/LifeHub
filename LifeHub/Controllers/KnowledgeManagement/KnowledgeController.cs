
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

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            ViewData["Title"] = "Kiến thức & Tài liệu";
            ViewData["ActivePage"] = "Knowledge";
            var model = await _knowledgeService.GetOverviewAsync(User.GetUserId());
            return View("~/Views/Knowledge/Index.cshtml", model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateNote([Bind(Prefix = "NoteInput")] SaveKnowledgeNoteInput input)
        {
            var userId = User.GetUserId();
            if (ModelState.IsValid)
            {
                var error = await _knowledgeService.CreateNoteAsync(userId, input);
                if (error == null)
                {
                    TempData["SuccessMessage"] = "Đã lưu ghi chú.";
                    return RedirectToAction(nameof(Index));
                }
                ModelState.AddModelError(string.Empty, error);
            }

            ViewData["Title"] = "Kiến thức & Tài liệu";
            ViewData["ActivePage"] = "Knowledge";
            return View("~/Views/Knowledge/Index.cshtml", await _knowledgeService.GetOverviewAsync(userId, input));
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
                        return RedirectToAction(nameof(Index));
                    }
                    ModelState.AddModelError(string.Empty, error);
                }
                catch (HttpRequestException)
                {
                    ModelState.AddModelError(string.Empty, "Không kết nối được Google Drive. Vui lòng thử lại.");
                }
                catch (InvalidOperationException)
                {
                    ModelState.AddModelError(string.Empty, "Google Drive chưa được cấu hình đầy đủ trong ứng dụng.");
                }
            }

            ViewData["Title"] = "Kiến thức & Tài liệu";
            ViewData["ActivePage"] = "Knowledge";
            var model = await _knowledgeService.GetOverviewAsync(userId);
            model.UploadInput = input;
            return View("~/Views/Knowledge/Index.cshtml", model);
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
                return RedirectToAction(nameof(Index));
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
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DisconnectGoogleDrive()
        {
            await _googleDriveService.DisconnectAsync(User.GetUserId());
            TempData["SuccessMessage"] = "Đã ngắt kết nối Google Drive.";
            return RedirectToAction(nameof(Index));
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
                return RedirectToAction(nameof(Index));
            }
            var contentType = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider()
                .TryGetContentType(fileName, out var type) ? type : "application/octet-stream";
            return File(content, contentType, fileName);
        }
    }
}
