using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using ProhvatApp.Application.Auth.DTOs;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Auth.Commands;

public record TelegramWidgetAuthCommand(IReadOnlyDictionary<string, string> Data) : IRequest<AuthResultDto>;

public class TelegramWidgetAuthCommandHandler : IRequestHandler<TelegramWidgetAuthCommand, AuthResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IJwtProvider _jwtProvider;
    private readonly ITelegramBotService _telegramBotService;

    public TelegramWidgetAuthCommandHandler(
        IApplicationDbContext context,
        IJwtProvider jwtProvider,
        ITelegramBotService telegramBotService)
    {
        _context = context;
        _jwtProvider = jwtProvider;
        _telegramBotService = telegramBotService;
    }

    public async Task<AuthResultDto> Handle(TelegramWidgetAuthCommand request, CancellationToken cancellationToken)
    {
        if (!_telegramBotService.IsConfigured)
            throw new InvalidOperationException("Telegram BotToken не настроен на сервере.");

        var tgUser = TelegramLoginWidgetValidator.Validate(request.Data, _telegramBotService.BotToken)
            ?? throw new UnauthorizedAccessException("Некорректная или просроченная подпись Telegram Login Widget.");

        return await TelegramUserAuthHelper.AuthenticateAsync(_context, _jwtProvider, tgUser, cancellationToken);
    }
}
