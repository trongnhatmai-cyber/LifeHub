using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using LifeHub.Models.GoalManagement;
using LifeHub.Models.LifestyleManagement;
using LifeHub.Models.ViewModels.LifestyleManagement;
using Microsoft.EntityFrameworkCore;

namespace LifeHub.BusinessLogicLayer.LifestyleManagement;

public sealed partial class LifestyleService
{
    private static readonly string[] FoodKeywords =
    {
        "ăn", "uống", "thực phẩm", "đồ ăn", "bữa", "food", "meal", "cafe", "cà phê", "trà sữa", "chợ", "siêu thị"
    };

    public async Task<HealthSuggestionContext> GetHealthSuggestionContextAsync(
        int userId,
        DateOnly today,
        LifeHealthMetrics? metrics = null,
        LifeSleepStats? sleep = null,
        LifeActivityStats? activity = null)
    {
        if (metrics == null || sleep == null || activity == null)
        {
            var logs = await LoadLogsAsync(userId, today.AddDays(-35), today);
            sleep ??= SleepStats(logs, today, await LastSleepFallbackAsync(userId, logs, today));
            activity ??= ActivityStats(logs, today);
            metrics ??= await BuildHealthMetricsAsync(userId, logs, today);
        }

        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var monthEnd = monthStart.AddMonths(1).AddDays(-1);
        var daysLeft = Math.Max(1, monthEnd.DayNumber - today.DayNumber + 1);

        // Lấy ngân sách tháng hiện tại thuộc các danh mục liên quan đến Ăn uống
        var allBudgets = await (from b in _context.Budgets.AsNoTracking()
                                join c in _context.Categories.AsNoTracking() on b.CategoryId equals c.Id
                                where b.UserId == userId && b.Month == today.Month && b.Year == today.Year
                                select new { b.CategoryId, CategoryName = c.Name, b.LimitAmount })
            .ToListAsync();

        var foodBudgets = allBudgets
            .Where(b => FoodKeywords.Any(k => b.CategoryName.Contains(k, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        decimal? monthlyLimit = null;
        decimal spent = 0m;
        decimal? remaining = null;
        decimal suggestedDaily;
        string sourceLabel;
        var vi = new CultureInfo("vi-VN");

        if (foodBudgets.Count > 0)
        {
            var catIds = foodBudgets.Select(b => b.CategoryId).Distinct().ToArray();
            var catNames = string.Join(", ", foodBudgets.Select(b => b.CategoryName).Distinct());
            monthlyLimit = foodBudgets.Sum(b => b.LimitAmount);
            spent = await _context.Transactions.AsNoTracking()
                .Where(t => t.UserId == userId
                            && t.TransactionType == "Expense"
                            && t.TransactionDate >= monthStart
                            && t.TransactionDate <= monthEnd
                            && t.CategoryId.HasValue
                            && catIds.Contains(t.CategoryId.Value))
                .SumAsync(t => (decimal?)t.Amount) ?? 0m;

            remaining = monthlyLimit.Value - spent;

            if (remaining.Value > 0)
            {
                var rawDaily = remaining.Value / daysLeft;
                suggestedDaily = Math.Max(20000m, Math.Round(rawDaily / 1000m) * 1000m);
                sourceLabel = $"Tính từ ngân sách \"{catNames}\" còn lại {remaining.Value.ToString("N0", vi)} ₫ chia cho {daysLeft} ngày còn lại trong tháng.";
            }
            else
            {
                suggestedDaily = 50000m;
                sourceLabel = $"Ngân sách \"{catNames}\" tháng này đã vượt {Math.Abs(remaining.Value).ToString("N0", vi)} ₫. Đang gợi ý mức tiết kiệm 50.000 ₫/ngày (bạn có thể tự chỉnh).";
            }
        }
        else
        {
            suggestedDaily = 80000m;
            sourceLabel = "Bạn chưa thiết lập ngân sách danh mục Ăn uống trong phân hệ Tài chính. Đang gợi ý mức mặc định 80.000 ₫/ngày (có thể sửa tay).";
        }

        return new HealthSuggestionContext
        {
            LatestWeightKg = metrics.WeightKg ?? metrics.LatestWeightKg,
            AvgSleepHours7d = sleep.AverageMinutes.HasValue ? Math.Round(sleep.AverageMinutes.Value / 60m, 1) : null,
            AvgActivityMinutes7d = (int)Math.Round(activity.WeekMinutes / 7.0),
            FoodBudgetMonthlyLimit = monthlyLimit,
            FoodBudgetSpent = spent,
            FoodBudgetRemaining = remaining,
            DaysRemainingInMonth = daysLeft,
            SuggestedDailyFoodBudget = suggestedDaily,
            BudgetSourceLabel = sourceLabel
        };
    }

    public async Task<(int PlanId, string? Error)> ApplySuggestedHealthPlanAsync(int userId, ApplySuggestedPlanInput input)
    {
        var title = input.PlanTitle?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title) || title.Length > 120)
            return (0, "Tên kế hoạch phải từ 1 đến 120 ký tự.");

        var selectedActivities = (input.Activities ?? new List<ApplySuggestedActivityInput>())
            .Where(a => a.Selected && !string.IsNullOrWhiteSpace(a.Name))
            .ToList();

        if (selectedActivities.Count == 0)
            return (0, "Vui lòng chọn ít nhất một hoạt động gợi ý để áp dụng vào Kế hoạch sinh hoạt.");

        var parsedActivities = new List<LifestylePlanActivity>();
        for (int i = 0; i < selectedActivities.Count; i++)
        {
            var act = selectedActivities[i];
            var actName = act.Name.Trim();
            if (actName.Length > 100)
                return (0, $"Tên hoạt động \"{actName[..30]}...\" vượt quá 100 ký tự.");
            if (!TimeOnly.TryParse(act.Time, out var scheduledTime))
                scheduledTime = new TimeOnly(7, 0);
            var duration = Math.Clamp(act.DurationMinutes, 5, 360);

            parsedActivities.Add(new LifestylePlanActivity
            {
                Name = actName,
                ScheduledTime = scheduledTime,
                DurationMinutes = duration,
                DaysOfWeek = "1,2,3,4,5,6,0",
                ReminderMinutes = 0,
                SortOrder = i
            });
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var now = DateTime.Now;

        var plan = new LifestylePlan
        {
            UserId = userId,
            Name = title,
            Description = string.IsNullOrWhiteSpace(input.PlanDescription)
                ? "Kế hoạch sinh hoạt được tạo từ gợi ý AI (không tự động trừ tiền ví)."
                : input.PlanDescription.Trim(),
            StartDate = today,
            EndDate = today.AddDays(30),
            Frequency = "daily",
            IsActive = true,
            CreatedAt = now,
            Activities = parsedActivities
        };

        _context.LifestylePlans.Add(plan);

        // Tùy chọn tạo thêm mục tiêu cân nặng bên phân hệ Goals (nếu user tick chọn)
        if (input.CreateWeightGoal && input.TargetWeightKg is >= 25m and <= 300m)
        {
            var targetKg = Math.Round(input.TargetWeightKg.Value, 1);
            var goal = new Goal
            {
                UserId = userId,
                Title = $"Đạt cân nặng mục tiêu {targetKg:0.#} kg",
                Description = $"Mục tiêu sức khỏe đồng bộ từ kế hoạch \"{title}\".",
                Category = "health",
                GoalType = "short",
                StartDate = today,
                TargetDate = today.AddDays(60),
                Status = "active",
                ProgressPercent = 0,
                IsCompleted = false,
                CreatedAt = now
            };
            _context.Goals.Add(goal);
            await _context.SaveChangesAsync();

            _context.KeyResults.Add(new KeyResult
            {
                GoalId = goal.Id,
                Title = $"Cân nặng mục tiêu ({targetKg:0.#} kg)",
                TargetValue = targetKg,
                CurrentValue = 0,
                Unit = "kg"
            });
        }

        await _context.SaveChangesAsync();
        return (plan.Id, null);
    }
}
