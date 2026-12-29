using CodeVisual.Connector.Code;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CodeVisual.Connector.Explain;

/// <summary>What some lines of code do, in simple words. Calls are the functions named there, Note is the author's own comment.</summary>
public record ExplainedLine(int Line, int EndLine, int Depth, string Text, string? Note, IReadOnlyList<string> Calls);

/// <summary>A function and what every part of it does.</summary>
public record ExplainedFunction(string Name, int Line, string? Summary, IReadOnlyList<ExplainedLine> Explained, IReadOnlyList<CodeLine> Lines);

/// <summary>
/// Reads a function with Roslyn and says in simple words what each statement does.
/// Everything comes from the code itself. No AI is used, and the code is never run.
/// </summary>
internal static class CodeExplainer
{
    private const int MaxLines = 80;
    private const int MaxHelpers = 5;
    private const int MaxCodeLines = 250;

    /// <summary>The function itself first, then the functions of the same class that it uses.</summary>
    public static IReadOnlyList<ExplainedFunction> Explain(string[] code, int line) => Explain(CSharpSyntaxTree.ParseText(string.Join('\n', code)).GetRoot(), code, line);

    /// <summary>The tree is what gets explained. The code is what the user sees next to it, and for Python that is another text.</summary>
    public static IReadOnlyList<ExplainedFunction> Explain(SyntaxNode root, string[] code, int line)
    {
        var main = root.DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault(m => LineOf(m.Identifier) == line);
        if (main?.Parent is not TypeDeclarationSyntax type)
            return [];

        var baseName = main.Identifier.Text.Replace("Async", "");
        var own = MethodsNear(type).Where(m => m != main).ToLookup(m => m.Identifier.Text);
        var helpers = CallsIn(main)
            .Where(call => call.Expression is SimpleNameSyntax or MemberAccessExpressionSyntax { Expression: ThisExpressionSyntax })
            .SelectMany(call => own[CodeWords.NameOf(call)!]
                .OrderBy(m => Math.Abs(m.ParameterList.Parameters.Count - call.ArgumentList.Arguments.Count)).Take(1))
            .Distinct()
            // "SaveCoreAsync" does the real work of "SaveAsync", so it comes first.
            .OrderByDescending(m => m.Identifier.Text.StartsWith(baseName, StringComparison.Ordinal))
            .Take(MaxHelpers);

        return [.. new[] { main }.Concat(helpers).Select(m => Explain(m, code))];
    }

    /// <summary>The functions of the class. In Python also those of the file around it, because a class can use them just like its own.</summary>
    internal static IEnumerable<MethodDeclarationSyntax> MethodsNear(TypeDeclarationSyntax type) =>
        type.Members.Concat(type.SyntaxTree.GetRoot().ChildNodes().OfType<TypeDeclarationSyntax>()
            .Where(t => t != type && t.Identifier.Text == Python.PythonNames.FileClass).SelectMany(t => t.Members)).OfType<MethodDeclarationSyntax>();

    private static ExplainedFunction Explain(MethodDeclarationSyntax method, string[] code)
    {
        var lines = new List<ExplainedLine>();
        if (method.Body is { } body)
            AddAll(body.Statements, 0, lines);
        else if (method.ExpressionBody is { } arrow)
            Add(arrow.Expression, method.ReturnType.ToString() is "void" or "Task" ? CodeWords.Do(arrow.Expression) : CodeWords.Return(arrow.Expression), 0, lines);

        var start = LineOf(method.Identifier);
        var end = Math.Min(EndOf(method), start + MaxCodeLines - 1);
        var shown = code.Skip(start - 1).Take(end - start + 1).Select((text, i) => new CodeLine(start + i, text)).ToList();
        return new ExplainedFunction(method.Identifier.ValueText, start, CodeFile.Summary(method), lines, shown);
    }

    private static void AddAll(IEnumerable<StatementSyntax> statements, int depth, List<ExplainedLine> lines)
    {
        foreach (var statement in statements)
            AddStatement(statement, depth, lines);
    }

    private static void AddStatement(StatementSyntax statement, int depth, List<ExplainedLine> lines)
    {
        switch (statement)
        {
            case BlockSyntax block:
                AddAll(block.Statements, depth, lines);
                break;

            case IfStatementSyntax check:
                AddIf(check, "If", depth, lines);
                break;

            case ForEachStatementSyntax loop:
                Add(loop, $"For every {NameText.Words(loop.Identifier.Text)} in {CodeWords.Value(loop.Expression)}, do this:", depth, lines, loop.Statement);
                AddStatement(loop.Statement, depth + 1, lines);
                break;

            case ForStatementSyntax loop:
                Add(loop, "Repeat this several times:", depth, lines, loop.Statement);
                AddStatement(loop.Statement, depth + 1, lines);
                break;

            case WhileStatementSyntax loop:
                Add(loop, $"Keep repeating this as long as {CodeWords.Condition(loop.Condition)}:", depth, lines, loop.Statement);
                AddStatement(loop.Statement, depth + 1, lines);
                break;

            case TryStatementSyntax attempt:
                Add(attempt, "Try this:", depth, lines, attempt.Block);
                AddAll(attempt.Block.Statements, depth + 1, lines);
                foreach (var rescue in attempt.Catches)
                {
                    var error = rescue.Declaration is { } declaration ? $" ({declaration.Type})" : "";
                    Add(rescue, $"If something breaks above{error}, do this instead:", depth, lines, rescue.Block);
                    AddAll(rescue.Block.Statements, depth + 1, lines);
                }
                if (attempt.Finally is { } last)
                {
                    Add(last, "At the end, always do this:", depth, lines, last.Block);
                    AddAll(last.Block.Statements, depth + 1, lines);
                }
                break;

            case UsingStatementSyntax use:
                Add(use, "Open something, use it, and close it at the end:", depth, lines, use.Statement);
                AddStatement(use.Statement, depth + 1, lines);
                break;

            case LockStatementSyntax door:
                Add(door, "Let only one at a time do this:", depth, lines, door.Statement);
                AddStatement(door.Statement, depth + 1, lines);
                break;

            case SwitchStatementSyntax choice:
                Add(choice, $"Look at {CodeWords.Value(choice.Expression)} and pick the part that fits:", depth, lines, choice.Sections.FirstOrDefault());
                foreach (var section in choice.Sections)
                {
                    var label = section.Labels[0] is CaseSwitchLabelSyntax one ? $"When it is {CodeWords.Value(one.Value)}:"
                        : section.Labels[0] is DefaultSwitchLabelSyntax ? "In all other cases:" : "When it fits this:";
                    Add(section, label, depth + 1, lines, section.Statements.FirstOrDefault());
                    AddAll(section.Statements.Where(s => s is not BreakStatementSyntax), depth + 2, lines);
                }
                break;

            case LocalFunctionStatementSyntax or EmptyStatementSyntax:
                break;

            default:
                Add(statement, Simple(statement) ?? "Does one more small thing. You can see it in the code.", depth, lines);
                break;
        }
    }

    private static void AddIf(IfStatementSyntax check, string word, int depth, List<ExplainedLine> lines)
    {
        var condition = CodeWords.Condition(check.Condition);
        var only = check.Statement is BlockSyntax { Statements: [var one] } ? one : check.Statement;

        if (check.Else is null && only is ExpressionStatementSyntax action && CodeWords.CopyIfSent(check.Condition, action.Expression) is { } copy)
        {
            Add(check, copy, depth, lines);
            return;
        }

        // A short "if" with one thing inside reads better as one sentence.
        if (check.Else is null && only is not BlockSyntax && Simple(only) is { } text)
        {
            Add(check, $"{word} {condition}, it {char.ToLowerInvariant(text[0])}{text[1..]}", depth, lines);
            return;
        }

        Add(check, $"{word} {condition}, do this:", depth, lines, check.Statement);
        AddStatement(check.Statement, depth + 1, lines);
        switch (check.Else?.Statement)
        {
            case null:
                break;
            case IfStatementSyntax next:
                AddIf(next, "Otherwise, if", depth, lines);
                break;
            case var other:
                Add(check.Else!, "Otherwise, do this:", depth, lines, other);
                AddStatement(other, depth + 1, lines);
                break;
        }
    }

    /// <summary>A statement with nothing inside it. Null for the others.</summary>
    private static string? Simple(StatementSyntax statement) => statement switch
    {
        LocalDeclarationStatementSyntax { Declaration.Variables: [{ Initializer.Value: { } value } variable] } =>
            CodeWords.Keep(value, NameText.Words(variable.Identifier.Text)),
        LocalDeclarationStatementSyntax => "Prepares an empty place to keep a value.",
        ExpressionStatementSyntax line => CodeWords.Do(line.Expression),
        ReturnStatementSyntax { Expression: { } value } => CodeWords.Return(value),
        ReturnStatementSyntax => "Stops here, because the job is done.",
        ThrowStatementSyntax { Expression: { } error } => $"Stops with an error{CodeWords.ErrorName(error)}.",
        ThrowStatementSyntax => "Passes the same error on.",
        YieldStatementSyntax { Expression: { } value } => $"Hands over {CodeWords.Value(value)}, one at a time.",
        BreakStatementSyntax or YieldStatementSyntax => "Stops repeating.",
        ContinueStatementSyntax => "Skips to the next one.",
        _ => null
    };

    /// <summary>For a statement with a body, the lines end just before the body.</summary>
    private static void Add(SyntaxNode node, string text, int depth, List<ExplainedLine> lines, SyntaxNode? body = null)
    {
        if (lines.Count >= MaxLines)
            return;
        var start = node.GetLocation().GetMappedLineSpan().StartLinePosition.Line + 1;
        var end = body is null ? EndOf(node) : Math.Max(start, body.GetLocation().GetMappedLineSpan().StartLinePosition.Line);
        var calls = CallsIn(node).Where(c => body is null || !body.Span.Contains(c.Span)).Select(CodeWords.NameOf).OfType<string>().Distinct().ToList();
        lines.Add(new ExplainedLine(start, end, Math.Min(depth, 4), text, AuthorNote(node), calls));
    }

    private static string? AuthorNote(SyntaxNode node)
    {
        var comment = string.Join(' ', node.GetLeadingTrivia()
            .Where(t => t.IsKind(SyntaxKind.SingleLineCommentTrivia))
            .Select(t => t.ToString().TrimStart('/').Trim()));
        return comment.Length == 0 ? null : comment.Length <= 320 ? comment : $"{comment[..320]}...";
    }

    private static IEnumerable<InvocationExpressionSyntax> CallsIn(SyntaxNode node) => node.DescendantNodesAndSelf().OfType<InvocationExpressionSyntax>();

    private static int LineOf(SyntaxToken token) => token.GetLocation().GetMappedLineSpan().StartLinePosition.Line + 1;

    private static int EndOf(SyntaxNode node) => CodeFile.LastLine(node);
}
