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

    // Xử lý trang lỗi HTTP thân thiện (404, 403...) khi truy cập nhầm đường dẫn
    [AllowAnonymous]
    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult HttpStatus(int? code)
    {
        var rawCode = code ?? StatusCodes.Status404NotFound;
        var statusCode = rawCode is >= 400 and <= 599 ? rawCode : StatusCodes.Status404NotFound;
        Response.StatusCode = statusCode;

        var feature = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();
        var originalPath = feature?.OriginalPath;

        var isAjax = string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
        var accept = Request.Headers.Accept.ToString();
        if (isAjax || (accept.Contains("application/json", StringComparison.OrdinalIgnoreCase) && !accept.Contains("text/html", StringComparison.OrdinalIgnoreCase)))
        {
            return Json(new
            {
                ok = false,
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
