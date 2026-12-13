using System.Net;
using System.Text;
using Coshkat.Domain.Entities;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Services;
using Coshkat.Web.Services.WhatsApp;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Coshkat.Tests;

public class SecurityBoundaryTests
{
    [Fact]
    public async Task CrossTenantWriteIsRejected()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.Locations.Add(new Location { TenantId = 2, Name = "other tenant" });
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }

    [Theory]
    [InlineData("2026-10-27T20:59:59Z", 27)]
    [InlineData("2026-10-27T21:00:00Z", 28)]
    public void SaudiBusinessDateChangesAtLocalMidnight(string utc, int expectedDay)
    {
        var instant = DateTime.Parse(utc, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AdjustToUniversal);
        Assert.Equal(expectedDay, BusinessTime.LocalDate(instant).Day);
    }

    [Theory]
    [InlineData("{\"sent\":\"true\",\"id\":1}", true)]
    [InlineData("{\"sent\":false,\"error\":\"invalid token\"}", false)]
    [InlineData("{\"error\":\"invalid token\"}", false)]
    [InlineData("not json", false)]
    public async Task WhatsAppRequiresProviderAcknowledgement(string response, bool expected)
    {
        using var http = new HttpClient(new StubHandler(response));
        var service = new UltraMsgWhatsAppService(http, Options.Create(new WhatsAppOptions {
            Enabled = true, InstanceId = "instance123", Token = "test-only"
        }), NullLogger<UltraMsgWhatsAppService>.Instance);
        Assert.Equal(expected, (await service.SendTextAsync("0500000000", "test")).Success);
    }

    private sealed class StubHandler(string response) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(response, Encoding.UTF8, "application/json") });
    }
}
