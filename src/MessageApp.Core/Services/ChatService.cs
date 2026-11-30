using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using MessageApp.Core.Models;

namespace MessageApp.Core.Services;

public sealed class ChatService(
    IUserRepository users,
    IContactRepository contacts,
    IConversationRepository conversations,
    IMessageRepository messages,
    PeopleService people,
    TimeProvider clock)
{
    public const int PageSize = 40;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<IReadOnlyList<ConversationDto>> GetConversationsAsync(string userId, CancellationToken ct = default)
    {
        var chats = await conversations.GetForUserAsync(userId, ct);
        var partners = (await users.FindManyAsync([.. chats.Select(c => c.PartnerOf(userId))], ct)).ToDictionary(u => u.Id);
        var lastMessages = (await messages.FindManyAsync([.. chats.Select(c => c.LastMessageId)], ct)).ToDictionary(m => m.Id);
        var unread = await messages.CountUnreadAsync(userId, ct);
        var contactIds = (await contacts.GetContactIdsAsync(userId, ct)).ToHashSet();

        return [.. chats.Select(chat =>
        {
            var partnerId = chat.PartnerOf(userId);
            return new ConversationDto(
                people.ToPerson(partners[partnerId], contactIds.Contains(partnerId)),
                MessageDto.For(lastMessages[chat.LastMessageId], userId),
                unread.GetValueOrDefault(chat.Id));
        })];
    }

    public async Task<MessagePageDto> GetMessagesAsync(
        string userId, string partnerId, string? beforeId = null, CancellationToken ct = default)
    {
        // One extra message tells whether there is another page.
        var page = await messages.GetPageAsync(Conversation.IdFor(userId, partnerId), beforeId, PageSize + 1, ct);
        var hasMore = page.Count > PageSize;
        return new MessagePageDto([.. page.Skip(hasMore ? 1 : 0).Select(m => MessageDto.For(m, userId))], hasMore);
    }

    public async Task<Message> SendAsync(
        string senderId, string recipientId, string? text, string? clientId, CancellationToken ct = default)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            throw new InvalidInputException("Write a message.");
        }

        if (text.Length > Message.MaxLength)
        {
            throw new InvalidInputException($"Messages can have at most {Message.MaxLength} characters.");
        }

        if (!Guid.TryParse(clientId, out _))
        {
            throw new InvalidInputException("The message has an invalid client id.");
        }

        if (senderId == recipientId)
        {
            throw new InvalidInputException("You can't message yourself.");
        }

        if (await users.FindAsync(recipientId, ct) is null)
        {
            throw new NotFoundException("User not found.");
        }

        var message = await messages.AddAsync(new NewMessage(clientId, senderId, recipientId, text, Now), ct);

        // Also runs on a retry, which repairs a send that was cut off before this point.
        await conversations.RecordMessageAsync(message, ct);
        return message;
    }

    public Task<IReadOnlyList<Receipt>> MarkDeliveredAsync(string userId, CancellationToken ct = default) =>
        messages.MarkAllDeliveredAsync(userId, Now, ct);

    /// <returns>False when nothing changed.</returns>
    public Task<bool> MarkReadAsync(string userId, string partnerId, string upToMessageId, CancellationToken ct = default) =>
        messages.MarkReadAsync(Conversation.IdFor(userId, partnerId), userId, upToMessageId, Now, ct);

    public async Task<Message> DeleteAsync(string userId, string messageId, CancellationToken ct = default)
    {
        var message = await messages.FindAsync(messageId, ct);

        // Someone else's conversation looks the same as no message at all.
        if (message is null || (message.SenderId != userId && message.RecipientId != userId))
        {
            throw new NotFoundException("Message not found.");
        }

        if (message.SenderId != userId)
        {
            throw new ForbiddenException("You can only delete your own messages.");
        }

        await messages.DeleteAsync(messageId, Now, ct);
        return message;
    }
}
