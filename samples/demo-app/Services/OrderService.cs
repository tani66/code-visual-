using DemoApp.Models;

namespace DemoApp.Services;

/// <summary>The real work happens here. There is no database, orders are kept in a list.</summary>
public class OrderService(ILogger<OrderService> logger) : IOrderService
{
    private readonly Lock _lock = new();
    private readonly List<Order> _orders = [];
    private int _nextId = 101;

    /// <summary>Creates a new order and gives it the next id.</summary>
    public Order Create(NewOrder newOrder)
    {
        lock (_lock)
        {
            var order = new Order(_nextId++, newOrder.Item, newOrder.Quantity);
            _orders.Add(order);
            logger.LogInformation("Order {Id} created: {Item}, {Quantity}", order.Id, order.Item, order.Quantity);
            return order;
        }
    }

    /// <summary>Returns all orders so far.</summary>
    public IReadOnlyList<Order> GetAll()
    {
        lock (_lock)
            return _orders.ToList();
    }

    // For the Fail button: an error on purpose.
    public void Pay()
    {
        logger.LogWarning("Payment started, but the machine is not responding");
        throw new InvalidOperationException("The payment machine is offline");
    }
}
