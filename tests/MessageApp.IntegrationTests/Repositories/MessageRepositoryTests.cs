using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using MessageApp.Infrastructure.Repositories;
using MessageApp.IntegrationTests.Infrastructure;

namespace MessageApp.IntegrationTests.Repositories;

public class MessageRepositoryTests(MongoFixture mongo)
{
    private static readonly DateTime Start = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly string AnaAndBob = Conversation.IdFor("ana", "bob");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<MessageRepository> CreateAsync() => new(await mongo.CreateContextAsync());

    private static NewMessage From(string sender, string recipient, string text = "hi", int second = 0, string? clientId = null) =>
        new(clientId ?? Guid.NewGuid().ToString(), sender, recipient, text, Start.AddSeconds(second));

    [Fact]
    public async Task AddAsync_RepeatedClientId_ReturnsTheStoredMessage()
    {
        var messages = await CreateAsync();

        var first = await messages.AddAsync(From("ana", "bob", "first", clientId: "c1"), Ct);
        var retry = await messages.AddAsync(From("ana", "bob", "retry", clientId: "c1"), Ct);

        Assert.Equal(first.Id, retry.Id);
        Assert.Equal("first", retry.Text);
    }

    [Fact]
    public async Task GetPageAsync_WithCursor_ReturnsPreviousPageOldestFirst()
    {
        var messages = await CreateAsync();
        for (var i = 0; i < 5; i++)
        {
            await messages.AddAsync(From("ana", "bob", $"{i}", i), Ct);
        }

        var newest = await messages.GetPageAsync(AnaAndBob, null, 2, Ct);
        var previous = await messages.GetPageAsync(AnaAndBob, newest[0].Id, 2, Ct);

        Assert.Equal(["3", "4"], newest.Select(m => m.Text));
        Assert.Equal(["1", "2"], previous.Select(m => m.Text));
    }

    [Fact]
    public async Task CountUnreadAsync_CountsOnlyReceivedUnreadUndeletedMessages()
    {
        var messages = await CreateAsync();
        var read = await messages.AddAsync(From("ana", "bob", second: 1), Ct);
        await messages.AddAsync(From("ana", "bob", second: 2), Ct);
        var deleted = await messages.AddAsync(From("ana", "bob", second: 3), Ct);
        await messages.AddAsync(From("bob", "ana", second: 4), Ct);
        await messages.MarkReadAsync(AnaAndBob, "bob", read.Id, Start, Ct);
        await messages.DeleteAsync(deleted.Id, Start, Ct);

        var unread = await messages.CountUnreadAsync("bob", Ct);

        Assert.Equal(1, Assert.Single(unread).Value);
    }

    [Fact]
    public async Task MarkReadAsync_UpToMessage_LeavesNewerAndOwnMessagesAlone()
    {
        var messages = await CreateAsync();
        var first = await messages.AddAsync(From("ana", "bob", second: 1), Ct);
        var own = await messages.AddAsync(From("bob", "ana", second: 2), Ct);
        var upTo = await messages.AddAsync(From("ana", "bob", second: 3), Ct);
        var newer = await messages.AddAsync(From("ana", "bob", second: 4), Ct);

        Assert.True(await messages.MarkReadAsync(AnaAndBob, "bob", upTo.Id, Start, Ct));

        var byId = (await messages.GetPageAsync(AnaAndBob, null, 10, Ct)).ToDictionary(m => m.Id, m => m.Status);
        Assert.Equal(MessageStatus.Read, byId[first.Id]);
        Assert.Equal(MessageStatus.Sent, byId[own.Id]);
        Assert.Equal(MessageStatus.Read, byId[upTo.Id]);
        Assert.Equal(MessageStatus.Sent, byId[newer.Id]);
    }

    [Fact]
    public async Task MarkReadAsync_NothingUnread_ReturnsFalse()
    {
        var messages = await CreateAsync();
        var message = await messages.AddAsync(From("ana", "bob"), Ct);
        await messages.MarkReadAsync(AnaAndBob, "bob", message.Id, Start, Ct);

        Assert.False(await messages.MarkReadAsync(AnaAndBob, "bob", message.Id, Start, Ct));
    }

    [Fact]
    public async Task MarkAllDeliveredAsync_SeveralSenders_ReturnsNewestMessageOfEach()
    {
        var messages = await CreateAsync();
        await messages.AddAsync(From("ana", "bob", second: 1), Ct);
        var lastFromAna = await messages.AddAsync(From("ana", "bob", second: 2), Ct);
        var fromCarl = await messages.AddAsync(From("carl", "bob", second: 3), Ct);

        var receipts = await messages.MarkAllDeliveredAsync("bob", Start, Ct);

        Assert.Equivalent(new[] { new Receipt("ana", lastFromAna.Id), new Receipt("carl", fromCarl.Id) }, receipts, strict: true);
        Assert.Equal(MessageStatus.Delivered, (await messages.FindAsync(fromCarl.Id, Ct))!.Status);
        Assert.Empty(await messages.MarkAllDeliveredAsync("bob", Start, Ct));
    }

    [Fact]
    public async Task DeleteAsync_ErasesText()
    {
        var messages = await CreateAsync();
        var message = await messages.AddAsync(From("ana", "bob", "secret"), Ct);

        await messages.DeleteAsync(message.Id, Start, Ct);

        var stored = (await messages.FindAsync(message.Id, Ct))!;
        Assert.True(stored.IsDeleted);
        Assert.Empty(stored.Text);
    }
}
