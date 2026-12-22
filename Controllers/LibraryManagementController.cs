using System.Data;
using LibReserv.Data;
using LibReserv.Data.Entities;
using LibReserv.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LibReserv.Controllers;

[Authorize(Roles = Roles.Libraries)]
public class LibraryManagementController(LibReservContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await GetOverview(new LibraryCreateInput(), cancellationToken));

    [Authorize(Roles = Roles.LibraryCreate)]
    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Input")] LibraryCreateInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(nameof(Index), await GetOverview(input, cancellationToken));

        var library = new Library { Name = input.Name.Trim(), IsActive = true };
        library.StudyAreas.Add(new StudyArea { IsActive = true, Name = input.FirstAreaName.Trim() });
        db.Libraries.Add(library);
        db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.LibraryAdded, library.Name));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsDuplicate(ex))
        {
            ModelState.AddModelError("Input.Name", "Bu adla bir kütüphane zaten var.");
            return View(nameof(Index), await GetOverview(input, cancellationToken));
        }

        TempData["Message"] = "Kütüphane ve ilk çalışma salonu eklendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var page = await GetDetail(id, cancellationToken);
        return page is null ? NotFound() : View(page);
    }

    [Authorize(Roles = Roles.LibraryUpdate)]
    [HttpPost]
    public async Task<IActionResult> Rename(int id, LibraryNameInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var library = await db.Libraries.SingleOrDefaultAsync(l => l.Id == id && l.IsActive, cancellationToken);
        if (library is null)
            return NotFound();

        if (ModelState.IsValid)
        {
            if (library.Name == input.Name.Trim())
                return RedirectToAction(nameof(Edit), new { id });

            library.Name = input.Name.Trim();
            db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.LibraryRenamed, $"Kütüphane #{id}, {library.Name}"));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                TempData["Message"] = "Kütüphane adı güncellendi.";
                return RedirectToAction(nameof(Edit), new { id });
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                ModelState.AddModelError(nameof(input.Name), "Bu adla bir kütüphane zaten var.");
            }
            catch (DbUpdateConcurrencyException)
            {
                return NotFound();
            }
        }

        return await DetailView(id, cancellationToken);
    }

    [Authorize(Roles = Roles.LibraryCreate)]
    [HttpPost]
    public async Task<IActionResult> AddArea(int id, StudyAreaInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (!await db.Libraries.AnyAsync(l => l.Id == id && l.IsActive, cancellationToken))
            return NotFound();

        if (ModelState.IsValid)
        {
            db.StudyAreas.Add(new StudyArea { IsActive = true, LibraryId = id, Name = input.AreaName.Trim() });
            db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.StudyAreaAdded, $"Kütüphane #{id}, {input.AreaName.Trim()}"));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                TempData["Message"] = "Çalışma salonu eklendi.";
                return RedirectToAction(nameof(Edit), new { id });
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                ModelState.AddModelError(nameof(input.AreaName), "Bu kütüphanede aynı adlı bir salon zaten var.");
            }
        }

        return await DetailView(id, cancellationToken);
    }

    [Authorize(Roles = Roles.LibraryDelete)]
    [HttpPost]
    public async Task<IActionResult> Deactivate(int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var count = await db.Libraries.Where(l => l.Id == id && l.IsActive)
            .ExecuteUpdateAsync(update => update.SetProperty(l => l.IsActive, false), cancellationToken);
        if (count == 0)
            return NotFound();

        if (await db.InProgressOrUpcoming().AnyAsync(b => b.Seat.StudyArea.LibraryId == id, cancellationToken))
        {
            TempData["Message"] = "Devam eden veya yaklaşan rezervasyonu olan kütüphane pasife alınamaz.";
            return RedirectToAction(nameof(Index));
        }

        db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.LibraryDeactivated, $"Kütüphane #{id}"));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Message"] = "Kütüphane pasife alındı.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.LibraryUpdate)]
    [HttpPost]
    public async Task<IActionResult> RenameArea(int id, StudyAreaInput input, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var area = await db.ActiveAreas().SingleOrDefaultAsync(a => a.Id == id, cancellationToken);
        if (area is null)
            return NotFound();

        if (!ModelState.IsValid)
            TempData["Message"] = "Salon adı 1–100 karakter olmalıdır.";
        else if (area.Name != input.AreaName.Trim())
        {
            area.Name = input.AreaName.Trim();
            db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.StudyAreaRenamed, $"Salon #{id}, {area.Name}"));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                TempData["Message"] = "Salon adı güncellendi.";
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                TempData["Message"] = "Bu kütüphanede aynı adlı bir salon zaten var.";
            }
        }
        return RedirectToAction(nameof(Edit), new { id = area.LibraryId });
    }

    [Authorize(Roles = Roles.LibraryDelete)]
    [HttpPost]
    public async Task<IActionResult> DeactivateArea(int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var area = db.ActiveAreas().Where(a => a.Id == id);
        var libraryId = await area.Select(a => a.LibraryId).SingleOrDefaultAsync(cancellationToken);
        if (await area.ExecuteUpdateAsync(update => update.SetProperty(a => a.IsActive, false), cancellationToken) == 0)
            return NotFound();

        if (await db.InProgressOrUpcoming().AnyAsync(b => b.Seat.StudyAreaId == id, cancellationToken))
        {
            TempData["Message"] = "Devam eden veya yaklaşan rezervasyonu olan salon pasife alınamaz.";
            return RedirectToAction(nameof(Edit), new { id = libraryId });
        }

        db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.StudyAreaDeactivated, $"Salon #{id}"));
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Message"] = "Salon pasife alındı.";
        return RedirectToAction(nameof(Edit), new { id = libraryId });
    }

    [Authorize(Roles = Roles.LibraryDelete)]
    [HttpPost]
    public async Task<IActionResult> Restore(int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var update = db.Libraries.Where(l => l.Id == id && !l.IsActive)
            .ExecuteUpdateAsync(set => set.SetProperty(l => l.IsActive, true), cancellationToken);
        TempData["Message"] = await db.RestoreAsync(update,
            AuditEvents.Create(User, AuditEvents.LibraryRestored, $"Kütüphane #{id}"), cancellationToken);
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.LibraryDelete)]
    [HttpPost]
    public async Task<IActionResult> RestoreArea(int id, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var area = db.StudyAreas.Where(a => a.Id == id && a.Library.IsActive);
        var libraryId = await area.Select(a => a.LibraryId).SingleOrDefaultAsync(cancellationToken);
        if (libraryId == 0)
            return NotFound();
        var update = area.Where(a => !a.IsActive)
            .ExecuteUpdateAsync(set => set.SetProperty(a => a.IsActive, true), cancellationToken);
        TempData["Message"] = await db.RestoreAsync(update,
            AuditEvents.Create(User, AuditEvents.AreaRestored, $"Salon #{id}"), cancellationToken);
        return RedirectToAction(nameof(Edit), new { id = libraryId });
    }

    private async Task<LibraryManagementPage> GetOverview(LibraryCreateInput input, CancellationToken cancellationToken)
    {
        var rows = await db.Libraries.OrderByDescending(l => l.IsActive).ThenBy(l => l.Name)
            .Select(l => new LibraryListRow(l.Id, l.Name, l.StudyAreas.Count(a => a.IsActive),
                l.StudyAreas.Where(a => a.IsActive).SelectMany(a => a.Seats).Count(s => s.IsActive), l.IsActive))
            .ToListAsync(cancellationToken);
        return new LibraryManagementPage(rows, input);
    }

    private Task<LibraryDetail?> GetDetail(int id, CancellationToken cancellationToken) =>
        db.Libraries.Where(l => l.Id == id && l.IsActive)
            .Select(l => new LibraryDetail
            {
                Id = l.Id,
                Name = l.Name,
                Areas = l.StudyAreas.OrderByDescending(a => a.IsActive).ThenBy(a => a.Name)
                    .Select(a => new LibraryAreaRow(a.Id, a.Name, a.Seats.Count(s => s.IsActive), a.IsActive)).ToList()
            })
            .SingleOrDefaultAsync(cancellationToken);

    private async Task<IActionResult> DetailView(int id, CancellationToken cancellationToken)
    {
        var page = await GetDetail(id, cancellationToken);
        return page is null ? NotFound() : View(nameof(Edit), page);
    }

    private static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };
}
