using System;
using System.Collections.Generic;
using System.Linq;

namespace LifeHub.Models.ViewModels.LifestyleManagement
{
    // ViewModel cho 4 trang Sinh hoạt cá nhân: Tổng quan, Giấc ngủ, Hoạt động thể chất, Kế hoạch.
    // Mọi con số do Controller tính sẵn, View chỉ in ra. Không sửa model entity.
    //
    // NGUỒN DỮ LIỆU
    //   - Giấc ngủ, vận động theo ngày: bảng lifestyle_logs (LifestyleLog), dữ liệu thật.
    //   - Kế hoạch sinh hoạt: chưa có bảng trong CSDL, hiện trả danh sách rỗng.

    // ======================= TIỆN ÍCH ĐỊNH DẠNG =======================
    public static class LifeFmt
    {
        /// <summary>450 phút -> "7h 30p"; 480 -> "8h"; 45 -> "45p".</summary>
        public static string Duration(int? minutes)
        {
            if (!minutes.HasValue) return "—";
            var m = Math.Max(0, minutes.Value);
            var h = m / 60; var r = m % 60;
            return h == 0 ? $"{r}p" : r == 0 ? $"{h}h" : $"{h}h {r:00}p";
        }

        public static string Clock(TimeOnly? t) => t.HasValue ? t.Value.ToString("HH:mm") : "—";
        public static string Clock(int minutesOfDay) => $"{(minutesOfDay % 1440) / 60:00}:{(minutesOfDay % 1440) % 60:00}";

        public static string Quality(int? q) => q.HasValue ? $"{q.Value}/5" : "—";

        /// <summary>Thứ trong tuần theo tiếng Việt (DayOfWeek -> T2..CN).</summary>
        public static string DayShort(DayOfWeek d) => d switch
        {
            DayOfWeek.Monday => "T2", DayOfWeek.Tuesday => "T3", DayOfWeek.Wednesday => "T4",
            DayOfWeek.Thursday => "T5", DayOfWeek.Friday => "T6", DayOfWeek.Saturday => "T7", _ => "CN"
        };
    }

    /// <summary>Danh mục hoạt động thể chất (mục 10.3). Khóa ASCII, nhãn tiếng Việt.</summary>
    public static class LifeCategory
    {
        public static readonly (string Key, string Label, string Example)[] All =
        {
            ("walk", "Đi bộ", "Đi bộ ngoài trời"),
            ("run", "Chạy bộ", "Chạy bộ nhẹ"),
            ("sport", "Thể thao", "Cầu lông, bóng đá"),
            ("workout", "Tập luyện", "Yoga, thể dục"),
            ("light", "Vận động nhẹ", "Giãn cơ, đi dạo"),
            ("other", "Khác", "Tự nhập")
        };

        public static string Label(string key) => All.FirstOrDefault(c => c.Key == key).Label ?? "Khác";

        /// <summary>lifestyle_logs.ActivityType là văn bản tự do, nên suy ra danh mục từ từ khóa. Không khớp thì là "other".</summary>
        public static string FromText(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "other";
            var t = text.Trim().ToLowerInvariant();
            if (All.Any(c => c.Key == t)) return t;
            bool Has(params string[] keys) => keys.Any(k => t.Contains(k));
            if (Has("đi bộ", "walk")) return "walk";
            if (Has("chạy", "run", "jog")) return "run";
            if (Has("cầu lông", "bóng", "bơi", "tennis", "sport", "thể thao", "đạp xe", "cycl")) return "sport";
            if (Has("yoga", "gym", "tập", "thể dục", "workout", "fitness")) return "workout";
            if (Has("giãn", "stretch", "đi dạo")) return "light";
            return "other";
        }
    }

    // ======================= GIẤC NGỦ =======================
    public class LifeSleepItem
    {
        public int Id { get; set; }
        public DateOnly Date { get; set; }
        public TimeOnly? Bed { get; set; }
        public TimeOnly? Wake { get; set; }
        public int? Minutes { get; set; }
        public int? Quality { get; set; }
        public string Notes { get; set; } = "";

        public string DateLabel => Date.ToString("dd/MM");
        public string DateKey => Date.ToString("yyyy-MM-dd");
        public string BedLabel => LifeFmt.Clock(Bed);
        public string WakeLabel => LifeFmt.Clock(Wake);
        public string DurationLabel => LifeFmt.Duration(Minutes);
        public string QualityLabel => LifeFmt.Quality(Quality);
    }

    /// <summary>Một cột trong biểu đồ thời lượng ngủ (thang cố định 0 đến 10 giờ).</summary>
    public class LifeSleepBar
    {
        public string Label { get; set; } = "";
        public int? Minutes { get; set; }
        public int Percent { get; set; }
        public bool IsToday { get; set; }
        public string ValueLabel => LifeFmt.Duration(Minutes);
    }

    /// <summary>Một dòng trong biểu đồ giờ đi ngủ và thức dậy: thanh trôi từ 20:00 đến 12:00 hôm sau.</summary>
    public class LifeSleepSpan
    {
        public string Label { get; set; } = "";
        public bool HasData { get; set; }
        public double LeftPercent { get; set; }
        public double WidthPercent { get; set; }
        public string BedLabel { get; set; } = "—";
        public string WakeLabel { get; set; } = "—";
    }

    public class LifeSleepStats
    {
        public int? LastMinutes { get; set; }
        public string LastNote { get; set; } = "Chưa có ghi nhận";
        public int? AverageMinutes { get; set; }
        public int RecordedDays { get; set; }               // số ngày có dữ liệu trong 7 ngày
        public string AverageBed { get; set; } = "—";
        public string AverageWake { get; set; } = "—";
        public List<LifeSleepBar> Bars { get; set; } = new();
        public List<LifeSleepSpan> Spans { get; set; } = new();
    }

    public class LifeSleepPageViewModel
    {
        public string Range { get; set; } = "30";           // 7 / 30 / 90
        public LifeSleepStats Stats { get; set; } = new();
        public int TotalInRange { get; set; }
        public List<LifeSleepItem> Items { get; set; } = new();
    }

    // ======================= HOẠT ĐỘNG THỂ CHẤT =======================
    public class LifeActivityItem
    {
        public int Id { get; set; }
        public DateOnly Date { get; set; }
        public string Name { get; set; } = "";
        public string CategoryKey { get; set; } = "other";
        public int Minutes { get; set; }
        public TimeOnly? StartTime { get; set; }
        public string Location { get; set; } = "";
        public int? PlanActivityId { get; set; }
        public string Notes { get; set; } = "";

        public string CategoryLabel => LifeCategory.Label(CategoryKey);
        public string DateLabel => Date.ToString("dd/MM/yyyy");
        public string DateKey => Date.ToString("yyyy-MM-dd");
        public string DurationLabel => LifeFmt.Duration(Minutes);
    }

    public class LifeDayBar
    {
        public string Label { get; set; } = "";
        public int Minutes { get; set; }
        public int Percent { get; set; }
        public bool IsToday { get; set; }
        public string ValueLabel => Minutes == 0 ? "—" : LifeFmt.Duration(Minutes);
    }

    public class LifeBand
    {
        public string Key { get; set; } = "";
        public string Label { get; set; } = "";
        public int Minutes { get; set; }
        public int Sessions { get; set; }
        public int Percent { get; set; }
    }

    public class LifeWeekCompare
    {
        public int ThisWeekMinutes { get; set; }
        public int LastWeekMinutes { get; set; }
        public int ThisPercent { get; set; }
        public int LastPercent { get; set; }
        public string DeltaLabel { get; set; } = "";
        public string DeltaTone { get; set; } = "flat";     // up / down / flat
    }

    public class LifeActivityStats
    {
        public int TodayMinutes { get; set; }
        public int WeekMinutes { get; set; }
        public int WeekSessions { get; set; }
        public string LatestName { get; set; } = "Chưa có";
        public string LatestNote { get; set; } = "Chưa ghi nhận hoạt động nào";
        public List<LifeDayBar> Bars { get; set; } = new();
        public List<LifeBand> Bands { get; set; } = new();
        public LifeWeekCompare Compare { get; set; } = new();
    }

    /// <summary>Lựa chọn trong ô "Liên kết hoạt động trong kế hoạch" của modal ghi nhận hoạt động.</summary>
    public class LifePlanOption
    {
        public int Id { get; set; }
        public string Text { get; set; } = "";
    }

    public class LifeActivityPageViewModel
    {
        public string Range { get; set; } = "30";           // 7 / 30 / 90
        public string Category { get; set; } = "all";
        public LifeActivityStats Stats { get; set; } = new();
        public int TotalInRange { get; set; }
        public List<LifeActivityItem> Items { get; set; } = new();
        public List<LifePlanOption> PlanOptions { get; set; } = new();
    }

    // ======================= KẾ HOẠCH SINH HOẠT =======================
    public class LifePlanActivity
    {
        public int Id { get; set; }
        public int PlanId { get; set; }
        public string PlanName { get; set; } = "";
        public string Name { get; set; } = "";
        public TimeOnly Time { get; set; }
        public int DurationMin { get; set; }
        public List<DayOfWeek> Days { get; set; } = new();
        public int ReminderMin { get; set; }                // 0 = không nhắc
        public int WeekDone { get; set; }
        public int WeekExpected { get; set; }
        /// <summary>done / missed / pending, tính theo ngày đang xem và giờ hiện tại.</summary>
        public string State { get; set; } = "pending";

        public string TimeLabel => Time.ToString("HH:mm");
        public string DurationLabel => DurationMin <= 0 ? "—" : LifeFmt.Duration(DurationMin);
        public string DaysLabel => Days.Count == 7 ? "Hằng ngày" : string.Join(", ", Days.OrderBy(d => ((int)d + 6) % 7).Select(LifeFmt.DayShort));
        public string ReminderLabel => ReminderMin <= 0 ? "Không nhắc" : ReminderMin >= 60 ? $"Trước {ReminderMin / 60} giờ" : $"Trước {ReminderMin} phút";
        public string StateLabel => State switch { "done" => "Hoàn thành", "missed" => "Chưa thực hiện", _ => "Sắp tới" };
        public string StateClass => State switch { "done" => "st-done", "missed" => "st-skipped", _ => "st-pending" };
        public string WeekLabel => WeekExpected == 0 ? "—" : $"{WeekDone}/{WeekExpected}";
    }

    public class LifePlanHistoryDay
    {
        public string Label { get; set; } = "";
        public int Done { get; set; }
        public int Total { get; set; }
        public int Percent => Total == 0 ? 0 : (int)Math.Round(Done * 100d / Total);
        public bool IsToday { get; set; }
    }

    public class LifePlan
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public DateOnly StartDate { get; set; }
        public DateOnly? EndDate { get; set; }
        public string Frequency { get; set; } = "daily";
        public string FrequencyLabel { get; set; } = "Hằng ngày";
        public bool IsActive { get; set; } = true;
        public List<LifePlanActivity> Activities { get; set; } = new();
        public List<LifePlanHistoryDay> History { get; set; } = new();

        public int WeekDone => Activities.Sum(a => a.WeekDone);
        public int WeekExpected => Activities.Sum(a => a.WeekExpected);
        public int WeekPercent => WeekExpected == 0 ? 0 : (int)Math.Round(WeekDone * 100d / WeekExpected);
        public string StatusLabel => IsActive ? "Đang áp dụng" : "Tạm dừng";
        public string StatusClass => IsActive ? "st-doing" : "st-paused";
        public string PeriodLabel => EndDate.HasValue ? $"{StartDate:dd/MM/yyyy} – {EndDate:dd/MM/yyyy}" : $"Từ {StartDate:dd/MM/yyyy}, không giới hạn";
        public int TotalMinutes => Activities.Sum(a => a.DurationMin);
    }

    public class LifePlanPageViewModel
    {
        public int TotalCount { get; set; }
        public int ActiveCount { get; set; }
        public int PausedCount { get; set; }
        public int ActivityCount { get; set; }
        public List<LifePlan> Plans { get; set; } = new();
        public LifePlan? Selected { get; set; }
    }

    // ======================= TỔNG QUAN =======================
    public class LifeOverviewViewModel
    {
        public DateOnly Date { get; set; }
        public bool IsToday { get; set; }
        public string DateKey => Date.ToString("yyyy-MM-dd");
        public string DateLabel => Date.ToString("dd/MM/yyyy");
        public string PrevKey { get; set; } = "";
        public string? NextKey { get; set; }

        // 4 thẻ chỉ số
        public int? LastSleepMinutes { get; set; }
        public string LastSleepNote { get; set; } = "Chưa có ghi nhận";
        public int ActivityMinutes { get; set; }
        public string ActivityNote { get; set; } = "Chưa ghi nhận";
        public int PlanDone { get; set; }
        public int PlanScheduled { get; set; }

        /// <summary>Các kế hoạch đang áp dụng có hoạt động trong ngày, mỗi kế hoạch chỉ chứa hoạt động của ngày đó.</summary>
        public List<LifePlan> TodayPlans { get; set; } = new();

        public LifeSleepStats Sleep { get; set; } = new();
        public LifeActivityStats Activity { get; set; } = new();
        public LifeHealthMetrics Metrics { get; set; } = new();

        /// <summary>Bản ghi vận động thực tế (khác với hoạt động được lên kế hoạch).</summary>
        public List<LifeActivityItem> Recent { get; set; } = new();
        public List<LifePlanOption> PlanOptions { get; set; } = new();
        public HealthSuggestionContext HealthSuggestion { get; set; } = new();
    }

    public class LifeHealthMetrics
    {
        public int? WaterMl { get; set; }
        public decimal? WeightKg { get; set; }
        public int? MoodRate { get; set; }
        public decimal? LatestWeightKg { get; set; }
        public DateOnly? LatestWeightDate { get; set; }
        public int AverageWater7d { get; set; }
        public double? AverageMood7d { get; set; }

        public string WaterLabel => WaterMl.HasValue ? $"{WaterMl.Value:N0} ml" : "Chưa ghi";
        public string WeightLabel => WeightKg.HasValue ? $"{WeightKg.Value:0.0} kg"
            : LatestWeightKg.HasValue ? $"{LatestWeightKg.Value:0.0} kg" : "Chưa ghi";
        public string WeightNote => WeightKg.HasValue ? "Đã đo trong ngày"
            : LatestWeightDate.HasValue ? $"Gần nhất: {LatestWeightDate.Value:dd/MM}" : "Chưa có dữ liệu";
        public string MoodLabel => MoodRate.HasValue ? $"{MoodRate.Value}/5 · " + (MoodRate.Value switch
        {
            5 => "Rất tốt",
            4 => "Tốt",
            3 => "Bình thường",
            2 => "Hơi mệt",
            _ => "Căng thẳng"
        }) : "Chưa ghi";
    }

}
