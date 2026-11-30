using System.Net.Http.Json;
using MessageApp.Core.Domain;
using MessageApp.Core.Models;
using MessageApp.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using static MessageApp.IntegrationTests.Infrastructure.ChatConnection;

namespace MessageApp.IntegrationTests.Web;

public sealed class ChatHubTests(MongoFixture mongo) : IAsyncLifetime
{
    private readonly ChatAppFactory _app = new(mongo);
    private HttpClient _ana = null!;
    private HttpClient _bob = null!;
    private string _anaId = null!;
    private string _bobId = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _ana = await _app.SignInAsync("Ana");
        _bob = await _app.SignInAsync("Bob");
        _bobId = (await ChatAppFactory.AddContactAsync(_ana, "Bob")).Id;
        _anaId = (await ChatAppFactory.AddContactAsync(_bob, "Ana")).Id;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static async Task<ConversationDto[]> ConversationsAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<ConversationDto[]>("/api/conversations", TestJson.Options, Ct))!;

    [Fact]
    public async Task Connect_Anonymous_IsRejected()
    {
        var response = await _app.CreateAnonymousClient().PostAsync("/hubs/chat/negotiate", null, Ct);

        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SendMessage_RecipientOnline_ArrivesAndIsMarkedDelivered()
    {
        await using var ana = await _app.ConnectAsync("Ana");
        await using var bob = await _app.ConnectAsync("Bob");

        var sent = await ana.SendAsync(_bobId, "hello");

        var received = await NextAsync(bob.Messages);
        Assert.Equal((sent.Id, "hello", _anaId, false), (received.Id, received.Text, received.PartnerId, received.IsMine));
        Assert.Equal(new ReceiptDto(_bobId, MessageStatus.Delivered, sent.Id), await NextAsync(ana.Receipts));
    }

    [Fact]
    public async Task SendMessage_SendersOtherTab_ReceivesItAsOwn()
    {
        await using var tab1 = await _app.ConnectAsync("Ana");
        await using var tab2 = await _app.ConnectAsync("Ana");

        await tab1.SendAsync(_bobId, "hello");

        Assert.True((await NextAsync(tab2.Messages)).IsMine);
    }

    [Fact]
    public async Task SendMessage_RecipientOffline_IsDeliveredWhenTheyConnect()
    {
        await using var ana = await _app.ConnectAsync("Ana");
        var sent = await ana.SendAsync(_bobId, "hello");
        Assert.False(ana.Receipts.Reader.TryRead(out _));

        await using var bob = await _app.ConnectAsync("Bob");

        Assert.Equal(new ReceiptDto(_bobId, MessageStatus.Delivered, sent.Id), await NextAsync(ana.Receipts));
    }

    [Fact]
    public async Task SendMessage_RetriedWithSameClientId_IsStoredOnce()
    {
        await using var ana = await _app.ConnectAsync("Ana");
        var clientId = Guid.NewGuid().ToString();

        await ana.SendAsync(_bobId, "hello", clientId);
        await ana.SendAsync(_bobId, "hello", clientId);

        var page = await _bob.GetFromJsonAsync<MessagePageDto>($"/api/conversations/{_anaId}/messages", TestJson.Options, Ct);
        Assert.Single(page!.Messages);
    }

    [Fact]
    public async Task SendMessage_Invalid_ReportsReason()
    {
        await using var ana = await _app.ConnectAsync("Ana");

        var error = await Assert.ThrowsAsync<HubException>(() => ana.SendAsync(_bobId, "  "));

        Assert.Contains("Write a message.", error.Message);
    }

    [Fact]
    public async Task SendMessage_IsNotSeenByThirdParties()
    {
        await using var ana = await _app.ConnectAsync("Ana");
        await using var bob = await _app.ConnectAsync("Bob");
        await using var carl = await _app.ConnectAsync("Carl");

        await ana.SendAsync(_bobId, "secret");
        await NextAsync(bob.Messages);

        var carlClient = await _app.SignInAsync("Carl");
        Assert.False(carl.Messages.Reader.TryRead(out _));
        Assert.Empty(await ConversationsAsync(carlClient));
    }

    [Fact]
    public async Task MarkRead_UnreadMessage_ClearsBadgeAndNotifiesBothUsers()
    {
        await using var ana = await _app.ConnectAsync("Ana");
        var sent = await ana.SendAsync(_bobId, "hello");
        Assert.Equal(1, Assert.Single(await ConversationsAsync(_bob)).UnreadCount);
        await using var bob = await _app.ConnectAsync("Bob");
        await NextAsync(ana.Receipts); // delivered

        await bob.InvokeAsync("MarkRead", _anaId, sent.Id);

        Assert.Equal(new ReceiptDto(_bobId, MessageStatus.Read, sent.Id), await NextAsync(ana.Receipts));
        Assert.Equal((_anaId, sent.Id), await NextAsync(bob.Reads));
        Assert.Equal(0, Assert.Single(await ConversationsAsync(_bob)).UnreadCount);
    }

    [Fact]
    public async Task Conversations_AreOrderedByLastMessageWithPreview()
    {
        await using var ana = await _app.ConnectAsync("Ana");
        var carl = await ChatAppFactory.AddContactAsync(_ana, "Carl");
        await ana.SendAsync(_bobId, "to bob");
        await ana.SendAsync(carl.Id, "to carl");
        await ana.SendAsync(_bobId, "bob again");

        var conversations = await ConversationsAsync(_ana);

        Assert.Equal(["Bob", "Carl"], conversations.Select(c => c.Partner.Name));
        Assert.Equal("bob again", conversations[0].LastMessage.Text);
    }

    [Fact]
    public async Task Conversations_FromStranger_AreMarkedAsNotContact()
    {
        await using var carl = await _app.ConnectAsync("Carl");
        await carl.SendAsync(_bobId, "hi, it's Carl");

        Assert.False(Assert.Single(await ConversationsAsync(_bob)).Partner.IsContact);
    }

    [Fact]
    public async Task DeleteMessage_Own_DisappearsForBothUsers()
    {
        await using var ana = await _app.ConnectAsync("Ana");
        await using var bob = await _app.ConnectAsync("Bob");
        var sent = await ana.SendAsync(_bobId, "oops");

        await ana.InvokeAsync("DeleteMessage", sent.Id);

        var deletion = await NextAsync(bob.Deletions);
        Assert.Equal((sent.Id, _anaId, "", true), (deletion.Id, deletion.PartnerId, deletion.Text, deletion.IsDeleted));
        Assert.True(Assert.Single(await ConversationsAsync(_bob)).LastMessage.IsDeleted);
    }

    [Fact]
    public async Task DeleteMessage_Partners_IsRefused()
    {
        await using var ana = await _app.ConnectAsync("Ana");
        await using var bob = await _app.ConnectAsync("Bob");
        var sent = await ana.SendAsync(_bobId, "keep");

        await Assert.ThrowsAsync<HubException>(() => bob.InvokeAsync("DeleteMessage", sent.Id));

        Assert.False(Assert.Single(await ConversationsAsync(_bob)).LastMessage.IsDeleted);
    }

    [Fact]
    public async Task Presence_ConnectAndDisconnect_IsAnnouncedToContacts()
    {
        await using var ana = await _app.ConnectAsync("Ana");

        var bob = await _app.ConnectAsync("Bob");
        Assert.Equal((_bobId, true), await NextPresenceAsync(ana));

        await bob.DisposeAsync();
        Assert.Equal((_bobId, false), await NextPresenceAsync(ana));
    }

    [Fact]
    public async Task SetTyping_ReachesPartner()
    {
        await using var ana = await _app.ConnectAsync("Ana");
        await using var bob = await _app.ConnectAsync("Bob");

        await ana.InvokeAsync("SetTyping", _bobId, true);

        Assert.Equal((_anaId, true), await NextAsync(bob.Typing));
    }

    private static async Task<(string, bool)> NextPresenceAsync(ChatConnection connection)
    {
        var presence = await NextAsync(connection.Presence);
        return (presence.UserId, presence.IsOnline);
    }
}
