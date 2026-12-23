using Microsoft.EntityFrameworkCore;

public sealed class StoreInitializer(ShopDb db, AccountService accounts, IConfiguration config)
{
    /// <summary>Seeds an empty store without elevating any existing account.</summary>
    public async Task InitializeAsync()
    {
        await db.Database.EnsureCreatedAsync();
        if (!await db.Products.AnyAsync())
            db.Products.Add(new Product
            {
                Title = "Футболка oversize",
                Description = "Чёрная футболка свободного кроя с принтом на груди.",
                Price = 2990,
                Composition = "92% хлопок, 8% эластан",
                Country = "Россия",
                Images = "002 004 006 008 010 012",
                Inventory = [new("S", 10), new("M", 10), new("L", 10), new("XL", 10)],
                Care = "Деликатная стирка наизнанку\nДо 30 °C\nНе отбеливать\nБез барабанной сушки\nГладить наизнанку до 150 °C\nПервая стирка через 24 ч"
            });
        await accounts.StageInitialAdminAsync(config["Admin:Email"], config["Admin:Password"]);
        await db.SaveChangesAsync();
    }
}
