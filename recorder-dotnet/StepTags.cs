using System.Diagnostics;

namespace CodeVisual.Recorder;

/// <summary>Names the Recorder writes on every step. The Connector reads them by the same names.</summary>
internal static class StepTags
{
    public const string SourceName = "CodeVisual.Recorder";
    public static readonly ActivitySource Source = new(SourceName);

    public const string Kind = "codevisual.kind";
    public const string Class = "codevisual.class";
    public const string Function = "codevisual.function";
    public const string ParameterCount = "codevisual.parameter_count";
    public const string Input = "codevisual.input";
    public const string Output = "codevisual.output";

    /// <summary>The interface a service was called by, such as "Shop.IOrderQueue".</summary>
    public const string Interface = "codevisual.interface";

    /// <summary>The full path of the code file. Python has no other name that is always clear. .NET does not send it.</summary>
    public const string File = "codevisual.file";

    // Written on every step that a background worker does by itself.
    public const string Worker = "codevisual.worker";
    public const string WorkerFunction = "codevisual.worker_function";
    /// <summary>The types the worker is given, one per line. A queue among them shows which click gave it work.</summary>
    public const string WorkerTakes = "codevisual.worker_takes";
    /// <summary>The id that steps started by the worker itself have as their parent.</summary>
    public const string WorkerStep = "codevisual.worker_step";
    /// <summary>The trace id of the click that started this work, if that is known for sure.</summary>
    public const string WorkerStartedBy = "codevisual.worker_started_by";
    public const string WorkerFile = "codevisual.worker_file";

    public static void SetFunction(this Activity step, string kind, System.Reflection.MethodInfo method)
    {
        var type = method.DeclaringType!;
        if (type.IsConstructedGenericType)
            type = type.GetGenericTypeDefinition();

        step.SetTag(Kind, kind);
        step.SetTag(Class, type.FullName);
        // An explicit interface function is named like "IOrders.Save". We only need the last part.
        step.SetTag(Function, method.Name[(method.Name.LastIndexOf('.') + 1)..]);
        step.SetTag(ParameterCount, method.GetParameters().Length);
    }

    public static void SetFailed(this Activity step, Exception error) =>
        step.SetStatus(ActivityStatusCode.Error, SecretMask.Text($"{error.GetType().Name}: {error.Message}"));
}
