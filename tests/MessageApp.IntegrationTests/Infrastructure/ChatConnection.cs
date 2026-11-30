using System.Threading.Channels;
using MessageApp.Core.Models;
using Microsoft.AspNetCore.SignalR.Client;

namespace MessageApp.IntegrationTests.Infrastructure;

/// <summary>A hub connection that queues every pushed event so that tests can await them.</summary>
public sealed class ChatConnection : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public ChatConnection(HubConnection hub)
    {
        Hub = hub;
        hub.On<MessageDto>("MessageReceived", m => Messages.Writer.TryWrite(m));
        hub.On<MessageDto>("MessageDeleted", m => Deletions.Writer.TryWrite(m));
        hub.On<ReceiptDto>("ReceiptReceived", r => Receipts.Writer.TryWrite(r));
        hub.On<string, string>("ConversationRead", (id, upTo) => Reads.Writer.TryWrite((id, upTo)));
        hub.On<PresenceDto>("PresenceChanged", p => Presence.Writer.TryWrite(p));
        hub.On<string, bool>("TypingChanged", (id, typing) => Typing.Writer.TryWrite((id, typing)));
    }

    public HubConnection Hub { get; }
    public Channel<MessageDto> Messages { get; } = Channel.CreateUnbounded<MessageDto>();
    public Channel<MessageDto> Deletions { get; } = Channel.CreateUnbounded<MessageDto>();
    public Channel<ReceiptDto> Receipts { get; } = Channel.CreateUnbounded<ReceiptDto>();
    public Channel<(string PartnerId, string UpTo)> Reads { get; } = Channel.CreateUnbounded<(string, string)>();
    public Channel<PresenceDto> Presence { get; } = Channel.CreateUnbounded<PresenceDto>();
    public Channel<(string UserId, bool IsTyping)> Typing { get; } = Channel.CreateUnbounded<(string, bool)>();

    public static Task<T> NextAsync<T>(Channel<T> channel) =>
        channel.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask()
            .WaitAsync(Timeout, TestContext.Current.CancellationToken);

    public Task<MessageDto> SendAsync(string partnerId, string text, string? clientId = null) =>
        Hub.InvokeAsync<MessageDto>("SendMessage", partnerId, text, clientId ?? Guid.NewGuid().ToString(),
            TestContext.Current.CancellationToken);

    public Task InvokeAsync(string method, params object[] args) =>
        Hub.InvokeCoreAsync(method, args, TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => Hub.DisposeAsync();
}
