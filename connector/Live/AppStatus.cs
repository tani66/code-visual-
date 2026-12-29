using System.Collections.Concurrent;
using CodeVisual.Connector.Code;

namespace CodeVisual.Connector.Live;

/// <summary>AppFolder is where the app itself is. Folder is the whole project around it.</summary>
public record ConnectedApp(string Name, string? Folder, string? AppFolder);

/// <summary>Which apps are connected right now. After 8 seconds of silence an app counts as disconnected.</summary>
public class AppStatus
{
    private static readonly TimeSpan Alive = TimeSpan.FromSeconds(8);
    private readonly ConcurrentDictionary<string, (string? Folder, DateTime LastSeen)> _apps = new();

    public void Seen(string? name, string? folder) =>
        _apps.AddOrUpdate(name ?? "Unnamed app", (folder, DateTime.UtcNow), (_, old) => (folder ?? old.Folder, DateTime.UtcNow));

    public IReadOnlyList<ConnectedApp> Connected() => List(a => DateTime.UtcNow - a.LastSeen < Alive);

    /// <summary>Every app since the start, also the ones that have stopped. Their requests are still in the history.</summary>
    public IReadOnlyList<ConnectedApp> Known() => List(_ => true);

    private List<ConnectedApp> List(Func<(string? Folder, DateTime LastSeen), bool> wanted) => _apps
        .Where(a => wanted(a.Value))
        .Select(a => new ConnectedApp(a.Key, a.Value.Folder is { } folder ? ProjectRoot.Find(folder) : null, a.Value.Folder))
        .OrderBy(a => a.Name)
        .ToList();
}
