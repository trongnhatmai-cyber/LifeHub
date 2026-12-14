using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using LifeHub.Models;
using LifeHub.BusinessLogicLayer.SystemManagement;

namespace LifeHub.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction(
                "Index",
                "Dashboard"
            );
        }
        return View("~/Views/Home/Index.cshtml");
    }

    // GET: /Home/Maintenance - trang dành cho người dùng thường khi chế độ bảo trì đang bật (trả mã 503)
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Maintenance([FromServices] SystemSettingsService settings)
    {
        var s = await settings.GetAsync();
        if (!s.IsMaintenanceActive(DateTime.Now)) return RedirectToAction(nameof(Index));

        Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        if (s.MaintenanceEndAt is { } end && end > DateTime.Now)
            Response.Headers.RetryAfter = ((int)(end - DateTime.Now).TotalSeconds).ToString();
        return View(s);
    }

    public IActionResult Features() => View();

    public IActionResult HowItWorks() => View();
    
    public IActionResult Privacy()
    {
        return View();
    }
    public IActionResult Success()
    {
        return View();
    }
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult HttpStatus(int? code)
    {
        var statusCode = code ?? StatusCodes.Status404NotFound;
        Response.StatusCode = statusCode;

        var feature = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();
        var originalPath = feature?.OriginalPath;

        var isAjax = string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)
            || Request.Headers.Accept.Any(a => a != null && a.Contains("application/json", StringComparison.OrdinalIgnoreCase));
        if (isAjax)
        {
            return Json(new
            {
                success = false,
                statusCode,
                message = statusCode == StatusCodes.Status404NotFound
                    ? "Không tìm thấy đường dẫn yêu cầu."
                    : "Không thể xử lý yêu cầu này."
            });
        }

        ViewData["StatusCode"] = statusCode;
        ViewData["RequestedPath"] = originalPath;
        return View("~/Views/Home/NotFound.cshtml");
    }
}
