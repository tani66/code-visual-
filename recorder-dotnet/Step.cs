using System.Diagnostics;

namespace CodeVisual.Recorder;

/// <summary>One step inside a request.</summary>
internal record Step(string Kind, string Name, DateTime Start, TimeSpan Duration, string? StatusCode, bool Failed, string? Reason)
{
    public static Step From(Activity activity)
    {
        var (kind, name) = activity switch
        {
            { Source.Name: StepTags.SourceName } =>
                (Tag(activity, StepTags.Kind) == "controller" ? "Controller" : "Service", activity.DisplayName),
            _ when (Tag(activity, "db.system.name") ?? Tag(activity, "db.system")) is { } database => ("Database", database),
            { Kind: ActivityKind.Server } => ("API call", $"{Tag(activity, "http.request.method")} {Tag(activity, "url.path")}"),
            { Kind: ActivityKind.Client } => ("External call", $"{Tag(activity, "http.request.method")} {AddressWithoutQuery(activity)}"),
            _ => ("Internal work", activity.DisplayName)
        };

        return new Step(
            kind,
            name,
            activity.StartTimeUtc,
            activity.Duration,
            Tag(activity, "http.response.status_code"),
            activity.Status == ActivityStatusCode.Error,
            activity.StatusDescription ?? Tag(activity, "error.type"));
    }

    private static string? Tag(Activity activity, string key) => activity.GetTagItem(key)?.ToString();

    // The part of a URL after ? may hold a token or password, so it is never written.
    private static string? AddressWithoutQuery(Activity activity) =>
        Uri.TryCreate(Tag(activity, "url.full"), UriKind.Absolute, out var url)
            ? url.Authority + url.AbsolutePath
            : Tag(activity, "server.address");
}
