using System.ComponentModel.DataAnnotations;

namespace DemoApp.Models;

public record Order(int Id, string Item, int Quantity);

/// <summary>The data the browser sends. If it is not valid, a 400 is returned automatically.</summary>
public class NewOrder
{
    [Required]
    public string Item { get; set; } = "";

    [Range(1, 100)]
    public int Quantity { get; set; }
}
