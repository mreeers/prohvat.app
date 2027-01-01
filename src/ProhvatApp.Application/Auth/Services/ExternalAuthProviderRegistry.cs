using System;
using System.Collections.Generic;
using System.Linq;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Auth.Services;

public class ExternalAuthProviderRegistry : IExternalAuthProviderRegistry
{
    private readonly IReadOnlyList<IExternalAuthProvider> _providers;

    public ExternalAuthProviderRegistry(IEnumerable<IExternalAuthProvider> providers)
    {
        _providers = providers.ToList();
    }

    public IReadOnlyList<IExternalAuthProvider> All => _providers;

    public IExternalAuthProvider? Find(string provider)
    {
        if (string.IsNullOrWhiteSpace(provider))
            return null;

        var normalized = provider.Trim().ToLowerInvariant();
        return _providers.FirstOrDefault(p => string.Equals(p.Name, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public bool IsEnabled(string provider) => Find(provider)?.IsEnabled ?? false;
}
