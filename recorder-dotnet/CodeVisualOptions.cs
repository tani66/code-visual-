using Microsoft.AspNetCore.Http;

namespace CodeVisual.Recorder;

public class CodeVisualOptions
{
    private static readonly HashSet<string> PageFileTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ".html", ".js", ".css", ".map", ".ico", ".png", ".jpg", ".jpeg", ".svg", ".webp", ".woff", ".woff2"
    };

    /// <summary>Requests to these paths are not recorded, for example "/health".</summary>
    public List<string> IgnorePaths { get; } = [];

    /// <summary>Address of the Connector. It must be on this computer.</summary>
    public Uri ConnectorUrl { get; set; } = new("http://127.0.0.1:5100");

    /// <summary>Whether to print the steps in the terminal too.</summary>
    public bool PrintToTerminal { get; set; } = true;

    // Loading the page and its files (css, js, images) is not a button's work, so skip it.
    internal bool ShouldRecord(HttpRequest request)
    {
        // OPTIONS is the browser asking for permission before the real message.
        if (HttpMethods.IsOptions(request.Method))
            return false;

        var path = request.Path;
        if (path == "/" || PageFileTypes.Contains(Path.GetExtension(path.Value ?? "")))
            return false;

        return !IgnorePaths.Any(ignored => path.StartsWithSegments(ignored));
    }
}
