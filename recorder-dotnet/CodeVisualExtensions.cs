using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace CodeVisual.Recorder;

public static class CodeVisualExtensions
{
    // Send to the Connector every 0.2 seconds, on a separate thread, so the user's app never slows down.
    private const int SendEveryMilliseconds = 200;

    /// <summary>
    /// Adds the Recorder to the app. Call it in Program.cs right before builder.Build(),
    /// because it can only see services that were registered before it.
    /// Outside Development mode it does nothing.
    /// </summary>
    public static WebApplicationBuilder AddCodeVisual(
        this WebApplicationBuilder builder,
        Action<CodeVisualOptions>? configure = null)
    {
        builder.Services.AddCodeVisual(builder.Environment, configure);
        return builder;
    }

    internal static void AddCodeVisual(
        this IServiceCollection services, IHostEnvironment environment, Action<CodeVisualOptions>? configure = null)
    {
        // Already added in Program.cs? Then do not record everything twice.
        if (!environment.IsDevelopment() || services.Any(s => s.ServiceType == typeof(CodeVisualOptions)))
            return;

        var options = new CodeVisualOptions();
        configure?.Invoke(options);
        if (!options.ConnectorUrl.IsLoopback)
            throw new InvalidOperationException("Code Visual's ConnectorUrl must point to this computer, for example http://127.0.0.1:5100");

        services.WrapUserServices();
        services.WatchWorkers();
        services.AddSingleton(options);
        services.Configure<MvcOptions>(mvc => mvc.Filters.Add(new ControllerStepFilter()));
        services.AddHostedService(provider =>
            new Heartbeat(options, provider.GetRequiredService<IHostEnvironment>()));

        services.AddOpenTelemetry()
            .ConfigureResource(app => app.AddService(environment.ApplicationName))
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(StepTags.SourceName)
                    .AddAspNetCoreInstrumentation(o => o.Filter = http => options.ShouldRecord(http.Request))
                    .AddHttpClientInstrumentation()
                    .AddEntityFrameworkCoreInstrumentation()
                    // Order matters: mask first, then print or send.
                    .AddProcessor(new MaskStepProcessor());

                if (options.PrintToTerminal)
                    tracing.AddProcessor(new SimpleActivityExportProcessor(new TerminalStepExporter()));

                tracing.AddOtlpExporter(o =>
                {
                    SendTo(o, options, "/v1/traces");
                    o.BatchExportProcessorOptions = new() { ScheduledDelayMilliseconds = SendEveryMilliseconds };
                });
            });

        services.AddLogging(logging =>
        {
            logging.AddOpenTelemetry(logs =>
            {
                logs.IncludeFormattedMessage = true;
                logs.SetResourceBuilder(ResourceBuilder.CreateDefault().AddService(environment.ApplicationName));
                logs.AddProcessor(new MaskLogProcessor());
                logs.AddOtlpExporter((o, processor) =>
                {
                    SendTo(o, options, "/v1/logs");
                    processor.BatchExportProcessorOptions = new() { ScheduledDelayMilliseconds = SendEveryMilliseconds };
                });
            });
            // We only want logs from the user's app, not from .NET itself.
            logging.AddFilter<OpenTelemetryLoggerProvider>("Microsoft", LogLevel.None);
            logging.AddFilter<OpenTelemetryLoggerProvider>("System", LogLevel.None);
        });
    }

    private static void SendTo(OtlpExporterOptions exporter, CodeVisualOptions options, string path)
    {
        exporter.Endpoint = new Uri(options.ConnectorUrl, path);
        exporter.Protocol = OtlpExportProtocol.HttpProtobuf;
        exporter.TimeoutMilliseconds = 2000;
    }
}
