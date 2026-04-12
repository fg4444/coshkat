using Coshkat.Domain.Enums;

namespace Coshkat.Web.Models.DailyClosings;

public class DailyClosingListItemViewModel
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public decimal GrandTotal { get; set; }
    public DailyClosingStatus Status { get; set; }
    public DateTime? SubmittedAt { get; set; }
}

public class DailyClosingTodayViewModel
{
    public int LocationId { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public int DonationCount { get; set; }
    public decimal TotalCash { get; set; }
    public decimal TotalPOS { get; set; }
    public decimal TotalBankTransfer { get; set; }
    public int TotalInKindCount { get; set; }
    public decimal GrandTotal { get; set; }
    public bool HasOpenDraft { get; set; }
    public bool CanSubmit { get; set; }
    public string? BlockedReason { get; set; }
}

public class DailyClosingDetailsViewModel
{
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public decimal TotalCash { get; set; }
    public decimal TotalPOS { get; set; }
    public decimal TotalBankTransfer { get; set; }
    public int TotalInKindCount { get; set; }
    public decimal GrandTotal { get; set; }
    public DailyClosingStatus Status { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public string? ApprovedByName { get; set; }
    public string? RejectionReason { get; set; }
    public List<DonationLineViewModel> Donations { get; set; } = [];
}

public class DonationLineViewModel
{
    public int Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public DateTime Time { get; set; }
    public string ProjectName { get; set; } = string.Empty;
    public string? DonorName { get; set; }
    public decimal Amount { get; set; }
    public PaymentType PaymentType { get; set; }
}
