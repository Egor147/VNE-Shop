using Microsoft.EntityFrameworkCore;

/// <summary>Coordinates a single atomic catalog update, including uploaded and removed images.</summary>
public sealed class CatalogEditor(ShopDb db, PhotoEncoder encoder)
{
    public const int MaxPhotos = 12;

    public async Task<int> SaveAsync(ProductForm form, CancellationToken token)
    {
        var levels = form.ReadInventory();
        var product = form.Id == 0 ? new Product { Images = "" } : await db.Products.FindAsync([form.Id], token);
        if (product is null || (form.Id != 0 && product.Version != form.Version))
            throw new DbUpdateConcurrencyException();

        if (form.Id != 0)
        {
            // Every pending line must remain reversible until the payment is final.
            var reserved = await db.Orders.Where(o => o.Status == Stage.Pending)
                .SelectMany(o => o.Lines).Where(line => line.ProductId == form.Id)
                .Select(line => line.Size).Distinct().ToListAsync(token);
            if (reserved.Except(levels.Select(level => level.Size)).Any())
                throw new InvalidDataException("Нельзя убрать размер с активным резервом. Оставьте его с нулевым остатком.");
        }

        product.Images = PreparePhotos(product.PhotoKeys, form, token);
        product.Inventory = levels;
        product.Title = form.Title.Trim();
        product.Description = form.Description?.Trim();
        product.Country = form.Country?.Trim();
        product.Composition = form.Composition?.Trim();
        product.Care = form.Care?.Trim();
        product.Price = form.Price;
        product.Discount = form.Discount;
        product.Active = form.Active;
        if (form.Id == 0) db.Products.Add(product);

        await db.SaveChangesAsync(token);
        return product.Id;
    }

    private string PreparePhotos(string[] existing, ProductForm form, CancellationToken token)
    {
        // With JavaScript disabled, append uploads after the retained photo keys.
        var order = form.Order.ToList();
        if (order.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Проверьте список фото.");
        if (!order.Any(key => key.StartsWith("new:", StringComparison.Ordinal)))
            order.AddRange(Enumerable.Range(0, form.Uploads.Count).Select(i => $"new:{i}"));

        if (order.Count is < 1 or > MaxPhotos || order.Distinct().Count() != order.Count ||
            form.Uploads.Count > MaxPhotos || form.Uploads.Sum(file => file.Length) > 24 * 1024 * 1024)
            throw new InvalidDataException("Добавьте от 1 до 12 фото. За раз можно загрузить до 24 МБ.");

        var keys = new List<string>();
        foreach (var key in order)
        {
            token.ThrowIfCancellationRequested();
            if (existing.Contains(key)) keys.Add(key);
            else if (key.StartsWith("new:", StringComparison.Ordinal) && int.TryParse(key.AsSpan(4), out var index)
                && index >= 0 && index < form.Uploads.Count && key == $"new:{index}")
            {
                var photo = encoder.Encode(form.Uploads[index]);
                db.CatalogPhotos.Add(photo);
                keys.Add(photo.Id.ToString("N"));
            }
            else throw new InvalidDataException("Проверьте порядок фото и повторите загрузку.");
        }
        foreach (var key in existing.Except(keys))
        {
            if (Guid.TryParseExact(key, "N", out var id))
                db.CatalogPhotos.Remove(new CatalogPhoto { Id = id, Data = [] });
        }
        return string.Join(' ', keys);
    }
}
