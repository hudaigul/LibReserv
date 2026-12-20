using LibReserv.Data;
using LibReserv.Data.Entities;
using LibReserv.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LibReserv.Controllers;

[Authorize(Roles = Roles.Admin)]
public class AdminController(LibReservContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var rows = await db.SeatBookings.OrderByDescending(b => b.BookingDate)
            .ThenByDescending(b => b.StartHour).ThenByDescending(b => b.Id)
            .Select(b => new BookingRow(b.Id, b.Seat.StudyArea.Library.Name, b.Seat.StudyArea.Name,
                b.Seat.Number, b.User.DisplayName, b.BookingDate, b.StartHour, b.CancelledAt != null))
            .ToListAsync(cancellationToken);
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> AddSeat(CancellationToken cancellationToken) =>
        View(new SeatInput { Areas = await GetAreas(cancellationToken) });

    [HttpPost]
    public async Task<IActionResult> AddSeat(SeatInput input, CancellationToken cancellationToken)
    {
        input.Areas = await GetAreas(cancellationToken);
        if (!input.Areas.Any(a => a.Id == input.AreaId))
            ModelState.AddModelError(nameof(input.AreaId), "Geçerli bir salon seçin.");
        if (!ModelState.IsValid)
            return View(input);

        db.Seats.Add(new Seat { StudyAreaId = input.AreaId, Number = input.Number });
        db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.SeatAdded, $"Salon #{input.AreaId}, koltuk {input.Number}"));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Number), "Bu numara salonda zaten kullanılıyor.");
            return View(input);
        }

        TempData["Message"] = "Koltuk çalışma salonuna eklendi.";
        return RedirectToAction(nameof(Index));
    }

    private Task<List<StudyAreaOption>> GetAreas(CancellationToken cancellationToken) =>
        db.StudyAreas.OrderBy(a => a.Library.Name).ThenBy(a => a.Name)
            .Select(a => new StudyAreaOption(a.Id, a.Library.Name, a.Name)).ToListAsync(cancellationToken);
}
