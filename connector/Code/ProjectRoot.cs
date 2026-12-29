namespace CodeVisual.Connector.Code;

/// <summary>Finds the whole project from the folder of a running app.</summary>
internal static class ProjectRoot
{
    /// <summary>
    /// A big project has a solution file above the app, with more code beside it. Then the whole Git folder is suggested.
    /// A small app with no solution file is suggested as it is.
    /// </summary>
    public static string Find(string appFolder)
    {
        var solution = Parents(appFolder).FirstOrDefault(f => f.EnumerateFiles("*.sln*").Any(s => s.Extension is ".sln" or ".slnx"));
        if (solution is null)
            return IsPythonPart(appFolder) ? Path.GetDirectoryName(appFolder)! : appFolder;

        // In a Git worktree .git is a file, not a folder.
        return Parents(solution.FullName).FirstOrDefault(f => Path.Exists(Path.Combine(f.FullName, ".git")))?.FullName ?? solution.FullName;
    }

    /// <summary>A Python backend often lies in "backend", right beside the frontend. Then the folder around both is the project.</summary>
    private static bool IsPythonPart(string appFolder) =>
        Path.GetDirectoryName(appFolder) is { } around && Path.Exists(Path.Combine(around, ".git")) && !Path.Exists(Path.Combine(appFolder, ".git"))
        && Directory.EnumerateFiles(appFolder, "*.py").Concat(Directory.EnumerateFiles(appFolder, "requirements.txt")).Any();

    private static IEnumerable<DirectoryInfo> Parents(string folder)
    {
        for (var current = new DirectoryInfo(folder); current is { Exists: true }; current = current.Parent)
            yield return current;
    }
}
