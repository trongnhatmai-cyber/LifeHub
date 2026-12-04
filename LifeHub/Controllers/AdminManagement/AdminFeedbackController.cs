using LifeHub.DataAccessLayer;
using LifeHub.Extensions;
using LifeHub.Filters;
using LifeHub.Models.SystemManagement;
using LifeHub.Models.ViewModels.AdminManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Controllers
{
    /// <summary>
    /// Quản lý góp ý & báo lỗi của người dùng (gửi từ Cài đặt → Trợ giúp & Hỗ trợ).
    /// Chỉ Admin. Mọi thao tác ghi đều là POST + chống CSRF, và kiểm tra trạng thái ở server
    /// (không dựa vào việc View ẩn / hiện nút).
    /// </summary>
    [Authorize(Policy = "AdminOnly")]
    [RequireAdminPermission(AdminPermissions.Feedback)]
    [Route("Admin/Feedback")]
    public class AdminFeedbackController : Controller
    {
        private const int PageSize = 15;
        private readonly ApplicationDbContext _context;
        public AdminFeedbackController(ApplicationDbContext context) => _context = context;

        // ================================================================ DANH SÁCH
        // GET: /Admin/Feedback?status=pending&type=bug&q=...&from=2026-12-01&to=2026-12-31&assignee=me&sort=old&page=2
        [HttpGet("")]
        public async Task<IActionResult> Index(string? q, string? status, string? type, string? assignee,
                                               [FromQuery(Name = "from")] DateTime? fromDate,
                                               [FromQuery(Name = "to")] DateTime? toDate, string? sort, int page = 1)
        {
            var me = User.GetUserId();
            var m = new AdminFeedbackListViewModel
            {
                Q = string.IsNullOrWhiteSpace(q) ? null : q.Trim(),
                Status = Normalize(status, "pending", "inprogress", "resolved", "closed"),
                Type = Normalize(type, "suggestion", "bug", "experience", "other"),
                Assignee = Normalize(assignee, "me", "none"),
                From = fromDate?.Date,
                To = toDate?.Date,
                Sort = sort == "old" ? "old" : "new",
                PageSize = PageSize
            };
            if (m.From.HasValue && m.To.HasValue && m.From > m.To) (m.From, m.To) = (m.To, m.From);

            // Số lượng theo trạng thái (cho chip)
            var counts = await _context.Feedbacks.AsNoTracking()
                .GroupBy(f => f.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
            int C(FeedbackStatus s) => counts.FirstOrDefault(x => x.Key == s)?.N ?? 0;
            m.CountPending = C(FeedbackStatus.Pending);
            m.CountInProgress = C(FeedbackStatus.InProgress);
            m.CountResolved = C(FeedbackStatus.Resolved);
            m.CountClosed = C(FeedbackStatus.Rejected);
            m.CountAll = counts.Sum(x => x.N);

            var query = _context.Feedbacks.AsNoTracking().AsQueryable();

            query = m.Status switch
            {
                "pending" => query.Where(f => f.Status == FeedbackStatus.Pending),
                "inprogress" => query.Where(f => f.Status == FeedbackStatus.InProgress),
                "resolved" => query.Where(f => f.Status == FeedbackStatus.Resolved),
                "closed" => query.Where(f => f.Status == FeedbackStatus.Rejected),
                _ => query
            };
            query = m.Type switch
            {
                "suggestion" => query.Where(f => f.Type == FeedbackType.Suggestion),
                "bug" => query.Where(f => f.Type == FeedbackType.BugReport),
                "experience" => query.Where(f => f.Type == FeedbackType.Experience),
                "other" => query.Where(f => f.Type == FeedbackType.Other),
                _ => query
            };
            query = m.Assignee switch
            {
                "me" => query.Where(f => f.HandledByUserId == me),
                "none" => query.Where(f => f.HandledByUserId == null),
                _ => query
            };
            if (m.From.HasValue) { var d = m.From.Value; query = query.Where(f => f.CreatedAt >= d); }
            if (m.To.HasValue) { var d = m.To.Value.AddDays(1); query = query.Where(f => f.CreatedAt < d); }

            if (m.Q != null)
            {
                var key = m.Q;
                // Cho phép gõ mã: "FB-0012", "fb12" hoặc "12"
                var digits = new string(key.Where(char.IsDigit).ToArray());
                var isCode = digits.Length > 0 && int.TryParse(digits, out _)
                             && (key.All(char.IsDigit) || key.StartsWith("fb", StringComparison.OrdinalIgnoreCase));
                var codeId = isCode ? int.Parse(digits) : -1;
                query = query.Where(f => f.Id == codeId || f.Title.Contains(key)
                                         || f.User.FullName.Contains(key) || f.User.Email.Contains(key));
            }

            m.TotalItems = await query.CountAsync();
            m.Page = Math.Clamp(page, 1, m.TotalPages);

            query = m.Sort == "old"
                ? query.OrderBy(f => f.CreatedAt).ThenBy(f => f.Id)
                : query.OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id);

            m.Rows = await query.Skip((m.Page - 1) * PageSize).Take(PageSize)
                .Select(f => new AdminFeedbackListRow
                {
                    Id = f.Id,
                    Title = f.Title,
                    SenderName = f.User.FullName,
                    SenderEmail = f.User.Email,
                    Type = f.Type,
                    Status = f.Status,
                    CreatedAt = f.CreatedAt,
                    HandlerName = f.HandledByUser != null ? f.HandledByUser.FullName : null
                }).ToListAsync();

            return View(m);
        }

        // ================================================================ CHI TIẾT
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            var me = User.GetUserId();
            var f = await _context.Feedbacks.AsNoTracking()
                .Include(x => x.User).Include(x => x.HandledByUser)
                .FirstOrDefaultAsync(x => x.Id == id);
            if (f == null) return NotFound();

            var m = new AdminFeedbackDetailViewModel
            {
                Id = f.Id, Title = f.Title, Content = f.Content, Type = f.Type, Status = f.Status,
                SourcePage = f.SourcePage,
                SenderName = f.User.FullName, SenderEmail = f.User.Email, SenderActive = f.User.Active,
                CreatedAt = f.CreatedAt, UpdatedAt = f.UpdatedAt, ResolvedAt = f.ResolvedAt,
                HandlerId = f.HandledByUserId, HandlerName = f.HandledByUser?.FullName,
                IsMine = f.HandledByUserId == me,
                AdminReply = f.AdminReply,
                SenderTotal = await _context.Feedbacks.CountAsync(x => x.UserId == f.UserId)
            };

            m.History = await _context.FeedbackActivities.AsNoTracking()
                .Where(a => a.FeedbackId == id)
                .OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id)
                .Select(a => new AdminFeedbackHistoryRow
                {
                    Kind = a.Kind,
                    Actor = a.ActorUser != null ? a.ActorUser.FullName : (a.Kind == FeedbackActivityKind.Submitted ? "Người dùng" : "Hệ thống"),
                    Message = a.Message,
                    CreatedAt = a.CreatedAt
                }).ToListAsync();

            return View(m);
        }

        // ================================================================ THAO TÁC XỬ LÝ
        // 1. Tiếp nhận (hoặc nhận xử lý thay admin khác khi takeover = true)
        [HttpPost("{id:int}/claim"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Claim(int id, bool takeover = false)
        {
            var (f, me) = await LoadAsync(id);
            if (f == null) return NotFound();
            if (f.Status is FeedbackStatus.Resolved or FeedbackStatus.Rejected)
                return Done(id, error: "Phản hồi đã đóng. Hãy mở lại trước khi tiếp nhận.");
            if (f.HandledByUserId == me)
                return Done(id, ok: "Bạn đã là người phụ trách phản hồi này.");
            if (f.HandledByUserId != null && !takeover)
                return Done(id, error: $"Phản hồi đang do {f.HandledByUser?.FullName ?? "admin khác"} phụ trách.");

            var before = f.HandledByUser?.FullName;
            f.HandledByUserId = me;
            f.UpdatedAt = DateTime.Now;
            Add(f, me, FeedbackActivityKind.Assigned,
                before == null ? "Tiếp nhận phản hồi." : $"Nhận xử lý thay {before}.");
            await SaveAsync(f, me, $"Tiếp nhận {FeedbackLabels.Code(f.Id)}");
            return Done(id, ok: "Đã tiếp nhận phản hồi.");
        }

        // 2. Chuyển sang đang xử lý
        [HttpPost("{id:int}/start"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Start(int id)
        {
            var (f, me) = await LoadAsync(id);
            if (f == null) return NotFound();
            if (f.Status != FeedbackStatus.Pending)
                return Done(id, error: "Chỉ phản hồi đang chờ xử lý mới chuyển sang đang xử lý được.");

            if (f.HandledByUserId == null)
            {
                f.HandledByUserId = me;
                Add(f, me, FeedbackActivityKind.Assigned, "Tiếp nhận phản hồi.");
            }
            f.Status = FeedbackStatus.InProgress;
            f.UpdatedAt = DateTime.Now;
            Add(f, me, FeedbackActivityKind.Status, "Chuyển sang Đang xử lý.");
            await SaveAsync(f, me, $"Bắt đầu xử lý {FeedbackLabels.Code(f.Id)}");
            return Done(id, ok: "Đã chuyển sang đang xử lý.");
        }

        // 3. Ghi chú nội bộ (chỉ admin thấy)
        [HttpPost("{id:int}/note"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Note(int id, string? note)
        {
            var (f, me) = await LoadAsync(id);
            if (f == null) return NotFound();
            note = note?.Trim();
            if (string.IsNullOrEmpty(note) || note.Length > 2000)
                return Done(id, error: "Ghi chú cần từ 1 đến 2000 ký tự.");

            Add(f, me, FeedbackActivityKind.Note, note);
            await SaveAsync(f, me, $"Ghi chú nội bộ {FeedbackLabels.Code(f.Id)}");
            return Done(id, ok: "Đã lưu ghi chú nội bộ.");
        }

        // 4. Phản hồi gửi lại người dùng (resolve = true: gửi xong đánh dấu đã giải quyết luôn)
        [HttpPost("{id:int}/reply"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Reply(int id, string? reply, bool resolve = false)
        {
            var (f, me) = await LoadAsync(id);
            if (f == null) return NotFound();
            reply = reply?.Trim();
            if (string.IsNullOrEmpty(reply) || reply.Length < 5 || reply.Length > 5000)
                return Done(id, error: "Nội dung phản hồi cần từ 5 đến 5000 ký tự.");

            var now = DateTime.Now;
            if (f.HandledByUserId == null)
            {
                f.HandledByUserId = me;
                Add(f, me, FeedbackActivityKind.Assigned, "Tiếp nhận phản hồi.");
            }
            f.AdminReply = reply;
            f.UpdatedAt = now;
            Add(f, me, FeedbackActivityKind.Reply, reply);

            if (f.Status == FeedbackStatus.Pending)
            {
                f.Status = FeedbackStatus.InProgress;
                Add(f, me, FeedbackActivityKind.Status, "Chuyển sang Đang xử lý.");
            }
            if (resolve && f.Status == FeedbackStatus.InProgress)
            {
                f.Status = FeedbackStatus.Resolved;
                f.ResolvedAt = now;
                Add(f, me, FeedbackActivityKind.Status, "Đánh dấu Đã giải quyết.");
            }

            Notify(f, resolve && f.Status == FeedbackStatus.Resolved
                ? $"Phản hồi “{f.Title}” đã được giải quyết. Xem câu trả lời của LifeHub."
                : $"LifeHub đã trả lời phản hồi “{f.Title}”.");
            await SaveAsync(f, me, $"Phản hồi người dùng {FeedbackLabels.Code(f.Id)}");
            return Done(id, ok: resolve ? "Đã gửi phản hồi và đánh dấu đã giải quyết." : "Đã gửi phản hồi cho người dùng.");
        }

        // 5. Đánh dấu đã giải quyết
        [HttpPost("{id:int}/resolve"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Resolve(int id)
        {
            var (f, me) = await LoadAsync(id);
            if (f == null) return NotFound();
            if (f.Status is FeedbackStatus.Resolved or FeedbackStatus.Rejected)
                return Done(id, error: "Phản hồi này đã đóng.");

            f.HandledByUserId ??= me;
            f.Status = FeedbackStatus.Resolved;
            f.ResolvedAt = f.UpdatedAt = DateTime.Now;
            Add(f, me, FeedbackActivityKind.Status, "Đánh dấu Đã giải quyết.");
            Notify(f, $"Phản hồi “{f.Title}” đã được giải quyết.");
            await SaveAsync(f, me, $"Giải quyết {FeedbackLabels.Code(f.Id)}");
            return Done(id, ok: "Đã đánh dấu đã giải quyết.");
        }

        // 6. Đóng vì không phù hợp / trùng lặp
        [HttpPost("{id:int}/reject"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Reject(int id, string? reason, string? note)
        {
            var (f, me) = await LoadAsync(id);
            if (f == null) return NotFound();
            if (f.Status is FeedbackStatus.Resolved or FeedbackStatus.Rejected)
                return Done(id, error: "Phản hồi này đã đóng.");

            var label = reason switch { "duplicate" => "Trùng lặp", "inappropriate" => "Không phù hợp", _ => null };
            if (label == null) return Done(id, error: "Hãy chọn lý do đóng phản hồi.");
            note = note?.Trim();
            if (note?.Length > 500) return Done(id, error: "Ghi chú tối đa 500 ký tự.");

            f.HandledByUserId ??= me;
            f.Status = FeedbackStatus.Rejected;
            f.UpdatedAt = DateTime.Now;
            Add(f, me, FeedbackActivityKind.Status,
                string.IsNullOrEmpty(note) ? $"Đóng phản hồi: {label}." : $"Đóng phản hồi: {label}. {note}");
            Notify(f, $"Phản hồi “{f.Title}” đã được đóng.");
            await SaveAsync(f, me, $"Đóng ({label}) {FeedbackLabels.Code(f.Id)}");
            return Done(id, ok: $"Đã đóng phản hồi ({label.ToLowerInvariant()}).");
        }

        // 7. Mở lại phản hồi đã đóng
        [HttpPost("{id:int}/reopen"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Reopen(int id)
        {
            var (f, me) = await LoadAsync(id);
            if (f == null) return NotFound();
            if (f.Status is FeedbackStatus.Pending or FeedbackStatus.InProgress)
                return Done(id, error: "Phản hồi này đang mở.");

            f.HandledByUserId ??= me;
            f.Status = FeedbackStatus.InProgress;
            f.ResolvedAt = null;
            f.UpdatedAt = DateTime.Now;
            Add(f, me, FeedbackActivityKind.Status, "Mở lại, chuyển sang Đang xử lý.");
            await SaveAsync(f, me, $"Mở lại {FeedbackLabels.Code(f.Id)}");
            return Done(id, ok: "Đã mở lại phản hồi.");
        }

        // ================================================================ helpers
        private static string Normalize(string? value, params string[] allowed)
        {
            var v = value?.Trim().ToLowerInvariant();
            return v != null && allowed.Contains(v) ? v : "all";
        }

        private async Task<(Feedback? F, int Me)> LoadAsync(int id)
        {
            var me = User.GetUserId();
            var f = await _context.Feedbacks.Include(x => x.HandledByUser).FirstOrDefaultAsync(x => x.Id == id);
            return (f, me);
        }

        private void Add(Feedback f, int actorId, FeedbackActivityKind kind, string message)
            => _context.FeedbackActivities.Add(new FeedbackActivity
            {
                Feedback = f, FeedbackId = f.Id, ActorUserId = actorId,
                Kind = kind, Message = message, CreatedAt = DateTime.Now
            });

        /// <summary>Thông báo trong ứng dụng cho người gửi. Không đưa ghi chú nội bộ vào thông báo.</summary>
        private void Notify(Feedback f, string message)
            => _context.Notifications.Add(new Notification
            {
                UserId = f.UserId,
                Title = "Phản hồi của bạn có cập nhật",
                Message = message,
                LinkUrl = $"/Settings/Help#feedback-{f.Id}",
                NotificationType = "feedback",
                RefType = "feedback",
                RefId = f.Id,
                CreatedAt = DateTime.Now
            });

        /// <summary>Lưu thay đổi và ghi nhật ký hệ thống (hiện ở "Hoạt động quản trị gần đây" trên Tổng quan).</summary>
        private async Task SaveAsync(Feedback f, int me, string details)
        {
            // system_logs.action là varchar(100) không dấu: dùng khóa ASCII, nhãn tiếng Việt do View/Controller map.
            _context.SystemLogs.Add(new SystemLog
            {
                UserId = me, Action = ActivityActions.AdminFeedback, Details = details,
                Target = FeedbackLabels.Code(f.Id), Result = ActivityResult.Success,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(), CreatedAt = DateTime.Now
            });
            await _context.SaveChangesAsync();
        }

        private IActionResult Done(int id, string? ok = null, string? error = null)
        {
            if (ok != null) TempData["SuccessMessage"] = ok;
            if (error != null) TempData["ErrorMessage"] = error;
            return RedirectToAction(nameof(Details), new { id });
        }
    }
}
