using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Auth.DTOs;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Auth.Commands;

public record ExchangeOAuthCodeCommand(string Code) : IRequest<AuthResultDto>;

public class ExchangeOAuthCodeCommandHandler : IRequestHandler<ExchangeOAuthCodeCommand, AuthResultDto>
{
    private readonly IApplicationDbContext _context;
    private readonly IJwtProvider _jwtProvider;
    private readonly IOAuthExchangeCodeStore _exchangeCodes;

    public ExchangeOAuthCodeCommandHandler(
        IApplicationDbContext context,
        IJwtProvider jwtProvider,
        IOAuthExchangeCodeStore exchangeCodes)
    {
        _context = context;
        _jwtProvider = jwtProvider;
        _exchangeCodes = exchangeCodes;
    }

    public async Task<AuthResultDto> Handle(ExchangeOAuthCodeCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            throw new InvalidOperationException("Код OAuth недействителен или истёк.");

        var data = _exchangeCodes.ConsumeExchangeCode(request.Code.Trim())
            ?? throw new InvalidOperationException("Код OAuth недействителен или истёк.");

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == data.UserId, cancellationToken)
            ?? throw new InvalidOperationException("Пользователь не найден.");

        return new AuthResultDto
        {
            Token = _jwtProvider.GenerateToken(user),
            Name = user.Name,
            Email = user.Email,
            ReturnUrl = data.ReturnUrl
        };
    }
}
