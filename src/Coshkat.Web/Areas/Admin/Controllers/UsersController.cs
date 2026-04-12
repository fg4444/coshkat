using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Areas.Admin.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Areas.Admin.Controllers;

public class UsersController : AdminBaseController
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;

    public UsersController(UserManager<ApplicationUser> userManager, AppDbContext db)
    {
        _userManager = userManager;
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var users = await _db.Users
            .Include(u => u.Location)
            .OrderBy(u => u.FullName)
            .ToListAsync();

        var list = new List<UserListItemViewModel>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            list.Add(new UserListItemViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? "",
                Role = roles.FirstOrDefault() ?? "—",
                LocationName = u.Location?.Name,
                IsActive = u.IsActive
            });
        }
        return View(list);
    }

    public async Task<IActionResult> Create()
    {
        var vm = new UserViewModel();
        await PopulateOptionsAsync(vm);
        return View("Form", vm);
    }

    public async Task<IActionResult> Edit(string id)
    {
        var u = await _db.Users.FindAsync(id);
        if (u is null) return NotFound();
        var roles = await _userManager.GetRolesAsync(u);
        var vm = new UserViewModel
        {
            Id = u.Id,
            FullName = u.FullName,
            Email = u.Email ?? "",
            PhoneNumber = u.PhoneNumber,
            Role = roles.FirstOrDefault() ?? "",
            LocationId = u.LocationId,
            IsActive = u.IsActive
        };
        await PopulateOptionsAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(UserViewModel vm)
    {
        if (string.IsNullOrEmpty(vm.Id) && string.IsNullOrEmpty(vm.Password))
            ModelState.AddModelError(nameof(vm.Password), "كلمة المرور مطلوبة عند إنشاء مستخدم جديد");

        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(vm);
            return View("Form", vm);
        }

        if (string.IsNullOrEmpty(vm.Id))
        {
            var user = new ApplicationUser
            {
                UserName = vm.Email,
                Email = vm.Email,
                EmailConfirmed = true,
                FullName = vm.FullName,
                PhoneNumber = vm.PhoneNumber,
                LocationId = vm.LocationId,
                IsActive = vm.IsActive
            };
            var result = await _userManager.CreateAsync(user, vm.Password!);
            if (!result.Succeeded)
            {
                foreach (var e in result.Errors) ModelState.AddModelError("", e.Description);
                await PopulateOptionsAsync(vm);
                return View("Form", vm);
            }
            await _userManager.AddToRoleAsync(user, vm.Role);
            TempData["Success"] = "تم إنشاء المستخدم";
        }
        else
        {
            var u = await _userManager.FindByIdAsync(vm.Id);
            if (u is null) return NotFound();
            u.FullName = vm.FullName;
            u.Email = vm.Email;
            u.UserName = vm.Email;
            u.PhoneNumber = vm.PhoneNumber;
            u.LocationId = vm.LocationId;
            u.IsActive = vm.IsActive;
            await _userManager.UpdateAsync(u);

            var currentRoles = await _userManager.GetRolesAsync(u);
            await _userManager.RemoveFromRolesAsync(u, currentRoles);
            await _userManager.AddToRoleAsync(u, vm.Role);

            if (!string.IsNullOrEmpty(vm.Password))
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(u);
                await _userManager.ResetPasswordAsync(u, token, vm.Password);
            }
            TempData["Success"] = "تم تحديث المستخدم";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        var u = await _userManager.FindByIdAsync(id);
        if (u is null) return NotFound();
        u.IsActive = false;
        await _userManager.UpdateAsync(u);
        TempData["Success"] = "تم تعطيل المستخدم";
        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateOptionsAsync(UserViewModel vm)
    {
        vm.RoleOptions = UserRoles.All.Select(r => new SelectListItem
        {
            Value = r,
            Text = r switch
            {
                UserRoles.Admin => "مدير عام",
                UserRoles.Supervisor => "مشرف",
                UserRoles.Employee => "موظف",
                _ => r
            }
        });
        vm.LocationOptions = await _db.Locations
            .Where(l => l.IsActive)
            .OrderBy(l => l.Name)
            .Select(l => new SelectListItem { Value = l.Id.ToString(), Text = l.Name })
            .ToListAsync();
    }
}
