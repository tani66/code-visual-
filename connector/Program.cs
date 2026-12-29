using CodeVisual.Connector;
using CodeVisual.Connector.Code;
using CodeVisual.Connector.Explain;
using CodeVisual.Connector.Live;
using CodeVisual.Connector.Receive;
using CodeVisual.Connector.Run;
using CodeVisual.Connector.Traces;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddRequestDecompression();
builder.Services.AddSingleton<TraceStore>();
builder.Services.AddSingleton<AppStatus>();
builder.Services.AddSingleton<ProjectFolder>();
builder.Services.AddSingleton<CodeLocator>();
builder.Services.AddSingleton<Tools>();
builder.Services.AddSingleton<OverviewBuilder>();
builder.Services.AddSingleton<Backends>();
builder.Services.AddSingleton<OllamaExplainer>();
builder.Services.AddHostedService(services => services.GetRequiredService<OllamaExplainer>());
builder.Services.AddHostedService<LiveSender>();

var app = builder.Build();

app.UseLocalOnly();
app.UseRequestDecompression();

// After "npm run build" the website is served from here.
var website = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, "..", "web", "dist"));
if (Directory.Exists(website))
{
    var files = new PhysicalFileProvider(website);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = files });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = files });
}
else
{
    app.Logger.LogWarning("The website is not built yet. Run 'npm install' and 'npm run build' in the web folder.");
}

app.MapReceiveEndpoints();
app.MapScreenEndpoints();

app.Run();
