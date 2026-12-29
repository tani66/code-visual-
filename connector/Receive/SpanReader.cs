using CodeVisual.Connector.Python;
using CodeVisual.Connector.Traces;
using CodeVisual.Recorder;
using Google.Protobuf;
using OpenTelemetry.Proto.Common.V1;
using OpenTelemetry.Proto.Logs.V1;
using OpenTelemetry.Proto.Trace.V1;

namespace CodeVisual.Connector.Receive;

/// <summary>Turns the OpenTelemetry format into our RawStep and LogLine. Secrets are masked once more here.</summary>
internal static class SpanReader
{
    public static RawStep ToStep(Span span, string? app)
    {
        var tags = ReadTags(span.Attributes);
        string? Tag(params string[] names) => names.Select(n => tags.GetValueOrDefault(n)).FirstOrDefault(v => v is not null);
        string? Data(string name) => Tag(name) is { } json ? SecretMask.Data(json, Tag(StepTags.Class), Tag(StepTags.Function)) : null;

        var database = Tag("db.system.name", "db.system");
        var kind = Tag(StepTags.Kind) switch
        {
            "controller" => StepKind.Controller,
            "service" => StepKind.Service,
            _ when database is not null => StepKind.Database,
            _ when span.Kind == Span.Types.SpanKind.Server => StepKind.Api,
            _ when span.Kind == Span.Types.SpanKind.Client => StepKind.External,
            _ => StepKind.Other
        };

        var status = int.TryParse(Tag("http.response.status_code", "http.status_code"), out var code) ? code : (int?)null;
        var method = Tag("http.request.method", "http.method");
        var path = Tag("url.path", "http.target")?.Split('?')[0];
        var address = kind == StepKind.Database ? database : ReadAddress(Tag("url.full", "http.url")) ?? Tag("server.address");
        var failed = span.Status?.Code == Status.Types.StatusCode.Error || (kind == StepKind.Api && status >= 400);

        return new RawStep
        {
            Id = ToHex(span.SpanId),
            ParentId = span.ParentSpanId.IsEmpty ? null : ToHex(span.ParentSpanId),
            Kind = kind,
            Title = kind switch
            {
                StepKind.Api => $"{method} {path}",
                StepKind.External => $"{method} {address}",
                _ when PythonNames.IsPython(Tag(StepTags.Class)) => PythonNames.Function(Tag(StepTags.Class)!, Tag(StepTags.Function)),
                _ => SecretMask.Text(span.Name)
            },
            Start = ToTime(span.StartTimeUnixNano),
            DurationMs = Math.Max(0, ((double)span.EndTimeUnixNano - span.StartTimeUnixNano) / 1_000_000),
            App = app,
            Class = Tag(StepTags.Class),
            Function = Tag(StepTags.Function),
            ParameterCount = int.TryParse(Tag(StepTags.ParameterCount), out var count) ? count : null,
            Method = method,
            Path = path,
            Route = Tag("http.route"),
            Address = address,
            Status = status,
            Failed = failed,
            Reason = failed ? NullIfEmpty(SecretMask.Text(span.Status?.Message ?? "")) : null,
            Input = Data(StepTags.Input),
            Output = Data(StepTags.Output) ?? Tag("db.query.text", "db.statement"),
            Interface = Tag(StepTags.Interface),
            File = Tag(StepTags.File),
            Worker = Tag(StepTags.Worker) is { } worker && Tag(StepTags.WorkerStep) is { } workerStep
                ? new WorkerInfo(worker, Tag(StepTags.WorkerFunction) ?? "ExecuteAsync", (Tag(StepTags.WorkerTakes) ?? "").Split('\n'), workerStep)
                {
                    StartedBy = Tag(StepTags.WorkerStartedBy), File = Tag(StepTags.WorkerFile)
                }
                : null
        };
    }

    public static LogLine ToLog(LogRecord log) => new(
        ToTime(log.TimeUnixNano != 0 ? log.TimeUnixNano : log.ObservedTimeUnixNano),
        log.SeverityNumber switch
        {
            >= SeverityNumber.Error => "error",
            >= SeverityNumber.Warn => "warning",
            _ => "info"
        },
        SecretMask.Text(ReadValue(log.Body) ?? ""),
        log.SpanId.IsEmpty ? null : ToHex(log.SpanId));

    public static string? AppName(OpenTelemetry.Proto.Resource.V1.Resource? resource) =>
        resource is null ? null : ReadTags(resource.Attributes).GetValueOrDefault("service.name");

    public static string ToHex(ByteString id) => Convert.ToHexStringLower(id.Span);

    private static Dictionary<string, string> ReadTags(IEnumerable<KeyValue> attributes)
    {
        var tags = new Dictionary<string, string>();
        foreach (var attribute in attributes)
        {
            if (ReadValue(attribute.Value) is not { } value)
                continue;

            // Data from our Recorder is JSON. It gets its own check in ToStep.
            tags[attribute.Key] = SecretMask.IsSecretName(attribute.Key) ? SecretMask.Hidden
                : attribute.Key is StepTags.Input or StepTags.Output ? value
                : SecretMask.Text(value);
        }
        return tags;
    }

    private static string? ReadValue(AnyValue? value) => value?.ValueCase switch
    {
        AnyValue.ValueOneofCase.StringValue => value.StringValue,
        AnyValue.ValueOneofCase.IntValue => value.IntValue.ToString(),
        AnyValue.ValueOneofCase.BoolValue => value.BoolValue ? "true" : "false",
        AnyValue.ValueOneofCase.DoubleValue => value.DoubleValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => null
    };

    // The part of a URL after ? may hold a token, so it is removed.
    private static string? ReadAddress(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var full) ? full.Authority + full.AbsolutePath : null;

    private static DateTime ToTime(ulong nanoseconds) => DateTime.UnixEpoch.AddTicks((long)(nanoseconds / 100));

    private static string? NullIfEmpty(string text) => text == "" ? null : text;
}
