using System.Text.Json;
using CodeVisual.Connector.Code;
using CodeVisual.Connector.Explain;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;

namespace CodeVisual.Tests;

public sealed class OllamaTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("codevisual").FullName;
    private static readonly CodeView Code = new(true, null, "a.cs", "a.cs", 1, null, [new CodeLine(1, "void Go() { }")]);

    public void Dispose() => Directory.Delete(_folder, true);

    private OllamaExplainer Create(string url) => new(
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Ollama:Url"] = url, ["Ollama:Model"] = "m" }).Build(),
        new TestEnvironment(_folder));

    [Fact]
    public async Task Asks_once_then_answers_from_the_file()
    {
        var asked = 0;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var fake = builder.Build();
        fake.MapGet("/api/tags", () => new { models = new[] { new { name = "m" } } });
        fake.MapPost("/api/generate", (JsonElement body) =>
        {
            asked++;
            Assert.Contains("void Go()", body.GetProperty("prompt").GetString());
            return new { response = """{"meaning":"Does nothing."}""" };
        });
        await fake.StartAsync();
        var url = fake.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();

        using var ai = Create(url);
        await ai.StartAsync(default);
        for (var i = 0; i < 50 && !ai.Ready; i++)
            await Task.Delay(50);

        Assert.Equal("Does nothing.", (await ai.ExplainAsync(Code, default)).Text);
        Assert.Equal("Does nothing.", (await ai.ExplainAsync(Code, default)).Text);
        Assert.Equal(1, asked);
        await ai.StopAsync(default);

        // A new Connector without Ollama still gets the answer from the JSON file.
        using var later = Create("http://127.0.0.1:1");
        Assert.Equal("Does nothing.", (await later.ExplainAsync(Code, default)).Text);
    }

    [Fact]
    public async Task Says_so_clearly_when_Ollama_is_not_running()
    {
        using var ai = Create("http://127.0.0.1:1");
        var answer = await ai.ExplainAsync(Code, default);
        Assert.Null(answer.Text);
        Assert.Contains("not running", answer.Note);
    }

    [Fact]
    public void Rejects_an_outside_AI_server() => Assert.Throws<InvalidOperationException>(() => Create("https://example.com"));

    private class TestEnvironment(string root) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = root;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
