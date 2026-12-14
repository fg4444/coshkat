using Microsoft.AspNetCore.Mvc.Rendering;

namespace Coshkat.Web.Models.Finance;

public class FinanceFilter
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int? LocationId { get; set; }
    public int Page { get; set; } = 1;
}

public class FinanceViewModel
{
    public FinanceFilter Filter { get; set; } = new();
    public IEnumerable<SelectListItem> Locations { get; set; } = [];

    public decimal Total { get; set; }
    public int Count { get; set; }
    public decimal PosTotal { get; set; }
    public decimal BankTransferTotal { get; set; }
    public decimal OtherTotal { get; set; }

    public List<FinanceGroupRow> ByPaymentType { get; set; } = [];
    public List<FinanceGroupRow> ByDay { get; set; } = [];
    public List<FinanceGroupRow> ByLocation { get; set; } = [];
    public List<FinanceGroupRow> ByProject { get; set; } = [];

    public List<FinanceDonationRow> Donations { get; set; } = [];
    public int TotalPages { get; set; }
}

public class FinanceGroupRow
{
    public string Name { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Amount { get; set; }
    public decimal Pos { get; set; }
    public decimal BankTransfer { get; set; }
}

public class FinanceDonationRow
{
    public int Id { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public DateTime LocalDate { get; set; }
    public string Location { get; set; } = string.Empty;
    public string Project { get; set; } = string.Empty;
    public string Employee { get; set; } = string.Empty;
    public string PaymentType { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string? DonorPhone { get; set; }
}

public class DonorExportRow
{
    public string Phone { get; set; } = string.Empty;
    public string? Name { get; set; }
    public int Count { get; set; }
    public decimal Total { get; set; }
    public DateTime LastDonation { get; set; }
}
