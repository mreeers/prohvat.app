using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ProhvatApp.Application.Common.Interfaces;
using ProhvatApp.Domain.Entities;
using ProhvatApp.Domain.Enums;

namespace ProhvatApp.Application.Profile.Commands;

public record JoinCompanyResult(Guid ConversationId, string TargetUsername);

public record JoinCompanyRequestCommand(
    Guid SenderUserId,
    Guid TargetUserId,
    string? Message = null) : IRequest<JoinCompanyResult>;

public class JoinCompanyRequestCommandHandler : IRequestHandler<JoinCompanyRequestCommand, JoinCompanyResult>
{
    private readonly IApplicationDbContext _context;
    private readonly IRealtimeNotificationService _notificationService;

    public JoinCompanyRequestCommandHandler(
        IApplicationDbContext context,
        IRealtimeNotificationService notificationService)
    {
        _context = context;
        _notificationService = notificationService;
    }

    public async Task<JoinCompanyResult> Handle(JoinCompanyRequestCommand request, CancellationToken cancellationToken)
    {
        if (request.SenderUserId == request.TargetUserId)
            throw new ArgumentException("Нельзя присоединиться к самому себе.");

        var sender = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.SenderUserId, cancellationToken)
            ?? throw new KeyNotFoundException("Отправитель не найден.");

        var target = await _context.Users.FirstOrDefaultAsync(u => u.Id == request.TargetUserId, cancellationToken)
            ?? throw new KeyNotFoundException("Райдер не найден.");

        var senderName = sender.Username ?? sender.Name;
        var targetName = target.Username ?? target.Name;
        var now = DateTime.UtcNow;

        var existingConversation = await _context.Conversations
            .Include(c => c.Participants)
            .FirstOrDefaultAsync(c =>
                c.Type == ConversationType.Direct &&
                c.Participants.Any(p => p.UserId == request.SenderUserId) &&
                c.Participants.Any(p => p.UserId == request.TargetUserId),
                cancellationToken);

        Conversation conversation;
        if (existingConversation != null)
        {
            if (string.IsNullOrWhiteSpace(request.Message))
            {
                var hasMessages = await _context.ChatMessages
                    .AsNoTracking()
                    .AnyAsync(m => m.ConversationId == existingConversation.Id, cancellationToken);

                if (hasMessages)
                    return new JoinCompanyResult(existingConversation.Id, targetName);
            }

            conversation = existingConversation;
            conversation.UpdatedAt = now;
        }
        else
        {
            conversation = new Conversation
            {
                Id = Guid.NewGuid(),
                Type = ConversationType.Direct,
                Title = $"{senderName} & {targetName}",
                CreatedAt = now,
                UpdatedAt = now
            };
            _context.Conversations.Add(conversation);
            _context.ConversationParticipants.Add(new ConversationParticipant
            {
                ConversationId = conversation.Id,
                UserId = request.SenderUserId,
                JoinedAt = now
            });
            _context.ConversationParticipants.Add(new ConversationParticipant
            {
                ConversationId = conversation.Id,
                UserId = request.TargetUserId,
                JoinedAt = now
            });
        }

        var messageText = string.IsNullOrWhiteSpace(request.Message)
            ? "Привет! Увидел тебя на карте в режиме «Ищу компанию» — давай катнём вместе!"
            : request.Message.Trim();

        _context.ChatMessages.Add(new ChatMessage
        {
            Id = Guid.NewGuid(),
            ConversationId = conversation.Id,
            SenderId = request.SenderUserId,
            Text = messageText,
            CreatedAt = now,
            IsRead = false
        });

        var notifId = Guid.NewGuid();
        var notifText = $"🤝 @{senderName} хочет составить компанию на покатушку!";
        const string link = "/messages";

        _context.Notifications.Add(new Notification
        {
            Id = notifId,
            UserId = request.TargetUserId,
            Message = notifText,
            Link = link,
            IsRead = false,
            CreatedAt = now
        });

        await _context.SaveChangesAsync(cancellationToken);

        await _notificationService.SendNotificationAsync(
            request.TargetUserId,
            "Новая компания",
            notifText,
            link,
            notifId);

        return new JoinCompanyResult(conversation.Id, targetName);
    }
}
