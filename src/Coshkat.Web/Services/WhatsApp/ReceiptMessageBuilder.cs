using System.Globalization;
using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;

namespace Coshkat.Web.Services.WhatsApp;

public static class ReceiptMessageBuilder
{
    public static string Build(Donation donation, string organizationName)
    {
        var paymentLabel = donation.PaymentType switch
        {
            PaymentType.Cash => "نقدي",
            PaymentType.POS => "شبكة POS",
            PaymentType.BankTransfer => "تحويل بنكي",
            PaymentType.InKind => "تبرع عيني",
            _ => "—"
        };

        var lines = new List<string>
        {
            $"*{organizationName}*",
            "شكراً لتبرعكم الكريم 🌹",
            "",
            $"*رقم الإيصال:* {donation.ReceiptNumber}",
            $"*التاريخ:* {BusinessTime.ToLocal(donation.Date).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)}",
            $"*المشروع:* {donation.Project?.Name}",
            $"*الموقع:* {donation.Location?.Name}",
            $"*المبلغ:* {donation.Amount.ToString("N2", CultureInfo.InvariantCulture)} {donation.Currency}",
            $"*طريقة الدفع:* {paymentLabel}"
        };

        if (!string.IsNullOrWhiteSpace(donation.InKindDescription))
            lines.Add($"*الوصف:* {donation.InKindDescription}");

        lines.Add("");
        lines.Add("جزاكم الله خيراً 🤲");

        return string.Join("\n", lines);
    }
}
