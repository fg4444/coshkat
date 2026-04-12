using Coshkat.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Services;

public interface IReceiptNumberGenerator
{
    Task<string> NextAsync(int locationId, DateTime date, CancellationToken ct = default);
}

public class ReceiptNumberGenerator : IReceiptNumberGenerator
{
    private readonly AppDbContext _db;
    private static readonly SemaphoreSlim _lock = new(1, 1);

    public ReceiptNumberGenerator(AppDbContext db) => _db = db;

    public async Task<string> NextAsync(int locationId, DateTime date, CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var dayStart = date.Date;
            var dayEnd = dayStart.AddDays(1);
            var count = await _db.Donations
                .IgnoreQueryFilters()
                .Where(d => d.LocationId == locationId && d.Date >= dayStart && d.Date < dayEnd)
                .CountAsync(ct);
            var seq = count + 1;
            return $"LOC{locationId:D2}-{dayStart:yyyyMMdd}-{seq:D4}";
        }
        finally
        {
            _lock.Release();
        }
    }
}
