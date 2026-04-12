using System.Security.Claims;
using Coshkat.Domain.Entities;
using Coshkat.Infrastructure.Persistence;

namespace Coshkat.Web.Services.Audit;

public class AuditService : IAuditService
{
    private readonly AppDbContext _db;
    private readonly IHttpContextAccessor _http;

    public AuditService(AppDbContext db, IHttpContextAccessor http)
    {
        _db = db;
        _http = http;
    }

    public async Task LogAsync(string action, string entityName, string? entityId = null, string? details = null)
    {
        var user = _http.HttpContext?.User;
        var userId = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        var ip = _http.HttpContext?.Connection.RemoteIpAddress?.ToString();

        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            NewValue = details,
            Timestamp = DateTime.UtcNow,
            IpAddress = ip
        });
        await _db.SaveChangesAsync();
    }
}
