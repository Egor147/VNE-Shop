using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

public sealed class AccountController(ShopDb db, AccountService accounts, Favorites favorites) : StoreController
{
    [HttpGet("/account")]
    public async Task<IActionResult> Account(CancellationToken token)
    {
        if (UserId is not int id) return View("Login");
        var member = await db.Members.FindAsync([id], token);
        if (member == null) return await Logout();
        ViewBag.Member = member;
        return View(await db.Orders.AsNoTracking().Where(o => o.MemberId == id)
            .OrderByDescending(o => o.Created).ToListAsync(token));
    }

    [HttpPost("/account"), EnableRateLimiting("forms")]
    public async Task<IActionResult> SignInUser([FromForm] LoginForm form, CancellationToken token)
    {
        if (!ModelState.IsValid) return Notice("Проверьте почту и пароль.", "/account");
        Member? member;
        try
        {
            member = await accounts.AuthenticateAsync(form, token);
            if (member == null)
                return Notice(form.Register ? "Почта уже занята или данные неверны. Пароль от 10 символов."
                    : "Неверная почта или пароль.", "/account");
            await favorites.MergeAsync(member.Id, token);
        }
        catch (DbUpdateException)
        {
            return Notice("Не удалось сохранить данные. Повторите вход.", "/account");
        }

        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, member.Id.ToString()),
            new Claim(ClaimTypes.Name, member.Name)
        ], CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        return Redirect("/account");
    }

    [HttpPost("/logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        HttpContext.Session.Clear();
        return Redirect("/");
    }
}
