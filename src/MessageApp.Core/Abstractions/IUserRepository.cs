using MessageApp.Core.Domain;

namespace MessageApp.Core.Abstractions;

public interface IUserRepository
{
    Task<User> GetOrCreateAsync(string name, string normalizedName, CancellationToken ct = default);
    Task<User?> FindAsync(string id, CancellationToken ct = default);
    Task<IReadOnlyList<User>> FindManyAsync(IReadOnlyCollection<string> ids, CancellationToken ct = default);
    Task SetLastSeenAsync(string id, DateTime lastSeenAt, CancellationToken ct = default);
}
