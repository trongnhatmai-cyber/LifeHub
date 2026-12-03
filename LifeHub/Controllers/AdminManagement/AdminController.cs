using System.Security.Claims;
using LifeHub.DataAccessLayer;
using LifeHub.Models;
using LifeHub.Models.ViewModels.AdminManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Controllers
{
    /// <summary>Khu vực quản trị. Chỉ tài khoản có Role = Admin (policy "AdminOnly") mới truy cập được.</summary>
    [Authorize(Policy = "AdminOnly")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        public AdminController(ApplicationDbContext context) => _context = context;

        // GET: /Admin
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var now = DateTime.Now;
            var today = now.Date;
            var users = _context.Users.AsNoTracking();

            var model = new AdminDashboardViewModel
            {
                AdminName = User.FindFirstValue(ClaimTypes.Name) ?? "Quản trị viên",
                GeneratedAt = now
            };

            // ---- Thẻ thống kê tài khoản (đọc trực tiếp từ bảng Users) ----
            model.TotalAccounts = await users.CountAsync();
            model.LockedAccounts = await users.CountAsync(u => !u.Active);
            model.UnverifiedAccounts = await users.CountAsync(u => u.Active && !u.EmailVerified);
            model.ActiveAccounts = await users.CountAsync(u => u.Active && u.EmailVerified);

            var from7 = today.AddDays(-6);
            var from30 = today.AddDays(-29);
            model.NewAccounts7 = await users.CountAsync(u => u.CreatedAt >= from7);
            model.PrevAccounts7 = await users.CountAsync(u => u.CreatedAt >= from7.AddDays(-7) && u.CreatedAt < from7);
            model.NewAccounts30 = await users.CountAsync(u => u.CreatedAt >= from30);
            model.PrevAccounts30 = await users.CountAsync(u => u.CreatedAt >= from30.AddDays(-30) && u.CreatedAt < from30);

            // ---- Biểu đồ đăng ký: lấy ngày tạo của 12 tháng gần nhất rồi gom nhóm trong bộ nhớ ----
            var firstMonth = new DateTime(today.Year, today.Month, 1).AddMonths(-11);
            var created = await users.Where(u => u.CreatedAt >= firstMonth)
                                     .Select(u => u.CreatedAt).ToListAsync();

            var byDay = created.GroupBy(d => d.Date).ToDictionary(g => g.Key, g => g.Count());
            for (var d = from30; d <= today; d = d.AddDays(1))
            {
                var n = byDay.TryGetValue(d, out var c) ? c : 0;
                model.RegistrationsByDay.Add(new AdminChartPoint
                {
                    Label = d.ToString("dd/MM"),
                    Tooltip = $"{d:dd/MM/yyyy}: {n} tài khoản mới",
                    Value = n
                });
            }

            var byMonth = created.GroupBy(d => new DateTime(d.Year, d.Month, 1)).ToDictionary(g => g.Key, g => g.Count());
            for (var m = firstMonth; m <= today; m = m.AddMonths(1))
            {
                var n = byMonth.TryGetValue(m, out var c) ? c : 0;
                model.RegistrationsByMonth.Add(new AdminChartPoint
                {
                    Label = m.ToString("MM/yy"),
                    Tooltip = $"Tháng {m:MM/yyyy}: {n} tài khoản mới",
                    Value = n
                });
            }

            // ---- Người dùng mới đăng ký ----
            model.NewestUsers = await users.OrderByDescending(u => u.CreatedAt).Take(6)
                .Select(u => new AdminUserRow
                {
                    Id = u.Id, FullName = u.FullName, Email = u.Email,
                    Active = u.Active, EmailVerified = u.EmailVerified, CreatedAt = u.CreatedAt
                }).ToListAsync();

            // ---- Hoạt động gần đây của quản trị viên (nhật ký hệ thống, chỉ lấy tài khoản Admin) ----
            model.RecentAdminActivity = await (
                from l in _context.SystemLogs.AsNoTracking()
                join u in _context.Users.AsNoTracking() on l.UserId equals (int?)u.Id
                where u.Role == UserRole.Admin
                orderby l.CreatedAt descending
                select new AdminActivityRow
                {
                    AdminName = u.FullName, Action = l.Action, Details = l.Details, CreatedAt = l.CreatedAt
                }).Take(8).ToListAsync();
            foreach (var a in model.RecentAdminActivity)
            {
                a.Action = AdminActionText.Label(a.Action);
                a.Details = AdminActionText.CleanDetails(a.Details);
            }

            // ---- Góp ý & báo lỗi ----
            // Hiện dự án CHƯA có bảng Feedback / BugReport nên các cờ Available giữ false:
            // View sẽ hiện "—" và trạng thái "chưa có dữ liệu", không hiển thị số giả.
            // Khi đã thêm entity, điền các trường dưới đây bằng truy vấn thật, ví dụ:
            //   model.FeedbackAvailable = true;
            //   model.PendingFeedback   = await _context.Feedbacks.CountAsync(f => f.Status == "new");
            //   model.NewFeedback       = ... (6 góp ý mới nhất)
            //   model.FeedbackByTime / BugReportsByTime / TopBugTypes / PendingBugs = ...
            model.FeedbackAvailable = false;
            model.BugReportsAvailable = false;

            return View(model);
        }
    }
}
