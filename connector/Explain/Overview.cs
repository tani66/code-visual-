using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CodeVisual.Connector.Code;
using CodeVisual.Connector.Traces;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeVisual.Connector.Explain;

/// <summary>One thing the backend does. ThisTime says what the recorded run shows about it.</summary>
public record Rule(string Text, string? ThisTime, IReadOnlyList<Rule> Inside);

/// <summary>The whole action in simple words: what it is for, what the backend does, and what happened this time.</summary>
public record Overview(string? Purpose, string? Worker, IReadOnlyList<Rule> Rules, IReadOnlyList<string> ThisTime)
{
    /// <summary>The ready-made libraries and outside services that did part of the work.</summary>
    public IReadOnlyList<Tool> Tools { get; init; } = [];
}

/// <summary>
/// Reads the function that does the real work and keeps only what matters: checks, reading, changing, saving.
/// Everything comes from the code, the author's own comments and the recorded run. No AI is used.
/// </summary>
internal partial class OverviewBuilder(ProjectFolder project, Tools tools)
{
    private const int MaxRules = 9;
    private const int MaxDepth = 2;
    private const int MaxPurpose = 320;

    public Overview Build(RequestView request) => (request.Worker is null ? BuildClick(request) : BuildWork(request)) with { Tools = tools.Find(request) };

    /// <summary>A worker has no message and no answer. The note of its author says best what it is for.</summary>
    private Overview BuildWork(RequestView request)
    {
        var step = request.Steps[0].Step;
        var note = (step.File is null ? null : FindMethod(step) is { } work ? CodeFile.Summary(work) : null) ?? project.FindClass(step)?.Class.Summary;
        return new Overview(note is null ? null : Shorten(note), request.Worker,
            request.Steps.Where(s => s.ParentId == request.Steps[0].Step.Id).Take(MaxRules).Select(s => new Rule(s.Say, s.Times > 1 ? $"{s.Times} times." : null, [])).ToList(),
            ThisTime(request, request.Steps.Where(s => s.Step.Kind == StepKind.Database && SqlText.Changes(s.Step.Output)).ToList()));
    }

    private Overview BuildClick(RequestView request)
    {
        var controller = request.Steps.FirstOrDefault(s => s.Step.Kind == StepKind.Controller);
        var worker = request.Steps.FirstOrDefault(s => s.Step.Kind == StepKind.Service && s.ParentId == controller?.Step.Id) ?? controller;
        var writes = request.Steps.Where(s => s.Step.Kind == StepKind.Database && SqlText.Changes(s.Step.Output)).ToList();

        var door = controller is null ? null : FindMethod(controller.Step);
        var main = worker is null ? null : FindMethod(worker.Step);
        var purpose = new[] { door, main is null ? null : Promise(main), main }.Select(m => m is null ? null : CodeFile.Summary(m)).FirstOrDefault(s => s is not null);

        IReadOnlyList<Rule> rules = [];
        if (main is not null)
        {
            // When nothing failed, no check stopped the work. When nothing was saved, the parts that save did not do so.
            var worked = !request.Failed && !worker!.Step.Failed && !SaysNo(worker.Step.Output);
            rules = new Reader(main, worked, worked && writes.Count == 0, worker!.Step.Output).Rules();
        }
        // Reading needs no reason of its own: the page wants to show the data.
        return new Overview(purpose is null ? request.Method == "GET" ? "The page needs this data to show it to you." : null : Shorten(purpose), worker?.Step.Class is { } name ? NameText.ShortName(name) : null, rules, ThisTime(request, writes));
    }

    private static List<string> ThisTime(RequestView request, List<StepView> writes)
    {
        var facts = new List<string>();
        var reads = request.Steps.Where(s => s.Step.Kind == StepKind.Database).Sum(s => s.Times) - writes.Sum(w => w.Times);
        if (reads > 0)
            facts.Add($"It read from the database {(reads == 1 ? "once" : $"{reads} times")}.");
        facts.AddRange(writes.Select(w => $"It {SqlText.Past(w.Step.Output)}.").Distinct());
        if (writes.Count == 0 && reads > 0)
            facts.Add("Nothing was saved or changed.");
        if (request.Failed)
            facts.Add(request.Steps.FirstOrDefault(s => s.FailedHere)?.Fact ?? "It did not work.");
        else
            facts.Add("It worked.");
        return facts;
    }

    private MethodDeclarationSyntax? FindMethod(RawStep step)
    {
        // Two functions that look the same: better no explanation than a wrong one.
        return project.FindFunctions(step) is [var (file, function)] ? MethodAt(file, function) : null;
    }

    private MethodDeclarationSyntax? MethodAt(ProjectFile file, FunctionInfo function) =>
        project.ReadTree(file)?.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .FirstOrDefault(m => m.Identifier.GetLocation().GetMappedLineSpan().StartLinePosition.Line + 1 == function.Line);

    /// <summary>The same function in the interface of the class. Authors often explain it there.</summary>
    private MethodDeclarationSyntax? Promise(MethodDeclarationSyntax method)
    {
        var interfaces = (method.Parent as TypeDeclarationSyntax)?.BaseList?.Types.Select(t => t.Type.ToString().Split('<')[0].Split('.')[^1]).ToHashSet() ?? [];
        var matches = project.Files().Where(f => f.Code is not null)
            .SelectMany(f => f.Code!.Functions
                .Where(x => x.Summary is not null && x.Name == method.Identifier.Text && x.ParameterCount == method.ParameterList.Parameters.Count && interfaces.Contains(NameText.ShortName(x.Class)))
                .Select(x => (File: f, Function: x))).ToList();
        return matches is [var (file, function)] ? MethodAt(file, function) : null;
    }

    /// <summary>Whole sentences only, as many as fit.</summary>
    internal static string Shorten(string text)
    {
        var kept = "";
        foreach (var sentence in SentenceEnd().Split(text))
        {
            if (kept != "" && kept.Length + sentence.Length > MaxPurpose)
                break;
            kept = kept == "" ? sentence : $"{kept} {sentence}";
        }
        return kept.Length <= MaxPurpose * 2 ? kept : $"{kept[..(MaxPurpose * 2)]}...";
    }

    private static bool SaysNo(string? output) => Field(output, "IsSuccess") is { } ok && ok.Equals("false", StringComparison.OrdinalIgnoreCase);

    /// <summary>A simple value from the answer, also if the answer is wrapped in "Value".</summary>
    private static string? Field(string? output, string name)
    {
        try
        {
            var node = output is null ? null : JsonNode.Parse(output);
            return Find(node, name) ?? Find((node as JsonObject)?.FirstOrDefault(f => f.Key.Equals("value", StringComparison.OrdinalIgnoreCase)).Value, name);
        }
        catch (JsonException)
        {
            return null;
        }

        static string? Find(JsonNode? node, string name) =>
            node is JsonObject fields && fields.FirstOrDefault(f => f.Key.Equals(name, StringComparison.OrdinalIgnoreCase)).Value is JsonValue value ? value.ToString() : null;
    }

    // The dot in "1. Store the pages" does not end a sentence.
    [GeneratedRegex(@"(?<=[^\d\s][.!?])\s+(?=[A-Z])")]
    private static partial Regex SentenceEnd();

    /// <summary>Reads one function and the parts of the same class that it only passes the work to.</summary>
    private partial class Reader(MethodDeclarationSyntax main, bool worked, bool nothingSaved, string? output)
    {
        private readonly ILookup<string, MethodDeclarationSyntax> _own =
            (main.Parent is TypeDeclarationSyntax type ? CodeExplainer.MethodsNear(type) : null)?.ToLookup(m => m.Identifier.Text) ?? Array.Empty<MethodDeclarationSyntax>().ToLookup(m => "");
        private const string InDatabase = " in the database";
        private readonly Dictionary<string, string> _tables = [];
        private readonly HashSet<string> _services = Services(main);
        private readonly HashSet<string> _loaded = [];
        private readonly Dictionary<string, string> _messages = [];
        private readonly HashSet<MethodDeclarationSyntax> _seen = [];

        public IReadOnlyList<Rule> Rules()
        {
            var all = Read(main, 0);
            return all.Count <= MaxRules ? all : [.. all.Take(MaxRules), One($"Then it does {all.Count - MaxRules} more small things. You can see them in the code.")];
        }

        private List<Rule> Read(MethodDeclarationSyntax method, int depth)
        {
            if (!_seen.Add(method))
                return [];
            foreach (var parameter in method.ParameterList.Parameters)
                _loaded.Add(NameText.Words(parameter.Identifier.Text));
            return method.Body is { } body ? ReadAll(body.Statements, depth) : method.ExpressionBody is { } arrow ? ReadExpression(arrow.Expression, true, depth) : [];
        }

        private List<Rule> ReadAll(IEnumerable<StatementSyntax> statements, int depth)
        {
            var rules = new List<Rule>();
            foreach (var rule in statements.SelectMany(s => ReadStatement(s, depth)))
            {
                if (rules.LastOrDefault()?.Text != rule.Text)
                    rules.Add(rule);
            }
            return rules;
        }

        private List<Rule> ReadStatement(StatementSyntax statement, int depth)
        {
            if (depth > MaxDepth)
                return [];
            switch (statement)
            {
                case BlockSyntax block:
                    return ReadAll(block.Statements, depth);
                case TryStatementSyntax attempt:
                    return [.. ReadAll(attempt.Block.Statements, depth), .. attempt.Finally is { } last ? ReadAll(last.Block.Statements, depth) : []];
                case UsingStatementSyntax use:
                    return ReadStatement(use.Statement, depth);
                case LockStatementSyntax door:
                    return ReadStatement(door.Statement, depth);
                case ForEachStatementSyntax loop:
                    var each = Clean(CodeWords.Value(loop.Expression));
                    return Group(each is null ? "One by one:" : $"For every one of {each}:", ReadStatement(loop.Statement, depth + 1), null);
                case IfStatementSyntax check:
                    return ReadIf(check, depth);
                case LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: { } value } variable] }:
                    var name = NameText.Words(variable.Identifier.Text);
                    if (Message(value) is { } message)
                        _messages[variable.Identifier.Text] = message;
                    // A search that is prepared here and runs later still reads this table.
                    if (CodeWords.Source(value) is { } from && from.EndsWith(InDatabase, StringComparison.Ordinal))
                        _tables[name] = from[..^InDatabase.Length];
                    if (value.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>().Any())
                        _loaded.Add(name);
                    return ReadExpression(value, false, depth);
                case ExpressionStatementSyntax line:
                    return ReadExpression(line.Expression, false, depth);
                case ReturnStatementSyntax { Expression: { } value }:
                    return ReadExpression(value, true, depth);
                default:
                    return [];
            }
        }

        private List<Rule> ReadIf(IfStatementSyntax check, int depth)
        {
            // The check itself can already read something, such as "if (await Find(id) is not { } order)".
            var first = check.Condition.DescendantNodesAndSelf().OfType<AwaitExpressionSyntax>().SelectMany(a => ReadExpression(a.Expression, false, depth)).ToList();
            var body = check.Statement is BlockSyntax block ? block.Statements : [check.Statement];

            if (check.Else is null && body.LastOrDefault() is ReturnStatementSyntax or ThrowStatementSyntax && Stop(body.Last()) is { } stop)
                return [.. first, Check(check, body.Last(), stop, depth)];

            var condition = Clean(CodeWords.Condition(check.Condition));
            var inside = ReadAll(body, depth + 1);
            var saves = body.Any(Saves);
            var rules = Group(condition is null ? "Only in a special case:" : $"Only if {condition}:", inside, nothingSaved && saves ? NotSaved(check.Condition) : null);
            if (check.Else?.Statement is { } other)
                rules.AddRange(Group("Otherwise:", ReadStatement(other, depth + 1), null));
            return [.. first, .. rules];
        }

        private static List<Rule> Group(string text, List<Rule> inside, string? thisTime) => inside.Count == 0 ? [] : [new Rule(text, thisTime, inside)];

        private Rule Check(IfStatementSyntax check, StatementSyntax end, string stop, int depth)
        {
            var condition = CodeWords.Condition(check.Condition);
            var empty = EmptyValue().Match(condition) is { Success: true } match ? Clean(match.Groups[1].Value) : null;
            var note = Note(check);
            var text = Message(end) is { } message ? $"Checks if it can go on. If not, it stops and says: \"{message}\"" : stop switch
            {
                _ when stop == "not logged in" || condition.Contains("current user") => "Checks if you are logged in. If not, it stops.",
                "no permission" => "Checks if you have permission. If not, it stops.",
                "not found" => "Checks if what was asked for exists. If not, it stops: not found.",
                _ when empty is not null => $"Checks if {empty} is filled in. If not, it stops: {stop}.",
                _ when note is not null => $"Checks something: {note} If it is not right, it stops: {stop}.",
                _ when Clean(condition) is { } clear => $"Stops if {clear}: {stop}.",
                _ => $"Checks one more thing. If it is not right, it stops: {stop}."
            };
            return new Rule(text, worked && depth == 0 ? "Fine this time." : null, []);
        }

        /// <summary>How the work ends here, if that is because something is wrong. Null for a normal end.</summary>
        private string? Stop(StatementSyntax end)
        {
            if (end is ThrowStatementSyntax { Expression: { } error })
                return CodeWords.ErrorName(error) is { Length: > 2 } name ? name[2..] : "an error";
            return end is ReturnStatementSyntax { Expression: { } value } ? Stop(value) : null;
        }

        private string? Stop(ExpressionSyntax value)
        {
            if (CodeWords.Strip(value) is not InvocationExpressionSyntax call)
                return null;
            foreach (var part in call.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>())
            {
                if (CodeWords.Answer(part) is { } answer && Problem(answer) is { } problem)
                    return problem;
            }
            // Such as "return NoUser();"
            return CodeWords.NameOf(call) is { } name && call.Expression is SimpleNameSyntax && _own[name].FirstOrDefault()?.ExpressionBody?.Expression is { } inner && inner != value ? Stop(inner) : null;
        }

        private static string? Problem(string answer) => answer switch
        {
            "it worked" or ['2', ..] => null,
            "unauthorized" or ['4', '0', '1', ..] => "not logged in",
            "forbidden" or "forbid" or ['4', '0', '3', ..] => "no permission",
            "not found" or ['4', '0', '4', ..] => "not found",
            "validation" or ['4', '0', '0', ..] => "the data is not right",
            "conflict" or ['4', '0', '9', ..] => "this is not allowed now",
            _ => answer
        };

        private List<Rule> ReadExpression(ExpressionSyntax expression, bool isReturn, int depth)
        {
            expression = CodeWords.Strip(expression);
            if (expression is AssignmentExpressionSyntax set)
            {
                var right = CodeWords.Strip(set.Right);
                if (right is InvocationExpressionSyntax)
                    return ReadExpression(right, false, depth);
                // Only a change of saved data matters here, not a value the code keeps for itself.
                if (set.Left is not MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax owner } field || !_loaded.Contains(NameText.Words(owner.Identifier.Text)) || Stamp().IsMatch(field.Name.Identifier.Text))
                    return [];
                var what = NameText.Words(field.Name.Identifier.Text);
                var given = Clean(CodeWords.Value(right));
                if (!set.IsKind(SyntaxKind.SimpleAssignmentExpression) && !set.IsKind(SyntaxKind.CoalesceAssignmentExpression))
                {
                    return [One(given is null ? $"Changes the {what}." : set.Kind() switch
                    {
                        SyntaxKind.AddAssignmentExpression => $"Adds {given} to the {what}.",
                        SyntaxKind.SubtractAssignmentExpression => $"Takes {given} away from the {what}.",
                        _ => $"Changes the {what}."
                    })];
                }
                return given switch
                {
                    null => [],
                    "the time now" => [One($"Writes down the time in \"{what}\".")],
                    "yes" or "no" when what.StartsWith("is ", StringComparison.Ordinal) => [One($"Marks it as {(CodeWords.Value(right) == "no" ? "not " : "")}{what[3..]}.")],
                    var to => [One($"Changes the {what} to {to}.")]
                };
            }
            if (expression is not InvocationExpressionSyntax call || CodeWords.NameOf(call) is not { } name)
                return [];

            var plain = name.EndsWith("Async", StringComparison.Ordinal) ? name[..^5] : name;
            var owner2 = (call.Expression as MemberAccessExpressionSyntax)?.Expression;
            var source = owner2 is null ? null : CodeWords.Source(owner2);
            var table = source is null ? null : source.EndsWith(InDatabase, StringComparison.Ordinal) ? source[..^InDatabase.Length] : _tables.GetValueOrDefault(source);

            switch (plain)
            {
                case "BeginTransaction":
                    return [One("Starts a group of changes. Either all of them are saved, or none.")];
                case "SaveChanges":
                    return [One("Saves this in the database.")];
                case "ExecuteUpdate":
                    return [One($"Changes {table ?? "data"} in the database.")];
                case "ExecuteDelete":
                    return [One($"Removes {table ?? "data"} from the database.")];
                case "Add" or "AddRange" when table is not null || IsDatabase(owner2):
                    return [One($"Adds something new to {table ?? "the database"}.")];
                case "Remove" or "RemoveRange" when table is not null || IsDatabase(owner2):
                    return [One($"Removes something from {table ?? "the database"}.")];
                case "Any" or "Count" or "LongCount" when table is not null:
                    return [One($"{(plain == "Any" ? "Looks if there is something in" : "Counts")} {table} in the database.")];
            }
            if (table is not null && Reads().IsMatch(plain))
                return [One($"{(plain.StartsWith("To", StringComparison.Ordinal) ? "Reads" : "Finds one of the")} {table} {(plain.StartsWith("To", StringComparison.Ordinal) ? "from" : "in")} the database.")];

            // "strategy.ExecuteAsync(async () => { ... })": the work is written inside the call.
            if (call.ArgumentList.Arguments.Select(a => a.Expression).OfType<LambdaExpressionSyntax>().FirstOrDefault(l => l.Block is not null)?.Block is { } work)
                return ReadAll(work.Statements, depth);

            // "return Ok(await Save(order))": what is inside does the work.
            if (isReturn && call.ArgumentList.Arguments.Select(a => a.Expression).OfType<AwaitExpressionSyntax>().FirstOrDefault() is { } inner)
                return ReadExpression(inner.Expression, true, depth);

            if (owner2 is null or ThisExpressionSyntax)
            {
                var helper = _own[name].OrderBy(m => Math.Abs(m.ParameterList.Parameters.Count - call.ArgumentList.Arguments.Count)).FirstOrDefault();
                if (helper is null)
                    return [];
                // The function only passes the work on, so read the one that does it.
                var passesOn = isReturn && _seen.Count == 1 && main.Body?.Statements.Count is null or 1;
                if ((passesOn || SameJob(name)) && Read(helper, depth) is { Count: > 0 } deeper)
                    return deeper;
                return Job(plain) is { } job ? [One($"{Capital(Caption.Does(job))}.")] : [];
            }

            // Another part of the app gets a job.
            if (owner2 is IdentifierNameSyntax other && _services.Contains(other.Identifier.Text) && NameText.StartsWithVerb(plain) && !IsDatabase(owner2) && !other.Identifier.Text.Contains("logger", StringComparison.OrdinalIgnoreCase))
            {
                var said = call.ArgumentList.Arguments.Select(a => Message(a.Expression) ?? (a.Expression is IdentifierNameSyntax used ? _messages.GetValueOrDefault(used.Identifier.Text) : null)).FirstOrDefault(m => m is not null);
                return said is null && Job(plain) is null ? [] : [One($"Asks \"{NameText.Words(other.Identifier.Text)}\" to {NameText.Job(plain)}{(said is null ? "" : $": \"{said}\"")}.")];
            }
            return [];
        }

        private static bool IsDatabase(ExpressionSyntax? owner) =>
            owner?.ToString().Split('.')[0] is { } root && (root.Contains("db", StringComparison.OrdinalIgnoreCase) || root.Contains("context", StringComparison.OrdinalIgnoreCase));

        private static Rule One(string text) => new(text, null, []);

        /// <summary>The other parts of the app this class works with: its fields and what it gets when it is made.</summary>
        private static HashSet<string> Services(MethodDeclarationSyntax method)
        {
            if (method.Parent is not TypeDeclarationSyntax type)
                return [];
            return type.Members.OfType<FieldDeclarationSyntax>().SelectMany(f => f.Declaration.Variables).Select(v => v.Identifier.Text)
                .Concat(type.ParameterList?.Parameters.Select(p => p.Identifier.Text) ?? []).ToHashSet();
        }

        /// <summary>"SaveInTransaction" and "SaveCore" do the real work of "Save".</summary>
        private bool SameJob(string name) => _seen.Any(m => name.StartsWith(m.Identifier.Text.Replace("Async", ""), StringComparison.Ordinal));

        /// <summary>The job of a helper, if its name says enough: "ReadLineRows" does, "Resolve" and "ResolveWith" do not.</summary>
        private static string? Job(string name)
        {
            var words = NameText.Words(name);
            return NameText.StartsWithVerb(name) && words.Contains(' ') && !OpenEnd().IsMatch(words) ? NameText.Job(name) : null;
        }

        private static bool Saves(SyntaxNode node) => node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>()
            .Any(c => CodeWords.NameOf(c) is { } name && (name.StartsWith("SaveChanges", StringComparison.Ordinal) || name.StartsWith("ExecuteUpdate", StringComparison.Ordinal) || name.StartsWith("ExecuteDelete", StringComparison.Ordinal)));

        /// <summary>Nothing was saved, so this part did not save. If the answer still shows the value of the check, say it.</summary>
        private string NotSaved(ExpressionSyntax condition)
        {
            var fields = condition.DescendantNodesAndSelf().OfType<MemberAccessExpressionSyntax>()
                .Where(m => m.Expression is IdentifierNameSyntax owner && _loaded.Contains(NameText.Words(owner.Identifier.Text)))
                .Select(m => m.Name.Identifier.Text).Distinct().ToList();
            return fields is [var field] && Field(output, field) is { Length: > 0 and < 40 } value
                ? $"Not this time. The {NameText.Words(field)} is \"{value}\"."
                : "Not this time. Nothing was saved.";
        }

        /// <summary>"status of row" becomes "the status". Null if the text is not clear without the code.</summary>
        private string? Clean(string text)
        {
            if (text.Length > 90 || text.Split([" and ", " or "], StringSplitOptions.None).Length > 2 && text.Contains(" and ") || text.Contains("see the code") || text.Contains("the answer from") || text.Contains("the right kind") || text.Contains("the check \""))
                return null;
            foreach (var name in _loaded.OrderByDescending(n => n.Length).Where(n => n != ""))
                text = Regex.Replace(text, $@"(?<![\w""])(\w+(?: \w+){{0,3}}?) of {Regex.Escape(name)}\b", "the $1");
            text = IsNo().Replace(text, m => $"it is {(m.Groups[2].Value == "no" ? "not " : "")}{m.Groups[1].Value}");
            return text.Contains(" of ") && !text.StartsWith("the number of ", StringComparison.Ordinal) ? null : text;
        }

        /// <summary>A text for people inside the code, such as "A Complete order cannot be edited."</summary>
        private static string? Message(SyntaxNode node)
        {
            var texts = node.DescendantNodesAndSelf().Select(n => n switch
            {
                LiteralExpressionSyntax { RawKind: (int)SyntaxKind.StringLiteralExpression } text => text.Token.ValueText,
                InterpolatedStringExpressionSyntax parts => string.Concat(parts.Contents.Select(c => c is InterpolatedStringTextSyntax plain ? plain.TextToken.ValueText : "...")),
                _ => ""
            });
            return texts.LastOrDefault(t => t.Length <= 200 && t.Split(' ').Length >= 3 && char.IsUpper(t[0]) && !SqlWords().IsMatch(t))?.Trim() is { } found ? Recorder.SecretMask.Text(found) : null;
        }

        private static string? Note(SyntaxNode node)
        {
            var comment = string.Join(' ', node.GetLeadingTrivia().Where(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia)).Select(t => t.ToString().TrimStart('/').Trim()));
            var first = SentenceEnd().Split(comment)[0];
            return first.Length is > 0 and <= 140 && first.EndsWith('.') ? first : null;
        }

        private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

        [GeneratedRegex("^(.+) is empty$")]
        private static partial Regex EmptyValue();

        [GeneratedRegex("^(Updated|Modified|Changed|LastUpdated|LastModified)(At|On|By|Date)?", RegexOptions.IgnoreCase)]
        private static partial Regex Stamp();

        [GeneratedRegex("^(ToList|ToArray|ToDictionary|ToHashSet|ToLookup|First|FirstOrDefault|Single|SingleOrDefault|Last|LastOrDefault|Find)$")]
        private static partial Regex Reads();

        [GeneratedRegex(@"\bthe is ([\w ]+?) is (yes|no)\b")]
        private static partial Regex IsNo();

        [GeneratedRegex(@" (with|for|from|by|to|in|of|core)$|^\w+ (with|for|from|by|to|in|of|if|or) ")]
        private static partial Regex OpenEnd();

        [GeneratedRegex(@"^(SELECT|INSERT|UPDATE|DELETE|WITH)\b")]
        private static partial Regex SqlWords();
    }
}
