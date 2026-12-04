using LifeHub.BusinessLogicLayer.LifestyleManagement;
using LifeHub.Extensions;
using LifeHub.Models.ViewModels.LifestyleManagement;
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
        return View(await _lifestyleService.GetPlanPageAsync(User.GetUserId(), id, Today));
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
    public async Task<IActionResult> SaveActivity(int? id, string? name, string? category, DateOnly activityDate, int durationMin, string? notes, int? planActivityId, TimeOnly? startTime, string? location)
    {
        var error = await _lifestyleService.SaveActivityAsync(User.GetUserId(), id, name, category, activityDate, durationMin, notes, planActivityId, startTime, location);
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
    public async Task<IActionResult> SavePlan(SavePlanInput input)
    {
        var (planId, error) = await _lifestyleService.SavePlanAsync(User.GetUserId(), input);
        if (error != null)
        {
            TempData["ErrorMessage"] = error;
            return input.Id > 0
                ? RedirectToAction(nameof(Plan), new { id = input.Id })
                : RedirectToAction(nameof(Plan));
        }

        TempData["SuccessMessage"] = input.Id > 0
            ? "Đã cập nhật kế hoạch sinh hoạt."
            : "Đã tạo kế hoạch sinh hoạt mới.";
        return RedirectToAction(nameof(Plan), new { id = planId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyPlan(ApplyPlanInput input)
    {
        var (created, skipped, error) = await _lifestyleService.ApplyPlanAsync(User.GetUserId(), input);
        if (error != null)
        {
            TempData["ErrorMessage"] = error;
            return RedirectToAction(nameof(Plan), new { id = input.PlanId });
        }

        TempData["SuccessMessage"] = created > 0
            ? (skipped > 0
                ? $"Đã thêm {created} mục lịch vào Lịch cá nhân (bỏ qua {skipped} mục đã tồn tại)."
                : $"Đã thêm {created} mục lịch vào Lịch cá nhân.")
            : "Tất cả mục lịch trong khoảng ngày đã chọn đều đã tồn tại (hoặc không khớp ngày thực hiện).";
        return RedirectToAction(nameof(Plan), new { id = input.PlanId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePlan(int id)
    {
        var (isActive, error) = await _lifestyleService.TogglePlanAsync(User.GetUserId(), id);
        if (error != null)
            TempData["ErrorMessage"] = error;
        else
            TempData["SuccessMessage"] = isActive ? "Đã tiếp tục áp dụng kế hoạch." : "Đã tạm dừng kế hoạch.";
        return RedirectToAction(nameof(Plan), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePlan(int id)
    {
        var error = await _lifestyleService.DeletePlanAsync(User.GetUserId(), id);
        if (error != null)
            TempData["ErrorMessage"] = error;
        else
            TempData["SuccessMessage"] = "Đã xóa kế hoạch sinh hoạt.";
        return RedirectToAction(nameof(Plan));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePlanActivity(int planActivityId, DateOnly? date)
    {
        var targetDate = date ?? Today;
        var (completed, error) = await _lifestyleService.TogglePlanActivityAsync(User.GetUserId(), planActivityId, targetDate);
        if (error != null)
            TempData["ErrorMessage"] = error;
        else
            TempData["SuccessMessage"] = completed ? "Đã đánh dấu hoàn thành hoạt động." : "Đã bỏ đánh dấu hoàn thành hoạt động.";
        return BackToCaller(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMetrics(SaveMetricsInput input)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault()
                ?? "Thông tin chỉ số sức khỏe chưa hợp lệ.";
            return RedirectToAction(nameof(Index), new { date = input.LogDate.ToString("yyyy-MM-dd") });
        }

        var error = await _lifestyleService.SaveMetricsAsync(User.GetUserId(), input);
        if (error != null)
            TempData["ErrorMessage"] = error;
        else
            TempData["SuccessMessage"] = "Đã cập nhật chỉ số sức khỏe trong ngày.";
        return RedirectToAction(nameof(Index), new { date = input.LogDate.ToString("yyyy-MM-dd") });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddWater(DateOnly? date, int deltaMl = 250)
    {
        var targetDate = date ?? Today;
        var error = await _lifestyleService.AddWaterAsync(User.GetUserId(), targetDate, deltaMl);
        if (error != null)
            TempData["ErrorMessage"] = error;
        else
            TempData["SuccessMessage"] = $"Đã thêm +{deltaMl} ml nước uống.";
        return RedirectToAction(nameof(Index), new { date = targetDate.ToString("yyyy-MM-dd") });
    }
}
