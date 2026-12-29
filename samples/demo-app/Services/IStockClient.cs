namespace DemoApp.Services;

public interface IStockClient
{
    Task ReserveAsync(string item, int quantity);
}
