using System.Text.RegularExpressions;
using CodeVisual.Connector.Python;
using CodeVisual.Connector.Traces;

namespace CodeVisual.Connector.Explain;

/// <summary>Turns names from the code into simple words: "UpdateLineAsync" becomes "change line".</summary>
internal static partial class NameText
{
    // Only words that are hardly ever the thing itself.
    private static readonly HashSet<string> LastVerbs = ["get", "list", "create", "add", "update", "delete", "remove", "save", "upload", "download", "send", "cancel"];

    private static readonly Dictionary<string, string> Verbs = new()
    {
        ["get"] = "get", ["fetch"] = "get", ["load"] = "load", ["read"] = "read", ["retrieve"] = "get", ["query"] = "look up",
        ["find"] = "find", ["search"] = "search for", ["list"] = "list", ["resolve"] = "work out",
        ["create"] = "create", ["add"] = "add", ["insert"] = "add", ["make"] = "make", ["generate"] = "create", ["build"] = "put together",
        ["update"] = "change", ["edit"] = "change", ["modify"] = "change", ["change"] = "change", ["patch"] = "change", ["set"] = "set",
        ["delete"] = "remove", ["remove"] = "remove", ["clear"] = "empty", ["cancel"] = "cancel", ["revert"] = "undo", ["restore"] = "bring back",
        ["save"] = "save", ["store"] = "save", ["record"] = "write down", ["write"] = "write", ["log"] = "write down",
        ["check"] = "check", ["validate"] = "check", ["verify"] = "check", ["ensure"] = "make sure of", ["authorize"] = "check if you are allowed to",
        ["send"] = "send", ["notify"] = "tell others about", ["publish"] = "send out", ["enqueue"] = "put in the waiting line", ["queue"] = "put in the waiting line",
        ["calculate"] = "calculate", ["compute"] = "calculate", ["count"] = "count", ["sum"] = "add up",
        ["convert"] = "convert", ["map"] = "convert", ["parse"] = "read and understand", ["format"] = "format", ["extract"] = "take out",
        ["upload"] = "upload", ["download"] = "download", ["export"] = "export", ["import"] = "import",
        ["start"] = "start", ["begin"] = "start", ["stop"] = "stop", ["run"] = "run", ["execute"] = "run", ["process"] = "work on", ["handle"] = "take care of",
        ["acquire"] = "take", ["release"] = "free", ["approve"] = "approve", ["reject"] = "reject", ["submit"] = "hand in",
        ["login"] = "log in", ["logout"] = "log out", ["register"] = "sign up", ["remember"] = "remember", ["apply"] = "apply", ["merge"] = "join", ["copy"] = "copy",
        ["pay"] = "pay", ["reserve"] = "keep aside", ["book"] = "book", ["assign"] = "assign", ["move"] = "move", ["open"] = "open", ["close"] = "close", ["lock"] = "lock", ["unlock"] = "unlock",
        ["complete"] = "finish", ["finish"] = "finish", ["refresh"] = "refresh", ["reset"] = "reset", ["sync"] = "bring up to date", ["render"] = "draw", ["print"] = "print", ["try"] = "try to",
        ["select"] = "choose", ["choose"] = "choose", ["scan"] = "scan", ["detect"] = "find", ["classify"] = "find the type of", ["analyze"] = "study", ["preview"] = "preview",
        ["rename"] = "rename", ["replace"] = "replace", ["sort"] = "sort", ["filter"] = "filter", ["show"] = "show", ["place"] = "place", ["charge"] = "charge", ["refund"] = "pay back", ["destroy"] = "remove", ["tell"] = "tell", ["confirm"] = "confirm", ["respond"] = "answer", ["reply"] = "answer"
    };

    private static readonly HashSet<string> WithoutArea = new(StringComparer.OrdinalIgnoreCase) { "Login", "LoginAsync", "Logout", "LogoutAsync", "Register", "RegisterAsync" };
    private static readonly HashSet<string> WithoutThe = ["the", "a", "an", "all", "any", "by", "if", "is", "for", "to", "as", "from", "and", "in", "with", "or", "on", "out"];

    /// <summary>What the function is for, going by its name only.</summary>
    public static string Job(string function)
    {
        var words = Words(function);
        // "log_in_first" is about the login, not about the log.
        if (words.StartsWith("log in", StringComparison.Ordinal) || words.StartsWith("log out", StringComparison.Ordinal))
            words = "log" + words[4..];
        words = VerbFirst(words);
        var first = words.Split(' ')[0];
        if (first == "heartbeat")
            return "say \"I am still here\"";
        if (!Verbs.TryGetValue(first, out var verb))
            return $"work with {words}";
        var rest = words[first.Length..].Trim();
        if (first is "enqueue" or "queue")
            return $"put the {(rest == "" ? "work" : rest)} in the waiting line";
        if (rest == "")
            return verb;
        var needsThe = !verb.EndsWith(" to", StringComparison.Ordinal) && !WithoutThe.Contains(rest.Split(' ')[0]);
        return $"{verb} {(needsThe ? "the " : "")}{rest.Replace("by id", "by its id")}";
    }

    /// <summary>The same, but a name of one word, such as "Save", also says what it is about: "save the orders".</summary>
    public static string Job(string function, string? className)
    {
        var job = Job(function);
        if (Words(function) is "enqueue" or "queue" || Words(function).Contains(' ') || !StartsWithVerb(function) || WithoutArea.Contains(function) || className is null || Area(className) is not { } area)
            return job;
        // "Detect" of "OpenCvPanelDetectionService" is about panels: neither the tool nor the work itself is the thing.
        var start = Words(function)[..Math.Min(5, Words(function).Length)];
        var thing = ToolWords().Replace(string.Join(' ', area.Split(' ').Where(w => !(w.EndsWith("ion", StringComparison.Ordinal) || w.EndsWith("ing", StringComparison.Ordinal)) || !w.StartsWith(start, StringComparison.Ordinal))), "").Trim();
        return $"{job} the {(thing == "" ? area : thing)}";
    }

    /// <summary>What a whole message is for. A controller function is often only a noun, so "Summary" for GET becomes "get the dashboard summary".</summary>
    public static string MessageJob(string function, string? className, string? method)
    {
        if (PythonNames.IsPython(className) && PythonNames.ViewJob(function, className!) is { } view)
            return view;
        if (StartsWithVerb(function) || method != "GET" || VerbFirst(Words(function)) != Words(function))
            return Job(function, className);
        var words = Words(function);
        return className is not null && Area(className) is { } area && !words.Contains(area) ? $"get the {area} {words}" : $"get the {words}";
    }

    /// <summary>Some names say the thing first: "history_get" becomes "get history".</summary>
    private static string VerbFirst(string words)
    {
        var at = words.LastIndexOf(' ');
        return at > 0 && !Verbs.ContainsKey(words.Split(' ')[0]) && LastVerbs.Contains(words[(at + 1)..]) ? $"{words[(at + 1)..]} {words[..at]}" : words;
    }

    public static bool StartsWithVerb(string function) => Verbs.ContainsKey(Words(function).Split(' ')[0]);

    /// <summary>The part of the app a class belongs to: "EditLockService" becomes "edit lock".</summary>
    public static string? Area(string className)
    {
        if (PythonNames.IsPython(className))
            return PythonNames.Area(className);
        var name = ShortName(className);
        var area = Words(ClassEnding().Replace(name, ""));
        return area == "" ? null : area;
    }

    /// <summary>A step's function as the user knows it: "OrderService.Create", or "order_service.create_order" in Python.</summary>
    public static string FunctionName(RawStep step) =>
        PythonNames.IsPython(step.Class) ? PythonNames.Function(step.Class!, step.Function) : $"{ShortName(step.Class!)}.{step.Function}";

    public static string ShortName(string fullName) => PythonNames.IsPython(fullName) ? PythonNames.Short(fullName) : fullName[(fullName.LastIndexOfAny(['.', '+']) + 1)..].Split('`')[0];

    /// <summary>"_ownPanelIds" becomes "own panel ids".</summary>
    public static string Words(string name)
    {
        name = name.Trim('_', '@');
        if (name.Length > 5 && name.EndsWith("Async", StringComparison.Ordinal))
            name = name[..^5];
        var words = WordStart().Split(name).SelectMany(w => w.Split('_')).Where(w => w != "");
        // Short forms such as "PDF" stay in capitals.
        return string.Join(' ', words.Select(w => w.Length > 1 && w.All(c => char.IsUpper(c) || char.IsDigit(c)) ? w : w.ToLowerInvariant()));
    }

    [GeneratedRegex("^(open cv|opencv|azure|aws|google|anthropic|claude|openai|skia|npgsql|postgres|sql|redis|smtp|http|pdfium)( |$)", RegexOptions.IgnoreCase)]
    private static partial Regex ToolWords();

    [GeneratedRegex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")]
    private static partial Regex WordStart();

    [GeneratedRegex("(Controller|Service|Queries|Query|Commands|Command|Repository|Handler|Manager|Provider|Client|Recorder|BackgroundService|HostedService|BackgroundWorker|Worker|BackgroundJob|Job|Consumer)$|(?<=Password)(Encryption|Hashing|Hash)?(Hasher|Service|Manager)$")]
    private static partial Regex ClassEnding();
}
