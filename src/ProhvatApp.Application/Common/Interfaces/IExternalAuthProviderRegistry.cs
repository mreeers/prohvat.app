using System.Collections.Generic;

namespace ProhvatApp.Application.Common.Interfaces;

public interface IExternalAuthProviderRegistry
{
    IReadOnlyList<IExternalAuthProvider> All { get; }
    IExternalAuthProvider? Find(string provider);
    bool IsEnabled(string provider);
}
