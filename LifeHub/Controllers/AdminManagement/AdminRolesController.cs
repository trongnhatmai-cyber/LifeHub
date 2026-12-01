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
    /// Vai trò toàn hệ thống (User / Admin). Không liên quan ProjectRole (quyền trong từng dự án).
    /// Quy tắc kiểm tra ở server: không tự đổi vai trò của mình, luôn còn ít nhất một Admin đang hoạt động,
    /// chỉ cấp Admin cho tài khoản đang hoạt động và đã xác minh email.
    /// Hiệu lực: cookie đăng nhập của người bị đổi vai trò sẽ bị từ chối (xem Program.cs) và họ phải đăng nhập lại.
    /// </summary>
    [Authorize(Policy = "AdminOnly")]
    [Route("Admin/Roles")]
    public class AdminRolesController : Controller
    {
        private readonly ApplicationDbContext _context;
        public AdminRolesController(ApplicationDbContext context) => _context = context;

        // GET: /Admin/Roles?q=email
        [HttpGet("")]
        public async Task<IActionResult> Index(string? q)
        {
            var me = User.GetUserId();
            var users = _context.Users.AsNoTracking();
            q = string.IsNullOrWhiteSpace(q) ? null : q.Trim();

            var m = new AdminRolesViewModel
            {
                Q = q,
                UserCount = await users.CountAsync(u => u.Role == UserRole.User),
                AdminCount = await users.CountAsync(u => u.Role == UserRole.Admin),
                ActiveAdminCount = await users.CountAsync(u => u.Role == UserRole.Admin && u.Active)
            };

            m.Admins = await users.Where(u => u.Role == UserRole.Admin)
                .OrderBy(u => u.CreatedAt)
                .Select(u => new AdminAccountRow
                {
                    Id = u.Id, FullName = u.FullName, Email = u.Email, Active = u.Active,
                    EmailVerified = u.EmailVerified, CreatedAt = u.CreatedAt, LastLoginAt = u.LastLoginAt,
                    IsSelf = u.Id == me
                }).ToListAsync();

            if (q != null)
            {
                var key = q;
                m.Candidates = await users
                    .Where(u => u.Role == UserRole.User && u.Active && u.EmailVerified
                                && (u.Email.Contains(key) || u.FullName.Contains(key)))
                    .OrderBy(u => u.FullName).Take(10)
                    .Select(u => new AdminAccountRow
                    {
                        Id = u.Id, FullName = u.FullName, Email = u.Email, Active = u.Active,
                        EmailVerified = u.EmailVerified, CreatedAt = u.CreatedAt, LastLoginAt = u.LastLoginAt
                    }).ToListAsync();
            }

            return View(m);
        }

        // POST: /Admin/Roles/{id}/grant  – cấp quyền Admin
        [HttpPost("{id:int}/grant"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Grant(int id)
        {
            var me = User.GetUserId();
            if (id == me) return Done(error: "Bạn không thể thay đổi vai trò của chính mình.");

            var target = await _context.Users.FirstOrDefaultAsync(u => u.Id == id);
            if (target == null) return Done(error: "Không tìm thấy tài khoản.");
            if (target.Role == UserRole.Admin) return Done(ok: $"{target.FullName} đã là Admin.");
            if (!target.Active) return Done(error: "Tài khoản đang bị khóa, không thể cấp quyền Admin.");
            if (!target.EmailVerified) return Done(error: "Tài khoản chưa xác minh email, không thể cấp quyền Admin.");

            target.Role = UserRole.Admin;
            target.UpdatedAt = DateTime.Now;
            Log(me, $"Cấp quyền Admin cho {target.Email} (ID {target.Id})");
            await _context.SaveChangesAsync();
            return Done(ok: $"Đã cấp quyền Admin cho {target.FullName}. Họ cần đăng nhập lại để dùng khu quản trị.");
        }

        // POST: /Admin/Roles/{id}/revoke  – gỡ quyền Admin (về User)
        [HttpPost("{id:int}/revoke"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Revoke(int id)
        {
            var me = User.GetUserId();
            if (id == me) return Done(error: "Bạn không thể gỡ quyền Admin của chính mình. Hãy nhờ Admin khác thực hiện.");

            var target = await _context.Users.FirstOrDefaultAsync(u => u.Id == id);
            if (target == null) return Done(error: "Không tìm thấy tài khoản.");
            if (target.Role != UserRole.Admin) return Done(error: "Tài khoản này không phải Admin.");

            // Luôn còn ít nhất một Admin đang hoạt động sau khi gỡ (me đang hoạt động nên thực tế luôn đạt, giữ lại để phòng lỗi dữ liệu)
            var otherActive = await _context.Users.CountAsync(u => u.Role == UserRole.Admin && u.Active && u.Id != id);
            if (otherActive == 0) return Done(error: "Hệ thống phải còn ít nhất một Admin đang hoạt động.");

            target.Role = UserRole.User;
            target.UpdatedAt = DateTime.Now;
            Log(me, $"Gỡ quyền Admin của {target.Email} (ID {target.Id})");
            await _context.SaveChangesAsync();
            return Done(ok: $"Đã gỡ quyền Admin của {target.FullName}. Phiên đăng nhập hiện tại của họ sẽ hết hiệu lực.");
        }

        // ---- helpers
        private void Log(int adminId, string details)
            => _context.SystemLogs.Add(new SystemLog
            {
                UserId = adminId, Action = "admin_role", Details = details,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(), CreatedAt = DateTime.Now
            });

        private IActionResult Done(string? ok = null, string? error = null)
        {
            if (ok != null) TempData["SuccessMessage"] = ok;
            if (error != null) TempData["ErrorMessage"] = error;
            return RedirectToAction(nameof(Index));
        }
    }
}
