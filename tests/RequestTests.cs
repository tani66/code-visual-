using CodeVisual.Connector.Traces;

namespace CodeVisual.Tests;

public class RequestTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static RawStep Step(string id, string? parent, string kind, int startMs, bool failed = false) => new()
    {
        Id = id, ParentId = parent, Kind = kind, Title = id, Start = Start.AddMilliseconds(startMs), DurationMs = 1, Failed = failed
    };

    [Fact]
    public void Steps_arriving_in_reverse_are_put_in_order()
    {
        var store = new TraceStore();
        store.AddStep("t", Step("db", "service2", StepKind.Database, 6, failed: true));
        store.AddStep("t", Step("service2", "controller", StepKind.Service, 5, failed: true));
        store.AddStep("t", Step("service1", "controller", StepKind.Service, 2));
        store.AddStep("t", Step("controller", "api", StepKind.Controller, 1, failed: true));
        Assert.Empty(store.TakeReady(DateTime.UtcNow.AddSeconds(5)));

        store.AddStep("t", Step("api", "from-browser", StepKind.Api, 0, failed: true));
        var request = Assert.Single(store.TakeReady(DateTime.UtcNow.AddSeconds(5)));

        Assert.Equal(["api", "controller", "service1", "service2", "db"], request.Steps.Select(s => s.Step.Id));
        Assert.Equal("db", Assert.Single(request.Steps, s => s.FailedHere).Step.Id);
        Assert.Empty(store.TakeReady(DateTime.UtcNow.AddSeconds(5)));
    }

    [Fact]
    public void Steps_of_two_requests_do_not_mix()
    {
        var store = new TraceStore();
        store.AddStep("a", Step("1", null, StepKind.Api, 0));
        store.AddStep("b", Step("2", null, StepKind.Api, 0));
        store.AddStep("a", Step("3", "1", StepKind.Service, 1));
        Assert.Equal(["1", "3"], store.Get("a")!.Steps.Select(s => s.Step.Id));
        Assert.Equal(["2"], store.Get("b")!.Steps.Select(s => s.Step.Id));
    }

    [Fact]
    public void Only_the_last_200_requests_are_kept()
    {
        var store = new TraceStore();
        for (var i = 0; i < 250; i++)
            store.AddStep($"t{i}", Step("api", null, StepKind.Api, i));
        store.TakeReady(DateTime.UtcNow.AddSeconds(5));
        var all = store.GetAll();
        Assert.Equal(200, all.Count);
        Assert.Equal("t249", all[0].Id);
    }

    [Fact]
    public void A_message_that_repeats_does_not_push_out_the_others()
    {
        var store = new TraceStore();
        store.AddStep("click", Step("api", null, StepKind.Api, 0) with { Method = "POST", Path = "/orders" });
        for (var i = 0; i < 400; i++)
            store.AddStep($"poll{i}", Step("api", null, StepKind.Api, i) with { Method = "GET", Path = "/orders" });

        store.TakeReady(DateTime.UtcNow.AddSeconds(5));
        var all = store.GetAll();

        Assert.Equal(200, all.Count);
        Assert.Equal("click", all[^1].Id);
        Assert.Equal("poll399", all[0].Id);
    }

    [Fact]
    public void The_request_someone_is_reading_stays()
    {
        var store = new TraceStore();
        for (var i = 0; i < 400; i++)
        {
            store.AddStep($"poll{i}", Step("api", null, StepKind.Api, i) with { Method = "GET", Path = "/orders" });
            if (i == 3)
                store.Get("poll3");
        }

        Assert.NotNull(store.Get("poll3"));
        Assert.Null(store.Get("poll4"));
    }

    [Fact]
    public void Circular_parents_do_not_hang()
    {
        var store = new TraceStore();
        store.AddStep("t", Step("api", null, StepKind.Api, 0));
        store.AddStep("t", Step("a", "b", StepKind.Service, 1));
        store.AddStep("t", Step("b", "a", StepKind.Service, 2));
        Assert.NotNull(store.Get("t"));
    }
}
