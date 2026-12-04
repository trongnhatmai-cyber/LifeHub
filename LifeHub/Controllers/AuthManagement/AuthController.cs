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

    private sealed record PendingGoogleRegistration(string Email, string FullName, string PasswordHash);

    private readonly AuthService _authService;
    private readonly ActivityLogger _activity;
    private readonly SystemSettingsService _settings;

    public AuthController(AuthService authService, ActivityLogger activity, SystemSettingsService settings)
    {
        _authService = authService;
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
            TempData["ErrorMessage"] = "Gmail này đã có tài khoản LifeHub. Hãy đăng nhập; nếu muốn dùng Google cho tài khoản mật khẩu, hãy xác nhận mật khẩu hiện tại trong Cài đặt > Bảo mật trước khi liên kết.";
            return RedirectToAction(nameof(Login));
        }

        var pending = new PendingGoogleRegistration(
            model.Email.Trim().ToLowerInvariant(),
            model.FullName.Trim(),
            _authService.HashPasswordForPendingRegistration(model.Email, model.FullName, model.Password));
        HttpContext.Session.SetString(PendingGoogleRegistrationKey, JsonSerializer.Serialize(pending));
        return await ChallengeGoogleAsync();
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
}

