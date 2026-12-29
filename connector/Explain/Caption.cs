using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CodeVisual.Connector.Traces;

namespace CodeVisual.Connector.Explain;

/// <summary>One short sentence for each step, and one exact fact from the recorded data. No AI is used here.</summary>
internal static partial class Caption
{
    private const int MaxNames = 4;
    private const int MaxValue = 40;

    public static string Say(RawStep step, RawStep? parent, IReadOnlyList<RawStep> inside, string? job) => step.Kind switch
    {
        StepKind.Api => job is null ? "The page sends a message to the backend." : $"The page asks the backend: {job}.",
        StepKind.Controller => $"{Name(step)} takes the message {Helpers(inside) switch
        {
            [] => $"and does the job: {job}",
            [var one] => $"and gives the job to {one}",
            [var one, var two] => $"and gives the job to {one} and {two}",
            var many => $"and gives the job to {many[0]} and {many.Count - 1} more"
        }}.",
        StepKind.Service => $"{Name(step)} {Does(job ?? $"do {step.Title}")}.",
        StepKind.Database => $"{Caller(parent)} {SqlText.Short(step.Output) ?? "uses the database"}.",
        StepKind.External => $"{Caller(parent)} asks an external service: {Tools.ServiceName(step.Address) ?? step.Address}.",
        StepKind.Worker => $"{Name(step)} starts to work by itself.",
        _ => $"{Caller(parent)} does one more thing: {step.Title}."
    };

    /// <summary>What went in or came out, in a few words. Null if there is nothing worth saying.</summary>
    public static string? Fact(RawStep step, bool failedHere, RawStep? controller)
    {
        if (failedHere)
            return step.Reason is { } reason ? $"It went wrong here: {ErrorName().Replace(reason, "")}" : "It went wrong here.";
        return step.Kind switch
        {
            StepKind.Api => Names(controller?.Input) is { } sent ? $"It sends: {sent}." : null,
            StepKind.Service when !step.Failed => Result(step.Output),
            StepKind.External when step.Status is { } status => $"It answered {status}.",
            _ => null
        };
    }

    public static string SayAnswer(bool failed) => failed ? "The page gets the answer: it did not work." : "The page gets the answer: it worked.";

    public static string? AnswerFact(RawStep root, RawStep? controller) =>
        root.Failed ? $"{FixedText.AnswerWhy(root.Status)}." : Names(controller?.Output) is { } back ? $"It gets back: {back}." : null;

    /// <summary>"change the line" becomes "changes the line".</summary>
    public static string Does(string job)
    {
        switch (job)
        {
            case "log in": return "logs you in";
            case "log out": return "logs you out";
            case "sign up": return "signs you up";
        }
        var end = job.IndexOf(' ');
        var (verb, rest) = end < 0 ? (job, "") : (job[..end], job[end..]);
        return verb switch
        {
            [.., 's' or 'x' or 'o'] or [.., 'c' or 's', 'h'] => verb + "es",
            [.., not ('a' or 'e' or 'i' or 'o' or 'u'), 'y'] => verb[..^1] + "ies",
            _ => verb + "s"
        } + rest;
    }

    // "InvalidOperationException: No money" says enough without the name of the error. The name is in the details.
    [GeneratedRegex(@"^\w+(?:Exception|Error): (?=\S)")]
    private static partial Regex ErrorName();

    private static string? Result(string? output)
    {
        if (output is null || Read(output) is not { } read)
            return null;
        // Many apps wrap every answer in an object that says if it worked.
        if (read.Node is JsonObject wrapped && Find(wrapped, "IsSuccess") is JsonValue ok && ok.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
        {
            if (!ok.GetValue<bool>())
                return Find(wrapped, "Error") is JsonValue error ? $"The result: it did not work, {error}." : "The result: it did not work.";
            read = (true, Find(wrapped, "Value"));
            if (read.Node is null)
                return "The result: it worked.";
        }

        return read.Node switch
        {
            null => "The result: empty.",
            JsonArray { Count: 0 } => "The result: an empty list.",
            JsonArray list => $"The result: a list of {Length(list)}.",
            JsonObject => Names(read.Node.ToJsonString(), withLength: true) is { } names ? $"It gives back: {names}." : null,
            JsonValue value => value.GetValueKind() switch
            {
                JsonValueKind.True => "The result: yes.",
                JsonValueKind.False => "The result: no.",
                _ when value.ToString() == Recorder.SecretMask.Hidden => "The result is hidden, because it is secret.",
                _ when value.ToString() is { Length: > 0 and <= MaxValue } text && !Guid.TryParse(text, out _) => $"The result: {text}.",
                _ => null
            },
            _ => null
        };
    }

    // A list that was too long ends with a text such as "... 1000 in total".
    private static string Length(JsonArray list) =>
        list[^1] is JsonValue last && last.GetValueKind() == JsonValueKind.String && last.ToString() is ['.', '.', '.', ' ', .. var rest] && rest.EndsWith(" in total", StringComparison.Ordinal)
            ? rest[..^9]
            : list.Count.ToString();

    /// <summary>The names of the filled fields: {"request":{"Email":"a","Password":"****"}} becomes "email and password".</summary>
    private static string? Names(string? json, bool withLength = false)
    {
        if (json is null || Read(json)?.Node is not JsonObject fields)
            return null;
        var names = fields
            .SelectMany(f => f.Value is JsonObject inner ? inner.Where(i => i.Value is not null) : f.Value is null ? [] : [f])
            .Where(f => f.Key != "...").Select(f => withLength && f.Value is JsonArray list && NameText.Words(f.Key) is { Length: > 0 } name
                ? $"{name} ({(list.Count == 0 ? "none" : Length(list))})" : NameText.Words(f.Key)).Where(n => n != "").Distinct().ToList();
        return names.Count switch
        {
            0 => null,
            1 => names[0],
            <= MaxNames => $"{string.Join(", ", names.SkipLast(1))} and {names[^1]}",
            _ => $"{string.Join(", ", names.Take(MaxNames - 1))} and {names.Count - MaxNames + 1} more"
        };
    }

    private static (bool Ok, JsonNode? Node)? Read(string json)
    {
        try { return (true, JsonNode.Parse(json)); }
        catch (JsonException) { return null; }
    }

    private static JsonNode? Find(JsonObject fields, string name) =>
        fields.FirstOrDefault(f => f.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    private static List<string> Helpers(IReadOnlyList<RawStep> inside) =>
        inside.Where(s => s.Kind == StepKind.Service).Select(Name).Distinct().ToList();

    private static string Caller(RawStep? parent) => parent?.Class is null ? "The backend" : Name(parent);

    private static string Name(RawStep step) => step.Class is { } name ? NameText.ShortName(name) : step.Title;
}
