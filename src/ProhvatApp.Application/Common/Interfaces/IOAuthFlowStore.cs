using System;

namespace ProhvatApp.Application.Common.Interfaces;

public sealed record OAuthStateData(
    string Provider,
    string CodeVerifier,
    Guid? LinkToUserId,
    string? ReturnUrl,
    DateTime ExpiresAt);

public sealed record OAuthExchangeData(
    Guid UserId,
    string ReturnUrl,
    DateTime ExpiresAt);

public interface IOAuthStateStore
{
    string CreateState(string provider, string codeVerifier, Guid? linkToUserId, string? returnUrl);
    OAuthStateData? ConsumeState(string state);
}

public interface IOAuthExchangeCodeStore
{
    string CreateExchangeCode(Guid userId, string returnUrl);
    OAuthExchangeData? ConsumeExchangeCode(string code);
}
