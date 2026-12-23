using Microsoft.AspNetCore.Mvc;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class StoreController : Controller
{
    protected int? UserId => User.MemberId();

    protected IActionResult Notice(string text, string url)
    {
        TempData["Notice"] = text;
        return LocalRedirect(url);
    }
}
