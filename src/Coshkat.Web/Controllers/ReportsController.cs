using Coshkat.Web.Services;
using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Models.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Controllers;

[Authorize(Policy = "SupervisorOrAdmin")]
public class ReportsController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ReportsController(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(ReportFilterViewModel filter)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        filter.FromDate ??= new DateTime(BusinessTime.Today.Year, BusinessTime.Today.Month, 1);
        filter.ToDate ??= BusinessTime.Today;
        if (filter.ToDate < filter.FromDate || filter.ToDate >= DateTime.MaxValue.Date || (filter.ToDate.Value - filter.FromDate.Value).TotalDays > 366) return BadRequest("اختر فترة صحيحة لا تتجاوز سنة");

        await PopulateLookupsAsync(filter, user);

        var fromUtc = BusinessTime.StartUtc(filter.FromDate.Value);
        var toUtc = BusinessTime.StartUtc(filter.ToDate.Value.AddDays(1));

        var query = _db.Donations
            .Include(d => d.Project).ThenInclude(p => p!.Category)
            .Include(d => d.Location)
            .Where(d => d.Date >= fromUtc && d.Date < toUtc);

        if (User.IsInRole(UserRoles.Supervisor) && user.LocationId.HasValue)
            query = query.Where(d => d.LocationId == user.LocationId.Value);

        if (filter.LocationId.HasValue)
            query = query.Where(d => d.LocationId == filter.LocationId.Value);
        if (filter.ProjectId.HasValue)
            query = query.Where(d => d.ProjectId == filter.ProjectId.Value);
        if (filter.CategoryId.HasValue)
            query = query.Where(d => d.Project!.CategoryId == filter.CategoryId.Value);
        if (!string.IsNullOrEmpty(filter.EmployeeId))
            query = query.Where(d => d.EmployeeId == filter.EmployeeId);

        var donations = await query.ToListAsync();

        var result = new ReportResultViewModel
        {
            Filter = filter,
            GrandCount = donations.Count,
            GrandTotal = donations.Where(d => d.PaymentType != PaymentType.InKind).Sum(d => d.Amount),
            CashTotal = donations.Where(d => d.PaymentType == PaymentType.Cash).Sum(d => d.Amount),
            PosTotal = donations.Where(d => d.PaymentType == PaymentType.POS).Sum(d => d.Amount),
            BankTransferTotal = donations.Where(d => d.PaymentType == PaymentType.BankTransfer).Sum(d => d.Amount),
            InKindCount = donations.Count(d => d.PaymentType == PaymentType.InKind)
        };

        result.Rows = filter.GroupBy switch
        {
            "Location" => donations
                .GroupBy(d => d.Location?.Name ?? "—")
                .Select(g => new ReportRow { GroupName = g.Key, Count = g.Count(), Amount = g.Where(x => x.PaymentType != PaymentType.InKind).Sum(x => x.Amount) })
                .OrderByDescending(r => r.Amount).ToList(),
            "Category" => donations
                .GroupBy(d => d.Project?.Category?.Name ?? "—")
                .Select(g => new ReportRow { GroupName = g.Key, Count = g.Count(), Amount = g.Where(x => x.PaymentType != PaymentType.InKind).Sum(x => x.Amount) })
                .OrderByDescending(r => r.Amount).ToList(),
            "Employee" => await GroupByEmployeeAsync(donations),
            "PaymentType" => donations
                .GroupBy(d => d.PaymentType)
                .Select(g => new ReportRow
                {
                    GroupName = g.Key switch
                    {
                        PaymentType.Cash => "نقدي",
                        PaymentType.POS => "شبكة POS",
                        PaymentType.BankTransfer => "تحويل بنكي",
                        PaymentType.InKind => "عيني",
                        _ => "—"
                    },
                    Count = g.Count(),
                    Amount = g.Key == PaymentType.InKind ? 0 : g.Sum(x => x.Amount)
                })
                .OrderByDescending(r => r.Amount).ToList(),
            "Day" => donations
                .GroupBy(d => BusinessTime.LocalDate(d.Date))
                .Select(g => new ReportRow { GroupName = g.Key.ToString("yyyy-MM-dd"), Count = g.Count(), Amount = g.Where(x => x.PaymentType != PaymentType.InKind).Sum(x => x.Amount) })
                .OrderBy(r => r.GroupName).ToList(),
            _ => donations
                .GroupBy(d => d.Project?.Name ?? "—")
                .Select(g => new ReportRow { GroupName = g.Key, Count = g.Count(), Amount = g.Where(x => x.PaymentType != PaymentType.InKind).Sum(x => x.Amount) })
                .OrderByDescending(r => r.Amount).ToList()
        };

        return View(result);
    }

    private async Task<List<ReportRow>> GroupByEmployeeAsync(List<Donation> donations)
    {
        var ids = donations.Select(d => d.EmployeeId).Distinct().ToList();
        var names = await _db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
        return donations
            .GroupBy(d => d.EmployeeId)
            .Select(g => new ReportRow
            {
                GroupName = names.GetValueOrDefault(g.Key, "—"),
                Count = g.Count(),
                Amount = g.Where(x => x.PaymentType != PaymentType.InKind).Sum(x => x.Amount)
            })
            .OrderByDescending(r => r.Amount)
            .ToList();
    }

    private async Task PopulateLookupsAsync(ReportFilterViewModel filter, ApplicationUser user)
    {
        var locationsQuery = _db.Locations.Where(l => l.IsActive);
        if (User.IsInRole(UserRoles.Supervisor) && user.LocationId.HasValue)
            locationsQuery = locationsQuery.Where(l => l.Id == user.LocationId.Value);

        filter.Locations = await locationsQuery
            .OrderBy(l => l.Name)
            .Select(l => new SelectListItem { Value = l.Id.ToString(), Text = l.Name })
            .ToListAsync();

        filter.Projects = await _db.Projects
            .OrderBy(p => p.Name)
            .Select(p => new SelectListItem { Value = p.Id.ToString(), Text = p.Name })
            .ToListAsync();

        filter.Categories = await _db.ProjectCategories
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Name })
            .ToListAsync();

        var employeesQuery = _db.Users.AsQueryable();
        if (User.IsInRole(UserRoles.Supervisor) && user.LocationId.HasValue)
            employeesQuery = employeesQuery.Where(u => u.LocationId == user.LocationId.Value);

        filter.Employees = await employeesQuery
            .OrderBy(u => u.FullName)
            .Select(u => new SelectListItem { Value = u.Id, Text = u.FullName })
            .ToListAsync();
    }
}
