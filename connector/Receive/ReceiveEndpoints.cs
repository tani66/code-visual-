using CodeVisual.Connector.Live;
using CodeVisual.Connector.Traces;
using Google.Protobuf;
using OpenTelemetry.Proto.Collector.Logs.V1;
using OpenTelemetry.Proto.Collector.Trace.V1;

namespace CodeVisual.Connector.Receive;

/// <summary>The user's app sends its steps, logs and "I am running" messages here.</summary>
internal static class ReceiveEndpoints
{
    private const string Protobuf = "application/x-protobuf";

    public static void MapReceiveEndpoints(this WebApplication app)
    {
        app.MapPost("/v1/traces", (HttpRequest request, TraceStore store, AppStatus apps) =>
            Receive(request, ExportTraceServiceRequest.Parser, new ExportTraceServiceResponse(), message =>
            {
                foreach (var resource in message.ResourceSpans)
                {
                    var name = SpanReader.AppName(resource.Resource);
                    apps.Seen(name, folder: null);
                    foreach (var span in resource.ScopeSpans.SelectMany(s => s.Spans).Where(s => !s.TraceId.IsEmpty && !s.SpanId.IsEmpty))
                        store.AddStep(SpanReader.ToHex(span.TraceId), SpanReader.ToStep(span, name));
                }
            }));

        app.MapPost("/v1/logs", (HttpRequest request, TraceStore store) =>
            Receive(request, ExportLogsServiceRequest.Parser, new ExportLogsServiceResponse(), message =>
            {
                // A log without a trace id does not belong to any button.
                foreach (var log in message.ResourceLogs.SelectMany(r => r.ScopeLogs).SelectMany(s => s.LogRecords).Where(l => !l.TraceId.IsEmpty))
                    store.AddLog(SpanReader.ToHex(log.TraceId), SpanReader.ToLog(log));
            }));

        app.MapPost("/api/heartbeat", (HeartbeatMessage message, AppStatus apps) => apps.Seen(message.App, Path.TrimEndingDirectorySeparator(message.Folder)));
    }

    private static async Task<IResult> Receive<T>(HttpRequest request, MessageParser<T> parser, IMessage answer, Action<T> use)
        where T : IMessage<T>
    {
        if (request.ContentType?.StartsWith(Protobuf) != true)
            return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);

        using var body = new MemoryStream();
        await request.Body.CopyToAsync(body);
        body.Position = 0;

        T message;
        try
        {
            message = parser.ParseFrom(body);
        }
        catch (InvalidProtocolBufferException)
        {
            return Results.BadRequest();
        }

        use(message);
        return Results.Bytes(answer.ToByteArray(), Protobuf);
    }

    private record HeartbeatMessage(string App, string Folder);
}
