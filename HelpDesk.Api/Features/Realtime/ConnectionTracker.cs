using System.Collections.Concurrent;

namespace HelpDesk.Api.Features.Realtime;

public class ConnectionTracker
{
    private readonly ConcurrentDictionary<(string ConnectionId, string Group), string> _groups = new();

    public void Add(string userId, string connectionId, string group) =>
        _groups[(connectionId, group)] = userId;

    public void Remove(string connectionId, string group) =>
        _groups.TryRemove((connectionId, group), out _);

    public bool Has(string connectionId, string group) =>
        _groups.ContainsKey((connectionId, group));

    public void RemoveConnection(string connectionId)
    {
        foreach (var key in _groups.Keys.Where(k => k.ConnectionId == connectionId))
        {
            _groups.TryRemove(key, out _);
        }
    }

    public List<(string ConnectionId, string Group)> Take(string userId, Guid tenantId, bool includeInbox)
    {
        var prefix = $"{tenantId}:";
        var result = new List<(string ConnectionId, string Group)>();

        foreach (var (key, user) in _groups)
        {
            if (user != userId || !key.Group.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (!includeInbox && key.Group.Contains(":inbox:", StringComparison.Ordinal)) continue;
            result.Add((key.ConnectionId, key.Group));
        }

        foreach (var (connectionId, group) in result)
        {
            _groups.TryRemove((connectionId, group), out _);
        }

        return result;
    }
}