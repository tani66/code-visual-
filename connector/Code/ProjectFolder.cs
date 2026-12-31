using CodeVisual.Connector.Python;
using CodeVisual.Connector.Traces;
using CodeVisual.Recorder;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CodeVisual.Connector.Code;

/// <summary>One file in the chosen folder. The path is relative to it, for example "Services/OrderService.cs".</summary>
internal record ProjectFile(string Path, string FullPath, DateTime Changed, bool Secret, CodeFile? Code)
{
    /// <summary>Only for Python files.</summary>
    public PythonFile? Python { get; init; }
}

/// <summary>
/// The folder the user chose. Only reads, never writes.
/// Files are only opened from this list, so a file outside the folder cannot be requested at all.
/// </summary>
internal class ProjectFolder
{
    private const int MaxFiles = 20_000;
    private const long MaxFileSize = 1_000_000;
    private static readonly TimeSpan ListAge = TimeSpan.FromSeconds(3);

    private static readonly HashSet<string> SkipFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "node_modules", ".git", ".vs", ".vscode", ".idea", "dist", "build", "coverage", "packages", "TestResults",
        "__pycache__", "venv", ".venv", "site-packages", ".tox", ".nox", ".mypy_cache", ".pytest_cache", ".ruff_cache", ".ipynb_checkpoints"
    };

    private readonly Lock _lock = new();
    private Dictionary<string, ProjectFile> _files = [];
    private DateTime _listedAt;

    public string? Root { get; private set; }

    /// <summary>Returns the reason if the folder is not usable, or null if it is fine.</summary>
    public string? Choose(string path)
    {
        path = path.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(path) || path.StartsWith(@"\\") || path.StartsWith("//"))
            return "Enter the full folder path, for example C:\\Users\\name\\project";

        path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (!Directory.Exists(path))
            return "This folder was not found. Check the path.";
        if (Path.GetPathRoot(path) == path || path.Equals(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), StringComparison.OrdinalIgnoreCase))
            return "This folder is too big. Choose only your project's folder.";

        lock (_lock)
        {
            Root = path;
            _files = [];
            _listedAt = default;
        }
        return null;
    }

    /// <summary>Forgets the folder. Nothing in it is changed.</summary>
    public void Disconnect()
    {
        lock (_lock)
        {
            Root = null;
            _files = [];
        }
    }

    public IReadOnlyCollection<ProjectFile> Files()
    {
        lock (_lock)
        {
            if (Root is not null && DateTime.UtcNow - _listedAt > ListAge)
            {
                var fresh = new Dictionary<string, ProjectFile>(StringComparer.OrdinalIgnoreCase);
                List(new DirectoryInfo(Root), fresh);
                ReadPython(fresh);
                _files = fresh;
                _listedAt = DateTime.UtcNow;
            }
            return _files.Values;
        }
    }

    public ProjectFile? Find(string path)
    {
        Files();
        lock (_lock)
            return _files.GetValueOrDefault(path);
    }

    /// <summary>The file's lines with secrets masked, or null for a secret file.</summary>
    public string[]? ReadLines(ProjectFile file)
    {
        if (file.Secret || new FileInfo(file.FullPath) is not { Exists: true, Length: <= MaxFileSize })
            return null;

        return File.ReadAllLines(file.FullPath).Select(SecretMask.Code).ToArray();
    }

    /// <summary>The file as a tree of code, or null if it is not code. The line numbers are those of the real file.</summary>
    public SyntaxNode? ReadTree(ProjectFile file)
    {
        var lines = file.Python is { } python ? python.Code.Split('\n').Select(SecretMask.Code) : file.Code is null ? null : ReadLines(file);
        return lines is null ? null : CSharpSyntaxTree.ParseText(string.Join('\n', lines)).GetRoot();
    }

    /// <summary>The functions in the code that a step can be. More than one means that it is not clear which one ran.</summary>
    public IReadOnlyList<(ProjectFile File, FunctionInfo Function)> FindFunctions(RawStep step)
    {
        var matches = Files().Where(f => f.Code is not null)
            .SelectMany(f => f.Code!.Functions.Where(x => x.Name == step.Function && IsSame(f, x.Class, step)).Select(x => (File: f, Function: x)))
            .ToList();

        // If two functions share a name, tell them apart by the number of parameters.
        return matches.Count > 1 && matches.Where(m => m.Function.ParameterCount == step.ParameterCount).ToList() is { Count: > 0 } sameCount ? sameCount : matches;
    }

    /// <summary>The class a step ran in, or the file if it is Python code without a class.</summary>
    public (ProjectFile File, ClassInfo Class)? FindClass(RawStep step) => Files().Where(f => f.Code is not null)
        .SelectMany(f => f.Code!.Classes.Where(c => IsSame(f, c.FullName, step)).Select(c => ((ProjectFile, ClassInfo)?)(f, c)))
        .FirstOrDefault();

    // A Python app only knows the way from its own folder, so the full path of the file decides.
    private static bool IsSame(ProjectFile file, string className, RawStep step) => step.File is null
        ? className == step.Class
        : file.FullPath.Equals(step.File, StringComparison.OrdinalIgnoreCase) && PythonNames.ClassPart(className) == PythonNames.ClassPart(step.Class ?? "");

    private void ReadPython(Dictionary<string, ProjectFile> files)
    {
        var all = files.Values.Where(f => f.Path.EndsWith(".py", StringComparison.OrdinalIgnoreCase)).ToList();
        // A file that did not change was read before.
        var changed = all.Where(f => !f.Secret && !ReferenceEquals(_files.GetValueOrDefault(f.Path), f) && new FileInfo(f.FullPath) is { Exists: true, Length: <= MaxFileSize }).ToList();
        var modules = all.SelectMany(f => f.Path[..^3].Split('/')).ToHashSet();
        foreach (var (file, python) in changed.Zip(PythonReader.Read(changed.Select(f => f.FullPath).ToList(), modules)))
        {
            if (python is not null)
                files[file.Path] = file with { Python = python, Code = CodeFile.Read(python.Code, file.Path) };
        }
    }

    private void List(DirectoryInfo folder, Dictionary<string, ProjectFile> found)
    {
        FileSystemInfo[] items;
        try
        {
            items = folder.GetFileSystemInfos();
        }
        catch (Exception error) when (error is UnauthorizedAccessException or IOException)
        {
            return;
        }

        foreach (var item in items)
        {
            // A link may lead outside the folder, so it is not followed.
            if (found.Count >= MaxFiles || item.LinkTarget is not null)
                continue;

            if (item is DirectoryInfo inner)
            {
                // A Python environment can have any name, but it always has this file.
                if (!SkipFolders.Contains(inner.Name) && !System.IO.File.Exists(Path.Combine(inner.FullName, "pyvenv.cfg")))
                    List(inner, found);
                continue;
            }

            var path = Path.GetRelativePath(Root!, item.FullName).Replace('\\', '/');
            found[path] = _files.TryGetValue(path, out var old) && old.Changed == item.LastWriteTimeUtc
                ? old
                : ReadFile(path, (FileInfo)item);
        }
    }

    private static ProjectFile ReadFile(string path, FileInfo file)
    {
        CodeFile? csharp = null;
        if (file.Extension.Equals(".cs", StringComparison.OrdinalIgnoreCase) && file.Length <= MaxFileSize)
        {
            try
            {
                csharp = CodeFile.Read(File.ReadAllText(file.FullName));
            }
            catch (IOException)
            {
                // The editor is probably saving the file. We will get it next time.
            }
        }
        return new ProjectFile(path, file.FullName, file.LastWriteTimeUtc, SecretFiles.IsSecret(file.Name), csharp);
    }
}
