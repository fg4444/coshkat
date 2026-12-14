using Coshkat.Domain.Enums;
using Coshkat.Infrastructure.Identity;
using Coshkat.Infrastructure.Persistence;
using Coshkat.Web.Areas.Admin.Models;
using Coshkat.Web.Models.Account;
using Coshkat.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Coshkat.Web.Areas.Admin.Controllers;

public class UsersController : AdminBaseController
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly PasswordResetService _passwordReset;

    public UsersController(UserManager<ApplicationUser> userManager, AppDbContext db, PasswordResetService passwordReset)
    {
        _userManager = userManager;
        _db = db;
        _passwordReset = passwordReset;
    }

    /// <summary>المدير يعيد تعيين كلمة مرور أي مستخدم (المشرف وغيره)، ما عدا نفسه.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await _userManager.FindByIdAsync(id);
        if (user is null || !user.IsActive) return NotFound();
        if (user.Id == _userManager.GetUserId(User))
        {
            TempData["Error"] = "لتغيير كلمة مرورك استخدم «كلمة المرور» من القائمة";
            return RedirectToAction(nameof(Index));
        }
        var (temp, error) = await _passwordReset.ResetAsync(user, "Admin");
        if (temp is null)
        {
            TempData["Error"] = error ?? "تعذّر إعادة تعيين كلمة المرور";
            return RedirectToAction(nameof(Index));
        }
        return View("TempPasswordIssued", new TempPasswordViewModel
        {
            FullName = user.FullName,
            UserName = user.UserName ?? "",
            TempPassword = temp,
            BackUrl = Url.Action(nameof(Index))!,
            BackLabel = "المستخدمون"
        });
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
                UserName = u.UserName ?? "",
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
            UserName = u.UserName ?? "",
            Email = u.Email,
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
        if (!UserRoles.All.Contains(vm.Role)) ModelState.AddModelError(nameof(vm.Role), "الدور غير صحيح");
        if (vm.Role != UserRoles.Admin && vm.Role != UserRoles.Finance && !vm.LocationId.HasValue)
            ModelState.AddModelError(nameof(vm.LocationId), "يجب تحديد فرع المستخدم");
        if (vm.LocationId.HasValue && !await _db.Locations.AnyAsync(l => l.Id == vm.LocationId && l.IsActive))
            ModelState.AddModelError(nameof(vm.LocationId), "الفرع غير متاح");
        if (string.IsNullOrEmpty(vm.Id) && string.IsNullOrEmpty(vm.Password))
            ModelState.AddModelError(nameof(vm.Password), "كلمة المرور مطلوبة");
        if (!ModelState.IsValid) return await InvalidForm(vm);

        await using var transaction = await DatabaseWriteLock.BeginAsync(_db);
        var isNew = string.IsNullOrEmpty(vm.Id);
        var user = isNew ? new ApplicationUser { TenantId = _db.GetCurrentTenantId(), EmailConfirmed = true }
            : await _userManager.FindByIdAsync(vm.Id!);
        if (user is null) return NotFound();
        if (!isNew && (!vm.IsActive || vm.Role != UserRoles.Admin) && await IsLastAdmin(user))
        {
            ModelState.AddModelError("", "لا يمكن تعطيل أو تغيير دور آخر مدير نشط");
            return await InvalidForm(vm);
        }
        user.FullName = vm.FullName;
        user.UserName = vm.UserName.Trim();
        user.Email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email.Trim();
        user.PhoneNumber = vm.PhoneNumber;
        user.LocationId = vm.Role == UserRoles.Finance ? null : vm.LocationId;
        user.IsActive = vm.IsActive;
        var result = isNew ? await _userManager.CreateAsync(user, vm.Password!) : await _userManager.UpdateAsync(user);
        if (!Check(result)) return await InvalidForm(vm);
        if (!isNew)
        {
            if (!Check(await _userManager.RemoveFromRolesAsync(user, await _userManager.GetRolesAsync(user))))
                return await InvalidForm(vm);
            if (!string.IsNullOrEmpty(vm.Password))
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(user);
                if (!Check(await _userManager.ResetPasswordAsync(user, token, vm.Password))) return await InvalidForm(vm);
            }
        }
        if (!Check(await _userManager.AddToRoleAsync(user, vm.Role))) return await InvalidForm(vm);
        if (!Check(await _userManager.UpdateSecurityStampAsync(user))) return await InvalidForm(vm);
        if (transaction is not null) await transaction.CommitAsync();
        TempData["Success"] = "تم حفظ المستخدم";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id)
    {
        await using var transaction = await DatabaseWriteLock.BeginAsync(_db);
        var user = await _userManager.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (await IsLastAdmin(user)) return BadRequest("لا يمكن تعطيل آخر مدير نشط");
        user.IsActive = false;
        if (!Check(await _userManager.UpdateAsync(user)) || !Check(await _userManager.UpdateSecurityStampAsync(user)))
            return BadRequest("تعذر تعطيل المستخدم");
        if (transaction is not null) await transaction.CommitAsync();
        TempData["Success"] = "تم تعطيل المستخدم وإبطال جلساته";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> IsLastAdmin(ApplicationUser user) =>
        user.IsActive && await _userManager.IsInRoleAsync(user, UserRoles.Admin) &&
        !(await _userManager.GetUsersInRoleAsync(UserRoles.Admin)).Any(u => u.Id != user.Id && u.IsActive);

    private bool Check(IdentityResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError("", error.Description);
        return result.Succeeded;
    }

    private async Task<IActionResult> InvalidForm(UserViewModel vm)
    {
        vm.Password = null;
        ModelState.SetModelValue(nameof(vm.Password), new Microsoft.AspNetCore.Mvc.ModelBinding.ValueProviderResult(""));
        await PopulateOptionsAsync(vm);
        return View("Form", vm);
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
                UserRoles.Finance => "مالية",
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
