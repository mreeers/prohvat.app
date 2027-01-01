using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Auth.Commands;

public record UnlinkProviderCommand(Guid UserId, string Provider) : IRequest;

public class UnlinkProviderCommandHandler : IRequestHandler<UnlinkProviderCommand>
{
    private readonly IApplicationDbContext _context;

    public UnlinkProviderCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(UnlinkProviderCommand request, CancellationToken cancellationToken)
    {
        var provider = (request.Provider ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(provider))
            throw new ArgumentException("Не указан провайдер для отвязки.");

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw new KeyNotFoundException("Пользователь не найден.");

        var logins = await _context.ExternalLogins
            .Where(l => l.UserId == request.UserId)
            .ToListAsync(cancellationToken);

        var hasPassword = !string.IsNullOrWhiteSpace(user.PasswordHash);

        if (provider == "telegram")
        {
            if (!user.TelegramId.HasValue)
                throw new KeyNotFoundException("Telegram не привязан к аккаунту.");

            var remainingProviders = logins
                .Select(l => l.Provider)
                .Distinct()
                .Count();

            if (!hasPassword && remainingProviders == 0)
                throw new ArgumentException("Нельзя отвязать последний способ входа. Сначала установите пароль.");

            user.TelegramId = null;
            user.TelegramUsername = null;
            user.TelegramNotificationsEnabled = false;
            await _context.SaveChangesAsync(cancellationToken);
            return;
        }

        var toRemove = logins
            .Where(l => string.Equals(l.Provider, provider, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (toRemove.Count == 0)
            throw new KeyNotFoundException($"Провайдер {provider} не привязан к аккаунту.");

        var remaining = logins
            .Where(l => !string.Equals(l.Provider, provider, StringComparison.OrdinalIgnoreCase))
            .Select(l => l.Provider)
            .Distinct()
            .Count();
        if (user.TelegramId.HasValue)
            remaining++;

        if (!hasPassword && remaining == 0)
            throw new ArgumentException("Нельзя отвязать последний способ входа. Сначала установите пароль.");

        foreach (var login in toRemove)
            _context.ExternalLogins.Remove(login);

        await _context.SaveChangesAsync(cancellationToken);
    }
}
