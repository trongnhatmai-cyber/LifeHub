using LifeHub.BusinessLogicLayer.HabitManagement;
using LifeHub.Extensions;
using LifeHub.Models.ViewModels.HabitManagement;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LifeHub.Controllers;

[Authorize]
[AutoValidateAntiforgeryToken]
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

    [HttpPost]
    public async Task<IActionResult> SaveHabit(SaveHabitInput input)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Thông tin thói quen chưa hợp lệ. Hãy kiểm tra tên, tần suất và mục tiêu.";
            return RedirectToAction(nameof(HabitList));
        }

        var isNew = input.Id <= 0;
        var error = await _habitService.SaveAsync(User.GetUserId(), input);
        if (error != null)
        {
            TempData["ErrorMessage"] = error;
            return RedirectToAction(nameof(HabitList));
        }
        TempData["SuccessMessage"] = isNew ? "Đã tạo thói quen." : "Đã cập nhật thói quen.";
        return RedirectToAction(nameof(HabitList));
    }

    [HttpPost]
    public async Task<IActionResult> SetHabitActive(int id, bool active, string? returnUrl)
    {
        var error = await _habitService.SetActiveAsync(User.GetUserId(), id, active);
        TempData[error == null ? "SuccessMessage" : "ErrorMessage"] = error ?? (active ? "Đã bật lại thói quen." : "Đã tạm dừng thói quen.");
        return RedirectToLocalHabitPage(returnUrl);
    }

    [HttpPost]
    public async Task<IActionResult> DeleteHabit(int id)
    {
        var error = await _habitService.DeleteAsync(User.GetUserId(), id);
        TempData[error == null ? "SuccessMessage" : "ErrorMessage"] = error ?? "Đã xóa thói quen và lịch sử check-in.";
        return RedirectToAction(nameof(HabitList));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleCheckIn(HabitCheckInInput input, string? returnUrl)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Thông tin check-in không hợp lệ.";
            return RedirectToLocalHabitPage(returnUrl);
        }
        var error = await _habitService.ToggleCheckInAsync(User.GetUserId(), input, Today);
        TempData[error == null ? "SuccessMessage" : "ErrorMessage"] = error ?? "Đã cập nhật check-in.";
        return RedirectToLocalHabitPage(returnUrl);
    }

    [HttpPost]
    public async Task<IActionResult> SaveCheckIn(HabitCheckInInput input)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Giá trị check-in phải từ 1 đến 1000 và ghi chú tối đa 200 ký tự.";
            return RedirectToAction(nameof(HabitTracking));
        }
        var error = await _habitService.SaveCheckInAsync(User.GetUserId(), input, Today);
        TempData[error == null ? "SuccessMessage" : "ErrorMessage"] = error ?? "Đã lưu check-in.";
        return RedirectToAction(nameof(HabitTracking), new { date = input.CheckDate.ToString("yyyy-MM-dd") });
    }

    private IActionResult RedirectToLocalHabitPage(string? returnUrl) =>
        !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction(nameof(HabitTracking));
}
