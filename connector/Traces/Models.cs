using System.Text.RegularExpressions;

namespace CodeVisual.Connector.Traces;

public static class StepKind
{
    public const string Api = "api";
    public const string Controller = "controller";
    public const string Service = "service";
    public const string External = "external";
    public const string Database = "database";
    public const string Other = "other";
    /// <summary>A background worker of the app. It works by itself, after a click is answered.</summary>
    public const string Worker = "worker";
}

/// <summary>One step, exactly as it came from the app.</summary>
public record RawStep
{
    public required string Id { get; init; }
    public string? ParentId { get; init; }
    public required string Kind { get; init; }
    public required string Title { get; init; }
    public required DateTime Start { get; init; }
    public required double DurationMs { get; init; }
    public string? App { get; init; }
    public string? Class { get; init; }
    public string? Function { get; init; }
    public int? ParameterCount { get; init; }
    public string? Method { get; init; }
    public string? Path { get; init; }
    public string? Route { get; init; }
    public string? Address { get; init; }
    public int? Status { get; init; }
    public bool Failed { get; init; }
    public string? Reason { get; init; }
    public string? Input { get; init; }
    public string? Output { get; init; }
    /// <summary>The interface the class was called by.</summary>
    public string? Interface { get; init; }
    /// <summary>The full path of the code file. Only Python apps send it.</summary>
    public string? File { get; init; }
    /// <summary>The background worker that did this, or null if it belongs to a click.</summary>
    public WorkerInfo? Worker { get; init; }
}

/// <summary>A background worker. Takes are the types it is given, and StepId is the parent of everything it starts itself.</summary>
public partial record WorkerInfo(string Name, string Function, IReadOnlyList<string> Takes, string StepId)
{
    /// <summary>The id of the click that started this work, if the app told us.</summary>
    public string? StartedBy { get; init; }
    public string? File { get; init; }

    /// <summary>Whether this step put work into a queue that this worker takes from.</summary>
    public bool TakesFrom(RawStep step) =>
        step.Kind == StepKind.Service
        && new[] { step.Class, step.Interface }.Any(name => name is not null && Takes.Contains(name) && (Queue().IsMatch(name) || HandsOver().IsMatch(step.Function ?? "")));

    [GeneratedRegex("(Queue|Channel|Bus|Buffer|Mailbox|Inbox|Outbox|Dispatcher|Scheduler)$")]
    private static partial Regex Queue();

    [GeneratedRegex("^(Try)?(Enqueue|Queue|Publish|Schedule|Post)")]
    private static partial Regex HandsOver();
}

public record LogLine(DateTime Time, string Level, string Text, string? StepId);

/// <summary>A step as shown on screen: in order, with simple text. Say and Fact are the short version. Job and Area come from the names of the function and its class.</summary>
public record StepView(
    RawStep Step,
    string? ParentId,
    double StartMs,
    bool FailedHere,
    string Say,
    string? Fact,
    string What,
    string Why,
    string? Job,
    string? Area,
    IReadOnlyList<LogLine> Logs)
{
    /// <summary>How often this step ran. Background work often does the same for every page of a file, and then it is shown once.</summary>
    public int Times { get; init; } = 1;
    /// <summary>The name of the class, or of the file for Python code without a class.</summary>
    public string? Name { get; init; }
    /// <summary>The well-known name of an outside service, such as "Azure file storage".</summary>
    public string? Service { get; init; }
}

public record RequestView(
    string Id,
    string? App,
    DateTime StartedAt,
    double DurationMs,
    string? Method,
    string? Path,
    int? Status,
    bool Failed,
    string AnswerSay,
    string? AnswerFact,
    string AnswerWhat,
    string AnswerWhy,
    string? AnswerData,
    IReadOnlyList<StepView> Steps)
{
    /// <summary>The class of the background worker, or null if this is a click.</summary>
    public string? Worker { get; init; }
    /// <summary>What the worker is for, going by its name, such as "PDF scope classification".</summary>
    public string? WorkerArea { get; init; }
    /// <summary>The requests that gave the worker this work. Empty if that is not known.</summary>
    public IReadOnlyList<string> StartedBy { get; init; } = [];
}
