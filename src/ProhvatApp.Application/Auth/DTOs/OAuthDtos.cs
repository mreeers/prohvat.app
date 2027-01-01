using System;
using System.Collections.Generic;

namespace ProhvatApp.Application.Auth.DTOs;

public class OAuthExchangeDto
{
    public string Code { get; set; } = string.Empty;
}

public class LinkedProviderDto
{
    public string Provider { get; set; } = string.Empty;
    public string? ProviderUsername { get; set; }
    public string? ProviderEmail { get; set; }
    public DateTime? LinkedAt { get; set; }
}

public class LinkedProvidersResultDto
{
    public bool HasPassword { get; set; }
    public string? Email { get; set; }
    public List<LinkedProviderDto> Providers { get; set; } = new();
}
