using Microsoft.EntityFrameworkCore;
using System.Text.Json;

public sealed class Favorites(ShopDb db, ISession session)
{
    private const string Key = "likes";
    private List<int> GuestIds => JsonSerializer.Deserialize<List<int>>(session.GetString(Key) ?? "[]") ?? [];

    public Task<List<int>> GetAsync(int? memberId, CancellationToken token) =>
        memberId is int id
            ? db.Favorites.Where(f => f.MemberId == id).Select(f => f.ProductId).ToListAsync(token)
            : Task.FromResult(GuestIds);

    public async Task MergeAsync(int memberId, CancellationToken token)
    {
        var guestIds = GuestIds;
        if (guestIds.Count == 0) return;
        var existing = await GetAsync(memberId, token);
        foreach (var id in guestIds.Except(existing))
            db.Favorites.Add(new Favorite { MemberId = memberId, ProductId = id });
        await db.SaveChangesAsync(token);
        session.Remove(Key);
    }

    public async Task ToggleAsync(int? memberId, int productId, CancellationToken token)
    {
        if (memberId is not int id)
        {
            var ids = GuestIds;
            if (!ids.Remove(productId)) ids.Add(productId);
            session.SetString(Key, JsonSerializer.Serialize(ids));
            return;
        }

        var favorite = await db.Favorites.FindAsync([id, productId], token);
        if (favorite == null) db.Favorites.Add(new Favorite { MemberId = id, ProductId = productId });
        else db.Favorites.Remove(favorite);
        await db.SaveChangesAsync(token);
    }
}
