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
}
