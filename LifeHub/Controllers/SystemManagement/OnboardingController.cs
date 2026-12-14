using LifeHub.DataAccessLayer;
using LifeHub.Extensions;
using LifeHub.Models.SystemManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Controllers
{
    /// <summary>
    /// Quản lý trạng thái Hướng dẫn tương tác (Onboarding Spotlight Tour) cho cả User (13 phần) và Admin (7 phần).
    /// Lưu tiến độ theo từng tài khoản trong bảng user_settings để đăng nhập lại hay đổi thiết bị vẫn giữ nguyên trạng thái.
    /// </summary>
    [Authorize]
    [Route("Onboarding")]
    public class OnboardingController : Controller
    {
        public const string PromptedToken = "_prompted";
        private readonly ApplicationDbContext _context;

        public OnboardingController(ApplicationDbContext context) => _context = context;

        public sealed record SaveTourRequest(string Scope, string? PartId, bool MarkPrompted);
        public sealed record ResetTourRequest(string Scope, bool KeepPrompted);

        /// <summary>
        /// Danh mục 13 phần hướng dẫn User (dùng chung cho trang Cài đặt → Trợ giúp &amp; Hỗ trợ).
        /// </summary>
        public sealed record TourPartMeta(string Id, int Order, string Title, string Summary, string Url, string Icon, string Accent, int StepCount);

        public static readonly TourPartMeta[] UserParts =
        {
            new("overview",  1,  "Tổng quan hệ thống (Sơ lược 12 mục)", "Dạo 1 vòng qua Dashboard, toàn bộ 11 phân hệ chính, Thông báo và Cài đặt.", "/Dashboard",    "i-grid",         "study",     17),
            new("study",     2,  "Học tập (7 màn hình con)",           "Tổng quan, Học kỳ, Môn học, Thời khóa biểu, Bài tập, Điểm số & Tài liệu.", "/Study",        "i-book",         "study",     16),
            new("task",      3,  "Công việc (3 màn hình con)",         "Tổng quan, Bảng Kanban 4 cột kéo thả và Quản lý danh mục công việc.",       "/Task",         "i-check-square", "task",      9),
            new("project",   4,  "Dự án nhóm (3 màn hình con)",        "Tổng quan, Danh sách dự án và Không gian chi tiết nhóm / cột mốc.",        "/Project",      "i-folder",       "project",   10),
            new("time",      5,  "Lịch và thời gian (4 màn hình con)", "Tổng quan ngày, Lịch cá nhân, Sự kiện và Đồng hồ tập trung Pomodoro.",      "/Time",         "i-calendar",     "time",      11),
            new("finance",   6,  "Tài chính (5 màn hình con)",         "Tổng quan, Giao dịch, Danh mục & Ngân sách, Ví tiền & Quỹ tiết kiệm.",      "/Finance",      "i-wallet",       "finance",   11),
            new("goal",      7,  "Mục tiêu OKR (5 màn hình con)",      "Tổng quan, Danh sách mục tiêu, Kết quả then chốt, Tiến độ & Đánh giá.",     "/Goal",         "i-target",       "goal",      11),
            new("habit",     8,  "Thói quen (5 màn hình con)",         "Tổng quan, Danh sách thói quen, Check-in, Chuỗi Streak & Thống kê.",        "/Habit",        "i-flame",        "habit",     11),
            new("knowledge", 9,  "Kiến thức & tài liệu (5 màn hình)",  "Tổng quan, Thư viện ghi chú, Rich-text Editor, Thư mục & Google Drive.",     "/Knowledge",    "i-file",         "knowledge", 11),
            new("lifestyle", 10, "Sinh hoạt cá nhân (4 màn hình con)", "Tổng quan, Giấc ngủ, Hoạt động thể chất và Kế hoạch sinh hoạt theo thứ.",    "/Lifestyle",    "i-heart",        "lifestyle", 9),
            new("ai",        11, "Trợ lý AI",                          "Tạo hội thoại, ngữ cảnh dữ liệu cá nhân và hỏi đáp cùng Ollama AI.",         "/AI",           "i-sparkle",      "ai",        6),
            new("report",    12, "Thống kê & báo cáo (7 màn hình)",    "7 biểu đồ phân tích theo kỳ (7d–12m) và xuất file CSV / lưu PDF.",          "/Report",       "i-chart",        "report",    9),
            new("settings",  13, "Thông báo & Cài đặt (10 màn hình)",  "Trung tâm Thông báo, Hồ sơ, Điểm danh Thành tựu, Bảo mật OTP & Trợ giúp.",   "/Notification", "i-settings",     "study",     14)
        };

        /// <summary>Tách chuỗi CSV thành danh sách token sạch (giữ thứ tự, không trùng).</summary>
        public static List<string> ParseTokens(string? csv)
        {
            if (string.IsNullOrWhiteSpace(csv)) return new List<string>();
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var raw in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (seen.Add(raw)) list.Add(raw);
            }
            return list;
        }

        /// <summary>Lấy danh sách ID các phần đã hoàn thành (bỏ qua token _prompted).</summary>
        public static HashSet<string> GetCompletedPartIds(string? csv)
            => ParseTokens(csv)
                .Where(t => !string.Equals(t, PromptedToken, StringComparison.OrdinalIgnoreCase))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

        /// <summary>Kiểm tra người dùng đã từng thấy hộp thoại chào hướng dẫn lần đầu chưa.</summary>
        public static bool HasPrompted(string? csv)
            => ParseTokens(csv).Any(t => string.Equals(t, PromptedToken, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Lưu tiến độ hướng dẫn khi người dùng nhấn Bỏ qua hộp thoại chào, Bắt đầu hoặc Hoàn thành 1 phần.
        /// POST /Onboarding/Save
        /// </summary>
        [HttpPost("Save")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save([FromBody] SaveTourRequest req)
        {
            var userId = User.GetUserId();
            var isAdminScope = string.Equals(req?.Scope, "admin", StringComparison.OrdinalIgnoreCase);
            if (isAdminScope && !User.IsInRole("Admin")) return Forbid();

            var settings = await GetOrCreateSettingsAsync(userId);
            var raw = isAdminScope ? settings.AdminTourCompletedParts : settings.TourCompletedParts;
            var tokens = ParseTokens(raw);

            // Đánh dấu đã hiện hộp thoại chào lần đầu để các lần đăng nhập sau không tự bật lại
            if ((req?.MarkPrompted ?? true) && !tokens.Contains(PromptedToken, StringComparer.OrdinalIgnoreCase))
                tokens.Add(PromptedToken);

            // Nếu hoàn thành 1 phần hợp lệ (chữ cái, số, gạch dưới/gạch nối), lưu lại để đánh dấu "Đã xem"
            var partId = req?.PartId?.Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(partId) && partId.Length <= 40 && partId.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-'))
            {
                if (!tokens.Contains(partId, StringComparer.OrdinalIgnoreCase))
                    tokens.Add(partId);
            }

            var updated = string.Join(",", tokens);
            if (updated.Length > 500) updated = updated[..500];

            if (isAdminScope) settings.AdminTourCompletedParts = updated;
            else settings.TourCompletedParts = updated;

            await _context.SaveChangesAsync();

            return Json(new
            {
                ok = true,
                prompted = HasPrompted(updated),
                completedParts = GetCompletedPartIds(updated).OrderBy(x => x).ToArray()
            });
        }

        /// <summary>
        /// Đặt lại tiến độ đã xem các phần hướng dẫn (tùy chọn giữ hoặc xóa luôn trạng thái lần đầu).
        /// POST /Onboarding/Reset
        /// </summary>
        [HttpPost("Reset")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reset([FromBody] ResetTourRequest req)
        {
            var userId = User.GetUserId();
            var isAdminScope = string.Equals(req?.Scope, "admin", StringComparison.OrdinalIgnoreCase);
            if (isAdminScope && !User.IsInRole("Admin")) return Forbid();

            var settings = await GetOrCreateSettingsAsync(userId);
            var next = req?.KeepPrompted == true ? PromptedToken : null;

            if (isAdminScope) settings.AdminTourCompletedParts = next;
            else settings.TourCompletedParts = next;

            await _context.SaveChangesAsync();

            return Json(new
            {
                ok = true,
                prompted = req?.KeepPrompted == true,
                completedParts = Array.Empty<string>()
            });
        }

        private async Task<UserSettings> GetOrCreateSettingsAsync(int userId)
        {
            var settings = await _context.UserSettings.FirstOrDefaultAsync(s => s.UserId == userId);
            if (settings != null) return settings;

            settings = new UserSettings { UserId = userId };
            _context.UserSettings.Add(settings);
            return settings;
        }
    }
}
