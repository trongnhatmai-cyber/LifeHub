using System;

namespace LifeHub.Models.SystemManagement;

public class DailyCheckin
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public DateOnly CheckDate { get; set; }
    public int PointsEarned { get; set; } = 10;
    public DateTime CreatedAt { get; set; }
}
