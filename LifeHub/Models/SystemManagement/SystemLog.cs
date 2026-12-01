using System;

namespace LifeHub.Models.SystemManagement;

public class SystemLog
{
    public int Id { get; set; }

    public int? UserId { get; set; }

    public string Action { get; set; } = string.Empty;

    public string? Target { get; set; }

    public string? Result { get; set; } = "success";

    public string? Details { get; set; }

    public string? IpAddress { get; set; }

    public DateTime CreatedAt { get; set; }
}