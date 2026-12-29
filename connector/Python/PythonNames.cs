using System.Text.RegularExpressions;
using CodeVisual.Connector.Explain;

namespace CodeVisual.Connector.Python;

/// <summary>
/// In Python many functions are in no class, so the file takes the place of the class.
/// The full name is "services/orders.py", or "services/orders.py:Cart" for a class in that file.
/// </summary>
internal static partial class PythonNames
{
    /// <summary>The class that holds the functions of a file. read_python.py uses the same name.</summary>
    public const string FileClass = "File_";

    // The name of such a folder or file says what kind of code it is, not what it is about.
    private static readonly HashSet<string> Roles = new(StringComparer.OrdinalIgnoreCase)
    {
        "router", "routers", "route", "routes", "service", "services", "view", "views", "viewsets", "api", "apis", "endpoint", "endpoints", "controller", "controllers",
        "handler", "handlers", "model", "models", "schema", "schemas", "serializers", "crud", "repository", "repositories", "repo", "repos", "dao", "db", "database",
        "util", "utils", "helper", "helpers", "common", "core", "lib", "task", "tasks", "job", "jobs", "worker", "workers", "main", "app", "src", "server", "backend", "manage",
        "resources", "logic", "business", "usecases", "use_cases", "domain", "infrastructure", "v1", "v2", "v3", "__init__", "index", "blueprints", "modules", "deps", "dependencies"
    };

    private static readonly Dictionary<string, string> ViewJobs = new()
    {
        ["get"] = "get", ["retrieve"] = "get", ["head"] = "check", ["list"] = "list", ["post"] = "create", ["create"] = "create", ["put"] = "change", ["patch"] = "change", ["update"] = "change",
        ["partial_update"] = "change", ["delete"] = "remove", ["destroy"] = "remove"
    };

    public static bool IsPython(string? fullName) => fullName is not null && (fullName.EndsWith(".py", StringComparison.Ordinal) || fullName.Contains(".py:", StringComparison.Ordinal));

    /// <summary>The class part after the file, or "" for functions that are in no class.</summary>
    public static string ClassPart(string fullName) => fullName.IndexOf(".py:", StringComparison.Ordinal) is >= 0 and var at ? fullName[(at + 4)..] : "";

    /// <summary>"shop/order_service.py" becomes "order_service.py". Where only the folder tells files apart, it stays: "services/orders.py".</summary>
    public static string Short(string fullName)
    {
        if (ClassPart(fullName) is { Length: > 0 } inFile)
            return inFile.Split('.')[^1];
        var parts = fullName.Split('/');
        return parts.Length > 1 && (Roles.Contains(parts[^2]) || Roles.Contains(Stem(fullName))) ? $"{parts[^2]}/{parts[^1]}" : parts[^1];
    }

    /// <summary>The way a function is named in Python: "order_service.create_order".</summary>
    public static string Function(string fullName, string? function) => $"{(ClassPart(fullName) is { Length: > 0 } inFile ? inFile.Split('.')[^1] : Stem(fullName))}.{function}";

    public static string Stem(string fullName) => Path.GetFileNameWithoutExtension(fullName.Split(".py:")[0].Split('/')[^1]) is var stem && stem == "__init__"
        ? fullName.Split('/') is [.., var folder, _] ? folder : stem : stem;

    /// <summary>What the code is about: "order" for "services/order_service.py". Null if the name does not say it.</summary>
    public static string? Area(string fullName)
    {
        if (ClassPart(fullName) is { Length: > 0 } inFile)
            return NameText.Area(ViewEnding().Replace(inFile.Split('.')[^1], "")) is { } area && !Roles.Contains(area) ? area : null;

        var stem = string.Join('_', Stem(fullName).Split('_', StringSplitOptions.RemoveEmptyEntries).Where(word => !Roles.Contains(word)));
        if (stem != "")
            return NameText.Words(stem);
        // In Django every part of the app has its own folder: "orders/views.py".
        return fullName.Split('/') is [.., var folder, _] && !Roles.Contains(folder) ? NameText.Words(folder) : null;
    }

    /// <summary>
    /// The functions of a view are only called "get" or "post". What they are for is in the name of the class:
    /// "get" of OrderListView becomes "get the order list". Null for other functions.
    /// </summary>
    public static string? ViewJob(string function, string fullName)
    {
        if (ClassPart(fullName) == "" || !ViewJobs.TryGetValue(function, out var verb) || Area(fullName) is not { } area)
            return null;
        var words = area.Split(' ');
        // CreateOrderView and LoginView have their own verb. OrderCreateView has it at the end.
        if (NameText.StartsWithVerb(words[0]) && words[0] is not ("list" or "order" or "book"))
            return NameText.Job(string.Join('_', words));
        if (words.Length > 1 && ViewJobs.TryGetValue(words[^1], out var last) && words[^1] != "list")
            return $"{last} the {string.Join(' ', words[..^1])}";
        if (words.Length > 1 && (words[^1] == "detail" || words[^1] == "list" && verb != "get"))
            area = string.Join(' ', words[..^1]);
        return $"{verb} the {area}";
    }

    [GeneratedRegex("(ViewSet|APIView|View|Resource|Endpoint|Serializer|Schema)$")]
    private static partial Regex ViewEnding();
}
