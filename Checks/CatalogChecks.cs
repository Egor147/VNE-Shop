using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

/// <summary>Exercises the catalog transaction without reading a configured store connection.</summary>
internal static class CatalogChecks
{
    public static async Task RunAsync()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ShopDb>().UseSqlite(connection).Options;
        await using var db = new ShopDb(options);
        await db.Database.EnsureCreatedAsync();
        var editor = new CatalogEditor(db, new PhotoEncoder());

        using var bitmap = new SKBitmap(8, 8);
        bitmap.Erase(SKColors.Blue);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = new MemoryStream(png.ToArray());
        var form = new ProductForm
        {
            Title = "Demo",
            Price = 1999,
            Discount = 25,
            Active = true,
            Labels = ["xs", "42", "One size"],
            Quantities = [0, 3, 5],
            Uploads = [new FormFile(stream, 0, stream.Length, "Uploads", "demo.png")]
        };
        form.Id = await editor.SaveAsync(form, default);
        db.ChangeTracker.Clear();
        var product = await db.Products.SingleAsync();
        Check(product.Stock("ONE SIZE") == 5 && product.Stock("42") == 3 && product.Cost == 1499.25m,
            "Custom sizes and discounted price persist");
        var image = await db.CatalogPhotos.SingleAsync();
        Check(product.PhotoKeys.Single() == image.Id.ToString("N") && SKBitmap.DecodeBounds(image.Data).Width == 8,
            "Uploaded PNG converted to a catalog image");

        form.Version = product.Version;
        form.Uploads.Clear();
        form.Order = ["unrelated"];
        await RejectAsync<InvalidDataException>(() => editor.SaveAsync(form, default), "Reject foreign photo keys");
        form.Order = product.PhotoKeys.ToList();
        form.Labels[1] = "XS";
        await RejectAsync<InvalidDataException>(() => editor.SaveAsync(form, default), "Reject duplicate sizes");
        form.Labels[1] = "42";
        product.Adjust("42", -1);
        db.Orders.Add(new Order
        {
            Id = Guid.NewGuid(),
            Lines = [new Line { ProductId = product.Id, Size = "42", Qty = 1 }]
        });
        await db.SaveChangesAsync();
        await RejectAsync<DbUpdateConcurrencyException>(() => editor.SaveAsync(form, default), "Reject stale catalog edits");
        form.Version = product.Version;
        form.Labels[1] = "44";
        await RejectAsync<InvalidDataException>(() => editor.SaveAsync(form, default), "Retain sizes with pending orders");

        using var invalid = new MemoryStream([0, 1, 2]);
        form.Labels[1] = "42";
        form.Uploads = [new FormFile(invalid, 0, invalid.Length, "Uploads", "fake.jpg")];
        await RejectAsync<InvalidDataException>(() => editor.SaveAsync(form, default), "Reject invalid image bytes");
        db.ChangeTracker.Clear();
        Check((await db.Products.SingleAsync()).Stock("42") == 2 && await db.CatalogPhotos.CountAsync() == 1,
            "Failed edits preserve stock and photos");
    }

    private static async Task RejectAsync<T>(Func<Task> action, string message) where T : Exception
    {
        try { await action(); }
        catch (T) { Console.WriteLine($"OK  {message}"); return; }
        throw new InvalidOperationException(message);
    }
}
