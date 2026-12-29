using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using CodeVisual.Recorder;
using Microsoft.Extensions.Hosting;

/// <summary>
/// Adds the Recorder to an app from outside, without changing any of its files.
/// .NET runs this before the app's own Program.cs when DOTNET_STARTUP_HOOKS points to our dll.
/// .NET requires exactly this class name, with no namespace.
/// </summary>
internal class StartupHook
{
    public static void Initialize()
    {
        // Programs started by the app should not get the Recorder too.
        Environment.SetEnvironmentVariable("DOTNET_STARTUP_HOOKS", null);

        // The app does not know our dlls, so tell .NET to look for them next to this one.
        var folder = Path.GetDirectoryName(typeof(StartupHook).Assembly.Location)!;
        AssemblyLoadContext.Default.Resolving += (context, name) =>
        {
            var file = Path.Combine(folder, name.Name + ".dll");
            return File.Exists(file) ? context.LoadFromAssemblyPath(file) : null;
        };

        WaitForApp();
    }

    // Kept separate, so .NET only loads the types used here after the lookup above is in place.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void WaitForApp() => DiagnosticListener.AllListeners.Subscribe(new HostingWatcher());

    private class HostingWatcher : IObserver<DiagnosticListener>, IObserver<KeyValuePair<string, object?>>
    {
        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name == "Microsoft.Extensions.Hosting")
                listener.Subscribe(this);
        }

        // .NET sends "HostBuilding" inside builder.Build(), after the app has registered all its services.
        public void OnNext(KeyValuePair<string, object?> message)
        {
            if (message is not { Key: "HostBuilding", Value: IHostBuilder host })
                return;

            host.ConfigureServices((app, services) =>
            {
                services.AddCodeVisual(app.HostingEnvironment);
                Console.WriteLine(app.HostingEnvironment.IsDevelopment()
                    ? "Code Visual is recording this app."
                    : "Code Visual is off, because this app is not in Development mode.");
            });
        }

        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }
}
