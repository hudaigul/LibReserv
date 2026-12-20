using System.ComponentModel.DataAnnotations;

namespace LibReserv.Models;

public static class Roles
{
    public const string Member = "Member";
    public const string Admin = "Admin";
    public const string LibraryManager = "LibraryManager";
    public const byte MemberId = 1;
}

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
}
