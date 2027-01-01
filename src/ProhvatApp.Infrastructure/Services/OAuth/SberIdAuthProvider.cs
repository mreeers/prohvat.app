using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Infrastructure.Services.OAuth;

public class SberIdAuthProvider : OAuthProviderBase
{
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _redirectUri;
    private readonly string _authUrl;
    private readonly string _tokenUrl;
    private readonly string _userInfoUrl;

    public SberIdAuthProvider(IConfiguration configuration)
    {
        _clientId = configuration["OAuth:Sber:ClientId"]?.Trim() ?? string.Empty;
        _clientSecret = configuration["OAuth:Sber:ClientSecret"]?.Trim() ?? string.Empty;
        _redirectUri = configuration["OAuth:Sber:RedirectUri"]?.Trim() ?? string.Empty;
        _authUrl = configuration["OAuth:Sber:AuthUrl"]?.Trim() ?? string.Empty;
        _tokenUrl = configuration["OAuth:Sber:TokenUrl"]?.Trim() ?? string.Empty;
        _userInfoUrl = configuration["OAuth:Sber:UserInfoUrl"]?.Trim() ?? string.Empty;
    }

    public override string Name => "sber";
    public override string DisplayName => "Сбер ID";
    public override bool IsEnabled =>
        !string.IsNullOrWhiteSpace(_clientId) &&
        !string.IsNullOrWhiteSpace(_clientSecret) &&
        !string.IsNullOrWhiteSpace(_redirectUri) &&
        !string.IsNullOrWhiteSpace(_authUrl) &&
        !string.IsNullOrWhiteSpace(_tokenUrl) &&
        !string.IsNullOrWhiteSpace(_userInfoUrl);

    public override Task<string> BuildAuthorizationUrlAsync(
        string state,
        string codeChallenge,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            throw new InvalidOperationException("Сбер ID OAuth не настроен.");

        var url = AppendQuery(_authUrl, new Dictionary<string, string?>
        {
            ["response_type"] = "code",
            ["client_id"] = _clientId,
            ["redirect_uri"] = _redirectUri,
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["scope"] = "openid email profile"
        });

        return Task.FromResult(url);
    }

    public override async Task<ExternalAuthUserInfo> ExchangeCodeAsync(
        string code,
        string codeVerifier,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            throw new InvalidOperationException("Сбер ID OAuth не настроен.");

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

        var accessToken = GetStringProperty(tokenDoc.RootElement, "access_token", "id_token");
        if (string.IsNullOrWhiteSpace(accessToken))
            throw new InvalidOperationException("Сбер ID не вернул access_token.");

        using var infoDoc = await GetJsonAsync(_userInfoUrl, accessToken, cancellationToken);
        var infoRoot = infoDoc.RootElement;
        var userId = GetStringProperty(infoRoot, "sub", "id", "user_id");
        if (string.IsNullOrWhiteSpace(userId))
            throw new InvalidOperationException("Сбер ID не вернул идентификатор пользователя.");

        var name = GetStringProperty(infoRoot, "name")
            ?? JoinName(GetStringProperty(infoRoot, "given_name"), GetStringProperty(infoRoot, "family_name"))
            ?? GetStringProperty(infoRoot, "preferred_username", "nickname");

        return new ExternalAuthUserInfo(
            Name,
            userId!,
            GetStringProperty(infoRoot, "preferred_username", "nickname"),
            GetStringProperty(infoRoot, "email"),
            name,
            GetStringProperty(infoRoot, "picture", "avatar"));
    }
}
