using Coshkat.Domain.Entities;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Areas.Admin.Controllers;

public class CategoriesController : AdminBaseController
{
    private readonly AppDbContext _db;
    public CategoriesController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var items = await _db.ProjectCategories.OrderBy(c => c.Name).ToListAsync();
        return View(items);
    }

    public IActionResult Create() => View("Form", new CategoryViewModel());

    public async Task<IActionResult> Edit(int id)
    {
        var c = await _db.ProjectCategories.FindAsync(id);
        if (c is null) return NotFound();
        return View("Form", new CategoryViewModel { Id = c.Id, Name = c.Name, Icon = c.Icon });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(CategoryViewModel vm)
    {
        if (!ModelState.IsValid) return View("Form", vm);

        if (vm.Id == 0)
        {
            _db.ProjectCategories.Add(new ProjectCategory { Name = vm.Name, Icon = vm.Icon });
            TempData["Success"] = "تم إضافة التصنيف";
        }
        else
        {
            var c = await _db.ProjectCategories.FindAsync(vm.Id);
            if (c is null) return NotFound();
            c.Name = vm.Name;
            c.Icon = vm.Icon;
            TempData["Success"] = "تم تحديث التصنيف";
        }
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.ProjectCategories.Include(x => x.Projects).FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        if (c.Projects.Any())
        {
            TempData["Error"] = "لا يمكن حذف تصنيف يحوي مشاريع";
            return RedirectToAction(nameof(Index));
        }
        c.IsDeleted = true;
        await _db.SaveChangesAsync();
        TempData["Success"] = "تم حذف التصنيف";
        return RedirectToAction(nameof(Index));
    }
}
