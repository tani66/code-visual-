using System.Threading.Channels;

namespace DemoApp.Services;

/// <summary>The waiting line between the click and the background worker.</summary>
public interface IPictureQueue
{
    ValueTask EnqueueAsync(string name);
}

public class PictureQueue : IPictureQueue
{
    private readonly Channel<string> _names = Channel.CreateUnbounded<string>();

    public ValueTask EnqueueAsync(string name) => _names.Writer.WriteAsync(name);
    public IAsyncEnumerable<string> ReadAllAsync(CancellationToken cancel) => _names.Reader.ReadAllAsync(cancel);
}

public interface IPictureConverter
{
    IAsyncEnumerable<byte[]> ConvertPagesAsync(string name);
}

/// <summary>Turns every page of a document into a picture. In this demo the pictures are made up.</summary>
public class PictureConverter : IPictureConverter
{
    public async IAsyncEnumerable<byte[]> ConvertPagesAsync(string name)
    {
        for (var page = 1; page <= 3; page++)
        {
            await Task.Delay(80);
            yield return new byte[page * 100];
        }
    }
}

public record FoundBoxes(int Count, IReadOnlyList<string> Boxes);

public interface IBoxDetectionService
{
    FoundBoxes Detect(ReadOnlySpan<byte> picture);
}

/// <summary>Finds the boxes in a picture. In this demo there are always two.</summary>
public class BoxDetectionService : IBoxDetectionService
{
    public FoundBoxes Detect(ReadOnlySpan<byte> picture) => new(2, ["left", "right"]);
}

/// <summary>Works after the click: takes each uploaded document from the waiting line, turns its pages into pictures and finds the boxes in them.</summary>
public class PictureCheckWorker(PictureQueue queue, IPictureConverter converter, IBoxDetectionService detector, ILogger<PictureCheckWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        await foreach (var name in queue.ReadAllAsync(stopping))
        {
            var boxes = 0;
            await foreach (var page in converter.ConvertPagesAsync(name).WithCancellation(stopping))
                boxes += detector.Detect(page).Count;
            logger.LogInformation("Found {Boxes} boxes in {Name}", boxes, name);
        }
    }
}
