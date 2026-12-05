using LifeHub.BusinessLogicLayer.Services;
using LifeHub.BusinessLogicLayer.SystemManagement;
using LifeHub.Extensions;
using LifeHub.Models.SystemManagement;
using LifeHub.Models;
using LifeHub.Models.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using System.Text.Json;

namespace LifeHub.Controllers;

[Authorize]
public class AuthController : Controller
{
    private const string GoogleExternalCookieScheme = "GoogleExternal";
    private const string PendingGoogleRegistrationKey = "PendingGoogleRegistration";
    private const string PendingGoogleLinkUserKey = "PendingGoogleLinkUserId";
    private const string PendingOtpRegistrationKey = "PendingOtpRegistration";
    private const string PendingResetOtpKey = "PendingResetOtp";
    private const string PendingPasswordResetKey = "PendingPasswordReset";
    private const int OtpExpiryMinutes = 10;
    private const int OtpCooldownSeconds = 60;
    private const int OtpMaxAttempts = 5;

    private sealed record PendingGoogleRegistration(string Email, string FullName, string PasswordHash);
    private sealed record PendingOtpRegistration(
        string Email,
        string FullName,
        string PasswordHash,
        string OtpHash,
        DateTime ExpiresAt,
        DateTime LastSentAt,
        int FailedAttempts);
    private sealed record PendingResetOtpState(string Email, DateTime LastSentAt, int FailedAttempts);
    private sealed record PendingPasswordResetState(string Email, string VerifiedResetToken);

    private readonly AuthService _authService;
    private readonly IEmailService _emailService;
    private readonly ActivityLogger _activity;
    private readonly SystemSettingsService _settings;

    public AuthController(
        AuthService authService,
        IEmailService emailService,
        ActivityLogger activity,
        SystemSettingsService settings)
    {
        _authService = authService;
        _emailService = emailService;
        _activity = activity;
        _settings = settings;
    }

    // Đăng ký mới đang tạm dừng (Admin → Cài đặt hệ thống)
    private IActionResult RegistrationPaused()
    {
        TempData["ErrorMessage"] = "Đăng ký tài khoản mới đang tạm dừng. Vui lòng quay lại sau.";
        return RedirectToAction(nameof(Login));
    }

    // GET: /Auth/Register
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Register()
    {
        if (!(await _settings.GetAsync()).RegistrationOpen)
            return RegistrationPaused();

        return View();
    }

    // POST: /Auth/Register
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        var policy = await _settings.GetAsync();
        if (!policy.RegistrationOpen)
            return RegistrationPaused();

        if (!string.IsNullOrWhiteSpace(model.Email) && !AuthService.IsGmailAddress(model.Email))
            ModelState.AddModelError(nameof(model.Email), "Vui lòng dùng địa chỉ Gmail kết thúc bằng @gmail.com.");
        if (!model.AcceptedTerms)
            ModelState.AddModelError(nameof(model.AcceptedTerms), "Bạn cần đồng ý với điều khoản và chính sách bảo mật.");

        if (!ModelState.IsValid)
            return View(model);

        if (model.Password.Length < policy.MinPasswordLength)
        {
            ModelState.AddModelError(nameof(model.Password), $"Mật khẩu phải có ít nhất {policy.MinPasswordLength} ký tự");
            return View(model);
        }

        if (await _authService.EmailExistsAsync(model.Email))
        {
            ModelState.AddModelError(nameof(model.Email), "Gmail này đã có tài khoản LifeHub. Hãy đăng nhập hoặc dùng Quên mật khẩu nếu cần.");
            return View(model);
        }

        var email = model.Email.Trim().ToLowerInvariant();
        var fullName = model.FullName.Trim();
        var passwordHash = _authService.HashPasswordForPendingRegistration(email, fullName, model.Password);
        var otp = AuthService.GenerateOtpCode();

        var otpRes = await _emailService.SendOtpEmailAsync(email, fullName, otp, "register", OtpExpiryMinutes);
        if (!otpRes.Success)
        {
            ModelState.AddModelError(string.Empty, otpRes.ErrorMessage ?? "Không thể gửi mã OTP tới Gmail của bạn.");
            return View(model);
        }
        if (otpRes.UsedDevOutbox)
            TempData["DevOtpBanner"] = $"[Development] Chưa cấu hình Gmail SMTP trong appsettings.json — email đã lưu tại {otpRes.OutboxPath}. Mã OTP của bạn là: {otp}";

        var now = DateTime.UtcNow;
        var pending = new PendingOtpRegistration(
            email,
            fullName,
            passwordHash,
            AuthService.HashToken(otp),
            now.AddMinutes(OtpExpiryMinutes),
            now,
            0);
        SetSessionJson(PendingOtpRegistrationKey, pending);

        TempData["SuccessMessage"] = $"Mã OTP 6 chữ số đã được gửi tới {email}. Vui lòng kiểm tra hộp thư (kể cả mục Spam).";
        return RedirectToAction(nameof(VerifyRegisterOtp));
    }

    // GET: /Auth/VerifyRegisterOtp
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> VerifyRegisterOtp()
    {
        if (!(await _settings.GetAsync()).RegistrationOpen)
            return RegistrationPaused();

        var pending = GetSessionJson<PendingOtpRegistration>(PendingOtpRegistrationKey);
        if (pending == null)
        {
            TempData["ErrorMessage"] = "Phiên đăng ký đã hết hạn. Vui lòng nhập lại thông tin.";
            return RedirectToAction(nameof(Register));
        }

        return View("VerifyOtp", new VerifyOtpViewModel
        {
            Email = pending.Email,
            Purpose = "register",
            CooldownSecondsRemaining = RemainingCooldown(pending.LastSentAt)
        });
    }

    // POST: /Auth/VerifyRegisterOtp
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyRegisterOtp(VerifyOtpViewModel model)
    {
        if (!(await _settings.GetAsync()).RegistrationOpen)
            return RegistrationPaused();

        var pending = GetSessionJson<PendingOtpRegistration>(PendingOtpRegistrationKey);
        if (pending == null)
        {
            TempData["ErrorMessage"] = "Phiên đăng ký đã hết hạn. Vui lòng nhập lại thông tin.";
            return RedirectToAction(nameof(Register));
        }

        model.Email = pending.Email;
        model.Purpose = "register";
        model.CooldownSecondsRemaining = RemainingCooldown(pending.LastSentAt);

        if (!ModelState.IsValid)
            return View("VerifyOtp", model);

        if (pending.FailedAttempts >= OtpMaxAttempts || string.IsNullOrEmpty(pending.OtpHash))
        {
            ModelState.AddModelError(nameof(model.OtpCode), "Bạn đã nhập sai quá nhiều lần. Vui lòng bấm gửi lại mã OTP mới.");
            return View("VerifyOtp", model);
        }

        if (DateTime.UtcNow > pending.ExpiresAt)
        {
            ModelState.AddModelError(nameof(model.OtpCode), "Mã OTP đã hết hạn. Vui lòng bấm gửi lại mã OTP mới.");
            return View("VerifyOtp", model);
        }

        if (!AuthService.VerifyTokenHash(model.OtpCode, pending.OtpHash))
        {
            var nextAttempts = pending.FailedAttempts + 1;
            var invalidated = nextAttempts >= OtpMaxAttempts;
            SetSessionJson(PendingOtpRegistrationKey, pending with
            {
                FailedAttempts = nextAttempts,
                OtpHash = invalidated ? string.Empty : pending.OtpHash
            });

            var msg = invalidated
                ? "Bạn đã nhập sai quá 5 lần. Vui lòng bấm gửi lại mã OTP mới."
                : $"Mã OTP không chính xác. Bạn còn {OtpMaxAttempts - nextAttempts} lần thử.";
            ModelState.AddModelError(nameof(model.OtpCode), msg);
            return View("VerifyOtp", model);
        }

        var result = await _authService.CreateEmailVerifiedAccountAsync(pending.Email, pending.FullName, pending.PasswordHash);
        HttpContext.Session.Remove(PendingOtpRegistrationKey);

        if (result.User == null)
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Không thể hoàn tất đăng ký tài khoản.";
            return RedirectToAction(nameof(Register));
        }

        await SignInUserAsync(result.User, persistent: false);
        TempData["SuccessMessage"] = "Đăng ký và xác minh Gmail thành công.";
        return RedirectToAction("Index", "Dashboard");
    }

    // POST: /Auth/ResendRegisterOtp
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendRegisterOtp()
    {
        if (!(await _settings.GetAsync()).RegistrationOpen)
            return RegistrationPaused();

        var pending = GetSessionJson<PendingOtpRegistration>(PendingOtpRegistrationKey);
        if (pending == null)
        {
            TempData["ErrorMessage"] = "Phiên đăng ký đã hết hạn. Vui lòng nhập lại thông tin.";
            return RedirectToAction(nameof(Register));
        }

        var remaining = RemainingCooldown(pending.LastSentAt);
        if (remaining > 0)
        {
            TempData["ErrorMessage"] = $"Vui lòng chờ {remaining} giây trước khi gửi lại mã OTP.";
            return RedirectToAction(nameof(VerifyRegisterOtp));
        }

        var otp = AuthService.GenerateOtpCode();
        var otpRes = await _emailService.SendOtpEmailAsync(
            pending.Email, pending.FullName, otp, "register", OtpExpiryMinutes);
        if (!otpRes.Success)
        {
            TempData["ErrorMessage"] = otpRes.ErrorMessage ?? "Không thể gửi lại mã OTP.";
            return RedirectToAction(nameof(VerifyRegisterOtp));
        }
        if (otpRes.UsedDevOutbox)
            TempData["DevOtpBanner"] = $"[Development] Email đã lưu tại {otpRes.OutboxPath}. Mã OTP mới của bạn là: {otp}";

        var now = DateTime.UtcNow;
        SetSessionJson(PendingOtpRegistrationKey, pending with
        {
            OtpHash = AuthService.HashToken(otp),
            ExpiresAt = now.AddMinutes(OtpExpiryMinutes),
            LastSentAt = now,
            FailedAttempts = 0
        });

        TempData["SuccessMessage"] = $"Đã gửi lại mã OTP mới tới {pending.Email}.";
        return RedirectToAction(nameof(VerifyRegisterOtp));
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> ExternalLogin(string? returnUrl = null) => ChallengeGoogleAsync(returnUrl);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LinkGoogle(string currentPassword)
    {
        var userId = User.GetUserId();
        var user = await _authService.GetActiveUserAsync(userId);
        if (user == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy tài khoản đang đăng nhập.";
            return RedirectToAction("Security", "Settings");
        }
        if (string.IsNullOrWhiteSpace(currentPassword))
        {
            TempData["ErrorMessage"] = "Vui lòng nhập mật khẩu LifeHub hiện tại để xác nhận liên kết Google.";
            return RedirectToAction("Security", "Settings");
        }
        if (!string.IsNullOrWhiteSpace(user.GoogleSubject))
        {
            TempData["ErrorMessage"] = "Tài khoản LifeHub đã liên kết với Google.";
            return RedirectToAction("Security", "Settings");
        }
        if (!_authService.VerifyPassword(user, currentPassword))
        {
            TempData["ErrorMessage"] = "Mật khẩu hiện tại không đúng. Google chưa được liên kết.";
            return RedirectToAction("Security", "Settings");
        }

        HttpContext.Session.SetInt32(PendingGoogleLinkUserKey, userId);
        return await ChallengeGoogleAsync();
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExternalRegister(bool acceptedTerms)
    {
        if (!(await _settings.GetAsync()).RegistrationOpen)
            return RegistrationPaused();

        if (!acceptedTerms)
        {
            TempData["ErrorMessage"] = "Bạn cần đồng ý với điều khoản và chính sách bảo mật trước khi đăng ký.";
            return RedirectToAction(nameof(Register));
        }

        return await ChallengeGoogleAsync();
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GoogleCallback(string? returnUrl = null)
    {
        var pendingJson = HttpContext.Session.GetString(PendingGoogleRegistrationKey);
        var isPendingSignup = !string.IsNullOrWhiteSpace(pendingJson);
        var pendingLinkUserId = HttpContext.Session.GetInt32(PendingGoogleLinkUserKey);
        var isPendingGoogleLink = pendingLinkUserId.HasValue;
        var external = await HttpContext.AuthenticateAsync(GoogleExternalCookieScheme);
        await HttpContext.SignOutAsync(GoogleExternalCookieScheme);

        if (!external.Succeeded || external.Principal == null)
        {
            if (isPendingSignup) HttpContext.Session.Remove(PendingGoogleRegistrationKey);
            if (isPendingGoogleLink) HttpContext.Session.Remove(PendingGoogleLinkUserKey);
            TempData["ErrorMessage"] = "Không nhận được thông tin đăng nhập từ Google. Vui lòng thử lại.";
            if (isPendingGoogleLink) return RedirectToAction("Security", "Settings");
            return RedirectToAction(isPendingSignup ? nameof(Register) : nameof(Login));
        }

        var principal = external.Principal;
        var email = principal.FindFirstValue(ClaimTypes.Email) ?? principal.FindFirstValue("email");
        var verifiedValue = principal.FindFirstValue("email_verified")
            ?? principal.FindFirstValue("verified_email");
        var googleSubject = principal.FindFirstValue("google_subject")
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var fullName = principal.FindFirstValue(ClaimTypes.Name) ?? string.Empty;
        var avatarUrl = principal.FindFirstValue("google_picture");

        if (string.IsNullOrWhiteSpace(email) || !bool.TryParse(verifiedValue, out var emailVerified) || !emailVerified ||
            !AuthService.IsGmailAddress(email) || string.IsNullOrWhiteSpace(googleSubject))
        {
            if (isPendingSignup) HttpContext.Session.Remove(PendingGoogleRegistrationKey);
            if (isPendingGoogleLink) HttpContext.Session.Remove(PendingGoogleLinkUserKey);
            TempData["ErrorMessage"] = "LifeHub chỉ nhận Gmail @gmail.com đã được Google xác minh.";
            if (isPendingGoogleLink) return RedirectToAction("Security", "Settings");
            return RedirectToAction(isPendingSignup ? nameof(Register) : nameof(Login));
        }

        GoogleAccountResult result;
        if (isPendingGoogleLink)
        {
            HttpContext.Session.Remove(PendingGoogleLinkUserKey);
            var pendingUserId = pendingLinkUserId.GetValueOrDefault();
            var hasSignedInUser = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var signedInId);
            if (!hasSignedInUser || pendingUserId <= 0 || signedInId != pendingUserId)
            {
                TempData["ErrorMessage"] = "Phiên xác nhận tài khoản đã hết hạn. Hãy đăng nhập lại rồi thử liên kết Google.";
                return RedirectToAction(nameof(Login));
            }
            result = await _authService.LinkGoogleAccountAsync(pendingUserId, email, googleSubject, avatarUrl);
            if (result.User == null)
            {
                TempData["ErrorMessage"] = result.ErrorMessage ?? "Không thể liên kết Google.";
                return RedirectToAction("Security", "Settings");
            }
            await SignInUserAsync(result.User, persistent: false);
            TempData["SuccessMessage"] = "Đã liên kết Google với tài khoản LifeHub. Mật khẩu LifeHub của bạn được giữ nguyên.";
            return RedirectToAction("Security", "Settings");
        }
        else if (isPendingSignup)
        {
            PendingGoogleRegistration? pending;
            try { pending = JsonSerializer.Deserialize<PendingGoogleRegistration>(pendingJson!); }
            catch (JsonException) { pending = null; }
            HttpContext.Session.Remove(PendingGoogleRegistrationKey);

            if (pending == null)
            {
                TempData["ErrorMessage"] = "Thông tin đăng ký đã hết hạn. Vui lòng nhập lại.";
                return RedirectToAction(nameof(Register));
            }
            if (!string.Equals(pending.Email, email.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Gmail bạn xác minh không khớp với Gmail đã nhập trong biểu mẫu.";
                return RedirectToAction(nameof(Register));
            }

            result = await _authService.CreateGoogleVerifiedAccountAsync(
                pending.Email, pending.FullName, pending.PasswordHash, googleSubject, avatarUrl);
        }
        else
        {
            result = await _authService.SignInOrCreateWithGoogleAsync(email, fullName, googleSubject, avatarUrl);
        }

        if (result.User == null)
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Không thể đăng nhập bằng Google.";
            if (isPendingGoogleLink) return RedirectToAction("Security", "Settings");
            return RedirectToAction(isPendingSignup ? nameof(Register) : nameof(Login));
        }

        await SignInUserAsync(result.User, persistent: false);
        if (isPendingSignup) TempData["SuccessMessage"] = "Đăng ký và xác minh Gmail thành công.";
        if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return RedirectToAction("Index", "Dashboard");
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult GoogleFailure()
    {
        var isPendingSignup = HttpContext.Session.GetString(PendingGoogleRegistrationKey) != null;
        var isPendingGoogleLink = HttpContext.Session.GetInt32(PendingGoogleLinkUserKey).HasValue;
        HttpContext.Session.Remove(PendingGoogleRegistrationKey);
        HttpContext.Session.Remove(PendingGoogleLinkUserKey);
        TempData["ErrorMessage"] = "Bạn đã hủy hoặc Google chưa thể xác minh tài khoản. Vui lòng thử lại.";
        if (isPendingGoogleLink) return RedirectToAction("Security", "Settings");
        return RedirectToAction(isPendingSignup ? nameof(Register) : nameof(Login));
    }

    // GET: /Auth/Login
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    // POST: /Auth/Login
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(
        LoginViewModel model,
        string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
            return View(model);

        User? user = await _authService.ValidateUserAsync(
            model.Email,
            model.Password
        );

        if (user == null)
        {
            var lockReason = await _authService.GetLockedReasonIfPasswordMatchesAsync(model.Email, model.Password);
            if (!string.IsNullOrEmpty(lockReason))
            {
                ModelState.AddModelError(
                    string.Empty,
                    $"Tài khoản của bạn đã bị tạm khóa. Lý do: {lockReason}"
                );
                return View(model);
            }

            // Chỉ ghi khi email là tài khoản Admin có thật (xem ActivityLogger)
            await _activity.LogAdminLoginFailedAsync(HttpContext, model.Email);

            ModelState.AddModelError(
                string.Empty,
                "Email hoặc mật khẩu không chính xác."
            );

            return View(model);
        }

        await SignInUserAsync(user, model.RememberMe);

        if (user.Role == UserRole.Admin)
            await _activity.LogAsync(HttpContext, user.Id, ActivityActions.AdminLogin, null, "Đăng nhập thành công.");

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        // Quản trị viên vào thẳng trang Tổng quan quản trị
        if (user.Role == UserRole.Admin)
            return RedirectToAction("Index", "Admin");

        return RedirectToAction("Index", "Dashboard");
    }

    // POST: /Auth/Logout
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        if (User.IsInRole(nameof(UserRole.Admin)))
            await _activity.LogAsync(HttpContext, User.GetUserId(), ActivityActions.AdminLogout, null, "Đăng xuất.");

        await HttpContext.SignOutAsync(
            CookieAuthenticationDefaults.AuthenticationScheme
        );

        return RedirectToAction(nameof(Login));
    }

    // GET: /Auth/ForgotPassword
    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword()
    {
        return View(new ForgotPasswordViewModel());
    }

    // POST: /Auth/ForgotPassword
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Email) && !AuthService.IsGmailAddress(model.Email))
            ModelState.AddModelError(nameof(model.Email), "Vui lòng nhập địa chỉ Gmail kết thúc bằng @gmail.com.");

        if (!ModelState.IsValid)
            return View(model);

        var email = model.Email.Trim().ToLowerInvariant();
        var issue = await _authService.CreatePasswordResetOtpAsync(email, OtpCooldownSeconds, OtpExpiryMinutes);

        if (issue.CooldownRemainingSeconds > 0)
        {
            SetSessionJson(PendingResetOtpKey, new PendingResetOtpState(
                email,
                DateTime.UtcNow.AddSeconds(-(OtpCooldownSeconds - issue.CooldownRemainingSeconds)),
                0));
            TempData["ErrorMessage"] = $"Vui lòng chờ {issue.CooldownRemainingSeconds} giây trước khi yêu cầu lại mã OTP.";
            return RedirectToAction(nameof(VerifyResetOtp));
        }

        if (issue.ShouldSendEmail && issue.OtpCode != null)
        {
            var otpRes = await _emailService.SendOtpEmailAsync(
                email, issue.FullName, issue.OtpCode, "reset", OtpExpiryMinutes);
            if (!otpRes.Success)
            {
                if (issue.TokenId.HasValue)
                    await _authService.InvalidateUserTokenAsync(issue.TokenId.Value);
                ModelState.AddModelError(string.Empty, otpRes.ErrorMessage ?? "Không thể gửi mã OTP tới Gmail.");
                return View(model);
            }
            if (otpRes.UsedDevOutbox)
                TempData["DevOtpBanner"] = $"[Development] Chưa cấu hình Gmail SMTP — email đã lưu tại {otpRes.OutboxPath}. Mã OTP đặt lại mật khẩu: {issue.OtpCode}";
        }

        HttpContext.Session.Remove(PendingPasswordResetKey);
        SetSessionJson(PendingResetOtpKey, new PendingResetOtpState(email, DateTime.UtcNow, 0));
        TempData["SuccessMessage"] = $"Nếu tài khoản {email} tồn tại và đang hoạt động, mã OTP 6 chữ số đã được gửi tới Gmail của bạn.";
        return RedirectToAction(nameof(VerifyResetOtp));
    }

    // GET: /Auth/VerifyResetOtp
    [AllowAnonymous]
    [HttpGet]
    public IActionResult VerifyResetOtp()
    {
        var pending = GetSessionJson<PendingResetOtpState>(PendingResetOtpKey);
        if (pending == null)
        {
            TempData["ErrorMessage"] = "Phiên đặt lại mật khẩu đã hết hạn. Vui lòng nhập lại Gmail.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        return View("VerifyOtp", new VerifyOtpViewModel
        {
            Email = pending.Email,
            Purpose = "reset",
            CooldownSecondsRemaining = RemainingCooldown(pending.LastSentAt)
        });
    }

    // POST: /Auth/VerifyResetOtp
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyResetOtp(VerifyOtpViewModel model)
    {
        var pending = GetSessionJson<PendingResetOtpState>(PendingResetOtpKey);
        if (pending == null)
        {
            TempData["ErrorMessage"] = "Phiên đặt lại mật khẩu đã hết hạn. Vui lòng nhập lại Gmail.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        model.Email = pending.Email;
        model.Purpose = "reset";
        model.CooldownSecondsRemaining = RemainingCooldown(pending.LastSentAt);

        if (!ModelState.IsValid)
            return View("VerifyOtp", model);

        if (pending.FailedAttempts >= OtpMaxAttempts)
        {
            ModelState.AddModelError(nameof(model.OtpCode), "Bạn đã nhập sai quá 5 lần. Vui lòng bấm gửi lại mã OTP mới.");
            return View("VerifyOtp", model);
        }

        var nextAttempts = pending.FailedAttempts + 1;
        var verify = await _authService.VerifyPasswordResetOtpAsync(
            pending.Email,
            model.OtpCode,
            invalidateOnFailure: nextAttempts >= OtpMaxAttempts);

        if (!verify.Succeeded || string.IsNullOrEmpty(verify.VerifiedResetToken))
        {
            SetSessionJson(PendingResetOtpKey, pending with { FailedAttempts = nextAttempts });
            var errorMsg = nextAttempts >= OtpMaxAttempts
                ? "Bạn đã nhập sai quá 5 lần. Vui lòng bấm gửi lại mã OTP mới."
                : $"{verify.ErrorMessage ?? "Mã OTP không chính xác."} Bạn còn {OtpMaxAttempts - nextAttempts} lần thử.";
            ModelState.AddModelError(nameof(model.OtpCode), errorMsg);
            return View("VerifyOtp", model);
        }

        HttpContext.Session.Remove(PendingResetOtpKey);
        SetSessionJson(PendingPasswordResetKey, new PendingPasswordResetState(pending.Email, verify.VerifiedResetToken));
        TempData["SuccessMessage"] = "Xác minh OTP thành công. Hãy nhập mật khẩu mới của bạn.";
        return RedirectToAction(nameof(ResetPassword));
    }

    // POST: /Auth/ResendResetOtp
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> ResendResetOtp()
    {
        var pending = GetSessionJson<PendingResetOtpState>(PendingResetOtpKey);
        if (pending == null)
        {
            TempData["ErrorMessage"] = "Phiên đặt lại mật khẩu đã hết hạn. Vui lòng nhập lại Gmail.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        var remaining = RemainingCooldown(pending.LastSentAt);
        if (remaining > 0)
        {
            TempData["ErrorMessage"] = $"Vui lòng chờ {remaining} giây trước khi gửi lại mã OTP.";
            return RedirectToAction(nameof(VerifyResetOtp));
        }

        var issue = await _authService.CreatePasswordResetOtpAsync(pending.Email, OtpCooldownSeconds, OtpExpiryMinutes);
        if (issue.CooldownRemainingSeconds > 0)
        {
            TempData["ErrorMessage"] = $"Vui lòng chờ {issue.CooldownRemainingSeconds} giây trước khi gửi lại mã OTP.";
            return RedirectToAction(nameof(VerifyResetOtp));
        }

        if (issue.ShouldSendEmail && issue.OtpCode != null)
        {
            var otpRes = await _emailService.SendOtpEmailAsync(
                pending.Email, issue.FullName, issue.OtpCode, "reset", OtpExpiryMinutes);
            if (!otpRes.Success)
            {
                if (issue.TokenId.HasValue)
                    await _authService.InvalidateUserTokenAsync(issue.TokenId.Value);
                TempData["ErrorMessage"] = otpRes.ErrorMessage ?? "Không thể gửi lại mã OTP.";
                return RedirectToAction(nameof(VerifyResetOtp));
            }
            if (otpRes.UsedDevOutbox)
                TempData["DevOtpBanner"] = $"[Development] Email đã lưu tại {otpRes.OutboxPath}. Mã OTP mới của bạn là: {issue.OtpCode}";
        }

        SetSessionJson(PendingResetOtpKey, new PendingResetOtpState(pending.Email, DateTime.UtcNow, 0));
        TempData["SuccessMessage"] = $"Nếu tài khoản {pending.Email} tồn tại và đang hoạt động, mã OTP mới đã được gửi tới Gmail.";
        return RedirectToAction(nameof(VerifyResetOtp));
    }

    // GET: /Auth/ResetPassword
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ResetPassword()
    {
        var state = GetSessionJson<PendingPasswordResetState>(PendingPasswordResetKey);
        if (state == null || !await _authService.HasValidResetTokenAsync(state.Email, state.VerifiedResetToken))
        {
            HttpContext.Session.Remove(PendingPasswordResetKey);
            TempData["ErrorMessage"] = "Phiên đặt lại mật khẩu không hợp lệ hoặc đã hết hạn. Vui lòng thực hiện lại.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        var policy = await _settings.GetAsync();
        return View(new ResetPasswordViewModel
        {
            Email = state.Email,
            MinPasswordLength = policy.MinPasswordLength
        });
    }

    // POST: /Auth/ResetPassword
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        var state = GetSessionJson<PendingPasswordResetState>(PendingPasswordResetKey);
        if (state == null)
        {
            TempData["ErrorMessage"] = "Phiên đặt lại mật khẩu đã hết hạn. Vui lòng thực hiện lại.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        var policy = await _settings.GetAsync();
        model.Email = state.Email;
        model.MinPasswordLength = policy.MinPasswordLength;

        if (!ModelState.IsValid)
            return View(model);

        if (model.NewPassword.Length < policy.MinPasswordLength)
        {
            ModelState.AddModelError(nameof(model.NewPassword), $"Mật khẩu mới phải có ít nhất {policy.MinPasswordLength} ký tự.");
            return View(model);
        }

        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var (succeeded, error) = await _authService.ResetPasswordWithTokenAsync(
            state.Email, state.VerifiedResetToken, model.NewPassword, ip);
        HttpContext.Session.Remove(PendingPasswordResetKey);

        if (!succeeded)
        {
            TempData["ErrorMessage"] = error ?? "Không thể đặt lại mật khẩu. Vui lòng thực hiện lại.";
            return RedirectToAction(nameof(ForgotPassword));
        }

        TempData["SuccessMessage"] = "Đặt lại mật khẩu thành công. Vui lòng đăng nhập bằng mật khẩu mới.";
        return RedirectToAction(nameof(Login));
    }

    // GET: /Auth/AccessDenied
    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    private async Task<IActionResult> ChallengeGoogleAsync(string? returnUrl = null)
    {
        var schemes = HttpContext.RequestServices.GetRequiredService<IAuthenticationSchemeProvider>();
        if (await schemes.GetSchemeAsync("Google") == null)
        {
            var isPendingSignup = HttpContext.Session.GetString(PendingGoogleRegistrationKey) != null;
            var isPendingLink = HttpContext.Session.GetInt32(PendingGoogleLinkUserKey).HasValue;
            HttpContext.Session.Remove(PendingGoogleRegistrationKey);
            HttpContext.Session.Remove(PendingGoogleLinkUserKey);
            TempData["ErrorMessage"] = "Xác thực Google chưa được cấu hình (thiếu Authentication:Google:ClientId hoặc ClientSecret).";
            if (isPendingLink) return RedirectToAction("Security", "Settings");
            return RedirectToAction(isPendingSignup ? nameof(Register) : nameof(Login));
        }

        var callbackUrl = Url.Action(nameof(GoogleCallback), "Auth", new { returnUrl })!;
        var properties = new AuthenticationProperties { RedirectUri = callbackUrl };
        return Challenge(properties, "Google");
    }

    private Task SignInUserAsync(User user, bool persistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString())
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity),
            new AuthenticationProperties { IsPersistent = persistent });
    }

    private T? GetSessionJson<T>(string key)
    {
        var json = HttpContext.Session.GetString(key);
        if (string.IsNullOrWhiteSpace(json)) return default;
        try { return JsonSerializer.Deserialize<T>(json); }
        catch (JsonException) { return default; }
    }

    private void SetSessionJson<T>(string key, T value) =>
        HttpContext.Session.SetString(key, JsonSerializer.Serialize(value));

    private static int RemainingCooldown(DateTime lastSentUtc)
    {
        var elapsed = (int)(DateTime.UtcNow - lastSentUtc).TotalSeconds;
        return elapsed >= 0 && elapsed < OtpCooldownSeconds ? OtpCooldownSeconds - elapsed : 0;
    }
}

