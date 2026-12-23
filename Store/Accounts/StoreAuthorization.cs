using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

public static class StoreAuthorization
{
    public const string Admin = "StoreAdministrator";

    public static int? MemberId(this ClaimsPrincipal user) =>
        user.Identity?.IsAuthenticated == true && int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? id : null;

    public static void AddStoreAuthorization(this IServiceCollection services)
    {
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.LoginPath = "/account";
            options.ExpireTimeSpan = TimeSpan.FromHours(8);
            options.Cookie.SameSite = SameSiteMode.Lax;
            // Admin endpoints return the same 403 for guests and non-admin members.
            options.Events.OnRedirectToLogin = options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
        services.AddAuthorizationBuilder().AddPolicy(Admin, policy =>
            policy.RequireAuthenticatedUser().AddRequirements(new AdminRequirement()));
        services.AddScoped<IAuthorizationHandler, AdminHandler>();
    }
}

public sealed class AdminRequirement : IAuthorizationRequirement { }

/// <summary>Consult current membership on every protected request, including uploads.</summary>
public sealed class AdminHandler(ShopDb db) : AuthorizationHandler<AdminRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, AdminRequirement requirement)
    {
        if (context.User.MemberId() is int id && await db.Members.AnyAsync(m => m.Id == id && m.Admin))
            context.Succeed(requirement);
    }
}
