using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Coshkat.Infrastructure.Persistence;

// All financial writers acquire this transaction-owned SQL lock BEFORE reading.
// It covers receipt allocation, donation insertion, closing submission and review
// across processes, and is automatically released on commit/rollback.
public static class DatabaseWriteLock
{
    public static async Task<IDbContextTransaction?> BeginAsync(AppDbContext db)
    {
        if (!db.Database.IsRelational()) return null; // isolated unit tests only
        var transaction = await db.Database.BeginTransactionAsync();
        try
        {
            var resource = $"Coshkat:write:{db.GetCurrentTenantId()}";
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                DECLARE @result int;
                EXEC @result = sys.sp_getapplock @Resource={resource},
                    @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000;
                IF @result < 0 THROW 51000, 'Could not acquire application write lock', 1;
                """);
            return transaction;
        }
        catch { await transaction.DisposeAsync(); throw; }
    }
}
