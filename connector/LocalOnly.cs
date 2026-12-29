namespace CodeVisual.Connector;

/// <summary>
/// Other websites can also call localhost from the browser. This blocks them,
/// so no outside page can read your code or data.
/// </summary>
internal static class LocalOnly
{
    private static readonly HashSet<string> OurPages =
    [
        "http://localhost:5100", "http://127.0.0.1:5100",
        "http://localhost:5190", "http://127.0.0.1:5190" // npm run dev
    ];

    public static void UseLocalOnly(this WebApplication app) => app.Use(async (http, next) =>
    {
        var origin = http.Request.Headers.Origin.ToString();
        if (origin != "" && !OurPages.Contains(origin))
        {
            http.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        // The page itself cannot talk to any outside server either.
        http.Response.Headers.ContentSecurityPolicy =
            "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; frame-ancestors 'none'";
        http.Response.Headers.XContentTypeOptions = "nosniff";
        await next();
    });
}
