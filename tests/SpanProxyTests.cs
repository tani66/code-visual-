using System.Diagnostics;
using CodeVisual.Recorder;

namespace CodeVisual.Tests;

internal record Found(int Count);

internal interface IBase { string Name(string text); }

internal interface IDetect : IBase
{
    Found Detect(ReadOnlySpan<byte> picture, int size, in long limit);
    void Fill(Span<char> letters, ref int count);
    ReadOnlySpan<byte> Part(ReadOnlySpan<byte> all);
    Task<int> CountAsync(ReadOnlySpan<int> numbers);
    T Same<T>(T value) where T : class;
    int Size { get; }
}

internal interface ICannot { T Read<T>(ReadOnlySpan<byte> data); }

internal class Detector : IDetect
{
    public int Size => 9;
    public string Name(string text) => text + "!";
    public Found Detect(ReadOnlySpan<byte> picture, int size, in long limit) => size < 0 ? throw new ArgumentException("too small") : new(picture.Length + size + (int)limit);
    public void Fill(Span<char> letters, ref int count) { letters.Fill('x'); count++; }
    public ReadOnlySpan<byte> Part(ReadOnlySpan<byte> all) => all[1..];
    public Task<int> CountAsync(ReadOnlySpan<int> numbers) { var count = numbers.Length; return Task.Run(async () => { await Task.Delay(20); return count; }); }
    public T Same<T>(T value) where T : class => value;
}

public sealed class SpanProxyTests : IDisposable
{
    private readonly List<Activity> _steps = [];
    private readonly ActivityListener _listener;
    private readonly Activity _request = new Activity("request").Start();

    public SpanProxyTests()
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

    [Fact]
    public async Task A_service_with_span_functions_works_and_is_recorded()
    {
        Assert.True(ServiceWrapping.CanWrap(typeof(IDetect)));
        var detector = (IDetect)ServiceProxy.Wrap(typeof(IDetect), new Detector());

        Assert.Equal(15, detector.Detect(new byte[5], 3, 7).Count);
        var letters = new char[2];
        var count = 1;
        detector.Fill(letters, ref count);
        Assert.Equal(("xx", 2), (new string(letters), count));
        Assert.Equal(3, detector.Part(new byte[4]).Length);
        Assert.Equal(6, await detector.CountAsync(new int[6]));
        Assert.Equal("a", detector.Same("a"));
        Assert.Equal("b!", detector.Name("b"));
        Assert.Equal(9, detector.Size);

        Assert.Equal(["Detector.Detect", "Detector.Fill", "Detector.Part", "Detector.CountAsync", "Detector.Same", "Detector.Name"], _steps.Select(s => s.DisplayName));
        Assert.Contains("(5 in total)", (string)_steps[0].GetTagItem(StepTags.Input)!);
        Assert.Equal("""{"Count":15}""", _steps[0].GetTagItem(StepTags.Output));
        Assert.Equal("6", _steps[3].GetTagItem(StepTags.Output));
        Assert.Same(_request, Activity.Current);
    }

    [Fact]
    public void The_original_error_still_comes_out()
    {
        var detector = (IDetect)ServiceProxy.Wrap(typeof(IDetect), new Detector());
        Assert.Throws<ArgumentException>(() => detector.Detect(new byte[1], -1, 0));
        Assert.Equal(ActivityStatusCode.Error, Assert.Single(_steps).Status);
    }

    [Fact]
    public void It_also_works_when_nothing_is_recorded()
    {
        Activity.Current = null;
        var detector = (IDetect)ServiceProxy.Wrap(typeof(IDetect), new Detector());
        Assert.Equal(1, detector.Detect(new byte[1], 0, 0).Count);
        Assert.Throws<ArgumentException>(() => detector.Detect(new byte[1], -1, 0));
        Assert.Empty(_steps);
    }

    [Fact]
    public void A_service_that_cannot_be_recorded_is_left_alone() => Assert.False(ServiceWrapping.CanWrap(typeof(ICannot)));
}
