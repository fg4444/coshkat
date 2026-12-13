using Coshkat.Web.Services;
using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Models.DailyClosings;
using Coshkat.Web.Services.Audit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Controllers;

[Authorize]
public class DailyClosingsController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuditService _audit;

    public DailyClosingsController(AppDbContext db, UserManager<ApplicationUser> userManager, IAuditService audit)
    {
        _db = db;
        _userManager = userManager;
        _audit = audit;
    }

    private async Task<bool> IsFeatureEnabledAsync()
    {
        var settings = await _db.SystemSettings.AsNoTracking().FirstOrDefaultAsync();
        return settings?.EnableDailyClosing ?? true;
    }

    public async Task<IActionResult> Index()
    {
        if (!await IsFeatureEnabledAsync())
        {
            TempData["Error"] = "خاصية الإقفال اليومي معطّلة";
            return RedirectToAction("Index", "Home");
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        var query = _db.DailyClosings
            .Include(c => c.Location)
            .AsQueryable();

        if (User.IsInRole(UserRoles.Employee))
            query = query.Where(c => c.EmployeeId == user.Id);
        else if (User.IsInRole(UserRoles.Supervisor) && user.LocationId.HasValue)
            query = query.Where(c => c.LocationId == user.LocationId.Value);

        var closings = await query.OrderByDescending(c => c.Date).ToListAsync();

        var employeeIds = closings.Select(c => c.EmployeeId).Distinct().ToList();
        var employeeNames = await _db.Users
            .Where(u => employeeIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName);

        var list = closings.Select(c => new DailyClosingListItemViewModel
        {
            Id = c.Id,
            Date = c.Date,
            LocationName = c.Location?.Name ?? "—",
            EmployeeName = employeeNames.GetValueOrDefault(c.EmployeeId, "—"),
            GrandTotal = c.GrandTotal,
            Status = c.Status,
            SubmittedAt = c.SubmittedAt
        }).ToList();

        return View(list);
    }

    public async Task<IActionResult> Today()
    {
        if (!await IsFeatureEnabledAsync())
        {
            TempData["Error"] = "خاصية الإقفال اليومي معطّلة";
            return RedirectToAction("Index", "Home");
        }

        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();
        if (!user.LocationId.HasValue)
        {
            TempData["Error"] = "المستخدم غير مرتبط بموقع — لا يمكن إجراء الإقفال";
            return RedirectToAction(nameof(Index));
        }

        var businessDate = BusinessTime.Today;
        var today = BusinessTime.StartUtc(businessDate);
        var tomorrow = today.AddDays(1);
        var locationId = user.LocationId.Value;

        var location = await _db.Locations.FindAsync(locationId);

        var todays = await _db.Donations
            .Where(d => d.LocationId == locationId &&
                        d.EmployeeId == user.Id &&
                        d.Date >= today && d.Date < tomorrow &&
                        d.DailyClosingId == null)
            .ToListAsync();

        var existingDraft = await _db.DailyClosings
            .AnyAsync(c => c.EmployeeId == user.Id &&
                           c.LocationId == locationId &&
                           c.Date == businessDate &&
                           (c.Status == DailyClosingStatus.Submitted || c.Status == DailyClosingStatus.Approved));

        var vm = new DailyClosingTodayViewModel
        {
            LocationId = locationId,
            LocationName = location?.Name ?? "—",
            DonationCount = todays.Count,
            TotalCash = todays.Where(d => d.PaymentType == PaymentType.Cash).Sum(d => d.Amount),
            TotalPOS = todays.Where(d => d.PaymentType == PaymentType.POS).Sum(d => d.Amount),
            TotalBankTransfer = todays.Where(d => d.PaymentType == PaymentType.BankTransfer).Sum(d => d.Amount),
            TotalInKindCount = todays.Count(d => d.PaymentType == PaymentType.InKind)
        };
        vm.GrandTotal = vm.TotalCash + vm.TotalPOS + vm.TotalBankTransfer;
        vm.HasOpenDraft = existingDraft;

        if (existingDraft)
        {
            vm.CanSubmit = false;
            vm.BlockedReason = "تم إقفال اليوم مسبقاً";
        }
        else if (todays.Count == 0)
        {
            vm.CanSubmit = false;
            vm.BlockedReason = "لا توجد تبرعات غير مُقفلة اليوم";
        }
        else
        {
            vm.CanSubmit = true;
        }

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit()
    {
        if (!await IsFeatureEnabledAsync())
            return RedirectToAction("Index", "Home");

        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive || !user.LocationId.HasValue) return Challenge();

        var businessDate = BusinessTime.Today;
        var today = BusinessTime.StartUtc(businessDate);
        var tomorrow = today.AddDays(1);
        var locationId = user.LocationId.Value;

        await using var transaction = await DatabaseWriteLock.BeginAsync(_db);
        if (await _db.DailyClosings.AnyAsync(c => c.EmployeeId == user.Id && c.LocationId == locationId &&
            c.Date == businessDate && (c.Status == DailyClosingStatus.Submitted || c.Status == DailyClosingStatus.Approved)))
        {
            TempData["Error"] = "تم إقفال اليوم مسبقاً";
            return RedirectToAction(nameof(Today));
        }
        var donations = await _db.Donations
            .Where(d => d.LocationId == locationId &&
                        d.EmployeeId == user.Id &&
                        d.Date >= today && d.Date < tomorrow &&
                        d.DailyClosingId == null)
            .ToListAsync();

        if (donations.Count == 0)
        {
            TempData["Error"] = "لا توجد تبرعات لإقفالها";
            return RedirectToAction(nameof(Today));
        }

        var closing = new DailyClosing
        {
            EmployeeId = user.Id,
            LocationId = locationId,
            Date = businessDate,
            TotalCash = donations.Where(d => d.PaymentType == PaymentType.Cash).Sum(d => d.Amount),
            TotalPOS = donations.Where(d => d.PaymentType == PaymentType.POS).Sum(d => d.Amount),
            TotalBankTransfer = donations.Where(d => d.PaymentType == PaymentType.BankTransfer).Sum(d => d.Amount),
            TotalInKindCount = donations.Count(d => d.PaymentType == PaymentType.InKind),
            Status = DailyClosingStatus.Submitted,
            SubmittedAt = DateTime.UtcNow
        };
        closing.GrandTotal = closing.TotalCash + closing.TotalPOS + closing.TotalBankTransfer;

        _db.DailyClosings.Add(closing);
        await _db.SaveChangesAsync();

        foreach (var d in donations)
            d.DailyClosingId = closing.Id;
        await _db.SaveChangesAsync();

        await _audit.LogAsync("Submit", "DailyClosing", closing.Id.ToString(), $"Total={closing.GrandTotal:N2}, Count={donations.Count}");

        if (transaction is not null) await transaction.CommitAsync();
        TempData["Success"] = $"تم تسليم إقفال اليوم — {closing.GrandTotal:N2} ريال";
        return RedirectToAction(nameof(Details), new { id = closing.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        if (!await IsFeatureEnabledAsync())
            return RedirectToAction("Index", "Home");

        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        var closing = await _db.DailyClosings
            .Include(c => c.Location)
            .Include(c => c.Donations).ThenInclude(d => d.Project)
            .Include(c => c.Donations).ThenInclude(d => d.Donor)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (closing is null) return NotFound();

        if (!AccessScope.CanReadRecord(User, user, closing.LocationId, closing.EmployeeId))
            return Forbid();

        var employee = await _userManager.FindByIdAsync(closing.EmployeeId);
        string? approvedByName = null;
        if (!string.IsNullOrEmpty(closing.ApprovedById))
        {
            var approver = await _userManager.FindByIdAsync(closing.ApprovedById);
            approvedByName = approver?.FullName;
        }

        var vm = new DailyClosingDetailsViewModel
        {
            Id = closing.Id,
            Date = closing.Date,
            LocationName = closing.Location?.Name ?? "—",
            EmployeeName = employee?.FullName ?? "—",
            TotalCash = closing.TotalCash,
            TotalPOS = closing.TotalPOS,
            TotalBankTransfer = closing.TotalBankTransfer,
            TotalInKindCount = closing.TotalInKindCount,
            GrandTotal = closing.GrandTotal,
            Status = closing.Status,
            SubmittedAt = closing.SubmittedAt,
            ApprovedAt = closing.ApprovedAt,
            ApprovedByName = approvedByName,
            RejectionReason = closing.RejectionReason,
            Donations = closing.Donations
                .OrderBy(d => d.Date)
                .Select(d => new DonationLineViewModel
                {
                    Id = d.Id,
                    ReceiptNumber = d.ReceiptNumber,
                    Time = d.Date,
                    ProjectName = d.Project?.Name ?? "—",
                    DonorName = d.Donor?.FullName,
                    Amount = d.Amount,
                    PaymentType = d.PaymentType
                }).ToList()
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "SupervisorOrAdmin")]
    public async Task<IActionResult> Approve(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        if (!await IsFeatureEnabledAsync()) return Forbid();
        await using var transaction = await DatabaseWriteLock.BeginAsync(_db);
        var closing = await _db.DailyClosings.FindAsync(id);
        if (closing is null) return NotFound();
        if (!AccessScope.CanUseLocation(User, user, closing.LocationId) ||
            !(User.IsInRole(UserRoles.Admin) || User.IsInRole(UserRoles.Supervisor))) return Forbid();
        if (closing.Status != DailyClosingStatus.Submitted)
        {
            TempData["Error"] = "لا يمكن اعتماد هذا الإقفال";
            return RedirectToAction(nameof(Details), new { id });
        }

        closing.Status = DailyClosingStatus.Approved;
        closing.ApprovedById = user.Id;
        closing.ApprovedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        await _audit.LogAsync("Approve", "DailyClosing", closing.Id.ToString());

        if (transaction is not null) await transaction.CommitAsync();
        TempData["Success"] = "تم اعتماد الإقفال";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Policy = "SupervisorOrAdmin")]
    public async Task<IActionResult> Reject(int id, string? reason)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!await IsFeatureEnabledAsync()) return Forbid();
        if (reason?.Length > 500) return BadRequest("سبب الرفض أطول من الحد المسموح");
        await using var transaction = await DatabaseWriteLock.BeginAsync(_db);
        var closing = await _db.DailyClosings
            .Include(c => c.Donations)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (closing is null) return NotFound();
        if (!AccessScope.CanUseLocation(User, user, closing.LocationId) ||
            !(User.IsInRole(UserRoles.Admin) || User.IsInRole(UserRoles.Supervisor))) return Forbid();
        if (closing.Status != DailyClosingStatus.Submitted)
        {
            TempData["Error"] = "لا يمكن رفض هذا الإقفال";
            return RedirectToAction(nameof(Details), new { id });
        }

        closing.Status = DailyClosingStatus.Rejected;
        closing.RejectionReason = reason;
        foreach (var d in closing.Donations)
            d.DailyClosingId = null;
        await _db.SaveChangesAsync();

        await _audit.LogAsync("Reject", "DailyClosing", closing.Id.ToString(), reason);

        if (transaction is not null) await transaction.CommitAsync();
        TempData["Success"] = "تم رفض الإقفال وإعادة التبرعات لحالة مفتوحة";
        return RedirectToAction(nameof(Details), new { id });
    }
}
