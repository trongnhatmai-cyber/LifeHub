using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace LifeHub.Models.ViewModels.LifestyleManagement;

/// <summary>Ngữ cảnh sức khỏe & ngân sách ăn uống hiện tại của người dùng.</summary>
public class HealthSuggestionContext
{
    public decimal? LatestWeightKg { get; set; }
    public decimal? AvgSleepHours7d { get; set; }
    public int AvgActivityMinutes7d { get; set; }
    public decimal? FoodBudgetMonthlyLimit { get; set; }
    public decimal FoodBudgetSpent { get; set; }
    public decimal? FoodBudgetRemaining { get; set; }
    public int DaysRemainingInMonth { get; set; }
    public decimal SuggestedDailyFoodBudget { get; set; }
    public string BudgetSourceLabel { get; set; } = string.Empty;
}

/// <summary>Dữ liệu đầu vào form Gợi ý Thực đơn & Sinh hoạt theo Ngân sách.</summary>
public class SuggestHealthPlanInput
{
    [Required(ErrorMessage = "Vui lòng chọn mục tiêu sức khỏe.")]
    public string GoalType { get; set; } = "maintain"; // lose_weight | maintain | gain_muscle | healthy_living

    [Range(100, 250, ErrorMessage = "Chiều cao phải từ 100 đến 250 cm.")]
    public decimal? HeightCm { get; set; }

    [Range(25, 300, ErrorMessage = "Cân nặng hiện tại phải từ 25 đến 300 kg.")]
    public decimal? CurrentWeightKg { get; set; }

    [Range(25, 300, ErrorMessage = "Cân nặng mục tiêu phải từ 25 đến 300 kg.")]
    public decimal? TargetWeightKg { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập ngân sách ăn uống mỗi ngày.")]
    [Range(10000, 5000000, ErrorMessage = "Ngân sách ăn uống/ngày phải từ 10.000 đến 5.000.000 VNĐ.")]
    public decimal DailyFoodBudgetVnd { get; set; } = 80000m;

    [StringLength(500, ErrorMessage = "Ghi chú / dị ứng không được vượt quá 500 ký tự.")]
    public string? NotesOrAllergies { get; set; }
}

/// <summary>Kết quả AI gợi ý (chỉ mang tính tham khảo cho người dùng).</summary>
public class HealthPlanSuggestionResult
{
    public string PlanTitle { get; set; } = string.Empty;
    public int DailyCalories { get; set; }
    public decimal EstimatedDailyCostVnd { get; set; }
    public string BudgetNote { get; set; } = string.Empty;
    public List<SuggestedMealItem> Meals { get; set; } = new();
    public List<SuggestedActivityItem> Activities { get; set; } = new();
    public string SafetyDisclaimer { get; set; } = string.Empty;
}

public class SuggestedMealItem
{
    public string MealType { get; set; } = string.Empty;
    public string DishName { get; set; } = string.Empty;
    public string Portion { get; set; } = string.Empty;
    public int Calories { get; set; }
    public decimal EstimatedCostVnd { get; set; }
}

public class SuggestedActivityItem
{
    public string Name { get; set; } = string.Empty;
    public string Time { get; set; } = "07:00";
    public int DurationMinutes { get; set; } = 30;
    public string Notes { get; set; } = string.Empty;
}

/// <summary>Input áp dụng các hoạt động được người dùng tick chọn vào Kế hoạch sinh hoạt.</summary>
public class ApplySuggestedPlanInput
{
    [Required(ErrorMessage = "Vui lòng nhập tên kế hoạch sinh hoạt.")]
    [StringLength(120, ErrorMessage = "Tên kế hoạch không được vượt quá 120 ký tự.")]
    public string PlanTitle { get; set; } = string.Empty;

    [StringLength(255)]
    public string? PlanDescription { get; set; }

    public bool CreateWeightGoal { get; set; }

    [Range(25, 300, ErrorMessage = "Cân nặng mục tiêu phải từ 25 đến 300 kg.")]
    public decimal? TargetWeightKg { get; set; }

    public List<ApplySuggestedActivityInput> Activities { get; set; } = new();
}

public class ApplySuggestedActivityInput
{
    public bool Selected { get; set; } = true;

    [Required(ErrorMessage = "Tên hoạt động không được để trống.")]
    [StringLength(100, ErrorMessage = "Tên hoạt động không được vượt quá 100 ký tự.")]
    public string Name { get; set; } = string.Empty;

    public string Time { get; set; } = "07:00";

    [Range(5, 360, ErrorMessage = "Thời lượng hoạt động phải từ 5 đến 360 phút.")]
    public int DurationMinutes { get; set; } = 30;
}
