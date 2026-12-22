using System.Security.Claims;
using System.Threading.RateLimiting;
using LibReserv.Data;
using LibReserv.Data.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<LibReservContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("LibReserv")
        ?? throw new InvalidOperationException("LibReserv bağlantı dizesi eksik.")));
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
    options.Filters.Add(new ResponseCacheAttribute { NoStore = true, Location = ResponseCacheLocation.None });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("account", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 15, Window = TimeSpan.FromMinutes(1) }));
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.Cookie.Name = "LibReserv.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = false;

    options.Events.OnValidatePrincipal = async context =>
    {
        var principal = context.Principal;
        var db = context.HttpContext.RequestServices.GetRequiredService<LibReservContext>();
        if (int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            var roles = await db.Users.Where(u => u.Id == userId)
                .Select(u => new { Primary = u.Role.Name, Extra = u.Roles.Select(r => r.Name).ToList() })
                .SingleOrDefaultAsync(context.HttpContext.RequestAborted);
            if (roles is not null && roles.Extra.Append(roles.Primary).ToHashSet()
                    .SetEquals(principal!.FindAll(ClaimTypes.Role).Select(c => c.Value)))
                return;
        }

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    };
    options.Events.OnRedirectToLogin = context =>
    {
        if (IsDataRequest(context.Request))
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler(error => error.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsync("İşlem tamamlanamadı.");
    }));
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStatusCodePages(async status =>
{
    var context = status.HttpContext;
    var code = context.Response.StatusCode;
    if (code is not (401 or 403 or 404))
        return;

    context.Response.Headers.CacheControl = "no-store";
    if (IsDataRequest(context.Request))
    {
        var message = code switch
        {
            401 => "Oturum açmanız gerekiyor.",
            403 => "Bu işlem için yetkiniz yok.",
            _ => "İstenen kayıt veya sayfa bulunamadı."
        };
        await context.Response.WriteAsJsonAsync(new { message });
        return;
    }

    var action = new ActionContext(context, context.GetRouteData(),
        new Microsoft.AspNetCore.Mvc.Abstractions.ActionDescriptor());
    var page = new ViewResult { ViewName = "~/Views/Shared/AccessStatus.cshtml", StatusCode = code };
    await page.ExecuteResultAsync(action);
});

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets().AllowAnonymous();
app.MapControllerRoute("default", "{controller=Seats}/{action=Index}/{id?}");

app.MapFallback("{**path}", () => Results.StatusCode(StatusCodes.Status404NotFound)).AllowAnonymous();

app.Run();

static bool IsDataRequest(HttpRequest request) =>
    request.Headers.XRequestedWith == "XMLHttpRequest" ||
    request.GetTypedHeaders().Accept?.Any(type => type.MediaType == "application/json" && type.Quality != 0) == true;
