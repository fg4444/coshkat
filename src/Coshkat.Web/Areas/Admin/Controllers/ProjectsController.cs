using Coshkat.Domain.Entities;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Areas.Admin.Controllers;

public class ProjectsController : AdminBaseController
{
    private readonly AppDbContext _db;
    public ProjectsController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var items = await _db.Projects
            .Include(p => p.Category)
            .OrderByDescending(p => p.Id)
            .ToListAsync();
        return View(items);
    }

    public async Task<IActionResult> Create()
    {
        var vm = new ProjectViewModel();
        await PopulateOptionsAsync(vm);
        return View("Form", vm);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var p = await _db.Projects
            .Include(x => x.ProjectLocations)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (p is null) return NotFound();

        var vm = new ProjectViewModel
        {
            Id = p.Id,
            Name = p.Name,
            Description = p.Description,
            CategoryId = p.CategoryId,
            StartDate = p.StartDate,
            EndDate = p.EndDate,
            TargetAmount = p.TargetAmount,
            AutoCloseOnTarget = p.AutoCloseOnTarget,
            Status = p.Status,
            IsAvailableInAllLocations = p.IsAvailableInAllLocations,
            SelectedLocationIds = p.ProjectLocations.Select(pl => pl.LocationId).ToList()
        };
        await PopulateOptionsAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(ProjectViewModel vm)
    {
        if (!await _db.ProjectCategories.AnyAsync(c => c.Id == vm.CategoryId))
            ModelState.AddModelError(nameof(vm.CategoryId), "الموسم غير متاح");
        if (!Enum.IsDefined(vm.Status)) ModelState.AddModelError(nameof(vm.Status), "الحالة غير صحيحة");
        if (await _db.Locations.CountAsync(l => vm.SelectedLocationIds.Contains(l.Id) && l.IsActive) != vm.SelectedLocationIds.Distinct().Count())
            ModelState.AddModelError(nameof(vm.SelectedLocationIds), "يوجد فرع غير متاح");
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(vm);
            return View("Form", vm);
        }

        Project p;
        if (vm.Id == 0)
        {
            p = new Project();
            _db.Projects.Add(p);
            TempData["Success"] = "تم إضافة المشروع";
        }
        else
        {
            p = await _db.Projects.Include(x => x.ProjectLocations).FirstOrDefaultAsync(x => x.Id == vm.Id)
                ?? throw new InvalidOperationException();
            TempData["Success"] = "تم تحديث المشروع";
        }

        p.Name = vm.Name;
        p.Description = vm.Description;
        p.CategoryId = vm.CategoryId;
        p.StartDate = vm.StartDate;
        p.EndDate = vm.EndDate;
        p.TargetAmount = vm.TargetAmount;
        p.AutoCloseOnTarget = vm.AutoCloseOnTarget;
        p.Status = vm.Status;
        p.IsAvailableInAllLocations = vm.IsAvailableInAllLocations;

        // Sync ProjectLocations when not "available in all"
        p.ProjectLocations.Clear();
        if (!vm.IsAvailableInAllLocations && vm.SelectedLocationIds.Count > 0)
        {
            foreach (var locId in vm.SelectedLocationIds.Distinct())
                p.ProjectLocations.Add(new ProjectLocation { LocationId = locId });
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var p = await _db.Projects.Include(x => x.Donations).FirstOrDefaultAsync(x => x.Id == id);
        if (p is null) return NotFound();
        if (p.Donations.Any())
        {
            TempData["Error"] = "لا يمكن حذف مشروع له تبرعات";
            return RedirectToAction(nameof(Index));
        }
        p.IsDeleted = true;
        await _db.SaveChangesAsync();
        TempData["Success"] = "تم حذف المشروع";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateOptionsAsync(ProjectViewModel vm)
    {
        vm.CategoryOptions = await _db.ProjectCategories
            .OrderBy(c => c.Name)
            .Select(c => new SelectListItem { Value = c.Id.ToString(), Text = c.Name })
            .ToListAsync();
        vm.LocationOptions = await _db.Locations
            .Where(l => l.IsActive)
            .OrderBy(l => l.Name)
            .Select(l => new SelectListItem { Value = l.Id.ToString(), Text = l.Name })
            .ToListAsync();
    }
}
