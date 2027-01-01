using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Infrastructure.Services.OAuth;

public class MaxAuthProvider : OAuthProviderBase
{
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _redirectUri;
    private readonly string _authUrl;
    private readonly string _tokenUrl;
    private readonly string _userInfoUrl;
    private readonly string _botToken;

    public MaxAuthProvider(IConfiguration configuration)
    {
        _clientId = configuration["OAuth:Max:ClientId"]?.Trim() ?? string.Empty;
        _clientSecret = configuration["OAuth:Max:ClientSecret"]?.Trim() ?? string.Empty;
        _redirectUri = configuration["OAuth:Max:RedirectUri"]?.Trim() ?? string.Empty;
        _authUrl = configuration["OAuth:Max:AuthUrl"]?.Trim() ?? string.Empty;
        _tokenUrl = configuration["OAuth:Max:TokenUrl"]?.Trim() ?? string.Empty;
        _userInfoUrl = configuration["OAuth:Max:UserInfoUrl"]?.Trim() ?? string.Empty;
        _botToken = configuration["OAuth:Max:BotToken"]?.Trim() ?? string.Empty;
    }

    public override string Name => "max";
    public override string DisplayName => "MAX";

    private bool HasOAuthConfig =>
        !string.IsNullOrWhiteSpace(_clientId) &&
        !string.IsNullOrWhiteSpace(_clientSecret) &&
        !string.IsNullOrWhiteSpace(_redirectUri) &&
        !string.IsNullOrWhiteSpace(_authUrl) &&
        !string.IsNullOrWhiteSpace(_tokenUrl) &&
        !string.IsNullOrWhiteSpace(_userInfoUrl);

    private bool HasBotToken => !string.IsNullOrWhiteSpace(_botToken);

    public override bool IsEnabled => HasOAuthConfig || HasBotToken;

    public override Task<string> BuildAuthorizationUrlAsync(
        string state,
        string codeChallenge,
        CancellationToken cancellationToken = default)
    {
        if (!HasOAuthConfig)
            throw new InvalidOperationException("MAX OAuth не настроен.");

        var url = AppendQuery(_authUrl, new Dictionary<string, string?>
        {
            ["response_type"] = "code",
            ["client_id"] = _clientId,
            ["redirect_uri"] = _redirectUri,
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["scope"] = "openid profile email"
        });

        return Task.FromResult(url);
    }

    public override async Task<ExternalAuthUserInfo> ExchangeCodeAsync(
        string code,
        string codeVerifier,
        CancellationToken cancellationToken = default)
    {
        if (!HasOAuthConfig)
            throw new InvalidOperationException("MAX OAuth не настроен.");

        using var tokenDoc = await PostFormAsync(
            _tokenUrl,
            new Dictionary<string, string>
            {
                ["grant_type"] = "authorization_code",
                ["code"] = code,
                ["client_id"] = _clientId,
                ["client_secret"] = _clientSecret,
                ["redirect_uri"] = _redirectUri,
                ["code_verifier"] = codeVerifier
            },
            cancellationToken);

        var accessToken = GetStringProperty(tokenDoc.RootElement, "access_token");
        if (string.IsNullOrWhiteSpace(accessToken))
            throw new InvalidOperationException("MAX не вернул access_token.");

        using var infoDoc = await GetJsonAsync(_userInfoUrl, accessToken, cancellationToken);
        var infoRoot = infoDoc.RootElement;
        var userId = GetStringProperty(infoRoot, "id", "user_id", "sub");
        if (string.IsNullOrWhiteSpace(userId))
            throw new InvalidOperationException("MAX не вернул идентификатор пользователя.");

        var name = GetStringProperty(infoRoot, "name")
            ?? JoinName(GetStringProperty(infoRoot, "first_name"), GetStringProperty(infoRoot, "last_name"))
            ?? GetStringProperty(infoRoot, "username");

        return new ExternalAuthUserInfo(
            Name,
            userId!,
            GetStringProperty(infoRoot, "username", "login"),
            GetStringProperty(infoRoot, "email"),
            name,
            GetStringProperty(infoRoot, "avatar", "avatar_url", "photo"));
    }

    /// <summary>
    /// Заготовка валидации initData для MAX Mini App по аналогии с Telegram:
    /// проверяет HMAC-SHA256 подпись и срок auth_date, затем извлекает профиль.
    /// </summary>
    public override Task<ExternalAuthUserInfo?> ValidateInitDataAsync(
        string initData,
        CancellationToken cancellationToken = default)
    {
        if (!HasBotToken || string.IsNullOrWhiteSpace(initData))
            return Task.FromResult<ExternalAuthUserInfo?>(null);

        try
        {
            var fields = ParseInitDataFields(initData);
            if (fields.Count == 0)
                return Task.FromResult<ExternalAuthUserInfo?>(null);

            if (!fields.TryGetValue("hash", out var hash) || string.IsNullOrWhiteSpace(hash))
                return Task.FromResult<ExternalAuthUserInfo?>(null);

            if (fields.TryGetValue("auth_date", out var authDateRaw) &&
                long.TryParse(authDateRaw, out var authDateUnix))
            {
                var authDate = DateTimeOffset.FromUnixTimeSeconds(authDateUnix);
                if (DateTimeOffset.UtcNow - authDate > TimeSpan.FromHours(24))
                    return Task.FromResult<ExternalAuthUserInfo?>(null);
            }

            var dataCheckString = string.Join(
                "\n",
                fields
                    .Where(kv => !string.Equals(kv.Key, "hash", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal)
                    .Select(kv => $"{kv.Key}={kv.Value}"));
            var secret = SHA256.HashData(Encoding.UTF8.GetBytes(_botToken));
            var computed = Convert.ToHexString(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(dataCheckString)))
                .ToLowerInvariant();
            if (!CryptographicOperations.FixedTimeEquals(
                    Encoding.ASCII.GetBytes(computed),
                    Encoding.ASCII.GetBytes(hash.ToLowerInvariant())))
            {
                return Task.FromResult<ExternalAuthUserInfo?>(null);
            }

            if (fields.TryGetValue("user", out var userJson))
            {
                using var doc = JsonDocument.Parse(userJson);
                var root = doc.RootElement;
                var nestedId = GetStringProperty(root, "id", "user_id", "sub");
                if (!string.IsNullOrWhiteSpace(nestedId))
                {
                    return Task.FromResult<ExternalAuthUserInfo?>(new ExternalAuthUserInfo(
                        Name,
                        nestedId,
                        GetStringProperty(root, "username", "login"),
                        GetStringProperty(root, "email"),
                        GetStringProperty(root, "name") ?? JoinName(
                            GetStringProperty(root, "first_name"),
                            GetStringProperty(root, "last_name")),
                        GetStringProperty(root, "avatar", "avatar_url", "photo")));
                }
            }

            var userId = fields.TryGetValue("user_id", out var userIdValue) && !string.IsNullOrWhiteSpace(userIdValue)
                ? userIdValue
                : fields.TryGetValue("id", out var idValue) ? idValue : null;
            if (string.IsNullOrWhiteSpace(userId))
                return Task.FromResult<ExternalAuthUserInfo?>(null);

            fields.TryGetValue("username", out var username);
            fields.TryGetValue("email", out var email);
            fields.TryGetValue("name", out var displayName);

            return Task.FromResult<ExternalAuthUserInfo?>(new ExternalAuthUserInfo(
                Name,
                userId,
                username,
                email,
                displayName ?? username));
        }
        catch
        {
            return Task.FromResult<ExternalAuthUserInfo?>(null);
        }
    }

    private static Dictionary<string, string> ParseInitDataFields(string initData)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var trimmed = initData.Trim();

        if (trimmed.StartsWith('{'))
        {
            using var doc = JsonDocument.Parse(trimmed);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return result;
            foreach (var property in doc.RootElement.EnumerateObject())
            {
                result[property.Name] = property.Value.ValueKind == JsonValueKind.String
                    ? property.Value.GetString() ?? string.Empty
                    : property.Value.GetRawText();
            }
            return result;
        }

        foreach (var part in trimmed.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = part.IndexOf('=');
            if (eq <= 0)
                continue;
            var key = Uri.UnescapeDataString(part[..eq]);
            var value = Uri.UnescapeDataString(part[(eq + 1)..]);
            result[key] = value;
        }

        return result;
    }
}
