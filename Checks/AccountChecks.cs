using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

internal static class AccountChecks
{
    public static async Task RunAsync()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ShopDb>().UseSqlite(connection).Options;
        await using var db = new ShopDb(options);
        await db.Database.EnsureCreatedAsync();

        var accounts = new AccountService(db, new PasswordHasher<Member>());
        var form = new LoginForm
        {
            Email = "Member@example.org",
            Name = "Demo",
            Password = Guid.NewGuid().ToString(),
            Register = true
        };
        var user = await accounts.AuthenticateAsync(form, default) ?? throw new Exception("Registration failed");
        Check(user.Email == "member@example.org" && user.Hash != form.Password, "Normalized email and hashed password");
        Check(await accounts.AuthenticateAsync(form, default) == null, "Reject duplicate registration");
        form.Register = false;
        Check((await accounts.AuthenticateAsync(form, default))?.Id == user.Id, "Authenticate registered member");
        form.Password = Guid.NewGuid().ToString();
        Check(await accounts.AuthenticateAsync(form, default) == null, "Reject incorrect password");

        var principal = new ClaimsPrincipal(new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString())
        ], "Checks"));
        var handler = new AdminHandler(db);
        async Task<bool> IsAdminAsync()
        {
            var context = new AuthorizationHandlerContext([new AdminRequirement()], principal, null);
            await handler.HandleAsync(context);
            return context.HasSucceeded;
        }

        Check(!await IsAdminAsync(), "Member cannot administer");
        var originalHash = user.Hash;
        await accounts.StageInitialAdminAsync(form.Email, Guid.NewGuid().ToString());
        await accounts.StageInitialAdminAsync("admin@example.org", Guid.NewGuid().ToString());
        await db.SaveChangesAsync();
        Check(!user.Admin && user.Hash == originalHash, "Bootstrap cannot elevate or reset existing members");
        var admin = await db.Members.SingleAsync(m => m.Admin);
        Check(!await accounts.ToggleAdminAsync(admin.Id, admin.Id, default), "Prevent self role changes");
        await accounts.ToggleAdminAsync(admin.Id, user.Id, default);
        Check(await IsAdminAsync(), "Grant applies to existing principal");
        await accounts.ToggleAdminAsync(admin.Id, user.Id, default);
        Check(!await IsAdminAsync(), "Revocation applies to existing principal");

        var orders = new OrderService(db);
        var product = new Product { Title = "Demo", Price = 100, Discount = 15, Inventory = [new("XS", 3)] };
        db.Products.Add(product);
        await db.SaveChangesAsync();
        var key = Guid.NewGuid();
        Row[] rows = [new(product, "XS", 2)];
        Check(!await orders.ReserveAsync(key, user.Id, new Delivery(), rows, 100, default)
            && product.Stock("XS") == 3, "Stale total leaves stock intact");
        Check(await orders.ReserveAsync(key, user.Id, new Delivery(), rows, 170, default), "Reserve server-priced order");
        product.Price = 500;
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var order = await orders.FindAsync(key, default) ?? throw new Exception("Missing order");
        Check(order.Total == 170 && order.Lines.Single().UnitPrice == 85 &&
            (await db.Products.SingleAsync()).Stock("XS") == 1, "Order retains its price snapshot");
        Check(!await orders.AdvanceAsync(order, default), "Fulfillment cannot mark pending order paid");
    }
}
