using Coshkat.Web.Services;
using System.Diagnostics;
using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Models;
using Coshkat.Web.Models.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Controllers;

[Authorize]
public class HomeController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public HomeController(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        var now = DateTime.UtcNow;
        var localToday = BusinessTime.LocalDate(now);
        var todayStart = BusinessTime.StartUtc(localToday);
        var tomorrow = todayStart.AddDays(1);
        var monthStart = BusinessTime.StartUtc(new DateTime(localToday.Year, localToday.Month, 1));
        var yearStart = BusinessTime.StartUtc(new DateTime(localToday.Year, 1, 1));

        var query = _db.Donations
            .Where(d => d.PaymentType != PaymentType.InKind);

        string scope;
        if (User.IsInRole(UserRoles.Employee))
        {
            query = query.Where(d => d.EmployeeId == user.Id);
            scope = "تبرعاتي";
        }
        else if (User.IsInRole(UserRoles.Supervisor) && user.LocationId.HasValue)
        {
            query = query.Where(d => d.LocationId == user.LocationId.Value);
            scope = "موقعي";
        }
        else
        {
            scope = "النظام بالكامل";
        }

        var vm = new DashboardViewModel { Scope = scope };

        var todayDonations = await query.Where(d => d.Date >= todayStart && d.Date < tomorrow).ToListAsync();
        vm.TodayTotal = todayDonations.Sum(d => d.Amount);
        vm.TodayCount = todayDonations.Count;

        var monthDonations = await query.Where(d => d.Date >= monthStart).ToListAsync();
        vm.MonthTotal = monthDonations.Sum(d => d.Amount);
        vm.MonthCount = monthDonations.Count;

        vm.YearTotal = await query.Where(d => d.Date >= yearStart).SumAsync(d => (decimal?)d.Amount) ?? 0;

        vm.ActiveProjects = await _db.Projects.CountAsync(p => p.Status == ProjectStatus.Active);

        if (User.IsInRole(UserRoles.Admin) || User.IsInRole(UserRoles.Supervisor))
        {
            var closingsQuery = _db.DailyClosings.Where(c => c.Status == DailyClosingStatus.Submitted);
            if (User.IsInRole(UserRoles.Supervisor) && user.LocationId.HasValue)
                closingsQuery = closingsQuery.Where(c => c.LocationId == user.LocationId.Value);
            vm.PendingClosings = await closingsQuery.CountAsync();
        }

        vm.TopProjects = await query
            .Where(d => d.Date >= monthStart)
            .GroupBy(d => d.Project!.Name)
            .Select(g => new TopItem { Name = g.Key, Amount = g.Sum(x => x.Amount), Count = g.Count() })
            .OrderByDescending(x => x.Amount)
            .Take(5)
            .ToListAsync();

        if (!User.IsInRole(UserRoles.Employee))
        {
            vm.TopLocations = await query
                .Where(d => d.Date >= monthStart)
                .GroupBy(d => d.Location!.Name)
                .Select(g => new TopItem { Name = g.Key, Amount = g.Sum(x => x.Amount), Count = g.Count() })
                .OrderByDescending(x => x.Amount)
                .Take(5)
                .ToListAsync();
        }

        if (User.IsInRole(UserRoles.Admin) || User.IsInRole(UserRoles.Supervisor))
        {
            var empTotals = await query
                .Where(d => d.Date >= monthStart)
                .GroupBy(d => d.EmployeeId)
                .Select(g => new { EmployeeId = g.Key, Amount = g.Sum(x => x.Amount), Count = g.Count() })
                .OrderByDescending(x => x.Amount)
                .Take(5)
                .ToListAsync();

            var ids = empTotals.Select(e => e.EmployeeId).ToList();
            var names = await _db.Users.Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
            vm.TopEmployees = empTotals
                .Select(e => new TopItem { Name = names.GetValueOrDefault(e.EmployeeId, "—"), Amount = e.Amount, Count = e.Count })
                .ToList();
        }

        return View(vm);
    }

    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
