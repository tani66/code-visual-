using CodeVisual.Recorder;
using DemoApp.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddSingleton<IOrderService, OrderService>();
builder.Services.AddHttpClient<IStockClient, StockClient>(client =>
    client.BaseAddress = new Uri(builder.Configuration["StockUrl"]!));

// The Upload button only puts work into the queue. The worker does it in the background.
builder.Services.AddSingleton<PictureQueue>();
builder.Services.AddSingleton<IPictureQueue>(p => p.GetRequiredService<PictureQueue>());
builder.Services.AddSingleton<IPictureConverter, PictureConverter>();
builder.Services.AddSingleton<IBoxDetectionService, BoxDetectionService>();
builder.Services.AddHostedService<PictureCheckWorker>();

// Always right before Build(). /fake is a fake external service, so its own work is not recorded.
builder.AddCodeVisual(options => options.IgnorePaths.Add("/fake"));

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();

app.Run();
