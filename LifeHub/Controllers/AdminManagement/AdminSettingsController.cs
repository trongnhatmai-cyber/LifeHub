using System.Globalization;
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
    /// Cài đặt hệ thống (System Settings). Chỉ Admin.
    /// Mỗi nhóm cấu hình có form và action riêng. Quy trình lưu:
    ///   1. Kiểm tra dữ liệu ở server, so với giá trị hiện tại để lập danh sách thay đổi.
    ///   2. Không có thay đổi thì báo và dừng.
    ///   3. Có thay đổi quan trọng (mở/tạm dừng đăng ký, đổi chính sách mật khẩu, bật/tắt bảo trì) thì hiện trang xác nhận;
    ///      chỉ lưu khi gửi lại với confirmed=true (kiểm tra ở server, không dựa vào JavaScript).
    ///   4. Lưu cấu hình và dòng Nhật ký hoạt động (settings_change) trong cùng một SaveChanges, rồi xóa cache.
    /// </summary>
    [Authorize(Policy = "AdminOnly")]
    [RequireAdminPermission(AdminPermissions.Settings)]
    [Route("Admin/Settings")]
    public class AdminSettingsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly SystemSettingsService _settings;
        private readonly ActivityLogger _activity;

        public AdminSettingsController(ApplicationDbContext context, SystemSettingsService settings, ActivityLogger activity)
        {
            _context = context; _settings = settings; _activity = activity;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            var s = await _settings.GetEntityAsync();
            string? by = null;
            if (s.UpdatedByUserId.HasValue)
            {
                var uid = s.UpdatedByUserId.Value;
                by = await _context.Users.AsNoTracking().Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync();
            }
            return View(new AdminSettingsViewModel { S = s, AppVersion = SystemSettingsService.AppVersion, UpdatedByName = by });
        }

        // ------------------------------------------------------------ Thông tin hệ thống
        [HttpPost("info"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Info(InfoInput input, bool confirmed = false)
        {
            var name = (input.AppName ?? "").Trim();
            var desc = (input.Description ?? "").Trim();
            if (name.Length is < 1 or > 60) return Fail("info", "Tên ứng dụng cần từ 1 đến 60 ký tự.");
            if (desc.Length > 300) return Fail("info", "Mô tả hệ thống tối đa 300 ký tự.");

            var s = await _settings.GetEntityAsync();
            var ch = new List<SettingChange>();
            if (name != s.AppName) ch.Add(new("Tên ứng dụng", T(s.AppName), T(name)));
            if (desc != s.Description) ch.Add(new("Mô tả hệ thống", T(s.Description), T(desc)));

            return await Commit("info", "Thông tin hệ thống", nameof(Info),
                Fields(("AppName", name), ("Description", desc)), ch, important: false, confirmed, s,
                () => { s.AppName = name; s.Description = desc; });
        }

        // ------------------------------------------------------------ Đăng ký và tài khoản
        [HttpPost("registration"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Registration(RegistrationInput input, bool confirmed = false)
        {
            if (input.MinPasswordLength < SystemSettingsDefaults.MinPasswordFloor || input.MinPasswordLength > SystemSettingsDefaults.MinPasswordCeiling)
                return Fail("registration", $"Độ dài mật khẩu tối thiểu phải từ {SystemSettingsDefaults.MinPasswordFloor} đến {SystemSettingsDefaults.MinPasswordCeiling} ký tự.");

            var s = await _settings.GetEntityAsync();
            var ch = new List<SettingChange>();
            var warn = new List<string>();
            if (input.RegistrationOpen != s.RegistrationOpen)
            {
                ch.Add(new("Đăng ký tài khoản mới", B(s.RegistrationOpen, "Đang mở", "Tạm dừng"), B(input.RegistrationOpen, "Đang mở", "Tạm dừng")));
                if (!input.RegistrationOpen) warn.Add("Người mới sẽ không đăng ký được. Tài khoản hiện có không bị ảnh hưởng.");
            }
            if (input.MinPasswordLength != s.MinPasswordLength)
            {
                ch.Add(new("Độ dài mật khẩu tối thiểu", $"{s.MinPasswordLength} ký tự", $"{input.MinPasswordLength} ký tự"));
                if (input.MinPasswordLength > s.MinPasswordLength)
                    warn.Add("Chỉ áp dụng khi đăng ký hoặc đổi mật khẩu từ nay; mật khẩu hiện có vẫn đăng nhập bình thường.");
            }

            return await Commit("registration", "Đăng ký và tài khoản", nameof(Registration),
                Fields(("RegistrationOpen", Bool(input.RegistrationOpen)), ("MinPasswordLength", input.MinPasswordLength.ToString(CultureInfo.InvariantCulture))),
                ch, important: true, confirmed, s,
                () => { s.RegistrationOpen = input.RegistrationOpen; s.MinPasswordLength = input.MinPasswordLength; }, warn.ToArray());
        }

        // ------------------------------------------------------------ Thông báo
        [HttpPost("notifications"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Notifications(NotificationsInput input, bool confirmed = false)
        {
            var text = (input.AnnouncementText ?? "").Trim();
            if (text.Length > 300) return Fail("notifications", "Thông báo chung tối đa 300 ký tự.");

            var s = await _settings.GetEntityAsync();
            var ch = new List<SettingChange>();
            if (input.SystemNotificationsEnabled != s.SystemNotificationsEnabled)
                ch.Add(new("Thông báo hệ thống", B(s.SystemNotificationsEnabled, "Bật", "Tắt"), B(input.SystemNotificationsEnabled, "Bật", "Tắt")));
            if (text != (s.AnnouncementText ?? ""))
                ch.Add(new("Thông báo chung", T(s.AnnouncementText), T(text)));
            if (input.MaintenanceNoticeEnabled != s.MaintenanceNoticeEnabled)
                ch.Add(new("Báo trước lịch bảo trì", B(s.MaintenanceNoticeEnabled, "Bật", "Tắt"), B(input.MaintenanceNoticeEnabled, "Bật", "Tắt")));

            return await Commit("notifications", "Thông báo", nameof(Notifications),
                Fields(("SystemNotificationsEnabled", Bool(input.SystemNotificationsEnabled)), ("AnnouncementText", text),
                       ("MaintenanceNoticeEnabled", Bool(input.MaintenanceNoticeEnabled))),
                ch, important: false, confirmed, s,
                () =>
                {
                    s.SystemNotificationsEnabled = input.SystemNotificationsEnabled;
                    s.AnnouncementText = text.Length == 0 ? null : text;
                    s.MaintenanceNoticeEnabled = input.MaintenanceNoticeEnabled;
                });
        }

        // ------------------------------------------------------------ Bảo trì
        [HttpPost("maintenance"), ValidateAntiForgeryToken]
        public async Task<IActionResult> Maintenance(MaintenanceInput input, bool confirmed = false)
        {
            var msg = (input.MaintenanceMessage ?? "").Trim();
            if (msg.Length > 500) return Fail("maintenance", "Nội dung thông báo bảo trì tối đa 500 ký tự.");
            var start = ToMinute(input.MaintenanceStartAt);
            var end = ToMinute(input.MaintenanceEndAt);
            if (start.HasValue && end.HasValue && end <= start)
                return Fail("maintenance", "Thời gian kết thúc dự kiến phải sau thời gian bắt đầu.");
            var now = DateTime.Now;
            if (input.MaintenanceMode && end.HasValue && end.Value <= now)
                return Fail("maintenance", "Khi bật bảo trì ngay, thời gian kết thúc dự kiến phải lớn hơn hiện tại.");

            var s = await _settings.GetEntityAsync();
            var wasActive = SystemSettingsSnapshot.From(s).IsMaintenanceActive(now);
            var willBeActive = new SystemSettingsSnapshot(
                s.AppName, s.Description, s.RegistrationOpen, s.MinPasswordLength,
                s.SystemNotificationsEnabled, s.AnnouncementText, s.MaintenanceNoticeEnabled,
                input.MaintenanceMode, msg.Length == 0 ? null : msg, start, end).IsMaintenanceActive(now);

            var ch = new List<SettingChange>();
            var warn = new List<string>();
            bool important = false;
            if (input.MaintenanceMode != s.MaintenanceMode)
            {
                important = true;
                ch.Add(new("Bật bảo trì thủ công", B(s.MaintenanceMode, "Bật", "Tắt"), B(input.MaintenanceMode, "Bật", "Tắt")));
            }
            if (msg != (s.MaintenanceMessage ?? "")) ch.Add(new("Nội dung thông báo bảo trì", T(s.MaintenanceMessage), T(msg)));
            if (start != ToMinute(s.MaintenanceStartAt)) ch.Add(new("Thời gian bắt đầu", Dt(s.MaintenanceStartAt), Dt(start)));
            if (end != ToMinute(s.MaintenanceEndAt)) ch.Add(new("Thời gian kết thúc", Dt(s.MaintenanceEndAt), Dt(end)));
            if (willBeActive != wasActive)
            {
                important = true;
                warn.Add(willBeActive
                    ? "Ngay khi lưu, mọi người dùng không phải quản trị viên sẽ bị chuyển tới trang bảo trì. Quản trị viên vẫn đăng nhập và dùng bình thường."
                    : "Người dùng sẽ truy cập lại hệ thống bình thường.");
            }

            return await Commit("maintenance", "Bảo trì", nameof(Maintenance),
                Fields(("MaintenanceMode", Bool(input.MaintenanceMode)), ("MaintenanceMessage", msg),
                       ("MaintenanceStartAt", start?.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture) ?? ""),
                       ("MaintenanceEndAt", end?.ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture) ?? "")),
                ch, important, confirmed, s,
                () =>
                {
                    s.MaintenanceMode = input.MaintenanceMode;
                    s.MaintenanceMessage = msg.Length == 0 ? null : msg;
                    s.MaintenanceStartAt = start;
                    s.MaintenanceEndAt = end;
                }, warn.ToArray());
        }

        // ================================================================ helpers
        private async Task<IActionResult> Commit(string anchor, string groupLabel, string action,
            Dictionary<string, string> fields, List<SettingChange> changes, bool important, bool confirmed,
            SystemSetting s, Action apply, params string[] warnings)
        {
            if (changes.Count == 0) return Done(anchor, "Không có thay đổi nào để lưu.");

            if (important && !confirmed)
            {
                return View("Confirm", new AdminSettingsConfirmViewModel
                {
                    GroupLabel = groupLabel, Action = action, Anchor = anchor,
                    Fields = fields, Changes = changes, Warnings = warnings.ToList()
                });
            }

            var me = User.GetUserId();
            apply();
            s.UpdatedAt = DateTime.Now;
            s.UpdatedByUserId = me;

            // Nhật ký quản trị lưu cùng một SaveChanges với cấu hình: cùng thành công hoặc cùng thất bại
            _activity.Add(HttpContext, me, ActivityActions.SettingsChange, groupLabel,
                string.Join("; ", changes.Select(c => $"{c.Label}: {c.Old} → {c.New}")));
            await _context.SaveChangesAsync();
            _settings.Invalidate();

            return Done(anchor, $"Đã lưu cấu hình “{groupLabel}”.");
        }

        private IActionResult Done(string anchor, string message)
        {
            TempData["SuccessMessage"] = message;
            return RedirectToAction(nameof(Index), controllerName: null, routeValues: null, fragment: anchor);
        }

        private IActionResult Fail(string anchor, string message)
        {
            TempData["ErrorMessage"] = message;
            return RedirectToAction(nameof(Index), controllerName: null, routeValues: null, fragment: anchor);
        }

        private static Dictionary<string, string> Fields(params (string Name, string Value)[] f)
            => f.ToDictionary(x => x.Name, x => x.Value);

        private static string Bool(bool v) => v ? "true" : "false";
        private static string B(bool v, string on, string off) => v ? on : off;

        /// <summary>Giá trị chữ để hiển thị/ghi nhật ký: rỗng thì "(trống)", dài thì cắt.</summary>
        private static string T(string? v)
        {
            v = v?.Trim();
            if (string.IsNullOrEmpty(v)) return "(trống)";
            return v.Length <= 80 ? v : v[..80] + "…";
        }

        private static string Dt(DateTime? d) => d.HasValue ? d.Value.ToString("HH:mm dd/MM/yyyy", CultureInfo.InvariantCulture) : "(chưa đặt)";

        private static DateTime? ToMinute(DateTime? d)
            => d.HasValue ? new DateTime(d.Value.Year, d.Value.Month, d.Value.Day, d.Value.Hour, d.Value.Minute, 0) : null;
    }
}
