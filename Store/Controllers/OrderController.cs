using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

public sealed class OrderController(OrderService orders, Payments payments, ILogger<OrderController> logger)
    : StoreController
{
    private async Task<Order?> OwnedOrderAsync(Guid id, CancellationToken token)
    {
        var order = await orders.FindAsync(id, token);
        return order != null && OrderService.CanView(order, UserId, HttpContext.Session) ? order : null;
    }

    [HttpGet("/order/{id:guid}")]
    public async Task<IActionResult> Receipt(Guid id, CancellationToken token)
    {
        if (await OwnedOrderAsync(id, token) is not { } order) return NotFound();
        return View(order);
    }

    [HttpPost("/order/{id:guid}"), EnableRateLimiting("forms")]
    public async Task<IActionResult> Pay(Guid id, string actionName, CancellationToken token)
    {
        if (await OwnedOrderAsync(id, token) is not { } order) return NotFound();
        var url = $"/order/{id}";
        if (order.Status != Stage.Pending) return Redirect(url);
        if (actionName is not ("success" or "cancel")) return BadRequest();

        try
        {
            await payments.CompleteDemoAsync(order, actionName == "success", token);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning("Order {OrderId} update failed: {Reason}", id, ex.GetType().Name);
            return Notice("Не удалось обновить заказ. Проверьте его статус.", url);
        }
        return Redirect(url);
    }
}
