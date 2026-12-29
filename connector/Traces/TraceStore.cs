namespace CodeVisual.Connector.Traces;

/// <summary>Keeps 200 requests in memory only. When the Connector stops, the history is gone.</summary>
public class TraceStore
{
    public const int MaxRequests = 200;
    private const int MaxStepsPerRequest = 2000;
    private const int MaxLogsPerRequest = 1000;
    private const int MaxWaiting = 500;
    private const int MaxOpened = 5;

    // Logs and steps arrive separately. After this much silence we assume everything has arrived.
    private static readonly TimeSpan QuietTime = TimeSpan.FromMilliseconds(350);

    // A background worker can be busy for minutes. Show what it did so far this often.
    private static readonly TimeSpan ShowWorkEvery = TimeSpan.FromSeconds(1.5);

    // A worker never stops, so its work has no end. After a pause this long the next step is a new piece of work.
    private static readonly TimeSpan PauseBetweenWork = TimeSpan.FromSeconds(4);

    // Work can stand in a queue for a while after the click.
    private static readonly TimeSpan LongestQueue = TimeSpan.FromSeconds(30);

    private class Trace(long number)
    {
        public long Number { get; } = number;
        public Dictionary<string, RawStep> Steps { get; } = [];
        public List<LogLine> Logs { get; } = [];
        public bool HasRoot { get; set; }
        /// <summary>Method and path, for example "GET /api/orders", or the name of the worker.</summary>
        public string? Message { get; set; }
        public bool Changed { get; set; }
        public DateTime LastChange { get; set; }
        public DateTime LastSent { get; set; }
        public WorkerInfo? Worker { get; set; }
    }

    /// <summary>One running background worker, and the piece of work it is doing now.</summary>
    private class RunningWorker
    {
        public string? WorkId { get; set; }
        public int Count { get; set; }
        public DateTime LastEnd { get; set; }
        /// <summary>Steps arrive when they end, so an inner step comes before the one around it. It waits here.</summary>
        public List<RawStep> Waiting { get; } = [];
        public List<LogLine> Logs { get; } = [];
    }

    private readonly Lock _lock = new();
    private readonly Dictionary<string, Trace> _traces = [];
    private readonly Dictionary<string, RunningWorker> _workers = [];
    /// <summary>What was opened last. Someone may still be reading it, so it is not removed.</summary>
    private readonly List<string> _opened = [];
    private long _nextNumber;

    public void AddStep(string traceId, RawStep step)
    {
        if (step.Worker is not null)
        {
            AddWorkerStep(traceId, step);
            return;
        }
        Change(traceId, trace =>
        {
            if (trace.Steps.Count < MaxStepsPerRequest)
                trace.Steps[step.Id] = step;
            if (step.Kind == StepKind.Api)
            {
                trace.HasRoot = true;
                trace.Message ??= $"{step.Method} {step.Path}";
            }
        });
    }

    public void AddLog(string traceId, LogLine log)
    {
        lock (_lock)
        {
            if (_workers.TryGetValue(traceId, out var worker))
            {
                if (worker.WorkId is { } id && log.Time <= worker.LastEnd + PauseBetweenWork)
                    Change(id, trace => Add(trace, log));
                else if (worker.Logs.Count < MaxLogsPerRequest)
                    worker.Logs.Add(log);
                return;
            }
            Change(traceId, trace => Add(trace, log));
        }

        static void Add(Trace trace, LogLine log)
        {
            if (trace.Logs.Count < MaxLogsPerRequest)
                trace.Logs.Add(log);
        }
    }

    private void AddWorkerStep(string traceId, RawStep step)
    {
        lock (_lock)
        {
            if (!_workers.TryGetValue(traceId, out var worker))
            {
                _workers[traceId] = worker = new RunningWorker();
                // Logs that came first were not known to belong to a worker.
                if (_traces.Remove(traceId, out var early))
                    worker.Logs.AddRange(early.Logs);
            }

            worker.Waiting.Add(step);
            while (worker.Waiting.Find(s => s.ParentId == s.Worker!.StepId || IsKnown(worker, s.ParentId)) is { } next)
            {
                worker.Waiting.Remove(next);
                Place(traceId, worker, next);
            }
            if (worker.Waiting.Count > MaxWaiting)
                worker.Waiting.RemoveAt(0);
        }
    }

    private bool IsKnown(RunningWorker worker, string? stepId) =>
        stepId is not null && worker.WorkId is { } id && _traces.TryGetValue(id, out var work) && work.Steps.ContainsKey(stepId);

    private void Place(string traceId, RunningWorker worker, RawStep step)
    {
        var byItself = step.ParentId == step.Worker!.StepId;
        if (worker.WorkId is null || (byItself && step.Start > worker.LastEnd + PauseBetweenWork))
        {
            worker.WorkId = $"{traceId}-{++worker.Count}";
            worker.LastEnd = default;
        }

        var end = step.Start.AddMilliseconds(step.DurationMs);
        if (end > worker.LastEnd)
            worker.LastEnd = end;

        Change(worker.WorkId, trace =>
        {
            trace.HasRoot = true;
            trace.Worker = step.Worker;
            trace.Message = step.Worker.Name;
            if (trace.Steps.Count < MaxStepsPerRequest)
                trace.Steps[step.Id] = step;
            trace.Logs.AddRange(worker.Logs.Where(l => l.Time >= step.Start - PauseBetweenWork));
            worker.Logs.Clear();
        });
    }

    /// <summary>Requests that are done but not sent to the screen yet.</summary>
    public IReadOnlyList<RequestView> TakeReady(DateTime now)
    {
        lock (_lock)
        {
            var ready = _traces
                .Where(t => t.Value is { HasRoot: true, Changed: true }
                    && (now - t.Value.LastChange >= QuietTime || (t.Value.Worker is not null && now - t.Value.LastSent >= ShowWorkEvery)))
                .ToList();

            // The click is often known later than the work it started. Then that work has to be shown again, now with its click.
            foreach (var (id, work) in _traces.Where(t => t.Value is { Worker: not null, Changed: false }).ToList())
            {
                if (ready.Any(r => r.Value.Worker is null && Started(r.Key, r.Value, work)))
                    ready.Add(new(id, work));
            }

            foreach (var (_, trace) in ready)
            {
                trace.Changed = false;
                trace.LastSent = now;
            }

            return ready.OrderBy(t => t.Value.Number).Select(t => Build(t.Key, t.Value)).OfType<RequestView>().ToList();
        }
    }

    /// <summary>Newest request first.</summary>
    public IReadOnlyList<RequestView> GetAll()
    {
        lock (_lock)
            return _traces
                .Where(t => t.Value.HasRoot && (!t.Value.Changed || t.Value.Worker is not null))
                .OrderByDescending(t => t.Value.Number)
                .Select(t => Build(t.Key, t.Value))
                .OfType<RequestView>()
                .ToList();
    }

    public RequestView? Get(string traceId)
    {
        lock (_lock)
        {
            if (!_traces.TryGetValue(traceId, out var trace))
                return null;
            _opened.Remove(traceId);
            _opened.Add(traceId);
            if (_opened.Count > MaxOpened)
                _opened.RemoveAt(0);
            return Build(traceId, trace);
        }
    }

    private RequestView? Build(string id, Trace trace)
    {
        if (trace.Worker is not { } worker)
            return RequestBuilder.Build(id, trace.Steps, trace.Logs);

        var clicks = _traces.Where(t => t.Value is { HasRoot: true, Worker: null } && Started(t.Key, t.Value, trace))
            .OrderBy(t => t.Value.Number).Select(t => t.Key).ToList();
        // Many workers only look into the database every minute. Nobody pressed anything, so that is not worth showing.
        if (clicks.Count == 0 && trace.Steps.Values.All(s => s is { Kind: StepKind.Database, Failed: false }))
            return null;
        return RequestBuilder.BuildWork(id, worker, trace.Steps, trace.Logs, clicks);
    }

    /// <summary>A click started this work if it put something into a queue that the worker takes from, shortly before or during the work.</summary>
    private static bool Started(string clickId, Trace click, Trace work)
    {
        if (work.Worker!.StartedBy is { } known)
            return known == clickId;

        var from = work.Steps.Values.Min(s => s.Start) - LongestQueue;
        var until = work.Steps.Values.Max(s => s.Start.AddMilliseconds(s.DurationMs));
        return click.Steps.Values.Any(s => s.App == work.Steps.Values.First().App && s.Start >= from && s.Start <= until && work.Worker.TakesFrom(s));
    }

    private void Change(string traceId, Action<Trace> change)
    {
        lock (_lock)
        {
            if (!_traces.TryGetValue(traceId, out var trace))
                _traces[traceId] = trace = new Trace(_nextNumber++);

            change(trace);
            trace.Changed = true;
            trace.LastChange = DateTime.UtcNow;

            // Count unfinished requests separately, so they do not push out finished ones.
            RemoveOldest(hasRoot: true);
            RemoveOldest(hasRoot: false);
        }
    }

    private void RemoveOldest(bool hasRoot)
    {
        var group = _traces.Where(t => t.Value.HasRoot == hasRoot).ToList();
        if (group.Count <= MaxRequests)
            return;

        // A page that asks the same thing every few seconds must not push out what the user did.
        var mostRepeated = group.Where(t => !_opened.Contains(t.Key)).GroupBy(t => t.Value.Message).MaxBy(g => g.Count())!;
        _traces.Remove(mostRepeated.MinBy(t => t.Value.Number).Key);

        // In Python every piece of background work is a worker of its own, so the old ones are forgotten too.
        if (_workers.Count > 2 * MaxRequests)
        {
            foreach (var id in _workers.Where(w => w.Value.WorkId is { } work && !_traces.ContainsKey(work)).Select(w => w.Key).ToList())
                _workers.Remove(id);
        }
    }
}
