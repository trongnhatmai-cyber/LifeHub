using System.Text.RegularExpressions;
using LifeHub.DataAccessLayer;
using LifeHub.Filters;
using LifeHub.Models.SystemManagement;
using LifeHub.Models.ViewModels.AdminManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Controllers
{
    /// <summary>
    /// Nhật ký hoạt động (System Activity): theo dõi thao tác quản trị và sự kiện đáng chú ý của hệ thống.
    /// Chỉ Admin, chỉ đọc (không có thao tác ghi/xóa nhật ký).
    /// Phạm vi: chỉ các hành động trong ActivityActions.Tracked; thao tác cá nhân của người dùng
    /// (tạo ghi chú, cập nhật hồ sơ, chia sẻ...) nằm ở Cài đặt → Nhật ký hoạt động của chính họ, không hiện ở đây.
    /// </summary>
    [Authorize(Policy = "AdminOnly")]
    [RequireAdminPermission(AdminPermissions.Activity)]
    [Route("Admin/Activity")]
    public class AdminActivityController : Controller
    {
        private const int PageSize = 20;
        private static readonly Regex FbCode = new(@"FB-(\d{1,9})", RegexOptions.Compiled);
        // Trang Người dùng ghi "[user:12] email · ..."; trang Vai trò ghi "... email (ID 12)"
        private static readonly Regex UserMarker = new(@"\[user:(\d+)\]\s*(\S+)", RegexOptions.Compiled);
        private static readonly Regex UserIdSuffix = new(@"(\S+@\S+)\s*\(ID (\d+)\)", RegexOptions.Compiled);

        private readonly ApplicationDbContext _context;
        public AdminActivityController(ApplicationDbContext context) => _context = context;

        // GET: /Admin/Activity?actor=3&action=admin_login&result=failed&from=2026-12-01&to=2026-12-31&page=2
        [HttpGet("")]
        public async Task<IActionResult> Index(int? actor, string? action, string? result,
                                               [FromQuery(Name = "from")] DateTime? fromDate,
                                               [FromQuery(Name = "to")] DateTime? toDate, int page = 1)
        {
            var keys = ActivityActions.TrackedKeys;
            var now = DateTime.Now;

            var m = new AdminActivityListViewModel
            {
                ActorId = actor is > 0 ? actor : null,
                ActionKey = keys.Contains(action ?? "") ? action! : "all",
                Result = (result == ActivityResult.Success || result == ActivityResult.Failed) ? result! : "all",
                From = fromDate?.Date,
                To = toDate?.Date,
                PageSize = PageSize
            };
            if (m.From.HasValue && m.To.HasValue && m.From > m.To) (m.From, m.To) = (m.To, m.From);

            var scope = _context.SystemLogs.AsNoTracking().Where(l => keys.Contains(l.Action));

            // ---- Thẻ thống kê và số lượng chip (trên toàn phạm vi theo dõi) ----
            m.CountAll = await scope.CountAsync();
            m.CountFailed = await scope.CountAsync(l => l.Result == ActivityResult.Failed);
            m.CountSuccess = m.CountAll - m.CountFailed;

            var since24 = now.AddHours(-24);
            var since7 = now.AddDays(-7);
            m.Count24h = await scope.CountAsync(l => l.CreatedAt >= since24);
            m.Failed24h = await scope.CountAsync(l => l.CreatedAt >= since24 && l.Result == ActivityResult.Failed);
            m.ActiveActors7 = await scope.Where(l => l.CreatedAt >= since7 && l.UserId != null)
                                         .Select(l => l.UserId).Distinct().CountAsync();

            // ---- Danh sách người thực hiện để lọc: chỉ tài khoản đã có hoạt động được ghi nhận ----
            m.Actors = await _context.Users.AsNoTracking()
                .Where(u => scope.Any(l => l.UserId == u.Id))
                .OrderBy(u => u.FullName)
                .Select(u => new AdminActorOption { Id = u.Id, Name = u.FullName })
                .ToListAsync();

            // ---- Áp dụng bộ lọc ----
            var query = scope;
            if (m.ActorId.HasValue) { var id = m.ActorId.Value; query = query.Where(l => l.UserId == id); }
            if (m.ActionKey != "all") { var k = m.ActionKey; query = query.Where(l => l.Action == k); }
            if (m.Result == ActivityResult.Failed) query = query.Where(l => l.Result == ActivityResult.Failed);
            else if (m.Result == ActivityResult.Success) query = query.Where(l => l.Result != ActivityResult.Failed);
            if (m.From.HasValue) { var d = m.From.Value; query = query.Where(l => l.CreatedAt >= d); }
            if (m.To.HasValue) { var d = m.To.Value.AddDays(1); query = query.Where(l => l.CreatedAt < d); }

            m.TotalItems = await query.CountAsync();
            m.Page = Math.Clamp(page, 1, m.TotalPages);

            // ---- Trang dữ liệu (nối trái với Users: UserId có thể null hoặc tài khoản đã bị xóa) ----
            var rows = await (
                from l in query
                join u in _context.Users.AsNoTracking() on l.UserId equals (int?)u.Id into gu
                from u in gu.DefaultIfEmpty()
                orderby l.CreatedAt descending, l.Id descending
                select new AdminActivityLogRow
                {
                    Id = l.Id,
                    CreatedAt = l.CreatedAt,
                    ActorName = u != null ? u.FullName : null,
                    ActorEmail = u != null ? u.Email : null,
                    ActionKey = l.Action,
                    Target = l.Target,
                    Success = l.Result != ActivityResult.Failed,
                    Details = l.Details,
                    IpAddress = l.IpAddress
                }).Skip((m.Page - 1) * PageSize).Take(PageSize).ToListAsync();

            foreach (var r in rows)
            {
                r.ActionLabel = ActivityActions.Label(r.ActionKey);

                // Xử lý góp ý: dòng cũ chưa có Target thì lấy mã FB-xxxx từ Details; có mã thì dẫn tới trang chi tiết
                if (r.ActionKey == ActivityActions.AdminFeedback)
                {
                    var match = FbCode.Match(r.Target ?? r.Details ?? "");
                    if (match.Success && int.TryParse(match.Groups[1].Value, out var fid))
                    {
                        r.Target ??= FeedbackLabels.Code(fid);
                        r.TargetUrl = Url.Action("Details", "AdminFeedback", new { id = fid });
                    }
                }
                else if (r.Target == null && (r.ActionKey.StartsWith("admin.user.", StringComparison.Ordinal) || r.ActionKey == ActivityActions.RoleChange))
                {
                    string? email = null; string? uid = null;
                    var um = UserMarker.Match(r.Details ?? "");
                    if (um.Success) { uid = um.Groups[1].Value; email = um.Groups[2].Value; }
                    else
                    {
                        var us = UserIdSuffix.Match(r.Details ?? "");
                        if (us.Success) { email = us.Groups[1].Value; uid = us.Groups[2].Value; }
                    }
                    if (email != null && int.TryParse(uid, out var userId))
                    {
                        r.Target = email;
                        r.TargetUrl = Url.Action("Details", "AdminUsers", new { id = userId });
                    }
                }
            }
            m.Rows = rows;

            return View(m);
        }
    }
}
