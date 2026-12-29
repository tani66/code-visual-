using System.Diagnostics;

namespace CodeVisual.Connector.Run;

/// <summary>Opens the normal Windows folder window. A web page cannot do this and still get the full path.</summary>
internal static class FolderPicker
{
    private const string Script = """
        Add-Type -AssemblyName System.Windows.Forms
        [Console]::OutputEncoding = [Text.Encoding]::UTF8
        $front = New-Object System.Windows.Forms.Form -Property @{ TopMost = $true; ShowInTaskbar = $false; Opacity = 0; StartPosition = 'CenterScreen' }
        $front.Show(); $front.Activate()
        $window = New-Object System.Windows.Forms.FolderBrowserDialog -Property @{ Description = 'Choose your project folder'; ShowNewFolderButton = $false }
        if ($window.ShowDialog($front) -eq 'OK') { [Console]::Write($window.SelectedPath) }
        $front.Close()
        """;

    /// <summary>The chosen path, or null if the user closed the window.</summary>
    public static async Task<string?> AskAsync(CancellationToken cancel)
    {
        var start = new ProcessStartInfo("powershell.exe")
        {
            RedirectStandardOutput = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            CreateNoWindow = true
        };
        foreach (var argument in new[] { "-NoProfile", "-STA", "-Command", Script })
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        try
        {
            var path = await process.StandardOutput.ReadToEndAsync(cancel);
            return string.IsNullOrWhiteSpace(path) ? null : path.Trim('\uFEFF', ' ', '\r', '\n');
        }
        catch (OperationCanceledException)
        {
            process.Kill();
            throw;
        }
    }
}
