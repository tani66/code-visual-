using CodeVisual.Connector.Explain;

namespace CodeVisual.Connector.Traces;

/// <summary>Turns scattered steps into one story: what came first, what ran inside what, and where it failed.</summary>
internal static class RequestBuilder
{
    /// <summary>The outermost API step. Once it arrives, the request is done.</summary>
    public static RawStep? FindRoot(IReadOnlyDictionary<string, RawStep> steps) =>
        steps.Values
            .Where(s => s.Kind == StepKind.Api && (s.ParentId is null || !steps.ContainsKey(s.ParentId)))
            .MinBy(s => s.Start);

    public static RequestView? Build(string traceId, IReadOnlyDictionary<string, RawStep> steps, IReadOnlyList<LogLine> logs)
    {
        return FindRoot(steps) is { } root ? Build(traceId, root, steps, logs) : null;
    }

    /// <summary>A piece of background work. It has no message from a browser, so the worker itself is the outermost step.</summary>
    public static RequestView BuildWork(string id, WorkerInfo worker, IReadOnlyDictionary<string, RawStep> steps, IReadOnlyList<LogLine> logs, IReadOnlyList<string> clicks)
    {
        var start = steps.Values.Min(s => s.Start);
        var root = new RawStep
        {
            Id = worker.StepId, Kind = StepKind.Worker, Title = NameText.ShortName(worker.Name), Class = worker.Name, Function = worker.Function, ParameterCount = worker.File is null ? 1 : null, File = worker.File,
            App = steps.Values.First().App, Start = start, DurationMs = (steps.Values.Max(s => s.Start.AddMilliseconds(s.DurationMs)) - start).TotalMilliseconds,
            // An outside service may say no as a normal answer, such as "this file does not exist yet".
            Failed = steps.Values.Any(s => s is { Failed: true, Kind: StepKind.Service or StepKind.Database } && s.ParentId == worker.StepId)
        };
        var all = steps.Values.Append(root).ToDictionary(s => s.Id);
        return Build(id, root, all, logs) with
        {
            Worker = NameText.ShortName(worker.Name), WorkerArea = NameText.Area(worker.Name), StartedBy = clicks,
            AnswerSay = root.Failed ? "The background work is over, but something went wrong on the way." : "The background work is done.",
            AnswerFact = $"It took {Took(root.DurationMs)}.",
            AnswerWhat = "The worker has nothing more to do and waits for the next work",
            AnswerWhy = "No page waits for an answer. The page asks later, or shows the result the next time it is opened"
        };
    }

    private static string Took(double ms) => ms < 1000 ? "less than a second" : ms < 1500 ? "1 second" : $"{Math.Round(ms / 1000)} seconds";

    private static string FirstTime(string? fact) =>
        fact is null ? "" : " " + fact.Replace("It gives back:", "The first time it gave back:").Replace("The result:", "The first result:");

    /// <summary>The same thing done many times in a row of steps, such as once per page.</summary>
    private static string SameThing(RawStep s) => $"{s.Kind} {s.Class} {s.Function ?? (s.Kind == StepKind.Database ? SqlText.Short(s.Output) : $"{s.Method} {s.Address?.Split('/')[0]}")}";

    private static RequestView Build(string traceId, RawStep root, IReadOnlyDictionary<string, RawStep> steps, IReadOnlyList<LogLine> logs)
    {
        // If the parent is missing, put the step directly under the API step instead of hiding it.
        string? ParentOf(RawStep s) => s == root ? null : s.ParentId is { } p && steps.ContainsKey(p) ? p : root.Id;

        var children = steps.Values.ToLookup(ParentOf);
        var logsByStep = logs.OrderBy(l => l.Time)
            .ToLookup(l => l.StepId is { } id && steps.ContainsKey(id) ? id : root.Id);

        var controller = steps.Values.Where(s => s.Kind == StepKind.Controller).MinBy(s => s.Start);
        string? JobOf(RawStep s) => s.Function is not { } function ? null
            : s.Kind == StepKind.Controller ? NameText.MessageJob(function, s.Class, root.Method) : NameText.Job(function, s.Class);

        var isPython = steps.Values.Any(s => s.File is not null);
        var ordered = new List<StepView>();
        var seen = new HashSet<string>();

        void Add(RawStep step, int times = 1)
        {
            if (!seen.Add(step.Id))
                return;

            var inside = children[step.Id].OrderBy(c => c.Start).ToList();
            var parent = ParentOf(step) is { } parentId ? steps[parentId] : null;
            var hasController = inside.Any(c => c.Kind == StepKind.Controller);
            var explained = step.Failed && step.Reason is null ? step with { Reason = FixedText.Reason(step, hasController) } : step;

            var failedHere = step.Failed && !inside.Any(c => c.Failed);
            var job = JobOf(step);

            var fact = step == root && root.Kind == StepKind.Worker ? null : Caption.Fact(explained, failedHere && step != root, controller);
            ordered.Add(new StepView(
                explained,
                parent?.Id,
                (step.Start - root.Start).TotalMilliseconds,
                failedHere,
                Caption.Say(step, parent, inside, step == root ? controller is null ? null : JobOf(controller) : job),
                times == 1 ? fact : failedHere ? $"{fact} It tried this {times} times." : $"It did this {times} times.{FirstTime(fact)}",
                FixedText.What(step),
                FixedText.Why(step, parent),
                job,
                step.Class is { } name ? NameText.Area(name) : null,
                logsByStep[step.Id].ToList())
            {
                Times = times,
                Name = step.Class is { } owner ? NameText.ShortName(owner) : null,
                Service = step.Kind == StepKind.External ? Tools.ServiceName(step.Address) : null
            });

            // In Python every small function is a step, so one that runs for each item of a list would fill the screen.
            if (root.Kind != StepKind.Worker && !isPython)
            {
                foreach (var child in inside)
                    Add(child);
                return;
            }
            // One that failed says more than the others.
            foreach (var same in inside.GroupBy(SameThing))
                Add(same.FirstOrDefault(s => s.Failed) ?? same.First(), same.Count());
        }

        Add(root);

        return new RequestView(
            traceId, root.App, root.Start, root.DurationMs, root.Method, root.Path, root.Status, root.Failed,
            Caption.SayAnswer(root.Failed), Caption.AnswerFact(root, controller),
            FixedText.AnswerWhat(root.Status), FixedText.AnswerWhy(root.Status), controller?.Output, ordered);
    }
}
