using System;

namespace LifeHub.Models.SystemManagement;

public class AppLog
{
    public int Id { get; set; }

    public string? Source { get; set; }

    public string? Module { get; set; }

    public string? Message { get; set; }

    public string? CorrelationId { get; set; }

    public string? RequestPath { get; set; }

    public string? Level { get; set; }

    public DateTime CreatedAt { get; set; }
}