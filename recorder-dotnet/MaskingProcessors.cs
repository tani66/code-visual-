using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace CodeVisual.Recorder;

/// <summary>Final check on every step before it is sent, so no secret leaves the app.</summary>
internal class MaskStepProcessor : BaseProcessor<Activity>
{
    public override void OnEnd(Activity step)
    {
        WorkerWatching.Mark(step);

        foreach (var (name, value) in step.TagObjects.ToList())
        {
            if (name is StepTags.Input or StepTags.Output)
            {
                if (value is string data)
                    step.SetTag(name, SecretMask.Data(data, step.GetTagItem(StepTags.Class) as string, step.GetTagItem(StepTags.Function) as string));
            }
            else if (name == "url.query")
                step.SetTag(name, null);
            else if (SecretMask.IsSecretName(name))
                step.SetTag(name, SecretMask.Hidden);
            else if (value is string text)
                step.SetTag(name, SecretMask.Text(text));
        }

        if (step.StatusDescription is { } reason)
            step.SetStatus(step.Status, SecretMask.Text(reason));
    }
}

/// <summary>Masks secrets in every log line before it is sent.</summary>
internal class MaskLogProcessor : BaseProcessor<LogRecord>
{
    public override void OnEnd(LogRecord log)
    {
        var message = log.FormattedMessage ?? log.Body ?? "";

        // For a log like "User {Password}" the value is also inside the message, so remove it there too.
        foreach (var (name, value) in log.Attributes ?? [])
        {
            if (SecretMask.IsSecretName(name) && value?.ToString() is { Length: > 0 } secret)
                message = message.Replace(secret, SecretMask.Hidden);
        }

        if (log.Exception is { } error)
            message += $" ({error.GetType().Name}: {error.Message})";

        log.FormattedMessage = SecretMask.Text(message);
        log.Body = log.FormattedMessage;
        log.Attributes = null;
        log.Exception = null;
    }
}
