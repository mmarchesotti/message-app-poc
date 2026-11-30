using MessageApp.Core.Models;

namespace MessageApp.Web.Hubs;

/// <summary>The events the server pushes to browsers.</summary>
public interface IChatClient
{
    Task MessageReceived(MessageDto message);
    Task MessageDeleted(MessageDto message);

    /// <summary>Messages this user sent were delivered or read.</summary>
    Task ReceiptReceived(ReceiptDto receipt);

    /// <summary>This user read a conversation, perhaps in another tab.</summary>
    Task ConversationRead(string partnerId, string upToMessageId);

    Task PresenceChanged(PresenceDto presence);
    Task TypingChanged(string userId, bool isTyping);
}
