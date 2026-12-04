using System.Text;
using LifeHub.BusinessLogicLayer.SystemManagement;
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
    /// Nhật ký hệ thống (System Logs): sự kiện kỹ thuật và lỗi vận hành (bảng app_logs).
    /// Khác "Nhật ký hoạt động" (thao tác quản trị, bảng system_logs). Chỉ Admin, chỉ đọc.
    /// Mọi văn bản hiển thị / xuất đều đi qua LogSanitizer: không lộ mật khẩu, token, xác thực, email, số điện thoại.
    /// </summary>
    [Authorize(Policy = "AdminOnly")]
    [RequireAdminPermission(AdminPermissions.Logs)]
    [Route("Admin/Logs")]
    public class AdminLogsController : Controller
    {
        private const int PageSize = 25;
        private const int ExportMax = 5000;

        private readonly ApplicationDbContext _context;
        private readonly ActivityLogger _activity;
        private readonly IConfiguration _config;

        public AdminLogsController(ApplicationDbContext context, ActivityLogger activity, IConfiguration config)
        {
            _context = context; _activity = activity; _config = config;
        }

        // GET: /Admin/Logs?level=error&module=Study&q=...&from=2026-12-01&to=2026-12-31&page=2
        [HttpGet("")]
        public async Task<IActionResult> Index(string? q, string? level, string? module,
                                               [FromQuery(Name = "from")] DateTime? fromDate,
                                               [FromQuery(Name = "to")] DateTime? toDate, int page = 1)
        {
            var m = new AdminLogListViewModel
            {
                Q = Clean(q),
                Level = LevelKey(ParseLevel(level)),
                Module = string.IsNullOrWhiteSpace(module) ? "all" : module.Trim(),
                From = fromDate?.Date,
                To = toDate?.Date,
                PageSize = PageSize,
                RetentionDays = Math.Clamp(_config.GetValue("Logging:Database:RetentionDays", 30), 7, 365)
            };
            if (m.From.HasValue && m.To.HasValue && m.From > m.To) (m.From, m.To) = (m.To, m.From);

            var all = _context.AppLogs.AsNoTracking();

            // Số lượng theo mức độ
            var counts = await all.GroupBy(l => l.Level).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
            int C(AppLogLevel l) => counts.FirstOrDefault(x => x.Key == l)?.N ?? 0;
            m.CountInformation = C(AppLogLevel.Information);
            m.CountWarning = C(AppLogLevel.Warning);
            m.CountError = C(AppLogLevel.Error);
            m.CountCritical = C(AppLogLevel.Critical);
            m.CountAll = counts.Sum(x => x.N);

            // Thống kê 24 giờ qua
            var since = DateTime.Now.AddHours(-24);
            var recent = await all.Where(l => l.CreatedAt >= since && l.Level != AppLogLevel.Information)
                                  .GroupBy(l => l.Level).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
            int R(AppLogLevel l) => recent.FirstOrDefault(x => x.Key == l)?.N ?? 0;
            m.Critical24h = R(AppLogLevel.Critical);
            m.Error24h = R(AppLogLevel.Error);
            m.Warning24h = R(AppLogLevel.Warning);

            m.Modules = await all.Select(l => l.Module).Distinct().OrderBy(x => x).ToListAsync();
            if (m.Module != "all" && !m.Modules.Contains(m.Module)) m.Module = "all";

            var query = Apply(all, m.Q, ParseLevel(m.Level), m.Module, m.From, m.To);
            m.TotalItems = await query.CountAsync();
            m.Page = Math.Clamp(page, 1, m.TotalPages);

            m.Rows = await query.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
                .Skip((m.Page - 1) * PageSize).Take(PageSize)
                .Select(l => new AdminLogRow
                {
                    Id = l.Id, CreatedAt = l.CreatedAt, Level = l.Level, Module = l.Module, Source = l.Source,
                    Message = l.Message, CorrelationId = l.CorrelationId, RequestPath = l.RequestPath
                }).ToListAsync();
            foreach (var r in m.Rows) Sanitize(r);

            return View(m);
        }

        // GET: /Admin/Logs/123
        [HttpGet("{id:long}")]
        public async Task<IActionResult> Details(long id)
        {
            var l = await _context.AppLogs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (l == null) return NotFound();

            var m = new AdminLogDetailViewModel
            {
                Id = l.Id, CreatedAt = l.CreatedAt, Level = l.Level, Module = l.Module, Source = l.Source,
                Message = LogSanitizer.Clean(l.Message, 1000), CorrelationId = l.CorrelationId,
                RequestPath = LogSanitizer.Clean(l.RequestPath, 300),
                Details = string.IsNullOrWhiteSpace(l.Details) ? null : LogSanitizer.Clean(l.Details, 6000)
            };

            if (!string.IsNullOrEmpty(l.CorrelationId))
            {
                var cid = l.CorrelationId;
                m.Related = await _context.AppLogs.AsNoTracking()
                    .Where(x => x.CorrelationId == cid && x.Id != id)
                    .OrderBy(x => x.CreatedAt).ThenBy(x => x.Id).Take(20)
                    .Select(x => new AdminLogRow
                    {
                        Id = x.Id, CreatedAt = x.CreatedAt, Level = x.Level, Module = x.Module, Source = x.Source,
                        Message = x.Message, CorrelationId = x.CorrelationId, RequestPath = x.RequestPath
                    }).ToListAsync();
                foreach (var r in m.Related) Sanitize(r);
            }
            return View(m);
        }

        // GET: /Admin/Logs/Export?...  (CSV, tối đa 5000 dòng theo bộ lọc hiện tại; việc xuất được ghi vào Nhật ký hoạt động)
        [HttpGet("Export")]
        public async Task<IActionResult> Export(string? q, string? level, string? module,
                                                [FromQuery(Name = "from")] DateTime? fromDate,
                                                [FromQuery(Name = "to")] DateTime? toDate)
        {
            var from = fromDate?.Date; var to = toDate?.Date;
            if (from.HasValue && to.HasValue && from > to) (from, to) = (to, from);
            var mod = string.IsNullOrWhiteSpace(module) ? "all" : module.Trim();

            var rows = await Apply(_context.AppLogs.AsNoTracking(), Clean(q), ParseLevel(level), mod, from, to)
                .OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id)
                .Take(ExportMax).ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Thời gian,Mức độ,Module,Nguồn,Nội dung,Mã tương quan,Đường dẫn,Chi tiết kỹ thuật");
            foreach (var l in rows)
            {
                sb.Append(Csv(l.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"))).Append(',')
                  .Append(Csv(AppLogLabels.Label(l.Level))).Append(',')
                  .Append(Csv(l.Module)).Append(',')
                  .Append(Csv(l.Source)).Append(',')
                  .Append(Csv(LogSanitizer.Clean(l.Message, 1000))).Append(',')
                  .Append(Csv(l.CorrelationId)).Append(',')
                  .Append(Csv(LogSanitizer.Clean(l.RequestPath, 300))).Append(',')
                  .Append(Csv(LogSanitizer.Clean(l.Details, 6000))).AppendLine();
            }

            await _activity.LogAsync(HttpContext, User.GetUserId(), ActivityActions.LogsExport, null,
                $"Xuất {rows.Count} dòng nhật ký hệ thống (CSV).");

            var utf8Bom = new UTF8Encoding(true);
            var bytes = utf8Bom.GetPreamble().Concat(utf8Bom.GetBytes(sb.ToString())).ToArray();
            return File(bytes, "text/csv; charset=utf-8", $"system-logs-{DateTime.Now:yyyyMMdd-HHmm}.csv");
        }

        // ================================================================ helpers
        private static IQueryable<AppLog> Apply(IQueryable<AppLog> query, string? text, AppLogLevel? level,
                                                string module, DateTime? from, DateTime? to)
        {
            if (level.HasValue) { var lv = level.Value; query = query.Where(l => l.Level == lv); }
            if (module != "all") query = query.Where(l => l.Module == module);
            if (from.HasValue) { var d = from.Value; query = query.Where(l => l.CreatedAt >= d); }
            if (to.HasValue) { var d = to.Value.AddDays(1); query = query.Where(l => l.CreatedAt < d); }
            if (!string.IsNullOrWhiteSpace(text))
            {
                var key = text;
                query = query.Where(l => l.Message.Contains(key) || l.Source.Contains(key) || l.Module.Contains(key)
                                         || (l.CorrelationId != null && l.CorrelationId.Contains(key))
                                         || (l.RequestPath != null && l.RequestPath.Contains(key)));
            }
            return query;
        }

        private static AppLogLevel? ParseLevel(string? v) => v?.Trim().ToLowerInvariant() switch
        {
            "information" => AppLogLevel.Information,
            "warning" => AppLogLevel.Warning,
            "error" => AppLogLevel.Error,
            "critical" => AppLogLevel.Critical,
            _ => null
        };

        private static string LevelKey(AppLogLevel? l) => l.HasValue ? AppLogLabels.Key(l.Value) : "all";

        private static string? Clean(string? q)
        {
            q = q?.Trim();
            if (string.IsNullOrEmpty(q)) return null;
            return q.Length > 100 ? q[..100] : q;
        }

        /// <summary>Làm sạch lần nữa lúc đọc (phòng dòng log do nguồn khác ghi vào).</summary>
        private static void Sanitize(AdminLogRow r)
        {
            r.Message = LogSanitizer.Clean(r.Message, 1000);
            r.RequestPath = r.RequestPath == null ? null : LogSanitizer.Clean(r.RequestPath, 300);
        }

        /// <summary>Ô CSV: bọc nháy kép và chặn công thức (=, +, -, @) để Excel không thực thi nội dung log.</summary>
        private static string Csv(string? v)
        {
            v ??= "";
            if (v.Length > 0 && (v[0] is '=' or '+' or '-' or '@' or '\t' or '\r')) v = "'" + v;
            return "\"" + v.Replace("\"", "\"\"") + "\"";
        }
    }
}
