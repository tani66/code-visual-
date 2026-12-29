using System.Diagnostics;
using System.Text;
using System.Text.Json;
using CodeVisual.Connector.Code;

namespace CodeVisual.Connector.Python;

/// <summary>A backend in a Python file and how it starts. Folder is where it runs, Kind is "django", "script", "app" or "factory".</summary>
internal record PythonApp(string Kind, string Framework, string Folder, int Port, string Name);

/// <summary>What was found in one Python file. Code is the file in the form of C#, only for reading. It is never run or shown.</summary>
internal record PythonFile(string Code, PythonApp? App);

/// <summary>
/// Python can read its own language best, so a small script (read_python.py) does it. It only reads the files and never runs them.
/// Without Python on this computer the files simply have no explanation.
/// </summary>
internal static class PythonReader
{
    private const int FilesPerProgram = 150;
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(40);
    private static readonly string Script = Path.Combine(AppContext.BaseDirectory, "Python", "read_python.py");
    private static readonly JsonSerializerOptions Names = new() { PropertyNameCaseInsensitive = true };

    // "py" is the starter that comes with Python on Windows. It knows the newest version.
    private static readonly string[][] Starters = [["py", "-3"], ["python"], ["python3"]];
    private static string[]? _starter;

    /// <summary>One answer for each file, in the same order. Null where the file could not be read.</summary>
    public static PythonFile?[] Read(IReadOnlyList<string> files, IReadOnlyCollection<string> modules)
    {
        if (files.Count == 0 || (_starter ??= FindStarter()) is not { } starter)
            return new PythonFile?[files.Count];

        var parts = files.Chunk(FilesPerProgram).ToList();
        var answers = new PythonFile?[parts.Count][];
        Parallel.For(0, parts.Count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => answers[i] = Ask(starter, parts[i], modules));
        return answers.SelectMany(a => a).ToArray();
    }

    private static PythonFile?[] Ask(string[] starter, string[] files, IReadOnlyCollection<string> modules)
    {
        var question = JsonSerializer.Serialize(new { files, modules });
        try
        {
            if (Run(starter, [Script], question) is { } text && JsonSerializer.Deserialize<PythonFile?[]>(text, Names) is { } answers && answers.Length == files.Length)
                return answers;
        }
        catch (JsonException)
        {
            // Treated as "could not be read" below.
        }
        return new PythonFile?[files.Length];
    }

    private static string[]? FindStarter() => Starters.FirstOrDefault(s => Run(s, ["-c", "import sys; print(sys.version_info >= (3, 8))"], "")?.Trim() == "True");

    /// <summary>What the program wrote, or null if it did not work.</summary>
    private static string? Run(string[] starter, string[] arguments, string input)
    {
        var info = new ProcessStartInfo(starter[0])
        {
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, UseShellExecute = false,
            StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
            // Python also looks for its own files in the current folder. That must never be the user's project.
            WorkingDirectory = AppContext.BaseDirectory
        };
        // -I: no settings from outside. -B: write no files. -X utf8: the same letters on every computer.
        foreach (var argument in starter.Skip(1).Concat(["-I", "-B", "-X", "utf8"]).Concat(arguments))
            info.ArgumentList.Add(argument);

        try
        {
            using var process = Process.Start(info)!;
            var output = process.StandardOutput.ReadToEndAsync();
            var errors = process.StandardError.ReadToEndAsync();
            process.StandardInput.Write(input);
            process.StandardInput.Close();
            if (!process.WaitForExit(LongestWait))
            {
                process.Kill(entireProcessTree: true);
                return null;
            }
            errors.Wait();
            return process.ExitCode == 0 ? output.Result : null;
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            return null;
        }
    }
}
