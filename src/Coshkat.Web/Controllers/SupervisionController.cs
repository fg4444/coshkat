using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Models.Account;
using Coshkat.Web.Models.Supervision;
using Coshkat.Web.Services;
using Coshkat.Web.Services.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Controllers;

/// <summary>شاشة المشرف: يحدد لكل موظف الموقع اللي يشتغل فيه.</summary>
[Authorize(Policy = "SupervisorOrAdmin")]
public class SupervisionController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuditService _audit;
    private readonly PasswordResetService _passwordReset;

    public SupervisionController(AppDbContext db, UserManager<ApplicationUser> userManager, IAuditService audit, PasswordResetService passwordReset)
    {
        _db = db;
        _userManager = userManager;
        _audit = audit;
        _passwordReset = passwordReset;
    }

    /// <summary>المشرف يعيد تعيين كلمة مرور موظف (الموظفين فقط، مو المشرفين ولا المدير).</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string employeeId)
    {
        var employee = await _userManager.FindByIdAsync(employeeId);
        if (employee is null || !employee.IsActive || !await _userManager.IsInRoleAsync(employee, UserRoles.Employee))
            return NotFound();

        var (temp, error) = await _passwordReset.ResetAsync(employee, User.IsInRole(UserRoles.Admin) ? "Admin" : "Supervisor");
        if (temp is null)
        {
            TempData["Error"] = error ?? "تعذّر إعادة تعيين كلمة المرور";
            return RedirectToAction(nameof(Index));
        }
        return View("TempPasswordIssued", new TempPasswordViewModel
        {
            FullName = employee.FullName,
            UserName = employee.UserName ?? "",
            TempPassword = temp,
            BackUrl = Url.Action(nameof(Index))!,
            BackLabel = "الموظفين"
        });
    }

    public async Task<IActionResult> Index()
    {
        var employees = await _userManager.GetUsersInRoleAsync(UserRoles.Employee);
        var locations = await _db.Locations.Where(l => l.IsActive).OrderBy(l => l.Name).ToListAsync();
        var names = locations.ToDictionary(l => l.Id, l => l.Name);

        var vm = new SupervisionViewModel
        {
            LocationOptions = locations.Select(l => new SelectListItem { Value = l.Id.ToString(), Text = l.Name }).ToList(),
            Employees = employees
                .Where(e => e.IsActive)
                .OrderBy(e => e.LocationId.HasValue)
                .ThenBy(e => e.FullName)
                .Select(e => new SupervisionEmployeeRow
                {
                    Id = e.Id,
                    FullName = e.FullName,
                    UserName = e.UserName ?? "",
                    LocationId = e.LocationId,
                    LocationName = e.LocationId.HasValue && names.TryGetValue(e.LocationId.Value, out var n) ? n : null
                })
                .ToList()
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(string employeeId, int? locationId)
    {
        var employee = await _userManager.FindByIdAsync(employeeId);
        if (employee is null || !employee.IsActive || !await _userManager.IsInRoleAsync(employee, UserRoles.Employee))
            return NotFound();

        if (!locationId.HasValue || !await _db.Locations.AnyAsync(l => l.Id == locationId && l.IsActive))
        {
            TempData["Error"] = "اختر موقعاً صحيحاً للموظف";
            return RedirectToAction(nameof(Index));
        }

        if (employee.LocationId == locationId)
        {
            TempData["Success"] = $"{employee.FullName} على نفس الموقع";
            return RedirectToAction(nameof(Index));
        }

        var oldLocation = employee.LocationId;
        employee.LocationId = locationId;
        var result = await _userManager.UpdateAsync(employee);
        if (!result.Succeeded)
        {
            TempData["Error"] = "تعذّر حفظ موقع الموظف";
            return RedirectToAction(nameof(Index));
        }

        await _audit.LogAsync("AssignLocation", "User", employee.Id, $"Location {oldLocation?.ToString() ?? "-"} → {locationId}");
        var locName = await _db.Locations.Where(l => l.Id == locationId).Select(l => l.Name).FirstAsync();
        TempData["Success"] = $"تم تحديد موقع {employee.FullName}: {locName}";
        return RedirectToAction(nameof(Index));
    }
}
