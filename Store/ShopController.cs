using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

public sealed class ShopController(ShopDb db, Favorites likes) : StoreController
{
    [HttpGet("/")] public Task<IActionResult> Home() => Collection(false);
    [HttpGet("/catalog")] public IActionResult Catalog() => LocalRedirect("/#catalog");
    [HttpGet("/faq")] public IActionResult Faq() => LocalRedirect("/#faq");
    [HttpGet("/contacts")] public IActionResult Contacts() => LocalRedirect("/#contacts");

    [HttpGet("/favorites")] public Task<IActionResult> Favorites() => Collection(true);

    private async Task<IActionResult> Collection(bool favorites)
    {
        var ids = await likes.GetAsync(UserId, HttpContext.RequestAborted);
        ViewBag.Liked = ids;
        ViewBag.Favorites = favorites;
        var query = db.Products.AsNoTracking().Where(p => p.Active);
        if (favorites) query = query.Where(p => ids.Contains(p.Id));
        var products = await query.OrderByDescending(p => p.Id).ToListAsync(HttpContext.RequestAborted);
        return View(favorites ? "Catalog" : "Home", products);
    }

    [HttpGet("/product/{id:int}")]
    public async Task<IActionResult> Detail(int id)
    {
        ViewBag.Liked = await likes.GetAsync(UserId, HttpContext.RequestAborted);
        return await db.Products.FindAsync(id) is { Active: true } p ? View(p) : NotFound();
    }

    [HttpPost("/like")]
    public async Task<IActionResult> Like(int id, string back)
    {
        if (await db.Products.FindAsync(id) is not { Active: true }) return NotFound();
        await likes.ToggleAsync(UserId, id, HttpContext.RequestAborted);
        return LocalRedirect(Url.IsLocalUrl(back) ? back : "/catalog");
    }

    // Public catalog images are immutable. Never use a client-supplied filename as a path.
    [HttpGet("/photos/{key}")]
    public async Task<IActionResult> Photo(string key, CancellationToken token)
    {
        if (!Guid.TryParseExact(key, "N", out var id)) return NotFound();
        var data = await db.CatalogPhotos.Where(p => p.Id == id).Select(p => p.Data).SingleOrDefaultAsync(token);
        return data is null ? NotFound() : File(data, "image/webp");
    }
}
