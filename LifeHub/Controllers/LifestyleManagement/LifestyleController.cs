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

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSleep(SaveSleepInput input)
    {
        var error = ModelState.IsValid
            ? await _lifestyleService.SaveSleepAsync(User.GetUserId(), input)
            : ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Thông tin giấc ngủ chưa hợp lệ.";
        SetResult(error, input.Id > 0 ? "Đã cập nhật giấc ngủ." : "Đã lưu giấc ngủ.");
        return RedirectToAction(nameof(Sleep));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveActivity(SaveActivityInput input)
    {
        var error = ModelState.IsValid
            ? await _lifestyleService.SaveActivityAsync(User.GetUserId(), input)
            : ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Thông tin hoạt động chưa hợp lệ.";
        SetResult(error, input.Id > 0 ? "Đã cập nhật hoạt động." : "Đã lưu hoạt động.");
        return RedirectToAction(nameof(Activity));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePlan(SavePlanInput input)
    {
        var error = ModelState.IsValid
            ? await _lifestyleService.SavePlanAsync(User.GetUserId(), input)
            : ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Thông tin kế hoạch chưa hợp lệ.";
        SetResult(error, input.Id > 0 ? "Đã cập nhật kế hoạch." : "Đã tạo kế hoạch.");
        return RedirectToAction(nameof(Plan), new { id = input.Id > 0 ? input.Id : (int?)null });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePlan(int id)
    {
        var error = await _lifestyleService.SetPlanActiveAsync(User.GetUserId(), id);
        SetResult(error, "Đã cập nhật trạng thái kế hoạch.");
        return RedirectToAction(nameof(Plan), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePlan(int id)
    {
        var error = await _lifestyleService.DeletePlanAsync(User.GetUserId(), id);
        SetResult(error, "Đã xóa kế hoạch.");
        return RedirectToAction(nameof(Plan));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSleep(int id)
    {
        var error = await _lifestyleService.DeleteSleepAsync(User.GetUserId(), id);
        SetResult(error, "Đã xóa bản ghi giấc ngủ.");
        return RedirectToAction(nameof(Sleep));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteActivity(int id)
    {
        var error = await _lifestyleService.DeleteActivityAsync(User.GetUserId(), id);
        SetResult(error, "Đã xóa bản ghi hoạt động.");
        return RedirectToAction(nameof(Activity));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyPlan(ApplyPlanInput input)
    {
        var result = ModelState.IsValid
            ? await _lifestyleService.ApplyPlanAsync(User.GetUserId(), input)
            : (Error: ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault() ?? "Khoảng thời gian chưa hợp lệ.", Created: 0);
        if (result.Error == null) TempData["SuccessMessage"] = $"Đã thêm {result.Created} mục vào lịch cá nhân.";
        else TempData["ErrorMessage"] = result.Error;
        return RedirectToAction(nameof(Plan), new { id = input.PlanId });
    }

    private void SetResult(string? error, string success)
    {
        if (error == null) TempData["SuccessMessage"] = success;
        else TempData["ErrorMessage"] = error;
    }
}
