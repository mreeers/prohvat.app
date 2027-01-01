using System;
using System.Collections.Concurrent;
using System.Linq;
using ProhvatApp.Application.Auth.Security;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Auth.Services;

public class InMemoryOAuthFlowStore : IOAuthStateStore, IOAuthExchangeCodeStore
{
    private static readonly TimeSpan StateLifetime = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan ExchangeCodeLifetime = TimeSpan.FromSeconds(60);

    private readonly ConcurrentDictionary<string, OAuthStateData> _states = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, OAuthExchangeData> _exchangeCodes = new(StringComparer.Ordinal);
    private readonly TimeProvider _timeProvider;

    public InMemoryOAuthFlowStore()
        : this(TimeProvider.System)
    {
    }

    public InMemoryOAuthFlowStore(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public string CreateState(string provider, string codeVerifier, Guid? linkToUserId, string? returnUrl)
    {
        CleanupExpired();
        var state = OAuthPkceHelper.GenerateRandomToken();
        _states[state] = new OAuthStateData(
            provider,
            codeVerifier,
            linkToUserId,
            returnUrl,
            _timeProvider.GetUtcNow().UtcDateTime.Add(StateLifetime));
        return state;
    }

    public OAuthStateData? ConsumeState(string state)
    {
        if (string.IsNullOrWhiteSpace(state))
            return null;

        if (!_states.TryRemove(state, out var data))
            return null;

        return data.ExpiresAt > _timeProvider.GetUtcNow().UtcDateTime ? data : null;
    }

    public string CreateExchangeCode(Guid userId, string returnUrl)
    {
        CleanupExpired();
        var code = OAuthPkceHelper.GenerateRandomToken();
        _exchangeCodes[code] = new OAuthExchangeData(
            userId,
            returnUrl,
            _timeProvider.GetUtcNow().UtcDateTime.Add(ExchangeCodeLifetime));
        return code;
    }

    public OAuthExchangeData? ConsumeExchangeCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            return null;

        if (!_exchangeCodes.TryRemove(code, out var data))
            return null;

        return data.ExpiresAt > _timeProvider.GetUtcNow().UtcDateTime ? data : null;
    }

    private void CleanupExpired()
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        foreach (var pair in _states.Where(p => p.Value.ExpiresAt <= now).ToList())
            _states.TryRemove(pair.Key, out _);

        foreach (var pair in _exchangeCodes.Where(p => p.Value.ExpiresAt <= now).ToList())
            _exchangeCodes.TryRemove(pair.Key, out _);
    }
}
