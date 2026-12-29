using CodeVisual.Connector.Traces;

namespace CodeVisual.Connector.Explain;

/// <summary>Ready-made simple text for common things. No AI is used here.</summary>
internal static class FixedText
{
    public static string What(RawStep step) => step.Kind switch
    {
        StepKind.Api => $"The browser sent a {step.Method} request: {step.Path}",
        StepKind.Controller => $"{ShortName(step)} took the message and ran {step.Function}",
        StepKind.Service => $"The {step.Function} function of {ShortName(step)} ran",
        StepKind.External => $"The app {Asked(step.Method)} an external service: {step.Address}",
        StepKind.Database => SqlText.Explain(step.Output) is { } work ? $"The app {work}" : "The app used the database",
        StepKind.Worker => $"{ShortName(step)} did work in the background",
        _ => $"Something ran inside the app: {step.Title}"
    };

    public static string Why(RawStep step, RawStep? parent) => step.Kind switch
    {
        StepKind.Api => step.Method switch
        {
            "GET" => "The page needed data to show. This kind of message is called GET. It only reads and changes nothing.",
            "POST" => "Someone pressed a button, or the page needed some work done. This kind of message is called POST.",
            "PUT" or "PATCH" => $"Something was edited on the page and has to be saved. This kind of message is called {step.Method}.",
            "DELETE" => "Something was deleted on the page. This kind of message is called DELETE.",
            _ => "The page needed something from the backend."
        },
        StepKind.Controller => parent?.Route is { } route
            ? $"Every message has an address, called a URL. The address /{route.TrimStart('/')} belongs to this function."
            : "The address of the message, called a URL, belongs to this function.",
        StepKind.External => $"{Caller(parent)} needed something from an external service.",
        StepKind.Database => $"{Caller(parent)} needed to read or save data.",
        StepKind.Worker => "A background worker runs all the time behind the app. It waits for work and does it by itself, so the page does not have to wait.",
        _ => $"{Caller(parent)} asked for it."
    };

    public static string? Reason(RawStep step, bool hasController) => step.Status switch
    {
        404 when !hasController => "No controller was found for this URL. The URL may be wrong",
        405 => "The URL is right, but it does not accept this method (GET, POST)",
        401 => "You need to log in first",
        403 => "You do not have permission for this",
        { } status => Status(status),
        null => null
    };

    public static string AnswerWhat(int? status) => status switch
    {
        null => "The answer came back",
        < 400 => $"The answer {status} came back: it worked",
        404 => "The answer 404 came back: not found",
        _ => $"The answer {status} came back: there was a problem"
    };

    public static string AnswerWhy(int? status) => status is null ? "The answer had no status number, so we are not sure" : Status(status.Value);

    private static string Status(int status) => status switch
    {
        201 => "201 means: it worked and something new was created",
        204 => "204 means: it worked and there is nothing to show",
        < 300 => $"{status} means: it worked",
        < 400 => $"{status} means: the browser was sent to another place",
        400 or 422 => $"{status} means: the browser sent data that is not valid",
        401 => "401 means: not logged in",
        403 => "403 means: no permission",
        404 => "404 means: what was asked for was not found",
        < 500 => $"{status} means: something was wrong with the browser's request",
        _ => $"{status} means: something went wrong inside the server"
    };

    private static string Asked(string? method) => method switch
    {
        "GET" => "asked for something from",
        "HEAD" => "checked if something exists at",
        "POST" => "sent something to",
        "PUT" or "PATCH" => "saved something at",
        "DELETE" => "removed something from",
        _ => $"sent a {method} request to"
    };

    private static string Caller(RawStep? parent) => parent switch
    {
        null => "The app",
        { Class: not null } => $"{ShortName(parent)} ({parent.Function})",
        { Kind: StepKind.Api } => "The backend",
        _ => parent.Title
    };

    private static string ShortName(RawStep step) =>
        step.Class is { } name ? NameText.ShortName(name) : step.Title;
}
