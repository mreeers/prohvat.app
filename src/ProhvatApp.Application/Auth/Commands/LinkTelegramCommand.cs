using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Auth.Commands;

public record LinkTelegramCommand(Guid CurrentUserId, string InitData) : IRequest<string>;

public class LinkTelegramCommandHandler : IRequestHandler<LinkTelegramCommand, string>
{
    private readonly IApplicationDbContext _context;
    private readonly ITelegramBotService _telegramBotService;

    public LinkTelegramCommandHandler(
        IApplicationDbContext context,
        ITelegramBotService telegramBotService)
    {
        _context = context;
        _telegramBotService = telegramBotService;
    }

    public async Task<string> Handle(LinkTelegramCommand request, CancellationToken cancellationToken)
    {
        if (!_telegramBotService.IsConfigured)
            throw new InvalidOperationException("Telegram BotToken не настроен на сервере.");

        var tgUser = TelegramInitDataValidator.ValidateInitData(request.InitData, _telegramBotService.BotToken)
            ?? throw new UnauthorizedAccessException("Некорректная или просроченная подпись Telegram.");

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.CurrentUserId, cancellationToken)
            ?? throw new KeyNotFoundException("Пользователь не найден.");

        var alreadyLinked = await _context.Users
            .AnyAsync(u => u.TelegramId == tgUser.Id && u.Id != request.CurrentUserId, cancellationToken);

        if (alreadyLinked)
            throw new InvalidOperationException("Этот Telegram-аккаунт уже привязан к другому профилю.");

        user.TelegramId = tgUser.Id;
        user.TelegramUsername = tgUser.Username;
        user.TelegramNotificationsEnabled = true;

        await _context.SaveChangesAsync(cancellationToken);
        return tgUser.Username ?? tgUser.FirstName;
    }
}
