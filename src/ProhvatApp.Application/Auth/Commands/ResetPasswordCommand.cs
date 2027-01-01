using System;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Auth.Security;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Auth.Commands;

public record ResetPasswordCommand(string Token, string NewPassword) : IRequest;

public class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand>
{
    private readonly IApplicationDbContext _context;

    public ResetPasswordCommandHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task Handle(ResetPasswordCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
            throw new ArgumentException("Новый пароль должен содержать минимум 6 символов.");

        if (string.IsNullOrWhiteSpace(request.Token))
            throw new InvalidOperationException("Ссылка для сброса пароля недействительна или истекла.");

        var tokenHash = PasswordResetTokenHelper.HashToken(request.Token.Trim());
        var resetToken = await _context.PasswordResetTokens
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);

        if (resetToken == null ||
            resetToken.UsedAt.HasValue ||
            resetToken.ExpiresAt <= DateTime.UtcNow)
        {
            throw new InvalidOperationException("Ссылка для сброса пароля недействительна или истекла.");
        }

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == resetToken.UserId, cancellationToken);
        if (user == null)
            throw new InvalidOperationException("Ссылка для сброса пароля недействительна или истекла.");

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        resetToken.UsedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
