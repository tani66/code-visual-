using DemoApp.Models;
using DemoApp.Services;
using Microsoft.AspNetCore.Mvc;

namespace DemoApp.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController(IOrderService orders, IStockClient stock) : ControllerBase
{
    // Save button
    [HttpPost]
    public async Task<Order> Save(NewOrder newOrder)
    {
        await stock.ReserveAsync(newOrder.Item, newOrder.Quantity);
        return orders.Create(newOrder);
    }

    // List button
    [HttpGet]
    public IReadOnlyList<Order> List() => orders.GetAll();

    // Fail button
    [HttpPost("pay")]
    public IActionResult Pay()
    {
        orders.Pay();
        return Ok();
    }
}
