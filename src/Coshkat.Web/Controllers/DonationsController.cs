using Coshkat.Domain.Entities;
using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Models.Donations;
using Coshkat.Web.Services;
using Coshkat.Web.Services.Audit;
using Coshkat.Web.Services.WhatsApp;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Controllers;

[Authorize]
public class DonationsController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IReceiptNumberGenerator _receiptGenerator;
    private readonly IWhatsAppService _whatsApp;
    private readonly IAuditService _audit;

    public DonationsController(
        AppDbContext db,
        UserManager<ApplicationUser> userManager,
        IReceiptNumberGenerator receiptGenerator,
        IWhatsAppService whatsApp,
        IAuditService audit)
    {
        _db = db;
        _userManager = userManager;
        _receiptGenerator = receiptGenerator;
        _whatsApp = whatsApp;
        _audit = audit;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        var today = BusinessTime.StartUtc(BusinessTime.Today);
        var tomorrow = today.AddDays(1);

        var query = _db.Donations
            .Include(d => d.Project)
            .Include(d => d.Location)
            .Include(d => d.Donor)
            .Where(d => d.Date >= today && d.Date < tomorrow);

        if (User.IsInRole(UserRoles.Employee))
            query = query.Where(d => d.EmployeeId == user.Id);
        else if (User.IsInRole(UserRoles.Supervisor) && user.LocationId.HasValue)
            query = query.Where(d => d.LocationId == user.LocationId.Value);

        var list = await query
            .OrderByDescending(d => d.Date)
            .Select(d => new DonationListItemViewModel
            {
                Id = d.Id,
                ReceiptNumber = d.ReceiptNumber,
                Date = d.Date,
                ProjectName = d.Project!.Name,
                LocationName = d.Location!.Name,
                DonorName = d.Donor != null ? d.Donor.FullName : null,
                DonorPhone = d.DonorPhoneSnapshot,
                Amount = d.Amount,
                PaymentType = d.PaymentType,
                ReceiptSentViaWhatsApp = d.ReceiptSentViaWhatsApp
            })
            .ToListAsync();

        return View(list);
    }

    public async Task<IActionResult> Create()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        var vm = new DonationCreateViewModel();
        if (user.LocationId.HasValue && User.IsInRole(UserRoles.Employee))
        {
            vm.LocationId = user.LocationId;
            vm.LockLocation = true;
            vm.ProjectId = user.ProjectId;
            vm.LockProject = true;
        }
        await PopulateOptionsAsync(vm, user);
        if (vm.LockProject && !vm.ProjectOptions.Any(o => o.Value == vm.ProjectId?.ToString()))
            return View("NotAssigned");
        if (!vm.LocationId.HasValue && vm.LocationOptions.Count() == 1)
        {
            vm.LocationId = int.Parse(vm.LocationOptions.First().Value);
            await PopulateOptionsAsync(vm, user);
        }
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(DonationCreateViewModel vm)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        if (User.IsInRole(UserRoles.Employee) && user.LocationId.HasValue)
        {
            // الموقع والمشروع يحددهم المشرف؛ نتجاهل أي قيمة جاية من النموذج
            vm.LocationId = user.LocationId;
            vm.LockLocation = true;
            vm.ProjectId = user.ProjectId;
            vm.LockProject = true;
            if (!vm.ProjectId.HasValue) return RedirectToAction(nameof(Create));
        }

        if (vm.LocationId.HasValue && !AccessScope.CanUseLocation(User, user, vm.LocationId.Value))
            return Forbid();
        if (!await _db.Locations.AnyAsync(l => l.Id == vm.LocationId && l.IsActive))
            ModelState.AddModelError(nameof(vm.LocationId), "الموقع غير متاح");
        // المسموح فقط: شبكة أو تحويل بنكي (الكاش والعيني ممنوعة)
        if (vm.PaymentType.HasValue && vm.PaymentType is not (PaymentType.POS or PaymentType.BankTransfer))
            ModelState.AddModelError(nameof(vm.PaymentType), "نوع الدفع غير مسموح — اختر شبكة أو تحويل بنكي");
        vm.InKindDescription = null;

        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(vm, user);
            return View("Create", vm);
        }

        await using var transaction = await DatabaseWriteLock.BeginAsync(_db);
        var project = await _db.Projects
            .Include(p => p.ProjectLocations)
            .FirstOrDefaultAsync(p => p.Id == vm.ProjectId);

        if (project is null || project.Status != ProjectStatus.Active)
        {
            ModelState.AddModelError(nameof(vm.ProjectId), "المشروع غير متاح أو مغلق");
            await PopulateOptionsAsync(vm, user);
            return View("Create", vm);
        }

        if (!project.IsAvailableInAllLocations &&
            !project.ProjectLocations.Any(pl => pl.LocationId == vm.LocationId))
        {
            ModelState.AddModelError(nameof(vm.ProjectId), "المشروع غير متاح في هذا الموقع");
            await PopulateOptionsAsync(vm, user);
            return View("Create", vm);
        }

        int? donorId = null;
        if (!string.IsNullOrWhiteSpace(vm.DonorPhone))
        {
            var existing = await _db.Donors.FirstOrDefaultAsync(d => d.PhoneNumber == vm.DonorPhone);
            if (existing is null)
            {
                existing = new Donor { FullName = vm.DonorName, PhoneNumber = vm.DonorPhone };
                _db.Donors.Add(existing);
                await _db.SaveChangesAsync();
            }
            else if (!string.IsNullOrWhiteSpace(vm.DonorName) && string.IsNullOrWhiteSpace(existing.FullName))
            {
                existing.FullName = vm.DonorName;
                await _db.SaveChangesAsync();
            }
            donorId = existing.Id;
        }

        var now = DateTime.UtcNow;
        var receipt = await _receiptGenerator.NextAsync(vm.LocationId!.Value, now);

        var donation = new Donation
        {
            ReceiptNumber = receipt,
            Date = now,
            DonorId = donorId,
            DonorPhoneSnapshot = vm.DonorPhone,
            ProjectId = vm.ProjectId!.Value,
            LocationId = vm.LocationId.Value,
            EmployeeId = user.Id,
            Amount = vm.Amount,
            Currency = "SAR",
            PaymentType = vm.PaymentType!.Value,
            InKindDescription = vm.InKindDescription,
            Notes = vm.Notes
        };
        _db.Donations.Add(donation);
        await _db.SaveChangesAsync();

        await _audit.LogAsync("Create", "Donation", donation.Id.ToString(), $"{receipt} — {vm.Amount} — ProjectId={vm.ProjectId}");


        if (project.AutoCloseOnTarget && project.TargetAmount.HasValue)
        {
            var total = await _db.Donations
                .Where(d => d.ProjectId == project.Id && d.PaymentType != PaymentType.InKind)
                .SumAsync(d => d.Amount);
            if (total >= project.TargetAmount.Value)
            {
                project.Status = ProjectStatus.Closed;
                await _db.SaveChangesAsync();
                TempData["Success"] = $"تم تسجيل التبرع رقم {receipt} — وتم إقفال المشروع تلقائياً لبلوغ الهدف";
                if (transaction is not null) await transaction.CommitAsync();
                await TrySendWhatsAppAsync(donation);
                return RedirectToAction(nameof(Details), new { id = donation.Id });
            }
        }

        if (transaction is not null) await transaction.CommitAsync();
        await TrySendWhatsAppAsync(donation);
        TempData["Success"] = $"تم تسجيل التبرع رقم {receipt}";
        return RedirectToAction(nameof(Details), new { id = donation.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        var d = await _db.Donations
            .Include(x => x.Project)
            .Include(x => x.Location)
            .Include(x => x.Donor)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (d is null) return NotFound();

        if (!AccessScope.CanReadRecord(User, user, d.LocationId, d.EmployeeId))
            return Forbid();

        return View(d);
    }

    [HttpGet]
    public async Task<IActionResult> ProjectsForLocation(int locationId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !AccessScope.CanUseLocation(User, user, locationId)) return Forbid();
        var projects = await _db.Projects
            .Include(p => p.ProjectLocations)
            .Where(p => p.Status == ProjectStatus.Active &&
                        (p.IsAvailableInAllLocations ||
                         p.ProjectLocations.Any(pl => pl.LocationId == locationId)))
            .OrderBy(p => p.Name)
            .Select(p => new { id = p.Id, name = p.Name })
            .ToListAsync();
        return Json(projects);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("messages")]
    public async Task<IActionResult> ResendWhatsApp(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null || !user.IsActive) return Challenge();
        if (!User.IsInRole(UserRoles.Admin) && !user.LocationId.HasValue) return Forbid();

        var donation = await _db.Donations
            .Include(d => d.Project)
            .Include(d => d.Location)
            .Include(d => d.Donor)
            .FirstOrDefaultAsync(d => d.Id == id);
        if (donation is null) return NotFound();

        if (!AccessScope.CanReadRecord(User, user, donation.LocationId, donation.EmployeeId))
            return Forbid();

        var sent = await TrySendWhatsAppAsync(donation);
        await _audit.LogAsync("ResendWhatsApp", "Donation", donation.Id.ToString(), $"Accepted={sent}");
        TempData[sent ? "Success" : "Error"] = sent
            ? "تم إرسال الإيصال عبر الواتساب"
            : "تعذّر إرسال الإيصال عبر الواتساب — تحقق من الإعدادات أو الرقم";
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<bool> TrySendWhatsAppAsync(Donation donation)
    {
        if (string.IsNullOrWhiteSpace(donation.DonorPhoneSnapshot))
            return false;

        var settings = await _db.SystemSettings.FirstOrDefaultAsync();
        var orgName = settings?.OrganizationName ?? "كوشكات";

        if (donation.Project is null)
            donation.Project = await _db.Projects.FindAsync(donation.ProjectId);
        if (donation.Location is null)
            donation.Location = await _db.Locations.FindAsync(donation.LocationId);

        var message = ReceiptMessageBuilder.Build(donation, orgName);
        var result = await _whatsApp.SendTextAsync(donation.DonorPhoneSnapshot, message);

        if (result.Success)
        {
            donation.ReceiptSentViaWhatsApp = true;
            donation.WhatsAppSentAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
        return result.Success;
    }

    private async Task PopulateOptionsAsync(DonationCreateViewModel vm, ApplicationUser user)
    {
        var locationsQuery = _db.Locations.Where(l => l.IsActive);
        if (!User.IsInRole(UserRoles.Admin) && user.LocationId.HasValue)
            locationsQuery = locationsQuery.Where(l => l.Id == user.LocationId.Value);

        vm.LocationOptions = await locationsQuery
            .OrderBy(l => l.Name)
            .Select(l => new SelectListItem { Value = l.Id.ToString(), Text = l.Name })
            .ToListAsync();

        if (vm.LocationId.HasValue)
        {
            vm.ProjectOptions = await _db.Projects
                .Include(p => p.ProjectLocations)
                .Where(p => p.Status == ProjectStatus.Active &&
                            (p.IsAvailableInAllLocations ||
                             p.ProjectLocations.Any(pl => pl.LocationId == vm.LocationId.Value)))
                .OrderBy(p => p.Name)
                .Select(p => new SelectListItem { Value = p.Id.ToString(), Text = p.Name })
                .ToListAsync();
        }

        vm.LocationName = vm.LocationOptions.FirstOrDefault(o => o.Value == vm.LocationId?.ToString())?.Text;
        vm.ProjectName = vm.ProjectOptions.FirstOrDefault(o => o.Value == vm.ProjectId?.ToString())?.Text;
    }
}
