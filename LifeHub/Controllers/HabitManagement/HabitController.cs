using LifeHub.BusinessLogicLayer.HabitManagement;
using LifeHub.Extensions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers;

[Authorize]
public sealed class HabitController : Controller
{
    private readonly HabitService _habitService;

    public HabitController(HabitService habitService) => _habitService = habitService;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Today);

    private void Page(string title, string activePage)
    {
        ViewData["Title"] = title;
        ViewData["ActivePage"] = activePage;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        Page("Tổng quan thói quen", "HabitOverview");
        return View(await _habitService.GetOverviewAsync(User.GetUserId(), Today));
    }

    [HttpGet]
    public async Task<IActionResult> HabitList(string? status, string? frequency, string? sort, string? q)
    {
        Page("Danh sách thói quen", "HabitList");
        return View(await _habitService.GetListAsync(User.GetUserId(), Today, status, frequency, sort, q));
    }

    [HttpGet]
    public async Task<IActionResult> HabitTracking(string? date)
    {
        Page("Theo dõi thói quen", "HabitTracking");
        return View(await _habitService.GetTrackingAsync(User.GetUserId(), Today, date));
    }

    [HttpGet]
    public async Task<IActionResult> HabitStreak()
    {
        Page("Chuỗi duy trì", "HabitStatistics");
        return View(await _habitService.GetStreakAsync(User.GetUserId(), Today));
    }

    [HttpGet]
    public async Task<IActionResult> HabitStatistics(int? range)
    {
        Page("Thống kê thói quen", "HabitStatistics");
        return View(await _habitService.GetStatisticsAsync(User.GetUserId(), Today, range));
    }
}
