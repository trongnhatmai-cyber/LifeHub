using LifeHub.BusinessLogicLayer.LifestyleManagement;
using LifeHub.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers;

[Authorize]
public sealed class LifestyleController : Controller
{
    private readonly LifestyleService _lifestyleService;

    public LifestyleController(LifestyleService lifestyleService) => _lifestyleService = lifestyleService;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    private void Page(string title, string activePage)
    {
        ViewData["Title"] = title;
        ViewData["ActivePage"] = activePage;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? date)
    {
        Page("Sinh hoạt cá nhân", "LifestyleOverview");
        var today = Today;
        var selectedDate = DateOnly.TryParse(date, out var parsed) && parsed <= today.AddDays(14) ? parsed : today;
        return View(await _lifestyleService.GetOverviewAsync(User.GetUserId(), selectedDate, today));
    }

    [HttpGet]
    public async Task<IActionResult> Sleep(string? range)
    {
        Page("Giấc ngủ", "LifestyleSleep");
        return View(await _lifestyleService.GetSleepPageAsync(User.GetUserId(), Today, range));
    }

    [HttpGet]
    public async Task<IActionResult> Activity(string? range, string? category)
    {
        Page("Hoạt động thể chất", "LifestyleActivity");
        return View(await _lifestyleService.GetActivityPageAsync(User.GetUserId(), Today, range, category));
    }

    [HttpGet]
    public async Task<IActionResult> Plan(int? id)
    {
        Page("Kế hoạch sinh hoạt", "LifestylePlan");
        return View(await _lifestyleService.GetPlanPageAsync(id));
    }

    private IActionResult BackToCaller(string fallbackAction)
    {
        var referer = Request.Headers.Referer.ToString();
        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) && string.Equals(uri.Host, Request.Host.Host, StringComparison.OrdinalIgnoreCase))
            return LocalRedirect(uri.PathAndQuery);
        return RedirectToAction(fallbackAction);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSleep(int? id, DateOnly sleepDate, TimeOnly bedTime, TimeOnly wakeTime, int? sleepQuality, string? notes)
    {
        var error = await _lifestyleService.SaveSleepAsync(User.GetUserId(), id, sleepDate, bedTime, wakeTime, sleepQuality, notes);
        if (error == null)
            TempData["SuccessMessage"] = id is > 0 ? "Đã cập nhật bản ghi giấc ngủ." : "Đã ghi nhận giấc ngủ.";
        else
            TempData["ErrorMessage"] = error;
        return BackToCaller(nameof(Sleep));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSleep(int id)
    {
        var error = await _lifestyleService.DeleteSleepAsync(User.GetUserId(), id);
        if (error == null)
            TempData["SuccessMessage"] = "Đã xóa bản ghi giấc ngủ.";
        else
            TempData["ErrorMessage"] = error;
        return BackToCaller(nameof(Sleep));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveActivity(int? id, string? name, string? category, DateOnly activityDate, int durationMin, string? notes)
    {
        var error = await _lifestyleService.SaveActivityAsync(User.GetUserId(), id, name, category, activityDate, durationMin, notes);
        if (error == null)
            TempData["SuccessMessage"] = id is > 0 ? "Đã cập nhật hoạt động thể chất." : "Đã ghi nhận hoạt động thể chất.";
        else
            TempData["ErrorMessage"] = error;
        return BackToCaller(nameof(Activity));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteActivity(int id)
    {
        var error = await _lifestyleService.DeleteActivityAsync(User.GetUserId(), id);
        if (error == null)
            TempData["SuccessMessage"] = "Đã xóa hoạt động thể chất.";
        else
            TempData["ErrorMessage"] = error;
        return BackToCaller(nameof(Activity));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SavePlan()
    {
        TempData["ErrorMessage"] = "Cơ sở dữ liệu hiện tại chưa có bảng lưu Kế hoạch sinh hoạt.";
        return RedirectToAction(nameof(Plan));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ApplyPlan()
    {
        TempData["ErrorMessage"] = "Cơ sở dữ liệu hiện tại chưa có bảng lưu Kế hoạch sinh hoạt.";
        return RedirectToAction(nameof(Plan));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult TogglePlan()
    {
        TempData["ErrorMessage"] = "Cơ sở dữ liệu hiện tại chưa có bảng lưu Kế hoạch sinh hoạt.";
        return RedirectToAction(nameof(Plan));
    }
}
