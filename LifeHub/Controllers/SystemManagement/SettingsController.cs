using System.Security.Claims;
using LifeHub.BusinessLogicLayer.Services;
using LifeHub.DataAccessLayer;
using LifeHub.Extensions;
using LifeHub.Models;
using LifeHub.Models.KnowledgeManagement;
using LifeHub.Models.SystemManagement;
using LifeHub.Models.ViewModels.SystemManagement;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.Controllers
{
    /// <summary>
    /// Cài đặt chung: Tổng quan, Tài khoản, Giao diện, Thông báo, Bảo mật, Chia sẻ, Nhật ký, Thành tựu, Trợ giúp.
    /// Mọi truy vấn đều lọc theo người dùng đang đăng nhập; quyền được kiểm tra ở đây, không dựa vào việc ẩn nút trên View.
    /// </summary>
    [Authorize]
    public class SettingsController : Controller
    {
        private static readonly string[] Timezones =
        {
            "Asia/Ho_Chi_Minh", "Asia/Bangkok", "Asia/Singapore", "Asia/Tokyo", "Asia/Seoul",
            "Europe/London", "Europe/Paris", "America/New_York", "America/Los_Angeles", "Australia/Sydney"
        };

        public static readonly (string Key, string Label)[] SidebarModules =
        {
            ("Study", "Học tập"),
            ("Task", "Công việc"),
            ("Project", "Dự án"),
            ("Time", "Lịch và thời gian"),
            ("Finance", "Tài chính"),
            ("Goal", "Mục tiêu"),
            ("Habit", "Thói quen"),
            ("Lifestyle", "Sinh hoạt cá nhân"),
            ("AI", "Trợ lý AI"),
            ("Report", "Thống kê & báo cáo")
        };

        public static HashSet<string> ParseVisibleModules(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return SidebarModules.Select(m => m.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

            if (string.Equals(raw.Trim(), "NONE", StringComparison.OrdinalIgnoreCase))
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            var valid = SidebarModules.Select(m => m.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                      .Where(valid.Contains)
                      .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        private readonly ApplicationDbContext _context;
        private readonly LifeHub.BusinessLogicLayer.SystemManagement.SystemSettingsService _systemSettings;
        private readonly LifeHub.BusinessLogicLayer.SystemManagement.AchievementService _achievements;
        private readonly AuthService _authService;
        private readonly IEmailService _emailService;
        private readonly IWebHostEnvironment _env;
        private const string PendingEmailVerifyAtKey = "PendingEmailVerifyAt";
        private const string PendingEmailVerifyAttemptsKey = "PendingEmailVerifyAttempts";

        public SettingsController(
            ApplicationDbContext context,
            LifeHub.BusinessLogicLayer.SystemManagement.SystemSettingsService systemSettings,
            LifeHub.BusinessLogicLayer.SystemManagement.AchievementService achievements,
            AuthService authService,
            IEmailService emailService,
            IWebHostEnvironment env)
        {
            _context = context;
            _systemSettings = systemSettings;
            _achievements = achievements;
            _authService = authService;
            _emailService = emailService;
            _env = env;
        }

        // ---------------------------------------------------------------- helpers
        private void Page(string title)
        {
            ViewData["Title"] = title;
            // Giá trị này phải trùng với điều kiện active trong _Layout.cshtml
            ViewData["ActivePage"] = "Settings";
        }

        private async Task<UserSettings> GetSettingsAsync(int userId)
        {
            var s = await _context.UserSettings.FirstOrDefaultAsync(x => x.UserId == userId);
            if (s == null)
            {
                s = new UserSettings { UserId = userId };
                _context.UserSettings.Add(s);
                await _context.SaveChangesAsync();
            }
            return s;
        }

        private void Log(int userId, string action, string details)
        {
            _context.SystemLogs.Add(new SystemLog
            {
                UserId = userId,
                Action = action,
                Details = details,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                CreatedAt = DateTime.Now
            });
        }

        private IActionResult Back(string action, string? ok = null, string? error = null)
        {
            if (ok != null) TempData["SuccessMessage"] = ok;
            if (error != null) TempData["ErrorMessage"] = error;
            return RedirectToAction(action);
        }

        // ---------------------------------------------------------------- 1. Tổng quan
        [HttpGet]
        public IActionResult Index()
        {
            Page("Cài đặt");
            return View();
        }

        // ---------------------------------------------------------------- 2. Tài khoản cá nhân
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            Page("Tài khoản cá nhân");
            return View(await BuildProfileAsync());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(UpdateProfileInput input)
        {
            if (!ModelState.IsValid) return Back(nameof(Profile), error: "Thông tin chưa hợp lệ. Họ tên không được trống và số điện thoại phải đúng định dạng.");

            var userId = User.GetUserId();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Back(nameof(Profile), error: "Không tìm thấy tài khoản.");

            user.FullName = input.FullName.Trim();
            user.PhoneNumber = string.IsNullOrWhiteSpace(input.PhoneNumber) ? null : input.PhoneNumber.Trim();
            user.UpdatedAt = DateTime.Now;
            Log(userId, "update", "Cập nhật hồ sơ cá nhân");
            await _context.SaveChangesAsync();

            // Cookie đang giữ tên cũ: cấp lại để Topbar hiển thị tên mới ngay.
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new(ClaimTypes.Name, user.FullName),
                new(ClaimTypes.Email, user.Email),
                new(ClaimTypes.Role, user.Role.ToString())
            };
            var scheme = CookieAuthenticationDefaults.AuthenticationScheme;
            var current = await HttpContext.AuthenticateAsync(scheme);
            await HttpContext.SignInAsync(scheme, new ClaimsPrincipal(new ClaimsIdentity(claims, scheme)), current.Properties);

            return Back(nameof(Profile), ok: "Đã lưu thông tin cá nhân.");
        }

        // Tải ảnh đại diện từ thư mục máy cá nhân (JPG/PNG/WebP <= 2MB)
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadAvatar(IFormFile? avatarFile)
        {
            var check = await LifeHub.BusinessLogicLayer.SystemManagement.PublicProfileHelper.ValidateAvatarFileAsync(avatarFile);
            if (!check.Ok || check.NormalizedExt == null)
                return Back(nameof(Profile), error: check.Error);

            var userId = User.GetUserId();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Back(nameof(Profile), error: "Không tìm thấy tài khoản.");

            var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _env.WebRootPath;
            var avatarDir = Path.Combine(webRoot, "uploads", "avatars");
            Directory.CreateDirectory(avatarDir);

            var fileName = $"u_{userId}_{Guid.NewGuid():N}{check.NormalizedExt}";
            var fullPath = Path.Combine(avatarDir, fileName);

            await using (var fs = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await avatarFile!.CopyToAsync(fs);
            }

            DeleteOldLocalAvatar(webRoot, user.AvatarUrl);
            user.AvatarUrl = $"/uploads/avatars/{fileName}";
            user.UpdatedAt = DateTime.Now;
            Log(userId, "update", "Cập nhật ảnh đại diện cá nhân");
            await _context.SaveChangesAsync();

            return Back(nameof(Profile), ok: "Đã cập nhật ảnh đại diện mới.");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveAvatar()
        {
            var userId = User.GetUserId();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Back(nameof(Profile), error: "Không tìm thấy tài khoản.");

            var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
                : _env.WebRootPath;
            DeleteOldLocalAvatar(webRoot, user.AvatarUrl);

            user.AvatarUrl = null;
            user.UpdatedAt = DateTime.Now;
            Log(userId, "update", "Xóa ảnh đại diện về mặc định");
            await _context.SaveChangesAsync();

            return Back(nameof(Profile), ok: "Đã gỡ ảnh đại diện.");
        }

        // Lưu Bio và quyền bật/tắt thông tin hiển thị cho đồng đội (Cấp bậc, Thành tựu, Email...)
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePublicProfile(UpdatePublicProfileInput input)
        {
            if (!ModelState.IsValid)
                return Back(nameof(Profile), error: "Nội dung giới thiệu bản thân tối đa 280 ký tự.");

            var userId = User.GetUserId();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Back(nameof(Profile), error: "Không tìm thấy tài khoản.");

            var settings = await GetSettingsAsync(userId);
            user.Bio = string.IsNullOrWhiteSpace(input.Bio) ? null : input.Bio.Trim();
            user.UpdatedAt = DateTime.Now;
            settings.PublicProfileOptions = LifeHub.BusinessLogicLayer.SystemManagement.PublicProfileHelper.SerializePrivacy(
                input.EnablePublicProfile,
                input.ShowBio,
                input.ShowLevel,
                input.ShowAchievements,
                input.ShowEmail);

            Log(userId, "update", "Cập nhật quyền hiển thị hồ sơ cộng tác");
            await _context.SaveChangesAsync();

            return Back(nameof(Profile), ok: "Đã lưu cài đặt hồ sơ cộng tác.");
        }

        private static void DeleteOldLocalAvatar(string webRoot, string? avatarUrl)
        {
            if (string.IsNullOrWhiteSpace(avatarUrl) || !avatarUrl.StartsWith("/uploads/avatars/", StringComparison.OrdinalIgnoreCase))
                return;

            var rel = avatarUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            var full = Path.GetFullPath(Path.Combine(webRoot, rel));
            var allowedRoot = Path.GetFullPath(Path.Combine(webRoot, "uploads", "avatars"));
            if (full.StartsWith(allowedRoot, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(full))
            {
                try { System.IO.File.Delete(full); } catch (IOException) { }
            }
        }

        private async Task<ProfileViewModel> BuildProfileAsync()
        {
            var userId = User.GetUserId();
            var user = await _context.Users.AsNoTracking().FirstAsync(u => u.Id == userId);
            var settings = await GetSettingsAsync(userId);
            var privacy = LifeHub.BusinessLogicLayer.SystemManagement.PublicProfileHelper.ParsePrivacy(settings.PublicProfileOptions);
            var tokens = await _context.UserTokens.AsNoTracking()
                .Where(t => t.UserId == userId).OrderByDescending(t => t.CreatedAt).Take(10)
                .Select(t => new SecurityTokenItem { TokenType = t.TokenType, CreatedAt = t.CreatedAt, ExpiresAt = t.ExpiresAt, UsedAt = t.UsedAt })
                .ToListAsync();

            var pendingTicksRaw = HttpContext.Session.GetString(PendingEmailVerifyAtKey);
            var hasPending = long.TryParse(pendingTicksRaw, out var sentTicks);
            var cooldown = 0;
            if (hasPending)
            {
                var elapsed = (int)(DateTime.UtcNow - new DateTime(sentTicks, DateTimeKind.Utc)).TotalSeconds;
                cooldown = Math.Max(0, 60 - elapsed);
            }

            return new ProfileViewModel
            {
                UserId = user.Id,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                AvatarUrl = user.AvatarUrl,
                Bio = user.Bio,
                EnablePublicProfile = privacy.Enabled,
                ShowBio = privacy.ShowBio,
                ShowLevel = privacy.ShowLevel,
                ShowAchievements = privacy.ShowAchievements,
                ShowEmail = privacy.ShowEmail,
                EmailVerified = user.EmailVerified,
                GoogleLinked = !string.IsNullOrWhiteSpace(user.GoogleSubject),
                RoleLabel = user.Role == UserRole.Admin ? "Quản trị viên" : "Người dùng",
                CreatedAt = user.CreatedAt,
                LastLoginAt = user.LastLoginAt,
                EmailSmtpConfigured = _emailService.IsSmtpConfigured,
                HasPendingEmailVerify = hasPending && !user.EmailVerified,
                VerifyCooldownSecondsRemaining = cooldown,
                SecurityTokens = tokens
            };
        }

        // ---------------------------------------------------------------- 3. Giao diện
        [HttpGet]
        public async Task<IActionResult> Appearance()
        {
            Page("Giao diện");
            var s = await GetSettingsAsync(User.GetUserId());
            var enabled = ParseVisibleModules(s.VisibleModules);
            ViewBag.Timezones = Timezones;
            return View(new SettingsViewModel
            {
                ThemeMode = s.ThemeMode == "dark" ? "dark" : "light",
                Language = s.Language,
                Timezone = s.Timezone ?? "Asia/Ho_Chi_Minh",
                Modules = SidebarModules.Select(m => new SettingToggle
                {
                    Key = m.Key,
                    Label = m.Label,
                    Enabled = enabled.Contains(m.Key)
                }).ToList()
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateAppearance(UpdateAppearanceInput input)
        {
            if (!ModelState.IsValid || input.ThemeMode is not ("light" or "dark") || input.Language != "vi" || !Timezones.Contains(input.Timezone))
                return Back(nameof(Appearance), error: "Lựa chọn giao diện không hợp lệ.");

            var userId = User.GetUserId();
            var s = await GetSettingsAsync(userId);
            s.ThemeMode = input.ThemeMode;
            s.Language = input.Language;
            s.Timezone = input.Timezone;

            var validKeys = SidebarModules.Select(m => m.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var selected = (input.VisibleModules ?? new List<string>())
                .Where(validKeys.Contains)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            s.VisibleModules = selected.Count == 0 ? "NONE" : string.Join(",", selected);

            Log(userId, "update", "Thay đổi cài đặt giao diện");
            await _context.SaveChangesAsync();
            return Back(nameof(Appearance), ok: "Đã lưu cài đặt giao diện.");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SetTheme([FromForm] string themeMode)
        {
            if (themeMode is not ("light" or "dark"))
                return BadRequest();

            var userId = User.GetUserId();
            var s = await GetSettingsAsync(userId);
            if (s.ThemeMode != themeMode)
            {
                s.ThemeMode = themeMode;
                await _context.SaveChangesAsync();
            }
            return Ok(new { themeMode = s.ThemeMode });
        }

        // ---------------------------------------------------------------- 4. Thông báo
        [HttpGet]
        public async Task<IActionResult> Notifications()
        {
            Page("Cài đặt thông báo");
            var userId = User.GetUserId();
            var s = await GetSettingsAsync(userId);
            var userEmail = await _context.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => u.Email)
                .FirstOrDefaultAsync() ?? string.Empty;
            ViewBag.Unread = await _context.Notifications.AsNoTracking().CountAsync(n => n.UserId == userId && !n.IsRead);
            ViewBag.PendingReminders = await _context.Reminders.AsNoTracking().CountAsync(r => r.UserId == userId && !r.IsSent);
            return View(new SettingsViewModel
            {
                NotifyEmail = s.NotifyEmail,
                NotifyPush = s.NotifyPush,
                UserEmail = userEmail,
                EmailSmtpConfigured = _emailService.IsSmtpConfigured
            });
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateNotifications(UpdateNotificationSettingsInput input)
        {
            var userId = User.GetUserId();
            var s = await GetSettingsAsync(userId);
            s.NotifyEmail = input.NotifyEmail;
            s.NotifyPush = input.NotifyPush;
            Log(userId, "update", "Thay đổi cài đặt thông báo");
            await _context.SaveChangesAsync();
            return Back(nameof(Notifications), ok: "Đã lưu cài đặt thông báo.");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SendTestNotificationEmail()
        {
            var userId = User.GetUserId();
            var user = await _context.Users.AsNoTracking()
                .Where(u => u.Id == userId && u.Active)
                .Select(u => new { u.Email, u.FullName })
                .FirstOrDefaultAsync();
            if (user == null || string.IsNullOrWhiteSpace(user.Email))
                return Back(nameof(Notifications), error: "Không tìm thấy địa chỉ email của tài khoản.");

            var unread = await _context.Notifications.AsNoTracking()
                .Where(n => n.UserId == userId && !n.IsRead)
                .OrderByDescending(n => n.CreatedAt)
                .Take(5)
                .Select(n => new EmailNotificationDigestItem("Thông báo LifeHub", n.Title, n.Message, n.LinkUrl))
                .ToListAsync();

            var res = unread.Count > 0
                ? await _emailService.SendReminderDigestEmailAsync(user.Email, user.FullName, unread)
                : await _emailService.SendNotificationEmailAsync(
                    user.Email,
                    user.FullName,
                    "Kiểm tra thông báo qua Email từ LifeHub",
                    "Kênh nhận thông báo qua Email của bạn đang hoạt động bình thường. Các nhắc nhở hạn công việc, mục tiêu, bài tập và cảnh báo ngân sách sẽ được gửi tới địa chỉ này.",
                    "/Notification",
                    "Kiểm tra thông báo");

            if (!res.Success)
                return Back(nameof(Notifications), error: res.ErrorMessage ?? "Không thể gửi email thông báo.");

            Log(userId, "update", $"Gửi email kiểm tra thông báo tới {user.Email}");
            await _context.SaveChangesAsync();

            var msg = res.UsedDevOutbox
                ? $"Đã tạo email thử nghiệm cho {user.Email} (chế độ Development Outbox tại {res.OutboxPath})."
                : $"Đã gửi email thông báo tới {user.Email}. Hãy kiểm tra hộp thư (kể cả Spam).";
            return Back(nameof(Notifications), ok: msg);
        }

        // ---------------------------------------------------------------- 5. Bảo mật
        [HttpGet]
        public async Task<IActionResult> Security()
        {
            Page("Bảo mật");
            return View(await BuildProfileAsync());
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordInput input)
        {
            if (!ModelState.IsValid) return Back(nameof(Security), error: "Mật khẩu mới phải có ít nhất 8 ký tự và nhập lại phải trùng khớp.");

            var policy = await _systemSettings.GetAsync();
            if (input.NewPassword.Length < policy.MinPasswordLength)
                return Back(nameof(Security), error: $"Mật khẩu mới phải có ít nhất {policy.MinPasswordLength} ký tự.");

            var userId = User.GetUserId();
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
            if (user == null) return Back(nameof(Security), error: "Không tìm thấy tài khoản.");

            var hasher = new PasswordHasher<User>();
            var check = hasher.VerifyHashedPassword(user, user.PasswordHash, input.CurrentPassword);
            if (check == PasswordVerificationResult.Failed) return Back(nameof(Security), error: "Mật khẩu hiện tại không đúng.");

            user.PasswordHash = hasher.HashPassword(user, input.NewPassword);
            user.UpdatedAt = DateTime.Now;
            Log(userId, "security", "Đổi mật khẩu");
            await _context.SaveChangesAsync();
            return Back(nameof(Security), ok: "Đã đổi mật khẩu.");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SendEmailVerifyOtp()
        {
            var userId = User.GetUserId();
            var user = await _context.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == userId && u.Active);
            if (user == null) return Back(nameof(Security), error: "Không tìm thấy tài khoản.");
            if (user.EmailVerified) return Back(nameof(Security), ok: "Email của bạn đã được xác thực trước đó.");

            var issue = await _authService.CreateEmailVerifyOtpAsync(userId, cooldownSeconds: 60, expireMinutes: 10);
            if (issue.CooldownRemainingSeconds > 0)
            {
                return Back(nameof(Security), error: $"Vui lòng chờ {issue.CooldownRemainingSeconds} giây trước khi gửi lại mã OTP.");
            }
            if (issue.OtpCode == null)
                return Back(nameof(Security), error: "Không thể tạo mã OTP xác thực email.");

            var res = await _emailService.SendOtpEmailAsync(user.Email, user.FullName, issue.OtpCode, "verify_email", 10);
            if (!res.Success)
            {
                if (issue.TokenId.HasValue)
                    await _authService.InvalidateUserTokenAsync(issue.TokenId.Value);
                return Back(nameof(Security), error: res.ErrorMessage ?? "Không thể gửi mã OTP tới email.");
            }

            HttpContext.Session.SetString(PendingEmailVerifyAtKey, DateTime.UtcNow.Ticks.ToString());
            HttpContext.Session.SetInt32(PendingEmailVerifyAttemptsKey, 0);

            if (res.UsedDevOutbox)
                TempData["DevOtpBanner"] = $"[Development] Chưa cấu hình Gmail SMTP — email OTP đã lưu tại {res.OutboxPath}. Mã OTP xác thực email: {issue.OtpCode}";

            return Back(nameof(Security), ok: $"Mã OTP 6 chữ số đã được gửi tới {user.Email}.");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyEmailOtp(string? otpCode)
        {
            var userId = User.GetUserId();
            var code = (otpCode ?? string.Empty).Trim();
            if (code.Length != 6 || !code.All(char.IsDigit))
                return Back(nameof(Security), error: "Vui lòng nhập đúng mã OTP gồm 6 chữ số.");

            var attempts = (HttpContext.Session.GetInt32(PendingEmailVerifyAttemptsKey) ?? 0) + 1;
            var res = await _authService.VerifyEmailOtpAsync(userId, code, invalidateOnFailure: attempts >= 5);
            if (!res.Succeeded)
            {
                HttpContext.Session.SetInt32(PendingEmailVerifyAttemptsKey, attempts);
                var msg = attempts >= 5
                    ? "Bạn đã nhập sai quá 5 lần. Vui lòng bấm gửi lại mã OTP mới."
                    : $"{res.ErrorMessage ?? "Mã OTP không chính xác."} Bạn còn {5 - attempts} lần thử.";
                return Back(nameof(Security), error: msg);
            }

            HttpContext.Session.Remove(PendingEmailVerifyAtKey);
            HttpContext.Session.Remove(PendingEmailVerifyAttemptsKey);
            Log(userId, "security", "Xác thực địa chỉ email qua mã OTP");
            await _context.SaveChangesAsync();
            return Back(nameof(Security), ok: "Xác thực địa chỉ email thành công!");
        }

        // ---------------------------------------------------------------- 6. Chia sẻ & phân quyền
        [HttpGet]
        public async Task<IActionResult> Sharing()
        {
            Page("Chia sẻ & phân quyền");
            var userId = User.GetUserId();

            var shares = await _context.SharedItems.AsNoTracking()
                .Where(x => x.OwnerId == userId || x.SharedWithUserId == userId)
                .OrderByDescending(x => x.CreatedAt).ToListAsync();

            var userIds = shares.Select(x => x.OwnerId).Concat(shares.Select(x => x.SharedWithUserId)).Distinct().ToList();
            var people = await _context.Users.AsNoTracking().Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.Email }).ToDictionaryAsync(u => u.Id);

            var noteIds = shares.Where(x => x.ItemType == "note").Select(x => x.ItemId).ToList();
            var docIds = shares.Where(x => x.ItemType == "document").Select(x => x.ItemId).ToList();
            var noteTitles = await _context.Notes.AsNoTracking().Where(n => noteIds.Contains(n.Id)).ToDictionaryAsync(n => n.Id, n => n.Title);
            var docTitles = await _context.Documents.AsNoTracking().Where(d => docIds.Contains(d.Id)).ToDictionaryAsync(d => d.Id, d => d.FileName);

            SharedItemRow Row(SharedItem x, int personId) => new()
            {
                Id = x.Id,
                ItemId = x.ItemId,
                ItemType = x.ItemType,
                ItemTitle = (x.ItemType == "document" ? docTitles.GetValueOrDefault(x.ItemId) : noteTitles.GetValueOrDefault(x.ItemId)) ?? "(đã xóa)",
                PersonName = people.TryGetValue(personId, out var p) ? p.FullName : "Người dùng",
                PersonEmail = people.TryGetValue(personId, out var p2) ? p2.Email : string.Empty,
                Permission = x.Permission,
                CreatedAt = x.CreatedAt
            };

            var vm = new SharingPageViewModel
            {
                SharedByMe = shares.Where(x => x.OwnerId == userId).Select(x => Row(x, x.SharedWithUserId)).ToList(),
                SharedWithMe = shares.Where(x => x.SharedWithUserId == userId).Select(x => Row(x, x.OwnerId)).ToList()
            };

            vm.Shareable = (await _context.Notes.AsNoTracking().Where(n => n.UserId == userId).OrderBy(n => n.Title)
                    .Select(n => new ShareableItem { Id = n.Id, ItemType = "note", Title = n.Title }).ToListAsync())
                .Concat(await _context.Documents.AsNoTracking().Where(d => d.UserId == userId).OrderBy(d => d.FileName)
                    .Select(d => new ShareableItem { Id = d.Id, ItemType = "document", Title = d.FileName }).ToListAsync())
                .ToList();

            return View(vm);
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Share(ShareItemInput input)
        {
            if (!ModelState.IsValid || input.Permission is not ("view" or "edit"))
                return Back(nameof(Sharing), error: "Thông tin chia sẻ chưa hợp lệ.");

            var parts = input.ItemKey.Split(':');
            if (parts.Length != 2 || !int.TryParse(parts[1], out var itemId) || parts[0] is not ("note" or "document"))
                return Back(nameof(Sharing), error: "Nội dung chia sẻ không hợp lệ.");

            var userId = User.GetUserId();
            string? itemTitle = parts[0] == "note"
                ? await _context.Notes.AsNoTracking().Where(n => n.Id == itemId && n.UserId == userId).Select(n => n.Title).FirstOrDefaultAsync()
                : await _context.Documents.AsNoTracking().Where(d => d.Id == itemId && d.UserId == userId).Select(d => d.FileName).FirstOrDefaultAsync();
            if (itemTitle == null) return Back(nameof(Sharing), error: "Bạn chỉ có thể chia sẻ nội dung của chính mình.");

            var email = input.Email.Trim().ToLower();
            var target = await _context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email && u.Active);
            if (target == null) return Back(nameof(Sharing), error: "Không tìm thấy người dùng với email này.");
            if (target.Id == userId) return Back(nameof(Sharing), error: "Bạn không thể chia sẻ cho chính mình.");

            var existing = await _context.SharedItems.FirstOrDefaultAsync(x =>
                x.OwnerId == userId && x.SharedWithUserId == target.Id && x.ItemType == parts[0] && x.ItemId == itemId);
            if (existing != null) existing.Permission = input.Permission;
            else _context.SharedItems.Add(new SharedItem
            {
                OwnerId = userId, SharedWithUserId = target.Id, ItemType = parts[0], ItemId = itemId,
                Permission = input.Permission, CreatedAt = DateTime.Now
            });

            var targetPush = await _context.UserSettings.AsNoTracking()
                .Where(s => s.UserId == target.Id)
                .Select(s => (bool?)s.NotifyPush)
                .FirstOrDefaultAsync() ?? true;

            if (targetPush)
            {
                var senderName = User.FindFirstValue(ClaimTypes.Name) ?? "Một người dùng";
                var kindLabel = parts[0] == "note" ? "ghi chú" : "tài liệu";
                var permLabel = input.Permission == "edit" ? "được chỉnh sửa" : "chỉ xem";
                _context.Notifications.Add(new Notification
                {
                    UserId = target.Id,
                    Title = "Bạn nhận được chia sẻ mới",
                    Message = $"{senderName} đã chia sẻ {kindLabel} “{itemTitle}” ({permLabel}) cho bạn.",
                    LinkUrl = parts[0] == "note" ? $"/Knowledge/Editor/{itemId}" : "/Knowledge/Documents",
                    NotificationType = "share",
                    RefType = parts[0],
                    RefId = itemId,
                    IsRead = false,
                    CreatedAt = DateTime.Now
                });
            }

            Log(userId, "share", $"Chia sẻ {parts[0]} #{itemId} cho {target.Email}");
            await _context.SaveChangesAsync();
            return Back(nameof(Sharing), ok: "Đã chia sẻ cho " + target.FullName + ".");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateSharePermission(UpdateSharePermissionInput input)
        {
            if (!ModelState.IsValid || input.Permission is not ("view" or "edit"))
                return Back(nameof(Sharing), error: "Quyền không hợp lệ.");

            var userId = User.GetUserId();
            var share = await _context.SharedItems.FirstOrDefaultAsync(x => x.Id == input.Id && x.OwnerId == userId);
            if (share == null) return Back(nameof(Sharing), error: "Không tìm thấy lượt chia sẻ của bạn.");

            share.Permission = input.Permission;
            Log(userId, "share", $"Đổi quyền chia sẻ #{share.Id} thành {input.Permission}");
            await _context.SaveChangesAsync();
            return Back(nameof(Sharing), ok: "Đã cập nhật quyền.");
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> RevokeShare(int id)
        {
            var userId = User.GetUserId();
            // Chủ sở hữu thu hồi quyền; người được chia sẻ có thể tự rời khỏi mục.
            var share = await _context.SharedItems.FirstOrDefaultAsync(x => x.Id == id && (x.OwnerId == userId || x.SharedWithUserId == userId));
            if (share == null) return Back(nameof(Sharing), error: "Không tìm thấy lượt chia sẻ.");

            _context.SharedItems.Remove(share);
            Log(userId, "share", $"Thu hồi chia sẻ #{id}");
            await _context.SaveChangesAsync();
            return Back(nameof(Sharing), ok: "Đã thu hồi quyền truy cập.");
        }

        // ---------------------------------------------------------------- 7. Nhật ký hoạt động
        [HttpGet]
        public async Task<IActionResult> ActivityLog()
        {
            Page("Nhật ký hoạt động");
            var userId = User.GetUserId();
            var name = User.Identity?.Name ?? "Bạn";
            var logs = await _context.SystemLogs.AsNoTracking()
                .Where(l => l.UserId == userId)
                .OrderByDescending(l => l.CreatedAt).Take(200)
                .Select(l => new SystemLogItem
                {
                    Id = l.Id, UserName = name, Action = l.Action, Details = l.Details ?? string.Empty,
                    IpAddress = l.IpAddress ?? string.Empty, CreatedAt = l.CreatedAt
                })
                .ToListAsync();
            return View(new SystemLogPageViewModel { IsAdminView = false, Logs = logs });
        }

        // ---------------------------------------------------------------- 8. Thành tựu & Điểm danh (mục trong menu Avatar)
        [HttpGet]
        public async Task<IActionResult> Achievements()
        {
            Page("Thành tựu của tôi");
            return View(await _achievements.BuildPageViewModelAsync(User.GetUserId()));
        }

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> DailyCheckin()
        {
            var (ok, _, _, message) = await _achievements.DailyCheckinAsync(User.GetUserId());
            return ok ? Back(nameof(Achievements), ok: message) : Back(nameof(Achievements), error: message);
        }

        // ---------------------------------------------------------------- 9. Trợ giúp & hỗ trợ
        [HttpGet]
        public async Task<IActionResult> Help()
        {
            Page("Trợ giúp & hỗ trợ");
            var userId = User.GetUserId();
            var items = await _context.Feedbacks.AsNoTracking()
                .Where(f => f.UserId == userId)
                .OrderByDescending(f => f.CreatedAt).ThenByDescending(f => f.Id)
                .Take(20)
                .Select(f => new MyFeedbackItem
                {
                    Id = f.Id, Title = f.Title, Content = f.Content, Type = f.Type, Status = f.Status,
                    SourcePage = f.SourcePage, AdminReply = f.AdminReply, CreatedAt = f.CreatedAt,
                    RepliedAt = f.Activities.Where(a => a.Kind == FeedbackActivityKind.Reply).Max(a => (DateTime?)a.CreatedAt)
                }).ToListAsync();
            return View(new HelpPageViewModel { Feedbacks = items });
        }

        // ---------------------------------------------------------------- 10. Góp ý & báo lỗi (nằm cuối trang Trợ giúp)
        // Lưu vào bảng Feedbacks để Admin xử lý ở Admin → Góp ý & báo lỗi. Người dùng xem lại ở cuối trang Trợ giúp.
        private static readonly Dictionary<string, FeedbackType> FeedbackTypes = new()
        {
            ["idea"] = FeedbackType.Suggestion,
            ["bug"] = FeedbackType.BugReport,
            ["ux"] = FeedbackType.Experience,
            ["other"] = FeedbackType.Other
        };

        /// <summary>Phân hệ cho phép chọn ở form: các phân hệ trên sidebar + Cài đặt + Khác.</summary>
        public static readonly string[] FeedbackModules =
            SidebarModules.Select(m => m.Label).Concat(new[] { "Cài đặt", "Khác" }).ToArray();

        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SendFeedback(FeedbackInput input)
        {
            if (!ModelState.IsValid || !FeedbackTypes.TryGetValue(input.Type, out var type))
                return Back(nameof(Help), error: "Phản hồi chưa hợp lệ. Tiêu đề cần từ 5 ký tự và nội dung cần từ 10 ký tự.");

            var userId = User.GetUserId();

            // Chống gửi dồn: tối đa 10 phản hồi mỗi 24 giờ cho mỗi tài khoản
            var since = DateTime.Now.AddHours(-24);
            if (await _context.Feedbacks.CountAsync(f => f.UserId == userId && f.CreatedAt >= since) >= 10)
                return Back(nameof(Help), error: "Bạn đã gửi khá nhiều phản hồi hôm nay. Vui lòng thử lại sau.");

            var module = FeedbackModules.FirstOrDefault(x => x == input.Module?.Trim());
            var now = DateTime.Now;
            var feedback = new Feedback
            {
                UserId = userId, Type = type, Title = input.Title.Trim(), Content = input.Content.Trim(),
                SourcePage = module, Status = FeedbackStatus.Pending, CreatedAt = now
            };
            feedback.Activities.Add(new FeedbackActivity
            {
                Kind = FeedbackActivityKind.Submitted, ActorUserId = userId, Message = "Người dùng gửi phản hồi.", CreatedAt = now
            });
            _context.Feedbacks.Add(feedback);
            // Nhật ký hoạt động của người dùng chỉ ghi tiêu đề; nội dung nằm ở bảng Feedbacks
            Log(userId, "feedback", $"[{FeedbackLabels.TypeLabel(type)}] {feedback.Title}");
            await _context.SaveChangesAsync();
            return Back(nameof(Help), ok: "Cảm ơn bạn! LifeHub đã nhận được phản hồi của bạn. Bạn có thể theo dõi trạng thái ngay bên dưới.");
        }
    }
}
