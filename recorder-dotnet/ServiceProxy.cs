using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace CodeVisual.Recorder;

/// <summary>
/// Stands in front of the real service. Records every function call, then passes it on to the real service.
/// </summary>
public class ServiceProxy : DispatchProxy
{
    private static readonly MethodInfo WatchTaskMethod = Find(nameof(WatchTask));
    private static readonly MethodInfo WatchValueTaskMethod = Find(nameof(WatchValueTask));
    private static readonly MethodInfo WatchStreamMethod = Find(nameof(WatchStream));
    private static readonly ConcurrentDictionary<(Type, MethodInfo), MethodInfo> RealMethods = new();

    private object _real = null!;

    internal static object Wrap(Type serviceType, object real)
    {
        var proxy = Create(serviceType, typeof(ServiceProxy));
        ((ServiceProxy)proxy)._real = real;
        return SpanProxy.IsNeeded(serviceType) ? SpanProxy.Wrap(serviceType, real, proxy) : proxy;
    }

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        if (BeginStep(_real, method!, args) is not { } step)
            return CallReal(method!, args);

        object? result;
        try
        {
            result = CallReal(method!, args);
        }
        catch (Exception error)
        {
            FailStep(step, error);
            throw;
        }
        return EndStep(step, method!.ReturnType, result);
    }

    /// <summary>Null if this call is not worth recording.</summary>
    internal static Activity? BeginStep(object real, MethodInfo method, object?[]? args)
    {
        // Nothing we follow is running, or this is just a property or Dispose.
        if (Activity.Current is null || method.IsSpecialName || method.DeclaringType == typeof(IDisposable)
            || method.DeclaringType == typeof(IAsyncDisposable))
            return null;

        var realMethod = FindRealMethod(real, method);
        var step = StepTags.Source.StartActivity($"{realMethod.DeclaringType!.Name}.{method.Name}");
        if (step is null)
            return null;

        step.SetFunction("service", realMethod);
        step.SetTag(StepTags.Interface, method.DeclaringType!.FullName);
        step.SetTag(StepTags.Input, DataDescriber.Arguments(realMethod.GetParameters(), args));
        return step;
    }

    internal static void FailStep(Activity? step, Exception error)
    {
        step?.SetFailed(error);
        step?.Dispose();
    }

    /// <summary>Records the result and gives it back. If the work is still running, the step ends when the work ends.</summary>
    internal static object? EndStep(Activity? step, Type returns, object? result)
    {
        if (step is null)
            return result;

        var generic = returns.IsGenericType ? returns.GetGenericTypeDefinition() : null;
        var watch = result is null ? null
            : generic == typeof(IAsyncEnumerable<>) ? WatchStreamMethod
            : generic == typeof(ValueTask<>) ? WatchValueTaskMethod
            : generic is not null && result is Task ? WatchTaskMethod
            : null;
        if (watch is not null || result is Task or ValueTask)
        {
            // The work is still running. Set Current back to the parent, so the next step is not counted as inside this one.
            Activity.Current = step.Parent;

            if (watch is not null)
                return watch.MakeGenericMethod(returns.GetGenericArguments()[0]).Invoke(null, watch == WatchStreamMethod ? [result, step, CancellationToken.None] : [result, step]);
            return result is Task task ? WatchPlainTask(task, step) : new ValueTask(WatchPlainTask(((ValueTask)result!).AsTask(), step));
        }

        if (returns != typeof(void))
            step.SetTag(StepTags.Output, DataDescriber.Value(result));
        step.Dispose();
        return result;
    }

    internal static string Size(int count) => $"({count} in total)";

    private object? CallReal(MethodInfo method, object?[]? args) =>
        method.Invoke(_real, BindingFlags.DoNotWrapExceptions, null, args, null);

    // Find the real class behind the interface function. The file and line come from it.
    private static MethodInfo FindRealMethod(object real, MethodInfo method)
    {
        var definition = method.IsGenericMethod ? method.GetGenericMethodDefinition() : method;
        return RealMethods.GetOrAdd((real.GetType(), definition), key =>
        {
            var map = key.Item1.GetInterfaceMap(key.Item2.DeclaringType!);
            var index = Array.IndexOf(map.InterfaceMethods, key.Item2);
            return index < 0 ? key.Item2 : map.TargetMethods[index];
        });
    }

    private static async Task WatchPlainTask(Task task, Activity step)
    {
        using (step)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (Exception error)
            {
                step.SetFailed(error);
                throw;
            }
        }
    }

    private static async Task<T> WatchTask<T>(Task<T> task, Activity step)
    {
        using (step)
        {
            try
            {
                var result = await task.ConfigureAwait(false);
                step.SetTag(StepTags.Output, DataDescriber.Value(result));
                return result;
            }
            catch (Exception error)
            {
                step.SetFailed(error);
                throw;
            }
        }
    }

    /// <summary>A function that gives its results one by one, such as page after page. The step ends with the last one.</summary>
    private static async IAsyncEnumerable<T> WatchStream<T>(IAsyncEnumerable<T> stream, Activity step, [EnumeratorCancellation] CancellationToken cancel = default)
    {
        using (step)
        {
            var count = 0;
            await using var items = stream.GetAsyncEnumerator(cancel);
            while (true)
            {
                try
                {
                    if (!await items.MoveNextAsync().ConfigureAwait(false))
                        break;
                }
                catch (Exception error)
                {
                    step.SetFailed(error);
                    throw;
                }
                count++;
                yield return items.Current;
            }
            step.SetTag(StepTags.Output, $"[\"... {count} in total\"]");
        }
    }

    private static ValueTask<T> WatchValueTask<T>(ValueTask<T> task, Activity step) => new(WatchTask(task.AsTask(), step));

    private static MethodInfo Find(string name) =>
        typeof(ServiceProxy).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!;
}
