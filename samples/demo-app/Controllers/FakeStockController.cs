using Microsoft.AspNetCore.Mvc;

namespace DemoApp.Controllers;

/// <summary>A fake external service. In real life it would run on someone else's server.</summary>
[ApiController]
[Route("fake/stock")]
public class FakeStockController : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Reserve()
    {
        await Task.Delay(50);
        return Ok();
    }
}
