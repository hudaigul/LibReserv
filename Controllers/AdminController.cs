using System.Data;
using LibReserv.Data;
using LibReserv.Data.Entities;
using LibReserv.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LibReserv.Controllers;

[Authorize(Roles = Roles.Seats)]
public class AdminController(LibReservContext db) : Controller
{
    [Authorize(Roles = Roles.AdminAccess)]
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var rows = await db.VisibleBookings().OrderByDescending(b => b.BookingDate)
            .ThenByDescending(b => b.StartHour).ThenByDescending(b => b.Id)
            .Select(b => new BookingRow(b.Id, b.Seat.StudyArea.Library.Name, b.Seat.StudyArea.Name,
                b.Seat.Number, b.User.DisplayName, b.BookingDate, b.StartHour, b.CancelledAt != null))
            .ToListAsync(cancellationToken);
        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> AddSeat([FromRoute] int? id, CancellationToken cancellationToken)
    {
        var page = await FillSeatPage(new SeatInput { AreaId = id ?? 0 }, cancellationToken);
        if (id.HasValue && page.Areas.All(a => a.Id != id))
            return NotFound();
        return View(page);
    }

    [Authorize(Roles = Roles.SeatCreate)]
    [HttpPost]
    public async Task<IActionResult> AddSeat(SeatInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (!await db.ActiveAreas().AnyAsync(a => a.Id == input.AreaId, cancellationToken))
            ModelState.AddModelError(nameof(input.AreaId), "Geçerli bir salon seçin.");
        if (!ModelState.IsValid)
            return View(await FillSeatPage(input, cancellationToken));

        db.Seats.Add(new Seat { StudyAreaId = input.AreaId, Number = input.Number, IsActive = true });
        db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.SeatAdded, $"Salon #{input.AreaId}, koltuk {input.Number}"));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            ModelState.AddModelError(nameof(input.Number), "Bu numara salonda zaten kullanılıyor.");
            await transaction.RollbackAsync(cancellationToken);
            return View(await FillSeatPage(input, cancellationToken));
        }

        await transaction.CommitAsync(cancellationToken);
        TempData["Message"] = "Koltuk çalışma salonuna eklendi.";
        return RedirectToAction(nameof(AddSeat), new { id = input.AreaId });
    }

    [Authorize(Roles = Roles.SeatUpdate)]
    [HttpPost]
    public async Task<IActionResult> Renumber(int id, int number, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var seat = await db.ActiveSeats().SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (seat is null)
            return NotFound();

        if (!ModelState.IsValid || number is < 1 or > 9999)
            TempData["Message"] = "Koltuk numarası 1–9999 arasında olmalıdır.";
        else if (await db.InProgressOrUpcoming().AnyAsync(b => b.SeatId == id, cancellationToken))
            TempData["Message"] = "Devam eden veya yaklaşan rezervasyonu olan koltuğun numarası değiştirilemez.";
        else if (seat.Number != number)
        {
            db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.SeatRenumbered, $"Koltuk #{id}, {seat.Number} → {number}"));
            seat.Number = number;
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                TempData["Message"] = "Koltuk numarası güncellendi.";
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                TempData["Message"] = "Bu numara salonda zaten kullanılıyor.";
            }
        }
        return RedirectToAction(nameof(AddSeat), new { id = seat.StudyAreaId });
    }

    [Authorize(Roles = Roles.SeatDelete)]
    [HttpPost]
    public async Task<IActionResult> DeactivateSeat(int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var count = await db.ActiveSeats().Where(s => s.Id == id)
            .ExecuteUpdateAsync(update => update.SetProperty(s => s.IsActive, false), cancellationToken);
        if (count == 0)
            return NotFound();

        if (await db.InProgressOrUpcoming().AnyAsync(b => b.SeatId == id, cancellationToken))
        {
            TempData["Message"] = "Devam eden veya yaklaşan rezervasyonu olan koltuk pasife alınamaz.";
            return RedirectToAction(nameof(AddSeat));
        }

        db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.SeatDeactivated, $"Koltuk #{id}"));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Message"] = "Koltuk pasife alındı.";
        return RedirectToAction(nameof(AddSeat));
    }

    [Authorize(Roles = Roles.SeatDelete)]
    [HttpPost]
    public async Task<IActionResult> RestoreSeat(int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var seat = db.Seats.Where(s => s.Id == id && s.StudyArea.IsActive && s.StudyArea.Library.IsActive);
        var areaId = await seat.Select(s => s.StudyAreaId).SingleOrDefaultAsync(cancellationToken);
        if (areaId == 0)
            return NotFound();
        var update = seat.Where(s => !s.IsActive)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.IsActive, true), cancellationToken);
        TempData["Message"] = await db.RestoreAsync(update,
            AuditEvents.Create(User, AuditEvents.SeatRestored, $"Koltuk #{id}"), cancellationToken);
        return RedirectToAction(nameof(AddSeat), new { id = areaId });
    }

    private async Task<SeatInput> FillSeatPage(SeatInput input, CancellationToken cancellationToken)
    {
        input.Areas = await db.ActiveAreas().OrderBy(a => a.Library.Name).ThenBy(a => a.Name)
            .Select(a => new StudyAreaOption(a.Id, a.Library.Name, a.Name)).ToListAsync(cancellationToken);
        input.Seats = await db.Seats.Where(s => s.StudyArea.IsActive && s.StudyArea.Library.IsActive)
            .OrderBy(s => s.StudyArea.Library.Name)
            .ThenBy(s => s.StudyArea.Name).ThenBy(s => s.Number)
            .Select(s => new SeatManagementRow(s.Id, s.StudyAreaId, s.StudyArea.Library.Name, s.StudyArea.Name, s.Number, s.IsActive))
            .ToListAsync(cancellationToken);
        return input;
    }
}
