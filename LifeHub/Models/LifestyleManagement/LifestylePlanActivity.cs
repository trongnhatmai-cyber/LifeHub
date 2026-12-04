namespace LifeHub.Models.LifestyleManagement;

public class LifestylePlanActivity
{
    public int Id { get; set; }
    public int PlanId { get; set; }
    public string Name { get; set; } = string.Empty;
    public TimeOnly Time { get; set; }
    public int DurationMin { get; set; }
    public string DaysOfWeek { get; set; } = "1,2,3,4,5,6,0";
    public int ReminderMin { get; set; }
    public LifestylePlan Plan { get; set; } = null!;
}
