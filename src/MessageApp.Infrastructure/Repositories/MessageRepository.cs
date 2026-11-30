using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MessageApp.Infrastructure.Repositories;

public sealed class MessageRepository(MongoContext context) : IMessageRepository
{
    public async Task<Message> AddAsync(NewMessage message, CancellationToken ct = default)
    {
        var document = new Message
        {
            Id = ObjectId.GenerateNewId(message.SentAt).ToString(),
            ClientId = message.ClientId,
            ConversationId = Conversation.IdFor(message.SenderId, message.RecipientId),
            SenderId = message.SenderId,
            RecipientId = message.RecipientId,
            Text = message.Text,
            SentAt = message.SentAt,
        };

        try
        {
            await context.Messages.InsertOneAsync(document, cancellationToken: ct);
            return document;
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return await context.Messages
                .Find(m => m.SenderId == message.SenderId && m.ClientId == message.ClientId)
                .SingleAsync(ct);
        }
    }

    public async Task<Message?> FindAsync(string id, CancellationToken ct = default) =>
        await context.Messages.Find(m => m.Id == id).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Message>> FindManyAsync(IReadOnlyCollection<string> ids, CancellationToken ct = default) =>
        await context.Messages.Find(Builders<Message>.Filter.In(m => m.Id, ids)).ToListAsync(ct);

    public async Task<IReadOnlyList<Message>> GetPageAsync(
        string conversationId, string? beforeId, int limit, CancellationToken ct = default)
    {
        var filter = Builders<Message>.Filter.Eq(m => m.ConversationId, conversationId);
        if (beforeId is not null)
        {
            filter &= Builders<Message>.Filter.Lt(m => m.Id, beforeId);
        }

        var page = await context.Messages.Find(filter).SortByDescending(m => m.Id).Limit(limit).ToListAsync(ct);
        page.Reverse();
        return page;
    }

    public async Task<IReadOnlyDictionary<string, int>> CountUnreadAsync(string recipientId, CancellationToken ct = default)
    {
        var counts = await context.Messages.Aggregate()
            .Match(m => m.RecipientId == recipientId && m.ReadAt == null && m.DeletedAt == null)
            .Group(m => m.ConversationId, g => new { ConversationId = g.Key, Count = g.Count() })
            .ToListAsync(ct);
        return counts.ToDictionary(c => c.ConversationId, c => c.Count);
    }

    public async Task<IReadOnlyList<Receipt>> MarkAllDeliveredAsync(
        string recipientId, DateTime at, CancellationToken ct = default)
    {
        var pending = await context.Messages.Aggregate()
            .Match(m => m.RecipientId == recipientId && m.DeliveredAt == null)
            .Group(m => m.SenderId, g => new { SenderId = g.Key, LastId = g.Max(m => m.Id)! })
            .ToListAsync(ct);

        foreach (var sender in pending)
        {
            // Bounded by id, so a message that arrives meanwhile is not marked without a receipt.
            await context.Messages.UpdateManyAsync(
                Builders<Message>.Filter.Eq(m => m.RecipientId, recipientId)
                & Builders<Message>.Filter.Eq(m => m.SenderId, sender.SenderId)
                & Builders<Message>.Filter.Eq(m => m.DeliveredAt, null)
                & Builders<Message>.Filter.Lte(m => m.Id, sender.LastId),
                Builders<Message>.Update.Set(m => m.DeliveredAt, at), cancellationToken: ct);
        }

        return pending.ConvertAll(p => new Receipt(p.SenderId, p.LastId));
    }

    public async Task<bool> MarkReadAsync(
        string conversationId, string recipientId, string upToMessageId, DateTime at, CancellationToken ct = default)
    {
        var unread = Builders<Message>.Filter.Eq(m => m.ConversationId, conversationId)
            & Builders<Message>.Filter.Eq(m => m.RecipientId, recipientId)
            & Builders<Message>.Filter.Eq(m => m.ReadAt, null)
            & Builders<Message>.Filter.Lte(m => m.Id, upToMessageId);

        // Read implies delivered; an earlier delivery time is kept.
        await context.Messages.UpdateManyAsync(
            unread & Builders<Message>.Filter.Eq(m => m.DeliveredAt, null),
            Builders<Message>.Update.Set(m => m.DeliveredAt, at), cancellationToken: ct);
        var result = await context.Messages.UpdateManyAsync(
            unread, Builders<Message>.Update.Set(m => m.ReadAt, at), cancellationToken: ct);
        return result.ModifiedCount > 0;
    }

    public Task DeleteAsync(string id, DateTime at, CancellationToken ct = default) =>
        context.Messages.UpdateOneAsync(m => m.Id == id,
            Builders<Message>.Update.Set(m => m.DeletedAt, at).Set(m => m.Text, ""), cancellationToken: ct);
}
