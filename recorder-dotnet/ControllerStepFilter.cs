using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace CodeVisual.Recorder;

/// <summary>
/// OpenTelemetry only reports the API call, not the controller's name.
/// This filter runs around every controller function and records its real name, input and output.
/// </summary>
internal class ControllerStepFilter : IAsyncResourceFilter, IAsyncActionFilter, IOrderedFilter
{
    // Run first, so requests with invalid data (400) are recorded too.
    public int Order => int.MinValue;

    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        if (context.ActionDescriptor is not ControllerActionDescriptor action)
        {
            await next();
            return;
        }

        using var step = StepTags.Source.StartActivity($"{action.ControllerTypeInfo.Name}.{action.MethodInfo.Name}");
        step?.SetFunction("controller", action.MethodInfo);
        context.HttpContext.Items[typeof(ControllerStepFilter)] = step;

        var result = await next();
        if (step is null)
            return;

        if (result.Exception is { } error && !result.ExceptionHandled)
        {
            step.SetFailed(error);
            return;
        }

        // ProblemDetails is .NET's own error format. Its reason is recorded separately below.
        if (result.Result is ObjectResult { Value: not ProblemDetails } answer)
            step.SetTag(StepTags.Output, DataDescriber.Value(answer.Value));

        if (result.Result is IStatusCodeActionResult { StatusCode: >= 400 and var status })
            step.SetStatus(ActivityStatusCode.Error, WrongData(result.ModelState) ?? $"The controller returned {status} itself");
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (context.HttpContext.Items[typeof(ControllerStepFilter)] is Activity step
            && context.ActionDescriptor is ControllerActionDescriptor action)
        {
            var parameters = action.MethodInfo.GetParameters();
            var values = parameters.Select(p => context.ActionArguments.TryGetValue(p.Name ?? "", out var value) ? value : null).ToArray();
            step.SetTag(StepTags.Input, DataDescriber.Arguments(parameters, values));
        }

        await next();
    }

    private static string? WrongData(ModelStateDictionary state)
    {
        if (state.IsValid)
            return null;

        var problems = state
            .Where(field => field.Value?.Errors.Count > 0)
            .Select(field => SecretMask.IsSecretName(field.Key)
                ? $"{field.Key}: is not valid"
                : $"{field.Key}: {SecretMask.Text(field.Value!.Errors[0].ErrorMessage)}");
        return string.Join("; ", problems);
    }
}
