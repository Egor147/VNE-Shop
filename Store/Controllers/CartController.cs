using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

public sealed class CartController(ShopDb db, ShoppingCart cart, OrderService orders,
    ILogger<CartController> logger) : StoreController
{
    [HttpPost("/bag")]
    public async Task<IActionResult> Change(int id, string size, int delta, CancellationToken token)
    {
        if (!ModelState.IsValid || !await cart.ChangeAsync(id, size, delta, token))
            return Notice("Выберите доступный размер и количество (до 20 шт.).", "/bag");
        return Redirect("/bag");
    }

    [HttpGet("/bag")]
    public async Task<IActionResult> Cart(CancellationToken token)
    {
        ViewBag.Member = UserId is int uid ? await db.Members.FindAsync([uid], token) : null;
        ViewBag.Key = cart.BeginCheckout();
        return View(await cart.RowsAsync(token));
    }

    [EnableRateLimiting("forms"), HttpPost("/checkout")]
    public async Task<IActionResult> Checkout(Delivery contact, Guid key, decimal expected, CancellationToken token)
    {
        if (!ModelState.IsValid || contact.Phone.Count(char.IsDigit) < 7)
            return Notice("Проверьте имя, телефон, почту и адрес.", "/bag");
        if (!cart.Matches(key)) return Notice("Корзина изменилась.", "/bag");
        try
        {
            if (!await orders.ReserveAsync(key, UserId, contact, await cart.RowsAsync(token), expected, token))
                return Notice("Цена или остатки изменились. Проверьте корзину.", "/bag");
        }
        catch (DbUpdateException)
        {
            logger.LogWarning("Checkout conflict for order {OrderId}", key);
            return Notice("Не удалось зарезервировать товар. Проверьте заказы и остатки.", "/bag");
        }
        cart.Complete(key);
        return Redirect($"/order/{key}");
    }
}
