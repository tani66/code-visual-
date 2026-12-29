using DemoApp.Models;

namespace DemoApp.Services;

public interface IOrderService
{
    Order Create(NewOrder newOrder);
    IReadOnlyList<Order> GetAll();
    void Pay();
}
