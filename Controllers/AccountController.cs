using System.Security.Claims;
using LibReserv.Data;
using LibReserv.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using LibraryUser = LibReserv.Data.Entities.User;

namespace LibReserv.Controllers;

public class AccountController(LibReservContext db, IPasswordHasher<LibraryUser> hasher) : Controller
{
    private static readonly LibraryUser DummyUser = new();
    private static readonly string DummyHash = new PasswordHasher<LibraryUser>()
        .HashPassword(DummyUser, Guid.NewGuid().ToString());

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string? returnUrl) =>
        User.Identity?.IsAuthenticated == true
            ? RedirectToAction("Index", "Seats")
            : View(new LoginInput { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost, EnableRateLimiting("account")]
    public async Task<IActionResult> Login(LoginInput input, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Seats");

        if (!ModelState.IsValid)
            return View(input);

        var email = NormalizeEmail(input.Email);
        var user = await db.Users.Include(u => u.Role).Include(u => u.Roles)
            .SingleOrDefaultAsync(u => u.NormalizedEmail == email, cancellationToken);

        var result = hasher.VerifyHashedPassword(user ?? DummyUser, user?.PasswordHash ?? DummyHash, input.Password);
        if (user is null || result == PasswordVerificationResult.Failed)
        {
            db.LoginLogoutLogs.Add(new() { UserId = user?.Id, EventCode = LoginEvents.FailedLogin });
            await db.SaveChangesAsync(cancellationToken);
            ModelState.AddModelError("", "E-posta veya parola hatalı.");
            return View(input);
        }

        if (result == PasswordVerificationResult.SuccessRehashNeeded)
        {
            var previousHash = user.PasswordHash;
            var updatedHash = hasher.HashPassword(user, input.Password);
            await db.Users.Where(u => u.Id == user.Id && u.PasswordHash == previousHash)
                .ExecuteUpdateAsync(update => update.SetProperty(u => u.PasswordHash, updatedHash), cancellationToken);
        }

        await SignInUser(user, user.Roles.Select(r => r.Name).Append(user.Role.Name), cancellationToken);
        return Url.IsLocalUrl(input.ReturnUrl)
            ? LocalRedirect(input.ReturnUrl)
            : RedirectToAction("Index", "Seats");
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Register() => User.Identity?.IsAuthenticated == true
        ? RedirectToAction("Index", "Seats")
        : View(new RegisterInput());

    [AllowAnonymous, HttpPost, EnableRateLimiting("account")]
    public async Task<IActionResult> Register(RegisterInput input, CancellationToken cancellationToken)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Seats");

        if (!ModelState.IsValid)
            return View(input);

        var user = new LibraryUser
        {
            DisplayName = input.DisplayName.Trim(),
            Email = input.Email.Trim(),
            NormalizedEmail = NormalizeEmail(input.Email),
            RoleId = Roles.MemberId
        };
        user.PasswordHash = hasher.HashPassword(user, input.Password);
        db.Users.Add(user);
        db.AuditLogs.Add(new() { User = user, EventTypeId = AuditEvents.AccountRegistered });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError("", "Hesap oluşturulamadı. Giriş yapmayı deneyin veya farklı bir e-posta kullanın.");
            return View(input);
        }

        await SignInUser(user, [Roles.Member], cancellationToken);
        return RedirectToAction("Index", "Seats");
    }

    [HttpPost]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var userId = AuditEvents.UserId(User);
        Guid? sessionId = Guid.TryParse(User.FindFirstValue(LoginEvents.SessionClaim), out var id) ? id : null;
        try
        {
            if (sessionId is null)
            {
                db.LoginLogoutLogs.Add(new() { UserId = userId, EventCode = LoginEvents.Logout });
                await db.SaveChangesAsync(cancellationToken);
            }
            else
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT dbo.LoginLogoutLogs (UserId, EventCode, SessionId)
                    SELECT {userId}, 'Logout', {sessionId.Value}
                    WHERE NOT EXISTS (
                        SELECT 1 FROM dbo.LoginLogoutLogs WITH (UPDLOCK, HOLDLOCK)
                        WHERE SessionId = {sessionId.Value} AND EventCode = 'Logout'
                    );
                    """, cancellationToken);
            }
        }
        finally
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult Denied() => StatusCode(StatusCodes.Status403Forbidden);

    private static string NormalizeEmail(string email) => email.Trim().ToUpperInvariant();

    private async Task SignInUser(LibraryUser user, IEnumerable<string> roles, CancellationToken cancellationToken)
    {
        var sessionId = Guid.NewGuid();
        db.LoginLogoutLogs.Add(new() { UserId = user.Id, EventCode = LoginEvents.Login, SessionId = sessionId });
        await db.SaveChangesAsync(cancellationToken);
        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.DisplayName),
            .. roles.Distinct().Select(role => new Claim(ClaimTypes.Role, role)),
            new(LoginEvents.SessionClaim, sessionId.ToString("D"))
        ];
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }
}
