using System;

namespace LifeHub.Models.TimeManagement;

public class PomodoroGoal
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public int? TaskId { get; set; }
    public int? GoalId { get; set; }
    public int? CourseId { get; set; }
    public int TargetMinutes { get; set; } = 25;
    public int TargetSessions { get; set; } = 4;
    public int CompletedSessions { get; set; } = 0;
    public string? Notes { get; set; }
    public bool IsCompleted { get; set; } = false;
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
