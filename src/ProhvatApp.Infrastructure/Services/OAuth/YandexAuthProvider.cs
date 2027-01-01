using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Infrastructure.Services.OAuth;

public class YandexAuthProvider : OAuthProviderBase
{
    private const string AuthorizeUrl = "https://oauth.yandex.ru/authorize";
    private const string TokenUrl = "https://oauth.yandex.ru/token";
    private const string UserInfoUrl = "https://login.yandex.ru/info?format=json";

    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _redirectUri;

    public YandexAuthProvider(IConfiguration configuration)
    {
        _clientId = configuration["OAuth:Yandex:ClientId"]?.Trim() ?? string.Empty;
        _clientSecret = configuration["OAuth:Yandex:ClientSecret"]?.Trim() ?? string.Empty;
        _redirectUri = configuration["OAuth:Yandex:RedirectUri"]?.Trim() ?? string.Empty;
    }

    public override string Name => "yandex";
    public override string DisplayName => "Яндекс ID";
    public override bool IsEnabled =>
        !string.IsNullOrWhiteSpace(_clientId) &&
        !string.IsNullOrWhiteSpace(_clientSecret) &&
        !string.IsNullOrWhiteSpace(_redirectUri);

    public override Task<string> BuildAuthorizationUrlAsync(
        string state,
        string codeChallenge,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            throw new InvalidOperationException("Яндекс ID OAuth не настроен.");

        var url = AppendQuery(AuthorizeUrl, new Dictionary<string, string?>
        {
            ["response_type"] = "code",
            ["client_id"] = _clientId,
            ["redirect_uri"] = _redirectUri,
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256"
        });

        return Task.FromResult(url);
    }

    public override async Task<ExternalAuthUserInfo> ExchangeCodeAsync(
        string code,
        string codeVerifier,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            throw new InvalidOperationException("Яндекс ID OAuth не настроен.");

        using var tokenDoc = await PostFormAsync(
            TokenUrl,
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
            throw new InvalidOperationException("Яндекс ID не вернул access_token.");

        using var infoDoc = await GetJsonAsync(UserInfoUrl, accessToken, cancellationToken);
        var infoRoot = infoDoc.RootElement;
        var userId = GetStringProperty(infoRoot, "id");
        if (string.IsNullOrWhiteSpace(userId))
            throw new InvalidOperationException("Яндекс ID не вернул идентификатор пользователя.");

        var email = GetStringProperty(infoRoot, "default_email")
            ?? GetFirstArrayStringProperty(infoRoot, "emails");
        var name = GetStringProperty(infoRoot, "real_name", "display_name", "login");

        var avatarId = GetStringProperty(infoRoot, "default_avatar_id");
        var avatarUrl = string.IsNullOrWhiteSpace(avatarId)
            ? null
            : $"https://avatars.yandex.net/get-yapic/{avatarId}/islands-200";

        return new ExternalAuthUserInfo(
            Name,
            userId!,
            GetStringProperty(infoRoot, "login"),
            email,
            name,
            avatarUrl);
    }
}
