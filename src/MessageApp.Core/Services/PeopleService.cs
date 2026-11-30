using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using MessageApp.Core.Models;

namespace MessageApp.Core.Services;

public sealed class PeopleService(
    IUserRepository users,
    IContactRepository contacts,
    IConversationRepository conversations,
    PresenceTracker presence,
    TimeProvider clock)
{
    public Task<User> SignInAsync(string? name, CancellationToken ct = default)
    {
        var userName = UserName.Parse(name);
        return users.GetOrCreateAsync(userName.Value, userName.Normalized, ct);
    }

    public async Task<PersonDto> AddContactAsync(string ownerId, string? name, CancellationToken ct = default)
    {
        var userName = UserName.Parse(name);
        var user = await users.GetOrCreateAsync(userName.Value, userName.Normalized, ct);
        if (user.Id == ownerId)
        {
            throw new InvalidInputException("You can't add yourself as a contact.");
        }

        if (!await contacts.AddAsync(ownerId, user.Id, ct))
        {
            throw new InvalidInputException($"{user.Name} is already in your contacts.");
        }

        return ToPerson(user, isContact: true);
    }

    public async Task RemoveContactAsync(string ownerId, string userId, CancellationToken ct = default)
    {
        if (!await contacts.RemoveAsync(ownerId, userId, ct))
        {
            throw new NotFoundException("Contact not found.");
        }
    }

    public async Task<IReadOnlyList<PersonDto>> GetContactsAsync(string ownerId, CancellationToken ct = default)
    {
        var found = await users.FindManyAsync(await contacts.GetContactIdsAsync(ownerId, ct), ct);
        return [.. found.Select(u => ToPerson(u, isContact: true)).OrderBy(p => p.Name, StringComparer.InvariantCultureIgnoreCase)];
    }

    /// <summary>Everyone who can see this user, and so should hear when their presence changes.</summary>
    public async Task<IReadOnlyList<string>> GetAudienceAsync(string userId, CancellationToken ct = default)
    {
        var owners = await contacts.GetOwnerIdsAsync(userId, ct);
        var chats = await conversations.GetForUserAsync(userId, ct);
        return [.. owners.Concat(chats.Select(c => c.PartnerOf(userId))).Distinct()];
    }

    public async Task<PresenceDto> RecordLastSeenAsync(string userId, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        await users.SetLastSeenAsync(userId, now, ct);
        return new PresenceDto(userId, IsOnline: false, now);
    }

    internal PersonDto ToPerson(User user, bool isContact) =>
        new(user.Id, user.Name, presence.IsOnline(user.Id), user.LastSeenAt, isContact);
}
