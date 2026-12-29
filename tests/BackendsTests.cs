using System.Net;
using System.Net.Sockets;
using CodeVisual.Connector.Code;
using CodeVisual.Connector.Live;
using CodeVisual.Connector.Run;

namespace CodeVisual.Tests;

public sealed class BackendsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("codevisual").FullName;
    private readonly AppStatus _apps = new();

    public void Dispose() => Directory.Delete(_root, true);

    private void Write(string path, string text)
    {
        var full = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private void WriteBackend(int port)
    {
        Write("api/Shop.Api.csproj", """<Project Sdk="Microsoft.NET.Sdk.Web" />""");
        Write("api/Properties/launchSettings.json", $$"""
            {
              // comments are allowed in this file
              "profiles": {
                "IIS Express": { "commandName": "IISExpress" },
                "http": {
                  "commandName": "Project",
                  "applicationUrl": "http://localhost:{{port}}",
                  "environmentVariables": { "DB_PASSWORD": "hunter2" }
                }
              }
            }
            """);
    }

    private Backends Open()
    {
        var project = new ProjectFolder();
        Assert.Null(project.Choose(_root));
        return new Backends(project, _apps, null!);
    }

    [Fact]
    public void Lists_only_web_projects_with_their_address()
    {
        WriteBackend(port: 1);
        Write("lib/Shop.Core.csproj", """<Project Sdk="Microsoft.NET.Sdk" />""");
        Write("ml/requirements.txt", "flask");
        Write("tool/CodeVisual.Connector.csproj", """<Project Sdk="Microsoft.NET.Sdk.Web" />""");

        var list = Open().Find();

        Assert.Equal(new Backend("api/Shop.Api.csproj", "Shop.Api", "http://localhost:1", "ready", null), Assert.Single(list.Backends));
        Assert.Equal(["Python"], list.OtherLanguages);
    }

    [Fact]
    public void A_backend_whose_port_is_in_use_is_busy_and_does_not_start()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        WriteBackend(port);
        var backends = Open();

        var backend = Assert.Single(backends.Find().Backends);

        Assert.Equal(("busy", port), (backend.State, backend.BusyPort));
        Assert.Contains(port.ToString(), backends.Run(backend.Path));
    }

    [Fact]
    public void A_backend_that_sends_signals_is_connected()
    {
        WriteBackend(port: 1);
        _apps.Seen("Shop.Api", Path.Combine(_root, "api"));

        Assert.Equal("connected", Assert.Single(Open().Find().Backends).State);
    }

    [Theory]
    [InlineData("lib/Shop.Core.csproj")]
    [InlineData("../other/Other.csproj")]
    [InlineData("C:\\Windows\\System32\\calc.exe")]
    public void Runs_nothing_that_is_not_in_the_list(string path)
    {
        WriteBackend(port: 1);
        Write("lib/Shop.Core.csproj", """<Project Sdk="Microsoft.NET.Sdk" />""");

        Assert.NotNull(Open().Run(path));
    }
}
