using System.Data;
using System.Security.Claims;
using LibReserv.Data;
using LibReserv.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LibReserv.Controllers;

[Authorize(Roles = Roles.Member)]
public class ReservationsController(LibReservContext db) : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var rows = await db.VisibleBookings().Where(b => b.UserId == UserId)
            .OrderByDescending(b => b.BookingDate).ThenByDescending(b => b.StartHour).ThenByDescending(b => b.Id)
            .Select(b => new BookingRow(b.Id, b.Seat.StudyArea.Library.Name, b.Seat.StudyArea.Name,
                b.Seat.Number, "", b.BookingDate, b.StartHour, b.CancelledAt != null))
            .ToListAsync(cancellationToken);
        return View(rows);
    }

    [HttpPost]
    public async Task<IActionResult> Create(int seatId, int areaId, DateOnly? date, byte? startHour, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || date is null || startHour is null || seatId <= 0)
            return BadRequest(new { message = "Salon, tarih, saat ve koltuk bilgilerini kontrol edin." });

        var result = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC dbo.CreateSeatBooking @SeatId, @UserId, @BookingDate, @StartHour, @Result OUTPUT",
            new object[]
            {
                new SqlParameter("@SeatId", SqlDbType.Int) { Value = seatId },
                new SqlParameter("@UserId", SqlDbType.Int) { Value = UserId },
                new SqlParameter("@BookingDate", SqlDbType.Date) { Value = date.Value.ToDateTime(TimeOnly.MinValue) },
                new SqlParameter("@StartHour", SqlDbType.TinyInt) { Value = startHour.Value },
                result
            }, cancellationToken);

        var (status, message) = result.Value switch
        {
            0 => (200, "Koltuk ayrıldı. Rezervasyonlarım sayfasından takip edebilirsin."),
            1 => (404, "Koltuk rezervasyona açık değil."),
            2 => (400, "Bu tarih ve saat rezervasyona açık değil."),
            3 => (409, "Bu saat diliminde zaten bir rezervasyonun var."),
            4 => (409, "Bu koltuk az önce ayrıldı. Başka bir koltuk seçebilirsin."),
            5 => (403, "Bu işlem için okuyucu hesabı gerekiyor."),
            _ => (500, "Rezervasyon oluşturulamadı.")
        };

        if (Request.Headers.XRequestedWith == "XMLHttpRequest")
            return StatusCode(status, new { message });

        TempData["Message"] = message;
        return RedirectToAction("Index", "Seats", new { areaId, date = date.Value.ToString("yyyy-MM-dd"), startHour });
    }

    [HttpPost]
    public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
    {
        var result = new SqlParameter("@Result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync("EXEC dbo.CancelSeatBooking @Id, @UserId, @Result OUTPUT",
            new object[]
            {
                new SqlParameter("@Id", SqlDbType.Int) { Value = id },
                new SqlParameter("@UserId", SqlDbType.Int) { Value = UserId },
                result
            }, cancellationToken);

        if (result.Value is not 1)
            return NotFound();

        TempData["Message"] = "Rezervasyon iptal edildi. Koltuk yeniden müsait.";
        return RedirectToAction(nameof(Index));
    }
}
