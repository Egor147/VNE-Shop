using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;

public sealed record StockLevel(string Size, int Quantity)
{
    public static string Serialize(IReadOnlyList<StockLevel> levels) => JsonSerializer.Serialize(levels);

    public static IReadOnlyList<StockLevel> Deserialize(string json) =>
        JsonSerializer.Deserialize<StockLevel[]>(json) ?? throw new InvalidDataException("Missing inventory.");
}

/// <summary>Inventory and ordered photo references share the product's concurrency token.</summary>
public sealed class Product : Versioned
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string? Composition { get; set; }
    public string? Country { get; set; }
    public string? Care { get; set; }
    public string Images { get; set; } = "002";
    public int Price { get; set; }
    public int Discount { get; set; }
    public bool Active { get; set; } = true;
    public IReadOnlyList<StockLevel> Inventory { get; set; } = [];
    public decimal Cost => CalculateCost(Price, Discount);
    public static decimal CalculateCost(int price, int discount) => price * (100 - discount) / 100m;

    [NotMapped] public IEnumerable<string> Sizes => Inventory.Select(level => level.Size);
    [NotMapped] public string[] PhotoKeys => Images.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    [NotMapped] public string[] Photos => PhotoKeys.Select(PhotoUrl).ToArray();

    // Bundled images keep their original URLs. Uploaded images have server-generated IDs.
    public static string PhotoUrl(string key) => Guid.TryParseExact(key, "N", out _)
        ? $"/photos/{key}" : $"/images/{key}.svg";

    public int Stock(string size) => Inventory.FirstOrDefault(level => level.Size == size)?.Quantity ?? 0;

    public void Adjust(string size, int delta)
    {
        var current = Inventory.Single(level => level.Size == size);
        var quantity = checked(current.Quantity + delta);
        if (quantity < 0) throw new InvalidOperationException("Insufficient stock.");
        Inventory = Inventory.Select(level => level == current ? level with { Quantity = quantity } : level).ToArray();
    }
}

public sealed class CatalogPhoto
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required byte[] Data { get; init; }
}

public sealed record AdminAccount(int Id, string Email, bool Admin);

public sealed record AdminPage(string Section, IReadOnlyList<Product>? Products = null,
    IReadOnlyList<Order>? Orders = null, IReadOnlyList<AdminAccount>? Users = null);
