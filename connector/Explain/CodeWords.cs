using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using static CodeVisual.Connector.Explain.NameText;

namespace CodeVisual.Connector.Explain;

/// <summary>Simple words for one expression of C# code.</summary>
internal static class CodeWords
{
    private const int MaxText = 90;

    private static readonly HashSet<string> Filters = ["Where", "Select", "SelectMany", "OrderBy", "OrderByDescending", "ThenBy", "ThenByDescending",
        "Include", "ThenInclude", "AsNoTracking", "AsQueryable", "AsEnumerable", "AsSplitQuery", "Distinct", "DistinctBy", "Skip", "Take", "GroupBy", "Join", "LeftJoin", "OfType", "Concat", "Union", "Except", "IgnoreQueryFilters"];

    private static readonly Dictionary<string, string> Endings = new()
    {
        ["ToList"] = "Gets a list of", ["ToArray"] = "Gets a list of", ["ToDictionary"] = "Makes a lookup list from", ["ToHashSet"] = "Makes a list without repeats from", ["ToLookup"] = "Makes a lookup list from",
        ["First"] = "Finds the first one in", ["FirstOrDefault"] = "Finds the first one in", ["Single"] = "Finds the one in", ["SingleOrDefault"] = "Finds the one in",
        ["Last"] = "Finds the last one in", ["LastOrDefault"] = "Finds the last one in",
        ["Any"] = "Checks if there is anything in", ["All"] = "Checks all of", ["Count"] = "Counts", ["LongCount"] = "Counts",
        ["Sum"] = "Adds up", ["Max"] = "Finds the highest in", ["Min"] = "Finds the lowest in", ["Average"] = "Finds the average of",
        ["ExecuteUpdate"] = "Changes data in the database:", ["ExecuteDelete"] = "Removes data from the database:"
    };

    private static readonly Dictionary<string, string> Answers = new()
    {
        ["Ok"] = "200, it worked", ["Created"] = "201, something new was created", ["CreatedAtAction"] = "201, something new was created", ["CreatedAtRoute"] = "201, something new was created",
        ["Accepted"] = "202, the work was accepted", ["NoContent"] = "204, it worked and there is nothing to show",
        ["BadRequest"] = "400, the data sent was not valid", ["ValidationProblem"] = "400, the data sent was not valid", ["Unauthorized"] = "401, not logged in",
        ["Forbid"] = "403, no permission", ["NotFound"] = "404, not found", ["Conflict"] = "409, it does not fit with the saved data", ["Problem"] = "something went wrong"
    };

    /// <summary>A line that does something, without keeping the result.</summary>
    public static string Do(ExpressionSyntax expression)
    {
        expression = Strip(expression);
        return expression switch
        {
            AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceAssignmentExpression } set => $"If {Value(set.Left)} is empty, fills it with {Value(set.Right)}.",
            AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.AddAssignmentExpression } set => $"Adds {Value(set.Right)} to {Value(set.Left)}.",
            AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SubtractAssignmentExpression } set => $"Takes {Value(set.Right)} away from {Value(set.Left)}.",
            AssignmentExpressionSyntax { RawKind: not (int)SyntaxKind.SimpleAssignmentExpression } => "Does one more small thing. You can see it in the code.",
            AssignmentExpressionSyntax { Left: DeclarationExpressionSyntax or TupleExpressionSyntax } parts => $"Takes the parts out of {Value(parts.Right)}.",
            AssignmentExpressionSyntax set when Strip(set.Right) is InvocationExpressionSyntax call => $"{Call(call)}. Puts the answer in {Value(set.Left)}.",
            AssignmentExpressionSyntax set => $"Sets {Value(set.Left)} to {Value(set.Right)}.",
            PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PostIncrementExpression } one => $"Adds 1 to {Value(one.Operand)}.",
            InvocationExpressionSyntax call => $"{Call(call)}.",
            ThrowExpressionSyntax error => $"Stops with an error{ErrorName(error.Expression)}.",
            _ => "Does one more small thing. You can see it in the code."
        };
    }

    /// <summary>"if (request.Name is not null) order.Name = request.Name;" in one short sentence. Null for everything else.</summary>
    public static string? CopyIfSent(ExpressionSyntax condition, ExpressionSyntax action)
    {
        var sent = Strip(condition) switch
        {
            IsPatternExpressionSyntax { Pattern: UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } } check => check.Expression,
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.NotEqualsExpression, Right.RawKind: (int)SyntaxKind.NullLiteralExpression } check => check.Left,
            MemberAccessExpressionSyntax { Name.Identifier.Text: "HasValue" } check => check.Expression,
            _ => null
        };
        return sent is not null && Strip(action) is AssignmentExpressionSyntax { RawKind: (int)SyntaxKind.SimpleAssignmentExpression } set && Value(set.Right) == Value(sent)
            ? $"If {Value(sent)} is not empty, copies it to {Value(set.Left)}."
            : null;
    }

    /// <summary>A line that works something out and remembers it under a name.</summary>
    public static string Keep(ExpressionSyntax expression, string name)
    {
        expression = Strip(expression);
        if (expression is BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression, Right: ThrowExpressionSyntax error } safe)
            return $"{Keep(safe.Left, name)} If there is nothing, it stops with an error{ErrorName(error.Expression)}.";

        return expression switch
        {
            InvocationExpressionSyntax call => $"{Call(call)}. Keeps the answer as \"{name}\".",
            ConditionalExpressionSyntax choice => $"If {Condition(choice.Condition)}, \"{name}\" is {Value(choice.WhenTrue)}. If not, it is {Value(choice.WhenFalse)}.",
            ObjectCreationExpressionSyntax create => $"Makes a new {Words(create.Type.ToString().Split('<')[0])} and calls it \"{name}\".",
            AnonymousObjectCreationExpressionSyntax or ImplicitObjectCreationExpressionSyntax or CollectionExpressionSyntax => $"Prepares \"{name}\".",
            BinaryExpressionSyntax or IsPatternExpressionSyntax or PrefixUnaryExpressionSyntax when IsCheck(expression) => $"Checks if {Condition(expression)}. Keeps yes or no as \"{name}\".",
            _ when Value(expression) == name => $"Gets \"{name}\" ready.",
            _ => $"Keeps {Value(expression)} as \"{name}\"."
        };
    }

    public static string Return(ExpressionSyntax expression)
    {
        expression = Strip(expression);
        return expression switch
        {
            InvocationExpressionSyntax call when Answer(call) is { } answer => $"Stops here and says: {answer}.",
            InvocationExpressionSyntax call => $"{Call(call)}. Sends the answer back.",
            ConditionalExpressionSyntax choice => $"If {Condition(choice.Condition)}, sends back {Value(choice.WhenTrue)}. If not, sends back {Value(choice.WhenFalse)}.",
            LiteralExpressionSyntax or IdentifierNameSyntax or MemberAccessExpressionSyntax => $"Sends back {Value(expression)}.",
            _ when IsCheck(expression) => $"Sends back yes or no: {Condition(expression)}.",
            _ => $"Sends back {Value(expression)}."
        };
    }

    /// <summary>A check that is either true or not.</summary>
    public static string Condition(ExpressionSyntax expression)
    {
        expression = Strip(expression);
        switch (expression)
        {
            case PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.LogicalNotExpression } not:
                return Not(Strip(not.Operand));
            case BinaryExpressionSyntax both:
                var (left, right) = (Strip(both.Left), Strip(both.Right));
                var empty = right.IsKind(SyntaxKind.NullLiteralExpression);
                return both.Kind() switch
                {
                    SyntaxKind.LogicalAndExpression => $"{Condition(left)} and {Condition(right)}",
                    SyntaxKind.LogicalOrExpression => $"{Condition(left)} or {Condition(right)}",
                    SyntaxKind.EqualsExpression => empty ? $"{Value(left)} is empty" : $"{Value(left)} is {Value(right)}",
                    SyntaxKind.NotEqualsExpression => empty ? $"{Value(left)} is not empty" : $"{Value(left)} is not {Value(right)}",
                    SyntaxKind.LessThanExpression => $"{Value(left)} is less than {Value(right)}",
                    SyntaxKind.GreaterThanExpression => $"{Value(left)} is more than {Value(right)}",
                    SyntaxKind.LessThanOrEqualExpression => $"{Value(left)} is {Value(right)} or less",
                    SyntaxKind.GreaterThanOrEqualExpression => $"{Value(left)} is {Value(right)} or more",
                    _ => Value(expression)
                };
            case IsPatternExpressionSyntax match:
                return Pattern(Value(match.Expression), match.Pattern);
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "IsNullOrEmpty" or "IsNullOrWhiteSpace" }, ArgumentList.Arguments: [var text] }:
                return $"{Value(text.Expression)} is empty";
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "Any" } any }:
                return $"there is something in {Source(any.Expression)}";
            case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "Contains" } has, ArgumentList.Arguments: [var item, ..] }:
                return $"{Value(has.Expression)} contains {Value(item.Expression)}";
            case InvocationExpressionSyntax call:
                return $"the check \"{Words(NameOf(call) ?? "")}\" says yes";
            case MemberAccessExpressionSyntax { Name.Identifier.Text: "HasValue" } value:
                return $"{Value(value.Expression)} is not empty";
            case IdentifierNameSyntax or MemberAccessExpressionSyntax:
                return $"{Value(expression)} is yes";
            default:
                return Value(expression);
        }
    }

    /// <summary>A short name for a value.</summary>
    public static string Value(ExpressionSyntax expression)
    {
        expression = Strip(expression);
        var text = expression switch
        {
            LiteralExpressionSyntax { RawKind: (int)SyntaxKind.NullLiteralExpression } => "empty",
            LiteralExpressionSyntax { RawKind: (int)SyntaxKind.TrueLiteralExpression } => "yes",
            LiteralExpressionSyntax { RawKind: (int)SyntaxKind.FalseLiteralExpression } => "no",
            LiteralExpressionSyntax { RawKind: (int)SyntaxKind.DefaultLiteralExpression } or DefaultExpressionSyntax => "empty",
            LiteralExpressionSyntax literal => literal.Token.Text,
            IdentifierNameSyntax name => Words(name.Identifier.Text),
            MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax } own => Words(own.Name.Identifier.Text),
            MemberAccessExpressionSyntax { Name.Identifier.Text: "Value" } inner => Value(inner.Expression),
            MemberAccessExpressionSyntax { Name.Identifier.Text: "Empty" } => "empty",
            MemberAccessExpressionSyntax { Name.Identifier.Text: "UtcNow" or "Now" } => "the time now",
            MemberAccessExpressionSyntax { Name.Identifier.Text: "Count" or "Length" } size => $"the number of {Value(size.Expression)}",
            // "Status.Draft" is a fixed choice, "request.Name" is a part of something.
            MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax type } choice when char.IsUpper(type.Identifier.Text[0]) => $"\"{Words(choice.Name.Identifier.Text)}\"",
            MemberAccessExpressionSyntax part => $"{Words(part.Name.Identifier.Text)} of {Value(part.Expression)}",
            ConditionalAccessExpressionSyntax { WhenNotNull: MemberBindingExpressionSyntax part } maybe => $"{Words(part.Name.Identifier.Text)} of {Value(maybe.Expression)}",
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.CoalesceExpression } either => $"{Value(either.Left)} (or {Value(either.Right)} if that is empty)",
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.AddExpression } sum => $"{Value(sum.Left)} plus {Value(sum.Right)}",
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.SubtractExpression } less => $"{Value(less.Left)} minus {Value(less.Right)}",
            BinaryExpressionSyntax { RawKind: (int)SyntaxKind.MultiplyExpression } times => $"{Value(times.Left)} times {Value(times.Right)}",
            ObjectCreationExpressionSyntax create => $"a new {Words(create.Type.ToString().Split('<')[0])}",
            AnonymousObjectCreationExpressionSyntax => "a small set of values",
            ImplicitObjectCreationExpressionSyntax => "a new item",
            CollectionExpressionSyntax { Elements.Count: 0 } => "an empty list",
            CollectionExpressionSyntax => "a list",
            InterpolatedStringExpressionSyntax => "a text put together from values",
            InvocationExpressionSyntax call when Answer(call) is { } answer => answer,
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "NewGuid" } } => "a new id",
            // "StatusTokens.ToToken(order.Status)" is still the status, only written in another way.
            InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: [>= 'A' and <= 'Z', ..] }, Name.Identifier.Text: ['T', 'o', ..] or "Parse" or "Normalize" }, ArgumentList.Arguments: [var only] }
                when Strip(only.Expression) is MemberAccessExpressionSyntax => Value(only.Expression),
            InvocationExpressionSyntax call => $"the answer from {NameOf(call)}",
            _ => null
        };
        return text is { Length: <= MaxText } ? text : "a value (see the code)";
    }

    public static string ErrorName(ExpressionSyntax error) =>
        error is ObjectCreationExpressionSyntax create ? $": {Words(create.Type.ToString()).Replace(" exception", "")}" : "";

    public static string? NameOf(InvocationExpressionSyntax call) => call.Expression switch
    {
        SimpleNameSyntax name => name.Identifier.Text,
        MemberAccessExpressionSyntax member => member.Name.Identifier.Text,
        MemberBindingExpressionSyntax member => member.Name.Identifier.Text,
        _ => null
    };

    /// <summary>What calling a function means, without the last full stop.</summary>
    private static string Call(InvocationExpressionSyntax call)
    {
        var name = NameOf(call);
        if (name is null)
            return "Runs a small piece of code";
        var plain = name.EndsWith("Async", StringComparison.Ordinal) ? name[..^5] : name;
        var owner = (call.Expression as MemberAccessExpressionSyntax)?.Expression;
        var given = call.ArgumentList.Arguments.Select(a => Strip(a.Expression)).ToList();

        switch (plain)
        {
            case "SaveChanges":
                return "Saves all the changes in the database";
            case "BeginTransaction":
                return "Starts a group of changes. Either all of them are saved, or none";
            case "Commit" or "CommitTransaction":
                return "Makes the whole group of changes final";
            case "Rollback" or "RollbackTransaction":
                return "Undoes the whole group of changes";
            case "ThrowIfNull" or "ThrowIfNullOrEmpty" or "ThrowIfNullOrWhiteSpace" when given.Count > 0:
                return $"Makes sure {Value(given[0])} is there. If it is empty, it stops with an error";
            case "ThrowIfCancellationRequested":
                return "Stops if the browser no longer waits for the answer";
        }
        if (owner is not null && given.Count == 1 && plain is "AddSeconds" or "AddMinutes" or "AddHours" or "AddDays" or "AddMonths" or "AddYears")
            return $"Adds {Value(given[0])} {Words(plain)[4..]} to {Value(owner!)}";
        if (plain.StartsWith("Log", StringComparison.Ordinal) && owner is not null && Value(owner).Contains("log"))
            return "Writes a line in the log";
        if (owner is not null && Endings.TryGetValue(plain, out var ending))
            return $"{ending} {Source(owner)}{Details(owner, given.Count > 0 && given[0] is LambdaExpressionSyntax && plain is not ("ToDictionary" or "ToLookup" or "Sum" or "Max" or "Min" or "Average" or "ExecuteUpdate"))}";
        if (owner is not null && Filters.Contains(plain))
            return $"Prepares {Source(call)}{Details(call, false)}";
        if (owner is not null && given.Count == 1 && plain is "Add" or "AddRange" or "Remove" or "RemoveRange" && owner is not null)
            return plain.StartsWith("Add", StringComparison.Ordinal) ? $"Adds {Value(given[0])} to {Value(owner)}" : $"Removes {Value(given[0])} from {Value(owner)}";

        // "Respond(await service.Save())": the inside runs first.
        if (given.OfType<InvocationExpressionSyntax>().FirstOrDefault() is { } first && call.ArgumentList.Arguments.Any(a => a.Expression is AwaitExpressionSyntax || Strip(a.Expression) is AwaitExpressionSyntax))
            return $"{Call(first)}, then gives the answer to {name}";

        var others = call.ArgumentList.DescendantNodes().OfType<InvocationExpressionSyntax>().Select(NameOf).OfType<string>().Where(n => n is not ("nameof" or "ConfigureAwait") && !Filters.Contains(n)).Distinct().Take(3).ToList();
        var together = others.Count > 0 ? $", together with {string.Join(" and ", others)}" : "";
        var text = owner is null or ThisExpressionSyntax ? $"Uses its helper {name}{(StartsWithVerb(plain) && Words(plain).Contains(' ') ? $" to {Job(plain)}" : "")}"
            : StartsWithVerb(plain) && Value(owner) is var who && !who.StartsWith("a value", StringComparison.Ordinal) ? (Job(plain).Contains(' ') ? $"Asks {who} to {Job(plain)}" : $"Asks {who} to do the job \"{Job(plain)}\"")
            : $"Uses {name}";
        return text + together;
    }

    /// <summary>The data a chain like "db.Orders.Where(...).ToList()" starts from.</summary>
    public static string Source(ExpressionSyntax expression)
    {
        expression = Strip(expression);
        while (expression is InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax inner } call && Filters.Contains(NameOf(call)!))
            expression = Strip(inner.Expression);
        return expression is MemberAccessExpressionSyntax { Expression: IdentifierNameSyntax { Identifier.Text: var root } } table
            && (root.Contains("db", StringComparison.OrdinalIgnoreCase) || root.Contains("context", StringComparison.OrdinalIgnoreCase))
            ? $"{Words(table.Name.Identifier.Text)} in the database"
            : Value(expression);
    }

    private static string Details(ExpressionSyntax chain, bool matching)
    {
        var used = chain.DescendantNodesAndSelf(n => n is not ArgumentListSyntax).OfType<InvocationExpressionSyntax>().Select(NameOf).ToHashSet();
        var details = (matching || used.Contains("Where") ? ", only the ones that match" : "")
            + (used.Contains("OrderBy") || used.Contains("OrderByDescending") ? ", in order" : "")
            + (used.Contains("GroupBy") ? ", in groups" : "")
            + (used.Contains("Take") ? ", only a part of it" : "");
        return details;
    }

    /// <summary>What an answer such as NotFound() or Result.Success() tells the caller.</summary>
    public static string? Answer(InvocationExpressionSyntax call)
    {
        var name = NameOf(call) ?? "";
        var owner = (call.Expression as MemberAccessExpressionSyntax)?.Expression as SimpleNameSyntax;
        return owner?.Identifier.Text switch
        {
            null or "Results" or "TypedResults" when call.Expression is not MemberAccessExpressionSyntax || owner is not null => Answers.GetValueOrDefault(name),
            "Result" when name is "Success" or "Ok" => "it worked",
            "Result" when name is "Failure" or "Fail" => "it did not work",
            "Error" or "Errors" => Words(name),
            _ => null
        };
    }

    private static string Not(ExpressionSyntax expression) => expression switch
    {
        InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "IsNullOrEmpty" or "IsNullOrWhiteSpace" or "Any" or "Contains" } } or MemberAccessExpressionSyntax { Name.Identifier.Text: "HasValue" } =>
            Condition(expression).Replace(" is not empty", " is empty~").Replace(" is empty", " is not empty").Replace("is not empty~", "is empty")
                .Replace("there is something", "there is nothing").Replace(" contains ", " does not contain "),
        InvocationExpressionSyntax call => $"the check \"{Words(NameOf(call) ?? "")}\" says no",
        IdentifierNameSyntax or MemberAccessExpressionSyntax => $"{Value(expression)} is no",
        _ => $"this is not true: {Condition(expression)}"
    };

    private static string Pattern(string value, PatternSyntax pattern) => pattern switch
    {
        ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } => $"{value} is empty",
        ConstantPatternSyntax constant => $"{value} is {Value(constant.Expression)}",
        UnaryPatternSyntax { Pattern: ConstantPatternSyntax { Expression.RawKind: (int)SyntaxKind.NullLiteralExpression } } => $"{value} is not empty",
        UnaryPatternSyntax { Pattern: RecursivePatternSyntax { Type: null, PropertyPatternClause.Subpatterns.Count: 0 } } => $"{value} is empty",
        UnaryPatternSyntax { Pattern: ConstantPatternSyntax constant } => $"{value} is not {Value(constant.Expression)}",
        UnaryPatternSyntax => $"{value} is not the right kind",
        RecursivePatternSyntax { Type: null, PropertyPatternClause.Subpatterns.Count: 0 } => $"{value} is not empty",
        BinaryPatternSyntax { RawKind: (int)SyntaxKind.OrPattern } or1 when Plain(or1.Left) is { } a && Plain(or1.Right) is { } b => $"{value} is {a} or {b}",
        DeclarationPatternSyntax type => $"{value} is a {Words(type.Type.ToString())}",
        _ => $"{value} is the right kind"
    };

    private static string? Plain(PatternSyntax pattern) => pattern switch
    {
        ConstantPatternSyntax constant => Value(constant.Expression),
        BinaryPatternSyntax { RawKind: (int)SyntaxKind.OrPattern } more when Plain(more.Left) is { } a && Plain(more.Right) is { } b => $"{a} or {b}",
        _ => null
    };

    private static bool IsCheck(ExpressionSyntax expression) => expression is IsPatternExpressionSyntax
        || expression.Kind() is SyntaxKind.LogicalNotExpression or SyntaxKind.LogicalAndExpression or SyntaxKind.LogicalOrExpression or SyntaxKind.EqualsExpression
            or SyntaxKind.NotEqualsExpression or SyntaxKind.LessThanExpression or SyntaxKind.GreaterThanExpression or SyntaxKind.LessThanOrEqualExpression or SyntaxKind.GreaterThanOrEqualExpression;

    /// <summary>Removes parts that only matter to the computer, such as "await".</summary>
    public static ExpressionSyntax Strip(ExpressionSyntax expression)
    {
        while (true)
        {
            switch (expression)
            {
                case ParenthesizedExpressionSyntax inner: expression = inner.Expression; break;
                case AwaitExpressionSyntax inner: expression = inner.Expression; break;
                case CastExpressionSyntax inner: expression = inner.Expression; break;
                case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.SuppressNullableWarningExpression } inner: expression = inner.Operand; break;
                case InvocationExpressionSyntax { Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "ConfigureAwait" } inner }: expression = inner.Expression; break;
                default: return expression;
            }
        }
    }
}
