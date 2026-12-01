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

namespace LifeHub.Controllers;

[Authorize]
public class AuthController : Controller
{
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

        if (!ModelState.IsValid)
            return View(model);

        if (model.Password.Length < policy.MinPasswordLength)
        {
            ModelState.AddModelError(nameof(model.Password), $"Mật khẩu phải có ít nhất {policy.MinPasswordLength} ký tự");
            return View(model);
        }

        bool registered = await _authService.RegisterAsync(
            model.Email,
            model.Password,
            model.FullName
        );

        if (!registered)
        {
            ModelState.AddModelError(string.Empty, "Không thể tạo tài khoản với thông tin đã cung cấp.");

            return View(model);
        }

        TempData["SuccessMessage"] = "Đăng ký thành công. Vui lòng đăng nhập.";

        return RedirectToAction(nameof(Login));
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

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString())
        };

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults.AuthenticationScheme
        );

        var principal = new ClaimsPrincipal(identity);

        var properties = new AuthenticationProperties
        {
            IsPersistent = model.RememberMe
        };

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            properties
        );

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
}

