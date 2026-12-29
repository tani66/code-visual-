using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace CodeVisual.Recorder;

/// <summary>
/// Follows the background workers of the user's app: the work that goes on after a click is answered.
/// Everything a worker does gets one shared trace, and every step in it carries the worker's name.
/// </summary>
internal static class WorkerWatching
{
    private record Worker(string Name, string Function, string Takes, string StepId);

    private static readonly ConcurrentDictionary<ActivityTraceId, Worker> Workers = new();

    public static void WatchWorkers(this IServiceCollection services)
    {
        var count = services.Count;
        for (var i = 0; i < count; i++)
        {
            var original = services[i];
            if (original.ServiceType != typeof(IHostedService) || original.IsKeyedService
                || (original.ImplementationType is { } type && !UserCode.Contains(type.Assembly)))
                continue;

            if (original.ImplementationInstance is IHostedService instance)
            {
                services[i] = ServiceDescriptor.Singleton(Watch(instance));
                continue;
            }

            // The real worker is kept under a private key, so .NET still creates and disposes it as before.
            var key = new object();
            services.Add(original.ImplementationFactory is { } factory
                ? new ServiceDescriptor(typeof(IHostedService), key, (provider, _) => factory(provider), original.Lifetime)
                : new ServiceDescriptor(typeof(IHostedService), key, original.ImplementationType!, original.Lifetime));
            services[i] = new ServiceDescriptor(typeof(IHostedService), provider => Watch(provider.GetRequiredKeyedService<IHostedService>(key)), original.Lifetime);
        }
    }

    /// <summary>Writes on a step which worker did it. Steps of a click stay as they are.</summary>
    public static void Mark(Activity step)
    {
        if (!Workers.TryGetValue(step.TraceId, out var worker))
            return;
        step.SetTag(StepTags.Worker, worker.Name);
        step.SetTag(StepTags.WorkerFunction, worker.Function);
        step.SetTag(StepTags.WorkerTakes, worker.Takes);
        step.SetTag(StepTags.WorkerStep, worker.StepId);
    }

    internal static IHostedService Watch(IHostedService real) => real switch
    {
        _ when !UserCode.Contains(real.GetType().Assembly) => real,
        // .NET calls more functions on these, so they stay as they are.
        IHostedLifecycleService => real,
        BackgroundService background => new WatchedBackground(background),
        _ => new Watched(real)
    };

    /// <summary>Starts the worker inside its own trace. .NET carries that along into everything the worker does later.</summary>
    private static Task Start(IHostedService real, string function, CancellationToken cancel)
    {
        var before = Activity.Current;
        Activity.Current = null;
        var trace = new Activity("worker").SetIdFormat(ActivityIdFormat.W3C);
        trace.ActivityTraceFlags = ActivityTraceFlags.Recorded;
        trace.Start();

        var type = real.GetType();
        var takes = type.GetConstructors().SelectMany(c => c.GetParameters()).Select(p => p.ParameterType.FullName).OfType<string>().Distinct();
        Workers[trace.TraceId] = new Worker(type.FullName!, function, string.Join('\n', takes), trace.SpanId.ToHexString());
        try
        {
            return real.StartAsync(cancel);
        }
        finally
        {
            Activity.Current = before;
        }
    }

    private class Watched(IHostedService real) : IHostedService
    {
        public Task StartAsync(CancellationToken cancel) => Start(real, nameof(StartAsync), cancel);
        public Task StopAsync(CancellationToken cancel) => real.StopAsync(cancel);
    }

    /// <summary>.NET stops the app when a BackgroundService crashes. It learns that from ExecuteTask, so it gets the real one.</summary>
    private class WatchedBackground(BackgroundService real) : BackgroundService
    {
        public override Task? ExecuteTask => real.ExecuteTask;
        public override Task StartAsync(CancellationToken cancel) => Start(real, nameof(ExecuteAsync), cancel);
        public override Task StopAsync(CancellationToken cancel) => real.StopAsync(cancel);
        protected override Task ExecuteAsync(CancellationToken cancel) => Task.CompletedTask;

        // The real worker is disposed by .NET itself.
        public override void Dispose() => GC.SuppressFinalize(this);
    }
}
