using Coshkat.Domain.Common;
using Coshkat.Domain.Enums;

namespace Coshkat.Domain.Entities;

public class Donation : TenantBaseEntity
{
    public string ReceiptNumber { get; set; } = string.Empty;
    public DateTime Date { get; set; } = DateTime.UtcNow;

    public int? DonorId { get; set; }
    public Donor? Donor { get; set; }
    public string? DonorPhoneSnapshot { get; set; }

    public int ProjectId { get; set; }
    public Project? Project { get; set; }

    public int LocationId { get; set; }
    public Location? Location { get; set; }

    public string EmployeeId { get; set; } = string.Empty;

    public decimal Amount { get; set; }
    public string Currency { get; set; } = "SAR";
    public PaymentType PaymentType { get; set; }
    public string? InKindDescription { get; set; }
    public string? Notes { get; set; }

    public bool ReceiptSentViaWhatsApp { get; set; }
    public DateTime? WhatsAppSentAt { get; set; }

    public int? DailyClosingId { get; set; }
    public DailyClosing? DailyClosing { get; set; }
}
