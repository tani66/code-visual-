using System.Net.Http.Json;
using Microsoft.Extensions.Hosting;
using OpenTelemetry;

namespace CodeVisual.Recorder;

/// <summary>Tells the Connector every 3 seconds that the app is running. This is what shows "Connected".</summary>
internal class Heartbeat(CodeVisualOptions options, IHostEnvironment environment) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        // This call is not part of the user's app, so do not record it.
        using var quiet = SuppressInstrumentationScope.Begin();
        using var http = new HttpClient { BaseAddress = options.ConnectorUrl, Timeout = TimeSpan.FromSeconds(2) };
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(3));

        try
        {
            do
            {
                try
                {
                    await http.PostAsJsonAsync("/api/heartbeat",
                        new { app = environment.ApplicationName, folder = environment.ContentRootPath }, stopping);
                }
                catch (Exception error) when (error is HttpRequestException or TaskCanceledException && !stopping.IsCancellationRequested)
                {
                    // The Connector is not running yet. Try again next time.
                }
            } while (await timer.WaitForNextTickAsync(stopping));
        }
        catch (OperationCanceledException)
        {
            // The app is shutting down.
        }
    }
}
