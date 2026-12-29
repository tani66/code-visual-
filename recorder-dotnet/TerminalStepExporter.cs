using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using OpenTelemetry;

namespace CodeVisual.Recorder;

/// <summary>
/// Keeps steps apart by trace id and prints them in the terminal once the whole request is done.
/// Inner steps finish first, so steps are sorted by start time before printing.
/// </summary>
internal class TerminalStepExporter : BaseExporter<Activity>
{
    private const int MaxWaitingRequests = 200;

    private readonly ConcurrentDictionary<ActivityTraceId, ConcurrentStack<Step>> _waiting = new();

    public override ExportResult Export(in Batch<Activity> batch)
    {
        foreach (var activity in batch)
        {
            _waiting.GetOrAdd(activity.TraceId, _ => new()).Push(Step.From(activity));

            // No parent means this is the outermost step: the request is done.
            if (activity.Parent is null && _waiting.TryRemove(activity.TraceId, out var steps))
                Print(activity.TraceId, steps);
        }

        // Steps from work that outlives its request can get stuck here. Clear them, so memory does not fill up.
        if (_waiting.Count > MaxWaitingRequests)
            _waiting.Clear();

        return ExportResult.Success;
    }

    private static void Print(ActivityTraceId traceId, IEnumerable<Step> steps)
    {
        var text = new StringBuilder();
        text.AppendLine();
        text.AppendLine($"=== Code Visual | trace {traceId} ===");

        var number = 1;
        foreach (var step in steps.OrderBy(s => s.Start))
        {
            text.Append($"  {number++}. {step.Kind,-14} {step.Name}");
            if (step.StatusCode is not null)
                text.Append($" -> {step.StatusCode}");
            text.AppendLine($"  ({step.Duration.TotalMilliseconds:0.0} ms)");

            if (step.Failed)
                text.AppendLine($"     FAIL: {step.Reason ?? "reason not known"}");
        }

        Console.WriteLine(text);
    }
}
