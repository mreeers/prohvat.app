using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Application.Chat.Commands; // for ChatMessageDto

namespace ProhvatApp.Application.Chat.Queries;

public record GetChatMessagesQuery(Guid ConversationId, Guid CurrentUserId, bool ResolveByRideId = false) : IRequest<List<ChatMessageDto>>;

public class GetChatMessagesQueryHandler : IRequestHandler<GetChatMessagesQuery, List<ChatMessageDto>>
{
    private readonly IApplicationDbContext _context;

    public GetChatMessagesQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<ChatMessageDto>> Handle(GetChatMessagesQuery request, CancellationToken cancellationToken)
    {
        var targetConversationId = request.ConversationId;

        if (request.ResolveByRideId)
        {
            var conversation = await _context.Conversations
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    c => c.Id == request.ConversationId || c.RideId == request.ConversationId,
                    cancellationToken);

            if (conversation == null)
                throw new UnauthorizedAccessException("Нет доступа к этому чату.");

            targetConversationId = conversation.Id;
        }

        var isParticipant = await _context.ConversationParticipants
            .AsNoTracking()
            .AnyAsync(
                p => p.ConversationId == targetConversationId && p.UserId == request.CurrentUserId,
                cancellationToken);

        if (!isParticipant)
            throw new UnauthorizedAccessException("Нет доступа к этому диалогу.");

        var messages = await _context.ChatMessages
            .Include(m => m.Sender)
            .Where(m => m.ConversationId == targetConversationId)
            .OrderBy(m => m.CreatedAt)
            .Select(m => new ChatMessageDto(
                m.Id,
                m.ConversationId,
                m.SenderId,
                m.Sender.Name,
                m.Sender.AvatarUrl,
                m.Text,
                m.CreatedAt
            ))
            .ToListAsync(cancellationToken);

        return messages;
    }
}
