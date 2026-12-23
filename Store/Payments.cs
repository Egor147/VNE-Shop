/// <summary>Simulates the two checkout outcomes without contacting a payment provider.</summary>
public sealed class Payments(ShopDb db, Reservations reservations)
{
    public async Task CompleteDemoAsync(Order order, bool paid, CancellationToken token = default)
    {
        if (order.Status != Stage.Pending)
            throw new InvalidOperationException("Order already finalized.");

        // The order and any returned inventory must commit together.
        if (paid)
            order.Status = Stage.Paid;
        else
            await reservations.ReleaseAsync(order, token);

        await db.SaveChangesAsync(token);
    }
}
