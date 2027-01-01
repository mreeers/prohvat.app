using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Auth.DTOs;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;

namespace ProhvatApp.Application.Auth.Commands;

public record TelegramAuthCommand(string InitData) : IRequest<AuthResultDto>;

public class TelegramAuthCommandHandler : IRequestHandler<TelegramAuthCommand, AuthResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IJwtProvider _jwtProvider;
    private readonly ITelegramBotService _telegramBotService;

    public TelegramAuthCommandHandler(
        IApplicationDbContext context,
        IJwtProvider jwtProvider,
        ITelegramBotService telegramBotService)
    {
        _context = context;
        _jwtProvider = jwtProvider;
        _telegramBotService = telegramBotService;
    }

    public async Task<AuthResultDto> Handle(TelegramAuthCommand request, CancellationToken cancellationToken)
    {
        if (!_telegramBotService.IsConfigured)
            throw new InvalidOperationException("Telegram BotToken не настроен на сервере.");

        var tgUser = TelegramInitDataValidator.ValidateInitData(request.InitData, _telegramBotService.BotToken)
            ?? throw new UnauthorizedAccessException("Некорректная или просроченная подпись Telegram.");

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.TelegramId == tgUser.Id, cancellationToken);

        if (user != null)
        {
            var changed = false;
            if (!string.Equals(user.TelegramUsername, tgUser.Username, StringComparison.Ordinal))
            {
                user.TelegramUsername = tgUser.Username;
                changed = true;
            }
            if (string.IsNullOrWhiteSpace(user.AvatarUrl) && !string.IsNullOrWhiteSpace(tgUser.PhotoUrl))
            {
                user.AvatarUrl = tgUser.PhotoUrl;
                changed = true;
            }
            if (changed)
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
        }
        else
        {
            var displayName = string.IsNullOrWhiteSpace(tgUser.LastName)
                ? tgUser.FirstName
                : $"{tgUser.FirstName} {tgUser.LastName}".Trim();

            var baseUsername = SanitizeUsername(tgUser.Username ?? $"tg_{tgUser.Id}");
            var candidate = baseUsername;
            if (await _context.Users.AnyAsync(u => u.Username == candidate, cancellationToken))
            {
                candidate = $"{baseUsername}_{Random.Shared.Next(100, 9999)}";
            }

            user = new User
            {
                Id = Guid.NewGuid(),
                Name = displayName,
                Username = candidate,
                Email = $"tg_{tgUser.Id}@telegram.prohvat.app",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")),
                AvatarUrl = tgUser.PhotoUrl,
                TelegramId = tgUser.Id,
                TelegramUsername = tgUser.Username,
                TelegramNotificationsEnabled = true
            };

            _context.Users.Add(user);
            await _context.SaveChangesAsync(cancellationToken);
        }

        var token = _jwtProvider.GenerateToken(user);
        return new AuthResultDto
        {
            Token = token,
            Name = user.Name,
            Email = user.Email
        };
    }

    private static string SanitizeUsername(string raw)
    {
        var chars = raw.Trim().ToLowerInvariant().Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray();
        return chars.Length > 0 ? new string(chars) : $"rider_{Random.Shared.Next(1000, 9999)}";
    }
}
