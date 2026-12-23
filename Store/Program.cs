using Microsoft.AspNetCore.DataProtection;
using Npgsql;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;

System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
var config = builder.Configuration;
services.AddControllersWithViews(o => o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()))
    .AddRazorOptions(options => options.ViewLocationFormats.Add("/Views/Shop/{0}.cshtml"));
services.AddDistributedMemoryCache();
services.AddSession(o => o.IdleTimeout = TimeSpan.FromHours(4));
services.AddStoreAuthorization();
services.AddHttpContextAccessor();
services.AddScoped<ISession>(provider => provider.GetRequiredService<IHttpContextAccessor>().HttpContext!.Session);
services.AddScoped<StoreInitializer>();
services.AddScoped<AccountService>();
services.AddScoped<Favorites>();
services.AddScoped<ShoppingCart>();
services.AddScoped<OrderService>();
services.AddScoped<Reservations>();
services.AddSingleton(TimeProvider.System);
services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    o.AddPolicy("forms", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1) }));
});
services.AddSingleton<IPasswordHasher<Member>, PasswordHasher<Member>>();
services.AddScoped<Payments>();
// A missing connection must never silently create a local copy of customer data.
var postgres = config.GetConnectionString("Postgres");
if (string.IsNullOrWhiteSpace(postgres))
    throw new InvalidOperationException("Запустите scripts/Start-Store.ps1 или задайте ConnectionStrings:Postgres.");
// Bind authentication and antiforgery cookies to a single store, even on localhost.
var target = new NpgsqlConnectionStringBuilder(postgres);
services.AddDataProtection().SetApplicationName(
    $"VNE:{builder.Environment.EnvironmentName}:{target.Host}:{target.Port}:{target.Database}:Portfolio");
services.AddDbContext<ShopDb>(options => options.UseNpgsql(postgres));
services.AddScoped<CatalogEditor>();
services.AddSingleton<PhotoEncoder>();
services.AddHostedService<ReservationWorker>();
var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<StoreInitializer>().InitializeAsync();
}
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(a => a.Run(c => c.Response.WriteAsync("Ошибка магазина. Обновите страницу.")));
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.Run();
