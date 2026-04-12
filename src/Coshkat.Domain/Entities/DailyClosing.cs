using Coshkat.Domain.Common;
using Coshkat.Domain.Enums;

namespace Coshkat.Domain.Entities;

public class DailyClosing : TenantBaseEntity
{
    public string EmployeeId { get; set; } = string.Empty;

    public int LocationId { get; set; }
    public Location? Location { get; set; }

    public DateTime Date { get; set; }

    public decimal TotalCash { get; set; }
    public decimal TotalPOS { get; set; }
    public decimal TotalBankTransfer { get; set; }
    public int TotalInKindCount { get; set; }
    public decimal GrandTotal { get; set; }

    public DailyClosingStatus Status { get; set; } = DailyClosingStatus.Draft;
    public DateTime? SubmittedAt { get; set; }
    public string? ApprovedById { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? RejectionReason { get; set; }

    public ICollection<Donation> Donations { get; set; } = [];
}
