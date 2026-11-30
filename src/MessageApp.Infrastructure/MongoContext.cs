using MessageApp.Core.Domain;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace MessageApp.Infrastructure;

public sealed class MongoContext(IMongoDatabase database)
{
    static MongoContext()
    {
        // The domain stays free of driver attributes, so it is mapped here.
        BsonClassMap.RegisterClassMap<User>(m => m.AutoMap());
        BsonClassMap.RegisterClassMap<Contact>(m => m.AutoMap());
        BsonClassMap.RegisterClassMap<Conversation>(m => m.AutoMap());
        BsonClassMap.RegisterClassMap<Message>(m => m.AutoMap());
    }

    public IMongoCollection<User> Users { get; } = database.GetCollection<User>("users");
    public IMongoCollection<Contact> Contacts { get; } = database.GetCollection<Contact>("contacts");
    public IMongoCollection<Conversation> Conversations { get; } = database.GetCollection<Conversation>("conversations");
    public IMongoCollection<Message> Messages { get; } = database.GetCollection<Message>("messages");

    public async Task EnsureIndexesAsync(CancellationToken ct = default)
    {
        var unique = new CreateIndexOptions { Unique = true };

        await Users.Indexes.CreateOneAsync(new CreateIndexModel<User>(
            Builders<User>.IndexKeys.Ascending(u => u.NormalizedName), unique), cancellationToken: ct);

        await Contacts.Indexes.CreateManyAsync(
        [
            new(Builders<Contact>.IndexKeys.Ascending(c => c.OwnerId).Ascending(c => c.UserId), unique),
            new(Builders<Contact>.IndexKeys.Ascending(c => c.UserId)),
        ], ct);

        await Conversations.Indexes.CreateOneAsync(new CreateIndexModel<Conversation>(
            Builders<Conversation>.IndexKeys.Ascending(c => c.ParticipantIds).Descending(c => c.LastMessageAt)), cancellationToken: ct);

        await Messages.Indexes.CreateManyAsync(
        [
            new(Builders<Message>.IndexKeys.Ascending(m => m.ConversationId).Descending(m => m.Id)),
            new(Builders<Message>.IndexKeys.Ascending(m => m.SenderId).Ascending(m => m.ClientId), unique),
            new(Builders<Message>.IndexKeys.Ascending(m => m.RecipientId).Ascending(m => m.ReadAt)),
            new(Builders<Message>.IndexKeys.Ascending(m => m.RecipientId).Ascending(m => m.DeliveredAt)),
        ], ct);
    }
}
