using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;

namespace ProhvatApp.Application.Auth.Commands;

public record CompleteExternalLoginCommand(
    string Provider,
    ExternalAuthUserInfo UserInfo,
    Guid? LinkToUserId = null,
    string? ReturnUrl = null) : IRequest<OAuthCompletionResult>;

public record OAuthCompletionResult(Guid UserId, string ExchangeCode, string ReturnUrl);

public class CompleteExternalLoginCommandHandler : IRequestHandler<CompleteExternalLoginCommand, OAuthCompletionResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IOAuthExchangeCodeStore _exchangeCodes;

    public CompleteExternalLoginCommandHandler(
        IApplicationDbContext context,
        IOAuthExchangeCodeStore exchangeCodes)
    {
        _context = context;
        _exchangeCodes = exchangeCodes;
    }

    public async Task<OAuthCompletionResult> Handle(
        CompleteExternalLoginCommand request,
        CancellationToken cancellationToken)
    {
        var provider = NormalizeProvider(request.Provider);
        if (request.UserInfo == null || string.IsNullOrWhiteSpace(request.UserInfo.ProviderUserId))
            throw new ArgumentException("Не указан идентификатор пользователя внешнего провайдера.");

        var providerUserId = request.UserInfo.ProviderUserId.Trim();
        var existingLogin = await _context.ExternalLogins.FirstOrDefaultAsync(
            l => l.Provider == provider && l.ProviderUserId == providerUserId,
            cancellationToken);

        if (request.LinkToUserId.HasValue)
        {
            if (existingLogin != null && existingLogin.UserId != request.LinkToUserId.Value)
                throw new InvalidOperationException("Этот аккаунт провайдера уже привязан к другому пользователю.");

            var linkUser = await _context.Users.FirstOrDefaultAsync(
                u => u.Id == request.LinkToUserId.Value,
                cancellationToken)
                ?? throw new KeyNotFoundException("Пользователь не найден.");

            if (existingLogin == null)
            {
                _context.ExternalLogins.Add(CreateExternalLogin(linkUser.Id, provider, providerUserId, request.UserInfo));
                await _context.SaveChangesAsync(cancellationToken);
            }

            var linkReturnUrl = SanitizeReturnUrl(request.ReturnUrl, "/settings");
            var linkCode = _exchangeCodes.CreateExchangeCode(linkUser.Id, linkReturnUrl);
            return new OAuthCompletionResult(linkUser.Id, linkCode, linkReturnUrl);
        }

        User user;
        if (existingLogin != null)
        {
            user = await _context.Users.FirstOrDefaultAsync(
                u => u.Id == existingLogin.UserId,
                cancellationToken)
                ?? throw new InvalidOperationException("Пользователь для внешнего входа не найден.");

            var changed = false;
            if (!string.IsNullOrWhiteSpace(request.UserInfo.ProviderUsername) &&
                !string.Equals(existingLogin.ProviderUsername, request.UserInfo.ProviderUsername, StringComparison.Ordinal))
            {
                existingLogin.ProviderUsername = request.UserInfo.ProviderUsername;
                changed = true;
            }
            if (!string.IsNullOrWhiteSpace(request.UserInfo.ProviderEmail) &&
                !string.Equals(existingLogin.ProviderEmail, request.UserInfo.ProviderEmail, StringComparison.Ordinal))
            {
                existingLogin.ProviderEmail = request.UserInfo.ProviderEmail;
                changed = true;
            }
            if (changed)
                await _context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            var email = request.UserInfo.ProviderEmail?.Trim();
            User? existingByEmail = null;
            if (!string.IsNullOrWhiteSpace(email))
            {
                var emailLower = email.ToLowerInvariant();
                existingByEmail = await _context.Users.FirstOrDefaultAsync(
                    u => u.Email.ToLower() == emailLower,
                    cancellationToken);
            }

            if (existingByEmail != null)
            {
                user = existingByEmail;
                if (string.IsNullOrWhiteSpace(user.AvatarUrl) && !string.IsNullOrWhiteSpace(request.UserInfo.AvatarUrl))
                    user.AvatarUrl = request.UserInfo.AvatarUrl;
            }
            else
            {
                var username = await GenerateUniqueUsernameAsync(provider, request.UserInfo, cancellationToken);
                user = new User
                {
                    Id = Guid.NewGuid(),
                    Name = BuildDisplayName(provider, request.UserInfo),
                    Username = username,
                    Email = string.IsNullOrWhiteSpace(email)
                        ? $"{provider}_{SanitizeEmailLocal(providerUserId)}@oauth.prohvat.app"
                        : email,
                    PasswordHash = string.Empty,
                    AvatarUrl = request.UserInfo.AvatarUrl
                };
                _context.Users.Add(user);
            }

            _context.ExternalLogins.Add(CreateExternalLogin(user.Id, provider, providerUserId, request.UserInfo));
            await _context.SaveChangesAsync(cancellationToken);
        }

        var returnUrl = SanitizeReturnUrl(request.ReturnUrl, "/");
        var exchangeCode = _exchangeCodes.CreateExchangeCode(user.Id, returnUrl);
        return new OAuthCompletionResult(user.Id, exchangeCode, returnUrl);
    }

    private static ExternalLogin CreateExternalLogin(
        Guid userId,
        string provider,
        string providerUserId,
        ExternalAuthUserInfo userInfo)
    {
        return new ExternalLogin
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Provider = provider,
            ProviderUserId = providerUserId,
            ProviderUsername = userInfo.ProviderUsername,
            ProviderEmail = userInfo.ProviderEmail,
            LinkedAt = DateTime.UtcNow
        };
    }

    private async Task<string> GenerateUniqueUsernameAsync(
        string provider,
        ExternalAuthUserInfo userInfo,
        CancellationToken cancellationToken)
    {
        var raw = !string.IsNullOrWhiteSpace(userInfo.ProviderUsername)
            ? userInfo.ProviderUsername!
            : !string.IsNullOrWhiteSpace(userInfo.Name)
                ? userInfo.Name!
                : $"{provider}_{userInfo.ProviderUserId}";

        var baseUsername = SanitizeUsername(raw, provider);
        if (baseUsername.Length > 28)
            baseUsername = baseUsername[..28];

        var candidate = baseUsername;
        var suffix = 1;
        while (await _context.Users.AnyAsync(u => u.Username == candidate, cancellationToken))
        {
            suffix++;
            candidate = $"{baseUsername}_{suffix}";
        }

        return candidate;
    }

    private static string SanitizeUsername(string raw, string provider)
    {
        var chars = raw.Trim().ToLowerInvariant()
            .Where(c => char.IsLetterOrDigit(c) || c == '_')
            .ToArray();
        if (chars.Length == 0)
            return $"{provider}_rider";
        return new string(chars);
    }

    private static string SanitizeEmailLocal(string raw)
    {
        var chars = raw.Where(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-').ToArray();
        return chars.Length > 0 ? new string(chars) : Guid.NewGuid().ToString("N")[..8];
    }

    private static string BuildDisplayName(string provider, ExternalAuthUserInfo userInfo)
    {
        if (!string.IsNullOrWhiteSpace(userInfo.Name))
            return userInfo.Name.Trim();
        if (!string.IsNullOrWhiteSpace(userInfo.ProviderUsername))
            return userInfo.ProviderUsername.Trim();
        return provider switch
        {
            "vk" => "Райдер VK ID",
            "yandex" => "Райдер Яндекс ID",
            "sber" => "Райдер Сбер ID",
            "max" => "Райдер MAX",
            _ => "Райдер"
        };
    }

    private static string NormalizeProvider(string? provider)
    {
        var normalized = (provider ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
            throw new ArgumentException("Не указан провайдер OAuth.");
        return normalized;
    }

    private static string SanitizeReturnUrl(string? candidate, string fallback)
    {
        if (string.IsNullOrWhiteSpace(candidate))
            return fallback;
        var trimmed = candidate.Trim();
        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//") && !trimmed.StartsWith("/\\"))
            return trimmed;
        return fallback;
    }
}
