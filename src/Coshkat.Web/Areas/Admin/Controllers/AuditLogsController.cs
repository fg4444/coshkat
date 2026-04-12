using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Areas.Admin.Controllers;

public class AuditLogsController : AdminBaseController
{
    private readonly AppDbContext _db;

    public AuditLogsController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? q, string? entity, DateTime? from, DateTime? to)
    {
        var query = _db.AuditLogs.AsQueryable();
        if (!string.IsNullOrEmpty(entity))
            query = query.Where(a => a.EntityName == entity);
        if (from.HasValue)
            query = query.Where(a => a.Timestamp >= from.Value.Date);
        if (to.HasValue)
            query = query.Where(a => a.Timestamp < to.Value.Date.AddDays(1));
        if (!string.IsNullOrEmpty(q))
            query = query.Where(a => a.Action.Contains(q) || a.EntityName.Contains(q) || (a.NewValue != null && a.NewValue.Contains(q)));

        var logs = await query.OrderByDescending(a => a.Timestamp).Take(500).ToListAsync();

        var userIds = logs.Where(l => l.UserId != null).Select(l => l.UserId!).Distinct().ToList();
        var names = await _db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);

        var list = logs.Select(l => new AuditLogListItemViewModel
        {
            Id = l.Id,
            Timestamp = l.Timestamp,
            UserName = l.UserId != null ? names.GetValueOrDefault(l.UserId, "—") : "النظام",
            Action = l.Action,
            EntityName = l.EntityName,
            EntityId = l.EntityId,
            Details = l.NewValue,
            IpAddress = l.IpAddress
        }).ToList();

        ViewBag.Q = q;
        ViewBag.Entity = entity;
        ViewBag.From = from?.ToString("yyyy-MM-dd");
        ViewBag.To = to?.ToString("yyyy-MM-dd");
        return View(list);
    }
}
