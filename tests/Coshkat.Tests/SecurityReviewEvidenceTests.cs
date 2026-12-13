using System.Security.Claims;
using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Controllers;
using Coshkat.Web.Services;
using Coshkat.Web.Services.Audit;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Coshkat.Tests;

// Regression tests converted from the original red-team evidence.
// All data is isolated in EF InMemory; no production database or outbound messages.
public class SecurityReviewEvidenceTests
{
    private static ServiceProvider Services()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(Guid.NewGuid().ToString()));
        services.AddIdentityCore<ApplicationUser>().AddRoles<ApplicationRole>()
            .AddEntityFrameworkStores<AppDbContext>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task NewIdentityUserGetsTenantAndIsVisible()
    {
        using var services = Services();
        var db = services.GetRequiredService<AppDbContext>();
        db.Users.Add(new ApplicationUser { UserName = "audit", Email = "audit@example.invalid" });
        await db.SaveChangesAsync();
        Assert.Equal(1, (await db.Users.IgnoreQueryFilters().SingleAsync()).TenantId);
        Assert.Single(await db.Users.ToListAsync());
    }

    [Fact]
    public async Task ReceiptAdvancesAfterPersistedDonation()
    {
        using var services = Services();
        var db = services.GetRequiredService<AppDbContext>();
        var generator = new ReceiptNumberGenerator(db);
        var date = new DateTime(2026, 10, 28);
        var first = await generator.NextAsync(1, date);
        db.Donations.Add(new Donation { LocationId = 1, Date = date, ReceiptNumber = first });
        await db.SaveChangesAsync();
        Assert.NotEqual(first, await generator.NextAsync(1, date));
    }

    [Theory]
    [InlineData(false, 1, true)]
    [InlineData(true, 1, true)]
    [InlineData(false, 2, false)]
    [InlineData(true, 2, false)]
    public async Task SupervisorCanOnlyChangeOwnLocationClosing(bool reject, int locationId, bool denied)
    {
        using var services = Services();
        var db = services.GetRequiredService<AppDbContext>();
        var user = new ApplicationUser { Id = "audit-supervisor", TenantId = 1, LocationId = locationId };
        db.Users.Add(user);
        var closing = new DailyClosing { TenantId = 1, LocationId = 2,
            EmployeeId = "other-employee", Status = DailyClosingStatus.Submitted };
        db.DailyClosings.Add(closing);
        await db.SaveChangesAsync();
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Role, UserRoles.Supervisor)
        }, "audit")) };
        var controller = new DailyClosingsController(db,
            services.GetRequiredService<UserManager<ApplicationUser>>(), new NoAudit()) {
            ControllerContext = new ControllerContext { HttpContext = http },
            TempData = new TempDataDictionary(http, new MemoryTempData())
        };
        var result = reject ? await controller.Reject(closing.Id, "isolated audit") : await controller.Approve(closing.Id);
        if (denied) Assert.IsType<ForbidResult>(result);
        Assert.Equal(denied ? DailyClosingStatus.Submitted : reject ? DailyClosingStatus.Rejected : DailyClosingStatus.Approved, closing.Status);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task SupervisorCanOnlyViewOwnLocationDonation(int locationId, bool denied)
    {
        using var services = Services();
        var db = services.GetRequiredService<AppDbContext>();
        var user = new ApplicationUser { Id = "audit-supervisor", TenantId = 1, LocationId = locationId };
        db.Users.Add(user);
        var location = new Location { Id = 2, TenantId = 1, Name = "Other branch" };
        var project = new Project { Id = 1, TenantId = 1, Name = "Audit project" };
        db.Locations.Add(location);
        db.Projects.Add(project);
        var donation = new Donation { TenantId = 1, LocationId = 2, ProjectId = 1,
            EmployeeId = "other", ReceiptNumber = "audit-only", Amount = 1 };
        db.Donations.Add(donation);
        await db.SaveChangesAsync();
        var http = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(new[] {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Role, UserRoles.Supervisor)
        }, "audit")) };
        var controller = new DonationsController(db, services.GetRequiredService<UserManager<ApplicationUser>>(),
            new ReceiptNumberGenerator(db), null!, new NoAudit()) {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
        var result = await controller.Details(donation.Id);
        if (denied) Assert.IsType<ForbidResult>(result);
        else Assert.IsType<ViewResult>(result);
    }

    private sealed class NoAudit : IAuditService
    {
        public Task LogAsync(string action, string entityName, string? entityId = null, string? details = null)
            => Task.CompletedTask;
    }
    private sealed class MemoryTempData : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
