using LibReserv.Data;
using LibReserv.Data.Entities;
using LibReserv.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace LibReserv.Controllers;

[Authorize(Roles = Roles.LibraryManager)]
public class LibraryManagementController(LibReservContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken) =>
        View(await GetOverview(new LibraryCreateInput(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([Bind(Prefix = "Input")] LibraryCreateInput input, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
            return View(nameof(Index), await GetOverview(input, cancellationToken));

        var library = new Library { Name = input.Name.Trim() };
        library.StudyAreas.Add(new StudyArea { Name = input.FirstAreaName.Trim() });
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

    [HttpPost]
    public async Task<IActionResult> Rename(int id, LibraryNameInput input, CancellationToken cancellationToken)
    {
        var library = await db.Libraries.FindAsync([id], cancellationToken);
        if (library is null)
            return NotFound();

        if (ModelState.IsValid)
        {
            library.Name = input.Name.Trim();
            db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.LibraryRenamed, $"Kütüphane #{id}, {library.Name}"));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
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

    [HttpPost]
    public async Task<IActionResult> AddArea(int id, StudyAreaInput input, CancellationToken cancellationToken)
    {
        if (!await db.Libraries.AnyAsync(l => l.Id == id, cancellationToken))
            return NotFound();

        if (ModelState.IsValid)
        {
            db.StudyAreas.Add(new StudyArea { LibraryId = id, Name = input.AreaName.Trim() });
            db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.StudyAreaAdded, $"Kütüphane #{id}, {input.AreaName.Trim()}"));
            try
            {
                await db.SaveChangesAsync(cancellationToken);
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

    private async Task<LibraryManagementPage> GetOverview(LibraryCreateInput input, CancellationToken cancellationToken)
    {
        var rows = await db.Libraries.OrderBy(l => l.Name)
            .Select(l => new LibraryListRow(l.Id, l.Name, l.StudyAreas.Count,
                l.StudyAreas.SelectMany(a => a.Seats).Count()))
            .ToListAsync(cancellationToken);
        return new LibraryManagementPage(rows, input);
    }

    private Task<LibraryDetail?> GetDetail(int id, CancellationToken cancellationToken) =>
        db.Libraries.Where(l => l.Id == id)
            .Select(l => new LibraryDetail
            {
                Id = l.Id,
                Name = l.Name,
                Areas = l.StudyAreas.OrderBy(a => a.Name)
                    .Select(a => new LibraryAreaRow(a.Name, a.Seats.Count)).ToList()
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
