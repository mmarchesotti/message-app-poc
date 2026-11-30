using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MessageApp.Infrastructure.Repositories;

public sealed class ContactRepository(MongoContext context) : IContactRepository
{
    public async Task<bool> AddAsync(string ownerId, string userId, CancellationToken ct = default)
    {
        try
        {
            await context.Contacts.InsertOneAsync(
                new Contact { Id = ObjectId.GenerateNewId().ToString(), OwnerId = ownerId, UserId = userId },
                cancellationToken: ct);
            return true;
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            return false;
        }
    }

    public async Task<bool> RemoveAsync(string ownerId, string userId, CancellationToken ct = default) =>
        (await context.Contacts.DeleteOneAsync(c => c.OwnerId == ownerId && c.UserId == userId, ct)).DeletedCount > 0;

    public async Task<IReadOnlyList<string>> GetContactIdsAsync(string ownerId, CancellationToken ct = default) =>
        await context.Contacts.Find(c => c.OwnerId == ownerId).Project(c => c.UserId).ToListAsync(ct);

    public async Task<IReadOnlyList<string>> GetOwnerIdsAsync(string userId, CancellationToken ct = default) =>
        await context.Contacts.Find(c => c.UserId == userId).Project(c => c.OwnerId).ToListAsync(ct);
}
