using MessageApp.Core.Domain;
using MessageApp.Infrastructure.Repositories;
using MessageApp.IntegrationTests.Infrastructure;

namespace MessageApp.IntegrationTests.Repositories;

public class ConversationRepositoryTests(MongoFixture mongo)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Message Message(string id, string sender, string recipient, int minute) => new()
    {
        Id = id,
        ClientId = id,
        ConversationId = Conversation.IdFor(sender, recipient),
        SenderId = sender,
        RecipientId = recipient,
        Text = "hi",
        SentAt = new DateTime(2026, 1, 1, 12, minute, 0, DateTimeKind.Utc),
    };

    [Fact]
    public async Task GetForUserAsync_OrdersByLastMessageDescendingAndExcludesOthers()
    {
        var conversations = new ConversationRepository(await mongo.CreateContextAsync());
        await conversations.RecordMessageAsync(Message("1", "ana", "bob", 1), Ct);
        await conversations.RecordMessageAsync(Message("2", "carl", "ana", 2), Ct);
        await conversations.RecordMessageAsync(Message("3", "bob", "carl", 3), Ct);
        await conversations.RecordMessageAsync(Message("4", "bob", "ana", 4), Ct);

        var result = await conversations.GetForUserAsync("ana", Ct);

        Assert.Equal(["bob", "carl"], result.Select(c => c.PartnerOf("ana")));
    }

    [Fact]
    public async Task RecordMessageAsync_OlderMessageArrivingLate_DoesNotMoveBackwards()
    {
        var conversations = new ConversationRepository(await mongo.CreateContextAsync());
        await conversations.RecordMessageAsync(Message("2", "ana", "bob", 2), Ct);

        await conversations.RecordMessageAsync(Message("1", "bob", "ana", 1), Ct);

        Assert.Equal("2", Assert.Single(await conversations.GetForUserAsync("ana", Ct)).LastMessageId);
    }

    [Fact]
    public async Task RecordMessageAsync_ConcurrentFirstMessages_CreateOneConversation()
    {
        var conversations = new ConversationRepository(await mongo.CreateContextAsync());

        await Task.WhenAll(Enumerable.Range(10, 20).Select(i =>
            conversations.RecordMessageAsync(i % 2 == 0 ? Message($"{i}", "ana", "bob", i) : Message($"{i}", "bob", "ana", i), Ct)));

        Assert.Equal("29", Assert.Single(await conversations.GetForUserAsync("bob", Ct)).LastMessageId);
    }
}
