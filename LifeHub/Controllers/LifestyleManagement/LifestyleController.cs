using System.Globalization;
using System.Text.Json;
using LifeHub.BusinessLogicLayer.AI;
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
    private readonly IAiChatService _aiChatService;

    public LifestyleController(LifestyleService lifestyleService, IAiChatService aiChatService)
    {
        _lifestyleService = lifestyleService;
        _aiChatService = aiChatService;
    }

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

    // POST: /Lifestyle/SuggestHealthPlan
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SuggestHealthPlan([FromBody] SuggestHealthPlanInput? input)
    {
        if (input == null)
        {
            return BadRequest(new { success = false, message = "Dữ liệu yêu cầu gợi ý không hợp lệ." });
        }

        if (!ModelState.IsValid)
        {
            var err = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault()
                ?? "Thông tin nhập chưa hợp lệ. Vui lòng kiểm tra lại.";
            return BadRequest(new { success = false, message = err });
        }

        var goalLabel = input.GoalType switch
        {
            "lose_weight" => "Giảm cân lành mạnh",
            "gain_muscle" => "Tăng cân / Tăng cơ",
            "healthy_living" => "Ngủ ngon & Sống lành mạnh",
            _ => "Giữ cân & Duy trì vóc dáng"
        };

        var userId = User.GetUserId();
        var ctx = await _lifestyleService.GetHealthSuggestionContextAsync(userId, Today);
        var vi = new CultureInfo("vi-VN");

        var prompt = $@"Bạn là chuyên gia dinh dưỡng và huấn luyện viên lối sống tại Việt Nam. Hãy DÙNG KIẾN THỨC THỰC TẾ BÊN NGOÀI (giá cả món ăn phổ biến tại Việt Nam, hàm lượng calo tham khảo, thói quen vận động khoa học) để ĐỀ XUẤT (chỉ gợi ý để người dùng tham khảo, KHÔNG khẳng định thay thế bác sĩ) một thực đơn 1 ngày và lịch sinh hoạt/vận động phù hợp cho người dùng sau:

THÔNG TIN NGƯỜI DÙNG:
- Mục tiêu: {goalLabel}
- Chiều cao: {(input.HeightCm.HasValue ? input.HeightCm.Value.ToString("0.#", CultureInfo.InvariantCulture) + " cm" : "Chưa cung cấp")}
- Cân nặng hiện tại: {(input.CurrentWeightKg.HasValue ? input.CurrentWeightKg.Value.ToString("0.#", CultureInfo.InvariantCulture) + " kg" : (ctx.LatestWeightKg.HasValue ? ctx.LatestWeightKg.Value.ToString("0.#", CultureInfo.InvariantCulture) + " kg" : "Chưa cung cấp"))}
- Cân nặng mục tiêu: {(input.TargetWeightKg.HasValue ? input.TargetWeightKg.Value.ToString("0.#", CultureInfo.InvariantCulture) + " kg" : "Không đặt cụ thể")}
- Giấc ngủ trung bình 7 ngày gần đây: {(ctx.AvgSleepHours7d.HasValue ? ctx.AvgSleepHours7d.Value.ToString("0.0", CultureInfo.InvariantCulture) + " giờ/ngày" : "Chưa có dữ liệu")}
- Vận động trung bình 7 ngày gần đây: {ctx.AvgActivityMinutes7d} phút/ngày
- NGÂN SÁCH ĂN UỐNG TỐI ĐA MỖI NGÀY: {input.DailyFoodBudgetVnd.ToString("N0", vi)} VNĐ ({input.DailyFoodBudgetVnd.ToString("0", CultureInfo.InvariantCulture)} VND)
- Ghi chú / dị ứng / sở thích: {(string.IsNullOrWhiteSpace(input.NotesOrAllergies) ? "Không có" : input.NotesOrAllergies.Trim())}

YÊU CẦU NGHIÊM NGẶT:
1. Tổng chi phí dự kiến của các bữa ăn (estimatedDailyCostVnd) BẮT BUỘC nhỏ hơn hoặc bằng {input.DailyFoodBudgetVnd.ToString("0", CultureInfo.InvariantCulture)} VNĐ và tổng hợp đúng từ các món trong meals.
2. Gồm 3–4 bữa (Sáng, Trưa, Tối, và Bữa phụ nếu ngân sách cho phép) dùng món ăn Việt Nam quen thuộc, dễ tìm, giá hợp lý.
3. Gồm 3–5 hoạt động sinh hoạt/vận động phù hợp mục tiêu và thể trạng (giờ dạng HH:mm, thời lượng phút từ 10 đến 120).
4. CHỈ TRẢ VỀ DUY NHẤT MỘT JSON HỢP LỆ (không thêm markdown, không giải thích ngoài JSON) theo đúng schema:
{{
  ""planTitle"": ""string (tối đa 100 ký tự)"",
  ""dailyCalories"": 1800,
  ""estimatedDailyCostVnd"": 75000,
  ""budgetNote"": ""string ngắn gọn nhận xét mức chi phí so với ngân sách"",
  ""meals"": [
    {{ ""mealType"": ""Bữa sáng"", ""dishName"": ""string"", ""portion"": ""string"", ""calories"": 450, ""estimatedCostVnd"": 20000 }}
  ],
  ""activities"": [
    {{ ""name"": ""string (tối đa 90 ký tự)"", ""time"": ""06:30"", ""durationMinutes"": 30, ""notes"": ""string"" }}
  ],
  ""safetyDisclaimer"": ""Các thông số calo và giá tiền chỉ mang tính ước lượng tham khảo theo mặt bằng phổ biến, không thay thế tư vấn y khoa chuyên môn.""
}}";

        try
        {
            var rawReply = await _aiChatService.GenerateReplyAsync(prompt);
            var jsonText = ExtractJsonObject(rawReply);
            var parsed = JsonSerializer.Deserialize<HealthPlanSuggestionResult>(jsonText, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });

            if (parsed == null || (parsed.Meals.Count == 0 && parsed.Activities.Count == 0))
            {
                return StatusCode(502, new { success = false, message = "AI phản hồi chưa đúng định dạng thực đơn/hoạt động. Vui lòng thử lại." });
            }

            if (string.IsNullOrWhiteSpace(parsed.PlanTitle))
            {
                parsed.PlanTitle = $"Kế hoạch {goalLabel}";
            }
            if (string.IsNullOrWhiteSpace(parsed.SafetyDisclaimer))
            {
                parsed.SafetyDisclaimer = "Thông số calo và giá món ăn là ước lượng tham khảo từ dữ liệu bên ngoài, không thay thế tư vấn y khoa và không tự động trừ tiền ví.";
            }

            return Ok(new { success = true, suggestion = parsed });
        }
        catch (AiConfigurationException ex)
        {
            return StatusCode(503, new { success = false, message = ex.Message });
        }
        catch (AiServiceException ex)
        {
            return StatusCode(502, new { success = false, message = $"Không thể kết nối dịch vụ AI: {ex.Message}" });
        }
        catch (TaskCanceledException)
        {
            return StatusCode(504, new { success = false, message = "Yêu cầu gợi ý AI bị quá thời gian chờ. Vui lòng thử lại." });
        }
        catch (JsonException)
        {
            return StatusCode(502, new { success = false, message = "Không thể đọc cấu trúc JSON gợi ý từ AI. Vui lòng bấm thử lại." });
        }
    }

    // POST: /Lifestyle/ApplySuggestedPlan
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplySuggestedPlan([FromBody] ApplySuggestedPlanInput? input)
    {
        if (input == null)
        {
            return BadRequest(new { success = false, message = "Dữ liệu áp dụng kế hoạch không hợp lệ." });
        }

        if (!ModelState.IsValid)
        {
            var err = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault()
                ?? "Thông tin kế hoạch chưa hợp lệ.";
            return BadRequest(new { success = false, message = err });
        }

        var (planId, error) = await _lifestyleService.ApplySuggestedHealthPlanAsync(User.GetUserId(), input);
        if (error != null)
        {
            return BadRequest(new { success = false, message = error });
        }

        TempData["SuccessMessage"] = "Đã tạo Kế hoạch sinh hoạt từ gợi ý AI (không trừ tiền trong Ví).";
        return Ok(new
        {
            success = true,
            planId,
            message = "Đã áp dụng các hoạt động vào Kế hoạch sinh hoạt.",
            redirectUrl = Url.Action(nameof(Plan), new { id = planId })
        });
    }

    private static string ExtractJsonObject(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var trimmed = raw.Trim();
        if (trimmed.StartsWith("```"))
        {
            var firstNewLine = trimmed.IndexOf('\n');
            if (firstNewLine >= 0) trimmed = trimmed[(firstNewLine + 1)..];
            var lastFence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (lastFence >= 0) trimmed = trimmed[..lastFence];
            trimmed = trimmed.Trim();
        }
        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        return start >= 0 && end > start ? trimmed[start..(end + 1)] : trimmed;
    }
}
