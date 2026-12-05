using LifeHub.BusinessLogicLayer.Services;
using LifeHub.DataAccessLayer;
using LifeHub.Extensions;
using LifeHub.Filters;
using LifeHub.Models;
using LifeHub.Models.SystemManagement;
using LifeHub.Models.ViewModels.AdminManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Controllers
{
    /// <summary>
    /// Quản lý người dùng (Admin).
    /// Nguyên tắc quyền riêng tư: controller này CHỈ đọc/ghi thông tin tài khoản (bảng users, notifications, system_logs).
    /// Không truy cập ghi chú, tài chính, nhật ký sinh hoạt, công việc... của người dùng.
    /// </summary>
    [Authorize(Policy = "AdminOnly")]
    [RequireAdminPermission(AdminPermissions.Users)]
    [Route("Admin/Users")]
    public class AdminUsersController : Controller
    {
        private const int PageSize = 15;
        private const int MaxReason = 300;
        private readonly ApplicationDbContext _context;
        private readonly IEmailService _emailService;
        public AdminUsersController(ApplicationDbContext context, IEmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        // ------------------------------------------------------------------
        // GET /Admin/Users – danh sách, tìm kiếm, lọc, sắp xếp, phân trang
        // ------------------------------------------------------------------
        [HttpGet("")]
        public async Task<IActionResult> Index([FromQuery] AdminUserFilter filter)
        {
            var me = User.GetUserId();
            var viewerIsSuperAdmin = await _context.Users.AsNoTracking()
                .Where(u => u.Id == me)
                .Select(u => u.IsSuperAdmin)
                .FirstOrDefaultAsync();
            var query = _context.Users.AsNoTracking().AsQueryable();

            var q = filter.Q?.Trim();
            if (!string.IsNullOrEmpty(q))
                query = query.Where(u => u.FullName.Contains(q) || u.Email.Contains(q));

            var role = filter.Role?.Trim().ToLowerInvariant();
            if (role == "admin") query = query.Where(u => u.Role == UserRole.Admin);
            else if (role == "user") query = query.Where(u => u.Role == UserRole.User);
            else filter.Role = null;

            var status = filter.Status?.Trim().ToLowerInvariant();
            if (status == "active") query = query.Where(u => u.Active && u.EmailVerified);
            else if (status == "unverified") query = query.Where(u => u.Active && !u.EmailVerified);
            else if (status == "locked") query = query.Where(u => !u.Active);
            else filter.Status = null;

            // Thời gian đăng ký: khoảng ngày tự chọn được ưu tiên hơn mốc nhanh
            DateTime? from = filter.From?.Date;
            DateTime? toExclusive = filter.To?.Date.AddDays(1);
            if (from == null && toExclusive == null)
            {
                if (int.TryParse(filter.Range, out var days) && (days == 7 || days == 30 || days == 90 || days == 365))
                    from = DateTime.Today.AddDays(-(days - 1));
                else
                    filter.Range = null;
            }
            else filter.Range = null;
            if (from.HasValue) query = query.Where(u => u.CreatedAt >= from.Value);
            if (toExclusive.HasValue) query = query.Where(u => u.CreatedAt < toExclusive.Value);

            // Sắp xếp (luôn kèm Id để phân trang ổn định)
            IOrderedQueryable<User> ordered;
            switch (filter.Sort)
            {
                case "created_asc": ordered = query.OrderBy(u => u.CreatedAt).ThenBy(u => u.Id); break;
                case "login_desc": ordered = query.OrderByDescending(u => u.LastLoginAt).ThenByDescending(u => u.Id); break;
                case "login_asc": ordered = query.OrderBy(u => u.LastLoginAt).ThenBy(u => u.Id); break;
                case "name_asc": ordered = query.OrderBy(u => u.FullName).ThenBy(u => u.Id); break;
                default: filter.Sort = null; ordered = query.OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id); break;
            }

            var total = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            var page = Math.Min(Math.Max(filter.Page, 1), totalPages);
            filter.Page = page;

            var rows = await ordered.Skip((page - 1) * PageSize).Take(PageSize)
                .Select(u => new AdminUserListRow
                {
                    Id = u.Id, FullName = u.FullName, Email = u.Email, AvatarUrl = u.AvatarUrl,
                    Role = u.Role, IsSuperAdmin = u.IsSuperAdmin, CreatedAt = u.CreatedAt, Active = u.Active,
                    EmailVerified = u.EmailVerified, LastLoginAt = u.LastLoginAt, IsSelf = u.Id == me
                }).ToListAsync();

            return View(new AdminUserListViewModel
            {
                Filter = filter, Rows = rows, Total = total, Page = page, PageSize = PageSize,
                TotalAll = await _context.Users.CountAsync(),
                ViewerIsSuperAdmin = viewerIsSuperAdmin
            });
        }

        // ------------------------------------------------------------------
        // GET /Admin/Users/5 – chi tiết tài khoản (chỉ thông tin tài khoản)
        // ------------------------------------------------------------------
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            var me = User.GetUserId();
            var viewerIsSuperAdmin = await _context.Users.AsNoTracking()
                .Where(u => u.Id == me)
                .Select(u => u.IsSuperAdmin)
                .FirstOrDefaultAsync();

            var u = await _context.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (u == null) return NotFound();

            // Lịch sử thao tác quản trị liên quan tài khoản này: các log "admin.user.*" có gắn mã [user:ID]
            var token = $"[user:{id}]";
            var logs = await (
                from l in _context.SystemLogs.AsNoTracking()
                join a in _context.Users.AsNoTracking() on l.UserId equals (int?)a.Id
                where l.Action.StartsWith("admin.user.") && l.Details != null && l.Details.Contains(token)
                orderby l.CreatedAt descending
                select new { a.FullName, l.Action, l.Details, l.CreatedAt }).Take(20).ToListAsync();

            return View(new AdminUserDetailViewModel
            {
                Id = u.Id, FullName = u.FullName, Email = u.Email, AvatarUrl = u.AvatarUrl,
                Role = u.Role, IsSuperAdmin = u.IsSuperAdmin, ViewerIsSuperAdmin = viewerIsSuperAdmin,
                Active = u.Active, EmailVerified = u.EmailVerified,
                CreatedAt = u.CreatedAt, UpdatedAt = u.UpdatedAt, LastLoginAt = u.LastLoginAt,
                IsSelf = u.Id == me,
                History = logs.Select(l => new AdminUserHistoryRow
                {
                    AdminName = l.FullName,
                    ActionLabel = ActionLabel(l.Action),
                    Details = (l.Details ?? "").Replace(token, "").Trim(),
                    CreatedAt = l.CreatedAt
                }).ToList()
            });
        }

        // ------------------------------------------------------------------
        // POST – các thao tác quản trị (đều yêu cầu AntiForgery, ghi nhật ký, chặn tự thao tác với chính mình)
        // ------------------------------------------------------------------
        [HttpPost("{id:int}/lock")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Lock(int id, string? reason, string? returnUrl)
        {
            var me = User.GetUserId();
            if (id == me) return Fail(id, "Bạn không thể tự khóa tài khoản của chính mình.", returnUrl);

            reason = reason?.Trim();
            if (string.IsNullOrEmpty(reason)) return Fail(id, "Vui lòng nhập lý do khóa tài khoản.", returnUrl);
            if (reason.Length > MaxReason) return Fail(id, $"Lý do tối đa {MaxReason} ký tự.", returnUrl);

            var actorIsSuper = await _context.Users.AsNoTracking().Where(x => x.Id == me).Select(x => x.IsSuperAdmin).FirstOrDefaultAsync();
            var u = await _context.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u == null) return NotFound();
            if (u.IsSuperAdmin) return Fail(id, "Không thể khóa tài khoản Quản trị viên cấp cao.", returnUrl);
            if (u.Role == UserRole.Admin && !actorIsSuper) return Fail(id, "Chỉ Quản trị viên cấp cao mới có thể khóa tài khoản Admin.", returnUrl);
            if (!u.Active) return Fail(id, "Tài khoản này đã bị khóa từ trước.", returnUrl);

            u.Active = false;
            u.UpdatedAt = DateTime.Now;
            _context.Notifications.Add(new Notification
            {
                UserId = id,
                Title = "Tài khoản của bạn đã bị tạm khóa",
                Message = $"Lý do khóa tài khoản: {reason}. Vui lòng liên hệ quản trị viên nếu cần hỗ trợ mở khóa.",
                NotificationType = "system",
                IsRead = false,
                CreatedAt = DateTime.Now
            });
            Log("admin.user.lock", $"[user:{id}] {u.Email} · Lý do: {reason}");
            await _context.SaveChangesAsync();
            await _emailService.SendNotificationEmailAsync(
                u.Email,
                u.FullName,
                "Tài khoản của bạn đã bị tạm khóa",
                $"Lý do khóa tài khoản: {reason}. Vui lòng liên hệ quản trị viên nếu cần hỗ trợ mở khóa.",
                categoryLabel: "Cảnh báo bảo mật tài khoản");
            return Done(id, $"Đã khóa tài khoản {u.Email} và gửi thông báo lý do. Người dùng sẽ bị đăng xuất ngay ở lượt truy cập tiếp theo.", returnUrl);
        }

        [HttpPost("{id:int}/unlock")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unlock(int id, string? returnUrl)
        {
            var me = User.GetUserId();
            var actorIsSuper = await _context.Users.AsNoTracking().Where(x => x.Id == me).Select(x => x.IsSuperAdmin).FirstOrDefaultAsync();
            var u = await _context.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u == null) return NotFound();
            if (u.Role == UserRole.Admin && !actorIsSuper) return Fail(id, "Chỉ Quản trị viên cấp cao mới có thể mở khóa tài khoản Admin.", returnUrl);
            if (u.Active) return Fail(id, "Tài khoản này đang hoạt động.", returnUrl);

            u.Active = true;
            u.UpdatedAt = DateTime.Now;
            Log("admin.user.unlock", $"[user:{id}] {u.Email}");
            await _context.SaveChangesAsync();
            return Done(id, $"Đã mở khóa tài khoản {u.Email}.", returnUrl);
        }

        [HttpPost("{id:int}/role")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeRole(int id, string? role, string? returnUrl)
        {
            var me = User.GetUserId();
            var actorIsSuper = await _context.Users.AsNoTracking().Where(x => x.Id == me).Select(x => x.IsSuperAdmin).FirstOrDefaultAsync();
            if (!actorIsSuper) return Fail(id, "Chỉ Quản trị viên cấp cao mới có quyền cấp hoặc gỡ vai trò Admin.", returnUrl);
            if (id == me) return Fail(id, "Bạn không thể tự thay đổi vai trò của chính mình.", returnUrl);
            if (!Enum.TryParse<UserRole>(role, true, out var newRole) || !Enum.IsDefined(newRole))
                return Fail(id, "Vai trò không hợp lệ.", returnUrl);

            var u = await _context.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u == null) return NotFound();
            if (u.IsSuperAdmin) return Fail(id, "Không thể thay đổi vai trò của Quản trị viên cấp cao.", returnUrl);
            if (u.Role == newRole) return Fail(id, "Tài khoản đã có vai trò này.", returnUrl);

            var old = u.Role;
            u.Role = newRole;
            u.IsSuperAdmin = false;
            u.AdminPermissions = newRole == UserRole.Admin
                ? (string.IsNullOrWhiteSpace(u.AdminPermissions) ? AdminPermissions.DefaultSubAdminCsv : u.AdminPermissions)
                : null;
            u.UpdatedAt = DateTime.Now;
            Log("admin.user.role", $"[user:{id}] {u.Email} · {AdminUserText.RoleName(old, false)} → {AdminUserText.RoleName(newRole, false)}");
            await _context.SaveChangesAsync();
            return Done(id, $"Đã đổi vai trò của {u.Email} thành {AdminUserText.RoleName(newRole, false)}. Người dùng cần đăng nhập lại để áp dụng.", returnUrl);
        }

        [HttpPost("{id:int}/promote-super")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PromoteSuper(int id)
        {
            var me = User.GetUserId();
            var actorIsSuper = await _context.Users.AsNoTracking().Where(x => x.Id == me).Select(x => x.IsSuperAdmin).FirstOrDefaultAsync();
            if (!actorIsSuper) return Fail(id, "Chỉ Quản trị viên cấp cao mới có quyền nâng cấp lên Quản trị viên cấp cao.", null);
            if (id == me) return Fail(id, "Bạn đã là Quản trị viên cấp cao.", null);

            var u = await _context.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u == null) return NotFound();
            if (!u.Active) return Fail(id, "Không thể nâng quyền tài khoản đang bị khóa.", null);
            if (u.Role != UserRole.Admin) return Fail(id, "Cần cấp quyền Admin cấp dưới trước khi nâng lên Quản trị viên cấp cao.", null);
            if (u.IsSuperAdmin) return Fail(id, "Tài khoản này đã là Quản trị viên cấp cao.", null);

            u.IsSuperAdmin = true;
            u.AdminPermissions = null;
            u.UpdatedAt = DateTime.Now;
            Log("admin.user.role", $"[user:{id}] {u.Email} · Admin cấp dưới → Quản trị viên cấp cao");
            await _context.SaveChangesAsync();
            return Done(id, $"Đã nâng quyền {u.Email} lên Quản trị viên cấp cao. Người dùng cần đăng nhập lại nếu chưa có phiên mới.", null);
        }

        [HttpPost("{id:int}/notify")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Notify(int id, string? title, string? message)
        {
            title = title?.Trim();
            message = message?.Trim();
            if (string.IsNullOrEmpty(title) || string.IsNullOrEmpty(message))
                return Fail(id, "Vui lòng nhập tiêu đề và nội dung thông báo.", null);
            if (title.Length > 150) return Fail(id, "Tiêu đề tối đa 150 ký tự.", null);
            if (message.Length > 1000) return Fail(id, "Nội dung tối đa 1000 ký tự.", null);

            var u = await _context.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (u == null) return NotFound();
            if (!u.Active) return Fail(id, "Không thể gửi thông báo cho tài khoản đang bị khóa.", null);

            _context.Notifications.Add(new Notification
            {
                UserId = id, Title = title, Message = message,
                NotificationType = "system", IsRead = false, CreatedAt = DateTime.Now
            });
            Log("admin.user.notify", $"[user:{id}] {u.Email} · Tiêu đề: {title}");
            await _context.SaveChangesAsync();

            var wantsEmail = await _context.UserSettings.AsNoTracking()
                .Where(s => s.UserId == id)
                .Select(s => (bool?)s.NotifyEmail)
                .FirstOrDefaultAsync() ?? true;

            var emailNote = string.Empty;
            if (wantsEmail && !string.IsNullOrWhiteSpace(u.Email))
            {
                var mailRes = await _emailService.SendNotificationEmailAsync(
                    u.Email, u.FullName, title, message, "/Notification", "Thông báo từ quản trị viên");
                if (mailRes.Success)
                    emailNote = mailRes.UsedDevOutbox ? " (và đã lưu bản email trong Dev Outbox)" : " và gửi qua email";
            }

            return Done(id, $"Đã gửi thông báo hệ thống{emailNote} tới {u.Email}.", null);
        }

        // ------------------------------------------------------------------
        private void Log(string action, string details)
        {
            _context.SystemLogs.Add(new SystemLog
            {
                UserId = User.GetUserId(),
                Action = action,
                Details = details,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                CreatedAt = DateTime.Now
            });
        }

        private IActionResult Done(int id, string message, string? returnUrl)
        {
            TempData["SuccessMessage"] = message;
            return Back(id, returnUrl);
        }

        private IActionResult Fail(int id, string message, string? returnUrl)
        {
            TempData["ErrorMessage"] = message;
            return Back(id, returnUrl);
        }

        private IActionResult Back(int id, string? returnUrl) =>
            !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? Redirect(returnUrl)
                : RedirectToAction(nameof(Details), new { id });

        private static string ActionLabel(string action) => AdminActionText.Label(action);
    }
}
