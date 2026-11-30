using MessageApp.Core.Domain;

namespace MessageApp.Core.Models;

/// <summary>Like every model here, described from the point of view of the user receiving it.</summary>
public sealed record MessageDto(
    string Id, string ClientId, string PartnerId, bool IsMine, string Text,
    DateTime SentAt, MessageStatus Status, bool IsDeleted)
{
    public static MessageDto For(Message message, string viewerId)
    {
        var isMine = message.SenderId == viewerId;
        return new(message.Id, message.ClientId, isMine ? message.RecipientId : message.SenderId, isMine,
            message.IsDeleted ? "" : message.Text, message.SentAt, message.Status, message.IsDeleted);
    }
}

public sealed record PersonDto(string Id, string Name, bool IsOnline, DateTime? LastSeenAt, bool IsContact);

public sealed record ConversationDto(PersonDto Partner, MessageDto LastMessage, int UnreadCount);

public sealed record MessagePageDto(IReadOnlyList<MessageDto> Messages, bool HasMore);

/// <summary>Messages sent to <paramref name="PartnerId"/> up to the id have reached this status.</summary>
public sealed record ReceiptDto(string PartnerId, MessageStatus Status, string UpToMessageId);

public sealed record PresenceDto(string UserId, bool IsOnline, DateTime? LastSeenAt);
