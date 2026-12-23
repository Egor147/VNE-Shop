using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[Authorize(Policy = StoreAuthorization.Admin)]
public sealed class AdminController(ShopDb db, AccountService accounts, OrderService orders, Payments payments) : StoreController
{
    [HttpGet("/admin")]
    public async Task<IActionResult> Admin(string? section, CancellationToken token)
    {
        // Fetch only the selected tab. Customer details never enter the catalog response.
        return section switch
        {
            "orders" => View(new AdminPage("orders", Orders: await db.Orders.AsNoTracking()
                .Include(o => o.Lines).OrderByDescending(o => o.Created).ToListAsync(token))),
            "users" => View(new AdminPage("users", Users: await db.Members.OrderBy(m => m.Email)
                .Select(m => new AdminAccount(m.Id, m.Email, m.Admin)).ToListAsync(token))),
            _ => View(new AdminPage("products", Products: await db.Products.AsNoTracking()
                .OrderByDescending(p => p.Id).ToListAsync(token)))
        };
    }

    [HttpPost("/admin/role")]
    public async Task<IActionResult> Role(int id, CancellationToken token)
    {
        if (UserId is not int actor || actor == id) return StatusCode(403);
        if (!await accounts.ToggleAdminAsync(actor, id, token)) return NotFound();
        return Redirect("/admin?section=users");
    }

    [HttpPost("/admin/status")]
    public async Task<IActionResult> Status(Guid id, Stage current, CancellationToken token)
    {
        const string url = "/admin?section=orders";
        var order = await orders.FindAsync(id, token);
        if (!ModelState.IsValid || order == null || order.Status != current) return Redirect(url);
        try
        {
            if (current == Stage.Pending)
                await payments.CompleteDemoAsync(order, false, token);
            else if (!await orders.AdvanceAsync(order, token)) return BadRequest();
        }
        catch (DbUpdateConcurrencyException) { return Notice("Заказ уже изменился.", url); }
        return Redirect(url);
    }
}
