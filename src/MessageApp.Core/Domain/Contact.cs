namespace MessageApp.Core.Domain;

public sealed class Contact
{
    public required string Id { get; init; }
    public required string OwnerId { get; init; }
    public required string UserId { get; init; }
}
