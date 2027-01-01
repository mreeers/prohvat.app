using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Infrastructure.Services.OAuth;

public class VkIdAuthProvider : OAuthProviderBase
{
    private const string AuthorizeUrl = "https://id.vk.com/authorize";
    private const string ApiBaseUrl = "https://id.vk.com";

    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string _redirectUri;

    public VkIdAuthProvider(IConfiguration configuration)
    {
        _clientId = configuration["OAuth:Vk:ClientId"]?.Trim() ?? string.Empty;
        _clientSecret = configuration["OAuth:Vk:ClientSecret"]?.Trim() ?? string.Empty;
        _redirectUri = configuration["OAuth:Vk:RedirectUri"]?.Trim() ?? string.Empty;
    }

    public override string Name => "vk";
    public override string DisplayName => "VK ID";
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
            throw new InvalidOperationException("VK ID OAuth не настроен.");

        var url = AppendQuery(AuthorizeUrl, new Dictionary<string, string?>
        {
            ["response_type"] = "code",
            ["client_id"] = _clientId,
            ["redirect_uri"] = _redirectUri,
            ["state"] = state,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["scope"] = "email"
        });

        return Task.FromResult(url);
    }

    public override async Task<ExternalAuthUserInfo> ExchangeCodeAsync(
        string code,
        string codeVerifier,
        CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
            throw new InvalidOperationException("VK ID OAuth не настроен.");

        using var tokenDoc = await PostFormAsync(
            $"{ApiBaseUrl}/oauth2/auth",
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

        var tokenRoot = tokenDoc.RootElement;
        var accessToken = GetStringProperty(tokenRoot, "access_token");
        if (string.IsNullOrWhiteSpace(accessToken))
            throw new InvalidOperationException("VK ID не вернул access_token.");

        var tokenUserId = GetStringProperty(tokenRoot, "user_id");

        using var infoDoc = await PostFormAsync(
            $"{ApiBaseUrl}/oauth2/user_info",
            new Dictionary<string, string>
            {
                ["client_id"] = _clientId,
                ["access_token"] = accessToken
            },
            cancellationToken);

        var infoRoot = infoDoc.RootElement;
        var userElement = TryGetProperty(infoRoot, "user", out var nestedUser) && nestedUser.ValueKind == System.Text.Json.JsonValueKind.Object
            ? nestedUser
            : infoRoot;

        var userId = GetStringProperty(userElement, "user_id", "id") ?? tokenUserId;
        if (string.IsNullOrWhiteSpace(userId))
            throw new InvalidOperationException("VK ID не вернул идентификатор пользователя.");

        var firstName = GetStringProperty(userElement, "first_name");
        var lastName = GetStringProperty(userElement, "last_name");
        var name = JoinName(firstName, lastName) ?? GetStringProperty(userElement, "screen_name", "username");

        return new ExternalAuthUserInfo(
            Name,
            userId!,
            GetStringProperty(userElement, "screen_name", "username"),
            GetStringProperty(userElement, "email"),
            name,
            GetStringProperty(userElement, "avatar", "photo_200", "photo"));
    }
}
