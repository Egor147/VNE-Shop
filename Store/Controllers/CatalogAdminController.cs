using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

[Microsoft.AspNetCore.Authorization.Authorize(Policy = StoreAuthorization.Admin)]
public sealed class CatalogAdminController(ShopDb db, CatalogEditor editor) : StoreController
{
    [HttpGet("/admin/product/{id:int}")]
    public async Task<IActionResult> EditProduct(int id)
    {
        if (id == 0) return View(new Product
        {
            Images = "",
            Inventory = [new("S", 0), new("M", 0), new("L", 0), new("XL", 0)]
        });
        return await db.Products.FindAsync(id) is { } product ? View(product) : NotFound();
    }

    [HttpPost("/admin/product"), RequestSizeLimit(26 * 1024 * 1024)]
    public async Task<IActionResult> SaveProduct([FromForm] ProductForm form, CancellationToken token)
    {
        var edit = $"/admin/product/{form.Id}";
        // Enhanced submissions keep unsaved fields and selected files on validation errors.
        var enhanced = Request.Headers.Accept.Contains("application/json");
        IActionResult Reject(string message) => enhanced ? UnprocessableEntity(new { message }) : Notice(message, edit);

        if (!ModelState.IsValid) return Reject("Проверьте название, длину описания, цену, скидку и остатки.");
        try
        {
            var id = await editor.SaveAsync(form, token);
            var destination = $"/admin#product-{id}";
            if (!enhanced) return Notice("Товар сохранён.", destination);
            TempData["Notice"] = "Товар сохранён.";
            return Ok(new { destination });
        }
        catch (InvalidDataException ex) { return Reject(ex.Message); }
        catch (DbUpdateConcurrencyException)
        {
            return Reject("Товар или остатки изменились. Обновите страницу и сверьте остатки.");
        }
    }
}
