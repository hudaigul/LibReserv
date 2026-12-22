using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using LibReserv.Data.Entities;
using LibReserv.Models;

namespace LibReserv.Data;

public static class ActiveInventory
{
    public static async Task<string> RestoreAsync(this LibReservContext db, Task<int> update,
        AuditLog audit, CancellationToken cancellationToken)
    {
        try
        {
            if (await update == 0)
                return "Kayıt zaten aktif veya üst kaydı pasif.";

            db.AuditLogs.Add(audit);
            await db.SaveChangesAsync(cancellationToken);
            await db.Database.CommitTransactionAsync(cancellationToken);
            return "Kayıt tekrar aktif edildi.";
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            return "Bu ad veya numara başka bir aktif kayıtta kullanılıyor. Önce o kaydı düzenleyin.";
        }
    }

    public static IQueryable<StudyArea> ActiveAreas(this LibReservContext db) =>
        db.StudyAreas.Where(a => a.IsActive && a.Library.IsActive);

    public static IQueryable<Seat> ActiveSeats(this LibReservContext db) =>
        db.Seats.Where(s => s.IsActive && s.StudyArea.IsActive && s.StudyArea.Library.IsActive);

    public static IQueryable<SeatBooking> VisibleBookings(this LibReservContext db) =>
        db.SeatBookings.Where(b => b.Seat.IsActive && b.Seat.StudyArea.IsActive && b.Seat.StudyArea.Library.IsActive);

    public static IQueryable<SeatBooking> InProgressOrUpcoming(this LibReservContext db)
    {
        var now = LibrarySchedule.Now;
        var today = DateOnly.FromDateTime(now);
        return db.SeatBookings.Where(b => b.CancelledAt == null &&
            (b.BookingDate > today || (b.BookingDate == today && b.StartHour >= now.Hour)));
    }
}
