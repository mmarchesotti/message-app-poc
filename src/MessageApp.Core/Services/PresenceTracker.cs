namespace MessageApp.Core.Services;

/// <summary>Tracks open connections in memory, so it only covers a single server.</summary>
public sealed class PresenceTracker
{
    private readonly Lock _lock = new();
    private readonly Dictionary<string, HashSet<string>> _connections = [];

    /// <returns>True when the user just came online.</returns>
    public bool Connect(string userId, string connectionId)
    {
        lock (_lock)
        {
            if (_connections.TryGetValue(userId, out var connections))
            {
                connections.Add(connectionId);
                return false;
            }

            _connections[userId] = [connectionId];
            return true;
        }
    }

    /// <returns>True when that was the user's last connection.</returns>
    public bool Disconnect(string userId, string connectionId)
    {
        lock (_lock)
        {
            if (!_connections.TryGetValue(userId, out var connections)
                || !connections.Remove(connectionId)
                || connections.Count > 0)
            {
                return false;
            }

            _connections.Remove(userId);
            return true;
        }
    }

    public bool IsOnline(string userId)
    {
        lock (_lock)
        {
            return _connections.ContainsKey(userId);
        }
    }
}
