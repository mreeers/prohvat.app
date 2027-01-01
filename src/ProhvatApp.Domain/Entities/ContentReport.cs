using System;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Domain.Entities;

public class ContentReport
{
    public Guid Id { get; set; }
    public Guid ReporterUserId { get; set; }
    public ContentReportTargetType TargetType { get; set; }
    public Guid TargetId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsResolved { get; set; }
}
