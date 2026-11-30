using MessageApp.Core;
using MessageApp.Core.Abstractions;
using MessageApp.Core.Domain;
using MessageApp.Core.Services;

namespace MessageApp.UnitTests;

public class ChatServiceTests : ServiceTestBase
{
    private static readonly string ClientId = Guid.NewGuid().ToString();

    public ChatServiceTests() => Users.FindAsync(Bob, Ct).Returns(User(Bob, "Bob"));

    [Fact]
    public async Task SendAsync_ValidMessage_StoresTrimmedTextAndAdvancesConversation()
    {
        var stored = Message("1", Ana, Bob);
        Messages.AddAsync(new NewMessage(ClientId, Ana, Bob, "hello", Now), Ct).Returns(stored);

        var result = await Chat.SendAsync(Ana, Bob, "  hello\n", ClientId, Ct);

        Assert.Same(stored, result);
        await Conversations.Received(1).RecordMessageAsync(stored, Ct);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \n\t ")]
    public async Task SendAsync_EmptyText_Throws(string? text) =>
        await AssertSendRejectedAsync<InvalidInputException>(Bob, text, ClientId);

    [Fact]
    public async Task SendAsync_TooLongText_Throws() =>
        await AssertSendRejectedAsync<InvalidInputException>(Bob, new string('a', Core.Domain.Message.MaxLength + 1), ClientId);

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-guid")]
    public async Task SendAsync_InvalidClientId_Throws(string? clientId) =>
        await AssertSendRejectedAsync<InvalidInputException>(Bob, "hi", clientId);

    [Fact]
    public async Task SendAsync_ToSelf_Throws() =>
        await AssertSendRejectedAsync<InvalidInputException>(Ana, "hi", ClientId);

    [Fact]
    public async Task SendAsync_UnknownRecipient_Throws() =>
        await AssertSendRejectedAsync<NotFoundException>("nobody", "hi", ClientId);

    [Fact]
    public async Task GetConversationsAsync_CombinesPartnerPreviewAndUnreadCount()
    {
        var conversationId = Conversation.IdFor(Ana, Bob);
        Conversations.GetForUserAsync(Ana, Ct).Returns(
            [new Conversation { Id = conversationId, ParticipantIds = [Ana, Bob], LastMessageId = "1", LastMessageAt = Now }]);
        Users.FindManyAsync(default!, Ct).ReturnsForAnyArgs([User(Bob, "Bob")]);
        Messages.FindManyAsync(default!, Ct).ReturnsForAnyArgs([Message("1", Bob, Ana, "preview")]);
        Messages.CountUnreadAsync(Ana, Ct).Returns(new Dictionary<string, int> { [conversationId] = 3 });

        var conversation = Assert.Single(await Chat.GetConversationsAsync(Ana, Ct));

        Assert.Equal("Bob", conversation.Partner.Name);
        Assert.False(conversation.Partner.IsContact);
        Assert.Equal("preview", conversation.LastMessage.Text);
        Assert.False(conversation.LastMessage.IsMine);
        Assert.Equal(3, conversation.UnreadCount);
    }

    [Theory]
    [InlineData(ChatService.PageSize, false)]
    [InlineData(ChatService.PageSize + 1, true)]
    public async Task GetMessagesAsync_ReportsWhetherOlderMessagesExist(int available, bool expectedHasMore)
    {
        Messages.GetPageAsync(Conversation.IdFor(Ana, Bob), null, ChatService.PageSize + 1, Ct)
            .Returns([.. Enumerable.Range(0, available).Select(i => Message($"{i}", Ana, Bob))]);

        var page = await Chat.GetMessagesAsync(Ana, Bob, ct: Ct);

        Assert.Equal(expectedHasMore, page.HasMore);
        Assert.Equal(ChatService.PageSize, page.Messages.Count);
        Assert.Equal($"{available - 1}", page.Messages[^1].Id);
    }

    [Fact]
    public async Task DeleteAsync_OwnMessage_Deletes()
    {
        Messages.FindAsync("1", Ct).Returns(Message("1", Ana, Bob));

        await Chat.DeleteAsync(Ana, "1", Ct);

        await Messages.Received(1).DeleteAsync("1", Now, Ct);
    }

    [Fact]
    public async Task DeleteAsync_PartnersMessage_IsForbidden()
    {
        Messages.FindAsync("1", Ct).Returns(Message("1", Bob, Ana));

        await Assert.ThrowsAsync<ForbiddenException>(() => Chat.DeleteAsync(Ana, "1", Ct));

        await Messages.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default, Ct);
    }

    [Fact]
    public async Task DeleteAsync_OtherPeoplesConversation_LooksLikeNotFound()
    {
        Messages.FindAsync("1", Ct).Returns(Message("1", Bob, "carl-id"));

        await Assert.ThrowsAsync<NotFoundException>(() => Chat.DeleteAsync(Ana, "1", Ct));
    }

    private async Task AssertSendRejectedAsync<TException>(string recipientId, string? text, string? clientId)
        where TException : Exception
    {
        await Assert.ThrowsAsync<TException>(() => Chat.SendAsync(Ana, recipientId, text, clientId, Ct));
        await Messages.DidNotReceiveWithAnyArgs().AddAsync(default!, Ct);
    }
}
