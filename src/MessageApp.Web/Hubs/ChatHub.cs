using MessageApp.Core.Domain;
using MessageApp.Core.Models;
using MessageApp.Core.Services;
using MessageApp.Web.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace MessageApp.Web.Hubs;

[Authorize]
public sealed class ChatHub(
    ChatService chat, PeopleService people, PresenceTracker presence, IHostApplicationLifetime lifetime) : Hub<IChatClient>
{
    private string UserId => Context.User!.GetId();

    public override async Task OnConnectedAsync()
    {
        // SignalR closes connections when shutdown starts, but still accepts ones that arrive just after.
        // Those clients would stay on a dying server; closing them makes them retry on its replacement.
        if (lifetime.ApplicationStopping.IsCancellationRequested)
        {
            Context.Abort();
            return;
        }

        if (presence.Connect(UserId, Context.ConnectionId))
        {
            await AnnounceAsync(new PresenceDto(UserId, IsOnline: true, LastSeenAt: null));
        }

        await DeliverPendingAsync(UserId);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (presence.Disconnect(UserId, Context.ConnectionId))
        {
            await AnnounceAsync(await people.RecordLastSeenAsync(UserId));
        }

        await base.OnDisconnectedAsync(exception);
    }

    public async Task<MessageDto> SendMessage(string partnerId, string text, string clientId)
    {
        var message = await chat.SendAsync(UserId, partnerId, text, clientId);
        var forSender = MessageDto.For(message, UserId);

        await Clients.User(UserId).MessageReceived(forSender);
        await Clients.User(partnerId).MessageReceived(MessageDto.For(message, partnerId));
        if (presence.IsOnline(partnerId))
        {
            await DeliverPendingAsync(partnerId);
        }

        return forSender;
    }

    public async Task MarkRead(string partnerId, string upToMessageId)
    {
        if (await chat.MarkReadAsync(UserId, partnerId, upToMessageId))
        {
            await Clients.User(UserId).ConversationRead(partnerId, upToMessageId);
            await Clients.User(partnerId).ReceiptReceived(new ReceiptDto(UserId, MessageStatus.Read, upToMessageId));
        }
    }

    public async Task DeleteMessage(string messageId)
    {
        var message = await chat.DeleteAsync(UserId, messageId);
        foreach (var userId in new[] { message.SenderId, message.RecipientId })
        {
            await Clients.User(userId).MessageDeleted(MessageDto.For(message, userId) with { Text = "", IsDeleted = true });
        }
    }

    public Task SetTyping(string partnerId, bool isTyping) => Clients.User(partnerId).TypingChanged(UserId, isTyping);

    private async Task DeliverPendingAsync(string recipientId)
    {
        foreach (var receipt in await chat.MarkDeliveredAsync(recipientId))
        {
            await Clients.User(receipt.SenderId)
                .ReceiptReceived(new ReceiptDto(recipientId, MessageStatus.Delivered, receipt.UpToMessageId));
        }
    }

    private async Task AnnounceAsync(PresenceDto change) =>
        await Clients.Users(await people.GetAudienceAsync(UserId)).PresenceChanged(change);
}
