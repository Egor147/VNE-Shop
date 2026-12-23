using Microsoft.EntityFrameworkCore;

public sealed class Reservations(ShopDb db)
{
    /// <summary>Stage both sides of the reversal. The caller commits stock and order together.</summary>
    public async Task ReleaseAsync(Order order, CancellationToken token)
    {
        if (order.Status != Stage.Pending) throw new InvalidOperationException("Reservation already finalized.");
        foreach (var line in order.Lines)
        {
            var product = await db.Products.FindAsync([line.ProductId], token)
                ?? throw new InvalidOperationException("Reserved product is missing.");
            product.Adjust(line.Size, line.Qty);
        }
        order.Status = Stage.Cancelled;
    }

    public async Task ExpireAsync(DateTime now, CancellationToken token = default)
    {
        var cutoff = now.AddMinutes(-30);
        var expired = await db.Orders.Include(o => o.Lines)
            .Where(o => o.Status == Stage.Pending && o.Created < cutoff)
            .OrderBy(o => o.Created).Take(100).ToListAsync(token);
        foreach (var order in expired) await ReleaseAsync(order, token);
        await db.SaveChangesAsync(token);
    }
}
