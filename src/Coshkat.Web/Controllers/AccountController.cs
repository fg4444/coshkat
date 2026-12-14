using Coshkat.Infrastructure.Identity;
using Coshkat.Web.Models.Account;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Coshkat.Web.Controllers;

public class AccountController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Home");

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("login")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        // الدخول باسم المستخدم. الحسابات القديمة اللي اسمها إيميل تقدر تدخل بالإيميل بعد
        var login = model.UserName.Trim();
        var user = await _userManager.FindByNameAsync(login);
        if (user is null && login.Contains('@'))
            user = await _userManager.FindByEmailAsync(login);
        if (user is null || !user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "بيانات الدخول غير صحيحة أو الحساب غير مفعّل");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            user, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            if (user.MustChangePassword)
                return RedirectToAction(nameof(ChangePassword));
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);
            return RedirectToAction("Index", "Home");
        }

        if (result.IsLockedOut)
            ModelState.AddModelError(string.Empty, "تم قفل الحساب مؤقتاً بسبب محاولات فاشلة متعددة");
        else
            ModelState.AddModelError(string.Empty, "بيانات الدخول غير صحيحة أو الحساب غير مفعّل");

        return View(model);
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Login");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    [HttpGet]
    [Authorize]
    public async Task<IActionResult> ChangePassword()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        return View(new ChangePasswordViewModel { Forced = user.MustChangePassword });
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();

        // الوضع يجي من قاعدة البيانات، مو من الفورم
        model.Forced = user.MustChangePassword;
        if (!model.Forced && string.IsNullOrEmpty(model.CurrentPassword))
            ModelState.AddModelError(nameof(model.CurrentPassword), "كلمة المرور الحالية مطلوبة");
        if (!ModelState.IsValid) return PasswordRejected(model);

        IdentityResult result;
        if (model.Forced)
        {
            if (await _userManager.CheckPasswordAsync(user, model.NewPassword))
            {
                ModelState.AddModelError(nameof(model.NewPassword), "اختر كلمة مرور جديدة غير الكلمة المؤقتة");
                return PasswordRejected(model);
            }
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            result = await _userManager.ResetPasswordAsync(user, token, model.NewPassword);
        }
        else
        {
            result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword!, model.NewPassword);
        }

        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return PasswordRejected(model);
        }

        user.MustChangePassword = false;
        await _userManager.UpdateAsync(user);
        await _userManager.UpdateSecurityStampAsync(user);
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(PasswordChanged));
    }

    private IActionResult PasswordRejected(ChangePasswordViewModel model)
    {
        model.CurrentPassword = null;
        model.NewPassword = string.Empty;
        model.ConfirmPassword = string.Empty;
        ViewData["Rejected"] = true;
        return View(model);
    }

    /// <summary>بعد قبول كلمة المرور الجديدة: رسالة نجاح وزر يرجعه لتسجيل الدخول.</summary>
    [HttpGet]
    [AllowAnonymous]
    public IActionResult PasswordChanged() => View();
}
