using CodeVisual.Connector.Code;
using CodeVisual.Connector.Explain;
using CodeVisual.Connector.Live;
using CodeVisual.Connector.Run;
using CodeVisual.Connector.Traces;

namespace CodeVisual.Connector;

/// <summary>The website asks for its data here.</summary>
internal static class ScreenEndpoints
{
    private const int MaxFileLines = 1000;

    public static void MapScreenEndpoints(this WebApplication app)
    {
        app.MapHub<LiveHub>("/live");

        app.MapGet("/api/status", (AppStatus apps, ProjectFolder project, OllamaExplainer ai) => new
        {
            apps = apps.Connected(),
            known = apps.Known(),
            folder = project.Root,
            ai = new { ready = ai.Ready, model = ai.Model }
        });

        app.MapGet("/api/requests", (TraceStore store) => store.GetAll());

        app.MapGet("/api/requests/{id}/overview", (string id, TraceStore store, OverviewBuilder overview) =>
            store.Get(id) is { } request ? Results.Ok(overview.Build(request)) : Results.NotFound());

        app.MapGet("/api/requests/{id}/steps/{stepId}/code", (string id, string stepId, TraceStore store, CodeLocator code) =>
            store.Get(id) is { } request ? Results.Ok(code.Find(request, stepId)) : Results.NotFound());

        app.MapGet("/api/requests/{id}/steps/{stepId}/meaning",
            async (string id, string stepId, TraceStore store, CodeLocator code, OllamaExplainer ai, CancellationToken cancel) =>
            {
                var step = store.Get(id) is { } request ? request.Steps.FirstOrDefault(s => s.Step.Id == stepId) : null;
                if (step is null)
                    return Results.NotFound();
                // AI only explains the user's own functions. All other text is already written.
                if (step.Step.Class is null)
                    return Results.Ok(new Meaning(null, null));
                return Results.Ok(await ai.ExplainAsync(code.Find(store.Get(id)!, stepId), cancel));
            });

        app.MapPost("/api/project", (ChooseFolder choice, ProjectFolder project) =>
            project.Choose(choice.Path) is { } problem
                ? Results.BadRequest(new { problem })
                : Results.Ok(new { folder = project.Root, files = project.Files().Count }));

        app.MapDelete("/api/project", (ProjectFolder project) => project.Disconnect());

        app.MapPost("/api/project/browse", async (CancellationToken cancel) => new { path = await FolderPicker.AskAsync(cancel) });

        app.MapGet("/api/backends", (Backends backends) => backends.Find());

        app.MapPost("/api/backends/run", (RunBackend choice, Backends backends) =>
            backends.Run(choice.Path) is { } problem ? Results.BadRequest(new { problem }) : Results.Ok());

        app.MapGet("/api/project/map", (ProjectFolder project) =>
            project.Root is { } root ? Results.Ok(FolderMap.Build(root, project.Files())) : Results.NotFound());

        app.MapGet("/api/project/file", (string path, ProjectFolder project) =>
        {
            if (project.Find(path) is not { Secret: false } file || project.ReadLines(file) is not { } lines)
                return Results.NotFound();

            return Results.Ok(new CodeView(true, lines.Length > MaxFileLines ? $"Showing the first {MaxFileLines} lines." : null,
                file.Path, file.FullPath, 1, null, lines.Take(MaxFileLines).Select((text, i) => new CodeLine(i + 1, text)).ToList()));
        });
    }

    private record ChooseFolder(string Path);

    private record RunBackend(string Path);
}
