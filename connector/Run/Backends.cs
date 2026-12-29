using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.RegularExpressions;
using CodeVisual.Connector.Code;
using CodeVisual.Connector.Live;

namespace CodeVisual.Connector.Run;

/// <summary>A backend that Code Visual can run. State is "ready", "busy" (its port is in use) or "connected".</summary>
public record Backend(string Path, string Name, string? Url, string State, int? BusyPort);

public record BackendList(IReadOnlyList<Backend> Backends, IReadOnlyList<string> OtherLanguages);

/// <summary>Finds the .NET and Python backends in the chosen folder and runs one with the Recorder added from outside.</summary>
internal partial class Backends(ProjectFolder project, AppStatus apps, IHostEnvironment environment)
{
    private static readonly Dictionary<string, string> OtherLanguageFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["requirements.txt"] = "Python",
        ["pyproject.toml"] = "Python",
        ["pom.xml"] = "Java",
        ["build.gradle"] = "Java",
        ["go.mod"] = "Go",
        ["composer.json"] = "PHP"
    };

    private static readonly string[] BestStart = ["django", "script", "app", "factory"];

    [GeneratedRegex(@"(^|/)(tests?|testing|examples?|docs)/|(^|/)(test_|conftest)[^/]*$", RegexOptions.IgnoreCase)]
    private static partial Regex IsTest();

    public BackendList Find()
    {
        var files = project.Files().ToList();
        var busyPorts = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners().Select(l => l.Port).ToHashSet();
        var connected = apps.Connected().Select(a => a.AppFolder).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

        Backend Describe(ProjectFile file, string name, string folder, string? url)
        {
            var busyPort = Ports(url).Where(busyPorts.Contains).Cast<int?>().FirstOrDefault();
            var state = connected.Contains(folder) ? "connected" : busyPort is null ? "ready" : "busy";
            return new Backend(file.Path, name, url, state, busyPort);
        }

        var dotnet = files.Where(IsWebProject).Select(file =>
        {
            var folder = Path.GetDirectoryName(file.FullPath)!;
            return Describe(file, Path.GetFileNameWithoutExtension(file.Path), folder, ReadUrl(folder));
        });
        // Several files of one app can look like its start. The one that starts itself is the way its author runs it.
        var python = files.Where(f => f.Python?.App is not null && !IsTest().IsMatch(f.Path)).GroupBy(f => f.Python!.App!.Folder, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(f => Array.IndexOf(BestStart, f.Python!.App!.Kind)).ThenBy(f => f.Path.Length).First())
            .Select(file => Describe(file, file.Python!.App!.Name, file.Python.App.Folder, $"http://127.0.0.1:{file.Python.App.Port}"));
        var backends = dotnet.Concat(python).OrderBy(b => b.Path).ToList();

        var others = files.Select(f => OtherLanguageFiles.GetValueOrDefault(Path.GetFileName(f.Path))).OfType<string>().Distinct().Where(o => o != "Python" || !files.Any(f => f.Python?.App is not null)).ToList();
        return new BackendList(backends, others);
    }

    /// <summary>Opens a window that builds and runs the backend. Returns the reason if that is not possible.</summary>
    public string? Run(string path)
    {
        // Only a backend from our own list can be started, never a path that someone sends.
        var backend = Find().Backends.FirstOrDefault(b => b.Path == path);
        if (backend is null || project.Find(path) is not { } file)
            return "This backend was not found in the chosen folder.";
        if (backend.State == "connected")
            return "This backend is already running with Code Visual.";
        if (backend.State == "busy")
            return $"Port {backend.BusyPort} is in use. Stop your backend first, then try again.";

        var script = Path.GetFullPath(Path.Combine(environment.ContentRootPath, "..", "run-with-code-visual.ps1"));
        var window = new ProcessStartInfo("powershell.exe") { UseShellExecute = true };
        foreach (var argument in new[] { "-NoProfile", "-NoExit", "-ExecutionPolicy", "Bypass", "-File", script, file.FullPath })
            window.ArgumentList.Add(argument);

        using var process = Process.Start(window);
        return process is null ? "The window could not be opened." : null;
    }

    private static bool IsWebProject(ProjectFile file) =>
        file.Path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase)
        && !file.Path.EndsWith("CodeVisual.Connector.csproj", StringComparison.OrdinalIgnoreCase) // this program itself
        && File.ReadAllText(file.FullPath).Contains("Microsoft.NET.Sdk.Web", StringComparison.OrdinalIgnoreCase);

    // Only the address is taken from launchSettings.json. Its other values may be secret and are not shown.
    private static string? ReadUrl(string folder)
    {
        var file = Path.Combine(folder, "Properties", "launchSettings.json");
        if (!File.Exists(file))
            return null;

        try
        {
            using var settings = JsonDocument.Parse(File.ReadAllText(file),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
            foreach (var profile in settings.RootElement.GetProperty("profiles").EnumerateObject())
            {
                if (profile.Value.TryGetProperty("commandName", out var command) && command.GetString() == "Project")
                    return profile.Value.TryGetProperty("applicationUrl", out var url) ? url.GetString() : null;
            }
        }
        catch (Exception error) when (error is JsonException or KeyNotFoundException or InvalidOperationException or IOException)
        {
            // An unreadable file only means that the address is not known.
        }
        return null;
    }

    private static IEnumerable<int> Ports(string? urls) => (urls ?? "")
        .Split(';', StringSplitOptions.RemoveEmptyEntries)
        .Select(url => Uri.TryCreate(url, UriKind.Absolute, out var address) ? address.Port : 0)
        .Where(port => port > 0);
}
