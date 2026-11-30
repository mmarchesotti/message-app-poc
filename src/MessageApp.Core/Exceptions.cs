namespace MessageApp.Core;

/// <summary>An expected failure whose message is safe to show to the user.</summary>
public abstract class ChatException(string message) : Exception(message);

public sealed class InvalidInputException(string message) : ChatException(message);

public sealed class NotFoundException(string message) : ChatException(message);

public sealed class ForbiddenException(string message) : ChatException(message);
