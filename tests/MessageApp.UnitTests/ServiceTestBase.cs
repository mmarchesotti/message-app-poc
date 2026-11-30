using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using MessageApp.Core.Services;
using Microsoft.Extensions.Time.Testing;

namespace MessageApp.UnitTests;

public abstract class ServiceTestBase
{
    protected const string Ana = "ana-id";
    protected const string Bob = "bob-id";

    protected ServiceTestBase()
    {
        People = new PeopleService(Users, Contacts, Conversations, Presence, Clock);
        Chat = new ChatService(Users, Contacts, Conversations, Messages, People, Clock);
        Users.FindManyAsync(default!, Ct).ReturnsForAnyArgs([]);
        Contacts.GetContactIdsAsync(default!, Ct).ReturnsForAnyArgs([]);
        Contacts.GetOwnerIdsAsync(default!, Ct).ReturnsForAnyArgs([]);
        Conversations.GetForUserAsync(default!, Ct).ReturnsForAnyArgs([]);
        Messages.FindManyAsync(default!, Ct).ReturnsForAnyArgs([]);
        Messages.CountUnreadAsync(default!, Ct).ReturnsForAnyArgs(new Dictionary<string, int>());
    }

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected IUserRepository Users { get; } = Substitute.For<IUserRepository>();
    protected IContactRepository Contacts { get; } = Substitute.For<IContactRepository>();
    protected IConversationRepository Conversations { get; } = Substitute.For<IConversationRepository>();
    protected IMessageRepository Messages { get; } = Substitute.For<IMessageRepository>();
    protected PresenceTracker Presence { get; } = new();
    protected FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
    protected PeopleService People { get; }
    protected ChatService Chat { get; }

    protected DateTime Now => Clock.GetUtcNow().UtcDateTime;

    protected static User User(string id, string name) => new() { Id = id, Name = name, NormalizedName = name.ToUpperInvariant() };

    protected static Message Message(string id, string sender, string recipient, string text = "hi", DateTime? deletedAt = null) => new()
    {
        Id = id,
        ClientId = id,
        ConversationId = Conversation.IdFor(sender, recipient),
        SenderId = sender,
        RecipientId = recipient,
        Text = text,
        SentAt = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc),
        DeletedAt = deletedAt,
    };
}
