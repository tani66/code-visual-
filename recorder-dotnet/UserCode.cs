using System.Reflection;
using Microsoft.Extensions.DependencyModel;

namespace CodeVisual.Recorder;

/// <summary>Tells whether a class belongs to the user's own project or to a library.</summary>
internal static class UserCode
{
    private static readonly HashSet<string> ProjectNames = FindProjectNames();

    public static bool Contains(Assembly assembly) =>
        assembly.GetName().Name is { } name && ProjectNames.Contains(name);

    private static HashSet<string> FindProjectNames()
    {
        // .deps.json says which dll is a project and which is a NuGet package.
        var names = DependencyContext.Default?.RuntimeLibraries
            .Where(library => library.Type == "project")
            .SelectMany(library => library.GetDefaultAssemblyNames(DependencyContext.Default))
            .Select(assembly => assembly.Name!)
            .ToHashSet() ?? [];

        if (Assembly.GetEntryAssembly()?.GetName().Name is { } app)
            names.Add(app);

        names.Remove(typeof(UserCode).Assembly.GetName().Name!);
        return names;
    }
}
