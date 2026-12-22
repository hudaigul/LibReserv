using System.Security.Claims;
using LibReserv.Data;
using LibReserv.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibReserv.Controllers;

public class SeatsController(LibReservContext db) : Controller
{
    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> Index(int? areaId, DateOnly? date, byte? startHour, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return BadRequest();

        var now = LibrarySchedule.Now;
        var today = DateOnly.FromDateTime(now);
        var areas = await db.ActiveAreas().OrderBy(a => a.Library.Name).ThenBy(a => a.Name)
            .Select(a => new StudyAreaOption(a.Id, a.Library.Name, a.Name)).ToListAsync(cancellationToken);
        var hours = await db.BookingHours.OrderBy(h => h.StartHour).Select(h => h.StartHour)
            .ToListAsync(cancellationToken);

        if (areas.Count == 0 || hours.Count == 0)
        {
            var empty = new SeatResults(0, today, 0, false, [], "Henüz rezervasyona açık salon veya saat bulunmuyor.");
            return View(new SeatPage(areas, hours, today, today, empty));
        }

        var selectedArea = areaId ?? areas[0].Id;
        var nextHourToday = hours.FirstOrDefault(h => LibrarySchedule.StartsAt(today, h) > now, byte.MaxValue);
        var selectedDate = date ?? (nextHourToday == byte.MaxValue ? today.AddDays(1) : today);
        var selectedHour = startHour ?? (selectedDate == today && nextHourToday != byte.MaxValue ? nextHourToday : hours[0]);
        var results = await FindSeats(selectedArea, selectedDate, selectedHour, now, cancellationToken);
        return View(new SeatPage(areas, hours, today, today.AddDays(LibrarySchedule.BookingDays - 1), results));
    }

    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> Results(int areaId, DateOnly? date, byte? startHour, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || date is null || startHour is null)
            return BadRequest();

        var model = await FindSeats(areaId, date.Value, startHour.Value, LibrarySchedule.Now, cancellationToken);
        return PartialView("_Seats", model);
    }

    private async Task<SeatResults> FindSeats(int areaId, DateOnly date, byte hour, DateTime now,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(now);
        var isValidHour = await db.BookingHours.AnyAsync(h => h.StartHour == hour, cancellationToken);
        if (date < today || date >= today.AddDays(LibrarySchedule.BookingDays) || !isValidHour
            || LibrarySchedule.StartsAt(date, hour) <= now)
        {
            return new SeatResults(areaId, date, hour, false, [],
                "Bu saat rezervasyona açık değil. İleri bir tarih veya saat seçin.");
        }

        if (!await db.ActiveAreas().AnyAsync(a => a.Id == areaId, cancellationToken))
            return new SeatResults(areaId, date, hour, false, [], "Çalışma salonu bulunamadı.");

        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var active = db.VisibleBookings().Where(b => b.BookingDate == date && b.StartHour == hour && b.CancelledAt == null);
        var hasOwnBooking = await active.AnyAsync(b => b.UserId == userId, cancellationToken);
        var seats = await db.ActiveSeats().Where(s => s.StudyAreaId == areaId).OrderBy(s => s.Number)
            .Select(s => new SeatCard(s.Id, s.Number,
                active.Any(b => b.SeatId == s.Id), active.Any(b => b.SeatId == s.Id && b.UserId == userId)))
            .ToListAsync(cancellationToken);

        return new SeatResults(areaId, date, hour, hasOwnBooking, seats);
    }
}
