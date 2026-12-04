using System;
using System.Collections.Generic;

namespace LifeHub.Models.LifestyleManagement;

public class LifestylePlan
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string Frequency { get; set; } = "daily"; // daily | weekly | custom
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public ICollection<LifestylePlanActivity> Activities { get; set; } = new List<LifestylePlanActivity>();
}

public class LifestylePlanActivity
{
    public int Id { get; set; }
    public int PlanId { get; set; }
    public string Name { get; set; } = string.Empty;
    public TimeOnly ScheduledTime { get; set; }
    public int DurationMinutes { get; set; } = 15;
    public string DaysOfWeek { get; set; } = "1,2,3,4,5,6,0"; // DayOfWeek integers (0 = Sun .. 6 = Sat)
    public int ReminderMinutes { get; set; } = 0;
    public int SortOrder { get; set; } = 0;

    public LifestylePlan? Plan { get; set; }
}

public class LifestylePlanLog
{
    public int Id { get; set; }
    public int PlanActivityId { get; set; }
    public int UserId { get; set; }
    public DateOnly CheckDate { get; set; }
    public bool IsCompleted { get; set; } = true;
    public DateTime CompletedAt { get; set; }
}
