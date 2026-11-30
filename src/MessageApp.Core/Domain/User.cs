namespace MessageApp.Core.Domain;

public sealed class User
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string NormalizedName { get; init; }
    public DateTime? LastSeenAt { get; init; }
}
