using Coshkat.Domain.Entities;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Coshkat.Tests;

public class ReceiptNumberGeneratorTests
{
    private static AppDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new AppDbContext(options);
    }

    [Fact]
    public async Task Next_StartsAt_0001_When_NoDonations()
    {
        using var db = CreateDb();
        var gen = new ReceiptNumberGenerator(db);
        var receipt = await gen.NextAsync(1, new DateTime(2026, 4, 12));
        Assert.Equal("LOC01-20260412-0001", receipt);
    }

    [Fact]
    public async Task Next_Increments_PerLocation_PerDay()
    {
        using var db = CreateDb();
        var gen = new ReceiptNumberGenerator(db);
        var day = new DateTime(2026, 4, 12, 9, 0, 0);

        db.Donations.Add(new Donation { LocationId = 1, Date = day, ProjectId = 1, Amount = 10, ReceiptNumber = "LOC01-20260412-0001" });
        db.Donations.Add(new Donation { LocationId = 1, Date = day.AddHours(1), ProjectId = 1, Amount = 20, ReceiptNumber = "LOC01-20260412-0002" });
        await db.SaveChangesAsync();

        var next = await gen.NextAsync(1, day);
        Assert.Equal("LOC01-20260412-0003", next);
    }

    [Fact]
    public async Task Next_IsIndependent_PerLocation()
    {
        using var db = CreateDb();
        var gen = new ReceiptNumberGenerator(db);
        var day = new DateTime(2026, 4, 12);

        db.Donations.Add(new Donation { LocationId = 1, Date = day, ProjectId = 1, Amount = 10, ReceiptNumber = "LOC01-20260412-0001" });
        db.Donations.Add(new Donation { LocationId = 1, Date = day, ProjectId = 1, Amount = 10, ReceiptNumber = "LOC01-20260412-0002" });
        await db.SaveChangesAsync();

        var loc2 = await gen.NextAsync(2, day);
        Assert.Equal("LOC02-20260412-0001", loc2);
    }

    [Fact]
    public async Task Next_Resets_OnNewDay()
    {
        using var db = CreateDb();
        var gen = new ReceiptNumberGenerator(db);
        var day1 = new DateTime(2026, 4, 11);
        var day2 = new DateTime(2026, 4, 12);

        db.Donations.Add(new Donation { LocationId = 1, Date = day1, ProjectId = 1, Amount = 10, ReceiptNumber = "LOC01-20260411-0001" });
        db.Donations.Add(new Donation { LocationId = 1, Date = day1.AddHours(5), ProjectId = 1, Amount = 10, ReceiptNumber = "LOC01-20260411-0002" });
        await db.SaveChangesAsync();

        var nextDay = await gen.NextAsync(1, day2);
        Assert.Equal("LOC01-20260412-0001", nextDay);
    }
}
