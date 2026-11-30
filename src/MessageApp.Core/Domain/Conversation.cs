namespace MessageApp.Core.Domain;

public sealed class Conversation
{
    public required string Id { get; init; }
    public required IReadOnlyList<string> ParticipantIds { get; init; }
    public required string LastMessageId { get; init; }
    public required DateTime LastMessageAt { get; init; }

    /// <summary>Same id regardless of argument order, so a pair can never have two conversations.</summary>
    public static string IdFor(string userId, string otherUserId) =>
        string.CompareOrdinal(userId, otherUserId) < 0
            ? $"{userId}:{otherUserId}"
            : $"{otherUserId}:{userId}";

    public string PartnerOf(string userId) => ParticipantIds.Single(id => id != userId);
}
