using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Web.Services.WhatsApp;
using Xunit;

namespace Coshkat.Tests;

public class ReceiptMessageBuilderTests
{
    private static Donation Sample(PaymentType pt = PaymentType.Cash, string? inKind = null) => new()
    {
        ReceiptNumber = "LOC01-20260412-0001",
        Date = new DateTime(2026, 4, 12, 10, 30, 0, DateTimeKind.Utc),
        Amount = 150.75m,
        Currency = "SAR",
        PaymentType = pt,
        InKindDescription = inKind,
        Project = new Project { Name = "كفالة يتيم" },
        Location = new Location { Name = "الرياض" }
    };

    [Fact]
    public void Build_Includes_ReceiptNumber_Amount_And_Project()
    {
        var msg = ReceiptMessageBuilder.Build(Sample(), "جمعية البر");
        Assert.Contains("LOC01-20260412-0001", msg);
        Assert.Contains("كفالة يتيم", msg);
        Assert.Contains("الرياض", msg);
        Assert.Contains("جمعية البر", msg);
        Assert.Contains("150", msg);
    }

    [Fact]
    public void Build_Shows_Riyadh_Time_And_Gregorian_Date_Whatever_The_Server_Zone()
    {
        var msg = ReceiptMessageBuilder.Build(Sample(), "X");
        Assert.Contains("2026-04-12 13:30", msg);
        Assert.Contains("150.75", msg);
    }

    [Theory]
    [InlineData(PaymentType.Cash, "نقدي")]
    [InlineData(PaymentType.POS, "شبكة POS")]
    [InlineData(PaymentType.BankTransfer, "تحويل بنكي")]
    [InlineData(PaymentType.InKind, "تبرع عيني")]
    public void Build_Maps_PaymentType_Arabic(PaymentType pt, string expected)
    {
        var msg = ReceiptMessageBuilder.Build(Sample(pt), "X");
        Assert.Contains(expected, msg);
    }

    [Fact]
    public void Build_Includes_InKindDescription_When_Provided()
    {
        var msg = ReceiptMessageBuilder.Build(Sample(PaymentType.InKind, "5 كراتين تمر"), "X");
        Assert.Contains("5 كراتين تمر", msg);
    }

    [Fact]
    public void Build_Omits_InKindDescription_When_Null()
    {
        var msg = ReceiptMessageBuilder.Build(Sample(PaymentType.Cash), "X");
        Assert.DoesNotContain("الوصف:", msg);
    }
}
