using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using ProhvatApp.Application.Auth.DTOs;
using ProhvatApp.Application.Common.Helpers;
using ProhvatApp.Application.Common.Interfaces;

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

        return await TelegramUserAuthHelper.AuthenticateAsync(_context, _jwtProvider, tgUser, cancellationToken);
    }
}
