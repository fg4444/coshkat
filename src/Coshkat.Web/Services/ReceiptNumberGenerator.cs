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
            if (_db.Database.IsRelational() && _db.Database.CurrentTransaction is null)
                throw new InvalidOperationException("Receipt allocation requires a locked write transaction.");
            var dayStart = BusinessTime.StartUtc(BusinessTime.LocalDate(date));
            var dayEnd = dayStart.AddDays(1);
            var count = await _db.Donations
                .IgnoreQueryFilters()
                .Where(d => d.LocationId == locationId && d.Date >= dayStart && d.Date < dayEnd)
                .CountAsync(ct);
            var seq = count + 1;
            var prefix = FormattableString.Invariant($"LOC{locationId:D2}-{BusinessTime.LocalDate(date):yyyyMMdd}-");
            // Preserve existing numbers when changing timezone/culture; never renumber history.
            var existingNumbers = await _db.Donations.IgnoreQueryFilters()
                .Where(d => d.ReceiptNumber.StartsWith(prefix)).Select(d => d.ReceiptNumber).ToListAsync(ct);
            foreach (var number in existingNumbers)
                if (int.TryParse(number[prefix.Length..], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out var allocated))
                    seq = Math.Max(seq, checked(allocated + 1));
            return prefix + seq.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
        }
        finally
        {
            _lock.Release();
        }
    }
}
