using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Auth.DTOs;
using ProhvatApp.Application.Common.Interfaces;

namespace ProhvatApp.Application.Auth.Queries;

public record GetLinkedProvidersQuery(Guid UserId) : IRequest<LinkedProvidersResultDto>;

public class GetLinkedProvidersQueryHandler : IRequestHandler<GetLinkedProvidersQuery, LinkedProvidersResultDto>
{
    private readonly IApplicationDbContext _context;

    public GetLinkedProvidersQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<LinkedProvidersResultDto> Handle(
        GetLinkedProvidersQuery request,
        CancellationToken cancellationToken)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw new KeyNotFoundException("Пользователь не найден.");

        var logins = await _context.ExternalLogins
            .AsNoTracking()
            .Where(l => l.UserId == request.UserId)
            .OrderBy(l => l.LinkedAt)
            .ToListAsync(cancellationToken);

        var result = new LinkedProvidersResultDto
        {
            HasPassword = !string.IsNullOrWhiteSpace(user.PasswordHash),
            Email = user.Email,
            Providers = logins.Select(l => new LinkedProviderDto
            {
                Provider = l.Provider,
                ProviderUsername = l.ProviderUsername,
                ProviderEmail = l.ProviderEmail,
                LinkedAt = l.LinkedAt
            }).ToList()
        };

        if (user.TelegramId.HasValue)
        {
            result.Providers.Insert(0, new LinkedProviderDto
            {
                Provider = "telegram",
                ProviderUsername = user.TelegramUsername,
                ProviderEmail = null,
                LinkedAt = null
            });
        }

        return result;
    }
}
