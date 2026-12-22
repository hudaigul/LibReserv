using LibReserv.Data;
using LibReserv.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibReserv.Controllers;

[Authorize(Roles = Roles.SuperAdmin)]
public class RoleManagementController(LibReservContext db) : Controller
{
    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> Index([FromForm] string? search, CancellationToken cancellationToken)
    {
        if (HttpMethods.IsGet(Request.Method))
            search = TempData["RoleSearch"] as string;
        if (search?.Length > 254)
            return BadRequest();

        var query = db.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => u.DisplayName.Contains(term) || u.Email.Contains(term));
        }

        var users = await query.OrderBy(u => u.DisplayName).ThenBy(u => u.Id)
            .Select(u => new RoleUserRow(u.Id, u.DisplayName, u.Email, u.RoleId, u.Roles.Select(r => r.Id).ToList()))
            .ToListAsync(cancellationToken);
        return View(new RoleManagementPage(search, users));
    }

    [HttpPost]
    public async Task<IActionResult> Assign(int id, [FromForm] byte userTypeId,
        [FromForm] List<byte> permissionIds,
        [FromForm] List<byte> currentRoleIds, [FromForm] string? search, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || id <= 0 || !Roles.UserTypes.Contains(userTypeId)
            || Request.Form["userTypeId"].Count != 1 || permissionIds.Any(r => !Roles.Permissions.Contains(r))
            || search?.Length > 254)
            return BadRequest();

        var actorId = AuditEvents.UserId(User);
        if (actorId == id)
            return Forbid();

        await using var transaction = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);
        if (!await db.Users.AnyAsync(u => u.Id == actorId && u.RoleId == Roles.SuperAdminId, cancellationToken))
            return Forbid();

        var target = await db.Users.FromSqlInterpolated($"SELECT * FROM dbo.Users WITH (UPDLOCK) WHERE Id = {id}")
            .Include(u => u.Roles).SingleOrDefaultAsync(cancellationToken);
        if (target is null)
            return NotFound();
        if (target.RoleId == Roles.SuperAdminId)
            return Forbid();

        var previous = target.Roles.Select(r => r.Id).Append(target.RoleId).ToHashSet();
        var extra = permissionIds.Distinct().Order().ToArray();
        var requested = extra.Prepend(userTypeId).ToArray();
        if (!previous.SetEquals(currentRoleIds) || previous.SetEquals(requested))
        {
            TempData["Message"] = "Roller değişmedi. Güncel seçimleri kontrol edin.";
        }
        else
        {
            target.RoleId = userTypeId;
            target.Roles = await db.Roles.Where(r => extra.Contains(r.Id)).ToListAsync(cancellationToken);
            db.AuditLogs.Add(AuditEvents.Create(User, AuditEvents.RoleChanged,
                $"Kullanıcı #{id}, {string.Join(", ", requested.Select(Roles.Label))}"));
            await db.SaveChangesAsync(cancellationToken);
            TempData["Message"] = "Kullanıcının rolleri güncellendi.";
        }
        await transaction.CommitAsync(cancellationToken);
        TempData["RoleSearch"] = search;
        return RedirectToAction(nameof(Index));
    }
}
