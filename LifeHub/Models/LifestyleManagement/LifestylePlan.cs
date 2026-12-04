namespace LifeHub.Models.LifestyleManagement;

public class LifestylePlan
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public string Frequency { get; set; } = "daily";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public List<LifestylePlanActivity> Activities { get; set; } = new();
}
