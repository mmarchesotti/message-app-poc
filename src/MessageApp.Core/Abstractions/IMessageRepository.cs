using MessageApp.Core.Domain;

namespace MessageApp.Core.Abstractions;

public sealed record NewMessage(string ClientId, string SenderId, string RecipientId, string Text, DateTime SentAt);

/// <summary>The newest message a sender just had delivered or read.</summary>
public sealed record Receipt(string SenderId, string UpToMessageId);

public interface IMessageRepository
{
    /// <summary>Stores the message, or returns the stored one if the sender already used this client id.</summary>
    Task<Message> AddAsync(NewMessage message, CancellationToken ct = default);
    Task<Message?> FindAsync(string id, CancellationToken ct = default);
    Task<IReadOnlyList<Message>> FindManyAsync(IReadOnlyCollection<string> ids, CancellationToken ct = default);

    /// <summary>The newest <paramref name="limit"/> messages before <paramref name="beforeId"/>, oldest first.</summary>
    Task<IReadOnlyList<Message>> GetPageAsync(string conversationId, string? beforeId, int limit, CancellationToken ct = default);

    Task<IReadOnlyDictionary<string, int>> CountUnreadAsync(string recipientId, CancellationToken ct = default);

    /// <summary>Marks everything waiting for the recipient as delivered, with one receipt per sender.</summary>
    Task<IReadOnlyList<Receipt>> MarkAllDeliveredAsync(string recipientId, DateTime at, CancellationToken ct = default);

    /// <returns>False when there was nothing left to mark.</returns>
    Task<bool> MarkReadAsync(string conversationId, string recipientId, string upToMessageId, DateTime at, CancellationToken ct = default);

    /// <summary>Erases the text too, rather than only hiding it.</summary>
    Task DeleteAsync(string id, DateTime at, CancellationToken ct = default);
}
