using System;

namespace ProhvatApp.Domain.Entities;

public class ExternalLogin
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string Provider { get; set; } = string.Empty;
    public string ProviderUserId { get; set; } = string.Empty;
    public string? ProviderUsername { get; set; }
    public string? ProviderEmail { get; set; }
    public DateTime LinkedAt { get; set; } = DateTime.UtcNow;
}
