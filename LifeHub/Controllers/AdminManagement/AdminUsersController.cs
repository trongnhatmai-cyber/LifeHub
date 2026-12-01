using LifeHub.DataAccessLayer;
using LifeHub.Extensions;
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
    [Route("Admin/Users")]
    public class AdminUsersController : Controller
    {
        private const int PageSize = 15;
        private const int MaxReason = 300;
        private readonly ApplicationDbContext _context;
        public AdminUsersController(ApplicationDbContext context) => _context = context;

        // ------------------------------------------------------------------
        // GET /Admin/Users – danh sách, tìm kiếm, lọc, sắp xếp, phân trang
        // ------------------------------------------------------------------
        [HttpGet("")]
        public async Task<IActionResult> Index([FromQuery] AdminUserFilter filter)
        {
            var me = User.GetUserId();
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
                    Role = u.Role, CreatedAt = u.CreatedAt, Active = u.Active,
                    EmailVerified = u.EmailVerified, LastLoginAt = u.LastLoginAt, IsSelf = u.Id == me
                }).ToListAsync();

            return View(new AdminUserListViewModel
            {
                Filter = filter, Rows = rows, Total = total, Page = page, PageSize = PageSize,
                TotalAll = await _context.Users.CountAsync()
            });
        }

        // ------------------------------------------------------------------
        // GET /Admin/Users/5 – chi tiết tài khoản (chỉ thông tin tài khoản)
        // ------------------------------------------------------------------
        [HttpGet("{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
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
                Role = u.Role, Active = u.Active, EmailVerified = u.EmailVerified,
                CreatedAt = u.CreatedAt, UpdatedAt = u.UpdatedAt, LastLoginAt = u.LastLoginAt,
                IsSelf = u.Id == User.GetUserId(),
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
            if (id == User.GetUserId()) return Fail(id, "Bạn không thể tự khóa tài khoản của chính mình.", returnUrl);

            reason = reason?.Trim();
            if (string.IsNullOrEmpty(reason)) return Fail(id, "Vui lòng nhập lý do khóa tài khoản.", returnUrl);
            if (reason.Length > MaxReason) return Fail(id, $"Lý do tối đa {MaxReason} ký tự.", returnUrl);

            var u = await _context.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u == null) return NotFound();
            if (!u.Active) return Fail(id, "Tài khoản này đã bị khóa từ trước.", returnUrl);

            u.Active = false;
            u.UpdatedAt = DateTime.Now;
            Log("admin.user.lock", $"[user:{id}] {u.Email} · Lý do: {reason}");
            await _context.SaveChangesAsync();
            return Done(id, $"Đã khóa tài khoản {u.Email}. Người dùng sẽ bị đăng xuất ngay ở lượt truy cập tiếp theo.", returnUrl);
        }

        [HttpPost("{id:int}/unlock")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Unlock(int id, string? returnUrl)
        {
            var u = await _context.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u == null) return NotFound();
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
            if (id == User.GetUserId()) return Fail(id, "Bạn không thể tự thay đổi vai trò của chính mình.", returnUrl);
            if (!Enum.TryParse<UserRole>(role, true, out var newRole) || !Enum.IsDefined(newRole))
                return Fail(id, "Vai trò không hợp lệ.", returnUrl);

            var u = await _context.Users.FirstOrDefaultAsync(x => x.Id == id);
            if (u == null) return NotFound();
            if (u.Role == newRole) return Fail(id, "Tài khoản đã có vai trò này.", returnUrl);

            var old = u.Role;
            u.Role = newRole;
            u.UpdatedAt = DateTime.Now;
            Log("admin.user.role", $"[user:{id}] {u.Email} · {AdminUserText.RoleName(old)} → {AdminUserText.RoleName(newRole)}");
            await _context.SaveChangesAsync();
            return Done(id, $"Đã đổi vai trò của {u.Email} thành {AdminUserText.RoleName(newRole)}. Người dùng cần đăng nhập lại để áp dụng.", returnUrl);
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
            return Done(id, $"Đã gửi thông báo hệ thống tới {u.Email}.", null);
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
            TempData["AdminSuccess"] = message;
            return Back(id, returnUrl);
        }

        private IActionResult Fail(int id, string message, string? returnUrl)
        {
            TempData["AdminError"] = message;
            return Back(id, returnUrl);
        }

        private IActionResult Back(int id, string? returnUrl) =>
            !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? Redirect(returnUrl)
                : RedirectToAction(nameof(Details), new { id });

        private static string ActionLabel(string action) => action switch
        {
            "admin.user.lock" => "Khóa tài khoản",
            "admin.user.unlock" => "Mở khóa tài khoản",
            "admin.user.role" => "Thay đổi vai trò",
            "admin.user.notify" => "Gửi thông báo hệ thống",
            _ => action
        };
    }
}
