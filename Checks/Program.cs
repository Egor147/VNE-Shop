using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
var options = new DbContextOptionsBuilder<ShopDb>().UseSqlite(connection).Options;
using var db = new ShopDb(options);
await db.Database.EnsureCreatedAsync();
var shirt = new Product { Title = "T", Price = 2990, Discount = 15, Inventory = [new("M", 4)] };
db.Add(shirt);
await db.SaveChangesAsync();
Check(shirt.Cost == 2541.50m, "Discount in decimal");
using var second = new ShopDb(options);
var stale = second.Products.Single();
shirt.Adjust("M", -1);
await db.SaveChangesAsync();
stale.Adjust("M", -1);
try { await second.SaveChangesAsync(); throw new Exception("Stale stock accepted"); }
catch (DbUpdateConcurrencyException) { Console.WriteLine("OK  Stock conflict"); }

var order = new Order
{
    Id = Guid.NewGuid(),
    Total = shirt.Cost,
    Lines = [new Line { ProductId = shirt.Id, Size = "M", Qty = 1, UnitPrice = shirt.Cost }]
};
db.Add(order);
await db.SaveChangesAsync();
var reservations = new Reservations(db);
var payments = new Payments(db, reservations);
await payments.CompleteDemoAsync(order, true);
Check(order.Status == Stage.Paid && shirt.Stock("M") == 3, "Payment preserves reserved stock");
try
{
    await payments.CompleteDemoAsync(order, false);
    throw new Exception("Paid order cancelled");
}
catch (InvalidOperationException)
{
    Check(shirt.Stock("M") == 3, "Final order cannot release stock");
}

shirt.Adjust("M", -1);
var abandoned = new Order
{
    Id = Guid.NewGuid(),
    Created = DateTime.UtcNow.AddHours(-1),
    Lines = [new Line { ProductId = shirt.Id, Size = "M", Qty = 1 }]
};
db.Add(abandoned);
await db.SaveChangesAsync();
await reservations.ExpireAsync(DateTime.UtcNow);
await reservations.ExpireAsync(DateTime.UtcNow);
Check(abandoned.Status == Stage.Cancelled && shirt.Stock("M") == 3, "Release exactly once");

shirt.Adjust("M", -1);
var cancelled = new Order
{
    Id = Guid.NewGuid(),
    Lines = [new Line { ProductId = shirt.Id, Size = "M", Qty = 1 }]
};
db.Add(cancelled);
await db.SaveChangesAsync();
await payments.CompleteDemoAsync(cancelled, false);
Check(cancelled.Status == Stage.Cancelled && shirt.Stock("M") == 3, "Cancellation restores inventory");

await AccountChecks.RunAsync();
await CatalogChecks.RunAsync();
