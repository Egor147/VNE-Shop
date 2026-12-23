using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using System.ComponentModel.DataAnnotations;

public class ShopDb(DbContextOptions<ShopDb> options) : DbContext(options)
{
    public DbSet<CatalogPhoto> CatalogPhotos => Set<CatalogPhoto>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Favorite> Favorites => Set<Favorite>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Replace the entire immutable stock snapshot on each change. This keeps
        // concurrency checks on the same row as price, visibility and inventory.
        modelBuilder.Entity<Product>().Property(p => p.Inventory)
            .HasConversion(levels => StockLevel.Serialize(levels), json => StockLevel.Deserialize(json),
                new ValueComparer<IReadOnlyList<StockLevel>>(
                    (left, right) => left!.SequenceEqual(right!),
                    levels => levels.Aggregate(0, (hash, level) => HashCode.Combine(hash, level)),
                    levels => levels.ToArray()));
    }

    // The original version remains in the UPDATE predicate until the commit succeeds.
    public override Task<int> SaveChangesAsync(CancellationToken token = default)
    {
        foreach (var e in ChangeTracker.Entries<Versioned>().Where(e => e.State == EntityState.Modified))
            e.Entity.Version = Guid.NewGuid();
        return base.SaveChangesAsync(token);
    }
}

public abstract class Versioned
{
    [ConcurrencyCheck] public Guid Version { get; set; } = Guid.NewGuid();
}
[Index(nameof(Email), IsUnique = true)]
public class Member
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string Name { get; set; } = "";
    public string Hash { get; set; } = "";
    public bool Admin { get; set; }
}
[PrimaryKey(nameof(MemberId), nameof(ProductId))]
public class Favorite
{
    public int MemberId { get; set; }
    public int ProductId { get; set; }
}
public record BagItem(int Id, string Size, int Qty);
public record Row(Product Product, string Size, int Qty)
{
    public decimal Amount => Product.Cost * Qty;
}
[Owned]
public class Delivery
{
    [Required, StringLength(120, MinimumLength = 2)] public string Name { get; set; } = "";
    [Required, RegularExpression(@"\+?[0-9 ()-]{7,24}"), Phone] public string Phone { get; set; } = "";
    [Required, EmailAddress, StringLength(200)] public string Email { get; set; } = "";
    [Required, StringLength(350, MinimumLength = 5)] public string Address { get; set; } = "";
    [StringLength(500)] public string? Comment { get; set; }
}
public enum Stage { Pending, Paid, Processing, Shipped, Delivered, Cancelled }
public class Order : Versioned
{
    public Guid Id { get; set; }
    public int? MemberId { get; set; }
    public DateTime Created { get; set; } = DateTime.UtcNow;
    public Stage Status { get; set; }
    public decimal Total { get; set; }
    public Delivery Contact { get; set; } = new();
    public List<Line> Lines { get; set; } = [];
    public string Number => Id.ToString("N")[..8].ToUpperInvariant();
    public string Label => Status switch
    {
        Stage.Pending => "Ожидает оплаты",
        Stage.Paid => "Оплачен",
        Stage.Processing => "В работе",
        Stage.Shipped => "Отправлен",
        Stage.Delivered => "Доставлен",
        _ => "Отменён"
    };
}
public class Line
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public string Title { get; set; } = "";
    public string Size { get; set; } = "";
    public int Qty { get; set; }
    public decimal UnitPrice { get; set; }
}
