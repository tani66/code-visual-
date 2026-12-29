using System.Diagnostics;
using CodeVisual.Recorder;
using Microsoft.Extensions.DependencyInjection;

namespace CodeVisual.Tests;

public interface IWork
{
    int Add(int a, int b);
    Task<string> SlowAsync(string password);
    ValueTask<int> ValueAsync();
    Task FailAsync();
    T Same<T>(T value);
}

public sealed class Work : IWork, IDisposable
{
    public bool Closed { get; private set; }
    public int Add(int a, int b) => a + b;
    public async Task<string> SlowAsync(string password) { await Task.Delay(30); return "ok"; }
    public async ValueTask<int> ValueAsync() { await Task.Yield(); return 7; }
    public async Task FailAsync() { await Task.Yield(); throw new ArgumentException("token=hunter2 is wrong"); }
    public T Same<T>(T value) => value;
    public void Dispose() => Closed = true;
}

public sealed class ServiceProxyTests : IDisposable
{
    private readonly List<Activity> _steps = [];
    private readonly ActivityListener _listener;
    private readonly Activity _request = new Activity("request").Start();

    public ServiceProxyTests()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == StepTags.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = step => { if (step.TraceId == _request.TraceId) lock (_steps) _steps.Add(step); }
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public void Dispose()
    {
        _request.Dispose();
        _listener.Dispose();
    }

    private static IWork Wrapped(Work real) => (IWork)ServiceProxy.Wrap(typeof(IWork), real);

    [Fact]
    public async Task Every_kind_of_function_returns_the_right_result()
    {
        var work = Wrapped(new Work());
        Assert.Equal(5, work.Add(2, 3));
        Assert.Equal("ok", await work.SlowAsync("hunter2"));
        Assert.Equal(7, await work.ValueAsync());
        Assert.Equal("x", work.Same("x"));

        Assert.Equal(["Work.Add", "Work.SlowAsync", "Work.ValueAsync", "Work.Same"], _steps.Select(s => s.DisplayName));
        Assert.True(_steps[1].Duration.TotalMilliseconds >= 20);
        Assert.Equal("""{"password":"****"}""", _steps[1].GetTagItem(StepTags.Input));
        Assert.All(_steps, s => Assert.Equal(_request.SpanId, s.ParentSpanId));
        Assert.Same(_request, Activity.Current);
    }

    [Fact]
    public async Task The_original_error_is_thrown_and_its_reason_is_masked()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Wrapped(new Work()).FailAsync());
        Assert.Equal(ActivityStatusCode.Error, _steps[0].Status);
        Assert.DoesNotContain("hunter2", _steps[0].StatusDescription);
    }

    [Fact]
    public void Services_are_still_disposed()
    {
        var real = new Work();
        var key = new object();
        var services = new ServiceCollection();
        services.AddKeyedScoped<IWork>(key, (_, _) => real);
        services.AddScoped(p => ServiceProxy.Wrap(typeof(IWork), p.GetRequiredKeyedService<IWork>(key)) as IWork ?? throw new());
        using (var provider = services.BuildServiceProvider())
        using (var scope = provider.CreateScope())
            scope.ServiceProvider.GetRequiredService<IWork>().Add(1, 1);
        Assert.True(real.Closed);
    }
}
