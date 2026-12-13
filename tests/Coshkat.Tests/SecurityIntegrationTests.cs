using System.Net;
using System.Text.RegularExpressions;
using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Coshkat.Tests;

public sealed class SqlSecurityFactAttribute : FactAttribute
{
    public SqlSecurityFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("COSHKAT_TEST_SQL")))
            Skip = "Set COSHKAT_TEST_SQL to a local SQL Server connection; tests create and remove their own isolated database.";
    }
}

public sealed class SecurityIntegrationTests : IAsyncLifetime
{
    private WebApplicationFactory<Program>? _factory;
    private string? _connection;
    private readonly string _database = "CoshkatSecurityTest_" + Guid.NewGuid().ToString("N");
    private readonly string _password = "T!" + Guid.NewGuid().ToString("N");

    public Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable("COSHKAT_TEST_SQL");
        if (string.IsNullOrEmpty(server)) return Task.CompletedTask;
        _connection = new SqlConnectionStringBuilder(server) { InitialCatalog = _database }.ConnectionString;
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            var settings = new Dictionary<string, string?> {
                ["ConnectionStrings:DefaultConnection"] = _connection,
                ["Database:RunSetupOnStartup"] = "true",
                ["Seed:AdminEmail"] = "test-admin@example.invalid",
                ["Seed:AdminPassword"] = _password,
                ["WhatsApp:Enabled"] = "false",
                ["Serilog:MinimumLevel:Default"] = "Warning"
            };
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings));
            builder.ConfigureServices(services => {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                services.RemoveAll<AppDbContext>();
                services.AddDbContext<AppDbContext>(o => o.UseSqlServer(_connection));
                services.RemoveAll<IConfiguration>();
                services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
            });
        });
        // Start once so migrations and isolated seed data are ready.
        _ = _factory.Services;
        using var scope = _factory.Services.CreateScope();
        var actual = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetDbConnection().Database;
        if (actual != _database) throw new InvalidOperationException("Test database isolation failed.");
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null) await _factory.DisposeAsync();
        if (_connection is null) return;
        var builder = new SqlConnectionStringBuilder(_connection);
        if (builder.InitialCatalog != _database || !_database.StartsWith("CoshkatSecurityTest_", StringComparison.Ordinal))
            throw new InvalidOperationException("Refusing to delete a non-test database.");
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(_connection).Options);
        await db.Database.EnsureDeletedAsync();
    }

    [SqlSecurityFact]
    public async Task ConcurrentReceiptWritesAreUniqueAndAudited()
    {
        var numbers = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ => {
            using var scope = _factory!.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await using var transaction = await DatabaseWriteLock.BeginAsync(db);
            var location = await db.Locations.FirstAsync();
            var project = await db.Projects.FirstAsync();
            var user = await db.Users.FirstAsync();
            var now = DateTime.UtcNow;
            var number = await new ReceiptNumberGenerator(db).NextAsync(location.Id, now);
            db.Donations.Add(new Donation { ReceiptNumber = number, Date = now, LocationId = location.Id,
                ProjectId = project.Id, EmployeeId = user.Id, Amount = 1, PaymentType = PaymentType.Cash });
            await db.SaveChangesAsync();
            await transaction!.CommitAsync();
            return number;
        }));
        Assert.Equal(12, numbers.Distinct().Count());
        using var check = _factory!.Services.CreateScope();
        var context = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(12, await context.Donations.CountAsync());
        Assert.Equal(12, await context.AuditLogs.CountAsync(a => a.EntityName == "Donation" && a.Action == "Added"));
    }

    [SqlSecurityFact]
    public async Task ConcurrentClosingSubmissionCountsEachDonationOnce()
    {
        using var client = _factory!.CreateClient(new WebApplicationFactoryClientOptions {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = await db.Users.FirstAsync();
            var location = await db.Locations.FirstAsync();
            user.LocationId = location.Id;
            db.Donations.Add(new Donation { ReceiptNumber = "closing-probe", Date = DateTime.UtcNow,
                LocationId = location.Id, ProjectId = (await db.Projects.FirstAsync()).Id,
                EmployeeId = user.Id, Amount = 7, PaymentType = PaymentType.Cash });
            await db.SaveChangesAsync();
        }
        await Login(client);
        var token = Token(await client.GetStringAsync("/DailyClosings/Today"));
        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => client.PostAsync("/DailyClosings/Submit",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }))));
        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Redirect, response.StatusCode));
        using var check = _factory.Services.CreateScope();
        var context = check.ServiceProvider.GetRequiredService<AppDbContext>();
        var closing = await context.DailyClosings.Include(c => c.Donations).SingleAsync();
        Assert.Equal(7, closing.GrandTotal);
        Assert.Single(closing.Donations);
        Assert.Equal(BusinessTime.Today, closing.Date);
    }

    [SqlSecurityFact]
    public async Task FinancialRollbackAlsoRollsBackAudit()
    {
        using (var scope = _factory!.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await using var transaction = await DatabaseWriteLock.BeginAsync(db);
            db.Donors.Add(new Donor { FullName = "rollback-probe" });
            await db.SaveChangesAsync();
            // No commit: simulate a later step failing.
        }
        using var check = _factory!.Services.CreateScope();
        var context = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await context.Donors.AnyAsync(d => d.FullName == "rollback-probe"));
        Assert.False(await context.AuditLogs.AnyAsync(a => a.EntityName == "Donor"));
    }

    [SqlSecurityFact]
    public async Task DisablingAccountRevokesExistingCookieOnNextRequest()
    {
        using var client = _factory!.CreateClient(new WebApplicationFactoryClientOptions {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        await Login(client);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Admin/Users")).StatusCode);
        using (var scope = _factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = (await users.FindByEmailAsync("test-admin@example.invalid"))!;
            user.IsActive = false;
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }
        var denied = await client.GetAsync("/Admin/Users");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.Contains("/Account/Login", denied.Headers.Location!.ToString());
    }

    [SqlSecurityFact]
    public async Task AdminCannotDisableLastAdminAndFailedPasswordChangeRollsBack()
    {
        using var client = _factory!.CreateClient(new WebApplicationFactoryClientOptions {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        await Login(client);
        string id;
        using (var scope = _factory.Services.CreateScope())
            id = (await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>()
                .FindByEmailAsync("test-admin@example.invalid"))!.Id;
        var page = await client.GetStringAsync("/Admin/Users");
        var response = await client.PostAsync("/Admin/Users/Delete", new FormUrlEncodedContent(new Dictionary<string, string> {
            ["id"] = id, ["__RequestVerificationToken"] = Token(page)
        }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        page = await client.GetStringAsync("/Admin/Users/Edit/" + id);
        response = await client.PostAsync("/Admin/Users/Save", new FormUrlEncodedContent(new Dictionary<string, string> {
            ["Id"] = id, ["FullName"] = "must-rollback", ["Email"] = "test-admin@example.invalid",
            ["Role"] = "Admin", ["IsActive"] = "true", ["Password"] = "abcdefghijklmnop",
            ["__RequestVerificationToken"] = Token(page)
        }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); // validation form, not success redirect
        using var check = _factory.Services.CreateScope();
        var manager = check.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var account = (await manager.FindByIdAsync(id))!;
        Assert.NotEqual("must-rollback", account.FullName);
        Assert.True(await manager.IsInRoleAsync(account, "Admin"));
        Assert.True(await manager.CheckPasswordAsync(account, _password));
    }

    private async Task Login(HttpClient client)
    {
        var page = await client.GetStringAsync("/Account/Login");
        var response = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string> {
            ["Email"] = "test-admin@example.invalid", ["Password"] = _password,
            ["__RequestVerificationToken"] = Token(page)
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }
    private static string Token(string html) => WebUtility.HtmlDecode(Regex.Match(html,
        "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value);
}
