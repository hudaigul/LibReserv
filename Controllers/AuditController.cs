using LibReserv.Data;
using LibReserv.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LibReserv.Controllers;

[Authorize(Roles = Roles.AdminAccess)]
public class AuditController(LibReservContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        const int limit = 100;
        var operations = await db.AuditLogs.OrderByDescending(l => l.OccurredAt).ThenByDescending(l => l.Id)
            .Take(limit)
            .Select(l => new AuditLogRow(l.OccurredAt, l.User.DisplayName, l.EventType.Label, l.Target))
            .ToListAsync(cancellationToken);
        var sessions = await db.LoginLogoutLogs.OrderByDescending(l => l.OccurredAt).ThenByDescending(l => l.Id)
            .Take(limit)
            .Select(l => new LoginLogRow(l.OccurredAt, l.User == null ? null : l.User.DisplayName, l.EventCode))
            .ToListAsync(cancellationToken);
        return View(new AuditPage(operations, sessions, limit));
    }
}
