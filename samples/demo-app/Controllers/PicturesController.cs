using DemoApp.Services;
using Microsoft.AspNetCore.Mvc;

namespace DemoApp.Controllers;

[ApiController]
[Route("api/pictures")]
public class PicturesController(IPictureQueue queue) : ControllerBase
{
    // Upload button. The answer comes at once, and the real work follows in the background.
    [HttpPost]
    public async Task<IActionResult> Upload(string name = "plan.pdf")
    {
        await queue.EnqueueAsync(name);
        return Accepted();
    }
}
