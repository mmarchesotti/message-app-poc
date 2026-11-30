using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MessageApp.Infrastructure.Repositories;

public sealed class UserRepository(MongoContext context) : IUserRepository
{
    public async Task<User> GetOrCreateAsync(string name, string normalizedName, CancellationToken ct = default)
    {
        var existing = await FindByNameAsync(normalizedName, ct);
        if (existing is not null)
        {
            return existing;
        }

        var user = new User { Id = ObjectId.GenerateNewId().ToString(), Name = name, NormalizedName = normalizedName };
        try
        {
            await context.Users.InsertOneAsync(user, cancellationToken: ct);
            return user;
        }
        catch (MongoWriteException e) when (e.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // A concurrent request created it first.
            return (await FindByNameAsync(normalizedName, ct))!;
        }
    }

    public async Task<User?> FindAsync(string id, CancellationToken ct = default) =>
        await context.Users.Find(u => u.Id == id).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<User>> FindManyAsync(IReadOnlyCollection<string> ids, CancellationToken ct = default) =>
        await context.Users.Find(Builders<User>.Filter.In(u => u.Id, ids)).ToListAsync(ct);

    public Task SetLastSeenAsync(string id, DateTime lastSeenAt, CancellationToken ct = default) =>
        context.Users.UpdateOneAsync(u => u.Id == id,
            Builders<User>.Update.Set(u => u.LastSeenAt, lastSeenAt), cancellationToken: ct);

    private async Task<User?> FindByNameAsync(string normalizedName, CancellationToken ct) =>
        await context.Users.Find(u => u.NormalizedName == normalizedName).FirstOrDefaultAsync(ct);
}
