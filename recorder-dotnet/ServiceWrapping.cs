using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;

namespace CodeVisual.Recorder;

/// <summary>Puts a ServiceProxy in front of every service the user registered by interface.</summary>
internal static class ServiceWrapping
{
    public static void WrapUserServices(this IServiceCollection services)
    {
        var count = services.Count;
        for (var i = 0; i < count; i++)
        {
            var original = services[i];
            var type = original.ServiceType;

            if (original.IsKeyedService || !type.IsInterface || type.IsGenericTypeDefinition
                || !UserCode.Contains(type.Assembly) || !CanWrap(type))
                continue;

            if (original.ImplementationInstance is { } instance)
            {
                services[i] = new ServiceDescriptor(type, ServiceProxy.Wrap(type, instance));
                continue;
            }

            // The real service is kept under a private key, so .NET still creates and disposes it as before.
            var key = new object();
            services.Add(original.ImplementationFactory is { } factory
                ? new ServiceDescriptor(type, key, (provider, _) => factory(provider), original.Lifetime)
                : new ServiceDescriptor(type, key, original.ImplementationType!, original.Lifetime));

            services[i] = new ServiceDescriptor(
                type,
                provider => ServiceProxy.Wrap(type, provider.GetRequiredKeyedService(type, key)),
                original.Lifetime);
        }
    }

    // Some special interfaces cannot have a proxy. Leave them alone, so the app does not break.
    // Some proxies are built without an error and only break when they are called, so every function is prepared here once.
    internal static bool CanWrap(Type type)
    {
        try
        {
            object proxy = DispatchProxy.Create(type, typeof(ServiceProxy));
            if (SpanProxy.IsNeeded(type))
                proxy = SpanProxy.Wrap(type, null!, proxy);

            foreach (var function in proxy.GetType().GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (!function.IsGenericMethodDefinition)
                    RuntimeHelpers.PrepareMethod(function.MethodHandle);
            }
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}
