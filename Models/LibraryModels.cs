using System.ComponentModel.DataAnnotations;

namespace LibReserv.Models;

public static class Roles
{
    public const string Member = "Member";
    public const string Admin = "Admin";
    public const string LibraryManager = "LibraryManager";
    public const string SuperAdmin = "SuperAdmin";
    public const string AdminAccess = Admin + "," + SuperAdmin;
    public const string LibraryAccess = LibraryManager + "," + SuperAdmin;
    public const string LibraryCreate = LibraryAccess + ",Creator";
    public const string LibraryUpdate = LibraryAccess + ",Editor";
    public const string LibraryDelete = LibraryAccess + ",Deactivator";
    public const string Libraries = LibraryAccess + ",Creator,Editor,Deactivator";
    public const string SeatCreate = AdminAccess + ",Creator";
    public const string SeatUpdate = AdminAccess + ",Editor";
    public const string SeatDelete = AdminAccess + ",Deactivator";
    public const string Seats = AdminAccess + ",Creator,Editor,Deactivator";

    public static bool Allows(System.Security.Claims.ClaimsPrincipal user, string roles) =>
        roles.Split(',').Any(user.IsInRole);

    public const byte MemberId = 1;
    public const byte AdminId = 2;
    public const byte LibraryManagerId = 3;
    public const byte SuperAdminId = 4;

    public const byte CreatorId = 5;
    public const byte EditorId = 6;
    public const byte DeactivatorId = 7;
    public static IReadOnlyList<byte> UserTypes { get; } = [MemberId, AdminId, LibraryManagerId];
    public static IReadOnlyList<byte> Permissions { get; } = [CreatorId, EditorId, DeactivatorId];

    public static string Label(byte roleId) => roleId switch
    {
        MemberId => "Okuyucu",
        AdminId => "Yönetici",
        LibraryManagerId => "Kütüphane sorumlusu",
        SuperAdminId => "Süper Admin",
        CreatorId => "Yeni ekleme",
        EditorId => "Güncelleme",
        DeactivatorId => "Silme (pasife alma)",
        _ => "Bilinmeyen rol"
    };
}

public record RoleUserRow(int Id, string DisplayName, string Email, byte PrimaryRoleId, List<byte> ExtraRoles)
{
    public byte[] RoleIds => ExtraRoles.Append(PrimaryRoleId).Distinct().Order().ToArray();
}
public record RoleManagementPage(string? Search, IReadOnlyList<RoleUserRow> Users);
public record SeatManagementRow(int Id, int AreaId, string Library, string Area, int Number, bool IsActive);

public static class LibrarySchedule
{
    public const int BookingDays = 14;
    private static readonly TimeZoneInfo TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");

    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZone);
    public static string HourLabel(byte hour) => $"{hour:00}:00 – {hour + 1:00}:00";
    public static DateTime StartsAt(DateOnly date, byte hour) => date.ToDateTime(new TimeOnly(hour, 0));
}

public record StudyAreaOption(int Id, string Library, string Name);
public record SeatCard(int Id, int Number, bool Occupied, bool BookedByUser)
{
    private const int SeatsPerTable = 4;
    public int TableNumber => (Number - 1) / SeatsPerTable + 1;
    public int TablePosition => (Number - 1) % SeatsPerTable + 1;
}

public record SeatResults(int AreaId, DateOnly Date, byte StartHour, bool HasOwnBooking,
    IReadOnlyList<SeatCard> Seats, string? Error = null);

public record SeatPage(IReadOnlyList<StudyAreaOption> Areas, IReadOnlyList<byte> Hours,
    DateOnly Today, DateOnly LastDate, SeatResults Results);

public record BookingRow(int Id, string Library, string Area, int SeatNumber, string Reader,
    DateOnly Date, byte StartHour, bool Cancelled)
{
    public DateTime StartsAt => LibrarySchedule.StartsAt(Date, StartHour);
    public bool CanCancel(DateTime now) => !Cancelled && StartsAt > now;
    public string Status(DateTime now) => Cancelled ? "İptal edildi"
        : now < StartsAt ? "Onaylandı"
        : now < StartsAt.AddHours(1) ? "Devam ediyor" : "Süresi doldu";
}

public class SeatInput
{
    [Range(1, int.MaxValue, ErrorMessage = "Bir salon seçin.")]
    [Display(Name = "Çalışma salonu")]
    public int AreaId { get; set; }

    [Range(1, 9999, ErrorMessage = "Koltuk numarası 1–9999 arasında olmalıdır.")]
    [Display(Name = "Koltuk numarası")]
    public int Number { get; set; } = 1;

    public IReadOnlyList<StudyAreaOption> Areas { get; set; } = [];
    public IReadOnlyList<SeatManagementRow> Seats { get; set; } = [];
}
