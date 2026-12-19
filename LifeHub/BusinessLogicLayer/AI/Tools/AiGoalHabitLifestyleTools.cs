using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using LifeHub.Models.GoalManagement;
using LifeHub.Models.SystemManagement;
using LifeHub.Models.ViewModels.GoalManagement;
using LifeHub.Models.ViewModels.HabitManagement;
using LifeHub.Models.ViewModels.LifestyleManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.AI;

public sealed partial class AiAssistantToolService
{
    private IEnumerable<AiToolDeclaration> GetGoalHabitLifestyleToolDeclarations() => new AiToolDeclaration[]
    {
        new(
            "create_goal",
            "Tạo một Mục tiêu (Goal) mới trong phân hệ Mục tiêu.",
            new
            {
                type = "object",
                properties = new
                {
                    title = new { type = "string", description = "Tên mục tiêu (tối đa 200 ký tự)." },
                    description = new { type = "string", description = "Mô tả chi tiết." },
                    category = new { type = "string", @enum = new[] { "study", "career", "health", "finance", "personal" }, description = "Lĩnh vực mục tiêu." },
                    goal_type = new { type = "string", @enum = new[] { "short", "long" }, description = "Ngắn hạn (short) hoặc dài hạn (long)." },
                    target_date = new { type = "string", description = "Ngày mục tiêu hoàn thành yyyy-MM-dd." }
                },
                required = new[] { "title" }
            }),

        new(
            "update_goal",
            "Cập nhật tên, lĩnh vực, loại, trạng thái (active/paused/completed), hạn mục tiêu hoặc mô tả của một Goal hiện có.",
            new
            {
                type = "object",
                properties = new
                {
                    goal_id = new { type = "integer", description = "ID mục tiêu." },
                    title_keyword = new { type = "string", description = "Từ khóa tên mục tiêu." },
                    new_title = new { type = "string", description = "Tên mục tiêu mới." },
                    category = new { type = "string", @enum = new[] { "study", "career", "health", "finance", "personal" }, description = "Lĩnh vực mới." },
                    goal_type = new { type = "string", @enum = new[] { "short", "long" }, description = "Ngắn hạn (short) hoặc dài hạn (long)." },
                    status = new { type = "string", @enum = new[] { "active", "paused", "completed" }, description = "Trạng thái mới." },
                    target_date = new { type = "string", description = "Ngày đích mới yyyy-MM-dd." },
                    description = new { type = "string", description = "Mô tả mới." }
                }
            }),

        new(
            "delete_goal",
            "Xóa một Mục tiêu (Goal) và các Key Result bên trong.",
            new
            {
                type = "object",
                properties = new
                {
                    goal_id = new { type = "integer", description = "ID mục tiêu." },
                    title_keyword = new { type = "string", description = "Từ khóa tên mục tiêu." }
                }
            }),

        new(
            "update_key_result",
            "Sửa tên, giá trị đích hoặc đơn vị đo của một Key Result.",
            new
            {
                type = "object",
                properties = new
                {
                    key_result_id = new { type = "integer", description = "ID Key Result." },
                    title_keyword = new { type = "string", description = "Từ khóa tên Key Result." },
                    new_title = new { type = "string", description = "Tên mới." },
                    target_value = new { type = "number", description = "Giá trị đích mới (> 0)." },
                    unit = new { type = "string", description = "Đơn vị đo mới." }
                }
            }),

        new(
            "delete_key_result",
            "Xóa một Key Result khỏi mục tiêu (tự động tính lại % mục tiêu cha).",
            new
            {
                type = "object",
                properties = new
                {
                    key_result_id = new { type = "integer", description = "ID Key Result." },
                    title_keyword = new { type = "string", description = "Từ khóa tên Key Result." }
                }
            }),

        new(
            "create_key_result",
            "Thêm một Kết quả then chốt (Key Result) gắn vào Mục tiêu hiện có.",
            new
            {
                type = "object",
                properties = new
                {
                    goal_id = new { type = "integer", description = "ID mục tiêu cha." },
                    goal_keyword = new { type = "string", description = "Từ khóa tên mục tiêu cha nếu chưa biết ID." },
                    title = new { type = "string", description = "Tên Key Result (VD: Đọc xong 10 cuốn sách)." },
                    target_value = new { type = "number", description = "Giá trị đích (> 0)." },
                    current_value = new { type = "number", description = "Giá trị hiện tại (mặc định 0)." },
                    unit = new { type = "string", description = "Đơn vị đo (cuốn, giờ, %, bài...)." }
                },
                required = new[] { "title", "target_value" }
            }),

        new(
            "update_key_result_progress",
            "Cập nhật tiến độ hiện tại của một Key Result (tự động tính lại % hoàn thành của Mục tiêu cha).",
            new
            {
                type = "object",
                properties = new
                {
                    key_result_id = new { type = "integer", description = "ID Key Result." },
                    title_keyword = new { type = "string", description = "Từ khóa tên Key Result nếu chưa biết ID." },
                    current_value = new { type = "number", description = "Giá trị tiến độ mới." }
                },
                required = new[] { "current_value" }
            }),

        new(
            "create_habit",
            "Tạo một thói quen (Habit) mới để theo dõi hằng ngày/tuần/tháng.",
            new
            {
                type = "object",
                properties = new
                {
                    title = new { type = "string", description = "Tên thói quen (tối đa 150 ký tự)." },
                    frequency = new { type = "string", @enum = new[] { "daily", "weekly", "monthly" }, description = "Tần suất lặp (mặc định daily)." },
                    target_per_period = new { type = "integer", description = "Số lần mục tiêu mỗi kỳ (1-31)." },
                    reminder_time = new { type = "string", description = "Giờ nhắc nhở HH:mm." }
                },
                required = new[] { "title" }
            }),

        new(
            "checkin_habit",
            "Đánh dấu check-in hoàn thành một thói quen cho ngày hôm nay.",
            new
            {
                type = "object",
                properties = new
                {
                    habit_id = new { type = "integer", description = "ID thói quen." },
                    title_keyword = new { type = "string", description = "Từ khóa tên thói quen." }
                }
            }),

        new(
            "update_habit_status",
            "Bật lại hoặc tạm dừng một thói quen.",
            new
            {
                type = "object",
                properties = new
                {
                    habit_id = new { type = "integer", description = "ID thói quen." },
                    title_keyword = new { type = "string", description = "Từ khóa tên thói quen." },
                    active = new { type = "boolean", description = "True = đang bật, False = tạm dừng." }
                },
                required = new[] { "active" }
            }),

        new(
            "log_lifestyle",
            "Ghi nhận dữ liệu Lối sống & Sức khỏe trong ngày: giấc ngủ (bed_time, wake_time), hoạt động thể chất (activity_name, duration_minutes), uống thêm nước (water_add_ml), cân nặng (weight_kg) hoặc tâm trạng (mood_rate 1-5).",
            new
            {
                type = "object",
                properties = new
                {
                    log_date = new { type = "string", description = "Ngày ghi nhận yyyy-MM-dd (mặc định hôm nay)." },
                    bed_time = new { type = "string", description = "Giờ đi ngủ HH:mm (dùng cùng wake_time)." },
                    wake_time = new { type = "string", description = "Giờ thức dậy HH:mm (dùng cùng bed_time)." },
                    sleep_quality = new { type = "integer", description = "Chất lượng giấc ngủ từ 1 đến 5." },
                    activity_name = new { type = "string", description = "Tên hoạt động vận động (VD: Chạy bộ, Gym)." },
                    duration_minutes = new { type = "integer", description = "Thời lượng vận động (phút)." },
                    water_add_ml = new { type = "integer", description = "Lượng nước uống thêm (ml, tối đa 2000 mỗi lần)." },
                    weight_kg = new { type = "number", description = "Cân nặng (kg, 20-300)." },
                    mood_rate = new { type = "integer", description = "Tâm trạng từ 1 (rất tệ) đến 5 (rất tốt)." },
                    notes = new { type = "string", description = "Ghi chú thêm." }
                }
            }),

        new(
            "create_lifestyle_plan",
            "Tạo kế hoạch sinh hoạt (Lifestyle Plan) gồm các hoạt động hằng ngày/tuần.",
            new
            {
                type = "object",
                properties = new
                {
                    name = new { type = "string", description = "Tên kế hoạch sinh hoạt (tối đa 120 ký tự)." },
                    description = new { type = "string", description = "Mô tả kế hoạch." },
                    start_date = new { type = "string", description = "Ngày bắt đầu yyyy-MM-dd (mặc định hôm nay)." },
                    end_date = new { type = "string", description = "Ngày kết thúc yyyy-MM-dd (tùy chọn)." },
                    frequency = new { type = "string", @enum = new[] { "daily", "weekly", "custom" }, description = "Tần suất (mặc định daily)." },
                    activity_name = new { type = "string", description = "Tên hoạt động chính trong kế hoạch." },
                    activity_time = new { type = "string", description = "Giờ thực hiện HH:mm (mặc định 07:00)." },
                    duration_minutes = new { type = "integer", description = "Thời lượng hoạt động (phút, mặc định 30)." },
                    reminder_minutes = new { type = "integer", description = "Số phút nhắc trước hoạt động (VD: 5, 15, 30; mặc định 0 = không nhắc)." },
                    days = new { type = "array", items = new { type = "integer" }, description = "Danh sách các thứ trong tuần lặp lại (0=CN, 1=T2 .. 6=T7; mặc định cả tuần)." }
                },
                required = new[] { "name", "activity_name" }
            }),

        new(
            "update_habit",
            "Chỉnh sửa tên, tần suất, mục tiêu mỗi kỳ hoặc giờ nhắc nhở của một Thói quen.",
            new
            {
                type = "object",
                properties = new
                {
                    habit_id = new { type = "integer", description = "ID thói quen." },
                    title_keyword = new { type = "string", description = "Từ khóa tên thói quen." },
                    new_title = new { type = "string", description = "Tên mới." },
                    frequency = new { type = "string", @enum = new[] { "daily", "weekly", "monthly" }, description = "Tần suất mới." },
                    target_per_period = new { type = "integer", description = "Số lần mục tiêu mỗi kỳ (1-31)." },
                    reminder_time = new { type = "string", description = "Giờ nhắc nhở mới HH:mm (truyền chuỗi rỗng để tắt nhắc)." }
                }
            }),

        new(
            "delete_habit",
            "Xóa một Thói quen và lịch sử check-in liên quan.",
            new
            {
                type = "object",
                properties = new
                {
                    habit_id = new { type = "integer", description = "ID thói quen." },
                    title_keyword = new { type = "string", description = "Từ khóa tên thói quen." }
                }
            }),

        new(
            "update_lifestyle_plan",
            "Sửa tên, mô tả, ngày bắt đầu/kết thúc, tần suất hoặc bật/tắt một Kế hoạch sinh hoạt.",
            new
            {
                type = "object",
                properties = new
                {
                    plan_id = new { type = "integer", description = "ID kế hoạch." },
                    name_keyword = new { type = "string", description = "Tên kế hoạch hiện tại." },
                    new_name = new { type = "string", description = "Tên kế hoạch mới." },
                    description = new { type = "string", description = "Mô tả mới." },
                    start_date = new { type = "string", description = "Ngày bắt đầu mới yyyy-MM-dd." },
                    end_date = new { type = "string", description = "Ngày kết thúc mới yyyy-MM-dd." },
                    frequency = new { type = "string", @enum = new[] { "daily", "weekly", "custom" }, description = "Tần suất mới." },
                    is_active = new { type = "boolean", description = "True = đang bật, False = tạm dừng." }
                }
            }),

        new(
            "delete_lifestyle_plan",
            "Xóa một Kế hoạch sinh hoạt khỏi phân hệ Lối sống.",
            new
            {
                type = "object",
                properties = new
                {
                    plan_id = new { type = "integer", description = "ID kế hoạch." },
                    name_keyword = new { type = "string", description = "Tên kế hoạch." }
                }
            }),

        new(
            "get_lifestyle_summary",
            "Đọc tổng hợp dữ liệu Lối sống (giấc ngủ trung bình 7 ngày, vận động, lượng nước uống, tâm trạng hôm nay).",
            new { type = "object", properties = new { } })
    };

    private async Task<Goal?> ResolveGoalAsync(int userId, JsonElement args)
    {
        var id = GetInt(args, "goal_id");
        if (id.HasValue && id.Value > 0)
            return await _context.Goals.FirstOrDefaultAsync(g => g.Id == id.Value && g.UserId == userId);
        var kw = (GetString(args, "title_keyword") ?? GetString(args, "goal_keyword"))?.Trim();
        if (string.IsNullOrWhiteSpace(kw)) return null;
        var goals = await _context.Goals.Where(g => g.UserId == userId).OrderByDescending(g => g.Id).ToListAsync();
        return goals.FirstOrDefault(g => g.Title.Contains(kw, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<object> CreateGoalAsync(int userId, JsonElement args)
    {
        var title = (GetString(args, "title") ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 200)
            return Fail("Tên mục tiêu phải từ 1 đến 200 ký tự.");

        var cat = (GetString(args, "category") ?? "personal").Trim().ToLowerInvariant();
        if (!GoalCategories.Labels.ContainsKey(cat)) cat = "personal";

        var goalType = (GetString(args, "goal_type") ?? "short").Trim().ToLowerInvariant();
        if (goalType is not ("short" or "long")) goalType = "short";

        DateOnly? targetDate = null;
        var targetRaw = GetString(args, "target_date");
        if (!string.IsNullOrWhiteSpace(targetRaw))
        {
            if (!TryParseDate(targetRaw, out var parsed))
                return Fail("Ngày mục tiêu không hợp lệ (cần yyyy-MM-dd).");
            targetDate = parsed;
        }

        var goal = new Goal
        {
            UserId = userId,
            Title = title,
            Description = GetString(args, "description")?.Trim(),
            Category = cat,
            GoalType = goalType,
            StartDate = DateOnly.FromDateTime(DateTime.Today),
            TargetDate = targetDate,
            Status = GoalStatusKeys.Active,
            ProgressPercent = 0,
            IsCompleted = false,
            CreatedAt = DateTime.Now
        };
        _context.Goals.Add(goal);
        await _context.SaveChangesAsync();

        _context.SystemLogs.Add(new SystemLog
        {
            UserId = userId,
            Action = "goal_progress",
            Details = $"[goal:{goal.Id}] 0%",
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();

        return Ok(new
        {
            goalId = goal.Id,
            title = goal.Title,
            category = GoalCategories.Label(cat),
            targetDate = goal.TargetDate?.ToString("dd/MM/yyyy"),
            url = "/Goal/GoalList"
        });
    }

    private async Task<object> UpdateGoalAsync(int userId, JsonElement args)
    {
        var goal = await ResolveGoalAsync(userId, args);
        if (goal == null) return Fail("Không tìm thấy mục tiêu cần cập nhật.");

        var newTitle = GetString(args, "new_title")?.Trim();
        if (newTitle != null)
        {
            if (newTitle.Length is < 1 or > 200) return Fail("Tên mục tiêu phải từ 1 đến 200 ký tự.");
            goal.Title = newTitle;
        }

        var cat = GetString(args, "category")?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(cat) && GoalCategories.Labels.ContainsKey(cat)) goal.Category = cat;

        var gType = GetString(args, "goal_type")?.Trim().ToLowerInvariant();
        if (gType is "short" or "long") goal.GoalType = gType;

        var status = GetString(args, "status")?.Trim().ToLowerInvariant();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (status is not (GoalStatusKeys.Active or GoalStatusKeys.Paused or GoalStatusKeys.Completed))
                return Fail("Trạng thái mục tiêu phải là active, paused hoặc completed.");
            goal.Status = status;
            goal.IsCompleted = status == GoalStatusKeys.Completed;
            if (goal.IsCompleted) goal.ProgressPercent = 100;
        }

        var targetRaw = GetString(args, "target_date");
        if (!string.IsNullOrWhiteSpace(targetRaw))
        {
            if (!TryParseDate(targetRaw, out var parsed)) return Fail("Ngày đích mới không hợp lệ.");
            goal.TargetDate = parsed;
        }

        var desc = GetString(args, "description")?.Trim();
        if (desc != null) goal.Description = desc.Length == 0 ? null : desc;

        await _context.SaveChangesAsync();
        if (goal.IsCompleted) await _achievements.EvaluateAsync(userId);

        return Ok(new
        {
            goalId = goal.Id,
            title = goal.Title,
            status = goal.Status,
            progressPercent = goal.ProgressPercent,
            url = "/Goal/GoalList"
        });
    }

    private async Task<object> CreateKeyResultAsync(int userId, JsonElement args)
    {
        var goal = await ResolveGoalAsync(userId, args);
        if (goal == null) return Fail("Không tìm thấy mục tiêu cha để gắn Key Result.");

        var title = (GetString(args, "title") ?? string.Empty).Trim();
        var target = GetDecimal(args, "target_value") ?? 0m;
        var current = Math.Max(0m, GetDecimal(args, "current_value") ?? 0m);
        if (title.Length is < 1 or > 200) return Fail("Tên Key Result phải từ 1 đến 200 ký tự.");
        if (target <= 0) return Fail("Giá trị đích của Key Result phải lớn hơn 0.");

        var kr = new KeyResult
        {
            GoalId = goal.Id,
            Title = title,
            TargetValue = target,
            CurrentValue = current,
            Unit = GetString(args, "unit")?.Trim(),
            IsCompleted = current >= target
        };
        _context.KeyResults.Add(kr);
        await _context.SaveChangesAsync();
        await RefreshGoalProgressAsync(goal, userId);

        return Ok(new
        {
            keyResultId = kr.Id,
            goalId = goal.Id,
            goalTitle = goal.Title,
            title = kr.Title,
            progressPercent = goal.ProgressPercent,
            url = "/Goal/GoalProgress"
        });
    }

    private async Task<object> UpdateKeyResultProgressAsync(int userId, JsonElement args)
    {
        var krId = GetInt(args, "key_result_id");
        var kw = GetString(args, "title_keyword")?.Trim();

        KeyResult? kr = null;
        if (krId.HasValue && krId.Value > 0)
        {
            kr = await _context.KeyResults.FirstOrDefaultAsync(k =>
                k.Id == krId.Value && _context.Goals.Any(g => g.Id == k.GoalId && g.UserId == userId));
        }
        else if (!string.IsNullOrWhiteSpace(kw))
        {
            var list = await _context.KeyResults
                .Where(k => _context.Goals.Any(g => g.Id == k.GoalId && g.UserId == userId))
                .ToListAsync();
            kr = list.FirstOrDefault(k => k.Title.Contains(kw, StringComparison.OrdinalIgnoreCase));
        }
        if (kr == null) return Fail("Không tìm thấy Key Result cần cập nhật.");

        var newVal = GetDecimal(args, "current_value");
        if (!newVal.HasValue || newVal.Value < 0)
            return Fail("Giá trị tiến độ mới phải >= 0.");

        kr.CurrentValue = newVal.Value;
        kr.IsCompleted = kr.TargetValue > 0 && kr.CurrentValue >= kr.TargetValue;
        await _context.SaveChangesAsync();

        var goal = await _context.Goals.FirstAsync(g => g.Id == kr.GoalId);
        await RefreshGoalProgressAsync(goal, userId);

        return Ok(new
        {
            keyResultId = kr.Id,
            title = kr.Title,
            currentValue = kr.CurrentValue,
            targetValue = kr.TargetValue,
            unit = kr.Unit,
            goalTitle = goal.Title,
            goalProgressPercent = goal.ProgressPercent,
            url = "/Goal/GoalProgress"
        });
    }

    private async Task RefreshGoalProgressAsync(Goal goal, int userId)
    {
        var results = await _context.KeyResults.Where(k => k.GoalId == goal.Id).ToListAsync();
        goal.ProgressPercent = results.Count == 0
            ? (goal.IsCompleted ? 100 : 0)
            : (int)Math.Round(results.Average(k => k.TargetValue <= 0 ? 0 : Math.Clamp((double)((k.CurrentValue ?? 0) / k.TargetValue * 100m), 0, 100)));
        if (results.Count > 0 && results.All(k => k.IsCompleted))
        {
            goal.ProgressPercent = 100;
            goal.IsCompleted = true;
            goal.Status = GoalStatusKeys.Completed;
        }
        _context.SystemLogs.Add(new SystemLog
        {
            UserId = userId,
            Action = "goal_progress",
            Details = $"[goal:{goal.Id}] {Math.Clamp(goal.ProgressPercent, 0, 100)}%",
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();
        if (goal.IsCompleted) await _achievements.EvaluateAsync(userId);
    }

    private async Task<object> CreateHabitAsync(int userId, JsonElement args)
    {
        var title = (GetString(args, "title") ?? string.Empty).Trim();
        var freq = HabitFrequency.Normalize(GetString(args, "frequency"));
        var target = Math.Clamp(GetInt(args, "target_per_period") ?? 1, 1, 31);

        TimeOnly? reminder = null;
        var reminderRaw = GetString(args, "reminder_time");
        if (!string.IsNullOrWhiteSpace(reminderRaw) && TryParseTime(reminderRaw, out var parsedTime))
            reminder = parsedTime;

        var error = await _habitService.SaveAsync(userId, new SaveHabitInput
        {
            Title = title,
            Frequency = freq,
            TargetPerPeriod = target,
            ReminderTime = reminder,
            ColorCode = "#4f46e5",
            Active = true
        });
        if (error != null) return Fail(error);

        return Ok(new { title, frequency = freq, targetPerPeriod = target, url = "/Habit" });
    }

    private async Task<int?> ResolveHabitIdAsync(int userId, JsonElement args, bool activeOnly)
    {
        var habitId = GetInt(args, "habit_id");
        if (habitId.HasValue && habitId.Value > 0) return habitId;
        var keyword = GetString(args, "title_keyword")?.Trim();
        if (string.IsNullOrWhiteSpace(keyword)) return null;
        var query = _context.Habits.AsNoTracking().Where(h => h.UserId == userId);
        if (activeOnly) query = query.Where(h => h.Active);
        var habits = await query.ToListAsync();
        return habits.FirstOrDefault(h => h.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase))?.Id;
    }

    private async Task<object> CheckInHabitAsync(int userId, JsonElement args)
    {
        var habitId = await ResolveHabitIdAsync(userId, args, activeOnly: true);
        if (!habitId.HasValue) return Fail("Không tìm thấy thói quen đang bật phù hợp để check-in.");

        var today = DateOnly.FromDateTime(DateTime.Today);
        var error = await _habitService.ToggleCheckInAsync(userId, new HabitCheckInInput
        {
            HabitId = habitId.Value,
            CheckDate = today,
            IsCompleted = true
        }, today);

        if (error != null) return Fail(error);
        return Ok(new { habitId = habitId.Value, checkDate = today.ToString("dd/MM/yyyy"), url = "/Habit" });
    }

    private async Task<object> UpdateHabitStatusAsync(int userId, JsonElement args)
    {
        var habitId = await ResolveHabitIdAsync(userId, args, activeOnly: false);
        if (!habitId.HasValue) return Fail("Không tìm thấy thói quen cần thay đổi trạng thái.");
        var active = GetBool(args, "active") ?? true;
        var error = await _habitService.SetActiveAsync(userId, habitId.Value, active);
        if (error != null) return Fail(error);
        return Ok(new { habitId = habitId.Value, active, url = "/Habit/HabitList" });
    }

    private async Task<object> LogLifestyleAsync(int userId, JsonElement args)
    {
        var day = DateOnly.FromDateTime(DateTime.Today);
        var dateRaw = GetString(args, "log_date");
        if (!string.IsNullOrWhiteSpace(dateRaw) && !TryParseDate(dateRaw, out day))
            return Fail("Ngày ghi nhận lối sống không hợp lệ (cần yyyy-MM-dd).");

        var actions = new List<string>();
        var notes = GetString(args, "notes");

        // 1. Giấc ngủ
        var bedRaw = GetString(args, "bed_time");
        var wakeRaw = GetString(args, "wake_time");
        if (!string.IsNullOrWhiteSpace(bedRaw) || !string.IsNullOrWhiteSpace(wakeRaw))
        {
            if (!TryParseTime(bedRaw, out var bedT) || !TryParseTime(wakeRaw, out var wakeT))
                return Fail("Để ghi giấc ngủ, cần đủ cả giờ đi ngủ (bed_time) và giờ thức dậy (wake_time) định dạng HH:mm.");
            var sleepErr = await _lifestyleService.SaveSleepAsync(
                userId, null, day, bedT, wakeT, GetInt(args, "sleep_quality"), notes);
            if (sleepErr != null) return Fail(sleepErr);
            actions.Add($"giấc ngủ ({bedT:HH\\:mm} - {wakeT:HH\\:mm})");
        }

        // 2. Vận động thể chất
        var actName = GetString(args, "activity_name")?.Trim();
        if (!string.IsNullOrWhiteSpace(actName))
        {
            var dur = GetInt(args, "duration_minutes") ?? 30;
            var actErr = await _lifestyleService.SaveActivityAsync(userId, null, actName, null, day, dur, notes);
            if (actErr != null) return Fail(actErr);
            actions.Add($"vận động \"{actName}\" ({dur} phút)");
        }

        // 3. Uống thêm nước
        var addWater = GetInt(args, "water_add_ml");
        if (addWater.HasValue)
        {
            var waterErr = await _lifestyleService.AddWaterAsync(userId, day, addWater.Value);
            if (waterErr != null) return Fail(waterErr);
            actions.Add($"+{addWater.Value} ml nước");
        }

        // 4. Cân nặng / tâm trạng (giữ nguyên các chỉ số cũ cùng ngày nếu không truyền)
        var weight = GetDecimal(args, "weight_kg");
        var mood = GetInt(args, "mood_rate");
        if (weight.HasValue || mood.HasValue)
        {
            var existing = await _context.LifestyleLogs.AsNoTracking()
                .FirstOrDefaultAsync(l => l.UserId == userId && l.LogDate == day);
            var metricsErr = await _lifestyleService.SaveMetricsAsync(userId, new SaveMetricsInput
            {
                LogDate = day,
                WaterMl = existing?.WaterMl,
                WeightKg = weight ?? existing?.WeightKg,
                MoodRate = mood ?? existing?.MoodRate
            });
            if (metricsErr != null) return Fail(metricsErr);
            if (weight.HasValue) actions.Add($"cân nặng {weight.Value:0.##} kg");
            if (mood.HasValue) actions.Add($"tâm trạng {mood.Value}/5");
        }

        if (actions.Count == 0)
            return Fail("Chưa có dữ liệu lối sống hợp lệ để ghi nhận (giấc ngủ, vận động, nước uống, cân nặng hoặc tâm trạng).");

        return Ok(new { date = day.ToString("dd/MM/yyyy"), recorded = actions, url = "/Lifestyle" });
    }

    private async Task<object> CreateLifestylePlanAsync(int userId, JsonElement args)
    {
        var name = (GetString(args, "name") ?? string.Empty).Trim();
        var actName = (GetString(args, "activity_name") ?? string.Empty).Trim();
        var start = DateOnly.FromDateTime(DateTime.Today);
        if (!string.IsNullOrWhiteSpace(GetString(args, "start_date")) && !TryParseDate(GetString(args, "start_date"), out start))
            return Fail("Ngày bắt đầu kế hoạch không hợp lệ.");

        DateOnly? end = null;
        if (!string.IsNullOrWhiteSpace(GetString(args, "end_date")))
        {
            if (!TryParseDate(GetString(args, "end_date"), out var parsedEnd)) return Fail("Ngày kết thúc không hợp lệ.");
            end = parsedEnd;
        }

        if (!TryParseTime(GetString(args, "activity_time") ?? "07:00", out var actTime))
            actTime = new TimeOnly(7, 0);

        var daysList = new List<int>();
        if (args.TryGetProperty("days", out var daysEl) && daysEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var d in daysEl.EnumerateArray())
            {
                if (d.TryGetInt32(out var dv) && dv is >= 0 and <= 6 && !daysList.Contains(dv))
                    daysList.Add(dv);
            }
        }
        if (daysList.Count == 0) daysList = new List<int> { 1, 2, 3, 4, 5, 6, 0 };

        var (planId, error) = await _lifestyleService.SavePlanAsync(userId, new SavePlanInput
        {
            Name = name,
            Description = GetString(args, "description")?.Trim(),
            StartDate = start,
            EndDate = end,
            Frequency = GetString(args, "frequency") ?? "daily",
            Activities = new List<SavePlanActivityInput>
            {
                new()
                {
                    Name = actName,
                    Time = actTime,
                    DurationMin = Math.Clamp(GetInt(args, "duration_minutes") ?? 30, 0, 600),
                    Days = daysList,
                    ReminderMin = Math.Clamp(GetInt(args, "reminder_minutes") ?? 0, 0, 1440)
                }
            }
        });
        if (error != null) return Fail(error);

        return Ok(new { planId, name, activityName = actName, url = "/Lifestyle/Plan" });
    }

    private async Task<object> GetLifestyleSummaryAsync(int userId)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var ov = await _lifestyleService.GetOverviewAsync(userId, today, today);
        return Ok(new
        {
            date = ov.Date.ToString("dd/MM/yyyy"),
            lastSleepHours = ov.LastSleepMinutes.HasValue ? Math.Round(ov.LastSleepMinutes.Value / 60.0, 1) : (double?)null,
            sleepNote = ov.LastSleepNote,
            todayActivityMinutes = ov.ActivityMinutes,
            todayWaterMl = ov.Metrics.WaterMl ?? 0,
            todayWeightKg = ov.Metrics.WeightKg ?? ov.Metrics.LatestWeightKg,
            todayMoodRate = ov.Metrics.MoodRate,
            averageWater7dMl = ov.Metrics.AverageWater7d,
            averageMood7d = ov.Metrics.AverageMood7d,
            planDoneToday = ov.PlanDone,
            planScheduledToday = ov.PlanScheduled,
            url = "/Lifestyle"
        });
    }

    private async Task<object> DeleteGoalAsync(int userId, JsonElement args)
    {
        var goal = await ResolveGoalAsync(userId, args);
        if (goal == null) return Fail("Không tìm thấy mục tiêu cần xóa.");

        var krs = await _context.KeyResults.Where(k => k.GoalId == goal.Id).ToListAsync();
        if (krs.Count > 0) _context.KeyResults.RemoveRange(krs);
        _context.Goals.Remove(goal);
        await _context.SaveChangesAsync();
        return Ok(new { deleted = true, goalId = goal.Id, title = goal.Title, url = "/Goal/GoalList" });
    }

    private async Task<KeyResult?> ResolveKeyResultAsync(int userId, JsonElement args)
    {
        var krId = GetInt(args, "key_result_id");
        if (krId.HasValue && krId.Value > 0)
            return await _context.KeyResults.FirstOrDefaultAsync(k => k.Id == krId.Value && _context.Goals.Any(g => g.Id == k.GoalId && g.UserId == userId));

        var kw = GetString(args, "title_keyword")?.Trim();
        if (string.IsNullOrWhiteSpace(kw)) return null;
        var list = await _context.KeyResults.Where(k => _context.Goals.Any(g => g.Id == k.GoalId && g.UserId == userId)).ToListAsync();
        return list.FirstOrDefault(k => k.Title.Contains(kw, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<object> UpdateKeyResultAsync(int userId, JsonElement args)
    {
        var kr = await ResolveKeyResultAsync(userId, args);
        if (kr == null) return Fail("Không tìm thấy Key Result.");

        var newTitle = GetString(args, "new_title")?.Trim();
        if (newTitle != null)
        {
            if (newTitle.Length is < 1 or > 200) return Fail("Tên Key Result phải từ 1 đến 200 ký tự.");
            kr.Title = newTitle;
        }
        var target = GetDecimal(args, "target_value");
        if (target.HasValue)
        {
            if (target.Value <= 0) return Fail("Giá trị đích phải lớn hơn 0.");
            kr.TargetValue = target.Value;
        }
        var unit = GetString(args, "unit")?.Trim();
        if (unit != null) kr.Unit = unit.Length == 0 ? null : (unit.Length > 30 ? unit[..30] : unit);

        kr.IsCompleted = kr.TargetValue > 0 && kr.CurrentValue >= kr.TargetValue;
        await _context.SaveChangesAsync();
        var goal = await _context.Goals.FirstOrDefaultAsync(g => g.Id == kr.GoalId);
        if (goal != null) await RefreshGoalProgressAsync(goal, userId);
        return Ok(new { keyResultId = kr.Id, title = kr.Title, targetValue = kr.TargetValue, unit = kr.Unit, url = "/Goal/GoalList" });
    }

    private async Task<object> DeleteKeyResultAsync(int userId, JsonElement args)
    {
        var kr = await ResolveKeyResultAsync(userId, args);
        if (kr == null) return Fail("Không tìm thấy Key Result.");
        var gid = kr.GoalId;
        _context.KeyResults.Remove(kr);
        await _context.SaveChangesAsync();
        var goal = await _context.Goals.FirstOrDefaultAsync(g => g.Id == gid);
        if (goal != null) await RefreshGoalProgressAsync(goal, userId);
        return Ok(new { deleted = true, keyResultId = kr.Id, title = kr.Title, url = "/Goal/GoalList" });
    }

    private async Task<object> UpdateHabitAsync(int userId, JsonElement args)
    {
        var habitId = await ResolveHabitIdAsync(userId, args, activeOnly: false);
        var habit = habitId.HasValue ? await _context.Habits.FirstOrDefaultAsync(h => h.Id == habitId.Value && h.UserId == userId) : null;
        if (habit == null) return Fail("Không tìm thấy thói quen cần sửa.");

        var newTitle = GetString(args, "new_title")?.Trim();
        if (newTitle != null)
        {
            if (newTitle.Length is < 1 or > 150) return Fail("Tên thói quen phải từ 1 đến 150 ký tự.");
            habit.Title = newTitle;
        }
        var freq = GetString(args, "frequency")?.Trim().ToLowerInvariant();
        if (freq is "daily" or "weekly" or "monthly") habit.Frequency = freq;
        var target = GetInt(args, "target_per_period");
        if (target.HasValue) habit.TargetPerPeriod = Math.Clamp(target.Value, 1, 31);
        var remRaw = GetString(args, "reminder_time");
        if (remRaw != null)
        {
            if (remRaw.Trim().Length == 0) habit.ReminderTime = null;
            else if (TryParseTime(remRaw, out var rt)) habit.ReminderTime = rt;
            else return Fail("Giờ nhắc nhở không hợp lệ (cần HH:mm).");
        }

        await _context.SaveChangesAsync();
        return Ok(new { habitId = habit.Id, title = habit.Title, frequency = habit.Frequency, target = habit.TargetPerPeriod, url = "/Habit/HabitList" });
    }

    private async Task<object> DeleteHabitAsync(int userId, JsonElement args)
    {
        var habitId = await ResolveHabitIdAsync(userId, args, activeOnly: false);
        var habit = habitId.HasValue ? await _context.Habits.FirstOrDefaultAsync(h => h.Id == habitId.Value && h.UserId == userId) : null;
        if (habit == null) return Fail("Không tìm thấy thói quen cần xóa.");

        var err = await _habitService.DeleteAsync(userId, habit.Id);
        if (err != null) return Fail(err);
        return Ok(new { deleted = true, habitId = habit.Id, title = habit.Title, url = "/Habit/HabitList" });
    }

    private async Task<LifeHub.Models.LifestyleManagement.LifestylePlan?> ResolveLifestylePlanAsync(int userId, JsonElement args)
    {
        var pid = GetInt(args, "plan_id");
        if (pid.HasValue && pid.Value > 0)
            return await _context.LifestylePlans.FirstOrDefaultAsync(p => p.Id == pid.Value && p.UserId == userId);

        var kw = GetString(args, "name_keyword")?.Trim();
        if (string.IsNullOrWhiteSpace(kw)) return null;
        var list = await _context.LifestylePlans.Where(p => p.UserId == userId).ToListAsync();
        return list.FirstOrDefault(p => p.Name.Contains(kw, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<object> UpdateLifestylePlanAsync(int userId, JsonElement args)
    {
        var plan = await ResolveLifestylePlanAsync(userId, args);
        if (plan == null) return Fail("Không tìm thấy kế hoạch sinh hoạt.");

        var newName = GetString(args, "new_name")?.Trim();
        if (newName != null)
        {
            if (newName.Length is < 1 or > 120) return Fail("Tên kế hoạch phải từ 1 đến 120 ký tự.");
            plan.Name = newName;
        }
        var desc = GetString(args, "description")?.Trim();
        if (desc != null) plan.Description = desc.Length == 0 ? null : (desc.Length > 255 ? desc[..255] : desc);
        if (!string.IsNullOrWhiteSpace(GetString(args, "start_date")))
        {
            if (!TryParseDate(GetString(args, "start_date"), out var sd)) return Fail("Ngày bắt đầu không hợp lệ.");
            plan.StartDate = sd;
        }
        if (!string.IsNullOrWhiteSpace(GetString(args, "end_date")))
        {
            if (!TryParseDate(GetString(args, "end_date"), out var ed)) return Fail("Ngày kết thúc không hợp lệ.");
            plan.EndDate = ed;
        }
        if (plan.EndDate.HasValue && plan.EndDate < plan.StartDate) return Fail("Ngày kết thúc phải sau ngày bắt đầu.");
        var freq = GetString(args, "frequency")?.Trim().ToLowerInvariant();
        if (freq is "daily" or "weekly" or "custom") plan.Frequency = freq;
        var active = GetBool(args, "is_active");
        if (active.HasValue) plan.IsActive = active.Value;

        await _context.SaveChangesAsync();
        return Ok(new { planId = plan.Id, name = plan.Name, isActive = plan.IsActive, url = "/Lifestyle/Plan" });
    }

    private async Task<object> DeleteLifestylePlanAsync(int userId, JsonElement args)
    {
        var plan = await ResolveLifestylePlanAsync(userId, args);
        if (plan == null) return Fail("Không tìm thấy kế hoạch sinh hoạt.");

        var err = await _lifestyleService.DeletePlanAsync(userId, plan.Id);
        if (err != null) return Fail(err);
        return Ok(new { deleted = true, planId = plan.Id, name = plan.Name, url = "/Lifestyle/Plan" });
    }
}
