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
    public async Task<IActionResult> HabitStatistics(int? range, int? month, int? year)
    {
        Page("Thống kê thói quen", "HabitStatistics");
        return View(await _habitService.GetStatisticsAsync(User.GetUserId(), Today, range, month, year));
    }

    private IActionResult BackToCaller(string fallbackAction)
    {
        var referer = Request.Headers.Referer.ToString();
        if (Uri.TryCreate(referer, UriKind.Absolute, out var uri) && string.Equals(uri.Host, Request.Host.Host, StringComparison.OrdinalIgnoreCase))
            return LocalRedirect(uri.PathAndQuery);
        return RedirectToAction(fallbackAction);
    }

    private IActionResult RedirectToLocalHabitPage(string? returnUrl) =>
        !string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : BackToCaller(nameof(HabitTracking));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveHabit(int? id, string? title, string? frequency, int targetPerPeriod, TimeOnly? reminderTime, string? colorCode, int? goalId, bool active = true)
    {
        var error = await _habitService.SaveHabitAsync(User.GetUserId(), id, title, frequency, targetPerPeriod, reminderTime, colorCode, goalId, active);
        if (error == null)
            TempData["SuccessMessage"] = id is > 0 ? "Đã cập nhật thói quen." : "Đã tạo thói quen mới.";
        else
            TempData["ErrorMessage"] = error;
        return BackToCaller(nameof(HabitList));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetHabitActive(int id, bool active, string? returnUrl)
    {
        var error = await _habitService.SetActiveAsync(User.GetUserId(), id, active);
        TempData[error == null ? "SuccessMessage" : "ErrorMessage"] = error ?? (active ? "Đã bật lại thói quen." : "Đã tạm dừng thói quen.");
        return RedirectToLocalHabitPage(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var (ok, active, error) = await _habitService.ToggleActiveAsync(User.GetUserId(), id);
        if (ok)
            TempData["SuccessMessage"] = active ? "Đã bật lại thói quen." : "Đã tạm dừng thói quen.";
        else
            TempData["ErrorMessage"] = error ?? "Không thể đổi trạng thái thói quen.";
        return BackToCaller(nameof(HabitList));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteHabit(int id)
    {
        var error = await _habitService.DeleteHabitAsync(User.GetUserId(), id);
        if (error == null)
            TempData["SuccessMessage"] = "Đã xóa thói quen.";
        else
            TempData["ErrorMessage"] = error;
        return BackToCaller(nameof(HabitList));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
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
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(int habitId, string? checkDate, bool isCompleted)
    {
        var day = DateOnly.TryParse(checkDate, out var parsed) ? parsed : Today;
        var error = await _habitService.CheckInAsync(User.GetUserId(), habitId, day, isCompleted);
        if (error == null)
            TempData["SuccessMessage"] = isCompleted ? "Đã check-in thói quen." : "Đã bỏ đánh dấu check-in.";
        else
            TempData["ErrorMessage"] = error;
        return BackToCaller(nameof(HabitTracking));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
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

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveCheckinNote(int habitId, string? checkDate, int countValue, string? note)
    {
        var day = DateOnly.TryParse(checkDate, out var parsed) ? parsed : Today;
        var error = await _habitService.SaveCheckinNoteAsync(User.GetUserId(), habitId, day, countValue, note);
        if (error == null)
            TempData["SuccessMessage"] = "Đã lưu ghi chú check-in.";
        else
            TempData["ErrorMessage"] = error;
        return BackToCaller(nameof(HabitTracking));
    }
}
