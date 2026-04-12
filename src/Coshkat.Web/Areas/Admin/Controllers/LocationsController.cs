using Coshkat.Domain.Entities;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Areas.Admin.Controllers;

public class LocationsController : AdminBaseController
{
    private readonly AppDbContext _db;
    public LocationsController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var items = await _db.Locations.OrderBy(l => l.Name).ToListAsync();
        return View(items);
    }

    public IActionResult Create() => View("Form", new LocationViewModel());

    public async Task<IActionResult> Edit(int id)
    {
        var loc = await _db.Locations.FindAsync(id);
        if (loc is null) return NotFound();
        return View("Form", new LocationViewModel
        {
            Id = loc.Id,
            Name = loc.Name,
            Address = loc.Address,
            City = loc.City,
            Phone = loc.Phone,
            IsActive = loc.IsActive
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(LocationViewModel vm)
    {
        if (!ModelState.IsValid) return View("Form", vm);

        if (vm.Id == 0)
        {
            _db.Locations.Add(new Location
            {
                Name = vm.Name,
                Address = vm.Address,
                City = vm.City,
                Phone = vm.Phone,
                IsActive = vm.IsActive
            });
            TempData["Success"] = "تم إضافة الموقع بنجاح";
        }
        else
        {
            var loc = await _db.Locations.FindAsync(vm.Id);
            if (loc is null) return NotFound();
            loc.Name = vm.Name;
            loc.Address = vm.Address;
            loc.City = vm.City;
            loc.Phone = vm.Phone;
            loc.IsActive = vm.IsActive;
            TempData["Success"] = "تم تحديث الموقع بنجاح";
        }
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var loc = await _db.Locations.FindAsync(id);
        if (loc is null) return NotFound();
        loc.IsDeleted = true;
        await _db.SaveChangesAsync();
        TempData["Success"] = "تم حذف الموقع";
        return RedirectToAction(nameof(Index));
    }
}
