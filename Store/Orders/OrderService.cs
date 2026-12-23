using Microsoft.EntityFrameworkCore;

public sealed class OrderService(ShopDb db)
{
    public Task<Order?> FindAsync(Guid id, CancellationToken token) =>
        db.Orders.Include(o => o.Lines).SingleOrDefaultAsync(o => o.Id == id, token);

    public static bool CanView(Order order, int? memberId, ISession session) =>
        order.MemberId is int owner ? owner == memberId : session.GetString($"order:{order.Id}") == "yes";

    /// <summary>Prices come from tracked products. The browser total only detects stale carts.</summary>
    public async Task<bool> ReserveAsync(Guid key, int? memberId, Delivery contact, IReadOnlyList<Row> rows,
        decimal expected, CancellationToken token)
    {
        var total = rows.Sum(row => row.Amount);
        if (rows.Count == 0 || total != expected ||
            rows.Any(row => !row.Product.Active || row.Qty is < 1 or > 20 || row.Product.Stock(row.Size) < row.Qty))
            return false;

        var order = new Order { Id = key, MemberId = memberId, Contact = contact, Total = total };
        foreach (var row in rows)
        {
            row.Product.Adjust(row.Size, -row.Qty);
            order.Lines.Add(new Line
            {
                ProductId = row.Product.Id,
                Title = row.Product.Title,
                Size = row.Size,
                Qty = row.Qty,
                UnitPrice = row.Product.Cost
            });
        }
        db.Orders.Add(order);
        await db.SaveChangesAsync(token);
        return true;
    }

    public async Task<bool> AdvanceAsync(Order order, CancellationToken token)
    {
        var next = order.Status switch
        {
            Stage.Paid => Stage.Processing,
            Stage.Processing => Stage.Shipped,
            Stage.Shipped => Stage.Delivered,
            _ => order.Status
        };
        if (next == order.Status) return false;
        order.Status = next;
        await db.SaveChangesAsync(token);
        return true;
    }
}
