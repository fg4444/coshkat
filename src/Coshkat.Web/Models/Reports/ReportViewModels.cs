using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Coshkat.Web.Models.Reports;

public class ReportFilterViewModel
{
    [Display(Name = "من تاريخ")]
    [DataType(DataType.Date)]
    public DateTime? FromDate { get; set; }

    [Display(Name = "إلى تاريخ")]
    [DataType(DataType.Date)]
    public DateTime? ToDate { get; set; }

    [Display(Name = "الموقع")]
    public int? LocationId { get; set; }

    [Display(Name = "المشروع")]
    public int? ProjectId { get; set; }

    [Display(Name = "التصنيف")]
    public int? CategoryId { get; set; }

    [Display(Name = "الموظف")]
    public string? EmployeeId { get; set; }

    [Display(Name = "نوع التقرير")]
    public string GroupBy { get; set; } = "Project";

    public IEnumerable<SelectListItem> Locations { get; set; } = [];
    public IEnumerable<SelectListItem> Projects { get; set; } = [];
    public IEnumerable<SelectListItem> Categories { get; set; } = [];
    public IEnumerable<SelectListItem> Employees { get; set; } = [];
}

public class ReportResultViewModel
{
    public ReportFilterViewModel Filter { get; set; } = new();
    public List<ReportRow> Rows { get; set; } = [];
    public decimal GrandTotal { get; set; }
    public int GrandCount { get; set; }
    public decimal CashTotal { get; set; }
    public decimal PosTotal { get; set; }
    public decimal BankTransferTotal { get; set; }
    public int InKindCount { get; set; }
}

public class ReportRow
{
    public string GroupName { get; set; } = string.Empty;
    public int Count { get; set; }
    public decimal Amount { get; set; }
}
