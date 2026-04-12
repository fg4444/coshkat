using Coshkat.Domain.Entities;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Areas.Admin.Controllers;

public class DonorsController : AdminBaseController
{
    private readonly AppDbContext _db;
    public DonorsController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? q)
    {
        var query = _db.Donors.AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(d => (d.FullName != null && d.FullName.Contains(q)) ||
                                     (d.PhoneNumber != null && d.PhoneNumber.Contains(q)));
        var items = await query.OrderByDescending(d => d.Id).Take(200).ToListAsync();
        ViewBag.Query = q;
        return View(items);
    }

    public IActionResult Create() => View("Form", new DonorViewModel());

    public async Task<IActionResult> Edit(int id)
    {
        var d = await _db.Donors.FindAsync(id);
        if (d is null) return NotFound();
        return View("Form", new DonorViewModel
        {
            Id = d.Id,
            FullName = d.FullName,
            PhoneNumber = d.PhoneNumber,
            NationalId = d.NationalId,
            Email = d.Email,
            Notes = d.Notes
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(DonorViewModel vm)
    {
        if (!ModelState.IsValid) return View("Form", vm);

        if (vm.Id == 0)
        {
            _db.Donors.Add(new Donor
            {
                FullName = vm.FullName,
                PhoneNumber = vm.PhoneNumber,
                NationalId = vm.NationalId,
                Email = vm.Email,
                Notes = vm.Notes
            });
            TempData["Success"] = "تم إضافة المتبرع";
        }
        else
        {
            var d = await _db.Donors.FindAsync(vm.Id);
            if (d is null) return NotFound();
            d.FullName = vm.FullName;
            d.PhoneNumber = vm.PhoneNumber;
            d.NationalId = vm.NationalId;
            d.Email = vm.Email;
            d.Notes = vm.Notes;
            TempData["Success"] = "تم تحديث المتبرع";
        }
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var d = await _db.Donors.FindAsync(id);
        if (d is null) return NotFound();
        d.IsDeleted = true;
        await _db.SaveChangesAsync();
        TempData["Success"] = "تم حذف المتبرع";
        return RedirectToAction(nameof(Index));
    }
}
