using System.Text.RegularExpressions;

namespace CodeVisual.Connector.Explain;

/// <summary>Says in simple words what a database command does and to which tables.</summary>
internal static partial class SqlText
{
    private const int MaxTables = 3;

    /// <summary>For example "read data from the ORDERS table and changed data in the STOCK table", or null if it is not clear.</summary>
    public static string? Explain(string? sql)
    {
        var work = Work(sql);
        return work.Count == 0 ? null : Join(work.Select(w => $"{w.Verb} {Named(w.Tables)}").ToList());
    }

    /// <summary>The same in fewer words: "searches "user management" by email".</summary>
    public static string? Short(string? sql) => Few(sql, ShortVerbs, "searches");

    /// <summary>The same for something that is over: "saved a change in "orders"".</summary>
    public static string? Past(string? sql) => Few(sql, PastVerbs, "searched");

    private static string? Few(string? sql, Dictionary<string, string> verbs, string search)
    {
        var work = Work(sql);
        if (work.Count == 0)
            return null;
        // Only a simple search has one clear answer to "by what".
        if (work is [{ Verb: "read data from", Tables: [var table] }] && SearchedBy().Match(sql!) is { Success: true } by)
            return $"{search} {Simple(table)} by {(NameText.Words(Name(by)) is var column && column == "id" ? "its id" : column)}";
        return Join(work.Select(w => $"{verbs[w.Verb]} {Few(w.Tables)}").ToList());
    }

    /// <summary>Whether this command adds, changes or removes data.</summary>
    public static bool Changes(string? sql) => Work(sql).Any(w => w.Verb is "added new data to" or "changed data in" or "removed data from");

    private static readonly Dictionary<string, string> ShortVerbs = new()
    {
        ["read data from"] = "reads", ["added new data to"] = "adds a new row to", ["changed data in"] = "saves a change in",
        ["removed data from"] = "removes something from", ["counted rows in"] = "counts what is in", ["checked if something exists in"] = "checks if there is something in"
    };

    private static readonly Dictionary<string, string> PastVerbs = new()
    {
        ["read data from"] = "read", ["added new data to"] = "added a new row to", ["changed data in"] = "saved a change in",
        ["removed data from"] = "removed something from", ["counted rows in"] = "counted what is in", ["checked if something exists in"] = "checked if there is something in"
    };

    private static string Few(List<string> tables) =>
        tables.Count <= 2 ? Join(tables.Select(Simple).ToList()) : $"{Simple(tables[0])} and {tables.Count - 1} more tables";

    /// <summary>"APP_USER_MANAGEMENT" becomes "user management", in quotes. The real name is in the details.</summary>
    private static string Simple(string table)
    {
        var name = Prefix().Replace(table, "");
        return $"\"{(name.Any(char.IsLower) ? NameText.Words(name) : name.Replace('_', ' ').Trim().ToLowerInvariant())}\"";
    }

    private static List<(string Verb, List<string> Tables)> Work(string? sql)
    {
        // One command can hold several statements. Keep the order, but say every kind of work only once.
        var work = new List<(string Verb, List<string> Tables)>();
        foreach (var statement in Quoted().Replace(sql ?? "", "''").Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (Read(statement) is not { } part)
                continue;
            var same = work.Find(w => w.Verb == part.Verb);
            if (same.Tables is null)
                work.Add(part);
            else
                same.Tables.AddRange(part.Tables.Except(same.Tables));
        }

        return work;
    }

    private static (string Verb, List<string> Tables)? Read(string statement)
    {
        if (Insert().Match(statement) is { Success: true } insert)
            return ("added new data to", [Name(insert)]);
        if (Update().Match(statement) is { Success: true } update)
            return ("changed data in", [Name(update)]);
        if (Delete().Match(statement) is { Success: true } delete)
            return ("removed data from", [Name(delete)]);
        if (!Select().IsMatch(statement))
            return null;

        var tables = From().Matches(statement).Select(Name).Distinct().ToList();
        if (tables.Count == 0)
            return null;
        return (Count().IsMatch(statement) ? "counted rows in" : Exists().IsMatch(statement) ? "checked if something exists in" : "read data from", tables);
    }

    private static string Name(Match match) => match.Groups["table"].Value.Split('.')[^1].Trim('"', '`', '[', ']');

    private static string Named(List<string> tables) => tables.Count == 1 ? $"the {tables[0]} table" : $"the tables {Join(Shorten(tables))}";

    private static List<string> Shorten(List<string> tables) =>
        tables.Count <= MaxTables ? tables : [.. tables.Take(MaxTables), $"{tables.Count - MaxTables} more"];

    private static string Join(IReadOnlyList<string> parts) =>
        parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";

    private const string Table = """(?<table>(?:["`\[]?\w+["`\]]?\.)*["`\[]?\w+["`\]]?)""";
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex("^(?:APP|TBL|T|X)_(?=.)", Options)]
    private static partial Regex Prefix();

    [GeneratedRegex(@"^[^()]*\bWHERE\s+" + Table + @"\s*=\s*(?:[@:$?]|\*\*\*\*)", Options)]
    private static partial Regex SearchedBy();

    [GeneratedRegex("'(?:[^']|'')*'")]
    private static partial Regex Quoted();

    [GeneratedRegex(@"^INSERT\s+INTO\s+" + Table, Options)]
    private static partial Regex Insert();

    [GeneratedRegex(@"^UPDATE\s+(?:ONLY\s+)?" + Table, Options)]
    private static partial Regex Update();

    [GeneratedRegex(@"^DELETE\s+FROM\s+" + Table, Options)]
    private static partial Regex Delete();

    [GeneratedRegex(@"^(?:SELECT|WITH)\b", Options)]
    private static partial Regex Select();

    [GeneratedRegex(@"^SELECT\s+count\s*\(", Options)]
    private static partial Regex Count();

    [GeneratedRegex(@"^SELECT\s+EXISTS\s*\(", Options)]
    private static partial Regex Exists();

    [GeneratedRegex(@"\b(?:FROM|JOIN)\s+(?!LATERAL\b|SELECT\b)" + Table, Options)]
    private static partial Regex From();
}
