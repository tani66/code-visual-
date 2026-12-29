namespace DemoApp.Services;

/// <summary>Calls the external stock service. In this demo that service is fake.</summary>
public class StockClient(HttpClient http, ILogger<StockClient> logger) : IStockClient
{
    public async Task ReserveAsync(string item, int quantity)
    {
        var response = await http.PostAsJsonAsync("/fake/stock", new { item, quantity });
        response.EnsureSuccessStatusCode();
        logger.LogInformation("Reserved {Item} in stock", item);
    }
}
