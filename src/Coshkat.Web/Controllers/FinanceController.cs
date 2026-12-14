using ClosedXML.Excel;
using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Models.Finance;
using Coshkat.Web.Services;
using Coshkat.Web.Services.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Controllers;

/// <summary>صفحة المالية: كل تبرع، وكم دخل للحسابات (شبكة / تحويل) حسب اليوم والموقع والمشروع، مع تصدير إكسل.</summary>
[Authorize]
public class FinanceController : Controller
{
    private const int PageSize = 50;
    private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public FinanceController(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [Authorize(Policy = "FinanceOrAdmin")]
    public async Task<IActionResult> Index(FinanceFilter filter)
    {
        if (!Normalize(filter)) return BadRequest("اختر فترة صحيحة لا تتجاوز سنة");

        var donations = await LoadAsync(filter);
        var names = await EmployeeNamesAsync(donations);

        var vm = new FinanceViewModel
        {
            Filter = filter,
            Locations = await _db.Locations.OrderBy(l => l.Name)
                .Select(l => new SelectListItem { Value = l.Id.ToString(), Text = l.Name }).ToListAsync(),
        };
        FillTotals(vm, donations);

        vm.TotalPages = Math.Max(1, (int)Math.Ceiling(donations.Count / (double)PageSize));
        filter.Page = Math.Clamp(filter.Page, 1, vm.TotalPages);
        vm.Donations = donations
            .OrderByDescending(d => d.Date)
            .Skip((filter.Page - 1) * PageSize).Take(PageSize)
            .Select(d => ToRow(d, names)).ToList();

        return View(vm);
    }

    /// <summary>ملف إكسل للمالية: ملخص + كل التبرعات + التقسيمات.</summary>
    [Authorize(Policy = "FinanceOrAdmin")]
    public async Task<IActionResult> Excel(FinanceFilter filter)
    {
        if (!Normalize(filter)) return BadRequest("اختر فترة صحيحة لا تتجاوز سنة");

        var donations = await LoadAsync(filter);
        var names = await EmployeeNamesAsync(donations);
        var vm = new FinanceViewModel { Filter = filter };
        FillTotals(vm, donations);

        var period = $"{filter.FromDate:yyyy-MM-dd} إلى {filter.ToDate:yyyy-MM-dd}";
        using var wb = new XLWorkbook();

        var summary = NewSheet(wb, "الملخص");
        summary.Cell(1, 1).Value = "تقرير المالية";
        summary.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
        summary.Cell(2, 1).Value = "الفترة";
        summary.Cell(2, 2).Value = period;
        if (filter.LocationId.HasValue)
        {
            summary.Cell(3, 1).Value = "الموقع";
            summary.Cell(3, 2).Value = await _db.Locations.Where(l => l.Id == filter.LocationId).Select(l => l.Name).FirstOrDefaultAsync() ?? "—";
        }
        var r = 5;
        foreach (var (label, value) in new (string, decimal)[]
                 {
                     ("الإجمالي الداخل", vm.Total), ("شبكة", vm.PosTotal), ("تحويل بنكي", vm.BankTransferTotal),
                 })
        {
            summary.Cell(r, 1).Value = label;
            summary.Cell(r, 2).Value = value;
            summary.Cell(r, 2).Style.NumberFormat.Format = "#,##0.00";
            r++;
        }
        if (vm.OtherTotal > 0)
        {
            summary.Cell(r, 1).Value = "أنواع قديمة (نقدي)";
            summary.Cell(r, 2).Value = vm.OtherTotal;
            summary.Cell(r, 2).Style.NumberFormat.Format = "#,##0.00";
            r++;
        }
        summary.Cell(r, 1).Value = "عدد التبرعات";
        summary.Cell(r, 2).Value = vm.Count;
        summary.Range(5, 1, r, 1).Style.Font.SetBold();
        summary.Columns().AdjustToContents();

        var list = NewSheet(wb, "التبرعات");
        WriteHeader(list, "رقم الإيصال", "التاريخ", "الوقت", "الموقع", "المشروع", "الموظف", "نوع الدفع", "المبلغ", "جوال المتبرع");
        var row = 2;
        foreach (var d in donations.OrderBy(d => d.Date))
        {
            var x = ToRow(d, names);
            list.Cell(row, 1).Value = x.ReceiptNumber;
            list.Cell(row, 2).Value = x.LocalDate.Date;
            list.Cell(row, 2).Style.DateFormat.Format = "yyyy-mm-dd";
            list.Cell(row, 3).Value = x.LocalDate.ToString("HH:mm");
            list.Cell(row, 4).Value = x.Location;
            list.Cell(row, 5).Value = x.Project;
            list.Cell(row, 6).Value = x.Employee;
            list.Cell(row, 7).Value = x.PaymentType;
            list.Cell(row, 8).Value = x.Amount;
            list.Cell(row, 8).Style.NumberFormat.Format = "#,##0.00";
            list.Cell(row, 9).Value = x.DonorPhone ?? "";
            row++;
        }
        if (row > 2)
        {
            list.Cell(row, 7).Value = "الإجمالي";
            list.Cell(row, 8).FormulaA1 = $"SUM(H2:H{row - 1})";
            list.Cell(row, 8).Style.NumberFormat.Format = "#,##0.00";
            list.Range(row, 1, row, 9).Style.Font.SetBold();
        }
        Finish(list);

        WriteGroupSheet(wb, "حسب اليوم", "اليوم", vm.ByDay);
        WriteGroupSheet(wb, "حسب الموقع", "الموقع", vm.ByLocation);
        WriteGroupSheet(wb, "حسب المشروع", "المشروع", vm.ByProject);

        await _audit.LogAsync("ExportFinanceExcel", "Donation", null, $"{period} ({vm.Count})");
        return File(Save(wb), ExcelType, $"finance_{filter.FromDate:yyyyMMdd}_{filter.ToDate:yyyyMMdd}.xlsx");
    }

    /// <summary>أرقام المتبرعين (بدون تكرار) مع مجموع تبرعاتهم وآخر تبرع. للمشرف والمالية والمدير.</summary>
    [Authorize(Policy = "DonorExport")]
    public async Task<IActionResult> DonorsExcel(DateTime? fromDate, DateTime? toDate)
    {
        var query = _db.Donations.AsNoTracking().Include(d => d.Donor).AsQueryable();
        if (fromDate.HasValue) query = query.Where(d => d.Date >= BusinessTime.StartUtc(fromDate.Value));
        if (toDate.HasValue && toDate.Value < DateTime.MaxValue.Date)
            query = query.Where(d => d.Date < BusinessTime.StartUtc(toDate.Value.AddDays(1)));

        var data = await query
            .Select(d => new
            {
                Phone = d.Donor != null && d.Donor.PhoneNumber != null ? d.Donor.PhoneNumber : d.DonorPhoneSnapshot,
                Name = d.Donor != null ? d.Donor.FullName : null,
                d.Amount,
                d.PaymentType,
                d.Date
            })
            .Where(d => d.Phone != null && d.Phone != "")
            .ToListAsync();

        var donors = data
            .GroupBy(d => d.Phone!.Trim())
            .Select(g => new DonorExportRow
            {
                Phone = g.Key,
                Name = g.OrderByDescending(x => x.Date).Select(x => x.Name).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                Count = g.Count(),
                Total = g.Where(x => x.PaymentType != PaymentType.InKind).Sum(x => x.Amount),
                LastDonation = BusinessTime.LocalDate(g.Max(x => x.Date))
            })
            .OrderByDescending(x => x.LastDonation).ThenByDescending(x => x.Total)
            .ToList();

        using var wb = new XLWorkbook();
        var ws = NewSheet(wb, "المتبرعين");
        WriteHeader(ws, "رقم الجوال", "الاسم", "عدد التبرعات", "مجموع التبرعات", "آخر تبرع");
        var row = 2;
        foreach (var d in donors)
        {
            ws.Cell(row, 1).Value = d.Phone;          // نص، عشان ما يضيع الصفر أو +
            ws.Cell(row, 2).Value = d.Name ?? "";
            ws.Cell(row, 3).Value = d.Count;
            ws.Cell(row, 4).Value = d.Total;
            ws.Cell(row, 4).Style.NumberFormat.Format = "#,##0.00";
            ws.Cell(row, 5).Value = d.LastDonation;
            ws.Cell(row, 5).Style.DateFormat.Format = "yyyy-mm-dd";
            row++;
        }
        Finish(ws);

        var range = fromDate.HasValue || toDate.HasValue ? $"{fromDate:yyyy-MM-dd} إلى {toDate:yyyy-MM-dd}" : "كل الفترات";
        await _audit.LogAsync("ExportDonorPhones", "Donor", null, $"{range} ({donors.Count})");
        return File(Save(wb), ExcelType, $"donors_{BusinessTime.Today:yyyyMMdd}.xlsx");
    }

    // ───────────── helpers ─────────────

    private static bool Normalize(FinanceFilter f)
    {
        f.FromDate ??= new DateTime(BusinessTime.Today.Year, BusinessTime.Today.Month, 1);
        f.ToDate ??= BusinessTime.Today;
        return !(f.ToDate < f.FromDate || f.ToDate >= DateTime.MaxValue.Date ||
                 (f.ToDate.Value - f.FromDate.Value).TotalDays > 366);
    }

    private async Task<List<Donation>> LoadAsync(FinanceFilter f)
    {
        var fromUtc = BusinessTime.StartUtc(f.FromDate!.Value);
        var toUtc = BusinessTime.StartUtc(f.ToDate!.Value.AddDays(1));
        var q = _db.Donations.AsNoTracking()
            .Include(d => d.Project).Include(d => d.Location).Include(d => d.Donor)
            .Where(d => d.Date >= fromUtc && d.Date < toUtc && d.PaymentType != PaymentType.InKind);
        if (f.LocationId.HasValue) q = q.Where(d => d.LocationId == f.LocationId.Value);
        return await q.ToListAsync();
    }

    private async Task<Dictionary<string, string>> EmployeeNamesAsync(List<Donation> donations)
    {
        var ids = donations.Select(d => d.EmployeeId).Distinct().ToList();
        return await _db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
    }

    private static void FillTotals(FinanceViewModel vm, List<Donation> donations)
    {
        vm.Count = donations.Count;
        vm.Total = donations.Sum(d => d.Amount);
        vm.PosTotal = donations.Where(d => d.PaymentType == PaymentType.POS).Sum(d => d.Amount);
        vm.BankTransferTotal = donations.Where(d => d.PaymentType == PaymentType.BankTransfer).Sum(d => d.Amount);
        vm.OtherTotal = vm.Total - vm.PosTotal - vm.BankTransferTotal;

        vm.ByPaymentType = Group(donations, d => PaymentLabel(d.PaymentType)).OrderByDescending(x => x.Amount).ToList();
        vm.ByDay = Group(donations, d => BusinessTime.LocalDate(d.Date).ToString("yyyy-MM-dd")).OrderByDescending(x => x.Name).ToList();
        vm.ByLocation = Group(donations, d => d.Location?.Name ?? "—").OrderByDescending(x => x.Amount).ToList();
        vm.ByProject = Group(donations, d => d.Project?.Name ?? "—").OrderByDescending(x => x.Amount).ToList();
    }

    private static IEnumerable<FinanceGroupRow> Group(List<Donation> donations, Func<Donation, string> key) =>
        donations.GroupBy(key).Select(g => new FinanceGroupRow
        {
            Name = g.Key,
            Count = g.Count(),
            Amount = g.Sum(x => x.Amount),
            Pos = g.Where(x => x.PaymentType == PaymentType.POS).Sum(x => x.Amount),
            BankTransfer = g.Where(x => x.PaymentType == PaymentType.BankTransfer).Sum(x => x.Amount),
        });

    private static FinanceDonationRow ToRow(Donation d, Dictionary<string, string> names) => new()
    {
        Id = d.Id,
        ReceiptNumber = d.ReceiptNumber,
        LocalDate = BusinessTime.ToLocal(d.Date),
        Location = d.Location?.Name ?? "—",
        Project = d.Project?.Name ?? "—",
        Employee = names.GetValueOrDefault(d.EmployeeId, "—"),
        PaymentType = PaymentLabel(d.PaymentType),
        Amount = d.Amount,
        DonorPhone = d.Donor?.PhoneNumber ?? d.DonorPhoneSnapshot,
    };

    public static string PaymentLabel(PaymentType t) => t switch
    {
        PaymentType.POS => "شبكة",
        PaymentType.BankTransfer => "تحويل بنكي",
        PaymentType.Cash => "نقدي (قديم)",
        _ => "—"
    };

    private static IXLWorksheet NewSheet(XLWorkbook wb, string name)
    {
        var ws = wb.Worksheets.Add(name);
        ws.RightToLeft = true;
        return ws;
    }

    private static void WriteHeader(IXLWorksheet ws, params string[] headers)
    {
        for (var i = 0; i < headers.Length; i++) ws.Cell(1, i + 1).Value = headers[i];
        var h = ws.Range(1, 1, 1, headers.Length);
        h.Style.Font.SetBold().Font.SetFontColor(XLColor.White).Fill.SetBackgroundColor(XLColor.FromHtml("#0071E3"));
    }

    private static void Finish(IXLWorksheet ws)
    {
        ws.SheetView.FreezeRows(1);
        if (ws.LastRowUsed() is { } last && last.RowNumber() > 1) ws.RangeUsed()!.SetAutoFilter();
        ws.Columns().AdjustToContents();
    }

    private static void WriteGroupSheet(XLWorkbook wb, string sheet, string firstHeader, List<FinanceGroupRow> rows)
    {
        var ws = NewSheet(wb, sheet);
        WriteHeader(ws, firstHeader, "عدد التبرعات", "شبكة", "تحويل بنكي", "الإجمالي");
        var r = 2;
        foreach (var x in rows)
        {
            ws.Cell(r, 1).Value = x.Name;
            ws.Cell(r, 2).Value = x.Count;
            ws.Cell(r, 3).Value = x.Pos;
            ws.Cell(r, 4).Value = x.BankTransfer;
            ws.Cell(r, 5).Value = x.Amount;
            ws.Range(r, 3, r, 5).Style.NumberFormat.Format = "#,##0.00";
            r++;
        }
        Finish(ws);
    }

    private static byte[] Save(XLWorkbook wb)
    {
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
