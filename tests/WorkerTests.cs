using System.Diagnostics;
using CodeVisual.Connector.Code;
using CodeVisual.Connector.Explain;
using CodeVisual.Connector.Traces;
using CodeVisual.Recorder;
using Microsoft.Extensions.Hosting;

namespace CodeVisual.Tests;

public interface IPages { IAsyncEnumerable<int> PagesAsync(CancellationToken cancel = default); }

public class Pages : IPages
{
    public async IAsyncEnumerable<int> PagesAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancel = default)
    {
        for (var i = 1; i <= 3; i++) { await Task.Delay(1, cancel); yield return i; }
    }
}

public class TestWorker(IPages pages) : BackgroundService
{
    public List<string?> Traces { get; } = [];
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var _ in pages.PagesAsync(stoppingToken))
            Traces.Add(await Task.Run(() => Activity.Current?.TraceId.ToHexString()));
        throw new InvalidOperationException("crash");
    }
}

public class WorkerTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly WorkerInfo Worker = new("Shop.PdfCheckWorker", "ExecuteAsync", ["Shop.PdfQueue", "Shop.IDetector"], "worker");

    private static RawStep Work(string id, double second, string kind = StepKind.Service, string parent = "worker", string? function = null, double ms = 100, bool failed = false, string? output = null) => new()
    {
        Id = id, ParentId = parent, Kind = kind, Title = id, Start = Start.AddSeconds(second), DurationMs = ms, Failed = failed, App = "Shop", Worker = Worker,
        Class = kind == StepKind.Service ? "Shop.Detector" : null, Function = kind == StepKind.Service ? function ?? "Detect" : null, Output = output
    };

    private static void Click(TraceStore store, string id, double second, string service = "Shop.PdfQueue")
    {
        store.AddStep(id, new RawStep { Id = id + "q", ParentId = id + "a", Kind = StepKind.Service, Title = "q", Start = Start.AddSeconds(second), DurationMs = 1, App = "Shop", Class = service, Function = "EnqueueAsync" });
        store.AddStep(id, new RawStep { Id = id + "a", Kind = StepKind.Api, Title = "POST /upload", Method = "POST", Path = "/upload", Status = 200, Start = Start.AddSeconds(second), DurationMs = 5, App = "Shop" });
    }

    private static DateTime Later => DateTime.UtcNow.AddSeconds(5);

    [Fact]
    public async Task Everything_a_worker_does_has_one_trace_and_its_crash_is_still_seen()
    {
        var real = new TestWorker(new Pages());
        var watched = Assert.IsAssignableFrom<BackgroundService>(WorkerWatching.Watch(real));
        var before = Activity.Current;
        await watched.StartAsync(CancellationToken.None);
        Assert.Same(before, Activity.Current);
        await Assert.ThrowsAsync<InvalidOperationException>(() => watched.ExecuteTask!);
        Assert.Equal(3, real.Traces.Count);
        Assert.NotNull(Assert.Single(real.Traces.Distinct()));

        using var step = new Activity("step").SetParentId(ActivityTraceId.CreateFromString(real.Traces[0]), ActivitySpanId.CreateRandom());
        WorkerWatching.Mark(step);
        Assert.Equal(typeof(TestWorker).FullName, step.GetTagItem(StepTags.Worker));
        Assert.Equal(typeof(IPages).FullName, step.GetTagItem(StepTags.WorkerTakes));
        await watched.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task A_step_that_gives_results_one_by_one_ends_with_the_last_one()
    {
        var steps = new List<Activity>();
        using var request = new Activity("request").Start();
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == StepTags.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = s => { if (s.TraceId == request.TraceId) steps.Add(s); }
        };
        ActivitySource.AddActivityListener(listener);

        var pages = (IPages)ServiceProxy.Wrap(typeof(IPages), new Pages());
        var sum = 0;
        await foreach (var page in pages.PagesAsync())
        {
            Assert.Empty(steps);
            Assert.Same(request, Activity.Current);
            sum += page;
        }
        Assert.Equal(6, sum);
        Assert.Equal("""["... 3 in total"]""", Assert.Single(steps).GetTagItem(StepTags.Output));
    }

    [Fact]
    public void Work_is_linked_to_its_click_also_when_the_click_is_known_later()
    {
        var store = new TraceStore();
        store.AddStep("w", Work("1", 10.1));
        var alone = Assert.Single(store.TakeReady(Later));
        Assert.Empty(alone.StartedBy);

        Click(store, "other", 9, "Shop.Detector");
        Click(store, "c", 10);
        var sent = store.TakeReady(Later);
        Assert.Equal(["c"], Assert.Single(sent, r => r.Worker is not null).StartedBy);
        Assert.Equal(["worker", "service"], sent.Single(r => r.Worker is not null).Steps.Select(s => s.Step.Kind));
        Assert.Empty(store.TakeReady(Later));
        Assert.Equal("pdf check", sent.Single(r => r.Worker is not null).WorkerArea);
    }

    [Fact]
    public void A_long_pause_starts_new_work_and_an_inner_step_waits_for_the_one_around_it()
    {
        var store = new TraceStore();
        store.AddStep("w", Work("1", 0));
        store.AddStep("w", Work("2", 3));
        // "inner" ends first, long after the pause, but it belongs to the new work.
        store.AddStep("w", Work("inner", 62, StepKind.External, "outer"));
        Assert.Single(store.GetAll());
        store.AddStep("w", Work("outer", 60, ms: 9000));
        store.AddStep("w", Work("3", 70));
        var work = store.GetAll();
        Assert.Equal(2, work.Count);
        Assert.Equal(["worker", "outer", "inner"], work[0].Steps.Select(s => s.Step.Id));
        Assert.Equal(2, work[0].Steps[1].Times);
        Assert.Equal(2, work[1].Steps[1].Times);
    }

    [Fact]
    public void The_same_step_for_every_page_is_shown_once_and_a_failure_wins()
    {
        var store = new TraceStore();
        for (var i = 0; i < 30; i++)
            store.AddStep("w", Work($"d{i}", i * 0.1, failed: i == 7));
        store.AddStep("w", Work("save", 3.2, StepKind.Database, output: "UPDATE \"PAGES\" SET \"A\" = 1"));
        var work = Assert.Single(store.GetAll());
        Assert.Equal(["worker", "d7", "save"], work.Steps.Select(s => s.Step.Id));
        Assert.Equal("It went wrong here. It tried this 30 times.", work.Steps[1].Fact);
        Assert.True(work.Failed);
    }

    [Fact]
    public void The_first_result_of_many_is_shown()
    {
        var store = new TraceStore();
        store.AddStep("w", Work("1", 0, output: """{"Panels":[{"X":1},{"X":2}],"Width":5}"""));
        store.AddStep("w", Work("2", 0.2, output: """{"Panels":[],"Width":5}"""));
        Assert.Equal("It did this 2 times. The first time it gave back: panels (2) and width.", Assert.Single(store.GetAll()).Steps[1].Fact);
    }

    [Fact]
    public void A_timer_that_only_looks_into_the_database_is_not_shown()
    {
        var store = new TraceStore();
        store.AddStep("w", Work("1", 0, StepKind.Database));
        Assert.Empty(store.TakeReady(Later));
        Assert.Empty(store.GetAll());
    }

    [Fact]
    public void Logs_of_a_worker_go_to_its_work()
    {
        var store = new TraceStore();
        store.AddLog("w", new LogLine(Start.AddSeconds(1), "info", "first", null));
        store.AddStep("w", Work("1", 1));
        store.AddLog("w", new LogLine(Start.AddSeconds(1.1), "info", "second", "1"));
        var work = Assert.Single(store.GetAll());
        Assert.Equal(["first"], work.Steps[0].Logs.Select(l => l.Text));
        Assert.Equal(["second"], work.Steps[1].Logs.Select(l => l.Text));
    }

    [Theory]
    [InlineData("Detect", "Sld.OpenCvPanelDetectionService", "find the panel")]
    [InlineData("Save", "Shop.OrderService", "save the order")]
    [InlineData("ClassifyPageAsync", "Sld.AnthropicVisionClassifierService", "find the type of the page")]
    public void Names_of_tools_are_not_the_thing_that_is_worked_on(string function, string type, string job) => Assert.Equal(job, NameText.Job(function, type));

    [Fact]
    public void Tools_come_from_the_run_and_from_the_code_next_to_the_class()
    {
        var folder = Directory.CreateTempSubdirectory("codevisual").FullName;
        try
        {
            void Write(string path, string code) { Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, path))!); File.WriteAllText(Path.Combine(folder, path), code); }
            Write("Detect/Detector.cs", "namespace Shop; public class Detector { Finder _f = new(); public int Detect() => _f.Run(); }");
            Write("Detect/Finder.cs", "using OpenCvSharp; namespace Shop; class Finder { public int Run() => 1; }");
            Write("Detect/Unused.cs", "using SkiaSharp; namespace Shop; class Unused { }");
            Write("Other/Finder2.cs", "using Stripe; namespace Shop; class Finder2 { }");
            var project = new ProjectFolder();
            Assert.Null(project.Choose(folder));

            var store = new TraceStore();
            store.AddStep("w", Work("1", 0));
            store.AddStep("w", Work("2", 0.2, StepKind.External) with { Address = "x.blob.core.windows.net/pages/1.jpg", Method = "PUT" });
            store.AddStep("w", Work("3", 0.4, StepKind.Database) with { Address = "postgresql" });
            var work = Assert.Single(store.GetAll());
            var tools = new Tools(project).Find(work);
            Assert.Equal(["OpenCV", "Azure file storage", "PostgreSQL"], tools.Select(t => t.Name));
            Assert.Equal(["1"], tools[0].Steps);
            Assert.Contains("Azure file storage", work.Steps[2].Say);
            Assert.Equal("Azure file storage", work.Steps[2].Service);
        }
        finally { Directory.Delete(folder, true); }
    }
}
