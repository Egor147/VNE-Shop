using Microsoft.EntityFrameworkCore;
using System.Text.Json;

public sealed class ShoppingCart(ShopDb db, ISession session)
{
    private const string BagKey = "bag";
    private const string CheckoutKey = "checkout";

    private List<BagItem> Items => JsonSerializer.Deserialize<List<BagItem>>(session.GetString(BagKey) ?? "[]") ?? [];
    public int Count => Items.Sum(item => item.Qty);

    public Guid BeginCheckout()
    {
        if (Guid.TryParse(session.GetString(CheckoutKey), out var key)) return key;
        key = Guid.NewGuid();
        session.SetString(CheckoutKey, key.ToString());
        return key;
    }

    public bool Matches(Guid key) => session.GetString(CheckoutKey) == key.ToString();

    public void Complete(Guid key)
    {
        session.Remove(BagKey);
        session.Remove(CheckoutKey);
        session.SetString($"order:{key}", "yes");
    }

    public async Task<bool> ChangeAsync(int id, string size, int delta, CancellationToken token)
    {
        var items = Items;
        var current = items.Find(i => i.Id == id && i.Size == size);
        var quantity = (current?.Qty ?? 0) + Math.Clamp(delta, -99, 1);
        if (current != null) items.Remove(current);
        if (quantity > 0)
        {
            if (quantity > 20 || await db.Products.FindAsync([id], token) is not { Active: true } product ||
                product.Stock(size) < quantity) return false;
            items.Add(new BagItem(id, size, quantity));
        }
        session.SetString(BagKey, JsonSerializer.Serialize(items));
        session.Remove(CheckoutKey);
        return true;
    }

    public async Task<List<Row>> RowsAsync(CancellationToken token)
    {
        var items = Items;
        var ids = items.Select(item => item.Id).Distinct().ToArray();
        var products = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, token);
        return items.Where(item => products.ContainsKey(item.Id))
            .Select(item => new Row(products[item.Id], item.Size, item.Qty)).ToList();
    }
}
