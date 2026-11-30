using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using MongoDB.Driver;

namespace MessageApp.Infrastructure.Repositories;

public sealed class ConversationRepository(MongoContext context) : IConversationRepository
{
    public async Task RecordMessageAsync(Message message, CancellationToken ct = default)
    {
        // $max keeps concurrent sends from moving the conversation backwards.
        var update = Builders<Conversation>.Update
            .SetOnInsert(c => c.ParticipantIds, [message.SenderId, message.RecipientId])
            .Max(c => c.LastMessageId, message.Id)
            .Max(c => c.LastMessageAt, message.SentAt);

        Task Upsert() => context.Conversations.UpdateOneAsync(
            c => c.Id == message.ConversationId, update, new UpdateOptions { IsUpsert = true }, ct);

        try
        {
            await Upsert();
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // Both participants sent the first message at once: it exists now, so this one updates it.
            await Upsert();
        }
    }

    public async Task<IReadOnlyList<Conversation>> GetForUserAsync(string userId, CancellationToken ct = default) =>
        await context.Conversations
            .Find(Builders<Conversation>.Filter.AnyEq(c => c.ParticipantIds, userId))
            .SortByDescending(c => c.LastMessageAt)
            .ThenByDescending(c => c.LastMessageId)
            .ToListAsync(ct);
}
