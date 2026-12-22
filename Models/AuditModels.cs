using System.Security.Claims;
using LibReserv.Data.Entities;

namespace LibReserv.Models;

public static class AuditEvents
{
    public const byte AccountRegistered = 1;
    public const byte SeatAdded = 4;
    public const byte LibraryAdded = 5;
    public const byte LibraryRenamed = 6;
    public const byte StudyAreaAdded = 7;
    public const byte RoleChanged = 8;
    public const byte SeatDeactivated = 9;
    public const byte LibraryDeactivated = 10;

    public const byte StudyAreaRenamed = 11;
    public const byte StudyAreaDeactivated = 12;
    public const byte SeatRenumbered = 13;

    public const byte LibraryRestored = 14;
    public const byte AreaRestored = 15;
    public const byte SeatRestored = 16;

    public static int UserId(ClaimsPrincipal principal) =>
        int.Parse(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public static AuditLog Create(ClaimsPrincipal principal, byte eventTypeId, string target) =>
        new() { UserId = UserId(principal), EventTypeId = eventTypeId, Target = target };
}

public static class LoginEvents
{
    public const string SessionClaim = "libreserv:session";
    public const string Login = "Login";
    public const string FailedLogin = "FailedLogin";
    public const string Logout = "Logout";

    public static string Label(string code) => code switch
    {
        Login => "Giriş",
        FailedLogin => "Başarısız giriş",
        Logout => "Çıkış",
        _ => code
    };
}

public record AuditLogRow(DateTime OccurredAt, string User, string Event, string? Target);
public record LoginLogRow(DateTime OccurredAt, string? User, string EventCode);
public record AuditPage(IReadOnlyList<AuditLogRow> Operations, IReadOnlyList<LoginLogRow> Sessions, int Limit);
