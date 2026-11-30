namespace MessageApp.Core.Abstractions;

public interface IContactRepository
{
    /// <returns>False when the contact already existed.</returns>
    Task<bool> AddAsync(string ownerId, string userId, CancellationToken ct = default);
    Task<bool> RemoveAsync(string ownerId, string userId, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetContactIdsAsync(string ownerId, CancellationToken ct = default);

    /// <summary>The users who have <paramref name="userId"/> as a contact.</summary>
    Task<IReadOnlyList<string>> GetOwnerIdsAsync(string userId, CancellationToken ct = default);
}
