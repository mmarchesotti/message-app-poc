using MessageApp.Core.Domain;

namespace MessageApp.Core.Abstractions;

public interface IConversationRepository
{
    /// <summary>Creates or advances the conversation; an older message never replaces a newer one.</summary>
    Task RecordMessageAsync(Message message, CancellationToken ct = default);

    /// <summary>The user's conversations, latest message first.</summary>
    Task<IReadOnlyList<Conversation>> GetForUserAsync(string userId, CancellationToken ct = default);
}
