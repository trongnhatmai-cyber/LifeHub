using LifeHub.BusinessLogicLayer.Services;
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

    private sealed record PendingGoogleRegistration(string Email, string FullName, string PasswordHash);

    private readonly AuthService _authService;

    public AuthController(AuthService authService)
    {
        _authService = authService;
    }

    // GET: /Auth/Register
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        return View();
    }

    // POST: /Auth/Register
    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!string.IsNullOrWhiteSpace(model.Email) && !AuthService.IsGmailAddress(model.Email))
            ModelState.AddModelError(nameof(model.Email), "Vui lòng dùng địa chỉ Gmail kết thúc bằng @gmail.com.");
        if (!model.AcceptedTerms)
            ModelState.AddModelError(nameof(model.AcceptedTerms), "Bạn cần đồng ý với điều khoản và chính sách bảo mật.");

        if (!ModelState.IsValid)
            return View(model);

        if (await _authService.EmailExistsAsync(model.Email))
        {
            ModelState.AddModelError(nameof(model.Email), "Gmail này đã được dùng cho tài khoản LifeHub khác.");
            return View(model);
        }

        var pending = new PendingGoogleRegistration(
            model.Email.Trim().ToLowerInvariant(),
            model.FullName.Trim(),
            _authService.HashPasswordForPendingRegistration(model.Email, model.FullName, model.Password));
        HttpContext.Session.SetString(PendingGoogleRegistrationKey, JsonSerializer.Serialize(pending));
        return ChallengeGoogle();
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ExternalLogin(string? returnUrl = null) => ChallengeGoogle(returnUrl);

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ExternalRegister(bool acceptedTerms)
    {
        if (!acceptedTerms)
        {
            TempData["ErrorMessage"] = "Bạn cần đồng ý với điều khoản và chính sách bảo mật trước khi đăng ký.";
            return RedirectToAction(nameof(Register));
        }

        return ChallengeGoogle();
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GoogleCallback(string? returnUrl = null)
    {
        var pendingJson = HttpContext.Session.GetString(PendingGoogleRegistrationKey);
        var isPendingSignup = !string.IsNullOrWhiteSpace(pendingJson);
        var external = await HttpContext.AuthenticateAsync(GoogleExternalCookieScheme);
        await HttpContext.SignOutAsync(GoogleExternalCookieScheme);

        if (!external.Succeeded || external.Principal == null)
        {
            if (isPendingSignup) HttpContext.Session.Remove(PendingGoogleRegistrationKey);
            TempData["ErrorMessage"] = "Không nhận được thông tin đăng nhập từ Google. Vui lòng thử lại.";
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
            TempData["ErrorMessage"] = "LifeHub chỉ nhận Gmail @gmail.com đã được Google xác minh.";
            return RedirectToAction(isPendingSignup ? nameof(Register) : nameof(Login));
        }

        GoogleAccountResult result;
        if (isPendingSignup)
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
        HttpContext.Session.Remove(PendingGoogleRegistrationKey);
        TempData["ErrorMessage"] = "Bạn đã hủy hoặc Google chưa thể xác minh tài khoản. Vui lòng thử lại.";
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
            ModelState.AddModelError(
                string.Empty,
                "Email hoặc mật khẩu không chính xác."
            );

            return View(model);
        }

        await SignInUserAsync(user, model.RememberMe);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction("Index", "Dashboard");
    }

    // POST: /Auth/Logout
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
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

    private IActionResult ChallengeGoogle(string? returnUrl = null)
    {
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

