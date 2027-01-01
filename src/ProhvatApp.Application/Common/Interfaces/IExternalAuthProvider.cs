using System.Threading;
using System.Threading.Tasks;

namespace ProhvatApp.Application.Common.Interfaces;

public sealed record ExternalAuthUserInfo(
    string Provider,
    string ProviderUserId,
    string? ProviderUsername,
    string? ProviderEmail,
    string? Name,
    string? AvatarUrl = null);

public interface IExternalAuthProvider
{
    string Name { get; }
    string DisplayName { get; }
    bool IsEnabled { get; }

    Task<string> BuildAuthorizationUrlAsync(
        string state,
        string codeChallenge,
        CancellationToken cancellationToken = default);

    Task<ExternalAuthUserInfo> ExchangeCodeAsync(
        string code,
        string codeVerifier,
        CancellationToken cancellationToken = default);

    Task<ExternalAuthUserInfo?> ValidateInitDataAsync(
        string initData,
        CancellationToken cancellationToken = default);
}
