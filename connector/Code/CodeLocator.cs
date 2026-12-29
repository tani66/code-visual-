using System.Text.RegularExpressions;
using CodeVisual.Connector.Explain;
using CodeVisual.Connector.Traces;

namespace CodeVisual.Connector.Code;

public record CodeLine(int Number, string Text);

/// <summary>The real code of a step. When Sure is false the screen shows "not sure".</summary>
public record CodeView(bool Sure, string? Note, string? File, string? FullPath, int? Line, string? Summary, IReadOnlyList<CodeLine> Lines)
{
    public static CodeView Nothing(string note) => new(false, note, null, null, null, null, []);

    /// <summary>The function in simple words, line by line, and then the helpers it uses. Empty if it is not a function.</summary>
    public IReadOnlyList<ExplainedFunction> Functions { get; init; } = [];
}

/// <summary>Finds the file and line for a step that ran. Says so clearly when it is a guess.</summary>
internal class CodeLocator(ProjectFolder project)
{
    private const int MaxLines = 60;
    private static readonly string[] FrontendFiles = [".tsx", ".ts", ".jsx", ".js", ".mjs", ".vue", ".html", ".cshtml", ".razor"];

    public CodeView Find(RequestView request, string stepId)
    {
        if (project.Root is null)
            return CodeView.Nothing("First choose your project folder on the Connect screen.");

        var steps = request.Steps.ToDictionary(s => s.Step.Id);
        if (!steps.TryGetValue(stepId, out var view))
            return CodeView.Nothing("This step was not found.");

        if (view.Step.Kind == StepKind.Api)
            return FindInFrontend(view.Step);
        if (view.Step.Class is not null)
            return FindFunction(view.Step);

        // An external call or database has no code of its own here. Show the code that called it.
        var caller = view;
        while (caller is { Step.Class: null, ParentId: { } parentId })
            caller = steps[parentId];

        return caller.Step.Class is null
            ? CodeView.Nothing("Not sure what called this.")
            : FindFunction(caller.Step) with
            {
                Functions = [],
                Sure = false,
                Note = $"This happened while {NameText.FunctionName(caller.Step)} was running. Not sure which line."
            };
    }

    private CodeView FindFunction(RawStep step)
    {
        var matches = project.FindFunctions(step);
        if (matches.Count == 0)
        {
            // A Django view can get this function from its library. Then the class is all that the user wrote.
            return step.File is not null && project.FindClass(step) is var (home, owner)
                ? Show(home, owner.Line, owner.Line + 14, true, $"{step.Function} is not written here. It comes ready-made from a library.", owner.Summary)
                : CodeView.Nothing($"{NameText.FunctionName(step)} was not found in this folder. Did you choose the right project folder?");
        }

        var (file, function) = matches[0];
        return Show(file, function.Line, function.EndLine, matches.Count == 1,
            matches.Count == 1 ? null : $"{matches.Count} functions have this name. Not sure which one ran.", function.Summary) with
        {
            Functions = project.ReadTree(file) is { } tree ? CodeExplainer.Explain(tree, project.ReadLines(file) ?? [], function.Line) : []
        };
    }

    // The trace does not say which frontend file holds the button, so we search the code for the URL.
    private CodeView FindInFrontend(RawStep step)
    {
        var route = (step.Route ?? step.Path ?? "").Trim('/');
        if (route == "")
            return CodeView.Nothing("The URL of this request is not known.");

        // Many apps keep "api/v1" in one place and write only the rest at every call.
        var routes = new[] { route, Regex.Replace(route, "^api/", "", RegexOptions.IgnoreCase), Regex.Replace(route, @"^api/v\d+/", "", RegexOptions.IgnoreCase) }.Distinct();
        var patterns = routes.Select(UrlPattern).ToArray();
        var method = new Regex($@"\b{Regex.Escape(step.Method ?? "GET")}\b", RegexOptions.IgnoreCase);

        var matches = new List<(ProjectFile File, int Line, int Score)>();
        foreach (var file in project.Files().Where(f => FrontendFiles.Contains(Path.GetExtension(f.Path).ToLowerInvariant())))
        {
            var lines = project.ReadLines(file) ?? [];
            for (var i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length > 2000)
                    continue;
                var found = Array.FindIndex(patterns, p => p.IsMatch(lines[i]));
                if (found >= 0)
                    matches.Add((file, i + 1, (found == 0 ? 2 : 0) + (method.IsMatch(lines[i]) ? 3 : 0) + FileScore(file.Path)));
            }
        }

        if (matches.Count == 0)
            return CodeView.Nothing("This URL was not found in the frontend code, so we are not sure which file the button is in.");

        var best = matches.MaxBy(m => m.Score);
        var note = "Found by searching the code for this URL, so it is a guess." + (matches.Count > 1 ? $" The URL also appears in {matches.Count - 1} other place(s)." : "");
        return Show(best.File, best.Line, best.Line + 3, false, note, null);
    }

    /// <summary>The app's own source is a better guess than a plain script, and a test is a worse one.</summary>
    private static int FileScore(string path) =>
        (Path.GetExtension(path).ToLowerInvariant() is ".ts" or ".tsx" or ".jsx" or ".vue" ? 6 : 0)
        - (Regex.IsMatch(path, @"\b(tests?|mocks?|specs?|__tests__)\b", RegexOptions.IgnoreCase) ? 8 : 0);

    private static Regex UrlPattern(string route)
    {
        var path = string.Join('/', route.Split('/').Select(part => part.StartsWith('{') ? @"[^""'`/\s]+" : Regex.Escape(part)));
        return new Regex($@"[""'`}}/]/?{path}/?(?:[""'`?]|$)", RegexOptions.IgnoreCase);
    }

    private CodeView Show(ProjectFile file, int line, int endLine, bool sure, string? note, string? summary)
    {
        var lines = project.ReadLines(file) ?? [];
        var shown = lines.Skip(line - 1).Take(Math.Min(endLine - line + 1, MaxLines)).Select((text, i) => new CodeLine(line + i, text)).ToList();
        return new CodeView(sure, note, file.Path, file.FullPath, line, summary, shown);
    }
}
