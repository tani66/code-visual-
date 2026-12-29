using CodeVisual.Connector.Traces;
using Microsoft.AspNetCore.SignalR;

namespace CodeVisual.Connector.Live;

/// <summary>The website stays connected to this.</summary>
public class LiveHub : Hub;

/// <summary>Sends each request to the website as soon as it is done, without a page refresh.</summary>
internal class LiveSender(TraceStore store, IHubContext<LiveHub> hub) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (await timer.WaitForNextTickAsync(stopping))
        {
            foreach (var request in store.TakeReady(DateTime.UtcNow))
                await hub.Clients.All.SendAsync("request", request, stopping);
        }
    }
}
